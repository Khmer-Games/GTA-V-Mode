// KhmerVoice - police & emergency response mode.
// Police, ambulance and fire units drive to incidents with sirens, the crew gets out,
// speaks Khmer and handles the scene (fire crews put fires out), then leaves.
// Everything goes through game natives (no memory-pattern APIs), so it works on
// GTA V Legacy (official ScriptHookVDotNet) and Enhanced (ScriptHookVDotNet Enhanced).
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;

namespace KhmerVoice
{
    /// <summary>Natives used by the emergency mode, called by raw hash (checked against alloc8or's native DB).</summary>
    internal static class EN
    {
        public const Hash GET_PED_TYPE = (Hash)0xFF059E1E4C01E63C;
        public const Hash GET_PLAYER_WANTED_LEVEL = (Hash)0xE28E54788CE8F12D;
        public const Hash GET_PED_SOURCE_OF_DEATH = (Hash)0x93C8B64DEB84728C;
        public const Hash GET_MISSION_FLAG = (Hash)0xA33CDCCDA663159E;
        public const Hash IS_CUTSCENE_ACTIVE = (Hash)0x991251AFC3981F84;
        public const Hash IS_PLAYER_SWITCH_IN_PROGRESS = (Hash)0xD9D2CFFF49FAB35F;
        public const Hash GET_HASH_KEY = (Hash)0xD24D37CC275948CC;
        public const Hash IS_MODEL_VALID = (Hash)0xC0296A2EDF545E92;
        public const Hash REQUEST_MODEL = (Hash)0x963D27A58DF860AC;
        public const Hash HAS_MODEL_LOADED = (Hash)0x98A4EB5D89A0C952;
        public const Hash SET_MODEL_AS_NO_LONGER_NEEDED = (Hash)0xE532F5D78798DAAB;
        public const Hash GET_CLOSEST_VEHICLE_NODE_WITH_HEADING = (Hash)0xFF071FB798B803B0;
        public const Hash CREATE_VEHICLE = (Hash)0xAF35D0D2583051B0;
        public const Hash CREATE_PED_INSIDE_VEHICLE = (Hash)0x7DD959874C1FD534;
        public const Hash SET_VEHICLE_ON_GROUND_PROPERLY = (Hash)0x49733E92263139D1;
        public const Hash SET_VEHICLE_SIREN = (Hash)0xF4924635A19EB37D;
        public const Hash SET_VEHICLE_HAS_MUTED_SIRENS = (Hash)0xD8050E0EB60CF274;
        public const Hash SET_BLOCKING_OF_NON_TEMPORARY_EVENTS = (Hash)0x9F8AA94D6D97DBF4;
        public const Hash SET_ENTITY_PROOFS = (Hash)0xFAEE099C6F890BB8;
        public const Hash SET_DRIVER_ABILITY = (Hash)0xB195FFA8042FC5C3;
        public const Hash TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE = (Hash)0x158BB33F920D360C;
        public const Hash TASK_VEHICLE_DRIVE_WANDER = (Hash)0x480142959D337D00;
        public const Hash TASK_LEAVE_VEHICLE = (Hash)0xD3DBCE61A490BE02;
        public const Hash TASK_ENTER_VEHICLE = (Hash)0xC20E50AA46D09CA8;
        public const Hash TASK_FOLLOW_NAV_MESH_TO_COORD = (Hash)0x15D3A79D4E44B913;
        public const Hash TASK_START_SCENARIO_IN_PLACE = (Hash)0x142A02425FF02BD9;
        public const Hash TASK_SHOOT_AT_COORD = (Hash)0x46A6CC01E0826106;
        public const Hash CLEAR_PED_TASKS = (Hash)0xE1EF3C1216AFF2CD;
        public const Hash GIVE_WEAPON_TO_PED = (Hash)0xBF0FD6E56C964FCB;
        public const Hash IS_PED_IN_VEHICLE = (Hash)0xA3EE4A07279BB9DB;
        public const Hash GET_ENTITY_SPEED = (Hash)0xD5037BA82E12416F;
        public const Hash SET_PED_KEEP_TASK = (Hash)0x971D38760FBC02EF;
        public const Hash SET_PED_AS_NO_LONGER_NEEDED = (Hash)0x2595DD4236549CE3;
        public const Hash SET_VEHICLE_AS_NO_LONGER_NEEDED = (Hash)0x629BFA74418D6239;
        public const Hash ADD_BLIP_FOR_ENTITY = (Hash)0x5CDE92C702A8FCE7;
        public const Hash SET_BLIP_COLOUR = (Hash)0x03D7FB09E75D6B7E;
        public const Hash DOES_BLIP_EXIST = (Hash)0xA6DB27D19ECBB7DA;
        public const Hash REMOVE_BLIP = (Hash)0x86A652570E5F25DD;
        public const Hash GET_NUMBER_OF_FIRES_IN_RANGE = (Hash)0x50CAD495A460B305;
        public const Hash GET_CLOSEST_FIRE_POS = (Hash)0x352A9F6BCF90081F;
        public const Hash STOP_FIRE_IN_RANGE = (Hash)0x056A8A219B8E829F;
    }

    internal enum Service { Police, Ambulance, Fire }

    internal enum UnitState { Loading, Driving, Exiting, OnScene, Leaving }

    internal sealed class Unit
    {
        public Service Kind;
        public UnitState State;
        public Vector3 Target;           // incident position (never overwritten)
        public bool HasFire;             // fire unit sent to a real fire (extinguish it)
        public Vehicle Car;
        public readonly List<Ped> Crew = new List<Ped>();
        public int VehModel;
        public int[] PedModels;
        public int Blip;
        public int Created, StateSince, NextLine, NextProgressCheck, Retasks;
        public Vector3 LastPos;
        public bool BailOut;             // stuck on the way: get out and walk
        public bool HandOver;            // police unit handed to the game's wanted-level AI
        public bool SceneTaskDone, FireDone;
        public bool Backup;              // police backup for the officer on duty (PoliceMenu.cs StepBackup)
        public bool Escorting;           // backup driving along with the player's car
        public bool Team;                // the police team (PoliceTeam.cs): stays all shift, takes prisoners
        public int TeamJob, TeamSince, TeamStopSince, TeamStation = -1, TeamBadSince, TeamMovedAt;
        public Vector3 TeamLastPos;
        public int BoardSince;           // backup getting back in to follow the player: since then
    }

    public partial class KhmerVoiceScript
    {
        // ---- settings ([Emergency] in KhmerVoice.ini) ----
        private bool _emEnabled = true;
        private bool _emAuto = true;
        // Numpad keys: GTA V binds F5-F8, F10 and F11 itself (F8 = GTA Online character select).
        private Keys _policeKey = Keys.NumPad1;
        private Keys _ambulanceKey = Keys.NumPad2;
        private Keys _fireKey = Keys.NumPad3;
        private int _emAutoChance = 60;          // percent, per incident
        private int _emMaxUnits = 3;
        private int _emCooldownMs = 45000;       // between automatic calls of one service

        // ---- state ----
        private readonly List<Unit> _units = new List<Unit>();
        private readonly Dictionary<Service, int> _nextAuto = new Dictionary<Service, int>();
        private int _nextEmUpdate, _nextFireCheck, _nextPoliceShout, _wanted;
        private IntPtr _handleBuf;               // 8 bytes, for natives taking Entity* / Blip*

        private const int DriveStyleEmergency = 1074528293;   // "rushed": overtakes, ignores lights
        private const int DriveStyleNormal = 786603;
        private const int FiringPatternFullAuto = unchecked((int)0xC6EE6B4C);

        private void LoadEmergencySettings(ScriptSettings s)
        {
            _emEnabled = s.GetValue("Emergency", "Enabled", _emEnabled);
            _emAuto = s.GetValue("Emergency", "AutoDispatch", _emAuto);
            _policeKey = ReadKey(s, "Emergency", "PoliceKey", _policeKey);
            _ambulanceKey = ReadKey(s, "Emergency", "AmbulanceKey", _ambulanceKey);
            _fireKey = ReadKey(s, "Emergency", "FireKey", _fireKey);
            _emAutoChance = s.GetValue("Emergency", "AutoChancePercent", _emAutoChance);
            _emMaxUnits = Math.Max(1, s.GetValue("Emergency", "MaxUnits", _emMaxUnits));
            _emCooldownMs = Math.Max(5, s.GetValue("Emergency", "CooldownSeconds", _emCooldownMs / 1000)) * 1000;
            _policeVehicles = ParsePoliceVehicles(s.GetValue("Emergency", "PoliceVehicle", string.Join(",", _policeVehicles)));
            LoadPatrolSettings(s);
        }

        // Police car model(s) for police mode and patrols, e.g. the add-on "jetour", or "police4" (the game's unmarked
        // police car, which the Charger replacement mod turns into a Charger). "game" or empty = the game's police cars.
        // Models that aren't installed are skipped; with none left, the game's police cars are used.
        private string[] _policeVehicles = { "jetour" };

        // Choices for the menu's "Police car" switch (and the Manager's Settings): label, PoliceVehicle value.
        private static readonly string[][] PoliceCarChoices =
        {
            new[] { "Jetour T2", "jetour" },
            new[] { "Charger (police4)", "police4" },
            new[] { "Jetour + Charger", "jetour,police4" },
            new[] { "Game police cars", "game" },
        };

        private static string[] ParsePoliceVehicles(string value)
        {
            var list = new List<string>();
            foreach (string m in (value ?? "").Split(',', ';'))
                if (m.Trim().Length > 0 && !m.Trim().Equals("game", StringComparison.OrdinalIgnoreCase)) list.Add(m.Trim());
            return list.ToArray();
        }

        private string PoliceCarLabel()
        {
            string v = string.Join(",", _policeVehicles);
            if (v.Length == 0) return "Game police cars";
            foreach (string[] c in PoliceCarChoices)
                if (c[1].Equals(v, StringComparison.OrdinalIgnoreCase)) return c[0];
            return v;
        }

        /// <summary>Menu: next/previous police car choice (this session; the Manager's Settings change the default).</summary>
        private void CyclePoliceCar(int dir)
        {
            string v = string.Join(",", _policeVehicles);
            if (v.Length == 0) v = "game";
            int i = Array.FindIndex(PoliceCarChoices, c => c[1].Equals(v, StringComparison.OrdinalIgnoreCase));
            i = i < 0 ? 0 : (i + (dir < 0 ? -1 : 1) + PoliceCarChoices.Length) % PoliceCarChoices.Length;
            _policeVehicles = ParsePoliceVehicles(PoliceCarChoices[i][1]);
            bool any = _policeVehicles.Length == 0;
            foreach (string m in _policeVehicles) if (Function.Call<bool>(EN.IS_MODEL_VALID, HashKey(m))) any = true;
            Notify("Police car: ~b~" + PoliceCarChoices[i][0] + (any ? "" : " ~c~(not installed - game police cars are used)"));
        }

        private int PickPoliceCar()
        {
            var valid = new List<int>();
            foreach (string m in _policeVehicles)
            {
                int h = HashKey(m);
                if (Function.Call<bool>(EN.IS_MODEL_VALID, h)) valid.Add(h);
            }
            if (valid.Count > 0) return valid[_rng.Next(valid.Count)];
            return HashKey(PoliceCars[_rng.Next(PoliceCars.Length)]);
        }

        // ------------------------------------------------------------ roles

        private int PedType(Ped p) { return Function.Call<int>(EN.GET_PED_TYPE, p.Handle); }

        private bool IsCop(Ped p) { int t = PedType(p); return t == 6 || t == 27; }   // COP, SWAT

        private bool IsUnitCrew(Ped p)
        {
            foreach (Unit u in _units)
                foreach (Ped c in u.Crew)
                    if (c.Handle == p.Handle) return true;
            return false;
        }

        /// <summary>
        /// Swaps a generic line category for a job-specific one. Greetings, thanks and pain stay
        /// generic; police use police lines for small talk and shouting; medics and firefighters
        /// only use job lines while they're on an emergency call.
        /// </summary>
        private string RoleCat(Ped p, string cat)
        {
            string thief = ThiefRoleCat(p, cat);   // clerks, tellers and victims of thief mode (works with police mode off too)
            if (thief != null) return thief;
            if (!_emEnabled || (cat != "chat" && cat != "fear" && cat != "angry")) return cat;
            int t = PedType(p);
            if (t == 6 || t == 27) return cat == "chat" ? "police_calm" : "police_shout";
            if (cat == "chat" && (t == 20 || t == 21) && IsUnitCrew(p)) return t == 20 ? "medic" : "fire";
            return cat;
        }

        private void UpdateWanted()
        {
            _wanted = Function.Call<int>(EN.GET_PLAYER_WANTED_LEVEL, Function.Call<int>(N.PLAYER_ID));
        }

        /// <summary>No automatic calls during story missions, cutscenes or character switches.</summary>
        private bool AutoBlocked()
        {
            return Function.Call<bool>(EN.GET_MISSION_FLAG)
                || Function.Call<bool>(EN.IS_CUTSCENE_ACTIVE)
                || Function.Call<bool>(EN.IS_PLAYER_SWITCH_IN_PROGRESS);
        }

        // ------------------------------------------------------------ input & incidents

        private bool IsEmergencyKey(Keys key)
        {
            return _emEnabled && (key == _policeKey || key == _ambulanceKey || key == _fireKey);
        }

        private void HandleEmergencyKey(Keys key)
        {
            if (key == _policeKey) CallService(Service.Police);
            else if (key == _ambulanceKey) CallService(Service.Ambulance);
            else CallService(Service.Fire);
        }

        /// <summary>A unit of this service can be sent now (the checks CallService makes, without sending one).</summary>
        private bool CanDispatch(Service s)
        {
            if (!_enabled || !_emEnabled || HasUnit(s) || BusyUnits() >= _emMaxUnits) return false;
            if (s == Service.Police) { UpdateWanted(); if (_wanted > 0) return false; }
            return true;
        }

        /// <summary>The player calls a service (hotkey or menu).</summary>
        private void CallService(Service s, bool speak = true)
        {
            // Emergency units only run while the mod's voices are on (F9 / "All mod voices").
            if (!_enabled) { Notify("Turn ~y~All mod voices (F9)~w~ on first."); return; }
            if (!_emEnabled) { Notify("Police mode is ~r~OFF~w~ (turn it on in the menu)."); return; }
            Ped player = PlayerPed();
            if (!PedExists(player) || player.IsDead) return;

            if (s == Service.Police)
            {
                UpdateWanted();
                if (_wanted > 0) { Notify("~r~You're wanted - the police are already coming for you."); return; }
                Dispatch(Service.Police, player.Position, true, false, speak);
            }
            else if (s == Service.Ambulance)
            {
                Dispatch(Service.Ambulance, player.Position, true, false, speak);
            }
            else
            {
                // Send the fire crew to the nearest fire if there is one, otherwise to the player.
                Vector3 fire;
                bool hasFire = FindFire(player.Position, 60f, out fire);
                Dispatch(Service.Fire, hasFire ? fire : player.Position, true, hasFire, speak);
            }
        }

        /// <summary>Called by the ped scan when a ped near the player has just died.</summary>
        private void OnPedDied(Ped dead)
        {
            if (!_emEnabled || !_emAuto || AutoBlocked()) return;
            Ped player = PlayerPed();
            if (!PedExists(player)) return;
            Vector3 where = dead.Position;
            if (where.DistanceTo(player.Position) > 60f) return;

            TryAutoDispatch(Service.Ambulance, where, false);

            // Mod police are calm responders; don't send them after the player's own victims
            // or while the player is wanted (the game's police handle that).
            int killer = Function.Call<int>(EN.GET_PED_SOURCE_OF_DEATH, dead.Handle);
            bool byPlayer = killer == player.Handle;
            if (!byPlayer && player.IsInVehicle())
            {
                Vehicle v = CarOf(player.Handle, false);
                byPlayer = VehExists(v) && killer == v.Handle;
            }
            if (_wanted == 0 && !byPlayer) TryAutoDispatch(Service.Police, where, false);
        }

        private bool FindFire(Vector3 around, float radius, out Vector3 fire)
        {
            fire = around;
            if (Function.Call<int>(EN.GET_NUMBER_OF_FIRES_IN_RANGE, around.X, around.Y, around.Z, radius) <= 0) return false;
            using (var outPos = new OutputArgument())
            {
                if (!Function.Call<bool>(EN.GET_CLOSEST_FIRE_POS, outPos, around.X, around.Y, around.Z)) return false;
                fire = outPos.GetResult<Vector3>();
                return fire.DistanceTo(around) <= radius;
            }
        }

        private void CheckFires(Ped player, int now)
        {
            if (!_emAuto || now < _nextFireCheck) return;
            _nextFireCheck = now + 2000;
            if (AutoBlocked()) return;
            Vector3 fire;
            if (FindFire(player.Position, 45f, out fire)) TryAutoDispatch(Service.Fire, fire, true);
        }

        private void TryAutoDispatch(Service s, Vector3 where, bool hasFire)
        {
            int now = Game.GameTime;
            int next;
            if (_nextAuto.TryGetValue(s, out next) && now < next) return;
            if (HasUnit(s) || AutoBlocked()) return;
            if (_rng.Next(100) >= _emAutoChance)
            {
                _nextAuto[s] = now + _emCooldownMs / 3;   // skipped this time; try again a bit later
                return;
            }
            _nextAuto[s] = now + _emCooldownMs;
            Dispatch(s, where, false, hasFire);
        }

        private bool HasUnit(Service s)
        {
            foreach (Unit u in _units) if (u.Kind == s && !u.Team) return true;   // the police team doesn't stop a 117 call
            return false;
        }

        // ------------------------------------------------------------ dispatch

        private static readonly string[] PoliceCars = { "police", "police2", "police3" };

        private void Dispatch(Service s, Vector3 target, bool byPlayer, bool hasFire, bool speak = true)
        {
            if (HasUnit(s))
            {
                if (byPlayer) Notify(ServiceLabel(s) + " ~w~is already on the way.");
                return;
            }
            if (BusyUnits() >= _emMaxUnits)
            {
                if (byPlayer) Notify("~r~All emergency units are busy.");
                return;
            }

            var u = new Unit { Kind = s, Target = target, HasFire = hasFire, State = UnitState.Loading, Created = Game.GameTime };
            u.StateSince = u.Created;
            switch (s)
            {
                case Service.Police:
                    u.VehModel = PickPoliceCar();
                    u.PedModels = new[] { HashKey("s_m_y_cop_01"), HashKey(_rng.Next(4) == 0 ? "s_f_y_cop_01" : "s_m_y_cop_01") };
                    break;
                case Service.Ambulance:
                    u.VehModel = HashKey("ambulance");
                    u.PedModels = new[] { HashKey("s_m_m_paramedic_01"), HashKey("s_m_m_paramedic_01") };
                    break;
                default:
                    u.VehModel = HashKey("firetruk");
                    u.PedModels = new[] { HashKey("s_m_y_fireman_01"), HashKey("s_m_y_fireman_01") };
                    break;
            }
            if (!Function.Call<bool>(EN.IS_MODEL_VALID, u.VehModel)) return;
            Function.Call(EN.REQUEST_MODEL, u.VehModel);
            foreach (int m in u.PedModels) Function.Call(EN.REQUEST_MODEL, m);
            _units.Add(u);

            Notify(ServiceLabel(s) + " ~w~unit dispatched.");
            if (byPlayer && speak && _playerSpeaks)
            {
                string cat = s == Service.Police ? "caller_police" : (s == Service.Ambulance ? "caller_ambulance" : "caller_fire");
                if (s == Service.Police && OnDuty) { PlayerLine("police_radio", 4); return; }   // an officer on duty asks for backup
                string pv = System.IO.Path.Combine(System.IO.Path.Combine(_root, "voices"), _playerVoice);
                Say(PlayerPed(), cat, System.IO.Directory.Exists(pv) ? pv : null, true);
            }
        }

        /// <summary>One police car of backup for the officer on duty (any number of them, unlike the 117 unit).</summary>
        /// <summary>Units that count toward MaxUnits: police backup for the officer on duty doesn't.</summary>
        private int BusyUnits()
        {
            int n = 0;
            foreach (Unit x in _units) if (!x.Backup) n++;
            return n;
        }

        private bool DispatchBackup(Vector3 target)
        {
            if (!_enabled) { Notify("Turn ~y~All mod voices (F9)~w~ on first."); return false; }
            if (!_emEnabled) { Notify("Backup needs ~b~Police mode~s~ on (Numpad * > Police & emergency)."); return false; }
            var u = new Unit { Kind = Service.Police, Target = target, State = UnitState.Loading, Created = Game.GameTime, Backup = true };
            u.StateSince = u.Created;
            u.VehModel = PickPoliceCar();
            u.PedModels = new[] { HashKey("s_m_y_cop_01"), HashKey(_rng.Next(4) == 0 ? "s_f_y_cop_01" : "s_m_y_cop_01") };
            if (!Function.Call<bool>(EN.IS_MODEL_VALID, u.VehModel)) return false;
            Function.Call(EN.REQUEST_MODEL, u.VehModel);
            foreach (int m in u.PedModels) Function.Call(EN.REQUEST_MODEL, m);
            _units.Add(u);
            Notify("~b~Backup~s~ unit dispatched.");
            return true;
        }

        private static string ServiceLabel(Service s)
        {
            switch (s)
            {
                case Service.Police: return "~b~Police (117)";
                case Service.Ambulance: return "~r~Ambulance (119)";
                default: return "~o~Fire brigade (118)";
            }
        }

        private static int HashKey(string name) { return Function.Call<int>(EN.GET_HASH_KEY, name); }

        private void Notify(string text)
        {
            try { GTA.UI.Notification.Show(text); }
            catch (Exception ex) { LogError("notification", ex); }
        }

        // ------------------------------------------------------------ per-tick update

        private void UpdateEmergency(Ped player, int now)
        {
            if (!_emEnabled || now < _nextEmUpdate) return;
            _nextEmUpdate = now + 250;
            CheckFires(player, now);
            bool blocked = AutoBlocked();
            UpdatePatrols(player, now, blocked);

            for (int i = _units.Count - 1; i >= 0; i--)
            {
                Unit u = _units[i];
                try
                {
                    // A mission, cutscene or character switch started: send units home.
                    if (blocked && u.State != UnitState.Loading && u.State != UnitState.Leaving)
                    {
                        SetState(u, UnitState.Leaving, now);
                        StartLeaving(u);
                    }
                    if (!StepUnit(u, player, now)) { Release(u); _units.RemoveAt(i); }
                }
                catch (Exception ex)
                {
                    LogError("unit", ex);
                    try { Release(u); } catch (Exception ex2) { LogError("release", ex2); }
                    _units.RemoveAt(i);
                }
            }
        }

        /// <summary>Advances one unit. Returns false when the unit is finished and should be released.</summary>
        private bool StepUnit(Unit u, Ped player, int now)
        {
            if (u.State == UnitState.Loading)
            {
                bool ready = Function.Call<bool>(EN.HAS_MODEL_LOADED, u.VehModel);
                foreach (int m in u.PedModels) ready &= Function.Call<bool>(EN.HAS_MODEL_LOADED, m);
                if (ready) return Spawn(u, now);
                return now - u.Created < 8000;
            }

            Ped driver = u.Crew.Count > 0 ? u.Crew[0] : null;
            if (!VehExists(u.Car) || u.Car.IsDead || !PedExists(driver) || driver.IsDead)
            {
                if (u.Team) TeamLost(u, now);   // its prisoners don't stay in a dead car
                return false;
            }

            if (u.Backup) return StepBackup(u, player, now);

            // The player became wanted: hand mod police over to the game's police AI.
            if (u.Kind == Service.Police && _wanted > 0 && u.State != UnitState.Leaving)
            {
                u.HandOver = true;
                return false;
            }

            // Give up if the player has left the area or the unit has been out too long.
            if (u.State != UnitState.Leaving &&
                (player.Position.DistanceTo(u.Target) > 350f || now - u.Created > 180000))
            {
                SetState(u, UnitState.Leaving, now);
                StartLeaving(u);
            }

            switch (u.State)
            {
                case UnitState.Driving:
                {
                    Vector3 pos = u.Car.Position;
                    float dist = pos.DistanceTo(u.Target);
                    float speed = Function.Call<float>(EN.GET_ENTITY_SPEED, u.Car.Handle);
                    if (u.BailOut || dist < 22f || (dist < 60f && speed < 0.5f && now - u.StateSince > 3000))
                    {
                        SetState(u, UnitState.Exiting, now);
                        Function.Call(EN.SET_VEHICLE_HAS_MUTED_SIRENS, u.Car.Handle, true);   // lights stay on
                        foreach (Ped p in u.Crew)
                            if (PedExists(p) && !p.IsDead) Function.Call(EN.TASK_LEAVE_VEHICLE, p.Handle, u.Car.Handle, 0);
                        return true;
                    }
                    if (now >= u.NextProgressCheck)
                    {
                        if (pos.DistanceTo(u.LastPos) >= 3f) u.Retasks = 0;   // moving fine
                        else if (++u.Retasks > 3) u.BailOut = true;            // stuck for ~30 s: get out and walk
                        else DriveTo(u, driver);                                // stuck: re-issue the drive task
                        u.LastPos = pos;
                        u.NextProgressCheck = now + 8000;
                    }
                    return true;
                }

                case UnitState.Exiting:
                {
                    if (now - u.StateSince < 2500) return true;
                    SetState(u, UnitState.OnScene, now);
                    WalkCrewToScene(u);
                    switch (u.Kind)
                    {
                        case Service.Police: SayLine(driver, "police_radio", 2, true); break;   // "We've arrived at the scene."
                        case Service.Ambulance: SayLine(driver, "medic", 1, true); break;       // "I'm a medic, make way!"
                        default: if (u.HasFire) SayLine(driver, "fire", 1, true); break;       // "Fire! Stand back!"
                    }
                    u.NextLine = now + 6000 + _rng.Next(3000);
                    return true;
                }

                case UnitState.OnScene:
                {
                    int onScene = now - u.StateSince;
                    if (!u.SceneTaskDone && onScene > 6000)
                    {
                        u.SceneTaskDone = true;
                        foreach (Ped p in u.Crew)
                        {
                            if (!PedExists(p) || p.IsDead) continue;
                            if (u.Kind == Service.Fire && u.HasFire)
                            {
                                Function.Call(EN.GIVE_WEAPON_TO_PED, p.Handle, HashKey("WEAPON_FIREEXTINGUISHER"), 2000, false, true);
                                Function.Call(EN.TASK_SHOOT_AT_COORD, p.Handle, u.Target.X, u.Target.Y, u.Target.Z, 8000, FiringPatternFullAuto);
                            }
                            else
                            {
                                string scenario = u.Kind == Service.Police ? "WORLD_HUMAN_COP_IDLES"
                                    : (u.Kind == Service.Ambulance ? "CODE_HUMAN_MEDIC_KNEEL" : "WORLD_HUMAN_STAND_IMPATIENT");
                                Function.Call(EN.TASK_START_SCENARIO_IN_PLACE, p.Handle, scenario, 0, true);
                            }
                        }
                    }
                    if (u.Kind == Service.Fire && !u.FireDone && onScene > 15000)
                    {
                        u.FireDone = true;
                        if (u.HasFire) Function.Call(EN.STOP_FIRE_IN_RANGE, u.Target.X, u.Target.Y, u.Target.Z, 15f);
                        Ped speaker = AliveCrew(u);
                        if (speaker != null) SayLine(speaker, "fire_out", u.HasFire ? 1 : 2, true);   // "The fire is out." / "This place is safe now."
                        u.NextLine = now + 7000;
                    }
                    if (now >= u.NextLine)
                    {
                        u.NextLine = now + 7000 + _rng.Next(4000);
                        Ped speaker = AliveCrew(u);
                        if (speaker != null)
                        {
                            if (u.Kind == Service.Police)
                            {
                                int r = _rng.Next(5);
                                if (r == 0) SayLine(speaker, "police_radio", 3, false);        // "The situation is under control."
                                else if (r == 1) SayLine(speaker, "police_check", 1, false);   // "Show me your ID, please."
                                else Say(speaker, "police_calm", null, false, 5000);
                            }
                            else if (u.Kind == Service.Ambulance) Say(speaker, "medic", null, false, 5000);
                            else if (u.FireDone || !u.HasFire) Say(speaker, "fire_out", null, false, 5000);
                            else Say(speaker, "fire", null, false, 5000);
                        }
                    }
                    int stay = u.Kind == Service.Police ? 35000 : 40000;
                    if (onScene > stay)
                    {
                        SetState(u, UnitState.Leaving, now);
                        StartLeaving(u);
                    }
                    return true;
                }

                case UnitState.Leaving:
                {
                    bool allIn = true;
                    foreach (Ped p in u.Crew)
                        if (PedExists(p) && !p.IsDead && !Function.Call<bool>(EN.IS_PED_IN_VEHICLE, p.Handle, u.Car.Handle, false)) allIn = false;
                    if (allIn || now - u.StateSince > 25000)
                    {
                        if (Function.Call<bool>(EN.IS_PED_IN_VEHICLE, driver.Handle, u.Car.Handle, false))
                            Function.Call(EN.TASK_VEHICLE_DRIVE_WANDER, driver.Handle, u.Car.Handle, 18f, DriveStyleNormal);
                        return false;   // release: the game takes the unit over and cleans it up later
                    }
                    return true;
                }
            }
            return true;
        }

        private static void SetState(Unit u, UnitState s, int now) { u.State = s; u.StateSince = now; }

        private Ped AliveCrew(Unit u)
        {
            var alive = new List<Ped>();
            foreach (Ped p in u.Crew) if (PedExists(p) && !p.IsDead) alive.Add(p);
            return alive.Count == 0 ? null : alive[_rng.Next(alive.Count)];
        }

        /// <summary>Walks the crew (with path-finding) to spots around the incident, on the side the car came from.</summary>
        private void WalkCrewToScene(Unit u)
        {
            Vector3 dir = u.Car.Position - u.Target;   // from the incident towards the car
            dir.Z = 0f;
            if (dir.Length() < 1f) dir = new Vector3(1f, 0f, 0f);
            dir.Normalize();
            var side = new Vector3(-dir.Y, dir.X, 0f);
            // Firefighters stay ~4 m back so they don't walk into the flames; medics kneel by the victim.
            float back = u.Kind == Service.Fire ? 4f : (u.Kind == Service.Ambulance ? 1.2f : 3f);
            float spread = u.Kind == Service.Ambulance ? 0.9f : 1.5f;
            for (int i = 0; i < u.Crew.Count; i++)
            {
                Ped p = u.Crew[i];
                if (!PedExists(p) || p.IsDead) continue;
                Vector3 dest = u.Target + dir * back + side * (i == 0 ? spread : -spread);
                Function.Call(EN.TASK_FOLLOW_NAV_MESH_TO_COORD, p.Handle, dest.X, dest.Y, dest.Z, 2.0f, 20000, 1.5f, 0, 0f);
            }
        }

        private bool Spawn(Unit u, int now)
        {
            Vector3 pos; float heading;
            if (!FindSpawn(u.Target, out pos, out heading)) { ReleaseModels(u); return false; }

            u.Car = Function.Call<Vehicle>(EN.CREATE_VEHICLE, u.VehModel, pos.X, pos.Y, pos.Z, heading, false, false, false);
            if (!VehExists(u.Car)) { ReleaseModels(u); return false; }
            Function.Call(EN.SET_VEHICLE_ON_GROUND_PROPERLY, u.Car.Handle, 5f);
            Function.Call(EN.SET_VEHICLE_SIREN, u.Car.Handle, true);
            if (u.Kind == Service.Police) ApplyPolicePlate(u.Car);

            int pedType = u.Kind == Service.Police ? 6 : (u.Kind == Service.Ambulance ? 20 : 21);
            for (int i = 0; i < u.PedModels.Length; i++)
            {
                int seat = i == 0 ? -1 : i - 1;   // driver, then front passenger
                Ped p = Function.Call<Ped>(EN.CREATE_PED_INSIDE_VEHICLE, u.Car.Handle, pedType, u.PedModels[i], seat, false, false);
                if (!PedExists(p)) continue;
                Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, p.Handle, true);
                if (u.Backup)
                {
                    Function.Call(EN.GIVE_WEAPON_TO_PED, p.Handle, HashKey("WEAPON_CARBINERIFLE"), 400, false, true);
                    Function.Call(PM.SET_PED_ARMOUR, p.Handle, 100);
                    Function.Call(PM.SET_PED_RELATIONSHIP_GROUP_HASH, p.Handle, CopGroup);
                    Function.Call(PM.SET_PED_COMBAT_ABILITY, p.Handle, 2);
                }
                if (u.Kind == Service.Fire)   // fire-proof suits
                    Function.Call(EN.SET_ENTITY_PROOFS, p.Handle, false, true, false, false, false, false, false, false);
                u.Crew.Add(p);
            }
            ReleaseModels(u);
            if (u.Crew.Count == 0) return false;

            Function.Call(EN.SET_DRIVER_ABILITY, u.Crew[0].Handle, 1.0f);
            if (u.Backup) Function.Call(TC.SET_DRIVER_AGGRESSIVENESS, u.Crew[0].Handle, 0.8f);
            u.Blip = Function.Call<int>(EN.ADD_BLIP_FOR_ENTITY, u.Car.Handle);
            if (u.Blip != 0)
                Function.Call(EN.SET_BLIP_COLOUR, u.Blip, u.Kind == Service.Police ? 3 : (u.Kind == Service.Ambulance ? 1 : 17));

            SetState(u, UnitState.Driving, now);
            u.LastPos = pos;
            u.NextProgressCheck = now + 8000;
            DriveTo(u, u.Crew[0]);
            return true;
        }

        /// <summary>Finds a road node 130-190 m from the target to spawn the unit on.</summary>
        private bool FindSpawn(Vector3 target, out Vector3 pos, out float heading)
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                double a = _rng.NextDouble() * Math.PI * 2;
                float d = 130f + (float)_rng.NextDouble() * 60f;
                float x = target.X + (float)Math.Cos(a) * d, y = target.Y + (float)Math.Sin(a) * d;
                using (var outPos = new OutputArgument())
                using (var outHeading = new OutputArgument())
                {
                    if (!Function.Call<bool>(EN.GET_CLOSEST_VEHICLE_NODE_WITH_HEADING, x, y, target.Z, outPos, outHeading, 1, 3.0f, 0))
                        continue;
                    Vector3 p = outPos.GetResult<Vector3>();
                    float dist = p.DistanceTo(target);
                    if (dist < 70f || dist > 260f) continue;
                    pos = p;
                    heading = outHeading.GetResult<float>();
                    return true;
                }
            }
            pos = default(Vector3);
            heading = 0f;
            return false;
        }

        private void DriveTo(Unit u, Ped driver)
        {
            Function.Call(EN.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE, driver.Handle, u.Car.Handle,
                u.Target.X, u.Target.Y, u.Target.Z, u.Backup ? 45f : 30f, DriveStyleEmergency, 15f);   // backup and the team catch up fast
        }

        private void StartLeaving(Unit u)
        {
            if (!VehExists(u.Car)) return;
            Function.Call(EN.SET_VEHICLE_SIREN, u.Car.Handle, false);
            for (int i = 0; i < u.Crew.Count; i++)
            {
                Ped p = u.Crew[i];
                if (!PedExists(p) || p.IsDead) continue;
                if (Function.Call<bool>(EN.IS_PED_IN_VEHICLE, p.Handle, u.Car.Handle, false)) continue;
                int seat = i == 0 ? -1 : i - 1;
                Function.Call(EN.TASK_ENTER_VEHICLE, p.Handle, u.Car.Handle, 20000, seat, 1.5f, 1, 0);
            }
        }

        /// <summary>Plays a specific line (1-based index within its category).</summary>
        private void SayLine(Ped ped, string category, int index, bool force)
        {
            List<Phrase> list;
            if (!_phrases.TryGetValue(category, out list) || list.Count == 0) return;
            if (index < 1 || index > list.Count) { Say(ped, category, null, force, 5000); return; }
            SayPhrase(ped, list[index - 1], null, force, 5000);
        }

        // ------------------------------------------------------------ cleanup

        private void ReleaseModels(Unit u)
        {
            Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, u.VehModel);
            if (u.PedModels != null)
                foreach (int m in u.PedModels) Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, m);
        }

        /// <summary>Hands the unit's car and crew back to the game, which removes them when out of sight.</summary>
        private void Release(Unit u)
        {
            if (u.State == UnitState.Loading) ReleaseModels(u);
            if (u.Blip != 0 && Function.Call<bool>(EN.DOES_BLIP_EXIST, u.Blip)) WithHandle(EN.REMOVE_BLIP, u.Blip);
            u.Blip = 0;
            foreach (Ped p in u.Crew)
            {
                if (!PedExists(p)) continue;
                Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, p.Handle, false);
                if (u.Kind == Service.Fire)
                    Function.Call(EN.SET_ENTITY_PROOFS, p.Handle, false, false, false, false, false, false, false, false);
                if (u.HandOver) Function.Call(EN.CLEAR_PED_TASKS, p.Handle);   // let the game's police AI take over
                else Function.Call(EN.SET_PED_KEEP_TASK, p.Handle, true);
                WithHandle(EN.SET_PED_AS_NO_LONGER_NEEDED, p.Handle);
            }
            if (VehExists(u.Car))
            {
                Function.Call(EN.SET_VEHICLE_SIREN, u.Car.Handle, false);
                Function.Call(EN.SET_VEHICLE_HAS_MUTED_SIRENS, u.Car.Handle, false);
                WithHandle(EN.SET_VEHICLE_AS_NO_LONGER_NEEDED, u.Car.Handle);
            }
            u.Crew.Clear();
            u.Car = null;
        }

        /// <summary>Mod switched off (F9): send every unit on its way and hand it back to the game.</summary>
        private void DismissAllUnits()
        {
            DismissPatrols();
            foreach (Unit u in _units)
            {
                try
                {
                    Ped driver = u.Crew.Count > 0 ? u.Crew[0] : null;
                    if (VehExists(u.Car) && PedExists(driver) && !driver.IsDead &&
                        Function.Call<bool>(EN.IS_PED_IN_VEHICLE, driver.Handle, u.Car.Handle, false))
                        Function.Call(EN.TASK_VEHICLE_DRIVE_WANDER, driver.Handle, u.Car.Handle, 18f, DriveStyleNormal);
                    Release(u);
                }
                catch (Exception ex) { LogError("dismiss", ex); }
            }
            _units.Clear();
        }

        /// <summary>Script reload/abort: hand everything back without new tasks.</summary>
        private void ReleaseAllUnits()
        {
            DismissPatrols();
            foreach (Unit u in _units)
            {
                try { Release(u); } catch (Exception ex) { LogError("release", ex); }
            }
            _units.Clear();
        }

        /// <summary>Calls a native whose only argument is a pointer to a handle (Entity*, Blip*).</summary>
        private void WithHandle(Hash native, int handle)
        {
            if (_handleBuf == IntPtr.Zero || handle == 0) return;
            Marshal.WriteInt64(_handleBuf, (long)(uint)handle);
            Function.Call(native, _handleBuf);
        }
    }
}
