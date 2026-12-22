// KhmerVoice - makes pedestrians in GTA V story mode speak Khmer.
// Requires ScriptHookV + ScriptHookVDotNet v3. Single player only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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
    }

    public class KhmerVoiceScript : Script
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

        public KhmerVoiceScript()
        {
            _root = Path.Combine(BaseDirectory, "KhmerVoice");
            LoadSettings();
            LoadPhrases();
            FindVoices();
            _audio = new AudioEngine();

            Interval = 0;
            Tick += OnTick;
            KeyDown += OnKeyDown;
            Aborted += (s, e) => { if (_audio != null) { _audio.StopAll(); _audio.Dispose(); _audio = null; } };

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
            _lipSync = s.GetValue("General", "LipSync", _lipSync);
            _subtitles = (s.GetValue("General", "Subtitles", _subtitles) ?? "both").Trim().ToLowerInvariant();
            _ambientRadius = s.GetValue("Ambient", "Radius", _ambientRadius);
            _ambientIntervalMs = s.GetValue("Ambient", "IntervalMs", _ambientIntervalMs);
            _ambientChance = s.GetValue("Ambient", "ChancePercent", _ambientChance);
            _playerSpeaks = s.GetValue("Player", "PlayerSpeaks", _playerSpeaks);
            _playerVoice = s.GetValue("Player", "PlayerVoice", _playerVoice);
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
            foreach (string line in File.ReadAllLines(file, Encoding.UTF8))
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
            if (e.KeyCode == _toggleKey)
            {
                _enabled = !_enabled;
                if (!_enabled) _audio.StopAll();
                GTA.UI.Notification.Show("KhmerVoice: " + (_enabled ? "~g~ON" : "~r~OFF"));
                return;
            }
            if (!_enabled || e.KeyCode != _talkKey) return;

            Ped player = Game.Player.Character;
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
                    if (target.Exists() && target.IsAlive) Say(target, reply, null, true);
                }));
            }
            else
            {
                Say(target, reply, null, true);
            }
        }

        private Ped FindTalkTarget(Ped player)
        {
            Ped best = null;
            float bestDist = 5f;
            foreach (Ped p in World.GetNearbyPeds(player, 5f))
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
            if (_audio == null) return;

            bool paused = Game.IsPaused;
            if (paused != _wasPaused)
            {
                if (paused) _audio.PauseAll(); else _audio.ResumeAll();
                _wasPaused = paused;
            }
            if (paused) return;

            int now = Game.GameTime;
            UpdateChannels(now);
            RunDelayed(now);
            if (!_enabled) return;

            Ped player = Game.Player.Character;
            if (player == null || !player.Exists()) return;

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

            Entity bumper = player.IsInVehicle() ? (Entity)player.CurrentVehicle : player;

            foreach (Ped p in World.GetNearbyPeds(player, _hearDistance))
            {
                if (p == null || !p.Exists() || !p.IsHuman || p.IsPlayer) continue;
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

                if (p.IsDead) { _lastHealth.Remove(h); continue; }

                int hp = p.Health;
                int oldHp;
                bool hurt = _lastHealth.TryGetValue(h, out oldHp) && hp < oldHp - 2;
                _lastHealth[h] = hp;

                if (hurt) { Say(p, "pain", null, false, 1200); continue; }
                if (IsSpeaking(p) || !CanSpeak(h, now)) continue;

                if (IsAimedAt(p)) { Say(p, "fear", null, false, 4500); continue; }

                if (bumper != null && p.IsTouching(bumper)) { Say(p, "angry", null, false, 4000); continue; }

                if (Function.Call<bool>(N.IS_PED_FLEEING, h) && _rng.Next(100) < 15)
                    Say(p, "fear", null, false, 7000);
            }
        }

        private void AmbientLine(Ped player)
        {
            var list = new List<Ped>();
            foreach (Ped p in World.GetNearbyPeds(player, _ambientRadius))
                if (IsCandidate(p) && !IsSpeaking(p) && CanSpeak(p.Handle, Game.GameTime)) list.Add(p);
            if (list.Count == 0) return;
            Ped who = list[_rng.Next(list.Count)];
            Say(who, Function.Call<bool>(N.IS_PED_FLEEING, who.Handle) ? "fear" : "chat", null, false, 15000);
        }

        // ------------------------------------------------------------ speech

        /// <summary>Plays a random line of the category on the ped. Returns clip length in ms (estimate).</summary>
        private int Say(Ped ped, string category, string voiceDir, bool force, int cooldownMs = 3000)
        {
            List<Phrase> list;
            if (!_phrases.TryGetValue(category, out list) || list.Count == 0) return 0;
            if (voiceDir == null) voiceDir = VoiceFor(ped);
            if (voiceDir == null) return 0;

            Phrase phrase = list[_rng.Next(list.Count)];
            if (list.Count > 1 && phrase == _lastPhrase) phrase = list[(phrase.Index) % list.Count];
            string file = Path.Combine(voiceDir, phrase.Category + "_" + phrase.Index + ".mp3");
            if (!File.Exists(file)) return 0;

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
                int vol = p.Exists() ? VolumeFor(p) : 0;
                if (Math.Abs(vol - _chanVol[i]) > 15)
                {
                    _chanVol[i] = vol;
                    _audio.SetVolume(i, vol);
                }
            }
        }

        private int VolumeFor(Ped ped)
        {
            Ped player = Game.Player.Character;
            if (ped == player) return _masterVolume;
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
            return p != null && p.Exists() && p.IsHuman && p.IsAlive && !p.IsPlayer;
        }

        private bool IsAimedAt(Ped p)
        {
            int pl = Game.Player.Handle;
            return Function.Call<bool>(N.IS_PLAYER_FREE_AIMING_AT_ENTITY, pl, p.Handle)
                || Function.Call<bool>(N.IS_PLAYER_TARGETTING_ENTITY, pl, p.Handle);
        }

        private void ShowSubtitle(Phrase phrase, Ped ped)
        {
            if (_subtitles == "off") return;
            if (ped != Game.Player.Character && ped.Position.DistanceTo(Game.Player.Character.Position) > 12f) return;
            // GTA's fonts cannot draw Khmer script, so show the romanized line and/or English.
            string text;
            switch (_subtitles)
            {
                case "roman": text = phrase.Roman; break;
                case "english": text = phrase.English; break;
                default: text = phrase.Roman + " ~c~(" + phrase.English + ")"; break;
            }
            string who = ped == Game.Player.Character ? "~b~You:~w~ " : "~y~NPC:~w~ ";
            GTA.UI.Screen.ShowSubtitle(who + text, Math.Max(2000, EstimateMs(phrase) + 800));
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
            if (!_lipSync || p == null || !p.Exists() || p.IsDead) return;
            string dict = p.Gender == Gender.Female ? IdleDictFemale : IdleDictMale;
            if (!DictReady(dict)) { RequestDict(dict); return; }
            Function.Call(N.PLAY_FACIAL_ANIM, p.Handle, IdleAnim, dict);
        }
    }
}
