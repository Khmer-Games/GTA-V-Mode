// KhmerVoice - digital speedometer (menu: Vehicle > Speedometer / Speed unit; KhmerVoice.ini [Player] Speedometer, SpeedUnit).
// While you sit in a vehicle it shows a modern digital dash on the right of the screen, above the game's own car and
// street names and race timers: a P R N D strip, the speed in big digits (km/h or mph) and a 20-segment bar that fills
// with the speed against the vehicle's top speed (green, amber, red). It moves in with the game's
// safe-zone setting, and hides with the game's HUD (HUD off in the settings, cutscenes, character switch) and while
// the phone is out (the phone takes the same corner).
using System;
using GTA;
using GTA.Math;
using GTA.Native;

namespace KhmerVoice
{
    internal static class SP
    {
        public const Hash GET_ENTITY_SPEED_VECTOR = (Hash)0x9A8D700A51CB7B0D;
        public const Hash IS_HUD_HIDDEN = (Hash)0xA86478C6958735C5;
        public const Hash IS_RADAR_HIDDEN = (Hash)0x157F93B036700462;
        public const Hash IS_HUD_PREFERENCE_SWITCHED_ON = (Hash)0x1930DFA731813EC4;
        public const Hash IS_PED_RUNNING_MOBILE_PHONE_TASK = (Hash)0x2AFE52F782F25775;
        public const Hash GET_SAFE_ZONE_SIZE = (Hash)0xBAF107B6BB2C97F0;
        public const Hash SET_TEXT_CENTRE = (Hash)0xC02F4DBFB51D988B;
        public const Hash GET_VEHICLE_ESTIMATED_MAX_SPEED = (Hash)0x53AF99BAA671CA47;
        public const Hash GET_IS_VEHICLE_ENGINE_RUNNING = (Hash)0xAE31E7DF9B5B132E;
    }

    public partial class KhmerVoiceScript
    {
        private bool _speedometer = true;
        private bool _speedMph;

        private void LoadSpeedometerSettings(ScriptSettings s)
        {
            _speedometer = s.GetValue("Player", "Speedometer", _speedometer);
            _speedMph = string.Equals((s.GetValue("Player", "SpeedUnit", "kmh") ?? "").Trim(), "mph", StringComparison.OrdinalIgnoreCase);
        }

        private void SetSpeedometer(bool on)
        {
            _speedometer = on;
            Notify("Speedometer: " + (on ? "~g~ON" : "~r~OFF"));
        }

        private void ToggleSpeedUnit()
        {
            _speedMph = !_speedMph;
            Notify("Speed unit: " + SpeedUnitText());
        }

        private string SpeedUnitText() { return _speedMph ? "mph" : "km/h"; }

        /// <summary>Every frame (the game is not paused): the speed of the vehicle the player sits in.</summary>
        private void UpdateSpeedometer()
        {
            if (!_speedometer) return;
            Ped p = PlayerPed();
            if (!PedExists(p) || !Function.Call<bool>(SB.IS_PED_IN_ANY_VEHICLE, p.Handle, false)) return;
            if (!Function.Call<bool>(SP.IS_HUD_PREFERENCE_SWITCHED_ON) || Function.Call<bool>(SP.IS_HUD_HIDDEN) || Function.Call<bool>(SP.IS_RADAR_HIDDEN)
                || Function.Call<bool>(LS.IS_CUTSCENE_PLAYING) || Function.Call<bool>(EN.IS_PLAYER_SWITCH_IN_PROGRESS)
                || Function.Call<bool>(SP.IS_PED_RUNNING_MOBILE_PHONE_TASK, p.Handle)) return;
            Vehicle v = Function.Call<Vehicle>(N.GET_VEHICLE_PED_IS_IN, p.Handle, false);
            if (!VehExists(v)) return;

            float metresPerSecond = Function.Call<float>(EN.GET_ENTITY_SPEED, v.Handle);
            int speed = (int)Math.Round(metresPerSecond * (_speedMph ? 2.236936f : 3.6f));
            float top = Function.Call<float>(SP.GET_VEHICLE_ESTIMATED_MAX_SPEED, v.Handle);
            float fill = metresPerSecond / (top > 5f ? top : 60f);
            char gear = !Function.Call<bool>(SP.GET_IS_VEHICLE_ENGINE_RUNNING, v.Handle) ? 'P'
                : Function.Call<Vector3>(SP.GET_ENTITY_SPEED_VECTOR, v.Handle, true).Y < -0.5f ? 'R'   // backwards, faster than 2 km/h
                : metresPerSecond < 0.6f ? 'N' : 'D';
            DrawSpeedometer(speed, fill, gear);
        }

        private void DrawSpeedometer(int speed, float fill, char gear)
        {
            // A slim dark panel on the right, its bottom edge at 0.77 of the screen: clear of the car / area / street names
            // and the race timer bars the game stacks up from the bottom-right corner. The game's safe-zone setting (0.9-1.0)
            // pulls its HUD in from the edges; the panel moves in with it.
            float size = Function.Call<float>(SP.GET_SAFE_ZONE_SIZE);
            float m = size >= 0.8f && size <= 1f ? (1f - size) / 2f : 0f;
            const float w = 0.125f, h = 0.092f;
            float cx = 0.9125f - m, cy = 0.724f - m;
            float left = cx - w / 2, right = cx + w / 2, topY = cy - h / 2, bottom = cy + h / 2;
            Function.Call(CM.DRAW_RECT, cx, cy, w, h, 8, 12, 20, 180, false);
            Function.Call(CM.DRAW_RECT, cx, topY + 0.0015f, w, 0.003f, 0, 200, 220, 230, false);   // teal accent line

            // P R N D, the active one lit
            const string gears = "PRND";
            for (int i = 0; i < gears.Length; i++)
            {
                bool on = gears[i] == gear;
                DrawText(gears[i].ToString(), left + 0.009f + i * 0.0115f, topY + 0.008f, 0.32f,
                    on ? 80 : 150, on ? 230 : 150, on ? 255 : 160, on ? 255 : 120, false, 0f);
            }
            DrawText(SpeedUnitText(), 0f, topY + 0.008f, 0.3f, 170, 175, 185, 255, true, right - 0.007f);

            // the speed, big and centred
            DrawTextCentred(speed.ToString(), cx, topY + 0.016f, 0.95f, 255, 255, 255, 255);

            // 20 segments: lit up to the share of the vehicle's top speed - green, then amber, then red
            const int n = 20;
            const float gap = 0.0012f, segH = 0.007f;
            float inner = w - 0.016f, segW = (inner - (n - 1) * gap) / n, segY = bottom - 0.011f;
            int lit = fill <= 0f ? 0 : Math.Min(n, Math.Max(1, (int)Math.Ceiling(fill * n)));
            for (int i = 0; i < n; i++)
            {
                float x = left + 0.008f + segW / 2 + i * (segW + gap);
                float f = (i + 1) / (float)n;
                if (i < lit)
                {
                    if (f <= 0.6f) Function.Call(CM.DRAW_RECT, x, segY, segW, segH, 60, 220, 170, 240, false);
                    else if (f <= 0.85f) Function.Call(CM.DRAW_RECT, x, segY, segW, segH, 250, 195, 60, 240, false);
                    else Function.Call(CM.DRAW_RECT, x, segY, segW, segH, 240, 70, 60, 240, false);
                }
                else Function.Call(CM.DRAW_RECT, x, segY, segW, segH, 255, 255, 255, 30, false);
            }
        }

        private static void DrawTextCentred(string text, float x, float y, float scale, int r, int g, int b, int a)
        {
            Function.Call(CM.SET_TEXT_FONT, 4);
            Function.Call(CM.SET_TEXT_SCALE, scale, scale);
            Function.Call(CM.SET_TEXT_COLOUR, r, g, b, a);
            Function.Call(SP.SET_TEXT_CENTRE, true);
            Function.Call(CM.BEGIN_TEXT_COMMAND_DISPLAY_TEXT, "STRING");
            Function.Call(CM.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text);
            Function.Call(CM.END_TEXT_COMMAND_DISPLAY_TEXT, x, y, 0);
        }
    }
}
