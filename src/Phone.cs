// KhmerVoice - phone calls in Khmer (menu: Phone; KhmerVoice.ini [Phone]).
//  - Emergency numbers: the Contacts list gets three rows of the mod's own, "Police 117", "Ambulance 119" and
//    "Fire 118" (drawn only, nothing saved): pick one and press Enter. Or dial the number on the game's keypad
//    (Contacts, Space = keypad, Enter adds the highlighted digit, arrows move, Space calls). A Khmer operator answers,
//    the player says what's wrong, and the mod's own police / ambulance / fire unit is sent. (911 stays the game's own.)
//  - Contacts in Khmer: calling a story contact (Lamar, Lester, Michael, ...) that no game script answers (no hang-out,
//    no mission call) gives a short Khmer call in their voice instead of the ringing and voicemail.
//  - The player's character speaks Khmer on these calls.
//  - Story calls in Khmer: while a call is on, the game's subtitles go to the live translator (even with live translate
//    off), marked as phone lines so they sound like a phone (needs the KhmerLive companion and the subtitle reader).
// It takes over a call the way the game's own dialogue script does (phone state 9) and hangs up with the game's own
// steps. The phone's script globals move between game builds, so they are checked first; if a check fails, the mod
// only reads, never writes, and the Khmer calls are off.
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
    /// <summary>Natives of the phone features (every hash checked against ScriptHookVDotNet Enhanced's Hash enum).</summary>
    internal static class PH
    {
        public const Hash IS_MOBILE_PHONE_CALL_ONGOING = (Hash)0x7497D2CE2C30D24C;
        public const Hash IS_PED_RUNNING_MOBILE_PHONE_TASK = (Hash)0x2AFE52F782F25775;
        public const Hash IS_MOBILE_PHONE_TO_PED_EAR = (Hash)0xA3F3564A5B3646C0;
        public const Hash BEGIN_SCALEFORM_MOVIE_METHOD = (Hash)0xF6E48914C7A8694E;
        public const Hash SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT = (Hash)0xC3D0841A0CC546A6;
        public const Hash BEGIN_TEXT_COMMAND_SCALEFORM_STRING = (Hash)0x80338406F3475E55;
        public const Hash END_TEXT_COMMAND_SCALEFORM_STRING = (Hash)0x362E2D3FE93A9959;
        public const Hash END_SCALEFORM_MOVIE_METHOD = (Hash)0xC6796A8FFA375E53;
        public const Hash ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME = (Hash)0x6C188BE134E074AA;
        public const Hash GET_FILENAME_FOR_AUDIO_CONVERSATION = (Hash)0x7B5280EBA9840C72;
        public const Hash PLAY_SOUND_FRONTEND = (Hash)0x67C540AA08E4A6F5;
        public const Hash GET_SOUND_ID = (Hash)0x430386FE9BF80B45;
        public const Hash STOP_SOUND = (Hash)0xA3B0C41BA5CC0BB5;
        public const Hash RELEASE_SOUND_ID = (Hash)0x353FC880830B88FA;
        public const Hash HAS_SOUND_FINISHED = (Hash)0xFCBDCE714A7C88E5;
        public const Hash NETWORK_IS_GAME_IN_PROGRESS = (Hash)0x10FAB35428CCC9D7;
        public const Hash GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH = (Hash)0x2C83A9DA6BFFC4F9;
        public const Hash TASK_USE_MOBILE_PHONE = (Hash)0xBD2A8EC3AF4DE7DB;
        public const Hash IS_SCRIPTED_SPEECH_PLAYING = (Hash)0xCC9AA18DCC7084F4;
        public const Hash END_SCALEFORM_MOVIE_METHOD_RETURN_VALUE = (Hash)0xC50AA39A577AF886;
        public const Hash IS_SCALEFORM_MOVIE_METHOD_RETURN_VALUE_READY = (Hash)0x768FF8961BA904D6;
        public const Hash GET_SCALEFORM_MOVIE_METHOD_RETURN_VALUE_INT = (Hash)0x2DE7EFA66B906036;
        public const Hash TERMINATE_ALL_SCRIPTS_WITH_THIS_NAME = (Hash)0x9DC711BC69C548DF;
        public const Hash IS_CONTROL_JUST_PRESSED = (Hash)0x580417101DDB492F;
        public const Hash IS_DISABLED_CONTROL_JUST_PRESSED = (Hash)0x91AEF906BCA88877;
        public const Hash DISABLE_CONTROL_ACTION = (Hash)0xFE99B66D079CF6BC;
        public const Hash IS_PED_IN_ANY_VEHICLE = (Hash)0x997ABD671D25CA0B;
    }

    internal enum CallKind { None, Emergency, Contact }

    internal sealed class PhoneCall
    {
        public CallKind Kind;
        public Service Service;
        public int Character;
        public string Name, NameLabel, Picture, PictureLabel, Voice;
        public int Step, StepAt, Channel = -1, Ring = -1;
        public Ped ChannelOwner;   // the object the call put on its channel: the channel is still the call's while it is there
        public bool Female;        // the other side's voice
        public bool Connected, Dispatched;
        public GTA.UI.CustomSprite KhSprite;   // the Khmer picture of the call's current line
    }

    public partial class KhmerVoiceScript
    {
        // ---- settings ([Phone]) ----
        private bool _phoneStoryLive = true;   // translate story calls with the live translator
        private bool _phoneEmergency = true;   // 117 / 118 / 119 on the keypad
        private bool _phoneContacts = true;    // story contacts answer in Khmer (when the game doesn't answer)
        private bool _phonePlayerTalks = true; // the player's character speaks on those calls
        private bool _phoneDebug;              // [Phone] Debug: phone states and dialled digits to phone-debug.txt
        private int _phoneDebugLines;

        // ---- the game's phone globals (GTA V Enhanced 1.0.1158.13 layout, checked at run time) ----
        private const int GOwner = 21666, GState = 21667, GCallee = 8817, GDialed = 10310, GHandle = 21647, GSoundSet = 21655,
                          GConv = 23040, GFlagsA = 9502, GFlagsB = 9503, GCallLock = 21896, GPrologue = 21609,
                          GCharSheet = 2349, CharStride = 29;
        private const int StateIdle = 3, StateInCall = 9, StateDialing = 10, CalleeTyped = 144;
        private const int GReturnState = 21668;        // the state the dialogue script restores after a call
        private const int GSoftKeyLabels = 21654;      // the phone shows words under its buttons
        private int _hangUpAt, _flashhandHash;
        private int _phoneLayout;              // 0 not checked, 1 usable, -1 read only
        private string _phoneLayoutWhy = "";

        private PhoneCall _call;
        private bool _phoneWasOut;

        // ---- the mod's own rows in the Contacts list ----
        private static readonly string[] RowNames = { "Police 117", "Ambulance 119", "Fire 118" };
        private static readonly Service[] RowServices = { Service.Police, Service.Ambulance, Service.Fire };
        private const int GRowMap = 21672;             // the game's contact-list row -> character map (223 rows)
        private const int RowSlot0 = 219;              // list rows past every contact and online friend, still inside the row map
        private int _pickReq = -1, _pickAt, _refusedAt;
        private int _appContactsHash;
        private int _lastPhoneState, _dialSince, _dialCallee = -1;

        // Story contacts by the name the phone shows: these may answer in Khmer. Women get a female voice.
        private static readonly HashSet<string> FemaleContacts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "Amanda", "Tracey", "Denise", "Tonya", "Abigail", "Molly", "Patricia", "Mary-Ann", "Maude", "Ursula", "Kerry", "Karen", "Nikki", "Liz" };
        private static readonly HashSet<string> MaleContacts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "Lamar", "Lester", "Michael", "Franklin", "Trevor", "Jimmy", "Ron", "Wade", "Simeon", "Dave", "Steve", "Martin", "Devin",
              "Chef", "Floyd", "Barry", "Brad", "Chop", "Josh", "Hao", "Beverly", "Cletus", "Dom", "Omega", "Hunter", "Tom" };

        private void LoadPhoneSettings(ScriptSettings s)
        {
            _phoneStoryLive = s.GetValue("Phone", "StoryCallsKhmer", _phoneStoryLive);
            _phoneEmergency = s.GetValue("Phone", "EmergencyNumbers", _phoneEmergency);
            _phoneContacts = s.GetValue("Phone", "ContactsKhmer", _phoneContacts);
            _phonePlayerTalks = s.GetValue("Phone", "PlayerTalks", _phonePlayerTalks);
            _phoneDebug = s.GetValue("Phone", "Debug", _phoneDebug);
        }

        /// <summary>A phone call is on (the game's own, story or contact, or one of the mod's).</summary>
        private static bool PhoneCallOngoing() { return Function.Call<bool>(PH.IS_MOBILE_PHONE_CALL_ONGOING); }

        /// <summary>The player has the phone out or at the ear.</summary>
        private bool PhoneOut()
        {
            Ped p = PlayerPed();
            if (!PedExists(p)) return false;
            if (Function.Call<bool>(PH.IS_PED_RUNNING_MOBILE_PHONE_TASK, p.Handle) || Function.Call<bool>(PH.IS_MOBILE_PHONE_TO_PED_EAR, p.Handle)) return true;
            return _phoneLayout == 1 && G(GState) > StateIdle;
        }

        /// <summary>Lines of a story call go to the live translator even when live translate is off.</summary>
        private bool LiveForPhone() { return _phoneStoryLive && _subtitleRva != 0 && PhoneCallOngoing() && _call == null; }

        private void SetPhoneStoryLive(bool on)
        {
            _phoneStoryLive = on;
            if (on && _subtitleRva == 0) Notify("Run ~y~Find subtitle reader~w~ (Live Khmer subtitles) once first.");
            Notify("Story calls in Khmer: " + (on ? "~g~ON" : "~r~OFF"));
        }

        private string PhoneHelpText()
        {
            if (_phoneLayout == -1) return "~c~not available (" + _phoneLayoutWhy + ")";
            if (!_emEnabled) return "~y~turn on Police mode first";
            return "Contacts > end of list > Police 117 > Enter";
        }

        // ------------------------------------------------------------ checking the phone globals

        /// <summary>The game's own fixed values beside the phone globals: control ids, the busy delay and 911's number.</summary>
        private bool PhoneReady()
        {
            if (_phoneLayout != 0) return _phoneLayout == 1;
            _phoneLayout = -1;
            try
            {
                if (Process.GetCurrentProcess().ProcessName.IndexOf("Enhanced", StringComparison.OrdinalIgnoreCase) < 0) { _phoneLayoutWhy = "not GTA V Enhanced"; return false; }
                if (G(21633) != 27 || G(21635) != 176 || G(21638) != 179) { _phoneLayoutWhy = "phone controls not found"; return false; }
                if (G(24059) != 1521) { _phoneLayoutWhy = "phone timer not found"; return false; }
                if (GLabel(1423, 16) != "CELL_9011") { _phoneLayoutWhy = "911 number not found"; return false; }
                if (GLabel(8836, 16) != "CELLC_MONOC") { _phoneLayoutWhy = "phone numbers not found"; return false; }
                if (G(GRowMap) < 222 || G(GRowMap) > 223) { _phoneLayoutWhy = "contact rows not found"; return false; }
                if (G(GCharSheet) < 145 || G(GCharSheet) > 400) { _phoneLayoutWhy = "contacts not found"; return false; }
                int owner = G(GOwner);
                if (owner < 0 || owner > 3) { _phoneLayoutWhy = "phone owner not found"; return false; }
                _phoneLayout = 1;
                _phoneLayoutWhy = "ok";
                return true;
            }
            catch (Exception ex) { _phoneLayoutWhy = "check failed"; LogError("phone-layout", ex); return false; }
        }

        /// <summary>A text label stored in script globals (16 or 24 bytes), or null.</summary>
        private static string GLabel(int index, int bytes)
        {
            var b = new byte[bytes];
            Marshal.Copy(GlobalVariable.Get(index).MemoryAddress, b, 0, bytes);
            int n = Array.IndexOf(b, (byte)0);
            if (n < 0) return null;
            for (int i = 0; i < n; i++) if (b[i] < 0x20 || b[i] > 0x7E) return null;
            return Encoding.ASCII.GetString(b, 0, n);
        }

        private string DialedNumber()
        {
            string s = GLabel(GDialed + 1 + 4 * G(GOwner), 16) ?? "";
            var sb = new StringBuilder();
            foreach (char c in s) if (char.IsDigit(c)) sb.Append(c);
            return sb.ToString();
        }

        private int CharField(int character, int field) { return GCharSheet + 1 + character * CharStride + field; }

        /// <summary>[Phone] Debug: one line per phone state change (numbers only, never any subtitle text).</summary>
        private void PhoneLog(string msg)
        {
            if (!_phoneDebug || _phoneDebugLines > 600) return;
            _phoneDebugLines++;
            try { File.AppendAllText(Path.Combine(MissionDir(), "phone-debug.txt"), DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + Environment.NewLine); }   // Documents\KhmerVoice (the game holds its own folder's files)
            catch { }
        }

        private string DialedBytes()
        {
            var b = new byte[16];
            Marshal.Copy(GlobalVariable.Get(GDialed + 1 + 4 * G(GOwner)).MemoryAddress, b, 0, 16);
            return BitConverter.ToString(b);
        }

        // ------------------------------------------------------------ every frame

        private void UpdatePhone(int now)
        {
            bool out_ = PhoneOut() || PhoneCallOngoing();
            // Start the translator as soon as the phone comes out, so the first lines of a call aren't lost.
            if (out_ && !_phoneWasOut && _phoneStoryLive && _subtitleRva != 0 && !_liveEnabled) { EnsureUdp(); StartCompanionQuiet(); }
            _phoneWasOut = out_;

            if (_hangUpAt != 0 && now - _hangUpAt > 1500 && PhoneReady())
            {
                _hangUpAt = 0;
                int after = G(GState);
                if (after == StateIdle && G(GConv) == 0) LowerPhoneFromEar();   // the dialogue script didn't
                if (after != StateIdle) PhoneLog("after hang-up the phone is in state " + after + " (return state " + G(GReturnState) + ", conv " + G(GConv) + ")");
            }
            if (!out_ && _call == null) { _lastPhoneState = StateIdle; return; }
            if (!PhoneReady())
            {
                if (_phoneDebugLines == 0) PhoneLog("phone layout not usable: " + _phoneLayoutWhy);
                return;
            }
            int st = G(GState);
            if (_phoneDebug && st != _lastPhoneState)
                PhoneLog("state " + _lastPhoneState + " -> " + st + "  callee " + G(GCallee) + "  owner " + G(GOwner) + "  conv " + G(GConv)
                    + "  lock " + G(GCallLock) + "  prologue " + G(GPrologue) + "  call " + (_call == null ? "-" : _call.Kind.ToString())
                    + (st == StateDialing ? "  digits '" + DialedNumber() + "' [" + DialedBytes() + "]  canTake " + CanTakeCall()
                        + " (voices " + _enabled + ", mission " + Function.Call<bool>(EN.GET_MISSION_FLAG) + ", police mode " + _emEnabled + ")" : ""));
            if (_call != null) { UpdateCall(now, st); _lastPhoneState = st; return; }
            if (_phoneEmergency && _emEnabled && CanTakeCall()) UpdateContactRows(now, st);
            else _pickReq = -1;
            if (_call != null) { _lastPhoneState = st; return; }

            if (st == StateDialing && _lastPhoneState != StateDialing) { _dialSince = now; _dialCallee = G(GCallee); }
            if (st == StateDialing && CanTakeCall())
            {
                int who = G(GCallee);
                if (who == CalleeTyped)
                {
                    Service s;
                    if (_phoneEmergency && EmergencyNumber(DialedNumber(), out s))
                    {
                        if (_emEnabled) { if (G(GConv) == 0) StartEmergencyCall(now, s); }   // a face-to-face talk holds the line: wait
                        else if (_lastPhoneState != StateDialing) Notify("~y~117 / 119 / 118~s~ need ~y~Police mode~s~ on (menu: Police & emergency).");
                    }
                }
                else if (_phoneContacts && who >= 0 && who < 130 && now - _dialSince > 900 && G(GConv) == 0
                         && G(24154) == 0 && G(24155) == 0 && G(24156) == 0)
                    TryContactCall(now, who);   // a plain call nobody in the game picked up: the contact answers in Khmer
            }
            _lastPhoneState = st;
        }

        /// <summary>Only plain calls in free roam: no mission, no mission phone lock, not the prologue, voices on.</summary>
        private bool CanTakeCall()
        {
            if (!_enabled || Function.Call<bool>(PH.NETWORK_IS_GAME_IN_PROGRESS)) return false;
            if (Function.Call<bool>(EN.GET_MISSION_FLAG) || Function.Call<bool>(LS.IS_CUTSCENE_PLAYING)) return false;
            if (G(GCallLock) != 145 || G(GPrologue) != 0) return false;
            Ped p = PlayerPed();
            return PedExists(p) && !p.IsDead;
        }

        private static bool EmergencyNumber(string digits, out Service s)
        {
            s = Service.Police;
            switch (digits)
            {
                case "117": s = Service.Police; return true;
                case "119": s = Service.Ambulance; return true;
                case "118": s = Service.Fire; return true;
                default: return false;
            }
        }

        // ------------------------------------------------------------ the mod's rows in the Contacts list

        /// <summary>While the Contacts app runs: draws "Police 117 / Ambulance 119 / Fire 118" at the end of the list every
        /// frame (so they are there whenever the game rebuilds it), and when Enter or a click lands on one of them, closes
        /// the Contacts app and starts the Khmer call.</summary>
        private void UpdateContactRows(int now, int st)
        {
            if (_appContactsHash == 0) _appContactsHash = HashKey("appcontacts");
            if (_flashhandHash == 0) _flashhandHash = HashKey("cellphone_flashhand");
            var fa = GlobalVariable.Get(GFlagsA);
            var fb = GlobalVariable.Get(GFlagsB);
            int sf = G(GHandle);
            bool contacts = sf != 0 && Function.Call<int>(PH.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, _appContactsHash) > 0
                && !fa.IsBitSet(9) && !fb.IsBitSet(0) && !fb.IsBitSet(19);   // not the photo SEND TO list, a 'Your choice?' list or the bomb list
            if (!contacts) { _pickReq = -1; return; }
            for (int i = 0; i < RowNames.Length; i++) DrawContactRow(sf, RowSlot0 + i, RowNames[i]);

            if (_pickReq < 0)
            {
                if (st == 7 && Function.Call<bool>(PH.IS_CONTROL_JUST_PRESSED, 2, 176))   // Enter / left click in the list
                {
                    Function.Call(PH.BEGIN_SCALEFORM_MOVIE_METHOD, sf, "GET_CURRENT_SELECTION");
                    _pickReq = Function.Call<int>(PH.END_SCALEFORM_MOVIE_METHOD_RETURN_VALUE);
                    _pickAt = now;
                }
                return;
            }
            if (!Function.Call<bool>(PH.IS_SCALEFORM_MOVIE_METHOD_RETURN_VALUE_READY, _pickReq))
            {
                if (now - _pickAt > 1000) _pickReq = -1;
                return;
            }
            int mine = Function.Call<int>(PH.GET_SCALEFORM_MOVIE_METHOD_RETURN_VALUE_INT, _pickReq) - RowSlot0;
            _pickReq = -1;
            if (mine < 0 || mine >= RowNames.Length) return;   // a real contact: the game's own call
            // The Contacts app read the same Enter: it dials an empty row (state 10) or, signed in online, opens an empty
            // friend menu (state 8). Take over from 7, 8 or 10.
            if ((st != 7 && st != 8 && st != StateDialing) || G(GConv) != 0
                || Function.Call<int>(PH.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, _flashhandHash) == 0)
            { PhoneLog("row " + RowNames[mine] + " picked, not taken: state " + st + ", conv " + G(GConv)); return; }
            Function.Call(PH.TERMINATE_ALL_SCRIPTS_WITH_THIS_NAME, "appcontacts");
            fa.ClearBit(16); fa.ClearBit(9); fa.ClearBit(29); fb.ClearBit(20); fb.ClearBit(0); fb.ClearBit(18);   // the Contacts app's own clean-up
            PhoneToEar();
            PhoneLog("row " + RowNames[mine] + " picked in state " + st);
            StartEmergencyCall(now, RowServices[mine], false);   // from the list, not a dial
        }

        /// <summary>One row of the Contacts list (view 2): a name and a picture, as the game draws its own.</summary>
        private static void DrawContactRow(int sf, int row, string name)
        {
            Function.Call(PH.BEGIN_SCALEFORM_MOVIE_METHOD, sf, "SET_DATA_SLOT");
            Function.Call(PH.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 2);
            Function.Call(PH.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, row);
            Function.Call(PH.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 0);
            AddLiteral(name);
            AddLiteral(name);
            AddLiteral("CHAR_CALL911");
            Function.Call(PH.END_SCALEFORM_MOVIE_METHOD);
        }

        /// <summary>The phone to the player's ear, as the Contacts app does when it dials (not in a vehicle).</summary>
        private void PhoneToEar()
        {
            Ped p = PlayerPed();
            if (!PedExists(p) || Function.Call<bool>(PH.IS_PED_IN_ANY_VEHICLE, p.Handle, false)) return;
            GlobalVariable.Get(GFlagsA).SetBit(11);
            Function.Call(PH.TASK_USE_MOBILE_PHONE, p.Handle, true, 1);
        }

        // ------------------------------------------------------------ starting a call

        private void StartEmergencyCall(int now, Service s, bool fromDial = true)
        {
            var c = new PhoneCall { Kind = CallKind.Emergency, Service = s, Character = CalleeTyped };
            c.Name = s == Service.Police ? "Police 117" : s == Service.Ambulance ? "Ambulance 119" : "Fire 118";
            c.Picture = "CHAR_CALL911";
            c.Female = true;
            c.Voice = PickVoice(true, s == Service.Police ? "female_a" : s == Service.Ambulance ? "female_b" : "female_c");
            TakeOver(now, c, 2200, fromDial);
        }

        private void TryContactCall(int now, int who)
        {
            string nameLabel = GLabel(CharField(who, 3), 16);      // e.g. CELL_128 = "Lamar"
            string pictureLabel = GLabel(CharField(who, 7), 24);   // e.g. CELL_328 = CHAR_LAMAR
            if (string.IsNullOrEmpty(nameLabel)) return;
            string name = Function.Call<string>(PH.GET_FILENAME_FOR_AUDIO_CONVERSATION, nameLabel) ?? "";
            string first = name.Split(' ')[0];
            bool female = FemaleContacts.Contains(first);
            if (!female && !MaleContacts.Contains(first)) { _dialSince = int.MaxValue / 2; return; }   // a business or service: the game's own
            var c = new PhoneCall { Kind = CallKind.Contact, Character = who, Name = name, NameLabel = nameLabel, PictureLabel = pictureLabel, Female = female };
            List<string> pool = PhoneVoices(female);
            if (pool.Count == 0) pool = PhoneVoices(!female);
            if (pool.Count == 0) { _dialSince = int.MaxValue / 2; return; }
            c.Voice = pool[Math.Abs(HashKey(name)) % pool.Count];
            TakeOver(now, c, 1200 + _rng.Next(1800), true);
        }

        private string PickVoice(bool female, string preferred)
        {
            List<string> pool = PhoneVoices(female);
            foreach (string v in pool) if (Path.GetFileName(v).Equals(preferred, StringComparison.OrdinalIgnoreCase)) return v;
            return pool.Count > 0 ? pool[0] : null;
        }

        /// <summary>The voices that have phone clips (the personal voice clones never do: they're not used on calls).</summary>
        private List<string> PhoneVoices(bool female)
        {
            var list = new List<string>();
            foreach (string v in female ? _femaleVoices : _maleVoices)
                if (Path.GetFileName(v).IndexOf("somleng", StringComparison.OrdinalIgnoreCase) < 0 && Directory.Exists(Path.Combine(v, "phone"))) list.Add(v);
            return list;
        }

        /// <summary>Takes the call over as the game's dialogue script does (state 9), shows DIALING and rings.
        /// Only while the phone's hand script runs, no conversation owns the call, and (for a dialled call) it is still dialling.</summary>
        private bool TakeOver(int now, PhoneCall c, int ringMs, bool fromDial)
        {
            if (_flashhandHash == 0) _flashhandHash = HashKey("cellphone_flashhand");
            if (G(GConv) != 0 || (fromDial && G(GState) != StateDialing)
                || Function.Call<int>(PH.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, _flashhandHash) == 0)
            {
                if (now - _refusedAt > 1000) { _refusedAt = now; PhoneLog("takeover refused: state " + G(GState) + ", conv " + G(GConv)); }
                return false;
            }
            GSet(GState, StateInCall);
            _call = c;
            c.Step = 0;
            c.StepAt = now + ringMs;
            DrawCallScreen(c, "CELL_211");   // DIALING...
            c.Ring = Function.Call<int>(PH.GET_SOUND_ID);
            string set = PhoneSoundSet();
            Function.Call(PH.PLAY_SOUND_FRONTEND, c.Ring, "Remote_Ring", set, true);
            PhoneLog("taken over: " + c.Kind + " " + c.Name);
            return true;
        }

        private string PhoneSoundSet()
        {
            string set = GLabel(GSoundSet, 24);
            return string.IsNullOrEmpty(set) || !set.StartsWith("Phone_SoundSet", StringComparison.OrdinalIgnoreCase) ? "Phone_SoundSet_Default" : set;
        }

        // ------------------------------------------------------------ the call itself

        private void UpdateCall(int now, int st)
        {
            PhoneCall c = _call;
            // The player hung up (Backspace), the phone went away, or a game call started: stop at once, touch nothing.
            if (st != StateInCall || PhoneCallOngoing() || (G(GConv) != 0 && G(23046) != 0)) { EndCall(false); return; }   // a face-to-face talk doesn't count
            if (!_enabled) { EndCall(true); return; }                       // all mod voices turned off (F9)
            if (c.Channel >= 0)
            {
                if (ReferenceEquals(_chanPed[c.Channel], c.ChannelOwner) && !_audio.IsFinished(c.Channel)) return;   // the call's line is still playing
                c.Channel = -1;
            }
            if (now < c.StepAt) return;

            if (!c.Connected)
            {
                StopRing(c);
                c.Connected = true;
                DrawCallScreen(c, "CELL_219");   // CONNECTED
            }
            if (c.Kind == CallKind.Emergency) EmergencyStep(c, now);
            else ContactStep(c, now);
        }

        private void EmergencyStep(PhoneCall c, int now)
        {
            string cat = c.Service == Service.Police ? "operator_police" : c.Service == Service.Ambulance ? "operator_ambulance" : "operator_fire";
            switch (c.Step++)
            {
                case 0: CallLine(c, cat, 1, false, now); break;                              // "Police, 117. What happened?"
                case 1: if (!CallLine(c, "phone_me", 2, true, now)) c.StepAt = now; break;   // "Hello, I need help here!"
                case 2:
                    if (!CanDispatch(c.Service))
                    {
                        Notify(c.Service == Service.Police && _wanted > 0 ? "~r~You're wanted - the police won't send a car to you."
                                                                          : "~r~All emergency units are busy~s~ - try again later.");
                        EndCall(true);
                        return;
                    }
                    CallLine(c, cat, 2, false, now);                                         // "The police are on their way."
                    break;
                case 3:
                    if (!c.Dispatched) { c.Dispatched = true; CallService(c.Service, false); }
                    if (!CallLine(c, "phone_me", 4, true, now)) c.StepAt = now;              // "Yes, thank you very much."
                    break;
                case 4: c.StepAt = now + 700; break;                                         // a moment before the line goes dead
                default: EndCall(true); break;
            }
        }

        private void ContactStep(PhoneCall c, int now)
        {
            switch (c.Step++)
            {
                case 0: CallLine(c, "phone_answer", 0, false, now); break;                   // "Hello! What's up?"
                case 1: if (!CallLine(c, "phone_me", 3, true, now)) c.StepAt = now; break;   // "How are you?"
                case 2: CallLine(c, "phone_chat", 0, false, now); break;
                case 3: if (!CallLine(c, "phone_me", 5, true, now)) c.StepAt = now; break;   // "OK, see you later."
                case 4: CallLine(c, "phone_bye", 0, false, now); break;
                case 5: c.StepAt = now + 700; break;
                default: EndCall(true); break;
            }
        }

        /// <summary>Plays one line of the call: the other side through the phone (its phone-sounding WAV), or the player.
        /// index 0 = a random line of the category. Returns false when nothing was played.</summary>
        private bool CallLine(PhoneCall c, string category, int index, bool player, int now)
        {
            c.Channel = -1;
            c.StepAt = now + 350;
            if (player && !_phonePlayerTalks) return false;
            List<Phrase> list;
            if (!_phrases.TryGetValue(category, out list) || list.Count == 0) return false;
            Phrase ph = index >= 1 && index <= list.Count ? list[index - 1] : list[_rng.Next(list.Count)];
            string file = null;
            if (player)
            {
                string pv = Path.Combine(Path.Combine(_root, "voices"), _playerVoice);
                if (Directory.Exists(pv)) file = Path.Combine(pv, category + "_" + ph.Index + ".mp3");
            }
            else
            {
                // the call's voice first, then any voice that has the line (phone-line WAV first, then the plain mp3)
                var voices = new List<string>();
                if (c.Voice != null) voices.Add(c.Voice);
                voices.AddRange(PhoneVoices(c.Female));   // same gender first
                voices.AddRange(PhoneVoices(!c.Female));
                foreach (string v in voices)
                {
                    string w = Path.Combine(Path.Combine(v, "phone"), category + "_" + ph.Index + ".wav");
                    if (File.Exists(w)) { file = w; break; }
                    string m = Path.Combine(v, category + "_" + ph.Index + ".mp3");
                    if (File.Exists(m)) { file = m; break; }
                }
            }
            int ms = EstimateMs(ph) + 300;
            c.StepAt = now + ms;
            if (file != null && File.Exists(file) && _audio != null)
            {
                int ch = FreeChannel(true);
                if (ch >= 0)
                {
                    if (_chanPed[ch] != null) StopTalking(_chanPed[ch]);
                    _chanPed[ch] = PlayerPed();   // follows the player: full volume
                    _chanVol[ch] = _masterVolume;
                    _audio.Play(ch, file, _masterVolume);
                    c.Channel = ch;
                    c.ChannelOwner = _chanPed[ch];
                }
            }
            CallSubtitle(player ? "~b~You:~w~ " : "~y~" + (c.Kind == CallKind.Emergency ? c.Name : c.Name.Split(' ')[0]) + ":~w~ ", ph, ms);
            c.KhSprite = _khSprite;
            return true;
        }

        private void CallSubtitle(string who, Phrase ph, int ms)
        {
            ShowKhmerText(ph, ms);
            if (_subtitles == "off") return;
            string text = _subtitles == "roman" ? ph.Roman : _subtitles == "english" ? ph.English : ph.Roman + " ~c~(" + ph.English + ")";
            MarkOwnSubtitle(ms, who);
            try { GTA.UI.Screen.ShowSubtitle(who + text, ms); }
            catch (Exception ex) { LogError("subtitle", ex); }
        }

        private void StopRing(PhoneCall c)
        {
            if (c.Ring < 0) return;
            Function.Call(PH.STOP_SOUND, c.Ring);
            Function.Call(PH.RELEASE_SOUND_ID, c.Ring);
            c.Ring = -1;
        }

        /// <summary>Ends the mod's call. hangUp: the call finished, so the phone is put down the game's own way;
        /// otherwise the player already hung up and the game is putting the phone away itself.</summary>
        private void EndCall(bool hangUp)
        {
            PhoneCall c = _call;
            _call = null;
            if (c == null) return;
            StopRing(c);
            if (_khSprite != null && ReferenceEquals(_khSprite, c.KhSprite)) _khSprite = null;   // the cut-off line's Khmer picture
            if (c.Channel >= 0 && _audio != null && ReferenceEquals(_chanPed[c.Channel], c.ChannelOwner) && !_audio.IsFinished(c.Channel))
            { _audio.Stop(c.Channel); _chanPed[c.Channel] = null; }
            if (!PhoneReady()) return;
            if (!hangUp)
            {
                ClearOwnSubtitle();
                int st = G(GState);
                if (st == StateIdle && G(GConv) == 0) { GSet(GConv, 5); _hangUpAt = Game.GameTime; }   // the player hung up: the game's own cleanup
                else if (st != StateInCall && st != StateDialing && G(GConv) == 0) LowerPhoneFromEar();
                return;
            }
            Function.Call(PH.PLAY_SOUND_FRONTEND, -1, "Hang_Up", PhoneSoundSet(), true);
            HangUpPhone();
        }

        /// <summary>The phone scripts' own hang-up of the mod's call: back to the idle phone, then the phone off the ear.
        /// (Never used on a game conversation: the mod only ends calls it owns.)</summary>
        private void HangUpPhone()
        {
            int st = G(GState);
            if (st == 0 || st == 1) return;                     // phone disabled: the game writes nothing either
            bool convFree = G(GConv) == 0;
            GlobalVariable.Get(GFlagsA).ClearBit(30);            // the normal put-away speed
            if (convFree) GSet(GConv, 5);                        // the dialogue script's own end: lowers the phone and resets
            GSet(GReturnState, StateIdle);
            GSet(GState, StateIdle);                             // the phone's hand script puts the phone away
            if (!convFree) LowerPhoneFromEar();
            _hangUpAt = Game.GameTime;
        }

        private void LowerPhoneFromEar()
        {
            Ped p = PlayerPed();
            if (!PedExists(p) || p.IsDead) return;
            // the game's own test is bit 11 ("phone at ear"); the raise animation may still be running
            if (!GlobalVariable.Get(GFlagsA).IsBitSet(11) && !Function.Call<bool>(PH.IS_MOBILE_PHONE_TO_PED_EAR, p.Handle)) return;
            GlobalVariable.Get(GFlagsA).ClearBit(11);
            Function.Call(PH.TASK_USE_MOBILE_PHONE, p.Handle, false, 1);
        }

        // ------------------------------------------------------------ the phone's call screen

        /// <summary>The game's own call screen (view 4): name, picture and status (DIALING / CONNECTED).</summary>
        private void DrawCallScreen(PhoneCall c, string statusLabel)
        {
            int sf = G(GHandle);
            if (sf == 0) return;
            Function.Call(PH.BEGIN_SCALEFORM_MOVIE_METHOD, sf, "SET_DATA_SLOT_EMPTY");
            Function.Call(PH.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 4);
            Function.Call(PH.END_SCALEFORM_MOVIE_METHOD);

            Function.Call(PH.BEGIN_SCALEFORM_MOVIE_METHOD, sf, "SET_DATA_SLOT");
            Function.Call(PH.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 4);
            Function.Call(PH.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 0);
            Function.Call(PH.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 3);
            AddCallName(c);
            if (!string.IsNullOrEmpty(c.PictureLabel)) AddLabel(c.PictureLabel);
            else AddLiteral(string.IsNullOrEmpty(c.Picture) ? "CHAR_DEFAULT" : c.Picture);
            AddLabel(statusLabel);
            AddCallName(c);
            Function.Call(PH.END_SCALEFORM_MOVIE_METHOD);

            Function.Call(PH.BEGIN_SCALEFORM_MOVIE_METHOD, sf, "DISPLAY_VIEW");
            Function.Call(PH.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, 4);
            Function.Call(PH.END_SCALEFORM_MOVIE_METHOD);
            SetCallSoftKeys(sf);
        }

        /// <summary>The call screen's buttons, as on the game's own dialling screen: the left and middle keys hidden,
        /// the right key the red END CALL (with its word when the phone shows key labels). A call started from the
        /// Contacts list would otherwise keep that list's CALL / ENTER NO. / BACK keys.</summary>
        private void SetCallSoftKeys(int sf)
        {
            SoftKey(sf, 2, false, 1, null);
            SoftKey(sf, 1, false, 1, null);
            var fa = GlobalVariable.Get(GFlagsA);
            fa.ClearBit(17);                                   // the list's ENTER NO. key is gone
            if (fa.IsBitSet(20)) SoftKey(sf, 3, false, 1, null);
            else SoftKey(sf, 3, true, 6, G(GSoftKeyLabels) != 0 && G(GPrologue) == 0 ? "CELL_202" : null);   // END CALL
        }

        private static void SoftKey(int sf, int key, bool visible, int icon, string label)
        {
            Function.Call(PH.BEGIN_SCALEFORM_MOVIE_METHOD, sf, "SET_SOFT_KEYS");
            Function.Call(PH.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, key);
            Function.Call(PH.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, visible ? 1 : 0);
            Function.Call(PH.SCALEFORM_MOVIE_METHOD_ADD_PARAM_INT, icon);
            if (label != null) AddLabel(label);
            Function.Call(PH.END_SCALEFORM_MOVIE_METHOD);
        }

        private void AddCallName(PhoneCall c)
        {
            if (!string.IsNullOrEmpty(c.NameLabel)) AddLabel(c.NameLabel); else AddLiteral(c.Name);
        }

        private static void AddLabel(string label)
        {
            Function.Call(PH.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, label);
            Function.Call(PH.END_TEXT_COMMAND_SCALEFORM_STRING);
        }

        /// <summary>Plain text on the phone (through the game's "~a~" label CELL_2000). The phone font has Latin letters only.</summary>
        private static void AddLiteral(string text)
        {
            Function.Call(PH.BEGIN_TEXT_COMMAND_SCALEFORM_STRING, "CELL_2000");
            Function.Call(PH.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text);
            Function.Call(PH.END_TEXT_COMMAND_SCALEFORM_STRING);
        }

        /// <summary>The script is stopping: a call of the mod's is ended so the phone isn't left in a call.</summary>
        private void EndPhoneNow()
        {
            if (_call != null) EndCall(PhoneReady() && G(GState) == StateInCall);
        }
    }
}
