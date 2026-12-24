// KhmerVoice - thief mode (menu: Thief mode; KhmerVoice.ini [Thief]). The criminal counterpart of police duty: a Khmer
// boss phones with jobs, or the player picks one from the menu:
//  - Shop: the game's own hold-up does the robbery (aim at the clerk); the mod adds the job, Khmer clerk lines and a bonus.
//  - ATM: press G at an ATM to smash it open (the game's own ATM screen keeps E); its alarm calls the police.
//  - Car / Motorbike to order: find the wanted model, steal it (the game plays the break-in and hotwire) and deliver it.
//  - Pickpocket: E right behind someone; they may notice, shout in Khmer and call the police.
//  - House / Apartment: pick the lock at a real door, search the rooms (a fade, nothing under the map), get out.
//  - Bank: a Fleeca branch gets tellers; hold one up, cut the vault open with G, grab the cash with E, escape the police.
// Loot is paid to Michael, Franklin or Trevor once the player has escaped (no stars, away from the scene); death or arrest
// loses it. Thief mode and police duty never run together, and nothing runs during story missions.
// Places come from the game's own data (shops, ATMs, bank doors) and public references, checked independently.
using System;
using System.Collections.Generic;
using System.IO;
using GTA;
using GTA.Math;
using GTA.Native;

namespace KhmerVoice
{
    /// <summary>Natives of thief mode (every hash checked against ScriptHookVDotNet Enhanced's Hash enum).</summary>
    internal static class TH
    {
        public const Hash SET_PLAYER_WANTED_LEVEL = (Hash)0x39FF19C64EF7DA5B;
        public const Hash SET_PLAYER_WANTED_LEVEL_NOW = (Hash)0xE0A7D1E497FFCD6F;
        public const Hash SET_PLAYER_WANTED_CENTRE_POSITION = (Hash)0x520E541A97A13354;
        public const Hash IS_PLAYER_BEING_ARRESTED = (Hash)0x388A47C51ABDAC8E;
        public const Hash GET_CLOSEST_OBJECT_OF_TYPE = (Hash)0xE143FA2249364369;
        public const Hash HAS_OBJECT_BEEN_BROKEN = (Hash)0x8ABFB70C49CC43E2;
        public const Hash REQUEST_ANIM_DICT = (Hash)0xD3BD40951412FEF6;
        public const Hash HAS_ANIM_DICT_LOADED = (Hash)0xD031A9162D01088C;
        public const Hash REMOVE_ANIM_DICT = (Hash)0xF66A602F829E2A06;
        public const Hash DOES_ANIM_DICT_EXIST = (Hash)0x2DA49C3B79856961;
        public const Hash IS_ENTITY_PLAYING_ANIM = (Hash)0x1F0B79228E461EC9;
        public const Hash TASK_PLAY_ANIM = (Hash)0xEA47FE3719165B94;
        public const Hash STOP_ANIM_TASK = (Hash)0x97FF36A1D40EA00A;
        public const Hash TASK_COWER = (Hash)0x3EB1FE9E8E908E15;
        public const Hash TASK_HANDS_UP = (Hash)0xF2EAB31979A7F910;
        public const Hash TASK_SMART_FLEE_PED = (Hash)0x22B0D0E37CCB840D;
        public const Hash TASK_COMBAT_PED = (Hash)0xF166E48407BAC484;
        public const Hash TASK_USE_MOBILE_PHONE_TIMED = (Hash)0x5EE02954A14C69DB;
        public const Hash TASK_TURN_PED_TO_FACE_ENTITY = (Hash)0x5AD23D40115353AC;
        public const Hash TASK_START_SCENARIO_IN_PLACE = (Hash)0x142A02425FF02BD9;
        public const Hash TASK_LEAVE_VEHICLE = (Hash)0xD3DBCE61A490BE02;
        public const Hash CLEAR_PED_TASKS_IMMEDIATELY = (Hash)0xAAA34F8A7CB32098;
        public const Hash IS_PED_ARMED = (Hash)0x475768A975D5AD17;
        public const Hash IS_PED_SHOOTING = (Hash)0x34616828CD07F1A1;
        public const Hash IS_PED_FLEEING = (Hash)0xBBCCE00B381F8482;
        public const Hash IS_PED_RAGDOLL = (Hash)0x47E4E977581C5B55;
        public const Hash IS_PED_DEAD_OR_DYING = (Hash)0x3317DEDB88C95038;
        public const Hash IS_PED_RUNNING = (Hash)0xC5286FFC176F28A2;
        public const Hash IS_PED_SPRINTING = (Hash)0x57E457CD2C0FC168;
        public const Hash GET_PED_STEALTH_MOVEMENT = (Hash)0x7C2AC9CA66575FBF;
        public const Hash IS_PED_IN_ANY_VEHICLE = (Hash)0x997ABD671D25CA0B;
        public const Hash HAS_ENTITY_CLEAR_LOS_TO_ENTITY = (Hash)0xFCDFF7B72D23A1AC;
        public const Hash IS_PED_FACING_PED = (Hash)0xD71649DB0A545AA3;
        public const Hash GET_OFFSET_FROM_ENTITY_GIVEN_WORLD_COORDS = (Hash)0x2274BC1C4885E333;
        public const Hash GET_PED_MONEY = (Hash)0x3F69145BBA87BAE7;
        public const Hash SET_PED_MONEY = (Hash)0xA9C8960E8684C1B5;
        public const Hash SET_PED_COMBAT_ATTRIBUTES = (Hash)0x9F7794730795E019;
        public const Hash SET_PED_KEEP_TASK = (Hash)0x971D38760FBC02EF;
        public const Hash SET_ENTITY_AS_MISSION_ENTITY = (Hash)0xAD738C3085FE7E11;
        public const Hash IS_ENTITY_A_MISSION_ENTITY = (Hash)0x0A7B270912999B3C;
        public const Hash CREATE_PED = (Hash)0xD49F9B0955C367DE;
        public const Hash DELETE_PED = (Hash)0x9614299DCB53E54B;
        public const Hash SET_VEHICLE_COLOURS = (Hash)0x4F1D4BE3A7F24601;
        public const Hash SET_VEHICLE_DOORS_LOCKED = (Hash)0xB664292EAECF7FA6;
        public const Hash SET_VEHICLE_NEEDS_TO_BE_HOTWIRED = (Hash)0xFBA550EA44404EE6;
        public const Hash SET_VEHICLE_ALARM = (Hash)0xCDE5E70C1DDB954C;
        public const Hash SET_VEHICLE_ENGINE_ON = (Hash)0x2497C4717C8B881E;
        public const Hash SET_VEHICLE_IS_STOLEN = (Hash)0x67B2C79AA7FF5738;
        public const Hash SET_VEHICLE_IS_WANTED = (Hash)0xF7EC25A3EBEEC726;
        public const Hash SET_VEHICLE_CAN_BE_USED_BY_FLEEING_PEDS = (Hash)0x300504B23BD3B711;
        public const Hash GET_VEHICLE_CLASS = (Hash)0x29439776AAA00A62;
        public const Hash GET_VEHICLE_BODY_HEALTH = (Hash)0xF271147EB7B40F12;
        public const Hash GET_VEHICLE_ENGINE_HEALTH = (Hash)0xC45D23BAF168AAB8;
        public const Hash DELETE_VEHICLE = (Hash)0xEA386986E786A54F;
        public const Hash ADD_BLIP_FOR_COORD = (Hash)0x5A039BB0BCA604B6;
        public const Hash ADD_BLIP_FOR_RADIUS = (Hash)0x46818D79B1F7499A;
        public const Hash SET_BLIP_ALPHA = (Hash)0x45FF974EEE1C8734;
        public const Hash SET_BLIP_ROUTE = (Hash)0x4F7D8A9BFB0B43E9;
        public const Hash SET_BLIP_SPRITE = (Hash)0xDF735600A4696DAF;
        public const Hash SET_BLIP_AS_SHORT_RANGE = (Hash)0xBE8BE4FE60E27B72;
        public const Hash GET_CLOCK_HOURS = (Hash)0x25223CA6B4D20B7F;
        public const Hash GET_INTERIOR_AT_COORDS = (Hash)0xB0F7F8663821D9C3;
        public const Hash IS_VALID_INTERIOR = (Hash)0x26B0E73D7EAAF4D3;
        public const Hash IS_INTERIOR_READY = (Hash)0x6726BDCCC1932F0E;
        public const Hash PIN_INTERIOR_IN_MEMORY = (Hash)0x2CA429C029CCF247;
        public const Hash UNPIN_INTERIOR = (Hash)0x261CCE7EED010641;
        public const Hash GET_INTERIOR_FROM_ENTITY = (Hash)0x2107BA504071A6BB;
        public const Hash DO_SCREEN_FADE_OUT = (Hash)0x891B5B39AC6302AF;
        public const Hash DO_SCREEN_FADE_IN = (Hash)0xD4E8E24955024033;
        public const Hash IS_SCREEN_FADED_OUT = (Hash)0xB16FCE9DDC7BA182;
        public const Hash FREEZE_ENTITY_POSITION = (Hash)0x428CA6DBD1094446;
        public const Hash SET_ENTITY_VISIBLE = (Hash)0xEA1C610A04DB6BBB;
        public const Hash GET_ENTITY_HEADING = (Hash)0xE83D4F9BA2A38914;
        public const Hash SET_ENTITY_HEADING = (Hash)0x8E2530AA8ADA980E;
        public const Hash GET_ENTITY_SPEED = (Hash)0xD5037BA82E12416F;
        public const Hash IS_SPHERE_VISIBLE = (Hash)0xE33D59DA70B58FDF;
        public const Hash GET_POSITION_BY_SIDE_OF_ROAD = (Hash)0x16F46FB18C8009E4;
        public const Hash IS_ANY_VEHICLE_NEAR_POINT = (Hash)0x61E1DD6125A3EEE6;
        public const Hash GET_RANDOM_EVENT_FLAG = (Hash)0xD2D57F1D764117B1;
        public const Hash STOP_CURRENT_PLAYING_AMBIENT_SPEECH = (Hash)0xB8BEC0CA6F0EDB0F;
        public const Hash PLAY_SOUND_FRONTEND = (Hash)0x67C540AA08E4A6F5;
        public const Hash GET_MAX_WANTED_LEVEL = (Hash)0x462E0DB9B137DC5F;
        public const Hash IS_PLAYER_DEAD = (Hash)0x424D4687FA1E5652;
        public const Hash IS_MODEL_IN_CDIMAGE = (Hash)0x35B9E0803292B641;
        public const Hash GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH = (Hash)0x2C83A9DA6BFFC4F9;
    }

    internal enum ThiefJob { None, Shop, Atm, Car, Bike, Pickpocket, House, Apartment, Bank, StreetSmash, CarSmash, ShopSafe, Heist }

    /// <summary>A spot from the game world: position, heading, and a name for messages.</summary>
    internal struct ThSpot
    {
        public Vector3 Pos; public float Heading; public string Name;
        public ThSpot(float x, float y, float z, float h, string name) { Pos = new Vector3(x, y, z); Heading = h; Name = name; }
    }

    /// <summary>A Fleeca branch: entrance, interior probe, teller spots, vault door and cash spots.</summary>
    internal sealed class ThBank
    {
        public string Name;
        public Vector3 Entrance, Probe, Vault;
        public float VaultClosed, VaultOpenDelta;
        public ThSpot[] Tellers;
        public Vector3[] Cash;
        public bool LockedAtNight;   // the game locks its front doors after CloseHour until 07:00
        public int CloseHour = 24;
        public int[] Doors = new int[0];   // the game's door-system hashes of the front doors
    }

    public partial class KhmerVoiceScript
    {
        // ---- settings ([Thief]) ----
        private bool _thBossJobs = true, _thFree = true, _thWanted = true;
        private int _thJobMs = 120000, _thPayPercent = 100;

        // ---- mode state ----
        private bool _thief;
        private int _thJobs, _thEarned, _thNextCheck, _thNextJob, _thPick;
        private bool _thDied, _thNoCopsWarned, _thCopsLine, _thLostLine;
        private ThiefJob _job;
        private int _jobSince, _jobBlip, _jobBlip2, _jobIndex, _jobStep, _jobUntil, _jobT;
        private Vector3 _jobPos;
        private int _loot;
        private readonly int[] _lootCuts = new int[3];   // each crew role's cut (%) of the loot in the bag, fixed when it was taken

        private int LootCut() { int s = 0; foreach (int x in _lootCuts) s += x; return Math.Min(60, s); }
        private Vector3 _lootScene;
        private float _lootSafeDist = 150f;
        private readonly Dictionary<int, string> _thRoles = new Dictionary<int, string>();   // ped -> Khmer line category
        private readonly HashSet<string> _thDone = new HashSet<string>();                    // places robbed this session

        // ---- witness calling the police ----
        private Ped _thCaller;
        private bool _thCallerKept;
        private int _thCallUntil, _thCallStars;
        private Vector3 _thCallScene;
        private int _thDelayedStars, _thDelayedAt;
        private Vector3 _thDelayedScene;

        // the jobs the player can pick (ThiefJob order; the heist is planned at the hideout, not picked here)
        private static readonly string[] ThiefJobNames = { "Random", "Shop", "ATM", "Car", "Motorbike", "Pickpocket", "House", "Apartment", "Bank", "Street smash", "Car smash", "Shop safe" };
        private static readonly int ShopKeeperModel = unchecked((int)0x18CE57D0);   // MP_M_ShopKeep_01, the game's own clerk

        private void LoadThiefSettings(ScriptSettings s)
        {
            _thBossJobs = s.GetValue("Thief", "BossJobs", _thBossJobs);
            _thFree = s.GetValue("Thief", "FreeRobbery", _thFree);
            _thWanted = s.GetValue("Thief", "Wanted", _thWanted);
            _thJobMs = Math.Max(30, Math.Min(900, s.GetValue("Thief", "JobSeconds", _thJobMs / 1000))) * 1000;
            LoadHeistSettings(s);
            _thPayPercent = Math.Max(10, Math.Min(500, s.GetValue("Thief", "PayPercent", _thPayPercent)));
        }

        private string ThiefStatusText()
        {
            if (!_thief) return "~c~off";
            return _thJobs + " job(s), $" + _thEarned.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)
                + (_loot > 0 ? "  ~g~$" + _loot.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " to bring home" : "");
        }

        private string ThiefJobText()
        {
            if (_job == ThiefJob.None) return _thief ? "~c~no job" : "";
            if (_job == ThiefJob.Heist) return "Heist";
            return ThiefJobNames[(int)_job];
        }

        private string ThiefPickText() { return ThiefJobNames[_thPick]; }

        private void StepThiefPick(int dir)
        {
            _thPick = (_thPick + (dir < 0 ? ThiefJobNames.Length - 1 : 1)) % ThiefJobNames.Length;
        }

        // ------------------------------------------------------------ on / off

        private void SetThief(bool on)
        {
            if (on) StartThief(); else EndThief("Thief mode off.", true);
        }

        private void StartThief()
        {
            if (_thief) return;
            if (OnDuty) { Notify("Go off ~b~police duty~s~ first."); return; }
            Ped p = PlayerPed();
            if (!PedExists(p) || p.IsDead) return;
            if (Function.Call<bool>(EN.GET_MISSION_FLAG)) { Notify("Finish or quit the story mission first."); return; }
            if (Function.Call<bool>(EN.IS_PLAYER_SWITCH_IN_PROGRESS) || Function.Call<bool>(EN.IS_CUTSCENE_ACTIVE)) { Notify("Try again in a moment."); return; }
            _thief = true;
            _thJobs = 0; _thEarned = 0; _loot = 0; Array.Clear(_lootCuts, 0, 3); _thDied = false; _thNoCopsWarned = false;
            LoadThiefTools();
            RequestSmashDicts();
            _thNextJob = Game.GameTime + 15000;
            if (_thWanted && Function.Call<int>(TH.GET_MAX_WANTED_LEVEL) == 0)
                Notify("~y~Never wanted~s~ is on: the police won't come after you.");
            BossLine(1, "We're in business. Wait, I'll send you jobs.");
            Notify("~o~Thief mode on.~s~ " + (_thBossJobs ? "The boss will call with jobs, or pick one in the menu." : "Pick a job in the menu.")
                + (_thFree ? " E behind someone picks their pocket; G at an ATM breaks into it." : ""));
        }

        /// <summary>Ends thief mode: loot already safe (no stars, away from the scene) is paid; anything else is lost.</summary>
        private void EndThief(string why, bool spoken)
        {
            if (!_thief) return;
            if (_hs != null) HeistFail("~o~The heist is off.", false);
            CloseHeistPlan();
            if (_loot > 0 && Wanted() == 0 && PlayerPed().Position.DistanceTo(_lootScene) > _lootSafeDist) PayLoot();
            EndJob(false, true);
            _loot = 0;
            Array.Clear(_lootCuts, 0, 3);
            _thief = false;
            _tmOpen = false;
            ReleaseCaller();
            _thDelayedStars = 0;
            ReleaseSoldCar();
            DismissAllCrew();
            CleanUpSmash();
            RemoveHideouts();
            _thRoles.Clear();
            if (spoken) BossLine(13, "That's enough for today. Take a break.");
            if (why != null) Notify("~o~" + why + "~s~ " + (_thJobs > 0 ? _thJobs + " job(s), $" + _thEarned.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) : ""));
        }

        /// <summary>The script is stopping: put everything back at once, no voices.</summary>
        private void EndThiefNow()
        {
            _tmOpen = false;
            HeistAbortNow();
            if (!_thief && _job == ThiefJob.None && !VehExists(_thSold) && CrewCount() == 0) return;
            EndJob(false, true);
            ReleaseCaller();
            ReleaseSoldCar();
            DismissAllCrew();
            CleanUpSmash();
            _thRoles.Clear();
            _thief = false;
        }

        // ------------------------------------------------------------ every frame

        private void UpdateThief(int now)
        {
            if (!_thief) return;
            Ped p = PlayerPed();
            if (!PedExists(p)) return;
            if (now >= _thNextCheck)
            {
                _thNextCheck = now + 200;
                if (!ThiefCheck(now, p)) return;
            }
            ThiefFrame(now, p);
        }

        private int PlayerIdTh() { return Function.Call<int>(N.PLAYER_ID); }

        private int Wanted() { return Function.Call<int>(EN.GET_PLAYER_WANTED_LEVEL, PlayerIdTh()); }

        /// <summary>Slow checks (5 times a second). False: thief mode ended.</summary>
        private bool ThiefCheck(int now, Ped p)
        {
            if (Function.Call<bool>(EN.GET_MISSION_FLAG)) { EndThief("A story mission started: thief mode off.", false); return false; }
            int id = PlayerIdTh();
            bool down = Function.Call<bool>(TH.IS_PLAYER_DEAD, id) || p.IsDead || Function.Call<bool>(TH.IS_PLAYER_BEING_ARRESTED, id, true);
            if (down)
            {
                if (!_thDied)
                {
                    _thDied = true;
                    ReleaseCaller();          // nobody calls the police on a player who is dead or busted
                    _thDelayedStars = 0;
                    _work = ThWork.None;      // death or the arrest has already ended the animation
                    _pickVictim = null;
                    if (CrewCount() > 0) { DismissAllCrew(); Notify("~o~Your crew scattered.~s~ Hire them again from the thief menu."); }
                    _workCar = null;
                    DeleteObject(ref _workProp);
                    CloseHeistPlan();
                    if (_loot > 0 || _job != ThiefJob.None)
                    {
                        Notify("~r~The job's lost~s~" + (_loot > 0 ? " and so is the $" + _loot.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) : "") + ".");
                        _loot = 0;
                        Array.Clear(_lootCuts, 0, 3);
                        EndJob(false, true);
                        _thLostLine = true;   // the boss says so once the player is back
                    }
                }
                return true;
            }
            if (_thDied)
            {
                _thDied = false;
                if (_thLostLine) { _thLostLine = false; BossLine(11, "You blew it! Be careful next time."); }
            }
            if (Function.Call<bool>(EN.IS_PLAYER_SWITCH_IN_PROGRESS))
            {
                if (_work != ThWork.None) { StopWork(p); _work = ThWork.None; }
                if (_job != ThiefJob.None) { EndJob(false, true); Notify("~o~Job cancelled~s~ (character switch)."); }
                if (CrewCount() > 0) DismissAllCrew();
                _loot = 0;
                Array.Clear(_lootCuts, 0, 3);
                ReleaseCaller();
                _thDelayedStars = 0;
                _pickVictim = null;
                return true;
            }

            UpdateCaller(now, p);
            UpdateCrew(now, p);
            HeistHideoutTick(now, p);
            if (_thDelayedStars > 0 && now >= _thDelayedAt) { GiveWanted(_thDelayedStars, _thDelayedScene); _thDelayedStars = 0; }

            // loot is safe once the player got away
            if (_loot > 0 && Wanted() == 0 && p.Position.DistanceTo(_lootScene) > _lootSafeDist && !HeistHoldsLoot()
                && Function.Call<int>(TH.GET_INTERIOR_FROM_ENTITY, p.Handle) == 0)
            {
                PayLoot();
                if (_job != ThiefJob.None && JobAllDone()) EndJob(true, false);
            }

            if (_hs != null && _hs.Masks && !_hs.MaskOn && _hs.Stage != HeistStage.Escape && p.Position.DistanceTo(_jobPos) < 60f) PutMaskOn(p, _hs);
            if (_job != ThiefJob.None) JobCheck(now, p);
            else if (_thBossJobs && now >= _thNextJob && !_hpOpen && _hs == null) TryBossJob(now, p);
            AmbientThief(now, p);
            return true;
        }

        private void TryBossJob(int now, Ped p)
        {
            _thNextJob = now + 10000;   // try again soon if now isn't a good moment
            if (Wanted() > 0 || _loot > 0) return;
            if (Function.Call<bool>(EN.IS_CUTSCENE_ACTIVE) || Function.Call<bool>(TH.GET_RANDOM_EVENT_FLAG)) return;
            ThiefJob kind = RandomJob();
            if (!StartJob(kind, now, p)) _thNextJob = now + 20000;
        }

        private ThiefJob RandomJob()
        {
            // cars and pickpocketing more often, the bank least
            ThiefJob[] bag = { ThiefJob.Car, ThiefJob.Car, ThiefJob.Car, ThiefJob.Bike, ThiefJob.Bike, ThiefJob.Pickpocket, ThiefJob.Pickpocket,
                               ThiefJob.Shop, ThiefJob.Shop, ThiefJob.Atm, ThiefJob.Atm, ThiefJob.House, ThiefJob.House, ThiefJob.Apartment, ThiefJob.Bank,
                               ThiefJob.StreetSmash, ThiefJob.StreetSmash, ThiefJob.CarSmash, ThiefJob.CarSmash, ThiefJob.ShopSafe };
            return bag[_rng.Next(bag.Length)];
        }

        private void StartPickedJob()
        {
            if (!_thief) { StartThief(); if (!_thief) return; }
            Ped p = PlayerPed();
            if (Wanted() > 0) { Notify("Lose the police first."); return; }
            if (_job != ThiefJob.None) EndJob(false, true);
            ThiefJob kind = _thPick == 0 ? RandomJob() : (ThiefJob)_thPick;
            if (!StartJob(kind, Game.GameTime, p)) Notify("~o~No " + ThiefJobNames[(int)kind].ToLowerInvariant() + " job around here right now.~s~ Try another one.");
        }

        private void CancelThiefJob()
        {
            if (_job == ThiefJob.None) { Notify("No job running."); return; }
            EndJob(false, true);
            Notify("~o~Job cancelled.");
        }

        private void NextThiefJobNow()
        {
            if (!_thief) { Notify("Turn on ~o~thief mode~s~ first."); return; }
            if (_job != ThiefJob.None) EndJob(false, true);
            _thNextJob = Game.GameTime;
        }

        // ------------------------------------------------------------ the police

        /// <summary>Stars for a crime at a place (never more than the game allows right now; nothing while Never wanted is on).</summary>
        private void GiveWanted(int stars, Vector3 scene)
        {
            if (!_thWanted || stars <= 0) return;
            int id = PlayerIdTh();
            int max = Function.Call<int>(TH.GET_MAX_WANTED_LEVEL);
            if (max <= 0)
            {
                if (!_thNoCopsWarned) { Notify("~y~Never wanted~s~ is on: the police won't come after you."); _thNoCopsWarned = true; }
                return;
            }
            int want = Math.Min(stars, max);
            if (Wanted() >= want) return;
            Function.Call(TH.SET_PLAYER_WANTED_LEVEL, id, want, false);
            Function.Call(TH.SET_PLAYER_WANTED_LEVEL_NOW, id, false);
            Function.Call(TH.SET_PLAYER_WANTED_CENTRE_POSITION, id, scene.X, scene.Y, scene.Z);
            if (!_thCopsLine && _job != ThiefJob.None) { _thCopsLine = true; BossLine(12, "The cops are on you! Lose them first!"); }
        }

        private void StarsLater(int stars, Vector3 scene, int delayMs)
        {
            if (stars <= _thDelayedStars && _thDelayedStars > 0) return;
            _thDelayedStars = stars;
            _thDelayedScene = scene;
            _thDelayedAt = Game.GameTime + delayMs;
        }

        private static bool IsCopPed(Ped w)
        {
            int t = Function.Call<int>(EN.GET_PED_TYPE, w.Handle);
            return t == 6 || t == 27;
        }

        private bool Sees(Ped w, Ped p)
        {
            return Function.Call<bool>(TH.HAS_ENTITY_CLEAR_LOS_TO_ENTITY, w.Handle, p.Handle, 17);
        }

        /// <summary>Someone saw the crime: a cop in sight gives stars at once, otherwise a witness phones the police
        /// (7 s, stopped if the player aims at them or they get hurt).</summary>
        private void WitnessCall(Vector3 scene, int stars, Ped prefer)
        {
            if (!_thWanted || Wanted() >= stars) return;
            Ped p = PlayerPed();
            Ped[] near = NativeNearbyPeds(p, 40f);
            foreach (Ped w in near)
            {
                if (!PedExists(w) || w.IsDead || !IsCopPed(w)) continue;
                if (w.Position.DistanceTo(p.Position) < 40f && Sees(w, p)) { GiveWanted(stars, scene); return; }
            }
            if (_thCaller != null && PedExists(_thCaller) && !_thCaller.IsDead) { if (stars > _thCallStars) _thCallStars = stars; return; }
            Ped c = null;
            if (prefer != null && GoodWitness(prefer, p)) c = prefer;
            else
                foreach (Ped w in near)
                {
                    if (!PedExists(w) || w.IsDead || w.Handle == p.Handle || IsCopPed(w)) continue;
                    if (Function.Call<int>(EN.GET_PED_TYPE, w.Handle) == 28) continue;   // animals don't phone the police
                    if (Function.Call<bool>(TH.IS_PED_IN_ANY_VEHICLE, w.Handle, false)) continue;
                    if (Function.Call<bool>(TH.IS_ENTITY_A_MISSION_ENTITY, w.Handle) && !_thRoles.ContainsKey(w.Handle)) continue;
                    if (w.Position.DistanceTo(p.Position) > 25f || !Sees(w, p)) continue;
                    c = w;
                    break;
                }
            if (c == null) return;
            _thCallerKept = !_thRoles.ContainsKey(c.Handle) && !Function.Call<bool>(TH.IS_ENTITY_A_MISSION_ENTITY, c.Handle);
            if (_thCallerKept) Function.Call(TH.SET_ENTITY_AS_MISSION_ENTITY, c.Handle, true, true);
            Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, c.Handle, true);
            Function.Call(TH.TASK_USE_MOBILE_PHONE_TIMED, c.Handle, 7000);
            if (_enabled && _npcVoices) SayLine(c, "caller_police", 1, true);
            _thCaller = c;
            ScannerMark(c);
            _thCallUntil = Game.GameTime + 7500;
            _thCallScene = scene;
            _thCallStars = stars;
        }

        private void UpdateCaller(int now, Ped p)
        {
            Ped c = _thCaller;
            if (c == null) return;
            if (!PedExists(c) || c.IsDead || Function.Call<bool>(TH.IS_PED_RAGDOLL, c.Handle)) { ReleaseCaller(); return; }
            int id = PlayerIdTh();
            if (Function.Call<bool>(N.IS_PLAYER_FREE_AIMING_AT_ENTITY, id, c.Handle) || Function.Call<bool>(N.IS_PLAYER_TARGETTING_ENTITY, id, c.Handle))
            {
                Function.Call(TH.TASK_HANDS_UP, c.Handle, 5000, p.Handle, -1, false);
                if (_enabled && _npcVoices) Say(c, "fear", null, true, 4000);
                ReleaseCaller();
                return;
            }
            if (now < _thCallUntil) return;
            GiveWanted(_thCallStars, _thCallScene);
            Function.Call(TH.TASK_SMART_FLEE_PED, c.Handle, p.Handle, 80f, -1, false, false);
            ReleaseCaller();
        }

        private void ReleaseCaller()
        {
            Ped c = _thCaller;
            _thCaller = null;
            RemoveBlip(ref _thCallerBlip);
            if (c == null || !PedExists(c)) return;
            Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, c.Handle, false);
            if (_thCallerKept) WithHandle(EN.SET_PED_AS_NO_LONGER_NEEDED, c.Handle);
            _thCallerKept = false;
        }

        // ------------------------------------------------------------ money

        private void PayLoot()
        {
            int amount = (int)Math.Min(int.MaxValue, (long)_loot * _thPayPercent / 100);
            _loot = 0;
            int cut = LootCut();
            Array.Clear(_lootCuts, 0, 3);
            if (cut > 0)
            {
                int share = (int)((long)amount * cut / 100);
                amount -= share;
                Notify("~o~The crew's cut:~s~ " + MoneyText(share) + " (" + cut + "%).");
                foreach (CrewMember c in _crew)
                    if (c != null && !c.Down && PedExists(c.Ped) && !c.Ped.IsDead && _enabled && _npcVoices) { SayLine(c.Ped, "crew", 4, true); break; }   // "Thanks for the cut."
            }
            PayThief(amount, "You got away with it.");
            BossLine(10, "Nice work! Here's your cut.");
        }

        /// <summary>Adds to the story character's cash (Michael, Franklin or Trevor; anyone else gets nothing).</summary>
        private void PayThief(int amount, string what)
        {
            string stat = CashStat();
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
            if (!paid) { Notify("~g~" + what + (amount > 0 ? "~s~ (money only goes to Michael, Franklin or Trevor)" : "")); return; }
            _thEarned += amount;
            Notify("~g~" + what + " +$" + amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture));
        }

        private int CashNow()
        {
            string stat = CashStat();
            if (stat == null) return -1;
            var cash = new OutputArgument();
            return Function.Call<bool>(MN.STAT_GET_INT, HashKey(stat), cash, -1) ? cash.GetResult<int>() : -1;
        }

        private void AddLoot(int amount, Vector3 scene, float safeDist)
        {
            _loot += amount;
            for (int r = 0; r < 3; r++)
            {
                CrewMember c = _crew[r];
                if (c != null && !c.Down && !c.Loading) _lootCuts[r] = Math.Max(_lootCuts[r], c.Who.Cut);
            }
            _lootScene = scene;
            _lootSafeDist = safeDist;
            Notify("~g~+$" + amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + "~s~ in the bag ($"
                + _loot.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + "). "
                + (_hs != null ? "It's split at the hideout." : "Get away" + (Wanted() > 0 ? " and lose the police" : "") + " to keep it."));
        }

        // ------------------------------------------------------------ voices

        /// <summary>A Khmer line with no ped in the world to say it (the boss on the phone, a house owner, the buyer):
        /// full volume, the Khmer picture and a marked subtitle.</summary>
        private void OffscreenLine(string category, int index, string voiceName, string prefix, bool phone, string english)
        {
            Phrase ph = null;
            List<Phrase> list;
            if (_phrases.TryGetValue(category, out list) && index >= 1 && index <= list.Count) ph = list[index - 1];
            bool female = voiceName.StartsWith("female", StringComparison.OrdinalIgnoreCase);
            string voice = null;
            foreach (string v in female ? _femaleVoices : _maleVoices)
                if (Path.GetFileName(v).Equals(voiceName, StringComparison.OrdinalIgnoreCase)) voice = v;
            if (voice == null)
                foreach (string v in female ? _femaleVoices : _maleVoices)
                    if (Path.GetFileName(v).IndexOf("somleng", StringComparison.OrdinalIgnoreCase) < 0) { voice = v; break; }
            string file = null;
            if (ph != null && voice != null)
            {
                string w = Path.Combine(Path.Combine(voice, "phone"), category + "_" + ph.Index + ".wav");
                string m = Path.Combine(voice, category + "_" + ph.Index + ".mp3");
                file = phone && File.Exists(w) ? w : m;
            }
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
            MarkOwnSubtitle(ms, prefix);
            try { GTA.UI.Screen.ShowSubtitle(prefix + text, ms); }
            catch (Exception ex) { LogError("subtitle", ex); }
        }

        /// <summary>The boss on the phone: a text-message tone, then the line in the phone's voice.</summary>
        private void BossLine(int index, string english)
        {
            Function.Call(TH.PLAY_SOUND_FRONTEND, -1, "Text_Arrive_Tone", "Phone_SoundSet_Default", true);
            OffscreenLine("boss", index, "male_b", "~o~Boss:~w~ ", true, english);
        }

        /// <summary>Thief-mode people speak their own lines when ScanPeds gives them a fear or angry line.</summary>
        private string ThiefRoleCat(Ped p, string cat)
        {
            if (!_thief || (cat != "fear" && cat != "angry")) return null;
            string role;
            if (_thRoles.TryGetValue(p.Handle, out role)) return role;
            if (Function.Call<int>(MN.GET_ENTITY_MODEL, p.Handle) == ShopKeeperModel) return "clerk";
            return null;
        }

        // ------------------------------------------------------------ shared helpers

        private int ClockHour() { return Function.Call<int>(TH.GET_CLOCK_HOURS); }

        private bool IsNight() { int h = ClockHour(); return h >= 21 || h < 6; }

        private void RouteBlip(ref int blip, Vector3 at, int colour, int sprite)
        {
            RemoveBlip(ref blip);
            blip = Function.Call<int>(TH.ADD_BLIP_FOR_COORD, at.X, at.Y, at.Z);
            if (sprite > 0) Function.Call(TH.SET_BLIP_SPRITE, blip, sprite);
            Function.Call(EN.SET_BLIP_COLOUR, blip, colour);
            Function.Call(TH.SET_BLIP_AS_SHORT_RANGE, blip, false);
            Function.Call(TH.SET_BLIP_ROUTE, blip, true);
        }

        private void AreaBlip(ref int blip, Vector3 at, float radius)
        {
            RemoveBlip(ref blip);
            blip = Function.Call<int>(TH.ADD_BLIP_FOR_RADIUS, at.X, at.Y, at.Z, radius);
            Function.Call(EN.SET_BLIP_COLOUR, blip, 5);
            Function.Call(TH.SET_BLIP_ALPHA, blip, 110);
        }

        private bool AimingAt(Ped target)
        {
            int id = PlayerIdTh();
            return Function.Call<bool>(N.IS_PLAYER_FREE_AIMING_AT_ENTITY, id, target.Handle) || Function.Call<bool>(N.IS_PLAYER_TARGETTING_ENTITY, id, target.Handle);
        }

        private bool HasGun(Ped p) { return Function.Call<bool>(TH.IS_PED_ARMED, p.Handle, 4); }

        private bool OnFootStill(Ped p)
        {
            return !Function.Call<bool>(TH.IS_PED_IN_ANY_VEHICLE, p.Handle, false) && Function.Call<float>(TH.GET_ENTITY_SPEED, p.Handle) < 1.5f;
        }

        /// <summary>Starts a looping animation on the player (or a scenario when the dictionary isn't there).</summary>
        private bool PlayerWork(Ped p, string dict, string clip, string scenario)
        {
            if (dict != null && Function.Call<bool>(TH.DOES_ANIM_DICT_EXIST, dict))
            {
                Function.Call(TH.REQUEST_ANIM_DICT, dict);
                if (Function.Call<bool>(TH.HAS_ANIM_DICT_LOADED, dict))
                {
                    Function.Call(TH.TASK_PLAY_ANIM, p.Handle, dict, clip, 4f, -4f, -1, 1, 0f, false, false, false);
                    return true;
                }
            }
            if (scenario != null) { Function.Call(TH.TASK_START_SCENARIO_IN_PLACE, p.Handle, scenario, 0, true); return true; }
            return false;
        }

        private static void StopWork(Ped p)
        {
            if (PedExists(p)) Function.Call(EN.CLEAR_PED_TASKS, p.Handle);
        }

        /// <summary>"Doing it... 45%" while a timed piece of work runs.</summary>
        private void Progress(string what, int now, int start, int end)
        {
            int pct = end <= start ? 100 : Math.Max(0, Math.Min(100, (now - start) * 100 / (end - start)));
            HelpText(what + " " + pct + "%");
        }

        private static string MoneyText(int n) { return "$" + n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture); }
    }
}
