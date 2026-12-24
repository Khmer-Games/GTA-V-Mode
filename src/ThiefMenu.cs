// KhmerVoice - the thief menu (KhmerVoice.ini [Thief] ThiefMenuKey, default Numpad -). A separate menu for thief mode,
// like the police menu for police duty: start or stop thief mode, ask the boss for a job or pick one, find the way,
// quit, hire and manage the crew, plan a heist at the hideout, buy tools, and the thief settings.
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using GTA;
using GTA.Native;

namespace KhmerVoice
{
    public partial class KhmerVoiceScript
    {
        private Keys _thiefMenuKey = Keys.Subtract;   // Numpad -
        private bool _tmOpen;
        private List<MenuItem> _tm;
        private int _tmIndex, _tmTop;

        private void LoadThiefMenuSettings(ScriptSettings s)
        {
            _thiefMenuKey = ReadKey(s, "Thief", "ThiefMenuKey", _thiefMenuKey);
            // keys that are taken: the other menus, the 117/119/118 keys, Script Hook V .NET's reload (Insert) and console (F4)
            Keys k = _thiefMenuKey;
            Keys[] taken = { _menuKey, _policeMenuKey, _policeKey, _ambulanceKey, _fireKey, _talkKey, _toggleKey, Keys.Insert, Keys.F4 };
            if (Array.IndexOf(taken, k) < 0) return;
            foreach (Keys c in new[] { Keys.Subtract, Keys.Add, Keys.Decimal, Keys.NumPad9, Keys.NumPad7 })
                if (Array.IndexOf(taken, c) < 0) { _thiefMenuKey = c; return; }
        }

        /// <summary>The thief menu key: opens or closes the menu (it can turn thief mode on, so it works with the mode off).</summary>
        private bool HandleThiefMenuKey(KeyEventArgs e)
        {
            if (e.KeyCode == _thiefMenuKey && _thiefMenuKey != _menuKey && _thiefMenuKey != _policeMenuKey)
            {
                if (_tmOpen) { _tmOpen = false; return true; }
                if (OnDuty) { Notify("You're on ~b~police duty~s~: the thief menu is for thieves. Use the police menu."); return true; }
                _menuOpen = false;
                _pmOpen = false;
                _tm = BuildThiefMenu();
                _tmIndex = Math.Min(_tmIndex, _tm.Count - 1);
                if (_tm[_tmIndex].Header) TmMove(1);
                _tmOpen = true;
                return true;
            }
            if (!_tmOpen) return false;
            switch (e.KeyCode)
            {
                case Keys.Up: TmMove(-1); return true;
                case Keys.Down: TmMove(1); return true;
                case Keys.Left: TmRun(-1); return true;
                case Keys.Right: TmRun(1); return true;
                case Keys.Enter: TmRun(0); return true;
                case Keys.Back: _tmOpen = false; return true;
            }
            return false;
        }

        private void TmMove(int dir)
        {
            for (int i = 0; i < _tm.Count; i++)
            {
                _tmIndex = (_tmIndex + dir + _tm.Count) % _tm.Count;
                if (!_tm[_tmIndex].Header) return;
            }
        }

        private void TmRun(int dir)
        {
            MenuItem item = _tm[_tmIndex];
            if (item.Header || item.Run == null) return;
            string label = item.Label;
            try { item.Run(dir); }
            catch (Exception ex) { LogError("thief-menu:" + label, ex); }
            if (!_tmOpen) return;
            // the choices change with the job, the crew and the plan: rebuild, staying on the same line where it still exists
            _tm = BuildThiefMenu();
            int same = _tm.FindIndex(x => x.Label == label);
            _tmIndex = same >= 0 ? same : Math.Min(_tmIndex, _tm.Count - 1);
            if (_tm[_tmIndex].Header) TmMove(1);
        }

        private void DrawThiefMenu()
        {
            if (OnDuty) { _tmOpen = false; return; }
            DrawMenuList(_tm, ref _tmIndex, ref _tmTop, "Thief  ~c~" + (_thief ? ThiefStatusText() : "off"), 150, 90, 10);
        }

        private List<MenuItem> BuildThiefMenu()
        {
            var m = new List<MenuItem>();
            m.Add(Head("Thief mode"));
            m.Add(Toggle("Thief mode", () => _thief, SetThief));
            if (!_thief)
            {
                m.Add(Act("What is thief mode?", () => Notify("~o~Thief mode:~s~ a Khmer boss phones with jobs (shops, ATMs, banks, houses, cars), you can hire a crew and plan a heist at the hideout. Loot is yours once you get away.")));
                AddThiefSettings(m);
                return m;
            }

            m.Add(Head("Job"));
            if (_job == ThiefJob.None)
            {
                m.Add(Act("Ask the boss for a job", AskBossForJob));
                m.Add(new MenuItem { Label = "Pick a job", Value = () => "< " + ThiefPickText() + " >",
                    Run = dir => { if (dir == 0) StartPickedJob(); else StepThiefPick(dir); } });
            }
            else
            {
                m.Add(Act("Show the way (GPS)", ShowJobRoute, ThiefJobText));
                m.Add(Act("Quit this job", CancelThiefJob));
            }
            AddCrewMenu(m);
            AddHeistMenu(m);
            AddToolsMenu(m);
            AddThiefSettings(m);
            return m;
        }

        private void AddThiefSettings(List<MenuItem> m)
        {
            m.Add(Head("Settings"));
            m.Add(Toggle("Boss sends jobs", () => _thBossJobs, v => _thBossJobs = v));
            m.Add(Toggle("Steal anywhere (E / G)", () => _thFree, v => _thFree = v));
            m.Add(Toggle("Police come after you", () => _thWanted, v => _thWanted = v));
        }

        /// <summary>The boss gives a job now (if nothing else is going on).</summary>
        private void AskBossForJob()
        {
            if (!_thief) { Notify("Turn on ~o~thief mode~s~ first."); return; }
            if (_job != ThiefJob.None) { Notify("Finish or quit the job you have first."); return; }
            if (Wanted() > 0) { Notify("Lose the police first."); return; }
            if (_loot > 0) { Notify("Get away with the " + MoneyText(_loot) + " first."); return; }
            Ped p = PlayerPed();
            for (int i = 0; i < 4; i++)
                if (StartJob(RandomJob(), Game.GameTime, p)) return;
            Notify("~o~The boss has nothing right now.~s~ Try again in a moment.");
        }

        /// <summary>Puts the GPS route back on the job's place (the player may have set their own waypoint).</summary>
        private void ShowJobRoute()
        {
            if (_job == ThiefJob.None) { Notify("No job running."); return; }
            int b = _jobBlip != 0 ? _jobBlip : _jobBlip2;
            if (b != 0 && Function.Call<bool>(EN.DOES_BLIP_EXIST, b)) { Function.Call(TH.SET_BLIP_ROUTE, b, true); Notify("~o~GPS~s~ set to the job."); }
            else Notify("The job is right around you: " + ThiefJobText() + ".");
        }
    }
}
