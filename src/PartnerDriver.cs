// KhmerVoice - the partner drives (police menu > Partner drives; KhmerVoice.ini [Emergency] PartnerDrives). With the
// partner officer in the car and this on, the partner takes the wheel and the player rides next to them:
//  - a suspect fleeing in a car, or a pursuit callout's car: the partner chases it with the siren on;
//  - a suspect on foot close by: the partner stops so the player can jump out and catch them;
//  - a traffic stop: the partner pulls in behind the stopped car;
//  - a prisoner in the back: to the police station, to book them;
//  - a callout not reached yet: there with the siren on; the map marker: there, at normal speed;
//  - nothing going on: a patrol around town.
// When the player gets out, the partner stops (and gets out to help at a callout); when the player gets back in, the
// partner takes the wheel again. Only cars: never helicopters, planes, boats, bicycles or trains.
using System;
using GTA;
using GTA.Math;
using GTA.Native;

namespace KhmerVoice
{
    /// <summary>Natives of the partner driving (every hash checked against ScriptHookVDotNet Enhanced's Hash enum).</summary>
    internal static class PDV
    {
        public const Hash TASK_VEHICLE_CHASE = (Hash)0x3C08A8E30363B353;
        public const Hash SET_TASK_VEHICLE_CHASE_IDEAL_PURSUIT_DISTANCE = (Hash)0x639B642FACBE4EDD;
        public const Hash SET_DRIVE_TASK_CRUISE_SPEED = (Hash)0x5C9B84BD7D31D908;
        public const Hash SET_DRIVE_TASK_MAX_CRUISE_SPEED = (Hash)0x404A5AA9B9F0B746;
    }

    public partial class KhmerVoiceScript
    {
        private bool _partnerDrives;
        // what the partner was last told: 0 nothing, 1 patrol, 2 to the callout, 3 to a place (marker, station), 4 chase,
        // 5 stop, 6 behind the stopped car, 7 the player got out (waiting), 8 got out to help
        private int _pdMode;
        private int _pdTarget, _pdSlowSince, _pdSwappedCar;
        private bool _pdSwapping;
        private Vector3 _pdDest, _pdParkedAt;
        private bool _pdToMarker;

        private void LoadPartnerDriveSettings(ScriptSettings s)
        {
            _partnerDrives = s.GetValue("Emergency", "PartnerDrives", _partnerDrives);
        }

        /// <summary>Cars, vans, trucks and bikes only.</summary>
        private static bool PartnerCanDrive(Vehicle v)
        {
            if (!VehExists(v)) return false;
            int c = Function.Call<int>(PM.GET_VEHICLE_CLASS, v.Handle);
            return c != 13 && c != 14 && c != 15 && c != 16 && c != 21;
        }

        private bool PartnerOk() { return _partner != null && PedExists(_partner) && !_partner.IsDead; }

        private void SetPartnerDrives(bool on)
        {
            if (_pdSwapping) return;
            _partnerDrives = on;
            _pdMode = 0;
            _pdSwappedCar = 0;
            _pdParkedAt = Vector3.Zero;
            Ped p = PlayerPed();
            Vehicle v = CarOf(p.Handle);
            if (on)
            {
                if (!_dutyPartner || !PartnerOk()) { Notify("Your ~b~partner~s~ drives once they're with you (police menu > Partner officer)."); return; }
                Notify("~b~Your partner drives.~s~ Ride next to them: they chase fleeing cars, go to callouts, the station and your map marker, and patrol.");
                if (v != null) PartnerTakesWheel(p, v);
                return;
            }
            Notify("~b~You drive again.");
            if (!PartnerOk()) return;
            int ph = _partner.Handle;
            Vehicle pc = CarOf(ph);
            if (pc != null && Function.Call<int>(PM.GET_PED_IN_VEHICLE_SEAT, pc.Handle, -1, 0) == ph)
            {
                if (v != null && v.Handle == pc.Handle) SwapSeats(p, pc, false);
                else
                {
                    // the player isn't in it: the partner leaves the wheel free
                    Function.Call(PM.SET_VEHICLE_SIREN, pc.Handle, false);
                    Function.Call(EN.CLEAR_PED_TASKS, ph);
                    Function.Call(PM.TASK_LEAVE_VEHICLE, ph, pc.Handle, 0);
                }
            }
            else if (pc == null) Function.Call(EN.CLEAR_PED_TASKS, ph);   // stop walking to the wheel
        }

        /// <summary>The partner moves to the driver's seat and the player to the front passenger seat (a short fade hides it).</summary>
        private void PartnerTakesWheel(Ped p, Vehicle v)
        {
            if (!PartnerOk() || _pdSwapping || !PartnerCanDrive(v)) return;
            Ped partner = _partner;
            int driver = Function.Call<int>(PM.GET_PED_IN_VEHICLE_SEAT, v.Handle, -1, 0);
            if (driver == partner.Handle) return;
            if (driver != p.Handle) return;   // someone else drives this car
            if (Function.Call<float>(PM.GET_ENTITY_SPEED, v.Handle) > 3f) { Notify("Stop the car and your partner takes the wheel."); return; }
            if (Function.Call<bool>(PM.IS_PED_IN_VEHICLE, partner.Handle, v.Handle, false)) { SwapSeats(p, v, true); return; }
            if (partner.Position.DistanceTo(v.Position) > 30f) return;
            // the partner is outside: the player slides over and the partner gets in behind the wheel
            if (!Function.Call<bool>(PM.IS_VEHICLE_SEAT_FREE, v.Handle, 0, false)) return;
            Function.Call(PM.SET_PED_INTO_VEHICLE, p.Handle, v.Handle, 0);
            Function.Call(PM.TASK_ENTER_VEHICLE, partner.Handle, v.Handle, 15000, -1, 2f, 1, 0);
            _pdSwappedCar = v.Handle;
        }

        /// <summary>Swaps the player and the partner between the two front seats under a quick fade.</summary>
        private void SwapSeats(Ped p, Vehicle v, bool partnerDrives)
        {
            Ped partner = _partner;
            _pdSwapping = true;
            Function.Call(TH.DO_SCREEN_FADE_OUT, 250);
            Delay(350, () =>
            {
                if (!_pdSwapping) return;   // the partner was removed meanwhile (that already faded back in)
                _pdSwapping = false;
                Ped me = PlayerPed();
                bool still = _duty == DutyState.On && ReferenceEquals(_partner, partner) && _partnerDrives == partnerDrives;
                if (still && VehExists(v) && PedExists(partner) && !partner.IsDead && PedExists(me)
                    && Function.Call<bool>(PM.IS_PED_IN_VEHICLE, me.Handle, v.Handle, false) && Function.Call<bool>(PM.IS_PED_IN_VEHICLE, partner.Handle, v.Handle, false))
                {
                    Function.Call(TH.CLEAR_PED_TASKS_IMMEDIATELY, partner.Handle);   // out of the car at once
                    Function.Call(PM.SET_PED_INTO_VEHICLE, me.Handle, v.Handle, partnerDrives ? 0 : -1);
                    Function.Call(PM.SET_PED_INTO_VEHICLE, partner.Handle, v.Handle, partnerDrives ? -1 : 0);
                    _pdMode = 0;
                    _pdSwappedCar = v.Handle;
                    if (partnerDrives && _enabled && _npcVoices) Delay(800, () => { if (PedExists(partner) && !partner.IsDead) SayLine(partner, "partner", 1, true); });   // "I'll drive. Where to?"
                }
                Function.Call(TH.DO_SCREEN_FADE_IN, 300);
            });
        }

        /// <summary>The partner goes (off duty, a story mission, turned off, the script stopping): the wheel goes back to the player.</summary>
        private void PartnerLeavesWheel(Ped partner)
        {
            if (_pdSwapping) { _pdSwapping = false; Function.Call(TH.DO_SCREEN_FADE_IN, 0); }
            if (partner == null || !PedExists(partner)) return;
            int h = partner.Handle;
            Vehicle pc = CarOf(h);
            if (pc == null || Function.Call<int>(PM.GET_PED_IN_VEHICLE_SEAT, pc.Handle, -1, 0) != h) return;
            Function.Call(PM.SET_VEHICLE_SIREN, pc.Handle, false);
            Ped me = PlayerPed();
            if (PedExists(me) && Function.Call<bool>(PM.IS_PED_IN_VEHICLE, me.Handle, pc.Handle, false))
            {
                Function.Call(TH.CLEAR_PED_TASKS_IMMEDIATELY, h);
                Function.Call(PM.SET_PED_INTO_VEHICLE, me.Handle, pc.Handle, -1);
            }
            else
            {
                Function.Call(EN.CLEAR_PED_TASKS, h);
                Function.Call(PM.TASK_LEAVE_VEHICLE, h, pc.Handle, 0);
            }
        }

        /// <summary>Every 400 ms from UpdatePartner, with the partner alive: who drives, and where to.</summary>
        private void PartnerDrive(Ped p, Vehicle pv, int now)
        {
            if (!_partnerDrives || _pdSwapping) return;
            Ped partner = _partner;
            int ph = partner.Handle;
            Vehicle pcar = CarOf(ph);
            bool partnerDriving = pcar != null && Function.Call<int>(PM.GET_PED_IN_VEHICLE_SEAT, pcar.Handle, -1, 0) == ph;

            if (pv == null)
            {
                _pdSwappedCar = 0;   // the next time the player gets in, the partner takes over again
                _pdParkedAt = Vector3.Zero;
                if (!partnerDriving) return;
                // the player got out: the partner gets out with them and stays at their side (never drives off alone)
                if (_pdMode != 8) { Function.Call(PM.TASK_LEAVE_VEHICLE, ph, pcar.Handle, 0); _pdMode = 8; }
                return;
            }
            // the player is in another car: the partner leaves the old one and comes along
            if (partnerDriving && pcar.Handle != pv.Handle)
            {
                if (_pdMode != 8) { Function.Call(PM.TASK_LEAVE_VEHICLE, ph, pcar.Handle, 0); _pdMode = 8; }
                return;
            }
            if (!PartnerCanDrive(pv)) return;

            int driver = Function.Call<int>(PM.GET_PED_IN_VEHICLE_SEAT, pv.Handle, -1, 0);
            if (driver == p.Handle)
            {
                // the player is at the wheel: once per time they get in, the partner takes over (when stopped)
                if (_pdSwappedCar != pv.Handle && Function.Call<float>(PM.GET_ENTITY_SPEED, pv.Handle) < 2f) PartnerTakesWheel(p, pv);
                return;
            }
            if (driver == 0)
            {
                // the player sits on the passenger side of an empty driver's seat: the partner comes and drives
                if (!Function.Call<bool>(PM.IS_PED_IN_VEHICLE, ph, pv.Handle, false) && partner.Position.DistanceTo(pv.Position) < 30f
                    && TaskStatus(partner, 0x950B6492) > 1)   // SCRIPT_TASK_ENTER_VEHICLE
                    Function.Call(PM.TASK_ENTER_VEHICLE, ph, pv.Handle, 15000, -1, 2f, 1, 0);
                else if (Function.Call<bool>(PM.IS_PED_IN_VEHICLE, ph, pv.Handle, false) && Function.Call<float>(PM.GET_ENTITY_SPEED, pv.Handle) < 2f) SwapToDriverSeat(partner, pv);
                return;
            }
            if (driver != ph) return;   // someone else is driving
            _pdSwappedCar = pv.Handle;

            // what to do now
            int mode, target = 0;
            Vector3 dest = Vector3.Zero;
            Suspect chase = null, onFoot = null;
            foreach (Suspect s in _suspects)
            {
                if (s.Resolved || s.Cuffed || !PedExists(s.Ped) || s.Ped.IsDead) continue;
                bool inCar = Function.Call<bool>(PM.IS_PED_IN_ANY_VEHICLE, s.Ped.Handle, false);
                // a fleeing driver, or a pursuit callout's car before the player has caught up with it
                if (inCar && (s.Fleeing || (_callout == CalloutKind.Pursuit && !_callArrived)) && chase == null) chase = s;
                else if (!inCar && s.Ped.Position.DistanceTo(pv.Position) < 45f && onFoot == null) onFoot = s;
            }
            if (chase == null && _callout == CalloutKind.Pursuit && !_callArrived && VehExists(_callCar))
            {
                Ped d = Function.Call<Ped>(PM.GET_PED_IN_VEHICLE_SEAT, _callCar.Handle, -1, 0);
                if (PedExists(d) && !d.IsDead) { mode = 4; target = d.Handle; goto decided; }
            }
            bool unloading = _custody.Exists(q => q.State == CustodyState.Leaving && VehExists(q.Car) && q.Car.Handle == pv.Handle
                && PedExists(q.Ped) && Function.Call<bool>(PM.IS_PED_IN_VEHICLE, q.Ped.Handle, pv.Handle, false));
            if (chase != null) { mode = 4; target = chase.Ped.Handle; }
            else if (onFoot != null || unloading) mode = 5;
            else if (_tsCar != null && VehExists(_tsCar))
            {
                // the traffic stop the player called from the passenger seat: in behind the stopped car
                Vector3 behind = _tsCar.Position - Function.Call<Vector3>(PM.GET_ENTITY_FORWARD_VECTOR, _tsCar.Handle) * 9f;
                if (behind.DistanceTo(pv.Position) > 6f) { mode = 6; dest = behind; } else mode = 5;
            }
            else if (_callout != CalloutKind.None && !_callArrived && _callPos.DistanceTo(pv.Position) > 40f) { mode = 2; dest = _callPos; }
            else if (_callout != CalloutKind.None) mode = 5;
            else if (_stationIdx >= 0)
            {
                // a prisoner in the back: to the station
                dest = StationStop(_stationIdx);
                mode = dest.DistanceTo(pv.Position) < 20f ? 5 : 3;
            }
            else if (Function.Call<bool>(TP.IS_WAYPOINT_ACTIVE))
            {
                int blip = Function.Call<int>(TP.GET_FIRST_BLIP_INFO_ID, 8);
                Vector3 c = Function.Call<Vector3>(TP.GET_BLIP_INFO_ID_COORD, blip);
                dest = SnapToRoad(new Vector3(c.X, c.Y, pv.Position.Z));
                if (dest.DistanceTo(pv.Position) < 20f) { mode = 5; _pdParkedAt = dest; _pdToMarker = false; } else { mode = 3; _pdToMarker = true; }
            }
            else if (_pdMode == 3 && _pdToMarker && _pdDest.DistanceTo(pv.Position) < 60f) { mode = 5; _pdParkedAt = _pdDest; _pdToMarker = false; }   // the marker went as we got there
            else if (_pdParkedAt != Vector3.Zero && _pdParkedAt.DistanceTo(pv.Position) < 60f) mode = 5;   // the game took the marker away on arrival: stay put
            else mode = 1;
            decided:
            if (mode != 5) _pdParkedAt = Vector3.Zero;
            if (mode != 3) _pdToMarker = false;

            bool moving = mode == 1 || mode == 2 || mode == 3 || mode == 6;
            bool stuck = false;
            if (moving)
            {
                if (Function.Call<float>(PM.GET_ENTITY_SPEED, pv.Handle) > 1f) _pdSlowSince = 0;
                else if (_pdSlowSince == 0) _pdSlowSince = now;
                else if (now - _pdSlowSince > 7000) { stuck = true; _pdSlowSince = 0; }
            }
            bool sameDest = (mode != 2 && mode != 3 && mode != 6) || dest.DistanceTo(_pdDest) < (mode == 6 ? 5f : 30f);
            if (mode == _pdMode && target == _pdTarget && sameDest && !stuck) return;

            bool first = mode != _pdMode;
            _pdMode = mode; _pdTarget = target; _pdDest = dest;
            int v = pv.Handle;
            if (first)
            {
                Function.Call(TC.SET_DRIVER_ABILITY, ph, 1f);
                Function.Call(TC.SET_DRIVER_AGGRESSIVENESS, ph, mode == 4 || mode == 2 ? 1f : 0.5f);
            }
            switch (mode)
            {
                case 1:
                    Function.Call(PM.SET_VEHICLE_SIREN, v, false);
                    Function.Call(EN.TASK_VEHICLE_DRIVE_WANDER, ph, v, 14f, DriveStyleNormal);
                    break;
                case 2:
                    Function.Call(PM.SET_VEHICLE_SIREN, v, true);
                    Function.Call(TC.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE, ph, v, dest.X, dest.Y, dest.Z, 45f, DriveStyleEmergency, 25f);
                    if (first && _enabled && _npcVoices) SayLine(partner, "partner", 2, true);   // "On our way. Hold on!"
                    break;
                case 3:
                    Function.Call(PM.SET_VEHICLE_SIREN, v, false);
                    Function.Call(TC.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE, ph, v, dest.X, dest.Y, dest.Z, 20f, DriveStyleNormal, 12f);
                    break;
                case 4:
                    Function.Call(PM.SET_VEHICLE_SIREN, v, true);
                    Function.Call(PDV.TASK_VEHICLE_CHASE, ph, target);
                    Function.Call(PDV.SET_TASK_VEHICLE_CHASE_IDEAL_PURSUIT_DISTANCE, ph, 8f);
                    Function.Call(PDV.SET_DRIVE_TASK_CRUISE_SPEED, ph, 70f);       // flat out
                    Function.Call(PDV.SET_DRIVE_TASK_MAX_CRUISE_SPEED, ph, 70f);
                    if (first && _enabled && _npcVoices) SayLine(partner, "partner", 3, true);   // "I'm on them! Hold on!"
                    break;
                case 6:
                    Function.Call(PM.SET_VEHICLE_SIREN, v, true);
                    Function.Call(PM.TASK_VEHICLE_DRIVE_TO_COORD, ph, v, dest.X, dest.Y, dest.Z, 8f, 0, Function.Call<int>(MN.GET_ENTITY_MODEL, v), DriveStyleNormal, 2f, 30f);
                    break;
                case 5:
                    Function.Call(PM.TASK_VEHICLE_TEMP_ACTION, ph, v, 1, 600000);
                    if (first && onFoot != null)
                    {
                        Notify("~b~Partner:~s~ go, get them!");
                        if (_enabled && _npcVoices) SayLine(partner, "partner", 4, true);   // "Go, get them!"
                    }
                    else if (first && _callout != CalloutKind.None && _enabled && _npcVoices) SayLine(partner, "partner", 5, true);   // "We're here."
                    break;
            }
        }

        /// <summary>The partner sits on the passenger side with the driver's seat empty: they slide over.</summary>
        private void SwapToDriverSeat(Ped partner, Vehicle v)
        {
            if (!Function.Call<bool>(PM.IS_VEHICLE_SEAT_FREE, v.Handle, -1, false)) return;
            Function.Call(PM.SET_PED_INTO_VEHICLE, partner.Handle, v.Handle, -1);
            _pdMode = 0;
        }
    }
}
