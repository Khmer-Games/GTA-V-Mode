// KhmerVoice - police officer duty mode (menu: Police & emergency > Police duty; KhmerVoice.ini [Emergency] DutyUniform,
// DutyPayPerArrest, DutyCalloutSeconds).
// On duty the player plays a police officer: with the uniform on, a police officer ped takes over and the story character
// waits hidden and frozen where duty began, so nothing of theirs is touched (weapons with attachments, tattoos, outfit,
// health, cash); when duty ends the story character takes over again where the officer stands. The player gets a police car
// and police gear, and the police leave them alone. A Khmer radio dispatcher sends the player to callouts: a fleeing
// stolen car, a street fight, an armed robbery. Aim at a suspect to make them give up (or taze them), walk up and press E
// to cuff them; every arrest pays the story character. Duty ends by itself when a story mission starts, after the player
// dies, and when the script stops.
using System;
using System.Collections.Generic;
using System.IO;
using GTA;
using GTA.Math;
using GTA.Native;

namespace KhmerVoice
{
    /// <summary>Natives of the duty mode (every hash checked against ScriptHookVDotNet Enhanced's Hash enum).</summary>
    internal static class PD
    {
        public const Hash CHANGE_PLAYER_PED = (Hash)0x048189FAC643DEEE;
        public const Hash SET_ENTITY_VISIBLE = (Hash)0xEA1C610A04DB6BBB;
        public const Hash FREEZE_ENTITY_POSITION = (Hash)0x428CA6DBD1094446;
        public const Hash SET_ENTITY_COLLISION = (Hash)0x1A9205C1B9EE827F;
        public const Hash SET_ENTITY_COORDS = (Hash)0x06843DA7060A026B;
        public const Hash SET_ENTITY_HEADING = (Hash)0x8E2530AA8ADA980E;
        public const Hash GET_ENTITY_HEADING = (Hash)0xE83D4F9BA2A38914;
        public const Hash CLEAR_PED_TASKS_IMMEDIATELY = (Hash)0xAAA34F8A7CB32098;
        public const Hash SET_ENTITY_AS_MISSION_ENTITY = (Hash)0xAD738C3085FE7E11;
        public const Hash SET_PED_RELATIONSHIP_GROUP_HASH = (Hash)0xC80A74AC829DDD92;
        public const Hash GET_PED_IN_VEHICLE_SEAT = (Hash)0xBB40DD2270B65366;
        public const Hash GET_MAX_WANTED_LEVEL = (Hash)0x462E0DB9B137DC5F;
        public const Hash SET_POLICE_IGNORE_PLAYER = (Hash)0x32C62AA929C2DA6A;
        public const Hash SET_WANTED_LEVEL_MULTIPLIER = (Hash)0x020E5F00CDA207BA;
        public const Hash SET_DISPATCH_COPS_FOR_PLAYER = (Hash)0xDB172424876553F4;
        public const Hash SET_RELATIONSHIP_BETWEEN_GROUPS = (Hash)0xBF25EB89375A37AD;
        public const Hash CLEAR_RELATIONSHIP_BETWEEN_GROUPS = (Hash)0x5E29243FB56FC6D4;
        public const Hash IS_PLAYER_DEAD = (Hash)0x424D4687FA1E5652;
        public const Hash IS_MODEL_IN_CDIMAGE = (Hash)0x35B9E0803292B641;
        public const Hash CREATE_PED = (Hash)0xD49F9B0955C367DE;
        public const Hash DELETE_PED = (Hash)0x9614299DCB53E54B;
        public const Hash GET_SAFE_COORD_FOR_PED = (Hash)0xB61C8E878A4199CA;
        public const Hash GET_STREET_NAME_AT_COORD = (Hash)0x2EB41072B4C1E4C0;
        public const Hash GET_STREET_NAME_FROM_HASH_KEY = (Hash)0xD0EF8A959B8A4CB9;
        public const Hash GET_NAME_OF_ZONE = (Hash)0xCD90657D4C30E1CA;
        public const Hash ADD_BLIP_FOR_COORD = (Hash)0x5A039BB0BCA604B6;
        public const Hash SET_BLIP_ROUTE = (Hash)0x4F7D8A9BFB0B43E9;
        public const Hash SET_BLIP_SPRITE = (Hash)0xDF735600A4696DAF;
        public const Hash SET_BLIP_AS_SHORT_RANGE = (Hash)0xBE8BE4FE60E27B72;
        public const Hash TASK_HANDS_UP = (Hash)0xF2EAB31979A7F910;
        public const Hash TASK_SMART_FLEE_PED = (Hash)0x22B0D0E37CCB840D;
        public const Hash TASK_COMBAT_PED = (Hash)0xF166E48407BAC484;
        public const Hash TASK_VEHICLE_MISSION_PED_TARGET = (Hash)0x9454528DF15D657A;
        public const Hash TASK_PLAY_ANIM = (Hash)0xEA47FE3719165B94;
        public const Hash SET_PED_COMBAT_ATTRIBUTES = (Hash)0x9F7794730795E019;
        public const Hash SET_PED_FLEE_ATTRIBUTES = (Hash)0x70A2D1137C8ED7C9;
        public const Hash SET_PED_CAN_RAGDOLL = (Hash)0xB128377056A54E2A;
        public const Hash SET_ENABLE_HANDCUFFS = (Hash)0xDF1AF8B5D56542FA;
        public const Hash SET_PED_DROPS_WEAPONS_WHEN_DEAD = (Hash)0x476AE72C1D19D1A8;
        public const Hash IS_PED_DEAD_OR_DYING = (Hash)0x3317DEDB88C95038;
        public const Hash IS_PED_RAGDOLL = (Hash)0x47E4E977581C5B55;
        public const Hash IS_PED_BEING_STUNNED = (Hash)0x4FBACCE3B4138EE8;
        public const Hash IS_ENTITY_UPSIDEDOWN = (Hash)0x1DBD58820FA61D71;
        public const Hash IS_ENTITY_IN_WATER = (Hash)0xCFB0A0D8EDD145A3;
        public const Hash IS_ENTITY_ON_SCREEN = (Hash)0xE659E47AF827484B;
        public const Hash GET_VEHICLE_ENGINE_HEALTH = (Hash)0xC45D23BAF168AAB8;
        public const Hash IS_CONTROL_JUST_PRESSED = (Hash)0x580417101DDB492F;
        public const Hash BEGIN_TEXT_COMMAND_DISPLAY_HELP = (Hash)0x8509B634FBE7DA11;
        public const Hash END_TEXT_COMMAND_DISPLAY_HELP = (Hash)0x238FFE5C7B0498A6;
    }

    internal enum DutyState { Off, Starting, On }

    internal enum CalloutKind { None, Pursuit, Fight, Robbery, Theft, Stop, Gang, Crew, Murder, Brawl }   // the last four: big callouts (PoliceMenu.cs)

    internal sealed class Suspect
    {
        public Ped Ped;
        public int Blip;
        public bool Armed, Surrendered, Downed, WasDowned, Cuffed, Dead, Escaped, BailedOut, Fleeing;
        public bool Innocent;   // stopped by the police menu with nothing against them: no pay for the arrest
        public int FarSince, StoppedSince, ExitOrderedAt, NextAimRoll;
        public bool Resolved { get { return Cuffed || Dead || Escaped; } }
    }

    public partial class KhmerVoiceScript
    {
        // ---- settings ----
        private bool _dutyUniform = true;
        private int _dutyPay = 500;
        private int _dutyCalloutMs = 90000;

        // ---- duty state ----
        private DutyState _duty;
        private int _dutySince, _dutyArrests, _dutyEarned, _nextDutyRefresh;
        private bool _dutyDied, _dutyAutoWas;
        private string _dutyCashStat;          // the story character's cash stat, for pay while the officer is played
        private int _copModel, _savedMaxWanted = 5;
        private Ped _storyPed, _copPed;        // with the uniform: the hidden story character and the officer the player plays
        private Vehicle _dutyCar;
        private int _dutyCarModel, _dutyCarBlip, _dutyCarSince;

        // ---- callout state ----
        private CalloutKind _callout;
        private bool _callLoading, _callArrived, _fightStarted;
        private int _callSince, _nextCallout, _callBlip, _callCarModel, _nextShout;
        private readonly List<int> _callPedModels = new List<int>();
        private Vector3 _callPos;
        private float _callHeading;
        private Vehicle _callCar;
        private readonly List<Suspect> _suspects = new List<Suspect>();
        private readonly List<Ped> _callExtras = new List<Ped>();   // people at a callout who aren't suspects (a murder victim)

        private const int RelCompanion = 0;
        private static readonly int CopGroup = unchecked((int)0xA49E591C), PlayerGroup = 0x6F0783F5;
        private const int ControlContext = 51;   // E

        private static readonly string[] CriminalModels =
            { "g_m_y_mexgoon_01", "g_m_y_ballaeast_01", "g_m_y_famca_01", "g_m_y_salvagoon_01", "a_m_y_stbla_01", "a_m_y_downtown_01", "g_m_y_lost_01" };
        private static readonly string[] GetawayCars = { "sultan", "buffalo", "tailgater", "futo", "blista", "penumbra", "fugitive", "oracle" };
        private static readonly string[] DutyLoadout =
            { "WEAPON_NIGHTSTICK", "WEAPON_FLASHLIGHT", "WEAPON_STUNGUN", "WEAPON_COMBATPISTOL", "WEAPON_PUMPSHOTGUN", "WEAPON_CARBINERIFLE" };

        private void LoadDutySettings(ScriptSettings s)
        {
            _dutyUniform = s.GetValue("Emergency", "DutyUniform", _dutyUniform);
            _dutyPay = Math.Max(0, s.GetValue("Emergency", "DutyPayPerArrest", _dutyPay));
            _dutyCalloutMs = Math.Max(20, s.GetValue("Emergency", "DutyCalloutSeconds", _dutyCalloutMs / 1000)) * 1000;
            LoadPoliceWorkSettings(s);
        }

        private bool OnDuty { get { return _duty != DutyState.Off; } }

        /// <summary>The hidden story character must not speak or react while it waits.</summary>
        private bool IsParkedStoryPed(Ped p) { return _storyPed != null && p != null && p.Handle == _storyPed.Handle; }

        private string DutyStatusText()
        {
            if (_duty == DutyState.Off) return "~c~off duty";
            return _dutyArrests + " arrest(s), $" + _dutyEarned.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        }

        private void SetDuty(bool on)
        {
            if (on) StartDuty(); else EndDuty("You're off duty.");
        }

        // ------------------------------------------------------------ going on duty

        private void StartDuty()
        {
            if (_duty != DutyState.Off) return;
            if (_thief) { Notify("Turn off ~o~thief mode~s~ first."); return; }
            Ped p = PlayerPed();
            if (!PedExists(p) || p.IsDead) return;
            if (Function.Call<bool>(EN.GET_MISSION_FLAG)) { Notify("Finish or quit the story mission first."); return; }
            if (Function.Call<bool>(EN.IS_PLAYER_SWITCH_IN_PROGRESS) || Function.Call<bool>(EN.IS_CUTSCENE_ACTIVE)) { Notify("Try again in a moment."); return; }

            _teamAnnounced = false; _teamFails = 0; _teamRetryAt = 0;   // the police team comes with each new shift
            _dutyCashStat = CashStat();
            _savedMaxWanted = Function.Call<int>(PD.GET_MAX_WANTED_LEVEL);
            _dutyArrests = 0; _dutyEarned = 0; _dutyDied = false;
            _dutySince = Game.GameTime;
            _storyPed = null; _copPed = null;

            // Only a story character changes into the officer: another mod's model is left as it is.
            _copModel = HashKey("s_m_y_cop_01");
            if (_dutyUniform && _dutyCashStat != null && Function.Call<bool>(PD.IS_MODEL_IN_CDIMAGE, _copModel))
            {
                Function.Call(EN.REQUEST_MODEL, _copModel);
                _duty = DutyState.Starting;
                return;
            }
            FinishStart(false);
        }

        private void FinishStart(bool uniform)
        {
            if (uniform && !TakeOverOfficer()) Notify("~c~The uniform couldn't be put on - you're on duty as yourself.");
            Ped p = PlayerPed();
            Function.Call(CM.SET_PED_ARMOUR, p.Handle, 100);
            foreach (string w in DutyLoadout)
                Function.Call(EN.GIVE_WEAPON_TO_PED, p.Handle, HashKey(w), w == "WEAPON_STUNGUN" ? 1 : 250, false, false);

            ApplyCopFriendly(true);
            RequestDict("mp_arresting");   // the handcuffed pose
            _dutyAutoWas = _emAuto;
            _emAuto = false;               // the mod's own automatic police and ambulance calls would crowd the callouts
            _duty = DutyState.On;
            _nextCallout = Game.GameTime + 20000 + _rng.Next(10000);

            _dutyCarModel = PickPoliceCar();
            Function.Call(EN.REQUEST_MODEL, _dutyCarModel);
            _dutyCarSince = Game.GameTime;

            Radio(1, "You're on duty. Stand by for calls.");
            Notify("~b~On duty.~s~ Your police car is on its way. Aim at a suspect to make them give up, then press ~y~E~s~ to cuff them.");
        }

        /// <summary>A police officer ped takes the story character's place (and seat); the story character waits hidden,
        /// frozen and unharmed, with everything they carry.</summary>
        private bool TakeOverOfficer()
        {
            Ped story = PlayerPed();
            if (!PedExists(story)) return false;
            Vector3 at = story.Position;
            float heading = Function.Call<float>(PD.GET_ENTITY_HEADING, story.Handle);
            Vehicle v; int seat;
            SeatOf(story, out v, out seat);

            Ped cop = Function.Call<Ped>(PD.CREATE_PED, 6, _copModel, at.X, at.Y, at.Z - 1f, heading, false, false);
            Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _copModel);
            if (!PedExists(cop)) return false;

            if (VehExists(v)) Function.Call(PD.CLEAR_PED_TASKS_IMMEDIATELY, story.Handle);   // out of the seat, for the officer
            Function.Call(PD.CHANGE_PLAYER_PED, PlayerId(), cop.Handle, false, false);
            Function.Call(PD.SET_PED_RELATIONSHIP_GROUP_HASH, cop.Handle, PlayerGroup);
            if (VehExists(v)) Function.Call(CM.SET_PED_INTO_VEHICLE, cop.Handle, v.Handle, seat);

            Function.Call(PD.SET_ENTITY_AS_MISSION_ENTITY, story.Handle, true, true);   // kept, never cleaned up by the game
            Park(story, true);
            _storyPed = story;
            _copPed = cop;
            return true;
        }

        private static void SeatOf(Ped p, out Vehicle v, out int seat)
        {
            v = null; seat = -1;
            if (!Function.Call<bool>(SB.IS_PED_IN_ANY_VEHICLE, p.Handle, false)) return;
            v = CarOf(p.Handle, false);
            if (!VehExists(v)) { v = null; return; }
            for (int s = -1; s < 8; s++)
                if (Function.Call<int>(PD.GET_PED_IN_VEHICLE_SEAT, v.Handle, s, 0) == p.Handle) { seat = s; return; }
        }

        /// <summary>Hides and freezes the waiting story character, or brings them back.</summary>
        private static void Park(Ped p, bool hide)
        {
            int h = p.Handle;
            Function.Call(PD.SET_ENTITY_VISIBLE, h, !hide, false);
            Function.Call(PD.SET_ENTITY_COLLISION, h, !hide, !hide);
            Function.Call(PD.FREEZE_ENTITY_POSITION, h, hide);
            Function.Call(CM.SET_ENTITY_INVINCIBLE, h, hide, false);
            Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, h, hide);
        }

        private void ApplyCopFriendly(bool on)
        {
            int id = PlayerId();
            Function.Call(PD.SET_POLICE_IGNORE_PLAYER, id, on);
            Function.Call(PD.SET_DISPATCH_COPS_FOR_PLAYER, id, !on);
            Function.Call(PD.SET_WANTED_LEVEL_MULTIPLIER, on ? 0f : 1f);
            if (on)
            {
                Function.Call(CM.CLEAR_PLAYER_WANTED_LEVEL, id);
                Function.Call(CM.SET_MAX_WANTED_LEVEL, 0);
                Function.Call(PD.SET_RELATIONSHIP_BETWEEN_GROUPS, RelCompanion, CopGroup, PlayerGroup);
                Function.Call(PD.SET_RELATIONSHIP_BETWEEN_GROUPS, RelCompanion, PlayerGroup, CopGroup);
            }
            else
            {
                Function.Call(CM.SET_MAX_WANTED_LEVEL, _neverWanted ? 0 : (_savedMaxWanted > 0 ? _savedMaxWanted : 5));
                Function.Call(PD.CLEAR_RELATIONSHIP_BETWEEN_GROUPS, RelCompanion, CopGroup, PlayerGroup);
                Function.Call(PD.CLEAR_RELATIONSHIP_BETWEEN_GROUPS, RelCompanion, PlayerGroup, CopGroup);
            }
        }

        // ------------------------------------------------------------ going off duty

        private void EndDuty(string why)
        {
            if (_duty == DutyState.Off) return;
            if (_duty == DutyState.Starting)
            {
                Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _copModel);
                _duty = DutyState.Off;
                return;
            }
            Teardown();
            Notify("~b~" + why + "~s~ Arrests: " + _dutyArrests + ", earned ~g~$" +
                   _dutyEarned.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + "~s~.");
        }

        /// <summary>Off duty right now (also when the script stops): callout and car released, police back to normal,
        /// and the story character takes over again where the officer is.</summary>
        private void Teardown()
        {
            try { EndCallout(false, true); } catch { }
            try { if (_tsCar != null) TsLetGo(false, true); if (_psPed != null) PsLetGo(false); RemovePartner(); _pmOpen = false; } catch { }
            try { EndPoliceWork(); } catch { }
            try { ReleaseDutyCar(); } catch { }
            ApplyCopFriendly(false);
            _emAuto = _dutyAutoWas;
            if (_storyPed != null) GiveBackStoryCharacter();
            _duty = DutyState.Off;
        }

        private void GiveBackStoryCharacter()
        {
            Ped story = _storyPed, cop = _copPed;
            _storyPed = null; _copPed = null;
            Ped current = PlayerPed();
            if (!PedExists(current)) return;
            // Only if the player still plays the officer: after a reload or a story switch the game has its own player
            // again, and what is left of duty goes (never the player).
            if (cop == null || !PedExists(cop) || current.Handle != cop.Handle)
            {
                if (PedExists(story) && story.Handle != current.Handle) WithHandle(PD.DELETE_PED, story.Handle);
                if (cop != null && PedExists(cop) && cop.Handle != current.Handle) WithHandle(PD.DELETE_PED, cop.Handle);
                return;
            }
            if (!PedExists(story)) { Notify("~r~Your character couldn't be brought back.~s~ Switch character to continue."); return; }

            Vehicle v; int seat;
            SeatOf(cop, out v, out seat);
            Vector3 at = cop.Position;
            float heading = Function.Call<float>(PD.GET_ENTITY_HEADING, cop.Handle);
            Park(story, false);
            if (VehExists(v))
            {
                Function.Call(PD.CLEAR_PED_TASKS_IMMEDIATELY, cop.Handle);
                Function.Call(CM.SET_PED_INTO_VEHICLE, story.Handle, v.Handle, seat);
            }
            else
            {
                Function.Call(PD.SET_ENTITY_COORDS, story.Handle, at.X, at.Y, at.Z - 1f, false, false, false, false);
                Function.Call(PD.SET_ENTITY_HEADING, story.Handle, heading);
            }
            Function.Call(PD.CHANGE_PLAYER_PED, PlayerId(), story.Handle, false, false);
            WithHandle(PD.DELETE_PED, cop.Handle);
        }

        /// <summary>The script is stopping: put everything back now.</summary>
        private void EndDutyNow()
        {
            if (_duty == DutyState.Off) return;
            if (_duty == DutyState.Starting) { Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _copModel); _duty = DutyState.Off; return; }
            Teardown();
        }

        // ------------------------------------------------------------ every frame

        private void UpdateDuty(int now)
        {
            if (_duty == DutyState.Off) return;
            Ped p = PlayerPed();
            if (!PedExists(p)) return;

            if (_duty == DutyState.Starting)
            {
                if (Function.Call<bool>(EN.HAS_MODEL_LOADED, _copModel)) FinishStart(true);
                else if (now - _dutySince > 10000) { Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _copModel); FinishStart(false); }
                return;
            }

            // Duty ends by itself for story missions and after dying.
            if (Function.Call<bool>(EN.GET_MISSION_FLAG)) { EndDuty("A story mission started - you're off duty."); return; }
            if (Function.Call<bool>(PD.IS_PLAYER_DEAD, PlayerId()) || p.IsDead) { _dutyDied = true; return; }
            if (_dutyDied) { EndDuty("You were taken to hospital - you're off duty."); return; }

            // While the officer is played, the character wheel would leave the story character hidden: keep it closed.
            if (_storyPed != null)
            {
                Function.Call(CM.DISABLE_CONTROL_ACTION, 0, 19, true);
                for (int a = 166; a <= 169; a++) Function.Call(CM.DISABLE_CONTROL_ACTION, 0, a, true);
            }
            Function.Call(PD.SET_WANTED_LEVEL_MULTIPLIER, 0f);   // the game's own scripts reset it
            if (now >= _nextDutyRefresh)
            {
                _nextDutyRefresh = now + 1000;
                Function.Call(PD.SET_POLICE_IGNORE_PLAYER, PlayerId(), true);
                Function.Call(CM.SET_MAX_WANTED_LEVEL, 0);
                if (Function.Call<int>(EN.GET_PLAYER_WANTED_LEVEL, PlayerId()) > 0) Function.Call(CM.CLEAR_PLAYER_WANTED_LEVEL, PlayerId());
            }

            UpdateDutyCar(p, now);

            if (_callout == CalloutKind.None)
            {
                bool busy = Function.Call<bool>(EN.IS_CUTSCENE_ACTIVE) || Function.Call<bool>(EN.IS_PLAYER_SWITCH_IN_PROGRESS);
                if (now >= _nextCallout && !busy && !_cpActive && _tsCar == null && _psPed == null)   // a checkpoint or a stop keeps the radio quiet
                    StartCallout(p, _bigCallouts && _rng.Next(100) < 25 ? BigKind() : (CalloutKind)(1 + _rng.Next(4)));
            }
            else UpdateCallout(p, now);

            UpdatePoliceWork(p, now, UpdateArrestPrompt(p));
            UpdatePoliceMenu(p, now);
        }

        // ------------------------------------------------------------ the police car

        private void UpdateDutyCar(Ped p, int now)
        {
            if (_dutyCarModel != 0 && !VehExists(_dutyCar))
            {
                if (!Function.Call<bool>(EN.HAS_MODEL_LOADED, _dutyCarModel))
                {
                    if (now - _dutyCarSince > 8000) { Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _dutyCarModel); _dutyCarModel = 0; }
                    return;
                }
                Vector3 at; float heading;
                TruckSpot(p, out at, out heading);   // a clear road spot 8-40 m away, never on the player
                _dutyCar = Function.Call<Vehicle>(EN.CREATE_VEHICLE, _dutyCarModel, at.X, at.Y, at.Z, heading, false, false, false);
                Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _dutyCarModel);
                _dutyCarModel = 0;
                if (!VehExists(_dutyCar)) return;
                Function.Call(EN.SET_VEHICLE_ON_GROUND_PROPERLY, _dutyCar.Handle, 5f);
                Function.Call(PW.SET_VEHICLE_DISABLE_TOWING, _dutyCar.Handle, true);   // never on a tow hook
                ApplyPolicePlate(_dutyCar);
                _dutyCarBlip = Function.Call<int>(EN.ADD_BLIP_FOR_ENTITY, _dutyCar.Handle);
                Function.Call(PD.SET_BLIP_SPRITE, _dutyCarBlip, 56);
                Function.Call(EN.SET_BLIP_COLOUR, _dutyCarBlip, 3);
                return;
            }
            // the car's blip goes once the player has got in
            if (_dutyCarBlip != 0 && VehExists(_dutyCar) && Function.Call<bool>(EN.IS_PED_IN_VEHICLE, p.Handle, _dutyCar.Handle, false))
                RemoveBlip(ref _dutyCarBlip);
        }

        private void ReleaseDutyCar()
        {
            RemoveBlip(ref _dutyCarBlip);
            if (_dutyCarModel != 0) { Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _dutyCarModel); _dutyCarModel = 0; }
            if (VehExists(_dutyCar)) WithHandle(EN.SET_VEHICLE_AS_NO_LONGER_NEEDED, _dutyCar.Handle);
            _dutyCar = null;
        }

        private void RemoveBlip(ref int blip)
        {
            if (blip != 0 && Function.Call<bool>(EN.DOES_BLIP_EXIST, blip)) WithHandle(EN.REMOVE_BLIP, blip);
            blip = 0;
        }

        // ------------------------------------------------------------ callouts

        private void StartCallout(Ped p, CalloutKind kind)
        {
            if (!FindCalloutSpot(p.Position, out _callPos, out _callHeading)) { _nextCallout = Game.GameTime + 15000; return; }
            _callPedModels.Clear();
            int count = kind == CalloutKind.Pursuit || kind == CalloutKind.Theft ? 1 : kind == CalloutKind.Gang || kind == CalloutKind.Brawl ? 4 : kind == CalloutKind.Crew ? 3 : 2;
            for (int i = 0; i < count; i++)
            {
                int m = HashKey(CriminalModels[_rng.Next(CriminalModels.Length)]);
                if (!Function.Call<bool>(PD.IS_MODEL_IN_CDIMAGE, m)) m = HashKey("a_m_y_downtown_01");
                _callPedModels.Add(m);
                Function.Call(EN.REQUEST_MODEL, m);
            }
            _callCarModel = 0;
            if (kind == CalloutKind.Pursuit)
            {
                _callCarModel = HashKey(GetawayCars[_rng.Next(GetawayCars.Length)]);
                if (!Function.Call<bool>(EN.IS_MODEL_VALID, _callCarModel)) _callCarModel = HashKey("sultan");
                Function.Call(EN.REQUEST_MODEL, _callCarModel);
            }
            _callout = kind;
            _callLoading = true;
            _callArrived = false;
            _fightStarted = false;
            _callSince = Game.GameTime;
        }

        private bool FindCalloutSpot(Vector3 from, out Vector3 pos, out float heading)
        {
            for (int i = 0; i < 12; i++)
            {
                double a = _rng.NextDouble() * Math.PI * 2;
                float d = 200f + (float)_rng.NextDouble() * 150f;
                float x = from.X + (float)Math.Cos(a) * d, y = from.Y + (float)Math.Sin(a) * d;
                var outPos = new OutputArgument();
                var outHead = new OutputArgument();
                if (!Function.Call<bool>(EN.GET_CLOSEST_VEHICLE_NODE_WITH_HEADING, x, y, from.Z, outPos, outHead, 1, 3f, 0)) continue;
                Vector3 node = outPos.GetResult<Vector3>();
                float dist = node.DistanceTo(from);
                if (dist < 140f || dist > 420f) continue;
                pos = node;
                heading = outHead.GetResult<float>();
                return true;
            }
            pos = Vector3.Zero;
            heading = 0f;
            return false;
        }

        private void SpawnCallout(Ped p)
        {
            _callLoading = false;
            _suspects.Clear();
            if (_callout == CalloutKind.Pursuit)
            {
                _callCar = Function.Call<Vehicle>(EN.CREATE_VEHICLE, _callCarModel, _callPos.X, _callPos.Y, _callPos.Z, _callHeading, false, false, false);
                if (!VehExists(_callCar)) { ReleaseCalloutModels(); EndCallout(false, true); return; }
                Function.Call(EN.SET_VEHICLE_ON_GROUND_PROPERLY, _callCar.Handle, 5f);
                Ped driver = Function.Call<Ped>(EN.CREATE_PED_INSIDE_VEHICLE, _callCar.Handle, 4, _callPedModels[0], -1, false, false);
                if (!PedExists(driver)) { ReleaseCalloutModels(); EndCallout(false, true); return; }
                PrepareSuspect(driver, false);
                Function.Call(EN.SET_DRIVER_ABILITY, driver.Handle, 1f);
                Function.Call(EN.TASK_VEHICLE_DRIVE_WANDER, driver.Handle, _callCar.Handle, 22f, DriveStyleNormal);
                _suspects.Add(new Suspect { Ped = driver });
                _callBlip = Function.Call<int>(EN.ADD_BLIP_FOR_ENTITY, _callCar.Handle);
            }
            else
            {
                Vector3 spot = _callPos;
                var safe = new OutputArgument();
                if (Function.Call<bool>(PD.GET_SAFE_COORD_FOR_PED, _callPos.X, _callPos.Y, _callPos.Z, true, safe, 16))
                {
                    Vector3 s = safe.GetResult<Vector3>();
                    if (s != Vector3.Zero && s.DistanceTo(_callPos) < 40f) spot = s;
                }
                _callPos = spot;
                for (int i = 0; i < _callPedModels.Count; i++)
                {
                    Vector3 at = _callPedModels.Count <= 2 ? spot + new Vector3(i == 0 ? -0.8f : 0.8f, 0f, 0f)
                        : spot + new Vector3((float)Math.Cos(i * 2 * Math.PI / _callPedModels.Count) * 2f, (float)Math.Sin(i * 2 * Math.PI / _callPedModels.Count) * 2f, 0f);
                    Ped ped = Function.Call<Ped>(PD.CREATE_PED, 4, _callPedModels[i], at.X, at.Y, at.Z, _callHeading + (i % 2 == 0 ? 90f : 270f), false, false);
                    if (!PedExists(ped)) continue;
                    if (_callout == CalloutKind.Murder && i == 1)
                    {
                        // the victim: already dead when the police arrive
                        Function.Call(PM.SET_ENTITY_HEALTH, ped.Handle, 0);
                        _callExtras.Add(ped);
                        continue;
                    }
                    bool armed = _callout == CalloutKind.Robbery || _callout == CalloutKind.Crew || _callout == CalloutKind.Gang;
                    PrepareSuspect(ped, armed);
                    if (_callout == CalloutKind.Murder) Function.Call(EN.GIVE_WEAPON_TO_PED, ped.Handle, HashKey("WEAPON_KNIFE"), 1, false, true);
                    if (_callout == CalloutKind.Gang && i >= 2) Function.Call(EN.GIVE_WEAPON_TO_PED, ped.Handle, HashKey("WEAPON_MICROSMG"), 240, false, true);
                    // waiting for the officer; a fight starts when the player comes close, so they see it
                    Function.Call(EN.TASK_START_SCENARIO_IN_PLACE, ped.Handle, "WORLD_HUMAN_STAND_IMPATIENT", 0, true);
                    _suspects.Add(new Suspect { Ped = ped, Armed = armed || _callout == CalloutKind.Murder });
                }
                if (_suspects.Count == 0) { ReleaseCalloutModels(); EndCallout(false, true); return; }
                _callBlip = Function.Call<int>(PD.ADD_BLIP_FOR_COORD, spot.X, spot.Y, spot.Z);
            }
            ReleaseCalloutModels();

            Function.Call(EN.SET_BLIP_COLOUR, _callBlip, 1);
            Function.Call(PD.SET_BLIP_AS_SHORT_RANGE, _callBlip, false);
            Function.Call(PD.SET_BLIP_ROUTE, _callBlip, true);

            string where = PlaceName(_callPos);
            switch (_callout)
            {
                case CalloutKind.Pursuit:
                    Radio(2, "A stolen car is fleeing! Any unit nearby, pursue!");
                    Notify("~b~Dispatch:~s~ stolen car (~r~" + VehicleName(_callCar) + "~s~) near " + where + ". Pursue it.");
                    break;
                case CalloutKind.Theft:
                    Radio(7, "A thief stole from a shop and is running away! Go and catch them!");
                    Notify("~b~Dispatch:~s~ shoplifter near " + where + ". Catch them before they get away.");
                    break;
                case CalloutKind.Fight:
                    Radio(3, "There's a street fight. Go and stop them!");
                    Notify("~b~Dispatch:~s~ street fight on " + where + ". Go and stop it.");
                    break;
                case CalloutKind.Gang:
                    Radio(13, "A gang shootout! We need more units!");
                    Notify("~b~Dispatch:~s~ ~r~gang shootout~s~ on " + where + ". Four armed gang members. ~y~Call backup~s~ (police menu).");
                    AutoBackup();
                    break;
                case CalloutKind.Crew:
                    Radio(14, "An armed robbery crew is hitting a store! Be careful!");
                    Notify("~b~Dispatch:~s~ ~r~armed robbery crew~s~ on " + where + ". Three robbers with guns.");
                    AutoBackup();
                    break;
                case CalloutKind.Murder:
                    Radio(15, "There's been a murder! The killer is still nearby!");
                    Notify("~b~Dispatch:~s~ ~r~murder~s~ on " + where + ". The killer has a knife and is still there.");
                    break;
                case CalloutKind.Brawl:
                    Radio(16, "A mass brawl! Send more units!");
                    Notify("~b~Dispatch:~s~ ~r~mass brawl~s~ on " + where + ". Four people fighting.");
                    break;
                default:
                    Radio(4, "Armed robbery! Be careful, the suspect has a gun!");
                    Notify("~b~Dispatch:~s~ armed robbery on " + where + ". ~r~The suspects are armed.");
                    break;
            }
        }

        private void ReleaseCalloutModels()
        {
            foreach (int m in _callPedModels) Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, m);
            if (_callCarModel != 0) Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _callCarModel);
            _callPedModels.Clear();
            _callCarModel = 0;
        }

        private void PrepareSuspect(Ped ped, bool armed)
        {
            int h = ped.Handle;
            Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, h, true);
            Function.Call(EN.SET_PED_KEEP_TASK, h, true);
            Function.Call(PD.SET_PED_FLEE_ATTRIBUTES, h, 0, false);
            if (armed)
            {
                Function.Call(EN.GIVE_WEAPON_TO_PED, h, HashKey("WEAPON_PISTOL"), 120, false, true);
                Function.Call(PD.SET_PED_DROPS_WEAPONS_WHEN_DEAD, h, false);
                Function.Call(PD.SET_PED_COMBAT_ATTRIBUTES, h, 5, true);    // always fight
                Function.Call(PD.SET_PED_COMBAT_ATTRIBUTES, h, 46, true);   // fight even when outgunned
            }
        }

        private void UpdateCallout(Ped p, int now)
        {
            if (_callLoading)
            {
                bool ready = _callCarModel == 0 || Function.Call<bool>(EN.HAS_MODEL_LOADED, _callCarModel);
                foreach (int m in _callPedModels) ready &= Function.Call<bool>(EN.HAS_MODEL_LOADED, m);
                if (ready) SpawnCallout(p);
                else if (now - _callSince > 10000) { ReleaseCalloutModels(); EndCallout(false, true); }
                return;
            }

            Vector3 me = p.Position;
            Vector3 scene = _callout == CalloutKind.Pursuit && VehExists(_callCar) ? _callCar.Position : _callPos;
            float toScene = me.DistanceTo(scene);

            // the fight starts as the player comes near, so the player sees it happen
            if ((_callout == CalloutKind.Fight || _callout == CalloutKind.Brawl || _callout == CalloutKind.Gang) && !_fightStarted && toScene < 120f)
            {
                _fightStarted = true;
                for (int i = 0; i + 1 < _suspects.Count; i += 2)
                    if (PedExists(_suspects[i].Ped) && PedExists(_suspects[i + 1].Ped))
                    {
                        Function.Call(PD.TASK_COMBAT_PED, _suspects[i].Ped.Handle, _suspects[i + 1].Ped.Handle, 0, 16);
                        Function.Call(PD.TASK_COMBAT_PED, _suspects[i + 1].Ped.Handle, _suspects[i].Ped.Handle, 0, 16);
                    }
            }

            if (!_callArrived && toScene < (_callout == CalloutKind.Pursuit ? 90f : 45f)) OnArrival(p);
            if (_callArrived) foreach (Suspect s in _suspects) UpdateSuspect(s, p, now);

            bool allDone = _suspects.Count > 0, anyArrest = false;
            foreach (Suspect s in _suspects) { allDone &= s.Resolved; anyArrest |= s.Cuffed || s.Dead; }
            if (allDone) { EndCallout(anyArrest, false); return; }
            if (now - _callSince > 8 * 60000) EndCallout(false, false);   // eight minutes: the trail went cold
        }

        private void OnArrival(Ped p)
        {
            _callArrived = true;
            if (_callout == CalloutKind.Pursuit)
            {
                Suspect d = _suspects.Count > 0 ? _suspects[0] : null;
                if (d != null && !d.Resolved && !d.BailedOut && PedExists(d.Ped) && VehExists(_callCar)
                    && Function.Call<bool>(EN.IS_PED_IN_VEHICLE, d.Ped.Handle, _callCar.Handle, false))
                {
                    // the driver sees the police and floors it
                    Function.Call(PD.TASK_VEHICLE_MISSION_PED_TARGET, d.Ped.Handle, _callCar.Handle, p.Handle, 8, 45f, DriveStyleEmergency, 400f, 0f, true);
                    d.Fleeing = true;
                    PlayerLine("police_shout", 1);   // "Stop! Police!"
                }
                return;
            }
            RemoveBlip(ref _callBlip);
            PlayerLine("police_shout", 1);
            foreach (Suspect s in _suspects)
            {
                if (s.Resolved || !PedExists(s.Ped)) continue;
                AddSuspectBlip(s);
                if (s.Surrendered) continue;
                if (_callout == CalloutKind.Robbery || _callout == CalloutKind.Crew) Function.Call(PD.TASK_COMBAT_PED, s.Ped.Handle, p.Handle, 0, 16);
                else if (_callout == CalloutKind.Gang || _callout == CalloutKind.Murder) { if (_rng.Next(100) < 60) Function.Call(PD.TASK_COMBAT_PED, s.Ped.Handle, p.Handle, 0, 16); else Flee(s, p); }
                else if (_callout == CalloutKind.Theft) { if (_rng.Next(100) < 15) Surrender(s, p); else Flee(s, p); }
                else if (_rng.Next(100) < 55) Surrender(s, p);
                else Flee(s, p);
            }
        }

        private void UpdateSuspect(Suspect s, Ped p, int now)
        {
            if (s.Resolved) return;
            if (!PedExists(s.Ped) || Function.Call<bool>(PD.IS_PED_DEAD_OR_DYING, s.Ped.Handle, true))
            {
                s.Dead = true;
                RemoveBlip(ref s.Blip);
                if (PedExists(s.Ped) && KilledByPlayer(s.Ped, p)) PayDuty(_dutyPay / 2, "Suspect down.");
                return;
            }
            if (s.Cuffed) return;
            int h = s.Ped.Handle;
            float dist = s.Ped.Position.DistanceTo(p.Position);

            // escaped: far away from the player for 25 s
            if (dist > (s.BailedOut || _callout != CalloutKind.Pursuit ? 300f : 450f))
            {
                if (s.FarSince == 0) s.FarSince = now;
                else if (now - s.FarSince > 25000) { s.Escaped = true; RemoveBlip(ref s.Blip); return; }
            }
            else s.FarSince = 0;

            if (Function.Call<bool>(SB.IS_PED_IN_ANY_VEHICLE, h, false))
            {
                if ((_callout != CalloutKind.Pursuit && _callout != CalloutKind.Stop) || !VehExists(_callCar)) return;
                // stopped, wrecked or upside down: the driver gets out (once; a stuck exit is forced after 4 s)
                bool stopped = s.Fleeing && Function.Call<float>(EN.GET_ENTITY_SPEED, _callCar.Handle) < 1.5f;
                if (stopped) { if (s.StoppedSince == 0) s.StoppedSince = now; }
                else s.StoppedSince = 0;
                bool wrecked = Function.Call<float>(PD.GET_VEHICLE_ENGINE_HEALTH, _callCar.Handle) < 250f
                    || Function.Call<bool>(PD.IS_ENTITY_UPSIDEDOWN, _callCar.Handle) || Function.Call<bool>(PD.IS_ENTITY_IN_WATER, _callCar.Handle);
                if (_callout == CalloutKind.Pursuit && s.ExitOrderedAt == 0 && (wrecked || (s.StoppedSince != 0 && now - s.StoppedSince > 3000)))
                {
                    Function.Call(EN.TASK_LEAVE_VEHICLE, h, _callCar.Handle, 256);
                    s.ExitOrderedAt = now;
                }
                else if (s.ExitOrderedAt != 0 && now - s.ExitOrderedAt > 4000)
                {
                    Function.Call(EN.TASK_LEAVE_VEHICLE, h, _callCar.Handle, 16);   // teleport out
                    s.ExitOrderedAt = now;
                }
                return;
            }

            if ((_callout == CalloutKind.Pursuit || _callout == CalloutKind.Stop) && !s.BailedOut)
            {
                // just out of the car: give up or run
                s.BailedOut = true;
                RemoveBlip(ref _callBlip);
                AddSuspectBlip(s);
                if (_rng.Next(100) < (_callout == CalloutKind.Stop ? 75 : 60)) Surrender(s, p); else Flee(s, p);
            }

            // tazed or knocked down: can be cuffed now, and gives up when back on their feet
            bool down = Function.Call<bool>(PD.IS_PED_BEING_STUNNED, h, 0) || Function.Call<bool>(PD.IS_PED_RAGDOLL, h);
            if (down) s.WasDowned = true;
            else if (s.WasDowned && !s.Surrendered) { s.WasDowned = false; if (_rng.Next(100) < 90) Surrender(s, p); }
            s.Downed = down;

            // aimed at: "Hands up!" - some give up, some don't
            if (!s.Surrendered && !down && dist < 30f && now >= s.NextAimRoll
                && (Function.Call<bool>(N.IS_PLAYER_FREE_AIMING_AT_ENTITY, PlayerId(), h) || Function.Call<bool>(N.IS_PLAYER_TARGETTING_ENTITY, PlayerId(), h)))
            {
                s.NextAimRoll = now + 1500;
                PlayerLine("police_shout", 3);   // "Hands up!"
                int max = s.Ped.MaxHealth, hp = s.Ped.Health;
                bool wounded = max > 100 ? (hp - 100) < (max - 100) * 0.6f : hp < max * 0.6f;   // ped health starts at 100 (dead)
                int chance = s.Armed ? (wounded ? 70 : 25) : 60;
                if (_rng.Next(100) < chance) Surrender(s, p);
            }
        }

        private bool KilledByPlayer(Ped victim, Ped player)
        {
            int src = Function.Call<int>(EN.GET_PED_SOURCE_OF_DEATH, victim.Handle);
            if (src == 0) return false;
            if (src == player.Handle) return true;
            Vehicle v = CarOf(player.Handle, true);
            return VehExists(v) && src == v.Handle;
        }

        private void Surrender(Suspect s, Ped p)
        {
            if (!PedExists(s.Ped) || s.Surrendered || Function.Call<bool>(PD.IS_PED_DEAD_OR_DYING, s.Ped.Handle, true)) return;
            s.Surrendered = true;
            s.Fleeing = false;
            int h = s.Ped.Handle;
            Function.Call(EN.CLEAR_PED_TASKS, h);
            Function.Call(PD.TASK_HANDS_UP, h, 180000, p.Handle, -1, 0);
            Function.Call(EN.SET_PED_KEEP_TASK, h, true);
            if (s.Blip != 0) Function.Call(EN.SET_BLIP_COLOUR, s.Blip, 66);   // yellow: ready to cuff
            if (_enabled && _npcVoices && Say(s.Ped, "surrender", null, true) == 0) Say(s.Ped, "fear", null, true);
            CeaseFire(h);   // backup and the partner stop shooting
        }

        private void Flee(Suspect s, Ped p)
        {
            if (!PedExists(s.Ped)) return;
            s.Fleeing = true;
            Function.Call(PD.TASK_SMART_FLEE_PED, s.Ped.Handle, p.Handle, 400f, -1, false, false);
            Function.Call(EN.SET_PED_KEEP_TASK, s.Ped.Handle, true);
        }

        private void AddSuspectBlip(Suspect s)
        {
            if (s.Blip != 0 || !PedExists(s.Ped)) return;
            s.Blip = Function.Call<int>(EN.ADD_BLIP_FOR_ENTITY, s.Ped.Handle);
            Function.Call(EN.SET_BLIP_COLOUR, s.Blip, s.Surrendered ? 66 : 1);
        }

        // ------------------------------------------------------------ arresting

        /// <summary>On foot next to a suspect who gave up (or lies tazed): "E Arrest", every frame.</summary>
        private bool UpdateArrestPrompt(Ped p)
        {
            if (_suspects.Count == 0 || Function.Call<bool>(SB.IS_PED_IN_ANY_VEHICLE, p.Handle, false)) return false;
            Suspect best = null;
            float bestDist = 2.6f;
            foreach (Suspect s in _suspects)
            {
                if (s.Resolved || !PedExists(s.Ped) || !(s.Surrendered || s.Downed)) continue;
                if (Function.Call<bool>(SB.IS_PED_IN_ANY_VEHICLE, s.Ped.Handle, false)) continue;
                float d = s.Ped.Position.DistanceTo(p.Position);
                if (d < bestDist) { bestDist = d; best = s; }
            }
            if (best == null) return false;
            HelpText("~INPUT_CONTEXT~ Arrest the suspect");
            if (Function.Call<bool>(PD.IS_CONTROL_JUST_PRESSED, 0, ControlContext)) Cuff(best);
            return true;
        }

        private void Cuff(Suspect s)
        {
            int h = s.Ped.Handle;
            s.Cuffed = true;
            RemoveBlip(ref s.Blip);
            Function.Call(EN.CLEAR_PED_TASKS, h);
            Function.Call(PD.SET_ENABLE_HANDCUFFS, h, true);
            Function.Call(PD.SET_PED_CAN_RAGDOLL, h, false);
            RequestDict("mp_arresting");
            if (DictReady("mp_arresting"))
                Function.Call(PD.TASK_PLAY_ANIM, h, "mp_arresting", "idle", 8f, -8f, -1, 49, 0f, false, false, false);
            else
                Function.Call(PD.TASK_HANDS_UP, h, 180000, PlayerPed().Handle, -1, 0);
            Function.Call(EN.SET_PED_KEEP_TASK, h, true);
            PlayerLine("police_shout", 6);   // "You're under arrest!"
            if (s.Innocent) Notify("~y~They hadn't done anything~s~ - no pay for this arrest.");
            else { _dutyArrests++; PayDuty(_dutyPay, "Suspect arrested."); }
            TakeIntoCustody(s.Ped);
        }

        private void HelpText(string text)
        {
            Function.Call(PD.BEGIN_TEXT_COMMAND_DISPLAY_HELP, "STRING");
            Function.Call(CM.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text);
            Function.Call(PD.END_TEXT_COMMAND_DISPLAY_HELP, 0, false, false, -1);
        }

        /// <summary>Pays the story character: the saved stat while the officer is played, else the current character's.</summary>
        private void PayDuty(int amount, string what)
        {
            string stat = _storyPed != null ? _dutyCashStat : CashStat();
            bool paid = false;
            if (amount > 0 && stat != null)
            {
                int key = HashKey(stat);
                var cash = new OutputArgument();
                if (Function.Call<bool>(MN.STAT_GET_INT, key, cash, -1))
                {
                    long next = Math.Min(int.MaxValue, (long)cash.GetResult<int>() + amount);
                    Function.Call(MN.STAT_SET_INT, key, (int)next, true);
                    paid = true;
                }
            }
            if (!paid) { Notify("~g~" + what + (amount > 0 ? "~s~ (pay only goes to Michael, Franklin or Trevor)" : "")); return; }
            _dutyEarned += amount;
            Notify("~g~" + what + " +$" + amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture));
        }

        /// <summary>Callout over: thanks or "got away" on the radio; cuffed suspects are taken away once out of sight.</summary>
        private void EndCallout(bool success, bool quiet)
        {
            RemoveBlip(ref _callBlip);
            foreach (Ped x in _callExtras) if (PedExists(x)) WithHandle(EN.SET_PED_AS_NO_LONGER_NEEDED, x.Handle);
            _callExtras.Clear();
            foreach (Suspect s in _suspects)
            {
                RemoveBlip(ref s.Blip);
                if (!PedExists(s.Ped)) continue;
                if (s.Cuffed) continue;   // in custody (PoliceWork.cs)
                Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, s.Ped.Handle, false);
                WithHandle(EN.SET_PED_AS_NO_LONGER_NEEDED, s.Ped.Handle);
            }
            _suspects.Clear();
            if (VehExists(_callCar)) WithHandle(EN.SET_VEHICLE_AS_NO_LONGER_NEEDED, _callCar.Handle);
            _callCar = null;
            if (_callLoading) ReleaseCalloutModels();
            _callLoading = false;
            bool hadCallout = _callout != CalloutKind.None;
            _callout = CalloutKind.None;
            _nextCallout = Game.GameTime + (int)(_dutyCalloutMs * (0.75 + _rng.NextDouble() * 0.5));
            if (quiet || !hadCallout) return;
            if (success) Radio(5, "Copy that. Good work!");
            else { Radio(6, "The suspect got away. Return to patrol."); Notify("~b~Dispatch:~s~ the suspect got away."); }
        }

        private void NextCalloutNow()
        {
            if (_duty != DutyState.On) { Notify("Go on duty first."); return; }
            if (_cpActive) { Notify("Pack up the checkpoint first."); return; }
            if (_callout != CalloutKind.None) EndCallout(false, true);
            _nextCallout = Game.GameTime;
        }

        // ------------------------------------------------------------ radio and names

        /// <summary>The dispatcher on the radio: a Khmer line from phrases.tsv (category "dispatch") at full volume,
        /// with a "Dispatch:" subtitle; just the subtitle when voices are off or the clip is missing.</summary>
        private void Radio(int index, string english)
        {
            Phrase ph = null;
            List<Phrase> list;
            if (_phrases.TryGetValue("dispatch", out list) && index >= 1 && index <= list.Count) ph = list[index - 1];
            string voice = null;
            foreach (string v in _femaleVoices) if (Path.GetFileName(v).Equals("female_a", StringComparison.OrdinalIgnoreCase)) voice = v;
            if (voice == null && _femaleVoices.Count > 0) voice = _femaleVoices[0];
            string file = ph != null && voice != null ? Path.Combine(voice, "dispatch_" + ph.Index + ".mp3") : null;
            int ms = ph != null ? EstimateMs(ph) + 800 : 4000;
            if (_enabled && _audio != null && file != null && File.Exists(file))
            {
                int ch = FreeChannel(true);
                if (ch >= 0)
                {
                    if (_chanPed[ch] != null) StopTalking(_chanPed[ch]);
                    _chanPed[ch] = PlayerPed();   // follows the player: always full volume
                    _chanVol[ch] = _masterVolume;
                    _audio.Play(ch, file, _masterVolume);
                }
            }
            if (ph != null && _probeState == 0) ShowKhmerText(ph, ms);
            if (_subtitles == "off" || _probeState != 0) return;
            string text = ph == null ? english
                : _subtitles == "roman" ? ph.Roman : _subtitles == "english" ? ph.English : ph.Roman + " ~c~(" + ph.English + ")";
            MarkOwnSubtitle(ms, "~b~Dispatch:~w~ ");
            try { GTA.UI.Screen.ShowSubtitle("~b~Dispatch:~w~ " + text, ms); }
            catch (Exception ex) { LogError("subtitle", ex); }
        }

        /// <summary>The player (the officer) says a numbered line, in the player's voice.</summary>
        private void PlayerLine(string category, int index)
        {
            if (!_enabled || !_playerSpeaks || Game.GameTime < _nextShout) return;
            List<Phrase> list;
            if (!_phrases.TryGetValue(category, out list) || index < 1 || index > list.Count) return;
            _nextShout = Game.GameTime + 3500;
            string pv = Path.Combine(Path.Combine(_root, "voices"), _playerVoice);
            SayPhrase(PlayerPed(), list[index - 1], Directory.Exists(pv) ? pv : null, true, 3500);
        }

        /// <summary>"Grove St, Davis": the street and area of a spot, for the dispatcher's message.</summary>
        private static string PlaceName(Vector3 at)
        {
            string street = "";
            try
            {
                var st = new OutputArgument();
                var cross = new OutputArgument();
                Function.Call(PD.GET_STREET_NAME_AT_COORD, at.X, at.Y, at.Z, st, cross);
                street = Function.Call<string>(PD.GET_STREET_NAME_FROM_HASH_KEY, st.GetResult<int>()) ?? "";
            }
            catch { }
            string zone = "";
            try
            {
                string code = Function.Call<string>(PD.GET_NAME_OF_ZONE, at.X, at.Y, at.Z);
                if (!string.IsNullOrEmpty(code)) zone = Game.GetLocalizedString(code) ?? "";
            }
            catch { }
            if (street.Length > 0 && zone.Length > 0) return street + ", " + zone;
            return street.Length > 0 ? street : zone.Length > 0 ? zone : "your area";
        }

        private static string VehicleName(Vehicle v)
        {
            try { return VehExists(v) ? v.LocalizedName : "car"; } catch { return "car"; }
        }
    }
}
