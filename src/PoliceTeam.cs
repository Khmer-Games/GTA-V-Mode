// KhmerVoice - the police team (police menu > Police team; KhmerVoice.ini [Emergency] DutyTeam, TeamTransports). Two
// officers in their own police car stay with the officer on duty for the whole shift: they drive along, get out and
// help at callouts (as backup does), and, with "The team takes prisoners" on, they come for every suspect the player
// cuffs, put them in the back of their car and drive them to the nearest station. The map shows their car and the
// station while they are on the way, the booking pays the player, a message says when it is complete, and then they
// come back to the player.
using System;
using System.Collections.Generic;
using GTA;
using GTA.Math;
using GTA.Native;

namespace KhmerVoice
{
    /// <summary>Natives of the police team (every hash checked against ScriptHookVDotNet Enhanced's Hash enum).</summary>
    internal static class PTM
    {
        public const Hash SET_BLIP_FLASHES = (Hash)0xB14552383D39CE3E;
    }


    public partial class KhmerVoiceScript
    {
        private bool _dutyTeam = true, _teamTransport = true;
        private int _teamRetryAt, _teamStationBlip, _teamFails;
        private bool _teamAnnounced;

        // the team's prisoner run (Unit.TeamJob): 0 free, 1 to the suspect, 2 the suspect gets in, 3 to the station,
        // 4 the suspect gets out at the station
        private void LoadTeamSettings(ScriptSettings s)
        {
            _dutyTeam = s.GetValue("Emergency", "DutyTeam", _dutyTeam);
            _teamTransport = s.GetValue("Emergency", "TeamTransports", _teamTransport);
        }

        private Unit TeamUnit()
        {
            foreach (Unit u in _units) if (u.Team && u.State != UnitState.Leaving) return u;
            return null;
        }

        private static bool CarDriveable(Vehicle v) { return VehExists(v) && Function.Call<bool>(PW.IS_VEHICLE_DRIVEABLE, v.Handle, false); }

        /// <summary>The team is out (on the road, its car fine) and takes prisoners.</summary>
        private bool TeamTakesPrisoners()
        {
            Unit u = TeamUnit();
            return _dutyTeam && _teamTransport && u != null && u.State != UnitState.Loading && CarDriveable(u.Car);
        }

        private string TeamText()
        {
            Unit u = TeamUnit();
            if (!_dutyTeam) return "";
            if (u == null) return "~c~on the way";
            switch (u.TeamJob)
            {
                case 1: return "~y~coming for the suspect";
                case 2: return "~y~loading the suspect";
                case 3: return u.TeamStation >= 0 && VehExists(u.Car) ? "~y~to " + StationNames[u.TeamStation] + " " + (u.Car.Position.DistanceTo(StationStop(u.TeamStation)) / 1000f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " km" : "~y~to the station";
                case 4: return "~y~booking";
                default: return u.State == UnitState.Loading ? "~c~on the way" : "~g~with you";
            }
        }

        private void SetTeam(bool on)
        {
            _dutyTeam = on;
            if (on)
            {
                _teamRetryAt = 0;
                _teamFails = 0;
                return;   // UpdateTeam sends one on the next tick
            }
            Unit u = TeamUnit();
            if (u == null) return;
            if (u.TeamJob != 0) { Notify("~b~The team~s~ goes once the suspect is booked."); return; }
            if (u.State == UnitState.Loading) { Release(u); _units.Remove(u); }   // not on the road yet: its models go too
            else { SetState(u, UnitState.Leaving, Game.GameTime); StartLeaving(u); }
            Notify("~b~Police team released.~s~ Thanks, everyone.");
        }

        /// <summary>Every 400 ms on duty: a team when it's wanted (again after one was lost, waiting longer each time).</summary>
        private void UpdateTeam(Ped p, int now)
        {
            Unit t = TeamUnit();
            if (t == null || t.TeamJob == 0)
            {
                if (_teamStationBlip != 0) RemoveBlip(ref _teamStationBlip);
                foreach (Prisoner q in _custody) q.ByTeam = false;
            }
            if (t != null && t.State != UnitState.Loading) { _teamFails = 0; if (!_teamAnnounced) AnnounceTeam(); }
            if (!_dutyTeam || !_emEnabled || !_enabled || now < _teamRetryAt || AutoBlocked()) return;
            foreach (Unit u in _units) if (u.Team) return;   // out, or still leaving
            _teamRetryAt = now + 30000 * Math.Min(4, 1 + _teamFails);   // 30 s, 60 s, ... up to 2 min when nobody can reach the player
            _teamFails++;
            if (_teamFails == 4) Notify("~o~No police team can reach you here.~s~ They'll come when you're somewhere easier to reach.");
            DispatchTeam(p.Position);
        }

        /// <summary>Once per shift, when the team's car is actually on the road.</summary>
        private void AnnounceTeam()
        {
            _teamAnnounced = true;
            Notify("~b~Police team~s~ (2 officers) on the way to you." + (_teamTransport ? " They take your prisoners to the station." : ""));
            OffscreenLine("team", 1, "male_a", "~b~Team:~w~ ", true, "We're with you. Let's go.");
        }

        private bool DispatchTeam(Vector3 at)
        {
            if (!_enabled || !_emEnabled) return false;
            var u = new Unit { Kind = Service.Police, Target = at, State = UnitState.Loading, Created = Game.GameTime, Backup = true, Team = true };
            u.StateSince = u.Created;
            u.VehModel = PickPoliceCar();
            u.PedModels = new[] { HashKey("s_m_y_cop_01"), HashKey(_rng.Next(3) == 0 ? "s_f_y_cop_01" : "s_m_y_cop_01") };
            if (!Function.Call<bool>(EN.IS_MODEL_VALID, u.VehModel)) return false;
            Function.Call(EN.REQUEST_MODEL, u.VehModel);
            foreach (int m in u.PedModels) Function.Call(EN.REQUEST_MODEL, m);
            _units.Add(u);
            return true;
        }

        private bool TeamCar(Vehicle v)
        {
            if (!VehExists(v)) return false;
            foreach (Unit u in _units) if (u.Team && VehExists(u.Car) && u.Car.Handle == v.Handle) return true;
            return false;
        }

        /// <summary>The team's car can still be used: not wrecked, not on its roof.</summary>
        private static bool TeamCarUsable(Vehicle v)
        {
            return CarDriveable(v) && !Function.Call<bool>(PD.IS_ENTITY_UPSIDEDOWN, v.Handle);
        }

        /// <summary>Wrecked or on its roof for more than 4 s.</summary>
        private bool TeamCarBad(Unit u, int now)
        {
            if (TeamCarUsable(u.Car)) { u.TeamBadSince = 0; return false; }
            if (u.TeamBadSince == 0) u.TeamBadSince = now;
            return now - u.TeamBadSince > 4000;
        }

        /// <summary>Driving somewhere but hardly moved for 45 s, far from where it should be: stuck for good.</summary>
        private bool TeamStuck(Unit u, Ped player, int now)
        {
            bool driving = u.State == UnitState.Driving || u.TeamJob == 1 || u.TeamJob == 3;
            if (!driving || u.TeamMovedAt == 0 || u.Car.Position.DistanceTo(u.TeamLastPos) > 3f)
            {
                u.TeamLastPos = u.Car.Position;
                u.TeamMovedAt = now;
                return false;
            }
            Vector3 goal = u.TeamJob == 3 && u.TeamStation >= 0 ? StationStop(u.TeamStation) : player.Position;
            return now - u.TeamMovedAt > 45000 && u.Car.Position.DistanceTo(goal) > 60f;
        }

        /// <summary>The team can't go on (its car or driver is lost): prisoners out of its car at once, back to waiting.</summary>
        private void TeamLost(Unit u, int now)
        {
            foreach (Prisoner q in _custody)
            {
                if (PedExists(q.Ped) && VehExists(u.Car) && VehExists(q.Car) && q.Car.Handle == u.Car.Handle
                    && (q.State == CustodyState.Entering || q.State == CustodyState.Seated))
                {
                    if (Function.Call<bool>(PM.IS_PED_IN_VEHICLE, q.Ped.Handle, u.Car.Handle, false)) Function.Call(TH.CLEAR_PED_TASKS_IMMEDIATELY, q.Ped.Handle);   // out of the seat
                    SetWaiting(q);
                }
                q.ByTeam = false;
            }
            TeamMapOff(u);
            if (u.TeamJob != 0) Notify("~r~The police team can't take the suspect.~s~ A new team is coming; or take them yourself.");
            u.TeamJob = 0;
            u.TeamStation = -1;
        }

        private bool SeatedIn(Prisoner q, Vehicle car)
        {
            return q.State == CustodyState.Seated && VehExists(q.Car) && VehExists(car) && q.Car.Handle == car.Handle;
        }

        /// <summary>From StepBackup for the team: the prisoner run. True while it runs (the backup behaviour waits).</summary>
        private bool TeamStep(Unit u, Ped player, int now)
        {
            if (u.State == UnitState.Loading || u.State == UnitState.Leaving) return false;
            Ped driver = u.Crew.Count > 0 ? u.Crew[0] : null;
            Ped mate = u.Crew.Count > 1 ? u.Crew[1] : null;
            if (!PedExists(driver) || driver.IsDead || TeamCarBad(u, now) || TeamStuck(u, player, now))
            {
                TeamLost(u, now);
                SetState(u, UnitState.Leaving, now);
                StartLeaving(u);
                return false;
            }
            var mine = new List<Prisoner>();
            foreach (Prisoner q in _custody)
            {
                if (!q.ByTeam || !PedExists(q.Ped) || q.Ped.IsDead) continue;
                if (q.State == CustodyState.Leaving || q.State == CustodyState.Walking) { q.ByTeam = false; continue; }   // booked already
                if ((q.State == CustodyState.Entering || q.State == CustodyState.Seated) && !TeamCar(q.Car)) { q.ByTeam = false; continue; }   // the player took them
                mine.Add(q);
            }
            switch (u.TeamJob)
            {
                case 0:
                {
                    if (!_teamTransport) return false;
                    // suspects waiting in cuffs (not in a car) within reach: theirs, two at a time, close together
                    int free = 0;
                    for (int s = 1; s <= 2; s++) if (Function.Call<bool>(PM.IS_VEHICLE_SEAT_FREE, u.Car.Handle, s, false)) free++;
                    Prisoner first = null;
                    foreach (Prisoner q in _custody)
                    {
                        if (free == 0) break;
                        if (q.ByTeam || !PedExists(q.Ped) || q.Ped.IsDead || now < q.NoTeamUntil) continue;
                        if (q.NoTeamAt != Vector3.Zero && q.Ped.Position.DistanceTo(q.NoTeamAt) < 30f) continue;   // still where the team couldn't get to
                        if (q.State != CustodyState.Waiting && q.State != CustodyState.Following) continue;
                        float reach = q.Ped.Position.DistanceTo(u.Car.Position);
                        foreach (Ped c in u.Crew) if (PedExists(c) && !c.IsDead) reach = Math.Min(reach, q.Ped.Position.DistanceTo(c.Position));
                        if (reach > 300f) continue;
                        if (first != null && q.Ped.Position.DistanceTo(first.Ped.Position) > 30f) continue;
                        if (first == null) first = q;
                        q.ByTeam = true;
                        mine.Add(q);
                        free--;
                    }
                    if (mine.Count == 0) return false;
                    u.TeamJob = 1;
                    u.TeamSince = now;
                    u.TeamStopSince = 0;
                    u.NextProgressCheck = 0;
                    u.Escorting = false;
                    Function.Call(EN.SET_VEHICLE_SIREN, u.Car.Handle, false);
                    Notify("~b~Police team:~s~ we'll take the suspect to the station.");
                    OffscreenLine("team", 2, "male_a", "~b~Team:~w~ ", true, "We'll take the suspect to the station.");
                    return true;
                }
                case 1:
                {
                    if (mine.Count == 0) { TeamDone(u, player, now); return false; }
                    if (!TeamAboard(u, now)) return true;
                    Vector3 to = mine[0].Ped.Position;
                    float dist = u.Car.Position.DistanceTo(to);
                    // close, or as close as the road goes (stopped for 3 s within 45 m): they walk to the car
                    bool stopped = Function.Call<float>(PM.GET_ENTITY_SPEED, u.Car.Handle) < 1f;
                    if (stopped && dist < 45f) { if (u.TeamStopSince == 0) u.TeamStopSince = now; } else u.TeamStopSince = 0;
                    if (stopped && dist < 100f && now - u.TeamMovedAt > 6000) { if (u.TeamStopSince == 0) u.TeamStopSince = now; }   // as near as the road goes
                    bool closeEnough = dist <= 12f || (u.TeamStopSince != 0 && now - u.TeamStopSince > 3000);
                    if (!closeEnough)
                    {
                        if (now >= u.NextProgressCheck)
                        {
                            Function.Call(TC.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE, driver.Handle, u.Car.Handle, to.X, to.Y, to.Z, 22f, DriveStyleNormal, 8f);
                            u.NextProgressCheck = now + 6000;
                        }
                        if (now - u.TeamSince > 4 * 60000) TeamGiveUp(u, player, now, "~o~The police team couldn't get to the suspect.~s~ Take them yourself.");
                        return true;
                    }
                    Function.Call(PM.TASK_VEHICLE_TEMP_ACTION, driver.Handle, u.Car.Handle, 1, 600000);
                    int seat = 1;
                    foreach (Prisoner q in mine)
                    {
                        if (q.State != CustodyState.Waiting && q.State != CustodyState.Following) continue;
                        if (q.Ped.Position.DistanceTo(u.Car.Position) > 100f) { q.ByTeam = false; continue; }   // too far: another time
                        while (seat <= 2 && !Function.Call<bool>(PM.IS_VEHICLE_SEAT_FREE, u.Car.Handle, seat, false)) seat++;
                        if (seat > 2) { q.ByTeam = false; continue; }
                        TeamPutInCar(q, u.Car, seat);
                        seat++;
                    }
                    if (PedExists(mate) && !mate.IsDead && _enabled && _npcVoices) SayLine(mate, "team", 3, true);   // "Get in the car!"
                    u.TeamJob = 2;
                    u.TeamSince = now;
                    return true;
                }
                case 2:
                {
                    bool all = true;
                    foreach (Prisoner q in mine)
                    {
                        if (SeatedIn(q, u.Car)) continue;
                        all = false;
                        // too slow: seat them (or tell them again if the custody code put them back to waiting)
                        bool canSeat = q.State == CustodyState.Entering || q.State == CustodyState.Waiting;
                        if (canSeat && now - u.TeamSince > 15000 && q.Ped.Position.DistanceTo(u.Car.Position) < 100f)
                        {
                            int s = q.Seat >= 1 && q.Seat <= 2 ? q.Seat : 1;
                            if (!Function.Call<bool>(PM.IS_VEHICLE_SEAT_FREE, u.Car.Handle, s, false)) s = s == 1 ? 2 : 1;
                            if (Function.Call<bool>(PM.IS_VEHICLE_SEAT_FREE, u.Car.Handle, s, false))
                            {
                                Function.Call(PM.SET_PED_INTO_VEHICLE, q.Ped.Handle, u.Car.Handle, s);
                                q.Car = u.Car; q.Seat = s; q.State = CustodyState.Seated;
                            }
                        }
                        else if (q.State == CustodyState.Waiting && now - u.TeamSince > 2000) TeamPutInCar(q, u.Car, q.Seat >= 1 && q.Seat <= 2 ? q.Seat : 1);
                    }
                    if (!all && now - u.TeamSince < 30000) return true;
                    // anyone not in by now waits for the next try
                    foreach (Prisoner q in mine)
                        if (!SeatedIn(q, u.Car)) { if (q.State == CustodyState.Entering) SetWaiting(q); q.ByTeam = false; }
                    int n = 0;
                    foreach (Prisoner q in mine) if (q.ByTeam && SeatedIn(q, u.Car)) n++;
                    if (n == 0) { TeamDone(u, player, now); return false; }
                    // to the nearest station; the map shows it until they're there
                    u.TeamStation = NearStation(u.Car.Position, float.MaxValue);
                    Vector3 st = StationStop(u.TeamStation);
                    Function.Call(TC.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE, driver.Handle, u.Car.Handle, st.X, st.Y, st.Z, 24f, DriveStyleNormal, 10f);
                    u.NextProgressCheck = now + 6000;
                    TeamMapOn(u, st);
                    Notify("~b~Police team:~s~ taking " + (n > 1 ? n + " suspects" : "the suspect") + " to ~b~" + StationNames[u.TeamStation] + "~s~ station. Watch them on the map.");
                    u.TeamJob = 3;
                    u.TeamSince = now;
                    return true;
                }
                case 3:
                {
                    // everyone sitting in the team car goes in (also anyone who got in without being claimed)
                    var aboard = new List<Prisoner>();
                    foreach (Prisoner q in _custody) if (PedExists(q.Ped) && !q.Ped.IsDead && SeatedIn(q, u.Car)) aboard.Add(q);
                    if (aboard.Count == 0) { TeamDone(u, player, now); return false; }
                    if (!TeamAboard(u, now)) { u.NextProgressCheck = 0; return true; }
                    Vector3 st = StationStop(u.TeamStation);
                    float speed = Function.Call<float>(PM.GET_ENTITY_SPEED, u.Car.Handle);
                    if (u.Car.Position.DistanceTo(st) < 28f && speed < 2f)
                    {
                        foreach (Prisoner q in aboard)
                        {
                            q.ByTeam = false;
                            q.State = CustodyState.Leaving;
                            q.Since = now;
                            q.Door = Stations[u.TeamStation][1];
                            Function.Call(EN.TASK_LEAVE_VEHICLE, q.Ped.Handle, u.Car.Handle, 0);
                        }
                        Function.Call(PM.TASK_VEHICLE_TEMP_ACTION, driver.Handle, u.Car.Handle, 1, 600000);
                        TeamMapOff(u);
                        int n = aboard.Count;
                        PayDuty(_dutyBookingBonus * n, n > 1 ? "The team booked " + n + " suspects." : "The team booked the suspect.");
                        Notify("~g~Complete:~s~ " + (n > 1 ? n + " suspects" : "the suspect") + " booked at " + StationNames[u.TeamStation] + " station. The team is coming back to you.");
                        OffscreenLine("team", 4, "male_a", "~b~Team:~w~ ", true, "Suspect booked. We're coming back to you.");
                        u.TeamJob = 4;
                        u.TeamSince = now;
                        return true;
                    }
                    // keep going (again if they stopped on the way)
                    if (speed >= 1f) u.NextProgressCheck = now + 6000;
                    else if (now >= u.NextProgressCheck)
                    {
                        Function.Call(TC.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE, driver.Handle, u.Car.Handle, st.X, st.Y, st.Z, 24f, DriveStyleNormal, 10f);
                        u.NextProgressCheck = now + 6000;
                    }
                    if (now - u.TeamSince > 8 * 60000)
                    {
                        // stuck for good: the station takes them from here (as the prisoner van does)
                        foreach (Prisoner q in aboard) if (PedExists(q.Ped)) WithHandle(PD.DELETE_PED, q.Ped.Handle);
                        _custody.RemoveAll(q => aboard.Contains(q));
                        PayDuty(_dutyBookingBonus * aboard.Count, "The suspect was booked.");
                        TeamDone(u, player, now);
                        return false;
                    }
                    return true;
                }
                case 4:
                {
                    // until the booked ones are out of the car
                    bool stillIn = false;
                    foreach (Prisoner q in _custody)
                        if (q.State == CustodyState.Leaving && VehExists(q.Car) && q.Car.Handle == u.Car.Handle && PedExists(q.Ped)
                            && Function.Call<bool>(PM.IS_PED_IN_VEHICLE, q.Ped.Handle, u.Car.Handle, false)) stillIn = true;
                    if (stillIn && now - u.TeamSince < 12000) return true;
                    TeamDone(u, player, now);
                    return false;
                }
            }
            return false;
        }

        /// <summary>Both officers in the car (they may have been helping on foot). True once they are.</summary>
        private bool TeamAboard(Unit u, int now)
        {
            bool all = true;
            for (int i = 0; i < u.Crew.Count; i++)
            {
                Ped c = u.Crew[i];
                if (!PedExists(c) || c.IsDead || Function.Call<bool>(PM.IS_PED_IN_VEHICLE, c.Handle, u.Car.Handle, false)) continue;
                all = false;
                if (TaskStatus(c, 0x950B6492) > 1)   // SCRIPT_TASK_ENTER_VEHICLE: not already getting in
                    Function.Call(PM.TASK_ENTER_VEHICLE, c.Handle, u.Car.Handle, 20000, i == 0 ? -1 : 0, 2f, 1, 0);
                if (now - u.TeamSince > 25000 && i <= 1) Function.Call(PM.SET_PED_INTO_VEHICLE, c.Handle, u.Car.Handle, i == 0 ? -1 : 0);   // took too long
            }
            return all;
        }

        private void TeamPutInCar(Prisoner q, Vehicle car, int seat)
        {
            int h = q.Ped.Handle;
            q.State = CustodyState.Entering;
            q.Car = car;
            q.Seat = seat;
            q.Since = Game.GameTime;
            q.Until = q.Since + 4000 + (int)(900f * q.Ped.Position.DistanceTo(car.Position));
            Function.Call(EN.CLEAR_PED_TASKS, h);
            Function.Call(PW.SET_VEHICLE_DOORS_LOCKED, car.Handle, 1);
            Function.Call(PW.TASK_ENTER_VEHICLE, h, car.Handle, 20000, seat, 1.0f, 1, 0);
            Function.Call(EN.SET_PED_KEEP_TASK, h, true);
        }

        /// <summary>The run is over: the team comes back to the player and carries on with them.</summary>
        private void TeamDone(Unit u, Ped player, int now)
        {
            foreach (Prisoner q in _custody) q.ByTeam = false;
            TeamMapOff(u);
            u.TeamJob = 0;
            u.TeamStation = -1;
            if (!_dutyTeam) { SetState(u, UnitState.Leaving, now); StartLeaving(u); return; }
            Ped driver = u.Crew.Count > 0 ? u.Crew[0] : null;
            if (!PedExists(driver) || driver.IsDead || !VehExists(u.Car)) return;
            u.Escorting = false;
            u.BoardSince = 0;
            bool aboard = true;
            foreach (Ped c in u.Crew) if (PedExists(c) && !c.IsDead && !Function.Call<bool>(PM.IS_PED_IN_VEHICLE, c.Handle, u.Car.Handle, false)) aboard = false;
            if (!aboard && u.Car.Position.DistanceTo(player.Position) < 60f) { SetState(u, UnitState.OnScene, now); return; }   // on foot near the player: as backup does
            if (!aboard)
                for (int i = 0; i < u.Crew.Count && i < 2; i++)
                    if (PedExists(u.Crew[i]) && !u.Crew[i].IsDead) Function.Call(PM.SET_PED_INTO_VEHICLE, u.Crew[i].Handle, u.Car.Handle, i == 0 ? -1 : 0);
            u.Target = player.Position;
            SetState(u, UnitState.Driving, now);
            u.NextProgressCheck = now + 6000;
            DriveTo(u, driver);
        }

        private void TeamGiveUp(Unit u, Ped player, int now, string why)
        {
            foreach (Prisoner q in _custody)
                if (q.ByTeam)
                {
                    q.ByTeam = false;
                    q.NoTeamUntil = now + 180000;   // not that one again for 3 minutes
                    if (PedExists(q.Ped)) q.NoTeamAt = q.Ped.Position;   // nor while they're still there
                    if (q.State == CustodyState.Entering && TeamCar(q.Car)) SetWaiting(q);
                }
            Notify(why + " Walk up and press ~y~E~s~ to put them in your police car, then drive to a ~b~police station~s~.");
            TeamDone(u, player, now);
        }

        /// <summary>The map while the team drives a prisoner: their car flashes, and the station is marked.</summary>
        private void TeamMapOn(Unit u, Vector3 station)
        {
            RemoveBlip(ref _teamStationBlip);
            _teamStationBlip = Function.Call<int>(PD.ADD_BLIP_FOR_COORD, station.X, station.Y, station.Z);
            Function.Call(PD.SET_BLIP_SPRITE, _teamStationBlip, 60);   // police station
            Function.Call(EN.SET_BLIP_COLOUR, _teamStationBlip, 3);
            if (u.Blip != 0) Function.Call(PTM.SET_BLIP_FLASHES, u.Blip, true);
        }

        private void TeamMapOff(Unit u)
        {
            RemoveBlip(ref _teamStationBlip);
            if (u != null && u.Blip != 0) Function.Call(PTM.SET_BLIP_FLASHES, u.Blip, false);
        }
    }
}
