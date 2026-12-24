// KhmerVoice - live subtitle reader (first stage of "subtitles -> Khmer voice").
// Reads the English subtitle the game is currently showing, from the game's own memory,
// using ReadProcessMemory on this process (a bad address returns false instead of crashing).
// The subtitle buffer's location is found once per game version by a probe, and only that
// number (an offset) is saved to KhmerVoice.ini. Subtitle TEXT is never written to any file
// or log: it stays in memory and is only sent over 127.0.0.1 UDP to the local companion.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using GTA;
using GTA.Native;

namespace KhmerVoice
{
    internal static class LS
    {
        public const Hash IS_MESSAGE_BEING_DISPLAYED = (Hash)0x7984C03AA5CC2F41;
        public const Hash IS_SCRIPTED_CONVERSATION_ONGOING = (Hash)0x16754C556D2EDE3D;
        public const Hash GET_CURRENT_SCRIPTED_CONVERSATION_LINE = (Hash)0x480357EE890C295A;
        public const Hash IS_CUTSCENE_PLAYING = (Hash)0xD3C2E180A40F031E;
        public const Hash CLEAR_PRINTS = (Hash)0xCC33FA791322B9D9;
        public const Hash IS_SUBTITLE_PREFERENCE_SWITCHED_ON = (Hash)0xAD6DACA4BA53E0A4;
        public const Hash GET_ENTITY_MODEL = (Hash)0x9F47B058362C84B5;

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ReadProcessMemory(IntPtr process, IntPtr address, byte[] buffer, IntPtr size, out IntPtr read);

        [DllImport("kernel32.dll")]
        public static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr GetModuleHandleW(string name);
    }

    public partial class KhmerVoiceScript
    {
        // ---- settings ([LiveTranslate]) ----
        private bool _liveEnabled;
        private bool _liveDebug;
        private bool _liveObjectives;
        private int _livePort = 47811;
        private long _subtitleRva;               // offset of the subtitle buffer from the exe base, 0 = unknown
        private string _companionPython = @"D:\GameMode\.venv-live\Scripts\pythonw.exe";
        private string _companionScript = @"D:\GameMode\live\khmerlive.py";
        private string _liveVoice = "mms";       // mms (offline) | edge (Microsoft, online)
        private Process _companion;

        // ---- state ----
        private IntPtr _exeBase;
        private string _exeVersion = "";
        private readonly byte[] _subBuf = new byte[512];
        private uint _subHash, _subAccepted;
        private int _subStable, _liveSeq;
        private int _liveConv, _liveCut, _liveObj, _liveLastLen, _liveLastLine;
        private string _liveLastKind = "-";
        private UdpClient _udp;
        private int _ownSubtitleUntil;           // our own ShowSubtitle text is in the buffer until then
        private byte[] _ownSubtitlePrefix;       // ...and starts with this
        private bool _companionTried;            // the phone starts the translator once per session, quietly

        // probe state machine
        private int _probeState, _probeNext;
        private string _probeMarker;
        private List<long> _probeHits;
        private string _probeStatus = "not set";

        private static readonly Regex Tokens = new Regex("~[A-Za-z0-9_*]{1,48}~", RegexOptions.Compiled);
        private static readonly byte[] OwnYou = Encoding.UTF8.GetBytes("~b~You:");
        private static readonly byte[] OwnNpc = Encoding.UTF8.GetBytes("~y~NPC:");
        private static readonly byte[] OwnYouPlain = Encoding.UTF8.GetBytes("You: ");
        private static readonly byte[] OwnNpcPlain = Encoding.UTF8.GetBytes("NPC: ");
        private bool _wasShown;
        private int _curLen;
        private System.Net.IPEndPoint _liveEp;

        private void LoadLiveSettings(ScriptSettings s)
        {
            _liveEnabled = s.GetValue("LiveTranslate", "Enabled", _liveEnabled);
            _liveDebug = s.GetValue("LiveTranslate", "Debug", _liveDebug);
            _liveObjectives = s.GetValue("LiveTranslate", "SpeakObjectives", _liveObjectives);
            _livePort = s.GetValue("LiveTranslate", "Port", _livePort);
            _companionPython = s.GetValue("LiveTranslate", "CompanionPython", _companionPython);
            _companionScript = s.GetValue("LiveTranslate", "CompanionScript", _companionScript);
            _liveVoice = (s.GetValue("LiveTranslate", "Voice", _liveVoice) ?? "mms").Trim().ToLowerInvariant() == "edge" ? "edge" : "mms";
            if (_liveEnabled) { EnsureUdp(); StartCompanion(); }

            if (_livePort < 1 || _livePort > 65535) _livePort = 47811;

            _exeBase = LS.GetModuleHandleW(null);
            _exeVersion = ExeBuildKey();
            string savedVer = s.GetValue("LiveTranslate", "ExeVersion", "");
            string rva = s.GetValue("LiveTranslate", "SubtitleRva", "");
            long v;
            if (_exeVersion.Length > 0 && savedVer == _exeVersion && rva.StartsWith("0x") &&
                long.TryParse(rva.Substring(2), System.Globalization.NumberStyles.HexNumber, null, out v) && v > 0)
            {
                _subtitleRva = v;
                _probeStatus = "ready";
            }
            else if (rva.Length > 0) _probeStatus = "game updated - find again";
            if (_subtitleRva == 0) LoadReader();   // the reader's own file (written by "Find subtitle reader")
        }

        private void SetLiveEnabled(bool on)
        {
            _liveEnabled = on;
            if (on)
            {
                if (_subtitleRva == 0) Notify("Run ~y~Find subtitle reader~w~ first.");
                EnsureUdp();
                StartCompanion();
            }
        }

        /// <summary>Opens the loopback-only UDP socket early, so the first line doesn't cause a hitch.</summary>
        private void EnsureUdp()
        {
            if (_udp != null) return;
            try
            {
                _udp = new UdpClient(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 0));
                try { _udp.Client.IOControl(unchecked((int)0x9800000C), new byte[] { 0 }, null); } catch { }   // SIO_UDP_CONNRESET off
                _liveEp = new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, _livePort);
            }
            catch (Exception ex) { _udp = null; LogError("live-udp", ex); }
        }

        /// <summary>Exact build of the running exe: file version + PE timestamp + image size ("" if unknown).</summary>
        private string ExeBuildKey()
        {
            try
            {
                if (_exeBase == IntPtr.Zero) return "";
                var hdr = new byte[4096];
                IntPtr read;
                if (!LS.ReadProcessMemory(LS.GetCurrentProcess(), _exeBase, hdr, new IntPtr(hdr.Length), out read)) return "";
                int pe = BitConverter.ToInt32(hdr, 0x3C);
                if (pe <= 0 || pe > 3800 || hdr[pe] != 'P' || hdr[pe + 1] != 'E') return "";
                uint stamp = BitConverter.ToUInt32(hdr, pe + 8);
                uint image = BitConverter.ToUInt32(hdr, pe + 24 + 56);
                string ver = "";
                try { ver = Process.GetCurrentProcess().MainModule.FileVersionInfo.FileVersion ?? ""; } catch { }
                return ver + "/" + stamp.ToString("X8") + "/" + image.ToString("X");
            }
            catch { return ""; }
        }

        /// <summary>For phone calls: starts the companion once per session, without messages, and only when nothing
        /// listens on its port yet (a companion from before a script reload keeps working).</summary>
        private void StartCompanionQuiet()
        {
            if (_companionTried) return;
            _companionTried = true;
            if (!File.Exists(_companionPython) || !File.Exists(_companionScript)) return;
            try
            {
                using (var probe = new UdpClient(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, _livePort))) { }
            }
            catch (SocketException) { return; }   // port taken: a companion is already running
            StartCompanion(true);
        }

        /// <summary>Starts the KhmerLive companion hidden (one instance: it exits if the port is taken).</summary>
        private void StartCompanion(bool quiet = false)
        {
            try
            {
                if (_companion != null && !_companion.HasExited) return;
                if (!File.Exists(_companionPython) || !File.Exists(_companionScript))
                {
                    if (!quiet) Notify("Live translate: ~r~companion not found~w~ (see KhmerVoice.ini)");
                    return;
                }
                var psi = new ProcessStartInfo(_companionPython,
                    "\"" + _companionScript + "\" --voice " + _liveVoice + " --port " + _livePort)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(_companionScript),
                };
                _companion = Process.Start(psi);
                if (!quiet) Notify("Live translate: starting the Khmer translator (about 10 s)...");
            }
            catch (Exception ex) { LogError("companion", ex); }
        }

        // ------------------------------------------------------------ per-frame

        private void UpdateLive(int now)
        {
            if (_probeState != 0) { StepProbe(now); return; }
            if (_subtitleRva == 0 || (!_liveEnabled && !_liveDebug && !LiveForPhone())) { if (_liveDebug) DrawLiveDebug(); return; }

            int len = ReadSubtitle();
            _curLen = len;
            if (len < 0) { if (_liveDebug) DrawLiveDebug(); return; }
            bool shown = Function.Call<bool>(LS.IS_MESSAGE_BEING_DISPLAYED);
            if (shown && !_wasShown) { _subStable = 1; _subAccepted = 0; }   // a new print started: re-arm
            _wasShown = shown;

            uint h = Fnv(_subBuf, len);
            if (h != _subHash) { _subHash = h; _subStable = 1; }
            else if (_subStable < 2) _subStable++;

            if (_subStable == 2 && len > 0 && h != _subAccepted && shown)
            {
                _subAccepted = h;
                _subStable = 3;
                if (!IsOwnSubtitle(len)) OnSubtitleLine(len);
            }
            if (len == 0) _subAccepted = 0;   // cleared: the same line may be shown again later
            if (_liveDebug) DrawLiveDebug();
        }

        /// <summary>The mod's own subtitles start with "~b~You:" / "~y~NPC:" (or those words without tokens).</summary>
        private bool IsOwnSubtitle(int len)
        {
            if (Game.GameTime < _ownSubtitleUntil && _ownSubtitlePrefix != null && BufStarts(len, _ownSubtitlePrefix)) return true;   // the mod's own dispatcher / phone line
            return BufStarts(len, OwnYou) || BufStarts(len, OwnNpc) || BufStarts(len, OwnYouPlain) || BufStarts(len, OwnNpcPlain);
        }

        private bool BufStarts(int len, byte[] prefix)
        {
            if (len < prefix.Length) return false;
            for (int i = 0; i < prefix.Length; i++) if (_subBuf[i] != prefix[i]) return false;
            return true;
        }

        private void OnSubtitleLine(int len)
        {
            string kind;
            int line = -1;
            if (Function.Call<bool>(LS.IS_CUTSCENE_PLAYING)) { kind = "cutscene"; _liveCut++; }
            else if (Function.Call<bool>(LS.IS_SCRIPTED_CONVERSATION_ONGOING))
            {
                kind = "conversation"; _liveConv++;
                line = Function.Call<int>(LS.GET_CURRENT_SCRIPTED_CONVERSATION_LINE);
            }
            else { kind = "objective"; _liveObj++; }
            _liveLastKind = kind; _liveLastLen = len; _liveLastLine = line;
            _liveSeq++;

            Ped me = PlayerPed();
            bool phone = PhoneCallOngoing() && !(PedExists(me) && Function.Call<bool>(PH.IS_SCRIPTED_SPEECH_PLAYING, me.Handle));   // the player's own side is not through the earpiece
            if (!(_liveEnabled || (phone && _phoneStoryLive)) || (kind == "objective" && !_liveObjectives)) return;
            string text = Clean(Encoding.UTF8.GetString(_subBuf, 0, len));
            if (text.Length == 0) return;
            SendLive(kind, text, line, phone);
        }

        private static string Clean(string s)
        {
            s = s.Replace("~n~", " ");
            s = Tokens.Replace(s, "");
            return Regex.Replace(s, @"\s+", " ").Trim();
        }

        /// <summary>Sends one line to the local companion (UDP, loopback only). Never logged.</summary>
        private void SendLive(string kind, string text, int line, bool phone = false)
        {
            try
            {
                EnsureUdp();
                if (_udp == null) return;
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                string speaker = PlayerCharacterName();
                string json = "{\"seq\":" + _liveSeq.ToString(inv) + ",\"kind\":\"" + kind + "\",\"line\":" +
                              (line < 0 ? "null" : line.ToString(inv)) +
                              ",\"player\":\"" + speaker + "\",\"phone\":" + (phone ? "true" : "false") +
                              ",\"text\":\"" + JsonEscape(text) + "\"}";
                byte[] data = Encoding.UTF8.GetBytes(json);
                _udp.Send(data, data.Length, _liveEp);
            }
            catch (SocketException ex)
            {
                LogError("live-send", ex);   // exception text never contains the subtitle
                try { _udp.Close(); } catch { }
                _udp = null;                 // a fresh socket next time
            }
            catch (Exception ex) { LogError("live-send", ex); }
        }

        private string PlayerCharacterName()
        {
            Ped p = PlayerPed();
            if (!PedExists(p)) return "";
            int m = Function.Call<int>(LS.GET_ENTITY_MODEL, p.Handle);
            if (m == HashKey("player_zero")) return "michael";
            if (m == HashKey("player_one")) return "franklin";
            if (m == HashKey("player_two")) return "trevor";
            return "";
        }

        private static string JsonEscape(string s)
        {
            var sb = new StringBuilder(s.Length + 8);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        /// <summary>Reads the subtitle buffer. Returns the text length in bytes, or -1 if unreadable.</summary>
        private int ReadSubtitle()
        {
            if (_exeBase == IntPtr.Zero) return -1;
            IntPtr read;
            if (!LS.ReadProcessMemory(LS.GetCurrentProcess(), new IntPtr(_exeBase.ToInt64() + _subtitleRva), _subBuf, new IntPtr(_subBuf.Length), out read))
                return -1;
            int n = Array.IndexOf(_subBuf, (byte)0);
            return n < 0 ? _subBuf.Length : n;
        }

        private static uint Fnv(byte[] b, int len)
        {
            uint h = 2166136261;
            for (int i = 0; i < len; i++) { h ^= b[i]; h *= 16777619; }
            return h;
        }

        /// <summary>Call before the mod shows its own subtitle, so the reader ignores it.</summary>
        private void MarkOwnSubtitle(int durationMs, string prefix)
        {
            _ownSubtitleUntil = Game.GameTime + durationMs + 300;
            _ownSubtitlePrefix = string.IsNullOrEmpty(prefix) ? null : Encoding.UTF8.GetBytes(prefix);
        }

        /// <summary>The mod's own subtitle is gone early (e.g. a call hung up): the window ends now.</summary>
        private void ClearOwnSubtitle()
        {
            if (Game.GameTime >= _ownSubtitleUntil) return;
            _ownSubtitleUntil = 0;
            Function.Call(LS.CLEAR_PRINTS);
        }

        // ------------------------------------------------------------ probe

        private void StartProbe()
        {
            if (_probeState != 0) return;
            if (Function.Call<bool>(LS.IS_SCRIPTED_CONVERSATION_ONGOING) || Function.Call<bool>(LS.IS_CUTSCENE_PLAYING) ||
                Function.Call<bool>(LS.IS_MESSAGE_BEING_DISPLAYED))
            {
                Notify("Subtitle reader: wait until no subtitle is on screen, then try again.");
                return;
            }
            _probeHits = null;
            _probeMarker = RandomMarker();
            ShowProbeText(_probeMarker);
            _probeState = 1;
            _probeNext = Game.GameTime + 400;
            _probeStatus = "searching...";
        }

        private void StepProbe(int now)
        {
            if (now < _probeNext) return;
            try
            {
                switch (_probeState)
                {
                    case 1:   // marker 1 on screen: find every copy in the exe's .data section
                        _probeHits = ScanData(Encoding.ASCII.GetBytes(_probeMarker));
                        if (_probeHits.Count == 0) { ProbeDone("failed: not found in .data"); return; }
                        Function.Call(LS.CLEAR_PRINTS);
                        _probeState = 2; _probeNext = now + 400;
                        break;
                    case 2:   // after CLEAR_PRINTS the live buffer starts with 0
                        _probeHits = _probeHits.FindAll(a => ReadByteAt(a) == 0);
                        if (_probeHits.Count == 0) { ProbeDone("failed: no candidate cleared"); return; }
                        _probeMarker = RandomMarker();
                        ShowProbeText(_probeMarker);
                        _probeState = 3; _probeNext = now + 400;
                        break;
                    case 3:   // the live buffer now holds marker 2
                        byte[] want = Encoding.ASCII.GetBytes(_probeMarker.Substring(0, 32));
                        _probeHits = _probeHits.FindAll(a => StartsWith(a, want));
                        Function.Call(LS.CLEAR_PRINTS);
                        if (_probeHits.Count != 1) { ProbeDone("failed: " + _probeHits.Count + " candidates"); return; }
                        _subtitleRva = _probeHits[0] - _exeBase.ToInt64();
                        ProbeDone(SaveReader() ? "ready" : "ready (this session only - could not save)");
                        break;
                }
            }
            catch (Exception ex) { LogError("probe", ex); ProbeDone("failed: error (see error.log)"); }
        }

        private void ProbeDone(string status)
        {
            _probeState = 0;
            _probeStatus = status;
            Notify("Subtitle reader: " + (status.StartsWith("ready") ? "~g~" : "~r~") + status);
        }

        /// <summary>The reader's own file (offset + exact game build) - kept apart from KhmerVoice.ini.</summary>
        /// <summary>Documents\KhmerVoice\subtitle_reader.txt (the game holds the files of its own folder while it runs).</summary>
        private string ReaderFile { get { return Path.Combine(MissionDir(), "subtitle_reader.txt"); } }

        /// <summary>Where an older version kept it, read when the new file isn't there yet.</summary>
        private string OldReaderFile { get { return Path.Combine(Path.Combine(BaseDirectory, "KhmerVoice"), "subtitle_reader.txt"); } }

        private bool SaveReader()
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    File.WriteAllText(ReaderFile, "SubtitleRva=0x" + _subtitleRva.ToString("X") + "\r\nExeVersion=" + _exeVersion + "\r\n",
                                      new UTF8Encoding(false));
                    return true;
                }
                catch (IOException) { System.Threading.Thread.Sleep(50); }
                catch (Exception ex) { LogError("reader-save", ex); return false; }
            }
            return false;
        }

        /// <summary>Loads the saved reader offset if it was found on this exact game build.</summary>
        private void LoadReader()
        {
            try
            {
                string file = File.Exists(ReaderFile) ? ReaderFile : OldReaderFile;
                if (!File.Exists(file) || _exeVersion.Length == 0) return;
                string rva = "", ver = "";
                foreach (string l in File.ReadAllLines(file))
                {
                    if (l.StartsWith("SubtitleRva=")) rva = l.Substring(12).Trim();
                    else if (l.StartsWith("ExeVersion=")) ver = l.Substring(11).Trim();
                }
                long v;
                if (ver == _exeVersion && rva.StartsWith("0x") &&
                    long.TryParse(rva.Substring(2), System.Globalization.NumberStyles.HexNumber, null, out v) && v > 0)
                {
                    _subtitleRva = v;
                    _probeStatus = "ready";
                }
                else if (rva.Length > 0) _probeStatus = "game updated - find again";
            }
            catch (Exception ex) { LogError("reader-load", ex); }
        }

        private void ShowProbeText(string marker)
        {
            // Longer than 99 bytes on purpose: it only appears in one piece in the composed subtitle buffer.
            try { GTA.UI.Screen.ShowSubtitle(marker, 3000); }
            catch (Exception ex) { LogError("probe-show", ex); }
        }

        private string RandomMarker()
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            var sb = new StringBuilder("KVPROBE");
            for (int i = 0; i < 113; i++) sb.Append(chars[_rng.Next(chars.Length)]);
            return sb.ToString();
        }

        private byte ReadByteAt(long address)
        {
            var b = new byte[1];
            IntPtr read;
            return LS.ReadProcessMemory(LS.GetCurrentProcess(), new IntPtr(address), b, new IntPtr(1), out read) ? b[0] : (byte)0xFF;
        }

        private bool StartsWith(long address, byte[] want)
        {
            var b = new byte[want.Length];
            IntPtr read;
            if (!LS.ReadProcessMemory(LS.GetCurrentProcess(), new IntPtr(address), b, new IntPtr(b.Length), out read)) return false;
            for (int i = 0; i < want.Length; i++) if (b[i] != want[i]) return false;
            return true;
        }

        /// <summary>Finds every address of <paramref name="needle"/> in the game exe's .data section.</summary>
        private List<long> ScanData(byte[] needle)
        {
            var hits = new List<long>();
            long start, size;
            if (!FindSection(".data", out start, out size)) return hits;
            const int chunk = 1 << 20;
            var buf = new byte[chunk + needle.Length];
            IntPtr proc = LS.GetCurrentProcess();
            for (long off = 0; off < size; off += chunk)
            {
                int want = (int)Math.Min(chunk + needle.Length - 1, size - off);
                IntPtr read;
                if (!LS.ReadProcessMemory(proc, new IntPtr(start + off), buf, new IntPtr(want), out read))
                {
                    // part of the chunk is unreadable: fall back to 4 KB pages (with overlap, or without it
                    // when the next page is the unreadable one)
                    for (int p = 0; p < want; p += 4096)
                    {
                        int pw = Math.Min(4096 + needle.Length - 1, want - p);
                        var page = new byte[pw];
                        if (LS.ReadProcessMemory(proc, new IntPtr(start + off + p), page, new IntPtr(pw), out read))
                            Search(page, pw, needle, start + off + p, hits);
                        else
                        {
                            int exact = Math.Min(4096, want - p);
                            if (LS.ReadProcessMemory(proc, new IntPtr(start + off + p), page, new IntPtr(exact), out read))
                                Search(page, exact, needle, start + off + p, hits);
                        }
                    }
                    continue;
                }
                Search(buf, want, needle, start + off, hits);
            }
            return hits;
        }

        private static void Search(byte[] buf, int len, byte[] needle, long baseAddr, List<long> hits)
        {
            byte first = needle[0];
            int last = len - needle.Length;
            for (int i = 0; i <= last; i++)
            {
                if (buf[i] != first) continue;
                int j = 1;
                while (j < needle.Length && buf[i + j] == needle[j]) j++;
                if (j == needle.Length && !hits.Contains(baseAddr + i)) hits.Add(baseAddr + i);
            }
        }

        /// <summary>Reads the exe's PE headers (safely) to find a section's address and size.</summary>
        private bool FindSection(string name, out long start, out long size)
        {
            start = size = 0;
            if (_exeBase == IntPtr.Zero) return false;
            var hdr = new byte[4096];
            IntPtr read;
            if (!LS.ReadProcessMemory(LS.GetCurrentProcess(), _exeBase, hdr, new IntPtr(hdr.Length), out read)) return false;
            int pe = BitConverter.ToInt32(hdr, 0x3C);
            if (pe <= 0 || pe > 3800 || hdr[pe] != 'P' || hdr[pe + 1] != 'E') return false;
            int sections = BitConverter.ToUInt16(hdr, pe + 6);
            int optSize = BitConverter.ToUInt16(hdr, pe + 20);
            int table = pe + 24 + optSize;
            for (int i = 0; i < sections && table + 40 * i + 40 <= hdr.Length; i++)
            {
                int s = table + 40 * i;
                string n = Encoding.ASCII.GetString(hdr, s, 8).TrimEnd('\0');
                if (n != name) continue;
                size = BitConverter.ToUInt32(hdr, s + 8);
                start = _exeBase.ToInt64() + BitConverter.ToUInt32(hdr, s + 12);
                return size > 0;
            }
            return false;
        }

        /// <summary>Sets one key in KhmerVoice.ini without rewriting the rest (keeps comments).</summary>
        private void IniSet(string section, string key, string value)
        {
            string path = Path.Combine(BaseDirectory, "KhmerVoice.ini");
            var lines = File.Exists(path) ? new List<string>(File.ReadAllLines(path)) : new List<string>();
            int start = lines.FindIndex(l => l.Trim().Equals("[" + section + "]", StringComparison.OrdinalIgnoreCase));
            if (start < 0) { lines.Add(""); lines.Add("[" + section + "]"); start = lines.Count - 1; }
            int end = lines.FindIndex(start + 1, l => l.TrimStart().StartsWith("["));
            if (end < 0) end = lines.Count;
            for (int i = start + 1; i < end; i++)
            {
                string t = lines[i].TrimStart();
                if (t.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase) || t.StartsWith(key + " =", StringComparison.OrdinalIgnoreCase))
                {
                    lines[i] = key + "=" + value;
                    File.WriteAllLines(path, lines, new UTF8Encoding(false));
                    return;
                }
            }
            int at = end;
            while (at > start + 1 && lines[at - 1].Trim().Length == 0) at--;
            lines.Insert(at, key + "=" + value);
            File.WriteAllLines(path, lines, new UTF8Encoding(false));
        }

        // ------------------------------------------------------------ debug overlay (no text, ever)

        private void DrawLiveDebug()
        {
            string reader = _subtitleRva == 0 ? "reader: " + _probeStatus : "reader: ready";
            string subs = Function.Call<bool>(LS.IS_SUBTITLE_PREFERENCE_SWITCHED_ON) ? "" : "  ~r~SUBTITLES OFF in settings~w~";
            string a = "LIVE  " + reader + subs;
            string b = "conversation " + _liveConv + "  cutscene " + _liveCut + "  objective " + _liveObj;
            string c = "last: " + _liveLastKind + "  len " + _liveLastLen + (_liveLastLine >= 0 ? "  line #" + _liveLastLine : "") +
                       "  #" + _subAccepted.ToString("X8");
            Function.Call(CM.DRAW_RECT, 0.83f, 0.075f, 0.32f, 0.09f, 0, 0, 0, 160, false);
            DrawText(a, 0.675f, 0.035f, 0.32f, 255, 255, 255, 255, false, 0f);
            DrawText(b, 0.675f, 0.062f, 0.32f, 255, 255, 255, 255, false, 0f);
            DrawText(c, 0.675f, 0.089f, 0.32f, 200, 200, 200, 255, false, 0f);
        }
    }
}
