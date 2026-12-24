// KhmerVoice - teleport (menu: Teleport). To the marker you put on the pause-menu map, or to well-known places.
// The game only has the ground loaded near you, so the player (or the car you're in) is frozen at the target,
// tried at a few heights while the ground loads, and then put down on it.
using GTA;
using GTA.Math;
using GTA.Native;

namespace KhmerVoice
{
    internal static class TP
    {
        public const Hash GET_ENTITY_COORDS = (Hash)0x3FEF770D40960D5A;
        public const Hash SET_ENTITY_COORDS_NO_OFFSET = (Hash)0x239A3351AC1DA385;
        public const Hash GET_GROUND_Z_FOR_3D_COORD = (Hash)0xC906A7DAB05C8D2B;
        public const Hash REQUEST_COLLISION_AT_COORD = (Hash)0x07503F7948F491A7;
        public const Hash FREEZE_ENTITY_POSITION = (Hash)0x428CA6DBD1094446;
        public const Hash IS_PED_IN_ANY_VEHICLE = (Hash)0x997ABD671D25CA0B;
        public const Hash IS_WAYPOINT_ACTIVE = (Hash)0x1DD1F58F493F1DA5;
        public const Hash GET_FIRST_BLIP_INFO_ID = (Hash)0x1BEDE233E6CD2A1F;
        public const Hash GET_BLIP_INFO_ID_COORD = (Hash)0xFA7C7F0AADF25D09;
        public const Hash DOES_ENTITY_EXIST = (Hash)0x7239B21A38F536BA;
    }

    public partial class KhmerVoiceScript
    {
        // Places across the map (x, y, a height near the ground; the ground is found on arrival).
        private static readonly string[] PlaceNames =
        {
            "Michael's house", "Franklin's house", "Trevor's trailer", "Airport (LSIA)", "Maze Bank Tower roof",
            "Vinewood sign", "Del Perro Pier", "Mission Row police", "Pillbox hospital", "Sandy Shores airfield",
            "Mount Chiliad top", "Paleto Bay",
        };
        private static readonly float[][] PlaceXyz =
        {
            new[] { -813.6f, 179.5f, 72.2f }, new[] { 7.9f, 548.1f, 175.6f }, new[] { 1985.9f, 3812.2f, 32.3f },
            new[] { -1336.0f, -3044.0f, 13.9f }, new[] { -75.0f, -818.2f, 326.2f }, new[] { 711.4f, 1197.8f, 348.5f },
            new[] { -1850.1f, -1232.0f, 13.0f }, new[] { 425.1f, -979.6f, 30.7f }, new[] { 298.0f, -584.0f, 43.3f },
            new[] { 1747.0f, 3273.7f, 41.1f }, new[] { 501.8f, 5604.5f, 797.9f }, new[] { -111.0f, 6463.0f, 31.6f },
        };
        // Heights tried while the ground at the target loads (the place's own height goes first when known).
        private static readonly float[] TeleportHeights = { 100, 150, 50, 0, 200, 250, 300, 350, 400, 450, 500, 550, 600, 650, 700, 750, 800, 850 };

        private int _placeIdx;
        private bool _tpActive, _tpWaiting;
        private int _tpEntity, _tpTry, _tpNext, _tpUntil;
        private float _tpX, _tpY, _tpHint;
        private string _tpName;

        private void TeleportToMarker()
        {
            if (!Function.Call<bool>(TP.IS_WAYPOINT_ACTIVE)) { Notify("Put a marker on the map first: pause > Map > pick a place > Enter"); return; }
            int blip = Function.Call<int>(TP.GET_FIRST_BLIP_INFO_ID, 8);   // 8 = the waypoint marker
            if (blip == 0 || !Function.Call<bool>(EN.DOES_BLIP_EXIST, blip)) { Notify("Couldn't find the map marker"); return; }
            Vector3 c = Function.Call<Vector3>(TP.GET_BLIP_INFO_ID_COORD, blip);
            StartTeleport(c.X, c.Y, float.NaN, "the map marker");
        }

        private void TeleportToPlace()
        {
            float[] p = PlaceXyz[_placeIdx];
            StartTeleport(p[0], p[1], p[2], PlaceNames[_placeIdx]);
        }

        private void StartTeleport(float x, float y, float hint, string name)
        {
            if (_tpActive) return;
            Ped player = PlayerPed();
            if (!PedExists(player)) return;
            int ent = player.Handle;
            if (Function.Call<bool>(TP.IS_PED_IN_ANY_VEHICLE, ent, false))
            {
                Vehicle v = Function.Call<Vehicle>(N.GET_VEHICLE_PED_IS_IN, ent, false);
                if (v != null && v.Handle != 0) ent = v.Handle;   // take the car (and everyone in it) along
            }
            _tpEntity = ent; _tpX = x; _tpY = y; _tpHint = hint; _tpName = name;
            _tpTry = float.IsNaN(hint) ? 0 : -1;
            _tpWaiting = false;
            _tpNext = 0;
            _tpUntil = Game.GameTime + 8000;
            _tpActive = true;
            Function.Call(TP.FREEZE_ENTITY_POSITION, ent, true);
        }

        /// <summary>Called every frame from UpdateCheats: one height at a time, ~120 ms each for the ground to load.</summary>
        private void UpdateTeleport(int now)
        {
            if (!_tpActive || now < _tpNext) return;
            if (!Function.Call<bool>(TP.DOES_ENTITY_EXIST, _tpEntity)) { _tpActive = false; return; }
            float z = _tpTry < 0 ? _tpHint + 5f : TeleportHeights[System.Math.Min(_tpTry, TeleportHeights.Length - 1)];
            if (!_tpWaiting)
            {
                Function.Call(TP.REQUEST_COLLISION_AT_COORD, _tpX, _tpY, z);
                Function.Call(TP.SET_ENTITY_COORDS_NO_OFFSET, _tpEntity, _tpX, _tpY, z, false, false, true);
                _tpWaiting = true;
                _tpNext = now + 120;
                return;
            }
            _tpWaiting = false;
            var ground = new OutputArgument();
            if (Function.Call<bool>(TP.GET_GROUND_Z_FOR_3D_COORD, _tpX, _tpY, z, ground, false, false))
            {
                FinishTeleport(ground.GetResult<float>() + 1f, true);
                return;
            }
            _tpTry++;
            if (_tpTry >= TeleportHeights.Length || now > _tpUntil)
                FinishTeleport(float.IsNaN(_tpHint) ? 850f : _tpHint + 2f, false);   // no ground found: stay up high (parachute or fall)
        }

        private void FinishTeleport(float z, bool onGround)
        {
            Function.Call(TP.SET_ENTITY_COORDS_NO_OFFSET, _tpEntity, _tpX, _tpY, z, false, false, true);
            Function.Call(TP.FREEZE_ENTITY_POSITION, _tpEntity, false);
            _tpActive = false;
            Notify("Teleported to ~b~" + _tpName + (onGround ? "" : " ~c~(the ground didn't load in time)"));
        }

        /// <summary>Script stopping mid-teleport: never leave the player frozen in the air.</summary>
        private void CancelTeleport()
        {
            if (!_tpActive) return;
            if (Function.Call<bool>(TP.DOES_ENTITY_EXIST, _tpEntity)) Function.Call(TP.FREEZE_ENTITY_POSITION, _tpEntity, false);
            _tpActive = false;
        }

        private string PositionText()
        {
            Ped player = PlayerPed();
            if (!PedExists(player)) return "";
            Vector3 c = Function.Call<Vector3>(TP.GET_ENTITY_COORDS, player.Handle, true);
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "X {0:0}  Y {1:0}  Z {2:0}", c.X, c.Y, c.Z);
        }
    }
}
