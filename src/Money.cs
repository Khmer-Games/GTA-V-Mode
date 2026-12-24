// KhmerVoice - Add money (menu: Player > Add money). Story Mode only: raises the cash of the character you are
// playing (Michael, Franklin or Trevor) through the game's own story-mode cash stats.
using GTA;
using GTA.Native;

namespace KhmerVoice
{
    internal static class MN
    {
        public const Hash STAT_GET_INT = (Hash)0x767FBC2AC802EF3D;
        public const Hash STAT_SET_INT = (Hash)0xB3271D7AB655B441;
        public const Hash GET_ENTITY_MODEL = (Hash)0x9F47B058362C84B5;
    }

    public partial class KhmerVoiceScript
    {
        private static readonly int[] MoneyAmounts = { 10000, 100000, 1000000, 10000000 };
        private int _moneyIdx = 1;

        private string MoneyLabel() { return "< $" + MoneyAmounts[_moneyIdx].ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " >"; }

        /// <summary>The story character's cash stat: SP0 Michael, SP1 Franklin, SP2 Trevor (null for anyone else).</summary>
        private string CashStat()
        {
            Ped p = PlayerPed();
            if (!PedExists(p)) return null;
            int model = Function.Call<int>(MN.GET_ENTITY_MODEL, p.Handle);
            if (model == HashKey("player_zero")) return "SP0_TOTAL_CASH";
            if (model == HashKey("player_one")) return "SP1_TOTAL_CASH";
            if (model == HashKey("player_two")) return "SP2_TOTAL_CASH";
            return null;
        }

        private void AddMoney()
        {
            string stat = CashStat();
            if (stat == null) { Notify("Add money works while you play Michael, Franklin or Trevor"); return; }
            int key = HashKey(stat);
            var cash = new OutputArgument();
            if (!Function.Call<bool>(MN.STAT_GET_INT, key, cash, -1)) { Notify("Couldn't read your cash"); return; }
            long now = cash.GetResult<int>();
            long next = System.Math.Min(int.MaxValue, now + MoneyAmounts[_moneyIdx]);
            Function.Call(MN.STAT_SET_INT, key, (int)next, true);
            Notify("Added ~g~$" + (next - now).ToString("N0", System.Globalization.CultureInfo.InvariantCulture) +
                   "~s~. Cash: $" + next.ToString("N0", System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}
