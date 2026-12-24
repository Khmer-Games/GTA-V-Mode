// KhmerVoice - the thief crew (thief menu > Crew). Up to three hired thieves, one of each kind:
//  - Driver: brings a getaway car to the job, waits with the engine running, and drives you away when you get in.
//  - Gunman: armed and armoured, follows you, fights the police, and keeps bank tellers covered during a hold-up.
//  - Hacker: makes ATMs, locks, safes and vaults quicker, and holds a bank's silent alarm back.
// Each takes a cut of the loot you bring home (only while they're alive). They follow you on foot and ride in your car,
// speak Khmer, and leave when thief mode ends, when you die or get arrested, or when a story mission starts.
using System;
using System.Collections.Generic;
using GTA;
using GTA.Math;
using GTA.Native;

namespace KhmerVoice
{
    /// <summary>Natives of the crew and the getaway car (every hash checked against ScriptHookVDotNet Enhanced's Hash enum).</summary>
    internal static class TC
    {
        public const Hash GET_PED_RELATIONSHIP_GROUP_HASH = (Hash)0x7DBDD04862D95F04;
        public const Hash TASK_WANDER_STANDARD = (Hash)0xBB9CE077274F6A1B;
        public const Hash SET_PED_CAN_BE_DRAGGED_OUT = (Hash)0xC1670E958EEE24E5;
        public const Hash TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE = (Hash)0x158BB33F920D360C;
        public const Hash SET_DRIVER_ABILITY = (Hash)0xB195FFA8042FC5C3;
        public const Hash SET_DRIVER_AGGRESSIVENESS = (Hash)0xA731F608CA104E3C;
        public const Hash SET_PED_SUFFERS_CRITICAL_HITS = (Hash)0xEBD76F2359F190AC;
        public const Hash GET_SAFE_COORD_FOR_PED = (Hash)0xB61C8E878A4199CA;
        public const Hash IS_DISABLED_CONTROL_JUST_PRESSED = (Hash)0x91AEF906BCA88877;
        public const Hash SET_VEHICLE_HAS_STRONG_AXLES = (Hash)0x92F0CF722BC4202F;
        public const Hash SET_VEHICLE_TYRES_CAN_BURST = (Hash)0xEB9DC3C7D8596C46;
        public const Hash SET_PED_CONFIG_FLAG = (Hash)0x1913FE4CBF41C463;
        public const Hash GET_GROUP_SIZE = (Hash)0x8DE69FE35CA09A45;
        public const Hash IS_PED_MALE = (Hash)0x6D9F5FAA7488BA46;
        public const Hash IS_PED_GROUP_MEMBER = (Hash)0x9BB01E3834671191;
        public const Hash GET_VEHICLE_PED_IS_TRYING_TO_ENTER = (Hash)0x814FA8BE5449445D;
        public const Hash GET_SEAT_PED_IS_TRYING_TO_ENTER = (Hash)0x6F4C85ACD641BCD2;
    }

    internal enum CrewRole { Driver, Gunman, Hacker }

    /// <summary>Someone the player can hire: role, skill 1-3 and the cut of the loot they take.</summary>
    internal sealed class CrewCandidate
    {
        public string Name; public CrewRole Role; public int Skill; public int Cut; public string Model;
        public CrewCandidate(string name, CrewRole role, int skill, int cut, string model) { Name = name; Role = role; Skill = skill; Cut = cut; Model = model; }
    }

    internal sealed class CrewMember
    {
        public CrewCandidate Who;
        public Ped Ped;
        public int Model, Blip, DownAt;
        public bool Loading, Down;
        public int LoadSince;
    }

    internal enum GetawayState { None, Leaving, Driving, Waiting, Boarding, Escaping, Clear }

    public partial class KhmerVoiceScript
    {
        private static readonly CrewCandidate[] CrewPool =
        {
            new CrewCandidate("Dara", CrewRole.Driver, 1, 6, "a_m_y_ktown_01"),
            new CrewCandidate("Sokha", CrewRole.Driver, 2, 9, "g_m_y_korean_01"),
            new CrewCandidate("Vibol", CrewRole.Driver, 3, 12, "g_m_y_korean_02"),
            new CrewCandidate("Bora", CrewRole.Gunman, 1, 8, "a_m_y_ktown_02"),
            new CrewCandidate("Rithy", CrewRole.Gunman, 2, 11, "g_m_m_chigoon_01"),
            new CrewCandidate("Sambath", CrewRole.Gunman, 3, 14, "g_m_m_chigoon_02"),
            new CrewCandidate("Chenda", CrewRole.Hacker, 1, 8, "a_f_y_hipster_02"),
            new CrewCandidate("Pisey", CrewRole.Hacker, 2, 11, "a_f_y_business_02"),
            new CrewCandidate("Nimol", CrewRole.Hacker, 3, 15, "a_m_y_hipster_01"),
        };
        private static readonly string[] CrewRoleNames = { "Driver", "Gunman", "Hacker" };
        private static readonly string[] GetawayModels = { "sultan", "kuruma", "schafter2", "baller2" };

        private readonly CrewMember[] _crew = new CrewMember[3];
        private readonly int[] _crewPick = new int[3];   // candidate shown per role in the menu (0-2)
        private int _nextCrewThink;

        // ---- the getaway car ----
        private Vehicle _getaway;
        private GetawayState _ga;
        private int _gaBlip, _gaModel, _gaSince, _gaPick;
        private Vector3 _gaWait, _gaSpawn, _gaScene, _gaAway;
        private float _gaSpawnHeading;
        private bool _gaLoading;

        // ------------------------------------------------------------ the menu

        private void AddCrewMenu(List<MenuItem> m) { AddCrewMenu(m, false); }

        /// <summary>The crew rows (also on the heist planning screen, without the getaway and "send home" rows).</summary>
        private void AddCrewMenu(List<MenuItem> m, bool planning)
        {
            m.Add(Head("Crew"));
            for (int r = 0; r < 3; r++)
            {
                int role = r;
                CrewMember c = _crew[role];
                if (c == null)
                    m.Add(new MenuItem
                    {
                        Label = "Hire a " + CrewRoleNames[role].ToLowerInvariant(),
                        Value = () => "< " + CandidateText(Candidate(role, _crewPick[role])) + " >",
                        Run = dir => { if (dir == 0) HireCrew(role); else _crewPick[role] = (_crewPick[role] + (dir < 0 ? 2 : 1)) % 3; }
                    });
                else
                    m.Add(Act("Send " + c.Who.Name + " home (" + CrewRoleNames[role].ToLowerInvariant() + ")", () => DismissCrew(role, true), () => CrewStateText(_crew[role])));
            }
            if (planning) return;
            if (_crew[(int)CrewRole.Driver] != null && !_crew[(int)CrewRole.Driver].Down)
            {
                if (_ga == GetawayState.None)
                {
                    m.Add(new MenuItem { Label = "Getaway car", Value = () => "< " + GetawayModels[_gaPick] + " >",
                        Run = dir => { if (dir == 0) BringGetaway(); else _gaPick = (_gaPick + (dir < 0 ? GetawayModels.Length - 1 : 1)) % GetawayModels.Length; } });
                }
                else m.Add(Act("Send the getaway car away", () => EndGetaway(true), GetawayText));
            }
            if (CrewCount() > 0) m.Add(Act("Send the whole crew home", () => { for (int r = 0; r < 3; r++) DismissCrew(r, r == 0); }, () => "cut " + CrewCut() + "%"));
        }

        private static CrewCandidate Candidate(int role, int pick)
        {
            int n = 0;
            foreach (CrewCandidate c in CrewPool) if ((int)c.Role == role) { if (n == pick) return c; n++; }
            return CrewPool[role * 3];
        }

        private static string CandidateText(CrewCandidate c) { return c.Name + " " + new string('*', c.Skill) + " " + c.Cut + "%"; }

        private string CrewStateText(CrewMember c)
        {
            if (c == null) return "";
            if (c.Down) return "~r~down";
            if (c.Loading) return "~c~on the way";
            return "~g~" + c.Who.Cut + "%";
        }

        private int CrewCount() { int n = 0; foreach (CrewMember c in _crew) if (c != null) n++; return n; }

        /// <summary>The share the crew takes from loot brought home (only members who are alive).</summary>
        private int CrewCut()
        {
            int cut = 0;
            foreach (CrewMember c in _crew) if (c != null && !c.Down && !c.Loading) cut += c.Who.Cut;
            return Math.Min(60, cut);
        }

        private CrewMember Crew(CrewRole role)
        {
            CrewMember c = _crew[(int)role];
            return c != null && !c.Down && !c.Loading && PedExists(c.Ped) && !c.Ped.IsDead ? c : null;
        }

        // ------------------------------------------------------------ hiring

        private void HireCrew(int role)
        {
            if (!_thief) { Notify("Turn on ~o~thief mode~s~ first."); return; }
            if (_crew[role] != null) return;
            if (Function.Call<bool>(TH.IS_PED_IN_ANY_VEHICLE, PlayerPed().Handle, false) == false && Wanted() > 0) { Notify("Lose the police first."); return; }
            if (Function.Call<bool>(EN.IS_CUTSCENE_ACTIVE)) return;
            if (ForeignFollowers()) { Notify("Someone else is already with you (a friend from the story). Your crew can come once they've gone."); return; }
            CrewCandidate who = Candidate(role, _crewPick[role]);
            int model = HashKey(who.Model);
            if (!Function.Call<bool>(TH.IS_MODEL_IN_CDIMAGE, model)) model = HashKey("g_m_y_korean_01");
            Function.Call(EN.REQUEST_MODEL, model);
            _crew[role] = new CrewMember { Who = who, Model = model, Loading = true, LoadSince = Game.GameTime };
            Notify("~o~" + who.Name + "~s~ (" + CrewRoleNames[role].ToLowerInvariant() + ", " + who.Cut + "% of the loot) is on the way to you.");
        }

        /// <summary>The player's group has followers that aren't the crew (Lamar, Chop, a friend activity): the crew stays away.</summary>
        private bool ForeignFollowers()
        {
            var unk = new OutputArgument(); var size = new OutputArgument();
            Function.Call(TC.GET_GROUP_SIZE, Function.Call<int>(PM.GET_PLAYER_GROUP, PlayerIdTh()), unk, size);
            int ours = 0;
            foreach (CrewMember c in _crew)
                if (c != null && !c.Loading && PedExists(c.Ped) && !c.Ped.IsDead && !(c.Who.Role == CrewRole.Driver && _ga != GetawayState.None)) ours++;
            return size.GetResult<int>() > ours;
        }

        /// <summary>A cutscene started (a story mission trigger): crew members near the player vanish at once.</summary>
        private void DeleteCrewNear(Ped p)
        {
            EndGetaway(false);
            for (int r = 0; r < 3; r++)
            {
                CrewMember c = _crew[r];
                if (c == null) continue;
                _crew[r] = null;
                RemoveBlip(ref c.Blip);
                if (c.Loading) { Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, c.Model); continue; }
                if (!PedExists(c.Ped)) continue;
                Function.Call(PM.REMOVE_PED_FROM_GROUP, c.Ped.Handle);
                if (c.Ped.Position.DistanceTo(p.Position) < 50f) WithHandle(TH.DELETE_PED, c.Ped.Handle);
                else { DisarmForRelease(c.Ped.Handle); WithHandle(EN.SET_PED_AS_NO_LONGER_NEEDED, c.Ped.Handle); }
            }
        }

        private void SpawnCrew(CrewMember c, Ped p)
        {
            Vector3 back = p.Position - Function.Call<Vector3>(PM.GET_ENTITY_FORWARD_VECTOR, p.Handle) * (2.5f + (int)c.Who.Role);
            var safe = new OutputArgument();
            if (Function.Call<bool>(TC.GET_SAFE_COORD_FOR_PED, back.X, back.Y, back.Z, true, safe, 16)) { Vector3 s = safe.GetResult<Vector3>(); if (s.DistanceTo(back) < 8f) back = s; }
            Ped ped = null;
            Vehicle pv = CarOf(p.Handle, false);
            if (pv != null)
                for (int seat = 0; seat < 3 && !PedExists(ped); seat++)
                    if (Function.Call<bool>(PM.IS_VEHICLE_SEAT_FREE, pv.Handle, seat, false))
                        ped = Function.Call<Ped>(PM.CREATE_PED_INSIDE_VEHICLE, pv.Handle, 4, c.Model, seat, false, false);
            if (!PedExists(ped)) ped = Function.Call<Ped>(TH.CREATE_PED, 4, c.Model, back.X, back.Y, back.Z - 1f, p.Heading, false, false);
            Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, c.Model);
            c.Loading = false;
            if (!PedExists(ped)) { Notify("~r~" + c.Who.Name + " couldn't make it."); _crew[(int)c.Who.Role] = null; return; }
            c.Ped = ped;
            int h = ped.Handle;
            Function.Call(PM.SET_PED_AS_GROUP_MEMBER, h, Function.Call<int>(PM.GET_PLAYER_GROUP, PlayerIdTh()));
            Function.Call(PM.SET_PED_NEVER_LEAVES_GROUP, h, true);
            Function.Call(PM.SET_PED_RELATIONSHIP_GROUP_HASH, h, Function.Call<int>(TC.GET_PED_RELATIONSHIP_GROUP_HASH, p.Handle));   // the police see them as the player's own
            Function.Call(TC.SET_PED_SUFFERS_CRITICAL_HITS, h, false);
            Function.Call(PM.SET_PED_COMBAT_ATTRIBUTES, h, 46, true);   // always fights
            Function.Call(PM.SET_PED_COMBAT_ATTRIBUTES, h, 5, true);    // fights armed people
            Function.Call(PD.SET_PED_FLEE_ATTRIBUTES, h, 0, false);
            int skill = c.Who.Skill;
            switch (c.Who.Role)
            {
                case CrewRole.Gunman:
                    Function.Call(PM.GIVE_WEAPON_TO_PED, h, HashKey("WEAPON_PISTOL"), 200, false, false);
                    Function.Call(PM.GIVE_WEAPON_TO_PED, h, HashKey(skill >= 2 ? "WEAPON_CARBINERIFLE" : "WEAPON_SMG"), 600, false, true);
                    Function.Call(PM.SET_PED_ARMOUR, h, 50 + skill * 25);
                    Function.Call(PM.SET_PED_ACCURACY, h, 30 + skill * 15);
                    Function.Call(PM.SET_PED_COMBAT_ABILITY, h, Math.Min(2, skill - 1));
                    break;
                default:
                    Function.Call(PM.GIVE_WEAPON_TO_PED, h, HashKey("WEAPON_PISTOL"), 120, false, true);
                    Function.Call(PM.SET_PED_ARMOUR, h, 25);
                    Function.Call(PM.SET_PED_ACCURACY, h, 25);
                    Function.Call(PM.SET_PED_COMBAT_ABILITY, h, 0);
                    break;
            }
            c.Blip = Function.Call<int>(EN.ADD_BLIP_FOR_ENTITY, h);
            Function.Call(EN.SET_BLIP_COLOUR, c.Blip, 2);
            Function.Call(PM.SET_BLIP_SCALE, c.Blip, 0.7f);
            if (_enabled && _npcVoices) Delay(1200, () => { if (PedExists(ped) && !ped.IsDead) SayLine(ped, "crew", 1 + _rng.Next(2), true); });   // "I'm here, boss." / "Ready when you are."
        }

        private void DismissCrew(int role, bool spoken)
        {
            CrewMember c = _crew[role];
            if (c == null) return;
            if (role == (int)CrewRole.Driver) EndGetaway(false);
            _crew[role] = null;
            if (c.Loading) { Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, c.Model); return; }
            RemoveBlip(ref c.Blip);
            if (!PedExists(c.Ped)) return;
            int h = c.Ped.Handle;
            Function.Call(PM.REMOVE_PED_FROM_GROUP, h);
            if (!c.Ped.IsDead)
            {
                if (spoken && _enabled && _npcVoices) SayLine(c.Ped, "crew", 3, true);   // "Alright, see you next time."
                Vehicle in_ = CarOf(h);
                if (in_ == null)
                {
                    Function.Call(EN.CLEAR_PED_TASKS, h);   // stops a fight and drops a scenario's phone
                    Function.Call(TC.TASK_WANDER_STANDARD, h, 10f, 10);
                }
                else
                {
                    // out of the car (the player may be riding in it), and the task outlives the release
                    Function.Call(TH.TASK_LEAVE_VEHICLE, h, in_.Handle, 0);
                    Function.Call(TH.SET_PED_KEEP_TASK, h, true);
                }
            }
            DisarmForRelease(h);
            Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, h, false);
            WithHandle(EN.SET_PED_AS_NO_LONGER_NEEDED, h);
        }

        /// <summary>Before a crew member goes back to the game: no guns, no "always fight", can be pulled from a car.</summary>
        private void DisarmForRelease(int h)
        {
            Function.Call(TS.REMOVE_ALL_PED_WEAPONS, h, true);
            Function.Call(PM.SET_PED_COMBAT_ATTRIBUTES, h, 46, false);
            Function.Call(PM.SET_PED_COMBAT_ATTRIBUTES, h, 5, false);
            Function.Call(PM.SET_PED_COMBAT_ATTRIBUTES, h, 3, true);
            Function.Call(TC.SET_PED_CAN_BE_DRAGGED_OUT, h, true);
            Function.Call(TC.SET_PED_CONFIG_FLAG, h, 26, false);
            Function.Call(TC.SET_PED_CONFIG_FLAG, h, 398, false);
            Function.Call(TC.SET_PED_SUFFERS_CRITICAL_HITS, h, true);
            // an ordinary person again, not one of the player's own (the police would treat them as the player's side)
            bool male = Function.Call<bool>(TC.IS_PED_MALE, h);
            Function.Call(PM.SET_PED_RELATIONSHIP_GROUP_HASH, h, HashKey(male ? "CIVMALE" : "CIVFEMALE"));
        }

        /// <summary>Thief mode ended, or the player died or was arrested: the crew scatters.</summary>
        private void DismissAllCrew()
        {
            for (int r = 0; r < 3; r++) DismissCrew(r, false);
            EndGetaway(false);
        }

        // ------------------------------------------------------------ every 400 ms

        private void UpdateCrew(int now, Ped p)
        {
            if (now < _nextCrewThink) return;
            _nextCrewThink = now + 400;
            if (CrewCount() > 0 && Function.Call<bool>(EN.IS_CUTSCENE_ACTIVE)) { DeleteCrewNear(p); return; }
            Vehicle pv = CarOf(p.Handle, false);
            for (int r = 0; r < 3; r++)
            {
                CrewMember c = _crew[r];
                if (c == null) continue;
                if (c.Loading)
                {
                    if (Function.Call<bool>(EN.HAS_MODEL_LOADED, c.Model)) SpawnCrew(c, p);
                    else if (now - c.LoadSince > 15000) { Notify("~r~" + c.Who.Name + " couldn't make it."); Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, c.Model); _crew[r] = null; }
                    continue;
                }
                if (!PedExists(c.Ped)) { RemoveBlip(ref c.Blip); _crew[r] = null; continue; }
                if (c.Ped.IsDead)
                {
                    if (!c.Down)
                    {
                        c.Down = true;
                        c.DownAt = now;
                        _lootCuts[r] = 0;
                        RemoveBlip(ref c.Blip);
                        Notify("~r~" + c.Who.Name + " is down.~s~ No cut for them.");
                        foreach (CrewMember o in _crew)
                            if (o != null && o != c && !o.Down && PedExists(o.Ped) && !o.Ped.IsDead && _enabled && _npcVoices) { SayLine(o.Ped, "crew", 5, true); break; }   // "We lost one of ours!"
                        if (r == (int)CrewRole.Driver)
                        {
                            EndGetaway(false);
                            Function.Call(TC.SET_PED_CAN_BE_DRAGGED_OUT, c.Ped.Handle, true);
                            Function.Call(TC.SET_PED_CONFIG_FLAG, c.Ped.Handle, 26, false);
                            Function.Call(TC.SET_PED_CONFIG_FLAG, c.Ped.Handle, 398, false);
                        }
                    }
                    else if (now - c.DownAt > 60000) { WithHandle(EN.SET_PED_AS_NO_LONGER_NEEDED, c.Ped.Handle); _crew[r] = null; }
                    continue;
                }
                // the driver is busy with the getaway car
                if (r == (int)CrewRole.Driver && _ga != GetawayState.None) continue;
                if (c.Ped.Position.Z < -50f && p.Position.Z > -50f)
                {
                    Vector3 back = p.Position - Function.Call<Vector3>(PM.GET_ENTITY_FORWARD_VECTOR, p.Handle) * (2f + r);
                    Function.Call(TS.SET_ENTITY_COORDS_NO_OFFSET, c.Ped.Handle, back.X, back.Y, back.Z, false, false, false);
                    continue;
                }
                // left far behind (a long drive): into the player's car
                if (pv != null && c.Ped.Position.DistanceTo(p.Position) > 120f && !Function.Call<bool>(PM.IS_ENTITY_ON_SCREEN, c.Ped.Handle)
                    && !Function.Call<bool>(PM.IS_PED_IN_VEHICLE, c.Ped.Handle, pv.Handle, false))
                    for (int seat = 0; seat < 3; seat++)
                        if (Function.Call<bool>(PM.IS_VEHICLE_SEAT_FREE, pv.Handle, seat, false)) { Function.Call(PM.TASK_WARP_PED_INTO_VEHICLE, c.Ped.Handle, pv.Handle, seat); break; }
            }
            UpdateGetaway(now, p);
            // the police show up: the gunman warns everyone
            bool wanted = Wanted() > 0;
            if (wanted && !_crewWantedWas)
            {
                CrewMember g = Crew(CrewRole.Gunman);
                if (g != null && _enabled && _npcVoices && g.Ped.Position.DistanceTo(p.Position) < 40f) SayLine(g.Ped, "crew_gunman", 2, true);   // "Cops! Take cover!"
            }
            _crewWantedWas = wanted;
        }

        private bool _crewWantedWas;

        // ------------------------------------------------------------ what the crew does for the jobs

        /// <summary>How much faster the hacker makes ATMs, locks, safes and the vault (1 = no hacker).</summary>
        private float HackerFactor()
        {
            CrewMember h = Crew(CrewRole.Hacker);
            if (h == null || h.Ped.Position.DistanceTo(PlayerPed().Position) > 25f) return 1f;
            return h.Who.Skill == 1 ? 0.75f : h.Who.Skill == 2 ? 0.6f : 0.45f;
        }

        /// <summary>The hacker sits down with a tablet next to the player's work, and says so.</summary>
        private void HackerHelps(Ped p)
        {
            CrewMember h = Crew(CrewRole.Hacker);
            if (h == null || h.Ped.Position.DistanceTo(p.Position) > 25f || Function.Call<bool>(TH.IS_PED_IN_ANY_VEHICLE, h.Ped.Handle, false)) return;
            Function.Call(PM.TASK_START_SCENARIO_IN_PLACE, h.Ped.Handle, "WORLD_HUMAN_STAND_MOBILE", 0, true);
            if (_enabled && _npcVoices) SayLine(h.Ped, "crew_hacker", 1 + _rng.Next(2), true);   // "Let me do it. One moment." / "Bypassing the system."
            Delay(12000, () => { if (PedExists(h.Ped) && !h.Ped.IsDead && !Function.Call<bool>(TH.IS_PED_IN_ANY_VEHICLE, h.Ped.Handle, false)) Function.Call(EN.CLEAR_PED_TASKS, h.Ped.Handle); });
        }

        /// <summary>Extra time before a bank's silent alarm goes off (the hacker holds it back).</summary>
        private int HackerAlarmDelay()
        {
            CrewMember h = Crew(CrewRole.Hacker);
            return h == null || h.Ped.Position.DistanceTo(PlayerPed().Position) > 40f ? 0 : 10000 * h.Who.Skill;
        }

        /// <summary>The gunman keeps a teller covered so the player can look away; true while he does.</summary>
        private bool GunmanCovers(Ped t, int now)
        {
            CrewMember g = Crew(CrewRole.Gunman);
            if (g == null || !PedExists(t) || t.IsDead || g.Ped.Position.DistanceTo(t.Position) > 14f) return false;
            if (Function.Call<bool>(TH.IS_PED_IN_ANY_VEHICLE, g.Ped.Handle, false)) return false;
            if (TaskStatus(g.Ped, 0x6134071B) > 1)   // SCRIPT_TASK_AIM_GUN_AT_ENTITY: not already aiming
            {
                Function.Call(PM.TASK_AIM_GUN_AT_ENTITY, g.Ped.Handle, t.Handle, 4000, false);
                if (_enabled && _npcVoices && _rng.Next(3) == 0) SayLine(g.Ped, "crew_gunman", 1, true);   // "Don't move! Hands where I can see them!"
            }
            return true;
        }

        // ------------------------------------------------------------ the getaway car

        private string GetawayText()
        {
            switch (_ga)
            {
                case GetawayState.Leaving: return "~c~getting the car";
                case GetawayState.Driving: return "~c~on the way";
                case GetawayState.Waiting: return "~g~waiting";
                case GetawayState.Boarding:
                case GetawayState.Escaping: return "~o~driving";
                default: return "";
            }
        }

        /// <summary>The driver goes to get a car and waits with it near the job (or near the player without a job).</summary>
        private void BringGetaway()
        {
            CrewMember d = Crew(CrewRole.Driver);
            if (d == null) { Notify("Hire a ~o~driver~s~ first."); return; }
            if (_ga != GetawayState.None) return;
            Ped p = PlayerPed();
            Vector3 target = _job != ThiefJob.None && _job != ThiefJob.Car && _job != ThiefJob.Bike ? _jobPos : p.Position;
            _gaWait = GetawayWaitSpot(target);
            Vector3 spawn; float heading;
            if (!FindGetawaySpawn(_gaWait, out spawn, out heading)) { Notify("~o~" + d.Who.Name + ":~s~ no car around here. Try somewhere else."); return; }
            _gaSpawn = spawn;
            _gaSpawnHeading = heading;
            _gaModel = HashKey(GetawayModels[_gaPick]);
            if (!Function.Call<bool>(TH.IS_MODEL_IN_CDIMAGE, _gaModel)) _gaModel = HashKey("sultan");
            Function.Call(EN.REQUEST_MODEL, _gaModel);
            _gaLoading = true;
            // he walks off (out of the group) and the car turns up once nobody's watching him
            int h = d.Ped.Handle;
            Function.Call(PM.REMOVE_PED_FROM_GROUP, h);
            if (Function.Call<bool>(TH.IS_PED_IN_ANY_VEHICLE, h, false)) Function.Call(PM.TASK_LEAVE_VEHICLE, h, CarOf(h, false).Handle, 0);
            else Function.Call(TC.TASK_WANDER_STANDARD, h, 10f, 10);
            _ga = GetawayState.Leaving;
            _gaSince = Game.GameTime;
            if (_enabled && _npcVoices) SayLine(d.Ped, "crew_driver", 1, true);   // "I'll get the car. Wait for me."
            Notify("~o~" + d.Who.Name + "~s~ is getting the " + GetawayModels[_gaPick] + ". It'll wait " + (_job != ThiefJob.None ? "near the job" : "near you") + ".");
        }

        /// <summary>The driver behind the wheel of the getaway car: can't be pulled out, stays in, drives by skill.</summary>
        private void DriverIntoCar(CrewMember d, Vehicle car)
        {
            int h = d.Ped.Handle, v = car.Handle;
            Function.Call(PM.REMOVE_PED_FROM_GROUP, h);
            Function.Call(PM.SET_PED_INTO_VEHICLE, h, v, -1);
            Function.Call(TC.SET_PED_CAN_BE_DRAGGED_OUT, h, false);
            Function.Call(TC.SET_PED_CONFIG_FLAG, h, 26, true);    // DontDragMeOutCar
            Function.Call(TC.SET_PED_CONFIG_FLAG, h, 398, true);   // PlayersDontDragMeOutOfCar
            Function.Call(PM.SET_PED_COMBAT_ATTRIBUTES, h, 3, false);   // doesn't get out to fight
            Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, h, true);
            float skill = d.Who.Skill / 3f;
            Function.Call(TC.SET_DRIVER_ABILITY, h, 0.4f + 0.6f * skill);
            Function.Call(TC.SET_DRIVER_AGGRESSIVENESS, h, 0.3f + 0.4f * skill);
            RemoveBlip(ref _gaBlip);
            _gaBlip = Function.Call<int>(EN.ADD_BLIP_FOR_ENTITY, v);
            Function.Call(TH.SET_BLIP_SPRITE, _gaBlip, 225);
            Function.Call(EN.SET_BLIP_COLOUR, _gaBlip, 2);
        }

        /// <summary>A heist: the hired driver waits at the wheel of the planned car. False without a driver.</summary>
        private bool GetawayFromHeist(Vehicle car, Vector3 staging)
        {
            CrewMember d = Crew(CrewRole.Driver);
            if (d == null || !VehExists(car)) return false;
            if (_ga != GetawayState.None) EndGetaway(false);
            _getaway = car;
            DriverIntoCar(d, car);
            Function.Call(PM.TASK_VEHICLE_TEMP_ACTION, d.Ped.Handle, car.Handle, 1, 600000);
            _gaWait = car.Position;
            _gaTravelTo = staging;
            _gaPlayerOut = true;
            _ga = GetawayState.Waiting;
            _gaSince = Game.GameTime;
            return true;
        }

        private Vector3 _gaTravelTo;
        private bool _gaTravelling;

        /// <summary>A kerb next to the road nearest to the place (within about 60 m).</summary>
        private Vector3 GetawayWaitSpot(Vector3 at)
        {
            var outPos = new OutputArgument();
            var outHead = new OutputArgument();
            if (Function.Call<bool>(EN.GET_CLOSEST_VEHICLE_NODE_WITH_HEADING, at.X, at.Y, at.Z, outPos, outHead, 0, 3f, 0))
            {
                Vector3 n = outPos.GetResult<Vector3>();
                if (n.DistanceTo(at) < 70f)
                {
                    var side = new OutputArgument();
                    if (Function.Call<bool>(TH.GET_POSITION_BY_SIDE_OF_ROAD, n.X, n.Y, n.Z, -1, side))
                    {
                        Vector3 k = side.GetResult<Vector3>();
                        if (k.DistanceTo(n) < 12f) return k;
                    }
                    return n;
                }
            }
            return at;
        }

        /// <summary>Somewhere on a road 150-300 m from the wait spot, out of sight, where the car is created.</summary>
        private bool FindGetawaySpawn(Vector3 near, out Vector3 pos, out float heading)
        {
            for (int i = 0; i < 20; i++)
            {
                double a = _rng.NextDouble() * Math.PI * 2;
                float dist = 150f + (float)_rng.NextDouble() * 150f;
                float x = near.X + (float)Math.Cos(a) * dist, y = near.Y + (float)Math.Sin(a) * dist;
                var outPos = new OutputArgument();
                var outHead = new OutputArgument();
                if (!Function.Call<bool>(EN.GET_CLOSEST_VEHICLE_NODE_WITH_HEADING, x, y, near.Z, outPos, outHead, 0, 3f, 0)) continue;
                Vector3 n = outPos.GetResult<Vector3>();
                float d = n.DistanceTo(near);
                if (d < 120f || d > 400f) continue;
                if (Function.Call<bool>(TH.IS_SPHERE_VISIBLE, n.X, n.Y, n.Z, 4f)) continue;
                if (Function.Call<bool>(TH.IS_ANY_VEHICLE_NEAR_POINT, n.X, n.Y, n.Z, 5f)) continue;
                pos = n;
                heading = outHead.GetResult<float>();
                return true;
            }
            pos = Vector3.Zero; heading = 0;
            return false;
        }

        private void UpdateGetaway(int now, Ped p)
        {
            if (_ga == GetawayState.None) return;
            CrewMember d = Crew(CrewRole.Driver);
            if (d == null) { EndGetaway(false); return; }
            int h = d.Ped.Handle;
            switch (_ga)
            {
                case GetawayState.Leaving:
                {
                    if (_gaLoading && !Function.Call<bool>(EN.HAS_MODEL_LOADED, _gaModel))
                    {
                        if (now - _gaSince > 15000) { Notify("~o~No car for the getaway."); EndGetaway(false); }
                        return;
                    }
                    // once he's out of sight (or after 20 s) he's in the car
                    bool seen = Function.Call<bool>(PM.IS_ENTITY_ON_SCREEN, h) && d.Ped.Position.DistanceTo(p.Position) < 40f;
                    if (seen && now - _gaSince < 20000) return;
                    _gaLoading = false;
                    _getaway = Function.Call<Vehicle>(EN.CREATE_VEHICLE, _gaModel, _gaSpawn.X, _gaSpawn.Y, _gaSpawn.Z, _gaSpawnHeading, false, false, false);
                    Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _gaModel);
                    if (!VehExists(_getaway)) { Notify("~o~No car for the getaway."); EndGetaway(false); return; }
                    int v = _getaway.Handle;
                    Function.Call(EN.SET_VEHICLE_ON_GROUND_PROPERLY, v, 5f);
                    Function.Call(TH.SET_VEHICLE_COLOURS, v, 0, 0);
                    Function.Call(TC.SET_VEHICLE_TYRES_CAN_BURST, v, false);
                    Function.Call(TC.SET_VEHICLE_HAS_STRONG_AXLES, v, true);
                    Function.Call(TH.SET_VEHICLE_DOORS_LOCKED, v, 1);
                    DriverIntoCar(d, _getaway);
                    Function.Call(TC.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE, h, v, _gaWait.X, _gaWait.Y, _gaWait.Z, 18f, DriveStyleNormal, 6f);
                    _ga = GetawayState.Driving;
                    _gaSince = now;
                    return;
                }
                case GetawayState.Driving:
                {
                    if (!GetawayOk(d)) return;
                    float left = _getaway.Position.DistanceTo(_gaWait);
                    if (left > 14f && now - _gaSince < 150000)
                    {
                        if (GetawayStuck(now)) Function.Call(TC.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE, h, _getaway.Handle, _gaWait.X, _gaWait.Y, _gaWait.Z, 18f, DriveStyleNormal, 6f);
                        return;
                    }
                    Function.Call(PM.TASK_VEHICLE_TEMP_ACTION, h, _getaway.Handle, 1, 600000);   // stop and wait
                    Function.Call(TH.SET_VEHICLE_ENGINE_ON, _getaway.Handle, true, true, false);
                    _ga = GetawayState.Waiting;
                    _gaSince = now;
                    Notify("~g~The getaway car is waiting.~s~ Press ~INPUT_ENTER~ at it to get in; " + d.Who.Name + " drives.");
                    if (_enabled && _npcVoices && _getaway.Position.DistanceTo(p.Position) < 40f) SayLine(d.Ped, "crew_driver", 6, true);   // "The car's ready. Get in!"
                    return;
                }
                case GetawayState.Waiting:
                {
                    if (!GetawayOk(d)) return;
                    if (!Function.Call<bool>(PM.IS_PED_IN_VEHICLE, p.Handle, _getaway.Handle, false)) { _gaPlayerOut = true; return; }
                    if (_gaPlayerOut || GetawayHasSomewhereToGo()) { _ga = GetawayState.Boarding; _gaSince = now; }
                    return;
                }
                case GetawayState.Boarding:
                {
                    if (!GetawayOk(d)) return;
                    if (!Function.Call<bool>(PM.IS_PED_IN_VEHICLE, p.Handle, _getaway.Handle, false)) { _ga = GetawayState.Waiting; return; }
                    bool allIn = true;
                    foreach (CrewMember c in _crew)
                        if (c != null && c != d && !c.Down && PedExists(c.Ped) && !c.Ped.IsDead && c.Ped.Position.DistanceTo(_getaway.Position) < 40f
                            && !Function.Call<bool>(PM.IS_PED_IN_VEHICLE, c.Ped.Handle, _getaway.Handle, false))
                        {
                            allIn = false;
                            // the group may not follow into a car its own member doesn't drive: tell them to get in
                            if (now - _gaSince > 2000 && TaskStatus(c.Ped, 0x950B6492) > 1)   // SCRIPT_TASK_ENTER_VEHICLE
                                Function.Call(PM.TASK_ENTER_VEHICLE, c.Ped.Handle, _getaway.Handle, 8000, -2, 2f, 1, 0);
                        }
                    if (!allIn && now - _gaSince < 8000) return;
                    _gaScene = _getaway.Position;
                    _gaAway = Vector3.Zero;
                    _gaEvade = Vector3.Zero;
                    _gaSlowSince = 0;
                    _gaTravelling = _hs != null && _hs.Stage != HeistStage.Escape;
                    if (_gaTravelling)
                    {
                        // a heist: to the target (or the next shop / ATM), at a normal pace
                        Vector3 go = _gaTravelTo != Vector3.Zero && _hs.Stage == HeistStage.Travel ? _gaTravelTo : GetawayWaitSpot(_jobPos);
                        _gaChase = false;
                        if (_hs.Kind == HeistTarget.Truck)
                        {
                            if (!VehExists(_hs.Truck)) go = _gaTravelTo != Vector3.Zero ? _gaTravelTo : HeistStagingPoint(_hs);
                            else
                            {
                                bool truckStill = Function.Call<float>(TH.GET_ENTITY_SPEED, _hs.Truck.Handle) < 1f;
                                if (truckStill && _hs.Truck.Position.DistanceTo(_getaway.Position) < 25f) { _ga = GetawayState.Waiting; _gaPlayerOut = false; return; }   // right by it
                                go = GetawayWaitSpot(_hs.Truck.Position);
                            }
                        }
                        if (_hs.Kind == HeistTarget.Truck && VehExists(_hs.Truck) && PedExists(_hs.Guard1) && !_hs.Guard1.IsDead && !_hs.TruckDoorsOpen
                            && Function.Call<bool>(PM.IS_PED_IN_VEHICLE, _hs.Guard1.Handle, _hs.Truck.Handle, false))
                        {
                            // the armoured truck is on the move: go after it
                            _gaTravelTo = Vector3.Zero;
                            _gaChase = true;
                            Function.Call(PDV.TASK_VEHICLE_CHASE, h, _hs.Guard1.Handle);
                            if (_enabled && _npcVoices) SayLine(d.Ped, "crew_driver", 2, true);   // "Hold on tight!"
                            _ga = GetawayState.Escaping;
                            _gaSince = now;
                            return;
                        }
                        if (go.DistanceTo(_getaway.Position) < 30f) { _ga = GetawayState.Waiting; _gaPlayerOut = false; return; }   // already here
                        _gaTravelTo = Vector3.Zero;
                        _gaWait = go;
                        Function.Call(TC.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE, h, _getaway.Handle, go.X, go.Y, go.Z, 20f, DriveStyleNormal, 10f);
                        if (_enabled && _npcVoices) SayLine(d.Ped, "crew_driver", 2, true);   // "Hold on tight!"
                        _ga = GetawayState.Escaping;
                        _gaSince = now;
                        return;
                    }
                    // away: to the hideout, fast, losing the police on the way
                    Vector3 to = GetawayDestination(_gaScene);
                    Function.Call(TC.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE, h, _getaway.Handle, to.X, to.Y, to.Z, 40f, DriveStyleEmergency, 15f);
                    if (_enabled && _npcVoices) SayLine(d.Ped, "crew_driver", 2, true);   // "Hold on tight!"
                    _ga = GetawayState.Escaping;
                    _gaSince = now;
                    return;
                }
                case GetawayState.Escaping:
                {
                    if (!GetawayOk(d)) return;
                    if (!Function.Call<bool>(PM.IS_PED_IN_VEHICLE, p.Handle, _getaway.Handle, false))
                    {
                        if (_hs != null)
                        {
                            // a heist: he waits here for the player
                            _gaChase = false;
                            Function.Call(PM.TASK_VEHICLE_TEMP_ACTION, h, _getaway.Handle, 1, 600000);
                            _gaWait = _getaway.Position;
                            _ga = GetawayState.Waiting;
                            Notify("~o~" + d.Who.Name + "~s~ waits here with the engine running.");
                            return;
                        }
                        // the player got out: the job's done for the driver
                        Notify("~o~" + d.Who.Name + "~s~ leaves the car here.");
                        EndGetaway(false);
                        return;
                    }
                    if (_gaChase)
                    {
                        // following the truck: stop next to it once it has stopped
                        if (_hs == null || !VehExists(_hs.Truck) || _hs.TruckDoorsOpen
                            || (Function.Call<float>(TH.GET_ENTITY_SPEED, _hs.Truck.Handle) < 1f && _hs.Truck.Position.DistanceTo(_getaway.Position) < 25f))
                        {
                            Function.Call(PM.TASK_VEHICLE_TEMP_ACTION, h, _getaway.Handle, 1, 600000);
                            _gaChase = false;
                            _gaTravelling = false;
                            _ga = GetawayState.Waiting;
                            _gaPlayerOut = false;
                        }
                        else if (GetawayStuck(now) && PedExists(_hs.Guard1)) Function.Call(PDV.TASK_VEHICLE_CHASE, h, _hs.Guard1.Handle);
                        return;
                    }
                    if (_gaTravelling)
                    {
                        if (_getaway.Position.DistanceTo(_gaWait) < 20f)
                        {
                            Function.Call(PM.TASK_VEHICLE_TEMP_ACTION, h, _getaway.Handle, 1, 600000);
                            _ga = GetawayState.Waiting;
                            _gaPlayerOut = false;   // the player is still inside: wait until they get out and back in
                            _gaTravelling = false;
                            Notify("~o~" + d.Who.Name + ":~s~ we're here. I'll wait with the engine running.");
                            if (_enabled && _npcVoices) SayLine(d.Ped, "crew_driver", 6, true);   // "The car's ready. Get in!"
                        }
                        else if (GetawayStuck(now)) Function.Call(TC.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE, h, _getaway.Handle, _gaWait.X, _gaWait.Y, _gaWait.Z, 20f, DriveStyleNormal, 10f);
                        return;
                    }
                    bool wanted = Wanted() > 0;
                    if (!wanted && _gaEvade != Vector3.Zero)
                    {
                        // lost them: now home
                        _gaEvade = Vector3.Zero;
                        Vector3 home = GetawayDestination(_gaScene);
                        Function.Call(TC.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE, h, _getaway.Handle, home.X, home.Y, home.Z, 30f, DriveStyleNormal, 15f);
                        return;
                    }
                    Vector3 to = _gaEvade != Vector3.Zero ? _gaEvade : GetawayDestination(_gaScene);
                    bool there = _getaway.Position.DistanceTo(to) < 25f;
                    if (there && wanted)
                    {
                        // still wanted: don't stop here, lose them first somewhere else
                        _gaEvade = FarRoad(_getaway.Position);
                        Function.Call(TC.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE, h, _getaway.Handle, _gaEvade.X, _gaEvade.Y, _gaEvade.Z, 40f, DriveStyleEmergency, 15f);
                        return;
                    }
                    bool clear = !wanted && _getaway.Position.DistanceTo(_gaScene) > 500f && _hs == null;   // a heist goes all the way to the hideout
                    if (there || clear)
                    {
                        Function.Call(PM.TASK_VEHICLE_TEMP_ACTION, h, _getaway.Handle, 1, 600000);
                        if (_enabled && _npcVoices) SayLine(d.Ped, "crew_driver", 3, true);   // "We lost them. We're safe."
                        Notify("~g~" + d.Who.Name + ": we're clear.~s~ Get out when you're ready.");
                        _ga = GetawayState.Clear;
                        return;
                    }
                    if (GetawayStuck(now))
                        Function.Call(TC.TASK_VEHICLE_DRIVE_TO_COORD_LONGRANGE, h, _getaway.Handle, to.X, to.Y, to.Z, 40f, DriveStyleEmergency, 15f);
                    if (Wanted() > 0 && _enabled && _npcVoices && now - _gaSince > 20000 && _rng.Next(40) == 0) SayLine(d.Ped, "crew_driver", 4, true);   // "Cops behind us!"
                    return;
                }
                case GetawayState.Clear:
                    if (!GetawayOk(d)) return;
                    if (!Function.Call<bool>(PM.IS_PED_IN_VEHICLE, p.Handle, _getaway.Handle, false)) EndGetaway(false);
                    return;
            }
        }

        private int _gaSlowSince;

        /// <summary>The car has hardly moved for 6 s on the way (the drive task gave up or got stuck): give it again.</summary>
        private bool GetawayStuck(int now)
        {
            if (Function.Call<float>(TH.GET_ENTITY_SPEED, _getaway.Handle) > 1f) { _gaSlowSince = 0; return false; }
            if (_gaSlowSince == 0) { _gaSlowSince = now; return false; }
            if (now - _gaSlowSince < 6000) return false;
            _gaSlowSince = 0;
            return true;
        }

        /// <summary>The car or the driver is gone: say so and stop. True while both are fine.</summary>
        private bool GetawayOk(CrewMember d)
        {
            if (VehExists(_getaway) && Function.Call<bool>(PW.IS_VEHICLE_DRIVEABLE, _getaway.Handle, false)
                && Function.Call<bool>(PM.IS_PED_IN_VEHICLE, d.Ped.Handle, _getaway.Handle, false)) return true;
            Notify("~r~The getaway car is out.");
            EndGetaway(false);
            return false;
        }

        private Vector3 _gaEvade;
        private bool _gaPlayerOut = true, _gaChase;

        /// <summary>A heist has the waiting car go on by itself: to the next place, or home with the money.</summary>
        private bool GetawayHasSomewhereToGo()
        {
            if (_hs == null) return false;
            if (_hs.Stage == HeistStage.Escape) return true;
            if (_hs.Kind == HeistTarget.Truck)
            {
                if (!VehExists(_hs.Truck) || _hs.TruckDoorsOpen) return false;
                return Function.Call<float>(TH.GET_ENTITY_SPEED, _hs.Truck.Handle) > 2f || _hs.Truck.Position.DistanceTo(_getaway.Position) > 40f;
            }
            return GetawayWaitSpot(_jobPos).DistanceTo(_getaway.Position) > 30f;
        }

        /// <summary>Every frame: F at the waiting car puts the player next to the driver (never pulling him out).</summary>
        private void GetawayFrame(Ped p)
        {
            if (_ga != GetawayState.Waiting || !VehExists(_getaway) || !Function.Call<bool>(PM.IS_PED_ON_FOOT, p.Handle)) return;
            if (p.Position.DistanceTo(_getaway.Position) > 8f) return;
            if (Function.Call<int>(TC.GET_VEHICLE_PED_IS_TRYING_TO_ENTER, p.Handle) != _getaway.Handle) return;
            if (Function.Call<int>(TC.GET_SEAT_PED_IS_TRYING_TO_ENTER, p.Handle) != -1) return;   // a passenger seat: the game does it
            for (int seat = 0; seat < 3; seat++)
                if (Function.Call<bool>(PM.IS_VEHICLE_SEAT_FREE, _getaway.Handle, seat, false))
                {
                    Function.Call(EN.CLEAR_PED_TASKS, p.Handle);
                    Function.Call(PM.TASK_ENTER_VEHICLE, p.Handle, _getaway.Handle, 8000, seat, 2f, 1, 0);
                    return;
                }
        }

        /// <summary>Where the getaway runs to: the drop in a heist; else the hideout when it's far enough, else a road well away.</summary>
        private Vector3 GetawayDestination(Vector3 scene)
        {
            if (_hs != null) return _hs.Drop;
            Vector3 hide = HideoutPos();
            if (hide != Vector3.Zero && hide.DistanceTo(scene) > 600f) return hide;
            if (_gaAway != Vector3.Zero && _gaAway.DistanceTo(scene) > 700f) return _gaAway;
            Vector3 far = FarRoad(scene);
            _gaAway = far;
            return far;
        }

        /// <summary>A road about 1.2 km from the place (not the sea, not a dead end).</summary>
        private Vector3 FarRoad(Vector3 scene)
        {
            for (int i = 0; i < 12; i++)
            {
                double a = _rng.NextDouble() * Math.PI * 2;
                Vector3 far = scene + new Vector3((float)Math.Cos(a) * 1200f, (float)Math.Sin(a) * 1200f, 0f);
                var outPos = new OutputArgument();
                var outHead = new OutputArgument();
                if (!Function.Call<bool>(EN.GET_CLOSEST_VEHICLE_NODE_WITH_HEADING, far.X, far.Y, far.Z, outPos, outHead, 0, 3f, 0)) continue;
                Vector3 n = outPos.GetResult<Vector3>();
                if (n.DistanceTo(far) > 200f || n.DistanceTo(scene) < 800f) continue;   // the sea or a dead end
                return n;
            }
            return SnapToRoad(scene + new Vector3(800f, 0f, 0f));
        }

        /// <summary>The getaway is over: the driver joins the crew again (on foot or riding with the player), the car stays.</summary>
        private void EndGetaway(bool spoken)
        {
            GetawayState was = _ga;
            _ga = GetawayState.None;
            _gaTravelling = false;
            _gaTravelTo = Vector3.Zero;
            _gaEvade = Vector3.Zero;
            _gaChase = false;
            _gaPlayerOut = true;
            if (_gaLoading && _gaModel != 0) Function.Call(EN.SET_MODEL_AS_NO_LONGER_NEEDED, _gaModel);
            _gaLoading = false;
            RemoveBlip(ref _gaBlip);
            CrewMember d = _crew[(int)CrewRole.Driver];
            if (d != null && !d.Down && PedExists(d.Ped) && !d.Ped.IsDead && was != GetawayState.None)
            {
                int h = d.Ped.Handle;
                Function.Call(EN.CLEAR_PED_TASKS, h);
                Function.Call(EN.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, h, false);
                Function.Call(TC.SET_PED_CAN_BE_DRAGGED_OUT, h, true);
                Function.Call(TC.SET_PED_CONFIG_FLAG, h, 26, false);
                Function.Call(TC.SET_PED_CONFIG_FLAG, h, 398, false);
                Function.Call(PM.SET_PED_COMBAT_ATTRIBUTES, h, 3, true);
                Function.Call(PM.SET_PED_AS_GROUP_MEMBER, h, Function.Call<int>(PM.GET_PLAYER_GROUP, PlayerIdTh()));
                Function.Call(PM.SET_PED_NEVER_LEAVES_GROUP, h, true);
                if (spoken && _enabled && _npcVoices) SayLine(d.Ped, "crew_driver", 5, true);   // "Okay, I'll leave the car."
            }
            if (VehExists(_getaway))
            {
                Vehicle pv = CarOf(PlayerPed().Handle, false);
                if (d != null && PedExists(d.Ped) && pv != null && pv.Handle == _getaway.Handle && Function.Call<bool>(PM.IS_PED_IN_VEHICLE, d.Ped.Handle, _getaway.Handle, false))
                    Function.Call(TH.TASK_LEAVE_VEHICLE, d.Ped.Handle, _getaway.Handle, 0);   // the player keeps the car and can drive on
                WithHandle(EN.SET_VEHICLE_AS_NO_LONGER_NEEDED, _getaway.Handle);
            }
            _getaway = null;
        }
    }
}
