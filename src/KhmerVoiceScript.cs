// KhmerVoice - makes pedestrians in GTA V story mode speak Khmer.
// Requires ScriptHookV + ScriptHookVDotNet v3. Single player only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using GTA;
using GTA.Native;

namespace KhmerVoice
{
    internal sealed class Phrase
    {
        public string Category;
        public int Index;      // 1-based within its category; matches <category>_<index>.mp3
        public string Khmer;
        public string Roman;
        public string English;
    }

    /// <summary>Natives called by raw hash so the build works with any SHVDN v3 release.</summary>
    internal static class N
    {
        public const Hash STOP_PED_SPEAKING = (Hash)0x9D64D7405520E3D3;
        public const Hash STOP_CURRENT_PLAYING_AMBIENT_SPEECH = (Hash)0xB8BEC0CA6F0EDB0F;
        public const Hash DISABLE_PED_PAIN_AUDIO = (Hash)0xA9A41C1E940FB0E8;
        public const Hash IS_PLAYER_FREE_AIMING_AT_ENTITY = (Hash)0x3C06B5C839B38F7B;
        public const Hash IS_PLAYER_TARGETTING_ENTITY = (Hash)0x7912F7FC4F6264B6;
        public const Hash IS_PED_FLEEING = (Hash)0xBBCCE00B381F8482;
        public const Hash PLAY_FACIAL_ANIM = (Hash)0xE1E65CA8AC9C00ED;
        public const Hash REQUEST_ANIM_DICT = (Hash)0xD3BD40951412FEF6;
        public const Hash HAS_ANIM_DICT_LOADED = (Hash)0xD031A9162D01088C;
        // Used instead of Game.Player.Character / Ped.CurrentVehicle, which read game
        // memory by pattern in ScriptHookVDotNet Enhanced and can crash on a newer game build.
        public const Hash PLAYER_PED_ID = (Hash)0xD80958FC74E988A6;
        public const Hash PLAYER_ID = (Hash)0x4F8644AF03D0E0D6;
        public const Hash GET_VEHICLE_PED_IS_IN = (Hash)0x9A9112A0FE9A4713;
        // Ped.Exists()/Vehicle.Exists() also read memory in SHVDN Enhanced; check with natives instead.
        public const Hash DOES_ENTITY_EXIST = (Hash)0x7239B21A38F536BA;
        public const Hash IS_ENTITY_A_PED = (Hash)0x524AC5ECEA15343E;
        public const Hash IS_ENTITY_A_VEHICLE = (Hash)0x6AC7003FA6E5575E;
        // Native fallback for World.GetNearbyPeds (which scans the ped pool by memory pattern).
        public const Hash GET_PED_NEARBY_PEDS = (Hash)0x23F8F5FC7E8C4A6B;
        public const Hash GET_PED_INDEX_FROM_ENTITY_INDEX = (Hash)0x04A2A40C73395041;
    }

    public partial class KhmerVoiceScript : Script
    {
        private const string TalkDict = "mp_facial";
        private const string TalkAnim = "mic_chatter";
        private const string IdleDictMale = "facials@gen_male@base";
        private const string IdleDictFemale = "facials@gen_female@base";
        private const string IdleAnim = "mood_normal_1";

        // ---- settings (KhmerVoice.ini) ----
        private Keys _talkKey = Keys.T;
        private Keys _toggleKey = Keys.F9;
        private bool _enabled = true;
        private int _masterVolume = 900;          // 0..1000
        private float _hearDistance = 30f;
        private float _ambientRadius = 20f;
        private int _ambientIntervalMs = 7000;
        private int _ambientChance = 60;           // percent
        private bool _muteOriginal = true;
        private bool _npcVoices = true;            // pedestrians speak Khmer (chatter, reactions, replies)
        private bool _lipSync = true;
        private bool _playerSpeaks = true;
        private string _playerVoice = "male_a";
        private string _subtitles = "both";        // off | roman | english | both

        // ---- data ----
        private readonly string _root;
        private readonly Dictionary<string, List<Phrase>> _phrases = new Dictionary<string, List<Phrase>>();
        private readonly List<string> _maleVoices = new List<string>();
        private readonly List<string> _femaleVoices = new List<string>();
        private readonly Random _rng = new Random();
        private AudioEngine _audio;

        // ---- runtime state (game thread) ----
        private readonly Ped[] _chanPed = new Ped[AudioEngine.ChannelCount];
        private readonly int[] _chanVol = new int[AudioEngine.ChannelCount];
        private readonly Dictionary<int, int> _nextAllowed = new Dictionary<int, int>(); // ped handle -> game time
        private readonly Dictionary<int, int> _lastHealth = new Dictionary<int, int>();
        private readonly HashSet<int> _muted = new HashSet<int>();
        private readonly List<KeyValuePair<int, Action>> _delayed = new List<KeyValuePair<int, Action>>();
        private int _nextScan, _nextAmbient, _nextVolume, _nextMuteReset;
        private bool _wasPaused;
        private Phrase _lastPhrase;
        private int _lastTalkPed, _lastTalkTime = int.MinValue / 2;
        private const int MaxNearby = 64;
        private IntPtr _nearBuf;               // script-array buffer for GET_PED_NEARBY_PEDS
        private readonly HashSet<Keys> _heldKeys = new HashSet<Keys>();

        public KhmerVoiceScript()
        {
            _root = Path.Combine(BaseDirectory, "KhmerVoice");
            // A broken file must not stop the script from starting; log it instead.
            try { LoadSettings(); } catch (Exception ex) { LogError("settings", ex); }
            try { LoadPhrases(); } catch (Exception ex) { LogError("phrases", ex); }
            try { FindVoices(); } catch (Exception ex) { LogError("voices", ex); }
            _audio = new AudioEngine();
            _nearBuf = Marshal.AllocHGlobal(8 * (MaxNearby + 1));
            _handleBuf = Marshal.AllocHGlobal(8);

            Interval = 0;
            Tick += OnTick;
            KeyDown += OnKeyDown;
            KeyUp += (s, e) => _heldKeys.Remove(e.KeyCode);
            Aborted += (s, e) =>
            {
                if (_audio != null) { _audio.StopAll(); _audio.Dispose(); _audio = null; }
                try { EndDutyNow(); } catch { }        // off duty: the story character, outfit and weapons come back
                try { EndThiefNow(); } catch { }       // thief mode: blips, tellers, cars, the vault door, a burglary fade
                try { EndPhoneNow(); } catch { }       // a Khmer phone call of the mod's is hung up
                try { ReleaseAllUnits(); } catch { }   // hand emergency units back to the game
                try { ResetCheats(); } catch { }       // god mode, slow motion, weather... back to normal
                try { if (_udp != null) { _udp.Close(); _udp = null; } } catch { }
                if (_nearBuf != IntPtr.Zero) { Marshal.FreeHGlobal(_nearBuf); _nearBuf = IntPtr.Zero; }
                if (_handleBuf != IntPtr.Zero) { Marshal.FreeHGlobal(_handleBuf); _handleBuf = IntPtr.Zero; }
            };

            RequestDict(TalkDict);
            RequestDict(IdleDictMale);
            RequestDict(IdleDictFemale);
        }

        // ------------------------------------------------------------ loading

        private void LoadSettings()
        {
            ScriptSettings s = Settings;
            if (s == null) return;
            _talkKey = ReadKey(s, "Controls", "TalkKey", _talkKey);
            _toggleKey = ReadKey(s, "Controls", "ToggleKey", _toggleKey);
            _enabled = s.GetValue("General", "Enabled", _enabled);
            _masterVolume = s.GetValue("General", "Volume", _masterVolume);
            _hearDistance = s.GetValue("General", "HearDistance", _hearDistance);
            _muteOriginal = s.GetValue("General", "MuteOriginalVoices", _muteOriginal);
            _npcVoices = s.GetValue("General", "NpcVoices", _npcVoices);
            _lipSync = s.GetValue("General", "LipSync", _lipSync);
            _subtitles = (s.GetValue("General", "Subtitles", _subtitles) ?? "both").Trim().ToLowerInvariant();
            _ambientRadius = s.GetValue("Ambient", "Radius", _ambientRadius);
            _ambientIntervalMs = s.GetValue("Ambient", "IntervalMs", _ambientIntervalMs);
            _ambientChance = s.GetValue("Ambient", "ChancePercent", _ambientChance);
            _playerSpeaks = s.GetValue("Player", "PlayerSpeaks", _playerSpeaks);
            LoadSeatbeltSettings(s);
            LoadSpeedometerSettings(s);
            _playerVoice = s.GetValue("Player", "PlayerVoice", _playerVoice);
            LoadEmergencySettings(s);
            LoadDutySettings(s);
            LoadThiefSettings(s);
            LoadPoliceMenuSettings(s);
            LoadMissionSettings(s);
            LoadPhoneSettings(s);
            LoadKhmerTextSettings(s);
            LoadMenuSettings(s);
            LoadThiefMenuSettings(s);   // after the other keys: it checks it isn't taken
            LoadLiveSettings(s);
        }

        private static Keys ReadKey(ScriptSettings s, string section, string name, Keys fallback)
        {
            string raw = s.GetValue(section, name, fallback.ToString());
            Keys k;
            return Enum.TryParse(raw, true, out k) ? k : fallback;
        }

        private void LoadPhrases()
        {
            string file = Path.Combine(_root, "phrases.tsv");
            if (!File.Exists(file)) return;
            var lines = new List<string>();
            // FileShare.ReadWrite: still readable while an editor has the file open.
            using (var reader = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite), Encoding.UTF8))
            {
                string l;
                while ((l = reader.ReadLine()) != null) lines.Add(l);
            }
            foreach (string line in lines)
            {
                if (line.Length == 0 || line[0] == '#') continue;
                string[] p = line.Split('\t');
                if (p.Length < 2) continue;
                string cat = p[0].Trim().ToLowerInvariant();
                List<Phrase> list;
                if (!_phrases.TryGetValue(cat, out list)) { list = new List<Phrase>(); _phrases[cat] = list; }
                list.Add(new Phrase
                {
                    Category = cat,
                    Index = list.Count + 1,
                    Khmer = p[1].Trim(),
                    Roman = p.Length > 2 ? p[2].Trim() : "",
                    English = p.Length > 3 ? p[3].Trim() : "",
                });
            }
        }

        private void FindVoices()
        {
            string dir = Path.Combine(_root, "voices");
            if (!Directory.Exists(dir)) return;
            foreach (string d in Directory.GetDirectories(dir).OrderBy(x => x))
            {
                string name = Path.GetFileName(d).ToLowerInvariant();
                if (name.StartsWith("female")) _femaleVoices.Add(d);
                else if (name.StartsWith("male")) _maleVoices.Add(d);
            }
        }

        // ------------------------------------------------------------ input

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            try { HandleKey(e); }
            catch (Exception ex) { LogError("key", ex); }
        }

        private void HandleKey(KeyEventArgs e)
        {
            if (_audio == null) return;
            if (!_heldKeys.Add(e.KeyCode)) return;   // ignore key auto-repeat while held
            if (Game.IsPaused) return;               // keys in GTA's pause menu are not for the mod
            if (e.KeyCode == _toggleKey)
            {
                _enabled = !_enabled;
                if (!_enabled) { _audio.StopAll(); DismissAllUnits(); }
                try { GTA.UI.Notification.Show("KhmerVoice: " + (_enabled ? "~g~ON" : "~r~OFF")); }
                catch (Exception ex) { LogError("notification", ex); }
                return;
            }
            if (HandleMenuKey(e)) return;   // menu works even with voices off
            if (!_enabled) return;
            if (IsEmergencyKey(e.KeyCode))
            {
                if (e.Modifiers == Keys.None) HandleEmergencyKey(e.KeyCode);
                return;
            }
            if (e.KeyCode != _talkKey) return;

            Ped player = PlayerPed();
            if (!PedExists(player)) return;
            Ped target = FindTalkTarget(player);
            if (target == null) return;

            int now = Game.GameTime;
            target.Task.LookAt(player, 4000);
            if (!target.IsInVehicle()) target.Task.TurnTo(player, 1500);

            // Talking to the same person again soon after = saying goodbye.
            bool again = target.Handle == _lastTalkPed && now - _lastTalkTime < 20000;
            _lastTalkPed = target.Handle;
            _lastTalkTime = now;
            string playerLine = again ? "thanks" : "greet";
            string reply;
            if (again) reply = "thanks";
            else
            {
                int roll = _rng.Next(100);
                reply = roll < 55 ? "greet" : (roll < 90 ? "chat" : "thanks");
            }

            if (_playerSpeaks)
            {
                string pv = Path.Combine(Path.Combine(_root, "voices"), _playerVoice);
                int len = Say(player, playerLine, Directory.Exists(pv) ? pv : null, true);
                int delay = Math.Max(900, len + 250);
                _delayed.Add(new KeyValuePair<int, Action>(now + delay, () =>
                {
                    if (_npcVoices && PedExists(target) && target.IsAlive) Say(target, RoleCat(target, reply), null, true);
                }));
            }
            else
            {
                if (_npcVoices) Say(target, RoleCat(target, reply), null, true);
            }
        }

        private Ped FindTalkTarget(Ped player)
        {
            Ped best = null;
            float bestDist = 5f;
            foreach (Ped p in NearbyPeds(player, 5f))
            {
                if (!IsCandidate(p)) continue;
                if (IsAimedAt(p)) return p;
                float d = p.Position.DistanceTo(player.Position);
                if (d < bestDist) { bestDist = d; best = p; }
            }
            return best;
        }

        // ------------------------------------------------------------ tick

        private void OnTick(object sender, EventArgs e)
        {
            try { Update(); }
            catch (Exception ex) { LogError("tick", ex); }
        }

        private void Update()
        {
            if (_audio == null) return;

            bool paused = Game.IsPaused;
            if (paused != _wasPaused)
            {
                if (paused) _audio.PauseAll(); else _audio.ResumeAll();
                _wasPaused = paused;
            }
            if (paused) { _menuOpen = false; _pmOpen = false; _tmOpen = false; if (_hpOpen) CloseHeistPlan(); return; }   // never leave a menu open while it can't be drawn

            int now = Game.GameTime;
            UpdateChannels(now);
            RunDelayed(now);
            UpdateCheats(now);
            try { UpdateSpeedometer(); } catch (Exception ex) { LogError("speedometer", ex); }
            try { UpdateDuty(now); } catch (Exception ex) { LogError("duty", ex); }
            try { UpdateThief(now); } catch (Exception ex) { LogError("thief", ex); }
            try { UpdateMissions(now); } catch (Exception ex) { LogError("missions", ex); }
            try { UpdatePhone(now); } catch (Exception ex) { LogError("phone", ex); }
            try { DrawKhmerText(now); } catch (Exception ex) { LogError("khmer-text", ex); }
            UpdateLive(now);
            if (!_enabled) return;

            Ped player = PlayerPed();
            if (!PedExists(player)) return;

            if (now >= _nextScan)
            {
                _nextScan = now + 250;
                ScanPeds(player, now);
            }

            if (now >= _nextAmbient)
            {
                _nextAmbient = now + _ambientIntervalMs + _rng.Next(-1500, 1500);
                if (_rng.Next(100) < _ambientChance) AmbientLine(player);
            }

            UpdateEmergency(player, now);
        }

        private void RunDelayed(int now)
        {
            for (int i = _delayed.Count - 1; i >= 0; i--)
            {
                if (now < _delayed[i].Key) continue;
                Action a = _delayed[i].Value;
                _delayed.RemoveAt(i);
                try { a(); } catch { }
            }
        }

        private void ScanPeds(Ped player, int now)
        {
            if (now >= _nextMuteReset)
            {
                // Handles get reused by new peds, so re-apply muting from time to time.
                _nextMuteReset = now + 20000;
                _muted.Clear();
                _lastHealth.Clear();
                _nextAllowed.Clear();
            }

            UpdateWanted();

            Entity bumper = player;
            if (player.IsInVehicle())
            {
                Vehicle v = CarOf(player.Handle, false);
                if (VehExists(v)) bumper = v;
            }

            foreach (Ped p in NearbyPeds(player, _hearDistance))
            {
                if (!PedExists(p) || !p.IsHuman || p.IsPlayer) continue;
                int h = p.Handle;

                if (_muteOriginal)
                {
                    Function.Call(N.STOP_CURRENT_PLAYING_AMBIENT_SPEECH, h);
                    if (_muted.Add(h))
                    {
                        Function.Call(N.STOP_PED_SPEAKING, h, true);
                        Function.Call(N.DISABLE_PED_PAIN_AUDIO, h, true);
                    }
                }

                if (p.IsDead)
                {
                    // It was alive at the last scan, so it has just died: maybe call an ambulance/police.
                    if (_lastHealth.Remove(h)) OnPedDied(p);
                    continue;
                }

                int hp = p.Health;
                int oldHp;
                bool hurt = _lastHealth.TryGetValue(h, out oldHp) && hp < oldHp - 2;
                _lastHealth[h] = hp;

                if (!_npcVoices) continue;   // NPC Khmer voices switched off (deaths are still tracked above)

                if (hurt) { Say(p, "pain", null, false, 1200); continue; }
                if (IsSpeaking(p) || !CanSpeak(h, now)) continue;

                // Police mode: while the player is wanted, nearby police shout at them in Khmer.
                if (_emEnabled && _wanted > 0 && now >= _nextPoliceShout && IsCop(p))
                {
                    _nextPoliceShout = now + 2500;
                    Say(p, "police_shout", null, false, 6000);
                    continue;
                }

                if (IsAimedAt(p)) { Say(p, RoleCat(p, "fear"), null, false, 4500); continue; }

                if (bumper != null && p.IsTouching(bumper)) { Say(p, RoleCat(p, "angry"), null, false, 4000); continue; }

                if (Function.Call<bool>(N.IS_PED_FLEEING, h) && _rng.Next(100) < 15)
                    Say(p, RoleCat(p, "fear"), null, false, 7000);
            }
        }

        private void AmbientLine(Ped player)
        {
            if (!_npcVoices) return;
            var list = new List<Ped>();
            foreach (Ped p in NearbyPeds(player, _ambientRadius))
                if (IsCandidate(p) && !IsSpeaking(p) && CanSpeak(p.Handle, Game.GameTime)) list.Add(p);
            if (list.Count == 0) return;
            Ped who = list[_rng.Next(list.Count)];
            Say(who, RoleCat(who, Function.Call<bool>(N.IS_PED_FLEEING, who.Handle) ? "fear" : "chat"), null, false, 15000);
        }

        // ------------------------------------------------------------ speech

        /// <summary>Plays a random line of the category on the ped. Returns clip length in ms (estimate).</summary>
        private int Say(Ped ped, string category, string voiceDir, bool force, int cooldownMs = 3000)
        {
            List<Phrase> list;
            if (!_phrases.TryGetValue(category, out list) || list.Count == 0) return 0;
            Phrase phrase = list[_rng.Next(list.Count)];
            if (list.Count > 1 && phrase == _lastPhrase) phrase = list[(phrase.Index) % list.Count];
            return SayPhrase(ped, phrase, voiceDir, force, cooldownMs);
        }

        /// <summary>Plays one specific phrase on the ped. Returns clip length in ms (estimate).</summary>
        private int SayPhrase(Ped ped, Phrase phrase, string voiceDir, bool force, int cooldownMs)
        {
            if (!PedExists(ped)) return 0;
            if (voiceDir == null) voiceDir = VoiceFor(ped);
            if (voiceDir == null) return 0;
            string clip = phrase.Category + "_" + phrase.Index + ".mp3";
            string file = Path.Combine(voiceDir, clip);
            if (!File.Exists(file))
            {
                // This voice doesn't have the line yet: use another voice of the same gender, then any voice.
                bool female = _femaleVoices.Contains(voiceDir) || (!_maleVoices.Contains(voiceDir) && ped.Gender == Gender.Female);
                file = null;
                foreach (List<string> pool in female ? new[] { _femaleVoices, _maleVoices } : new[] { _maleVoices, _femaleVoices })
                {
                    foreach (string v in pool)
                    {
                        string f = Path.Combine(v, clip);
                        if (File.Exists(f)) { file = f; break; }
                    }
                    if (file != null) break;
                }
                if (file == null) return 0;
            }

            int ch = FreeChannel(force);
            if (ch < 0) return 0;

            if (_chanPed[ch] != null) StopTalking(_chanPed[ch]);
            int vol = VolumeFor(ped);
            _chanPed[ch] = ped;
            _chanVol[ch] = vol;
            _audio.Play(ch, file, vol);
            _lastPhrase = phrase;
            _nextAllowed[ped.Handle] = Game.GameTime + cooldownMs;

            if (_lipSync) StartTalking(ped);
            ShowSubtitle(phrase, ped);
            return EstimateMs(phrase);
        }

        private static int EstimateMs(Phrase p)
        {
            // Rough guess used before MCI reports the real length.
            int words = Math.Max(1, (p.Roman ?? "").Split(' ').Length);
            return 500 + words * 330;
        }

        private int FreeChannel(bool steal)
        {
            for (int i = 0; i < AudioEngine.ChannelCount; i++)
                if (_chanPed[i] == null && _audio.IsFinished(i)) return i;
            if (!steal) return -1;
            // Steal the quietest channel (the farthest speaker).
            int best = -1, bestVol = int.MaxValue;
            for (int i = 0; i < AudioEngine.ChannelCount; i++)
                if (_chanVol[i] < bestVol) { bestVol = _chanVol[i]; best = i; }
            return best;
        }

        private void UpdateChannels(int now)
        {
            bool doVolume = now >= _nextVolume;
            if (doVolume) _nextVolume = now + 150;

            for (int i = 0; i < AudioEngine.ChannelCount; i++)
            {
                Ped p = _chanPed[i];
                if (p == null) continue;
                if (_audio.IsFinished(i))
                {
                    StopTalking(p);
                    _chanPed[i] = null;
                    continue;
                }
                if (!doVolume) continue;
                int vol = PedExists(p) ? VolumeFor(p) : 0;
                if (Math.Abs(vol - _chanVol[i]) > 15)
                {
                    _chanVol[i] = vol;
                    _audio.SetVolume(i, vol);
                }
            }
        }

        private int VolumeFor(Ped ped)
        {
            Ped player = PlayerPed();
            if (ped.Handle == player.Handle) return _masterVolume;
            float d = ped.Position.DistanceTo(player.Position);
            if (d >= _hearDistance) return 0;
            float f = 1f - (d / _hearDistance);
            f = f * f * 0.85f + 0.15f;                 // keep close voices loud, fade far ones
            if (player.IsInVehicle() && !ped.IsInVehicle()) f *= 0.6f;
            return (int)(_masterVolume * f);
        }

        private string VoiceFor(Ped ped)
        {
            List<string> pool = ped.Gender == Gender.Female ? _femaleVoices : _maleVoices;
            if (pool.Count == 0) pool = _maleVoices.Count > 0 ? _maleVoices : _femaleVoices;
            if (pool.Count == 0) return null;
            int seed = ped.Handle ^ ped.Model.Hash;
            return pool[(seed & 0x7FFFFFFF) % pool.Count];
        }

        private bool IsSpeaking(Ped p)
        {
            for (int i = 0; i < AudioEngine.ChannelCount; i++)
                if (_chanPed[i] != null && _chanPed[i].Handle == p.Handle) return true;
            return false;
        }

        private bool CanSpeak(int handle, int now)
        {
            int t;
            return !_nextAllowed.TryGetValue(handle, out t) || now >= t;
        }

        private bool IsCandidate(Ped p)
        {
            return PedExists(p) && p.IsHuman && p.IsAlive && !p.IsPlayer && !IsParkedStoryPed(p);
        }

        private bool IsAimedAt(Ped p)
        {
            int pl = Function.Call<int>(N.PLAYER_ID);
            return Function.Call<bool>(N.IS_PLAYER_FREE_AIMING_AT_ENTITY, pl, p.Handle)
                || Function.Call<bool>(N.IS_PLAYER_TARGETTING_ENTITY, pl, p.Handle);
        }

        // ------------------------------------------------------------ safety helpers

        /// <summary>The player's ped, read through a native (safe on any game build).</summary>
        private static Ped PlayerPed() { return Function.Call<Ped>(N.PLAYER_PED_ID); }

        /// <summary>Ped exists and is still a ped (handles get reused), checked with natives only.</summary>
        private static bool PedExists(Ped p)
        {
            return !ReferenceEquals(p, null) && p.Handle != 0
                && Function.Call<bool>(N.DOES_ENTITY_EXIST, p.Handle)
                && Function.Call<bool>(N.IS_ENTITY_A_PED, p.Handle);
        }

        /// <summary>GET_VEHICLE_PED_IS_IN, but null when there is none: Script Hook V .NET hands back an empty
        /// Vehicle (handle 0), never null, so a "!= null" test on the raw result is always true.</summary>
        private static Vehicle CarOf(int ped, bool last = false)
        {
            Vehicle v = Function.Call<Vehicle>(N.GET_VEHICLE_PED_IS_IN, ped, last);
            return VehExists(v) ? v : null;
        }

        private static bool VehExists(Vehicle v)
        {
            return !ReferenceEquals(v, null) && v.Handle != 0
                && Function.Call<bool>(N.DOES_ENTITY_EXIST, v.Handle)
                && Function.Call<bool>(N.IS_ENTITY_A_VEHICLE, v.Handle);
        }

        /// <summary>
        /// Peds near <paramref name="center"/>. Uses World.GetNearbyPeds (full radius scan of the
        /// ped pool); if that throws or finds nobody, falls back to the GET_PED_NEARBY_PEDS native,
        /// which needs no memory patterns but only sees the ped's own short nearby list (~16 peds).
        /// Note: on official ScriptHookVDotNet 3.6.0 a crash inside the pool scan still aborts the
        /// script (it runs on SHVDN's own thread); the real cause is then in ScriptHookVDotNet.log.
        /// </summary>
        private Ped[] NearbyPeds(Ped center, float radius)
        {
            Ped[] found = null;
            try { found = World.GetNearbyPeds(center, radius); }
            catch (Exception ex) { LogError("GetNearbyPeds", ex); }
            if (found != null && found.Length > 0) return found;
            try { return NativeNearbyPeds(center, radius); }
            catch (Exception ex) { LogError("GET_PED_NEARBY_PEDS", ex); return new Ped[0]; }
        }

        private Ped[] NativeNearbyPeds(Ped center, float radius)
        {
            if (_nearBuf == IntPtr.Zero) return new Ped[0];
            // Script arrays: slot 0 = capacity, then one 8-byte slot per entry.
            Marshal.WriteInt64(_nearBuf, MaxNearby);
            for (int i = 1; i <= MaxNearby; i++) Marshal.WriteInt64(_nearBuf, 8 * i, 0);
            int n = Function.Call<int>(N.GET_PED_NEARBY_PEDS, center.Handle, _nearBuf, -1);
            var c = center.Position;
            var result = new List<Ped>();
            for (int i = 0; i < n && i < MaxNearby; i++)
            {
                int h = Marshal.ReadInt32(_nearBuf, 8 + 8 * i);
                if (h == 0 || h == center.Handle) continue;
                Ped p = Function.Call<Ped>(N.GET_PED_INDEX_FROM_ENTITY_INDEX, h);
                if (PedExists(p) && p.Position.DistanceTo(c) <= radius) result.Add(p);
            }
            return result.ToArray();
        }

        private readonly HashSet<string> _loggedErrors = new HashSet<string>();

        /// <summary>Writes each kind of error once to scripts\KhmerVoice\error.log.</summary>
        private void LogError(string where, Exception ex)
        {
            // A script reload/abort is not an error; the runtime re-throws it after the catch anyway.
            if (ex is ThreadAbortException) return;
            string key = where + ":" + ex.GetType().FullName;
            if (!_loggedErrors.Add(key)) return;
            try
            {
                // Documents\KhmerVoice: while GTA V runs it holds every file that was in the game folder when it started
                File.AppendAllText(Path.Combine(MissionDir(), "error.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + where + "] " + ex + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }

        private void ShowSubtitle(Phrase phrase, Ped ped)
        {
            Ped player = PlayerPed();
            bool isPlayer = ped.Handle == player.Handle;
            if (!isPlayer && ped.Position.DistanceTo(player.Position) > 12f) return;
            if (_probeState == 0) ShowKhmerText(phrase, Math.Max(2000, EstimateMs(phrase) + 800));   // the Khmer script picture
            if (_subtitles == "off") return;
            // GTA's fonts cannot draw Khmer script, so show the romanized line and/or English.
            string text;
            switch (_subtitles)
            {
                case "roman": text = phrase.Roman; break;
                case "english": text = phrase.English; break;
                default: text = phrase.Roman + " ~c~(" + phrase.English + ")"; break;
            }
            string who = isPlayer ? "~b~You:~w~ " : "~y~NPC:~w~ ";
            if (_probeState != 0) return;   // "Find subtitle reader" is using the subtitle line right now
            int showMs = Math.Max(2000, EstimateMs(phrase) + 800);
            try { GTA.UI.Screen.ShowSubtitle(who + text, showMs); }
            catch (Exception ex) { LogError("subtitle", ex); }
        }

        // ------------------------------------------------------------ lip sync

        private static void RequestDict(string dict) { Function.Call(N.REQUEST_ANIM_DICT, dict); }

        private static bool DictReady(string dict) { return Function.Call<bool>(N.HAS_ANIM_DICT_LOADED, dict); }

        private void StartTalking(Ped p)
        {
            if (!DictReady(TalkDict)) { RequestDict(TalkDict); return; }
            Function.Call(N.PLAY_FACIAL_ANIM, p.Handle, TalkAnim, TalkDict);
        }

        private void StopTalking(Ped p)
        {
            if (!_lipSync || !PedExists(p) || p.IsDead) return;
            string dict = p.Gender == Gender.Female ? IdleDictFemale : IdleDictMale;
            if (!DictReady(dict)) { RequestDict(dict); return; }
            Function.Call(N.PLAY_FACIAL_ANIM, p.Handle, IdleAnim, dict);
        }
    }
}
