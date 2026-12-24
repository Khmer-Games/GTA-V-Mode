// KhmerVoice - seatbelt (menu: Vehicle > Seatbelt, KhmerVoice.ini [Player] Seatbelt). With it on, you stay in your
// seat in a crash instead of flying through the windscreen (the game's ped config flag 32, "fly through windscreen").
using GTA;
using GTA.Native;

namespace KhmerVoice
{
    internal static class SB
    {
        public const Hash SET_PED_CONFIG_FLAG = (Hash)0x1913FE4CBF41C463;
        public const Hash IS_PED_IN_ANY_VEHICLE = (Hash)0x997ABD671D25CA0B;
    }

    public partial class KhmerVoiceScript
    {
        private const int FlyThroughWindscreen = 32;
        private bool _seatbelt = true;
        private bool _seatbeltApplied;     // the mod changed the flag, so it puts it back when turned off or stopped
        private bool _wasInVehicle;

        private void LoadSeatbeltSettings(ScriptSettings s)
        {
            _seatbelt = s.GetValue("Player", "Seatbelt", _seatbelt);
        }

        private void SetSeatbelt(bool on)
        {
            _seatbelt = on;
            ApplySeatbelt(true);
            Notify("Seatbelt: " + (on ? "~g~ON" : "~r~OFF"));
        }

        /// <summary>Called once a second: switching character or dying gives the game's default back.</summary>
        private void ApplySeatbelt(bool force)
        {
            Ped p = PlayerPed();
            if (!PedExists(p)) return;
            bool inCar = Function.Call<bool>(SB.IS_PED_IN_ANY_VEHICLE, p.Handle, false);
            if (_seatbelt)
            {
                Function.Call(SB.SET_PED_CONFIG_FLAG, p.Handle, FlyThroughWindscreen, false);
                _seatbeltApplied = true;
                if (inCar && !_wasInVehicle && !force) Notify("Seatbelt on");
            }
            else if (_seatbeltApplied)
            {
                Function.Call(SB.SET_PED_CONFIG_FLAG, p.Handle, FlyThroughWindscreen, true);
                _seatbeltApplied = false;
            }
            _wasInVehicle = inCar;
        }

        /// <summary>Script stopping: give the game its normal behaviour back.</summary>
        private void ResetSeatbelt()
        {
            if (!_seatbeltApplied) return;
            Ped p = PlayerPed();
            if (PedExists(p)) Function.Call(SB.SET_PED_CONFIG_FLAG, p.Handle, FlyThroughWindscreen, true);
            _seatbeltApplied = false;
        }
    }
}
