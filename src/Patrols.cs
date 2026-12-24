// KhmerVoice - police patrol mode.
// A few police cars (PoliceVehicle, e.g. the Jetour T2 add-on) with Khmer-speaking officers drive
// around near the player, pull over now and then and talk on the radio. They react to crimes like
// normal police; if the player becomes wanted they are handed over to the game's police AI.
// Natives only (safe on GTA V Enhanced and Legacy).
using System;
using System.Collections.Generic;
using GTA;
using GTA.Math;
using GTA.Native;

namespace KhmerVoice
{
    internal static class PN
    {
        public const Hash TASK_VEHICLE_TEMP_ACTION = (Hash)0xC429DCEEB339E129;
        public const Hash SET_BLIP_SCALE = (Hash)0xD38744167B2FA257;
        public const Hash IS_PED_IN_COMBAT = (Hash)0x4859F1FC66A6278E;
        public const Hash IS_SPHERE_VISIBLE = (Hash)0xE33D59DA70B58FDF;
        public const Hash IS_ANY_VEHICLE_NEAR_POINT = (Hash)0x61E1DD6125A3EEE6;
        public const Hash GET_ENTITY_FORWARD_VECTOR = (Hash)0x0A794A5A57F8DF91;
    }

    internal sealed class Patrol
    {
        public Vehicle Car;
        public readonly List<Ped> Crew = new List<Ped>();
        public int VehModel;
        public int[] PedModels;
        public bool Loading = true;
        public bool HandOver;
        public int Blip, Created, NextLine, NextStop, ResumeAt;
        public int StuckSince, NextProgress;
        public Vector3 LastPos;
    }

    public partial class KhmerVoiceScript
    {
        private bool _patrolsEnabled = true;
        private int _patrolCount = 2;
        private const float PatrolRadius = 300f;
        private readonly List<Patrol> _patrols = new List<Patrol>();
        private int _nextPatrolSpawn, _nextPatrolUpdate;

        private void LoadPatrolSettings(ScriptSettings s)
        {
            _patrolsEnabled = s.GetValue("Emergency", "Patrols", _patrolsEnabled);
            _patrolCount = Math.Max(0, Math.Min(4, s.GetValue("Emergency", "PatrolCount", _patrolCount)));
        }

        private void SetPatrols(bool on)
        {
            _patrolsEnabled = on;
            if (!on) DismissPatrols();
            Notify("Police patrols: " + (on ? "~g~ON" : "~r~OFF"));
        }

        /// <summary>Called from UpdateEmergency (police mode on).</summary>
        private void UpdatePatrols(Ped player, int now, bool blocked)
        {
            if (now < _nextPatrolUpdate) return;
            _nextPatrolUpdate = now + 500;

            for (int i = _patrols.Count - 1; i >= 0; i--)
            {
                Patrol p = _patrols[i];
                try
                {
                    if (!StepPatrol(p, player, now, blocked)) { ReleasePatrol(p); _patrols.RemoveAt(i); }
                }
                catch (Exception ex)
                {
                    LogError("patrol", ex);
                    try { ReleasePatrol(p); } catch { }
                    _patrols.RemoveAt(i);
                }
            }

            if (_patrolsEnabled && !blocked && _wanted == 0 && now >= _nextPatrolSpawn &&
                _patrols.Count < _patrolCount && !player.IsDead)
            {
                _nextPatrolSpawn = now + 20000 + _rng.Next(20000);
                StartPatrol(now);
            }
        }

        private void StartPatrol(int now)
        {
            var p = new Patrol { Created = now, VehModel = PickPoliceCar() };
            p.PedModels = new[] { HashKey("s_m_y_cop_01"), HashKey(_rng.Next(4) == 0 ? "s_f_y_cop_01" : "s_m_y_cop_01") };
            if (!Function.Call<bool>(EN.IS_MODEL_VALID, p.VehModel)) return;
            Function.Call(EN.REQUEST_MODEL, p.VehModel);
            foreach (int m in p.PedModels) Function.Call(EN.REQUEST_MODEL, m);
            _patrols.Add(p);
        }

        /// <summary>Returns false when the patrol is finished and should be released.</summary>
        private bool StepPatrol(Patrol p, Ped player, int now, bool blocked)
        {
            if (p.Loading)
            {
                bool ready = Function.Call<bool>(EN.HAS_MODEL_LOADED, p.VehModel);
                foreach (int m in p.PedModels) ready &= Function.Call<bool>(EN.HAS_MODEL_LOADED, m);
                if (!ready) return now - p.Created < 8000;
                // A mission, cutscene or wanted level may have started while the models loaded.
                if (!_patrolsEnabled || blocked || _wanted > 0 || player.IsDead) return false;
                return SpawnPatrol(p, player, now);
            }

            if (!_patrolsEnabled || blocked) return false;
            if (!VehExists(p.Car) || p.Car.IsDead) return false;
            Ped driver = p.Crew.Count > 0 ? p.Crew[0] : null;
            if (!PedExists(driver) || driver.IsDead) return false;
            if (_wanted > 0) { p.HandOver = true; return false; }   // now they're real police after the player

            float dist = p.Car.Position.DistanceTo(player.Position);
            if (dist > PatrolRadius + 150f || now - p.Created > 360000) return false;   // drive off, a new one comes later

            bool inCar = Function.Call<bool>(EN.IS_PED_IN_VEHICLE, driver.Handle, p.Car.Handle, false);
            bool fighting = Function.Call<bool>(PN.IS_PED_IN_COMBAT, driver.Handle, 0);

            // Out of the car (responding to something) or not moving for 30 s: hand it to the game; a new patrol comes later.
            if (now >= p.NextProgress)
            {
                Vector3 pos = p.Car.Position;
                bool moving = pos.DistanceTo(p.LastPos) > 3f;
                p.LastPos = pos;
                p.NextProgress = now + 3000;
                if (!inCar || (!moving && p.ResumeAt == 0)) { if (p.StuckSince == 0) p.StuckSince = now; }
                else p.StuckSince = 0;
                if (p.StuckSince != 0 && now - p.StuckSince > 30000) return false;
            }

            // Pull over briefly - only while cruising, never mid-chase, never right in front of a player driving behind.
            float speed = Function.Call<float>(EN.GET_ENTITY_SPEED, p.Car.Handle);
            if (inCar && !fighting && p.ResumeAt == 0 && now >= p.NextStop && dist < 120f && speed > 2f && !PlayerDrivingBehind(p, player, dist))
            {
                Function.Call(PN.TASK_VEHICLE_TEMP_ACTION, driver.Handle, p.Car.Handle, 1, 4000);   // 1 = wait/brake
                p.ResumeAt = now + 4500;
                p.NextStop = now + 60000 + _rng.Next(40000);
            }
            if (p.ResumeAt != 0 && now >= p.ResumeAt)
            {
                p.ResumeAt = 0;
                if (inCar && !fighting) Function.Call(EN.TASK_VEHICLE_DRIVE_WANDER, driver.Handle, p.Car.Handle, 12f, DriveStyleNormal);
            }
            if (now >= p.NextLine && dist < 45f)
            {
                p.NextLine = now + 25000 + _rng.Next(20000);
                var alive = new List<Ped>();
                foreach (Ped c in p.Crew) if (PedExists(c) && !c.IsDead) alive.Add(c);
                if (alive.Count > 0)
                {
                    Ped speaker = alive[_rng.Next(alive.Count)];
                    SayLine(speaker, "police_radio", _rng.Next(2) == 0 ? 1 : 3, false);   // "assessing the situation" / "under control"
                }
            }
            return true;
        }

        private bool PlayerDrivingBehind(Patrol p, Ped player, float dist)
        {
            if (dist > 60f || !player.IsInVehicle()) return false;
            Vector3 fwd = Function.Call<Vector3>(PN.GET_ENTITY_FORWARD_VECTOR, p.Car.Handle);
            Vector3 toPlayer = player.Position - p.Car.Position;
            return fwd.X * toPlayer.X + fwd.Y * toPlayer.Y < 0f;
        }

        /// <summary>A road node 150-220 m away that the player can't see and that has no car on it.</summary>
        private bool FindPatrolSpawn(Vector3 around, out Vector3 pos, out float heading)
        {
            for (int attempt = 0; attempt < 10; attempt++)
            {
                double a = _rng.NextDouble() * Math.PI * 2;
                float d = 150f + (float)_rng.NextDouble() * 70f;
                float x = around.X + (float)Math.Cos(a) * d, y = around.Y + (float)Math.Sin(a) * d;
                using (var outPos = new OutputArgument())
                using (var outHeading = new OutputArgument())
                {
                    // node type 0 = normal, switched-on roads (no closed areas like the airfield or the army base)
                    if (!Function.Call<bool>(EN.GET_CLOSEST_VEHICLE_NODE_WITH_HEADING, x, y, around.Z, outPos, outHeading, 0, 3.0f, 0)) continue;
                    Vector3 c = outPos.GetResult<Vector3>();
                    float dist = c.DistanceTo(around);
                    if (dist < 120f || dist > 260f) continue;
                    if (Function.Call<bool>(PN.IS_SPHERE_VISIBLE, c.X, c.Y, c.Z + 1f, 4f)) continue;          // the player would see it pop in
                    if (Function.Call<bool>(PN.IS_ANY_VEHICLE_NEAR_POINT, c.X, c.Y, c.Z, 6f)) continue;     // don't spawn inside traffic
                    pos = c;
                    heading = outHeading.GetResult<float>();
                    return true;
                }
            }
            pos = default(Vector3);
            heading = 0f;
            return false;
        }

        private bool SpawnPatrol(Patrol p, Ped player, int now)
        {
            p.Loading = false;
            Vector3 pos; float heading;
            if (!FindPatrolSpawn(player.Position, out pos, out heading)) { ReleasePatrolModels(p); return false; }
            p.Car = Function.Call<Vehicle>(EN.CREATE_VEHICLE, p.VehModel, pos.X, pos.Y, pos.Z, heading, false, false, false);
            ApplyPolicePlate(p.Car);
            if (!VehExists(p.Car)) { ReleasePatrolModels(p); return false; }
            Function.Call(EN.SET_VEHICLE_ON_GROUND_PROPERLY, p.Car.Handle, 5f);
            for (int i = 0; i < p.PedModels.Length; i++)
            {
                int seat = i == 0 ? -1 : i - 1;
                Ped c = Function.Call<Ped>(EN.CREATE_PED_INSIDE_VEHICLE, p.Car.Handle, 6, p.PedModels[i], seat, false, false);
                if (PedExists(c)) p.Crew.Add(c);
            }
            ReleasePatrolModels(p);
            if (p.Crew.Count == 0) return false;
            Function.Call(EN.SET_DRIVER_ABILITY, p.Crew[0].Handle, 1.0f);
            Function.Call(EN.TASK_VEHICLE_DRIVE_WANDER, p.Crew[0].Handle, p.Car.Handle, 12f, DriveStyleNormal);
            p.Blip = Function.Call<int>(EN.ADD_BLIP_FOR_ENTITY, p.Car.Handle);
            if (p.Blip != 0)
            {
                Function.Call(EN.SET_BLIP_COLOUR, p.Blip, 3);
                Function.Call(PN.SET_BLIP_SCALE, p.Blip, 0.6f);
            }
            p.NextLine = now + 15000;
            p.NextStop = now + 40000 + _rng.Next(30000);
            p.LastPos = pos;
            p.NextProgress = now + 5000;
            return true;
        }

        private void ReleasePatrolModels(Patrol p)
        {
            Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, p.VehModel);
            if (p.PedModels != null) foreach (int m in p.PedModels) Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, m);
        }

        /// <summary>Hands the patrol back to the game (it keeps driving and is cleaned up out of sight).</summary>
        private void ReleasePatrol(Patrol p)
        {
            if (p.Loading) ReleasePatrolModels(p);
            if (p.Blip != 0 && Function.Call<bool>(EN.DOES_BLIP_EXIST, p.Blip)) WithHandle(EN.REMOVE_BLIP, p.Blip);
            p.Blip = 0;
            // If released mid-stop, make sure the car drives on instead of staying parked in the lane.
            Ped d = p.Crew.Count > 0 ? p.Crew[0] : null;
            if (!p.HandOver && VehExists(p.Car) && PedExists(d) && !d.IsDead &&
                Function.Call<bool>(EN.IS_PED_IN_VEHICLE, d.Handle, p.Car.Handle, false) &&
                !Function.Call<bool>(PN.IS_PED_IN_COMBAT, d.Handle, 0))
                Function.Call(EN.TASK_VEHICLE_DRIVE_WANDER, d.Handle, p.Car.Handle, 12f, DriveStyleNormal);
            foreach (Ped c in p.Crew)
            {
                if (!PedExists(c)) continue;
                if (p.HandOver) Function.Call(EN.CLEAR_PED_TASKS, c.Handle);   // the game's police AI takes over
                else Function.Call(EN.SET_PED_KEEP_TASK, c.Handle, true);
                WithHandle(EN.SET_PED_AS_NO_LONGER_NEEDED, c.Handle);
            }
            if (VehExists(p.Car)) WithHandle(EN.SET_VEHICLE_AS_NO_LONGER_NEEDED, p.Car.Handle);
            p.Crew.Clear();
            p.Car = null;
        }

        private void DismissPatrols()
        {
            foreach (Patrol p in _patrols)
            {
                try { ReleasePatrol(p); } catch (Exception ex) { LogError("patrol-release", ex); }
            }
            _patrols.Clear();
        }
    }
}
