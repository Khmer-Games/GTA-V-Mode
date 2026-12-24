// KhmerVoice Manager - updates from GitHub (the sidebar's "Check for updates"). Asks GitHub for the newest release of
// Khmer-Games/GTA-V-Mode and, when it is newer than this app: downloads KhmerVoice_Manager.zip, checks it (its size and
// the SHA-256 GitHub lists for it), unpacks it to a folder of its own first, then puts the new files next to this app
// (the running exe is renamed to KhmerVoiceManager.old.exe, which Windows allows) and starts the new version.
// Settings, cars and backups live in %LOCALAPPDATA%\KhmerVoiceManager and are never touched. The developer copy only
// opens the release page. Only public GitHub addresses are asked; nothing about the user is sent.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace KhmerVoiceManager
{
    /// <summary>The newest release on GitHub.</summary>
    internal sealed class ReleaseInfo
    {
        public string Version = "", Tag = "", PageUrl = "", ZipUrl = "", Sha256 = "";
        public long ZipSize;
    }

    internal static class Updater
    {
        internal const string Repo = "Khmer-Games/GTA-V-Mode";
        internal const string AssetName = "KhmerVoice_Manager.zip";
        internal const string ExeName = "KhmerVoiceManager.exe";

        private static HttpWebRequest Request(string url, string accept)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12 | (SecurityProtocolType)12288;   // TLS 1.2 / 1.3
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "KhmerVoiceManager/" + MainForm.AppVersion;   // GitHub asks for a user agent; nothing else is sent
            req.Accept = accept;
            req.Timeout = 20000;
            req.ReadWriteTimeout = 30000;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            return req;
        }

        /// <summary>Asks GitHub for the latest release. Throws on network errors; null when it has no Manager zip.</summary>
        internal static ReleaseInfo Latest()
        {
            string json;
            using (var resp = (HttpWebResponse)Request("https://api.github.com/repos/" + Repo + "/releases/latest", "application/vnd.github+json").GetResponse())
            using (var r = new StreamReader(resp.GetResponseStream()))
                json = r.ReadToEnd();
            var root = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
            if (root == null) return null;
            var info = new ReleaseInfo
            {
                Tag = Str(root, "tag_name"),
                PageUrl = Str(root, "html_url"),
            };
            info.Version = info.Tag.TrimStart('v', 'V');
            var assets = root.ContainsKey("assets") ? root["assets"] as object[] : null;
            if (assets == null) return null;
            foreach (object o in assets)
            {
                var a = o as Dictionary<string, object>;
                if (a == null || !string.Equals(Str(a, "name"), AssetName, StringComparison.OrdinalIgnoreCase)) continue;
                info.ZipUrl = Str(a, "browser_download_url");
                long size;
                if (a.ContainsKey("size") && long.TryParse(Convert.ToString(a["size"]), out size)) info.ZipSize = size;
                string digest = Str(a, "digest");   // "sha256:..." on newer releases
                if (digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) info.Sha256 = digest.Substring(7).ToLowerInvariant();
            }
            // only GitHub's own addresses for this repository
            if (!info.ZipUrl.StartsWith("https://github.com/" + Repo + "/releases/download/", StringComparison.OrdinalIgnoreCase)) return null;
            if (!info.PageUrl.StartsWith("https://github.com/" + Repo + "/releases/", StringComparison.OrdinalIgnoreCase)) info.PageUrl = "https://github.com/" + Repo + "/releases/latest";
            return info;
        }

        private static string Str(Dictionary<string, object> d, string key) { object v; return d.TryGetValue(key, out v) && v != null ? Convert.ToString(v) : ""; }

        /// <summary>True when version a (like "1.4" or "1.10") is newer than b.</summary>
        internal static bool IsNewer(string a, string b)
        {
            int[] x = Parts(a), y = Parts(b);
            for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
            {
                int p = i < x.Length ? x[i] : 0, q = i < y.Length ? y[i] : 0;
                if (p != q) return p > q;
            }
            return false;
        }

        private static int[] Parts(string v)
        {
            return (v ?? "").Split('.').Select(s => { int n; return int.TryParse(new string(s.TakeWhile(char.IsDigit).ToArray()), out n) ? n : 0; }).ToArray();
        }

        internal static string WorkFolder { get { return Path.Combine(Path.GetTempPath(), "KhmerVoiceManager-update"); } }

        /// <summary>Downloads the release zip and checks its size and SHA-256. Returns its path. Throws when anything is off.</summary>
        internal static string Download(ReleaseInfo r, Action<int> percent)
        {
            Directory.CreateDirectory(WorkFolder);
            string zip = Path.Combine(WorkFolder, AssetName);
            string part = zip + ".part";
            if (File.Exists(part)) File.Delete(part);
            using (var resp = (HttpWebResponse)Request(r.ZipUrl, "application/octet-stream").GetResponse())
            using (var src = resp.GetResponseStream())
            using (var dst = File.Create(part))
            {
                long total = r.ZipSize > 0 ? r.ZipSize : resp.ContentLength, got = 0;
                var buf = new byte[65536];
                int n, last = -1;
                while ((n = src.Read(buf, 0, buf.Length)) > 0)
                {
                    dst.Write(buf, 0, n);
                    got += n;
                    if (got > 512L * 1024 * 1024) throw new IOException("the download is far too big");
                    int pc = total > 0 ? (int)(got * 100 / total) : 0;
                    if (pc / 10 != last / 10) { last = pc; percent(pc); }
                }
            }
            long len = new FileInfo(part).Length;
            if (r.ZipSize > 0 && len != r.ZipSize) throw new IOException(string.Format("the download is {0:N0} bytes, GitHub says {1:N0}", len, r.ZipSize));
            if (r.Sha256.Length == 64)
            {
                string got = Sha256Of(part);
                if (!string.Equals(got, r.Sha256, StringComparison.OrdinalIgnoreCase)) throw new IOException("the download's fingerprint (SHA-256) doesn't match GitHub's");
            }
            if (File.Exists(zip)) File.Delete(zip);
            File.Move(part, zip);
            return zip;
        }

        internal static string Sha256Of(string path)
        {
            using (var sha = SHA256.Create())
            using (var f = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
        }

        /// <summary>Unpacks the zip into a new folder (never outside it), then copies it over the app folder. The running exe
        /// is renamed first; files the app has open (fonts) are renamed aside too. Stale voice clips and Khmer pictures under
        /// mod\KhmerVoice go. Returns the problems (empty when everything went in).</summary>
        internal static List<string> Install(string zip, string appFolder)
        {
            var problems = new List<string>();
            string stage = Path.Combine(WorkFolder, "files");
            if (Directory.Exists(stage)) Directory.Delete(stage, true);
            Directory.CreateDirectory(stage);
            string stageFull = Path.GetFullPath(stage).TrimEnd('\\') + "\\";
            var files = new List<string>();
            using (ZipArchive za = ZipFile.OpenRead(zip))
            {
                foreach (ZipArchiveEntry e in za.Entries)
                {
                    string name = e.FullName.Replace('\\', '/');
                    if (name.EndsWith("/")) continue;
                    string[] parts = name.Split('/');
                    if (parts.Length > 1 && parts[0].Equals("KhmerVoice_Manager", StringComparison.OrdinalIgnoreCase)) parts = parts.Skip(1).ToArray();
                    if (parts.Any(s => s.Length == 0 || s == "." || s == ".." || s.Contains(":"))) throw new IOException("the zip has a bad file name: " + name);
                    string rel = string.Join("\\", parts);
                    string dest = Path.GetFullPath(Path.Combine(stage, rel));
                    if (!dest.StartsWith(stageFull, StringComparison.OrdinalIgnoreCase)) throw new IOException("the zip has a bad file name: " + name);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    e.ExtractToFile(dest, true);
                    files.Add(rel);
                }
            }
            if (!files.Any(f => f.Equals(ExeName, StringComparison.OrdinalIgnoreCase))) throw new IOException("the zip has no " + ExeName);

            string app = Path.GetFullPath(appFolder).TrimEnd('\\');
            var inZip = new HashSet<string>(files, StringComparer.OrdinalIgnoreCase);
            foreach (string rel in files)
            {
                string from = Path.Combine(stage, rel), to = Path.Combine(app, rel);
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    if (File.Exists(to) && new FileInfo(to).Length == new FileInfo(from).Length && Sha256Of(to) == Sha256Of(from)) continue;   // the same file
                    if (rel.Equals(ExeName, StringComparison.OrdinalIgnoreCase))
                    {
                        string old = Path.Combine(app, "KhmerVoiceManager.old.exe");
                        if (File.Exists(old)) File.Delete(old);
                        if (File.Exists(to)) File.Move(to, old);   // a running exe can be renamed, not overwritten
                        File.Copy(from, to);
                        continue;
                    }
                    try { File.Copy(from, to, true); }
                    catch (IOException)
                    {
                        // in use (a font the app has loaded): set it aside, the new one takes its place
                        string aside = to + ".old";
                        if (File.Exists(aside)) File.Delete(aside);
                        File.Move(to, aside);
                        File.Copy(from, to);
                    }
                }
                catch (Exception ex) { problems.Add(rel + ": " + ex.Message); }
            }
            // voice clips and Khmer pictures the new version doesn't have any more
            foreach (string sub in new[] { "mod\\KhmerVoice\\voices", "mod\\KhmerVoice\\text" })
            {
                string dir = Path.Combine(app, sub);
                if (!Directory.Exists(dir)) continue;
                foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                {
                    string rel = f.Substring(app.Length + 1);
                    if (inZip.Contains(rel)) continue;
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext != ".mp3" && ext != ".wav" && ext != ".png") continue;
                    try { File.Delete(f); } catch (Exception ex) { problems.Add(rel + ": " + ex.Message); }
                }
            }
            try { Directory.Delete(stage, true); } catch { }
            return problems;
        }

        /// <summary>At start: what an earlier update set aside can go now.</summary>
        internal static void CleanUpOld(string appFolder)
        {
            try
            {
                string old = Path.Combine(appFolder, "KhmerVoiceManager.old.exe");
                if (File.Exists(old) && File.Exists(Path.Combine(appFolder, ExeName))) File.Delete(old);
                // files set aside by Install (only where the new one is in place)
                foreach (string f in Directory.GetFiles(appFolder, "*.old", SearchOption.AllDirectories))
                    if (File.Exists(f.Substring(0, f.Length - 4))) { try { File.Delete(f); } catch { } }
                string zip = Path.Combine(WorkFolder, AssetName);
                if (File.Exists(zip)) File.Delete(zip);
            }
            catch { }
        }
    }

    internal sealed partial class MainForm
    {
        private static ReleaseInfo _newRelease;   // found this session (kept when the window is rebuilt)
        private static bool _updateChecked;
        private Control _updLabel;
        private ModernButton _updButton;
        private bool _updBusy;

        /// <summary>The sidebar's update box, above "Story Mode only".</summary>
        private Control BuildUpdateBox()
        {
            var box = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = Theme.Panel, Margin = new Padding(0, 0, 0, 10) };
            _updLabel = Text1(UpdateLabelText(), _quietFont, _newRelease != null ? Theme.Warn : Theme.Muted, 176, new Padding(0, 0, 0, 4));
            _updButton = MakeButton(_newRelease != null ? "Update now" : "Check for updates", _newRelease != null ? "អាប់ដេតឥឡូវ" : "ពិនិត្យការអាប់ដេត",
                (s, e) => { if (_newRelease != null) StartUpdate(_newRelease); else CheckForUpdates(true); },
                _newRelease != null ? ButtonKind.Primary : ButtonKind.Secondary, false);
            _updButton.Margin = new Padding(0);
            box.Controls.Add(_updLabel);
            box.Controls.Add(_updButton);
            return box;
        }

        private string UpdateLabelText()
        {
            if (_newRelease != null) return L.Pick("Version " + _newRelease.Version + " is out", "កំណែ " + _newRelease.Version + " ចេញហើយ");
            return L.Pick("Version " + AppVersion, "កំណែ " + AppVersion) + (_updateChecked ? L.Pick(" (newest)", " (ថ្មីបំផុត)") : "");
        }

        private void RefreshUpdateBox()
        {
            if (_updLabel == null || _updButton == null) return;
            _updLabel.Text = UpdateLabelText();
            _updLabel.ForeColor = _newRelease != null ? Theme.Warn : Theme.Muted;
            _updButton.Text = _newRelease != null ? L.Pick("Update now", "អាប់ដេតឥឡូវ") : L.Pick("Check for updates", "ពិនិត្យការអាប់ដេត");
            _updButton.Kind = _newRelease != null ? ButtonKind.Primary : ButtonKind.Secondary;
            _updButton.Enabled = !_updBusy;
            _updButton.Invalidate();
        }

        /// <summary>Asks GitHub in the background. Quiet when it runs by itself at start (no message on errors or no news).</summary>
        private void CheckForUpdates(bool byUser)
        {
            if (_updBusy || Program.Preview) return;
            _updBusy = true;
            RefreshUpdateBox();
            if (byUser) Log(L.T("Checking GitHub for a new version..."));
            Task.Run(() =>
            {
                ReleaseInfo r = null; string error = null;
                try { r = Updater.Latest(); }
                catch (Exception ex) { error = ex.Message; }
                OnUi(() =>
                {
                    _updBusy = false;
                    if (error != null) { if (byUser) Log(L.T("Couldn't reach GitHub: ") + error); RefreshUpdateBox(); return; }
                    _updateChecked = true;
                    if (r != null && Updater.IsNewer(r.Version, AppVersion))
                    {
                        _newRelease = r;
                        Log(string.Format(L.T("KhmerVoice Manager {0} is out (you have {1}). Press Update now in the sidebar."), r.Version, AppVersion));
                    }
                    else if (byUser) Log(string.Format(L.T("You have the newest version ({0})."), AppVersion));
                    RefreshUpdateBox();
                });
            });
        }

        private void OnUi(Action a)
        {
            try { if (!IsDisposed && IsHandleCreated) BeginInvoke(a); } catch (InvalidOperationException) { }
        }

        private void StartUpdate(ReleaseInfo r)
        {
            if (_updBusy) return;
            if (DevMode)
            {
                // the developer copy is built from the source: just show the release
                try { Process.Start(r.PageUrl); } catch { }
                Log(L.T("This is the developer copy: the release page is open in your browser."));
                return;
            }
            if (_task != null && !_task.HasExited) { Log(L.T("Wait for the running task to finish first.")); return; }
            string size = r.ZipSize > 0 ? string.Format(" ({0:0.#} MB)", r.ZipSize / 1048576.0) : "";
            string ask = string.Format(L.T("Download KhmerVoice Manager {0}{1} from GitHub and install it now?\n\nThe app restarts when it's done. Your settings and cars stay. Then press Install on the Status page to put the new mod into the game."), r.Version, size);
            if (MessageBox.Show(this, ask, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _updBusy = true;
            RefreshUpdateBox();
            Log(string.Format(L.T("Downloading KhmerVoice Manager {0}..."), r.Version));
            string app = AppFolder;
            Task.Run(() =>
            {
                List<string> problems = null; string error = null;
                try
                {
                    string zip = Updater.Download(r, pc => OnUi(() => Log(string.Format(L.T("Downloading... {0}%"), pc))));
                    OnUi(() => Log(L.T("Downloaded and checked. Installing...")));
                    problems = Updater.Install(zip, app);
                }
                catch (Exception ex) { error = ex.Message; }
                OnUi(() =>
                {
                    _updBusy = false;
                    if (error != null) { Log(L.T("The update didn't work: ") + error + L.T(" Nothing was changed. You can download it from GitHub instead.")); RefreshUpdateBox(); return; }
                    foreach (string pr in problems) Log(L.T("Couldn't replace ") + pr);
                    Log(string.Format(L.T("KhmerVoice Manager {0} is installed. Starting it..."), r.Version));
                    try
                    {
                        Process.Start(new ProcessStartInfo(Path.Combine(app, Updater.ExeName), "--updated") { WorkingDirectory = app, UseShellExecute = true });
                        _task = null;
                        Application.Exit();
                    }
                    catch (Exception ex) { Log(L.T("Start the app again yourself: ") + ex.Message); }
                });
            });
        }
    }
}
