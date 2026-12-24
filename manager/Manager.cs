// KhmerVoice Manager - a small Windows app to install, configure and run the KhmerVoice mod.
// Portable: works from whatever folder it is unzipped to, and finds GTA V on this PC.
// Build: manager\build_manager.ps1  (C# / .NET Framework 4.8 WinForms, no extra installs)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.IO.Compression;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace KhmerVoiceManager
{
    internal static class Program
    {
        /// <summary>Holds the main window; switching the language swaps in a new window without ending the app.</summary>
        internal static ApplicationContext Context;

        /// <summary>--screenshot preview: only looks, never changes a file (car records, KhmerVoice.ini).</summary>
        internal static bool Preview;

        [STAThread]
        private static void Main(string[] args)
        {
            string lang = Environment.GetEnvironmentVariable("KVM_LANG") ?? MainForm.ManagerSetting("Language");
            L.Km = !string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase);   // Khmer unless English was chosen
            string look = Environment.GetEnvironmentVariable("KVM_THEME") ?? MainForm.ManagerSetting("Theme");
            Theme.Apply(string.Equals(look, "light", StringComparison.OrdinalIgnoreCase));   // dark unless light was chosen
            if (args.Length >= 2 && args[0] == "--check")
            {
                L.Km = false;   // a report for checking, always in English
                File.WriteAllText(args[1], MainForm.CheckReport(), new UTF8Encoding(false));
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Preview = args.Length >= 2 && args[0] == "--screenshot";
            var form = new MainForm();
            if (args.Length >= 2 && args[0] == "--screenshot")
            {
                // Preview mode: open off-screen, draw each tab into a PNG, then close (used to check the look).
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-4000, -4000);
                if (args.Length >= 3)   // optional window size, e.g. 940x600, to check small windows
                {
                    string[] wh = args[2].Split('x');
                    int w, h;
                    if (wh.Length == 2 && int.TryParse(wh[0], out w) && int.TryParse(wh[1], out h)) form.Size = new Size(w, h);
                }
                if (args.Length >= 4 && args[3] == "onscreen")
                {
                    // capture real screen pixels (Windows draws some parts differently when printing a window)
                    form.Location = new Point(20, 20);
                    form.TopMost = true;
                }
                form.ShowInTaskbar = false;
                form.Shown += (s, e) =>
                {
                    var timer = new Timer { Interval = 800 };
                    timer.Tick += (s2, e2) =>
                    {
                        timer.Stop();
                        form.SaveScreenshots(args[1]);
                        form.Close();
                    };
                    timer.Start();
                };
            }
            Context = new ApplicationContext(form);
            Application.Run(Context);
        }
    }

    internal sealed class GameInstall
    {
        public string Folder;
        public string Source;     // Steam, Epic, Rockstar, Manual
        public bool Enhanced;
        public string Edition { get { return Enhanced ? "Enhanced" : "Legacy"; } }
        public string Exe { get { return Path.Combine(Folder, Enhanced ? "GTA5_Enhanced.exe" : "GTA5.exe"); } }
        public string Scripts { get { return Path.Combine(Folder, "scripts"); } }
        public string Loader { get { return Enhanced ? "xinput1_4.dll" : "dinput8.dll"; } }
        public string SteamAppId { get { return Enhanced ? "3240220" : "271590"; } }
        public override string ToString() { return Edition + " (" + L.T(Source) + ")  -  " + Folder; }

        public static GameInstall FromFolder(string folder, string source)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return null;
            if (File.Exists(Path.Combine(folder, "GTA5_Enhanced.exe"))) return new GameInstall { Folder = folder, Source = source, Enhanced = true };
            if (File.Exists(Path.Combine(folder, "GTA5.exe"))) return new GameInstall { Folder = folder, Source = source, Enhanced = false };
            return null;
        }
    }

    internal sealed class Field
    {
        public string Section, Key, En, Km, Kind;   // Kind: bool, choice, key, int
        public string[] Choices;
        public int Min, Max;
        public Control Editor;
        public string Group;      // Settings page section
        public string Saved;      // the editor's value as last read from / written to the file: Save writes only what changed
    }

    internal sealed partial class MainForm : Form
    {
        // ---------------------------------------------------------------- paths

        private static readonly string AppFolder = Path.GetDirectoryName(Application.ExecutablePath);
        private static bool DevMode { get { return Directory.Exists(Path.Combine(AppFolder, "src")) && File.Exists(Path.Combine(AppFolder, "build.ps1")); } }
        // Package layout: mod\KhmerVoice.dll, mod\KhmerVoice.ini, mod\KhmerVoice\...   Dev layout: dist\KhmerVoice.dll, KhmerVoice.ini, KhmerVoice\...
        private static string ModDll { get { return DevMode ? Path.Combine(AppFolder, "dist", "KhmerVoice.dll") : Path.Combine(AppFolder, "mod", "KhmerVoice.dll"); } }
        private static string ModIni { get { return DevMode ? Path.Combine(AppFolder, "KhmerVoice.ini") : Path.Combine(AppFolder, "mod", "KhmerVoice.ini"); } }
        private static string ModData { get { return DevMode ? Path.Combine(AppFolder, "KhmerVoice") : Path.Combine(AppFolder, "mod", "KhmerVoice"); } }
        private static string ShvdneBundle { get { return Path.Combine(AppFolder, "loaders", "ScriptHookVDotNet-Enhanced"); } }

        private static readonly string[] ShvdnFiles = { "ScriptHookVDotNet.asi", "ScriptHookVDotNet2.dll", "ScriptHookVDotNet3.dll", "MinHook.x64.dll" };
        private static readonly string[] ModLoaderFiles =
        {
            "ScriptHookV.dll", "xinput1_4.dll", "dinput8.dll", "ScriptHookVDotNet.asi", "ScriptHookVDotNet.ini",
            "ScriptHookVDotNet2.dll", "ScriptHookVDotNet3.dll", "MinHook.x64.dll", "NativeTrainer.asi",
        };
        private static readonly string[] CoreCategories = { "greet", "chat", "fear", "angry", "pain", "thanks" };
        internal const string AppVersion = "1.5";
        // Launch-option files GTA V reads; only their BattlEye-off flags belong to the mods.
        private static readonly string[] ArgFiles = { "args.txt", "commandline.txt" };
        // Marker files mod installers leave (rpf.cache.disable makes Enhanced read the mods folder).
        private static readonly string[] ModMarkers = { "rpf.cache.disable" };
        // Tools that keep game archives open; the mods folder can't be moved while they run.
        private static readonly string[] ModTools = { "ModDropV", "mdvctl", "OpenIV", "CodeWalker" };   // mdvctl: ModDropV's installer, also run by the Cars tab

        // ---------------------------------------------------------------- UI

        private readonly ComboBox _games = new DarkCombo { DropDownStyle = ComboBoxStyle.DropDownList, Width = 450, Margin = new Padding(0, 8, 10, 0) };
        // A RichTextBox, so Chinese / Japanese / Korean letters (car titles) get their own font at the right size;
        // a plain TextBox lets Windows swap in a much bigger one.
        private readonly RichTextBox _log = new LogTextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = RichTextBoxScrollBars.Vertical, Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None, BackColor = Theme.Panel, ForeColor = Theme.Muted, DetectUrls = false,
        };
        private readonly List<Field> _fields = new List<Field>();
        private readonly List<Button> _busyButtons = new List<Button>();
        private readonly List<Tuple<NavItem, Control>> _pages = new List<Tuple<NavItem, Control>>();
        private Process _task;
        private Font _font, _smallKhmer, _titleFont, _strongFont, _quietFont;
        private FlowLayoutPanel _nav;
        private Panel _content, _logPanel;
        private Card _logBox;
        private ModernButton _logToggle;
        // Status page
        private Card _banner;
        private Control _bannerTitle, _bannerKhmer, _bannerDetail;
        private FlowLayoutPanel _bannerActs, _bannerWords;
        private ModernButton _bannerMain, _bannerSecond;
        private Action _bannerMainAction, _bannerSecondAction;
        private TableLayoutPanel _checklist;
        // Voices page
        private FlowLayoutPanel _voiceRows;

        public MainForm()
        {
            Text = "KhmerVoice Manager " + AppVersion + (DevMode ? "  " + L.T("(developer)") : "");
            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            MinimumSize = new Size(Math.Min(940, wa.Width), Math.Min(600, wa.Height));
            Size = new Size(Math.Min(1100, wa.Width), Math.Min(840, wa.Height));
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Night; ForeColor = Theme.Sand;
            LoadFonts();
            // the app's language picks the fonts: Kantumruy Pro for Khmer, Google Sans for English
            _font = UiFont("Google Sans", 10f);
            _khmerFont = MakeFont("Kantumruy Pro", 10f, FontStyle.Regular, "Khmer UI");
            _smallKhmer = MakeFont("Kantumruy Pro", 9.25f, FontStyle.Regular, "Khmer UI");
            _titleFont = UiFont("Google Sans Medium", 17f);
            _strongFont = UiFont("Google Sans Medium", 10.5f);
            _quietFont = UiFont("Google Sans", 9.25f);
            Font = _font;
            Theme.LatinFamily = MakeFont("Google Sans", 10f, FontStyle.Regular, "Segoe UI").FontFamily;   // English words inside Khmer lines use Google Sans
            _log.Font = _quietFont;
            HandleCreated += (s, e) => Theme.DarkTitleBar(this);

            // header: the Khmer wordmark, and which GTA V the app works on
            var header = new TableLayoutPanel { Dock = DockStyle.Top, Height = 100, ColumnCount = 3, RowCount = 1, BackColor = Theme.Night, Padding = new Padding(26, 6, 24, 6) };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var brand = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = Theme.Night, Margin = new Padding(0), Anchor = AnchorStyles.Left };
            brand.Controls.Add(new Label { Text = "សំឡេងខ្មែរ", Font = MakeFont("Suwannaphum", 25f, FontStyle.Bold, "Khmer UI"), ForeColor = Theme.Sand, AutoSize = true, Margin = new Padding(0) });
            brand.Controls.Add(new Label { Text = "KhmerVoice Manager " + AppVersion + (DevMode ? "  " + L.T("(developer build)") : ""), Font = _quietFont, ForeColor = Theme.Muted, AutoSize = true, Margin = new Padding(4, 0, 0, 0) });
            header.Controls.Add(brand, 0, 0);
            var picker = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Night, Anchor = AnchorStyles.Right, Margin = new Padding(0) };
            var pickLabel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, BackColor = Theme.Night, Margin = new Padding(0, 4, 12, 0) };
            pickLabel.Margin = new Padding(0, 8, 12, 0);
            pickLabel.Controls.Add(new Label { Text = "GTA V", Font = MakeFont("Google Sans Medium", 10.5f, FontStyle.Regular, "Segoe UI Semibold"), ForeColor = Theme.Sand, AutoSize = true, Margin = new Padding(0) });
            Control themeSwitch = BuildThemeSwitch();
            picker.Controls.Add(themeSwitch);
            Control langSwitch = BuildLanguageSwitch();
            picker.Controls.Add(langSwitch);
            picker.Controls.Add(pickLabel);
            Theme.StyleCombo(_games, _quietFont);
            picker.Controls.Add(_games);
            ModernButton browse = MakeButton("Browse…", "រក", (s, e) => BrowseGame(), ButtonKind.Secondary, false);
            _gameButtons.Add(browse);
            browse.Margin = new Padding(0);
            picker.Controls.Add(browse);
            header.Controls.Add(picker, 2, 0);
            // the game picker gives way in a narrow window, so it never runs into the app's name
            header.Resize += (s, e) =>
            {
                int room = header.ClientSize.Width - header.Padding.Horizontal - brand.PreferredSize.Width - themeSwitch.PreferredSize.Width - themeSwitch.Margin.Horizontal
                           - langSwitch.PreferredSize.Width - pickLabel.PreferredSize.Width - browse.PreferredSize.Width - 72;
                _games.Width = Math.Max(160, Math.Min(450, room));
            };
            _games.SelectedIndexChanged += (s, e) => RefreshAll();

            // sidebar: the pages, and a reminder that mods are for Story Mode
            var sidebar = new Panel { Dock = DockStyle.Left, Width = 212, BackColor = Theme.Panel, Padding = new Padding(0, 16, 0, 16) };
            _nav = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Panel, Margin = new Padding(0) };
            var note = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = Theme.Panel, Padding = new Padding(24, 0, 12, 0) };
            note.Controls.Add(BuildUpdateBox());   // the version, and "Check for updates" / "Update now"
            note.Controls.Add(Text1(L.Pick("Story Mode only", "សម្រាប់ Story Mode តែប៉ុណ្ណោះ"), _quietFont, Theme.Muted, 176));
            sidebar.Controls.Add(_nav);
            sidebar.Controls.Add(note);

            // pages, with the activity log under them
            var right = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Night };
            _content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Night, Padding = new Padding(32, 24, 32, 8) };
            right.Controls.Add(_content);
            right.Controls.Add(BuildLogPanel());
            right.Resize += (s, e) => { if (_logBox.Visible) SetLogOpen(true); };

            Control statusPage = BuildStatusPage(), settingsPage = BuildSettingsPage(), modesPage = BuildModesPage();   // modes use the settings' switches
            AddPage("Status", "ស្ថានភាព", statusPage);
            AddPage("Game modes", "របៀបលេង", modesPage);
            AddPage("Settings", "ការកំណត់", settingsPage);
            AddPage("Cars", "ឡាន", BuildCarsPage());
            AddPage("Voices", "សំឡេង", BuildVoicesPage());
            AddPage("GTA Online", "លេងអនឡាញ", BuildOnlinePage());

            Controls.Add(right);      // WinForms docks the last-added control first: header, rule, sidebar, then the rest
            Controls.Add(sidebar);
            Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Theme.Line });
            Controls.Add(header);
            ShowPage(_pages[0].Item2);

            Shown += (s, e) => { FindGames(); RefreshAll(); ActiveControl = _bannerMain; };
            // when GTA V closes, KhmerVoice.ini can be written again: the status and the cars' Spawn menu entries catch up
            _gameWatch = new Timer { Interval = 4000 };
            _gameWatch.Tick += (s, e) =>
            {
                if ((_task != null && !_task.HasExited) || _carBusy) return;   // keep the news for when the work is done
                bool running = GameRunning();
                if (_gameWasRunning && !running) { RefreshStatus(); RefreshCars(); }
                _gameWasRunning = running;
            };
            Shown += (s, e) => { _gameWasRunning = GameRunning(); _gameWatch.Start(); };
            Shown += (s, e) =>
            {
                if (Program.Preview) return;
                if (Environment.GetCommandLineArgs().Contains("--updated")) Log(string.Format(L.T("Updated to KhmerVoice Manager {0}. Press Install on the Status page to put the new mod into the game."), AppVersion));
                if (!DevMode) Task.Run(() => Updater.CleanUpOld(AppFolder));
                if (!_updateChecked && ManagerSetting("UpdateCheck") != "0") CheckForUpdates(false);   // once per run, quietly
            };
            FormClosed += (s, e) => _gameWatch.Dispose();
            FormClosing += (s, e) => { if (_task != null && !_task.HasExited && MessageBox.Show(this, L.T("A task is still running. Stop it and close?"), Text, MessageBoxButtons.YesNo) == DialogResult.No) e.Cancel = true; else KillTask(); };
        }

        // ---------------------------------------------------------------- fonts (bundled, OFL - see fonts\OFL-*.txt)

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern int AddFontResourceEx(string name, uint flags, IntPtr reserved);
        private const uint FR_PRIVATE = 0x10;

        private static readonly PrivateFontCollection BundledFonts = new PrivateFontCollection();
        private static bool _fontsLoaded;
        private Font _khmerFont;

        private static string FontsDir { get { return DevMode ? Path.Combine(AppFolder, "manager", "fonts") : Path.Combine(AppFolder, "fonts"); } }

        /// <summary>Loads the bundled .ttf files for this app only (nothing is installed in Windows).</summary>
        internal static void LoadFonts()
        {
            if (_fontsLoaded) return;
            _fontsLoaded = true;
            if (!Directory.Exists(FontsDir)) return;
            foreach (string f in Directory.GetFiles(FontsDir, "*.ttf"))
            {
                try
                {
                    AddFontResourceEx(f, FR_PRIVATE, IntPtr.Zero);   // for GDI text drawing (labels, buttons)
                    BundledFonts.AddFontFile(f);                     // for creating Font objects
                }
                catch { }
            }
        }

        /// <summary>A font for the app's language: the given Google Sans style in English, Kantumruy Pro (a touch smaller,
        /// Khmer letters are tall) in Khmer.</summary>
        private static Font UiFont(string latinFamily, float size)
        {
            return L.Km ? MakeFont("Kantumruy Pro", size * 0.94f, FontStyle.Regular, "Khmer UI")
                        : MakeFont(latinFamily, size, FontStyle.Regular, latinFamily.EndsWith("Medium") ? "Segoe UI Semibold" : "Segoe UI");
        }

        /// <summary>A bundled font, else an installed fallback, else the Windows default.</summary>
        private static Font MakeFont(string family, float size, FontStyle style, string fallback)
        {
            try
            {
                FontFamily ff = BundledFonts.Families.FirstOrDefault(x => x.Name.Equals(family, StringComparison.OrdinalIgnoreCase));
                if (ff != null)
                {
                    if (!ff.IsStyleAvailable(style)) style = FontStyle.Regular;
                    if (ff.IsStyleAvailable(style)) return new Font(ff, size, style);
                }
            }
            catch { }
            using (var t = new Font(fallback, size))
                if (t.Name.Equals(fallback, StringComparison.OrdinalIgnoreCase)) return new Font(fallback, size, style);
            return new Font(SystemFonts.MessageBoxFont.FontFamily, size, style);
        }

        private GameInstall Game { get { return _games.SelectedItem as GameInstall; } }

        /// <summary>The game to select when this window was made by a language switch (it may be one picked with Browse…).</summary>
        private GameInstall _preferredGame;

        /// <summary>Controls that change the chosen game (locked while a car is being installed).</summary>
        private readonly List<Control> _gameButtons = new List<Control>();

        private Timer _gameWatch;
        private bool _gameWasRunning;

        /// <summary>"Dark | Light" in the header: the current look is the highlighted one.</summary>
        private Control BuildThemeSwitch()
        {
            var box = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Night, Margin = new Padding(0, 4, 12, 0) };
            Font f = L.Km ? _khmerFont : MakeFont("Google Sans Medium", 10f, FontStyle.Regular, "Segoe UI Semibold");
            var dark = new ModernButton { Text = L.T("Dark"), Font = f, Kind = Theme.Light ? ButtonKind.Quiet : ButtonKind.Secondary, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 0, 4, 0) };
            var light = new ModernButton { Text = L.T("Light"), Font = f, Kind = Theme.Light ? ButtonKind.Secondary : ButtonKind.Quiet, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0) };
            dark.Click += (s, e) => SwitchTheme(false);
            light.Click += (s, e) => SwitchTheme(true);
            Size size = new Size(Math.Max(dark.PreferredSize.Width, light.PreferredSize.Width), Math.Max(dark.PreferredSize.Height, light.PreferredSize.Height));
            foreach (ModernButton b in new[] { dark, light }) { b.AutoSize = false; b.Size = size; }
            box.Controls.Add(dark);
            box.Controls.Add(light);
            return box;
        }

        /// <summary>Saves the choice and rebuilds the window in that look (the colours are set before a window is built).</summary>
        private void SwitchTheme(bool light)
        {
            if (light == Theme.Light) return;
            if (Busy()) { Log(L.T("Wait for the running task to finish, then switch the look.")); return; }
            SaveManagerSetting("Theme", light ? "light" : "dark");
            Theme.Apply(light);
            Rebuild();
        }

        private bool Busy() { return (_task != null && !_task.HasExited) || _carBusy || _carPending != null; }

        /// <summary>"ខ្មែរ | English" in the header: the current language is the highlighted one.</summary>
        private Control BuildLanguageSwitch()
        {
            var box = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Night, Margin = new Padding(0, 4, 22, 0) };
            Font latin = MakeFont("Google Sans Medium", 10f, FontStyle.Regular, "Segoe UI Semibold");
            var km = new ModernButton { Text = "ខ្មែរ", Font = _khmerFont, Kind = L.Km ? ButtonKind.Secondary : ButtonKind.Quiet, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 0, 4, 0) };
            var en = new ModernButton { Text = "English", Font = latin, Kind = L.Km ? ButtonKind.Quiet : ButtonKind.Secondary, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0) };
            km.Click += (s, e) => SwitchLanguage(true);
            en.Click += (s, e) => SwitchLanguage(false);
            // both the same size, so the highlighted one and the plain one line up
            Size size = new Size(Math.Max(km.PreferredSize.Width, en.PreferredSize.Width), Math.Max(km.PreferredSize.Height, en.PreferredSize.Height));
            foreach (ModernButton b in new[] { km, en }) { b.AutoSize = false; b.Size = size; }
            box.Controls.Add(km);
            box.Controls.Add(en);
            return box;
        }

        /// <summary>Saves the choice and rebuilds the window in that language: same size and place, same page, same game.</summary>
        private void SwitchLanguage(bool km)
        {
            if (km == L.Km) return;
            if (Busy())
            {
                Log(km ? "សូមរង់ចាំការងារដែលកំពុងដំណើរការឲ្យចប់សិន ទើបប្ដូរភាសា។" : "Wait for the running task to finish, then switch the language.");
                return;
            }
            SaveManagerSetting("Language", km ? "km" : "en");
            L.Km = km;
            Rebuild();
        }

        /// <summary>A new window in the current language and look: same size and place, same page, same game.</summary>
        private void Rebuild()
        {
            int page = Math.Max(0, _pages.FindIndex(p => p.Item2.Visible));
            var next = new MainForm { _preferredGame = Game };
            next.StartPosition = FormStartPosition.Manual;
            next.Bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            if (WindowState == FormWindowState.Maximized) next.WindowState = FormWindowState.Maximized;
            next.ShowPage(next._pages[Math.Min(page, next._pages.Count - 1)].Item2);
            // settings changed but not saved yet, and a pasted car link, carry over (after the new window has read the file)
            List<object> values = _fields.Select(EditorValue).ToList();
            string link = _carLink != null ? _carLink.Text : "";
            next.Shown += (s, e) =>
            {
                for (int i = 0; i < values.Count && i < next._fields.Count; i++) next.SetEditorValue(next._fields[i], values[i]);
                if (next._carLink != null) next._carLink.Text = link;
            };
            if (Program.Context != null) Program.Context.MainForm = next;
            next.Show();
            Close();
        }

        private static object EditorValue(Field f)
        {
            if (f.Editor == null) return null;
            if (f.Kind == "bool") return ((CheckBox)f.Editor).Checked;
            if (f.Kind == "int") return ((NumericUpDown)f.Editor).Value;
            return ((ComboBox)f.Editor).SelectedItem;
        }

        private void SetEditorValue(Field f, object v)
        {
            if (f.Editor == null || v == null) return;
            if (f.Kind == "bool") ((CheckBox)f.Editor).Checked = (bool)v;
            else if (f.Kind == "int") { var n = (NumericUpDown)f.Editor; n.Value = Math.Max(n.Minimum, Math.Min(n.Maximum, (decimal)v)); }
            else { var cb = (ComboBox)f.Editor; int i = cb.Items.IndexOf(v); if (i < 0) i = cb.Items.Add(v); cb.SelectedIndex = i; }
        }

        /// <summary>Saves one PNG per page: <prefix>-1.png, -2.png ... (preview mode only).</summary>
        internal void SaveScreenshots(string prefix)
        {
            for (int i = 0; i < _pages.Count; i++)
            {
                ShowPage(_pages[i].Item2);
                Application.DoEvents();
                using (var bmp = new Bitmap(Width, Height))
                {
                    if (Location.X >= 0)
                    {
                        Refresh();
                        System.Threading.Thread.Sleep(250);
                        using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(Location, Point.Empty, Size);
                    }
                    else DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                    bmp.Save(prefix + "-" + (i + 1) + ".png", System.Drawing.Imaging.ImageFormat.Png);
                }
            }
        }

        private ModernButton MakeButton(string en, string km, EventHandler click, ButtonKind kind = ButtonKind.Secondary, bool busy = true)
        {
            var b = new ModernButton
            {
                Text = L.Pick(en, km), SubText = "", Kind = kind, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Font = kind == ButtonKind.Quiet ? _quietFont : _strongFont,
            };
            b.Click += click;
            if (busy) _busyButtons.Add(b);
            return b;
        }

        private static string KhmerDigits(int n)
        {
            var sb = new StringBuilder();
            foreach (char c in n.ToString()) sb.Append(c >= '0' && c <= '9' ? (char)('\u17E0' + (c - '0')) : c);
            return sb.ToString();
        }

        /// <summary>A line of text; with a maximum width it wraps (as a Para, for even line spacing).</summary>
        private static Control Text1(string text, Font font, Color colour, int maxWidth = 0, Padding? margin = null)
        {
            return new Para { Text = text, Font = font, ForeColor = colour, MaximumSize = new Size(maxWidth, 0), AutoSize = true, Margin = margin ?? new Padding(0) };
        }

        private static FlowLayoutPanel Stack(Color back, Padding margin, params Control[] items)
        {
            var p = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = back, Margin = margin };
            p.Controls.AddRange(items);
            return p;
        }

        // ---------------------------------------------------------------- pages

        private Panel NewPage(string en, string km, string lead, out Panel body, string leadKm = null)
        {
            var page = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Night, Visible = false };
            var head = Stack(Theme.Night, new Padding(0), Text1(L.Pick(en, km), _titleFont, Theme.Sand));
            head.Dock = DockStyle.Top;
            head.Padding = new Padding(0, 0, 0, 16);
            var leads = new List<Control>();
            if (lead != null) leads.Add(Text1(L.Pick(lead, leadKm), _font, Theme.Muted, 720, new Padding(1, 4, 0, 0)));
            foreach (Control l in leads) head.Controls.Add(l);
            page.Resize += (s, e) => { foreach (Control l in leads) l.MaximumSize = new Size(Math.Max(260, Math.Min(720, page.ClientSize.Width - 8)), 0); };
            body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Night };
            page.Controls.Add(body);
            page.Controls.Add(head);
            return page;
        }

        private void AddPage(string en, string km, Control page)
        {
            var nav = new NavItem { Text = L.Pick(en, km), Font = _strongFont, Width = 212, Height = 50, Margin = new Padding(0, 0, 0, 2) };
            nav.Click += (s, e) => ShowPage(page);
            _nav.Controls.Add(nav);
            _content.Controls.Add(page);
            _pages.Add(Tuple.Create(nav, page));
        }

        private void ShowPage(Control page)
        {
            foreach (var p in _pages)
            {
                p.Item1.Selected = p.Item2 == page;
                p.Item2.Visible = p.Item2 == page;
            }
        }

        private Panel BuildLogPanel()
        {
            var panel = new Panel { Dock = DockStyle.Bottom, Height = LogClosed, BackColor = Theme.Night, Padding = new Padding(32, 4, 32, 18) };
            _logPanel = panel;
            var head = new TableLayoutPanel { Dock = DockStyle.Top, Height = 36, ColumnCount = 2, RowCount = 1, BackColor = Theme.Night };
            head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var title = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Night, Anchor = AnchorStyles.Left, Margin = new Padding(0) };
            title.Controls.Add(Text1(L.Pick("Activity", "សកម្មភាព"), _strongFont, Theme.Sand));
            head.Controls.Add(title, 0, 0);
            _logBox = new Card { Dock = DockStyle.Fill, Fill = Theme.Panel, Radius = 10, Padding = new Padding(14, 10, 4, 10), Visible = false };
            _logBox.Controls.Add(_log);
            Theme.DarkNative(_log);
            Theme.NoAutoFont(_log);
            _logToggle = MakeButton("Show", "បង្ហាញ", (s, e) => SetLogOpen(!_logBox.Visible), ButtonKind.Quiet, false);
            _logToggle.Anchor = AnchorStyles.Right;
            _logToggle.Margin = new Padding(0);
            head.Controls.Add(_logToggle, 1, 0);
            panel.Controls.Add(_logBox);
            panel.Controls.Add(head);
            return panel;
        }

        private const int LogOpen = 200, LogClosed = 52;

        /// <summary>The open log takes at most a quarter of the window's height, so the page above keeps its room.</summary>
        private void SetLogOpen(bool open)
        {
            _logBox.Visible = open;
            int room = _logPanel.Parent != null ? _logPanel.Parent.ClientSize.Height : 800;
            _logPanel.Height = open ? Math.Max(LogClosed + 70, Math.Min(LogOpen, room / 4)) : LogClosed;
            _logToggle.Text = open ? L.Pick("Hide", "លាក់") : L.Pick("Show", "បង្ហាញ");
        }

        private Control BuildStatusPage()
        {
            Panel body;
            Panel page = NewPage("Status", "ស្ថានភាព", null, out body);

            // the banner says what to do next; its main button is that action
            _banner = new Card { Height = 140, Fill = Theme.Raised, Radius = 14, Stripe = Theme.Good, Padding = new Padding(30, 16, 22, 16), Margin = new Padding(0) };
            var bt = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Theme.Raised };
            bt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bt.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bt.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _bannerTitle = Text1("", UiFont("Google Sans Medium", 15f), Theme.Sand);
            _bannerKhmer = Text1("", _khmerFont, Theme.Muted, 0, new Padding(1, 0, 0, 2));
            _bannerKhmer.Visible = false;   // the title is in the app's language; this second line is no longer used
            _bannerDetail = Text1("", _font, Theme.Sand, 460, new Padding(1, 2, 0, 0));
            _bannerWords = Stack(Theme.Raised, new Padding(0), _bannerTitle, _bannerKhmer, _bannerDetail);
            _bannerWords.Anchor = AnchorStyles.Left;
            bt.Controls.Add(_bannerWords, 0, 0);
            _bannerActs = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Raised, Anchor = AnchorStyles.Right, Margin = new Padding(0) };
            _bannerSecond = MakeButton("", "", (s, e) => { if (_bannerSecondAction != null) _bannerSecondAction(); });
            _bannerMain = MakeButton("", "", (s, e) => { if (_bannerMainAction != null) _bannerMainAction(); }, ButtonKind.Primary);
            _bannerSecond.Margin = new Padding(0, 0, 10, 0);
            _bannerMain.Margin = new Padding(0);
            _bannerActs.Controls.Add(_bannerSecond);
            _bannerActs.Controls.Add(_bannerMain);
            bt.Controls.Add(_bannerActs, 1, 0);
            _banner.Controls.Add(bt);

            // the checklist: one row per thing the mod needs
            var list = new Card { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Fill = Theme.Panel, Radius = 12, Padding = new Padding(22, 6, 22, 6), Margin = new Padding(0, 16, 0, 0) };
            _checklist = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, BackColor = Theme.Panel };
            _checklist.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 26));
            _checklist.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 236));
            _checklist.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _checklist.CellPaint += (s, e) =>
            {
                if (e.Row > 0) using (var p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, e.CellBounds.Left, e.CellBounds.Top, e.CellBounds.Right, e.CellBounds.Top);
            };
            list.Controls.Add(_checklist);

            var tools = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = Theme.Night, Padding = new Padding(0, 10, 0, 0), Margin = new Padding(0) };
            tools.Controls.Add(MakeButton("Install Script Hook V from zip…", "ដំឡើង Script Hook V", (s, e) => InstallScriptHookV(), ButtonKind.Quiet));
            tools.Controls.Add(MakeButton("Script Hook V website", "", (s, e) => OpenUrl("http://www.dev-c.com/gtav/scripthookv/"), ButtonKind.Quiet, false));
            tools.Controls.Add(MakeButton("Open game folder", "", (s, e) => { if (Game != null) OpenFolder(Game.Folder); }, ButtonKind.Quiet, false));
            tools.Controls.Add(MakeButton("Open error log", "", (s, e) => OpenModLog(), ButtonKind.Quiet, false));
            tools.Controls.Add(MakeButton("Check again", "ពិនិត្យឡើងវិញ", (s, e) => RefreshAll(), ButtonKind.Quiet, false));
            if (DevMode) tools.Controls.Add(MakeButton("Rebuild mod", "", (s, e) => RunTask("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(AppFolder, "build.ps1") + "\"", AppFolder), ButtonKind.Quiet));

            var column = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = Theme.Night, Location = new Point(0, 0), Margin = new Padding(0) };
            column.Controls.AddRange(new Control[] { _banner, list, tools });
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Night };
            Theme.DarkNative(scroll);
            scroll.Controls.Add(column);
            scroll.Resize += (s, e) =>
            {
                int w = Math.Max(420, scroll.ClientSize.Width - 2);
                _banner.Width = w;
                list.MinimumSize = new Size(w, 0); list.MaximumSize = new Size(w, 0);
                tools.MaximumSize = new Size(w, 0);
                FitStatus();
            };
            body.Controls.Add(scroll);
            return page;
        }

        /// <summary>Text widths that follow the window size (labels only wrap at a maximum width).</summary>
        private void FitStatus()
        {
            if (_checklist == null || _banner == null) return;
            int w = Math.Max(240, _checklist.Width - 26 - 236 - 10);
            foreach (Control c in _checklist.Controls) if ("detail".Equals(c.Tag)) c.MaximumSize = new Size(w, 0);
            int col = Math.Max(160, _banner.ClientSize.Width - _banner.Padding.Horizontal - _bannerActs.PreferredSize.Width - 16);
            foreach (Control t in new[] { _bannerTitle, _bannerKhmer, _bannerDetail }) t.MaximumSize = new Size(col, 0);
            int need = Math.Max(_bannerWords.PreferredSize.Height, _bannerActs.PreferredSize.Height) + _banner.Padding.Vertical + 8;
            if (_banner.Height != Math.Max(128, need)) _banner.Height = Math.Max(128, need);
        }

        private Control BuildSettingsPage()
        {
            Panel body;
            Panel page = NewPage("Settings", "ការកំណត់", "Saved into KhmerVoice.ini in the game's scripts folder.", out body);
            string[] keys = { "NumPad0", "NumPad1", "NumPad2", "NumPad3", "NumPad4", "NumPad5", "NumPad6", "NumPad7", "NumPad8", "NumPad9",
                              "Multiply", "Divide", "Add", "Subtract", "Decimal", "T", "Y", "U", "J", "K", "L", "F9", "F12", "Home", "End", "PageUp", "PageDown" };
            Add("General", "Enabled", "Mod voices on", "បើកសំឡេងម៉ូដ", "bool");
            Add("General", "NpcVoices", "NPCs speak Khmer", "អ្នកដើរផ្លូវនិយាយខ្មែរ", "bool");
            Add("General", "MuteOriginalVoices", "Mute NPCs' English voices", "បិទសំឡេងអង់គ្លេស", "bool");
            Add("General", "LipSync", "Lip movement", "ចលនាមាត់", "bool");
            Add("General", "Subtitles", "Subtitles", "អក្សររត់", "choice", new[] { "both", "roman", "english", "off" });
            Add("General", "Volume", "Volume (0-1000)", "កម្រិតសំឡេង", "int", null, 0, 1000);
            Add("General", "HearDistance", "How far away you hear people (metres)", "ចម្ងាយដែលអ្នកឮមនុស្សនិយាយ (ម៉ែត្រ)", "int", null, 5, 100);
            Add("Ambient", "Radius", "People chat on their own within (metres)", "មនុស្សជជែកគ្នាក្នុងចម្ងាយ (ម៉ែត្រ)", "int", null, 5, 60);
            Add("Ambient", "IntervalMs", "How often they chat (milliseconds)", "ជជែកញឹកញាប់ប៉ុណ្ណា (មីលីវិនាទី)", "int", null, 2000, 60000);
            Add("Ambient", "ChancePercent", "Chance they chat (%)", "ឱកាសជជែក (%)", "int", null, 0, 100);
            Add("Controls", "TalkKey", "Talk to NPC key", "គ្រាប់ចុចនិយាយ", "key", keys);
            Add("Controls", "ToggleKey", "Voices on / off key", "គ្រាប់ចុចបិទ / បើកសំឡេង", "key", keys);
            Add("Menu", "MenuKey", "Cheat menu key", "គ្រាប់ចុចម៉ឺនុយ", "key", keys);
            Add("Emergency", "Enabled", "Police mode", "របៀបប៉ូលីស", "bool");
            Add("Emergency", "AutoDispatch", "Police/ambulance come by themselves", "មកដោយស្វ័យប្រវត្តិ", "bool");
            Add("Emergency", "AutoChancePercent", "Chance they come by themselves (%)", "ឱកាសមកដោយខ្លួនឯង (%)", "int", null, 0, 100);
            Add("Emergency", "CooldownSeconds", "Seconds before units come by themselves again", "វិនាទីមុនពេលមកដោយខ្លួនឯងម្ដងទៀត", "int", null, 5, 600);
            Add("Emergency", "PoliceKey", "Call police key (117)", "ហៅប៉ូលីស", "key", keys);
            Add("Emergency", "AmbulanceKey", "Call ambulance key (119)", "ហៅឡានពេទ្យ", "key", keys);
            Add("Emergency", "FireKey", "Call fire brigade key (118)", "ហៅពន្លត់អគ្គិភ័យ", "key", keys);
            Add("Emergency", "MaxUnits", "Max units at once", "ចំនួនឡានច្រើនបំផុត", "int", null, 1, 5);
            Add("Emergency", "Patrols", "Police patrols drive around", "ល្បាតប៉ូលីស", "bool");
            Add("Emergency", "PatrolCount", "Patrol cars (0-4)", "ចំនួនឡានល្បាត", "int", null, 0, 4);
            Add("Emergency", "DutyUniform", "Police duty: wear a police uniform", "ចូលវេនប៉ូលីស៖ ពាក់ឯកសណ្ឋានប៉ូលីស", "bool");
            Add("Emergency", "DutyPayPerArrest", "Police duty: pay per arrest ($)", "ចូលវេនប៉ូលីស៖ ប្រាក់ក្នុងការចាប់ម្ដង ($)", "int", null, 0, 100000);
            Add("Emergency", "DutyCalloutSeconds", "Police duty: seconds between callouts", "ចូលវេនប៉ូលីស៖ វិនាទីរវាងការហៅ", "int", null, 20, 900);
            Add("Emergency", "DutyBookingBonus", "Police duty: bonus for booking a suspect at a station ($)", "ចូលវេនប៉ូលីស៖ ប្រាក់បន្ថែមពេលនាំជនល្មើសទៅប៉ុស្តិ៍ ($)", "int", null, 0, 100000);
            Add("Emergency", "DutyTowPay", "Police duty: pay per car towed to the impound ($)", "ចូលវេនប៉ូលីស៖ ប្រាក់ក្នុងការស្ទូចឡានម្ដង ($)", "int", null, 0, 100000);
            Add("Emergency", "DutyFine", "Police duty: checkpoint fine ($)", "ចូលវេនប៉ូលីស៖ ប្រាក់ពិន័យនៅប៉ុស្តិ៍ត្រួតពិនិត្យ ($)", "int", null, 0, 100000);
            Add("Emergency", "PoliceVehicle", "Police car (jetour = Jetour T2, police4 = Charger, game = game's own)", "ឡានប៉ូលីស", "choice",
                new[] { "jetour", "police4", "jetour,police4", "game" });
            Add("Emergency", "PoliceMenuKey", "Police menu key (on duty)", "គ្រាប់ចុចម៉ឺនុយប៉ូលីស (ពេលចូលវេន)", "key", keys);
            Add("Emergency", "DutyPartner", "Police duty: a partner officer rides with you", "ចូលវេនប៉ូលីស៖ មានដៃគូប៉ូលីសជិះជាមួយ", "bool");
            Add("Emergency", "PartnerDrives", "Police duty: the partner drives, you ride", "ចូលវេនប៉ូលីស៖ ដៃគូបើកឡាន អ្នកជិះ", "bool");
            Add("Emergency", "DutyTeam", "Police duty: a police team (2 officers, own car) stays with you", "ចូលវេនប៉ូលីស៖ ក្រុមប៉ូលីស (២នាក់ ឡានផ្ទាល់ខ្លួន) នៅជាមួយអ្នក", "bool");
            Add("Emergency", "TeamTransports", "Police duty: the team takes prisoners to the station", "ចូលវេនប៉ូលីស៖ ក្រុមដឹកជនសង្ស័យទៅប៉ុស្តិ៍", "bool");
            Add("Emergency", "BigCallouts", "Police duty: big callouts (gangs, robbery crews, murders)", "ចូលវេនប៉ូលីស៖ ករណីធំៗ (ក្រុមក្មេងទំនើង ចោរប្លន់ ឃាតកម្ម)", "bool");
            Add("Emergency", "PolicePlate", "Police car plates", "ផ្លាកលេខឡានប៉ូលីស", "choice", new[] { "KHPOLICE", "PP", "KK", "CAMBODIA", "game" });
            Add("Thief", "BossJobs", "Thief mode: the boss phones with jobs", "របៀបចោរ៖ មេក្លោងទូរស័ព្ទប្រាប់ការងារ", "bool");
            Add("Thief", "JobSeconds", "Thief mode: seconds between the boss's jobs", "របៀបចោរ៖ វិនាទីរវាងការងារ", "int", null, 30, 900);
            Add("Thief", "FreeRobbery", "Thief mode: steal anywhere (E behind people, G at ATMs)", "របៀបចោរ៖ លួចគ្រប់ទីកន្លែង (E ពីក្រោយមនុស្ស G នៅ ATM)", "bool");
            Add("Thief", "Wanted", "Thief mode: crimes bring the police", "របៀបចោរ៖ ប៉ូលីសតាមចាប់", "bool");
            Add("Thief", "PayPercent", "Thief mode: loot (%)", "របៀបចោរ៖ ប្រាក់លួចបាន (%)", "int", null, 10, 500);
            Add("Thief", "ThiefMenuKey", "Thief menu key", "គ្រាប់ចុចម៉ឺនុយចោរ", "key", keys);
            Add("Heist", "Enabled", "Heists planned at the hideout", "ការប្លន់ធំដែលរៀបចំនៅកន្លែងលាក់ខ្លួន", "bool");
            Add("Heist", "BossCut", "Heists: the boss's cut (%)", "ការប្លន់ធំ៖ ចំណែករបស់មេក្លោង (%)", "int", null, 0, 50);
            Add("Heist", "CooldownMinutes", "Heists: minutes before the next heist", "ការប្លន់ធំ៖ នាទីមុនការប្លន់បន្ទាប់", "int", null, 0, 240);
            Add("Missions", "SkipOnFirstFail", "Story missions: offer Skip on the first fail", "បេសកកម្មរឿង៖ អាចរំលងតាំងពីចាញ់លើកទីមួយ", "bool");
            Add("Phone", "EmergencyNumbers", "Phone: dial 117 / 119 / 118 for a Khmer operator", "ទូរស័ព្ទ៖ ហៅលេខ ១១៧ / ១១៩ / ១១៨ ជាភាសាខ្មែរ", "bool");
            Add("Phone", "ContactsKhmer", "Phone: contacts answer in Khmer", "ទូរស័ព្ទ៖ មិត្តភក្តិឆ្លើយជាភាសាខ្មែរ", "bool");
            Add("Phone", "PlayerTalks", "Phone: your character talks Khmer", "ទូរស័ព្ទ៖ តួអង្គរបស់អ្នកនិយាយខ្មែរ", "bool");
            Add("Phone", "StoryCallsKhmer", "Phone: story calls in Khmer (live voice)", "ទូរស័ព្ទ៖ ការហៅក្នុងរឿងជាភាសាខ្មែរ", "bool");
            Add("LiveTranslate", "Enabled", "Live Khmer subtitles (needs translator)", "បកប្រែផ្ទាល់", "bool");
            Add("LiveTranslate", "Voice", "Live voice", "សំឡេងបកប្រែ", "choice", new[] { "mms", "edge" });
            Add("LiveTranslate", "SpeakObjectives", "Also read mission objectives", "អានគោលដៅបេសកកម្មផងដែរ", "bool");
            Add("General", "KhmerText", "Khmer-script subtitles (Khmer letters on screen)", "បង្ហាញអក្សរខ្មែរលើអេក្រង់", "bool");
            Add("Player", "PlayerSpeaks", "Your character speaks Khmer", "តួអង្គរបស់អ្នកនិយាយ", "bool");
            Add("Player", "PlayerVoice", "Your character's voice", "សំឡេងតួអង្គរបស់អ្នក", "choice", new[] { "male_a", "male_b", "male_c", "female_a", "female_b", "female_c" });
            Add("Player", "Seatbelt", "Seatbelt when driving (stay in the car in a crash)", "ពាក់ខ្សែក្រវ៉ាត់ពេលបើកឡាន", "bool");
            Add("Player", "Speedometer", "Digital speedometer when driving", "បង្ហាញល្បឿនពេលបើកឡាន", "bool");
            Add("Player", "SpeedUnit", "Speed unit (kmh = km/h, mph)", "ឯកតាល្បឿន", "choice", new[] { "kmh", "mph" });

            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Night };
            Theme.DarkNative(scroll);
            var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = Theme.Night, Location = new Point(0, 0), Margin = new Padding(0) };
            scroll.Controls.Add(stack);
            var cards = new List<Card>();
            var labels = new List<Control>();
            Font groupFont = UiFont("Google Sans Medium", 12.5f);
            int rowHeight = Math.Max(54, (int)Math.Ceiling(_font.GetHeight() + 30));
            foreach (var grp in _fields.GroupBy(f => f.Group))
            {
                var card = new Card { Fill = Theme.Panel, Radius = 12, Padding = new Padding(22, 14, 22, 8), Margin = new Padding(0, 0, 0, 16), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
                var grid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, BackColor = Theme.Panel };
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                var heading = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Panel, Margin = new Padding(0, 0, 0, 6) };
                heading.Controls.Add(Text1(L.Pick(grp.Key, GroupKhmer(grp.Key)), groupFont, Theme.Sand));
                grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                grid.Controls.Add(heading, 0, 0);
                grid.SetColumnSpan(heading, 2);
                int r = 1;
                foreach (Field f in grp)
                {
                    grid.RowStyles.Add(new RowStyle(SizeType.Absolute, rowHeight));
                    Control en1 = Text1(L.Pick(f.En, f.Km), _font, Theme.Sand, 520);
                    labels.Add(en1);
                    var label = Stack(Theme.Panel, new Padding(0), en1);
                    label.Anchor = AnchorStyles.Left;
                    grid.Controls.Add(label, 0, r);
                    Control c;
                    if (f.Kind == "bool") c = new ToggleSwitch();
                    else if (f.Kind == "int")
                    {
                        var nud = new NumericUpDown { Minimum = f.Min, Maximum = f.Max, Width = 74, Font = _quietFont, BackColor = Theme.Raised, ForeColor = Theme.Sand, BorderStyle = BorderStyle.None, TextAlign = HorizontalAlignment.Center };
                        nud.Controls[0].Visible = false;   // the spin arrows can't be themed; the − / + buttons replace them
                        c = nud;
                    }
                    else
                    {
                        var cb = new DarkCombo { DropDownStyle = ComboBoxStyle.DropDownList, Width = 210 };
                        Theme.StyleCombo(cb, _quietFont);
                        cb.Items.AddRange(f.Choices);
                        c = cb;
                    }
                    c.Anchor = AnchorStyles.Right;
                    // Scrolling the page must not change a setting: over a closed dropdown or a number box the wheel
                    // scrolls the page instead (it changes the value only when the dropdown list is open).
                    if (c is ComboBox || c is NumericUpDown)
                        c.MouseWheel += (s, e) =>
                        {
                            var cb = s as ComboBox;
                            if (cb != null && cb.DroppedDown) return;
                            var hm = e as HandledMouseEventArgs;
                            if (hm != null) hm.Handled = true;
                            for (Control p = ((Control)s).Parent; p != null; p = p.Parent)
                            {
                                var sc = p as ScrollableControl;
                                if (sc != null && sc.AutoScroll)
                                {
                                    sc.AutoScrollPosition = new Point(-sc.AutoScrollPosition.X, -sc.AutoScrollPosition.Y - e.Delta);
                                    break;
                                }
                            }
                        };
                    f.Editor = c;
                    Control host = c;
                    var num = c as NumericUpDown;
                    if (num != null)
                    {
                        int step = num.Maximum <= 100 ? 1 : num.Maximum <= 900 ? 10 : num.Maximum <= 1000 ? 50 : 500;
                        var minus = MakeButton("−", "", (s, e) => num.Value = Math.Max(num.Minimum, num.Value - step), ButtonKind.Secondary, false);
                        var plus = MakeButton("+", "", (s, e) => num.Value = Math.Min(num.Maximum, num.Value + step), ButtonKind.Secondary, false);
                        foreach (ModernButton b in new[] { minus, plus }) { b.AutoSize = false; b.Size = new Size(34, 34); b.Margin = new Padding(0); }
                        int edit = num.Width - SystemInformation.VerticalScrollBarWidth;   // where the hidden spin arrows were
                        var box = new Card { Fill = Theme.Raised, Radius = 8, Size = new Size(edit + 6, 34), Padding = new Padding(0), Margin = new Padding(6, 0, 6, 0) };   // ends where the edit part ends
                        num.Location = new Point(6, (box.Height - num.Height) / 2);
                        box.Controls.Add(num);
                        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Panel, Margin = new Padding(0) };
                        row.Controls.AddRange(new Control[] { minus, box, plus });
                        host = row;
                        host.Anchor = AnchorStyles.Right;
                    }
                    grid.Controls.Add(host, 1, r);
                    r++;
                }
                card.Controls.Add(grid);
                stack.Controls.Add(card);
                cards.Add(card);
            }
            scroll.Resize += (s, e) =>
            {
                int w = Math.Max(400, scroll.ClientSize.Width - 4);
                foreach (Card c in cards) { c.MinimumSize = new Size(w, 0); c.MaximumSize = new Size(w, 0); }
                foreach (Control l in labels) l.MaximumSize = new Size(Math.Max(200, w - 44 - 300), 0);   // room for the editor column
            };

            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, WrapContents = false, BackColor = Theme.Night, Padding = new Padding(0, 12, 0, 0) };
            bar.Controls.Add(MakeButton("Save settings", "រក្សាទុក", (s, e) => SaveSettings(), ButtonKind.Primary, false));
            bar.Controls.Add(MakeButton("Reload from file", "ផ្ទុកឡើងវិញ", (s, e) => LoadSettings(), ButtonKind.Secondary, false));
            bar.Controls.Add(Stack(Theme.Night, new Padding(8, 12, 0, 0),
                Text1(L.Pick("In the game, press Insert to reload scripts after saving.", "ចុច Insert ក្នុងហ្គេម ដើម្បីប្រើការកំណត់ថ្មី"), _quietFont, Theme.Muted)));
            body.Controls.Add(scroll);
            body.Controls.Add(bar);
            return page;
        }

        private void Add(string section, string key, string en, string km, string kind, string[] choices = null, int min = 0, int max = 0)
        {
            _fields.Add(new Field { Section = section, Key = key, En = en, Km = km, Kind = kind, Choices = choices, Min = min, Max = max, Group = GroupOf(section, key) });
        }

        private static string GroupOf(string section, string key)
        {
            if (key.EndsWith("Key")) return "Keys";
            switch (section)
            {
                case "General": case "Ambient": return "Voices";
                case "Emergency": return "Police & emergency";
                case "LiveTranslate": return "Live translation";
                case "Player": return "Your character";
                case "Missions": return "Story missions";
                case "Phone": return "Phone";
                case "Thief": case "Heist": return "Thief mode";
                default: return "Other";
            }
        }

        private static string GroupKhmer(string group)
        {
            switch (group)
            {
                case "Voices": return "សំឡេង";
                case "Keys": return "គ្រាប់ចុច";
                case "Police & emergency": return "ប៉ូលីស និងសង្គ្រោះបន្ទាន់";
                case "Live translation": return "បកប្រែផ្ទាល់";
                case "Your character": return "តួអង្គរបស់អ្នក";
                case "Story missions": return "បេសកកម្មរឿង";
                case "Phone": return "ទូរស័ព្ទ";
                case "Thief mode": return "របៀបចោរ";
                default: return "ផ្សេងៗ";
            }
        }

        private Control BuildVoicesPage()
        {
            Panel body;
            Panel page = NewPage("Voices", "សំឡេង", "Each voice is a set of recorded Khmer lines. The game uses a voice once all its core lines are there.", out body);
            _voiceRows = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = Theme.Night, Location = new Point(0, 0), Margin = new Padding(0) };
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Night };
            Theme.DarkNative(scroll);
            scroll.Controls.Add(_voiceRows);
            scroll.Resize += (s, e) =>
            {
                int w = Math.Max(520, scroll.ClientSize.Width - 4);
                foreach (Control c in _voiceRows.Controls)
                {
                    c.Width = w;
                    foreach (Control t in Descendants(c)) if ("vstatus".Equals(t.Tag)) t.MaximumSize = new Size(VoiceStatusWidth(w), 0);
                }
            };
            var tools = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, BackColor = Theme.Night, Padding = new Padding(0, 10, 0, 0) };
            tools.Controls.Add(MakeButton("Check again", "ពិនិត្យឡើងវិញ", (s, e) => RefreshVoices(), ButtonKind.Quiet, false));
            if (DevMode)
            {
                tools.Controls.Add(MakeButton("Fill missing Microsoft clips (dev)", "", (s, e) => RunTask("python", "\"" + Path.Combine(AppFolder, "tools", "generate_voices.py") + "\" --jobs 2", AppFolder), ButtonKind.Quiet));
                tools.Controls.Add(MakeButton("Clone voices - resume (dev, game closed)", "", (s, e) => CloneVoices(), ButtonKind.Quiet));
                tools.Controls.Add(MakeButton("Stop task", "", (s, e) => KillTask(), ButtonKind.Quiet, false));
            }
            body.Controls.Add(scroll);
            body.Controls.Add(tools);
            return page;
        }

        private static int VoiceStatusWidth(int rowWidth) { return Math.Max(80, rowWidth - 44 - 150 - 206 - 112 - 26); }

        private static IEnumerable<Control> Descendants(Control c)
        {
            foreach (Control k in c.Controls)
            {
                yield return k;
                foreach (Control d in Descendants(k)) yield return d;
            }
        }

        private Control BuildOnlinePage()
        {
            Panel body;
            Panel page = NewPage("GTA Online", "លេងអនឡាញ", "Mods are for Story Mode only. Take them out of the game before you play online.", out body,
                                 "ម៉ូដសម្រាប់ Story Mode តែប៉ុណ្ណោះ។ ដកម៉ូដចេញមុនលេង GTA Online។");
            var wraps = new List<Control>();
            var card = new Card { Dock = DockStyle.Top, Fill = Theme.Panel, Radius = 12, Padding = new Padding(26, 20, 26, 18), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            var stack = Stack(Theme.Panel, new Padding(0));
            stack.Dock = DockStyle.Top;
            string[][] steps =
            {
                new[] { "Press Remove mods for GTA Online.", "ចុច \"ដកម៉ូដចេញ\"" },
                new[] { "Turn BattlEye on in the Rockstar Games Launcher: Settings > Grand Theft Auto V > BattlEye.", "បើក BattlEye វិញនៅក្នុង Rockstar Games Launcher" },
                new[] { "Play GTA Online. For Story Mode with mods again, close the game and press Put mods back.", "លេង GTA Online។ ចង់លេង Story Mode ជាមួយម៉ូដវិញ បិទហ្គេម ហើយចុច \"ដាក់ម៉ូដវិញ\"" },
            };
            for (int i = 0; i < steps.Length; i++)
            {
                var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Panel, Margin = new Padding(0, 0, 0, 14) };
                var badge = new Card { Fill = Theme.Raised, Radius = 15, Size = new Size(30, 30), Padding = new Padding(0), Margin = new Padding(0, 2, 14, 0) };
                badge.Controls.Add(new Label { Text = (i + 1).ToString(), Font = _strongFont, ForeColor = Theme.Sand, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.Transparent });
                row.Controls.Add(badge);
                Control en1 = Text1(L.Pick(steps[i][0], steps[i][1]), _font, Theme.Sand, 640);
                wraps.Add(en1);
                row.Controls.Add(Stack(Theme.Panel, new Padding(0), en1));
                stack.Controls.Add(row);
            }
            var acts = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Panel, Margin = new Padding(44, 4, 0, 16) };
            acts.Controls.Add(MakeButton("Remove mods for GTA Online", "ដកម៉ូដចេញ", (s, e) => RemoveMods(), ButtonKind.Primary));
            acts.Controls.Add(MakeButton("Put mods back", "ដាក់ម៉ូដវិញ", (s, e) => RestoreMods(), ButtonKind.Secondary));
            acts.Controls.Add(MakeButton("Start GTA V", "ចាប់ផ្តើមហ្គេម", (s, e) => StartGame(), ButtonKind.Quiet));
            stack.Controls.Add(acts);
            Control desc = Text1(L.T(
                "Remove mods moves Script Hook V, every .asi plugin with its settings, ScriptHookVDotNet, the scripts folder, the mods folder " +
                "with your add-on cars, and the mod logs into a safe backup (%LOCALAPPDATA%\\KhmerVoiceManager). When the game is on another drive, " +
                "the mods folder is set aside next to the game folder instead. It also takes -nobattleye out of args.txt and commandline.txt. " +
                "Put mods back restores everything and never replaces anything newer."), _quietFont, Theme.Muted, 700, new Padding(44, 0, 0, 0));
            stack.Controls.Add(desc);
            card.Controls.Add(stack);
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Night };
            Theme.DarkNative(scroll);
            card.Dock = DockStyle.None;
            card.Location = new Point(0, 0);
            scroll.Controls.Add(card);
            scroll.Resize += (s, e) =>
            {
                int w = Math.Max(480, scroll.ClientSize.Width - 4);
                card.MinimumSize = new Size(w, 0); card.MaximumSize = new Size(w, 0);
                int text = Math.Max(260, w - card.Padding.Horizontal - 48);   // steps and notes wrap to the card
                foreach (Control c in wraps) c.MaximumSize = new Size(text, 0);
                desc.MaximumSize = new Size(text, 0);
                card.PerformLayout();
                scroll.AutoScrollMinSize = new Size(0, card.Height);   // a scrollbar only when the card is taller than the page
            };
            body.Controls.Add(scroll);
            return page;
        }

        // ---------------------------------------------------------------- finding GTA V

        private void FindGames()
        {
            _games.Items.Clear();
            foreach (GameInstall g in FindInstalls()) _games.Items.Add(g);
            if (_preferredGame != null)
            {
                // the window was rebuilt for a language switch: keep the game that was chosen (even one picked with Browse…)
                int at = -1;
                for (int i = 0; i < _games.Items.Count; i++)
                    if (string.Equals(((GameInstall)_games.Items[i]).Folder, _preferredGame.Folder, StringComparison.OrdinalIgnoreCase)) at = i;
                if (at < 0) at = _games.Items.Add(_preferredGame);
                _preferredGame = null;
                _games.SelectedIndex = at;
            }
            else if (_games.Items.Count > 0)
            {
                // prefer Enhanced
                int idx = 0;
                for (int i = 0; i < _games.Items.Count; i++) if (((GameInstall)_games.Items[i]).Enhanced) { idx = i; break; }
                _games.SelectedIndex = idx;
            }
            else Log(L.T("GTA V wasn't found automatically. Use Browse… to pick the folder that has GTA5.exe or GTA5_Enhanced.exe."));
        }

        internal static List<GameInstall> FindInstalls()
        {
            var list = new List<GameInstall>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Action<string, string> add = (folder, source) =>
            {
                try
                {
                    GameInstall g = GameInstall.FromFolder(folder, source);
                    if (g != null && seen.Add(Path.GetFullPath(g.Folder).TrimEnd('\\'))) list.Add(g);
                }
                catch { }
            };

            // Steam libraries
            foreach (string lib in SteamLibraries())
            {
                add(Path.Combine(lib, "steamapps", "common", "Grand Theft Auto V Enhanced"), "Steam");
                add(Path.Combine(lib, "steamapps", "common", "Grand Theft Auto V"), "Steam");
                add(Path.Combine(lib, "steamapps", "common", "Grand Theft Auto V Legacy"), "Steam");
            }
            // Epic Games
            try
            {
                string manifests = @"C:\ProgramData\Epic\EpicGamesLauncher\Data\Manifests";
                if (Directory.Exists(manifests))
                    foreach (string f in Directory.GetFiles(manifests, "*.item"))
                    {
                        string json = File.ReadAllText(f);
                        if (json.IndexOf("Grand Theft Auto", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        Match m = Regex.Match(json, "\"InstallLocation\"\\s*:\\s*\"(.*?)\"");
                        if (m.Success) add(m.Groups[1].Value.Replace("\\\\", "\\"), "Epic");
                    }
            }
            catch { }
            // Rockstar Games Launcher (it also records Steam/Epic copies)
            foreach (string root in new[] { @"SOFTWARE\WOW6432Node\Rockstar Games\", @"SOFTWARE\Rockstar Games\" })
                foreach (string name in new[] { "Grand Theft Auto V Enhanced", "GTA V Enhanced", "Grand Theft Auto V" })
                {
                    try
                    {
                        using (RegistryKey k = Registry.LocalMachine.OpenSubKey(root + name))
                        {
                            if (k == null) continue;
                            foreach (var v in new[] { Tuple.Create("InstallFolder", "Rockstar"), Tuple.Create("InstallFolderSteam", "Steam"), Tuple.Create("InstallFolderEpic", "Epic") })
                            {
                                string folder = k.GetValue(v.Item1) as string;
                                if (string.IsNullOrEmpty(folder)) continue;
                                add(folder, v.Item2);
                                add(Path.Combine(folder, "Grand Theft Auto V Enhanced"), v.Item2);   // some values point at the parent folder
                            }
                        }
                    }
                    catch { }
                }
            // Steam's own uninstall entries
            foreach (string app in new[] { "Steam App 3240220", "Steam App 271590" })
            {
                try
                {
                    using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + app) ??
                                           Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\" + app))
                    {
                        string folder = k == null ? null : k.GetValue("InstallLocation") as string;
                        if (!string.IsNullOrEmpty(folder)) add(folder, "Steam");
                    }
                }
                catch { }
            }
            // common folders
            foreach (string pf in new[] { @"C:\Program Files", @"C:\Program Files (x86)", @"D:\Program Files", @"D:\Games", @"E:\Games" })
            {
                add(Path.Combine(pf, "Rockstar Games", "Grand Theft Auto V Enhanced"), "Rockstar");
                add(Path.Combine(pf, "Rockstar Games", "Grand Theft Auto V"), "Rockstar");
                add(Path.Combine(pf, "Epic Games", "GTAV"), "Epic");
            }
            return list;
        }

        private static IEnumerable<string> SteamLibraries()
        {
            var libs = new List<string>();
            try
            {
                string steam = null;
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                    if (k != null) steam = (k.GetValue("SteamPath") as string ?? "").Replace('/', '\\');
                if (string.IsNullOrEmpty(steam)) steam = @"C:\Program Files (x86)\Steam";
                libs.Add(steam);
                string vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf))
                    foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"(.*?)\""))
                        libs.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
            }
            catch { }
            return libs.Distinct(StringComparer.OrdinalIgnoreCase);
        }

        private void BrowseGame()
        {
            using (var dlg = new FolderBrowserDialog { Description = L.T("Pick the GTA V folder (it has GTA5.exe or GTA5_Enhanced.exe)") })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                GameInstall g = GameInstall.FromFolder(dlg.SelectedPath, "Manual");
                if (g == null) { MessageBox.Show(this, L.T("That folder doesn't contain GTA5.exe or GTA5_Enhanced.exe."), Text); return; }
                _games.Items.Add(g);
                _games.SelectedItem = g;
            }
        }

        // ---------------------------------------------------------------- status

        private static bool GameRunning()
        {
            return Process.GetProcessesByName("GTA5_Enhanced").Length > 0 || Process.GetProcessesByName("GTA5").Length > 0
                || Process.GetProcessesByName("PlayGTAV").Length > 0;
        }

        private static string FileProduct(string file)
        {
            try { return FileVersionInfo.GetVersionInfo(file).ProductName ?? ""; } catch { return ""; }
        }

        private static string FileVer(string file)
        {
            try { return FileVersionInfo.GetVersionInfo(file).FileVersion ?? ""; } catch { return ""; }
        }

        private static bool TranslatorRunning()
        {
            try { return IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners().Any(ep => ep.Port == 47811); }
            catch { return false; }
        }

        /// <summary>One status line: ok, text, hint.</summary>
        private static List<Tuple<bool, string, string>> StatusLines(GameInstall g)
        {
            var r = new List<Tuple<bool, string, string>>();
            Func<bool, string, string, Tuple<bool, string, string>> T = (a, b, c) => Tuple.Create(a, b, c);
            if (g == null) { r.Add(T(false, "GTA V folder", L.T("Not found - use Browse…"))); return r; }
            if (!Directory.Exists(g.Folder)) { r.Add(T(false, "GTA V folder", L.F("Can't reach {0} - press 'Check again' or use Browse…", g.Folder))); return r; }
            r.Add(T(true, "GTA V " + g.Edition, FileVer(g.Exe) + "  (" + L.T(g.Source) + ")"));
            string bakNow = GetExistingBackup(g);
            if (bakNow != null)
            {
                r.Add(T(false, "Mods removed for GTA Online", L.T("Press 'Put mods back' on the GTA Online tab to play Story Mode with mods again.")));
                // what still needs doing, and which button does it
                string again = SamePath(bakNow, BackupFolder(g)) ? L.T("press 'Remove mods for GTA Online' again") : L.T("press 'Put mods back' first");
                try
                {
                    string be = ArgFiles.FirstOrDefault(f => HasBattlEyeOff(Path.Combine(g.Folder, f)));
                    if (be != null) r.Add(T(false, "BattlEye still off", L.F("{0} still has -nobattleye - {1}", be, again)));
                    var left = ModItemsWithBackup(g, bakNow).Where(f => !ModLogs.Contains(f, StringComparer.OrdinalIgnoreCase) && !ArgFiles.Contains(f, StringComparer.OrdinalIgnoreCase)).ToList();
                    if (Directory.Exists(g.Scripts)) left.Add("scripts\\");
                    if (left.Count > 0) r.Add(T(false, "Still in the game folder", L.F("{0} - {1} before GTA Online", string.Join(", ", left), again)));
                    if (Directory.Exists(Path.Combine(g.Folder, "mods")))
                        r.Add(T(false, "Mods folder in the game", SavedModsDir(bakNow, g) != null
                            ? L.T("Your add-on cars are saved for GTA Online and a new mods folder appeared - press 'Put mods back' to choose which to keep")
                            : L.F("mods\\ - {0} before GTA Online", again)));
                }
                catch (Exception ex) { r.Add(T(false, "Game folder", L.F("Couldn't read it: {0}", ex.Message))); }
                return r;
            }
            string orphan = FindOrphanBackup(g);
            if (orphan != null)
                r.Add(T(false, "Saved mods from a moved game", L.F("Your mods were saved from {0} - press 'Put mods back' (GTA Online tab) to put them here", ManifestValue(orphan, "GameFolder"))));
            bool shv = File.Exists(Path.Combine(g.Folder, "ScriptHookV.dll"));
            bool loader = File.Exists(Path.Combine(g.Folder, g.Loader));
            r.Add(T(shv && loader, "Script Hook V", shv && loader ? FileVer(Path.Combine(g.Folder, "ScriptHookV.dll"))
                : L.F("Missing {0} - download the zip from the website, then 'Install Script Hook V from zip…'", shv ? g.Loader : "ScriptHookV.dll")));
            if (g.Enhanced && File.Exists(Path.Combine(g.Folder, "dinput8.dll")))
                r.Add(T(false, "Extra loader", L.T("dinput8.dll is the Legacy loader; Enhanced doesn't use it (can be deleted)")));
            string shvdnDetail;
            bool shvdn = ShvdnOk(g, out shvdnDetail);
            r.Add(T(shvdn, "ScriptHookVDotNet", shvdnDetail));
            string beFile = ArgFiles.FirstOrDefault(f => HasBattlEyeOff(Path.Combine(g.Folder, f)));
            r.Add(T(beFile != null, "BattlEye off (needed for mods)", beFile != null ? L.F("{0} has -nobattleye", beFile) : L.T("Turn BattlEye off in the Rockstar Games Launcher, or add args.txt when installing Script Hook V")));
            string modsDir = Path.Combine(g.Folder, "mods");
            if (Directory.Exists(modsDir))
            {
                // add-on cars etc. installed by a mods-folder installer (ModDropV / OpenIV)
                int packs = CountPacks(modsDir);
                bool loads = File.Exists(Path.Combine(g.Folder, "RageOpenV.asi")) || File.Exists(Path.Combine(g.Folder, "OpenIV.asi"));
                string copy = Path.Combine(modsDir, "update", "update.rpf"), orig = Path.Combine(g.Folder, "update", "update.rpf");
                bool stale = File.Exists(copy) && File.Exists(orig) && File.GetLastWriteTimeUtc(orig) > File.GetLastWriteTimeUtc(copy);
                string detail = L.F("{0} add-on pack(s) in the mods folder", packs);
                if (!loads) detail += " - " + L.T("but no mods-folder loader (RageOpenV.asi), so the game ignores them");
                else if (stale) detail += " - " + L.T("the game was updated after them: reinstall them with your mod installer, or the game may crash");
                r.Add(T(loads && !stale, "Car & add-on mods", detail));
            }
            // the Cars tab puts cars into the game with ModDropV's installer (a separate download); only advice here
            string mdvExe;
            string mdvVer = ModDropVVersion(out mdvExe);
            bool hasEngine = mdvExe != null && File.Exists(Path.Combine(Path.GetDirectoryName(mdvExe), "mdvctl.exe"));
            r.Add(T(hasEngine, "Car installer (ModDropV)", hasEngine
                ? L.F("ModDropV {0} - the Cars tab uses it to put cars into the game", mdvVer.Length > 0 ? mdvVer : "")
                : mdvExe != null ? L.T("ModDropV found, but without its installer (mdvctl.exe) - get the newest ModDropV")
                : L.T("Not found - only needed to put cars into the game (see the Cars tab)")));
            var aside = SetAsideModsDirs(g);
            if (aside.Count > 0) r.Add(T(true, "Set-aside mods folders", L.F("{0} - the game doesn't load these; rename one to 'mods' to use it", string.Join(", ", aside))));
            string dll = Path.Combine(g.Scripts, "KhmerVoice.dll");
            r.Add(T(File.Exists(dll), "KhmerVoice mod", File.Exists(dll) ? L.F("Installed {0}", File.GetLastWriteTime(dll).ToString("yyyy-MM-dd HH:mm")) : L.T("Not installed - press 'Install / update KhmerVoice'")));
            // newer and different: rebuilding the same code (the build is deterministic) is not an update
            bool newer = File.Exists(dll) && File.Exists(ModDll) && File.GetLastWriteTimeUtc(ModDll) > File.GetLastWriteTimeUtc(dll).AddSeconds(2) && !SameFile(ModDll, dll);
            if (newer) r.Add(T(false, "Update available", L.T("This app has a newer KhmerVoice - press 'Install / update KhmerVoice'")));
            bool running = GameRunning();
            r.Add(T(true, "Game running", running ? L.T("Yes - close it before installing") : L.T("No")));
            r.Add(T(true, "Live translator", TranslatorRunning() ? L.T("Running") : L.T("Not running (starts from the in-game menu)")));
            return r;
        }

        private static bool SameFile(string a, string b)
        {
            try
            {
                if (new FileInfo(a).Length != new FileInfo(b).Length) return false;
                using (var sha = System.Security.Cryptography.SHA256.Create())
                using (FileStream fa = File.OpenRead(a), fb = File.OpenRead(b))
                    return sha.ComputeHash(fa).SequenceEqual(sha.ComputeHash(fb));
            }
            catch { return false; }
        }

        internal static string CheckReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("AppFolder: " + AppFolder + (DevMode ? " (developer layout)" : ""));
            sb.AppendLine("Mod source: " + ModDll + " exists=" + File.Exists(ModDll));
            LoadFonts();
            sb.AppendLine("Fonts (" + FontsDir + "): " + string.Join(", ", BundledFonts.Families.Select(f =>
                f.Name + (f.IsStyleAvailable(FontStyle.Bold) ? " (regular+bold)" : ""))));
            foreach (GameInstall g in FindInstalls())
            {
                sb.AppendLine("== " + g);
                foreach (var t in StatusLines(g)) sb.AppendLine("  [" + (t.Item1 ? "OK" : "--") + "] " + t.Item2 + ": " + t.Item3);
            }
            return sb.ToString();
        }

        private void RefreshAll()
        {
            RefreshStatus();
            LoadSettings();
            RefreshVoices();
            RefreshCars();
        }

        private void RefreshStatus()
        {
            List<Tuple<bool, string, string>> lines = StatusLines(Game);
            _checklist.SuspendLayout();
            var old = _checklist.Controls.Cast<Control>().ToList();
            _checklist.Controls.Clear();
            foreach (Control c in old) c.Dispose();
            _checklist.RowStyles.Clear();
            _checklist.RowCount = 0;
            foreach (var t in lines)
            {
                int row = _checklist.RowCount++;
                _checklist.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                _checklist.Controls.Add(new Dot { Colour = t.Item1 ? Theme.Good : Theme.Warn, Margin = new Padding(2, 19, 0, 0) }, 0, row);
                _checklist.Controls.Add(Text1(L.T(t.Item2), _strongFont, Theme.Sand, 226, new Padding(0, 14, 8, 14)), 1, row);
                var detail = Text1(t.Item3, _font, t.Item1 ? Theme.Muted : Theme.Mix(Theme.Warn, Theme.Sand, 0.35f), 400, new Padding(0, 14, 0, 14));
                detail.Tag = "detail";
                _checklist.Controls.Add(detail, 2, row);
            }
            _checklist.ResumeLayout();

            // the banner: one sentence about where things stand, and the next step as its main button
            GameInstall g = Game;
            var bad = lines.Where(l => !l.Item1).ToList();
            Action install = InstallMod, start = StartGame, restore = RestoreMods, remove = RemoveMods;
            bool running = GameRunning();
            string backup = g == null ? null : GetExistingBackup(g);
            var folderRow = bad.FirstOrDefault(l => l.Item2 == "GTA V folder");
            if (g == null || folderRow != null)
                SetBanner(Theme.Warn, "GTA V wasn't found", "រកមិនឃើញ GTA V",
                          folderRow != null ? folderRow.Item3 : L.T("Press Browse… and pick the folder that has GTA5_Enhanced.exe or GTA5.exe."),
                          "Browse…", "រក", BrowseGame, null, null, null);
            else if (backup != null)
            {
                var left = bad.Where(l => l.Item2 != "Mods removed for GTA Online").ToList();
                bool again = SamePath(backup, BackupFolder(g)) && left.Any(l => l.Item3.Contains(L.T("press 'Remove mods for GTA Online' again")));
                if (left.Count == 0)
                    SetBanner(Theme.Muted, "Mods are out for GTA Online", "ម៉ូដត្រូវបានដកចេញសម្រាប់ GTA Online",
                              L.T("Turn BattlEye on in the Rockstar Games Launcher, then play online. Put the mods back for Story Mode."),
                              "Put mods back", "ដាក់ម៉ូដវិញ", restore, "Start GTA V", "ចាប់ផ្តើមហ្គេម", start);
                else if (again)
                    SetBanner(Theme.Warn, "Some mods are still in the game folder", "ម៉ូដខ្លះនៅក្នុងថតហ្គេមនៅឡើយ",
                              L.F("Don't play GTA Online yet. {0}: {1}", L.T(left[0].Item2), left[0].Item3),
                              "Remove mods again", "ដកម៉ូដចេញម្តងទៀត", remove, "Put mods back", "ដាក់ម៉ូដវិញ", restore);
                else
                    SetBanner(Theme.Warn, "Your mods need sorting out", "ម៉ូដត្រូវការដោះស្រាយ", L.T(left[0].Item2) + ": " + left[0].Item3,
                              "Put mods back", "ដាក់ម៉ូដវិញ", restore, null, null, null);
            }
            else
            {
                // rows that don't stop the mod from working
                Func<string, bool> advisory = n => n == "Extra loader" || n == "Car & add-on mods" || n == "Car installer (ModDropV)";
                var blocking = bad.Where(l => !advisory(l.Item2)).ToList();
                if (blocking.Count == 0)
                {
                    // notes (outdated car mods, an extra loader) don't stop KhmerVoice, but they keep a warning colour
                    string note = bad.Count > 0 ? L.T(bad[0].Item2) + ": " + bad[0].Item3 : null;
                    Color stripe = note == null ? Theme.Good : Theme.Warn;
                    if (running)
                        SetBanner(stripe, "GTA V is running", "ហ្គេមកំពុងដំណើរការ", note ?? L.T("Close the game before you install or change mods."),
                                  "Check again", "ពិនិត្យឡើងវិញ", RefreshAll, null, null, null);
                    else
                        SetBanner(stripe, note == null ? "Ready for Story Mode" : "Ready, but check this first", note == null ? "រួចរាល់សម្រាប់ Story Mode" : "រួចរាល់ ប៉ុន្តែសូមពិនិត្យជាមុនសិន",
                                  note ?? L.F("Start GTA V and choose Story Mode. In the game, {0} opens the KhmerVoice menu.", KeyName("MenuKey")),
                                  "Start GTA V", "ចាប់ផ្តើមហ្គេម", start, "Install / update KhmerVoice", "ដំឡើងម៉ូដ", install);
                }
                else
                {
                    var first = blocking[0];
                    string en, km;
                    Action act;
                    if (first.Item2 == "Script Hook V") { en = "Install Script Hook V from zip…"; km = "ដំឡើង Script Hook V"; act = InstallScriptHookV; }
                    else if (first.Item2.StartsWith("BattlEye")) { en = "Turn BattlEye off"; km = "បិទ BattlEye"; act = TurnBattlEyeOff; }
                    else if (first.Item2 == "Saved mods from a moved game") { en = "Put mods back"; km = "ដាក់ម៉ូដវិញ"; act = restore; }
                    else { en = "Install / update KhmerVoice"; km = "ដំឡើងម៉ូដ"; act = install; }   // ScriptHookVDotNet, KhmerVoice mod, Update available
                    string title = blocking.Count == 1 ? "1 thing needs attention" : blocking.Count + " things need attention";
                    // the second button keeps Install / update reachable whatever comes first
                    bool isInstall = act == install;
                    SetBanner(Theme.Warn, title, "មាន " + KhmerDigits(blocking.Count) + " ចំណុចត្រូវដោះស្រាយ", L.T(first.Item2) + ": " + first.Item3,
                              en, km, act,
                              isInstall ? (running ? null : "Start GTA V") : "Install / update KhmerVoice",
                              isInstall ? "ចាប់ផ្តើមហ្គេម" : "ដំឡើងម៉ូដ",
                              isInstall ? (running ? null : start) : install);
                }
            }
            FitStatus();
        }

        private void SetBanner(Color stripe, string title, string km, string detail, string mainEn, string mainKm, Action main, string secondEn, string secondKm, Action second)
        {
            _banner.Stripe = stripe;
            _bannerTitle.Text = L.Pick(title, km);
            _bannerDetail.Text = detail;
            _bannerMain.Text = L.Pick(mainEn, mainKm);
            _bannerMain.SubText = "";
            _bannerMainAction = main;
            _bannerSecond.Visible = second != null;
            if (second != null) { _bannerSecond.Text = L.Pick(secondEn, secondKm); _bannerSecond.SubText = ""; }
            _bannerSecondAction = second;
            _bannerMain.Invalidate();
            _bannerSecond.Invalidate();
            _bannerActs.PerformLayout();
            _banner.Invalidate();
        }

        // ---------------------------------------------------------------- install

        private bool EnsureClosed()
        {
            if (!GameRunning()) return true;
            MessageBox.Show(this, L.Pick("Close GTA V first.", "សូមបិទហ្គេមសិន។"), Text);
            return false;
        }

        private void InstallMod()
        {
            GameInstall g = Game;
            if (g == null || !EnsureClosed()) return;
            if (GetExistingBackup(g) != null) { Log(L.T("Your mods are in the GTA Online backup - press 'Put mods back' (GTA Online tab) first.")); return; }
            if (!File.Exists(ModDll)) { Log(L.F("KhmerVoice.dll is missing next to this app: {0}", ModDll)); return; }
            try
            {
                Directory.CreateDirectory(g.Scripts);
                File.Copy(ModDll, Path.Combine(g.Scripts, "KhmerVoice.dll"), true);
                Log(L.T("Copied KhmerVoice.dll"));

                string dstIni = Path.Combine(g.Scripts, "KhmerVoice.ini");
                if (!File.Exists(dstIni)) { File.Copy(ModIni, dstIni); Log(L.T("Copied KhmerVoice.ini")); }
                else foreach (string added in MergeIni(ModIni, dstIni)) Log(L.F("Added setting {0}", added));

                string dstData = Path.Combine(g.Scripts, "KhmerVoice");
                Directory.CreateDirectory(Path.Combine(dstData, "voices"));
                File.Copy(Path.Combine(ModData, "phrases.tsv"), Path.Combine(dstData, "phrases.tsv"), true);
                List<string> core = CoreFiles(Path.Combine(ModData, "phrases.tsv"));
                foreach (string v in Directory.GetDirectories(Path.Combine(ModData, "voices")))
                {
                    string name = Path.GetFileName(v);
                    string dstVoice = Path.Combine(dstData, "voices", name);
                    int missing = core.Count(c => !File.Exists(Path.Combine(v, c)));
                    // Never delete an installed voice: only add/refresh clips (the mod uses another voice for any gap).
                    Directory.CreateDirectory(dstVoice);
                    int n = 0;
                    foreach (string mp3 in Directory.GetFiles(v, "*.mp3")) { File.Copy(mp3, Path.Combine(dstVoice, Path.GetFileName(mp3)), true); n++; }
                    string phone = Path.Combine(v, "phone");   // the same lines as heard over a phone (operator, contacts, the thief boss)
                    if (Directory.Exists(phone))
                    {
                        Directory.CreateDirectory(Path.Combine(dstVoice, "phone"));
                        foreach (string wav in Directory.GetFiles(phone, "*.wav")) File.Copy(wav, Path.Combine(dstVoice, "phone", Path.GetFileName(wav)), true);
                    }
                    Log(L.F("Voice {0}: {1} clips", name, n) + (missing > 0 ? " " + L.F("({0} core lines not made yet)", missing) : ""));
                }
                // the Khmer-script subtitle pictures; pictures of lines that no longer exist go (they'd show above the wrong line)
                string srcText = Path.Combine(ModData, "text"), dstText = Path.Combine(dstData, "text");
                if (Directory.Exists(srcText))
                {
                    Directory.CreateDirectory(dstText);
                    foreach (string png in Directory.GetFiles(srcText, "*.png")) File.Copy(png, Path.Combine(dstText, Path.GetFileName(png)), true);
                    foreach (string old in Directory.GetFiles(dstText, "*.png")) if (!File.Exists(Path.Combine(srcText, Path.GetFileName(old)))) File.Delete(old);
                }

                // ScriptHookVDotNet Enhanced (bundled; zlib licence) - needed on Enhanced, works on Legacy too
                string detail;
                if (!ShvdnOk(g, out detail) || BundleShvdnNewer(g)) InstallShvdne(g);
                else Log(L.F("ScriptHookVDotNet OK: {0}", detail));
                Log(L.F("KhmerVoice installed into {0}", g.Scripts));
            }
            catch (UnauthorizedAccessException) { Log(L.T("Windows blocked writing to the game folder. Right-click KhmerVoiceManager.exe > Run as administrator, then try again.")); }
            catch (Exception ex) { Log(L.F("Install failed: {0}", ex.Message)); }
            RefreshAll();
        }

        private static List<string> CoreFiles(string phrasesTsv)
        {
            var counts = new Dictionary<string, int>();
            var core = new List<string>();
            foreach (string line in File.ReadAllLines(phrasesTsv, Encoding.UTF8))
            {
                if (line.TrimStart().StartsWith("#") || line.IndexOf('\t') < 0) continue;
                string cat = line.Split('\t')[0].Trim().ToLowerInvariant();
                int n; counts.TryGetValue(cat, out n); counts[cat] = ++n;
                if (CoreCategories.Contains(cat)) core.Add(cat + "_" + n + ".mp3");
            }
            return core;
        }

        private static Version ParseVer(string s)
        {
            Version v;
            s = (s ?? "").Split(' ')[0].Trim();
            return Version.TryParse(s, out v) ? v : new Version(0, 0);
        }

        /// <summary>ScriptHookVDotNet is complete, new enough, and the right build for this edition.</summary>
        private static bool ShvdnOk(GameInstall g, out string detail)
        {
            string asi = Path.Combine(g.Folder, "ScriptHookVDotNet.asi");
            if (!File.Exists(asi)) { detail = L.T("Not installed - 'Install / update KhmerVoice' installs it"); return false; }
            bool enhancedBuild = FileProduct(asi).IndexOf("Enhanced", StringComparison.OrdinalIgnoreCase) >= 0;
            var need = new List<string> { "ScriptHookVDotNet.asi", "ScriptHookVDotNet3.dll" };
            if (enhancedBuild) need.Add("MinHook.x64.dll");
            List<string> missing = need.Where(f => !File.Exists(Path.Combine(g.Folder, f))).ToList();
            if (missing.Count > 0) { detail = L.F("Incomplete (missing {0}) - 'Install / update KhmerVoice' repairs it", string.Join(", ", missing)); return false; }
            if (g.Enhanced && !enhancedBuild) { detail = L.T("Official version - Enhanced needs ScriptHookVDotNet Enhanced ('Install / update KhmerVoice' installs it)"); return false; }
            Version v3 = ParseVer(FileVer(Path.Combine(g.Folder, "ScriptHookVDotNet3.dll")));
            if (v3 < new Version(3, 6)) { detail = L.F("Too old (v3 API {0}) - 'Install / update KhmerVoice' replaces it", v3); return false; }
            detail = (enhancedBuild ? "ScriptHookVDotNet Enhanced " + FileVer(asi) : "ScriptHookVDotNet (v3 API " + v3 + ")");
            return true;
        }

        private static bool BundleShvdnNewer(GameInstall g)
        {
            string bundled = Path.Combine(ShvdneBundle, "ScriptHookVDotNet.asi"), installed = Path.Combine(g.Folder, "ScriptHookVDotNet.asi");
            if (!File.Exists(bundled) || !File.Exists(installed)) return false;
            if (FileProduct(installed).IndexOf("Enhanced", StringComparison.OrdinalIgnoreCase) < 0) return false;   // don't touch a working official build on Legacy
            return ParseVer(FileVer(bundled)) > ParseVer(FileVer(installed));
        }

        /// <summary>Installs the bundled ScriptHookVDotNet Enhanced (DLLs first, the .asi last; the user's ini is kept).</summary>
        private void InstallShvdne(GameInstall g)
        {
            if (!Directory.Exists(ShvdneBundle) || ShvdnFiles.Any(f => !File.Exists(Path.Combine(ShvdneBundle, f))))
            {
                Log(L.T("ScriptHookVDotNet Enhanced isn't (fully) bundled with this app - download it from github.com/Chiheb-Bacha/ScriptHookVDotNetEnhanced."));
                return;
            }
            foreach (string f in ShvdnFiles.Where(x => x != "ScriptHookVDotNet.asi").Concat(new[] { "ScriptHookVDotNet.asi" }))
                File.Copy(Path.Combine(ShvdneBundle, f), Path.Combine(g.Folder, f), true);
            string ini = Path.Combine(g.Folder, "ScriptHookVDotNet.ini");
            if (!File.Exists(ini) && File.Exists(Path.Combine(ShvdneBundle, "ScriptHookVDotNet.ini")))
                File.Copy(Path.Combine(ShvdneBundle, "ScriptHookVDotNet.ini"), ini);
            Log(L.F("Installed ScriptHookVDotNet Enhanced {0}", FileVer(Path.Combine(g.Folder, "ScriptHookVDotNet.asi"))));
        }

        private static readonly string[] BattlEyeOffArgs = { "-nobattleye", "-noBE" };

        private static bool HasBattlEyeOff(string file)
        {
            try
            {
                return File.Exists(file) && File.ReadAllText(file).Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Any(t => BattlEyeOffArgs.Any(a => a.Equals(t, StringComparison.OrdinalIgnoreCase)));
            }
            catch { return false; }
        }

        private static void AddArgs(string argsFile)
        {
            var tokens = File.Exists(argsFile) ? File.ReadAllText(argsFile).Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).ToList() : new List<string>();
            int before = tokens.Count;
            foreach (string a in BattlEyeOffArgs)
                if (!tokens.Any(t => t.Equals(a, StringComparison.OrdinalIgnoreCase))) tokens.Add(a);
            if (tokens.Count == before && File.Exists(argsFile)) return;   // already there: leave the file alone
            ClearReadOnly(argsFile);
            File.WriteAllText(argsFile, string.Join(" ", tokens), new UTF8Encoding(false));
        }

        private void InstallScriptHookV()
        {
            GameInstall g = Game;
            if (g == null || !EnsureClosed()) return;
            if (GetExistingBackup(g) != null) { Log(L.T("Your mods are in the GTA Online backup - press 'Put mods back' (GTA Online tab) first.")); return; }
            using (var dlg = new OpenFileDialog { Title = L.T("Pick the Script Hook V zip you downloaded from dev-c.com"), Filter = "Script Hook V zip|ScriptHookV*.zip|" + L.T("Zip files") + "|*.zip" })
            {
                string downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                if (Directory.Exists(downloads)) dlg.InitialDirectory = downloads;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    using (ZipArchive zip = ZipFile.OpenRead(dlg.FileName))
                    {
                        ZipArchiveEntry shv = zip.Entries.FirstOrDefault(e => e.Name.Equals("ScriptHookV.dll", StringComparison.OrdinalIgnoreCase));
                        ZipArchiveEntry loader = zip.Entries.FirstOrDefault(e => e.Name.Equals(g.Loader, StringComparison.OrdinalIgnoreCase));
                        ZipArchiveEntry args = zip.Entries.FirstOrDefault(e => e.Name.Equals("args.txt", StringComparison.OrdinalIgnoreCase));
                        if (shv == null || loader == null)
                        {
                            Log(L.F("This zip doesn't contain ScriptHookV.dll and {0}.", g.Loader) + " " +
                                (g.Enhanced ? L.T("For GTA V Enhanced you need a Script Hook V version that lists the Enhanced edition.") : ""));
                            return;
                        }
                        shv.ExtractToFile(Path.Combine(g.Folder, "ScriptHookV.dll"), true);
                        loader.ExtractToFile(Path.Combine(g.Folder, g.Loader), true);
                        Log(L.F("Installed ScriptHookV.dll and {0} (nothing else from the zip)", g.Loader));
                        if (MessageBox.Show(this,
                                L.T("Turn BattlEye off with args.txt (-nobattleye)?\r\nMods can't load while BattlEye is on. The GTA Online tab removes it again before GTA Online."),
                                Text, MessageBoxButtons.YesNo) == DialogResult.Yes)
                        {
                            AddArgs(Path.Combine(g.Folder, "args.txt"));   // keeps any other launch options already there
                            Log(L.T("args.txt: BattlEye off (-nobattleye -noBE)"));
                        }
                    }
                }
                catch (UnauthorizedAccessException) { Log(L.T("Windows blocked writing to the game folder. Run this app as administrator and try again.")); }
                catch (Exception ex) { Log(L.F("Couldn't install Script Hook V: {0}", ex.Message)); }
            }
            RefreshAll();
        }

        /// <summary>Adds -nobattleye to args.txt (Story Mode mods can't load while BattlEye is on).</summary>
        private void TurnBattlEyeOff()
        {
            GameInstall g = Game;
            if (g == null || !EnsureClosed()) return;
            if (MessageBox.Show(this, L.T("Turn BattlEye off with args.txt (-nobattleye)?\r\nMods can't load while BattlEye is on. The GTA Online page removes it again before GTA Online."),
                                Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            try
            {
                AddArgs(Path.Combine(g.Folder, "args.txt"));   // keeps any other launch options already there
                Log(L.T("args.txt: BattlEye off (-nobattleye -noBE)"));
            }
            catch (Exception ex) { Log(L.F("Couldn't write args.txt: {0} - run this app as administrator and try again.", ex.Message)); }
            RefreshAll();
        }

        private void StartGame()
        {
            GameInstall g = Game;
            if (g == null) return;
            if (GameRunning()) { Log(L.T("GTA V is already running.")); return; }
            try
            {
                if (g.Source == "Steam") Process.Start(new ProcessStartInfo("steam://rungameid/" + g.SteamAppId) { UseShellExecute = true });
                else
                {
                    string play = Path.Combine(g.Folder, "PlayGTAV.exe");
                    Process.Start(new ProcessStartInfo(File.Exists(play) ? play : g.Exe) { UseShellExecute = true, WorkingDirectory = g.Folder });
                }
                Log(L.F("Starting GTA V {0} - choose Story Mode.", g.Edition));
            }
            catch (Exception ex) { Log(L.F("Couldn't start the game: {0}", ex.Message)); }
        }

        private void OpenModLog()
        {
            if (Game == null) return;
            // the mod writes its log to Documents\KhmerVoice (the game holds the files of its own folder); older versions to scripts
            string err = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "KhmerVoice", "error.log");
            if (!File.Exists(err)) err = Path.Combine(Game.Scripts, "KhmerVoice", "error.log");
            string shvdn = Path.Combine(Game.Folder, "ScriptHookVDotNet.log");
            string f = File.Exists(err) ? err : shvdn;
            if (File.Exists(f)) Process.Start(new ProcessStartInfo("notepad.exe", "\"" + f + "\""));
            else Log(L.T("No mod log yet."));
        }

        // ---------------------------------------------------------------- settings (KhmerVoice.ini in the game)

        private string GameIni { get { return Game == null ? null : Path.Combine(Game.Scripts, "KhmerVoice.ini"); } }

        private void LoadSettings()
        {
            string path = GameIni != null && File.Exists(GameIni) ? GameIni : ModIni;
            if (path == null || !File.Exists(path)) return;
            List<string> lines = File.ReadAllLines(path).ToList();
            // a setting an older KhmerVoice.ini doesn't have yet shows the mod's own default, not "off" or blank
            List<string> defaults = path != ModIni && ModIni != null && File.Exists(ModIni) ? File.ReadAllLines(ModIni).ToList() : null;
            foreach (Field f in _fields)
            {
                string v = IniGet(lines, f.Section, f.Key) ?? (defaults != null ? IniGet(defaults, f.Section, f.Key) : null) ?? "";
                if (f.Kind == "bool") ((CheckBox)f.Editor).Checked = v.Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
                else if (f.Kind == "int")
                {
                    int n;
                    var nud = (NumericUpDown)f.Editor;
                    nud.Value = int.TryParse(v, out n) ? Math.Max(nud.Minimum, Math.Min(nud.Maximum, n)) : nud.Minimum;
                }
                else
                {
                    var cb = (ComboBox)f.Editor;
                    int i = cb.Items.IndexOf(v.Trim());
                    if (i < 0 && v.Trim().Length > 0) i = cb.Items.Add(v.Trim());
                    cb.SelectedIndex = i;
                }
                f.Saved = EditorText(f);
            }
            RefreshModeSwitches();
            RefreshModeHints();
        }

        private void SaveSettings()
        {
            if (GameIni == null || !File.Exists(GameIni)) { Log(L.T("Install KhmerVoice first - its settings file is created by the install.")); return; }
            try
            {
                Encoding enc;
                List<string> lines = ReadIniLines(GameIni, out enc);   // keeps the file's own encoding (an ANSI ini keeps its accents)
                var written = new List<Tuple<Field, string>>();
                foreach (Field f in _fields)
                {
                    string v = EditorText(f);
                    // only what the player changed: a value the app can't show exactly (a decimal, or outside the
                    // app's range) stays as the file has it
                    if (v == null || v == f.Saved) continue;
                    IniSet(lines, f.Section, f.Key, v, null);
                    written.Add(Tuple.Create(f, v));
                }
                if (written.Count > 0) CarFiles.WriteAllLinesSafely(GameIni, lines, enc);
                foreach (var w in written) w.Item1.Saved = w.Item2;
                RefreshModeSwitches();
                RefreshModeHints();
                Log(written.Count == 0 ? L.Pick("Nothing changed, nothing to save.", "គ្មានអ្វីប្ដូរ គ្មានអ្វីត្រូវរក្សាទុកទេ។")
                                       : L.Pick("Settings saved. In game, press Insert to reload.", "បានរក្សាទុកការកំណត់។ ក្នុងហ្គេម ចុច Insert ដើម្បីប្រើវា។"));
            }
            catch (Exception ex) { Log(L.F("Couldn't save settings: {0}", ex.Message)); }
        }

        /// <summary>The setting as the file would hold it (null: a choice with nothing picked).</summary>
        private static string EditorText(Field f)
        {
            if (f.Editor == null) return null;
            if (f.Kind == "bool") return ((CheckBox)f.Editor).Checked ? "true" : "false";
            if (f.Kind == "int") return ((int)((NumericUpDown)f.Editor).Value).ToString();
            object sel = ((ComboBox)f.Editor).SelectedItem;
            return sel == null ? null : sel.ToString();
        }

        // ---------------------------------------------------------------- ini helpers (keep comments)

        private static int SectionStart(List<string> lines, string section)
        {
            return lines.FindIndex(l => l.Trim().Equals("[" + section + "]", StringComparison.OrdinalIgnoreCase));
        }

        private static int SectionEnd(List<string> lines, int start)
        {
            int end = lines.FindIndex(start + 1, l => l.TrimStart().StartsWith("["));
            return end < 0 ? lines.Count : end;
        }

        private static string IniGet(List<string> lines, string section, string key)
        {
            int s = SectionStart(lines, section);
            if (s < 0) return null;
            int e = SectionEnd(lines, s);
            for (int i = s + 1; i < e; i++)
            {
                string t = lines[i].Trim();
                if (t.StartsWith(";") || t.IndexOf('=') < 0) continue;
                if (t.Substring(0, t.IndexOf('=')).Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) return t.Substring(t.IndexOf('=') + 1).Trim();
            }
            return null;
        }

        /// <summary>Sets key=value (adding the section/key if missing, with optional comment lines above it).</summary>
        private static bool IniSet(List<string> lines, string section, string key, string value, List<string> comments)
        {
            int s = SectionStart(lines, section);
            if (s < 0) { if (lines.Count > 0 && lines[lines.Count - 1].Trim().Length > 0) lines.Add(""); lines.Add("[" + section + "]"); s = lines.Count - 1; }
            int e = SectionEnd(lines, s);
            for (int i = s + 1; i < e; i++)
            {
                string t = lines[i].Trim();
                if (t.StartsWith(";") || t.IndexOf('=') < 0) continue;
                if (t.Substring(0, t.IndexOf('=')).Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                {
                    if (value != null) lines[i] = key + "=" + value;
                    return false;
                }
            }
            int at = e;
            while (at > s + 1 && lines[at - 1].Trim().Length == 0) at--;
            var add = new List<string>();
            if (comments != null) add.AddRange(comments);
            add.Add(key + "=" + (value ?? ""));
            lines.InsertRange(at, add);
            return true;
        }

        /// <summary>Adds settings that exist in the new ini but not in the user's one. Never changes the user's values.</summary>
        private static List<string> MergeIni(string srcPath, string dstPath)
        {
            var added = new List<string>();
            List<string> dst = File.ReadAllLines(dstPath).ToList();
            string section = null;
            var comments = new List<string>();
            foreach (string raw in File.ReadAllLines(srcPath))
            {
                string line = raw.Trim();
                Match sec = Regex.Match(line, @"^\[(.+?)\]$");
                if (sec.Success) { section = sec.Groups[1].Value; comments.Clear(); continue; }
                if (line.StartsWith(";")) { comments.Add(raw); continue; }
                if (line.Length == 0 || section == null || line.IndexOf('=') < 0) { comments.Clear(); continue; }
                string key = line.Substring(0, line.IndexOf('=')).Trim();
                string val = line.Substring(line.IndexOf('=') + 1).Trim();
                if (IniGet(dst, section, key) == null && IniSet(dst, section, key, val, new List<string>(comments))) added.Add("[" + section + "] " + key);
                comments.Clear();
            }
            File.WriteAllLines(dstPath, dst, new UTF8Encoding(false));
            return added;
        }

        // ---------------------------------------------------------------- voices

        private void RefreshVoices()
        {
            _voiceRows.SuspendLayout();
            var old = _voiceRows.Controls.Cast<Control>().ToList();
            _voiceRows.Controls.Clear();
            foreach (Control c in old) c.Dispose();
            string src = Path.Combine(ModData, "voices");
            string dst = Game == null ? null : Path.Combine(Game.Scripts, "KhmerVoice", "voices");
            string phrases = Path.Combine(ModData, "phrases.tsv");
            List<string> core = File.Exists(phrases) ? CoreFiles(phrases) : new List<string>();
            int total = File.Exists(phrases) ? File.ReadAllLines(phrases, Encoding.UTF8).Count(l => !l.TrimStart().StartsWith("#") && l.IndexOf('\t') >= 0) : 0;
            var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            if (Directory.Exists(src)) foreach (string d in Directory.GetDirectories(src)) names.Add(Path.GetFileName(d));
            if (dst != null && Directory.Exists(dst)) foreach (string d in Directory.GetDirectories(dst)) names.Add(Path.GetFileName(d));
            int width = Math.Max(520, (_voiceRows.Parent != null ? _voiceRows.Parent.ClientSize.Width : 700) - 4);
            foreach (string n in names)
            {
                string s = Path.Combine(src, n), d = dst == null ? "" : Path.Combine(dst, n);
                int cs = Directory.Exists(s) ? Directory.GetFiles(s, "*.mp3").Length : 0;
                int cd = d.Length > 0 && Directory.Exists(d) ? Directory.GetFiles(d, "*.mp3").Length : 0;
                int missingCore = Directory.Exists(s) ? core.Count(c => !File.Exists(Path.Combine(s, c))) : core.Count;
                bool female = n.StartsWith("female", StringComparison.OrdinalIgnoreCase);
                bool ready = missingCore == 0, complete = ready && cs >= total;
                Color state = complete ? Theme.Good : ready ? Theme.Warn : Theme.Muted;
                string status = complete ? L.T("Complete") : ready ? L.F("{0} police and extra lines still missing", total - cs) : L.F("Not ready: {0} core lines missing", missingCore);

                var row = new Card { Fill = Theme.Panel, Radius = 10, Width = width, Height = 74, Margin = new Padding(0, 0, 0, 10), Padding = new Padding(22, 10, 22, 10) };
                var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, BackColor = Theme.Panel };
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 206));
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                var name = Stack(Theme.Panel, new Padding(0), Text1(n, _strongFont, Theme.Sand), Text1(female ? L.Pick("Female voice", "សំឡេងស្រី") : L.Pick("Male voice", "សំឡេងប្រុស"), _quietFont, Theme.Muted));
                name.Anchor = AnchorStyles.Left;
                grid.Controls.Add(name, 0, 0);
                var meter = new Meter { Value = cs, Max = Math.Max(1, total), Width = 186, Bar = state, Margin = new Padding(0, 4, 0, 6) };
                var lines = Stack(Theme.Panel, new Padding(0), meter, Text1(L.F("{0} of {1} lines in this app", cs, total), _quietFont, Theme.Muted));
                lines.Anchor = AnchorStyles.Left;
                grid.Controls.Add(lines, 1, 0);
                var game = Text1(cd > 0 ? L.F("In the game: {0}", cd) : L.T("Not in the game"), _quietFont, cd > 0 ? Theme.Sand : Theme.Muted);
                game.Anchor = AnchorStyles.Left;
                grid.Controls.Add(game, 2, 0);
                var st = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Panel, Anchor = AnchorStyles.Left, Margin = new Padding(0) };
                st.Controls.Add(new Dot { Colour = state, Margin = new Padding(0, 5, 8, 0) });
                Control stText = Text1(status, _quietFont, complete ? Theme.Sand : Theme.Mix(state, Theme.Sand, 0.3f), VoiceStatusWidth(width));
                stText.Tag = "vstatus";
                st.Controls.Add(stText);
                grid.Controls.Add(st, 3, 0);
                row.Controls.Add(grid);
                _voiceRows.Controls.Add(row);
            }
            if (names.Count == 0)
                _voiceRows.Controls.Add(Text1(L.T("No voices found next to this app. Unzip the whole KhmerVoice_Manager folder, then press Check again."), _font, Theme.Muted, 640));
            _voiceRows.ResumeLayout();
        }

        private void CloneVoices()
        {
            if (!EnsureClosed()) return;
            string py = Path.Combine(AppFolder, ".venv-voice", "Scripts", "python.exe");
            if (!File.Exists(py)) { Log(L.T("Voice cloning isn't set up on this PC (.venv-voice missing).")); return; }
            RunTask(py, "-I \"" + Path.Combine(AppFolder, "tools", "clone_voices.py") + "\" --takes 2 --hints", AppFolder);
        }

        // ---------------------------------------------------------------- GTA Online

        // Backups live in %LOCALAPPDATA%\KhmerVoiceManager\mods_backup\<Edition>_<id of the game folder>, so deleting or
        // re-unzipping this app never loses them, and two installs never share one backup.
        private static string BackupRoot
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KhmerVoiceManager", "mods_backup"); }
        }

        private static string BackupFolder(GameInstall g)
        {
            string key = Path.GetFullPath(g.Folder).TrimEnd('\\').ToLowerInvariant();
            uint h = 2166136261;
            foreach (char c in key) { h ^= c; h *= 16777619; }
            return Path.Combine(BackupRoot, g.Edition + "_" + h.ToString("x8"));
        }

        /// <summary>The backup to restore (new location, or the old "next to the app" one), or null.</summary>
        private static string GetExistingBackup(GameInstall g)
        {
            foreach (string b in new[] { BackupFolder(g), Path.Combine(AppFolder, "mods_backup", g.Edition) })
                try { if (Directory.Exists(b) && Directory.EnumerateFileSystemEntries(b).Any()) return b; } catch { }
            return null;
        }

        /// <summary>A backup made for a game folder that no longer exists (the game was moved or reinstalled elsewhere).</summary>
        private static string FindOrphanBackup(GameInstall g)
        {
            try
            {
                if (!Directory.Exists(BackupRoot)) return null;
                foreach (string d in Directory.GetDirectories(BackupRoot, g.Edition + "_*"))
                {
                    string folder = ManifestValue(d, "GameFolder");
                    if (string.IsNullOrEmpty(folder) || Directory.Exists(folder)) continue;
                    string root = Path.GetPathRoot(folder);
                    if (!string.IsNullOrEmpty(root) && Directory.Exists(root)) return d;   // drive present, folder gone: the game moved
                }
            }
            catch { }
            return null;
        }

        private static string ManifestValue(string bak, string key)
        {
            try
            {
                string m = Path.Combine(bak, "manifest.txt");
                if (!File.Exists(m)) return null;
                return File.ReadAllLines(m).Where(l => l.StartsWith(key + "=")).Select(l => l.Substring(key.Length + 1)).FirstOrDefault();
            }
            catch { return null; }
        }

        /// <summary>A backup's saved mods folder: where its manifest says (followed along when the game folder moved
        /// and took it with it), else bak\mods; null if there is none.</summary>
        private static string SavedModsDir(string bak, GameInstall g)
        {
            string md = ManifestValue(bak, "ModsDir");
            if (!string.IsNullOrEmpty(md))
            {
                if (Directory.Exists(md)) return md;
                string old = ManifestValue(bak, "GameFolder");
                try
                {
                    if (g != null && !string.IsNullOrEmpty(old))
                    {
                        string oldFull = Path.GetFullPath(old).TrimEnd('\\'), mdFull = Path.GetFullPath(md).TrimEnd('\\');
                        string game = Path.GetFullPath(g.Folder).TrimEnd('\\');
                        string cand = null;
                        // inside the old game folder ("<game>\mods_off...") or next to it ("<game> - mods_off..."): same name at the new place
                        if (mdFull.StartsWith(oldFull + "\\", StringComparison.OrdinalIgnoreCase) ||
                            (mdFull.StartsWith(oldFull + " - ", StringComparison.OrdinalIgnoreCase) && SamePath(Path.GetDirectoryName(mdFull), Path.GetDirectoryName(oldFull))))
                            cand = game + mdFull.Substring(oldFull.Length);
                        if (cand != null && Directory.Exists(cand)) return cand;
                    }
                }
                catch { }
            }
            string inside = Path.Combine(bak, "mods");
            return Directory.Exists(inside) ? inside : null;
        }

        private static bool SamePath(string a, string b)
        {
            try { return Path.GetFullPath(a).TrimEnd('\\').Equals(Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        // Things that make GTA V load mods: every *.asi, loader DLLs GTA never ships in its folder, and mod logs.
        private static readonly string[] ProxyDlls = { "dinput8.dll", "xinput1_4.dll", "xinput1_3.dll", "dsound.dll", "version.dll", "winmm.dll" };
        private static readonly string[] ModLogs = { "ScriptHookV.log", "ScriptHookVDotNet.log", "asiloader.log", "ScriptHookVDotNet2.xml", "ScriptHookVDotNet3.xml" };

        private static List<string> ModItems(GameInstall g)
        {
            var items = new List<string>();
            Action<string> add = name => { if (File.Exists(Path.Combine(g.Folder, name)) && !items.Contains(name, StringComparer.OrdinalIgnoreCase)) items.Add(name); };
            foreach (string f in ModLoaderFiles) add(f);
            // launch-option files count only while they turn BattlEye off; the user's other options stay
            foreach (string f in ArgFiles) if (HasBattlEyeOff(Path.Combine(g.Folder, f))) add(f);
            foreach (string f in Directory.GetFiles(g.Folder, "*.asi"))
            {
                // each plugin with its own settings and log (RageOpenV.ini, HeapAdjuster.ini, ...)
                string b = Path.GetFileNameWithoutExtension(f);
                add(Path.GetFileName(f)); add(b + ".ini"); add(b + ".log");
            }
            foreach (string f in ProxyDlls) add(f);
            foreach (string f in ModMarkers) add(f);
            foreach (string f in ModLogs) add(f);
            return items;
        }

        /// <summary>ModItems plus files a backup already holds a copy of (e.g. a plugin's .ini whose .asi went in an
        /// earlier run that didn't finish). Launch-option files only count while they turn BattlEye off.</summary>
        private static List<string> ModItemsWithBackup(GameInstall g, string bak)
        {
            List<string> items = ModItems(g);
            if (bak == null || !Directory.Exists(bak)) return items;
            foreach (string f in Directory.GetFiles(bak).Select(Path.GetFileName))
                if (!f.Equals("manifest.txt", StringComparison.OrdinalIgnoreCase) && !ArgFiles.Contains(f, StringComparer.OrdinalIgnoreCase) &&
                    File.Exists(Path.Combine(g.Folder, f)) && !items.Contains(f, StringComparer.OrdinalIgnoreCase)) items.Add(f);
            return items;
        }

        // Inside the game folder (always the same drive, so renaming is instant) the game never loads these names.
        private const string ModsOffName = "mods_off_for_GTA_Online", ModsParkedName = "mods_set_aside_";

        private static string Unused(string path)
        {
            return Directory.Exists(path) || File.Exists(path) ? path + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") : path;
        }

        /// <summary>Places for a mods folder, best first: the backup (when it is on the game's drive), next to the game
        /// folder - outside it, so uninstalling the game never deletes the cars - and inside it as the last resort.
        /// All are on the game's drive (a rename, instant), so a few GB never have to be copied between drives.</summary>
        private static List<string> ModsTargets(GameInstall g, string bak, string name)
        {
            var t = new List<string>();
            string game = Path.GetFullPath(g.Folder).TrimEnd('\\');
            if (bak != null && Path.GetPathRoot(game).Equals(Path.GetPathRoot(Path.GetFullPath(bak)), StringComparison.OrdinalIgnoreCase))
                t.Add(Unused(Path.Combine(bak, "mods")));
            if (!string.IsNullOrEmpty(Path.GetDirectoryName(game))) t.Add(Unused(game + " - " + name));
            t.Add(Unused(Path.Combine(game, name)));
            return t;
        }

        /// <summary>Moves a folder to the first target that works (a link to another drive, or no rights next to the
        /// game folder, make one fail); returns where it went.</summary>
        private static string MoveToFirst(string from, List<string> targets)
        {
            Exception last = null;
            foreach (string to in targets)
            {
                try { Directory.Move(from, to); return to; }
                catch (IOException ex) { last = ex; }
                catch (UnauthorizedAccessException ex) { last = ex; }
            }
            throw last ?? new IOException(L.F("No place to move {0}", from));
        }

        /// <summary>Mods folders the game doesn't load (renamed for GTA Online, or set aside), inside or next to the game folder.</summary>
        private static List<string> SetAsideModsDirs(GameInstall g)
        {
            var r = new List<string>();
            Func<string, bool> ours = n => n.StartsWith(ModsOffName, StringComparison.OrdinalIgnoreCase) || n.StartsWith(ModsParkedName, StringComparison.OrdinalIgnoreCase);
            try { r.AddRange(Directory.GetDirectories(g.Folder).Where(d => ours(Path.GetFileName(d)))); } catch { }
            try
            {
                string game = Path.GetFullPath(g.Folder).TrimEnd('\\'), prefix = Path.GetFileName(game) + " - ";
                r.AddRange(Directory.GetDirectories(Path.GetDirectoryName(game))
                    .Where(d => Path.GetFileName(d).StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && ours(Path.GetFileName(d).Substring(prefix.Length))));
            }
            catch { }
            return r;
        }

        /// <summary>RestoreFile's rule: a different .dll/.asi version wins by version, anything else by date.</summary>
        private static bool FirstIsNewer(string a, string b)
        {
            string ext = Path.GetExtension(a).ToLowerInvariant();
            Version va = ParseVer(FileVer(a)), vb = ParseVer(FileVer(b));
            if ((ext == ".dll" || ext == ".asi") && (va.Major > 0 || vb.Major > 0) && va != vb) return va > vb;
            return File.GetLastWriteTimeUtc(a) > File.GetLastWriteTimeUtc(b);
        }

        /// <summary>Copies a game file into the backup without replacing a saved copy that is newer, or the saved settings.</summary>
        private void SaveIntoBackup(string src, string dst)
        {
            if (File.Exists(dst) && (Path.GetFileName(dst).Equals("KhmerVoice.ini", StringComparison.OrdinalIgnoreCase) || !FirstIsNewer(src, dst)))
            {
                if (new FileInfo(src).Length != new FileInfo(dst).Length) Log(L.F("Kept the saved {0} (the backup's copy is newer or holds your settings)", Path.GetFileName(dst)));
                return;
            }
            CopyOver(src, dst);
        }

        private void SaveDirIntoBackup(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string f in Directory.GetFiles(from)) SaveIntoBackup(f, Path.Combine(to, Path.GetFileName(f)));
            foreach (string d in Directory.GetDirectories(from)) SaveDirIntoBackup(d, Path.Combine(to, Path.GetFileName(d)));
        }

        private static int CountPacks(string modsDir)
        {
            try { string dp = Path.Combine(modsDir, "update", "x64", "dlcpacks"); return Directory.Exists(dp) ? Directory.GetDirectories(dp).Length : 0; }
            catch { return 0; }
        }

        private static bool HasNoFiles(string dir)
        {
            try { return !Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Any(); } catch { return false; }
        }

        private static void ClearReadOnly(string file)
        {
            try
            {
                if (!File.Exists(file)) return;
                FileAttributes a = File.GetAttributes(file);
                if ((a & FileAttributes.ReadOnly) != 0) File.SetAttributes(file, a & ~FileAttributes.ReadOnly);
            }
            catch { }
        }

        private static void ClearReadOnlyTree(string dir)
        {
            try { foreach (string f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)) ClearReadOnly(f); } catch { }
            try
            {
                foreach (string d in Directory.EnumerateDirectories(dir, "*", SearchOption.AllDirectories).Concat(new[] { dir }))
                {
                    var info = new DirectoryInfo(d);
                    if ((info.Attributes & FileAttributes.ReadOnly) != 0) info.Attributes &= ~FileAttributes.ReadOnly;
                }
            }
            catch { }
        }

        private static void CopyOver(string src, string dst)
        {
            ClearReadOnly(dst);
            File.Copy(src, dst, true);
        }

        /// <summary>Takes the BattlEye-off flags out of a launch-option file and keeps the user's other options.</summary>
        private static void StripBattlEyeOff(string file)
        {
            ClearReadOnly(file);
            var rest = File.ReadAllText(file).Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                           .Where(t => !BattlEyeOffArgs.Any(a => a.Equals(t, StringComparison.OrdinalIgnoreCase))).ToList();
            if (rest.Count == 0) File.Delete(file); else File.WriteAllText(file, string.Join(" ", rest), new UTF8Encoding(false));
        }

        private bool EnsureModToolsClosed()
        {
            var open = ModTools.Where(n => Process.GetProcessesByName(n).Length > 0).ToList();
            if (open.Count == 0) return true;
            MessageBox.Show(this, L.F("Close {0} first - it keeps the mods folder open.", string.Join(", ", open)), Text);
            return false;
        }

        private void RemoveMods()
        {
            GameInstall g = Game;
            if (g == null || !EnsureClosed()) return;
            string gameFull = Path.GetFullPath(g.Folder).TrimEnd('\\') + "\\";
            if ((Path.GetFullPath(AppFolder).TrimEnd('\\') + "\\").StartsWith(gameFull, StringComparison.OrdinalIgnoreCase))
            {
                Log(L.T("This app is inside the game folder. Move the KhmerVoice_Manager folder somewhere else (e.g. Desktop) first."));
                return;
            }
            string bak = BackupFolder(g);
            string existing = GetExistingBackup(g);
            if (existing != null && !SamePath(existing, bak))
            {
                Log(L.F("Your mods are in an older backup ({0}). Press 'Put mods back' first.", existing));
                return;
            }
            // a backup that is already there (an earlier removal that didn't finish) gets the rest added to it
            List<string> items = ModItemsWithBackup(g, existing);
            bool scripts = Directory.Exists(g.Scripts);
            string modsDir = Path.Combine(g.Folder, "mods");
            string saved = existing != null ? SavedModsDir(bak, g) : null;
            bool mods = Directory.Exists(modsDir) && saved == null;
            if (Directory.Exists(modsDir) && saved != null)
                Log(L.F("A mods folder is already saved for GTA Online ({0}), so the game's mods folder stays. Press 'Put mods back' first, then remove again.", saved));
            if (mods && !EnsureModToolsClosed()) return;
            if (items.Count == 0 && !scripts && !mods)
            {
                Log(existing != null ? L.T("Mods are already removed for GTA Online.") : L.T("No mod files found in the game folder."));
                return;
            }
            List<string> modsTargets = mods ? ModsTargets(g, bak, ModsOffName) : null;
            string msg = L.F("Move these out of the game folder for GTA Online?\r\n\r\n{0}\r\n\r\nThey go to:\r\n{1}", string.Join(", ", items) + (scripts ? ", scripts\\" : ""), bak);
            if (mods) msg += "\r\n\r\n" + L.F("The mods folder (your add-on cars) goes to:\r\n{0}", modsTargets[0]);
            if (MessageBox.Show(this, msg, Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;

            try { Directory.CreateDirectory(bak); }
            catch (Exception ex) { Log(L.F("Couldn't create the backup folder {0}: {1}", bak, ex.Message)); return; }
            string manifestFile = Path.Combine(bak, "manifest.txt");
            var done = new List<string>();
            var failed = new List<string>();
            var before = (ManifestValue(bak, "Moved") ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
            string savedAt = saved;
            Action writeManifest = () =>
            {
                var lines = new List<string> { "GameFolder=" + g.Folder };
                if (savedAt != null) lines.Add("ModsDir=" + savedAt);
                lines.Add("Moved=" + string.Join("|", before.Concat(done).Distinct(StringComparer.OrdinalIgnoreCase)));
                File.WriteAllLines(manifestFile, lines, new UTF8Encoding(false));
            };
            Action<string, Action> attempt = (name, work) =>
            {
                try { work(); done.Add(name); }
                catch (Exception ex) { failed.Add(name + " (" + ex.Message + ")"); }
            };
            try
            {
                // 1. BattlEye first: whatever fails later, GTA Online is never left with BattlEye switched off
                foreach (string f in items.Where(i => ArgFiles.Contains(i, StringComparer.OrdinalIgnoreCase)))
                    attempt(f, () => { string src = Path.Combine(g.Folder, f); CopyOver(src, Path.Combine(bak, f)); StripBattlEyeOff(src); });

                // 2. the mods folder: a single rename on the same drive, recorded before it moves
                if (mods)
                {
                    attempt("mods\\", () =>
                    {
                        Exception last = null;
                        foreach (string to in modsTargets)
                        {
                            savedAt = to; writeManifest();   // recorded before the move, so 'Put mods back' always finds it
                            try { Directory.Move(modsDir, to); last = null; break; }
                            catch (IOException ex) { last = ex; }                  // e.g. the game folder is a link to another drive
                            catch (UnauthorizedAccessException ex) { last = ex; }  // e.g. no rights next to the game folder
                        }
                        if (last != null) throw last;
                        Log(L.F("Moved the mods folder (add-on cars) to {0}", savedAt));
                        if (savedAt.StartsWith(gameFull, StringComparison.OrdinalIgnoreCase))
                            Log(L.T("Note: it is inside the game folder - uninstalling or reinstalling the game would delete it."));
                    });
                    if (!done.Contains("mods\\")) savedAt = null;
                }

                // 3. loaders, plugins with their settings, marker files, logs
                foreach (string f in items.Where(i => !ArgFiles.Contains(i, StringComparer.OrdinalIgnoreCase)))
                    attempt(f, () => { string src = Path.Combine(g.Folder, f); SaveIntoBackup(src, Path.Combine(bak, f)); ClearReadOnly(src); File.Delete(src); });

                // 4. the scripts folder (KhmerVoice and any other scripts)
                if (scripts)
                    attempt("scripts\\", () => { SaveDirIntoBackup(g.Scripts, Path.Combine(bak, "scripts")); ClearReadOnlyTree(g.Scripts); Directory.Delete(g.Scripts, true); });
            }
            finally
            {
                try
                {
                    if (done.Count == 0 && existing == null)
                    {
                        // nothing moved: leave no backup that would look like "mods removed" (copies stay if any)
                        if (File.Exists(manifestFile)) File.Delete(manifestFile);
                        if (!Directory.EnumerateFileSystemEntries(bak).Any()) Directory.Delete(bak);
                    }
                    else writeManifest();
                }
                catch (Exception ex) { failed.Add("manifest.txt (" + ex.Message + ")"); }
            }

            if (done.Count > 0) Log(L.F("Moved {0} mod item(s) out of the game folder. Backup: {1}", done.Count, bak));
            if (failed.Count > 0)
                Log(L.F("Couldn't move: {0}. Close any program using these files (or run this app as administrator) and press 'Remove mods' again.", string.Join("; ", failed)));
            // anything that could still load mods?
            var left = ModItemsWithBackup(g, Directory.Exists(bak) ? bak : null).Where(f => !ModLogs.Contains(f, StringComparer.OrdinalIgnoreCase)).ToList();
            if (Directory.Exists(modsDir)) left.Add("mods\\");
            if (Directory.Exists(g.Scripts)) left.Add("scripts\\");
            if (left.Count > 0) Log(L.F("WARNING - still in the game folder, remove before GTA Online: {0}", string.Join(", ", left)));
            Log(L.Pick("Now turn BattlEye ON in the Rockstar Games Launcher before GTA Online.", "ឥឡូវនេះ បើក BattlEye វិញនៅក្នុង Rockstar Games Launcher មុនលេង GTA Online។"));
            RefreshAll();
        }

        private void RestoreMods()
        {
            GameInstall g = Game;
            if (g == null || !EnsureClosed()) return;
            string bak = GetExistingBackup(g) ?? FindOrphanBackup(g);
            if (bak == null) { Log(L.T("No GTA Online backup found for this game.")); return; }
            string folder = ManifestValue(bak, "GameFolder");
            if (!string.IsNullOrEmpty(folder) && !SamePath(folder, g.Folder) &&
                MessageBox.Show(this, L.F("This backup came from\r\n{0}\r\nPut it into\r\n{1} anyway?", folder, g.Folder), Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            string recorded = ManifestValue(bak, "ModsDir");
            string modsFrom = SavedModsDir(bak, g);
            if (modsFrom != null && !EnsureModToolsClosed()) return;
            string modsTo = Path.Combine(g.Folder, "mods");
            // folders only rename within one drive; a saved mods folder on another drive must be moved by hand
            bool otherDrive = modsFrom != null && !Path.GetPathRoot(Path.GetFullPath(modsFrom)).Equals(Path.GetPathRoot(Path.GetFullPath(g.Folder)), StringComparison.OrdinalIgnoreCase);
            bool useSaved = true;
            if (modsFrom != null && !otherDrive && Directory.Exists(modsTo) && !HasNoFiles(modsTo))
            {
                // two mods folders: the user chooses; the other one is only renamed, never deleted
                DialogResult ans = MessageBox.Show(this,
                    L.F("The game already has a mods folder ({0} add-on pack(s)).\r\n" +
                    "Your saved mods folder has {1} add-on pack(s).\r\n\r\n" +
                    "Yes = use your saved one\r\nNo = keep the one in the game\r\n\r\n" +
                    "The other one is set aside next to the game folder (\"{2} - {3}<date>\"). Nothing is deleted.",
                    CountPacks(modsTo), CountPacks(modsFrom), Path.GetFileName(Path.GetFullPath(g.Folder).TrimEnd('\\')), ModsParkedName),
                    Text, MessageBoxButtons.YesNoCancel);
                if (ans == DialogResult.Cancel) return;
                useSaved = ans == DialogResult.Yes;
            }
            var failed = new List<string>();
            int n = 0;
            try
            {
                bool modsWaiting = false;
                if (modsFrom != null && otherDrive)
                {
                    modsWaiting = true;
                    Log(L.F("Your saved add-on cars are on another drive: {0}. Move that folder into {1}" +
                        " yourself and name it 'mods' (or move the game back), then press 'Put mods back' again.", modsFrom, g.Folder));
                }
                else if (modsFrom != null)
                {
                    try
                    {
                        if (Directory.Exists(modsTo) && HasNoFiles(modsTo)) Directory.Delete(modsTo, true);   // an empty leftover folder
                        var park = ModsTargets(g, null, ModsParkedName + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
                        if (!Directory.Exists(modsTo))
                        {
                            Directory.Move(modsFrom, modsTo);
                            Log(L.T("Put the mods folder (add-on cars) back."));
                        }
                        else if (useSaved)
                        {
                            string parked = MoveToFirst(modsTo, park);
                            try { Directory.Move(modsFrom, modsTo); }
                            catch { try { Directory.Move(parked, modsTo); } catch { } throw; }   // never leave the game without its mods folder
                            Log(L.F("Put your saved mods folder back. The other one is now {0} (the game doesn't load it).", parked));
                        }
                        else
                        {
                            string parked = MoveToFirst(modsFrom, park);
                            Log(L.F("Kept the game's mods folder. Your saved one is now {0} (the game doesn't load it).", parked));
                        }
                        n++;
                    }
                    catch (Exception ex)
                    {
                        modsWaiting = Directory.Exists(modsFrom);
                        failed.Add(L.F("mods folder ({0})", ex.Message));
                    }
                }
                else if (!string.IsNullOrEmpty(recorded))
                {
                    // the record says where the cars went, but they aren't there: say so, and keep a note of it
                    Log(L.F("WARNING - your saved mods folder was recorded at {0} but isn't there now. Look for it (or a '{1}' folder) and name it 'mods' in the game folder.", recorded, ModsOffName));
                    try { File.AppendAllText(Path.Combine(BackupRoot, "missing_mods_folders.txt"), DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "  " + recorded + "\r\n"); } catch { }
                }
                foreach (string src in Directory.GetFiles(bak))
                {
                    string name = Path.GetFileName(src);
                    if (name.Equals("manifest.txt", StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        if (ArgFiles.Contains(name, StringComparer.OrdinalIgnoreCase))
                        {
                            // only turn BattlEye off again if this file did it before
                            if (HasBattlEyeOff(src)) AddArgs(Path.Combine(g.Folder, name));
                            ClearReadOnly(src); File.Delete(src);
                        }
                        else RestoreFile(src, Path.Combine(g.Folder, name));
                        n++;
                    }
                    catch (Exception ex) { failed.Add(name + " (" + ex.Message + ")"); }
                }
                string bs = Path.Combine(bak, "scripts");
                if (Directory.Exists(bs))
                {
                    try { RestoreDir(bs, g.Scripts); n++; }
                    catch (Exception ex) { failed.Add("scripts (" + ex.Message + ")"); }
                }
                // the backup goes only when nothing but its manifest is left, and the mods folder isn't still waiting
                var rest = Directory.EnumerateFileSystemEntries(bak).Where(e => !Path.GetFileName(e).Equals("manifest.txt", StringComparison.OrdinalIgnoreCase)).ToList();
                if (rest.Count == 0 && !modsWaiting && (modsFrom == null || !Directory.Exists(modsFrom))) Directory.Delete(bak, true);
                else Log(L.F("Still in the backup: {0}  -  {1}", string.Join(", ", rest.Select(Path.GetFileName)), bak));
                if (n > 0) Log(L.F("Put back {0} mod item(s). BattlEye must be off for Story Mode mods (args.txt does that).", n));
                if (failed.Count > 0) Log(L.F("Couldn't put back: {0}. Close any program using these files and press 'Put mods back' again.", string.Join("; ", failed)));
            }
            catch (Exception ex) { Log(L.F("Couldn't restore all mods: {0} - the rest is still in {1}", ex.Message, bak)); }
            RefreshAll();
        }

        /// <summary>Restores one file, but never replaces a newer one (e.g. a Script Hook V updated after a game patch).</summary>
        private void RestoreFile(string src, string dst)
        {
            bool keepBackup = true;
            if (File.Exists(dst))
            {
                string ext = Path.GetExtension(dst).ToLowerInvariant();
                Version vb = ParseVer(FileVer(src)), vg = ParseVer(FileVer(dst));
                if ((ext == ".dll" || ext == ".asi") && (vb.Major > 0 || vg.Major > 0) && vb != vg) keepBackup = vb > vg;
                else keepBackup = File.GetLastWriteTimeUtc(src) > File.GetLastWriteTimeUtc(dst);
                if (Path.GetFileName(dst).Equals("KhmerVoice.ini", StringComparison.OrdinalIgnoreCase)) keepBackup = true;   // the user's settings
            }
            if (keepBackup) CopyOver(src, dst);
            else Log(L.F("Kept the newer {0} already in the game folder", Path.GetFileName(dst)));
            ClearReadOnly(src);
            File.Delete(src);
            if (Path.GetFileName(dst).Equals("KhmerVoice.ini", StringComparison.OrdinalIgnoreCase) && File.Exists(ModIni)) MergeIni(ModIni, dst);
        }

        private void RestoreDir(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string f in Directory.GetFiles(from)) RestoreFile(f, Path.Combine(to, Path.GetFileName(f)));
            foreach (string d in Directory.GetDirectories(from)) RestoreDir(d, Path.Combine(to, Path.GetFileName(d)));
            Directory.Delete(from, true);
        }

        private static void CopyDir(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string f in Directory.GetFiles(from)) CopyOver(f, Path.Combine(to, Path.GetFileName(f)));
            foreach (string d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
        }

        // ---------------------------------------------------------------- tasks & log

        private void RunTask(string file, string args, string workDir)
        {
            if (_task != null && !_task.HasExited) { Log(L.T("Another task is still running.")); return; }
            try
            {
                var psi = new ProcessStartInfo(file, args)
                {
                    UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = workDir,
                    RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
                };
                psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
                var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
                p.OutputDataReceived += (s, e) => { if (e.Data != null) Log(e.Data); };
                p.ErrorDataReceived += (s, e) => { if (e.Data != null) Log(e.Data); };
                p.Exited += (s, e) => BeginInvoke(new Action(() =>
                {
                    Log(L.F("Task finished (exit code {0}).", p.ExitCode));
                    SetBusy(false);
                    RefreshAll();
                }));
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                _task = p;
                SetBusy(true);
                Log(L.F("Started: {0} {1}", Path.GetFileName(file), args));
            }
            catch (Exception ex) { Log(L.F("Couldn't start the task: {0}", ex.Message)); }
        }

        private void KillTask()
        {
            if (_task == null || _task.HasExited) return;
            try { Process.Start(new ProcessStartInfo("taskkill", "/PID " + _task.Id + " /T /F") { CreateNoWindow = true, UseShellExecute = false }); }
            catch { }
        }

        private void SetBusy(bool busy)
        {
            foreach (Button b in _busyButtons) b.Enabled = !busy;
        }

        private void Log(string line)
        {
            if (line.Contains("it/s]") || line.Contains("s/it]") || line.Contains("%|")) return;   // progress-bar noise
            if (InvokeRequired) { BeginInvoke(new Action<string>(Log), line); return; }
            foreach (var run in Theme.SplitCjk(DateTime.Now.ToString("HH:mm:ss  ") + line + Environment.NewLine))
            {
                _log.SelectionStart = _log.TextLength;
                _log.SelectionLength = 0;
                _log.SelectionFont = run.Value ? Theme.CjkFontFor(_log.Font) : _log.Font;
                _log.SelectionColor = _log.ForeColor;
                _log.AppendText(run.Key);
            }
            Theme.ScrollToEnd(_log);
            if (_logBox != null && !_logBox.Visible) SetLogOpen(true);
        }

        private static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }

        private static void OpenFolder(string folder)
        {
            try { Process.Start(new ProcessStartInfo("explorer.exe", "\"" + folder + "\"")); } catch { }
        }
    }
}
