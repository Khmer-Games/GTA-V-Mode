// KhmerVoice - more police duty work (menu: Police & emergency; KhmerVoice.ini [Emergency] DutyBookingBonus, DutyTowPay,
// DutyFine).
//  - Custody: a cuffed suspect waits. Walk up and press E: with a police car near, they get in the back; without one,
//    they walk with you. With a prisoner in the back, the GPS shows the nearest police station; stop in front of it
//    and press E to book them (they walk to the door and are taken inside), for a bonus. A prisoner left far behind
//    is taken by a prisoner van.
//  - Checkpoint: set one up on the road you stand on (cones on the centre line, police barriers at the road edges and
//    a police car with its lights on). Traffic stops at it; walk up to the first car and press E to check the driver.
//    Most are fine (let them go), some have no licence (fine them), some are drunk, wanted or in a stolen car (order
//    them out and arrest them; some run or drive off). Emergency vehicles are waved through.
//  - Towing: call a tow truck for the empty car next to you (it comes, hooks the car and takes it to the impound), or
//    drive a tow truck yourself: back up to a car (or press E with it behind you) to hook it, and drop it at an
//    impound lot for pay.
// Callouts from the dispatcher wait while a checkpoint is up.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using GTA;
using GTA.Math;
using GTA.Native;

namespace KhmerVoice
{
    /// <summary>Natives of the police work (every hash checked against ScriptHookVDotNet Enhanced's Hash enum).</summary>
    internal static class PW
    {
        public const Hash TASK_ENTER_VEHICLE = (Hash)0xC20E50AA46D09CA8;
        public const Hash TASK_FOLLOW_TO_OFFSET_OF_ENTITY = (Hash)0x304AE42E357B8C7E;
        public const Hash TASK_FOLLOW_NAV_MESH_TO_COORD = (Hash)0x15D3A79D4E44B913;
        public const Hash TASK_STAND_STILL = (Hash)0x919BE13EED931959;
        public const Hash TASK_VEHICLE_TEMP_ACTION = (Hash)0xC429DCEEB339E129;
        public const Hash TASK_VEHICLE_DRIVE_TO_COORD = (Hash)0xE2A2AA2F659D77A7;
        public const Hash ADD_ROAD_NODE_SPEED_ZONE = (Hash)0x2CE544C68FB812A0;
        public const Hash REMOVE_ROAD_NODE_SPEED_ZONE = (Hash)0x1033371FC8E842A7;
        public const Hash GET_CLOSEST_ROAD = (Hash)0x132F52BBA570FE92;
        public const Hash GET_NTH_CLOSEST_VEHICLE_NODE_WITH_HEADING = (Hash)0x80CA6A8B6C094CC4;
        public const Hash CREATE_OBJECT = (Hash)0x509D5878EB39E842;
        public const Hash PLACE_OBJECT_ON_GROUND_PROPERLY = (Hash)0x58A850EAEE20FAA3;
        public const Hash DELETE_OBJECT = (Hash)0x539E0AE3E6634B9F;
        public const Hash SET_VEHICLE_SIREN = (Hash)0xF4924635A19EB37D;
        public const Hash SET_VEHICLE_HAS_MUTED_SIRENS = (Hash)0xD8050E0EB60CF274;
        public const Hash ATTACH_VEHICLE_TO_TOW_TRUCK = (Hash)0x29A16F8D621C4508;
        public const Hash DETACH_VEHICLE_FROM_TOW_TRUCK = (Hash)0xC2DB6B6708350ED8;
        public const Hash GET_ENTITY_ATTACHED_TO_TOW_TRUCK = (Hash)0xEFEA18DCF10F8F75;
        public const Hash IS_VEHICLE_ATTACHED_TO_TOW_TRUCK = (Hash)0x146DF9EC4C4B9FD4;
        public const Hash SET_VEHICLE_TOW_TRUCK_ARM_POSITION = (Hash)0xFE54B92A344583CA;
        public const Hash SET_VEHICLE_AUTOMATICALLY_ATTACHES = (Hash)0x8BA6F76BC53A1493;
        public const Hash SET_VEHICLE_DISABLE_TOWING = (Hash)0x2B6747FAA9DB9D6B;
        public const Hash SET_LOCKED_UNSTREAMED_IN_DOOR_OF_TYPE = (Hash)0x9B12F9A24FABEDB0;
        public const Hash SET_ENTITY_LOAD_COLLISION_FLAG = (Hash)0x0DC7CABAB1E9B67E;
        public const Hash IS_VEHICLE_SEAT_FREE = (Hash)0x22AC59A870E6A669;
        public const Hash GET_VEHICLE_MAX_NUMBER_OF_PASSENGERS = (Hash)0xA7C4F2C6E744A550;
        public const Hash GET_PED_NEARBY_VEHICLES = (Hash)0xCFF869CBFA210D82;
        public const Hash GET_VEHICLE_INDEX_FROM_ENTITY_INDEX = (Hash)0x4B53F92932ADFAC0;
        public const Hash IS_ENTITY_A_MISSION_ENTITY = (Hash)0x0A7B270912999B3C;
        public const Hash DOES_ENTITY_BELONG_TO_THIS_SCRIPT = (Hash)0xDDE6DF5AE89981D2;
        public const Hash GET_ENTITY_MODEL = (Hash)0x9F47B058362C84B5;
        public const Hash IS_THIS_MODEL_A_CAR = (Hash)0x7F6DB52EEFC96DF8;
        public const Hash GET_VEHICLE_CLASS = (Hash)0x29439776AAA00A62;
        public const Hash GET_PED_TYPE = (Hash)0xFF059E1E4C01E63C;
        public const Hash IS_PED_IN_VEHICLE = (Hash)0xA3EE4A07279BB9DB;
        public const Hash IS_PED_SITTING_IN_VEHICLE = (Hash)0xA808AA1D79230FC2;
        public const Hash IS_PED_A_PLAYER = (Hash)0x12534C348C6CB68B;
        public const Hash GET_ENTITY_FORWARD_VECTOR = (Hash)0x0A794A5A57F8DF91;
        public const Hash GET_ENTITY_SPEED = (Hash)0xD5037BA82E12416F;
        public const Hash IS_POSITION_OCCUPIED = (Hash)0xADCDE75E1C60F32D;
        public const Hash IS_SPHERE_VISIBLE = (Hash)0xE33D59DA70B58FDF;
        public const Hash IS_VEHICLE_DRIVEABLE = (Hash)0x4C241E39B23DF959;
        public const Hash DELETE_VEHICLE = (Hash)0xEA386986E786A54F;
        public const Hash SET_VEHICLE_DOORS_LOCKED = (Hash)0xB664292EAECF7FA6;
        public const Hash IS_CONTROL_JUST_PRESSED = (Hash)0x580417101DDB492F;
        public const Hash IS_DISABLED_CONTROL_PRESSED = (Hash)0xE2587F8CBBD87B1D;
    }

    internal enum CustodyState { Waiting, Following, Entering, Seated, Leaving, Walking }

    internal sealed class Prisoner
    {
        public Ped Ped;
        public CustodyState State;
        public int Since, Until;
        public Vehicle Car;
        public int Seat;
        public Vector3 Door;
        public bool ByTeam;   // the police team is taking this one to the station
        public int NoTeamUntil;   // the team gave up on this one: not again until then
        public Vector3 NoTeamAt;  // ... and not while they're still where the team couldn't get to
    }

    internal sealed class TowJob
    {
        public Vehicle Truck, Target;
        public Ped Driver;
        public int Stage, Since, Blip, LastMove;
        public Vector3 LastPos, Impound, HookedAt;
        public bool Paid;
    }

    public partial class KhmerVoiceScript
    {
        // ---- settings ----
        private int _dutyBookingBonus = 500, _dutyTowPay = 250, _dutyFine = 200;

        // ---- custody ----
        private readonly List<Prisoner> _custody = new List<Prisoner>();
        private int _stationBlip, _stationIdx = -1;

        // ---- checkpoint ----
        private bool _cpActive, _cpBuilt;
        private Vector3 _cpPos;
        private float _cpHeading, _cpEdge = 7.5f;
        private bool _cpTwoWay = true;
        private int _cpZone = -1, _cpRing = -1, _cpReleaseUntil, _cpBlip, _cpModelsAt, _cpCarModel;
        private readonly List<int> _cpProps = new List<int>();
        private Vehicle _cpCar, _cpCheck, _cpReleasing;
        private int _cpResult;                 // 1 papers fine, 2 no licence, 3 drunk, 4 wanted, 5 stolen car
        private readonly HashSet<int> _cpDone = new HashSet<int>();
        private static readonly string[] CheckpointProps = { "prop_roadcone01a", "prop_barrier_work05" };
        private const float GateRadius = 9f;
        private int _cpNextScan;

        // ---- towing ----
        private TowJob _tow;                   // the AI tow truck on its way
        private Vehicle _myTruck, _myHooked;   // the tow truck the player drives, and the car on its hook
        private Vector3 _myHookedAt;           // where that car was hooked (no pay for a tow of a few metres)
        private bool _myTruckPending, _myHookedKept, _hornHold;
        private int _myTruckBlip, _impoundBlip, _towModel, _myTruckTries;
        private const float MinTowDistance = 150f;

        /// <summary>Police stations: where a car stops in front, and the door the prisoner walks to (the interiors are
        /// closed in story mode, so the prisoner is taken away at the door). Cross-checked against the game's own police
        /// restart points and several police mods.</summary>
        private static readonly Vector3[][] Stations =
        {
            new[] { new Vector3(408.0f, -981.0f, 29.3f), new Vector3(434.7f, -981.9f, 30.8f) },        // Mission Row
            new[] { Vector3.Zero, new Vector3(-1092.5f, -809.2f, 19.3f) },                             // Vespucci: road point found in game
            new[] { new Vector3(351.3f, -1556.7f, 29.2f), new Vector3(361.0f, -1584.7f, 29.3f) },      // Davis Sheriff
            new[] { new Vector3(815.9f, -1290.5f, 26.3f), new Vector3(827.0f, -1290.1f, 28.2f) },      // La Mesa
            new[] { new Vector3(609.9f, 30.7f, 89.7f), new Vector3(622.0f, 20.0f, 88.2f) },            // Vinewood
            new[] { new Vector3(-556.1f, -145.3f, 38.2f), new Vector3(-561.7f, -131.7f, 38.2f) },      // Rockford Hills
            new[] { new Vector3(-1625.3f, -1013.6f, 13.1f), new Vector3(-1632.2f, -1015.5f, 13.1f) },  // Del Perro
            new[] { new Vector3(1854.0f, 3675.9f, 33.5f), new Vector3(1855.4f, 3683.4f, 34.3f) },      // Sandy Shores Sheriff
            new[] { new Vector3(-436.8f, 6030.4f, 31.1f), new Vector3(-443.5f, 6016.3f, 31.7f) },      // Paleto Bay Sheriff
        };
        private static readonly string[] StationNames = { "Mission Row", "Vespucci", "Davis", "La Mesa", "Vinewood", "Rockford Hills", "Del Perro", "Sandy Shores", "Paleto Bay" };
        /// <summary>Impound lots: Davis (the game's own towing lot), Mission Row rear lot, La Mesa, Paleto Bay.</summary>
        private static readonly Vector3[] Impounds =
        {
            new Vector3(401.6f, -1632.8f, 28.3f), new Vector3(433.7f, -1012.0f, 28.3f),
            new Vector3(843.9f, -1340.5f, 26.2f), new Vector3(-455.3f, 6002.0f, 31.3f),
        };

        private void LoadPoliceWorkSettings(ScriptSettings s)
        {
            _dutyBookingBonus = Math.Max(0, s.GetValue("Emergency", "DutyBookingBonus", _dutyBookingBonus));
            _dutyTowPay = Math.Max(0, s.GetValue("Emergency", "DutyTowPay", _dutyTowPay));
            _dutyFine = Math.Max(0, s.GetValue("Emergency", "DutyFine", _dutyFine));
        }

        // ------------------------------------------------------------ every frame (from UpdateDuty)

        /// <summary>Returns true when it showed a prompt this frame. The checkpoint asks first, so a prisoner walking with
        /// the player never hides "Check the driver".</summary>
        private bool UpdatePoliceWork(Ped p, int now, bool shown)
        {
            bool prompt = shown;
            if (_hornHold) { BlockHorn(); if (!Function.Call<bool>(PW.IS_DISABLED_CONTROL_PRESSED, 0, 86)) _hornHold = false; }
            try { prompt |= UpdateCheckpoint(p, now, prompt); } catch (Exception ex) { LogError("checkpoint", ex); }
            try { prompt |= UpdateCustody(p, now, prompt); } catch (Exception ex) { LogError("custody", ex); }
            try { prompt |= UpdateTowing(p, now, prompt); } catch (Exception ex) { LogError("towing", ex); }
            return prompt;
        }

        /// <summary>Duty is over: prisoners, checkpoint and tow trucks go.</summary>
        private void EndPoliceWork()
        {
            try { ClearCustody(); } catch { }
            try { RemoveCheckpoint(); } catch { }
            try { EndTowJob(false); } catch { }
            try { ReleaseMyTruck(); } catch { }
            if (_myTruckPending && _towModel != 0) Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _towModel);
            _myTruckPending = false;
        }

        private void Delay(int ms, Action a) { _delayed.Add(new KeyValuePair<int, Action>(Game.GameTime + ms, a)); }

        private bool PressedE() { return Function.Call<bool>(PW.IS_CONTROL_JUST_PRESSED, 0, ControlContext); }
        /// <summary>E pressed in a vehicle: the horn (a police car's siren) stays blocked until the key is let go.</summary>
        private bool PressedEInVehicle() { bool e = PressedE(); if (e) _hornHold = true; return e; }
        /// <summary>G for the mod's prompt: blocked for the game on this frame, so it doesn't also set off a sticky bomb or throw a grenade.</summary>
        private bool PressedG()
        {
            Function.Call(CM.DISABLE_CONTROL_ACTION, 0, 47, true);   // INPUT_DETONATE (G)
            Function.Call(CM.DISABLE_CONTROL_ACTION, 0, 58, true);   // INPUT_THROW_GRENADE (G)
            return Function.Call<bool>(TC.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 47);
        }
        /// <summary>In a vehicle E is also the horn (and a police car's siren): keep it for the prompt.</summary>
        private static void BlockHorn() { Function.Call(CM.DISABLE_CONTROL_ACTION, 0, 86, true); }

        private static Vector3 Forward(Entity e) { return Function.Call<Vector3>(PW.GET_ENTITY_FORWARD_VECTOR, e.Handle); }

        private static void KeepEntity(Entity e) { Function.Call(PD.SET_ENTITY_AS_MISSION_ENTITY, e.Handle, true, true); }

        /// <summary>Nothing (car or person) within the radius at that spot.</summary>
        private static bool SpotClear(Vector3 at, float radius, Entity ignore)
        {
            return !Function.Call<bool>(PW.IS_POSITION_OCCUPIED, at.X, at.Y, at.Z, radius, false, true, true, false, false, ignore == null ? 0 : ignore.Handle, false);
        }

        // ------------------------------------------------------------ custody

        /// <summary>A suspect was just cuffed: they stand and wait for the officer.</summary>
        private void TakeIntoCustody(Ped ped)
        {
            if (!PedExists(ped)) return;
            int h = ped.Handle;
            KeepEntity(ped);   // ambient drivers too: only a mission entity can be deleted at the station
            Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, h, true);
            Function.Call(PD.SET_PED_COMBAT_ATTRIBUTES, h, 3, false);   // BF_CanLeaveVehicle: stays in the back seat
            Function.Call(PW.TASK_STAND_STILL, h, -1);                  // the cuffed pose is an upper-body layer on top
            _custody.Add(new Prisoner { Ped = ped, State = CustodyState.Waiting, Since = Game.GameTime });
            if (TeamTakesPrisoners()) Notify("~b~Suspect in custody.~s~ Your ~b~police team~s~ is coming to take them to the station.");
            else if (_custody.Count == 1) Notify("~b~Suspect in custody.~s~ Walk up and press ~y~E~s~ to put them in your police car, then drive to a ~b~police station~s~ to book them.");
        }

        private bool UpdateCustody(Ped p, int now, bool shown)
        {
            if (_custody.Count == 0) { RemoveBlip(ref _stationBlip); _stationIdx = -1; return false; }
            Vehicle mine = Function.Call<bool>(SB.IS_PED_IN_ANY_VEHICLE, p.Handle, false) ? CarOf(p.Handle, false) : null;
            int seatedInMine = 0;

            for (int i = _custody.Count - 1; i >= 0; i--)
            {
                Prisoner q = _custody[i];
                if (!PedExists(q.Ped) || Function.Call<bool>(PD.IS_PED_DEAD_OR_DYING, q.Ped.Handle, true))
                {
                    if (PedExists(q.Ped)) WithHandle(EN.SET_PED_AS_NO_LONGER_NEEDED, q.Ped.Handle);
                    _custody.RemoveAt(i);
                    continue;
                }
                int h = q.Ped.Handle;
                bool onScreen = Function.Call<bool>(PD.IS_ENTITY_ON_SCREEN, h);
                float dist = q.Ped.Position.DistanceTo(p.Position);
                switch (q.State)
                {
                    case CustodyState.Waiting:
                    case CustodyState.Following:
                        if (dist > 150f && !onScreen && !q.ByTeam) { PrisonerVan(i); continue; }
                        break;
                    case CustodyState.Entering:
                        if (!VehExists(q.Car)) { SetWaiting(q); break; }
                        if (Function.Call<bool>(PW.IS_PED_SITTING_IN_VEHICLE, h, q.Car.Handle)) { q.State = CustodyState.Seated; break; }
                        if (now > q.Until)
                        {
                            // too slow to get in: seat them directly if nobody sits there
                            if (Function.Call<int>(PD.GET_PED_IN_VEHICLE_SEAT, q.Car.Handle, q.Seat, 0) == 0 && q.Car.Position.DistanceTo(q.Ped.Position) < 25f)
                            { Function.Call(CM.SET_PED_INTO_VEHICLE, h, q.Car.Handle, q.Seat); q.State = CustodyState.Seated; }
                            else SetWaiting(q);
                        }
                        break;
                    case CustodyState.Seated:
                        if (!VehExists(q.Car) || !Function.Call<bool>(PW.IS_PED_IN_VEHICLE, h, q.Car.Handle, false)) { SetWaiting(q); break; }
                        if (mine != null && q.Car.Handle == mine.Handle) { seatedInMine++; break; }
                        if (TeamCar(q.Car) && TeamCarUsable(q.Car)) break;   // the police team drives them to the station
                        // a car left behind (or wrecked) with a prisoner in it: the prisoner van comes for them
                        if ((dist > 150f && !onScreen) || (!Function.Call<bool>(PW.IS_VEHICLE_DRIVEABLE, q.Car.Handle, false) && !onScreen))
                        { PrisonerVan(i); continue; }
                        break;
                    case CustodyState.Leaving:
                        if (VehExists(q.Car) && Function.Call<bool>(PW.IS_PED_IN_VEHICLE, h, q.Car.Handle, false))
                        {
                            if (now - q.Since > 6000) { Function.Call(EN.TASK_LEAVE_VEHICLE, h, q.Car.Handle, 16); q.Since = now; }   // warp out
                            break;
                        }
                        q.State = CustodyState.Walking;
                        q.Since = now;
                        q.Until = now + 5000 + (int)(1200f * q.Ped.Position.DistanceTo(q.Door));
                        Function.Call(PW.TASK_FOLLOW_NAV_MESH_TO_COORD, h, q.Door.X, q.Door.Y, q.Door.Z, 1.0f, -1, 0.5f, 0, 40000f);
                        Function.Call(EN.SET_PED_KEEP_TASK, h, true);
                        break;
                    case CustodyState.Walking:
                        // at the door (or out of sight once the time is up): taken inside
                        bool atDoor = q.Ped.Position.DistanceTo(q.Door) < 1.8f;
                        if (atDoor || (now > q.Until && !onScreen) || now - q.Since > 90000)
                        {
                            WithHandle(PD.DELETE_PED, h);
                            _custody.RemoveAt(i);
                            continue;
                        }
                        break;
                }
            }

            UpdateStationRoute(p, seatedInMine);
            if (shown) return false;

            // in the car, stopped in front of a station: book everyone in the back
            if (mine != null)
            {
                if (seatedInMine == 0) return false;
                int st = NearStation(mine.Position, 40f);
                if (st < 0 || StationStop(st).DistanceTo(mine.Position) > 28f || Function.Call<float>(PW.GET_ENTITY_SPEED, mine.Handle) > 2f) return false;
                BlockHorn();
                HelpText("~INPUT_CONTEXT~ Book the suspect" + (seatedInMine > 1 ? "s" : "") + " at " + StationNames[st] + " station");
                if (PressedEInVehicle()) BookPrisoners(mine, st);
                return true;
            }

            // on foot next to a prisoner: into the car, or walk with me / wait here
            Prisoner near = null;
            float best = 2.6f;
            foreach (Prisoner q in _custody)
            {
                if (q.State != CustodyState.Waiting && q.State != CustodyState.Following) continue;
                float d = q.Ped.Position.DistanceTo(p.Position);
                if (d < best) { best = d; near = q; }
            }
            if (near == null) return false;
            int seat;
            Vehicle car = PrisonerCar(p, out seat);
            if (car != null)
            {
                HelpText("~INPUT_CONTEXT~ Put the suspect in the police car");
                if (PressedE()) PutInCar(near, car, seat);
            }
            else if (near.State == CustodyState.Waiting)
            {
                HelpText("~INPUT_CONTEXT~ Take the suspect with you");
                if (PressedE())
                {
                    near.State = CustodyState.Following;
                    Function.Call(PW.TASK_FOLLOW_TO_OFFSET_OF_ENTITY, near.Ped.Handle, p.Handle, 0.7f, -0.9f, 0f, 1.0f, -1, 1.2f, true);
                    Function.Call(EN.SET_PED_KEEP_TASK, near.Ped.Handle, true);
                }
            }
            else
            {
                HelpText("~INPUT_CONTEXT~ Tell the suspect to wait here");
                if (PressedE()) SetWaiting(near);
            }
            return true;
        }

        private void PrisonerVan(int index)
        {
            Prisoner q = _custody[index];
            if (PedExists(q.Ped)) WithHandle(PD.DELETE_PED, q.Ped.Handle);
            _custody.RemoveAt(index);
            Notify("~c~A prisoner van picked up the suspect you left behind.");
        }

        private void SetWaiting(Prisoner q)
        {
            q.State = CustodyState.Waiting;
            q.Car = null;
            if (!PedExists(q.Ped)) return;
            int h = q.Ped.Handle;
            Function.Call(EN.CLEAR_PED_TASKS, h);
            Function.Call(PW.TASK_STAND_STILL, h, -1);
            if (DictReady("mp_arresting"))
                Function.Call(PD.TASK_PLAY_ANIM, h, "mp_arresting", "idle", 8f, -8f, -1, 49, 0f, false, false, false);
            Function.Call(EN.SET_PED_KEEP_TASK, h, true);
        }

        /// <summary>The police car within 20 m (the duty car first) with a free back seat.</summary>
        private Vehicle PrisonerCar(Ped p, out int seat)
        {
            seat = -1;
            var cars = new List<Vehicle>();
            if (VehExists(_dutyCar)) cars.Add(_dutyCar);
            Vehicle last = CarOf(p.Handle, true);
            if (VehExists(last)) cars.Add(last);
            foreach (Vehicle v in cars)
            {
                if (v.Position.DistanceTo(p.Position) > 20f || !Function.Call<bool>(PW.IS_VEHICLE_DRIVEABLE, v.Handle, false)) continue;
                bool duty = VehExists(_dutyCar) && v.Handle == _dutyCar.Handle;
                if (!duty && Function.Call<int>(PW.GET_VEHICLE_CLASS, v.Handle) != 18) continue;   // 18 = emergency
                int max = Function.Call<int>(PW.GET_VEHICLE_MAX_NUMBER_OF_PASSENGERS, v.Handle);
                for (int s = 1; s <= Math.Min(2, max - 1); s++)
                    if (Function.Call<bool>(PW.IS_VEHICLE_SEAT_FREE, v.Handle, s, true) && !SeatTaken(v, s)) { seat = s; return v; }
            }
            return null;
        }

        private bool SeatTaken(Vehicle v, int seat)
        {
            foreach (Prisoner q in _custody)
                if ((q.State == CustodyState.Entering || q.State == CustodyState.Seated) && q.Car != null && q.Car.Handle == v.Handle && q.Seat == seat) return true;
            return false;
        }

        private void PutInCar(Prisoner q, Vehicle car, int seat)
        {
            int h = q.Ped.Handle;
            q.State = CustodyState.Entering;
            q.Car = car;
            q.Seat = seat;
            q.Since = Game.GameTime;
            q.Until = q.Since + 4000 + (int)(900f * q.Ped.Position.DistanceTo(car.Position));   // time to walk there
            Function.Call(EN.CLEAR_PED_TASKS, h);
            Function.Call(PW.SET_VEHICLE_DOORS_LOCKED, car.Handle, 1);   // a locked car stops the prisoner getting in
            Function.Call(PW.TASK_ENTER_VEHICLE, h, car.Handle, 20000, seat, 1.0f, 1, 0);
            Function.Call(EN.SET_PED_KEEP_TASK, h, true);
            PlayerLine("police_shout", 7);   // "Get in the car!"
        }

        /// <summary>GPS to the nearest station while a prisoner sits in the player's car.</summary>
        private void UpdateStationRoute(Ped p, int seatedInMine)
        {
            if (seatedInMine == 0) { RemoveBlip(ref _stationBlip); _stationIdx = -1; return; }
            int st = NearStation(p.Position, float.MaxValue);
            if (st == _stationIdx && _stationBlip != 0) return;
            bool first = _stationIdx == -1;
            RemoveBlip(ref _stationBlip);
            _stationIdx = st;
            Vector3 at = StationStop(st);
            _stationBlip = Function.Call<int>(PD.ADD_BLIP_FOR_COORD, at.X, at.Y, at.Z);
            Function.Call(PD.SET_BLIP_SPRITE, _stationBlip, 60);   // police station
            Function.Call(EN.SET_BLIP_COLOUR, _stationBlip, 3);
            Function.Call(PD.SET_BLIP_ROUTE, _stationBlip, true);
            if (first) Radio(8, "Take the suspect to the nearest police station.");
        }

        /// <summary>Where a car stops at station i: the known point, or the main road next to the door.</summary>
        private static Vector3 StationStop(int i)
        {
            if (Stations[i][0] != Vector3.Zero) return Stations[i][0];
            Vector3 door = Stations[i][1];
            var pos = new OutputArgument();
            var head = new OutputArgument();
            if (Function.Call<bool>(EN.GET_CLOSEST_VEHICLE_NODE_WITH_HEADING, door.X, door.Y, door.Z, pos, head, 0, 3f, 0))
            {
                Vector3 node = pos.GetResult<Vector3>();
                if (node.DistanceTo(door) < 60f) { Stations[i][0] = node; return node; }
            }
            return door;
        }

        private static int NearStation(Vector3 from, float within)
        {
            int best = -1;
            float bd = within;
            for (int i = 0; i < Stations.Length; i++)
            {
                float d = (Stations[i][0] != Vector3.Zero ? Stations[i][0] : Stations[i][1]).DistanceTo(from);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        private void BookPrisoners(Vehicle car, int st)
        {
            int n = 0;
            foreach (Prisoner q in _custody)
            {
                if (q.State != CustodyState.Seated || !VehExists(q.Car) || q.Car.Handle != car.Handle) continue;
                q.State = CustodyState.Leaving;
                q.Since = Game.GameTime;
                q.Door = Stations[st][1];
                Function.Call(EN.TASK_LEAVE_VEHICLE, q.Ped.Handle, car.Handle, 0);
                n++;
            }
            if (n == 0) return;
            Radio(9, "The suspect is booked. Good work!");
            PayDuty(_dutyBookingBonus * n, n > 1 ? n + " suspects booked." : "Suspect booked.");
        }

        private void ClearCustody()
        {
            RemoveBlip(ref _teamStationBlip);
            foreach (Prisoner q in _custody) if (PedExists(q.Ped)) WithHandle(PD.DELETE_PED, q.Ped.Handle);
            _custody.Clear();
            RemoveBlip(ref _stationBlip);
            _stationIdx = -1;
        }

        // ------------------------------------------------------------ checkpoint

        private string CheckpointText() { return _cpActive ? "~g~set up" : "~c~none"; }

        private void ToggleCheckpoint()
        {
            if (_cpActive) { RemoveCheckpoint(); Notify("Checkpoint packed up."); return; }
            if (_duty != DutyState.On) { Notify("Go on duty first."); return; }
            Ped p = PlayerPed();
            var pos = new OutputArgument();
            var head = new OutputArgument();
            if (!Function.Call<bool>(EN.GET_CLOSEST_VEHICLE_NODE_WITH_HEADING, p.Position.X, p.Position.Y, p.Position.Z, pos, head, 0, 3f, 0))
            { Notify("Stand on or next to a road."); return; }
            Vector3 node = pos.GetResult<Vector3>();
            if (node.DistanceTo(p.Position) > 20f) { Notify("Stand on or next to a road."); return; }
            if (_callout != CalloutKind.None) EndCallout(false, true);   // the player chose the checkpoint; prisoners stay in custody

            _cpPos = node;
            _cpHeading = head.GetResult<float>();
            ReadRoadWidth(node);
            foreach (string m in CheckpointProps) Function.Call(EN.REQUEST_MODEL, HashKey(m));
            _cpCarModel = PickPoliceCar();
            Function.Call(EN.REQUEST_MODEL, _cpCarModel);
            _cpCar = null;
            _cpModelsAt = Game.GameTime;
            _cpActive = true;
            _cpBuilt = false;
            _cpDone.Clear();
            _cpCheck = null;
            _cpReleasing = null;
        }

        /// <summary>How wide the road is: lanes each way and the median, so nothing is put inside a lane.</summary>
        private void ReadRoadWidth(Vector3 at)
        {
            _cpEdge = 7.5f;
            _cpTwoWay = true;
            var src = new OutputArgument();
            var dst = new OutputArgument();
            var fwd = new OutputArgument();
            var back = new OutputArgument();
            var median = new OutputArgument();
            if (!Function.Call<bool>(PW.GET_CLOSEST_ROAD, at.X, at.Y, at.Z, 1f, 1, src, dst, fwd, back, median, false)) return;
            int lf = fwd.GetResult<int>(), lb = back.GetResult<int>();
            float gap = Math.Max(0f, Math.Min(20f, median.GetResult<float>()));
            _cpTwoWay = lf > 0 && lb > 0;
            int lanes = _cpTwoWay ? Math.Max(lf, lb) : (lf + lb + 1) / 2;   // a one-way road is centred on its node
            _cpEdge = Math.Max(4f, Math.Min(25f, lanes * 5.5f + gap / 2f + 1.5f));
        }

        private void BuildCheckpoint()
        {
            bool ready = Function.Call<bool>(EN.HAS_MODEL_LOADED, _cpCarModel);
            foreach (string m in CheckpointProps) ready &= Function.Call<bool>(EN.HAS_MODEL_LOADED, HashKey(m));
            if (!ready && Game.GameTime - _cpModelsAt < 8000) return;
            _cpBuilt = true;

            double a = _cpHeading * Math.PI / 180.0;
            var fwd = new Vector3((float)-Math.Sin(a), (float)Math.Cos(a), 0f);   // road direction
            var side = new Vector3(fwd.Y, -fwd.X, 0f);                           // across the road
            int cone = HashKey(CheckpointProps[0]), barrier = HashKey(CheckpointProps[1]);
            // cones on the centre line of a two-way road (on a one-way road they would sit in a lane); never frozen, so a
            // car that touches one just pushes it
            if (_cpTwoWay) for (int i = -2; i <= 2; i++) PlaceProp(cone, _cpPos + fwd * (i * 3f), _cpHeading, false);
            PlaceProp(barrier, _cpPos + side * _cpEdge, _cpHeading + 90f, true);
            PlaceProp(barrier, _cpPos - side * _cpEdge, _cpHeading + 90f, true);
            foreach (string m in CheckpointProps) Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, HashKey(m));

            if (Function.Call<bool>(EN.HAS_MODEL_LOADED, _cpCarModel))
            {
                Vector3 at = _cpPos + side * (_cpEdge + 3f) + fwd * 8f;   // parked off the road, lights on
                if (SpotClear(at, 3f, null))
                {
                    _cpCar = Function.Call<Vehicle>(EN.CREATE_VEHICLE, _cpCarModel, at.X, at.Y, at.Z, _cpHeading + 35f, false, false, false);
                    ApplyPolicePlate(_cpCar);
                    if (VehExists(_cpCar))
                    {
                        Function.Call(EN.SET_VEHICLE_ON_GROUND_PROPERLY, _cpCar.Handle, 5f);
                        Function.Call(PW.SET_VEHICLE_SIREN, _cpCar.Handle, true);
                        Function.Call(PW.SET_VEHICLE_HAS_MUTED_SIRENS, _cpCar.Handle, true);
                        Function.Call(PW.SET_VEHICLE_DISABLE_TOWING, _cpCar.Handle, true);
                    }
                }
            }
            Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _cpCarModel);

            OpenRing(false);
            OpenGate(false);
            _cpBlip = Function.Call<int>(PD.ADD_BLIP_FOR_COORD, _cpPos.X, _cpPos.Y, _cpPos.Z);
            Function.Call(PD.SET_BLIP_SPRITE, _cpBlip, 60);
            Function.Call(EN.SET_BLIP_COLOUR, _cpBlip, 3);
            Radio(12, "The checkpoint is ready. Check each driver.");
            Notify("~b~Checkpoint set up.~s~ Traffic stops here. Walk up to the first car and press ~y~E~s~ to check the driver.");
        }

        private void PlaceProp(int model, Vector3 at, float heading, bool freeze)
        {
            if (!Function.Call<bool>(EN.HAS_MODEL_LOADED, model)) return;
            int obj = Function.Call<int>(PW.CREATE_OBJECT, model, at.X, at.Y, at.Z, false, false, false);
            if (obj == 0) return;
            Function.Call(PD.SET_ENTITY_HEADING, obj, heading);
            Function.Call(PW.PLACE_OBJECT_ON_GROUND_PROPERLY, obj);
            if (freeze) Function.Call(PD.FREEZE_ENTITY_POSITION, obj, true);
            _cpProps.Add(obj);
        }

        /// <summary>The 0 km/h zone that holds traffic at the checkpoint: open lets cars through, closed stops them.</summary>
        private void OpenGate(bool open)
        {
            if (open) { if (_cpZone != -1) { Function.Call(PW.REMOVE_ROAD_NODE_SPEED_ZONE, _cpZone); _cpZone = -1; } }
            else if (_cpZone == -1) _cpZone = Function.Call<int>(PW.ADD_ROAD_NODE_SPEED_ZONE, _cpPos.X, _cpPos.Y, _cpPos.Z, GateRadius, 0f, false);
        }

        /// <summary>The slow-down ring before the gate (3 m/s); lifted while a car is let through.</summary>
        private void OpenRing(bool open)
        {
            if (open) { if (_cpRing != -1) { Function.Call(PW.REMOVE_ROAD_NODE_SPEED_ZONE, _cpRing); _cpRing = -1; } }
            else if (_cpRing == -1) _cpRing = Function.Call<int>(PW.ADD_ROAD_NODE_SPEED_ZONE, _cpPos.X, _cpPos.Y, _cpPos.Z, 35f, 3f, false);
        }

        /// <summary>Lets one car through: gate and ring open until it is past (or 20 s), then traffic stops again.</summary>
        private void LetThrough(Vehicle v, int ms)
        {
            OpenGate(true);
            OpenRing(true);
            _cpReleasing = v;
            _cpReleaseUntil = Game.GameTime + ms;
        }

        private void RemoveCheckpoint()
        {
            if (!_cpActive) return;
            _cpActive = false;
            if (!_cpBuilt)
            {
                foreach (string m in CheckpointProps) Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, HashKey(m));
                if (_cpCarModel != 0) Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _cpCarModel);
            }
            _cpBuilt = false;
            OpenGate(true);
            OpenRing(true);
            foreach (int obj in _cpProps) if (Function.Call<bool>(N.DOES_ENTITY_EXIST, obj)) WithHandle(PW.DELETE_OBJECT, obj);
            _cpProps.Clear();
            if (VehExists(_cpCar))
            {
                Function.Call(PW.SET_VEHICLE_SIREN, _cpCar.Handle, false);
                WithHandle(EN.SET_VEHICLE_AS_NO_LONGER_NEEDED, _cpCar.Handle);
            }
            _cpCar = null;
            RemoveBlip(ref _cpBlip);
            if (VehExists(_cpCheck)) ReleaseCheckedCar(_cpCheck, true);
            _cpCheck = null;
            _cpReleasing = null;
            _cpDone.Clear();
        }

        private bool UpdateCheckpoint(Ped p, int now, bool shown)
        {
            if (!_cpActive) return false;
            if (!_cpBuilt) { BuildCheckpoint(); return false; }
            if (p.Position.DistanceTo(_cpPos) > 250f) { RemoveCheckpoint(); Notify("~c~You left the checkpoint, so it was packed up."); return false; }

            // a car being let through: traffic stops again once it is past the gate
            if (_cpReleasing != null)
            {
                bool past = !VehExists(_cpReleasing)
                    || Vector3.Dot(_cpReleasing.Position - _cpPos, Forward(_cpReleasing)) > GateRadius + 4f
                    || _cpReleasing.Position.DistanceTo(_cpPos) > 40f;
                if (past || now > _cpReleaseUntil) { _cpReleasing = null; OpenGate(false); OpenRing(false); }
            }
            else if (now >= _cpNextScan) { _cpNextScan = now + 500; WaveThroughEmergency(p); }

            if (shown || Function.Call<bool>(SB.IS_PED_IN_ANY_VEHICLE, p.Handle, false) || _callout != CalloutKind.None) return false;

            // the driver being checked: show the choices (the check waits while the player is away)
            if (_cpCheck != null)
            {
                Ped driver = VehExists(_cpCheck) ? Function.Call<Ped>(PD.GET_PED_IN_VEHICLE_SEAT, _cpCheck.Handle, -1, 0) : null;
                if (!PedExists(driver) || driver.IsDead) { if (VehExists(_cpCheck)) ReleaseCheckedCar(_cpCheck, false); _cpCheck = null; return false; }
                if (_cpCheck.Position.DistanceTo(p.Position) > 8f) return false;
                switch (_cpResult)
                {
                    case 1:
                        HelpText("~g~Papers OK.~s~ ~INPUT_CONTEXT~ Let them go");
                        if (PressedE()) { PlayerLine("police_shout", 9); ReleaseCheckedCar(_cpCheck, true); _cpCheck = null; }
                        break;
                    case 2:
                        HelpText("~y~No driving licence.~s~ ~INPUT_CONTEXT~ Fine $" + _dutyFine + " and let them go  ~INPUT_DETONATE~ Arrest");
                        if (PressedE()) { PlayerLine("police_shout", 10); PayDuty(_dutyFine, "Fine collected."); ReleaseCheckedCar(_cpCheck, true); _cpCheck = null; }
                        else if (PressedG()) { Vehicle v0 = _cpCheck; _cpCheck = null; ArrestDriver(v0, driver, false); }
                        break;
                    default:
                        HelpText("~r~" + (_cpResult == 3 ? "The driver is drunk." : _cpResult == 4 ? "The driver is wanted." : "This car is stolen.")
                            + "~s~ ~INPUT_CONTEXT~ Order them out (arrest)  ~INPUT_DETONATE~ Let them go");
                        if (PressedE()) { Vehicle v0 = _cpCheck; _cpCheck = null; ArrestDriver(v0, driver, _cpResult >= 4); }
                        else if (PressedG()) { ReleaseCheckedCar(_cpCheck, true); _cpCheck = null; }
                        break;
                }
                return true;
            }

            // the first car in the queue, next to the player: check the driver
            Vehicle v = StoppedCarNear(p, 4.5f);
            if (v == null) return false;
            HelpText("~INPUT_CONTEXT~ Check the driver");
            if (!PressedE()) return true;
            Ped d = Function.Call<Ped>(PD.GET_PED_IN_VEHICLE_SEAT, v.Handle, -1, 0);
            _cpCheck = v;
            int roll = _rng.Next(100);
            _cpResult = roll < 66 ? 1 : roll < 80 ? 2 : roll < 89 ? 3 : roll < 95 ? 4 : 5;
            Function.Call(PW.SET_VEHICLE_DOORS_LOCKED, v.Handle, 1);
            Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, d.Handle, true);
            Function.Call(PW.TASK_VEHICLE_TEMP_ACTION, d.Handle, v.Handle, 1, 1000000);   // wait here, whatever the gate does
            PlayerLine("police_shout", 8);   // "Licence and papers, please."
            if (_enabled && _npcVoices) Delay(1800, () => { if (PedExists(d)) Say(d, "driver", null, true); });
            _cpDone.Add(v.Handle);
            return true;
        }

        private static bool IsEmergencyDriver(Ped d)
        {
            int t = Function.Call<int>(PW.GET_PED_TYPE, d.Handle);
            return t == 6 || t == 27 || t == 20 || t == 21 || t == 29;   // cop, SWAT, medic, fireman, army
        }

        /// <summary>A police car, ambulance or fire truck waiting at the gate is let straight through.</summary>
        private void WaveThroughEmergency(Ped p)
        {
            foreach (Vehicle v in NearbyVehicles(p))
            {
                if (_cpDone.Contains(v.Handle) || Function.Call<float>(PW.GET_ENTITY_SPEED, v.Handle) > 1.5f) continue;
                if ((VehExists(_cpCar) && v.Handle == _cpCar.Handle) || (VehExists(_dutyCar) && v.Handle == _dutyCar.Handle)) continue;
                float ahead = Vector3.Dot(v.Position - _cpPos, Forward(v));   // the gate must still be in front of it
                if (ahead < -(GateRadius + 7f) || ahead > 0f) continue;
                Ped d = Function.Call<Ped>(PD.GET_PED_IN_VEHICLE_SEAT, v.Handle, -1, 0);
                if (!PedExists(d) || d.IsDead || Function.Call<bool>(PW.IS_PED_A_PLAYER, d.Handle)) continue;
                if (Function.Call<int>(PW.GET_VEHICLE_CLASS, v.Handle) != 18 && !IsEmergencyDriver(d)) continue;
                _cpDone.Add(v.Handle);
                LetThrough(v, 20000);
                return;
            }
        }

        /// <summary>The first car of the queue (just before the gate, stopped), with an ordinary driver, not yet checked.</summary>
        private Vehicle StoppedCarNear(Ped p, float reach)
        {
            foreach (Vehicle v in NearbyVehicles(p))
            {
                if (_cpDone.Contains(v.Handle) || (VehExists(_cpCar) && v.Handle == _cpCar.Handle) || (VehExists(_dutyCar) && v.Handle == _dutyCar.Handle)) continue;
                if (v.Position.DistanceTo(p.Position) > reach) continue;
                float ahead = Vector3.Dot(v.Position - _cpPos, Forward(v));   // negative: the gate is still in front of the car
                if (ahead < -(GateRadius + 7f) || ahead > 2f) continue;
                if (Function.Call<float>(PW.GET_ENTITY_SPEED, v.Handle) > 1.5f) continue;
                if (!Function.Call<bool>(PW.IS_THIS_MODEL_A_CAR, Function.Call<int>(PW.GET_ENTITY_MODEL, v.Handle))) continue;
                if (Function.Call<int>(PW.GET_VEHICLE_CLASS, v.Handle) == 18) continue;
                Ped d = Function.Call<Ped>(PD.GET_PED_IN_VEHICLE_SEAT, v.Handle, -1, 0);
                if (!PedExists(d) || d.IsDead || Function.Call<bool>(PW.IS_PED_A_PLAYER, d.Handle) || IsEmergencyDriver(d)) continue;
                if (Function.Call<bool>(PW.IS_ENTITY_A_MISSION_ENTITY, v.Handle)) continue;   // story or other mods' cars
                return v;
            }
            return null;
        }

        /// <summary>The checked car drives on (or, when the driver is gone, is just let go); the gate opens until it is past.</summary>
        private void ReleaseCheckedCar(Vehicle v, bool driveOn)
        {
            if (!VehExists(v)) return;
            Function.Call(PW.SET_VEHICLE_DOORS_LOCKED, v.Handle, 1);
            Ped d = Function.Call<Ped>(PD.GET_PED_IN_VEHICLE_SEAT, v.Handle, -1, 0);
            if (PedExists(d) && !d.IsDead)
            {
                Function.Call(EN.CLEAR_PED_TASKS, d.Handle);
                Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, d.Handle, false);
                Function.Call(EN.TASK_VEHICLE_DRIVE_WANDER, d.Handle, v.Handle, 14f, DriveStyleNormal);
                Function.Call(EN.SET_PED_KEEP_TASK, d.Handle, true);
            }
            if (driveOn) LetThrough(v, 20000);
        }

        /// <summary>"Get out of the car!": the driver comes out and gives up, runs, or (wanted / stolen car) floors it.</summary>
        private void ArrestDriver(Vehicle v, Ped d, bool risky)
        {
            PlayerLine("police_shout", 5);   // "Get out of the car!"
            if (_callout != CalloutKind.None) EndCallout(false, true);
            KeepEntity(d);   // ambient driver and car: kept until the arrest is over (EndCallout hands them back)
            KeepEntity(v);
            var s = new Suspect { Ped = d };
            _suspects.Clear();
            _suspects.Add(s);
            _callCar = v;
            _callPos = v.Position;
            _callLoading = false;
            _callArrived = true;
            _callSince = Game.GameTime;
            Function.Call(EN.SET_PED_KEEP_TASK, d.Handle, true);
            Function.Call(PD.SET_PED_FLEE_ATTRIBUTES, d.Handle, 0, false);
            if (risky && _rng.Next(100) < 30)
            {
                // drives off: a pursuit
                _callout = CalloutKind.Pursuit;
                Function.Call(EN.CLEAR_PED_TASKS, d.Handle);
                Function.Call(PD.TASK_VEHICLE_MISSION_PED_TARGET, d.Handle, v.Handle, PlayerPed().Handle, 8, 45f, DriveStyleEmergency, 400f, 0f, true);
                s.Fleeing = true;
                _callBlip = Function.Call<int>(EN.ADD_BLIP_FOR_ENTITY, v.Handle);
                Function.Call(EN.SET_BLIP_COLOUR, _callBlip, 1);
                LetThrough(v, 20000);
                Notify("~r~The driver is getting away!~s~ Chase the car.");
                return;
            }
            _callout = CalloutKind.Stop;
            Function.Call(EN.TASK_LEAVE_VEHICLE, d.Handle, v.Handle, 256);
            s.ExitOrderedAt = Game.GameTime;
            AddSuspectBlip(s);
        }

        // ------------------------------------------------------------ towing

        private string TowText()
        {
            if (_tow != null) return _tow.Stage < 2 ? "~y~on the way" : "~g~towing";
            if (_myTruckPending) return "~y~coming";
            return VehExists(_myTruck) ? "~g~your truck" : "";
        }

        /// <summary>A car that may be towed: an ordinary empty car, not the player's, the story's or the mod's own.</summary>
        private bool IsTowable(Vehicle v, Vehicle exclude)
        {
            if (!VehExists(v)) return false;
            if (exclude != null && v.Handle == exclude.Handle) return false;
            if ((VehExists(_dutyCar) && v.Handle == _dutyCar.Handle) || (VehExists(_cpCar) && v.Handle == _cpCar.Handle)) return false;
            if (VehExists(_myTruck) && v.Handle == _myTruck.Handle) return false;
            if (!Function.Call<bool>(PW.IS_THIS_MODEL_A_CAR, Function.Call<int>(PW.GET_ENTITY_MODEL, v.Handle))) return false;
            int cls = Function.Call<int>(PW.GET_VEHICLE_CLASS, v.Handle);
            if (cls == 10 || cls == 11 || cls == 17 || cls == 18 || cls == 19 || cls == 20) return false;   // trucks, emergency, military, commercial
            Ped d = Function.Call<Ped>(PD.GET_PED_IN_VEHICLE_SEAT, v.Handle, -1, 0);
            if (PedExists(d) && !d.IsDead) return false;
            if (Function.Call<bool>(PW.IS_PED_IN_VEHICLE, PlayerPed().Handle, v.Handle, true)) return false;
            if (Function.Call<bool>(PW.IS_ENTITY_A_MISSION_ENTITY, v.Handle) && !Function.Call<bool>(PW.DOES_ENTITY_BELONG_TO_THIS_SCRIPT, v.Handle, false)) return false;
            if (IsUnitVehicle(v)) return false;
            return true;
        }

        /// <summary>A car of the mod's own emergency units or police patrols.</summary>
        private bool IsUnitVehicle(Vehicle v)
        {
            foreach (Unit u in _units) if (u.Car != null && u.Car.Handle == v.Handle) return true;
            foreach (Patrol pt in _patrols) if (pt.Car != null && pt.Car.Handle == v.Handle) return true;
            return false;
        }

        /// <summary>The towable car nearest to a point (cars near the ped).</summary>
        private Vehicle TowableCarNear(Ped p, Vector3 center, float reach, Vehicle exclude)
        {
            Vehicle best = null;
            float bd = reach;
            foreach (Vehicle v in NearbyVehicles(p))
            {
                float dd = v.Position.DistanceTo(center);
                if (dd >= bd || !IsTowable(v, exclude)) continue;
                bd = dd;
                best = v;
            }
            return best;
        }

        private void CallTowTruck()
        {
            if (_duty != DutyState.On) { Notify("Go on duty first."); return; }
            if (_tow != null) { Notify("A tow truck is already on its way."); return; }
            Ped p = PlayerPed();
            Vehicle target = TowableCarNear(p, p.Position, 12f, null);
            if (target == null) { Notify("Stand next to the car you want towed (nobody inside, not a truck)."); return; }
            if (_towModel == 0) _towModel = HashKey("towtruck");
            Function.Call(EN.REQUEST_MODEL, _towModel);
            Function.Call(EN.REQUEST_MODEL, HashKey("s_m_m_trucker_01"));
            KeepEntity(target);
            _tow = new TowJob { Target = target, Stage = 0, Since = Game.GameTime };
            Radio(10, "A tow truck is on its way.");
        }

        private void DriveTowTruck()
        {
            if (_duty != DutyState.On) { Notify("Go on duty first."); return; }
            if (_myTruckPending) { Notify("Your tow truck is on its way."); return; }
            Ped p = PlayerPed();
            if (VehExists(_myTruck))
            {
                bool wrecked = !Function.Call<bool>(PW.IS_VEHICLE_DRIVEABLE, _myTruck.Handle, false);
                bool far = _myTruck.Position.DistanceTo(p.Position) > 150f && !Function.Call<bool>(PW.IS_PED_IN_VEHICLE, p.Handle, _myTruck.Handle, false);
                if (!wrecked && !far)
                {
                    AddMyTruckBlip();
                    Notify("Your tow truck is marked on the map.");
                    return;
                }
                ReleaseMyTruck();   // wrecked or left far away: a new one comes
            }
            if (_towModel == 0) _towModel = HashKey("towtruck");
            Function.Call(EN.REQUEST_MODEL, _towModel);
            _myTruckPending = true;
            _myTruckTries = 0;
            Delay(0, SpawnMyTruck);
        }

        private void SpawnMyTruck()
        {
            if (!_myTruckPending) return;
            if (_duty != DutyState.On || VehExists(_myTruck)) { _myTruckPending = false; Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _towModel); return; }
            if (!Function.Call<bool>(EN.HAS_MODEL_LOADED, _towModel))
            {
                if (++_myTruckTries < 80) { Delay(100, SpawnMyTruck); return; }
                _myTruckPending = false;
                Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _towModel);
                Notify("~r~The tow truck couldn't be loaded.");
                return;
            }
            _myTruckPending = false;
            Ped p = PlayerPed();
            Vector3 at;
            float heading;
            TruckSpot(p, out at, out heading);
            _myTruck = Function.Call<Vehicle>(EN.CREATE_VEHICLE, _towModel, at.X, at.Y, at.Z, heading, false, false, false);
            Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _towModel);
            if (!VehExists(_myTruck)) { _myTruck = null; return; }
            Function.Call(EN.SET_VEHICLE_ON_GROUND_PROPERLY, _myTruck.Handle, 5f);
            if (VehExists(_dutyCar)) Function.Call(PW.SET_VEHICLE_DISABLE_TOWING, _dutyCar.Handle, true);
            AddMyTruckBlip();
            Notify("~b~Tow truck ready.~s~ Back up to a car to hook it (or press ~y~E~s~ with it behind you), then take it to an ~b~impound~s~ lot.");
        }

        /// <summary>A free spot on a road 8-40 m from the player for the tow truck, else 10 m ahead of them.</summary>
        private void TruckSpot(Ped p, out Vector3 at, out float heading)
        {
            Vector3 me = p.Position;
            for (int n = 1; n <= 10; n++)
            {
                var pos = new OutputArgument();
                var head = new OutputArgument();
                var lanes = new OutputArgument();
                if (!Function.Call<bool>(PW.GET_NTH_CLOSEST_VEHICLE_NODE_WITH_HEADING, me.X, me.Y, me.Z, n, pos, head, lanes, 0, 3f, 0f)) continue;
                Vector3 node = pos.GetResult<Vector3>();
                float d = node.DistanceTo(me);
                if (d < 8f || d > 40f || !SpotClear(node, 5f, null)) continue;
                at = node;
                heading = head.GetResult<float>();
                return;
            }
            at = me + Forward(p) * 10f;
            heading = Function.Call<float>(PD.GET_ENTITY_HEADING, p.Handle);
        }

        private void AddMyTruckBlip()
        {
            if (_myTruckBlip != 0 || !VehExists(_myTruck)) return;
            _myTruckBlip = Function.Call<int>(EN.ADD_BLIP_FOR_ENTITY, _myTruck.Handle);
            Function.Call(PD.SET_BLIP_SPRITE, _myTruckBlip, 68);   // tow truck
            Function.Call(EN.SET_BLIP_COLOUR, _myTruckBlip, 3);
        }

        private void ReleaseMyTruck()
        {
            RemoveBlip(ref _myTruckBlip);
            RemoveBlip(ref _impoundBlip);
            ReleaseHooked();
            if (VehExists(_myTruck)) WithHandle(EN.SET_VEHICLE_AS_NO_LONGER_NEEDED, _myTruck.Handle);
            _myTruck = null;
        }

        /// <summary>The car on the player's hook is no longer the mod's (unhooked, fell off, or duty ended).</summary>
        private void ReleaseHooked()
        {
            if (VehExists(_myHooked))
            {
                if (VehExists(_myTruck) && Function.Call<bool>(PW.IS_VEHICLE_ATTACHED_TO_TOW_TRUCK, _myTruck.Handle, _myHooked.Handle))
                    Function.Call(PW.DETACH_VEHICLE_FROM_TOW_TRUCK, _myTruck.Handle, _myHooked.Handle);
                if (_myHookedKept) WithHandle(EN.SET_VEHICLE_AS_NO_LONGER_NEEDED, _myHooked.Handle);   // only what HookCar took
            }
            _myHooked = null;
            _myHookedKept = false;
        }

        private bool UpdateTowing(Ped p, int now, bool shown)
        {
            if (_tow != null) UpdateTowJob(p, now);
            if (!VehExists(_myTruck)) { if (_myTruck != null) ReleaseMyTruck(); return false; }

            bool inTruck = Function.Call<bool>(PW.IS_PED_IN_VEHICLE, p.Handle, _myTruck.Handle, false);
            if (inTruck) RemoveBlip(ref _myTruckBlip); else AddMyTruckBlip();
            Vehicle hooked = Function.Call<Vehicle>(PW.GET_ENTITY_ATTACHED_TO_TOW_TRUCK, _myTruck.Handle);
            bool has = VehExists(hooked);
            if (!has)
            {
                RemoveBlip(ref _impoundBlip);
                if (_myHooked != null) ReleaseHooked();   // it came off the hook
            }
            else
            {
                if (_myHooked == null || _myHooked.Handle != hooked.Handle)
                {
                    // a car just hooked (by backing into it, or with E): remember where, for the pay
                    if (_myHooked != null) ReleaseHooked();
                    _myHooked = hooked;
                    _myHookedKept = false;
                    _myHookedAt = _myTruck.Position;
                }
                if (_impoundBlip == 0)
                {
                    int lot = NearestImpound(_myTruck.Position);
                    Vector3 imp = Impounds[lot];
                    if (lot == 0) OpenDavisImpoundGates();
                    _impoundBlip = Function.Call<int>(PD.ADD_BLIP_FOR_COORD, imp.X, imp.Y, imp.Z);
                    Function.Call(PD.SET_BLIP_SPRITE, _impoundBlip, 68);
                    Function.Call(EN.SET_BLIP_COLOUR, _impoundBlip, 3);
                    Function.Call(PD.SET_BLIP_ROUTE, _impoundBlip, true);
                }
            }
            if (shown || !inTruck) return false;

            if (!has)
            {
                // E with a car right behind the arm: hook it
                float back = Function.Call<int>(PW.GET_ENTITY_MODEL, _myTruck.Handle) == HashKey("towtruck2") ? 5.8f : 7f;
                Vehicle car = TowableCarNear(p, _myTruck.Position - Forward(_myTruck) * back, 4f, _myTruck);
                if (car == null) return false;
                BlockHorn();
                HelpText("~INPUT_CONTEXT~ Hook this car");
                if (PressedEInVehicle())
                {
                    bool kept;
                    if (HookCar(_myTruck, car, p, out kept)) { _myHooked = car; _myHookedKept = kept; _myHookedAt = _myTruck.Position; }
                    else Notify("~r~The hook missed.~s~ Something is in the way, or back up a little straighter.");
                }
                return true;
            }
            int near = NearestImpound(_myTruck.Position);
            if (_myTruck.Position.DistanceTo(Impounds[near]) > 30f || Function.Call<float>(PW.GET_ENTITY_SPEED, _myTruck.Handle) > 2f) return false;
            BlockHorn();
            if (!IsTowable(hooked, _myTruck))
            {
                HelpText("~r~This car can't be impounded.");
                return true;
            }
            bool paid = _myHookedAt.DistanceTo(Impounds[near]) > MinTowDistance;
            HelpText("~INPUT_CONTEXT~ Leave the car at the impound" + (paid ? "" : " ~c~(no pay: towed from right here)"));
            if (PressedEInVehicle())
            {
                LeaveAtImpound(_myTruck, hooked);
                _myHooked = null;
                _myHookedKept = false;
                RemoveBlip(ref _impoundBlip);
                Radio(11, "The car is at the impound. Thank you.");
                if (paid) PayDuty(_dutyTowPay, "Car impounded.");
            }
            return true;
        }

        /// <summary>Puts the car right behind the truck, facing it, and hooks it as the game's own tow missions do.
        /// Refuses when another vehicle or a person is in that spot. kept: the car became the mod's here (release it later).</summary>
        private bool HookCar(Vehicle truck, Vehicle car, Ped scanFrom, out bool kept)
        {
            kept = false;
            Vector3 fwd = Forward(truck);
            float back = Function.Call<int>(PW.GET_ENTITY_MODEL, truck.Handle) == HashKey("towtruck2") ? 5.8f : 7f;
            Vector3 at = truck.Position - fwd * back;
            if (!HookSpotFree(at, truck, car, scanFrom)) return false;
            bool wasOurs = Function.Call<bool>(PW.IS_ENTITY_A_MISSION_ENTITY, car.Handle) && Function.Call<bool>(PW.DOES_ENTITY_BELONG_TO_THIS_SCRIPT, car.Handle, false);
            if (!wasOurs) KeepEntity(car);
            Function.Call(PD.SET_ENTITY_COORDS, car.Handle, at.X, at.Y, at.Z, false, false, false, false);
            Function.Call(PD.SET_ENTITY_HEADING, car.Handle, Function.Call<float>(PD.GET_ENTITY_HEADING, truck.Handle));
            Function.Call(EN.SET_VEHICLE_ON_GROUND_PROPERLY, car.Handle, 5f);
            Function.Call(PW.SET_VEHICLE_TOW_TRUCK_ARM_POSITION, truck.Handle, 0f);
            Function.Call(PW.ATTACH_VEHICLE_TO_TOW_TRUCK, truck.Handle, car.Handle, -1, 0f, 1.5f, 0f);
            bool ok = Function.Call<bool>(PW.IS_VEHICLE_ATTACHED_TO_TOW_TRUCK, truck.Handle, car.Handle);
            if (ok) { Function.Call(PW.SET_VEHICLE_TOW_TRUCK_ARM_POSITION, truck.Handle, 0.5f); kept = !wasOurs; }
            else if (!wasOurs) WithHandle(EN.SET_VEHICLE_AS_NO_LONGER_NEEDED, car.Handle);
            return ok;
        }

        /// <summary>No vehicle (other than the truck and the car) and no person within reach of the spot.</summary>
        private bool HookSpotFree(Vector3 at, Vehicle truck, Vehicle car, Ped scanFrom)
        {
            foreach (Vehicle o in NearbyVehicles(scanFrom))
                if (o.Handle != truck.Handle && o.Handle != car.Handle && o.Position.DistanceTo(at) < 4.5f) return false;
            return !Function.Call<bool>(PW.IS_POSITION_OCCUPIED, at.X, at.Y, at.Z, 2f, false, false, true, false, false, 0, false);   // people only
        }

        /// <summary>Unhooks the car at the impound and leaves it there, locked.</summary>
        private void LeaveAtImpound(Vehicle truck, Vehicle car)
        {
            Function.Call(PW.DETACH_VEHICLE_FROM_TOW_TRUCK, truck.Handle, car.Handle);
            Function.Call(PW.SET_VEHICLE_AUTOMATICALLY_ATTACHES, car.Handle, false, 0);   // the lowered hook won't grab it again
            Function.Call(PW.SET_VEHICLE_DOORS_LOCKED, car.Handle, 2);
            WithHandle(EN.SET_VEHICLE_AS_NO_LONGER_NEEDED, car.Handle);
        }

        private static int NearestImpound(Vector3 from)
        {
            int best = 0;
            for (int i = 1; i < Impounds.Length; i++) if (Impounds[i].DistanceTo(from) < Impounds[best].DistanceTo(from)) best = i;
            return best;
        }

        /// <summary>The Davis lot's two gates, opened the way the game's own towing missions open them.</summary>
        private void OpenDavisImpoundGates()
        {
            int gate = HashKey("prop_facgate_08");
            Function.Call(PW.SET_LOCKED_UNSTREAMED_IN_DOOR_OF_TYPE, gate, 414.951f, -1623.8135f, 28.2928f, false, 1f, 0f, 0f);
            Function.Call(PW.SET_LOCKED_UNSTREAMED_IN_DOOR_OF_TYPE, gate, 415.484f, -1653.1708f, 28.2928f, false, 1f, 0f, 0f);
        }

        /// <summary>Someone (or the player) is in the car to be towed.</summary>
        private bool TargetTaken(Vehicle target)
        {
            Ped d = Function.Call<Ped>(PD.GET_PED_IN_VEHICLE_SEAT, target.Handle, -1, 0);
            return (PedExists(d) && !d.IsDead) || Function.Call<bool>(PW.IS_PED_IN_VEHICLE, PlayerPed().Handle, target.Handle, true);
        }

        /// <summary>The AI tow truck: comes from out of sight, stops in front of the car, hooks it, drives it to the impound
        /// lot and leaves it there.</summary>
        private void UpdateTowJob(Ped p, int now)
        {
            TowJob t = _tow;
            if (!VehExists(t.Target)) { EndTowJob(false); return; }
            if (t.Stage < 3 && TargetTaken(t.Target)) { Notify("~c~Tow cancelled - someone took the car."); EndTowJob(false); return; }
            switch (t.Stage)
            {
                case 0:
                    int driverModel = HashKey("s_m_m_trucker_01");
                    if (!Function.Call<bool>(EN.HAS_MODEL_LOADED, _towModel) || !Function.Call<bool>(EN.HAS_MODEL_LOADED, driverModel))
                    {
                        if (now - t.Since > 10000) { Notify("~r~No tow truck is free right now."); EndTowJob(false); }
                        return;
                    }
                    Vector3 from; float heading;
                    if (!FindTowStart(t.Target.Position, out from, out heading)) { if (now - t.Since > 10000) { Notify("~r~No tow truck could find a way here."); EndTowJob(false); } return; }
                    t.Truck = Function.Call<Vehicle>(EN.CREATE_VEHICLE, _towModel, from.X, from.Y, from.Z, heading, false, false, false);
                    if (!VehExists(t.Truck)) { EndTowJob(false); return; }
                    Function.Call(EN.SET_VEHICLE_ON_GROUND_PROPERLY, t.Truck.Handle, 5f);
                    Function.Call(PW.SET_ENTITY_LOAD_COLLISION_FLAG, t.Truck.Handle, true, 1);
                    t.Driver = Function.Call<Ped>(EN.CREATE_PED_INSIDE_VEHICLE, t.Truck.Handle, 26, driverModel, -1, false, false);
                    Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _towModel);
                    Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, driverModel);
                    if (!PedExists(t.Driver)) { EndTowJob(false); return; }
                    Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, t.Driver.Handle, true);
                    Function.Call(EN.SET_DRIVER_ABILITY, t.Driver.Handle, 1f);
                    Vector3 to = t.Target.Position + Forward(t.Target) * 7f;   // in front of the car, to back the hook onto it
                    Function.Call(PW.TASK_VEHICLE_DRIVE_TO_COORD, t.Driver.Handle, t.Truck.Handle, to.X, to.Y, to.Z, 12f, 0, _towModel, TowDriveStyle, 6f, 0f);
                    t.Blip = Function.Call<int>(EN.ADD_BLIP_FOR_ENTITY, t.Truck.Handle);
                    Function.Call(PD.SET_BLIP_SPRITE, t.Blip, 68);
                    Function.Call(EN.SET_BLIP_COLOUR, t.Blip, 3);
                    t.Stage = 1;
                    t.Since = now;
                    t.LastMove = now;
                    t.LastPos = t.Truck.Position;
                    return;
                case 1:
                    if (!VehExists(t.Truck) || !PedExists(t.Driver)) { EndTowJob(false); return; }
                    if (t.Truck.Position.DistanceTo(t.LastPos) > 3f) { t.LastPos = t.Truck.Position; t.LastMove = now; }
                    float d = t.Truck.Position.DistanceTo(t.Target.Position);
                    if (d > 16f)
                    {
                        if (now - t.Since > 180000) { Notify("~r~The tow truck couldn't get through."); EndTowJob(false); return; }
                        // stuck out of sight: put it in front of the car, if that spot is free and nobody sees it happen
                        if (now - t.LastMove > 25000 && !Function.Call<bool>(PD.IS_ENTITY_ON_SCREEN, t.Truck.Handle))
                        {
                            Vector3 front = t.Target.Position + Forward(t.Target) * 7f;
                            if (HookSpotFree(front, t.Truck, t.Target, t.Driver) && p.Position.DistanceTo(front) > 10f && !Function.Call<bool>(PW.IS_SPHERE_VISIBLE, front.X, front.Y, front.Z, 6f))
                            {
                                Function.Call(PD.SET_ENTITY_COORDS, t.Truck.Handle, front.X, front.Y, front.Z, false, false, false, false);
                                Function.Call(PD.SET_ENTITY_HEADING, t.Truck.Handle, Function.Call<float>(PD.GET_ENTITY_HEADING, t.Target.Handle));
                                Function.Call(EN.SET_VEHICLE_ON_GROUND_PROPERLY, t.Truck.Handle, 5f);
                            }
                            t.LastMove = now;
                        }
                        return;
                    }
                    if (Function.Call<float>(PW.GET_ENTITY_SPEED, t.Truck.Handle) > 1f && now - t.LastMove < 4000) return;   // let it stop first
                    // the truck stops where it can; the car is put behind its arm and hooked
                    bool keptIgnored;
                    if (!HookCar(t.Truck, t.Target, t.Driver, out keptIgnored)) { Notify("~r~The tow truck couldn't hook the car (something is in the way)."); EndTowJob(false); return; }
                    t.HookedAt = t.Truck.Position;
                    int lot = NearestImpound(t.Truck.Position);
                    t.Impound = Impounds[lot];
                    if (lot == 0) OpenDavisImpoundGates();
                    Function.Call(PW.TASK_VEHICLE_DRIVE_TO_COORD, t.Driver.Handle, t.Truck.Handle, t.Impound.X, t.Impound.Y, t.Impound.Z, 10f, 0, _towModel, TowDriveStyle, 8f, 0f);
                    t.Stage = 2;
                    t.Since = now;
                    t.Paid = t.HookedAt.DistanceTo(t.Impound) > MinTowDistance;   // paid on delivery
                    if (!t.Paid) Notify("~c~The car is towed to the impound right here (no pay for so short a tow).");
                    return;
                case 2:
                    if (!VehExists(t.Truck)) { EndTowJob(false); return; }
                    bool gone = t.Truck.Position.DistanceTo(p.Position) > 180f && !Function.Call<bool>(PD.IS_ENTITY_ON_SCREEN, t.Truck.Handle);
                    bool arrived = t.Truck.Position.DistanceTo(t.Impound) < 25f;
                    if ((gone || arrived) && t.Paid) PayDuty(_dutyTowPay, "Car towed to the impound.");
                    if (gone) { Radio(11, "The car is at the impound. Thank you."); EndTowJob(true); return; }
                    if (arrived || now - t.Since > 300000)
                    {
                        // delivered in view: the car stays in the lot, the truck drives off
                        if (VehExists(t.Target)) LeaveAtImpound(t.Truck, t.Target);
                        t.Target = null;
                        if (PedExists(t.Driver)) Function.Call(EN.TASK_VEHICLE_DRIVE_WANDER, t.Driver.Handle, t.Truck.Handle, 12f, DriveStyleNormal);
                        Radio(11, "The car is at the impound. Thank you.");
                        EndTowJob(false);
                    }
                    return;
            }
        }

        /// <summary>A main-road node 120-220 m from the car, where the tow truck starts out of sight.</summary>
        private bool FindTowStart(Vector3 near, out Vector3 pos, out float heading)
        {
            for (int i = 0; i < 12; i++)
            {
                double a = _rng.NextDouble() * Math.PI * 2;
                float d = 140f + (float)_rng.NextDouble() * 80f;
                var outPos = new OutputArgument();
                var outHead = new OutputArgument();
                if (!Function.Call<bool>(EN.GET_CLOSEST_VEHICLE_NODE_WITH_HEADING, near.X + (float)Math.Cos(a) * d, near.Y + (float)Math.Sin(a) * d, near.Z, outPos, outHead, 0, 3f, 0)) continue;
                Vector3 n = outPos.GetResult<Vector3>();
                if (n.DistanceTo(near) < 100f || !SpotClear(n, 5f, null) || Function.Call<bool>(PW.IS_SPHERE_VISIBLE, n.X, n.Y, n.Z, 6f)) continue;
                pos = n;
                heading = outHead.GetResult<float>();
                return true;
            }
            pos = Vector3.Zero;
            heading = 0f;
            return false;
        }

        /// <summary>Ends the AI tow job. Delivered out of sight: truck, driver and car are deleted. Otherwise they are
        /// handed back to the game (never deleted with someone inside).</summary>
        private void EndTowJob(bool delivered)
        {
            TowJob t = _tow;
            _tow = null;
            if (t == null) return;
            RemoveBlip(ref t.Blip);
            if (t.Stage == 0)
            {
                Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _towModel);
                Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, HashKey("s_m_m_trucker_01"));
            }
            bool targetFree = VehExists(t.Target) && !TargetTaken(t.Target);
            if (VehExists(t.Truck) && VehExists(t.Target) && Function.Call<bool>(PW.IS_VEHICLE_ATTACHED_TO_TOW_TRUCK, t.Truck.Handle, t.Target.Handle))
                Function.Call(PW.DETACH_VEHICLE_FROM_TOW_TRUCK, t.Truck.Handle, t.Target.Handle);
            bool truckFree = VehExists(t.Truck) && !Function.Call<bool>(PW.IS_PED_IN_VEHICLE, PlayerPed().Handle, t.Truck.Handle, true);
            if (delivered)
            {
                if (targetFree) WithHandle(PW.DELETE_VEHICLE, t.Target.Handle);
                if (PedExists(t.Driver)) WithHandle(PD.DELETE_PED, t.Driver.Handle);
                if (truckFree) WithHandle(PW.DELETE_VEHICLE, t.Truck.Handle);
            }
            if (VehExists(t.Target)) WithHandle(EN.SET_VEHICLE_AS_NO_LONGER_NEEDED, t.Target.Handle);
            if (PedExists(t.Driver)) WithHandle(EN.SET_PED_AS_NO_LONGER_NEEDED, t.Driver.Handle);
            if (VehExists(t.Truck)) WithHandle(EN.SET_VEHICLE_AS_NO_LONGER_NEEDED, t.Truck.Handle);
        }

        // ------------------------------------------------------------ nearby vehicles (natives only)

        private const int MaxNearbyVehicles = 32;
        private const int TowDriveStyle = 786597;   // careful, stops at lights (a towed car swings)

        /// <summary>Vehicles near the ped from the GET_PED_NEARBY_VEHICLES native (no memory reads).</summary>
        private List<Vehicle> NearbyVehicles(Ped p)
        {
            var list = new List<Vehicle>();
            if (_nearBuf == IntPtr.Zero) return list;
            Marshal.WriteInt64(_nearBuf, MaxNearbyVehicles);
            for (int i = 1; i <= MaxNearbyVehicles; i++) Marshal.WriteInt64(_nearBuf, 8 * i, 0);
            int n = Function.Call<int>(PW.GET_PED_NEARBY_VEHICLES, p.Handle, _nearBuf);
            for (int i = 1; i <= Math.Min(n, MaxNearbyVehicles); i++)
            {
                int h = (int)Marshal.ReadInt64(_nearBuf, 8 * i);
                if (h == 0 || !Function.Call<bool>(N.DOES_ENTITY_EXIST, h) || !Function.Call<bool>(N.IS_ENTITY_A_VEHICLE, h)) continue;
                Vehicle v = Function.Call<Vehicle>(PW.GET_VEHICLE_INDEX_FROM_ENTITY_INDEX, h);
                if (VehExists(v)) list.Add(v);
            }
            return list;
        }
    }
}
