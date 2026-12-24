// KhmerVoice Manager - the Cars page: paste a gta5-mods.com car link, download it in the browser, and the Manager
// picks the file up, checks it against the page's fingerprint, unpacks it, finds the spawn name, keeps it in a
// Cars list and adds it to the in-game Spawn menu. "Install into game" puts it into the game with ModDropV's
// command-line installer (mdvctl.exe, a separate free download that converts older cars to the Enhanced format).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace KhmerVoiceManager
{
    internal sealed partial class MainForm
    {
        private enum CarMatch { No, Yes, Older, Unsure }

        private TextBox _carLink;
        private ModernButton _carGet, _carImport, _carStop;
        private Control _carStatus;
        private FlowLayoutPanel _carRows;
        private Timer _carPoll;
        private CarPage _carPending;
        private DateTime _carWatchUntil;
        private bool _carBusy;
        private HashSet<string> _carSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);              // "path|length|time" already looked at
        private readonly Dictionary<string, DateTime> _carSizeSince = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);   // "path|length" -> first seen
        private readonly Dictionary<string, DateTime> _carUnsureSince = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);

        private Control BuildCarsPage()
        {
            Panel body;
            Panel page = NewPage("Cars", "ឡាន", "Add cars and paint jobs from gta5-mods.com. The Manager gets the file, checks it, finds what it is for and puts it into the game with ModDropV's installer.",
                                 out body, "បន្ថែមឡាន និងពណ៌ឡាន (paint job) ពី gta5-mods.com។ កម្មវិធីនេះយកឯកសារ ពិនិត្យវា រកមើលថាវាសម្រាប់អ្វី ហើយដំឡើងវាចូលហ្គេម ដោយប្រើកម្មវិធីដំឡើងរបស់ ModDropV។");
            Font groupFont = UiFont("Google Sans Medium", 12.5f);

            // "Add a car": the link box, Get car, Import a file
            var add = new Card { Fill = Theme.Panel, Radius = 12, Padding = new Padding(22, 16, 22, 14), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 0, 0, 16) };
            var addStack = Stack(Theme.Panel, new Padding(0));   // not docked: the card grows with it when the status needs more lines
            addStack.Location = new Point(add.Padding.Left, add.Padding.Top);   // (a docked child got the card's padding by itself)
            var head = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Panel, Margin = new Padding(0, 0, 0, 10) };
            head.Controls.Add(Text1(L.Pick("Add a car", "បន្ថែមឡាន"), groupFont, Theme.Sand));
            addStack.Controls.Add(head);

            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Panel, Margin = new Padding(0) };
            var box = new Card { Fill = Theme.Raised, Radius = 8, Size = new Size(460, 44), Padding = new Padding(12, 0, 12, 0), Margin = new Padding(0, 0, 10, 0) };
            _carLink = new TextBox { BorderStyle = BorderStyle.None, BackColor = Theme.Raised, ForeColor = Theme.Sand, Font = _font, Width = 436, AutoSize = false };
            _carLink.Height = Math.Max(30, _carLink.PreferredHeight);   // Google Sans is taller than Windows' text box expects
            _carLink.Location = new Point(12, (box.Height - _carLink.Height) / 2);
            _carLink.HandleCreated += (s, e) => SendMessage(_carLink.Handle, 0x1501, (IntPtr)1, L.T("Paste a car or paint job link from gta5-mods.com"));   // grey hint text
            _carLink.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; GetCar(); } };
            box.Controls.Add(_carLink);
            row.Controls.Add(box);
            _carGet = MakeButton("Get car", "យកឡាន", (s, e) => GetCar(), ButtonKind.Primary, false);
            _carGet.Margin = new Padding(0, 0, 10, 0);
            row.Controls.Add(_carGet);
            _carImport = MakeButton("Import a file…", "ជ្រើសឯកសារ", (s, e) => ImportCarFile(), ButtonKind.Secondary, false);
            _carImport.Margin = new Padding(0);
            row.Controls.Add(_carImport);
            addStack.Controls.Add(row);

            // where to find things: the site's car and paint job lists open in the browser
            var browse = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Panel, Margin = new Padding(0, 8, 0, 0) };
            browse.Controls.Add(MakeButton("Browse cars", "រកមើលឡាន", (s, e) => OpenUrl("https://www.gta5-mods.com/vehicles"), ButtonKind.Quiet, false));
            browse.Controls.Add(MakeButton("Browse paint jobs", "រកមើលពណ៌ឡាន", (s, e) => OpenUrl("https://www.gta5-mods.com/paintjobs"), ButtonKind.Quiet, false));
            foreach (Control c in browse.Controls) c.Margin = new Padding(0, 0, 8, 0);
            addStack.Controls.Add(browse);
            _carStatus = Text1(L.T("Example: https://www.gta5-mods.com/vehicles/jetour-t2-2024-add-on-fivem-tuning-debadged"), _quietFont, Theme.Muted, 620, new Padding(0, 8, 0, 0));
            addStack.Controls.Add(_carStatus);
            _carStop = MakeButton("Stop waiting", "ឈប់រង់ចាំ", (s, e) => StopCarWatch(L.T("Stopped waiting for the download.")), ButtonKind.Quiet, false);
            _carStop.Margin = new Padding(0, 8, 0, 0);
            _carStop.Visible = false;
            addStack.Controls.Add(_carStop);
            add.Controls.Add(addStack);

            // "Your cars"
            var listHead = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Night, Margin = new Padding(0, 0, 0, 8) };
            listHead.Controls.Add(Text1(L.Pick("Your cars", "ឡានរបស់អ្នក"), groupFont, Theme.Sand));
            _carRows = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = Theme.Night, Margin = new Padding(0) };

            var column = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = Theme.Night, Location = new Point(0, 0), Margin = new Padding(0) };
            column.Controls.AddRange(new Control[] { add, listHead, _carRows });
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Night };
            Theme.DarkNative(scroll);
            scroll.Controls.Add(column);
            scroll.Resize += (s, e) =>
            {
                int w = Math.Max(520, scroll.ClientSize.Width - 4);
                add.MinimumSize = new Size(w, 0); add.MaximumSize = new Size(w, 0);
                int boxW = Math.Max(220, w - add.Padding.Horizontal - _carGet.PreferredSize.Width - _carImport.PreferredSize.Width - 24);
                box.Width = boxW; _carLink.Width = boxW - 24;
                _carStatus.MaximumSize = new Size(Math.Max(240, w - add.Padding.Horizontal), 0);
                foreach (Control c in _carRows.Controls) { c.Width = w; FitCarRow(c, w); }
            };
            body.Controls.Add(scroll);
            FormClosed += (s, e) => StopCarWatch(null);
            FormClosing += (s, e) =>
            {
                // stopping ModDropV's installer half-way could leave the game's archives half-written
                if (_engine != null && !_engine.HasExited)
                {
                    MessageBox.Show(this, L.T("A car is being installed or taken out of the game. Wait until it's done, then close the Manager."), Text);
                    e.Cancel = true;
                }
            };
            Task.Run(() => CarFiles.CleanOldUnpacks());
            return page;
        }

        private void CarStatus(string text)
        {
            _carStatus.Text = text;
            _carStatus.ForeColor = Theme.Sand;
            // a longer message wraps to more lines: let the card and the page below it make room
            for (Control c = _carStatus.Parent; c != null && !(c is ScrollableControl && ((ScrollableControl)c).AutoScroll); c = c.Parent) c.PerformLayout();
        }

        private void InvokeUi(Action a)
        {
            try { if (!IsDisposed && IsHandleCreated) BeginInvoke(a); } catch (InvalidOperationException) { }
        }

        private bool CarsBusy()
        {
            if (!_carBusy) return false;
            CarStatus(L.T("Busy with another car - one moment, then try again."));
            return true;
        }

        private static string FileKey(FileInfo f) { return f.FullName + "|" + f.Length + "|" + f.LastWriteTimeUtc.Ticks; }

        // ---------------------------------------------------------------- getting a car

        private void GetCar()
        {
            if (CarsBusy()) return;
            string url, slug, category;
            if (!CarPage.IsModLink(_carLink.Text, out url, out slug, out category))
            {
                CarStatus(L.T("That isn't a gta5-mods.com car or paint job link. Open its page in your browser and copy the address - it starts with https://www.gta5-mods.com/vehicles/ or https://www.gta5-mods.com/paintjobs/"));
                return;
            }
            StopCarWatch(null);
            // what is in Downloads right now: only files that arrive after this count as new downloads
            var before = new HashSet<string>(CarFiles.DownloadedFiles().Select(FileKey), StringComparer.OrdinalIgnoreCase);
            _carBusy = true;
            CarStatus(L.T("Reading the car's page…"));
            Task.Run(() =>
            {
                CarPage p = null;
                string problem = null;
                try { p = CarPage.Fetch(url, slug); }
                catch (Exception ex) { problem = ex.Message; }
                if (p == null) p = new CarPage { Url = url, Slug = slug, Title = slug, Category = category };
                CarMatch older;
                string found = FindDownloaded(p, out older);
                InvokeUi(() =>
                {
                    _carBusy = false;
                    string about = problem == null
                        ? p.ShortName + (p.Author.Length > 0 ? " " + L.F("by {0}", p.Author) : "") + (p.Version.Length > 0 ? ", " + L.F("version {0}", p.Version) : "") + (p.SizeText.Length > 0 ? ", " + p.SizeText : "") + L.T(".")
                        : L.F("Couldn't read the page ({0}). The file will be recognised by where it came from.", problem);
                    Log(L.F("Car page: {0}", about));
                    if (found != null) { CarStatus(L.F("{0} It's already in your Downloads - checking it.", about)); ImportCar(found, p); return; }
                    if (older == CarMatch.Older) about += " " + L.T("Your Downloads has an older version of this car - download the new one.");
                    StartCarWatch(p, about, before);
                });
            });
        }

        /// <summary>The current version of this car, already in Downloads (newest files first).</summary>
        private static string FindDownloaded(CarPage p, out CarMatch older)
        {
            older = CarMatch.No;
            foreach (FileInfo f in CarFiles.DownloadedFiles().Where(x => CarFiles.LooksLikeModFile(x.FullName)).OrderByDescending(x => x.LastWriteTimeUtc).Take(40))
            {
                CarMatch m = IsThisCar(f.FullName, p);
                if (m == CarMatch.Yes) return f.FullName;
                if (m == CarMatch.Older) older = CarMatch.Older;
            }
            return null;
        }

        private static CarMatch IsThisCar(string file, CarPage p)
        {
            string host = CarFiles.HostUrlOf(file);
            if (host.Length > 0 && !CarFiles.IsFromGta5Mods(host)) return CarMatch.No;   // downloaded from another site
            string slug = CarFiles.SlugFromHostUrl(host);
            if (p.Sha256.Count == 0)
            {
                if (host.Length == 0) return CarMatch.Unsure;   // the browser may not have written its note yet
                return slug == p.Slug ? CarMatch.Yes : CarMatch.No;
            }
            string sha;
            try { sha = CarFiles.Sha256Of(file); } catch { return CarMatch.Unsure; }
            if (sha == p.CurrentSha) return CarMatch.Yes;
            return p.Sha256.Contains(sha) ? CarMatch.Older : CarMatch.No;
        }

        private void StartCarWatch(CarPage p, string about, HashSet<string> before)
        {
            _carPending = p;
            _carSeen = before;
            _carSizeSince.Clear();
            _carUnsureSince.Clear();
            _carPoll = new Timer { Interval = 1000 };
            _carPoll.Tick += (s, e) => CarPollTick();
            _carPoll.Start();
            _carWatchUntil = DateTime.Now.AddMinutes(30);
            _carStop.Visible = true;
            CarStatus(about + " " + L.Pick("Your browser is opening the car's page: press Download there. The Manager picks the file up when it has finished downloading.",
                                           "កម្មវិធីរុករកកំពុងបើកទំព័ររបស់ឡាន៖ ចុច Download នៅទីនោះ។ កម្មវិធីនេះនឹងយកឯកសារដោយខ្លួនឯង នៅពេលទាញយករួចរាល់។"));
            OpenUrl(p.Url);
        }

        private void StopCarWatch(string why)
        {
            if (_carPoll != null) { _carPoll.Stop(); _carPoll.Dispose(); _carPoll = null; }
            _carPending = null;
            if (_carStop != null && !_carStop.IsDisposed) _carStop.Visible = false;
            if (why != null) CarStatus(why);
        }

        /// <summary>Every second while waiting: a new gta5-mods file whose size hasn't changed for 2 seconds is checked.</summary>
        private void CarPollTick()
        {
            if (_carPending == null || _carBusy) return;
            if (DateTime.Now > _carWatchUntil) { StopCarWatch(L.T("Stopped waiting: no download arrived in 30 minutes. Press Get car to try again, or use Import a file…")); return; }
            foreach (FileInfo f in CarFiles.DownloadedFiles())
            {
                if (!CarFiles.LooksLikeModFile(f.FullName) || f.Length == 0) continue;
                string key = FileKey(f);
                if (_carSeen.Contains(key)) continue;
                string sizeKey = f.FullName + "|" + f.Length;
                DateTime since;
                if (!_carSizeSince.TryGetValue(sizeKey, out since)) { _carSizeSince[sizeKey] = DateTime.Now; continue; }
                if ((DateTime.Now - since).TotalSeconds < 2) continue;   // still being written
                CarPage p = _carPending;
                string file = f.FullName;
                _carBusy = true;
                CarStatus(L.F("A file arrived: {0} - checking it…", f.Name));
                Task.Run(() =>
                {
                    CarMatch m = IsThisCar(file, p);
                    InvokeUi(() =>
                    {
                        _carBusy = false;
                        if (!ReferenceEquals(_carPending, p)) return;   // the watch was stopped or replaced meanwhile
                        if (m == CarMatch.Unsure)
                        {
                            // no fingerprint and no "downloaded from" note yet: ask again for 15 seconds before giving up on it
                            DateTime first;
                            if (!_carUnsureSince.TryGetValue(key, out first)) _carUnsureSince[key] = first = DateTime.Now;
                            if ((DateTime.Now - first).TotalSeconds < 15) return;
                        }
                        _carSeen.Add(key);
                        if (m == CarMatch.Yes) { StopCarWatch(null); ImportCar(file, p); return; }
                        CarStatus(m == CarMatch.Older ? L.T("That's an older version of this car - still waiting for the current one…")
                                                      : L.T("That file isn't this car - still waiting for the download…"));
                    });
                });
                return;
            }
        }

        private void ImportCarFile()
        {
            if (CarsBusy()) return;
            using (var dlg = new OpenFileDialog { Title = L.T("Pick a car mod you downloaded"), Filter = L.T("Car mods") + "|*.zip;*.rar;*.7z|" + L.T("All files") + "|*.*", InitialDirectory = CarFiles.DownloadsFolder() })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (CarsBusy()) return;
                StopCarWatch(null);
                ImportCar(dlg.FileName, null);
            }
        }

        /// <summary>Check, unpack, find the spawn name, keep a copy in the Cars list, add it to the Spawn menu.</summary>
        private void ImportCar(string file, CarPage page)
        {
            if (CarsBusy()) return;
            _carBusy = true;
            CarStatus(L.F("Checking and unpacking {0}…", Path.GetFileName(file)));
            Task.Run(() =>
            {
                string error = null;
                CarRecord rec = null;
                bool already = false;
                int skipped = 0;
                var ytdNames = new List<string>();
                string work = Path.Combine(CarFiles.UnpackRoot, Guid.NewGuid().ToString("N").Substring(0, 8));
                try
                {
                    // no page given: a file from gta5-mods.com remembers its page in the browser's "downloaded from" note;
                    // one read of that page gives the car's real name, author and fingerprint
                    if (page == null)
                    {
                        string slug = CarFiles.SlugFromHostUrl(CarFiles.HostUrlOf(file));
                        if (slug != null)
                        {
                            // the note says the file's page name, not whether it's a car or a paint job page: try both
                            if (Environment.GetEnvironmentVariable("KVM_OFFLINE") != "1")
                                foreach (string cat in new[] { "vehicles", "paintjobs" })
                                {
                                    try { page = CarPage.Fetch("https://www.gta5-mods.com/" + cat + "/" + slug, slug); break; }
                                    catch { }
                                }
                            if (page == null) page = new CarPage { Url = "https://www.gta5-mods.com/vehicles/" + slug, Slug = slug, Title = slug };
                        }
                    }
                    string sha = CarFiles.Sha256Of(file);
                    if (page != null && page.Sha256.Count > 0 && !page.Sha256.Contains(sha))
                        throw new InvalidOperationException(L.T("This file doesn't match the car's page (different fingerprint), so it wasn't added."));
                    string id = sha.Substring(0, 12);
                    string folder = Path.Combine(CarRecord.Root, id);
                    rec = CarRecord.Load(folder);
                    already = rec != null;   // already in the list: nothing to unpack, but it still goes into this game's Spawn menu
                    if (!already) {
                    string temp = Path.Combine(work, "x");
                    string err = CarFiles.Extract(file, temp, out skipped);
                    if (err != null) throw new InvalidOperationException(err);
                    string baseName = Regex.Replace(Path.GetFileNameWithoutExtension(file), @"^[0-9a-f]{6}-", "", RegexOptions.IgnoreCase);
                    CarAnalysis an = CarAnalysis.Of(temp, baseName);
                    CarVariant main = an.Main;
                    ytdNames.AddRange(an.YtdNames);
                    // a paint job: from a paint job page, or a file with no car in it but textures / pictures / an OIV
                    bool fromPaintJobPage = page != null && page.IsPaintJob;
                    bool paintJob = fromPaintJobPage || (main == null && skipped == 0 && an.ClearlyPaintJob && (page == null || page.Sha256.Count == 0));
                    if (paintJob)
                    {
                        if (!an.LooksLikePaintJob && main == null) throw new InvalidOperationException(L.T("This file doesn't look like a paint job: no textures (.ytd), pictures or OIV package in it."));
                        if (an.InnerArchives > 0) ytdNames.Clear();   // versions packed inside: ModDropV unpacks them; the vehicle is guessed from the page
                        bool currentPj = page != null && sha == page.CurrentSha;
                        rec = new CarRecord
                        {
                            Id = id, Folder = folder, Sha256 = sha, File = Path.GetFileName(file),
                            Title = page != null && !string.IsNullOrEmpty(page.Title) && page.Title != page.Slug ? page.ShortName : baseName,
                            Author = page != null ? page.Author : "", Version = currentPj ? page.Version : "", PageUrl = page != null ? page.Url : "",
                            Kind = "Paint job", SpawnNames = "", Format = "",
                            Variants = string.Join(", ", new[] { string.Join(", ", an.YtdNames.Select(n => n + ".ytd")), an.Pictures > 0 ? an.Pictures + " picture(s)" : "", an.HasOiv ? "OIV" : "",
                                                                 an.InnerArchives > 0 ? an.InnerArchives + " archive(s) inside" : "" }.Where(x => x.Length > 0)),
                            Added = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                        };
                        Directory.CreateDirectory(folder);
                        File.Copy(file, rec.ArchivePath, true);
                        rec.Save();
                    }
                    else
                    {
                    if (main == null)
                        throw new InvalidOperationException(skipped > 0
                            ? L.F("Couldn't find the car in this file: {0} of its files have names (Khmer, Russian, Chinese…) that Windows' unpacker can't read. Re-pack it as .zip, or install it straight with ModDropV.", skipped)
                            : L.T("This file doesn't look like a car mod: no dlc.rpf, no FiveM folder and no .yft model files."));
                    bool current = page != null && sha == page.CurrentSha;
                    rec = new CarRecord
                    {
                        Id = id, Folder = folder, Sha256 = sha, File = Path.GetFileName(file),
                        Title = page != null && !string.IsNullOrEmpty(page.Title) && page.Title != page.Slug ? page.ShortName : baseName,
                        Author = page != null ? page.Author : "",
                        Version = current ? page.Version : "",
                        PageUrl = page != null ? page.Url : "",
                        Kind = main.Kind, SpawnNames = string.Join(",", main.SpawnNames),
                        Format = main.Enhanced == true ? "Enhanced" : main.Enhanced == false ? "Older" : "Unknown",
                        Variants = string.Join("; ", an.Variants.Select(v => v.Kind + " " + string.Join(",", v.SpawnNames))),
                        Added = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                    };
                    Directory.CreateDirectory(folder);
                    File.Copy(file, rec.ArchivePath, true);
                    rec.Save();
                    }
                    }
                }
                catch (Exception ex) { error = ex is InvalidOperationException ? ex.Message : L.F("Couldn't add the car: {0}", ex.Message); }
                finally { CarFiles.DeleteTree(work); }
                InvokeUi(() =>
                {
                    _carBusy = false;
                    if (error != null) { CarStatus(error); Log(error); return; }
                    if (skipped > 0) Log(L.F("{0} file(s) in {1} have names Windows' unpacker can't read; they were left out of the check (the car file itself is kept whole).", skipped, Path.GetFileName(file)));
                    if (rec.IsPaintJob)
                    {
                        if (!already && rec.ForVehicle.Length == 0)
                        {
                            rec.ForVehicle = GuessVehicle(page, ytdNames);
                            try { rec.Save(); } catch { }
                        }
                        string pmsg = already ? L.F("{0} is already in your Cars list.", rec.Title)
                                    : rec.ForVehicle.Length > 0 ? L.F("Added the paint job {0} for {1}. To put it in the game, press Install into game.", rec.Title, VehicleLabel(rec.ForVehicle))
                                    : L.F("Added the paint job {0}. When you install it, the Manager asks which vehicle it is for if ModDropV can't tell.", rec.Title);
                        CarStatus(pmsg);
                        Log(pmsg);
                        if (!already) _carLink.Text = "";
                        RefreshCars();
                        return;
                    }
                    if (rec.Spawns.Length == 0)
                    {
                        CarStatus(L.F("Added {0}, but its spawn name couldn't be found - check the car's page for it.", rec.Title));
                        RefreshCars();
                        return;
                    }
                    string added = AddCarToSpawnMenu(rec);
                    NoteMenuWanted(rec, added == null ? (GameIni == null ? "1" : FullIni(GameIni)) : "0");
                    string msg = (already ? L.F("{0} is already in your Cars list.", rec.Title) : L.F("Added {0}. Spawn name: {1}.", rec.Title, string.Join(", ", rec.Spawns))) +
                                 (added != null ? " " + (already ? L.F("It's in the game's Spawn menu ({0}).", KeyName("MenuKey")) : L.F("It's in the game's Spawn menu ({0}) once installed.", KeyName("MenuKey")))
                                                : " " + (GameRunning() ? L.T("The Manager adds it to the Spawn menu as soon as it can (close GTA V).")
                                                                       : L.T("It couldn't be added to the Spawn menu yet - see Activity; the Manager tries again."))) +
                                 (already ? "" : " " + L.T("To put it in the game, press Install into game."));
                    CarStatus(msg);
                    Log(msg);
                    if (!already) _carLink.Text = "";
                    RefreshCars();
                });
            });
        }

        // ---------------------------------------------------------------- the Spawn menu (KhmerVoice.ini [Menu] AddonVehicles)
        // The file is read the way ScriptHookVDotNet reads it: "[Menu]" headers with spaces or text after "]" count, the
        // first AddonVehicles in any [Menu] section is the one the game uses, "//" starts a comment, surrounding quotes go.
        // The mod then keeps "Label:spawn" items with a label and a spawn name (CheatMenu.cs LoadMenuSettings).

        /// <summary>The lines of an ini file and the encoding to write it back in (UTF-8 with or without BOM, UTF-16, UTF-32,
        /// or the Windows code page for an old ANSI file, so its accents survive; characters it can't hold become "?").</summary>
        internal static List<string> ReadIniLines(string path, out Encoding enc)
        {
            byte[] b = File.ReadAllBytes(path);
            string text;
            Func<int, bool> at = k => b.Length > k;
            if (at(3) && b[0] == 0xFF && b[1] == 0xFE && b[2] == 0 && b[3] == 0) { enc = new UTF32Encoding(false, true); text = enc.GetString(b, 4, b.Length - 4); }
            else if (at(3) && b[0] == 0 && b[1] == 0 && b[2] == 0xFE && b[3] == 0xFF) { enc = new UTF32Encoding(true, true); text = enc.GetString(b, 4, b.Length - 4); }
            else if (at(2) && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) { enc = new UTF8Encoding(true); text = Encoding.UTF8.GetString(b, 3, b.Length - 3); }
            else if (at(1) && b[0] == 0xFF && b[1] == 0xFE) { enc = Encoding.Unicode; text = enc.GetString(b, 2, b.Length - 2); }
            else if (at(1) && b[0] == 0xFE && b[1] == 0xFF) { enc = Encoding.BigEndianUnicode; text = enc.GetString(b, 2, b.Length - 2); }
            else
            {
                try { text = new UTF8Encoding(false, true).GetString(b); enc = new UTF8Encoding(false); }
                catch (DecoderFallbackException)
                {
                    enc = Encoding.GetEncoding(Encoding.Default.CodePage, new EncoderReplacementFallback("?"), new DecoderReplacementFallback("?"));
                    text = enc.GetString(b);
                }
            }
            var lines = Regex.Split(text, "\r\n|\n|\r").ToList();
            if (lines.Count > 0 && lines[lines.Count - 1].Length == 0) lines.RemoveAt(lines.Count - 1);
            return lines;
        }

        private static bool IsUnicode(Encoding enc) { return enc is UTF8Encoding || enc is UnicodeEncoding || enc is UTF32Encoding; }

        /// <summary>The section a header line opens (ScriptHookVDotNet's rule), or null when the line isn't a header.</summary>
        private static string IniSection(string line)
        {
            string t = line.Trim();
            return t.StartsWith("[") && t.Contains("]") ? t.Substring(1, t.IndexOf(']') - 1).Trim() : null;
        }

        /// <summary>The line the game reads [Menu] AddonVehicles from (the first one in any [Menu] section), or -1.</summary>
        private static int FindAddonLine(List<string> lines)
        {
            string section = "";
            for (int i = 0; i < lines.Count; i++)
            {
                string t = lines[i].Trim();
                if (t.Length == 0 || t.StartsWith(";") || t.StartsWith("//")) continue;
                string sec = IniSection(t);
                if (sec != null) { section = sec; continue; }
                int eq = t.IndexOf('=');
                if (eq > 0 && section.Equals("Menu", StringComparison.OrdinalIgnoreCase) && t.Substring(0, eq).Trim().Equals("AddonVehicles", StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        /// <summary>The items and any "// comment" of the AddonVehicles line at index i (none when i is -1).
        /// Items that are only quote marks are dropped: written back alone they would make the file unreadable for the game.</summary>
        private static List<string> ReadAddon(List<string> lines, int i, out string comment)
        {
            comment = "";
            if (i < 0) return new List<string>();
            string v = lines[i].Substring(lines[i].IndexOf('=') + 1).Trim();
            int c = v.IndexOf("//", StringComparison.Ordinal);
            if (c >= 0) { comment = v.Substring(c).Trim(); v = v.Substring(0, c); }
            v = v.Trim();
            if (v.Length >= 2 && v[0] == '"' && v[v.Length - 1] == '"') v = v.Substring(1, v.Length - 2);   // the game drops surrounding quotes
            return v.Split(';').Select(x => x.Trim()).Where(x => x.Trim('"', ' ').Length > 0).ToList();
        }

        /// <summary>The items the game itself gets from line i: ScriptHookVDotNet cuts the value one character before "//",
        /// trims it and drops surrounding quotes; the mod keeps "Label:spawn" items. Null when the game can't read the line
        /// at all (it would ignore every KhmerVoice setting).</summary>
        private static List<string> GameItems(List<string> lines, int i)
        {
            if (i < 0) return new List<string>();
            string v = lines[i].Substring(lines[i].IndexOf('=') + 1).Trim();
            int c = v.IndexOf("//", StringComparison.Ordinal);
            if (c == 0) return null;
            if (c > 0) v = v.Substring(0, c - 1).Trim();
            if (v.StartsWith("\"") && v.EndsWith("\"")) { if (v.Length < 2) return null; v = v.Substring(1, v.Length - 2); }
            return v.Split(';').Select(x => x.Trim()).Where(x => ItemSpawn(x) != null).ToList();
        }

        /// <summary>Writes the list back to line i (or adds the key to the first [Menu] section, or adds the section) and
        /// returns the line's index. A comment stays after the list; with an empty list it moves to a "; ..." line above,
        /// because the game can't read a value that is only a // comment.</summary>
        private static int WriteAddon(List<string> lines, int i, List<string> items, string comment)
        {
            comment = (comment ?? "").Trim();
            string value = items.Count > 0 ? string.Join(";", items) + (comment.Length > 0 ? " " + comment : "") : "";
            if (i >= 0) lines[i] = lines[i].Substring(0, lines[i].IndexOf('=') + 1) + value;
            else
            {
                int head = lines.FindIndex(l => "Menu".Equals(IniSection(l), StringComparison.OrdinalIgnoreCase));
                if (head < 0)
                {
                    if (lines.Count > 0 && lines[lines.Count - 1].Trim().Length > 0) lines.Add("");
                    lines.Add("[Menu]");
                    head = lines.Count - 1;
                }
                int end = head + 1;
                while (end < lines.Count && IniSection(lines[end]) == null) end++;
                while (end > head + 1 && lines[end - 1].Trim().Length == 0) end--;
                lines.Insert(end, "AddonVehicles=" + value);
                i = end;
            }
            if (items.Count == 0 && comment.Length > 0) { lines.Insert(i, "; " + comment.TrimStart('/').Trim()); i++; }
            return i;
        }

        /// <summary>The spawn name of an item the mod accepts ("Label:spawn"), or null for one it skips.</summary>
        private static string ItemSpawn(string item)
        {
            int c = item.LastIndexOf(':');
            return c > 0 && c < item.Length - 1 ? item.Substring(c + 1).Trim() : null;
        }

        private static string MenuLabel(string title)
        {
            string l = Regex.Replace(title ?? "", @"[\p{C};:=\[\]""]", " ");
            l = Regex.Replace(l, "/{2,}", "/");
            l = Regex.Replace(l, @"\s{2,}", " ").Trim();
            return l.Length > 0 ? (l.Length > 48 ? l.Substring(0, 48).Trim() : l) : "Car";
        }

        private static string FullIni(string ini) { try { return Path.GetFullPath(ini); } catch { return ini; } }

        /// <summary>Adds the car's spawn names to the selected game's Spawn menu; returns the entries it added ("" if none were
        /// needed), or null if it couldn't. What it adds is saved in the car's record first (with the file it went into), so
        /// Remove takes away exactly those. An entry of this car's spawn name waiting to be removed is taken over instead.</summary>
        private string AddCarToSpawnMenu(CarRecord r)
        {
            string ini = GameIni == null ? null : FullIni(GameIni);
            if (ini == null || !File.Exists(ini)) { Log(L.T("Install KhmerVoice first (or put the mods back if they're set aside for GTA Online); then the car can be added to the in-game Spawn menu.")); return null; }
            try { CarRecord disk = r.Folder == null ? null : CarRecord.Load(r.Folder); if (disk != null) foreach (var m in disk.Menu) r.AddMenu(m.Key, m.Value); } catch { }
            var before = r.Menu.ToList();
            try
            {
                Encoding enc;
                List<string> lines = ReadIniLines(ini, out enc);
                int at = FindAddonLine(lines);
                string comment;
                List<string> list = ReadAddon(lines, at, out comment);
                List<string> game = GameItems(lines, at);
                bool repair = game == null || !game.SequenceEqual(list.Where(x => ItemSpawn(x) != null));   // the game reads the line differently
                var present = new HashSet<string>(list.Select(ItemSpawn).Where(x => x != null), StringComparer.OrdinalIgnoreCase);
                string label = MenuLabel(r.Title);
                if (!IsUnicode(enc)) label = MenuLabel(enc.GetString(enc.GetBytes(label)));   // exactly what an old ANSI file can hold

                var pending = LoadPending();
                var adopt = pending.Where(x => string.Equals(FullIni(x.Key), ini, StringComparison.OrdinalIgnoreCase) && list.Contains(x.Value)
                                               && r.Spawns.Contains(ItemSpawn(x.Value) ?? "", StringComparer.OrdinalIgnoreCase)).ToList();
                foreach (var x in adopt) r.AddMenu(ini, x.Value);
                var addedNow = new List<string>();
                foreach (string s in r.Spawns)
                {
                    if (present.Contains(s)) continue;
                    string entry = (r.Spawns.Length > 1 ? label + " (" + s + ")" : label) + ":" + s;
                    list.Add(entry);
                    addedNow.Add(entry);
                    r.AddMenu(ini, entry);
                }
                if (addedNow.Count == 0 && adopt.Count == 0 && !repair) return "";
                if (addedNow.Count > 0 || adopt.Count > 0) r.Save();   // first: if the record can't remember the entries, the menu isn't touched
                if (addedNow.Count > 0 || repair)
                {
                    int line = WriteAddon(lines, at, list, comment);
                    if (GameItems(lines, line) == null) throw new InvalidOperationException(L.T("the new line wouldn't be readable by the game"));
                    CarFiles.WriteAllLinesSafely(ini, lines, enc);
                }
                if (adopt.Count > 0) SavePending(pending.Except(adopt));   // only now: if anything above failed the notes still stand
                if (addedNow.Count > 0) Log(L.F("Spawn menu: added {0}. In the game, press Insert to reload.", string.Join(", ", addedNow)));
                return string.Join(";", addedNow);
            }
            catch (Exception ex)
            {
                if (!r.Menu.SequenceEqual(before)) { r.Menu.Clear(); r.Menu.AddRange(before); try { r.Save(); } catch { } }
                Log(L.F("Couldn't add the car to the Spawn menu: {0}", ex.Message));
                return null;
            }
        }

        /// <summary>Remembers on the car's record whether its Spawn menu entry still has to be written, and into which
        /// KhmerVoice.ini ("1" when no game was selected; "0" when nothing is waiting).</summary>
        private static void NoteMenuWanted(CarRecord r, string v)
        {
            if (r.MenuWanted == v) return;
            r.MenuWanted = v;
            try { r.Save(); } catch { }
        }

        /// <summary>Writes the Spawn menu entries that couldn't be written before: cars noted as waiting, and older records of
        /// cars that are in the game but never got an entry (imported while GTA V held KhmerVoice.ini). Not while GTA V runs.</summary>
        private void AddWaitingMenuEntries(List<CarRecord> cars, List<GameMod> inGame)
        {
            if (Program.Preview || GameRunning() || GameIni == null || !File.Exists(GameIni)) return;
            string ini = FullIni(GameIni);
            foreach (CarRecord r in cars)
            {
                if (r.IsPaintJob || r.Spawns.Length == 0 || r.MenuWanted == "0") continue;
                bool sure;
                bool waiting = r.MenuWanted == "1" || string.Equals(r.MenuWanted, ini, StringComparison.OrdinalIgnoreCase)
                               || (r.MenuWanted == "" && r.Menu.Count == 0 && MatchInGame(r, inGame, out sure) != null && sure);
                if (!waiting) continue;   // waiting for another GTA V: done when that one is selected
                string added = AddCarToSpawnMenu(r);   // logs what it added, or why it couldn't
                if (added != null) NoteMenuWanted(r, "0");
            }
        }

        /// <summary>Takes these exact entries out of one ini. Returns false when nothing needed to change.</summary>
        private static bool RemoveMenuEntries(string ini, ICollection<string> entries)
        {
            if (entries.Count == 0) return false;
            Encoding enc;
            List<string> lines = ReadIniLines(ini, out enc);
            int at = FindAddonLine(lines);
            if (at < 0) return false;
            string comment;
            List<string> list = ReadAddon(lines, at, out comment);
            if (list.RemoveAll(x => entries.Contains(x)) == 0) return false;
            int line = WriteAddon(lines, at, list, comment);
            if (GameItems(lines, line) == null) throw new InvalidOperationException(L.T("the new line wouldn't be readable by the game"));
            CarFiles.WriteAllLinesSafely(ini, lines, enc);
            return true;
        }

        /// <summary>Takes away exactly the entries this car added, from the files it added them to. An entry whose spawn name
        /// another car in the list has stays and is handed to that car. What can't be done now (the file is read-only, or the
        /// mods are set aside for GTA Online) is noted and done later.</summary>
        private bool RemoveCarFromSpawnMenu(CarRecord r, List<CarRecord> others)
        {
            bool ok = true;
            var remove = new List<KeyValuePair<string, string>>();
            foreach (var m in r.Menu)
            {
                string spawn = ItemSpawn(m.Value);
                var heirs = spawn == null ? new List<CarRecord>() : others.Where(o => o.Spawns.Contains(spawn, StringComparer.OrdinalIgnoreCase)).ToList();
                if (heirs.Any(h => h.Owns(m.Key, m.Value))) continue;
                bool handed = false;
                foreach (CarRecord h in heirs)
                {
                    h.AddMenu(m.Key, m.Value);
                    try { h.Save(); handed = true; break; }
                    catch { h.RemoveMenu(m.Key, m.Value); }
                }
                if (!handed) remove.Add(m);   // nobody can take it: out it goes rather than stay with no owner
            }
            foreach (var group in remove.GroupBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
            {
                var entries = new HashSet<string>(group.Select(x => x.Value), StringComparer.Ordinal);
                try
                {
                    if (File.Exists(group.Key)) RemoveMenuEntries(group.Key, entries);
                    else if (!AddPending(group.Key, entries)) ok = false;   // e.g. the mods are set aside for GTA Online: done when they're back
                }
                catch (Exception ex)
                {
                    if (AddPending(group.Key, entries)) Log(L.F("Couldn't update the Spawn menu in {0} now ({1}); the Manager will do it later.", group.Key, ex.Message));
                    else ok = false;
                }
            }
            return ok;
        }

        // ---- removals waiting for an ini that is missing or read-only right now

        private static string PendingFile { get { return Path.Combine(CarRecord.Root, "menu_pending.txt"); } }

        private static List<KeyValuePair<string, string>> LoadPending()
        {
            try
            {
                if (!File.Exists(PendingFile)) return new List<KeyValuePair<string, string>>();
                return File.ReadAllLines(PendingFile).Select(l => l.Split('\t')).Where(x => x.Length == 2 && x[0].Length > 0 && x[1].Length > 0)
                           .Select(x => new KeyValuePair<string, string>(x[0], x[1])).ToList();
            }
            catch { return new List<KeyValuePair<string, string>>(); }
        }

        private static bool SavePending(IEnumerable<KeyValuePair<string, string>> items)
        {
            try
            {
                var lines = items.Select(x => x.Key + "\t" + x.Value).Distinct().ToList();
                if (lines.Count == 0) { if (File.Exists(PendingFile)) File.Delete(PendingFile); return true; }
                Directory.CreateDirectory(CarRecord.Root);
                CarFiles.WriteAllLinesSafely(PendingFile, lines, new UTF8Encoding(false));
                return true;
            }
            catch { return false; }
        }

        private static bool AddPending(string ini, IEnumerable<string> entries)
        {
            return SavePending(LoadPending().Concat(entries.Select(e => new KeyValuePair<string, string>(ini, e))));
        }

        /// <summary>Does the noted removals whose ini is back and writable. An entry a listed car owns, or one whose spawn name
        /// a listed car has (the car was imported again meanwhile), stays: that car takes it over.</summary>
        private void ApplyPendingMenuRemovals(List<CarRecord> cars)
        {
            if (Program.Preview) return;
            var pending = LoadPending();
            if (pending.Count == 0) return;
            var left = new List<KeyValuePair<string, string>>();
            foreach (var group in pending.GroupBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
            {
                if (!File.Exists(group.Key)) { left.AddRange(group); continue; }
                var drop = new HashSet<string>(StringComparer.Ordinal);
                foreach (var x in group)
                {
                    if (cars.Any(c => c.Owns(x.Key, x.Value))) continue;
                    string spawn = ItemSpawn(x.Value);
                    var takers = spawn == null ? new List<CarRecord>() : cars.Where(c => c.Spawns.Contains(spawn, StringComparer.OrdinalIgnoreCase)).ToList();
                    bool taken = false;
                    foreach (CarRecord t in takers)
                    {
                        t.AddMenu(x.Key, x.Value);
                        try { t.Save(); taken = true; break; }
                        catch { t.RemoveMenu(x.Key, x.Value); }
                    }
                    if (taken) continue;
                    if (takers.Count > 0) { left.Add(x); continue; }   // a car wants it but can't be saved right now: try again later
                    drop.Add(x.Value);
                }
                try { RemoveMenuEntries(group.Key, drop); }
                catch { left.AddRange(group.Where(x => drop.Contains(x.Value))); }
            }
            SavePending(left);
        }

        // ---------------------------------------------------------------- the list

        /// <summary>One mod ModDropV has put into the game (from mods\ModDropV.json).</summary>
        internal sealed class GameMod
        {
            public string Id = "", Name = "", Sha = "", Source = "";
            public bool Enabled = true;
            public readonly HashSet<string> Spawns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>What ModDropV has put into the game: a read-only look at mods\ModDropV.json.</summary>
        private List<GameMod> CarsInGame()
        {
            var list = new List<GameMod>();
            try
            {
                string json = Game == null ? null : Path.Combine(Game.Folder, "mods", "ModDropV.json");
                if (json == null || !File.Exists(json) || new FileInfo(json).Length > 32 * 1024 * 1024) return list;
                var root = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(File.ReadAllText(json)) as Dictionary<string, object>;
                object mods;
                if (root == null || !root.TryGetValue("mods", out mods) || !(mods is IEnumerable)) return list;
                foreach (object o in (IEnumerable)mods)
                {
                    var m = o as Dictionary<string, object>;
                    if (m == null) continue;
                    var g = new GameMod();
                    object en, id, name, src, data, files, sha, models, path;
                    if (m.TryGetValue("enabled", out en) && en is bool) g.Enabled = (bool)en;
                    if (m.TryGetValue("id", out id) && id is string) g.Id = (string)id;
                    if (m.TryGetValue("name", out name) && name is string) g.Name = (string)name;
                    var source = m.TryGetValue("source", out src) ? src as Dictionary<string, object> : null;
                    if (source != null && source.TryGetValue("sha256", out sha) && sha is string) g.Sha = ((string)sha).ToLowerInvariant();
                    if (source != null && source.TryGetValue("path", out path) && path is string) g.Source = "\\" + ((string)path).Trim('\\') + "\\";
                    var d = m.TryGetValue("data", out data) ? data as Dictionary<string, object> : null;
                    if (d != null && d.TryGetValue("models", out models))
                    {
                        if (models is string) foreach (string x in ((string)models).Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)) g.Spawns.Add(x.Trim());
                        else if (models is IEnumerable) foreach (object x in (IEnumerable)models) if (x is string) g.Spawns.Add((string)x);
                    }
                    var f = m.TryGetValue("files", out files) ? files as Dictionary<string, object> : null;
                    if (f != null)
                        foreach (string k in f.Keys)
                        {
                            Match x = Regex.Match(k, @"vehicles\.rpf/([a-z0-9_]+?)(?:_hi)?\.yft$", RegexOptions.IgnoreCase);
                            if (x.Success) g.Spawns.Add(x.Groups[1].Value);
                        }
                    if (g.Id.Length > 0) list.Add(g);
                }
            }
            catch { }
            return list;
        }

        /// <summary>The enabled ModDropV mod that is this car, or null. Sure: installed from this car's own folder in the Cars
        /// list, or from the gta5-mods download of the same name. Not sure (sure = false): an add-on with the same spawn name,
        /// which may be another version or another author's car - then the Manager won't offer to take it out.</summary>
        private static GameMod MatchInGame(CarRecord r, List<GameMod> mods, out bool sure)
        {
            sure = true;
            var on = mods.Where(m => m.Enabled).ToList();
            string mine = "\\" + Path.GetFileName((r.Folder ?? "").TrimEnd('\\')) + "\\";
            GameMod hit = on.FirstOrDefault(m => mine.Length > 2 && m.Source.IndexOf("\\cars" + mine, StringComparison.OrdinalIgnoreCase) >= 0)
                       ?? on.FirstOrDefault(m => m.Sha.Length == 64 && string.Equals(m.Sha, r.Sha256, StringComparison.OrdinalIgnoreCase));   // installed from this very archive
            if (hit != null) return hit;
            // ModDropV unpacks "<Downloads>\<archive name>\..."; only gta5-mods names ("1cb184-Toyota Prius Security Car")
            // are distinctive enough to match by folder - a plain "police" could be any folder
            string name = Path.GetFileNameWithoutExtension(r.File ?? "");
            if (Regex.IsMatch(name, @"^[0-9a-f]{6}-.{3,}", RegexOptions.IgnoreCase))
            {
                hit = on.FirstOrDefault(m => m.Source.IndexOf("\\" + name + "\\", StringComparison.OrdinalIgnoreCase) >= 0);
                if (hit != null) return hit;
            }
            sure = false;
            return r.Kind != "Replacement" ? on.FirstOrDefault(m => r.Spawns.Any(m.Spawns.Contains)) : null;
        }

        /// <summary>The older form of the check (tests use it): the mod, sure or not.</summary>
        private static GameMod MatchInGame(CarRecord r, List<GameMod> mods) { bool sure; return MatchInGame(r, mods, out sure); }

        private void RefreshCars()
        {
            if (_carRows == null) return;
            _carRows.SuspendLayout();
            var old = _carRows.Controls.Cast<Control>().ToList();
            _carRows.Controls.Clear();
            foreach (Control c in old) c.Dispose();
            List<CarRecord> cars = CarRecord.LoadAll();
            ApplyPendingMenuRemovals(cars);
            List<GameMod> inGame = CarsInGame();
            AddWaitingMenuEntries(cars, inGame);
            int width = Math.Max(520, (_carRows.Parent != null && _carRows.Parent.Parent != null ? _carRows.Parent.Parent.ClientSize.Width : 700) - 4);
            foreach (CarRecord r in cars)
            {
                bool sure;
                GameMod m = MatchInGame(r, inGame, out sure);
                _carRows.Controls.Add(CarRow(r, m, sure, width));
            }
            if (cars.Count == 0)
                _carRows.Controls.Add(Text1(L.Pick("No cars yet. Paste a car's link above, or import a car file you already downloaded.",
                                                   "មិនទាន់មានឡាននៅឡើយ។ បិទភ្ជាប់តំណរបស់ឡានខាងលើ ឬនាំចូលឯកសារឡានដែលអ្នកបានទាញយករួច។"), _font, Theme.Muted, 640));
            _carRows.ResumeLayout();
        }

        private Control CarRow(CarRecord r, GameMod mod, bool sure, int width)
        {
            bool inGame = mod != null && sure;           // this very car is in the game
            bool sameName = mod != null && !sure;        // a car with its spawn name is in the game (maybe another version)
            var row = new Card { Fill = Theme.Panel, Radius = 10, Width = width, Padding = new Padding(22, 14, 18, 12), Margin = new Padding(0, 0, 0, 10), AutoSize = false };
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Theme.Panel };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            string by = (r.Author.Length > 0 ? L.F("by {0}", r.Author) : "") + (r.Version.Length > 0 ? (r.Author.Length > 0 ? ", " : "") + L.F("version {0}", r.Version) : "");
            string kind = L.T(r.Kind) + (r.Format == "Older" ? ", " + L.T("older format (ModDropV converts it)") : r.Format == "Enhanced" ? ", " + L.T("Enhanced format") : "");
            string spawnText = r.Spawns.Length > 0 ? L.F("Spawn name: {0}", string.Join(", ", r.Spawns)) : L.T("Spawn name: unknown");
            if (r.IsPaintJob)
            {
                spawnText = r.ForVehicle.Length > 0 ? L.F("Paint job for {0}", VehicleLabel(r.ForVehicle)) : L.T("Paint job - which vehicle isn't known yet");
                kind = r.Variants;   // what's in it: texture files, pictures, OIV
            }
            Control title = Text1(r.Title, _strongFont, Theme.Sand, 600);
            Control sub = Text1((by.Length > 0 ? by + "   " : "") + spawnText + (kind.Length > 0 ? "   " + kind : ""), _quietFont, Theme.Muted, 600);
            title.Tag = sub.Tag = "carinfo";
            var acts = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = Theme.Panel, Margin = new Padding(0, 10, 0, 0) };
            if (!inGame) acts.Controls.Add(MakeButton("Install into game", "ដំឡើងចូលហ្គេម", (s, e) => InstallCarIntoGame(r), ButtonKind.Secondary, false));
            else acts.Controls.Add(MakeButton("Remove from game", "ដកចេញពីហ្គេម", (s, e) => RemoveCarFromGame(r), ButtonKind.Quiet, false));
            if (r.IsPaintJob && !inGame) acts.Controls.Add(MakeButton("Pick the vehicle", "ជ្រើសឡាន", (s, e) => ChangePaintJobVehicle(r), ButtonKind.Quiet, false));
            if (r.PageUrl.Length > 0) acts.Controls.Add(MakeButton("Open page", "", (s, e) => OpenUrl(r.PageUrl), ButtonKind.Quiet, false));
            acts.Controls.Add(MakeButton("Show file", "", (s, e) => ShowFile(r.ArchivePath), ButtonKind.Quiet, false));
            acts.Controls.Add(MakeButton("Remove from list", "ដកចេញពីបញ្ជី", (s, e) => RemoveCarFromList(r, inGame), ButtonKind.Quiet, false));
            foreach (Control c in acts.Controls) c.Margin = new Padding(0, 0, 8, 0);
            acts.Tag = "caracts";
            var info = Stack(Theme.Panel, new Padding(0), title, sub, acts);
            info.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            info.Tag = "carstack";
            grid.Controls.Add(info, 0, 0);
            var state = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Panel, Anchor = AnchorStyles.Right | AnchorStyles.Top, Margin = new Padding(12, 2, 0, 0) };
            state.Controls.Add(new Dot { Colour = inGame ? Theme.Good : Theme.Warn, Margin = new Padding(0, 6, 8, 0) });
            string stateText = inGame ? L.Pick("In the game", "មាននៅក្នុងហ្គេម")
                             : sameName ? L.F("Its spawn name is in the game as {0}", mod.Name)
                             : L.Pick("Not in the game yet", "មិនទាន់នៅក្នុងហ្គេម");
            state.Controls.Add(Text1(stateText, _quietFont, Theme.Sand, sameName ? 190 : 0));
            grid.Controls.Add(state, 1, 0);
            row.Controls.Add(grid);
            FitCarRow(row, width);
            return row;
        }

        /// <summary>The texts wrap to the room left of the in-game state; the row grows to fit.</summary>
        private static void FitCarRow(Control row, int width)
        {
            Control stack = null;
            int text = Math.Max(240, width - 40 - 200);
            foreach (Control t in Descendants(row))
            {
                if ("carinfo".Equals(t.Tag)) t.MaximumSize = new Size(text, 0);
                if ("caracts".Equals(t.Tag)) t.MaximumSize = new Size(text, 0);
                if ("carstack".Equals(t.Tag)) stack = t;
            }
            if (stack != null) { stack.PerformLayout(); row.Height = Math.Max(90, stack.PreferredSize.Height + row.Padding.Vertical + 4); }
        }

        private static void ShowFile(string path)
        {
            try { if (path != null && File.Exists(path)) Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"")); } catch { }
        }

        private void RemoveCar(CarRecord r) { RemoveCarFromList(r, false); }

        /// <summary>Takes a car off the Cars list (and its Spawn menu entries); a car that is in the game stays there.</summary>
        private void RemoveCarFromList(CarRecord r, bool inGame)
        {
            string ask = inGame ? L.F("Remove {0} from your Cars list?\r\n\r\nIt stays in the game. To take it out of the game, press Remove from game first.", r.Title)
                                : L.F("Remove {0} from your Cars list?", r.Title);
            if (MessageBox.Show(this, ask, Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            if (CarsBusy()) return;   // an import is finishing: its record may be about to change
            var others = CarRecord.LoadAll().Where(o => !string.Equals(o.Id, r.Id, StringComparison.OrdinalIgnoreCase)).ToList();
            CarRecord fresh = CarRecord.Load(r.Folder) ?? r;   // the record as saved now (hand-overs may have added entries)
            if (!RemoveCarFromSpawnMenu(fresh, others))   // first, so the menu never keeps an entry for a car that's gone
            {
                Log(L.F("Couldn't take {0} out of the Spawn menu or note it for later (the drive may be full or locked), so it stays in your Cars list. Try Remove again.", r.Title));
                RefreshCars();
                return;
            }
            CarFiles.DeleteTree(r.Folder);
            if (Directory.Exists(r.Folder)) Log(L.F("Couldn't fully remove {0} - delete it by hand.", r.Folder));
            else Log(L.F("Removed {0} from your Cars list.", r.Title));
            RefreshCars();
        }

        // ---------------------------------------------------------------- ModDropV hand-off

        private static string ManagerSettingsFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KhmerVoiceManager", "manager.ini"); } }

        internal static string ManagerSetting(string key)
        {
            try { return File.ReadAllLines(ManagerSettingsFile).Where(l => l.StartsWith(key + "=")).Select(l => l.Substring(key.Length + 1)).FirstOrDefault(); }
            catch { return null; }
        }

        private static void SaveManagerSetting(string key, string value)
        {
            try
            {
                var lines = File.Exists(ManagerSettingsFile) ? File.ReadAllLines(ManagerSettingsFile).Where(l => !l.StartsWith(key + "=")).ToList() : new List<string>();
                lines.Add(key + "=" + value);
                Directory.CreateDirectory(Path.GetDirectoryName(ManagerSettingsFile));
                File.WriteAllLines(ManagerSettingsFile, lines, new UTF8Encoding(false));
            }
            catch { }
        }

        // ---------------------------------------------------------------- putting cars into the game (ModDropV's engine)
        // The Manager drives ModDropV's command-line installer, mdvctl.exe, which comes with ModDropV (a separate free download:
        // its own author, its own terms; nothing of it is copied into this app). mdvctl converts older cars to the Enhanced
        // format, edits dlclist.xml inside the game's mods copy of update.rpf and keeps a record (mods\ModDropV.json) that
        // ModDropV's own window shows too. Every install is first run as a preview (--dry-run) that the player confirms.

        internal const string ModDropVPage = "https://www.gta5-mods.com/tools/moddropv-install-any-mods-in-just-a-few-clicks";

        private Process _engine;

        /// <summary>Where ModDropV.exe is, without asking: the remembered place, a running ModDropV, or usual folders. Null if not found.</summary>
        internal static string ModDropVQuiet()
        {
            string saved = ManagerSetting("ModDropV");
            if (!string.IsNullOrEmpty(saved) && File.Exists(saved)) return saved;
            try
            {
                foreach (Process p in Process.GetProcessesByName("ModDropV"))
                    try { string path = p.MainModule.FileName; if (File.Exists(path)) return path; } catch { }
            }
            catch { }
            var places = new List<string> { @"D:\Tools\ModDropV", @"C:\Tools\ModDropV", CarFiles.DownloadsFolder(), Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                                            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) };
            foreach (string place in places)
            {
                try
                {
                    if (string.IsNullOrEmpty(place) || !Directory.Exists(place)) continue;
                    string direct = Path.Combine(place, "ModDropV.exe");
                    if (File.Exists(direct)) return direct;
                    foreach (string d in Directory.GetDirectories(place).Where(x => Path.GetFileName(x).IndexOf("ModDrop", StringComparison.OrdinalIgnoreCase) >= 0).Take(8))
                    {
                        string exe = Path.Combine(d, "ModDropV.exe");
                        if (File.Exists(exe)) return exe;
                    }
                }
                catch { }
            }
            return null;
        }

        /// <summary>ModDropV's version for the Status page ("2.0.1"), or null when it isn't found.</summary>
        internal static string ModDropVVersion(out string exe)
        {
            exe = ModDropVQuiet();
            if (exe == null) return null;
            try { string v = FileVersionInfo.GetVersionInfo(exe).ProductVersion ?? ""; int plus = v.IndexOf('+'); return plus > 0 ? v.Substring(0, plus) : v; }
            catch { return ""; }
        }

        /// <summary>mdvctl.exe next to ModDropV.exe; when ModDropV isn't found, offers its page or a "where is it" dialog.</summary>
        private string FindEngine()
        {
            string exe = ModDropVQuiet();
            if (exe == null)
            {
                var a = MessageBox.Show(this, L.T("To put cars into the game, the Manager uses ModDropV's installer. ModDropV is free and made by its own author, so it is a separate download.\r\n\r\nYes: open ModDropV's page (download it, unzip it anywhere, then press Install into game again).\r\nNo: show the Manager where ModDropV.exe is."),
                                        Text, MessageBoxButtons.YesNoCancel);
                if (a == DialogResult.Yes) { OpenUrl(ModDropVPage); return null; }
                if (a != DialogResult.No) return null;
                using (var dlg = new OpenFileDialog { Title = L.T("Where is ModDropV.exe?"), Filter = "ModDropV|ModDropV.exe|" + L.T("Programs") + "|*.exe" })
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return null;
                    exe = dlg.FileName;
                }
            }
            string engine = Path.Combine(Path.GetDirectoryName(exe), "mdvctl.exe");
            if (!File.Exists(engine))
            {
                MessageBox.Show(this, L.F("This ModDropV has no command-line installer (mdvctl.exe) next to it: {0}. Get the newest ModDropV from its page.", exe), Text);
                OpenUrl(ModDropVPage);
                return null;
            }
            SaveManagerSetting("ModDropV", exe);
            return engine;
        }

        /// <summary>Runs mdvctl in the background. Each line goes to onLine (on the window's thread); done gets the exit code and
        /// every line (-1 when Windows wouldn't start it). The window can't close while it runs: stopping it half-way could leave
        /// the game's archives half-written. While it runs the game can't be switched.</summary>
        private void RunEngine(string engine, IEnumerable<string> args, Action<string> onLine, Action<int, List<string>> done)
        {
            var lines = new List<string>();
            var psi = new ProcessStartInfo(engine, string.Join(" ", args.Select(a => "\"" + a.TrimEnd('\\') + "\"")))
            {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(engine),
                RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
            };
            var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
            int pending = 3;   // stdout ended, stderr ended, process exited: then it's done, with every line
            Action finish = () =>
            {
                if (System.Threading.Interlocked.Decrement(ref pending) != 0) return;
                int code;
                try { code = p.ExitCode; } catch { code = -1; }
                List<string> all;
                lock (lines) all = lines.ToList();
                InvokeUi(() => { _engine = null; SetEngineUi(false); done(code, all); });
            };
            DataReceivedEventHandler got = (s, e) =>
            {
                if (e.Data == null) { finish(); return; }
                lock (lines) if (lines.Count < 5000) lines.Add(e.Data);
                if (onLine != null) InvokeUi(() => onLine(e.Data));
            };
            p.OutputDataReceived += got;
            p.ErrorDataReceived += got;
            p.Exited += (s, e) => finish();
            try
            {
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
            }
            catch (Exception ex)
            {
                // Windows refused to start it (blocked by antivirus, damaged, wrong kind of file): say so, stay usable
                try { p.Dispose(); } catch { }
                done(-1, new List<string> { L.F("Windows wouldn't start ModDropV's installer: {0}", ex.Message) });
                return;
            }
            try { p.StandardInput.Close(); } catch { }   // nothing to type: a question ends at once instead of waiting
            _engine = p;
            SetEngineUi(true);
        }

        /// <summary>While mdvctl runs, the game can't be switched (the install goes into the game chosen when it started).</summary>
        private void SetEngineUi(bool running)
        {
            try { _games.Enabled = !running; foreach (Control c in _gameButtons) c.Enabled = !running; } catch { }
        }

        /// <summary>Another program changing the game's mods right now: ModDropV's window, or an mdvctl (from this or another Manager).</summary>
        private static string ModsBusyElsewhere()
        {
            if (Process.GetProcessesByName("ModDropV").Length > 0) return L.T("ModDropV's own window is open. Close it first, so the two don't change the game at the same time.");
            if (Process.GetProcessesByName("mdvctl").Length > 0) return L.T("ModDropV's installer is already busy (maybe from another Manager window). Wait until it's done.");
            return null;
        }

        private bool EngineReady(out string engine)
        {
            engine = null;
            if (CarsBusy()) return false;
            if (_task != null && !_task.HasExited) { CarStatus(L.T("Another task is still running.")); return false; }
            if (Game == null) { CarStatus(L.T("Pick your GTA V first (top of the window).")); return false; }
            if (GameRunning()) { MessageBox.Show(this, L.Pick("Close GTA V first.", "សូមបិទហ្គេមសិន។"), Text); return false; }
            string busy = ModsBusyElsewhere();
            if (busy != null) { MessageBox.Show(this, busy, Text); return false; }
            engine = FindEngine();
            return engine != null;
        }

        private string Edition { get { return Game != null && Game.Enhanced ? "enhanced" : "legacy"; } }

        /// <summary>The lines of a preview worth showing in the "install?" question: every warning ([!]), note and size line,
        /// and the steps (shortened when there are many). Null when nothing in it looks like a plan.</summary>
        private static string PlanSummary(List<string> lines)
        {
            var steps = lines.Where(l => Regex.IsMatch(l, @"^\s*\d+\.\s")).Select(l => l.Trim()).ToList();
            var notes = lines.Where(l => Regex.IsMatch(l, @"^\s*(\[!\]|i\s|ok\s|needs about|changes \d)")).Select(l => l.Trim()).ToList();
            if (steps.Count == 0 && notes.Count == 0) return null;
            var shown = steps.Take(6).ToList();
            if (steps.Count > 6) shown.Add(L.F("…and {0} more step(s)", steps.Count - 6));
            return string.Join("\r\n", shown.Concat(notes.Take(20)));
        }

        /// <summary>mdvctl's arguments for installing this car or paint job. A car is always --kind vehicle. A paint job with a
        /// known vehicle is a livery of that vehicle; without one (or when it isn't a livery, e.g. whole replacement files or an
        /// OIV) ModDropV decides what it is.</summary>
        private List<string> InstallArgs(CarRecord r, string game, bool liveryOk)
        {
            var args = new List<string> { "install", game, r.ArchivePath };
            if (!r.IsPaintJob) args.AddRange(new[] { "--kind", "vehicle" });
            else if (liveryOk && r.ForVehicle.Length > 0) args.AddRange(new[] { "--kind", "livery", "--vehicle", r.ForVehicle });
            args.AddRange(new[] { "--edition", Edition });
            return args;
        }

        /// <summary>mdvctl prints its whole usage text after some errors; that part is noise for a player.</summary>
        private static List<string> WithoutUsage(List<string> lines)
        {
            // the usage block is "usage: mdvctl ..." and the indented lines after it; error lines may come in between
            // (stdout and stderr arrive in any order), so only the block itself goes
            var keep = new List<string>();
            bool inUsage = false;
            foreach (string l in lines)
            {
                if (l.StartsWith("usage: mdvctl", StringComparison.OrdinalIgnoreCase)) { inUsage = true; continue; }
                if (inUsage && (l.Length == 0 || char.IsWhiteSpace(l[0]))) continue;   // usage only comes with a failed run: its indented lines all go
                keep.Add(l);
            }
            return keep;
        }

        private void InstallCarIntoGame(CarRecord r) { InstallCarIntoGame(r, true); }

        private void InstallCarIntoGame(CarRecord r, bool liveryOk)
        {
            string engine;
            if (!EngineReady(out engine)) return;
            string archive = r.ArchivePath;
            if (archive == null || !File.Exists(archive)) { CarStatus(L.T("The car's file is missing from the Cars folder; remove it and add it again.")); return; }
            string game = Game.Folder;
            var args = InstallArgs(r, game, liveryOk);
            _carBusy = true;
            SetBusy(true);
            CarStatus(L.F("Checking how {0} goes into the game…", r.Title));
            RunEngine(engine, args.Concat(new[] { "--dry-run" }), null, (code, raw) =>
            {
                List<string> lines = WithoutUsage(raw);
                if (code != 0)
                {
                    _carBusy = false; SetBusy(false);
                    foreach (string l in lines) Log("ModDropV: " + l);
                    if (code == -1) { CarStatus(lines.FirstOrDefault() ?? L.T("Not installed.")); return; }
                    if (r.IsPaintJob && lines.Any(l => l.Contains("pass --vehicle")))
                    {
                        // ModDropV can't tell which vehicle this paint job is for: the player picks it, then it is tried again
                        string v = PickVehicle(r);
                        if (v == null) { CarStatus(L.T("Not installed.")); return; }
                        r.ForVehicle = v;
                        try { r.Save(); } catch { }
                        RefreshCars();
                        BeginInvoke(new Action(() => InstallCarIntoGame(r, true)));
                        return;
                    }
                    if (r.IsPaintJob && r.ForVehicle.Length > 0 && lines.Any(l => l.Contains("is neither a vehicle of the game nor an installed add-on")))
                    {
                        CarStatus(L.F("{0} is for {1}, which isn't in the game yet. Install that car first (or press Pick the vehicle).", r.Title, VehicleLabel(r.ForVehicle)));
                        return;
                    }
                    if (r.IsPaintJob && r.ForVehicle.Length > 0 && lines.Any(l => l.Contains("has a place on")))
                    {
                        // the pictures don't fit that car's textures: ask which vehicle it really is for
                        string v = PickVehicle(r);
                        if (v == null || v == r.ForVehicle) { CarStatus(L.F("The paint job {0} doesn't fit {1}. Its page says which car it is for.", r.Title, VehicleLabel(r.ForVehicle))); return; }
                        r.ForVehicle = v;
                        try { r.Save(); } catch { }
                        RefreshCars();
                        BeginInvoke(new Action(() => InstallCarIntoGame(r, true)));
                        return;
                    }
                    if (r.IsPaintJob && liveryOk && r.ForVehicle.Length > 0 && lines.Any(l => l.Contains("Nothing to install of kind livery")))
                    {
                        // not pictures for one vehicle (whole replacement files, an OIV...): let ModDropV decide what it is
                        BeginInvoke(new Action(() => InstallCarIntoGame(r, false)));
                        return;
                    }
                    CarStatus(lines.Any(l => l.Contains("Nothing to install"))
                        ? (r.IsPaintJob ? L.F("{0} can't be installed from this file: ModDropV finds nothing to install in it. Check the paint job's page: it may need its car installed first, or be for the Legacy game.", r.Title)
                                        : L.F("{0} can't be installed from this file: ModDropV finds nothing to install in it. If it's a 'fix' or extra file, download the car's main file from its page.", r.Title))
                        : L.F("ModDropV couldn't plan the install of {0} (code {1}). Its report is in Activity.", r.Title, code));
                    return;
                }
                foreach (string l in lines) Log("ModDropV: " + l);   // the whole preview, for the record
                string plan = PlanSummary(lines);
                if (plan == null)
                {
                    _carBusy = false; SetBusy(false);
                    CarStatus(L.F("ModDropV's plan for {0} couldn't be read, so nothing was installed. Its output is in Activity.", r.Title));
                    return;
                }
                var answer = MessageBox.Show(this, L.F("Install {0} into GTA V {1}?", r.Title, Game.Edition) + "\r\n" + game + "\r\n\r\n" + plan + "\r\n\r\n" +
                                             L.T("This can take a minute or two. Keep the Manager open until it says it's done."), Text, MessageBoxButtons.YesNo);
                // the question may have been open a while: look again before anything changes
                string busyNow = answer == DialogResult.Yes ? ModsBusyElsewhere() : null;
                bool gameChanged = Game == null || !string.Equals(Game.Folder, game, StringComparison.OrdinalIgnoreCase);
                if (answer != DialogResult.Yes || busyNow != null || gameChanged || GameRunning() || (_task != null && !_task.HasExited))
                {
                    _carBusy = false; SetBusy(false);
                    CarStatus(busyNow ?? (gameChanged ? L.T("The chosen GTA V changed, so nothing was installed. Press Install into game again.") : L.T("Not installed.")));
                    return;
                }
                CarStatus(L.F("Installing {0} into the game…", r.Title));
                Log(L.F("Installing {0} with ModDropV's installer…", r.Title));
                bool liveryPlan = lines.Any(l => Regex.IsMatch(l, @"livery texture\(s\) into", RegexOptions.IgnoreCase));
                bool repaintPlan = !liveryPlan && lines.Any(l => Regex.IsMatch(l, @"^\s*\d+\.\s+Replace\s.*\.ytd\b", RegexOptions.IgnoreCase));
                RunEngine(engine, args, line =>
                {
                    if (line.StartsWith("usage: mdvctl", StringComparison.OrdinalIgnoreCase)) return;
                    Log("ModDropV: " + line);
                    string t = line.Trim();
                    if (t.Length > 0 && t.Length < 160) CarStatus(L.F("Installing {0}…", r.Title) + "  " + t);
                }, (code2, lines2) =>
                {
                    _carBusy = false; SetBusy(false);
                    string forWhat = r.ForVehicle.Length > 0 ? " (" + VehicleLabel(r.ForVehicle) + ")" : "";
                    if (code2 == 0)
                        CarStatus(!r.IsPaintJob ? L.F("{0} is in the game. Start GTA V and spawn it from the Spawn menu ({2}): {1}.", r.Title, string.Join(", ", r.Spawns), KeyName("MenuKey"))
                                : liveryPlan ? L.F("{0} is in the game{1}. In GTA V, pick it in the vehicle's livery options (Los Santos Customs, or a trainer).", r.Title, forWhat)
                                : repaintPlan ? L.F("{0} is in the game: the car's paint is replaced, there's nothing to pick.", r.Title)
                                : L.F("{0} is in the game.", r.Title));
                    else if (code2 == -1)
                        CarStatus(lines2.FirstOrDefault() ?? L.T("Not installed."));
                    else
                        CarStatus(L.F("Installing {0} didn't finish (code {1}). ModDropV puts back what it changed; its report is in Activity.", r.Title, code2));
                    RefreshCars();
                    RefreshAll();
                });
            });
        }

        // ---- which vehicle a paint job is for

        /// <summary>Vehicles a paint job can be for: the cars in the Cars list and the add-ons ModDropV has in the game
        /// (model name -> a readable name).</summary>
        private Dictionary<string, string> KnownVehicles()
        {
            var known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (CarRecord c in CarRecord.LoadAll().Where(c => !c.IsPaintJob))
                foreach (string sp in c.Spawns) if (!known.ContainsKey(sp)) known[sp] = c.Title;
            foreach (GameMod m in CarsInGame().Where(m => m.Enabled))
                foreach (string sp in m.Spawns) if (!known.ContainsKey(sp)) known[sp] = m.Name;
            return known;
        }

        /// <summary>"i8 (2015 BMW i8)" when the model is a known car, else the model name.</summary>
        private string VehicleLabel(string model)
        {
            string name;
            return KnownVehicles().TryGetValue(model ?? "", out name) && !string.Equals(name, model, StringComparison.OrdinalIgnoreCase) ? model + " (" + name + ")" : model;
        }

        /// <summary>The vehicle a new paint job is for, when it can be told: the car its page links to (if that car is in the Cars
        /// list), a model named in its install steps or in its texture file names that is a known car; else "" (asked later).</summary>
        private string GuessVehicle(CarPage page, List<string> ytdNames)
        {
            var known = KnownVehicles();
            if (page != null)
            {
                foreach (string slug in page.LinkedVehicles)
                {
                    CarRecord car = CarRecord.LoadAll().FirstOrDefault(c => !c.IsPaintJob && c.Spawns.Length > 0 && c.PageUrl.EndsWith("/vehicles/" + slug, StringComparison.OrdinalIgnoreCase));
                    if (car == null) continue;
                    if (car.Spawns.Length == 1) return car.Spawns[0];
                    // a pack of several cars: only the one the steps or the texture files name; else ModDropV / the player decides
                    string named1 = page.DescModels.Concat(ytdNames ?? new List<string>()).FirstOrDefault(m => car.Spawns.Contains(m, StringComparer.OrdinalIgnoreCase));
                    return named1 ?? "";
                }
                string named = page.DescModels.FirstOrDefault(known.ContainsKey);
                if (named != null) return named;
            }
            return (ytdNames ?? new List<string>()).FirstOrDefault(known.ContainsKey) ?? "";
        }

        /// <summary>Asks which vehicle a paint job is for: one of the known cars, or any game vehicle's model name. Null = cancelled.</summary>
        private string PickVehicle(CarRecord r)
        {
            var known = KnownVehicles();
            using (var f = new Form { Text = Text, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
                                      StartPosition = FormStartPosition.CenterParent, BackColor = Theme.Night, ForeColor = Theme.Sand, Font = _font, AutoSize = true,
                                      AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(20) })
            {
                f.HandleCreated += (s, e) => Theme.DarkTitleBar(f);
                var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = Theme.Night, Dock = DockStyle.Fill };
                stack.Controls.Add(Text1(L.F("Which vehicle is the paint job {0} for?", r.Title), _strongFont, Theme.Sand, 460));
                stack.Controls.Add(Text1(L.T("Pick one of your cars, or type a game vehicle's model name (for example police4). The paint job's page usually says which car it needs."), _quietFont, Theme.Muted, 460, new Padding(0, 6, 0, 10)));
                var combo = new DarkCombo { DropDownStyle = ComboBoxStyle.DropDown, Width = 460 };
                Theme.StyleCombo(combo, _font);
                var installed = new HashSet<string>(CarsInGame().Where(m => m.Enabled).SelectMany(m => m.Spawns), StringComparer.OrdinalIgnoreCase);
                foreach (var k in known.OrderBy(k => installed.Contains(k.Key) ? 0 : 1).ThenBy(k => k.Key))
                {
                    string title = k.Value.Length > 40 ? k.Value.Substring(0, 40).TrimEnd() + "…" : k.Value;
                    combo.Items.Add(k.Key + " - " + title + (installed.Contains(k.Key) ? "" : " " + L.T("(not in the game yet)")));
                }
                combo.Text = r.ForVehicle;   // empty when not known: nothing is picked for the player
                stack.Controls.Add(combo);
                var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Night, Margin = new Padding(0, 14, 0, 0) };
                var ok = MakeButton("OK", "យល់ព្រម", (s, e) => f.DialogResult = DialogResult.OK, ButtonKind.Primary, false);
                var cancel = MakeButton("Cancel", "បោះបង់", (s, e) => f.DialogResult = DialogResult.Cancel, ButtonKind.Secondary, false);
                ok.Margin = new Padding(0, 0, 10, 0);
                buttons.Controls.Add(ok);
                buttons.Controls.Add(cancel);
                stack.Controls.Add(buttons);
                f.Controls.Add(stack);
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                while (true)
                {
                    if (f.ShowDialog(this) != DialogResult.OK) return null;
                    string model = (combo.Text ?? "").Split(new[] { " - " }, StringSplitOptions.None)[0].Trim().ToLowerInvariant();
                    if (CarAnalysis.IsSpawnName(model)) return model;
                    MessageBox.Show(this, L.T("A vehicle's model name is one word of letters, numbers and _ (for example police4 or i8)."), Text);
                }
            }
        }

        private void ChangePaintJobVehicle(CarRecord r)
        {
            string v = PickVehicle(r);
            if (v == null) return;
            r.ForVehicle = v;
            try { r.Save(); } catch (Exception ex) { Log(ex.Message); }
            CarStatus(L.F("{0} is now set for {1}.", r.Title, VehicleLabel(v)));
            RefreshCars();
        }

        private void RemoveCarFromGame(CarRecord r)
        {
            // look again: ModDropV's own window may have changed things since the list was drawn
            bool sure;
            GameMod mod = MatchInGame(r, CarsInGame(), out sure);
            if (mod == null || !sure) { CarStatus(L.F("{0} isn't in the game any more.", r.Title)); RefreshCars(); return; }
            if (MessageBox.Show(this, L.F("Take {0} out of the game?\r\n\r\nModDropV mod: {1} ({2})\r\nIt stays in your Cars list, so you can install it again any time.", r.Title, mod.Name, mod.Id),
                                Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            string engine;
            if (!EngineReady(out engine)) return;
            _carBusy = true;
            SetBusy(true);
            CarStatus(L.F("Taking {0} out of the game…", r.Title));
            RunEngine(engine, new[] { "remove", Game.Folder, mod.Id }, line => Log("ModDropV: " + line), (code, lines) =>
            {
                _carBusy = false; SetBusy(false);
                CarStatus(code == 0 ? L.F("{0} is out of the game. It's still in your Cars list.", r.Title)
                        : code == -1 ? (lines.FirstOrDefault() ?? "")
                        : L.F("ModDropV couldn't take {0} out of the game (code {1}). Its report is in Activity.", r.Title, code));
                RefreshCars();
                RefreshAll();
            });
        }
    }
}
