// KhmerVoice - thief mode jobs (see ThiefMode.cs): shop, ATM, car and motorbike to order, pickpocketing, house and
// apartment burglary, and the Fleeca bank. Every job cleans up after itself: blips, spawned people and cars, the vault
// door, a pinned interior, the player's frozen / hidden state during a burglary, and any screen fade.
using System;
using System.Collections.Generic;
using GTA;
using GTA.Math;
using GTA.Native;

namespace KhmerVoice
{
    public partial class KhmerVoiceScript
    {
        private const Hash TH_GET_ENTITY_COORDS = (Hash)0x3FEF770D40960D5A;
        private const Hash TH_DOOR_SYSTEM_SET_DOOR_STATE = (Hash)0x6BAB9442830C7F53;

        // ---- places (game data and public references, checked; see the research notes in ThiefMode.cs) ----
        private static readonly ThSpot[] ThShops =
        {
            new ThSpot(-706.64f, -913.69f, 19.21f, 0, "LTD, Little Seoul"), new ThSpot(-47.20f, -1757.67f, 29.42f, 0, "LTD, Davis"),
            new ThSpot(1164.21f, -322.89f, 69.20f, 0, "LTD, Mirror Park"), new ThSpot(1698.31f, 4923.37f, 42.06f, 0, "LTD, Grapeseed"),
            new ThSpot(-1820.47f, 793.82f, 138.09f, 0, "LTD, Richman Glen"), new ThSpot(1165.96f, 2710.20f, 38.14f, 0, "Scoops Liquor, Harmony"),
            new ThSpot(-2967.03f, 390.90f, 15.02f, 0, "Rob's Liquor, Banham Canyon"), new ThSpot(-1222.33f, -907.82f, 12.31f, 0, "Rob's Liquor, Vespucci"),
            new ThSpot(1134.81f, -982.36f, 46.40f, 0, "Rob's Liquor, Murrieta Heights"), new ThSpot(-1486.67f, -378.46f, 40.15f, 0, "Rob's Liquor, Morningwood"),
            new ThSpot(-3244.57f, 1000.66f, 12.83f, 0, "24-7, Chumash"), new ThSpot(-3041.36f, 584.27f, 7.90f, 0, "24-7, Banham Canyon"),
            new ThSpot(548.90f, 2668.94f, 42.15f, 0, "24-7, Harmony"), new ThSpot(2554.88f, 381.39f, 108.62f, 0, "24-7, Tataviam"),
            new ThSpot(2676.21f, 3280.97f, 55.24f, 0, "24-7, Senora Fwy"), new ThSpot(1729.33f, 6417.12f, 35.03f, 0, "24-7, Mount Chiliad"),
            new ThSpot(1959.32f, 3742.29f, 32.34f, 0, "24-7, Sandy Shores"), new ThSpot(24.95f, -1344.95f, 29.49f, 0, "24-7, Strawberry"),
            new ThSpot(373.60f, 328.59f, 103.56f, 0, "24-7, Downtown Vinewood"),
        };

        // the game's own ATM-robbery points (re_atmrobbery), each with an ATM within a few metres
        private static readonly ThSpot[] ThAtms =
        {
            new ThSpot(-203.76f, -861.74f, 29.27f, 0, "Pillbox Hill"), new ThSpot(288.46f, -1256.71f, 28.44f, 0, "Strawberry"),
            new ThSpot(-3044.11f, 594.34f, 6.73f, 0, "Banham Canyon"), new ThSpot(174.53f, 6637.64f, 30.57f, 0, "Paleto Bay"),
            new ThSpot(24.13f, -946.84f, 28.36f, 0, "Pillbox Hill"), new ThSpot(296.13f, -894.01f, 28.23f, 0, "Legion Square"),
            new ThSpot(1077.69f, -775.73f, 57.21f, 0, "Mirror Park"), new ThSpot(-2072.88f, -317.19f, 12.32f, 0, "Pacific Bluffs"),
            new ThSpot(-821.33f, -1082.43f, 10.14f, 0, "Vespucci"), new ThSpot(-712.90f, -819.32f, 22.73f, 0, "Little Seoul"),
            new ThSpot(-387.12f, 6045.79f, 30.50f, 0, "Paleto Bay"), new ThSpot(-301.84f, -830.39f, 31.38f, 0, "Pillbox Hill"),
            new ThSpot(-254.30f, -691.96f, 32.61f, 0, "Pillbox Hill"), new ThSpot(89.39f, 2.00f, 67.34f, 0, "Hawick"),
            new ThSpot(-526.42f, -1222.51f, 17.46f, 0, "La Puerta"), new ThSpot(-2956.78f, 488.19f, 14.47f, 0, "Great Ocean Hwy"),
            new ThSpot(147.47f, -1035.77f, 29.34f, 0, "Legion Square"),
        };

        private static readonly int[] AtmModels =
        {
            unchecked((int)0xCC179926), unchecked((int)0xBCDEFAB5), unchecked((int)0xAEA85E48), unchecked((int)0x1E34B5C2),
            unchecked((int)0x35EA27BA), unchecked((int)0xF5CE8E71), unchecked((int)0x30201E58),
        };

        // front doors of houses with no story use (never a character's home or a mission door)
        private static readonly ThSpot[] ThHouses =
        {
            new ThSpot(-174.25f, 502.57f, 136.43f, -78f, "Wild Oats Dr, Vinewood Hills"), new ThSpot(345.89f, 440.31f, 146.76f, 117.5f, "North Conker Ave"),
            new ThSpot(374.37f, 427.69f, 144.73f, -102.7f, "North Conker Ave"), new ThSpot(-753.60f, 619.93f, 141.84f, -71f, "Hillcrest Ave"),
            new ThSpot(-685.65f, 595.77f, 143.06f, 220.5f, "Hillcrest Ave"), new ThSpot(-733.29f, 593.43f, 141.26f, -29.8f, "Hillcrest Ave"),
            new ThSpot(-852.97f, 694.76f, 147.93f, 4.25f, "Hillcrest Ave"), new ThSpot(-559.70f, 663.58f, 144.22f, 165f, "Milton Rd"),
            new ThSpot(-1294.27f, 453.89f, 96.56f, 0f, "Mad Wayne Thunder Dr, Richman"), new ThSpot(-1404.91f, 526.91f, 122.86f, 90.5f, "Hangman Ave, Richman"),
            new ThSpot(1336.64f, -1578.50f, 53.50f, 37.7f, "Sustancia Rd, El Burro Heights"), new ThSpot(-105.94f, 6528.18f, 29.46f, -45.1f, "Procopio Dr, Paleto Bay"),
            new ThSpot(-302.31f, 6326.37f, 31.85f, 42.5f, "Procopio Dr, Paleto Bay"), new ThSpot(-15.64f, 6557.04f, 32.23f, -45f, "Paleto Blvd, Paleto Bay"),
            new ThSpot(1898.56f, 3781.47f, 31.86f, -60f, "Zancudo Ave, Sandy Shores"), new ThSpot(1661.69f, 4776.06f, 41.27f, -82.2f, "Grapeseed Ave, Grapeseed"),
        };

        private static readonly ThSpot[] ThApartments =
        {
            new ThSpot(-968.81f, -1431.47f, 6.79f, 110f, "Bay City Ave, Vespucci Canals"), new ThSpot(-662.48f, -854.51f, 23.25f, -179.3f, "Vespucci Blvd, Little Seoul"),
            new ThSpot(-1533.11f, -327.12f, 46.92f, 45.4f, "Cougar Ave, Morningwood"),
        };

        // where the boss's buyer takes stolen cars (snapped to the nearest road at run time)
        private static readonly ThSpot[] ThDrops =
        {
            new ThSpot(760.40f, -2943.20f, 5.80f, 0, "the Jetsam docks"), new ThSpot(478.50f, -1316.48f, 29.20f, 0, "Hayes Autos, La Mesa"),
            new ThSpot(2351.50f, 3132.96f, 48.20f, 0, "the Sandy Shores scrapyard"), new ThSpot(1747.00f, 3273.70f, 41.10f, 0, "the Sandy Shores airfield"),
        };

        private static readonly ThSpot[] ThCrowds =
        {
            new ThSpot(195.0f, -935.0f, 30.7f, 0, "Legion Square"), new ThSpot(-1630.0f, -1015.0f, 13.1f, 0, "Del Perro Pier"),
            new ThSpot(-1360.0f, -1240.0f, 4.9f, 0, "Vespucci Beach"), new ThSpot(250.0f, 200.0f, 105.0f, 0, "Vinewood Blvd"),
        };

        private static readonly ThBank[] ThBanks =
        {
            new ThBank { Name = "Vespucci Blvd, Legion Square", Entrance = new Vector3(150.91f, -1036.35f, 29.34f), Probe = new Vector3(145.42f, -1039.28f, 28.44f),
                Tellers = new[] { new ThSpot(147.84f, -1041.57f, 29.37f, 338.9f, ""), new ThSpot(149.43f, -1042.34f, 29.37f, 340.2f, "") },
                Vault = new Vector3(148.03f, -1044.36f, 28.36f), VaultClosed = 249.85f, VaultOpenDelta = -90f,
                Cash = new[] { new Vector3(147.25f, -1050.38f, 28.35f), new Vector3(149.21f, -1051.07f, 28.35f) } },
            new ThBank { Name = "Hawick Ave, Alta", Entrance = new Vector3(315.23f, -275.11f, 53.92f), Probe = new Vector3(309.75f, -277.64f, 53.23f), LockedAtNight = true,
                CloseHour = 18, Doors = new[] { -93934272, 667682830 },
                Tellers = new[] { new ThSpot(313.62f, -280.86f, 54.16f, 335.8f, ""), new ThSpot(312.53f, -280.41f, 54.16f, 338.1f, "") },
                Vault = new Vector3(312.36f, -282.73f, 53.15f), VaultClosed = 249.87f, VaultOpenDelta = -90f,
                Cash = new[] { new Vector3(313.45f, -289.24f, 53.14f), new Vector3(311.51f, -288.54f, 53.14f) } },
            new ThBank { Name = "Hawick Ave, Burton", Entrance = new Vector3(-350.16f, -45.85f, 49.04f), Probe = new Vector3(-355.44f, -48.53f, 48.11f), LockedAtNight = true,
                CloseHour = 18, Doors = new[] { -2116116146, -74083138 },
                Tellers = new[] { new ThSpot(-351.38f, -51.65f, 49.04f, 336.6f, "") },
                Vault = new Vector3(-352.74f, -53.57f, 48.03f), VaultClosed = 250.86f, VaultOpenDelta = -90f,
                Cash = new[] { new Vector3(-353.34f, -59.48f, 48.01f), new Vector3(-351.57f, -60.09f, 48.01f) } },
            new ThBank { Name = "Blvd Del Perro, Rockford Hills", Entrance = new Vector3(-1214.90f, -327.02f, 37.67f), Probe = new Vector3(-1216.76f, -333.00f, 36.85f),
                Tellers = new[] { new ThSpot(-1211.82f, -332.22f, 37.78f, 25.9f, ""), new ThSpot(-1213.23f, -333.10f, 37.78f, 22.5f, "") },
                Vault = new Vector3(-1211.26f, -334.56f, 36.77f), VaultClosed = 296.86f, VaultOpenDelta = -90f,
                Cash = new[] { new Vector3(-1207.50f, -339.20f, 36.76f), new Vector3(-1205.61f, -338.24f, 36.76f) } },
            new ThBank { Name = "Great Ocean Hwy", Entrance = new Vector3(-2966.91f, 483.15f, 15.69f), Probe = new Vector3(-2962.59f, 478.24f, 14.77f), LockedAtNight = true,
                CloseHour = 19, Doors = new[] { 1876735830, -2112857171 },
                Tellers = new[] { new ThSpot(-2960.64f, 482.84f, 15.70f, 81.8f, "") },
                Vault = new Vector3(-2958.54f, 482.27f, 14.69f), VaultClosed = 357.54f, VaultOpenDelta = -90f,
                Cash = new[] { new Vector3(-2952.69f, 483.34f, 14.68f), new Vector3(-2952.57f, 485.18f, 14.68f) } },
            new ThBank { Name = "Route 68, Harmony", Entrance = new Vector3(1175.22f, 2702.15f, 38.17f), Probe = new Vector3(1179.74f, 2706.99f, 37.16f),
                Tellers = new[] { new ThSpot(1175.09f, 2708.43f, 38.09f, 177.2f, "") },
                Vault = new Vector3(1175.54f, 2710.86f, 37.08f), VaultClosed = 89.46f, VaultOpenDelta = -100f,
                Cash = new[] { new Vector3(1174.24f, 2716.69f, 37.07f), new Vector3(1172.27f, 2716.67f, 37.07f) } },
        };

        private static readonly int[] VaultModels = { 2121050683 /* v_ilev_gb_vauldr */, -63539571 /* hei_prop_heist_sec_door */ };

        private static readonly string[][] CarTiers =
        {
            new[] { "blista", "issi2", "panto", "asea", "primo", "prairie" },
            new[] { "sultan", "felon", "oracle", "schafter2", "jackal", "dominator", "f620" },
            new[] { "banshee", "carbonizzare", "comet2", "elegy2", "coquette", "massacro", "feltzer2", "ninef" },
            new[] { "adder", "entityxf", "infernus", "cheetah", "zentorno", "turismor", "osiris", "t20" },
        };
        private static readonly string[] BikeModels = { "faggio2", "pcj", "sanchez", "bati", "akuma", "double", "hakuchou", "carbonrs" };
        private static readonly int[] ThColours = { 0, 4, 27, 64, 89, 111 };
        private static readonly string[] ThColourNames = { "black", "silver", "red", "blue", "yellow", "white" };

        // ---- job state ----
        private bool _jobEscaping;
        private Vehicle _thCar, _thSold;
        private int _thCarModel, _thCarTier, _thColour;
        private bool _thCarLoading, _thCarSuperFlag;
        private string _thCarName = "";
        private Vector3 _thDrop;
        private string _thDropName = "";
        private bool _thFenceWarned;
        private int _pickGoal, _pickCount, _shopCashStart = -1, _shopGain, _shopEarnedStart;
        private bool _shopRobbed;

        // ---- work the player is doing (lock-pick, ATM, vault, cash) ----
        private enum ThWork { None, Atm, Lock, Vault, Grab, Pry, Till, CarSmash, Safe, SafeGrab, Kick }
        private ThWork _work;
        private int _workStart, _workEnd, _workAtm, _workIndex;
        private Vector3 _workPos;
        private bool _workAlarm;
        private readonly Dictionary<string, int> _atmCooldown = new Dictionary<string, int>();
        private int _nearAtm;

        // ---- pickpocketing ----
        private readonly HashSet<int> _picked = new HashSet<int>();
        private Ped _pickTarget, _pickVictim;
        private int _pickNoticeAt;

        // ---- burglary ----
        private bool _inside, _ownerAwake, _ownerAsleep, _houseAlarm, _houseCalled;
        private int _rooms, _room, _nextRoom, _houseLoot;

        // ---- bank ----
        private ThBank _bank;
        private readonly List<Ped> _tellers = new List<Ped>();
        private bool _tellersSpawned, _bankAlarm, _vaultMissing;
        private int _tellerModel, _bankInterior, _holdTeller = -1, _holdStart, _holdEnd, _holdPhase, _aimLostAt, _alarmAt, _vaultObj, _vaultStep, _vaultOpenStart;
        private float _vaultHeading;
        private bool[] _tellerDone, _cashTaken;

        // ---- shop voices ----
        private int _clerk;
        private bool _clerkAimed, _clerkFled, _clerkWanted;

        // ------------------------------------------------------------ starting and ending jobs

        private bool StartJob(ThiefJob kind, int now, Ped p)
        {
            _jobEscaping = false; _jobStep = 0; _jobIndex = -1; _thCopsLine = false;
            _jobSince = now;
            Vector3 at = p.Position;
            switch (kind)
            {
                case ThiefJob.Shop:
                {
                    int i = PickSpot(ThShops, "shop", at, 3500f);
                    if (i < 0) return false;
                    _jobIndex = i; _jobPos = ThShops[i].Pos; _shopCashStart = -1; _shopRobbed = false; _shopGain = 0;
                    _job = kind;
                    RouteBlip(ref _jobBlip, _jobPos, 5, 52);
                    BossLine(2, "There's a shop near you. Go rob it, quick!");
                    Notify("~o~Boss:~s~ rob the ~y~" + ThShops[i].Name + "~s~. Aim at the clerk, take the bag, get away.");
                    return true;
                }
                case ThiefJob.Atm:
                {
                    int i = PickSpot(ThAtms, "atm", at, 3000f);
                    if (i < 0) return false;
                    _jobIndex = i; _jobPos = ThAtms[i].Pos;
                    _job = kind;
                    RouteBlip(ref _jobBlip, _jobPos, 5, 277);
                    BossLine(3, "There's an ATM nobody's guarding. Go get the cash!");
                    Notify("~o~Boss:~s~ an ATM in ~y~" + ThAtms[i].Name + "~s~. Press ~y~G~s~ at it to break in, then run.");
                    return true;
                }
                case ThiefJob.Car:
                case ThiefJob.Bike:
                {
                    Vector3 spot; float heading;
                    if (!FindTheftSpot(at, out spot, out heading)) return false;
                    string model;
                    if (kind == ThiefJob.Bike) { model = BikeModels[_rng.Next(BikeModels.Length)]; _thCarTier = 1; }
                    else
                    {
                        int roll = _rng.Next(100);
                        _thCarTier = roll < 40 ? 0 : roll < 75 ? 1 : roll < 95 ? 2 : 3;
                        string[] tier = CarTiers[_thCarTier];
                        model = tier[_rng.Next(tier.Length)];
                    }
                    _thCarModel = HashKey(model);
                    if (!Function.Call<bool>(TH.IS_MODEL_IN_CDIMAGE, _thCarModel)) return false;
                    Function.Call(EN.REQUEST_MODEL, _thCarModel);
                    _thCarLoading = true; _thCarSuperFlag = false; _thFenceWarned = false;
                    _thColour = _rng.Next(ThColours.Length);
                    _thCarName = model;
                    _jobPos = spot; _jobT = (int)heading;
                    _job = kind;
                    BossLine(kind == ThiefJob.Bike ? 5 : 4, kind == ThiefJob.Bike ? "I need a motorbike. Find one and bring it to me." : "I need a car. Steal it and bring it to the garage.");
                    Notify("~o~Boss:~s~ I want a ~y~" + ThColourNames[_thColour] + " " + model + "~s~. It's parked in the yellow area.");
                    return true;
                }
                case ThiefJob.Pickpocket:
                {
                    int i = NearestSpot(ThCrowds, at);
                    _jobIndex = i; _jobPos = ThCrowds[i].Pos;
                    _pickGoal = 3; _pickCount = 0;
                    _job = kind;
                    AreaBlip(ref _jobBlip, _jobPos, 120f);
                    RouteBlip(ref _jobBlip2, _jobPos, 5, 0);
                    BossLine(6, "It's crowded over there. Go lift a few wallets.");
                    Notify("~o~Boss:~s~ lift ~y~" + _pickGoal + " wallets~s~ around ~y~" + ThCrowds[i].Name + "~s~. Walk up behind someone and press ~y~E~s~.");
                    return true;
                }
                case ThiefJob.House:
                case ThiefJob.Apartment:
                {
                    ThSpot[] list = kind == ThiefJob.House ? ThHouses : ThApartments;
                    int i = PickSpot(list, kind == ThiefJob.House ? "house" : "apt", at, 4000f);
                    if (i < 0) return false;
                    _jobIndex = i; _jobPos = list[i].Pos; _inside = false;
                    _job = kind;
                    RouteBlip(ref _jobBlip, _jobPos, 5, 40);
                    if (kind == ThiefJob.House) BossLine(7, "The owner of that house is away. Get in and take the valuables.");
                    else BossLine(8, "There's an empty apartment. Go in quietly.");
                    Notify("~o~Boss:~s~ the " + (kind == ThiefJob.House ? "house" : "apartment") + " on ~y~" + list[i].Name + "~s~. Press ~y~E~s~ at the door to pick the lock."
                        + (IsNight() ? "" : " Better at night."));
                    return true;
                }
                case ThiefJob.StreetSmash:
                case ThiefJob.CarSmash:
                {
                    int i = NearestSpot(ThCrowds, at);
                    if (ThCrowds[i].Pos.DistanceTo(at) < 60f) i = (i + 1 + _rng.Next(ThCrowds.Length - 1)) % ThCrowds.Length;
                    _jobIndex = i; _jobPos = ThCrowds[i].Pos;
                    _smashGoal = kind == ThiefJob.CarSmash ? 3 : 5; _smashCount = 0;
                    _job = kind;
                    AreaBlip(ref _jobBlip, _jobPos, 150f);
                    RouteBlip(ref _jobBlip2, _jobPos, 5, 0);
                    if (kind == ThiefJob.StreetSmash) BossLine(14, "Empty the parking meters and vending machines around there.");
                    else BossLine(15, "People leave bags in their cars over there. Go grab them.");
                    Notify("~o~Boss:~s~ " + (kind == ThiefJob.StreetSmash
                        ? "pry open ~y~" + _smashGoal + "~s~ parking meters, payphones, news boxes or vending machines around ~y~" + ThCrowds[i].Name + "~s~ (~y~G~s~)."
                        : "grab ~y~" + _smashGoal + " bags~s~ from parked cars around ~y~" + ThCrowds[i].Name + "~s~ (~y~G~s~ at the door).")
                        + (HasCrowbar(p) ? "" : " A crowbar helps (Thief menu > Tools)."));
                    return true;
                }
                case ThiefJob.ShopSafe:
                {
                    int i = PickSpot(ThShops, "safe", at, 3500f);
                    if (i < 0) return false;
                    _jobIndex = i; _jobPos = ThShops[i].Pos;
                    CleanUpSafe();
                    _job = kind;
                    RouteBlip(ref _jobBlip, _jobPos, 5, 52);
                    BossLine(16, "There's a safe in the back room of that shop. Bring a drill or a stethoscope.");
                    Notify("~o~Boss:~s~ the safe in the back room of the ~y~" + ThShops[i].Name + "~s~. "
                        + (SafeMethod() == 0 ? "You need a ~y~stethoscope, a drill or a thermal charge~s~ (Thief menu > Tools)." : "Open it with ~y~G~s~, grab the cash, get away."));
                    return true;
                }
                case ThiefJob.Bank:
                {
                    int best = -1; float bestD = float.MaxValue;
                    bool night = ClockHour() >= 16 || ClockHour() < 7;   // those branches close at 18:00 / 19:00: no job late in the day
                    for (int i = 0; i < ThBanks.Length; i++)
                    {
                        if (night && ThBanks[i].LockedAtNight) continue;
                        float d = ThBanks[i].Entrance.DistanceTo(at) + (float)_rng.NextDouble() * 1500f;
                        if (d < bestD) { bestD = d; best = i; }
                    }
                    if (best < 0) return false;
                    StartBankAt(best);
                    _job = kind;
                    RouteBlip(ref _jobBlip, _jobPos, 5, 108);
                    BossLine(9, "This is it! We're robbing a bank. Get ready!");
                    Notify("~o~Boss:~s~ hit the ~y~Fleeca on " + _bank.Name + "~s~. Bring a gun, aim at a teller, then cut the vault (~y~G~s~) and grab the cash (~y~E~s~).");
                    return true;
                }
            }
            return false;
        }

        /// <summary>Sets up the bank job at one branch (the boss's job, or a planned heist).</summary>
        private bool StartBankAt(int i)
        {
            if (i < 0 || i >= ThBanks.Length) return false;
            _bankIndex = i;
            _bank = ThBanks[i];
            _jobPos = _bank.Entrance;
            _tellersSpawned = false; _bankAlarm = false; _vaultMissing = false; _holdTeller = -1; _alarmAt = 0;
            _vaultObj = 0; _vaultStep = 0; _bankInterior = 0; _vaultChargeAt = Vector3.Zero;
            _tellerDone = new bool[_bank.Tellers.Length];
            _cashTaken = new bool[BankCash().Length];
            _tellerModel = HashKey("a_f_y_business_01");
            Function.Call(EN.REQUEST_MODEL, _tellerModel);
            Function.Call(TH.REQUEST_ANIM_DICT, "mp_am_hold_up");
            return true;
        }

        private int _bankIndex = -1;

        /// <summary>The cash piles in the vault: a heist also has the third one just inside the door.</summary>
        private Vector3[] BankCash()
        {
            if (_bank == null) return new Vector3[0];
            if (_hs == null || _bankIndex < 0) return _bank.Cash;
            var all = new List<Vector3>(_bank.Cash);
            all.Add(ThirdCash[_bankIndex]);
            return all.ToArray();
        }

        /// <summary>Ends the job: success counts it; a failure that isn't quiet has the boss say so.</summary>
        private void EndJob(bool success, bool quiet)
        {
            if (_hs != null && !_hsClosing) { HeistFail(success ? null : "~o~The heist is off.", !quiet); return; }   // ends the job too
            ThiefJob was = _job;
            _job = ThiefJob.None;
            RemoveBlip(ref _jobBlip);
            RemoveBlip(ref _jobBlip2);
            Ped p = PlayerPed();
            if (_work != ThWork.None) { StopWork(p); _work = ThWork.None; }
            if (_inside) LeaveHouse(p);
            if (_thCarLoading && _thCarModel != 0) Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _thCarModel);
            _thCarLoading = false;
            if (VehExists(_thCar)) WithHandle(EN.SET_VEHICLE_AS_NO_LONGER_NEEDED, _thCar.Handle);
            _thCar = null;
            if (was == ThiefJob.Bank || _bank != null) CleanUpBank(p);
            if (was == ThiefJob.ShopSafe) CleanUpSafe();
            if (_workCar != null) { _workCar = null; }
            DeleteObject(ref _workProp);
            _pickTarget = null;
            _jobEscaping = false;
            _thCopsLine = false;
            if (success) _thJobs++;
            else if (!quiet) BossLine(11, "You blew it! Be careful next time.");
            _thNextJob = Game.GameTime + (int)(_thJobMs * (0.75 + _rng.NextDouble() * 0.5));
        }

        private bool JobAllDone() { return _jobEscaping && _loot == 0; }

        private int PickSpot(ThSpot[] list, string tag, Vector3 from, float maxDist)
        {
            var near = new List<int>();
            int nearest = -1; float nd = float.MaxValue;
            for (int i = 0; i < list.Length; i++)
            {
                if (_thDone.Contains(tag + i)) continue;
                float d = list[i].Pos.DistanceTo(from);
                if (d < 40f) continue;   // not the one the player is standing at
                if (d <= maxDist) near.Add(i);
                if (d < nd) { nd = d; nearest = i; }
            }
            if (near.Count > 0) return near[_rng.Next(near.Count)];
            return nearest;
        }

        private static int NearestSpot(ThSpot[] list, Vector3 from)
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < list.Length; i++) { float d = list[i].Pos.DistanceTo(from); if (d < bd) { bd = d; best = i; } }
            return best;
        }

        // ------------------------------------------------------------ slow checks for the running job

        private void JobCheck(int now, Ped p)
        {
            int limit = _job == ThiefJob.Bank ? 20 * 60000 : 15 * 60000;
            if (now - _jobSince > limit && _loot == 0 && !_inside) { Notify("~o~Too slow: the job's off."); EndJob(false, false); return; }
            switch (_job)
            {
                case ThiefJob.Shop: ShopCheck(now, p); break;
                case ThiefJob.Car:
                case ThiefJob.Bike: CarCheck(now, p); break;
                case ThiefJob.House:
                case ThiefJob.Apartment: HouseCheck(now, p); break;
                case ThiefJob.Bank: BankCheck(now, p); break;
                case ThiefJob.ShopSafe: SafeCheck(now, p); break;
                case ThiefJob.Heist: HeistCheck(now, p); break;
                case ThiefJob.StreetSmash:
                case ThiefJob.CarSmash:
                    if (now - _jobSince > (_job == ThiefJob.CarSmash ? 8 : 6) * 60000 && _loot == 0) { Notify("~o~Too slow: the job's off."); EndJob(false, false); }
                    break;
            }
        }

        /// <summary>Every frame: prompts and keys for the work at hand.</summary>
        private void ThiefFrame(int now, Ped p)
        {
            if (_hornHold) { BlockHorn(); if (!Function.Call<bool>(PW.IS_DISABLED_CONTROL_PRESSED, 0, 86)) _hornHold = false; }
            if (p.IsDead || _thDied) return;
            GetawayFrame(p);
            if (_work != ThWork.None) { WorkFrame(now, p); return; }
            if (_inside) return;
            switch (_job)
            {
                case ThiefJob.Car:
                case ThiefJob.Bike: if (CarFrame(now, p)) return; break;
                case ThiefJob.House:
                case ThiefJob.Apartment: if (HouseFrame(now, p)) return; break;
                case ThiefJob.Bank: if (BankFrame(now, p)) return; break;
                case ThiefJob.ShopSafe: if (SafeFrame(now, p)) return; break;
                case ThiefJob.Heist: if (TruckFrame(now, p)) return; break;
            }
            if (TableFrame(p)) return;
            if (_thFree || _job == ThiefJob.Atm) if (AtmFrame(now, p)) return;
            if (SmashFrame(now, p)) return;
            if (_thFree || _job == ThiefJob.Pickpocket) PickFrame(now, p);
        }

        /// <summary>Things that happen with or without a job: the shop clerk's Khmer voice, a sold car going away,
        /// a pickpocket victim noticing, the nearest ATM.</summary>
        private void AmbientThief(int now, Ped p)
        {
            ShopVoices(now, p);
            if (_thRoles.Count > 0)
            {
                var gone = new List<int>();
                foreach (int h in _thRoles.Keys) if (!Function.Call<bool>(N.DOES_ENTITY_EXIST, h)) gone.Add(h);
                foreach (int h in gone) _thRoles.Remove(h);   // a handle the game hands out again must not keep an old role
            }
            if (VehExists(_thSold))
            {
                Vehicle inside = CarOf(p.Handle, false);
                bool inIt = inside != null && inside.Handle == _thSold.Handle;
                if (!inIt && (_thSold.Position.DistanceTo(p.Position) > 30f || !Function.Call<bool>(PD.IS_ENTITY_ON_SCREEN, _thSold.Handle)))
                {
                    Function.Call(TH.SET_ENTITY_AS_MISSION_ENTITY, _thSold.Handle, true, true);
                    WithHandle(TH.DELETE_VEHICLE, _thSold.Handle);
                    _thSold = null;
                }
            }
            else _thSold = null;
            if (_pickVictim != null && now >= _pickNoticeAt)
            {
                Ped v = _pickVictim;
                _pickVictim = null;
                if (PedExists(v) && !v.IsDead)
                {
                    if (v.Position.DistanceTo(p.Position) < 15f && Sees(v, p)) Noticed(v, p);
                    else if (_enabled && _npcVoices) SayLine(v, "victim", 2, true);   // "My wallet!"
                }
            }
            // the ATM next to the player (for the G prompt)
            _nearAtm = 0;
            if ((_thFree || _job == ThiefJob.Atm) && _work == ThWork.None && OnFootStill(p))
                foreach (int m in AtmModels)
                {
                    Vector3 pos = p.Position;
                    int obj = Function.Call<int>(TH.GET_CLOSEST_OBJECT_OF_TYPE, pos.X, pos.Y, pos.Z, 2.5f, m, false, false, false);
                    if (obj == 0) continue;
                    Vector3 a = EntityPos(obj);
                    // the game's own "Press E to access the ATM" box: keep the two prompts apart
                    if (Math.Abs(pos.X - a.X) <= 1f && Math.Abs(pos.Y - a.Y) <= 1f && Math.Abs(pos.Z - (a.Z + 1f)) <= 1f) continue;
                    _nearAtm = obj;
                    break;
                }
            SmashScan(now, p);
            // pickpocket target behind the player's victim
            _pickTarget = null;
            if ((_thFree || _job == ThiefJob.Pickpocket) && _work == ThWork.None && !_inside
                && !Function.Call<bool>(TH.IS_PED_IN_ANY_VEHICLE, p.Handle, false))
                _pickTarget = FindPickTarget(p);
        }

        private void ReleaseSoldCar()
        {
            if (VehExists(_thSold))
            {
                Vehicle inside = CarOf(PlayerPed().Handle, false);
                if (inside == null || inside.Handle != _thSold.Handle)
                {
                    Function.Call(TH.SET_ENTITY_AS_MISSION_ENTITY, _thSold.Handle, true, true);
                    WithHandle(TH.DELETE_VEHICLE, _thSold.Handle);
                }
                else WithHandle(EN.SET_VEHICLE_AS_NO_LONGER_NEEDED, _thSold.Handle);
            }
            _thSold = null;
        }

        // ------------------------------------------------------------ the player's timed work

        private void BeginWork(ThWork w, Ped p, int ms, string dict, string clip, string scenario)
        {
            PlayerWork(p, dict, clip, scenario);
            _work = w;
            _workStart = Game.GameTime;
            _workEnd = _workStart + ms;
            _workPos = p.Position;
            _workAlarm = false;
        }

        private void WorkFrame(int now, Ped p)
        {
            if (p.Position.DistanceTo(_workPos) > (_work == ThWork.Kick ? 3.5f : 1.6f) || Function.Call<bool>(TH.IS_PED_IN_ANY_VEHICLE, p.Handle, false))
            {
                StopWork(p);
                ThWork stopped = _work;
                _work = ThWork.None;
                if (stopped == ThWork.Vault) _vaultStep = 0;
                if (stopped == ThWork.Safe) { DeleteObject(ref _workProp); if (!_truckDrill) ReleaseThermite(); _truckDrill = false; }
                if (stopped == ThWork.Vault) DeleteObject(ref _workProp);
                if (stopped == ThWork.CarSmash) _workCar = null;
                Notify("~o~Stopped.");
                return;
            }
            switch (_work)
            {
                case ThWork.Atm:
                    Progress("Breaking into the ATM...", now, _workStart, _workEnd);
                    if (!_workAlarm && now - _workStart > 4000)
                    {
                        _workAlarm = true;
                        Notify("~r~The ATM's alarm went off!");
                        GiveWanted(2, _workPos);
                    }
                    if (now >= _workEnd)
                    {
                        StopWork(p);
                        _work = ThWork.None;
                        _atmCooldown[AtmKey(_workAtm)] = now + 10 * 60000;
                        PlayerLine("thief_shout", 10);   // "Let's go!"
                        bool chainAtm = _hs != null && _hs.Kind == HeistTarget.AtmRun && _hs.Stage == HeistStage.OnSite && _job == ThiefJob.Atm && _workPos.DistanceTo(_jobPos) < 15f;
                        if (chainAtm) { HeistChainNext(4000 + _rng.Next(3001)); break; }
                        AddLoot(400 + _rng.Next(801), _workPos, 120f);
                        if (_job == ThiefJob.Atm && _hs == null) { _jobEscaping = true; _thDone.Add("atm" + _jobIndex); RemoveBlip(ref _jobBlip); }
                    }
                    break;
                case ThWork.Lock:
                    Progress("Picking the lock...", now, _workStart, _workEnd);
                    if (now >= _workEnd)
                    {
                        StopWork(p);
                        _work = ThWork.None;
                        if (_rng.Next(100) < 12)
                        {
                            Notify("~r~The lock jammed with a bang.~s~ Someone may have heard that. Try again.");
                            WitnessCall(_jobPos, 1, null);
                            return;
                        }
                        EnterHouse(now, p, false);
                    }
                    break;
                case ThWork.Vault:
                    Progress(_hs != null && _hs.Loud ? "Placing the charge..." : _hs != null ? "Drilling the vault..." : "Cutting the vault open...", now, _workStart, _workEnd);
                    if (now >= _workEnd)
                    {
                        StopWork(p);
                        _work = ThWork.None;
                        DeleteObject(ref _workProp);
                        if (_hs != null && _hs.Loud)
                        {
                            // the charge burns for 8 s: stand back
                            _toolThermal = Math.Max(0, _toolThermal - 1);
                            SaveThiefTools();
                            _vaultStep = 10;
                            _vaultFuseAt = now + 8000;
                            _vaultChargeAt = Function.Call<Vector3>(TS.GET_OFFSET_FROM_ENTITY_IN_WORLD_COORDS, p.Handle, 0f, 0.55f, 0.15f);
                            int h = HashKey("hei_prop_heist_thermite");
                            if (!Function.Call<bool>(TH.IS_MODEL_IN_CDIMAGE, h)) h = HashKey("prop_bomb_01_s");
                            Function.Call(EN.REQUEST_MODEL, h);
                            if (Function.Call<bool>(EN.HAS_MODEL_LOADED, h))
                            {
                                Vector3 at = _vaultChargeAt;
                                _workProp = Function.Call<int>(TS.CREATE_OBJECT, h, at.X, at.Y, at.Z, false, false, false);
                                if (_workProp != 0) Function.Call(TH.FREEZE_ENTITY_POSITION, _workProp, true);
                                Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, h);
                            }
                            foreach (CrewMember c in _crew)
                                if (c != null && !c.Down && PedExists(c.Ped) && !c.Ped.IsDead && _enabled && _npcVoices) { SayLine(c.Ped, "crew", 7, true); break; }   // "Stand back! It's going to blow!"
                            break;
                        }
                        _vaultStep = 2;
                        _vaultOpenStart = now;
                        if (_vaultObj != 0) Function.Call(TH.FREEZE_ENTITY_POSITION, _vaultObj, true);
                        PlayerLine("thief_shout", 9);   // "Hurry up!"
                    }
                    break;
                case ThWork.Pry:
                case ThWork.Till:
                    Progress(_work == ThWork.Till ? "Prying the till open..." : "Prying it open...", now, _workStart, _workEnd);
                    if (now >= _workEnd) { StopWork(p); bool till = _work == ThWork.Till; _work = ThWork.None; FinishPry(p, now, till); }
                    break;
                case ThWork.CarSmash: CarSmashFrame(now, p); break;
                case ThWork.Safe:
                    if (_truckDrill)
                    {
                        Progress("Drilling the lock...", now, _workStart, _workEnd);
                        if (now >= _workEnd) { StopWork(p); _work = ThWork.None; TruckWorkDone(p, ThWork.Safe); }
                    }
                    else SafeWorkFrame(now, p);
                    break;
                case ThWork.SafeGrab:
                    Progress("Grabbing the cash...", now, _workStart, _workEnd);
                    if (now >= _workEnd) { StopWork(p); _work = ThWork.None; if (!TruckWorkDone(p, ThWork.SafeGrab)) FinishSafeGrab(p); }
                    break;
                case ThWork.Kick:
                    if (now >= _workEnd) { StopWork(p); _work = ThWork.None; EnterHouse(now, p, true); }
                    break;
                case ThWork.Grab:
                    Progress("Grabbing the cash...", now, _workStart, _workEnd);
                    if (now >= _workEnd)
                    {
                        StopWork(p);
                        _work = ThWork.None;
                        if (_cashTaken != null && _workIndex >= 0 && _workIndex < _cashTaken.Length) _cashTaken[_workIndex] = true;
                        AddLoot(_hs != null ? 35000 + _rng.Next(20001) : 15000 + _rng.Next(15001), _bank != null ? _bank.Entrance : _workPos, 150f);
                        _jobEscaping = true;
                    }
                    break;
            }
        }

        // ------------------------------------------------------------ ATM

        private Vector3 EntityPos(int handle) { return Function.Call<Vector3>(TH_GET_ENTITY_COORDS, handle, true); }

        private string AtmKey(int obj)
        {
            Vector3 v = EntityPos(obj);
            return (int)Math.Round(v.X) + ":" + (int)Math.Round(v.Y);
        }

        private bool AtmFrame(int now, Ped p)
        {
            int obj = _nearAtm;
            if (obj == 0 || !Function.Call<bool>(N.DOES_ENTITY_EXIST, obj)) return false;
            if (Function.Call<bool>(TH.HAS_OBJECT_BEEN_BROKEN, obj, 0)) return false;
            int until;
            if (_atmCooldown.TryGetValue(AtmKey(obj), out until) && now < until) return false;
            HelpText("Press ~INPUT_DETONATE~ to break into the ATM");
            if (!PressedG()) return true;
            if (Wanted() > 0) { Notify("Lose the police first."); return true; }
            _workAtm = obj;
            BeginWork(ThWork.Atm, p, (int)(9000 * HackerFactor()), null, null, "WORLD_HUMAN_HAMMERING");
            if (HackerFactor() < 1f) HackerHelps(p);
            WitnessCall(p.Position, 1, null);
            return true;
        }

        // ------------------------------------------------------------ shop

        private void ShopCheck(int now, Ped p)
        {
            Vector3 till = ThShops[_jobIndex].Pos;
            float d = p.Position.DistanceTo(till);
            if (!_shopRobbed)
            {
                int c = CashNow();
                if (d >= 15f || _shopCashStart < 0) { _shopCashStart = c; _shopEarnedStart = _thEarned; }   // the baseline follows until the player is in the shop
                else
                {
                    int gain = (c - _shopCashStart) - (_thEarned - _shopEarnedStart);   // only what the game's own hold-up paid
                    if (c >= 0 && gain >= 100) { _shopRobbed = true; _shopGain = gain; RemoveBlip(ref _jobBlip); }
                }
            }
            if (_hs != null && _hs.Kind == HeistTarget.Spree)
            {
                if (_shopRobbed && (d > 25f || Function.Call<bool>(TH.IS_PED_IN_ANY_VEHICLE, p.Handle, false))) HeistChainNext(8000);
                return;
            }
            if (_shopRobbed && Wanted() == 0 && d > 150f)
            {
                int bonus = (int)((long)Math.Max(100, _shopGain / 4) * _thPayPercent / 100);
                _thDone.Add("shop" + _jobIndex);
                PayThief(bonus, "The boss's cut for the shop.");
                BossLine(10, "Nice work! Here's your cut.");
                EndJob(true, true);
            }
        }

        /// <summary>The game's own shop clerk speaks Khmer while the player robs the shop.</summary>
        private void ShopVoices(int now, Ped p)
        {
            Ped clerk = null;
            foreach (Ped w in NativeNearbyPeds(p, 12f))
                if (PedExists(w) && Function.Call<int>(MN.GET_ENTITY_MODEL, w.Handle) == ShopKeeperModel) { clerk = w; break; }
            if (clerk == null) { _clerk = 0; return; }
            if (clerk.Handle != _clerk) { _clerk = clerk.Handle; _clerkAimed = _clerkFled = _clerkWanted = false; }
            if (!_enabled || !_npcVoices || clerk.IsDead) return;
            Function.Call(TH.STOP_CURRENT_PLAYING_AMBIENT_SPEECH, clerk.Handle);
            if (!_clerkAimed && AimingAt(clerk))
            {
                _clerkAimed = true;
                Function.Call(TH.STOP_CURRENT_PLAYING_AMBIENT_SPEECH, p.Handle);
                PlayerLine("thief_shout", 1);                // "This is a robbery!"
                SayLine(clerk, "clerk", 1 + _rng.Next(3), true);
            }
            else if (_clerkAimed && !_clerkFled && Function.Call<bool>(TH.IS_PED_FLEEING, clerk.Handle)) { _clerkFled = true; SayLine(clerk, "clerk", 5, true); }
            else if (_clerkAimed && !_clerkWanted && Wanted() > 0) { _clerkWanted = true; SayLine(clerk, "clerk", 6, true); }
        }

        // ------------------------------------------------------------ car and motorbike to order

        private bool FindTheftSpot(Vector3 from, out Vector3 pos, out float heading)
        {
            for (int i = 0; i < 16; i++)
            {
                double a = _rng.NextDouble() * Math.PI * 2;
                float d = 300f + (float)_rng.NextDouble() * 400f;
                float x = from.X + (float)Math.Cos(a) * d, y = from.Y + (float)Math.Sin(a) * d;
                var outPos = new OutputArgument();
                var outHead = new OutputArgument();
                if (!Function.Call<bool>(EN.GET_CLOSEST_VEHICLE_NODE_WITH_HEADING, x, y, from.Z, outPos, outHead, 0, 3f, 0)) continue;   // roads with traffic only
                Vector3 node = outPos.GetResult<Vector3>();
                float dist = node.DistanceTo(from);
                if (dist < 250f || dist > 800f) continue;
                var side = new OutputArgument();
                Vector3 at = Function.Call<bool>(TH.GET_POSITION_BY_SIDE_OF_ROAD, node.X, node.Y, node.Z, -1, side) ? side.GetResult<Vector3>() : node;
                if (at.DistanceTo(node) > 12f) at = node;
                if (Function.Call<bool>(TH.IS_SPHERE_VISIBLE, at.X, at.Y, at.Z, 4f)) continue;
                if (Function.Call<bool>(TH.IS_ANY_VEHICLE_NEAR_POINT, at.X, at.Y, at.Z, 4f)) continue;
                pos = at;
                heading = outHead.GetResult<float>();
                return true;
            }
            pos = Vector3.Zero; heading = 0;
            return false;
        }

        private void CarCheck(int now, Ped p)
        {
            if (_thCarLoading)
            {
                if (!Function.Call<bool>(EN.HAS_MODEL_LOADED, _thCarModel))
                {
                    if (now - _jobSince > 10000) { Notify("~o~The boss changed his mind."); EndJob(false, true); }
                    return;
                }
                _thCarLoading = false;
                _thCar = Function.Call<Vehicle>(EN.CREATE_VEHICLE, _thCarModel, _jobPos.X, _jobPos.Y, _jobPos.Z, (float)_jobT, false, false, false);
                Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _thCarModel);
                if (!VehExists(_thCar)) { EndJob(false, true); return; }
                Function.Call(EN.SET_VEHICLE_ON_GROUND_PROPERLY, _thCar.Handle, 5f);
                int c = ThColours[_thColour];
                Function.Call(TH.SET_VEHICLE_COLOURS, _thCar.Handle, c, c);
                if (_job == ThiefJob.Car)
                {
                    Function.Call(TH.SET_VEHICLE_DOORS_LOCKED, _thCar.Handle, 7);   // locked, but the window can be broken (the game plays the break-in)
                    Function.Call(TH.SET_VEHICLE_NEEDS_TO_BE_HOTWIRED, _thCar.Handle, true);
                    int alarm = _thCarTier == 0 ? 30 : _thCarTier == 1 ? 50 : _thCarTier == 2 ? 70 : 100;
                    Function.Call(TH.SET_VEHICLE_ALARM, _thCar.Handle, _rng.Next(100) < alarm);
                }
                else Function.Call(TH.SET_VEHICLE_DOORS_LOCKED, _thCar.Handle, 1);
                Function.Call(TH.SET_VEHICLE_ENGINE_ON, _thCar.Handle, false, true, false);
                Function.Call(TH.SET_VEHICLE_CAN_BE_USED_BY_FLEEING_PEDS, _thCar.Handle, false);
                // the search area: the car is somewhere inside, not in the middle
                double a = _rng.NextDouble() * Math.PI * 2;
                float off = 30f + (float)_rng.NextDouble() * 40f;
                Vector3 centre = _jobPos + new Vector3((float)Math.Cos(a) * off, (float)Math.Sin(a) * off, 0);
                AreaBlip(ref _jobBlip, centre, 110f);
                RouteBlip(ref _jobBlip2, centre, 5, 0);
                return;
            }
            if (!VehExists(_thCar) || !Function.Call<bool>(PW.IS_VEHICLE_DRIVEABLE, _thCar.Handle, false))
            {
                Notify("~r~The " + _thCarName + " is wrecked.");
                EndJob(false, false);
                return;
            }
            Vehicle mine = CarOf(p.Handle, false);
            bool driving = mine != null && mine.Handle == _thCar.Handle && Function.Call<int>(PD.GET_PED_IN_VEHICLE_SEAT, _thCar.Handle, -1, false) == p.Handle;
            if (_jobStep == 0)
            {
                if (_jobBlip2 != 0 && _thCar.Position.DistanceTo(p.Position) < 45f)
                {
                    RemoveBlip(ref _jobBlip);
                    RemoveBlip(ref _jobBlip2);
                    _jobBlip = Function.Call<int>(EN.ADD_BLIP_FOR_ENTITY, _thCar.Handle);
                    Function.Call(EN.SET_BLIP_COLOUR, _jobBlip, 5);
                }
                if (driving)
                {
                    _jobStep = 1;
                    Function.Call(TH.SET_VEHICLE_IS_STOLEN, _thCar.Handle, true);
                    RemoveBlip(ref _jobBlip);
                    RemoveBlip(ref _jobBlip2);
                    int i = NearestSpot(ThDrops, p.Position);
                    _thDropName = ThDrops[i].Name;
                    _thDrop = SnapToRoad(ThDrops[i].Pos);
                    RouteBlip(ref _jobBlip, _thDrop, 5, 50);
                    Notify("~o~Boss:~s~ bring it to ~y~" + _thDropName + "~s~. No scratches.");
                    if (_thCarTier == 3) _jobUntil = now + 120000;   // a super car's owner reports it after a while
                }
                return;
            }
            if (_thCarTier == 3 && !_thCarSuperFlag && now >= _jobUntil)
            {
                _thCarSuperFlag = true;
                Function.Call(TH.SET_VEHICLE_IS_WANTED, _thCar.Handle, true);
                Notify("~r~The owner reported the " + _thCarName + " stolen.~s~ The police know the car.");
            }
        }

        private Vector3 SnapToRoad(Vector3 at)
        {
            var outPos = new OutputArgument();
            var outHead = new OutputArgument();
            if (Function.Call<bool>(EN.GET_CLOSEST_VEHICLE_NODE_WITH_HEADING, at.X, at.Y, at.Z, outPos, outHead, 1, 3f, 0))
            {
                Vector3 n = outPos.GetResult<Vector3>();
                if (n.DistanceTo(at) < 120f) return n;
            }
            return at;
        }

        private bool CarFrame(int now, Ped p)
        {
            if (_jobStep != 1 || !VehExists(_thCar)) return false;
            Vehicle mine = CarOf(p.Handle, false);
            if (mine == null || mine.Handle != _thCar.Handle) return false;
            if (_thCar.Position.DistanceTo(_thDrop) > 8f) return false;
            BlockHorn();   // E is also the horn
            if (Wanted() > 0)
            {
                if (!_thFenceWarned)
                {
                    _thFenceWarned = true;
                    OffscreenLine("fence", 4, "male_c", "~y~Buyer:~w~ ", false, "Are the cops on you? Don't bring them here!");
                }
                HelpText("Lose the police first.");
                return true;
            }
            if (Function.Call<float>(TH.GET_ENTITY_SPEED, _thCar.Handle) > 1.5f) { HelpText("Stop here to hand over the " + _thCarName + "."); return true; }
            HelpText("Press ~INPUT_CONTEXT~ to hand over the " + _thCarName);
            if (PressedEInVehicle()) Deliver(p);
            return true;
        }

        private void Deliver(Ped p)
        {
            float body = Function.Call<float>(TH.GET_VEHICLE_BODY_HEALTH, _thCar.Handle);
            float engine = Function.Call<float>(TH.GET_VEHICLE_ENGINE_HEALTH, _thCar.Handle);
            float health = Math.Max(0.3f, Math.Min(1f, (body + engine) / 2000f));
            int cls = Function.Call<int>(TH.GET_VEHICLE_CLASS, _thCar.Handle);
            int baseValue;
            switch (cls)
            {
                case 0: baseValue = 600; break;
                case 1: baseValue = 900; break;
                case 2: baseValue = 1300; break;
                case 3: case 4: baseValue = 1500; break;
                case 5: baseValue = 3500; break;
                case 6: baseValue = 3000; break;
                case 7: baseValue = 7500; break;
                case 8: baseValue = 800; break;
                case 9: baseValue = 1200; break;
                default: baseValue = 700; break;
            }
            baseValue += baseValue / 5;   // the model and colour the boss asked for
            int pay = (int)((long)(baseValue * health) * _thPayPercent / 100);
            OffscreenLine("fence", health < 0.6f ? 3 : 1, "male_c", "~y~Buyer:~w~ ", false, health < 0.6f ? "Too much damage! I'll pay you less." : "Nice car. Here's your money.");
            PayThief(pay, "Sold the " + _thCarName + ".");
            Function.Call(TH.TASK_LEAVE_VEHICLE, p.Handle, _thCar.Handle, 0);
            Function.Call(TH.SET_VEHICLE_DOORS_LOCKED, _thCar.Handle, 2);
            _thSold = _thCar;   // taken away once the player has walked off (AmbientThief)
            _thCar = null;
            EndJob(true, true);
        }

        // ------------------------------------------------------------ pickpocketing

        private Ped FindPickTarget(Ped p)
        {
            Ped best = null; float bd = 1.4f;
            foreach (Ped w in NativeNearbyPeds(p, 3f))
            {
                if (!PedExists(w) || w.IsDead || w.Handle == p.Handle || _picked.Contains(w.Handle)) continue;
                if (Function.Call<bool>(PW.IS_PED_A_PLAYER, w.Handle) || Function.Call<bool>(TH.IS_PED_IN_ANY_VEHICLE, w.Handle, false)) continue;
                int t = Function.Call<int>(EN.GET_PED_TYPE, w.Handle);
                if (t == 28) continue;   // animals
                if (Function.Call<bool>(TH.IS_ENTITY_A_MISSION_ENTITY, w.Handle) && !_thRoles.ContainsKey(w.Handle)) continue;
                if (IsParkedStoryPed(w)) continue;
                float d = w.Position.DistanceTo(p.Position);
                if (d > bd) continue;
                Vector3 pp = p.Position;
                Vector3 off = Function.Call<Vector3>(TH.GET_OFFSET_FROM_ENTITY_GIVEN_WORLD_COORDS, w.Handle, pp.X, pp.Y, pp.Z);
                if (off.Y > -0.25f || Math.Abs(off.X) > 0.9f) continue;   // not right behind them
                best = w; bd = d;
            }
            return best;
        }

        private void PickFrame(int now, Ped p)
        {
            Ped v = _pickTarget;
            if (v == null || !PedExists(v) || v.IsDead || v.Position.DistanceTo(p.Position) > 1.6f) return;
            HelpText("Press ~INPUT_CONTEXT~ to pick their pocket");
            if (!PressedE()) return;
            _pickTarget = null;
            _picked.Add(v.Handle);
            Function.Call(TH.REQUEST_ANIM_DICT, "mp_common");
            if (Function.Call<bool>(TH.HAS_ANIM_DICT_LOADED, "mp_common"))
                Function.Call(TH.TASK_PLAY_ANIM, p.Handle, "mp_common", "givetake1_a", 8f, -8f, 1500, 48, 0f, false, false, false);
            int chance = 65;
            if (Function.Call<bool>(TH.GET_PED_STEALTH_MOVEMENT, p.Handle)) chance += 20;
            if (Function.Call<bool>(TH.IS_PED_RUNNING, p.Handle) || Function.Call<bool>(TH.IS_PED_SPRINTING, p.Handle)) chance -= 20;
            if (IsNight()) chance += 10;
            int witnesses = 0;
            foreach (Ped w in NativeNearbyPeds(p, 15f))
                if (PedExists(w) && !w.IsDead && w.Handle != v.Handle && witnesses < 3 && Function.Call<int>(EN.GET_PED_TYPE, w.Handle) != 28 && Sees(w, p)) witnesses++;
            chance -= witnesses * 10;
            if (IsCopPed(v)) chance = 0;
            if (_rng.Next(100) >= chance) { Noticed(v, p); return; }
            int cash = Function.Call<int>(TH.GET_PED_MONEY, v.Handle);
            if (cash <= 0) cash = _rng.Next(100) < 5 ? 500 + _rng.Next(1001) : 20 + _rng.Next(181);
            Function.Call(TH.SET_PED_MONEY, v.Handle, 0);
            PayThief(cash, "Wallet lifted.");
            if (_rng.Next(100) < 25) { _pickVictim = v; _pickNoticeAt = now + 3000 + _rng.Next(3000); }
            if (_job == ThiefJob.Pickpocket)
            {
                _pickCount++;
                if (_pickCount >= _pickGoal)
                {
                    PayThief((int)(300L * _thPayPercent / 100), "The boss's cut for the wallets.");
                    BossLine(10, "Nice work! Here's your cut.");
                    EndJob(true, true);
                }
                else Notify("~o~" + _pickCount + " / " + _pickGoal + " wallets.");
            }
        }

        /// <summary>The victim caught the player: a Khmer shout, then they run and call, fight, or shout for the police.</summary>
        private void Noticed(Ped v, Ped p)
        {
            _thRoles[v.Handle] = "victim";
            Function.Call(TH.TASK_TURN_PED_TO_FACE_ENTITY, v.Handle, p.Handle, 1500);
            if (_enabled && _npcVoices) SayLine(v, "victim", _rng.Next(2) == 0 ? 1 : 6, true);   // "Thief! Catch him!" / "Help! There's a thief!"
            if (IsCopPed(v)) { GiveWanted(1, v.Position); return; }
            int r = _rng.Next(100);
            bool canFight = Function.Call<int>(EN.GET_PED_TYPE, v.Handle) == 4;   // a civilian man
            if (r < 50 || (!canFight && r < 75))
            {
                Function.Call(TH.TASK_SMART_FLEE_PED, v.Handle, p.Handle, 60f, 12000, false, false);
                WitnessCall(v.Position, 1, v);
            }
            else if (r < 75 && canFight) Function.Call(TH.TASK_COMBAT_PED, v.Handle, p.Handle, 0, 16);
            else WitnessCall(v.Position, 1, null);
        }

        // ------------------------------------------------------------ house and apartment burglary

        private bool HouseFrame(int now, Ped p)
        {
            if (_jobEscaping) return false;
            Vector3 door = _jobPos, at = p.Position;
            float flat = new Vector2(at.X - door.X, at.Y - door.Y).Length();
            if (flat > 1.8f || Math.Abs(at.Z - door.Z) > 2.5f || Function.Call<bool>(TH.IS_PED_IN_ANY_VEHICLE, p.Handle, false)) return false;
            HelpText("Press ~INPUT_CONTEXT~ to pick the lock, ~INPUT_DETONATE~ to kick the door in");
            if (PressedG())
            {
                if (Wanted() > 0) { Notify("Lose the police first."); return true; }
                FaceTowards(p, door + Function.Call<Vector3>(PM.GET_ENTITY_FORWARD_VECTOR, p.Handle));
                if (Function.Call<bool>(TH.DOES_ANIM_DICT_EXIST, "missheistpaletoscore2")) Function.Call(TH.REQUEST_ANIM_DICT, "missheistpaletoscore2");
                BeginWork(ThWork.Kick, p, 2500, "missheistpaletoscore2", "smash_lock_franklin", null);
                HeardCall(door, 1, 25f, 60);
                return true;
            }
            if (!PressedE()) return true;
            if (Wanted() > 0) { Notify("Lose the police first."); return true; }
            BeginWork(ThWork.Lock, p, (int)((8000 + _rng.Next(4000)) * HackerFactor()), "missheistfbisetup1", "unlock_loop_janitor", "PROP_HUMAN_PARKING_METER");
            if (HackerFactor() < 1f) HackerHelps(p);
            return true;
        }

        private bool _houseSafe;

        private void EnterHouse(int now, Ped p, bool kicked)
        {
            bool house = _job == ThiefJob.House;
            int h = ClockHour();
            int homeChance = h >= 8 && h < 18 ? 15 : h >= 18 && h < 23 ? 55 : 80;
            if (!house) homeChance += 10;
            bool home = _rng.Next(100) < homeChance;
            _ownerAsleep = home && (h >= 23 || h < 7) && !(kicked && _rng.Next(100) < 40);   // the bang woke them
            _ownerAwake = home && !_ownerAsleep;
            _houseAlarm = _rng.Next(100) < (house ? 30 : 20) + (kicked ? 15 : 0);
            _houseSafe = _rng.Next(100) < (house ? 35 : 20);
            _houseCalled = false;
            _rooms = house ? 3 : 2;
            _room = 0;
            _houseLoot = 0;
            _nextRoom = now + 1600;
            _inside = true;
            _jobStep = 1;
            Function.Call(TH.DO_SCREEN_FADE_OUT, 800);
        }

        private void HouseCheck(int now, Ped p)
        {
            if (!_inside) return;
            if (_jobStep == 1)
            {
                if (!Function.Call<bool>(TH.IS_SCREEN_FADED_OUT) && now < _nextRoom) return;
                Function.Call(TH.FREEZE_ENTITY_POSITION, p.Handle, true);
                Function.Call(TH.SET_ENTITY_VISIBLE, p.Handle, false, false);
                _jobStep = 2;
                _nextRoom = now + 2500;
                Notify("~o~Inside.~s~ Searching the place...");
                return;
            }
            if (_jobStep != 2 || now < _nextRoom) return;
            string[] names = _job == ThiefJob.House ? new[] { "living room", "bedroom", "kitchen" } : new[] { "bedroom", "living room" };
            // an owner who is home speaks up as the player gets further in
            if ((_ownerAwake && _room == 1) || (_ownerAsleep && _room == 1 && _rng.Next(100) < 35))
            {
                if (!_houseCalled)
                {
                    _houseCalled = true;
                    OffscreenLine("resident", _rng.Next(2) == 0 ? 1 : 2, _rng.Next(2) == 0 ? "female_b" : "male_c", "~y~Owner:~w~ ", false, "Who's there? Get out of my house!");
                    _nextRoom = now + 2500;
                    _room = _rooms;   // time to leave
                    return;
                }
            }
            if (_room == 1 && _houseSafe)
            {
                _houseSafe = false;
                int extra; string text;
                int safeLoot = HouseSafe(_job == ThiefJob.House, out extra, out text);
                if (text != null) Notify(safeLoot > 0 ? "~g~" + text : "~o~" + text);
                _houseLoot += safeLoot;
                _nextRoom = now + 1500 + extra;
                return;
            }
            if (_room < _rooms)
            {
                int found = _job == ThiefJob.House ? 100 + _rng.Next(701) : 50 + _rng.Next(451);
                if (_rng.Next(100) < 20) found += _job == ThiefJob.House ? 500 + _rng.Next(1001) : 200 + _rng.Next(401);   // jewellery, a laptop
                _houseLoot += found;
                Notify("Searched the " + names[Math.Min(_room, names.Length - 1)] + ": ~g~" + MoneyText(found));
                _room++;
                _nextRoom = now + 3200;
                return;
            }
            // out again
            LeaveHouse(p);
            _thDone.Add((_job == ThiefJob.House ? "house" : "apt") + _jobIndex);
            RemoveBlip(ref _jobBlip);
            if (_houseLoot > 0) AddLoot(_houseLoot, _jobPos, 120f);
            _jobEscaping = true;
            if (_houseLoot == 0) EndJob(false, false);
            if (_houseCalled)
            {
                OffscreenLine("resident", 3, "female_b", "~y~Owner:~w~ ", false, "I'm calling the police!");
                StarsLater(_ownerAwake ? 2 : 1, _jobPos, 7000);
            }
            else if (_houseAlarm) { Notify("~r~A burglar alarm!"); GiveWanted(2, _jobPos); }
            else if (_job == ThiefJob.Apartment && _rng.Next(100) < 20) WitnessCall(_jobPos, 1, null);   // a neighbour in the corridor
            PlayerLine("thief_shout", 10);   // "Let's go!"
        }

        private void LeaveHouse(Ped p)
        {
            _inside = false;
            if (PedExists(p))
            {
                Function.Call(TH.FREEZE_ENTITY_POSITION, p.Handle, false);
                Function.Call(TH.SET_ENTITY_VISIBLE, p.Handle, true, false);
            }
            Function.Call(TH.DO_SCREEN_FADE_IN, 800);
        }

        // ------------------------------------------------------------ the bank

        private void BankCheck(int now, Ped p)
        {
            ThBank b = _bank;
            if (b == null) return;
            float d = p.Position.DistanceTo(b.Entrance);
            if (b.LockedAtNight && (ClockHour() >= b.CloseHour || ClockHour() < 7))
            {
                if (!_tellersSpawned) { Notify("~o~The bank has closed for the night.~s~ The job's off."); EndJob(false, true); return; }
                // the game locks these front doors after hours once the player is 12 m away: keep them open while inside
                if (Function.Call<int>(TH.GET_INTERIOR_FROM_ENTITY, p.Handle) == _bankInterior && d < 11f)
                    foreach (int door in b.Doors) Function.Call(TH_DOOR_SYSTEM_SET_DOOR_STATE, door, 0, false, true);
            }
            if (!_tellersSpawned)
            {
                if (d > 70f) return;
                if (_bankInterior == 0)
                {
                    int interior = Function.Call<int>(TH.GET_INTERIOR_AT_COORDS, b.Probe.X, b.Probe.Y, b.Probe.Z);
                    if (interior == 0 || !Function.Call<bool>(TH.IS_VALID_INTERIOR, interior)) return;
                    Function.Call(TH.PIN_INTERIOR_IN_MEMORY, interior);
                    _bankInterior = interior;
                }
                if (!Function.Call<bool>(TH.IS_INTERIOR_READY, _bankInterior) || !Function.Call<bool>(EN.HAS_MODEL_LOADED, _tellerModel)) return;
                foreach (ThSpot s in b.Tellers)
                {
                    Ped t = Function.Call<Ped>(TH.CREATE_PED, 5, _tellerModel, s.Pos.X, s.Pos.Y, s.Pos.Z - 1f, s.Heading, false, false);
                    if (!PedExists(t)) continue;
                    Function.Call(TH.SET_PED_COMBAT_ATTRIBUTES, t.Handle, 17, true);   // always flee, never fight
                    Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, t.Handle, true);
                    Function.Call(TH.SET_PED_KEEP_TASK, t.Handle, true);
                    _thRoles[t.Handle] = "teller";
                    _tellers.Add(t);
                }
                Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _tellerModel);
                _tellersSpawned = true;
                foreach (int m in VaultModels)
                {
                    int obj = Function.Call<int>(TH.GET_CLOSEST_OBJECT_OF_TYPE, b.Vault.X, b.Vault.Y, b.Vault.Z, 3f, m, false, false, false);
                    if (obj != 0) { _vaultObj = obj; _vaultHeading = Function.Call<float>(TH.GET_ENTITY_HEADING, obj); break; }
                }
                _vaultMissing = _vaultObj == 0;
                return;
            }

            if (_hs != null && HeistBankTick(now, p)) return;

            // the vault door swings open after the cut
            if (_vaultStep == 2 && _vaultObj != 0)
            {
                float t = Math.Min(1f, (now - _vaultOpenStart) / 2500f);
                Function.Call(TH.SET_ENTITY_HEADING, _vaultObj, _vaultHeading + b.VaultOpenDelta * t);
                if (t >= 1f) { _vaultStep = 3; Notify("~g~The vault is open.~s~ Grab the cash (~y~E~s~)."); }
            }

            // a hold-up in progress
            if (_holdTeller >= 0 && _holdTeller < _tellers.Count)
            {
                Ped t = _tellers[_holdTeller];
                if (!PedExists(t) || t.IsDead) { _holdTeller = -1; }
                else
                {
                    int since = now - _holdStart;
                    if (_holdPhase == 0 && since > 2500)
                    {
                        _holdPhase = 1;   // she opens the drawer and fills the bag (about 20 s)
                        if (Function.Call<bool>(TH.HAS_ANIM_DICT_LOADED, "mp_am_hold_up"))
                            Function.Call(TH.TASK_PLAY_ANIM, t.Handle, "mp_am_hold_up", "holdup_victim_20s", 4f, -4f, -1, 0, 0f, false, false, false);
                        else Function.Call(TH.TASK_HANDS_UP, t.Handle, 20000, p.Handle, -1, false);
                    }
                    if (_holdPhase == 1 && since > 6000) { _holdPhase = 2; PlayerLine("thief_shout", 4); }   // "Put the money in the bag!"
                    if (_holdPhase == 2 && since > 8000) { _holdPhase = 3; if (_enabled && _npcVoices) SayLine(t, "teller", 2, true); }   // "Take all the money!"
                    if (!AimingAt(t) && !GunmanCovers(t, now))   // the crew's gunman can keep her covered
                    {
                        if (_aimLostAt == 0) _aimLostAt = now;
                        else if (now - _aimLostAt > 4000)
                        {
                            // she hits the alarm and the drawer stays shut
                            Function.Call(TH.TASK_COWER, t.Handle, 60000);
                            _holdTeller = -1;
                            BankAlarm(now, "~r~She hit the alarm!");
                        }
                    }
                    else _aimLostAt = 0;
                    if (_holdTeller >= 0 && now >= _holdEnd)
                    {
                        _tellerDone[_holdTeller] = true;
                        Function.Call(TH.TASK_COWER, t.Handle, 60000);
                        _holdTeller = -1;
                        AddLoot(_hs != null ? 5000 + _rng.Next(7001) : 3000 + _rng.Next(5001), b.Entrance, 150f);
                        _jobEscaping = true;
                    }
                }
            }
            else if (d < 25f && HasGun(p))
            {
                for (int i = 0; i < _tellers.Count; i++)
                {
                    Ped t = _tellers[i];
                    if (_tellerDone[i] || !PedExists(t) || t.IsDead || t.Position.DistanceTo(p.Position) > 10f || !AimingAt(t)) continue;
                    _holdTeller = i;
                    _holdPhase = 0;
                    _holdStart = now;
                    _holdEnd = now + 22500;
                    _aimLostAt = 0;
                    PlayerLine("thief_shout", _rng.Next(2) == 0 ? 1 : 2);   // "This is a robbery!" / "Hands up!"
                    if (_enabled && _npcVoices) SayLine(t, "teller", 1, true);
                    Function.Call(TH.TASK_HANDS_UP, t.Handle, 2500, p.Handle, -1, false);
                    if (_alarmAt == 0) _alarmAt = now + 15000 + _rng.Next(15000) + HackerAlarmDelay();   // a silent alarm somewhere under the counter
                    foreach (Ped o in _tellers) if (PedExists(o) && o.Handle != t.Handle && !o.IsDead) Function.Call(TH.TASK_COWER, o.Handle, 30000);
                    break;
                }
            }

            // the alarm
            if (!_bankAlarm)
            {
                bool dead = false;
                foreach (Ped t in _tellers) if (PedExists(t) && t.IsDead) dead = true;
                if ((_alarmAt > 0 && now >= _alarmAt) || dead || (d < 20f && Function.Call<bool>(TH.IS_PED_SHOOTING, p.Handle)))
                    BankAlarm(now, "~r~Silent alarm!~s~ The police are on their way.");
            }
        }

        private void BankAlarm(int now, string message)
        {
            if (_bankAlarm) return;
            _bankAlarm = true;
            Notify(message);
            foreach (Ped t in _tellers)
                if (PedExists(t) && !t.IsDead && _enabled && _npcVoices) { SayLine(t, "teller", 6, true); break; }   // "The alarm's going off!"
            GiveWanted(_hs != null && !_hs.Loud && _hs.Masks ? 2 : 3, _bank != null ? _bank.Entrance : PlayerPed().Position);
        }

        private bool BankFrame(int now, Ped p)
        {
            ThBank b = _bank;
            if (b == null || !_tellersSpawned) return false;
            if (_vaultStep == 10) { HelpText("Stand back! " + Math.Max(0, (_vaultFuseAt - now) / 1000 + 1) + "..."); return true; }
            if (_vaultStep == 11 && p.Position.DistanceTo(b.Vault) < 6f) { Progress("The hacker is on the vault...", now, _vaultHackEnd - 40000, _vaultHackEnd); return true; }
            if (_vaultStep == 0 && p.Position.DistanceTo(b.Vault) < 2.4f)
            {
                if (_vaultMissing) { HelpText("This vault won't open. Rob the tellers instead."); return true; }
                if (_hs != null) return HeistVault(now, p);
                HelpText("Press ~INPUT_DETONATE~ to cut the vault open");
                if (PressedG())
                {
                    _vaultStep = 1;
                    BeginWork(ThWork.Vault, p, (int)(30000 * HackerFactor()), null, null, "WORLD_HUMAN_WELDING");
                    if (HackerFactor() < 1f) HackerHelps(p);
                    BankAlarm(now, "~r~The cutter set off the alarm!");
                    PlayerLine("thief_shout", 5);   // "Nobody move!"
                }
                return true;
            }
            Vector3[] cash = BankCash();
            if (_vaultStep == 3 && _cashTaken != null)
                for (int i = 0; i < cash.Length && i < _cashTaken.Length; i++)
                {
                    if (_cashTaken[i] || p.Position.DistanceTo(cash[i]) > 1.7f) continue;
                    HelpText("Press ~INPUT_CONTEXT~ to grab the cash");
                    if (PressedE())
                    {
                        _workIndex = i;
                        BeginWork(ThWork.Grab, p, 6000, "anim@heists@ornate_bank@grab_cash", "grab", "PROP_HUMAN_BUM_BIN");
                    }
                    return true;
                }
            return false;
        }

        private void CleanUpBank(Ped p)
        {
            if (_vaultObj != 0 && Function.Call<bool>(N.DOES_ENTITY_EXIST, _vaultObj)
                && (_bank == null || !PedExists(p) || p.Position.DistanceTo(_bank.Vault) > 10f))
                Function.Call(TH.SET_ENTITY_HEADING, _vaultObj, _vaultHeading);   // else it closes by itself when it streams out
            _vaultObj = 0;
            foreach (Ped t in _tellers)
            {
                if (!PedExists(t)) continue;
                _thRoles.Remove(t.Handle);
                if (!PedExists(p) || t.Position.DistanceTo(p.Position) > 60f) WithHandle(TH.DELETE_PED, t.Handle);
                else
                {
                    Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, t.Handle, false);
                    WithHandle(EN.SET_PED_AS_NO_LONGER_NEEDED, t.Handle);
                }
            }
            _tellers.Clear();
            if (_bankInterior != 0) Function.Call(TH.UNPIN_INTERIOR, _bankInterior);
            _bankInterior = 0;
            if (_tellerModel != 0) Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _tellerModel);
            Function.Call(TH.REMOVE_ANIM_DICT, "mp_am_hold_up");
            _holdTeller = -1;
            _tellersSpawned = false;
            _bank = null;
            _bankIndex = -1;
        }
    }
}
