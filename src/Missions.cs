// KhmerVoice - story mission tools (menu: Story missions; KhmerVoice.ini [Missions] SkipOnFirstFail).
// Everything here goes through the game's OWN mission skip, the one it offers after three fails in a row at the same
// checkpoint: the mission's own code then jumps to its next checkpoint, and from the last checkpoint runs its normal
// ending (rewards, safehouses, abilities) and passes, so the story moves on exactly as if it had been played.
//  - Skip on first fail: while a story mission (or a Strangers and Freaks mission the game lets you skip) runs, its
//    "fails without progress" counter is kept at 2, so the very first fail already offers Skip ("Skip Mission" on the
//    last part).
//  - Skip this part / Skip whole mission: the mission is failed on purpose (the player dies) and Skip is pressed on
//    the fail screen, once or until the mission is passed.
//  - Play any mission: the game's own mission replay (the pause menu's Replay Mission), for every story mission. The
//    game saves before a replay and loads that save afterwards, so a replay never changes progress.
// The script globals these use move between game builds, so they are found and checked in memory first (the
// mission table by its 94 script names and their hashes, the saved mission records by their array sizes); if any check
// fails nothing is ever written. Before the first write of a session the story saves are copied to
// Documents\KhmerVoice\save-backup. The mission tools keep their files (backups, missions.txt, missions-debug.txt) in
// Documents\KhmerVoice, not in the game folder: while the game runs, every file that was in the game folder when it
// started is held open by the game process (a loader indexes the folder), so those files can't be written or deleted.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using GTA;
using GTA.Native;

namespace KhmerVoice
{
    /// <summary>Natives of the mission tools (every hash checked against ScriptHookVDotNet Enhanced's Hash enum).</summary>
    internal static class MS
    {
        public const Hash GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH = (Hash)0x2C83A9DA6BFFC4F9;
        public const Hash IS_AUTO_SAVE_IN_PROGRESS = (Hash)0x69240733738C19A0;
        public const Hash IS_PLAYER_CONTROL_ON = (Hash)0x49C32D60007AFA47;
        public const Hash SET_CONTROL_VALUE_NEXT_FRAME = (Hash)0xE8A25867FBA3B05E;
        public const Hash IS_SCREEN_FADED_OUT = (Hash)0xB16FCE9DDC7BA182;
        public const Hash IS_SCREEN_FADING_OUT = (Hash)0x797AC7CB535BA28F;
        public const Hash IS_PLAYER_PLAYING = (Hash)0x5E9564D8246B909A;
        public const Hash IS_PED_INJURED = (Hash)0x84A2DD9AC37C35C1;
        public const Hash IS_PAUSE_MENU_ACTIVE = (Hash)0xB0034A223497FFCB;
        public const Hash IS_CUTSCENE_PLAYING = (Hash)0xD3C2E180A40F031E;
        public const Hash GET_IS_LOADING_SCREEN_ACTIVE = (Hash)0x10D0A8F259E93EC9;
        public const Hash IS_PLAYER_BEING_ARRESTED = (Hash)0x388A47C51ABDAC8E;
        public const Hash IS_PLAYER_SWITCH_IN_PROGRESS = (Hash)0xD9D2CFFF49FAB35F;
        public const Hash GET_FILENAME_FOR_AUDIO_CONVERSATION = (Hash)0x7B5280EBA9840C72;   // a text label's text
        public const Hash DOES_TEXT_LABEL_EXIST = (Hash)0xAC09CA973C564252;
        public const Hash DO_SCREEN_FADE_OUT = (Hash)0x891B5B39AC6302AF;
        public const Hash REPLAY_CONTROL_SHUTDOWN = (Hash)0x3353D13F09307691;
        public const Hash IS_PED_IN_ANY_VEHICLE = (Hash)0x997ABD671D25CA0B;
        public const Hash IS_THREAD_ACTIVE = (Hash)0x46E9AE36D8FA6417;
        public const Hash GET_NAME_OF_SCRIPT_WITH_THIS_ID = (Hash)0x05A42BA9FC8DA96B;
        public const Hash SCRIPT_THREAD_ITERATOR_RESET = (Hash)0xDADFADA5A20143A8;
        public const Hash SCRIPT_THREAD_ITERATOR_GET_NEXT_THREAD_ID = (Hash)0x30B4FA1C82DD4B9F;
    }

    public partial class KhmerVoiceScript
    {
        // ---- settings ----
        private bool _skipOnFirstFail;

        // ---- the game's script globals, found and checked at run time ----
        private int _msLayout;                 // 0 not looked yet, 1 checked and usable, -1 not usable on this game
        private string _msLayoutWhy = "";
        private int _msRetryAt;
        private int _gTable, _gFlow;           // static mission table (94 x 34), saved flow struct (FLOW_STRUCT)
        private bool _gRelative;               // the globals next to the table (slots, skip flags, replay) are trusted
        private const int MissionCount = 94, MissionSize = 34, RecordSize = 6;
        private readonly string[] _mScript = new string[MissionCount];
        private readonly int[] _mHash = new int[MissionCount];
        private readonly int[] _mBits = new int[MissionCount];
        private readonly string[] _mLabel = new string[MissionCount];   // short code, e.g. ARM1
        private readonly string[] _mTitle = new string[MissionCount];
        private int _nextMissionLook, _curMission = -1;   // a mission key: story 0-93, Strangers and Freaks RcBase + 0-62
        private bool _savesBackedUp;

        // Strangers and Freaks: the scripts keep this table in their code (flow_controller func_381 / pausemenu func_81,
        // build 1158.13); their saved records sit in the save at FLOW_STRUCT - 9094 + 18583 (63 x 6, fail counter .f_4).
        private const int RcBase = 100, RcCount = 63, RcRecordSize = 6, RcFromFlow = 18583 - 9094;
        private int _gRc;                      // the saved records' count slot, 0 = not found (no Strangers and Freaks skip)
        private readonly int[] _rcHash = new int[RcCount];
        private readonly string[] _rcTitle = new string[RcCount];
        private static readonly string[] RcScripts =
        {
            "Abigail1", "Abigail2", "Barry1", "Barry2", "Barry3", "Barry3A", "Barry3C", "Barry4", "Dreyfuss1", "Epsilon1", "Epsilon2",
            "Epsilon3", "Epsilon4", "Epsilon5", "Epsilon6", "Epsilon7", "Epsilon8", "Extreme1", "Extreme2", "Extreme3", "Extreme4",
            "Fanatic1", "Fanatic2", "Fanatic3", "Hao1", "Hunting1", "Hunting2", "Josh1", "Josh2", "Josh3", "Josh4", "Maude1", "Minute1",
            "Minute2", "Minute3", "MrsPhilips1", "MrsPhilips2", "Nigel1", "Nigel1A", "Nigel1B", "Nigel1C", "Nigel1D", "Nigel2", "Nigel3",
            "Omega1", "Omega2", "Paparazzo1", "Paparazzo2", "Paparazzo3", "Paparazzo3A", "Paparazzo3B", "Paparazzo4", "Rampage1",
            "Rampage2", "Rampage3", "Rampage4", "Rampage5", "TheLastOne", "Tonya1", "Tonya2", "Tonya3", "Tonya4", "Tonya5",
        };
        // 1 = the game offers Skip in this one (.f_31 of the table)
        private static readonly byte[] RcSkippable =
        {
            0, 0, 0, 1, 0, 1, 1, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 1, 1, 1, 0, 0, 0, 1, 1, 1, 1, 0, 1, 1, 0, 1, 1, 1, 1, 0, 0, 0, 1, 1, 1,
            1, 1, 1, 0, 0, 1, 1, 0, 1, 1, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 1, 1,
        };
        // the Replay Mission titles are RC_ + code
        private static readonly string[] RcCodes =
        {
            "ABI1", "ABI2", "BA1", "BA2", "BA3", "BA3A", "BA3C", "BA4", "DRE1", "EPS1", "EPS2", "EPS3", "EPS4", "EPS5", "EPS6", "EPS7",
            "EPS8", "EXT1", "EXT2", "EXT3", "EXT4", "FAN1", "FAN2", "FAN3", "HAO1", "HUN1", "HUN2", "JOS1", "JOS2", "JOS3", "JOS4", "MAU1",
            "MIN1", "MIN2", "MIN3", "MRS1", "MRS2", "NI1", "NI1A", "NI1B", "NI1C", "NI1D", "NI2", "NI3", "OME1", "OME2", "PA1", "PA2",
            "PA3", "PA3A", "PA3B", "PA4", "RAM1", "RAM2", "RAM3", "RAM4", "RAM5", "SAS1", "TON1", "TON2", "TON3", "TON4", "TON5",
        };

        // Known layouts (decompiled scripts): mission table, flow struct. Enhanced 1.0.1158.13 and Legacy 1.0.3889.
        private static readonly int[][] KnownLayouts = { new[] { 93274, 124084 }, new[] { 93249, 124057 } };
        // Globals next to the mission table, as offsets from it (the same on both builds above).
        private const int OffSlots = -36;          // running-mission slots (7 x 5)
        private const int OffSkipOffered = 3388;   // the fail screen may offer Skip
        private const int OffSkipAccepted = 3389;  // the player chose Skip
        private const int OffLastCheckpoint = 3390;
        private const int OffReplayState = 9237;   // 9 / 10 = restarting from a checkpoint
        private const int OffCheckpoint = 9274;    // checkpoint the mission reached
        private const int OffReplayRequest = -12665; // mission id, .f_1 type; bit 0 of +2 asks for a replay
        private const int OffCommandData = -12531;   // the flow's command data (4 slots each), .f_0 = mission id
        private const int OffReplayVelocity = 5;     // vehicle velocity kept for after the replay (3 slots), from the request
        private const int OffResultsScreen = 14;     // 1 while the mission results screen shows, from the request
        // Enhanced 1158.13 only (other shift groups): the running mission candidate's type (15 = none), the heist board
        private const int OffCandidateType = 44938 - 93274, OffHeistBoard = 80360 - 93274;

        // Settings bits of a mission (.f_15): 1 = no fail screen (no retry or skip), 5 = not in Replay Mission,
        // 16 = the game never offers Skip.
        private const int BitNoReplay = 1 << 1, BitNotReplayable = 1 << 5, BitNoSkip = 1 << 16;
        // Missions the game shows as "type 4" (no Skip): Amanda, Jimmy and Tracey's phone missions.
        private static readonly HashSet<string> NeverSkip = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "me_amanda1", "me_jimmy1", "me_tracey1" };

        private void LoadMissionSettings(ScriptSettings s)
        {
            _skipOnFirstFail = s.GetValue("Missions", "SkipOnFirstFail", _skipOnFirstFail);
        }

        private static int G(int index) { return GlobalVariable.Get(index).Read<int>(); }
        private static void GSet(int index, int value) { GlobalVariable.Get(index).Write<int>(value); }

        /// <summary>The text label (24 or 8 bytes) at a global, e.g. a mission's script name.</summary>
        private static string GText(int index, int size = 24)
        {
            var b = new byte[size];
            Marshal.Copy(GlobalVariable.Get(index).MemoryAddress, b, 0, b.Length);
            int n = Array.IndexOf(b, (byte)0);
            if (n < 0) return null;
            for (int i = 0; i < n; i++) if (b[i] < 0x20 || b[i] > 0x7E) return null;
            return Encoding.ASCII.GetString(b, 0, n);
        }

        // ------------------------------------------------------------ finding the globals

        /// <summary>Finds the mission table and the saved mission records, checks them, and keeps the result.</summary>
        /// <param name="user">a menu action: a failed look (e.g. made while the game was still loading) is tried again</param>
        private bool MissionsReady(bool user = false)
        {
            if (_msLayout == -1 && user && Game.GameTime - _msRetryAt >= 0) _msLayout = 0;
            if (_msLayout == 0)
            {
                try { ResolveMissionLayout(); } catch (Exception ex) { _msLayout = -1; _msLayoutWhy = "check failed"; LogError("missions-layout", ex); }
                if (_msLayout == -1) _msRetryAt = Game.GameTime + 10000;
            }
            return _msLayout == 1;
        }

        private void ResolveMissionLayout()
        {
            _msLayout = -1;
            int table = 0;
            foreach (int[] k in KnownLayouts) if (CheckTable(k[0])) { table = k[0]; break; }
            if (table == 0) for (int t = 80000; t < 110000 && table == 0; t++) if (G(t) == MissionCount && CheckTable(t)) table = t;
            if (table == 0) { _msLayoutWhy = "mission table not found"; WriteMissionReport(); return; }

            int flow = 0;
            foreach (int[] k in KnownLayouts) if (CheckFlow(k[1])) { flow = k[1]; break; }
            if (flow == 0) for (int f = 110000; f < 140000 && flow == 0; f++) if (G(f + 2) == 32 && CheckFlow(f)) flow = f;
            if (flow == 0) { _msLayoutWhy = "mission records not found"; WriteMissionReport(); return; }

            _gTable = table;
            _gFlow = flow;
            // The globals beside the table are trusted only on a build whose layout is known, and when they look right.
            _gRelative = false;
            foreach (int[] k in KnownLayouts)
                if (k[0] == table && k[1] == flow && G(table + OffSlots) == 7
                    && G(table + OffSkipOffered) >= 0 && G(table + OffSkipOffered) <= 1
                    && G(table + OffSkipAccepted) >= 0 && G(table + OffSkipAccepted) <= 1)
                    _gRelative = true;
            _gRc = CheckRc(flow + RcFromFlow) ? flow + RcFromFlow : 0;
            for (int i = 0; i < RcCount; i++) { _rcHash[i] = HashKey(RcScripts[i].ToLowerInvariant()); _rcTitle[i] = null; }
            _msLayout = 1;
            _msLayoutWhy = (_gRelative ? "ok" : "ok (skip only)") + (_gRc != 0 ? "" : ", no Strangers and Freaks");
            WriteMissionReport();
        }

        /// <summary>94 entries of 34 slots, each a script name whose hash is stored 6 slots later.</summary>
        private bool CheckTable(int t)
        {
            if (G(t) != MissionCount) return false;
            Array.Clear(_mScript, 0, MissionCount);
            Array.Clear(_mHash, 0, MissionCount);
            Array.Clear(_mBits, 0, MissionCount);
            Array.Clear(_mLabel, 0, MissionCount);
            int good = 0;
            for (int m = 0; m < MissionCount; m++)
            {
                int e = t + 1 + m * MissionSize;
                string name = GText(e);
                if (string.IsNullOrEmpty(name)) continue;
                if (HashKey(name.ToLowerInvariant()) != G(e + 6)) return false;
                _mScript[m] = name;
                _mHash[m] = G(e + 6);
                _mBits[m] = G(e + 15);
                _mLabel[m] = GText(e + 8, 8);
                _mTitle[m] = null;
                good++;
            }
            return good >= 90;
        }

        /// <summary>FLOW_STRUCT: active and completed flags (0/1), 32 strands at +2, 100 mission records at +330.</summary>
        private bool CheckFlow(int f)
        {
            if (G(f + 2) != 32 || G(f + 330) != 100) return false;
            if ((G(f) & ~1) != 0 || (G(f + 1) & ~1) != 0) return false;
            for (int m = 0; m < 100; m++) if ((G(f + 331 + m * RecordSize) & ~1) != 0) return false;
            return true;
        }

        /// <summary>The Strangers and Freaks records: 63 of 6 slots; order -1..200 and the fail counter 0..1000.</summary>
        private bool CheckRc(int a)
        {
            if (G(a) != RcCount) return false;
            for (int i = 0; i < RcCount; i++)
            {
                int order = G(a + 1 + i * RcRecordSize + 3), fails = G(a + 1 + i * RcRecordSize + 4);
                if (order < -1 || order > 200 || fails < 0 || fails > 1000) return false;
            }
            return true;
        }

        /// <summary>Documents\KhmerVoice: the mission tools' own files (outside the game folder, see the top of the file).</summary>
        private static string MissionDir()
        {
            string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "KhmerVoice");
            Directory.CreateDirectory(d);
            return d;
        }

        /// <summary>Adds a line to Documents\KhmerVoice\missions-debug.txt (the mod's error.log can be held by the game).</summary>
        private static void MissionLog(string text)
        {
            try { File.AppendAllText(Path.Combine(MissionDir(), "missions-debug.txt"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + text + Environment.NewLine, Encoding.UTF8); }
            catch { }
        }

        private int RecordIndex(int m, int field) { return _gFlow + 331 + m * RecordSize + field; }
        private bool RcDone(int i) { return _gRc != 0 && ((G(_gRc + 1 + i * RcRecordSize) >> 3) & 1) == 1; }
        private bool MissionCompleted(int m) { return G(RecordIndex(m, 0)) == 1; }
        private bool CanSkip(int m)
        {
            return m >= 0 && (_mBits[m] & (BitNoSkip | BitNoReplay)) == 0 && !NeverSkip.Contains(_mScript[m] ?? "");
        }

        private string _msReported;

        /// <summary>scripts\KhmerVoice\missions.txt: what was found, for checking a new game build (written when it changes).</summary>
        private void WriteMissionReport()
        {
            string key = _msLayout + "|" + _msLayoutWhy + "|" + _gTable + "|" + _gFlow;
            if (key == _msReported) return;
            _msReported = key;
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("KhmerVoice story mission tools - " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                sb.AppendLine("game: " + Process.GetCurrentProcess().ProcessName + " " + Game.Version);
                sb.AppendLine("result: " + (_msLayout == 1 ? "usable" : "not usable") + " - " + _msLayoutWhy);
                sb.AppendLine("mission table: " + _gTable + ", mission records: " + _gFlow + ", nearby globals trusted: " + _gRelative);
                if (_msLayout == 1)
                {
                    sb.AppendLine("slots " + G(_gTable + OffSlots) + ", skip offered " + G(_gTable + OffSkipOffered) + ", skip accepted " + G(_gTable + OffSkipAccepted)
                        + ", replay state " + G(_gTable + OffReplayState) + ", checkpoint " + G(_gTable + OffCheckpoint) + ", completed missions " + CountCompleted());
                    for (int m = 0; m < MissionCount; m++)
                        sb.AppendLine(string.Format("{0,2} {1,-22} {2,-6} bits 0x{3:X8} done {4} fails {5}/{6} skip {7,-3} replay {8,-3} {9}", m, _mScript[m], _mLabel[m],
                            _mBits[m], G(RecordIndex(m, 0)), G(RecordIndex(m, 1)), G(RecordIndex(m, 2)), CanSkip(m) ? "yes" : "no",
                            CanReplay(m) ? "yes" : "no", MissionTitle(m)));
                    sb.AppendLine("Strangers and Freaks records: " + _gRc);
                    if (_gRc != 0)
                        for (int i = 0; i < RcCount; i++)
                            sb.AppendLine(string.Format("RC{0,2} {1,-14} done {2} fails {3} skip {4,-3} {5}", i, RcScripts[i],
                                (G(_gRc + 1 + i * RcRecordSize) >> 3) & 1, G(_gRc + 1 + i * RcRecordSize + 4), KeyCanSkip(RcBase + i) ? "yes" : "no", KeyTitle(RcBase + i)));
                }
                File.WriteAllText(Path.Combine(MissionDir(), "missions.txt"), sb.ToString(), Encoding.UTF8);
            }
            catch (Exception ex) { LogError("missions-report", ex); MissionLog("report: " + ex.Message); }
        }

        private int CountCompleted()
        {
            int n = 0;
            for (int m = 0; m < MissionCount; m++) if (MissionCompleted(m)) n++;
            return n;
        }

        // ------------------------------------------------------------ the running mission

        // A mission key is a story mission id (0-93) or RcBase + a Strangers and Freaks id (0-62).
        private static bool IsRc(int key) { return key >= RcBase; }
        private int KeyHash(int key) { return key < 0 ? 0 : IsRc(key) ? _rcHash[key - RcBase] : _mHash[key]; }
        private bool KeyRunning(int key)
        {
            int h = KeyHash(key);
            if (h != 0 && Function.Call<int>(MS.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, h) > 0) return true;
            return !IsRc(key) && key >= 0 && SlotMission() == key;
        }

        /// <summary>The story mission the flow launched and whose thread runs (the game's running-mission slots), or -1.</summary>
        private int SlotMission()
        {
            if (!_gRelative) return -1;
            int slots = _gTable + OffSlots;
            for (int k = 0; k < 7; k++)
            {
                int b = slots + 1 + k * 5;
                int cmd = G(b), bits = G(b + 1), thread = G(b + 4);
                if (cmd < 0 || cmd > 4000 || (bits & (1 << 2)) == 0 || thread == 0) continue;
                if (!Function.Call<bool>(MS.IS_THREAD_ACTIVE, thread)) continue;
                int m = G(_gTable + OffCommandData + 4 * cmd);
                if (m >= 0 && m < MissionCount) return m;
            }
            return -1;
        }
        private bool KeyCanSkip(int key)
        {
            if (key < 0) return false;
            return IsRc(key) ? _gRc != 0 && RcSkippable[key - RcBase] == 1 : CanSkip(key);
        }
        /// <summary>The global holding the mission's "fails without progress" counter.</summary>
        private int KeyFailIndex(int key)
        {
            return IsRc(key) ? _gRc + 1 + (key - RcBase) * RcRecordSize + 4 : RecordIndex(key, 1);
        }
        private string KeyTitle(int key)
        {
            if (key < 0) return "";
            if (!IsRc(key)) return MissionTitle(key);
            int i = key - RcBase;
            if (_rcTitle[i] == null) _rcTitle[i] = LabelText("RC_" + RcCodes[i]) ?? RcScripts[i];
            return _rcTitle[i];
        }

        /// <summary>The mission running now (a mission key), or -1.</summary>
        private int RunningMission(bool user = false)
        {
            // the first look waits for a mission (or a menu action), so it never runs while the game is still loading
            if (_msLayout != 1 && !user && !Function.Call<bool>(EN.GET_MISSION_FLAG)) return -1;
            if (!MissionsReady(user)) return -1;
            if (_curMission >= 0 && KeyRunning(_curMission)) return _curMission;
            int s = SlotMission();
            if (s >= 0) return s;
            for (int m = 0; m < MissionCount; m++)
                if (_mHash[m] != 0 && Function.Call<int>(MS.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, _mHash[m]) > 0) return m;
            if (_gRc != 0) for (int i = 0; i < RcCount; i++) if (KeyRunning(RcBase + i)) return RcBase + i;
            return -1;
        }

        /// <summary>Documents\KhmerVoice\missions-debug.txt: why no mission was found (flags, slots, running scripts).</summary>
        private void WriteSkipDebug(string why)
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + why);
                sb.AppendLine("mission flag " + Function.Call<bool>(EN.GET_MISSION_FLAG) + ", layout " + _msLayout + " " + _msLayoutWhy
                    + ", replay state " + (_msLayout == 1 ? G(_gTable + OffReplayState).ToString() : "?")
                    + ", candidate " + (_gTable == 93274 ? G(_gTable + OffCandidateType).ToString() : "?"));
                if (_msLayout == 1)
                    for (int k = 0; k < 7; k++)
                    {
                        int b = _gTable + OffSlots + 1 + k * 5;
                        int cmd = G(b), thread = G(b + 4);
                        string mission = cmd >= 0 && cmd <= 4000 ? G(_gTable + OffCommandData + 4 * cmd).ToString() : "-";
                        sb.AppendLine("slot " + k + ": cmd " + cmd + " bits 0x" + G(b + 1).ToString("X") + " thread " + thread
                            + (thread != 0 && Function.Call<bool>(MS.IS_THREAD_ACTIVE, thread) ? " active" : "") + " mission " + mission);
                    }
                var names = new List<string>();
                Function.Call(MS.SCRIPT_THREAD_ITERATOR_RESET);
                for (int i = 0; i < 400; i++)
                {
                    int id = Function.Call<int>(MS.SCRIPT_THREAD_ITERATOR_GET_NEXT_THREAD_ID);
                    if (id == 0) break;
                    names.Add(Function.Call<string>(MS.GET_NAME_OF_SCRIPT_WITH_THIS_ID, id) ?? "?");
                }
                sb.AppendLine("running scripts: " + string.Join(", ", names.ToArray()));
                sb.AppendLine();
                File.AppendAllText(Path.Combine(MissionDir(), "missions-debug.txt"), sb.ToString(), Encoding.UTF8);
            }
            catch (Exception ex) { LogError("missions-debug", ex); }
        }

        private void SetSkipOnFirstFail(bool on)
        {
            if (on && !MissionsReady(true)) { Notify("~r~Mission skip isn't available on this game version~s~ (" + _msLayoutWhy + ")."); return; }
            if (on && !_savesBackedUp && BackUpSavesOnce() < 0) { Notify("~r~Your story saves couldn't be backed up~s~, so mission skip stays off."); return; }
            _skipOnFirstFail = on;
            if (!on && _skipRun == SkipRun.Off) RestoreCounters(true);
            Notify(on ? "Mission skip: ~g~ON~s~ - the first fail in a mission offers ~y~Skip~s~."
                      : "Mission skip: ~r~OFF~s~ - Skip comes after three fails, as normal.");
        }

        // fail counters the mod raised, with the value they had (put back when the mission is over or the option goes off)
        private readonly Dictionary<int, int> _forced = new Dictionary<int, int>();
        private bool _iniSkipWarned;

        /// <summary>Raises a mission's "fails without progress" counter to 2, after a save backup; false if not allowed.</summary>
        private bool ForceCounter(int key)
        {
            int i = KeyFailIndex(key);
            int v = G(i);
            if (v >= 2) return true;
            if (!_savesBackedUp && BackUpSavesOnce() < 0)
            {
                _skipOnFirstFail = false;
                Notify("~r~Your story saves couldn't be backed up~s~, so mission skip was turned off.");
                return false;
            }
            if (!_forced.ContainsKey(i)) _forced[i] = v;
            GSet(i, 2);
            return true;
        }

        /// <summary>Puts raised counters back: at once (all), or once no mission runs and the fail screen is idle.</summary>
        private void RestoreCounters(bool all)
        {
            if (_forced.Count == 0 || _msLayout != 1) return;
            if (!all && (!_gRelative || Function.Call<bool>(EN.GET_MISSION_FLAG) || G(_gTable + OffReplayState) != ReplayIdle)) return;
            foreach (var kv in _forced) if (G(kv.Key) >= 2) GSet(kv.Key, kv.Value);
            _forced.Clear();
        }

        /// <summary>Every frame: keeps the running mission's fail counter at 2, so its next fail offers Skip.</summary>
        private void UpdateMissions(int now)
        {
            if (now >= _nextMissionLook)
            {
                _nextMissionLook = now + 500;
                _curMission = (_skipOnFirstFail || _skipRun != SkipRun.Off) ? RunningMission() : -1;
                if (_skipOnFirstFail && _msLayout == -1 && !_iniSkipWarned)
                {
                    // turned on in the ini, but this game version doesn't match: say so once and show it off
                    _iniSkipWarned = true;
                    _skipOnFirstFail = false;
                    Notify("~r~Mission skip isn't available on this game version~s~ (" + _msLayoutWhy + ").");
                }
                if (_skipRun == SkipRun.Off) RestoreCounters(false);
            }
            if (_skipOnFirstFail && _curMission >= 0 && KeyCanSkip(_curMission)) ForceCounter(_curMission);
            UpdateSkipRun(Environment.TickCount);   // real time: the fail screen pauses the game and its clock
        }

        /// <summary>The mission's name as the game shows it in Replay Mission (its own text, in the game's language).</summary>
        private string MissionTitle(int m)
        {
            if (m < 0 || m >= MissionCount) return "";
            if (_mTitle[m] != null) return _mTitle[m];
            string title = _mScript[m] ?? ("mission " + m);
            string code = _mLabel[m];
            if (!string.IsNullOrEmpty(code))
            {
                // the pause menu's labels: M_ + code (M_JH2A for the Jewel Store Job), and the three prepC parts end in A
                string label = (m >= 80 && m <= 82) ? code + "A" : "M_" + code + (m == 90 ? "A" : "");
                title = LabelText(label) ?? title;
            }
            _mTitle[m] = title;
            return title;
        }

        /// <summary>A game text label's text in the game's language, or null.</summary>
        private static string LabelText(string label)
        {
            try
            {
                if (!Function.Call<bool>(MS.DOES_TEXT_LABEL_EXIST, label)) return null;
                string t = Function.Call<string>(MS.GET_FILENAME_FOR_AUDIO_CONVERSATION, label);
                return string.IsNullOrEmpty(t) || t == "NULL" ? null : t;
            }
            catch { return null; }
        }

        private int _statusMission = -1, _statusAt;

        private string MissionStatusText()
        {
            if (_msLayout == -1) return "~c~not available";
            if (_skipRun != SkipRun.Off) return "~y~skipping... (Enter: stop)";
            int now = Game.GameTime;
            if (now >= _statusAt)
            {
                _statusAt = now + 500;
                _statusMission = _curMission >= 0 ? _curMission : RunningMission();
            }
            int m = _statusMission;
            if (m < 0) return "~c~no mission";
            return KeyTitle(m) + (KeyCanSkip(m) ? "" : " ~r~(no skip)");
        }

        // ------------------------------------------------------------ save backup

        /// <summary>Copies the story save files once per session, before the first change. Returns the number of files
        /// copied, 0 when there is nothing to copy (or it was done already this session), -1 when the copy failed.
        /// Keeps the very first backup (from before the mod changed anything) and the newest 4.</summary>
        private int BackUpSavesOnce()
        {
            if (_savesBackedUp) return 0;
            string partial = null;
            try
            {
                string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                bool enhanced = Process.GetCurrentProcess().ProcessName.IndexOf("Enhanced", StringComparison.OrdinalIgnoreCase) >= 0;
                string profiles = Path.Combine(docs, "Rockstar Games", enhanced ? "GTAV Enhanced" : "GTA V", "Profiles");
                if (!Directory.Exists(profiles)) { _savesBackedUp = true; return 0; }
                string backups = Path.Combine(MissionDir(), "save-backup");
                Directory.CreateDirectory(backups);
                foreach (string d in Directory.GetDirectories(backups, "*.partial")) { try { Directory.Delete(d, true); } catch { } }
                string dest = Path.Combine(backups, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"));
                partial = dest + ".partial";
                int copied = 0;
                foreach (string dir in Directory.GetDirectories(profiles))
                    foreach (string file in Directory.GetFiles(dir, "SGTA5*"))
                    {
                        string to = Path.Combine(partial, Path.GetFileName(dir));
                        Directory.CreateDirectory(to);
                        File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
                        copied++;
                    }
                if (copied == 0) { if (Directory.Exists(partial)) Directory.Delete(partial, true); _savesBackedUp = true; return 0; }
                Directory.Move(partial, dest);
                partial = null;
                _savesBackedUp = true;
                var old = new List<string>(Directory.GetDirectories(backups));
                old.RemoveAll(d => d.EndsWith(".partial", StringComparison.OrdinalIgnoreCase));
                old.Sort(StringComparer.Ordinal);
                for (int i = 1; i < old.Count - 4; i++) { try { Directory.Delete(old[i], true); } catch { } }
                Notify("~c~Your story saves were backed up (" + copied + " files) to Documents\\KhmerVoice\\save-backup.");
                return copied;
            }
            catch (Exception ex)
            {
                LogError("save-backup", ex);
                MissionLog("save backup failed: " + ex);
                if (partial != null) { try { if (Directory.Exists(partial)) Directory.Delete(partial, true); } catch { } }
                return -1;
            }
        }

        // ------------------------------------------------------------ skip now / skip whole mission

        private enum SkipRun { Off, Fail, WaitScreen, PressSkip, Confirm, WaitRestart, WaitPass }
        private SkipRun _skipRun;
        private bool _skipWhole, _skipRcDone, _skipHadGod, _skipMenuWarned;
        private int _skipMission = -1, _skipSince, _skipNextPress, _skipPresses, _skipParts, _skipPassTimer, _skipGoneSince;

        // The fail screen (replay_controller) reads its buttons with IS_CONTROL_JUST_PRESSED on the frontend group.
        private const int FrontendGroup = 2, InputSkip = 203 /* INPUT_FRONTEND_X */, InputConfirm = 201 /* INPUT_FRONTEND_ACCEPT */;
        private const int OffLastPassedMission = -12647, OffLastPassedTime = -12646;   // set by a mission when it passes
        // States of the fail screen (replay_controller's Global_102511): 0 intro, 1 menu, 2 menu with checkpoints,
        // 3 / 4 restart / exit confirm, 5 skip confirm, 7 restarting, 9 / 10 the mission reads its restart checkpoint, 13 idle.
        private const int ReplayMenu = 1, ReplayMenuCheckpoints = 2, ReplayConfirmSkip = 5, ReplayRestarting = 7, ReplayRestart9 = 9, ReplayRestart10 = 10, ReplayIdle = 13;

        private string SkipRunText()
        {
            switch (_skipRun)
            {
                case SkipRun.Off: return _msLayout == -1 ? "~c~not available" : "";
                case SkipRun.WaitPass: return "~y~finishing... (Enter: stop)";
                default: return "~y~skipping" + (_skipParts > 0 ? " (part " + (_skipParts + 1) + ")" : "") + "... (Enter: stop)";
            }
        }

        /// <summary>Fails the running story mission on purpose and presses the game's own Skip on the fail screen:
        /// once (this part), or again after every restart until the mission is passed (whole mission).</summary>
        private void StartSkip(bool whole)
        {
            if (_skipRun != SkipRun.Off) { StopSkip("~c~Skip stopped."); return; }
            if (!MissionsReady(true)) { Notify("~r~Mission skip isn't available on this game version~s~ (" + _msLayoutWhy + ")."); return; }
            if (!_gRelative) { Notify("~r~Skip now isn't available on this game version.~s~ Turn on ~y~Skip on first fail~s~ instead."); return; }
            int m = RunningMission(true);
            if (m < 0)
            {
                WriteSkipDebug("Skip: no mission found");
                Notify(Function.Call<bool>(EN.GET_MISSION_FLAG) ? "~r~This mission wasn't recognised.~s~ (details in Documents\\KhmerVoice\\missions-debug.txt)" : "Start a mission first.");
                return;
            }
            if (!KeyCanSkip(m)) { Notify("~r~" + KeyTitle(m) + "~s~ can't be skipped - the game never offers Skip in it."); return; }
            if (!IsRc(m) && m == PrologueId(m) && G(_gTable + OffCheckpoint) < 1) { Notify("The first part of the prologue can't be skipped."); return; }
            if (!_savesBackedUp && BackUpSavesOnce() < 0) { Notify("~r~Your story saves couldn't be backed up~s~, so nothing was skipped."); return; }
            _menuOpen = false;
            _skipMenuWarned = false;
            _skipHadGod = _godMode;
            _skipWhole = whole;
            _skipMission = m;
            _skipParts = 0;
            _skipPassTimer = G(_gTable + OffLastPassedTime);
            _skipRcDone = IsRc(m) && RcDone(m - RcBase);
            BeginFail();
            Notify("~y~Skipping " + (whole ? "the whole mission" : "this part") + ":~s~ " + KeyTitle(m) + ". Your character fails on purpose, then the game's Skip is chosen (no gold medal for this mission"
                   + (_skipHadGod ? "; god mode is paused" : "") + ").");
        }

        private int PrologueId(int m) { return string.Equals(_mScript[m], "prologue1", StringComparison.OrdinalIgnoreCase) ? m : -2; }

        private void BeginFail()
        {
            _skipRun = SkipRun.Fail;
            _skipSince = Environment.TickCount;
        }

        private void StopSkip(string why)
        {
            _skipRun = SkipRun.Off;
            _skipMission = -1;
            if (!_skipOnFirstFail) RestoreCounters(false);
            if (_skipHadGod && !_godMode)
            {
                Ped p = PlayerPed();
                if (PedExists(p) && !p.IsDead) SetGodMode(true);
            }
            _skipHadGod = false;
            if (why != null) Notify(why);
        }

        /// <summary>Every frame while a skip runs.</summary>
        private void UpdateSkipRun(int now)
        {
            if (_skipRun == SkipRun.Off) return;
            int m = _skipMission;
            int replayState = G(_gTable + OffReplayState);
            bool running = KeyRunning(m);
            // Skip is decided when the fail is handled, from the counter: keep it at 2 until then
            if (running && (_skipRun == SkipRun.Fail || _skipRun == SkipRun.WaitScreen) && !ForceCounter(m)) { StopSkip(null); return; }
            if (_menuOpen && (_skipRun == SkipRun.WaitScreen || _skipRun == SkipRun.PressSkip || _skipRun == SkipRun.Confirm))
            {
                // Enter or Backspace meant for the menu would reach the fail screen (Retry / Exit): keep the menu shut
                _menuOpen = false;
                if (!_skipMenuWarned) { _skipMenuWarned = true; Notify("~c~Skipping - the menu stays closed until the fail screen is done."); }
            }
            if (IsRc(m) ? !_skipRcDone && RcDone(m - RcBase)
                        : G(_gTable + OffLastPassedMission) == m && G(_gTable + OffLastPassedTime) != _skipPassTimer)
            {
                StopSkip("~g~Mission passed:~s~ " + KeyTitle(m) + ".");
                return;
            }

            switch (_skipRun)
            {
                case SkipRun.Fail:
                {
                    // wait for normal play: the player can die and the mission notices
                    if (!running) { if (now - _skipSince > 15000) StopSkip("~r~The mission isn't running any more.~s~ Skip stopped."); return; }
                    Ped p = PlayerPed();
                    if (!PedExists(p) || Function.Call<bool>(MS.IS_CUTSCENE_PLAYING) || Function.Call<bool>(MS.IS_SCREEN_FADED_OUT)
                        || Function.Call<bool>(MS.IS_PLAYER_SWITCH_IN_PROGRESS))
                    {
                        _skipSince = now;   // cutscenes and fades can be long: wait for them
                        return;
                    }
                    if (!Function.Call<bool>(MS.IS_PLAYER_CONTROL_ON, PlayerId()))
                    {
                        if (now - _skipSince > 60000) StopSkip("~r~The mission didn't give control back.~s~ Skip stopped.");
                        return;
                    }
                    if (_godMode) SetGodMode(false);   // the mod's god mode would keep the player alive (put back when the skip ends)
                    Function.Call(CM.SET_PLAYER_INVINCIBLE, PlayerId(), false);
                    Function.Call(CM.SET_ENTITY_HEALTH, p.Handle, 0, 0, 0);
                    _skipRun = SkipRun.WaitScreen;
                    _skipSince = now;
                    return;
                }
                case SkipRun.WaitScreen:
                    // the mission ends with a fail; the fail screen shows its intro (state 0), then its menu (1, or 2
                    // with checkpoints), where Skip is on offer when the game set the skip flag
                    if (replayState == ReplayMenu || replayState == ReplayMenuCheckpoints)
                    {
                        if (G(_gTable + OffSkipOffered) != 1)
                        {
                            if (now - _skipSince > 30000) StopSkip("~r~The game doesn't offer Skip here.~s~ Retry or exit on the fail screen.");
                            return;
                        }
                        _skipRun = SkipRun.PressSkip;
                        _skipNextPress = now + 600;
                        _skipPresses = 0;
                        return;
                    }
                    if (now - _skipSince > 30000)
                    {
                        Ped p = PlayerPed();
                        StopSkip(PedExists(p) && !p.IsDead && running
                            ? "~r~The mission couldn't be failed right now.~s~ Try again in a moment."
                            : "~r~The fail screen didn't come up as expected.~s~ Choose Skip yourself if it's offered.");
                    }
                    return;
                case SkipRun.PressSkip:
                    // X on the fail screen menu opens "Are you sure you want to skip?" (state 5)
                    if (replayState == ReplayConfirmSkip) { _skipRun = SkipRun.Confirm; _skipNextPress = now + 400; _skipPresses = 0; return; }
                    if (G(_gTable + OffSkipAccepted) == 1) { AfterSkipAccepted(now); return; }
                    if (replayState != ReplayMenu && replayState != ReplayMenuCheckpoints) { if (now - _skipNextPress > 15000) StopSkip("~r~The fail screen changed.~s~ Skip stopped."); return; }
                    if (now - _skipNextPress < 0) return;
                    if (_skipPresses >= 6) { StopSkip("~r~Skip couldn't be pressed.~s~ Press the ~y~Skip~s~ button on the fail screen yourself."); return; }
                    Function.Call(MS.SET_CONTROL_VALUE_NEXT_FRAME, FrontendGroup, InputSkip, 1f);
                    _skipPresses++;
                    _skipNextPress = now + 800;
                    return;
                case SkipRun.Confirm:
                    // Enter only on the confirm screen, so it can never mean Retry
                    if (G(_gTable + OffSkipAccepted) == 1) { AfterSkipAccepted(now); return; }
                    if (replayState != ReplayConfirmSkip)
                    {
                        if (replayState == ReplayMenu || replayState == ReplayMenuCheckpoints) StopSkip("~c~Skip cancelled on the fail screen.");
                        else if (replayState == ReplayRestarting || replayState == ReplayRestart9 || replayState == ReplayRestart10) AfterSkipAccepted(now);
                        return;
                    }
                    if (now - _skipNextPress < 0) return;
                    if (_skipPresses >= 6) { StopSkip("~r~Skip couldn't be confirmed.~s~ Press ~y~Enter~s~ on the fail screen yourself."); return; }
                    Function.Call(MS.SET_CONTROL_VALUE_NEXT_FRAME, FrontendGroup, InputConfirm, 1f);
                    _skipPresses++;
                    _skipNextPress = now + 800;
                    return;
                case SkipRun.WaitRestart:
                    // the mission restarts at its next checkpoint (or runs its ending after the last one)
                    if (running && replayState != ReplayRestarting && Function.Call<bool>(MS.IS_PLAYER_CONTROL_ON, PlayerId()) && !Function.Call<bool>(MS.IS_SCREEN_FADED_OUT)
                        && !Function.Call<bool>(MS.IS_CUTSCENE_PLAYING) && now - _skipSince > 4000)
                    {
                        _skipParts++;
                        if (!_skipWhole) { StopSkip("~g~Part skipped.~s~ " + KeyTitle(m) + " goes on from the next checkpoint."); return; }
                        if (_skipParts >= 25) { StopSkip("~r~Skip stopped after 25 parts.~s~"); return; }
                        BeginFail();
                        return;
                    }
                    // after the last part the mission runs its own ending and stops: no fail screen, the player is fine
                    bool screenUp = (replayState >= ReplayMenu && replayState <= ReplayConfirmSkip) || replayState == ReplayRestarting;
                    Ped me = PlayerPed();
                    if (!running && !screenUp && PedExists(me) && !me.IsDead && !Function.Call<bool>(MS.IS_SCREEN_FADED_OUT)
                        && !Function.Call<bool>(EN.GET_MISSION_FLAG))
                    {
                        if (_skipGoneSince == 0) _skipGoneSince = now;
                        else if (now - _skipGoneSince > 6000) { StopSkip("~g~Mission finished:~s~ " + KeyTitle(m) + "."); return; }
                    }
                    else _skipGoneSince = 0;
                    if (Function.Call<bool>(MS.IS_SCREEN_FADED_OUT) || (running && Function.Call<bool>(MS.IS_CUTSCENE_PLAYING)) || replayState == ReplayRestarting)
                        _skipSince = now;   // loading the next part, or its cutscene
                    if (now - _skipSince > 120000) StopSkip("~r~Skip stopped (timed out).~s~ Use Skip whole mission again if needed.");
                    return;
                case SkipRun.WaitPass:
                    return;
            }
        }

        private void AfterSkipAccepted(int now)
        {
            _skipRun = SkipRun.WaitRestart;
            _skipSince = now;
            _skipGoneSince = 0;
        }

        // ------------------------------------------------------------ play any mission (the game's mission replay)

        private int _replayPick, _replayConfirm = -1, _replayConfirmAt;

        private bool ScriptRunning(string name)
        {
            return Function.Call<int>(MS.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, HashKey(name)) > 0;
        }

        private bool CanReplay(int m)
        {
            return m >= 0 && m < MissionCount && !string.IsNullOrEmpty(_mScript[m]) && (_mBits[m] & (BitNoReplay | BitNotReplayable)) == 0;
        }

        private void StepReplayPick(int dir)
        {
            if (!MissionsReady(true)) return;
            _replayConfirm = -1;
            int m = _replayPick;
            for (int i = 0; i < MissionCount; i++)
            {
                m = (m + (dir < 0 ? MissionCount - 1 : 1)) % MissionCount;
                if (CanReplay(m)) { _replayPick = m; return; }
            }
        }

        private string ReplayPickText()
        {
            if (_msLayout == -1) return "~c~not available";
            if (_msLayout == 0) return "< Left/Right or Enter to look >";
            if (!_gRelative) return "~c~not on this game version";
            if (!CanReplay(_replayPick)) StepReplayPick(1);
            int m = _replayPick;
            return "< " + MissionTitle(m) + (MissionCompleted(m) ? " ~g~(done)~s~" : " ~c~(not played)~s~") + " >";
        }

        /// <summary>Asks the game to replay the picked mission, as the pause menu's Replay Mission does.</summary>
        private void RequestReplay()
        {
            if (_thief) { Notify("Turn off ~o~thief mode~s~ first."); return; }
            bool firstLook = _msLayout != 1;
            if (!MissionsReady(true)) { Notify("~r~Play any mission isn't available on this game version~s~ (" + _msLayoutWhy + ")."); return; }
            if (!_gRelative) { Notify("~r~Play any mission isn't available on this game version."); return; }
            if (firstLook || !CanReplay(_replayPick))
            {
                // the first Enter only shows the list: never start a mission the player hasn't seen picked
                if (!CanReplay(_replayPick)) StepReplayPick(1);
                Notify("Pick a mission with ~y~Left/Right~s~, then press ~y~Enter~s~.");
                return;
            }
            int m = _replayPick;
            Ped p = PlayerPed();
            string why = null;
            if (Function.Call<bool>(EN.GET_MISSION_FLAG)) why = "Finish or quit the mission you're on first.";
            else if (PedExists(p) && Function.Call<bool>(MS.IS_PED_IN_ANY_VEHICLE, p.Handle, false)) why = "Get out of the vehicle first.";
            else if (OnDuty) why = "Go off police duty first.";
            else if (_skipRun != SkipRun.Off) why = "Wait for the mission skip to finish.";
            else if (!PedExists(p) || p.IsDead || !Function.Call<bool>(MS.IS_PLAYER_PLAYING, PlayerId())
                     || Function.Call<bool>(MS.IS_PLAYER_BEING_ARRESTED, PlayerId(), true) || Function.Call<bool>(MS.GET_IS_LOADING_SCREEN_ACTIVE)
                     || Function.Call<bool>(MS.IS_SCREEN_FADED_OUT) || Function.Call<bool>(MS.IS_SCREEN_FADING_OUT)
                     || !Function.Call<bool>(MS.IS_PLAYER_CONTROL_ON, PlayerId()))   // shops, the barber chair, scenes
                why = "Try again in a moment.";
            else if (Function.Call<int>(EN.GET_PLAYER_WANTED_LEVEL, PlayerId()) > 0) why = "Lose the police first.";
            else if (Function.Call<bool>(MS.IS_AUTO_SAVE_IN_PROGRESS) || Function.Call<bool>(MS.IS_CUTSCENE_PLAYING)
                     || Function.Call<bool>(MS.IS_PLAYER_SWITCH_IN_PROGRESS)) why = "Try again in a moment.";
            else if (G(_gFlow) != 1) why = "The story isn't running right now (a replay may already be on).";
            else if (ScriptRunning("mission_repeat_controller") || (G(_gTable + OffReplayRequest + 2) & ((1 << 0) | (1 << 8) | (1 << 9))) != 0)
                why = "A mission replay is already starting.";
            // the pause menu's own blocks (pausemenu_sp_repeat func_8): results screen, mission stats, Creator, Director Mode
            else if (G(_gTable + OffReplayRequest + OffResultsScreen) == 1 || ScriptRunning("mission_stat_watcher")) why = "Try again in a moment.";
            else if (ScriptRunning("creator") || ScriptRunning("director_mode")) why = "Close the Creator or Director Mode first.";
            else if (ScriptRunning("player_timetable_scene") || ScriptRunning("benchmark") || G(_gTable + OffReplayState) != ReplayIdle)
                why = "Try again in a moment.";
            // on the Enhanced 1158.13 layout: no mission candidate (activity) and no heist planning board (pausemenu func_8)
            else if (_gTable == 93274 && (G(_gTable + OffCandidateType) != 15 || G(_gTable + OffHeistBoard) != 0)) why = "Finish what you're doing first.";
            if (why != null) { Notify(why); return; }

            // always a second Enter on the same mission; a mission never played starts in a story reset to the beginning
            int real = Environment.TickCount;
            if (!(_replayConfirm == m && real - _replayConfirmAt < 6000))
            {
                _replayConfirm = m;
                _replayConfirmAt = real;
                if (MissionCompleted(m))
                    Notify("Replay ~y~" + MissionTitle(m) + "~s~? The game saves first and puts your progress back afterwards. ~y~Press Enter again~s~ to start it.");
                else
                    Notify("~o~" + MissionTitle(m) + " isn't played yet.~s~ For this replay the story starts as new, so it may not work and could hang on a black screen (then restart the game - your saves are backed up). ~y~Press Enter again~s~ to start it.");
                return;
            }
            _replayConfirm = -1;

            if (!_savesBackedUp && BackUpSavesOnce() < 0) { Notify("~r~Your story saves couldn't be backed up~s~, so the replay wasn't started."); return; }
            // the same steps as the pause menu's Replay Mission confirm (pausemenu_sp_repeat)
            int r = _gTable + OffReplayRequest;
            for (int i = 0; i < 3; i++) GSet(r + OffReplayVelocity + i, 0);   // no vehicle speed to give back afterwards
            GSet(r, m);
            GSet(r + 1, 1);                         // 1 = story mission
            GlobalVariable.Get(r + 2).SetBit(0);    // the game's main script starts mission_repeat_controller
            Function.Call(MS.DO_SCREEN_FADE_OUT, 0);
            Function.Call(MS.REPLAY_CONTROL_SHUTDOWN);
            Function.Call(CM.SET_ENTITY_INVINCIBLE, p.Handle, true, false);
            _menuOpen = false;
            Notify("~y~Replay:~s~ " + MissionTitle(m) + ". The game saves first and puts your progress back when the replay ends.");
        }

        private void BackUpSavesNow()
        {
            _savesBackedUp = false;
            int n = BackUpSavesOnce();
            if (n == 0) Notify("~r~No story saves were found to back up.");
            else if (n < 0) Notify("~r~The story saves couldn't be copied~s~ (see Documents\\KhmerVoice\\missions-debug.txt).");
        }
    }
}
