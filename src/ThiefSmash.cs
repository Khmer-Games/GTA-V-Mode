// KhmerVoice - smash-open crimes and the thief's tools (thief menu > Smash & grab / Tools). With thief mode on:
//  - G at a parking meter, newspaper box, payphone or vending machine pries it open for coins (a crowbar is quicker);
//  - G at a cash register outside the game's own robbable shops pries the till open (the game keeps those 19 shops);
//  - G at a parked car with something on the seat smashes the window and grabs it (the car alarm may go off);
//  - a wall safe in a burgled house, or the boss's "shop safe" job (a safe the mod puts in the shop's back room): it opens
//    with a stethoscope (quiet), a drill (loud) or a thermal charge (fast, but the alarm goes off);
//  - G at a house door kicks it in (quicker than the lock, but loud).
// Tools are bought from the thief menu with the character's own money and kept in Documents\KhmerVoice\thief-tools.txt.
// Never touched: the game's shop clerks and tills in its 19 robbable shops, mission entities, the player's own car.
using System;
using System.Collections.Generic;
using System.IO;
using GTA;
using GTA.Math;
using GTA.Native;

namespace KhmerVoice
{
    /// <summary>Natives of the smash-open crimes (every hash checked against ScriptHookVDotNet Enhanced's Hash enum).</summary>
    internal static class TS
    {
        public const Hash IS_ENTITY_VISIBLE = (Hash)0x47D6F43D77935C75;
        public const Hash CREATE_MODEL_SWAP = (Hash)0x92C47782FDA8B2A3;
        public const Hash REMOVE_MODEL_SWAP = (Hash)0x033C0F9A64E229AE;
        public const Hash SMASH_VEHICLE_WINDOW = (Hash)0x9E5B5E4D2CCD2259;
        public const Hash IS_VEHICLE_WINDOW_INTACT = (Hash)0x46E571A0E20D01F1;
        public const Hash START_VEHICLE_ALARM = (Hash)0xB8FF7AB45305C345;
        public const Hash GET_VEHICLE_NUMBER_OF_PASSENGERS = (Hash)0x24CB2137731FFE89;
        public const Hash IS_VEHICLE_STOPPED = (Hash)0x5721B434AD84D57A;
        public const Hash GET_IS_VEHICLE_ENGINE_RUNNING = (Hash)0xAE31E7DF9B5B132E;
        public const Hash GET_PLAYERS_LAST_VEHICLE = (Hash)0xB6997A7EB3F5C8C0;
        public const Hash IS_PED_GETTING_INTO_A_VEHICLE = (Hash)0xBB062B2B5722478E;
        public const Hash GET_ENTITY_BONE_INDEX_BY_NAME = (Hash)0xFB71170B7E76ACBA;
        public const Hash GET_WORLD_POSITION_OF_ENTITY_BONE = (Hash)0x44A8FCB8ED227738;
        public const Hash ATTACH_ENTITY_TO_ENTITY = (Hash)0x6B9BBD38AB0796DF;
        public const Hash GET_PED_BONE_INDEX = (Hash)0x3F428D08BE5AAE31;
        public const Hash DETACH_ENTITY = (Hash)0x961AC54BF0613F5D;
        public const Hash CREATE_OBJECT = (Hash)0x509D5878EB39E842;
        public const Hash DELETE_OBJECT = (Hash)0x539E0AE3E6634B9F;
        public const Hash PLACE_OBJECT_ON_GROUND_PROPERLY = (Hash)0x58A850EAEE20FAA3;
        public const Hash SET_ENTITY_COLLISION = (Hash)0x1A9205C1B9EE827F;
        public const Hash START_EXPENSIVE_SYNCHRONOUS_SHAPE_TEST_LOS_PROBE = (Hash)0x377906D8A31E5586;
        public const Hash GET_SHAPE_TEST_RESULT = (Hash)0x3D87450E15D98694;
        public const Hash GET_GROUND_Z_FOR_3D_COORD = (Hash)0xC906A7DAB05C8D2B;
        public const Hash HAS_PED_GOT_WEAPON = (Hash)0x8DECB02F88F428BC;
        public const Hash IS_HELP_MESSAGE_BEING_DISPLAYED = (Hash)0x4D79439A6B55AC67;
        public const Hash GET_OFFSET_FROM_ENTITY_IN_WORLD_COORDS = (Hash)0x1899F328B0E12848;
        public const Hash GET_ENTITY_HEALTH = (Hash)0xEEF059FAD016D209;
        public const Hash GET_ENTITY_MAX_HEALTH = (Hash)0x15D757606D170C3C;
        public const Hash SET_ENTITY_HEALTH = (Hash)0x6B76DC1F3AE6E6A3;
        public const Hash SET_ENTITY_COORDS_NO_OFFSET = (Hash)0x239A3351AC1DA385;
        public const Hash SET_CURRENT_PED_WEAPON = (Hash)0xADF692B254977C0C;
        public const Hash REMOVE_ALL_PED_WEAPONS = (Hash)0xF25DF915FA38C5F3;
    }

    internal enum SmashKind { None, Meter, News, Phone, Vend, Till }

    /// <summary>Something lying on the passenger seat of a parked car, waiting to be grabbed.</summary>
    internal sealed class CarLoot
    {
        public Vehicle Car; public int Prop, Item;
    }

    public partial class KhmerVoiceScript
    {
        // ---- what can be pried open (model names; hashed once) ----
        private static readonly string[][] SmashModelNames =
        {
            null,
            new[] { "prop_parknmeter_01", "prop_parknmeter_02" },
            new[] { "prop_news_disp_01a", "prop_news_disp_02a", "prop_news_disp_02b", "prop_news_disp_02c", "prop_news_disp_02d", "prop_news_disp_02e", "prop_news_disp_03a", "prop_news_disp_03c", "prop_news_disp_05a", "prop_news_disp_06a" },
            new[] { "prop_phonebox_01a", "prop_phonebox_01b", "prop_phonebox_01c", "prop_phonebox_02", "prop_phonebox_03", "prop_phonebox_04" },
            new[] { "prop_vend_soda_01", "prop_vend_soda_02", "prop_vend_snak_01", "prop_vend_water_01", "prop_vend_coffe_01", "prop_vend_fags_01" },
            new[] { "prop_till_01", "prop_till_02", "prop_till_03" },
        };
        private static readonly string[] SmashNames = { "", "parking meter", "newspaper box", "payphone", "vending machine", "cash register" };
        private static readonly float[] SmashRadius = { 0, 1.3f, 1.3f, 1.4f, 1.6f, 1.4f };
        private static readonly string[] CarLootNames = { "wallet", "handbag", "shopping bags", "briefcase", "tablet" };
        private static readonly string[] CarLootModels = { "prop_ld_wallet_01", "prop_ld_handbag", "prop_cs_shopping_bag", "prop_ld_case_01", "prop_cs_tablet" };

        // the spot in each shop's back room where the game's clerk runs to (same order as ThShops): the safe goes on a wall near it
        private static readonly ThSpot[] ThBackRooms =
        {
            new ThSpot(-709.80f, -907.14f, 18.22f, 291.65f, ""), new ThSpot(-41.81f, -1749.69f, 28.42f, 214.65f, ""),
            new ThSpot(1159.68f, -314.25f, 68.21f, 232.63f, ""), new ThSpot(1707.30f, 4918.31f, 41.06f, 24.92f, ""),
            new ThSpot(-1828.91f, 799.61f, 137.18f, 247.12f, ""), new ThSpot(1168.97f, 2719.12f, 36.06f, 136.59f, ""),
            new ThSpot(-2962.98f, 391.98f, 14.04f, 176.12f, ""), new ThSpot(-1218.28f, -915.71f, 10.33f, 43.80f, ""),
            new ThSpot(1130.15f, -979.28f, 45.42f, 269.26f, ""), new ThSpot(-1479.16f, -375.03f, 38.16f, 36.54f, ""),
            new ThSpot(-3249.11f, 1006.56f, 11.83f, 191.59f, ""), new ThSpot(-3047.51f, 588.98f, 6.91f, 178.88f, ""),
            new ThSpot(543.08f, 2663.97f, 41.16f, 228.43f, ""), new ThSpot(2549.85f, 387.16f, 107.62f, 197.30f, ""),
            new ThSpot(2671.35f, 3283.14f, 54.24f, 296.54f, ""), new ThSpot(1733.97f, 6421.50f, 34.04f, 130.95f, ""),
            new ThSpot(1958.92f, 3746.27f, 31.34f, 73.62f, ""), new ThSpot(30.57f, -1339.78f, 28.49f, 110.77f, ""),
            new ThSpot(376.30f, 331.82f, 102.57f, 52.01f, ""),
        };

        private int[][] _smashModels;
        private int _smashGroup, _smashObj, _smashModel;
        private SmashKind _smashKind;
        private bool _smashStreet = true, _smashCarsOn = true, _smashTills = true;
        private readonly Dictionary<string, int> _smashUntil = new Dictionary<string, int>();
        private readonly List<int> _smashTimes = new List<int>();   // street props in the last 10 minutes (no farming)
        private int _nextSmashPrune;

        // ---- parked cars with something on the seat ----
        private readonly List<CarLoot> _carLoot = new List<CarLoot>();
        private readonly HashSet<int> _carSeen = new HashSet<int>();
        private int _nextCarSeed;
        private CarLoot _carNear;
        private int _carNearWindow;

        // ---- tills the player pried (the game shows them damaged until the player is far away) ----
        private readonly List<Vector3> _tillSwaps = new List<Vector3>();

        // ---- the shop safe ----
        private int _safeObj, _safeCash, _safeInterior, _workProp, _workMethod, _workStage;
        private bool _safeOpen, _safePlaced;
        private Vector3 _safePos;
        private float _safeHeading;
        private int _smashGoal, _smashCount;

        // ---- tools ----
        private int _toolDrill, _toolThermal;
        private bool _toolStetho, _toolScanner, _toolsLoaded;
        private int _thCallerBlip;

        // ------------------------------------------------------------ tools

        private static string ToolsFile() { return Path.Combine(MissionDir(), "thief-tools.txt"); }

        private void LoadThiefTools()
        {
            if (_toolsLoaded) return;
            _toolsLoaded = true;
            try
            {
                if (!File.Exists(ToolsFile())) return;
                foreach (string line in File.ReadAllLines(ToolsFile()))
                {
                    string[] kv = line.Split('=');
                    if (kv.Length != 2) continue;
                    int n;
                    if (!int.TryParse(kv[1].Trim(), out n)) continue;
                    switch (kv[0].Trim().ToLowerInvariant())
                    {
                        case "drill": _toolDrill = Math.Max(0, Math.Min(6, n)); break;
                        case "thermal": _toolThermal = Math.Max(0, Math.Min(5, n)); break;
                        case "stethoscope": _toolStetho = n > 0; break;
                        case "scanner": _toolScanner = n > 0; break;
                    }
                }
            }
            catch (Exception ex) { LogError("thief-tools", ex); }
        }

        private void SaveThiefTools()
        {
            try
            {
                File.WriteAllLines(ToolsFile(), new[] { "drill=" + _toolDrill, "thermal=" + _toolThermal, "stethoscope=" + (_toolStetho ? 1 : 0), "scanner=" + (_toolScanner ? 1 : 0) });
            }
            catch (Exception ex) { LogError("thief-tools", ex); }
        }

        private void AddToolsMenu(List<MenuItem> m)
        {
            LoadThiefTools();
            m.Add(Head("Smash & grab"));
            m.Add(Toggle("Meters, news boxes, phones, vending (G)", () => _smashStreet, v => _smashStreet = v));
            m.Add(Toggle("Bags in parked cars (G)", () => _smashCarsOn, v => { _smashCarsOn = v; if (!v) ClearCarLoot(); }));
            m.Add(Toggle("Cash registers (G)", () => _smashTills, v => _smashTills = v));
            m.Add(Act("Mark targets near me", MarkSmashTargets));
            m.Add(Head("Tools"));
            m.Add(Act("Crowbar ($250)", () => BuyTool(0), () => HasCrowbar(PlayerPed()) ? "~g~have it" : ""));
            m.Add(Act("Stethoscope ($900, quiet safes)", () => BuyTool(1), () => _toolStetho ? "~g~have it" : ""));
            m.Add(Act("Power drill ($3,500, 6 uses)", () => BuyTool(2), () => _toolDrill > 0 ? "~g~" + _toolDrill + " uses" : ""));
            m.Add(Act("Thermal charge ($1,200)", () => BuyTool(3), () => _toolThermal > 0 ? "~g~" + _toolThermal + " / 5" : ""));
            m.Add(Act("Police scanner ($1,500)", () => BuyTool(4), () => _toolScanner ? "~g~have it" : ""));
        }

        private static readonly int[] ToolPrices = { 250, 900, 3500, 1200, 1500 };

        private void BuyTool(int which)
        {
            Ped p = PlayerPed();
            if (Wanted() > 0) { Notify("Lose the police first."); return; }
            switch (which)
            {
                case 0: if (HasCrowbar(p)) { Notify("You already have a crowbar."); return; } break;
                case 1: if (_toolStetho) { Notify("You already have a stethoscope."); return; } break;
                case 2: if (_toolDrill >= 6) { Notify("Your drill is as good as new."); return; } break;
                case 3: if (_toolThermal >= 5) { Notify("You can't carry more than five charges."); return; } break;
                case 4: if (_toolScanner) { Notify("You already have a police scanner."); return; } break;
            }
            int price = ToolPrices[which];
            if (!SpendThief(price))
            {
                OffscreenLine("tool_seller", 2, "male_a", "~y~Seller:~w~ ", false, "You don't have enough money for that.");
                return;
            }
            switch (which)
            {
                case 0: Function.Call(PM.GIVE_WEAPON_TO_PED, p.Handle, HashKey("WEAPON_CROWBAR"), 1, false, true); break;
                case 1: _toolStetho = true; break;
                case 2: _toolDrill = 6; break;
                case 3: _toolThermal++; break;
                case 4: _toolScanner = true; break;
            }
            SaveThiefTools();
            OffscreenLine("tool_seller", 1, "male_a", "~y~Seller:~w~ ", false, "Here's your tool. It's in your bag.");
            Notify("~g~Bought.~s~ -" + MoneyText(price));
        }

        /// <summary>Takes money from the story character (Michael, Franklin or Trevor). False when there isn't enough.</summary>
        private bool SpendThief(int amount)
        {
            string stat = CashStat();
            if (stat == null) { Notify("Only Michael, Franklin or Trevor can buy tools."); return false; }
            int cash = CashNow();
            if (cash < amount) return false;
            Function.Call(MN.STAT_SET_INT, HashKey(stat), cash - amount, true);
            return true;
        }

        private bool HasCrowbar(Ped p) { return PedExists(p) && Function.Call<bool>(TS.HAS_PED_GOT_WEAPON, p.Handle, HashKey("WEAPON_CROWBAR"), false); }

        private bool HasMeleeTool(Ped p)
        {
            foreach (string w in new[] { "WEAPON_HAMMER", "WEAPON_WRENCH", "WEAPON_BAT", "WEAPON_GOLFCLUB", "WEAPON_MACHETE", "WEAPON_HATCHET" })
                if (Function.Call<bool>(TS.HAS_PED_GOT_WEAPON, p.Handle, HashKey(w), false)) return true;
            return false;
        }

        /// <summary>How long prying takes: a crowbar is quickest, another melee weapon slower, bare hands slowest.</summary>
        private float ToolTimeFactor(Ped p) { return HasCrowbar(p) ? 1f : HasMeleeTool(p) ? 1.6f : 2.2f; }

        // ------------------------------------------------------------ finding targets (5 times a second)

        private void LoadSmashModels()
        {
            if (_smashModels != null) return;
            _smashModels = new int[SmashModelNames.Length][];
            for (int k = 1; k < SmashModelNames.Length; k++)
            {
                var list = new List<int>();
                foreach (string n in SmashModelNames[k]) { int h = HashKey(n); if (Function.Call<bool>(TH.IS_MODEL_IN_CDIMAGE, h)) list.Add(h); }
                _smashModels[k] = list.ToArray();
            }
        }

        private static readonly string[] SmashDicts =
        {
            "anim@scripted@player@mission@trn_ig1_loot@male@", "oddjobs@shop_robbery@rob_till", "missheist_jewel",
            "anim@heists@fleeca_bank@drilling", "mini@safe_cracking", "anim@heists@ornate_bank@thermal_charge", "anim@heists@ornate_bank@grab_cash",
            "missheistpaletoscore2",
        };

        private void RequestSmashDicts()
        {
            foreach (string d in SmashDicts) if (Function.Call<bool>(TH.DOES_ANIM_DICT_EXIST, d)) Function.Call(TH.REQUEST_ANIM_DICT, d);
        }

        private string SmashKey(SmashKind k, Vector3 v) { return (int)k + ":" + (int)Math.Round(v.X) + ":" + (int)Math.Round(v.Y) + ":" + (int)Math.Round(v.Z); }

        private bool SmashCooling(string key, int now) { int until; return _smashUntil.TryGetValue(key, out until) && now < until; }

        /// <summary>From AmbientThief: the prop or parked car next to the player that can be robbed.</summary>
        private void SmashScan(int now, Ped p)
        {
            LoadSmashModels();
            if (now >= _nextSmashPrune)
            {
                _nextSmashPrune = now + 60000;
                var old = new List<string>();
                foreach (var kv in _smashUntil) if (now >= kv.Value) old.Add(kv.Key);
                foreach (string k in old) _smashUntil.Remove(k);
                _smashTimes.RemoveAll(t => now - t > 600000);
                for (int i = _tillSwaps.Count - 1; i >= 0; i--)
                    if (_tillSwaps[i].DistanceTo(p.Position) > 150f) { RemoveTillSwap(_tillSwaps[i]); _tillSwaps.RemoveAt(i); }
            }
            UpdateCarLoot(now, p);

            bool free = _thFree || _job == ThiefJob.StreetSmash || _job == ThiefJob.CarSmash;
            if (!free || _work != ThWork.None || _inside || !OnFootStill(p) || Function.Call<bool>(TH.GET_RANDOM_EVENT_FLAG))
            {
                _smashObj = 0; _smashKind = SmashKind.None; _carNear = null;
                return;
            }
            // keep the target found before while the player is still next to it
            if (_smashObj != 0)
            {
                if (!Function.Call<bool>(N.DOES_ENTITY_EXIST, _smashObj) || EntityPos(_smashObj).DistanceTo(p.Position) > SmashRadius[(int)_smashKind] + 0.6f
                    || Function.Call<bool>(TH.HAS_OBJECT_BEEN_BROKEN, _smashObj, 0)) { _smashObj = 0; _smashKind = SmashKind.None; }
            }
            if (_smashObj == 0)
            {
                // one group of models per tick
                _smashGroup = _smashGroup % 5 + 1;
                var k = (SmashKind)_smashGroup;
                bool on = k == SmashKind.Till ? _smashTills : (_smashStreet || _job == ThiefJob.StreetSmash);
                if (on && (k != SmashKind.Till || !NearGameShop(p.Position)))
                {
                    Vector3 pos = p.Position;
                    foreach (int m in _smashModels[_smashGroup])
                    {
                        int obj = Function.Call<int>(TH.GET_CLOSEST_OBJECT_OF_TYPE, pos.X, pos.Y, pos.Z, SmashRadius[_smashGroup], m, false, false, false);
                        if (obj == 0 || Function.Call<bool>(TH.IS_ENTITY_A_MISSION_ENTITY, obj) || !Function.Call<bool>(TS.IS_ENTITY_VISIBLE, obj)) continue;
                        if (Function.Call<bool>(TH.HAS_OBJECT_BEEN_BROKEN, obj, 0) || SmashCooling(SmashKey(k, EntityPos(obj)), now)) continue;
                        _smashObj = obj; _smashModel = m; _smashKind = k;
                        break;
                    }
                }
            }
            // a parked car with loot: the front door next to the player
            _carNear = null;
            if (_smashObj == 0 && (_smashCarsOn || _job == ThiefJob.CarSmash) && !Function.Call<bool>(TS.IS_PED_GETTING_INTO_A_VEHICLE, p.Handle))
                foreach (CarLoot c in _carLoot)
                {
                    if (!VehExists(c.Car)) continue;
                    foreach (string bone in new[] { "door_pside_f", "door_dside_f" })
                    {
                        int b = Function.Call<int>(TS.GET_ENTITY_BONE_INDEX_BY_NAME, c.Car.Handle, bone);
                        if (b < 0) continue;
                        Vector3 at = Function.Call<Vector3>(TS.GET_WORLD_POSITION_OF_ENTITY_BONE, c.Car.Handle, b);
                        if (at.DistanceTo(p.Position) > 1.3f) continue;
                        _carNear = c;
                        _carNearWindow = bone == "door_pside_f" ? 1 : 0;
                        break;
                    }
                    if (_carNear != null) break;
                }
        }

        /// <summary>Near one of the game's 19 robbable shops (its own script owns those tills).</summary>
        private static readonly Vector3 LiquorAce = new Vector3(1392.6f, 3604.7f, 34.98f);
        private static readonly string[] ShopScripts = { "clothes_shop_sp", "hairdo_shop_sp", "gunclub_shop", "tattoo_shop", "carmod_shop" };

        private bool NearGameShop(Vector3 at)
        {
            foreach (ThSpot s in ThShops) if (s.Pos.DistanceTo(at) < 25f) return true;
            if (LiquorAce.DistanceTo(at) < 25f) return true;
            foreach (string sc in ShopScripts)
                if (Function.Call<int>(TH.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, HashKey(sc)) > 0) return true;   // its shopkeeper is near
            return false;
        }

        // ------------------------------------------------------------ the G prompt (every frame)

        /// <summary>A prompt that doesn't fight other scripts for the help box (vending machines and ATMs have their own).</summary>
        private void SmashPrompt(string text, bool shared)
        {
            if (shared)
            {
                DrawText(text.Replace("~INPUT_DETONATE~", "G").Replace("~INPUT_CONTEXT~", "E"), 0.36f, 0.86f, 0.42f, 255, 255, 255, 255, false, 0f);
                return;
            }
            HelpText(text);
        }

        /// <summary>From ThiefFrame: the prompt and the G key at a prop or a car. True when it showed something.</summary>
        private bool SmashFrame(int now, Ped p)
        {
            if (_smashObj != 0 && _smashKind != SmashKind.None)
            {
                bool shared = _smashKind == SmashKind.Vend;
                bool jobProp = _job == ThiefJob.StreetSmash && EntityPos(_smashObj).DistanceTo(_jobPos) < 160f;
                if (_smashKind != SmashKind.Till && _smashTimes.Count >= 12 && !jobProp) { SmashPrompt("Too many people saw you around here. Lie low for a while.", shared); return true; }
                SmashPrompt("Press ~INPUT_DETONATE~ to pry the " + SmashNames[(int)_smashKind] + " open", shared);
                if (!PressedG()) return true;
                if (Wanted() > 0) { Notify("Lose the police first."); return true; }
                StartPry(p, now);
                return true;
            }
            if (_carNear != null && VehExists(_carNear.Car))
            {
                bool quiet = !Function.Call<bool>(TS.IS_VEHICLE_WINDOW_INTACT, _carNear.Car.Handle, _carNearWindow);
                SmashPrompt("Press ~INPUT_DETONATE~ to " + (quiet ? "" : "smash the window and ") + "grab the " + CarLootNames[_carNear.Item], false);
                if (!PressedG()) return true;
                if (Wanted() > 0) { Notify("Lose the police first."); return true; }
                StartCarSmash(p, now, quiet);
                return true;
            }
            return false;
        }

        private void FaceTowards(Ped p, Vector3 at)
        {
            Vector3 d = at - p.Position;
            float h = (float)(Math.Atan2(-d.X, d.Y) * 180.0 / Math.PI);
            Function.Call(TH.SET_ENTITY_HEADING, p.Handle, h);
        }

        private void StartPry(Ped p, int now)
        {
            Vector3 at = EntityPos(_smashObj);
            FaceTowards(p, at);
            float f = ToolTimeFactor(p);
            if (HasCrowbar(p)) Function.Call(TS.SET_CURRENT_PED_WEAPON, p.Handle, HashKey("WEAPON_CROWBAR"), true);
            int baseMs;
            switch (_smashKind)
            {
                case SmashKind.Meter: baseMs = 4000; break;
                case SmashKind.News: baseMs = 3000; break;
                case SmashKind.Phone: baseMs = 5000; break;
                case SmashKind.Vend: baseMs = 8000; break;
                default: baseMs = 5000; break;   // till
            }
            _workIndex = _smashObj;
            _workAtm = (int)_smashKind;   // which kind of prop (read back when the work ends)
            _workMethod = _smashModel;
            if (_smashKind == SmashKind.Till)
            {
                BeginWork(ThWork.Till, p, (int)(baseMs * Math.Min(f, 1.6f)), "oddjobs@shop_robbery@rob_till", "loop", "PROP_HUMAN_BUM_BIN");
                Ped staff = null;
                foreach (Ped w in NativeNearbyPeds(p, 6f))
                    if (GoodWitness(w, p)) { staff = w; break; }
                WitnessCall(at, 1, staff);
            }
            else BeginWork(ThWork.Pry, p, (int)(baseMs * f), "anim@scripted@player@mission@trn_ig1_loot@male@", "loot_crowbar", "WORLD_HUMAN_HAMMERING");
            PlayerLine("thief_work", 1);   // "Come on, open up..."
            switch (_smashKind)
            {
                case SmashKind.Meter: case SmashKind.Phone: HeardCall(at, 1, 10f, 30, MachineLines); break;
                case SmashKind.News: HeardCall(at, 1, 6f, 0, MachineLines); break;   // only a cop who sees it
                case SmashKind.Vend: HeardCall(at, 1, 15f, 50, MachineLines); break;
                case SmashKind.Till: HeardCall(at, 1, 8f, 60, MachineLines); break;
            }
            _smashObj = 0;
        }

        /// <summary>WorkFrame: a meter, news box, payphone, vending machine or till is open.</summary>
        private void FinishPry(Ped p, int now, bool till)
        {
            var kind = (SmashKind)_workAtm;
            Vector3 at = _workPos;
            int obj = _workIndex;
            if (Function.Call<bool>(N.DOES_ENTITY_EXIST, obj)) at = EntityPos(obj);
            _smashUntil[SmashKey(kind, at)] = now + (kind == SmashKind.Till ? 48 : kind == SmashKind.Vend ? 45 : 30) * 60000;
            PlayerLine("thief_work", 3);   // "Got it!"
            if (till)
            {
                int amount = _workMethod == HashKey("prop_till_01") ? 60 + _rng.Next(91) : 80 + _rng.Next(221);
                if (_workMethod == HashKey("prop_till_01"))
                {
                    // looks forced from now on (and the game's own "break the till" can't pay for it again)
                    Function.Call(TS.CREATE_MODEL_SWAP, at.X, at.Y, at.Z, 0.3f, _workMethod, HashKey("prop_till_01_dam"), false);
                    _tillSwaps.Add(at);
                }
                AddLoot(amount, at, 120f);
                return;
            }
            int pay;
            switch (kind)
            {
                case SmashKind.Meter: pay = 8 + _rng.Next(28); break;
                case SmashKind.News: pay = 3 + _rng.Next(18); break;
                case SmashKind.Phone: pay = 10 + _rng.Next(51); break;
                default: pay = 40 + _rng.Next(111); break;
            }
            _smashTimes.Add(now);
            PayThief(pay, "Coins from the " + SmashNames[(int)kind] + ".");
            if (kind == SmashKind.Vend && _rng.Next(100) < 30)
            {
                int hp = Function.Call<int>(TS.GET_ENTITY_HEALTH, p.Handle), max = Function.Call<int>(TS.GET_ENTITY_MAX_HEALTH, p.Handle);
                Function.Call(TS.SET_ENTITY_HEALTH, p.Handle, Math.Min(max, hp + 20), 0, 0);
                Notify("A free drink, too.");
            }
            if (_job == ThiefJob.StreetSmash && at.DistanceTo(_jobPos) < 160f) SmashJobCount(p);
        }

        private void RemoveTillSwap(Vector3 at)
        {
            Function.Call(TS.REMOVE_MODEL_SWAP, at.X, at.Y, at.Z, 0.3f, HashKey("prop_till_01"), HashKey("prop_till_01_dam"), false);
        }

        /// <summary>Someone heard the noise (no need to see it): a cop close by gives the stars, else a person may phone.</summary>
        private static readonly int[] CarLines = { 1, 3, 4 }, MachineLines = { 2, 3, 4 }, BreakInLines = { 3, 4 };

        private void HeardCall(Vector3 scene, int stars, float radius, int chance) { HeardCall(scene, stars, radius, chance, BreakInLines); }

        private void HeardCall(Vector3 scene, int stars, float radius, int chance, int[] lines)
        {
            if (!_thWanted || Wanted() >= stars) return;
            Ped p = PlayerPed();
            foreach (Ped w in NativeNearbyPeds(p, radius + 10f))
                if (PedExists(w) && !w.IsDead && IsCopPed(w) && Sees(w, p)) { GiveWanted(stars, scene); return; }
            if (_rng.Next(100) >= chance) return;
            foreach (Ped w in NativeNearbyPeds(p, radius))
            {
                if (!GoodWitness(w, p)) continue;
                if (_enabled && _npcVoices) SayLine(w, "smash_witness", lines[_rng.Next(lines.Length)], true);
                WitnessCall(scene, stars, w);
                return;
            }
        }

        /// <summary>Someone who can phone the police: a person on foot, not a cop, not an animal, not the crew, a story
        /// friend or another script's character.</summary>
        private bool GoodWitness(Ped w, Ped p)
        {
            if (!PedExists(w) || w.IsDead || w.Handle == p.Handle || IsCopPed(w)) return false;
            if (Function.Call<int>(EN.GET_PED_TYPE, w.Handle) == 28 || Function.Call<bool>(TH.IS_PED_IN_ANY_VEHICLE, w.Handle, false)) return false;
            if (Function.Call<bool>(TH.IS_ENTITY_A_MISSION_ENTITY, w.Handle) && !_thRoles.ContainsKey(w.Handle)) return false;
            if (Function.Call<bool>(TC.IS_PED_GROUP_MEMBER, w.Handle, Function.Call<int>(PM.GET_PLAYER_GROUP, PlayerIdTh()))) return false;
            return true;
        }

        /// <summary>For 30 s, short-range marks on the robbable props around the player.</summary>
        private readonly List<int> _markBlips = new List<int>();

        private void MarkSmashTargets()
        {
            LoadSmashModels();
            if (!_thief || !(_thFree || _job == ThiefJob.StreetSmash || _job == ThiefJob.CarSmash)) { Notify("Turn on ~o~Steal anywhere~s~ (or take a smash job) first."); return; }
            Ped p = PlayerPed();
            Vector3 pos = p.Position;
            int n = 0;
            var blips = new List<int>();
            var marked = new HashSet<int>();
            for (int k = 1; k <= 5 && n < 8; k++)
            {
                if (k == (int)SmashKind.Till && (!_smashTills || NearGameShop(pos))) continue;
                if (k != (int)SmashKind.Till && !_smashStreet && _job != ThiefJob.StreetSmash) continue;
                var models = new List<Model>();
                foreach (int m in _smashModels[k]) models.Add(new Model(m));
                var props = new List<Prop>(World.GetNearbyProps(pos, 60f, models.ToArray()));
                props.Sort((a, b) => a.Position.DistanceTo(pos).CompareTo(b.Position.DistanceTo(pos)));
                foreach (Prop pr in props)
                    {
                        if (n >= 8) break;
                        int obj = pr.Handle;
                        if (obj == 0 || Function.Call<bool>(TH.IS_ENTITY_A_MISSION_ENTITY, obj) || SmashCooling(SmashKey((SmashKind)k, EntityPos(obj)), Game.GameTime)) continue;
                        if (Function.Call<bool>(TH.HAS_OBJECT_BEEN_BROKEN, obj, 0) || !Function.Call<bool>(TS.IS_ENTITY_VISIBLE, obj)) continue;
                        if (k == (int)SmashKind.Till && NearGameShop(EntityPos(obj))) continue;
                        if (!marked.Add(obj)) continue;
                        Vector3 op = EntityPos(obj);
                        int blip = Function.Call<int>(TH.ADD_BLIP_FOR_COORD, op.X, op.Y, op.Z);
                        Function.Call(EN.SET_BLIP_COLOUR, blip, 5);
                        Function.Call(PM.SET_BLIP_SCALE, blip, 0.6f);
                        Function.Call(TH.SET_BLIP_AS_SHORT_RANGE, blip, true);
                        blips.Add(blip);
                        n++;
                    }
            }
            foreach (CarLoot c in _carLoot)
                if (VehExists(c.Car) && n < 10)
                {
                    int blip = Function.Call<int>(EN.ADD_BLIP_FOR_ENTITY, c.Car.Handle);
                    Function.Call(EN.SET_BLIP_COLOUR, blip, 5);
                    Function.Call(PM.SET_BLIP_SCALE, blip, 0.6f);
                    blips.Add(blip);
                    n++;
                }
            Notify(n == 0 ? "~o~Nothing to rob right around here." : "~o~" + n + " targets~s~ marked for 30 seconds.");
            _markBlips.AddRange(blips);
            Delay(30000, () => { foreach (int b in blips) { int x = b; RemoveBlip(ref x); _markBlips.Remove(b); } });
        }

        // ------------------------------------------------------------ parked cars

        /// <summary>Every 3 s: some parked, empty cars nearby get a bag or a wallet on the seat; old ones go away.</summary>
        private void UpdateCarLoot(int now, Ped p)
        {
            for (int i = _carLoot.Count - 1; i >= 0; i--)
            {
                CarLoot c = _carLoot[i];
                bool gone = !VehExists(c.Car) || c.Car.Position.DistanceTo(p.Position) > 80f
                    || Function.Call<int>(TS.GET_VEHICLE_NUMBER_OF_PASSENGERS, c.Car.Handle, true, true) > 0
                    || !Function.Call<bool>(TS.IS_VEHICLE_STOPPED, c.Car.Handle);
                if (gone) { DeleteObject(ref c.Prop); _carLoot.RemoveAt(i); }
            }
            if (_carSeen.Count > 400) _carSeen.Clear();
            bool on = (_smashCarsOn && _thFree) || _job == ThiefJob.CarSmash;
            if (!on) { if (_carLoot.Count > 0) ClearCarLoot(); return; }
            if (now < _nextCarSeed || _carLoot.Count >= 3) return;
            _nextCarSeed = now + 3000;
            bool jobArea = _job == ThiefJob.CarSmash && p.Position.DistanceTo(_jobPos) < 160f;
            Vehicle last = Function.Call<Vehicle>(TS.GET_PLAYERS_LAST_VEHICLE);
            foreach (Vehicle v in NearbyVehicles(p))
            {
                if (_carLoot.Count >= 3) break;
                if (!VehExists(v) || _carSeen.Contains(v.Handle) || v.Position.DistanceTo(p.Position) > 30f) continue;
                _carSeen.Add(v.Handle);
                if (last != null && last.Handle == v.Handle) continue;
                if (Function.Call<bool>(TH.IS_ENTITY_A_MISSION_ENTITY, v.Handle)) continue;
                if (!Function.Call<bool>(TS.IS_VEHICLE_STOPPED, v.Handle) || Function.Call<bool>(TS.GET_IS_VEHICLE_ENGINE_RUNNING, v.Handle)) continue;
                if (Function.Call<int>(TS.GET_VEHICLE_NUMBER_OF_PASSENGERS, v.Handle, true, true) > 0) continue;
                int cls = Function.Call<int>(TH.GET_VEHICLE_CLASS, v.Handle);
                if (cls == 8 || cls >= 13) continue;   // bikes, cycles, boats, aircraft, service, emergency, military, trains...
                if (_rng.Next(100) >= (jobArea ? 45 : 20)) continue;
                int roll = _rng.Next(100);
                int item = roll < 30 ? 0 : roll < 55 ? 1 : roll < 75 ? 2 : roll < 90 ? 3 : 4;
                int model = HashKey(CarLootModels[item]);
                if (!Function.Call<bool>(TH.IS_MODEL_IN_CDIMAGE, model)) continue;
                Function.Call(EN.REQUEST_MODEL, model);
                var loot = new CarLoot { Car = v, Item = item };
                _carLoot.Add(loot);
                PlaceCarLoot(loot, model, 0);
            }
        }

        /// <summary>Creates the bag on the passenger seat once its model has loaded (tries for about 2 s).</summary>
        private void PlaceCarLoot(CarLoot c, int model, int tries)
        {
            if (!_carLoot.Contains(c) || !VehExists(c.Car)) { Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, model); _carLoot.Remove(c); return; }
            if (!Function.Call<bool>(EN.HAS_MODEL_LOADED, model))
            {
                if (tries < 10) Delay(200, () => PlaceCarLoot(c, model, tries + 1));
                else { Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, model); _carLoot.Remove(c); }
                return;
            }
            Vector3 at = c.Car.Position;
            int obj = Function.Call<int>(TS.CREATE_OBJECT, model, at.X, at.Y, at.Z + 2f, false, false, false);
            Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, model);
            if (obj == 0) return;
            int bone = Function.Call<int>(TS.GET_ENTITY_BONE_INDEX_BY_NAME, c.Car.Handle, "seat_pside_f");
            Function.Call(TS.SET_ENTITY_COLLISION, obj, false, false);
            Function.Call(TS.ATTACH_ENTITY_TO_ENTITY, obj, c.Car.Handle, bone < 0 ? 0 : bone, 0f, 0.05f, bone < 0 ? 0.4f : 0.15f, 0f, 0f, 0f, false, false, false, false, 2, true, 0);
            c.Prop = obj;
        }

        private void ClearCarLoot()
        {
            foreach (CarLoot c in _carLoot) DeleteObject(ref c.Prop);
            _carLoot.Clear();
            _carNear = null;
        }

        private CarLoot _workCar;


        private void StartCarSmash(Ped p, int now, bool quiet)
        {
            CarLoot c = _carNear;
            _carNear = null;
            _workCar = c;
            int win = _carNearWindow;
            int bone = Function.Call<int>(TS.GET_ENTITY_BONE_INDEX_BY_NAME, c.Car.Handle, win == 1 ? "door_pside_f" : "door_dside_f");
            if (bone >= 0) FaceTowards(p, Function.Call<Vector3>(TS.GET_WORLD_POSITION_OF_ENTITY_BONE, c.Car.Handle, bone));
            _workMethod = win;
            _workStage = quiet ? 1 : 0;

            if (quiet) BeginWork(ThWork.CarSmash, p, 2200, "oddjobs@shop_robbery@rob_till", "loop", "PROP_HUMAN_BUM_BIN");
            else BeginWork(ThWork.CarSmash, p, 3800, "missheist_jewel", "smash_case_b", "PROP_HUMAN_BUM_BIN");
        }

        /// <summary>WorkFrame: the window breaks, maybe the alarm, then the grab.</summary>
        private void CarSmashFrame(int now, Ped p)
        {
            CarLoot c = _workCar;
            Progress("Grabbing it...", now, _workStart, _workEnd);
            if (c == null || !VehExists(c.Car)) { StopWork(p); _work = ThWork.None; return; }
            int t = now - _workStart;
            if (_workStage == 0 && t >= 600)
            {
                _workStage = 1;
                Function.Call(TS.SMASH_VEHICLE_WINDOW, c.Car.Handle, _workMethod);
                int cls = Function.Call<int>(TH.GET_VEHICLE_CLASS, c.Car.Handle);
                int alarm = cls <= 2 ? 25 : cls == 6 ? 60 : cls == 7 ? 85 : 40;
                if (_rng.Next(100) < alarm)
                {

                    Function.Call(TH.SET_VEHICLE_ALARM, c.Car.Handle, true);
                    Function.Call(TS.START_VEHICLE_ALARM, c.Car.Handle);
                    PlayerLine("thief_work", 4);   // "Damn, the alarm!"
                    WitnessCall(c.Car.Position, 1, null);
                }
                HeardCall(c.Car.Position, 1, 20f, 60, CarLines);
            }
            if (_workStage == 1 && t >= (_workEnd - _workStart) - 2000)
            {
                _workStage = 2;
                if (Function.Call<bool>(TH.HAS_ANIM_DICT_LOADED, "oddjobs@shop_robbery@rob_till"))
                    Function.Call(TH.TASK_PLAY_ANIM, p.Handle, "oddjobs@shop_robbery@rob_till", "loop", 4f, -4f, -1, 1, 0f, false, false, false);
            }
            if (now < _workEnd) return;
            StopWork(p);
            _work = ThWork.None;
            if (c.Prop != 0) { Function.Call(TS.DETACH_ENTITY, c.Prop, false, false); DeleteObject(ref c.Prop); }
            _carLoot.Remove(c);
            _workCar = null;
            int pay;
            switch (c.Item)
            {
                case 0: pay = 40 + _rng.Next(161); break;
                case 1: pay = 60 + _rng.Next(191); break;
                case 2: pay = 50 + _rng.Next(101); break;
                case 3: pay = 300 + _rng.Next(901); break;
                default: pay = 150 + _rng.Next(251); break;
            }
            PlayerLine("thief_work", 3);   // "Got it!"
            PayThief(pay, "The " + CarLootNames[c.Item] + " from the car.");
            if (_job == ThiefJob.CarSmash && c.Car.Position.DistanceTo(_jobPos) < 160f) SmashJobCount(p);
        }

        private void DeleteObject(ref int obj)
        {
            if (obj != 0 && Function.Call<bool>(N.DOES_ENTITY_EXIST, obj))
            {
                Function.Call(TH.SET_ENTITY_AS_MISSION_ENTITY, obj, true, true);
                WithHandle(TS.DELETE_OBJECT, obj);
            }
            obj = 0;
        }

        // ------------------------------------------------------------ the boss's smash jobs

        private void SmashJobCount(Ped p)
        {
            _smashCount++;
            if (_smashCount < _smashGoal) { Notify("~o~" + _smashCount + " / " + _smashGoal + "~s~ done."); return; }
            PayThief((int)((_job == ThiefJob.CarSmash ? 400L : 250L) * _thPayPercent / 100), "The boss's cut.");
            BossLine(17, "Good. That's enough small change for today.");
            EndJob(true, true);
        }

        // ------------------------------------------------------------ safes

        /// <summary>The best tool the player has for a safe: 1 stethoscope (quiet), 2 drill, 3 thermal charge; 0 none.</summary>
        private int SafeMethod()
        {
            LoadThiefTools();
            if (_toolStetho) return 1;
            if (_toolDrill > 0) return 2;
            if (_toolThermal > 0) return 3;
            return 0;
        }

        private static readonly string[] SafeMethodNames = { "", "stethoscope", "drill", "thermal charge" };

        /// <summary>JobCheck for the shop safe: put the safe in the back room once the shop has loaded.</summary>
        private void SafeCheck(int now, Ped p)
        {
            if (_safePlaced || _jobEscaping || _jobIndex < 0) return;
            ThSpot room = ThBackRooms[_jobIndex];
            if (p.Position.DistanceTo(room.Pos) > 60f) return;
            if (_safeInterior == 0)
            {
                int interior = Function.Call<int>(TH.GET_INTERIOR_AT_COORDS, room.Pos.X, room.Pos.Y, room.Pos.Z + 0.5f);
                if (interior == 0 || !Function.Call<bool>(TH.IS_VALID_INTERIOR, interior)) return;
                Function.Call(TH.PIN_INTERIOR_IN_MEMORY, interior);
                _safeInterior = interior;
            }
            if (!Function.Call<bool>(TH.IS_INTERIOR_READY, _safeInterior)) return;
            int model = HashKey("prop_ld_int_safe_01");
            Function.Call(EN.REQUEST_MODEL, model);
            if (!Function.Call<bool>(EN.HAS_MODEL_LOADED, model)) return;
            _safePlaced = true;
            Vector3 pos; float heading;
            if (!WallSpot(room.Pos, out pos, out heading))
            {
                // no wall found: the safe is in a desk (no prop), worked at the clerk's spot
                _safePos = room.Pos;
                _safeHeading = room.Heading;
                Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, model);
                return;
            }
            DeleteObject(ref _safeObj);
            _safeObj = Function.Call<int>(TS.CREATE_OBJECT, model, pos.X, pos.Y, pos.Z, false, false, false);
            Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, model);
            if (_safeObj != 0)
            {
                Function.Call(TH.SET_ENTITY_HEADING, _safeObj, heading);
                Function.Call(TS.PLACE_OBJECT_ON_GROUND_PROPERLY, _safeObj);
                Function.Call(TH.FREEZE_ENTITY_POSITION, _safeObj, true);
                _safePos = EntityPos(_safeObj);
            }
            else _safePos = room.Pos;
            _safeHeading = heading;
        }

        /// <summary>A wall 1.25-1.9 m from the clerk's spot (so his way to it stays free): the safe stands against it, facing the room.</summary>
        private bool WallSpot(Vector3 anchor, out Vector3 pos, out float heading)
        {
            Vector3 from = anchor + new Vector3(0, 0, 0.5f);
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4;
                var dir = new Vector3((float)Math.Cos(a), (float)Math.Sin(a), 0f);
                Vector3 to = from + dir * 2f;
                int test = Function.Call<int>(TS.START_EXPENSIVE_SYNCHRONOUS_SHAPE_TEST_LOS_PROBE, from.X, from.Y, from.Z, to.X, to.Y, to.Z, 1, 0, 7);
                var hit = new OutputArgument(); var end = new OutputArgument(); var normal = new OutputArgument(); var ent = new OutputArgument();
                Function.Call<int>(TS.GET_SHAPE_TEST_RESULT, test, hit, end, normal, ent);
                if (!hit.GetResult<bool>()) continue;
                Vector3 e = end.GetResult<Vector3>();
                float d = e.DistanceTo(from);
                if (d < 1.25f || d > 1.9f) continue;
                Vector3 at = e - dir * 0.35f;
                var gz = new OutputArgument();
                if (Function.Call<bool>(TS.GET_GROUND_Z_FOR_3D_COORD, at.X, at.Y, at.Z + 1f, gz, false, false)) at.Z = gz.GetResult<float>();
                else at.Z = anchor.Z;
                pos = at;
                heading = (float)(Math.Atan2(-dir.X, dir.Y) * 180.0 / Math.PI) + 180f;   // the door faces back into the room
                return true;
            }
            pos = Vector3.Zero; heading = 0;
            return false;
        }

        /// <summary>ThiefFrame for the shop safe: crack, drill or burn it open, then grab the cash.</summary>
        private bool SafeFrame(int now, Ped p)
        {
            if (!_safePlaced || _jobEscaping) return false;
            if (p.Position.DistanceTo(_safePos) > 1.6f || Math.Abs(p.Position.Z - _safePos.Z) > 2f) return false;
            if (!_safeOpen)
            {
                int m = SafeMethod();
                if (m == 0) { HelpText("A safe. You need a stethoscope, a drill or a thermal charge (Thief menu > Tools)."); return true; }
                HelpText("Press ~INPUT_DETONATE~ to open the safe (" + SafeMethodNames[m] + ")");
                if (!PressedG()) return true;
                StartSafeWork(p, m, false);
                return true;
            }
            HelpText("Press ~INPUT_CONTEXT~ to grab the cash");
            if (PressedE()) BeginWork(ThWork.SafeGrab, p, 4000, "anim@heists@ornate_bank@grab_cash", "grab", "PROP_HUMAN_BUM_BIN");
            return true;
        }

        private void StartSafeWork(Ped p, int method, bool vault)
        {
            FaceTowards(p, _safeObj != 0 ? EntityPos(_safeObj) : _safePos + new Vector3(0, 0, 0));
            _workMethod = method;
            _workStage = 0;
            float hack = method == 1 ? 1f : HackerFactor();
            switch (method)
            {
                case 1:
                    BeginWork(ThWork.Safe, p, (int)(24000 * hack), "mini@safe_cracking", "dial_turn_clock_slow", "PROP_HUMAN_BUM_BIN");
                    PlayerLine("thief_work", 2);   // "Almost there..."
                    break;
                case 2:
                    BeginWork(ThWork.Safe, p, (int)(35000 * hack), "anim@heists@fleeca_bank@drilling", "drill_straight_idle", "WORLD_HUMAN_WELDING");
                    AttachWorkProp(p, "hei_prop_heist_drill");
                    HeardCall(_safePos, 2, 25f, 70);
                    break;
                default:
                    Function.Call(EN.REQUEST_MODEL, HashKey("hei_prop_heist_thermite"));
                    _thermiteReq = true;
                    BeginWork(ThWork.Safe, p, 12000, "anim@heists@ornate_bank@thermal_charge", "thermal_charge", "WORLD_HUMAN_WELDING");
                    break;
            }
            if (method != 3 && HackerFactor() < 1f) HackerHelps(p);
        }

        private void AttachWorkProp(Ped p, string model)
        {
            int h = HashKey(model);
            if (!Function.Call<bool>(TH.IS_MODEL_IN_CDIMAGE, h)) return;
            Function.Call(EN.REQUEST_MODEL, h);
            if (!Function.Call<bool>(EN.HAS_MODEL_LOADED, h))
            {
                ThWork w = _work;
                Delay(300, () => { if (_work == w && w != ThWork.None && _workProp == 0) AttachWorkProp(PlayerPed(), model); else if (_workProp == 0) Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, h); });
                return;
            }
            Vector3 at = p.Position;
            int obj = Function.Call<int>(TS.CREATE_OBJECT, h, at.X, at.Y, at.Z + 1f, false, false, false);
            Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, h);
            if (obj == 0) return;
            Function.Call(TS.SET_ENTITY_COLLISION, obj, false, false);
            int bone = Function.Call<int>(TS.GET_PED_BONE_INDEX, p.Handle, 28422);   // PH_R_Hand
            Function.Call(TS.ATTACH_ENTITY_TO_ENTITY, obj, p.Handle, bone, 0f, 0f, 0f, 0f, 0f, 0f, false, false, false, false, 2, true, 0);
            _workProp = obj;
        }

        /// <summary>WorkFrame for a safe: the thermal charge burns (cover your eyes), then it's open.</summary>
        private void SafeWorkFrame(int now, Ped p)
        {
            string[] what = { "", "Cracking the safe...", "Drilling the safe...", "The charge is burning..." };
            Progress(what[_workMethod], now, _workStart, _workEnd);
            if (_workMethod == 3 && _workStage == 0 && now - _workStart > 4000)
            {
                _workStage = 1;
                if (Function.Call<bool>(TH.HAS_ANIM_DICT_LOADED, "anim@heists@ornate_bank@thermal_charge"))
                    Function.Call(TH.TASK_PLAY_ANIM, p.Handle, "anim@heists@ornate_bank@thermal_charge", "cover_eyes_loop", 4f, -4f, -1, 1, 0f, false, false, false);
            }
            if (_workMethod == 3 && _workStage == 1 && _workProp == 0)
            {
                // the charge is on: it shows on the safe as soon as its model is in
                int h = HashKey("hei_prop_heist_thermite");
                if (Function.Call<bool>(TH.IS_MODEL_IN_CDIMAGE, h) && Function.Call<bool>(EN.HAS_MODEL_LOADED, h))
                {
                    Vector3 at = _safeObj != 0 ? Function.Call<Vector3>(TS.GET_OFFSET_FROM_ENTITY_IN_WORLD_COORDS, _safeObj, 0f, -0.3f, 0.4f) : _safePos + new Vector3(0, 0, 0.5f);
                    _workProp = Function.Call<int>(TS.CREATE_OBJECT, h, at.X, at.Y, at.Z, false, false, false);
                    if (_workProp != 0) Function.Call(TH.FREEZE_ENTITY_POSITION, _workProp, true);
                }
            }
            if (now < _workEnd) return;
            StopWork(p);
            _work = ThWork.None;
            DeleteObject(ref _workProp);
            if (_workMethod == 2) { _toolDrill = Math.Max(0, _toolDrill - 1); SaveThiefTools(); }
            if (_workMethod == 3) { _toolThermal = Math.Max(0, _toolThermal - 1); SaveThiefTools(); ReleaseThermite(); }
            _safeOpen = true;
            if (_workMethod == 3) { Notify("~r~The heat set the alarm off!"); GiveWanted(2, _safePos); }
            PlayerLine("thief_work", 3);   // "Got it!"
            // the cash shows on the floor in front of it
            int cash = HashKey("prop_anim_cash_pile_01");
            if (_safeObj != 0 && Function.Call<bool>(TH.IS_MODEL_IN_CDIMAGE, cash))
            {
                Function.Call(EN.REQUEST_MODEL, cash);
                Delay(400, () =>
                {
                    if (!_safeOpen || _safeObj == 0 || !Function.Call<bool>(EN.HAS_MODEL_LOADED, cash)) { Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, cash); return; }
                    Vector3 at = Function.Call<Vector3>(TS.GET_OFFSET_FROM_ENTITY_IN_WORLD_COORDS, _safeObj, 0f, -0.55f, 0f);
                    _safeCash = Function.Call<int>(TS.CREATE_OBJECT, cash, at.X, at.Y, at.Z, false, false, false);
                    Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, cash);
                    if (_safeCash != 0) Function.Call(TS.PLACE_OBJECT_ON_GROUND_PROPERLY, _safeCash);
                });
            }
            Notify("~g~The safe is open.~s~ Grab the cash (~y~E~s~).");
        }

        private void FinishSafeGrab(Ped p)
        {
            DeleteObject(ref _safeCash);
            bool liquor = _jobIndex >= 5 && _jobIndex <= 9;   // Scoops and Rob's Liquor
            int amount = liquor ? 3000 + _rng.Next(5001) : 2500 + _rng.Next(3501);
            _safeOpen = false;
            _thDone.Add("safe" + _jobIndex);
            RemoveBlip(ref _jobBlip);
            AddLoot(amount, ThShops[_jobIndex].Pos, 150f);
            _jobEscaping = true;
            PlayerLine("thief_shout", 10);   // "Let's go!"
        }

        private bool _thermiteReq;

        private void ReleaseThermite()
        {
            if (!_thermiteReq) return;
            _thermiteReq = false;
            Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, HashKey("hei_prop_heist_thermite"));
        }

        private void CleanUpSafe()
        {
            ReleaseThermite();
            DeleteObject(ref _safeObj);
            DeleteObject(ref _safeCash);
            DeleteObject(ref _workProp);
            if (_safeInterior != 0) Function.Call(TH.UNPIN_INTERIOR, _safeInterior);
            _safeInterior = 0;
            _safePlaced = false;
            _safeOpen = false;
        }

        /// <summary>A wall safe found while burgling: the best tool opens it during the search (no tool: no safe).</summary>
        private int HouseSafe(bool house, out int extraMs, out string text)
        {
            extraMs = 0; text = null;
            int m = SafeMethod();
            if (m == 0) { text = "A wall safe - but you have no tools for it (Thief menu > Tools)."; return 0; }
            int loot = house ? 1500 + _rng.Next(3501) : 800 + _rng.Next(1701);
            switch (m)
            {
                case 1: extraMs = 12000; text = "Cracked the wall safe with the stethoscope: "; break;
                case 2:
                    extraMs = 6000; text = "Drilled the wall safe open: ";
                    _toolDrill = Math.Max(0, _toolDrill - 1); SaveThiefTools();
                    if (_ownerAsleep && _rng.Next(100) < 50) { _ownerAsleep = false; _ownerAwake = true; }   // the noise woke them
                    break;
                default:
                    extraMs = 3000; text = "Burned the wall safe open: ";
                    _toolThermal = Math.Max(0, _toolThermal - 1); SaveThiefTools();
                    _houseAlarm = true;
                    break;
            }
            text += MoneyText(loot);
            return loot;
        }

        // ------------------------------------------------------------ the scanner and cleanup

        /// <summary>With the police scanner, a witness phoning the police shows on the map.</summary>
        private void ScannerMark(Ped caller)
        {
            if (!_toolScanner || caller == null) return;
            RemoveBlip(ref _thCallerBlip);
            _thCallerBlip = Function.Call<int>(EN.ADD_BLIP_FOR_ENTITY, caller.Handle);
            Function.Call(EN.SET_BLIP_COLOUR, _thCallerBlip, 1);
            Notify("~r~Scanner:~s~ someone is calling the police! Stop them (aim at them).");
        }

        /// <summary>Thief mode ends, death, arrest or a switch: the props the mod made go away.</summary>
        private void CleanUpSmash()
        {
            ClearCarLoot();
            CleanUpSafe();
            foreach (Vector3 t in _tillSwaps) RemoveTillSwap(t);
            _tillSwaps.Clear();
            RemoveBlip(ref _thCallerBlip);
            foreach (int b in _markBlips) { int x = b; RemoveBlip(ref x); }
            _markBlips.Clear();
            _smashObj = 0;
            _smashKind = SmashKind.None;
            _workCar = null;
        }
    }
}
