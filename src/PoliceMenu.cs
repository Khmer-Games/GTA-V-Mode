// KhmerVoice - the police menu (KhmerVoice.ini [Emergency] PoliceMenuKey, default Numpad /; only while on police duty).
// A traffic-police menu of its own, apart from the Numpad * menu:
//  - Traffic stop: pull over the car ahead (siren on, the driver pulls in and waits), check the licence, a breath test,
//    search the car, order the driver out, write a ticket, arrest the driver, or let them go. Some drivers are drunk,
//    wanted, have no licence, drive a stolen car or carry drugs and a gun - and some floor it.
//  - Person stop: stop the person ahead, check their ID, frisk them, fine them, arrest them, or let them go.
//  - Help: backup (police cars that come, stay with you, fight armed criminals and hold the ones who give up), a partner
//    officer in your passenger seat who gets out and helps, an ambulance, a tow truck, a checkpoint.
//  - Duty: the next callout, a big callout (gang shootout, robbery crew, murder, mass brawl), police plates.
// Arrests go through the duty's own suspect flow (E to cuff, custody, booking at a station), so pay works as before.
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;

namespace KhmerVoice
{
    /// <summary>Natives of the police menu (every hash checked against ScriptHookVDotNet Enhanced's Hash enum).</summary>
    internal static class PM
    {
        public const Hash SET_VEHICLE_SIREN = (Hash)0xF4924635A19EB37D;
        public const Hash IS_VEHICLE_SIREN_ON = (Hash)0x4C9BF537BE2634B2;
        public const Hash SET_VEHICLE_INDICATOR_LIGHTS = (Hash)0xB5D45264751B7DF0;
        public const Hash TASK_VEHICLE_TEMP_ACTION = (Hash)0xC429DCEEB339E129;
        public const Hash TASK_VEHICLE_DRIVE_TO_COORD = (Hash)0xE2A2AA2F659D77A7;
        public const Hash TASK_VEHICLE_MISSION_PED_TARGET = (Hash)0x9454528DF15D657A;
        public const Hash TASK_STAND_STILL = (Hash)0x919BE13EED931959;
        public const Hash TASK_AIM_GUN_AT_ENTITY = (Hash)0x9B53BB6E8943AF53;
        public const Hash TASK_GO_TO_ENTITY = (Hash)0x6A071245EB0D1882;
        public const Hash TASK_ENTER_VEHICLE = (Hash)0xC20E50AA46D09CA8;
        public const Hash TASK_LEAVE_VEHICLE = (Hash)0xD3DBCE61A490BE02;
        public const Hash TASK_TURN_PED_TO_FACE_ENTITY = (Hash)0x5AD23D40115353AC;
        public const Hash TASK_START_SCENARIO_IN_PLACE = (Hash)0x142A02425FF02BD9;
        public const Hash TASK_HANDS_UP = (Hash)0xF2EAB31979A7F910;
        public const Hash TASK_COMBAT_PED = (Hash)0xF166E48407BAC484;
        public const Hash TASK_WARP_PED_INTO_VEHICLE = (Hash)0x9A7D091411C5F684;
        public const Hash CREATE_PED = (Hash)0xD49F9B0955C367DE;
        public const Hash CREATE_PED_INSIDE_VEHICLE = (Hash)0x7DD959874C1FD534;
        public const Hash DELETE_PED = (Hash)0x9614299DCB53E54B;
        public const Hash SET_PED_AS_GROUP_MEMBER = (Hash)0x9F3480FE65DB31B5;
        public const Hash SET_PED_NEVER_LEAVES_GROUP = (Hash)0x3DBFC55D5C9BB447;
        public const Hash REMOVE_PED_FROM_GROUP = (Hash)0xED74007FFB146BC2;
        public const Hash GET_PLAYER_GROUP = (Hash)0x0D127585F77030AF;
        public const Hash SET_PED_ARMOUR = (Hash)0xCEA04D83135264CC;
        public const Hash SET_PED_ACCURACY = (Hash)0x7AEFB85C1D49DEB6;
        public const Hash SET_PED_COMBAT_ABILITY = (Hash)0xC7622C0D36B2FDA8;
        public const Hash SET_PED_COMBAT_ATTRIBUTES = (Hash)0x9F7794730795E019;
        public const Hash SET_PED_RELATIONSHIP_GROUP_HASH = (Hash)0xC80A74AC829DDD92;
        public const Hash GIVE_WEAPON_TO_PED = (Hash)0xBF0FD6E56C964FCB;
        public const Hash IS_VEHICLE_SEAT_FREE = (Hash)0x22AC59A870E6A669;
        public const Hash SET_VEHICLE_NUMBER_PLATE_TEXT = (Hash)0x95A88F0B409CDA47;
        public const Hash SET_VEHICLE_NUMBER_PLATE_TEXT_INDEX = (Hash)0x9088EB5A43FFB0A1;
        public const Hash SET_VEHICLE_DOOR_OPEN = (Hash)0x7C65DAC73C35C862;
        public const Hash SET_VEHICLE_DOORS_SHUT = (Hash)0x781B3D62BB013EF5;
        public const Hash GET_ENTITY_FORWARD_VECTOR = (Hash)0x0A794A5A57F8DF91;
        public const Hash GET_ENTITY_SPEED = (Hash)0xD5037BA82E12416F;
        public const Hash GET_PED_IN_VEHICLE_SEAT = (Hash)0xBB40DD2270B65366;
        public const Hash GET_VEHICLE_CLASS = (Hash)0x29439776AAA00A62;
        public const Hash GET_POSITION_BY_SIDE_OF_ROAD = (Hash)0x16F46FB18C8009E4;
        public const Hash IS_PED_IN_VEHICLE = (Hash)0xA3EE4A07279BB9DB;
        public const Hash IS_PED_IN_ANY_VEHICLE = (Hash)0x997ABD671D25CA0B;
        public const Hash IS_PED_A_PLAYER = (Hash)0x12534C348C6CB68B;
        public const Hash IS_ENTITY_A_MISSION_ENTITY = (Hash)0x0A7B270912999B3C;
        public const Hash SET_BLIP_SCALE = (Hash)0xD38744167B2FA257;
        public const Hash SET_PED_MOVEMENT_CLIPSET = (Hash)0xAF8A94EDE7712BEF;
        public const Hash REQUEST_CLIP_SET = (Hash)0xD2A71E1A77418A49;
        public const Hash HAS_CLIP_SET_LOADED = (Hash)0x318234F4F3738AF3;
        public const Hash IS_PED_ON_FOOT = (Hash)0x01FEE67DB37F59B2;
        public const Hash IS_ENTITY_ON_SCREEN = (Hash)0xE659E47AF827484B;
        public const Hash IS_PED_IN_COMBAT = (Hash)0x4859F1FC66A6278E;
        public const Hash GET_OFFSET_FROM_ENTITY_GIVEN_WORLD_COORDS = (Hash)0x2274BC1C4885E333;
        public const Hash GET_SCRIPT_TASK_STATUS = (Hash)0x77F1BEB8863288D5;
        public const Hash SET_PED_INTO_VEHICLE = (Hash)0xF75B0D629E1C063D;
        public const Hash SET_ENTITY_HEALTH = (Hash)0x6B76DC1F3AE6E6A3;
    }

    public partial class KhmerVoiceScript
    {
        // ---- settings ([Emergency]) ----
        private Keys _policeMenuKey = Keys.Divide;   // Numpad /
        private bool _dutyPartner = true, _bigCallouts = true;
        private string _policePlate = "KHPOLICE";
        private static readonly string[] PlateStyles = { "KHPOLICE", "PP", "KK", "CAMBODIA", "game" };

        // ---- the menu ----
        private bool _pmOpen;
        private List<MenuItem> _pm;
        private int _pmIndex = 1, _pmTop;

        // ---- traffic stop ----
        private Vehicle _tsCar;
        private Ped _tsDriver;
        private int _tsProfile, _tsStage, _tsSince;   // profile: 1 clean, 2 no licence, 3 drunk, 4 wanted, 5 stolen car, 6 drugs and a gun
        private bool _tsOut, _tsGreeted, _tsLicence, _tsBreath, _tsSearched;

        // ---- person stop ----
        private Ped _psPed;
        private int _psProfile, _psSince;             // 1 clean, 2 no ID, 3 drunk, 4 wanted, 5 a weapon, 6 drugs
        private bool _psId, _psFrisked;

        // ---- partner ----
        private Ped _partner;
        private int _partnerBlip, _partnerModel, _nextPartnerThink;
        private bool _partnerLoading, _partnerDownNoted;
        private int _partnerDownAt;

        private void LoadPoliceMenuSettings(ScriptSettings s)
        {
            _policeMenuKey = ReadKey(s, "Emergency", "PoliceMenuKey", _policeMenuKey);
            _dutyPartner = s.GetValue("Emergency", "DutyPartner", _dutyPartner);
            _bigCallouts = s.GetValue("Emergency", "BigCallouts", _bigCallouts);
            LoadPartnerDriveSettings(s);
            LoadTeamSettings(s);
            string plate = (s.GetValue("Emergency", "PolicePlate", _policePlate) ?? "").Trim();
            foreach (string st in PlateStyles) if (st.Equals(plate, StringComparison.OrdinalIgnoreCase)) _policePlate = st;
        }

        // ------------------------------------------------------------ the menu

        /// <summary>The police menu key: opens the menu on duty, otherwise says how to go on duty.</summary>
        private bool HandlePoliceMenuKey(KeyEventArgs e)
        {
            if (e.KeyCode == _policeMenuKey && _policeMenuKey != _menuKey)
            {
                if (_pmOpen) { _pmOpen = false; return true; }
                if (_duty != DutyState.On) { Notify("The police menu is for officers: go on ~b~Police duty~s~ first (Numpad * > Police & emergency)."); return true; }
                _menuOpen = false;
                _tmOpen = false;
                _pm = BuildPoliceMenu();
                _pmIndex = Math.Min(_pmIndex, _pm.Count - 1);
                if (_pm[_pmIndex].Header) PmMove(1);
                _pmOpen = true;
                return true;
            }
            if (!_pmOpen) return false;
            switch (e.KeyCode)
            {
                case Keys.Up: PmMove(-1); return true;
                case Keys.Down: PmMove(1); return true;
                case Keys.Left: PmRun(-1); return true;
                case Keys.Right: PmRun(1); return true;
                case Keys.Enter: PmRun(0); return true;
                case Keys.Back: _pmOpen = false; return true;
            }
            return false;
        }

        private void PmMove(int dir)
        {
            for (int i = 0; i < _pm.Count; i++)
            {
                _pmIndex = (_pmIndex + dir + _pm.Count) % _pm.Count;
                if (!_pm[_pmIndex].Header) return;
            }
        }

        private void PmRun(int dir)
        {
            MenuItem item = _pm[_pmIndex];
            if (item.Header || item.Run == null) return;
            string label = item.Label;
            try { item.Run(dir); }
            catch (Exception ex) { LogError("police-menu:" + label, ex); }
            if (!_pmOpen) return;
            // the choices change with the stop: rebuild, staying on the same line where it still exists
            _pm = BuildPoliceMenu();
            int same = _pm.FindIndex(x => x.Label == label);
            _pmIndex = same >= 0 ? same : Math.Min(_pmIndex, _pm.Count - 1);
            if (_pm[_pmIndex].Header) PmMove(1);
        }

        private void DrawPoliceMenu()
        {
            if (_duty != DutyState.On) { _pmOpen = false; return; }
            DrawMenuList(_pm, ref _pmIndex, ref _pmTop, "Police  ~c~" + DutyStatusText(), 20, 60, 170);
        }

        private List<MenuItem> BuildPoliceMenu()
        {
            var m = new List<MenuItem>();
            m.Add(Head("Traffic stop"));
            if (_tsCar == null) m.Add(Act("Pull over the car ahead", PullOverAhead));
            else
            {
                m.Add(Act("Check the licence", TsLicence, () => _tsLicence ? TsResultText() : ""));
                m.Add(Act("Breath test", TsBreath, () => _tsBreath ? (_tsProfile == 3 ? "~r~drunk" : "~g~sober") : ""));
                m.Add(Act("Search the car", TsSearch, () => _tsSearched ? (_tsProfile == 6 ? "~r~drugs, a gun" : "~g~nothing") : ""));
                if (!_tsOut) m.Add(Act("Order the driver out", TsOrderOut));
                m.Add(Act("Arrest the driver", TsArrest));
                if (!_tsTicketed) m.Add(Act("Write a ticket ($" + _dutyFine + ")", TsTicket));
                m.Add(Act("Let the driver go", () => TsLetGo(true)));
            }
            m.Add(Head("Person"));
            if (_psPed == null) m.Add(Act("Stop the person ahead", StopPersonAhead));
            else
            {
                m.Add(Act("Check their ID", PsId, () => _psId ? PsResultText() : ""));
                m.Add(Act("Frisk them", PsFrisk, () => _psFrisked ? (_psProfile == 5 ? "~r~a gun" : _psProfile == 6 ? "~r~drugs" : "~g~nothing") : ""));
                if (!_psFined) m.Add(Act("Fine them ($" + Math.Max(0, _dutyFine / 2) + ")", PsFine));
                m.Add(Act("Arrest them", PsArrest));
                m.Add(Act("Let the person go", () => PsLetGo(true)));
            }
            m.Add(Head("Help"));
            m.Add(Act("Call backup (2 police cars)", CallBackup, BackupText));
            m.Add(Act("Send the backup away", DismissBackup));
            m.Add(Toggle("Partner officer in your car", () => _dutyPartner, SetPartner));
            if (_dutyPartner) m.Add(Toggle("Partner drives your car (chases)", () => _partnerDrives, SetPartnerDrives));
            m.Add(new MenuItem { Label = "Police team (2 officers, own car)", Value = () => (_dutyTeam ? "~g~ON " : "~c~OFF ") + TeamText(), Run = dir => SetTeam(!_dutyTeam) });
            if (_dutyTeam) m.Add(Toggle("The team takes prisoners to the station", () => _teamTransport, v => _teamTransport = v));
            m.Add(Act("Ambulance (119)", () => CallService(Service.Ambulance)));
            m.Add(Act("Tow truck (car next to you)", CallTowTruck, TowText));
            m.Add(Act("Checkpoint here (set up / pack up)", ToggleCheckpoint, CheckpointText));
            m.Add(Head("Duty"));
            m.Add(Act("Next callout now", NextCalloutNow, CalloutText));
            m.Add(Act("Big callout now (bring backup)", BigCalloutNow));
            m.Add(new MenuItem { Label = "Police plates", Value = () => "< " + _policePlate + " >", Run = dir => CyclePlate(dir < 0 ? -1 : 1) });
            m.Add(Act("Go off duty", () => { _pmOpen = false; SetDuty(false); }));
            m.Add(Act("Close menu", () => _pmOpen = false));
            return m;
        }

        private string CalloutText()
        {
            switch (_callout)
            {
                case CalloutKind.None: return "~c~none";
                case CalloutKind.Gang: return "~r~gang shootout";
                case CalloutKind.Crew: return "~r~robbery crew";
                case CalloutKind.Murder: return "~r~murder";
                case CalloutKind.Brawl: return "~r~mass brawl";
                case CalloutKind.Stop: return "~y~a stop";
                default: return "~y~" + _callout.ToString().ToLowerInvariant();
            }
        }

        // ------------------------------------------------------------ every frame / tick (from UpdatePoliceWork's caller)

        private void UpdatePoliceMenu(Ped p, int now)
        {
            if (_duty != DutyState.On) { if (_tsCar != null) TsLetGo(false); if (_psPed != null) PsLetGo(false); RemovePartner(); return; }
            if (now < _nextPartnerThink) return;
            _nextPartnerThink = now + 400;
            UpdateTrafficStop(p, now);
            UpdatePersonStop(p, now);
            UpdatePartner(p, now);
            UpdateTeam(p, now);
        }

        // ------------------------------------------------------------ traffic stop

        /// <summary>The car right in front of the player's car (up to 35 m, within a narrow cone), with an ordinary driver.</summary>
        private Vehicle CarAhead(Ped p, Vehicle mine)
        {
            Vector3 fwd = Function.Call<Vector3>(PM.GET_ENTITY_FORWARD_VECTOR, mine.Handle);
            Vehicle best = null; float bestD = 35f;
            foreach (Vehicle v in NearbyVehicles(p))
            {
                if (v.Handle == mine.Handle || (VehExists(_dutyCar) && v.Handle == _dutyCar.Handle)) continue;
                Vector3 to = v.Position - mine.Position;
                float d = to.Length();
                if (d < 3f || d > bestD) continue;
                to.Normalize();
                if (Vector3.Dot(fwd, to) < 0.88f) continue;   // about 28 degrees either side
                if (Function.Call<int>(PM.GET_VEHICLE_CLASS, v.Handle) == 18) continue;   // emergency vehicles
                if (Function.Call<bool>(PM.IS_ENTITY_A_MISSION_ENTITY, v.Handle) || IsUnitVehicle(v)) continue;   // story, other scripts', the mod's units
                if ((VehExists(_cpCheck) && v.Handle == _cpCheck.Handle) || _cpDone.Contains(v.Handle)) continue;   // the checkpoint's
                Ped d0 = Function.Call<Ped>(PM.GET_PED_IN_VEHICLE_SEAT, v.Handle, -1, 0);
                if (!PedExists(d0) || d0.IsDead || Function.Call<bool>(PM.IS_PED_A_PLAYER, d0.Handle) || IsEmergencyDriver(d0)) continue;
                best = v; bestD = d;
            }
            return best;
        }

        private void PullOverAhead()
        {
            Ped p = PlayerPed();
            if (_tsCar != null) { Notify("Finish this stop first."); return; }
            Vehicle mine = CarOf(p.Handle, false);
            if (mine == null || !VehExists(mine)) { Notify("Get in your police car and drive up behind the car first."); return; }
            if (_callout != CalloutKind.None) { Notify("Finish the callout first (or ~y~Next callout now~s~ to drop it)."); return; }
            Vehicle v = CarAhead(p, mine);
            if (v == null) { Notify("No car right in front of you."); return; }
            Ped d = Function.Call<Ped>(PM.GET_PED_IN_VEHICLE_SEAT, v.Handle, -1, 0);
            if (!Function.Call<bool>(PM.IS_VEHICLE_SIREN_ON, mine.Handle)) Function.Call(PM.SET_VEHICLE_SIREN, mine.Handle, true);
            KeepEntity(v);
            KeepEntity(d);
            Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, d.Handle, true);
            Function.Call(EN.SET_PED_KEEP_TASK, d.Handle, true);
            int roll = _rng.Next(100);
            _tsProfile = roll < 50 ? 1 : roll < 62 ? 2 : roll < 74 ? 3 : roll < 82 ? 4 : roll < 90 ? 5 : 6;
            _tsCar = v; _tsDriver = d; _tsStage = 0; _tsSince = Game.GameTime;
            _tsOut = _tsGreeted = _tsLicence = _tsBreath = _tsSearched = _tsTicketed = false;
            PlayerLine("officer", 1);   // "Pull over to the right!"
            int flee = _tsProfile == 4 || _tsProfile == 5 ? 35 : _tsProfile == 6 ? 20 : 4;
            if (_rng.Next(100) < flee) { CarChase(v, d); _tsCar = null; _tsDriver = null; return; }
            // to the right-hand kerb a little ahead, slowly
            Vector3 fwd = Function.Call<Vector3>(PM.GET_ENTITY_FORWARD_VECTOR, v.Handle);
            Vector3 right = new Vector3(fwd.Y, -fwd.X, 0f);
            Vector3 ahead = v.Position + fwd * 22f;
            Vector3 stop = ahead + right * 3f;   // fallback: just right of the lane
            var side = new OutputArgument();
            if (Function.Call<bool>(PM.GET_POSITION_BY_SIDE_OF_ROAD, ahead.X, ahead.Y, ahead.Z, -1, side))
            {
                Vector3 k = side.GetResult<Vector3>();
                // the road link's side can be the far kerb: only the one to the car's right will do
                Vector3 local = Function.Call<Vector3>(PM.GET_OFFSET_FROM_ENTITY_GIVEN_WORLD_COORDS, v.Handle, k.X, k.Y, k.Z);
                if (local.X > 0.5f && local.Y > 5f && k.DistanceTo(v.Position) < 45f) stop = k;
            }
            Function.Call(PM.TASK_VEHICLE_DRIVE_TO_COORD, d.Handle, v.Handle, stop.X, stop.Y, stop.Z, 7f, 0, Function.Call<int>(MN.GET_ENTITY_MODEL, v.Handle), 786475, 3f, 30f);   // stops for cars, not for lights
            Function.Call(PM.SET_VEHICLE_INDICATOR_LIGHTS, v.Handle, 0, true);   // indicating right
            Notify("~b~Traffic stop:~s~ the " + VehicleName(v) + " is pulling over.");
        }

        private void UpdateTrafficStop(Ped p, int now)
        {
            if (_tsCar == null) return;
            Ped d = _tsDriver;
            if (!VehExists(_tsCar) || !PedExists(d) || d.IsDead) { TsLetGo(false); return; }
            if (p.Position.DistanceTo(_tsCar.Position) > 150f) { Notify("~c~You left the traffic stop."); TsLetGo(false); return; }
            if (_tsStage == 0)
            {
                float speed = Function.Call<float>(PM.GET_ENTITY_SPEED, _tsCar.Handle);
                if ((speed < 0.6f && now - _tsSince > 2500) || now - _tsSince > 14000)
                {
                    _tsStage = 1;
                    Function.Call(PM.TASK_VEHICLE_TEMP_ACTION, d.Handle, _tsCar.Handle, 1, 1000000);   // brake and wait
                    Function.Call(PM.SET_VEHICLE_INDICATOR_LIGHTS, _tsCar.Handle, 0, true);
                    Function.Call(PM.SET_VEHICLE_INDICATOR_LIGHTS, _tsCar.Handle, 1, true);   // hazards
                    Notify("~b~Traffic stop:~s~ walk up to the driver, then open the police menu (~y~" + KeyLabel(_policeMenuKey) + "~s~).");
                }
                return;
            }
            if (!_tsGreeted && !_tsOut && Function.Call<bool>(PM.IS_PED_ON_FOOT, p.Handle) && p.Position.DistanceTo(d.Position) < 3.5f)
            {
                _tsGreeted = true;
                PlayerLine("officer", 2);   // "Turn off the engine and put your hands on the wheel."
                if (_enabled && _npcVoices) Delay(2600, () => { if (PedExists(d)) SayLine(d, "stopped", _tsProfile == 1 ? 1 : 8, true); });
            }
        }

        private bool NearStop(float reach)
        {
            Ped p = PlayerPed();
            Entity at = _tsOut && PedExists(_tsDriver) ? (Entity)_tsDriver : _tsCar;
            if (at == null || p.Position.DistanceTo(at.Position) > reach) { Notify("Walk up to the driver first."); return false; }
            if (_tsStage == 0) { Notify("Wait until the car has stopped."); return false; }
            return true;
        }

        private string TsResultText()
        {
            switch (_tsProfile)
            {
                case 2: return "~y~no licence";
                case 4: return "~r~WANTED";
                case 5: return "~r~stolen car";
                default: return "~g~OK";
            }
        }

        private void TsLicence()
        {
            if (!NearStop(6f)) return;
            PlayerLine("police_shout", 8);   // "Licence and papers, please."
            Ped d = _tsDriver;
            if (_enabled && _npcVoices) Delay(1800, () => { if (PedExists(d)) { if (_tsProfile == 2) SayLine(d, "stopped", 6, true); else SayLine(d, "driver", 1, true); } });
            _tsLicence = true;
            string crime = WantedCrimes[_rng.Next(WantedCrimes.Length)];
            Delay(3200, () =>
            {
                switch (_tsProfile)
                {
                    case 2: Notify("~y~No driving licence.~s~ A ticket, or an arrest."); break;
                    case 4: Notify("~r~WANTED:~s~ an open warrant for " + crime + "."); break;
                    case 5: Notify("~r~The car is reported stolen.~s~"); Delay(800, () => PlayerLine("officer", 11)); break;
                    default: Notify("~g~Licence and papers OK."); break;
                }
            });
        }

        private static readonly string[] WantedCrimes = { "armed robbery", "assault", "car theft", "drug dealing", "burglary", "a hit and run" };

        private void TsBreath()
        {
            if (!NearStop(6f)) return;
            PlayerLine("officer", 4);   // "Have you been drinking? Blow into this."
            Ped d = _tsDriver;
            _tsBreath = true;
            Delay(3500, () =>
            {
                if (_tsProfile == 3)
                {
                    if (_enabled && _npcVoices && PedExists(d)) SayLine(d, "stopped", 2, true);   // "I only had one drink..."
                    Notify("~r~Breath test: " + (0.30 + _rng.NextDouble() * 0.45).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " mg/L~s~ - over the limit.");
                }
                else Notify("~g~Breath test: 0.00~s~ - sober.");
            });
        }

        private void TsSearch()
        {
            if (!NearStop(4.5f)) return;
            Ped p = PlayerPed();
            if (!Function.Call<bool>(PM.IS_PED_ON_FOOT, p.Handle)) { Notify("Get out of your car to search."); return; }
            PlayerLine("officer", 5);   // "I'm going to search your car."
            Vehicle v = _tsCar;
            Ped d = _tsDriver;
            Function.Call(PM.SET_VEHICLE_DOOR_OPEN, v.Handle, 5, false, false);   // the boot
            Function.Call(PM.TASK_START_SCENARIO_IN_PLACE, p.Handle, "CODE_HUMAN_POLICE_INVESTIGATE", 0, true);
            _searchUntil = Game.GameTime + 6000;
            _tsSearched = true;
            int prof = _tsProfile;
            Delay(6000, () =>
            {
                StopSearching();
                if (VehExists(v)) Function.Call(PM.SET_VEHICLE_DOORS_SHUT, v.Handle, false);
                if (prof == 6)
                {
                    if (_enabled && _npcVoices && PedExists(d)) SayLine(d, "stopped", 4, true);   // "That's not mine!"
                    Notify("~r~Found drugs and a pistol~s~ in the car.");
                }
                else Notify("~g~Nothing found~s~ in the car.");
            });
        }

        private void TsOrderOut()
        {
            if (!NearStop(8f)) return;
            PlayerLine("officer", 3);   // "Please step out of the car."
            Ped d = _tsDriver;
            Function.Call(PM.TASK_LEAVE_VEHICLE, d.Handle, _tsCar.Handle, 256);
            _tsOut = true;
            Delay(2200, () => { if (PedExists(d) && _enabled && _npcVoices) SayLine(d, "stopped", 5, true); });   // "Okay, okay, I'm getting out."
            Delay(3500, () =>
            {
                if (PedExists(d) && !d.IsDead && _tsOut && _tsDriver != null && _tsDriver.Handle == d.Handle && !Function.Call<bool>(PM.IS_PED_IN_ANY_VEHICLE, d.Handle, false))
                    Function.Call(PM.TASK_TURN_PED_TO_FACE_ENTITY, d.Handle, PlayerPed().Handle, -1);
            });
        }

        private void TsTicket()
        {
            if (!NearStop(8f)) return;
            if (_tsTicketed) { Notify("They already have a ticket."); return; }
            _tsTicketed = true;
            PlayerLine("officer", _tsProfile == 1 && _rng.Next(2) == 0 ? 10 : 6);   // "You were driving too fast." / "Here's your ticket."
            Ped d = _tsDriver;
            if (_enabled && _npcVoices) Delay(2400, () => { if (PedExists(d)) SayLine(d, "stopped", 3, true); });   // "Please don't fine me!"
            PayDuty(_dutyFine, "Ticket written.");
            Delay(4200, () => { if (_tsDriver != null && _tsDriver.Handle == d.Handle) TsLetGo(true); });
        }

        private void TsArrest()
        {
            if (!NearStop(10f)) return;
            Vehicle v = _tsCar;
            Ped d = _tsDriver;
            bool risky = _tsProfile >= 4;
            bool innocent = _tsProfile == 1;
            StopSearching();
            ClearTrafficStop();
            bool seated = PedExists(d) && VehExists(v) && Function.Call<bool>(PM.IS_PED_IN_VEHICLE, d.Handle, v.Handle, false);
            if (seated) ArrestDriver(v, d, risky);
            else
            {
                ArrestPerson(d, risky && _rng.Next(100) < 30);
                if (VehExists(v)) WithHandle(EN.SET_VEHICLE_AS_NO_LONGER_NEEDED, v.Handle);
            }
            foreach (Suspect s in _suspects) if (PedExists(s.Ped) && s.Ped.Handle == d.Handle) s.Innocent = innocent;
        }

        private bool _tsOutWas, _tsTicketed, _psFined;
        private int _searchUntil;   // the player is searching a car or frisking someone (a scenario) until then

        /// <summary>Ends the player's search or frisk scenario, if one is still running.</summary>
        private void StopSearching()
        {
            if (_searchUntil == 0) return;
            _searchUntil = 0;
            Ped me = PlayerPed();
            if (PedExists(me) && Function.Call<bool>(PM.IS_PED_ON_FOOT, me.Handle)) Function.Call(EN.CLEAR_PED_TASKS, me.Handle);
        }

        private void ClearTrafficStop()
        {
            _tsOutWas = _tsOut;
            if (VehExists(_tsCar)) { Function.Call(PM.SET_VEHICLE_INDICATOR_LIGHTS, _tsCar.Handle, 0, false); Function.Call(PM.SET_VEHICLE_INDICATOR_LIGHTS, _tsCar.Handle, 1, false); }
            _tsCar = null;
            _tsDriver = null;
        }

        /// <summary>The stop is over: the driver gets back in (if out) and drives on; the car and driver go back to the game.</summary>
        private void TsLetGo(bool spoken, bool immediate = false)
        {
            Vehicle v = _tsCar;
            Ped d = _tsDriver;
            bool wasOut = _tsOut;
            StopSearching();
            ClearTrafficStop();
            if (spoken)
            {
                PlayerLine("officer", 12);   // "Thanks for your cooperation."
                if (_enabled && _npcVoices && PedExists(d)) Delay(1800, () => { if (PedExists(d)) SayLine(d, "stopped", 9, true); });
            }
            if (!VehExists(v)) { if (PedExists(d)) ReleasePed(d); return; }
            if (PedExists(d) && !d.IsDead && wasOut && !Function.Call<bool>(PM.IS_PED_IN_VEHICLE, d.Handle, v.Handle, false))
            {
                if (immediate) Function.Call(PM.SET_PED_INTO_VEHICLE, d.Handle, v.Handle, -1);   // the script is stopping: no time to walk
                else
                {
                    Function.Call(PM.TASK_ENTER_VEHICLE, d.Handle, v.Handle, 10000, -1, 1f, 1, 0);
                    Delay(8000, () => FinishLetGo(v, d));
                    return;
                }
            }
            FinishLetGo(v, d);
        }

        private void FinishLetGo(Vehicle v, Ped d)
        {
            if (VehExists(v) && PedExists(d) && !d.IsDead && Function.Call<bool>(PM.IS_PED_IN_VEHICLE, d.Handle, v.Handle, false))
                ReleaseCheckedCar(v, false);   // drives on
            bool held = false;   // arrested in the meantime: custody keeps them
            if (PedExists(d)) foreach (Prisoner x in _custody) if (PedExists(x.Ped) && x.Ped.Handle == d.Handle) held = true;
            if (PedExists(d) && !held) ReleasePed(d);
            if (VehExists(v)) WithHandle(EN.SET_VEHICLE_AS_NO_LONGER_NEEDED, v.Handle);
        }

        private void ReleasePed(Ped d)
        {
            Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, d.Handle, false);
            WithHandle(EN.SET_PED_AS_NO_LONGER_NEEDED, d.Handle);
        }

        // ------------------------------------------------------------ person stop

        private void StopPersonAhead()
        {
            Ped p = PlayerPed();
            if (_psPed != null) { Notify("Finish this stop first."); return; }
            if (!Function.Call<bool>(PM.IS_PED_ON_FOOT, p.Handle)) { Notify("Get out of the car first."); return; }
            if (_callout != CalloutKind.None) { Notify("Finish the callout first."); return; }
            Vector3 fwd = Function.Call<Vector3>(PM.GET_ENTITY_FORWARD_VECTOR, p.Handle);
            Ped best = null; float bestD = 9f;
            foreach (Ped w in NativeNearbyPeds(p, 10f))
            {
                if (!PedExists(w) || w.IsDead || w.Handle == p.Handle || IsParkedStoryPed(w)) continue;
                if ((_partner != null && w.Handle == _partner.Handle) || Function.Call<bool>(PM.IS_PED_IN_ANY_VEHICLE, w.Handle, false)) continue;
                int t = Function.Call<int>(EN.GET_PED_TYPE, w.Handle);
                if (t == 6 || t == 27 || t == 28 || t == 20 || t == 21 || t == 29) continue;   // cops, SWAT, animals, medics, firemen, army
                if (Function.Call<bool>(PM.IS_ENTITY_A_MISSION_ENTITY, w.Handle) || Function.Call<bool>(PM.IS_PED_A_PLAYER, w.Handle)) continue;
                Vector3 to = w.Position - p.Position;
                float d = to.Length();
                if (d > bestD || d < 0.3f) continue;
                to.Normalize();
                if (Vector3.Dot(fwd, to) < 0.6f) continue;
                best = w; bestD = d;
            }
            if (best == null) { Notify("Face the person you want to stop (up to 9 m)."); return; }
            Ped s = best;
            KeepEntity(s);
            Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, s.Handle, true);
            Function.Call(EN.CLEAR_PED_TASKS, s.Handle);
            Function.Call(PM.TASK_TURN_PED_TO_FACE_ENTITY, s.Handle, p.Handle, 1500);
            Delay(1600, () => { if (PedExists(s) && _psPed != null && _psPed.Handle == s.Handle) Function.Call(PM.TASK_STAND_STILL, s.Handle, 120000); });
            int roll = _rng.Next(100);
            _psProfile = roll < 55 ? 1 : roll < 67 ? 2 : roll < 72 ? 3 : roll < 82 ? 4 : roll < 90 ? 5 : 6;
            _psPed = s; _psSince = Game.GameTime; _psId = _psFrisked = _psFined = false;
            PlayerLine("officer", 7);   // "Hold on! Police! I need a word with you."
            int flee = _psProfile == 4 ? 40 : _psProfile >= 5 ? 25 : 3;
            if (_rng.Next(100) < flee)
            {
                _psPed = null;
                Delay(900, () => FootChase(s));
                return;
            }
            if (_psProfile == 3) DrunkWalk(s);
            if (_enabled && _npcVoices) Delay(1900, () => { if (PedExists(s)) SayLine(s, "stopped", _psProfile == 1 ? 1 : 12, true); });
        }

        private void DrunkWalk(Ped s)
        {
            Function.Call(PM.REQUEST_CLIP_SET, "move_m@drunk@verydrunk");
            for (int t = 1; t <= 4; t++)
                Delay(700 * t, () =>
                {
                    if (PedExists(s) && Function.Call<bool>(PM.HAS_CLIP_SET_LOADED, "move_m@drunk@verydrunk"))
                        Function.Call(PM.SET_PED_MOVEMENT_CLIPSET, s.Handle, "move_m@drunk@verydrunk", 1f);
                });
        }

        private void UpdatePersonStop(Ped p, int now)
        {
            if (_psPed == null) return;
            if (!PedExists(_psPed) || _psPed.IsDead) { Ped dead = _psPed; _psPed = null; StopSearching(); if (PedExists(dead)) ReleasePed(dead); return; }
            if (p.Position.DistanceTo(_psPed.Position) > 60f) { Notify("~c~You walked away from the stop."); PsLetGo(false); }
        }

        private bool NearPerson(float reach)
        {
            if (_psPed == null || !PedExists(_psPed)) return false;
            if (PlayerPed().Position.DistanceTo(_psPed.Position) > reach) { Notify("Walk up to them first."); return false; }
            return true;
        }

        private string PsResultText()
        {
            switch (_psProfile)
            {
                case 2: return "~y~no ID";
                case 4: return "~r~WANTED";
                default: return "~g~OK";
            }
        }

        private void PsId()
        {
            if (!NearPerson(4f)) return;
            PlayerLine("police_check", 1);   // "Show me your ID, please."
            Ped s = _psPed;
            if (_enabled && _npcVoices) Delay(1800, () => { if (PedExists(s)) SayLine(s, "stopped", _psProfile == 2 ? 6 : 7, true); });
            _psId = true;
            string crime = WantedCrimes[_rng.Next(WantedCrimes.Length)];
            Delay(3200, () =>
            {
                if (_psProfile == 2) Notify("~y~No ID card.~s~");
                else if (_psProfile == 4) Notify("~r~WANTED:~s~ an open warrant for " + crime + ".");
                else if (_psProfile == 3) Notify("~y~ID OK~s~ - but they smell of alcohol.");
                else Notify("~g~ID OK.~s~");
            });
        }

        private void PsFrisk()
        {
            if (!NearPerson(2.5f)) return;
            Ped p = PlayerPed(), s = _psPed;
            PlayerLine("officer", 8);   // "Turn around and put your hands on your head."
            Function.Call(PM.TASK_HANDS_UP, s.Handle, 9000, p.Handle, -1, false);
            _psFrisked = true;
            int prof = _psProfile;
            Delay(3800, () =>
            {
                if (_psPed == null || _psPed.Handle != s.Handle) return;   // arrested, let go or ran meanwhile
                PlayerLine("officer", 9);   // "I'm going to search you."
                Ped me = PlayerPed();
                if (PedExists(me) && Function.Call<bool>(PM.IS_PED_ON_FOOT, me.Handle))
                {
                    Function.Call(PM.TASK_START_SCENARIO_IN_PLACE, me.Handle, "CODE_HUMAN_POLICE_INVESTIGATE", 0, true);
                    _searchUntil = Game.GameTime + 5000;
                }
            });
            Delay(8800, () =>
            {
                StopSearching();
                if (prof == 5) { Notify("~r~A pistol~s~ in their waistband."); if (_enabled && _npcVoices && PedExists(s)) SayLine(s, "stopped", 11, true); }
                else if (prof == 6) { Notify("~r~Drugs~s~ in their pocket."); if (_enabled && _npcVoices && PedExists(s)) SayLine(s, "stopped", 4, true); }
                else { Notify("~g~Nothing found.~s~"); if (_enabled && _npcVoices && PedExists(s)) SayLine(s, "stopped", 12, true); }
            });
        }

        private void PsFine()
        {
            if (!NearPerson(5f)) return;
            if (_psFined) { Notify("They already have a fine."); return; }
            _psFined = true;
            PlayerLine("officer", 6);   // "Here's your ticket."
            Ped s = _psPed;
            if (_enabled && _npcVoices) Delay(2200, () => { if (PedExists(s)) SayLine(s, "stopped", 3, true); });
            PayDuty(Math.Max(0, _dutyFine / 2), "Fine written.");
            Delay(3600, () => { if (_psPed != null && _psPed.Handle == s.Handle) PsLetGo(false); });
        }

        private void PsArrest()
        {
            if (!NearPerson(8f)) return;
            Ped s = _psPed;
            _psPed = null;
            StopSearching();
            ArrestPerson(s, _psProfile >= 4 && _rng.Next(100) < 25);
            foreach (Suspect x in _suspects) if (PedExists(x.Ped) && x.Ped.Handle == s.Handle) x.Innocent = _psProfile == 1;
        }

        private void PsLetGo(bool spoken)
        {
            Ped s = _psPed;
            _psPed = null;
            StopSearching();
            if (s == null || !PedExists(s)) return;
            if (spoken)
            {
                PlayerLine("officer", 12);   // "Thanks for your cooperation."
                if (_enabled && _npcVoices) Delay(1600, () => { if (PedExists(s)) SayLine(s, "stopped", 9, true); });
            }
            Function.Call(EN.CLEAR_PED_TASKS, s.Handle);
            ReleasePed(s);
        }

        // ------------------------------------------------------------ arrests and chases (through the duty's suspect flow)

        private void TakeSuspect(Ped d, Vehicle car, CalloutKind kind)
        {
            if (_callout != CalloutKind.None) EndCallout(false, true);
            KeepEntity(d);
            if (car != null) KeepEntity(car);
            _suspects.Clear();
            _callCar = car;
            _callPos = d.Position;
            _callLoading = false;
            _callArrived = true;
            _callSince = Game.GameTime;
            _callout = kind;
            Function.Call(EN.SET_PED_KEEP_TASK, d.Handle, true);
            Function.Call(PD.SET_PED_FLEE_ATTRIBUTES, d.Handle, 0, false);
        }

        /// <summary>A person on foot: "You're under arrest" - they give up (then E cuffs), or now and then run.</summary>
        private void ArrestPerson(Ped d, bool runs)
        {
            if (!PedExists(d) || d.IsDead) { if (PedExists(d)) ReleasePed(d); return; }
            TakeSuspect(d, null, CalloutKind.Stop);
            var s = new Suspect { Ped = d, BailedOut = true };
            _suspects.Add(s);
            AddSuspectBlip(s);
            if (runs) { PlayerLine("police_shout", 4); Flee(s, PlayerPed()); Notify("~r~They're running!~s~ Catch them."); }
            else { PlayerLine("police_shout", 3); Surrender(s, PlayerPed()); Notify("~y~Walk up and press ~INPUT_CONTEXT~ to cuff them."); }
        }

        private void FootChase(Ped d)
        {
            if (!PedExists(d) || d.IsDead) { if (PedExists(d)) ReleasePed(d); return; }
            TakeSuspect(d, null, CalloutKind.Stop);
            var s = new Suspect { Ped = d, BailedOut = true };
            _suspects.Add(s);
            AddSuspectBlip(s);
            if (_enabled && _npcVoices) SayLine(d, "stopped", 10, true);   // "You'll never catch me!"
            PlayerLine("police_shout", 4);   // "Don't run!"
            Flee(s, PlayerPed());
            Notify("~r~They're running!~s~ Catch them (aim, taze, or tackle them).");
        }

        private void CarChase(Vehicle v, Ped d)
        {
            TakeSuspect(d, v, CalloutKind.Pursuit);
            var s = new Suspect { Ped = d, Fleeing = true };
            _suspects.Add(s);
            Function.Call(EN.CLEAR_PED_TASKS, d.Handle);
            Function.Call(PM.TASK_VEHICLE_MISSION_PED_TARGET, d.Handle, v.Handle, PlayerPed().Handle, 8, 45f, DriveStyleEmergency, 400f, 0f, true);
            _callBlip = Function.Call<int>(EN.ADD_BLIP_FOR_ENTITY, v.Handle);
            Function.Call(EN.SET_BLIP_COLOUR, _callBlip, 1);
            if (_enabled && _npcVoices) SayLine(d, "stopped", 10, true);
            Notify("~r~The driver floors it!~s~ Chase the " + VehicleName(v) + ".");
        }

        // ------------------------------------------------------------ backup

        private string BackupText()
        {
            int n = 0;
            foreach (Unit u in _units) if (u.Backup && !u.Team && u.State != UnitState.Leaving) n++;
            return n == 0 ? "" : "~b~" + n + " on the way / with you";
        }

        private void CallBackup()
        {
            if (_duty != DutyState.On) { Notify("Go on police duty first."); return; }
            int have = 0;
            foreach (Unit u in _units) if (u.Backup && !u.Team && u.State != UnitState.Leaving) have++;
            if (have >= 4) { Notify("~b~Four backup units~s~ are already with you."); return; }
            Vector3 at = PlayerPed().Position;
            int sent = 0;
            for (int i = 0; i < 2 && have + sent < 4; i++) if (DispatchBackup(at)) sent++;
            if (sent == 0) { Notify("~r~No backup available right now."); return; }
            PlayerLine("police_radio", 4);   // "Send backup!"
            Delay(2500, () => Radio(17, "Backup is on the way!"));
        }

        /// <summary>A big callout: one backup car is sent at once (more from the police menu).</summary>
        private void AutoBackup()
        {
            if (!_emEnabled) return;
            int have = 0;
            foreach (Unit u in _units) if (u.Backup && !u.Team && u.State != UnitState.Leaving) have++;
            if (have == 0 && DispatchBackup(PlayerPed().Position)) Delay(4000, () => Radio(17, "Backup is on the way!"));
        }

        private void DismissBackup()
        {
            int n = 0;
            int now = Game.GameTime;
            for (int i = _units.Count - 1; i >= 0; i--)
            {
                Unit u = _units[i];
                if (!u.Backup || u.Team || u.State == UnitState.Leaving) continue;   // (the police team has its own switch)
                if (u.State == UnitState.Loading) { Release(u); _units.RemoveAt(i); }   // not on the road yet
                else { SetState(u, UnitState.Leaving, now); StartLeaving(u); }
                n++;
            }
            Notify(n == 0 ? "No backup with you." : "~b~Backup released.~s~ Thanks, everyone.");
        }

        /// <summary>A backup unit on scene: armed suspects are fought, suspects who gave up are covered, runners are chased;
        /// with nothing to do the officers stay near the player, and get back in their car to follow when the player drives off.</summary>
        private bool StepBackup(Unit u, Ped player, int now)
        {
            Ped driver = u.Crew.Count > 0 ? u.Crew[0] : null;
            if (_duty != DutyState.On || (u.Team && !_dutyTeam && u.TeamJob == 0))
            {
                if (u.State != UnitState.Leaving) { SetState(u, UnitState.Leaving, now); StartLeaving(u); }
            }
            if (u.Team && TeamStep(u, player, now)) return true;   // the team's prisoner run comes first
            switch (u.State)
            {
                case UnitState.Driving:
                {
                    float dist = u.Car.Position.DistanceTo(player.Position);
                    bool playerDriving = Function.Call<bool>(PM.IS_PED_IN_ANY_VEHICLE, player.Handle, false);
                    if (playerDriving && dist < 25f)
                    {
                        // escort the player's car instead of getting out (given once; again only if the task ended)
                        if (PedExists(driver) && !driver.IsDead && (!u.Escorting || TaskStatus(driver, 0xB41F1A34) > 1))   // SCRIPT_TASK_VEHICLE_MISSION
                        {
                            Function.Call(PM.TASK_VEHICLE_MISSION_PED_TARGET, driver.Handle, u.Car.Handle, player.Handle, 7, 60f, DriveStyleEmergency, 10f, 0f, true);   // keeps up at any speed
                            u.Escorting = true;
                        }
                        return true;
                    }
                    if (u.Escorting)
                    {
                        u.Escorting = false;
                        if (dist >= 25f)
                        {
                            // lost the player: drive to them again (if they stopped nearby, the crew gets out below)
                            u.Target = player.Position;
                            DriveTo(u, driver);
                            u.NextProgressCheck = now + 6000;
                        }
                    }
                    // the player moved on: keep heading to where they are now
                    if (player.Position.DistanceTo(u.Target) > 40f && now >= u.NextProgressCheck)
                    {
                        u.Target = player.Position;
                        DriveTo(u, driver);
                        u.NextProgressCheck = now + 6000;
                    }
                    if (u.BailOut || dist < 25f)
                    {
                        SetState(u, UnitState.Exiting, now);
                        Function.Call(EN.SET_VEHICLE_HAS_MUTED_SIRENS, u.Car.Handle, true);
                        foreach (Ped c in u.Crew) if (PedExists(c) && !c.IsDead) Function.Call(PM.TASK_LEAVE_VEHICLE, c.Handle, u.Car.Handle, 0);
                    }
                    return true;
                }
                case UnitState.Exiting:
                    if (now - u.StateSince < 2200) return true;
                    SetState(u, UnitState.OnScene, now);
                    if (PedExists(driver) && !driver.IsDead) SayLine(driver, "police_radio", 2, true);   // "We've arrived at the scene."
                    u.SceneTaskDone = false;
                    return true;
                case UnitState.OnScene:
                {
                    // the player drove off: back in the car and follow
                    if (Function.Call<bool>(PM.IS_PED_IN_ANY_VEHICLE, player.Handle, false) && player.Position.DistanceTo(u.Car.Position) > 30f)
                    {
                        if (u.BoardSince == 0) u.BoardSince = now;
                        bool allIn = true;
                        for (int i = 0; i < u.Crew.Count; i++)
                        {
                            Ped c = u.Crew[i];
                            if (!PedExists(c) || c.IsDead || Function.Call<bool>(PM.IS_PED_IN_VEHICLE, c.Handle, u.Car.Handle, false)) continue;
                            allIn = false;
                            int seat = i == 0 ? -1 : i - 1;
                            if (now - u.BoardSince > 30000) Function.Call(PM.SET_PED_INTO_VEHICLE, c.Handle, u.Car.Handle, seat);   // took too long: in they go
                            else if (TaskStatus(c, 0x950B6492) > 1)   // SCRIPT_TASK_ENTER_VEHICLE: not already on the way in
                                Function.Call(PM.TASK_ENTER_VEHICLE, c.Handle, u.Car.Handle, 20000, seat, 2f, 1, 0);
                        }
                        if (allIn || now - u.BoardSince > 30000)
                        {
                            u.BoardSince = 0;
                            Function.Call(EN.SET_VEHICLE_HAS_MUTED_SIRENS, u.Car.Handle, false);
                            u.Target = player.Position;
                            SetState(u, UnitState.Driving, now);
                            u.NextProgressCheck = now + 6000;
                            DriveTo(u, driver);
                        }
                        return true;
                    }
                    u.BoardSince = 0;
                    if (now < u.NextLine) return true;
                    u.NextLine = now + 1500;
                    for (int i = 0; i < u.Crew.Count; i++) AssistOfficer(u.Crew[i], player, i);
                    return true;
                }
                case UnitState.Leaving:
                {
                    bool allIn = true;
                    foreach (Ped c in u.Crew)
                        if (PedExists(c) && !c.IsDead && !Function.Call<bool>(PM.IS_PED_IN_VEHICLE, c.Handle, u.Car.Handle, false)) allIn = false;
                    if (allIn || now - u.StateSince > 25000)
                    {
                        if (PedExists(driver) && Function.Call<bool>(PM.IS_PED_IN_VEHICLE, driver.Handle, u.Car.Handle, false))
                            Function.Call(EN.TASK_VEHICLE_DRIVE_WANDER, driver.Handle, u.Car.Handle, 18f, DriveStyleNormal);
                        return false;
                    }
                    return true;
                }
            }
            return true;
        }

        /// <summary>One officer (backup or partner) helping with the callout's suspects.</summary>
        // officer handle -> the task AssistOfficer gave them: target handle * 4 + kind (1 follow player, 2 combat, 3 chase)
        private readonly Dictionary<int, long> _assistTask = new Dictionary<int, long>();

        private int TaskStatus(Ped p, uint scriptTask)
        {
            return Function.Call<int>(PM.GET_SCRIPT_TASK_STATUS, p.Handle, unchecked((int)scriptTask));   // 0 starting, 1 doing it, 7 none
        }

        /// <summary>True when the officer should be given this task now (it is new, or the last one ended).</summary>
        private bool NewAssist(Ped c, int target, int kind, bool stillDoing)
        {
            long key = (long)target * 4 + kind;
            long had;
            if (_assistTask.TryGetValue(c.Handle, out had) && had == key && stillDoing) return false;
            if (_assistTask.Count > 64) _assistTask.Clear();
            _assistTask[c.Handle] = key;
            return true;
        }

        /// <summary>A suspect gave up: officers fighting them stop shooting and cover them.</summary>
        private void CeaseFire(int suspect)
        {
            var officers = new List<Ped>();
            foreach (Unit u in _units) if (u.Backup) officers.AddRange(u.Crew);
            if (_partner != null) officers.Add(_partner);
            foreach (Ped o in officers)
            {
                if (!PedExists(o) || o.IsDead || !Function.Call<bool>(PM.IS_PED_IN_COMBAT, o.Handle, suspect)) continue;
                Function.Call(PM.TASK_AIM_GUN_AT_ENTITY, o.Handle, suspect, 2000, false);
                _assistTask.Remove(o.Handle);
            }
        }

        private void AssistOfficer(Ped c, Ped player, int slot)
        {
            if (!PedExists(c) || c.IsDead || Function.Call<bool>(PM.IS_PED_IN_ANY_VEHICLE, c.Handle, false)) return;
            Suspect target = null; float best = 80f;
            foreach (Suspect s in _suspects)
            {
                if (s.Resolved || s.Cuffed || !PedExists(s.Ped) || s.Ped.IsDead) continue;
                float d = s.Ped.Position.DistanceTo(c.Position);
                if (d < best) { best = d; target = s; }
            }
            if (target == null)
            {
                // nothing to do: stay close to the player
                if (c.Position.DistanceTo(player.Position) > 12f && NewAssist(c, player.Handle, 1, TaskStatus(c, 0x4924437D) <= 1))   // SCRIPT_TASK_GO_TO_ENTITY
                    Function.Call(PM.TASK_GO_TO_ENTITY, c.Handle, player.Handle, -1, 4f + slot, 2f, 0, 0);
                return;
            }
            int h = target.Ped.Handle;
            if (target.Surrendered || target.Downed) { _assistTask.Remove(c.Handle); Function.Call(PM.TASK_AIM_GUN_AT_ENTITY, c.Handle, h, 2000, false); }
            else if (target.Armed || Function.Call<bool>(PM.IS_PED_IN_COMBAT, h, player.Handle) || Function.Call<bool>(PM.IS_PED_IN_COMBAT, h, c.Handle))
            {
                if (NewAssist(c, h, 2, Function.Call<bool>(PM.IS_PED_IN_COMBAT, c.Handle, h)))
                    Function.Call(PM.TASK_COMBAT_PED, c.Handle, h, 0, 16);
                if (_rng.Next(6) == 0) SayLine(c, "police_shout", 2, false);   // "Drop the weapon!"
            }
            else if (target.Fleeing && !Function.Call<bool>(PM.IS_PED_IN_ANY_VEHICLE, h, false))
            {
                if (NewAssist(c, h, 3, TaskStatus(c, 0x4924437D) <= 1))
                    Function.Call(PM.TASK_GO_TO_ENTITY, c.Handle, h, -1, 1.5f, 3f, 0, 0);   // run after them
                if (_rng.Next(6) == 0) SayLine(c, "police_shout", 4, false);   // "Don't run!"
            }
            else { _assistTask.Remove(c.Handle); Function.Call(PM.TASK_AIM_GUN_AT_ENTITY, c.Handle, h, 2000, false); }
        }

        // ------------------------------------------------------------ the partner officer

        private void SetPartner(bool on)
        {
            _dutyPartner = on;
            if (!on) { RemovePartner(); Notify("~b~Partner~s~ off."); }
            else if (_duty == DutyState.On) { RequestPartner(); Notify("~b~Partner~s~ on the way to you."); }
        }

        private void RequestPartner()
        {
            if (_partner != null && PedExists(_partner) && !_partner.IsDead) return;
            _partnerModel = HashKey(_rng.Next(3) == 0 ? "s_f_y_cop_01" : "s_m_y_cop_01");
            Function.Call(EN.REQUEST_MODEL, _partnerModel);
            _partnerLoading = true;
            _partnerDownNoted = false;
        }

        private void UpdatePartner(Ped p, int now)
        {
            if (!_dutyPartner) return;
            if (_partnerLoading)
            {
                if (!Function.Call<bool>(EN.HAS_MODEL_LOADED, _partnerModel)) return;
                _partnerLoading = false;
                SpawnPartner(p);
                Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _partnerModel);
                return;
            }
            if (_partner == null) { RequestPartner(); return; }
            if (!PedExists(_partner)) { _partner = null; RemoveBlip(ref _partnerBlip); return; }
            if (_partner.IsDead)
            {
                if (_partnerDownNoted && now - _partnerDownAt > 90000 && (_partner.Position.DistanceTo(p.Position) > 60f || !Function.Call<bool>(PM.IS_ENTITY_ON_SCREEN, _partner.Handle)))
                {
                    // the body goes back to the game; a new partner comes on the next tick
                    WithHandle(EN.SET_PED_AS_NO_LONGER_NEEDED, _partner.Handle);
                    _partner = null;
                    Notify("~b~A new partner~s~ is on the way to you.");
                    return;
                }
                if (!_partnerDownNoted)
                {
                    _partnerDownNoted = true;
                    _partnerDownAt = now;
                    Radio(18, "An officer needs help now!");
                    Notify("~r~Your partner is down!~s~ An ambulance is coming.");
                    CallService(Service.Ambulance, false);
                    RemoveBlip(ref _partnerBlip);
                }
                return;
            }
            // left far behind (a long drive): into the player's car
            Vehicle pv = CarOf(p.Handle, false);
            if (pv != null && _partner.Position.DistanceTo(p.Position) > 120f && !Function.Call<bool>(PM.IS_ENTITY_ON_SCREEN, _partner.Handle))
                for (int seat = 0; seat < 3; seat++)
                    if (Function.Call<bool>(PM.IS_VEHICLE_SEAT_FREE, pv.Handle, seat, false)) { Function.Call(PM.TASK_WARP_PED_INTO_VEHICLE, _partner.Handle, pv.Handle, seat); break; }
            // the partner at the wheel (police menu > Partner drives)
            PartnerDrive(p, pv, now);
            // at a callout: help with the suspects (in the car the group follows the player by itself)
            if (_callout != CalloutKind.None && _callArrived && pv == null) AssistOfficer(_partner, p, 0);
            else if (_assistTask.Remove(_partner.Handle) && !Function.Call<bool>(PM.IS_PED_IN_ANY_VEHICLE, _partner.Handle, false))
                Function.Call(EN.CLEAR_PED_TASKS, _partner.Handle);   // done helping: the group's own follow (and getting in the car) takes over
        }

        private void SpawnPartner(Ped p)
        {
            Vehicle pv = CarOf(p.Handle, false);
            Ped partner = null;
            if (pv != null && Function.Call<bool>(PM.IS_VEHICLE_SEAT_FREE, pv.Handle, 0, false))
                partner = Function.Call<Ped>(PM.CREATE_PED_INSIDE_VEHICLE, pv.Handle, 6, _partnerModel, 0, false, false);
            if (!PedExists(partner))
            {
                Vector3 at = p.Position + Function.Call<Vector3>(PM.GET_ENTITY_FORWARD_VECTOR, p.Handle) * -2f;
                partner = Function.Call<Ped>(PM.CREATE_PED, 6, _partnerModel, at.X, at.Y, at.Z - 1f, p.Heading, false, false);
            }
            if (!PedExists(partner)) return;
            int h = partner.Handle;
            Function.Call(PM.SET_PED_AS_GROUP_MEMBER, h, Function.Call<int>(PM.GET_PLAYER_GROUP, PlayerId()));
            Function.Call(PM.SET_PED_NEVER_LEAVES_GROUP, h, true);
            Function.Call(PM.SET_PED_RELATIONSHIP_GROUP_HASH, h, CopGroup);
            Function.Call(PM.GIVE_WEAPON_TO_PED, h, HashKey("WEAPON_COMBATPISTOL"), 250, false, false);
            Function.Call(PM.GIVE_WEAPON_TO_PED, h, HashKey("WEAPON_CARBINERIFLE"), 400, false, true);
            Function.Call(PM.SET_PED_ARMOUR, h, 100);
            Function.Call(PM.SET_PED_ACCURACY, h, 55);
            Function.Call(PM.SET_PED_COMBAT_ABILITY, h, 2);          // professional
            Function.Call(PM.SET_PED_COMBAT_ATTRIBUTES, h, 46, true); // stands their ground
            Function.Call(PM.SET_PED_COMBAT_ATTRIBUTES, h, 5, true);  // fights back
            _partner = partner;
            _partnerBlip = Function.Call<int>(EN.ADD_BLIP_FOR_ENTITY, h);
            Function.Call(EN.SET_BLIP_COLOUR, _partnerBlip, 3);
            Function.Call(PM.SET_BLIP_SCALE, _partnerBlip, 0.7f);
            if (_enabled && _npcVoices) Delay(1500, () => { if (PedExists(partner)) SayLine(partner, "police_calm", 1, true); });   // "It's okay, we're here now."
        }

        private void RemovePartner()
        {
            _partnerLoading = false;
            PartnerLeavesWheel(_partner);   // driving the player's car: the wheel goes back to the player first
            _pdMode = 0;
            _pdSwappedCar = 0;
            _pdParkedAt = Vector3.Zero;
            RemoveBlip(ref _partnerBlip);
            Ped partner = _partner;
            _partner = null;
            if (partner == null || !PedExists(partner)) return;
            int h = partner.Handle;
            Function.Call(PM.REMOVE_PED_FROM_GROUP, h);
            Ped p = PlayerPed();
            bool near = PedExists(p) && partner.Position.DistanceTo(p.Position) < 40f && Function.Call<bool>(PM.IS_ENTITY_ON_SCREEN, h);
            if (!near) WithHandle(PM.DELETE_PED, h);
            else WithHandle(EN.SET_PED_AS_NO_LONGER_NEEDED, h);   // walks off as an ordinary officer
        }

        // ------------------------------------------------------------ plates

        private void CyclePlate(int dir)
        {
            int i = Array.IndexOf(PlateStyles, _policePlate);
            _policePlate = PlateStyles[((i < 0 ? 0 : i) + dir + PlateStyles.Length) % PlateStyles.Length];
            if (VehExists(_dutyCar)) ApplyPolicePlate(_dutyCar);
            Ped p = PlayerPed();
            Vehicle pv = CarOf(p.Handle, false);
            if (pv != null && Function.Call<int>(PM.GET_VEHICLE_CLASS, pv.Handle) == 18) ApplyPolicePlate(pv);
        }

        /// <summary>A Cambodian-style plate on one of the mod's police cars (8 Latin letters and digits at most: the game's
        /// plates can't show Khmer script).</summary>
        private void ApplyPolicePlate(Vehicle v)
        {
            if (!VehExists(v) || _policePlate == "game") return;
            string text;
            switch (_policePlate)
            {
                case "PP": text = "PP" + (1 + _rng.Next(3)) + " " + (1000 + _rng.Next(9000)); break;   // Phnom Penh
                case "KK": text = "KK" + (1 + _rng.Next(2)) + " " + (1000 + _rng.Next(9000)); break;   // Khemarak Phoumin, Koh Kong
                case "CAMBODIA": text = "CAMBODIA"; break;
                default: text = "KHPOLICE"; break;
            }
            Function.Call(PM.SET_VEHICLE_NUMBER_PLATE_TEXT, v.Handle, text);
            Function.Call(PM.SET_VEHICLE_NUMBER_PLATE_TEXT_INDEX, v.Handle, 0);   // dark letters on white, like Cambodian plates
        }

        // ------------------------------------------------------------ big callouts

        private void BigCalloutNow()
        {
            if (_duty != DutyState.On) { Notify("Go on duty first."); return; }
            if (_cpActive) { Notify("Pack up the checkpoint first."); return; }
            if (_tsCar != null) TsLetGo(false);
            if (_psPed != null) PsLetGo(false);
            if (_callout != CalloutKind.None) EndCallout(false, true);
            StartCallout(PlayerPed(), BigKind());
        }

        private CalloutKind BigKind()
        {
            CalloutKind[] big = { CalloutKind.Gang, CalloutKind.Crew, CalloutKind.Murder, CalloutKind.Brawl };
            return big[_rng.Next(big.Length)];
        }

        private static bool IsBig(CalloutKind k) { return k == CalloutKind.Gang || k == CalloutKind.Crew || k == CalloutKind.Murder || k == CalloutKind.Brawl; }

        private string KeyLabel(Keys k)
        {
            switch (k)
            {
                case Keys.Divide: return "Numpad /";
                case Keys.Multiply: return "Numpad *";
                case Keys.Subtract: return "Numpad -";
                case Keys.Add: return "Numpad +";
                case Keys.Decimal: return "Numpad .";
                default: return k.ToString();
            }
        }
    }
}
