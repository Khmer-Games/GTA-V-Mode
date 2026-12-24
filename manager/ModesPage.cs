// KhmerVoice Manager - the Game modes page: every way to play the mod on one page, each with what it does, how to
// start it in the game, and its switches. The switches are the Settings page's own settings: changing one here saves
// that one setting at once (and shows on the Settings page); the Settings page still saves with its Save button.
// This page always shows what KhmerVoice.ini says (Field.Saved), not unsaved edits on the Settings page.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace KhmerVoiceManager
{
    internal sealed partial class MainForm
    {
        private sealed class ModeHint
        {
            public Control Label;
            public Func<string> Text;
        }

        private readonly List<ModeHint> _modeHints = new List<ModeHint>();
        private readonly List<Tuple<Field, ToggleSwitch>> _modeSwitches = new List<Tuple<Field, ToggleSwitch>>();
        private bool _modeSyncing;

        private Field FieldOf(string section, string key)
        {
            return _fields.FirstOrDefault(f => f.Section == section && f.Key == key);
        }

        /// <summary>A key setting as the keyboard shows it: Multiply = Numpad *, NumPad1 = NumPad 1.</summary>
        private string KeyName(string key)
        {
            Field f = FieldOf(key == "TalkKey" || key == "ToggleKey" ? "Controls" : key == "MenuKey" ? "Menu" : key == "ThiefMenuKey" ? "Thief" : "Emergency", key);
            var cb = f == null ? null : f.Editor as ComboBox;
            string k = f != null && f.Saved != null ? f.Saved : cb != null && cb.SelectedItem != null ? cb.SelectedItem.ToString() : "";   // the key the game uses
            switch (k)
            {
                case "Multiply": return "Numpad *";
                case "Divide": return "Numpad /";
                case "Add": return "Numpad +";
                case "Subtract": return "Numpad -";
                case "Decimal": return "Numpad .";
                case "": return "?";
            }
            if (k.StartsWith("NumPad") && k.Length == 7) return "NumPad " + k.Substring(6);
            return k;
        }

        private string MenuPath() { string k = KeyName("MenuKey"); return L.Pick("Menu (" + k + ")", "ម៉ឺនុយ (" + k + ")"); }

        private Control BuildModesPage()
        {
            Panel body;
            Panel page = NewPage("Game modes", "របៀបលេង",
                "Everything the mod adds to GTA V story mode. Switch a mode on or off here (it's saved at once), then play it in the game.", out body,
                "អ្វីៗទាំងអស់ដែល mod បន្ថែមទៅ GTA V Story Mode។ បិទ ឬបើករបៀបនីមួយៗនៅទីនេះ (រក្សាទុកភ្លាមៗ) រួចលេងវាក្នុងហ្គេម។");
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Night };
            Theme.DarkNative(scroll);
            var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = Theme.Night, Location = new Point(0, 0), Margin = new Padding(0) };
            scroll.Controls.Add(stack);
            var cards = new List<Card>();
            var wraps = new List<Control>();
            Font titleFont = UiFont("Google Sans Medium", 12.5f);

            Action<Card> add = c => { stack.Controls.Add(c); cards.Add(c); };
            add(ModeCard(titleFont, wraps, "Khmer voices", "សំឡេងខ្មែរ",
                "People in the street greet you, chat, panic and get angry in Khmer, with lip movement, and your character answers.",
                "អ្នកដើរផ្លូវស្វាគមន៍ ជជែក ភ័យ និងខឹងជាភាសាខ្មែរ មានចលនាមាត់ ហើយតួអង្គរបស់អ្នកឆ្លើយតប។",
                () => L.Pick(KeyName("TalkKey") + ": talk to someone  ·  " + KeyName("ToggleKey") + ": voices on / off",
                             KeyName("TalkKey") + "៖ និយាយជាមួយអ្នកណាម្នាក់  ·  " + KeyName("ToggleKey") + "៖ បិទ / បើកសំឡេង"),
                Row("General", "Enabled", "Mod voices on", "បើកសំឡេងម៉ូដ"),
                Row("General", "NpcVoices", "People speak Khmer", "អ្នកដើរផ្លូវនិយាយខ្មែរ"),
                Row("Player", "PlayerSpeaks", "Your character speaks Khmer", "តួអង្គរបស់អ្នកនិយាយខ្មែរ")));
            add(ModeCard(titleFont, wraps, "Khmer letters on screen", "អក្សរខ្មែរលើអេក្រង់",
                "Every Khmer line also shows in Khmer script (Koh Santepheap), above the romanized and English subtitle.",
                "ឃ្លាខ្មែរនីមួយៗបង្ហាញជាអក្សរខ្មែរ (Koh Santepheap) ពីលើអក្សររ៉ូម៉ាំង និងអង់គ្លេស។",
                () => MenuPath() + L.Pick(": Voices > Khmer script subtitles", "៖ Voices > Khmer script subtitles"),
                Row("General", "KhmerText", "Khmer letters on screen", "បង្ហាញអក្សរខ្មែរ")));
            add(ModeCard(titleFont, wraps, "Police & emergency", "ប៉ូលីស និងសង្គ្រោះបន្ទាន់",
                "Call the police, an ambulance or the fire brigade with a key. Units also come by themselves after a death or a fire, and police patrols drive around.",
                "ហៅប៉ូលីស ឡានពេទ្យ ឬពន្លត់អគ្គិភ័យដោយចុចគ្រាប់ចុច។ ពួកគេក៏មកដោយខ្លួនឯងពេលមានអ្នកស្លាប់ ឬអគ្គិភ័យ ហើយប៉ូលីសល្បាតជុំវិញទីក្រុង។",
                () => L.Pick(KeyName("PoliceKey") + ": police  ·  " + KeyName("AmbulanceKey") + ": ambulance  ·  " + KeyName("FireKey") + ": fire brigade",
                             KeyName("PoliceKey") + "៖ ប៉ូលីស  ·  " + KeyName("AmbulanceKey") + "៖ ឡានពេទ្យ  ·  " + KeyName("FireKey") + "៖ ពន្លត់អគ្គិភ័យ"),
                Row("Emergency", "Enabled", "Police mode", "របៀបប៉ូលីស"),
                Row("Emergency", "AutoDispatch", "Units come by themselves", "មកដោយខ្លួនឯង"),
                Row("Emergency", "Patrols", "Police patrols", "ប៉ូលីសល្បាត")));
            add(ModeCard(titleFont, wraps, "Police duty", "ចូលវេនជាប៉ូលីស",
                "Play as a police officer: a Khmer dispatcher sends you to callouts. Cuff suspects, take them to the station, run traffic checkpoints and tow cars to the impound. Needs Police mode.",
                "លេងជាប៉ូលីស៖ មជ្ឈមណ្ឌលបញ្ជានិយាយខ្មែរបញ្ជូនអ្នកទៅការហៅ។ ដាក់ខ្នោះជនសង្ស័យ នាំគេទៅប៉ុស្តិ៍ ត្រួតពិនិត្យឡាននៅលើផ្លូវ និងស្ទូចឡានទៅទីធ្លាឃុំ។ ត្រូវបើករបៀបប៉ូលីស។",
                () => MenuPath() + L.Pick(": Police & emergency > Police duty  ·  " + KeyName("PoliceMenuKey") + ": police menu (stops, backup, partner)  ·  E: cuff",
                                          "៖ Police & emergency > Police duty  ·  " + KeyName("PoliceMenuKey") + "៖ ម៉ឺនុយប៉ូលីស (ឃាត់ឡាន ជំនួយ ដៃគូ)  ·  E៖ ដាក់ខ្នោះ"),
                Row("Emergency", "DutyUniform", "Wear a police uniform", "ពាក់ឯកសណ្ឋានប៉ូលីស"),
                Row("Emergency", "DutyPartner", "A partner officer rides with you", "មានដៃគូប៉ូលីសជិះជាមួយ"),
                Row("Emergency", "PartnerDrives", "The partner drives, you ride", "ដៃគូបើកឡាន អ្នកជិះ"),
                Row("Emergency", "DutyTeam", "A police team (2 officers) stays with you", "ក្រុមប៉ូលីស (២នាក់) នៅជាមួយអ្នក"),
                Row("Emergency", "TeamTransports", "The team takes prisoners to the station", "ក្រុមដឹកជនសង្ស័យទៅប៉ុស្តិ៍"),
                Row("Emergency", "BigCallouts", "Big callouts (gangs, robbery crews, murders)", "ករណីធំៗ (ក្រុមក្មេងទំនើង ចោរប្លន់ ឃាតកម្ម)")));
            add(ModeCard(titleFont, wraps, "Thief mode", "របៀបចោរ",
                "Play as a thief: a Khmer boss phones with jobs. Rob shops, ATMs and banks, break into houses, pry open meters, tills and safes, grab bags from cars, steal cars to order, pick pockets. Hire a driver, a gunman and a hacker, and plan heists at the hideout. Get away with the loot to keep it. Not with police duty.",
                "លេងជាចោរ៖ មេក្លោងនិយាយខ្មែរទូរស័ព្ទប្រាប់ការងារ។ ប្លន់ហាង ATM និងធនាគារ លួចចូលផ្ទះ គាស់ម៉ាស៊ីនលុយ ទូដែក យកកាបូបពីឡាន លួចឡានតាមការបញ្ជា លួចកាបូប។ ជួលអ្នកបើកឡាន អ្នកកាន់កាំភ្លើង និងអ្នកហែក ហើយរៀបចំការប្លន់ធំនៅកន្លែងលាក់ខ្លួន។ រត់គេចឲ្យផុតទើបបានលុយ។ មិនរួមជាមួយការចូលវេនប៉ូលីសទេ។",
                () => KeyName("ThiefMenuKey") + L.Pick(": thief menu (jobs, crew, heist, tools)  ·  E: a pocket or a lock  ·  G: smash, pry, drill",
                                          "៖ ម៉ឺនុយចោរ (ការងារ ក្រុម ការប្លន់ធំ ឧបករណ៍)  ·  E៖ កាបូប ឬសោ  ·  G៖ វាយ គាស់ ខួង"),
                Row("Thief", "BossJobs", "The boss phones with jobs", "មេក្លោងទូរស័ព្ទប្រាប់ការងារ"),
                Row("Thief", "FreeRobbery", "Steal anywhere (E / G)", "លួចគ្រប់ទីកន្លែង (E / G)"),
                Row("Thief", "Wanted", "The police come after you", "ប៉ូលីសតាមចាប់"),
                Row("Heist", "Enabled", "Heists at the hideout", "ការប្លន់ធំនៅកន្លែងលាក់ខ្លួន")));
            add(ModeCard(titleFont, wraps, "Phone in Khmer", "ទូរស័ព្ទជាភាសាខ្មែរ",
                "Call Police 117, Ambulance 119 or Fire 118 from your phone: a Khmer operator answers and help is sent. Story contacts the game doesn't answer reply in Khmer.",
                "ហៅ Police 117, Ambulance 119 ឬ Fire 118 ពីទូរស័ព្ទ៖ ប្រតិបត្តិករនិយាយខ្មែរឆ្លើយ ហើយបញ្ជូនជំនួយមក។ មិត្តភក្តិក្នុងរឿងឆ្លើយជាភាសាខ្មែរ។",
                () => L.Pick("Phone (Up arrow) > Contacts > end of the list > Police 117 > Enter", "ទូរស័ព្ទ (ព្រួញឡើង) > Contacts > ចុងបញ្ជី > Police 117 > Enter"),
                Row("Phone", "EmergencyNumbers", "Police 117 / Ambulance 119 / Fire 118", "Police 117 / Ambulance 119 / Fire 118"),
                Row("Phone", "ContactsKhmer", "Contacts answer in Khmer", "មិត្តភក្តិឆ្លើយជាភាសាខ្មែរ"),
                Row("Phone", "PlayerTalks", "Your character talks on the phone", "តួអង្គរបស់អ្នកនិយាយតាមទូរស័ព្ទ")));
            add(ModeCard(titleFont, wraps, "Story missions", "បេសកកម្មរឿង",
                "Skip a hard part or a whole mission with the game's own Skip, or replay any story mission.",
                "រំលងផ្នែកពិបាក ឬបេសកកម្មទាំងមូល ដោយប្រើ Skip របស់ហ្គេម ឬលេងបេសកកម្មណាមួយឡើងវិញ។",
                () => MenuPath() + L.Pick(": Story missions", "៖ Story missions"),
                Row("Missions", "SkipOnFirstFail", "Offer Skip on the first fail", "អាចរំលងតាំងពីចាញ់លើកទីមួយ")));
            add(ModeCard(titleFont, wraps, "Live translate", "បកប្រែផ្ទាល់",
                "The game's own English subtitles and story phone calls spoken in Khmer by the KhmerLive translator on this PC.",
                "អក្សររត់អង់គ្លេសរបស់ហ្គេម និងការហៅទូរស័ព្ទក្នុងរឿង ត្រូវបានអានជាភាសាខ្មែរដោយកម្មវិធីបកប្រែ KhmerLive នៅលើកុំព្យូទ័រនេះ។",
                () => MenuPath() + L.Pick(": Live translate (it starts the translator)", "៖ Live translate (វាបើកកម្មវិធីបកប្រែ)"),
                Row("LiveTranslate", "Enabled", "Live Khmer subtitles", "បកប្រែផ្ទាល់"),
                Row("Phone", "StoryCallsKhmer", "Story calls in Khmer", "ការហៅក្នុងរឿងជាភាសាខ្មែរ"),
                Row("LiveTranslate", "SpeakObjectives", "Also read mission objectives", "អានគោលដៅបេសកកម្មផងដែរ")));
            add(ModeCard(titleFont, wraps, "Driving", "ការបើកបរ",
                "A seatbelt keeps you in the car in a crash and a digital speedometer shows your speed. Spawn any car from the menu, your add-on cars too.",
                "ខ្សែក្រវ៉ាត់ការពារកុំឲ្យធ្លាក់ពីឡានពេលបុក ហើយមានបង្ហាញល្បឿនជាលេខ។ បង្កើតឡានណាមួយពីម៉ឺនុយ រួមទាំងឡានបន្ថែមរបស់អ្នក។",
                () => MenuPath() + L.Pick(": Vehicle > Spawn", "៖ Vehicle > Spawn"),
                Row("Player", "Seatbelt", "Seatbelt", "ខ្សែក្រវ៉ាត់"),
                Row("Player", "Speedometer", "Digital speedometer", "បង្ហាញល្បឿន")));

            scroll.Resize += (s, e) =>
            {
                int w = Math.Max(400, scroll.ClientSize.Width - 4);
                foreach (Card c in cards) { c.MinimumSize = new Size(w, 0); c.MaximumSize = new Size(w, 0); }
                foreach (Control l in wraps) l.MaximumSize = new Size(Math.Max(220, w - 44 - 40), 0);
            };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, WrapContents = false, BackColor = Theme.Night, Padding = new Padding(0, 12, 0, 0) };
            Control note = Text1(L.Pick("While GTA V runs it keeps KhmerVoice.ini open: change modes in the game's menu, or close the game first. After a change, press Insert in the game.",
                                        "ពេល GTA V កំពុងបើក វាប្រើឯកសារ KhmerVoice.ini៖ ប្ដូររបៀបនៅម៉ឺនុយក្នុងហ្គេម ឬបិទហ្គេមសិន។ ក្រោយប្ដូរ ចុច Insert ក្នុងហ្គេម។"), _quietFont, Theme.Muted, 760);
            bar.Controls.Add(Stack(Theme.Night, new Padding(0, 4, 0, 0), note));
            page.Resize += (s, e) => note.MaximumSize = new Size(Math.Max(260, Math.Min(760, page.ClientSize.Width - 8)), 0);
            body.Controls.Add(scroll);
            body.Controls.Add(bar);
            return page;
        }

        private static Tuple<string, string, string, string> Row(string section, string key, string en, string km)
        {
            return Tuple.Create(section, key, en, km);
        }

        /// <summary>One mode: its name, what it does, how to start it in the game, and its switches.</summary>
        private Card ModeCard(Font titleFont, List<Control> wraps, string en, string km, string whatEn, string whatKm, Func<string> how,
                              params Tuple<string, string, string, string>[] rows)
        {
            var card = new Card { Fill = Theme.Panel, Radius = 12, Padding = new Padding(22, 16, 22, 10), Margin = new Padding(0, 0, 0, 16), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            var grid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, BackColor = Theme.Panel };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            int r = 0;
            Action<Control, Padding> full = (c, m) =>
            {
                c.Margin = m;
                grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                grid.Controls.Add(c, 0, r);
                grid.SetColumnSpan(c, 2);
                r++;
            };
            full(Text1(L.Pick(en, km), titleFont, Theme.Sand), new Padding(0, 0, 0, 4));
            Control what = Text1(L.Pick(whatEn, whatKm), _font, Theme.Muted, 640);
            wraps.Add(what);
            full(what, new Padding(0, 0, 0, 8));
            // "In the game: ..." on a quiet band, so it reads as the instruction
            var hintBox = new Card { Fill = Theme.Raised, Radius = 8, Padding = new Padding(0), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            var hint = Text1("", _quietFont, Theme.Sand, 640);
            hint.Location = new Point(12, 7);
            hint.Margin = new Padding(0, 0, 12, 7);   // with the offset: room on every side of the words
            hintBox.Controls.Add(hint);
            wraps.Add(hint);
            _modeHints.Add(new ModeHint { Label = hint, Text = () => L.Pick("In the game: ", "ក្នុងហ្គេម៖ ") + how() });
            full(hintBox, new Padding(0, 0, 0, 6));
            int rowHeight = Math.Max(48, (int)Math.Ceiling(_font.GetHeight() + 24));
            foreach (var row in rows)
            {
                Field f = FieldOf(row.Item1, row.Item2);
                var src = f == null ? null : f.Editor as CheckBox;
                if (src == null) continue;
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute, rowHeight));
                Control label = Text1(L.Pick(row.Item3, row.Item4), _font, Theme.Sand, 520);
                label.Anchor = AnchorStyles.Left;
                wraps.Add(label);
                grid.Controls.Add(label, 0, r);
                var sw = new ToggleSwitch { Checked = src.Checked, Anchor = AnchorStyles.Right };
                grid.Controls.Add(sw, 1, r);
                r++;
                _modeSwitches.Add(Tuple.Create(f, sw));   // set from the file by RefreshModeSwitches
                Field field = f;
                string name = L.Pick(row.Item3, row.Item4);
                sw.CheckedChanged += (s, e) =>
                {
                    if (_modeSyncing) return;
                    bool on = sw.Checked;
                    bool saved = SaveOneSetting(field, on ? "true" : "false", name, on);
                    _modeSyncing = true;
                    try { if (saved) src.Checked = on; else sw.Checked = !on; }
                    finally { _modeSyncing = false; }
                };
            }
            card.Controls.Add(grid);
            return card;
        }

        /// <summary>The switches show what the file says (after loading or saving settings).</summary>
        private void RefreshModeSwitches()
        {
            _modeSyncing = true;
            try { foreach (var t in _modeSwitches) if (t.Item1.Saved != null) t.Item2.Checked = t.Item1.Saved == "true"; }
            finally { _modeSyncing = false; }
        }

        private void RefreshModeHints()
        {
            foreach (ModeHint h in _modeHints)
                try { h.Label.Text = h.Text(); } catch { }
        }

        /// <summary>Writes one setting into the game's KhmerVoice.ini now (keeping every other line as it is).</summary>
        private bool SaveOneSetting(Field f, string value, string name, bool on)
        {
            if (Program.Preview) return false;
            if (GameIni == null || !File.Exists(GameIni)) { Log(L.T("Install KhmerVoice first - its settings file is created by the install.")); return false; }
            try
            {
                Encoding enc;
                List<string> lines = ReadIniLines(GameIni, out enc);   // keeps the file's own encoding
                IniSet(lines, f.Section, f.Key, value, null);
                CarFiles.WriteAllLinesSafely(GameIni, lines, enc);
                f.Saved = value;
                Log(L.Pick(name + (on ? ": on." : ": off.") + " In the game, press Insert to reload.",
                           name + (on ? "៖ បើក។" : "៖ បិទ។") + " ក្នុងហ្គេម ចុច Insert ដើម្បីប្រើវា។"));
                return true;
            }
            catch (IOException)
            {
                Log(GameRunning() ? L.Pick("GTA V has KhmerVoice.ini open: change this in the game's menu, or close the game first.",
                                           "GTA V កំពុងប្រើ KhmerVoice.ini៖ ប្ដូរវានៅម៉ឺនុយក្នុងហ្គេម ឬបិទហ្គេមសិន។")
                                  : L.F("Couldn't save settings: {0}", L.Pick("the file is in use", "ឯកសារកំពុងត្រូវបានប្រើ")));
                return false;
            }
            catch (Exception ex) { Log(L.F("Couldn't save settings: {0}", ex.Message)); return false; }
        }
    }
}
