// KhmerVoice - heists planned at the hideout (thief menu > Heist). Three lock-up garages (multiplayer property
// exteriors no story script uses) get a planning table when the player comes near. At the table (E) the player picks:
//  - the target: a Fleeca branch with the crew, an armoured truck on its way between two banks, a spree of three shops,
//    or a run on four ATMs;
//  - quiet (hacker or drill, fewer stars, slower) or loud (thermal charges, quick, the alarm at once);
//  - the crew (the thief crew: driver, gunman, hacker), the getaway car, body armour and masks, and the time of day.
// Start: the time moves on, the getaway car waits (the hired driver at the wheel), the GPS shows the target. The loot is
// only safe back at the hideout, where it is split: the boss's cut, the crew's cuts, and the player's share.
// Every exit path (death, arrest, a story mission, a switch, the script stopping) puts the camera, the controls,
// the mask and everything the heist created back.
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;

namespace KhmerVoice
{
    /// <summary>Natives of the heists (every hash checked against ScriptHookVDotNet Enhanced's Hash enum).</summary>
    internal static class THS
    {
        public const Hash ADD_TO_CLOCK_TIME = (Hash)0xD716F30D8C8980E2;
        public const Hash GET_CLOCK_MINUTES = (Hash)0x13D2B8ADD79640F2;
        public const Hash SET_ENTITY_INVINCIBLE = (Hash)0x3882114BDE571AD4;
        public const Hash CREATE_CAM_WITH_PARAMS = (Hash)0xB51194800B257161;
        public const Hash SET_CAM_ACTIVE = (Hash)0x026FB97D0A425F84;
        public const Hash RENDER_SCRIPT_CAMS = (Hash)0x07E5B515DB0636FC;
        public const Hash DESTROY_CAM = (Hash)0x865908C81A2C22E9;
        public const Hash SET_PLAYER_CONTROL = (Hash)0x8D32347D6D4C40A2;
        public const Hash DRAW_MARKER = (Hash)0x28477EC23D892089;
        public const Hash IS_VEHICLE_TYRE_BURST = (Hash)0xBA291848A0815CA9;
        public const Hash HAS_ENTITY_BEEN_DAMAGED_BY_ENTITY = (Hash)0xC86D67D52A707CF8;
        public const Hash SET_VEHICLE_DROPS_MONEY_WHEN_BLOWN_UP = (Hash)0x068F64F2470F9656;
        public const Hash ADD_EXPLOSION = (Hash)0xE3AD2BDBAEE269AC;
        public const Hash GET_VEHICLE_DOOR_ANGLE_RATIO = (Hash)0xFE3F9C29F7B32BD5;
        public const Hash SET_VEHICLE_HAS_BEEN_OWNED_BY_PLAYER = (Hash)0x2B5F9D2AF1F1722D;
        public const Hash GET_VEHICLE_MODEL_NUMBER_OF_SEATS = (Hash)0x2AD93716F184EDA4;
        public const Hash SET_PED_PROP_INDEX = (Hash)0x93376B65A266EB5F;
        public const Hash GET_PED_PROP_INDEX = (Hash)0x898CC20EA75BACD8;
        public const Hash GET_PED_PROP_TEXTURE_INDEX = (Hash)0xE131A28626F81AB2;
        public const Hash CLEAR_PED_PROP = (Hash)0x0943E5B8E078E76E;
        public const Hash GET_NUMBER_OF_PED_PROP_DRAWABLE_VARIATIONS = (Hash)0x5FAF9754E789FB47;
        public const Hash TASK_FOLLOW_NAV_MESH_TO_COORD = (Hash)0x15D3A79D4E44B913;
        public const Hash GET_ENTITY_MODEL = (Hash)0x9F47B058362C84B5;
        public const Hash IS_EXPLOSION_IN_SPHERE = (Hash)0xAB0F816885B0E483;
    }

    internal enum HeistTarget { Fleeca, Truck, Spree, AtmRun }
    internal enum HeistStage { Travel, OnSite, Escape }

    /// <summary>A heist in progress.</summary>
    internal sealed class HeistState
    {
        public HeistTarget Kind;
        public int Index;                 // the bank (Fleeca) or the route (truck)
        public bool Loud, Masks;
        public HeistStage Stage;
        public int Hideout, Since, ChainStart, Done, Count;
        public int[] Chain;               // shops or ATMs
        public Vector3 Drop;
        public Vehicle Car;               // the getaway car (when there's no driver it just waits at the hideout)
        public int CarBlip;
        public bool MaskOn; public int SavedProp = -1, SavedTex;
        // the armoured truck
        public Vehicle Truck; public Ped Guard1, Guard2;
        public int TruckBlip, TruckModel, GuardModel, AmbushAt, StoppedSince, RadioAt, DoorsStep, DoorsUntil, Bags, Charge, NearSince;
        public bool TruckLoading, Ambush, TruckDoorsOpen, GuardsOut, HackerOnDoors;
        public Vector3 TruckFrom, TruckTo, TruckSpawn;
    }

    public partial class KhmerVoiceScript
    {
        // the planning tables: in front of the game's own exit point of multiplayer garages (x, y, z, heading out).
        // (Not 4531 Dry Dock St: the story's final heist drives right past it.)
        private static readonly ThSpot[] Hideouts =
        {
            new ThSpot(725.9998f, -1192.6427f, 23.2782f, 180.131f, "Unit 124 Popular St, La Mesa"),
            new ThSpot(2465.8596f, 1589.9851f, 31.7204f, 270.418f, "1920 Senora Way, Senora Desert"),
            new ThSpot(2552.881f, 4671.039f, 32.954f, 26.0471f, "1932 Grapeseed Ave, Grapeseed"),
        };

        // a third pile of cash just inside each vault door (ThBanks order), used by heists only
        private static readonly Vector3[] ThirdCash =
        {
            new Vector3(150.23f, -1045.40f, 28.35f), new Vector3(314.49f, -283.65f, 53.14f), new Vector3(-350.57f, -54.45f, 48.01f),
            new Vector3(-1209.10f, -333.59f, 36.76f), new Vector3(-2958.35f, 484.69f, 14.68f), new Vector3(1173.23f, 2711.02f, 37.07f),
        };

        // armoured truck routes: from a Fleeca to another bank (snapped to the road at run time)
        private static readonly string[] TruckRouteNames = { "Legion Square > Pacific Standard", "Burton > Rockford Hills", "Great Ocean > Rockford Hills", "Route 68 > Paleto Bay" };
        private static readonly Vector3[][] TruckRoutes =
        {
            new[] { new Vector3(150.91f, -1036.35f, 29.34f), new Vector3(230.23f, 214.44f, 105.55f) },
            new[] { new Vector3(-350.16f, -45.85f, 49.04f), new Vector3(-1214.90f, -327.02f, 37.67f) },
            new[] { new Vector3(-2966.91f, 483.15f, 15.69f), new Vector3(-1214.90f, -327.02f, 37.67f) },
            new[] { new Vector3(1175.22f, 2702.15f, 38.17f), new Vector3(-111.82f, 6461.80f, 31.64f) },
        };
        // where the game's own security-van event happens (the heist truck keeps away from them)
        private static readonly Vector3[] SecurityVanEvents =
        {
            new Vector3(-331.84f, -1461.04f, 30.15f), new Vector3(-588.51f, -866.96f, 25.33f), new Vector3(-395.69f, 6056.97f, 30.5f),
            new Vector3(-595.78f, -1094.09f, 21.18f), new Vector3(-1042.77f, -1049.3f, 1.08f), new Vector3(-595.56f, -667.73f, 31.05f),
            new Vector3(3018.38f, 3634.02f, 70.41f), new Vector3(-2815.66f, 2208.17f, 27.84f), new Vector3(856.77f, -2067.85f, 29.07f),
            new Vector3(805.19f, -703.13f, 28.16f),
        };

        // (never prop_laptop_01a: the game starts its laptop_trigger script on that model)
        private static readonly string[] TableProps = { "p_blueprints_01_s", "prop_tool_bluepnt", "p_tourist_map_01_s", "p_a4_sheets_s", "hei_prop_hst_laptop", "prop_cs_walkie_talkie", "prop_anim_cash_pile_01" };
        private static readonly float[][] TablePropAt =
        {
            new[] { -0.25f, 0.00f }, new[] { 0.45f, -0.10f }, new[] { 0.10f, 0.15f }, new[] { -0.55f, -0.15f }, new[] { 0.00f, 0.25f }, new[] { 0.60f, 0.20f }, new[] { -0.60f, 0.15f },
        };
        private static readonly string[] HeistCars = { "Own car", "sultan", "granger", "kuruma2" };
        private static readonly int[] HeistCarPrices = { 0, 1000, 1500, 9000 };
        private static readonly string[] HeistTimes = { "Now", "Tonight 23:00", "Before dawn 04:00", "Tomorrow 09:00" };
        private static readonly int[] HeistTimeHours = { -1, 23, 4, 9 };

        // ---- settings ([Heist]) ----
        private bool _heistOn = true;
        private int _bossCut = 10, _heistCooldownMin = 20, _heistFailMin = 10;

        // ---- the hideout and its table ----
        private int _hoNear = -1, _hoTable, _hoChair, _hoBlip;
        private readonly List<int> _hoProps = new List<int>();
        private readonly int[] _hoBlips = new int[3];
        private bool _hoLoading;

        // ---- the planning screen ----
        private bool _hpOpen;
        private List<MenuItem> _hp;
        private int _hpIndex, _hpTop, _hpCam;
        private int _planTarget, _planCar = 1, _planTime;
        private bool _planLoud, _planArmour, _planMasks = true;

        // ---- the heist ----
        private HeistState _hs;
        private bool _hsClosing, _heistInvited;
        private int _heistReadyAt;
        private readonly Dictionary<string, int> _heistTargetUntil = new Dictionary<string, int>();
        private int _vaultFuseAt, _vaultHackEnd;
        private Vector3 _vaultChargeAt;

        private void LoadHeistSettings(ScriptSettings s)
        {
            _heistOn = s.GetValue("Heist", "Enabled", _heistOn);
            _bossCut = Math.Max(0, Math.Min(50, s.GetValue("Heist", "BossCut", _bossCut)));
            _heistCooldownMin = Math.Max(0, Math.Min(240, s.GetValue("Heist", "CooldownMinutes", _heistCooldownMin)));
            _heistFailMin = Math.Max(0, Math.Min(240, s.GetValue("Heist", "FailCooldownMinutes", _heistFailMin)));
        }

        private bool HeistHoldsLoot() { return _hs != null; }

        // ------------------------------------------------------------ the thief menu's Heist section

        private void AddHeistMenu(List<MenuItem> m)
        {
            if (!_heistOn) return;
            m.Add(Head("Heist"));
            if (_hs == null)
            {
                m.Add(Act("Hideout (GPS)", RouteToHideout, () => { int i = NearestHideout(PlayerPed().Position); return i < 0 ? "" : Hideouts[i].Name.Split(',')[0]; }));
                m.Add(Act("Plan a heist", () => { if (!AtTable(PlayerPed())) Notify("Go to the ~o~hideout~s~ and stand at the planning table."); else OpenHeistPlan(); },
                    () => Game.GameTime < _heistReadyAt ? "~c~ready in " + ((_heistReadyAt - Game.GameTime) / 60000 + 1) + " min" : ""));
            }
            else
            {
                m.Add(Act("Heist status", () => Notify(HeistStatusText()), () => HeistTargetName(_hs.Kind, _hs.Index)));
                m.Add(Act("Call off the heist", () => { HeistFail("~o~Heist called off.", true); }));
            }
        }

        private void RouteToHideout()
        {
            int i = NearestHideout(PlayerPed().Position);
            if (i < 0) return;
            RouteBlip(ref _hoBlip, HideoutTable(i), 1, 40);
            Notify("~o~GPS~s~ to the hideout: " + Hideouts[i].Name + ".");
        }

        private static int NearestHideout(Vector3 at)
        {
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < Hideouts.Length; i++) { float d = Hideouts[i].Pos.DistanceTo(at); if (d < bd) { bd = d; best = i; } }
            return best;
        }

        /// <summary>Where the crew's getaway runs to (ThiefCrew): the drop during a heist, else the nearest hideout.</summary>
        private Vector3 HideoutPos()
        {
            if (_hs != null) return _hs.Drop;
            int i = NearestHideout(PlayerPed().Position);
            return i < 0 ? Vector3.Zero : HideoutTable(i);
        }

        private static Vector3 Fwd(float h) { double r = h * Math.PI / 180.0; return new Vector3((float)-Math.Sin(r), (float)Math.Cos(r), 0f); }
        private static Vector3 Right(float h) { double r = h * Math.PI / 180.0; return new Vector3((float)Math.Cos(r), (float)Math.Sin(r), 0f); }
        private static Vector3 HideoutTable(int i) { return Hideouts[i].Pos + Fwd(Hideouts[i].Heading) * 4f; }
        private static Vector3 HideoutStand(int i) { return HideoutTable(i) - Fwd(Hideouts[i].Heading) * 1.0f; }

        private bool AtTable(Ped p)
        {
            return _hoNear >= 0 && _hoTable != 0 && p.Position.DistanceTo(HideoutStand(_hoNear)) < 1.8f && Function.Call<bool>(PM.IS_PED_ON_FOOT, p.Handle);
        }

        private string HeistTargetName(HeistTarget k, int i)
        {
            switch (k)
            {
                case HeistTarget.Fleeca: return "Fleeca, " + ThBanks[i].Name.Split(',')[ThBanks[i].Name.Contains(",") ? 1 : 0].Trim();
                case HeistTarget.Truck: return "Truck: " + TruckRouteNames[i];
                case HeistTarget.Spree: return "Shop spree (3 shops)";
                default: return "ATM run (4 ATMs)";
            }
        }

        private string HeistStatusText()
        {
            if (_hs == null) return "No heist.";
            string stage = _hs.Stage == HeistStage.Travel ? "on the way" : _hs.Stage == HeistStage.OnSite ? "at the target" : "take the money to the hideout";
            return "~o~" + HeistTargetName(_hs.Kind, _hs.Index) + "~s~: " + stage + ". In the bag: " + MoneyText(_loot) + ".";
        }

        // ------------------------------------------------------------ the hideouts (every 200 ms)

        private void HeistHideoutTick(int now, Ped p)
        {
            if (!_heistOn) return;
            // blips while thief mode is on
            for (int i = 0; i < Hideouts.Length; i++)
                if (_hoBlips[i] == 0)
                {
                    Vector3 t = HideoutTable(i);
                    _hoBlips[i] = Function.Call<int>(TH.ADD_BLIP_FOR_COORD, t.X, t.Y, t.Z);
                    Function.Call(TH.SET_BLIP_SPRITE, _hoBlips[i], 40);
                    Function.Call(EN.SET_BLIP_COLOUR, _hoBlips[i], 47);
                    Function.Call(TH.SET_BLIP_AS_SHORT_RANGE, _hoBlips[i], true);
                }
            // the boss invites the player once they've done a couple of jobs
            if (!_heistInvited && _thJobs >= 2 && _hs == null && _job == ThiefJob.None && Wanted() == 0)
            {
                _heistInvited = true;
                BossLine(18, "Come to the hideout. We'll plan something big.");
                Notify("~o~Boss:~s~ come to a ~o~hideout~s~ (garage on the map) to plan a heist. Thief menu > Heist > Hideout (GPS).");
            }
            int near = NearestHideout(p.Position);
            float d = near < 0 ? float.MaxValue : HideoutTable(near).DistanceTo(p.Position);
            if (_hoNear >= 0 && (near != _hoNear || d > 220f)) RemoveTable();
            if (_hoNear < 0 && near >= 0 && d < 120f)
            {
                Vector3 t = HideoutTable(near);
                if (d < 60f || !Function.Call<bool>(TH.IS_SPHERE_VISIBLE, t.X, t.Y, t.Z, 3f)) BuildTable(near, now);
            }
            if (_hoLoading) BuildTable(_hoNear, now);
            if (_hoBlip != 0 && _hoNear >= 0 && d < 10f) RemoveBlip(ref _hoBlip);
        }

        private int _hoLoadSince;

        /// <summary>Creates the table and what lies on it (models load over a few ticks; gives up after 5 s).</summary>
        private void BuildTable(int i, int now)
        {
            if (!_hoLoading) { _hoLoading = true; _hoNear = i; _hoLoadSince = now; }
            var models = new List<string> { "prop_protest_table_01", "prop_chair_08" };
            models.AddRange(TableProps);
            bool ready = true;
            foreach (string m in models)
            {
                int h = HashKey(m);
                if (!Function.Call<bool>(TH.IS_MODEL_IN_CDIMAGE, h)) continue;
                Function.Call(EN.REQUEST_MODEL, h);
                if (!Function.Call<bool>(EN.HAS_MODEL_LOADED, h)) ready = false;
            }
            if (!ready && now - _hoLoadSince < 5000) return;
            _hoLoading = false;
            float hd = Hideouts[i].Heading;
            Vector3 t = HideoutTable(i);
            var gz = new OutputArgument();
            if (Function.Call<bool>(TS.GET_GROUND_Z_FOR_3D_COORD, t.X, t.Y, t.Z + 2f, gz, false, false)) t.Z = gz.GetResult<float>();
            _hoTable = PlaceProp("prop_protest_table_01", t, hd);
            if (_hoTable == 0) { _hoNear = -1; return; }
            for (int k = 0; k < TableProps.Length; k++)
            {
                Vector3 at = Function.Call<Vector3>(TS.GET_OFFSET_FROM_ENTITY_IN_WORLD_COORDS, _hoTable, TablePropAt[k][0], TablePropAt[k][1], 0.73f);
                int o = PlaceProp(TableProps[k], at, k == 4 ? hd + 180f : hd);
                if (o != 0) _hoProps.Add(o);
            }
            Vector3 chair = t + Fwd(hd) * 1.0f;
            _hoChair = PlaceProp("prop_chair_08", chair, hd + 180f);
            if (_hoChair != 0) Function.Call(TS.SET_ENTITY_COLLISION, _hoChair, false, false);
            foreach (string m in models) Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, HashKey(m));
        }

        private int PlaceProp(string model, Vector3 at, float heading)
        {
            int h = HashKey(model);
            if (!Function.Call<bool>(TH.IS_MODEL_IN_CDIMAGE, h) || !Function.Call<bool>(EN.HAS_MODEL_LOADED, h)) return 0;
            int o = Function.Call<int>(TS.CREATE_OBJECT, h, at.X, at.Y, at.Z, false, false, false);
            if (o == 0) return 0;
            Function.Call(TH.SET_ENTITY_HEADING, o, heading);
            Function.Call(TH.FREEZE_ENTITY_POSITION, o, true);
            Function.Call(THS.SET_ENTITY_INVINCIBLE, o, true, false);
            return o;
        }

        private void RemoveTable()
        {
            if (_hpOpen) CloseHeistPlan();
            DeleteObject(ref _hoTable);
            DeleteObject(ref _hoChair);
            for (int i = 0; i < _hoProps.Count; i++) { int o = _hoProps[i]; DeleteObject(ref o); }
            _hoProps.Clear();
            _hoNear = -1;
            _hoLoading = false;
        }

        private void RemoveHideouts()
        {
            RemoveTable();
            for (int i = 0; i < _hoBlips.Length; i++) RemoveBlip(ref _hoBlips[i]);
            RemoveBlip(ref _hoBlip);
        }

        /// <summary>Every frame: the marker and the E prompt at the table.</summary>
        private bool TableFrame(Ped p)
        {
            if (_hoNear < 0 || _hoTable == 0 || _hs != null || _hpOpen) return false;
            Vector3 s = HideoutStand(_hoNear);
            if (p.Position.DistanceTo(s) > 12f) return false;
            Function.Call(THS.DRAW_MARKER, 1, s.X, s.Y, s.Z - 0.98f, 0f, 0f, 0f, 0f, 0f, 0f, 0.8f, 0.8f, 0.4f, 240, 200, 80, 120, false, false, 2, false, null, null, false);
            if (!AtTable(p) || Function.Call<float>(TH.GET_ENTITY_SPEED, p.Handle) > 1.5f) return false;
            HelpText("Press ~INPUT_CONTEXT~ to plan a heist");
            if (PressedE()) OpenHeistPlan();
            return true;
        }

        // ------------------------------------------------------------ the planning screen

        private void OpenHeistPlan()
        {
            if (_hs != null) return;
            if (Wanted() > 0) { Notify("Lose the police first."); return; }
            if (_job != ThiefJob.None) { Notify("Finish or quit the job you have first."); return; }
            if (Game.GameTime < _heistReadyAt) { Notify("~o~Lie low a bit.~s~ The next heist can be planned in " + ((_heistReadyAt - Game.GameTime) / 60000 + 1) + " min."); return; }
            Ped p = PlayerPed();
            _menuOpen = false; _pmOpen = false; _tmOpen = false;
            float hd = Hideouts[_hoNear].Heading;
            Function.Call(TH.SET_ENTITY_HEADING, p.Handle, hd);
            Function.Call(THS.SET_PLAYER_CONTROL, PlayerIdTh(), false, 0);
            Vector3 t = HideoutTable(_hoNear);
            Vector3 c = t - Fwd(hd) * 0.9f + new Vector3(0, 0, 2.4f);
            _hpCam = Function.Call<int>(THS.CREATE_CAM_WITH_PARAMS, "DEFAULT_SCRIPTED_CAMERA", c.X, c.Y, c.Z, -65f, 0f, hd, 50f, false, 2);
            if (_hpCam != 0)
            {
                Function.Call(THS.SET_CAM_ACTIVE, _hpCam, true);
                Function.Call(THS.RENDER_SCRIPT_CAMS, true, true, 700, true, false, 0);
            }
            if (_planTarget >= PlanTargetCount()) _planTarget = 0;
            _hp = BuildHeistPlan();
            _hpIndex = 0; _hpTop = 0;
            if (_hp[_hpIndex].Header) HpMove(1);
            _hpOpen = true;
            BossLine(18, "Come to the hideout. We'll plan something big.");
        }

        private void CloseHeistPlan()
        {
            if (!_hpOpen && _hpCam == 0) return;
            _hpOpen = false;
            if (_hpCam != 0)
            {
                Function.Call(THS.RENDER_SCRIPT_CAMS, false, true, 700, true, false, 0);
                Function.Call(THS.DESTROY_CAM, _hpCam, false);
                _hpCam = 0;
            }
            Function.Call(THS.SET_PLAYER_CONTROL, PlayerIdTh(), true, 0);
        }

        /// <summary>The script is stopping: camera and controls back at once.</summary>
        private void CloseHeistPlanNow()
        {
            _hpOpen = false;
            if (_hpCam != 0)
            {
                Function.Call(THS.RENDER_SCRIPT_CAMS, false, false, 0, true, false, 0);
                Function.Call(THS.DESTROY_CAM, _hpCam, false);
                _hpCam = 0;
                Function.Call(THS.SET_PLAYER_CONTROL, PlayerIdTh(), true, 0);
            }
        }

        private bool HandleHeistMenuKey(KeyEventArgs e)
        {
            if (!_hpOpen) return false;
            switch (e.KeyCode)
            {
                case Keys.Up: HpMove(-1); return true;
                case Keys.Down: HpMove(1); return true;
                case Keys.Left: HpRun(-1); return true;
                case Keys.Right: HpRun(1); return true;
                case Keys.Enter: HpRun(0); return true;
                case Keys.Back: CloseHeistPlan(); return true;
            }
            // the other menu keys do nothing while planning
            return e.KeyCode == _menuKey || e.KeyCode == _thiefMenuKey || e.KeyCode == _policeMenuKey;
        }

        private void HpMove(int dir)
        {
            for (int i = 0; i < _hp.Count; i++)
            {
                _hpIndex = (_hpIndex + dir + _hp.Count) % _hp.Count;
                if (!_hp[_hpIndex].Header) return;
            }
        }

        private void HpRun(int dir)
        {
            MenuItem item = _hp[_hpIndex];
            if (item.Header || item.Run == null) return;
            string label = item.Label;
            try { item.Run(dir); }
            catch (Exception ex) { LogError("heist-plan:" + label, ex); }
            if (!_hpOpen) return;
            _hp = BuildHeistPlan();
            int same = _hp.FindIndex(x => x.Label == label);
            _hpIndex = same >= 0 ? same : Math.Min(_hpIndex, _hp.Count - 1);
            if (_hp[_hpIndex].Header) HpMove(1);
        }

        private void DrawHeistPlan()
        {
            if (Wanted() > 0 || PlayerPed().IsDead || !_thief) { CloseHeistPlan(); return; }
            DrawMenuList(_hp, ref _hpIndex, ref _hpTop, "Heist plan  ~c~" + (_hoNear >= 0 ? Hideouts[_hoNear].Name.Split(',')[0] : ""), 110, 20, 20);
        }

        private int PlanTargetCount() { return ThBanks.Length + TruckRoutes.Length + 2; }

        private void PlanTarget(out HeistTarget kind, out int index)
        {
            int t = _planTarget;
            if (t < ThBanks.Length) { kind = HeistTarget.Fleeca; index = t; return; }
            t -= ThBanks.Length;
            if (t < TruckRoutes.Length) { kind = HeistTarget.Truck; index = t; return; }
            t -= TruckRoutes.Length;
            kind = t == 0 ? HeistTarget.Spree : HeistTarget.AtmRun;
            index = 0;
        }

        private string TargetKey(HeistTarget k, int i) { return k + ":" + i; }

        private List<MenuItem> BuildHeistPlan()
        {
            var m = new List<MenuItem>();
            HeistTarget kind; int index;
            PlanTarget(out kind, out index);
            m.Add(Head("Target"));
            m.Add(new MenuItem { Label = "Target", Value = () => { HeistTarget k; int i; PlanTarget(out k, out i); int until; bool hot = _heistTargetUntil.TryGetValue(TargetKey(k, i), out until) && Game.GameTime < until; return "< " + HeistTargetName(k, i) + (hot ? " ~c~(hot)" : "") + " >"; },
                Run = dir => { if (dir != 0) _planTarget = (_planTarget + (dir < 0 ? PlanTargetCount() - 1 : 1)) % PlanTargetCount(); } });
            m.Add(new MenuItem { Label = "Approach", Value = () => "< " + (_planLoud ? "Loud (thermal charges)" : "Quiet (hacker or drill)") + " >", Run = dir => { if (dir != 0) _planLoud = !_planLoud; } });
            AddCrewMenu(m, true);
            m.Add(Head("Gear"));
            m.Add(new MenuItem { Label = "Getaway car", Value = () => "< " + HeistCars[_planCar] + (HeistCarPrices[_planCar] > 0 ? " " + MoneyText(HeistCarPrices[_planCar]) : "") + " >",
                Run = dir => { if (dir != 0) _planCar = (_planCar + (dir < 0 ? HeistCars.Length - 1 : 1)) % HeistCars.Length; } });
            m.Add(Toggle("Body armour ($1,500)", () => _planArmour, v => _planArmour = v));
            m.Add(Toggle("Masks", () => _planMasks, v => _planMasks = v));
            m.Add(Act("Tools", () => { }, PlanToolsText));
            m.Add(Head("Time"));
            m.Add(new MenuItem { Label = "When", Value = () => "< " + (_planTime == 0 ? "Now " + ClockHour().ToString("00") + ":" + Function.Call<int>(THS.GET_CLOCK_MINUTES).ToString("00") : HeistTimes[_planTime]) + " >",
                Run = dir => { if (dir != 0) _planTime = (_planTime + (dir < 0 ? HeistTimes.Length - 1 : 1)) % HeistTimes.Length; } });
            m.Add(Head("The plan"));
            m.Add(Act("Expected take", () => { }, () => "~$" + PlanTake().ToString("N0", System.Globalization.CultureInfo.InvariantCulture)));
            m.Add(Act("Cuts", () => { }, () => "boss " + _bossCut + "% + crew " + CrewCut() + "%"));
            m.Add(Act("Setup cost", () => { }, () => MoneyText(PlanCost())));
            m.Add(Act("Your share", () => { }, () => "~g~~$" + (PlanTake() * Math.Max(0, 100 - _bossCut - CrewCut()) / 100 * _thPayPercent / 100).ToString("N0", System.Globalization.CultureInfo.InvariantCulture)));
            m.Add(Act("Police", () => { }, () => PlanStars() + " stars"));
            m.Add(Act("Start the heist", StartHeist));
            m.Add(Act("Leave the table", CloseHeistPlan));
            return m;
        }

        private string PlanToolsText()
        {
            LoadThiefTools();
            if (_planLoud) return _toolThermal > 0 ? "~g~thermal charge" : "~o~thermal charge $1,200";
            if (Crew(CrewRole.Hacker) != null) return "~g~the hacker";
            return _toolDrill > 0 ? "~g~drill" : "~o~drill $3,500";
        }

        private int PlanToolCost()
        {
            LoadThiefTools();
            if (_planLoud) return _toolThermal > 0 ? 0 : 1200;
            if (Crew(CrewRole.Hacker) != null) return 0;
            return _toolDrill > 0 ? 0 : 3500;
        }

        private int PlanCost()
        {
            HeistTarget k; int i; PlanTarget(out k, out i);
            int tools = k == HeistTarget.Fleeca || k == HeistTarget.Truck ? PlanToolCost() : 0;
            return HeistCarPrices[_planCar] + (_planArmour ? 1500 : 0) + tools;
        }

        private int PlanTake()
        {
            HeistTarget k; int i; PlanTarget(out k, out i);
            switch (k)
            {
                case HeistTarget.Fleeca: return ThBanks[i].Tellers.Length * 8500 + 3 * 45000;
                case HeistTarget.Truck: return 80000;
                case HeistTarget.Spree: return 3 * 8000 + 10000;
                default: return 4 * 5500 + 8000;
            }
        }

        private int PlanStars()
        {
            HeistTarget k; int i; PlanTarget(out k, out i);
            switch (k)
            {
                case HeistTarget.Fleeca: return _planLoud ? 3 : _planMasks ? 2 : 3;
                case HeistTarget.Truck: return _planLoud ? 3 : 2;
                case HeistTarget.Spree: return 2;
                default: return _planLoud ? 2 : 1;
            }
        }

        // ------------------------------------------------------------ starting

        private void StartHeist()
        {
            HeistTarget kind; int index;
            PlanTarget(out kind, out index);
            Ped p = PlayerPed();
            if (_job != ThiefJob.None) { Notify("Finish or quit the job you have first."); return; }
            if ((kind == HeistTarget.Spree && ChainSpots(ThShops, "shop", HideoutTable(_hoNear), 3) == null)
                || (kind == HeistTarget.AtmRun && ChainSpots(ThAtms, "atm", HideoutTable(_hoNear), 4) == null))
            { Notify("~o~Not enough places left to hit today.~s~ Pick another target."); return; }
            int until;
            if (_heistTargetUntil.TryGetValue(TargetKey(kind, index), out until) && Game.GameTime < until) { Notify("~o~That target is still hot.~s~ Pick another one."); return; }
            if (CashStat() == null) { Notify("Only Michael, Franklin or Trevor can run a heist."); return; }
            int targetHour = HeistTimeHours[_planTime] < 0 ? ClockHour() : HeistTimeHours[_planTime];
            if (kind == HeistTarget.Fleeca && ThBanks[index].LockedAtNight && (targetHour < 7 || targetHour >= 13))
            { Notify("~o~That branch closes at 18:00.~s~ Start between 07:00 and 13:00 (the drive takes hours of game time), or pick Legion Square, Rockford Hills or Route 68."); return; }
            if (ForeignFollowers()) { Notify("Someone else is with you (a friend from the story). Plan the heist once they've gone."); return; }
            if (kind == HeistTarget.Truck)
            {
                if (Function.Call<int>(TH.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, HashKey("re_securityvan")) > 0) { Notify("~o~A security van is already out there.~s~ Try again later."); return; }
                foreach (Vector3 e in SecurityVanEvents) if (e.DistanceTo(TruckRoutes[index][0]) < 300f) { Notify("~o~That route is watched today.~s~ Pick another."); return; }
                if (index == 3)
                    foreach (string s in new[] { "rural_bank_setup", "rural_bank_prep1", "rural_bank_heist" })
                        if (Function.Call<int>(TH.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, HashKey(s)) > 0) { Notify("~o~Not that route right now."); return; }
            }
            int seats = 4;
            if (_planCar > 0) seats = Function.Call<int>(THS.GET_VEHICLE_MODEL_NUMBER_OF_SEATS, HashKey(HeistCars[_planCar]));
            if (CrewCount() + 1 > seats) { Notify("~o~Not enough seats~s~ in the " + HeistCars[_planCar] + " for the whole crew."); return; }
            int cost = PlanCost();
            if (cost > 0 && !SpendThief(cost)) { BossLine(23, "You don't have the money for this plan."); Notify("~r~You need " + MoneyText(cost) + "~s~ for the setup."); return; }
            // tools bought with the setup
            if (kind == HeistTarget.Fleeca || kind == HeistTarget.Truck)
            {
                if (_planLoud && _toolThermal == 0) _toolThermal = 1;
                else if (!_planLoud && Crew(CrewRole.Hacker) == null && _toolDrill == 0) _toolDrill = 6;
                SaveThiefTools();
            }
            int ho = _hoNear;
            _hs = new HeistState { Kind = kind, Index = index, Loud = _planLoud, Masks = _planMasks, Stage = HeistStage.Travel, Hideout = ho, Since = Game.GameTime, Drop = HideoutTable(ho) };
            CloseHeistPlan();
            Function.Call(THS.SET_PLAYER_CONTROL, PlayerIdTh(), false, 0);
            Function.Call(TH.DO_SCREEN_FADE_OUT, 800);
            int carPick = _planCar, timePick = _planTime;
            bool armour = _planArmour;
            Delay(900, () => HeistSetUp(carPick, timePick, armour, 0));
        }

        /// <summary>Under the fade: the clock, the car, the armour, the route; then the fade comes back.</summary>
        private void HeistSetUp(int carPick, int timePick, bool armour, int tries)
        {
            HeistState hs = _hs;
            if (hs == null) { Function.Call(THS.SET_PLAYER_CONTROL, PlayerIdTh(), true, 0); Function.Call(TH.DO_SCREEN_FADE_IN, 500); return; }
            Ped p = PlayerPed();
            if (!Function.Call<bool>(TH.IS_SCREEN_FADED_OUT) && tries < 10) { Delay(200, () => HeistSetUp(carPick, timePick, armour, tries + 1)); return; }
            if (tries == 0 && HeistTimeHours[timePick] >= 0)
            {
                int nowMin = ClockHour() * 60 + Function.Call<int>(THS.GET_CLOCK_MINUTES);
                int add = (HeistTimeHours[timePick] * 60 - nowMin + 1440) % 1440;
                if (add > 0) Function.Call(THS.ADD_TO_CLOCK_TIME, add / 60, add % 60, 0);
            }
            // the getaway car
            if (carPick > 0 && !VehExists(hs.Car))
            {
                int model = HashKey(HeistCars[carPick]);
                if (!Function.Call<bool>(TH.IS_MODEL_IN_CDIMAGE, model)) model = HashKey("sultan");
                Function.Call(EN.REQUEST_MODEL, model);
                if (!Function.Call<bool>(EN.HAS_MODEL_LOADED, model) && tries < 25) { Delay(200, () => HeistSetUp(carPick, timePick, armour, tries + 1)); return; }
                Vector3 spot; float heading;
                HeistCarSpot(hs.Hideout, out spot, out heading);
                hs.Car = Function.Call<Vehicle>(EN.CREATE_VEHICLE, model, spot.X, spot.Y, spot.Z, heading, false, false, false);
                Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, model);
                if (VehExists(hs.Car))
                {
                    int v = hs.Car.Handle;
                    Function.Call(EN.SET_VEHICLE_ON_GROUND_PROPERLY, v, 5f);
                    Function.Call(THS.SET_VEHICLE_HAS_BEEN_OWNED_BY_PLAYER, v, true);
                    Function.Call(TH.SET_VEHICLE_DOORS_LOCKED, v, 1);
                    Function.Call(TH.SET_VEHICLE_COLOURS, v, 0, 0);
                    Function.Call(PM.SET_VEHICLE_NUMBER_PLATE_TEXT, v, "KH HEIST");
                    Function.Call(TH.SET_VEHICLE_ENGINE_ON, v, true, true, false);
                    if (!GetawayFromHeist(hs.Car, HeistStagingPoint(hs)))
                    {
                        hs.CarBlip = Function.Call<int>(EN.ADD_BLIP_FOR_ENTITY, v);
                        Function.Call(TH.SET_BLIP_SPRITE, hs.CarBlip, 225);
                        Function.Call(EN.SET_BLIP_COLOUR, hs.CarBlip, 2);
                    }
                }
            }
            if (armour) Function.Call(PM.SET_PED_ARMOUR, p.Handle, 100);
            Ped me = p;
            Function.Call(TH.SET_ENTITY_HEADING, me.Handle, Hideouts[hs.Hideout].Heading);
            HeistRouteToTarget(hs);
            if (_hs != hs) { Function.Call(THS.SET_PLAYER_CONTROL, PlayerIdTh(), true, 0); Function.Call(TH.DO_SCREEN_FADE_IN, 500); return; }
            Function.Call(EN.REQUEST_MODEL, HashKey("hei_prop_heist_drill"));
            Function.Call(EN.REQUEST_MODEL, HashKey("hei_prop_heist_thermite"));
            Delay(1200, () =>
            {
                Function.Call(TH.DO_SCREEN_FADE_IN, 800);
                Function.Call(THS.SET_PLAYER_CONTROL, PlayerIdTh(), true, 0);
                BossLine(19, "Good plan. Let's go!");
                Notify("~o~Heist on:~s~ " + HeistTargetName(hs.Kind, hs.Index) + ". " + HeistBrief(hs));
            });
            _job = ThiefJob.Heist;
            _jobSince = Game.GameTime;
            _jobEscaping = false;
            _thCopsLine = false;
        }

        private void HeistCarSpot(int ho, out Vector3 spot, out float heading)
        {
            Vector3 t = HideoutTable(ho);
            var outPos = new OutputArgument(); var outHead = new OutputArgument();
            if (Function.Call<bool>(EN.GET_CLOSEST_VEHICLE_NODE_WITH_HEADING, t.X, t.Y, t.Z, outPos, outHead, 1, 3f, 0))
            {
                Vector3 n = outPos.GetResult<Vector3>();
                float d = n.DistanceTo(t);
                if (d > 8f && d < 45f && !Function.Call<bool>(TH.IS_ANY_VEHICLE_NEAR_POINT, n.X, n.Y, n.Z, 3f)) { spot = n; heading = outHead.GetResult<float>(); return; }
            }
            spot = t + Fwd(Hideouts[ho].Heading) * 8f;
            heading = Hideouts[ho].Heading;
        }

        /// <summary>Near the target, where the getaway car waits.</summary>
        private Vector3 HeistStagingPoint(HeistState hs)
        {
            switch (hs.Kind)
            {
                case HeistTarget.Fleeca: return GetawayWaitSpot(ThBanks[hs.Index].Entrance);
                case HeistTarget.Truck:
                {
                    Vector3 from = TruckRoutes[hs.Index][0];
                    Vector3 toward = hs.Drop - from;
                    toward.Z = 0;
                    if (toward.Length() > 1f) toward.Normalize();
                    return GetawayWaitSpot(from + toward * 80f);
                }
                default: return Vector3.Zero;   // a spree or run: the driver takes the player from place to place
            }
        }

        private string HeistBrief(HeistState hs)
        {
            switch (hs.Kind)
            {
                case HeistTarget.Fleeca:
                    return "Hold up the tellers, open the vault (~y~G~s~: " + (hs.Loud ? "thermal charge" : Crew(CrewRole.Hacker) != null ? "the hacker" : "drill") + "), grab the cash (~y~E~s~), then bring it to the hideout.";
                case HeistTarget.Truck:
                    return "Stop the armoured truck before it reaches the bank, open the back doors (~y~G~s~ behind it), take the bags (~y~E~s~), back to the hideout.";
                case HeistTarget.Spree:
                    return "Rob three shops one after the other (all in 10 minutes for a bonus), then back to the hideout.";
                default:
                    return "Break into four ATMs (~y~G~s~; all in 12 minutes for a bonus), then back to the hideout.";
            }
        }

        private void HeistRouteToTarget(HeistState hs)
        {
            switch (hs.Kind)
            {
                case HeistTarget.Fleeca: _jobPos = ThBanks[hs.Index].Entrance; RouteBlip(ref _jobBlip, _jobPos, 5, 108); break;
                case HeistTarget.Truck: _jobPos = TruckRoutes[hs.Index][0]; RouteBlip(ref _jobBlip, _jobPos, 1, 67); hs.TruckFrom = SnapToRoad(_jobPos); hs.TruckTo = SnapToRoad(TruckRoutes[hs.Index][1]); break;
                case HeistTarget.Spree:
                {
                    hs.Count = 3;
                    hs.Chain = ChainSpots(ThShops, "shop", hs.Drop, 3);
                    if (hs.Chain == null) { HeistFail("~o~No shops free for a spree right now.", false); return; }
                    HeistChainStep(hs);
                    break;
                }
                default:
                {
                    hs.Count = 4;
                    hs.Chain = ChainSpots(ThAtms, "atm", hs.Drop, 4);
                    if (hs.Chain == null) { HeistFail("~o~Not enough ATMs free right now.", false); return; }
                    HeistChainStep(hs);
                    break;
                }
            }
        }

        /// <summary>The first spot within 3 km of the hideout, then its nearest unused neighbours.</summary>
        private int[] ChainSpots(ThSpot[] list, string tag, Vector3 from, int n)
        {
            var chain = new List<int>();
            int first = PickSpot(list, tag, from, 3000f);
            if (first < 0) return null;
            chain.Add(first);
            while (chain.Count < n)
            {
                Vector3 last = list[chain[chain.Count - 1]].Pos;
                int best = -1; float bd = float.MaxValue;
                for (int i = 0; i < list.Length; i++)
                {
                    if (chain.Contains(i) || _thDone.Contains(tag + i)) continue;
                    float d = list[i].Pos.DistanceTo(last);
                    if (d < bd) { bd = d; best = i; }
                }
                if (best < 0) return null;
                chain.Add(best);
            }
            return chain.ToArray();
        }

        /// <summary>The next shop or ATM of a spree / run becomes the job.</summary>
        private void HeistChainStep(HeistState hs)
        {
            int i = hs.Chain[hs.Done];
            _jobIndex = i;
            if (hs.Kind == HeistTarget.Spree)
            {
                _jobPos = ThShops[i].Pos; _shopCashStart = -1; _shopRobbed = false; _shopGain = 0;
                RouteBlip(ref _jobBlip, _jobPos, 5, 52);
                Notify("~o~Shop " + (hs.Done + 1) + " / 3:~s~ the " + ThShops[i].Name + ". Aim at the clerk, take the bag.");
            }
            else
            {
                _jobPos = ThAtms[i].Pos;
                RouteBlip(ref _jobBlip, _jobPos, 5, 277);
                Notify("~o~ATM " + (hs.Done + 1) + " / 4:~s~ in " + ThAtms[i].Name + ". Press ~y~G~s~ at it.");
            }
        }

        /// <summary>A shop or ATM of the chain is done: its heist money, then the next one or the way home.</summary>
        private void HeistChainNext(int amount)
        {
            HeistState hs = _hs;
            if (hs == null || hs.Chain == null || hs.Done >= hs.Count) return;
            if (hs.Done == 0) hs.ChainStart = Game.GameTime;
            _thDone.Add((hs.Kind == HeistTarget.Spree ? "shop" : "atm") + hs.Chain[hs.Done]);
            if (amount > 0) AddLoot(amount, _jobPos, 150f);
            hs.Done++;
            RemoveBlip(ref _jobBlip);
            if (hs.Done < hs.Count) { HeistChainStep(hs); return; }
            int limit = hs.Kind == HeistTarget.Spree ? 10 * 60000 : 12 * 60000;
            if (Game.GameTime - hs.ChainStart <= limit) { int bonus = hs.Kind == HeistTarget.Spree ? 10000 : 8000; AddLoot(bonus, _jobPos, 150f); Notify("~g~Quick work:~s~ +" + MoneyText(bonus) + " bonus."); }
            HeistSiteDone();
        }

        // ------------------------------------------------------------ the heist running (every 200 ms from JobCheck)

        private void HeistCheck(int now, Ped p)
        {
            HeistState hs = _hs;
            if (hs == null) { _job = ThiefJob.None; return; }
            if (hs.Stage == HeistStage.Escape) { EscapeCheck(now, p, hs); return; }
            if (hs.Stage == HeistStage.Travel && now - hs.Since > 15 * 60000) { HeistFail("~o~Too slow: the heist is off.", false); return; }
            switch (hs.Kind)
            {
                case HeistTarget.Fleeca:
                    if (p.Position.DistanceTo(_jobPos) < 120f)
                    {
                        // the bank job takes over at the door
                        hs.Stage = HeistStage.OnSite;
                        if (!StartBankAt(hs.Index)) { HeistFail("~o~The bank isn't ready. The heist is off.", false); return; }
                        _job = ThiefJob.Bank;
                        _jobSince = now;
                    }
                    break;
                case HeistTarget.Truck: TruckCheck(now, p, hs); break;
                case HeistTarget.Spree:
                    hs.Stage = HeistStage.OnSite;
                    _job = ThiefJob.Shop;
                    _jobSince = now;
                    break;
                default:
                    hs.Stage = HeistStage.OnSite;
                    _job = ThiefJob.Atm;
                    _jobSince = now;
                    break;
            }
        }

        /// <summary>The target is done: everyone back to the hideout with the money.</summary>
        private void HeistSiteDone()
        {
            HeistState hs = _hs;
            if (hs == null) return;
            if (_bank != null) CleanUpBank(PlayerPed());
            RemoveBlip(ref _jobBlip);
            RemoveBlip(ref _jobBlip2);
            hs.Stage = HeistStage.Escape;
            _job = ThiefJob.Heist;
            _jobEscaping = true;
            // the nearest hideout if the planning one is far
            Vector3 site = PlayerPed().Position;
            if (hs.Drop.DistanceTo(site) > 2500f) { int n = NearestHideout(site); if (n >= 0) hs.Drop = HideoutTable(n); }
            RouteBlip(ref _jobBlip, hs.Drop, 5, 40);
            BossLine(20, "Bring the money to the hideout.");
            Notify("~o~Take the " + MoneyText(_loot) + " to the hideout.~s~ Lose the police first.");
        }

        private void EscapeCheck(int now, Ped p, HeistState hs)
        {
            if (_loot <= 0) { HeistFail("~o~Nothing to split.", false); return; }
            float d = p.Position.DistanceTo(hs.Drop);
            if (d > 14f) return;
            if (Wanted() > 0) { HelpText("Lose the police before you go to the hideout."); return; }
            Vehicle v = CarOf(p.Handle, false);
            if (v != null && Function.Call<float>(TH.GET_ENTITY_SPEED, v.Handle) > 1f) return;
            SplitLoot(p, hs);
        }

        /// <summary>At the hideout: the boss's cut, the crew's cuts, the player's share.</summary>
        private void SplitLoot(Ped p, HeistState hs)
        {
            int gross = _loot;
            _loot = 0;
            int boss = (int)((long)gross * _bossCut / 100);
            int crewCut = LootCut();
            Array.Clear(_lootCuts, 0, 3);
            int crew = (int)((long)gross * crewCut / 100);
            int net = Math.Max(0, gross - boss - crew);
            int mine = (int)Math.Min(int.MaxValue, (long)net * _thPayPercent / 100);
            Notify("~o~Take " + MoneyText(gross) + "~s~ | boss " + MoneyText(boss) + (crew > 0 ? " | crew " + crewCut + "% " + MoneyText(crew) : ""));
            PayThief(mine, "Your share of the heist.");
            BossLine(21, "Great work! Here's everyone's share.");
            foreach (CrewMember c in _crew)
                if (c != null && !c.Down && PedExists(c.Ped) && !c.Ped.IsDead && _enabled && _npcVoices) { Delay(2500, () => { if (PedExists(c.Ped) && !c.Ped.IsDead) SayLine(c.Ped, "crew", 4, true); }); break; }   // "Thanks for the cut."
            _heistReadyAt = Game.GameTime + _heistCooldownMin * 60000;
            _heistTargetUntil[TargetKey(hs.Kind, hs.Index)] = Game.GameTime + 60 * 60000;
            _thJobs++;
            EndHeist(hs);
            _job = ThiefJob.None;
            _jobEscaping = false;
            RemoveBlip(ref _jobBlip);
            _thNextJob = Game.GameTime + _thJobMs;
        }

        /// <summary>The heist failed or was called off: what it made goes away; loot already in the bag is lost.</summary>
        private void HeistFail(string why, bool spoken)
        {
            HeistState hs = _hs;
            if (hs == null) return;
            if (why != null) Notify(why);
            if (spoken) BossLine(22, "The heist is off. Come back when it's quiet.");
            _loot = 0;
            Array.Clear(_lootCuts, 0, 3);
            _heistReadyAt = Game.GameTime + _heistFailMin * 60000;
            EndHeist(hs);
            if (_job != ThiefJob.None) { _hsClosing = true; try { EndJob(false, true); } finally { _hsClosing = false; } }
        }

        /// <summary>Everything the heist made goes (the crew stays hired).</summary>
        private void EndHeist(HeistState hs)
        {
            _hs = null;
            if (hs == null) return;
            if (_bank != null) CleanUpBank(PlayerPed());
            RemoveMask(hs);
            RemoveBlip(ref hs.CarBlip);
            if (VehExists(hs.Car))
            {
                if (_getaway != null && _getaway.Handle == hs.Car.Handle) EndGetaway(false);
                WithHandle(EN.SET_VEHICLE_AS_NO_LONGER_NEEDED, hs.Car.Handle);
            }
            CleanUpTruck(hs);
            DeleteObject(ref _workProp);
            _vaultFuseAt = 0; _vaultHackEnd = 0; _vaultChargeAt = Vector3.Zero;
            Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, HashKey("hei_prop_heist_drill"));
            Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, HashKey("hei_prop_heist_thermite"));
        }

        /// <summary>The script is stopping: everything at once, no waiting.</summary>
        private void HeistAbortNow()
        {
            CloseHeistPlanNow();
            HeistState hs = _hs;
            _hs = null;
            if (hs != null)
            {
                RemoveMask(hs);
                RemoveBlip(ref hs.CarBlip);
                if (VehExists(hs.Car)) WithHandle(EN.SET_VEHICLE_AS_NO_LONGER_NEEDED, hs.Car.Handle);
                CleanUpTruck(hs);
                Function.Call(THS.SET_PLAYER_CONTROL, PlayerIdTh(), true, 0);
                Function.Call(TH.DO_SCREEN_FADE_IN, 0);
            }
            RemoveHideouts();
        }

        // ------------------------------------------------------------ masks

        private void PutMaskOn(Ped p, HeistState hs)
        {
            hs.MaskOn = true;
            int model = Function.Call<int>(THS.GET_ENTITY_MODEL, p.Handle);
            int drawable = model == HashKey("player_zero") ? 2 : model == HashKey("player_one") ? 12 : model == HashKey("player_two") ? 2 : -1;
            if (drawable < 0 || Function.Call<int>(THS.GET_NUMBER_OF_PED_PROP_DRAWABLE_VARIATIONS, p.Handle, 0) <= drawable) return;
            hs.SavedProp = Function.Call<int>(THS.GET_PED_PROP_INDEX, p.Handle, 0);
            hs.SavedTex = Function.Call<int>(THS.GET_PED_PROP_TEXTURE_INDEX, p.Handle, 0);
            Function.Call(THS.SET_PED_PROP_INDEX, p.Handle, 0, drawable, 0, true);
            foreach (CrewMember c in _crew)
                if (c != null && !c.Down && PedExists(c.Ped) && !c.Ped.IsDead && _enabled && _npcVoices) { SayLine(c.Ped, "crew", 6, true); break; }   // "Masks on!"
        }

        private void RemoveMask(HeistState hs)
        {
            if (!hs.MaskOn) return;
            hs.MaskOn = false;
            Ped p = PlayerPed();
            if (!PedExists(p)) return;
            if (hs.SavedProp < 0) Function.Call(THS.CLEAR_PED_PROP, p.Handle, 0);
            else Function.Call(THS.SET_PED_PROP_INDEX, p.Handle, 0, hs.SavedProp, Math.Max(0, hs.SavedTex), true);
        }

        // ------------------------------------------------------------ the Fleeca with a plan

        /// <summary>The bank's vault for a heist: loud (a thermal charge), quiet with the hacker, or quiet with the drill.</summary>
        private bool HeistVault(int now, Ped p)
        {
            HeistState hs = _hs;
            if (hs.Loud)
            {
                if (_toolThermal <= 0) { HelpText("You need a thermal charge (Thief menu > Tools)."); return true; }
                HelpText("Press ~INPUT_DETONATE~ to place the thermal charge");
                if (!PressedG()) return true;
                Function.Call(EN.REQUEST_MODEL, HashKey("hei_prop_heist_thermite"));
                _vaultStep = 1;
                BeginWork(ThWork.Vault, p, 4000, "anim@heists@ornate_bank@thermal_charge", "thermal_charge", "WORLD_HUMAN_WELDING");
                BankAlarm(now, "~r~The charge set off the alarm!");
                return true;
            }
            CrewMember h = Crew(CrewRole.Hacker);
            if (h != null && h.Ped.Position.DistanceTo(p.Position) < 25f)
            {
                HelpText("Press ~INPUT_DETONATE~: the hacker opens the vault");
                if (!PressedG()) return true;
                _vaultStep = 11;
                _vaultHackEnd = now + (h.Who.Skill == 3 ? 30000 : h.Who.Skill == 2 ? 40000 : 50000);
                Vector3 at = _bank.Vault + Vector3.Normalize(_bank.Probe - _bank.Vault) * 1.2f;
                Function.Call(THS.TASK_FOLLOW_NAV_MESH_TO_COORD, h.Ped.Handle, at.X, at.Y, at.Z, 2f, 15000, 0.5f, 0, 0f);
                Delay(4000, () => { if (_vaultStep == 11 && PedExists(h.Ped) && !h.Ped.IsDead) Function.Call(PM.TASK_START_SCENARIO_IN_PLACE, h.Ped.Handle, "WORLD_HUMAN_STAND_MOBILE", 0, true); });
                if (_enabled && _npcVoices) SayLine(h.Ped, "crew_hacker", 1, true);   // "Let me do it. One moment."
                if (_alarmAt == 0 || _alarmAt < now + 45000) _alarmAt = now + 45000 + HackerAlarmDelay();
                return true;
            }
            if (_toolDrill <= 0) { HelpText("You need a drill (Thief menu > Tools) or the hacker."); return true; }
            HelpText("Press ~INPUT_DETONATE~ to drill the vault open");
            if (!PressedG()) return true;
            _toolDrill--; SaveThiefTools();   // (a drill has 6 uses)
            _vaultStep = 1;
            BeginWork(ThWork.Vault, p, 45000, "anim@heists@fleeca_bank@drilling", "drill_straight_idle", "WORLD_HUMAN_WELDING");
            AttachWorkProp(p, "hei_prop_heist_drill");
            if (_alarmAt == 0 || _alarmAt > now + 30000) _alarmAt = now + 30000 + HackerAlarmDelay();
            HeardCall(_bank.Vault, 2, 25f, 40);
            return true;
        }

        /// <summary>BankCheck: the thermal charge's fuse and the hacker's progress, and leaving the bank with the cash.</summary>
        private bool HeistBankTick(int now, Ped p)
        {
            HeistState hs = _hs;
            if (_vaultStep == 10 && _workProp == 0 && now < _vaultFuseAt - 500)
            {
                int th = HashKey("hei_prop_heist_thermite");
                if (Function.Call<bool>(TH.IS_MODEL_IN_CDIMAGE, th) && Function.Call<bool>(EN.HAS_MODEL_LOADED, th))
                {
                    Vector3 at = _vaultChargeAt != Vector3.Zero ? _vaultChargeAt : _bank.Vault;
                    _workProp = Function.Call<int>(TS.CREATE_OBJECT, th, at.X, at.Y, at.Z, false, false, false);
                    if (_workProp != 0) Function.Call(TH.FREEZE_ENTITY_POSITION, _workProp, true);
                }
            }
            if (_vaultStep == 10 && now >= _vaultFuseAt)
            {
                Vector3 at = _workProp != 0 ? EntityPos(_workProp) : _vaultChargeAt != Vector3.Zero ? _vaultChargeAt : _bank.Vault;
                DeleteObject(ref _workProp);
                Function.Call(THS.ADD_EXPLOSION, at.X, at.Y, at.Z, 2, 0f, true, false, 0.6f, true);
                _vaultStep = 2;
                _vaultOpenStart = now;
                if (_vaultObj != 0) Function.Call(TH.FREEZE_ENTITY_POSITION, _vaultObj, true);
            }
            if (_vaultStep == 11)
            {
                CrewMember h = Crew(CrewRole.Hacker);
                if (h == null || h.Ped.Position.DistanceTo(p.Position) > 40f) { _vaultStep = 0; Notify("~r~The hacker stopped.~s~ Open the vault another way."); }
                else if (now >= _vaultHackEnd)
                {
                    _vaultStep = 2;
                    _vaultOpenStart = now;
                    if (_vaultObj != 0) Function.Call(TH.FREEZE_ENTITY_POSITION, _vaultObj, true);
                    Function.Call(EN.CLEAR_PED_TASKS, h.Ped.Handle);
                    if (_enabled && _npcVoices) SayLine(h.Ped, "crew_hacker", 3, true);   // "Done! It's open!"
                }
            }
            // out of the bank with the money: the way home
            if (_jobEscaping && _loot > 0 && Function.Call<int>(TH.GET_INTERIOR_FROM_ENTITY, p.Handle) == 0
                && (p.Position.DistanceTo(_bank.Entrance) > 15f || Function.Call<bool>(TH.IS_PED_IN_ANY_VEHICLE, p.Handle, false)))
            {
                HeistSiteDone();
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------ the armoured truck

        private void TruckCheck(int now, Ped p, HeistState hs)
        {
            if (!VehExists(hs.Truck) && !hs.TruckLoading)
            {
                if (hs.NearSince == 0 && p.Position.DistanceTo(hs.TruckFrom) < 1000f) hs.NearSince = now;
                if (hs.NearSince != 0 && now - hs.NearSince > 6 * 60000) { HeistFail("~o~The truck left without you. The heist is off.", true); return; }
                if (p.Position.DistanceTo(hs.TruckFrom) > 400f) return;
                if (Function.Call<int>(TH.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, HashKey("re_securityvan")) > 0) { if (hs.NearSince != 0) hs.NearSince += 200; return; }
                hs.TruckSpawn = hs.TruckFrom;
                Vector3 f = hs.TruckFrom;
                if (Function.Call<bool>(TH.IS_SPHERE_VISIBLE, f.X, f.Y, f.Z, 5f) || Function.Call<bool>(TH.IS_ANY_VEHICLE_NEAR_POINT, f.X, f.Y, f.Z, 6f))
                {
                    // the start is watched or taken: the truck comes from a road nearby, out of sight
                    Vector3 alt; float altH;
                    if (!FindGetawaySpawn(f, out alt, out altH)) { if (hs.NearSince != 0) hs.NearSince += 200; return; }
                    hs.TruckSpawn = alt;
                }
                hs.TruckModel = HashKey("stockade");
                hs.GuardModel = HashKey("s_m_m_armoured_01");
                Function.Call(EN.REQUEST_MODEL, hs.TruckModel);
                Function.Call(EN.REQUEST_MODEL, hs.GuardModel);
                hs.TruckLoading = true;
                return;
            }
            if (hs.TruckLoading)
            {
                if (!Function.Call<bool>(EN.HAS_MODEL_LOADED, hs.TruckModel) || !Function.Call<bool>(EN.HAS_MODEL_LOADED, hs.GuardModel)) return;
                hs.TruckLoading = false;
                SpawnTruck(hs);
                return;
            }
            Vehicle t = hs.Truck;
            if (!Function.Call<bool>(PW.IS_VEHICLE_DRIVEABLE, t.Handle, false) && !hs.TruckDoorsOpen) { HeistFail("~r~The truck is wrecked - the cash burned with it.", true); return; }
            float speed = Function.Call<float>(TH.GET_ENTITY_SPEED, t.Handle);
            if (!hs.Ambush)
            {
                if (t.Position.DistanceTo(hs.TruckTo) < 25f) { BossLine(25, "Too late. The cash is in the bank now."); HeistFail("~o~The truck reached the bank.", false); return; }
                bool hit = Function.Call<bool>(THS.HAS_ENTITY_BEEN_DAMAGED_BY_ENTITY, t.Handle, p.Handle, true);
                foreach (int w in new[] { 0, 1, 4, 5 }) if (Function.Call<bool>(THS.IS_VEHICLE_TYRE_BURST, t.Handle, w, false)) hit = true;
                foreach (Ped g in new[] { hs.Guard1, hs.Guard2 }) if (PedExists(g) && (g.IsDead || Function.Call<int>(TS.GET_ENTITY_HEALTH, g.Handle) < Function.Call<int>(TS.GET_ENTITY_MAX_HEALTH, g.Handle))) hit = true;
                if (PedExists(hs.Guard1) && t.Position.DistanceTo(p.Position) < 20f && AimingAt(hs.Guard1)) hit = true;
                bool blocking = false;
                Vehicle pv = CarOf(p.Handle, false);
                if (pv != null)
                {
                    Vector3 pp = pv.Position;
                    Vector3 rel = Function.Call<Vector3>(PM.GET_OFFSET_FROM_ENTITY_GIVEN_WORLD_COORDS, t.Handle, pp.X, pp.Y, pp.Z);
                    blocking = rel.Y > 0f && rel.Y < 9f && Math.Abs(rel.X) < 3f;   // the player's car right in front of it
                }
                else blocking = t.Position.DistanceTo(p.Position) < 15f && HasGun(p);
                if (speed < 0.5f && blocking) { if (hs.StoppedSince == 0) hs.StoppedSince = now; else if (now - hs.StoppedSince > 4000) hit = true; }
                else hs.StoppedSince = 0;
                if (hit) StartAmbush(now, p, hs);
                return;
            }
            // the ambush: the guards come out once the truck has stopped
            if (!hs.GuardsOut)
            {
                if (speed < 1f) { if (hs.StoppedSince == 0) hs.StoppedSince = now; } else hs.StoppedSince = 0;
                if (hs.StoppedSince != 0 && now - hs.StoppedSince > 3000)
                {
                    hs.GuardsOut = true;
                    foreach (Ped g in new[] { hs.Guard1, hs.Guard2 })
                    {
                        if (!PedExists(g) || g.IsDead) continue;
                        Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, g.Handle, false);
                        Function.Call(PM.TASK_LEAVE_VEHICLE, g.Handle, t.Handle, 0);
                        Ped gg = g;
                        Delay(1800, () => { if (PedExists(gg) && !gg.IsDead && !AimingAt(gg)) Function.Call(PM.TASK_COMBAT_PED, gg.Handle, PlayerPed().Handle, 0, 16); });
                    }
                    if (PedExists(hs.Guard1) && !hs.Guard1.IsDead && _enabled && _npcVoices) SayLine(hs.Guard1, "heist_guard", 1, true);   // "Robbery! Shoot them!"
                }
            }
            // a guard the player aims at gives up (quiet way)
            foreach (Ped g in new[] { hs.Guard1, hs.Guard2 })
                if (PedExists(g) && !g.IsDead && hs.GuardsOut && g.Position.DistanceTo(p.Position) < 15f && AimingAt(g)
                    && !Function.Call<bool>(TH.IS_PED_IN_ANY_VEHICLE, g.Handle, false) && TaskStatus(g, 0xA573B67C) > 1)   // SCRIPT_TASK_HANDS_UP
                {
                    Function.Call(TH.TASK_HANDS_UP, g.Handle, 60000, p.Handle, -1, false);
                    if (_enabled && _npcVoices) SayLine(g, "heist_guard", 2, true);   // "Don't shoot! I give up!"
                }
            if (hs.RadioAt > 0 && now >= hs.RadioAt)
            {
                hs.RadioAt = 0;
                Notify("~r~The guards radioed the police!");
                GiveWanted(hs.Loud ? 3 : 2, t.Position);
            }
            if (!hs.TruckDoorsOpen && hs.DoorsStep != 2)
            {
                Vector3 lk = Function.Call<Vector3>(TS.GET_OFFSET_FROM_ENTITY_IN_WORLD_COORDS, t.Handle, 0f, -2.4589f, 1.2195f);
                if (Function.Call<bool>(THS.IS_EXPLOSION_IN_SPHERE, 2, lk.X, lk.Y, lk.Z, 2.5f)) { OpenTruckDoors(hs); GiveWanted(3, t.Position); }   // 2 = sticky bomb
            }
            // the doors: a charge or the hacker / drill (TruckFrame starts them); the fuse here
            if (hs.DoorsStep == 2 && now >= hs.DoorsUntil)
            {
                Vector3 lockAt = Function.Call<Vector3>(TS.GET_OFFSET_FROM_ENTITY_IN_WORLD_COORDS, t.Handle, 0f, -2.4589f, 1.2195f);
                if (hs.Charge != 0) { Function.Call(TS.DETACH_ENTITY, hs.Charge, false, false); DeleteObject(ref hs.Charge); }
                Function.Call(THS.ADD_EXPLOSION, lockAt.X, lockAt.Y, lockAt.Z, 2, 0f, true, false, 0.5f, true);
                OpenTruckDoors(hs);
                GiveWanted(3, t.Position);
            }
            if (hs.DoorsStep == 3)
            {
                CrewMember h = Crew(CrewRole.Hacker);
                if (h == null) { hs.DoorsStep = 0; Notify("~r~The hacker stopped.~s~ Open the doors another way."); }
                else if (now >= hs.DoorsUntil) { Function.Call(EN.CLEAR_PED_TASKS, h.Ped.Handle); OpenTruckDoors(hs); if (_enabled && _npcVoices) SayLine(h.Ped, "crew_hacker", 3, true); }
            }
        }

        private void SpawnTruck(HeistState hs)
        {
            var outPos = new OutputArgument(); var outHead = new OutputArgument();
            Vector3 at = hs.TruckSpawn != Vector3.Zero ? hs.TruckSpawn : hs.TruckFrom; float heading = 0f;
            if (Function.Call<bool>(EN.GET_CLOSEST_VEHICLE_NODE_WITH_HEADING, at.X, at.Y, at.Z, outPos, outHead, 0, 3f, 0)) { at = outPos.GetResult<Vector3>(); heading = outHead.GetResult<float>(); }
            hs.Truck = Function.Call<Vehicle>(EN.CREATE_VEHICLE, hs.TruckModel, at.X, at.Y, at.Z, heading, false, false, false);
            Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, hs.TruckModel);
            if (!VehExists(hs.Truck)) { Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, hs.GuardModel); HeistFail("~o~No truck today. The heist is off.", false); return; }
            _jobSince = Game.GameTime;   // the job's own time limit starts now
            int v = hs.Truck.Handle;
            Function.Call(EN.SET_VEHICLE_ON_GROUND_PROPERLY, v, 5f);
            Function.Call(TH.SET_VEHICLE_DOORS_LOCKED, v, 3);
            Function.Call(THS.SET_VEHICLE_DROPS_MONEY_WHEN_BLOWN_UP, v, false);
            hs.Guard1 = Function.Call<Ped>(PM.CREATE_PED_INSIDE_VEHICLE, v, 26, hs.GuardModel, -1, false, false);
            hs.Guard2 = Function.Call<Ped>(PM.CREATE_PED_INSIDE_VEHICLE, v, 26, hs.GuardModel, 0, false, false);
            Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, hs.GuardModel);
            foreach (Ped g in new[] { hs.Guard1, hs.Guard2 })
            {
                if (!PedExists(g)) continue;
                Function.Call(PM.GIVE_WEAPON_TO_PED, g.Handle, HashKey(g == hs.Guard1 ? "WEAPON_PISTOL" : "WEAPON_SMG"), 300, false, true);
                Function.Call(PM.SET_PED_ARMOUR, g.Handle, 50);
                Function.Call(PM.SET_PED_ACCURACY, g.Handle, 30);
                Function.Call(PM.SET_PED_COMBAT_ATTRIBUTES, g.Handle, 0, true);
                Function.Call(PM.SET_PED_COMBAT_ATTRIBUTES, g.Handle, 1, false);
                Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, g.Handle, true);
            }
            if (PedExists(hs.Guard1))
                Function.Call(TC.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE, hs.Guard1.Handle, v, hs.TruckTo.X, hs.TruckTo.Y, hs.TruckTo.Z, 12f, DriveStyleNormal, 15f);
            RemoveBlip(ref _jobBlip);
            hs.TruckBlip = Function.Call<int>(EN.ADD_BLIP_FOR_ENTITY, v);
            Function.Call(TH.SET_BLIP_SPRITE, hs.TruckBlip, 67);
            Function.Call(EN.SET_BLIP_COLOUR, hs.TruckBlip, 1);
            hs.Stage = HeistStage.OnSite;
            BossLine(24, "The truck is moving. Stop it before it reaches the bank!");
        }

        private void StartAmbush(int now, Ped p, HeistState hs)
        {
            hs.Ambush = true;
            hs.StoppedSince = 0;
            CrewMember h = Crew(CrewRole.Hacker);
            hs.RadioAt = now + 45000 + (h == null ? 0 : h.Who.Skill >= 2 ? 30000 : 10000);
            bool burst = false;
            foreach (int w in new[] { 0, 1, 4, 5 }) if (Function.Call<bool>(THS.IS_VEHICLE_TYRE_BURST, hs.Truck.Handle, w, false)) burst = true;
            if (PedExists(hs.Guard1) && !hs.Guard1.IsDead && !burst && Function.Call<float>(TH.GET_VEHICLE_ENGINE_HEALTH, hs.Truck.Handle) > 400f)
                Function.Call(TC.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE, hs.Guard1.Handle, hs.Truck.Handle, hs.TruckTo.X, hs.TruckTo.Y, hs.TruckTo.Z, 28f, DriveStyleEmergency, 15f);
            Notify("~r~They know!~s~ Stop the truck before it reaches the bank.");
        }

        private void OpenTruckDoors(HeistState hs)
        {
            hs.DoorsStep = 4;
            hs.TruckDoorsOpen = true;
            Function.Call(PM.SET_VEHICLE_DOOR_OPEN, hs.Truck.Handle, 2, false, false);
            Function.Call(PM.SET_VEHICLE_DOOR_OPEN, hs.Truck.Handle, 3, false, false);
            Notify("~g~The doors are open.~s~ Take the bags (~y~E~s~ behind the truck).");
        }

        /// <summary>Every frame for the truck: G behind it opens the doors, E takes the bags.</summary>
        private bool TruckFrame(int now, Ped p)
        {
            HeistState hs = _hs;
            if (hs == null || hs.Kind != HeistTarget.Truck || !VehExists(hs.Truck) || hs.Stage == HeistStage.Escape) return false;
            if (hs.DoorsStep == 2) { int left = Math.Max(0, (hs.DoorsUntil - now) / 1000 + 1); HelpText("Stand back! " + left + "..."); return true; }
            Vector3 stand = Function.Call<Vector3>(TS.GET_OFFSET_FROM_ENTITY_IN_WORLD_COORDS, hs.Truck.Handle, 0f, -3.3f, 0f);
            if (p.Position.DistanceTo(stand) > 1.8f || Function.Call<float>(TH.GET_ENTITY_SPEED, hs.Truck.Handle) > 0.5f) return false;
            if (!hs.TruckDoorsOpen)
            {
                if (hs.DoorsStep == 3) { Progress("The hacker is on the lock...", now, hs.DoorsUntil - 30000, hs.DoorsUntil); return true; }
                CrewMember h = Crew(CrewRole.Hacker);
                if (hs.Loud)
                {
                    if (_toolThermal <= 0) { HelpText("You need a thermal charge (Thief menu > Tools)."); return true; }
                    HelpText("Press ~INPUT_DETONATE~ to put a charge on the doors");
                    if (!PressedG()) return true;
                    _toolThermal--; SaveThiefTools();
                    FaceTowards(p, hs.Truck.Position);
                    if (Function.Call<bool>(TH.HAS_ANIM_DICT_LOADED, "anim@heists@ornate_bank@thermal_charge"))
                        Function.Call(TH.TASK_PLAY_ANIM, p.Handle, "anim@heists@ornate_bank@thermal_charge", "thermal_charge", 4f, -4f, 4000, 0, 0f, false, false, false);
                    PlantTruckCharge(hs);
                    return true;
                }
                if (h != null && h.Ped.Position.DistanceTo(p.Position) < 25f)
                {
                    HelpText("Press ~INPUT_DETONATE~: the hacker opens the lock");
                    if (!PressedG()) return true;
                    hs.DoorsStep = 3;
                    hs.DoorsUntil = now + (h.Who.Skill >= 2 ? 25000 : 40000);
                    Function.Call(THS.TASK_FOLLOW_NAV_MESH_TO_COORD, h.Ped.Handle, stand.X + 0.8f, stand.Y, stand.Z, 2f, 12000, 0.5f, 0, 0f);
                    Delay(3500, () => { if (hs.DoorsStep == 3 && PedExists(h.Ped) && !h.Ped.IsDead) Function.Call(PM.TASK_START_SCENARIO_IN_PLACE, h.Ped.Handle, "WORLD_HUMAN_STAND_MOBILE", 0, true); });
                    if (_enabled && _npcVoices) SayLine(h.Ped, "crew_hacker", 1, true);
                    return true;
                }
                if (_toolDrill <= 0) { HelpText("You need a drill (Thief menu > Tools) or the hacker."); return true; }
                HelpText("Press ~INPUT_DETONATE~ to drill the lock");
                if (!PressedG()) return true;
                _toolDrill--; SaveThiefTools();
                FaceTowards(p, hs.Truck.Position);
                _workMethod = 2;
                _workStage = 0;
                BeginWork(ThWork.Safe, p, 35000, "anim@heists@fleeca_bank@drilling", "drill_straight_idle", "WORLD_HUMAN_WELDING");
                AttachWorkProp(p, "hei_prop_heist_drill");
                _truckDrill = true;
                return true;
            }
            if (hs.Bags >= 2) return false;
            HelpText("Press ~INPUT_CONTEXT~ to take a bag (" + (2 - hs.Bags) + " left)");
            if (PressedE()) BeginWork(ThWork.SafeGrab, p, 6000, "anim@heists@ornate_bank@grab_cash", "grab", "PROP_HUMAN_BUM_BIN");
            return true;
        }

        private bool _truckDrill;

        private void PlantTruckCharge(HeistState hs)
        {
            hs.DoorsStep = 2;
            hs.DoorsUntil = Game.GameTime + 6000;
            int h = HashKey("hei_prop_heist_thermite");
            if (!Function.Call<bool>(TH.IS_MODEL_IN_CDIMAGE, h)) h = HashKey("prop_bomb_01_s");
            Function.Call(EN.REQUEST_MODEL, h);
            if (Function.Call<bool>(EN.HAS_MODEL_LOADED, h))
            {
                Vector3 at = hs.Truck.Position;
                hs.Charge = Function.Call<int>(TS.CREATE_OBJECT, h, at.X, at.Y, at.Z + 2f, false, false, false);
                if (hs.Charge != 0)
                {
                    Function.Call(TS.SET_ENTITY_COLLISION, hs.Charge, false, false);
                    Function.Call(TS.ATTACH_ENTITY_TO_ENTITY, hs.Charge, hs.Truck.Handle, 0, 0f, -2.4589f, 1.2195f, 0f, 0f, 0f, false, false, false, false, 2, true, 0);
                }
                Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, h);
            }
            foreach (CrewMember c in _crew)
                if (c != null && !c.Down && PedExists(c.Ped) && !c.Ped.IsDead && _enabled && _npcVoices) { SayLine(c.Ped, "crew", 7, true); break; }   // "Stand back! It's going to blow!"
        }

        /// <summary>WorkFrame: the drill went through the truck's lock, or a bag is taken.</summary>
        private bool TruckWorkDone(Ped p, ThWork w)
        {
            HeistState hs = _hs;
            if (hs == null || hs.Kind != HeistTarget.Truck) return false;
            if (w == ThWork.Safe && _truckDrill) { _truckDrill = false; DeleteObject(ref _workProp); OpenTruckDoors(hs); HeardCall(hs.Truck.Position, 2, 25f, 50); return true; }
            if (w == ThWork.SafeGrab)
            {
                hs.Bags++;
                AddLoot(30000 + _rng.Next(20001), VehExists(hs.Truck) ? hs.Truck.Position : p.Position, 150f);
                if (hs.Bags >= 2) { RemoveBlip(ref hs.TruckBlip); HeistSiteDone(); }
                return true;
            }
            return false;
        }

        private void CleanUpTruck(HeistState hs)
        {
            RemoveBlip(ref hs.TruckBlip);
            DeleteObject(ref hs.Charge);
            if (hs.TruckLoading) { Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, hs.TruckModel); Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, hs.GuardModel); }
            Ped p = PlayerPed();
            foreach (Ped g in new[] { hs.Guard1, hs.Guard2 })
            {
                if (!PedExists(g)) continue;
                Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, g.Handle, false);
                if (!PedExists(p) || g.Position.DistanceTo(p.Position) > 80f) WithHandle(TH.DELETE_PED, g.Handle);
                else WithHandle(EN.SET_PED_AS_NO_LONGER_NEEDED, g.Handle);
            }
            if (VehExists(hs.Truck)) WithHandle(EN.SET_VEHICLE_AS_NO_LONGER_NEEDED, hs.Truck.Handle);
            hs.Truck = null;
            _truckDrill = false;
        }
    }
}
