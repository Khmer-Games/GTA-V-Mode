// KhmerVoice Manager - Import car: the parts that don't touch the window.
//  CarPage     one allowed GET of a public gta5-mods.com car page (title, version, author, size, file fingerprints)
//  CarFiles    the Downloads folder, SHA-256, the browser's "downloaded from" note, safe unpacking (.zip / .rar / .7z)
//  Rpf7        a small, bounded reader for unencrypted ("OPEN") RPF7 archives, to find spawn names inside dlc.rpf
//  CarAnalysis what kind of car mod a folder holds, its spawn names, and whether it is already Enhanced format
//  CarRecord   one car in the Cars list (car.txt), kept in %LOCALAPPDATA%\KhmerVoiceManager\cars\<id>\
// Nothing here writes to the game folder. The site's download pages (/download/) and search are never requested:
// the user downloads in the browser, and the Manager only picks up and checks the file. Car archives are untrusted:
// every reader here has limits (size, count, depth, time) so a broken or hostile file can't hang or crash the app.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace KhmerVoiceManager
{
    /// <summary>What a gta5-mods.com car page says about the car.</summary>
    internal sealed class CarPage
    {
        public string Url, Slug, Title = "", Version = "", Author = "", SizeText = "";
        public string Category = "vehicles";                                 // "vehicles" or "paintjobs"
        public readonly List<string> LinkedVehicles = new List<string>();    // /vehicles/<slug> pages the description links to
        public readonly List<string> DescModels = new List<string>();        // model names in the install steps (m6f13.ytd, dlcpacks\m6f13\)
        public readonly List<string> Tags = new List<string>();
        public readonly List<string> Sha256 = new List<string>();   // fingerprints of the page's files, current version first
        public string CurrentSha { get { return Sha256.Count > 0 ? Sha256[0] : null; } }

        // www. or a language site (zh., pt.), and the language path form (/zh/vehicles/...) are the same page
        private static readonly Regex LinkRx = new Regex(@"^(?:https?://)?(?:[a-z]{2,3}(?:-[a-z]{2})?\.|www\.)?gta5-mods\.com/(?:[a-z]{2}(?:-[a-z]{2})?/)?(vehicles|paintjobs)/([a-z0-9][a-z0-9-]{0,200})/?(?:[?#].*)?$", RegexOptions.IgnoreCase);

        /// <summary>A car page link (https://www.gta5-mods.com/vehicles/&lt;name&gt;); download and search pages are refused.</summary>
        public static bool IsCarLink(string text, out string url, out string slug)
        {
            string category;
            return IsModLink(text, out url, out slug, out category) && category == "vehicles";
        }

        /// <summary>A car or paint job page link (/vehicles/&lt;name&gt; or /paintjobs/&lt;name&gt;); download and search pages are refused.</summary>
        public static bool IsModLink(string text, out string url, out string slug, out string category)
        {
            url = slug = category = null;
            Match m = LinkRx.Match((text ?? "").Trim());
            if (!m.Success) return false;
            category = m.Groups[1].Value.ToLowerInvariant();
            slug = m.Groups[2].Value.ToLowerInvariant();
            url = "https://www.gta5-mods.com/" + category + "/" + slug;
            return true;
        }

        public bool IsPaintJob { get { return Category == "paintjobs"; } }

        /// <summary>The car's name without the bracketed extras: "Jetour T2 2024 [Add-on | FiveM]" -> "Jetour T2 2024".</summary>
        public string ShortName
        {
            get
            {
                string t = Regex.Replace(Title ?? "", @"\s*[\[(][^\])]*[\])]\s*", " ").Trim();
                return t.Length > 0 ? t : (Slug ?? "car");
            }
        }

        /// <summary>One GET of the public car page (allowed by the site's robots.txt). Throws on network errors.</summary>
        public static CarPage Fetch(string url, string slug)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12 | (SecurityProtocolType)12288;   // TLS 1.2 / 1.3
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) KhmerVoiceManager/" + MainForm.AppVersion;
            req.Accept = "text/html";
            req.Timeout = 20000;
            req.ReadWriteTimeout = 20000;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                var sb = new StringBuilder();
                var buf = new char[16384];
                int n;
                while ((n = r.Read(buf, 0, buf.Length)) > 0 && sb.Length < 4 * 1024 * 1024) sb.Append(buf, 0, n);   // a page is ~80 KB
                string html = sb.ToString();
                if (html.IndexOf("gta5-mods", StringComparison.OrdinalIgnoreCase) < 0 || html.IndexOf("og:title", StringComparison.OrdinalIgnoreCase) < 0)
                    throw new WebException(L.T("the site may be asking for a browser check"));
                return Parse(url, slug, html);
            }
        }

        private static string Clean(string s) { return Regex.Replace(WebUtility.HtmlDecode(s ?? ""), @"\p{C}+", " ").Trim(); }

        /// <summary>Texture dictionaries many vehicles share: never the name of the vehicle a paint job is for.</summary>
        internal static readonly HashSet<string> SharedTextures = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "vehshare", "vehshare_worn", "vehshare_truck", "vehshare_army", "vehicles", "vehshare_tyres", "dlc", "livery", "plates", "platetextures", "vehicle_generic" };

        public static CarPage Parse(string url, string slug, string html)
        {
            var p = new CarPage { Url = url, Slug = slug, Category = url != null && url.IndexOf("/paintjobs/", StringComparison.OrdinalIgnoreCase) >= 0 ? "paintjobs" : "vehicles" };
            // the site shows a paint job's page under /vehicles/ too: the page's own download link says what it really is
            // (the link is only read here, never opened)
            Match cat = Regex.Match(html, @"href=""(?:https?://[^""/]*gta5-mods\.com)?(?:/[a-z]{2}(?:-[a-z]{2})?)?/(vehicles|paintjobs)/" + Regex.Escape(slug ?? "") + @"/download/\d+""", RegexOptions.IgnoreCase);
            if (cat.Success)
            {
                p.Category = cat.Groups[1].Value.ToLowerInvariant();
                p.Url = "https://www.gta5-mods.com/" + p.Category + "/" + slug;
            }
            Match m = Regex.Match(html, @"<meta[^>]+property=""og:title""[^>]+content=""([^""]*)""", RegexOptions.IgnoreCase);
            if (m.Success) p.Title = Clean(m.Groups[1].Value);
            m = Regex.Match(html, @"<h1>\s*[^<]*<span class=""version"">([^<]*)</span>", RegexOptions.IgnoreCase);
            if (m.Success) p.Version = Clean(m.Groups[1].Value);
            m = Regex.Match(html, @"""author""\s*:\s*""([^""]*)""");
            if (m.Success) p.Author = Clean(m.Groups[1].Value);
            if (p.Author.Length == 0)
            {
                m = Regex.Match(html, @"class=""username""[^>]*>([^<]*)<");
                if (m.Success) p.Author = Clean(m.Groups[1].Value);
            }
            m = Regex.Match(html, @"class=""file-size"">\s*,?\s*([^<]+)<");
            if (m.Success) p.SizeText = Clean(m.Groups[1].Value);
            foreach (Match t in Regex.Matches(html, @"href=""/all/tags/([a-z0-9-]+)/", RegexOptions.IgnoreCase))
                if (!p.Tags.Contains(t.Groups[1].Value)) p.Tags.Add(t.Groups[1].Value);
            // the main download area's VirusTotal link comes first: that is the current version
            foreach (Match h in Regex.Matches(html, @"virustotal\.com/(?:gui/)?file/([0-9a-f]{64})", RegexOptions.IgnoreCase))
            {
                string s = h.Groups[1].Value.ToLowerInvariant();
                if (!p.Sha256.Contains(s)) p.Sha256.Add(s);
            }
            // the description: which car it links to ("Mod comes from <a href=.../vehicles/...>") and the model names in its steps
            int d = html.IndexOf("class=\"description-body", StringComparison.OrdinalIgnoreCase);
            if (d >= 0)
            {
                int end = html.IndexOf("</div>", d, StringComparison.OrdinalIgnoreCase);
                string desc = html.Substring(d, Math.Min((end > d ? end : html.Length) - d, 200000));
                foreach (Match v in Regex.Matches(desc, @"href=""(?:https?://(?:[a-z]{2,3}(?:-[a-z]{2})?\.|www\.)?gta5-mods\.com)?(?:/[a-z]{2}(?:-[a-z]{2})?)?/vehicles/([a-z0-9][a-z0-9-]{0,200})/?""", RegexOptions.IgnoreCase))
                {
                    string s = v.Groups[1].Value.ToLowerInvariant();
                    if (!p.LinkedVehicles.Contains(s) && p.LinkedVehicles.Count < 8) p.LinkedVehicles.Add(s);
                }
                string text = WebUtility.HtmlDecode(Regex.Replace(desc, "<[^>]+>", " "));
                foreach (Match v in Regex.Matches(text, @"(?:\b([a-z0-9_]{2,32})(?:\+hi|_hi)?\.ytd\b|dlcpacks[\\/]+([a-z0-9_]{2,32})[\\/])", RegexOptions.IgnoreCase))
                {
                    string s = (v.Groups[1].Success ? v.Groups[1].Value : v.Groups[2].Value).ToLowerInvariant();
                    if (CarAnalysis.IsSpawnName(s) && !SharedTextures.Contains(s) && !p.DescModels.Contains(s) && p.DescModels.Count < 8) p.DescModels.Add(s);
                }
            }
            return p;
        }
    }

    internal static class CarFiles
    {
        [DllImport("shell32.dll")] private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);

        /// <summary>The user's Downloads folder, also when it was moved to another drive.</summary>
        public static string DownloadsFolder()
        {
            try
            {
                IntPtr p;
                if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, IntPtr.Zero, out p) == 0)
                {
                    string s = Marshal.PtrToStringUni(p);
                    Marshal.FreeCoTaskMem(p);
                    if (Directory.Exists(s)) return s;
                }
            }
            catch { }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        }

        /// <summary>Files in Downloads and one folder down (some download managers use Downloads\Compressed).</summary>
        public static List<FileInfo> DownloadedFiles()
        {
            var list = new List<FileInfo>();
            try
            {
                var root = new DirectoryInfo(DownloadsFolder());
                list.AddRange(root.GetFiles());
                foreach (DirectoryInfo d in root.GetDirectories().Take(64))
                    try { list.AddRange(d.GetFiles()); } catch { }
            }
            catch { }
            return list;
        }

        private static readonly string[] Unfinished = { ".crdownload", ".part", ".partial", ".tmp", ".opdownload", ".download" };

        /// <summary>gta5-mods.com saves files as "&lt;6 hex&gt;-&lt;original name&gt;"; browsers' unfinished files are skipped.</summary>
        public static bool LooksLikeModFile(string path)
        {
            string n = Path.GetFileName(path);
            return Regex.IsMatch(n, @"^[0-9a-f]{6}-", RegexOptions.IgnoreCase) && !Unfinished.Contains(Path.GetExtension(n).ToLowerInvariant());
        }

        public static string Sha256Of(string file)
        {
            using (var sha = SHA256.Create())
            using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 20))
                return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr sec, uint disposition, uint flags, IntPtr template);

        /// <summary>Where the browser says the file came from (its "Zone.Identifier" note), or "".</summary>
        public static string HostUrlOf(string file)
        {
            try
            {
                using (SafeFileHandle h = CreateFileW(file + ":Zone.Identifier", 0x80000000, 1, IntPtr.Zero, 3, 0, IntPtr.Zero))
                {
                    if (h.IsInvalid) return "";
                    using (var fs = new FileStream(h, FileAccess.Read))
                    using (var r = new StreamReader(fs))
                    {
                        var buf = new char[8192];
                        int n = r.Read(buf, 0, buf.Length);
                        Match m = Regex.Match(new string(buf, 0, Math.Max(0, n)), @"^HostUrl=(.+)$", RegexOptions.Multiline);
                        return m.Success ? m.Groups[1].Value.Trim() : "";
                    }
                }
            }
            catch { return ""; }
        }

        /// <summary>The car page name in a "downloaded from" address https://files.gta5-mods.com/uploads/&lt;slug&gt;/..., else null.</summary>
        public static string SlugFromHostUrl(string host)
        {
            Uri u;
            if (string.IsNullOrEmpty(host) || !Uri.TryCreate(host, UriKind.Absolute, out u)) return null;
            if (u.Scheme != Uri.UriSchemeHttps || !u.Host.Equals("files.gta5-mods.com", StringComparison.OrdinalIgnoreCase)) return null;
            string[] seg = u.AbsolutePath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (seg.Length < 3 || !seg[0].Equals("uploads", StringComparison.OrdinalIgnoreCase)) return null;
            string slug = seg[1].ToLowerInvariant();
            return Regex.IsMatch(slug, "^[a-z0-9][a-z0-9-]{0,200}$") ? slug : null;
        }

        public static bool IsFromGta5Mods(string host)
        {
            Uri u;
            return !string.IsNullOrEmpty(host) && Uri.TryCreate(host, UriKind.Absolute, out u) && u.Host.Equals("files.gta5-mods.com", StringComparison.OrdinalIgnoreCase);
        }

        public static long MaxUnpackBytes = 8L * 1024 * 1024 * 1024;   // a car is rarely over 1 GB unpacked
        public static int MaxUnpackFiles = 20000;   // (not const: the tests lower both)

        /// <summary>Unpacks a .zip, .rar or .7z into the empty folder dest. Nothing from the archive is ever run.
        /// Limits: total size, file and folder count, path length, free disk space, 10 minutes; no links.
        /// Returns null when it worked, else what went wrong.</summary>
        public static string Extract(string archive, string dest)
        {
            int skipped;
            return Extract(archive, dest, out skipped);
        }

        /// <summary>As Extract; skipped = entries left out because Windows' tar can't read their (non-Latin) names.</summary>
        public static string Extract(string archive, string dest, out int skipped)
        {
            skipped = 0;
            Directory.CreateDirectory(dest);
            string full = Path.GetFullPath(dest).TrimEnd('\\') + "\\";
            string ext = Path.GetExtension(archive).ToLowerInvariant();
            try
            {
                if (ext == ".zip" || ext == ".oiv")
                {
                    long cap = Math.Min(MaxUnpackBytes, Math.Max(0, FreeSpace(full) - Reserve));
                    using (ZipArchive zip = ZipFile.OpenRead(archive))
                    {
                        if (zip.Entries.Count > MaxUnpackFiles) return L.F("The archive has too many files ({0}) - not unpacked.", zip.Entries.Count);
                        long total = zip.Entries.Sum(e => e.Length);
                        if (total > cap) return L.F("The archive would need {0} MB to unpack - more than allowed or free on the drive.", total >> 20);
                        long written = 0;
                        foreach (ZipArchiveEntry e in zip.Entries)
                        {
                            if (full.Length + e.FullName.Length > MaxPathChars) return L.T("The archive has a file with a very long path - not unpacked.");
                            string target = Path.GetFullPath(Path.Combine(dest, e.FullName));
                            if (!target.StartsWith(full, StringComparison.OrdinalIgnoreCase)) return L.T("The archive has a file that points outside its folder - not unpacked.");
                            if (e.FullName.EndsWith("/") || e.FullName.EndsWith("\\")) { Directory.CreateDirectory(target); continue; }
                            Directory.CreateDirectory(Path.GetDirectoryName(target));
                            using (Stream src = e.Open())
                            using (var dst = new FileStream(target, FileMode.Create, FileAccess.Write))
                            {
                                var buf = new byte[81920];
                                int n;
                                long left = e.Length;
                                while ((n = src.Read(buf, 0, buf.Length)) > 0)
                                {
                                    left -= n; written += n;
                                    if (left < 0 || written > cap) return L.T("The archive unpacks to more than it says - not unpacked.");
                                    dst.Write(buf, 0, n);
                                }
                            }
                        }
                    }
                    return null;
                }
                if (ext != ".rar" && ext != ".7z") return L.F("The Manager opens car mods packed as .zip, .rar or .7z - this is a {0}.", ext.Length > 0 ? ext : L.T("file without a type"));
                return ExtractWithTar(archive, full, ext, out skipped);
            }
            catch (Exception ex) { return L.F("Couldn't unpack it: {0}", ex.Message); }
        }

        private const long Reserve = 2L * 1024 * 1024 * 1024;   // always leave 2 GB free on the drive
        private const int MaxPathChars = 240;                    // stay clear of Windows' 260-character path limit

        private static long FreeSpace(string path)
        {
            try { return new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace; } catch { return long.MaxValue / 4; }
        }

        // .rar and .7z: Windows' own tar.exe (libarchive), by full path so no other "tar" on PATH is used.
        // tar gets its arguments in the ANSI code page, so it never sees a path: it runs inside dest (Windows passes the
        // working folder in Unicode) and reads a copy of the archive with a plain name next to it.
        // Before anything is written, it lists the archive twice: names (count, "..", drive or absolute paths, length) and
        // types and declared sizes (links refused; the total must fit - tar sizes each file to its declared size at once).
        // While it unpacks, the drive's free space is watched (a file still being written shows 0 bytes in a folder
        // listing, free space doesn't lie), and the tree is checked again once it has finished.
        // Names outside the ANSI code page (Khmer, Cyrillic, Chinese...) can't be read by Windows' tar: it skips those
        // entries in the listing and the unpack alike, and the count comes back in skipped.
        private static string ExtractWithTar(string archive, string full, string ext, out int skipped)
        {
            skipped = 0;
            string tar = Path.Combine(Environment.SystemDirectory, "tar.exe");
            if (!File.Exists(tar)) return L.T("Windows' tar.exe wasn't found, so .rar and .7z files can't be unpacked here (it comes with Windows 10 1803 and newer).");
            if (IsProgram(archive))
                return L.T("This file is a self-extracting program, not a plain archive - the Manager never runs or unpacks those. Download the .rar, .zip or .7z version.");
            if (IsRarVolume(archive))   // checked for every file: tar goes by the contents, not the name
                return L.T("This is one part of a multi-part RAR. Join the parts first (open part 1 in WinRAR and save it as one .rar, .zip or .7z).");
            long archiveLen = new FileInfo(archive).Length;
            if (FreeSpace(full) - archiveLen < Reserve) return L.F("There isn't enough free space on drive {0} to check this car (keep at least 2 GB free).", Path.GetPathRoot(full));
            string input = Path.Combine(Path.GetDirectoryName(full.TrimEnd('\\')), "input" + ext);
            File.Copy(archive, input, true);
            string arg = " -f \"..\\" + Path.GetFileName(input) + "\"";
            int unreadable;

            // 1. names
            int listed = 0;
            string stop = RunTar(tar, "-t" + arg, full, TimeSpan.FromMinutes(2), line =>
            {
                if (++listed > MaxUnpackFiles) return L.T("The archive has too many files - not unpacked.");
                string n = line.Replace('\\', '/');
                if (n.StartsWith("/") || Regex.IsMatch(n, "^[A-Za-z]:") || n.Split('/').Any(x => x.Trim() == ".."))
                    return L.T("The archive has a file that points outside its folder - not unpacked.");
                if (full.Length + n.Length > MaxPathChars) return L.T("The archive has a file with a very long path - not unpacked.");
                return null;
            }, null, out unreadable);
            if (stop != null) return TarMessage(stop, L.T("Couldn't read the archive"));

            // 2. types and declared sizes ("-rw-r--r--  0 0      0      157771 May 28  2017 name"; --numeric-owner keeps
            //    the owner columns plain numbers, so nothing from the archive can shift the size column)
            long declared = 0;
            int lines = 0;
            stop = RunTar(tar, "-tv --numeric-owner" + arg, full, TimeSpan.FromMinutes(2), line =>
            {
                if (++lines > MaxUnpackFiles) return L.T("The archive has too many files - not unpacked.");
                Match m = ListLine.Match(line);
                if (!m.Success) return L.T("The archive has an entry the Manager can't check - not unpacked.");
                char type = m.Groups[1].Value[0];
                if (type == 'l' || type == 'h') return L.T("The archive has links in it - not unpacked.");
                if (type != '-' && type != 'd') return L.T("The archive has a special file in it - not unpacked.");
                long size;
                if (!long.TryParse(m.Groups[2].Value, out size) || size < 0) return L.T("The archive has an entry the Manager can't check - not unpacked.");
                declared += size;
                if (declared > MaxUnpackBytes) return L.F("The archive would unpack to more than {0} GB - not unpacked.", MaxUnpackBytes >> 30);
                return null;
            }, null, out unreadable);
            if (stop != null) return TarMessage(stop, L.T("Couldn't read the archive"));
            if (declared > FreeSpace(full) - Reserve)
                return L.F("The archive needs {0} MB to unpack - more than is free on drive {1} (keeping 2 GB free).", declared >> 20, Path.GetPathRoot(full));

            // 3. unpack, watching free space, the number of files and folders, and the time
            long startFree = FreeSpace(full);
            long floor = Math.Max(Reserve, startFree - MaxUnpackBytes);
            int tick = 0;
            stop = RunTar(tar, "-x" + arg, full, TimeSpan.FromMinutes(10), null, () =>
            {
                long now = FreeSpace(full);
                if (now < floor) return L.T("The archive unpacks to more than is allowed or free on the drive - stopped.");
                if (++tick % 4 == 0)
                {
                    int count = 0;
                    foreach (FsItem f in WalkTree(full))
                    {
                        if (++count > MaxUnpackFiles) return L.T("The archive has too many files - stopped.");
                        if ((f.Attributes & ReparsePoint) != 0) return L.T("The archive has links in it - stopped.");
                    }
                }
                return null;
            }, out unreadable);
            if (stop != null) return TarMessage(stop, L.T("Couldn't unpack it"));
            skipped = unreadable;

            // 4. check what was written
            long size2 = 0; int items = 0;
            foreach (FsItem f in WalkTree(full))
            {
                size2 += f.Size;
                if (++items > MaxUnpackFiles) return L.T("The archive has too many files - not unpacked.");
                if ((f.Attributes & ReparsePoint) != 0) return L.T("The archive has links in it - not unpacked.");
                if (f.Path.Length - LongPrefix.Length > MaxPathChars + 20) return L.T("The archive has a file with a very long path - not unpacked.");
            }
            if (size2 > MaxUnpackBytes) return L.T("The archive unpacks to more than is allowed - not unpacked.");
            return null;
        }

        // type, 9 permission letters (an 11th "+" when there are ACLs), links, uid, gid, size, then date and name
        private static readonly Regex ListLine = new Regex(@"\A([-dlhcbps])[-rwxsStTl]{9}[+ ]?\s+\d+\s+\d+\s+\d+\s+(\d+)\s");

        /// <summary>tar's own failure text ("tar:..." from RunTar) as something a player understands; other reasons as they are.</summary>
        private static string TarMessage(string stop, string what)
        {
            if (!stop.StartsWith("tar:")) return stop;
            string e = stop.Substring(4).TrimStart(':', ' ');
            string low = e.ToLowerInvariant();
            if (low.Contains("passphrase") || low.Contains("password") || low.Contains("encrypt"))
                return L.T("This archive is password-protected, so the Manager can't open it.");
            if (low.Contains("unsupported structure of file header extra data") || low.Contains("solid archive support unavailable"))
                return L.T("This RAR uses a feature Windows can't read (a recovery record, or an old solid RAR). Re-save it as .zip or .7z, or install it straight with ModDropV.");
            if (low.Contains("can't create")) return L.F("{0}: it has a link or a name Windows can't create.", what);
            if (low.Contains("memory") || low.Contains("allocat")) return L.T("The archive needs too much memory to open - not unpacked.");
            if (low.Contains("crc") || low.Contains("checksum") || low.Contains("bad rar file data") || low.Contains("truncated"))
                return L.T("The archive is damaged (or its contents are password-protected), so the Manager can't open it. Download it again.");
            if (e.Length > 300) e = e.Substring(0, 300) + "…";
            return e.Length > 0 ? L.F("{0}: {1}", what, e) : L.F("{0}.", what);
        }

        private static readonly Regex SkipLine = new Regex(@"\Atar(?:\.exe)?: Archive entry has empty or unreadable filename \.\.\. skipping\.?\z");
        private static readonly Regex DelayLine = new Regex(@"\Atar(?:\.exe)?: Error exit delayed from previous errors\.?\z");

        /// <summary>Reads a stream line by line with a fixed limit per line, so no output can use up the Manager's memory.</summary>
        private static void Pump(TextReader r, int maxLine, Action<string> line, Action tooLong)
        {
            var buf = new char[8192];
            var cur = new StringBuilder();
            bool over = false;
            int n;
            while ((n = r.Read(buf, 0, buf.Length)) > 0)
                for (int i = 0; i < n; i++)
                {
                    char c = buf[i];
                    if (c == '\n') { if (!over) line(cur.ToString().TrimEnd('\r')); cur.Clear(); over = false; continue; }
                    if (over) continue;
                    if (cur.Length >= maxLine) { over = true; cur.Clear(); tooLong(); continue; }
                    cur.Append(c);
                }
            if (cur.Length > 0 && !over) line(cur.ToString().TrimEnd('\r'));
        }

        /// <summary>Runs tar inside dir. onLine sees each line it prints (a listing); watch runs four times a second.
        /// Either can return a reason to stop it. Returns null when tar finished fine, "tar:..." when tar failed,
        /// else the reason it was stopped. Entries tar skips for an unreadable name are counted (exit code 1 with only
        /// those warnings is a success). tar is tied to the Manager: if the Manager ends, Windows ends tar too.</summary>
        private static string RunTar(string tar, string args, string dir, TimeSpan limit, Func<string, string> onLine, Func<string> watch, out int unreadable)
        {
            var psi = new ProcessStartInfo(tar, args)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true, RedirectStandardInput = true, WorkingDirectory = dir,
            };
            var err = new StringBuilder();
            int skippedNames = 0;
            bool otherErrors = false;
            string reason = null;
            object gate = new object();
            Action<string> stop = why => { lock (gate) if (reason == null) reason = why; };
            using (var p = new Process { StartInfo = psi })
            {
                p.Start();
                TieToManager(p);
                try { p.StandardInput.Close(); } catch { }   // nothing to type: a password prompt ends at once
                var outThread = new System.Threading.Thread(() =>
                {
                    try
                    {
                        Pump(p.StandardOutput, 4096, l =>
                        {
                            if (onLine == null) return;
                            lock (gate) if (reason == null) reason = onLine(l);
                        }, () => stop(L.T("The archive has a file with a very long path - not unpacked.")));
                    }
                    catch { }
                }) { IsBackground = true };
                var errThread = new System.Threading.Thread(() =>
                {
                    try
                    {
                        Pump(p.StandardError, 2048, l =>
                        {
                            string t = l.Trim();
                            if (t.Length == 0) return;
                            lock (err)
                            {
                                if (SkipLine.IsMatch(t)) { if (++skippedNames > MaxUnpackFiles) stop(L.T("The archive has too many files - not unpacked.")); }
                                else if (!DelayLine.IsMatch(t)) { otherErrors = true; if (err.Length < 600) err.Append(err.Length > 0 ? " " : "").Append(t); }
                            }
                        }, () => { lock (err) otherErrors = true; });
                    }
                    catch { }
                }) { IsBackground = true };
                outThread.Start();
                errThread.Start();
                var sw = Stopwatch.StartNew();
                string why2 = null;
                while (!p.WaitForExit(250))
                {
                    lock (gate) why2 = reason;
                    if (why2 == null && watch != null) why2 = watch();
                    if (why2 == null && sw.Elapsed > limit) why2 = L.F("Unpacking took longer than {0} minutes - stopped.", (int)limit.TotalMinutes);
                    if (why2 != null) { try { p.Kill(); } catch { } p.WaitForExit(5000); break; }
                }
                outThread.Join(10000);
                errThread.Join(10000);
                lock (err) unreadable = skippedNames;
                if (why2 != null) return why2;
                lock (gate) if (reason != null) return reason;
                if (watch != null) { string w = watch(); if (w != null) return w; }
                bool ok;
                string text;
                lock (err) { ok = p.ExitCode == 0 || (p.ExitCode == 1 && !otherErrors && skippedNames > 0); text = err.ToString(); }
                return ok ? null : "tar:" + text;
            }
        }

        /// <summary>True for one part of a multi-part RAR (RAR4 or RAR5 "volume" flag): tar would unpack part 1 and fill the rest with zeros.</summary>
        private static bool IsRarVolume(string file)
        {
            try
            {
                var b = new byte[64];
                int n;
                using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) n = fs.Read(b, 0, b.Length);
                byte[] sig = { 0x52, 0x61, 0x72, 0x21, 0x1A, 0x07 };
                for (int i = 0; i < 6; i++) if (n <= i || b[i] != sig[i]) return false;
                if (n > 7 && b[6] == 0x01 && b[7] == 0x00)
                {
                    // RAR5: CRC32, then header size, type (1 = main), header flags, [extra size], [data size], archive flags (1 = volume)
                    int p = 12;
                    ulong size, type, flags, skip, arc;
                    if (!Vint(b, n, ref p, out size) || !Vint(b, n, ref p, out type) || type != 1 || !Vint(b, n, ref p, out flags)) return false;
                    if ((flags & 1) != 0 && !Vint(b, n, ref p, out skip)) return false;
                    if ((flags & 2) != 0 && !Vint(b, n, ref p, out skip)) return false;
                    return Vint(b, n, ref p, out arc) && (arc & 1) != 0;
                }
                if (n > 11 && b[6] == 0x00) return b[9] == 0x73 && ((b[10] | (b[11] << 8)) & 1) != 0;   // RAR4 MAIN_HEAD flags: 1 = volume
            }
            catch { }
            return false;
        }

        /// <summary>A Windows or Linux program ("MZ" / ELF header): self-extracting archives are programs.</summary>
        private static bool IsProgram(string file)
        {
            try
            {
                var b = new byte[4];
                int n;
                using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) n = fs.Read(b, 0, 4);
                return (n >= 2 && b[0] == (byte)'M' && b[1] == (byte)'Z') || (n == 4 && b[0] == 0x7F && b[1] == (byte)'E' && b[2] == (byte)'L' && b[3] == (byte)'F');
            }
            catch { return false; }
        }

        private static bool Vint(byte[] b, int n, ref int p, out ulong v)
        {
            v = 0;
            for (int shift = 0; p < n && shift < 64; shift += 7)
            {
                byte x = b[p++];
                v |= (ulong)(x & 0x7F) << shift;
                if ((x & 0x80) == 0) return true;
            }
            return false;
        }

        // ---- a Windows job that ends tar when the Manager ends (closed, crashed or killed)

        [StructLayout(LayoutKind.Sequential)]
        private struct JobBasicLimits { public long PerProcessUserTimeLimit, PerJobUserTimeLimit; public uint LimitFlags; public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize; public uint ActiveProcessLimit; public UIntPtr Affinity; public uint PriorityClass, SchedulingClass; }
        [StructLayout(LayoutKind.Sequential)]
        private struct IoCounters { public ulong ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes; }
        [StructLayout(LayoutKind.Sequential)]
        private struct JobExtendedLimits { public JobBasicLimits Basic; public IoCounters Io; public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed; }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr CreateJobObjectW(IntPtr sec, string name);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetInformationJobObject(IntPtr job, int infoClass, ref JobExtendedLimits info, int size);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        internal static ulong TarMemoryLimit = 2UL << 30;   // tar may use at most 2 GB (not const: a test lowers it)
        private static IntPtr _job;
        private static readonly object JobGate = new object();

        private static void TieToManager(Process p)
        {
            try
            {
                lock (JobGate)
                {
                    if (_job == IntPtr.Zero)
                    {
                        IntPtr j = CreateJobObjectW(IntPtr.Zero, null);
                        if (j == IntPtr.Zero) return;
                        var info = new JobExtendedLimits();
                        info.Basic.LimitFlags = 0x2000 | 0x100;   // KILL_ON_JOB_CLOSE (the handle closes when the Manager ends) + PROCESS_MEMORY
                        info.ProcessMemoryLimit = new UIntPtr(TarMemoryLimit);   // real cars need a few MB
                        if (!SetInformationJobObject(j, 9, ref info, Marshal.SizeOf(typeof(JobExtendedLimits)))) return;
                        _job = j;   // kept open for the Manager's whole life on purpose
                    }
                }
                AssignProcessToJobObject(_job, p.Handle);
            }
            catch { }
        }

        // ---- folder walking and deleting that works with paths over 260 characters and never follows links

        internal struct FsItem { public string Path; public uint Attributes; public long Size; }

        private const uint ReparsePoint = 0x400, DirectoryAttr = 0x10;
        private const string LongPrefix = @"\\?\";

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FindData
        {
            public uint Attributes; public System.Runtime.InteropServices.ComTypes.FILETIME Created, Accessed, Written;
            public uint SizeHigh, SizeLow, Reserved0, Reserved1;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string AltName;
        }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr FindFirstFileExW(string name, int level, out FindData data, int search, IntPtr filter, int flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool FindNextFileW(IntPtr h, out FindData data);
        [DllImport("kernel32.dll")] private static extern bool FindClose(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern uint GetFileAttributesW(string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool SetFileAttributesW(string name, uint attributes);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool DeleteFileW(string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool RemoveDirectoryW(string name);

        private static string Long(string path)
        {
            if (path.StartsWith(LongPrefix)) return path.TrimEnd('\\');
            string f = Path.GetFullPath(path).TrimEnd('\\');
            return f.StartsWith(@"\\") ? LongPrefix + "UNC\\" + f.Substring(2) : LongPrefix + f;
        }

        /// <summary>Everything under root (not root itself), folders before what is in them. Links are listed, not followed.</summary>
        internal static IEnumerable<FsItem> WalkTree(string root)
        {
            var stack = new Stack<string>();
            stack.Push(Long(root));
            while (stack.Count > 0)
            {
                string d = stack.Pop();
                var found = new List<FsItem>();
                FindData fd;
                IntPtr h = FindFirstFileExW(d + "\\*", 1 /* basic: no short names */, out fd, 0, IntPtr.Zero, 0);
                if (h == new IntPtr(-1)) continue;
                try
                {
                    do
                    {
                        if (fd.Name == "." || fd.Name == "..") continue;
                        found.Add(new FsItem { Path = d + "\\" + fd.Name, Attributes = fd.Attributes, Size = ((long)fd.SizeHigh << 32) | fd.SizeLow });
                    } while (FindNextFileW(h, out fd));
                }
                finally { FindClose(h); }
                foreach (FsItem f in found)
                {
                    yield return f;
                    if ((f.Attributes & DirectoryAttr) != 0 && (f.Attributes & ReparsePoint) == 0) stack.Push(f.Path);
                }
            }
        }

        /// <summary>Deletes a folder tree, read-only files and paths over 260 characters included, without following links out of it.</summary>
        public static void DeleteTree(string dir)
        {
            try
            {
                string root = Long(dir);
                uint a = GetFileAttributesW(root);
                if (a == uint.MaxValue) return;
                if ((a & ReparsePoint) != 0) { if (!RemoveDirectoryW(root)) DeleteFileW(root); return; }   // a link: remove the link only
                if ((a & DirectoryAttr) == 0) { SetFileAttributesW(root, 0x80); DeleteFileW(root); return; }
                var folders = new List<string> { root };
                foreach (FsItem f in WalkTree(root))
                {
                    bool dirItem = (f.Attributes & DirectoryAttr) != 0;
                    if ((f.Attributes & ReparsePoint) != 0) { if (dirItem) RemoveDirectoryW(f.Path); else DeleteFileW(f.Path); continue; }   // a link: only the link goes
                    if ((f.Attributes & 0x7) != 0) SetFileAttributesW(f.Path, 0x80);   // read-only, hidden or system -> normal
                    if (dirItem) folders.Add(f.Path); else DeleteFileW(f.Path);
                }
                if ((a & 0x7) != 0) SetFileAttributesW(root, 0x80);
                for (int i = folders.Count - 1; i >= 1; i--) RemoveDirectoryW(folders[i]);   // innermost first
                RemoveDirectoryW(root);
            }
            catch { }
        }

        /// <summary>Writes a text file so that a failure part-way (a full disk) never leaves it cut short: the new text goes to
        /// a temporary file next to it, which then replaces the old one. A read-only file is refused, as File.WriteAllLines would.</summary>
        public static void WriteAllLinesSafely(string path, IEnumerable<string> lines, Encoding enc)
        {
            if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0) throw new UnauthorizedAccessException(L.F("The file {0} is read-only.", Path.GetFileName(path)));
            string tmp = path + ".kvm-new";
            File.WriteAllLines(tmp, lines, enc);
            try
            {
                if (File.Exists(path)) File.Replace(tmp, path, null, true);
                else File.Move(tmp, path);
            }
            catch (IOException)
            {
                // some drives can't swap files: copy over instead (still only after the new text was fully written)
                File.Copy(tmp, path, true);
                File.Delete(tmp);
            }
            finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch { } }
        }

        public static string UnpackRoot { get { return Path.Combine(Path.GetTempPath(), "KhmerVoiceManager", "unpack"); } }

        /// <summary>Leftovers from an import that was cut off (app closed, power loss).</summary>
        public static void CleanOldUnpacks()
        {
            try
            {
                if (!Directory.Exists(UnpackRoot)) return;
                foreach (string d in Directory.GetDirectories(UnpackRoot))
                    if (Directory.GetCreationTimeUtc(d) < DateTime.UtcNow.AddMinutes(-30)) DeleteTree(d);
            }
            catch { }
        }
    }

    /// <summary>A small reader for unencrypted ("OPEN") RPF7 archives (dlc.rpf as authors usually ship it), written
    /// from the format's public description: header, 16-byte entries, a names table, data in 512-byte blocks.
    /// Every table index is visited once, depth and counts are capped, so a broken archive can't loop or explode.</summary>
    internal static class Rpf7
    {
        internal sealed class Entry
        {
            public string Path;
            public bool IsResource;
            public long Offset;             // absolute, in the file
            public uint Size, Uncompressed, SysFlags, GfxFlags;
            public bool Encrypted;
            public int ResourceVersion { get { return (int)(((SysFlags >> 28) & 0xF) << 4 | ((GfxFlags >> 28) & 0xF)); } }
        }

        private const uint Magic = 0x52504637, Open = 0x4E45504F, DirMark = 0x7FFFFF00;
        private const int MaxEntries = 100000, MaxNested = 32, MaxDepth = 64;

        /// <summary>Every file in the archive (and in archives nested in it). Returns false when the archive is encrypted or broken.</summary>
        public static bool List(string file, List<Entry> into)
        {
            using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var parsed = new HashSet<long>();
                var queue = new Queue<KeyValuePair<long, string>>();
                queue.Enqueue(new KeyValuePair<long, string>(0, ""));
                bool first = true, ok = false;
                while (queue.Count > 0 && parsed.Count < MaxNested + 1)
                {
                    var item = queue.Dequeue();
                    if (!parsed.Add(item.Key)) continue;
                    var nested = new List<Entry>();
                    bool good = ListOne(fs, item.Key, item.Value, into, nested);
                    if (first) { ok = good; first = false; if (!good) return false; }
                    foreach (Entry n in nested)
                        if (n.Offset > item.Key && n.Offset < fs.Length && !parsed.Contains(n.Offset)) queue.Enqueue(new KeyValuePair<long, string>(n.Offset, n.Path + "/"));
                    if (into.Count >= MaxEntries) break;
                }
                return ok;
            }
        }

        /// <summary>Only the file name matters to the reader, so a very deep path keeps its end ("…/name"): memory stays small.</summary>
        private static string JoinPath(string folder, string name)
        {
            if (folder.Length == 0) return name;
            if (folder.Length > 200) folder = "…";
            return folder + "/" + name;
        }

        private static bool ListOne(FileStream s, long start, string prefix, List<Entry> into, List<Entry> nested)
        {
            if (start < 0 || start + 16 > s.Length) return false;
            var r = new BinaryReader(s);
            s.Position = start;
            if (r.ReadUInt32() != Magic) return false;
            uint count = r.ReadUInt32(), namesLen = r.ReadUInt32() & 0x0FFFFFFF, enc = r.ReadUInt32();
            if (enc != Open || count == 0 || count > MaxEntries || namesLen > 16 * 1024 * 1024) return false;
            if (start + 16 + (long)count * 16 + namesLen > s.Length) return false;
            byte[] toc = r.ReadBytes((int)(count * 16));
            byte[] names = r.ReadBytes((int)namesLen);
            Func<int, string> name = o =>
            {
                if (o < 0 || o >= names.Length) return "?";
                int e = o;
                while (e < names.Length && names[e] != 0 && e - o < 256) e++;
                return Encoding.ASCII.GetString(names, o, e - o);
            };
            // each table index is claimed when it is pushed, so it is pushed at most once (stack <= count)
            var visited = new bool[count];
            var stack = new Stack<KeyValuePair<int, string>>();
            var depth = new int[count];
            stack.Push(new KeyValuePair<int, string>(0, ""));
            visited[0] = true;
            long scanned = 0;   // in a real archive every entry has one parent, so folders list at most count children in all
            while (stack.Count > 0)
            {
                var cur = stack.Pop();
                int index = cur.Key;
                int b = index * 16;
                if (BitConverter.ToUInt32(toc, b + 4) == DirMark)
                {
                    uint firstChild = BitConverter.ToUInt32(toc, b + 8), n = BitConverter.ToUInt32(toc, b + 12);
                    if (firstChild > count || n > count - firstChild || depth[index] >= MaxDepth) continue;
                    scanned += n;
                    if (scanned > 2L * count + 16) return into.Count > 0;   // folders sharing children: a broken or hostile table
                    for (uint i = 0; i < n; i++)
                    {
                        int c = (int)(firstChild + i);
                        if (visited[c]) continue;
                        visited[c] = true;
                        int cb = c * 16;
                        string cname = BitConverter.ToUInt32(toc, cb + 4) == DirMark ? name((int)BitConverter.ToUInt32(toc, cb)) : name(BitConverter.ToUInt16(toc, cb));
                        depth[c] = depth[index] + 1;
                        stack.Push(new KeyValuePair<int, string>(c, JoinPath(cur.Value, cname)));
                    }
                    continue;
                }
                if (index == 0) return false;   // the root must be a folder
                ulong h = BitConverter.ToUInt64(toc, b);
                var e = new Entry
                {
                    Path = JoinPath(prefix.TrimEnd('/'), cur.Value),
                    Size = (uint)((h >> 16) & 0xFFFFFF),
                    Offset = start + (long)((h >> 40) & 0x7FFFFF) * 512,
                    IsResource = (h >> 63) != 0,
                };
                uint h2 = BitConverter.ToUInt32(toc, b + 8), h3 = BitConverter.ToUInt32(toc, b + 12);
                if (e.IsResource) { e.SysFlags = h2; e.GfxFlags = h3; }
                else { e.Uncompressed = h2; e.Encrypted = h3 != 0; }
                if (into.Count >= MaxEntries) return true;
                into.Add(e);
                if (!e.IsResource && e.Size == 0 && e.Path.EndsWith(".rpf", StringComparison.OrdinalIgnoreCase) && nested.Count < MaxNested) nested.Add(e);
            }
            return true;
        }

        /// <summary>A small (not encrypted) file inside the archive, e.g. vehicles.meta; null if it's bigger than max.</summary>
        public static byte[] Read(string file, Entry e, int max = 4 * 1024 * 1024)
        {
            if (e.IsResource || e.Encrypted || e.Uncompressed > max) return null;
            using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (e.Offset < 0 || e.Offset >= fs.Length) return null;
                fs.Position = e.Offset;
                if (e.Size == 0)
                {
                    var buf = new byte[e.Uncompressed];
                    int got = 0;
                    while (got < buf.Length) { int n = fs.Read(buf, got, buf.Length - got); if (n <= 0) break; got += n; }
                    return buf;
                }
                if (e.Size > max) return null;
                var packed = new byte[e.Size];
                int read = 0;
                while (read < packed.Length) { int n = fs.Read(packed, read, packed.Length - read); if (n <= 0) break; read += n; }
                using (var ds = new DeflateStream(new MemoryStream(packed, 0, read), CompressionMode.Decompress))
                using (var ms = new MemoryStream())
                {
                    var buf = new byte[65536];
                    int n;
                    while ((n = ds.Read(buf, 0, buf.Length)) > 0)
                    {
                        if (ms.Length + n > max) return null;   // inflates to more than it claims: not a real meta file
                        ms.Write(buf, 0, n);
                    }
                    return ms.ToArray();
                }
            }
        }
    }

    /// <summary>What kind of car mod a folder holds.</summary>
    internal sealed class CarVariant
    {
        public string Kind;                 // "Add-on", "FiveM", "Replacement"
        public string Folder;               // relative to the unpacked folder
        public readonly List<string> SpawnNames = new List<string>();
        public bool? Enhanced;              // true = already Enhanced (gen9) format, false = older (Legacy) format, null = unknown
        public string Note = "";
    }

    internal sealed class CarAnalysis
    {
        public readonly List<CarVariant> Variants = new List<CarVariant>();
        public CarVariant Main { get { return Variants.FirstOrDefault(v => v.Kind == "Add-on") ?? Variants.FirstOrDefault(v => v.Kind == "FiveM") ?? Variants.FirstOrDefault(); } }

        // what a paint job download holds: texture dictionaries (their names often are the vehicle's), pictures, an OIV package
        public readonly List<string> YtdNames = new List<string>();
        public int Pictures, LiveryPictures, InnerArchives;
        public bool HasOiv;
        /// <summary>For a file from a paint job page: anything ModDropV can install as one (it decides the rest).</summary>
        public bool LooksLikePaintJob { get { return YtdNames.Count > 0 || Pictures > 0 || HasOiv || InnerArchives > 0; } }
        /// <summary>For a file with no page: clear signs of a livery (texture files, or pictures in a "livery" folder or named like
        /// one) - screenshots or an OIV alone are not enough, cars come with those too.</summary>
        public bool ClearlyPaintJob { get { return YtdNames.Count > 0 || LiveryPictures > 0; } }

        private const int MaxMetaBytes = 4 * 1024 * 1024, MaxMetaFiles = 16;

        /// <summary>Spawn names are plain model names; anything else (spaces, symbols, very long) is ignored.</summary>
        private static long SizeOf(string f) { try { return new FileInfo(f).Length; } catch { return 0; } }

        public static bool IsSpawnName(string s) { return s != null && Regex.IsMatch(s, @"\A[a-z0-9_]{1,64}\z"); }

        /// <summary>RSC7 resources keep their version at bytes 4-7: yft 162 / ytd 13 is the older format, yft 171 / ytd 5 Enhanced.</summary>
        private static bool? FormatOf(string ext, int version)
        {
            ext = ext.ToLowerInvariant();
            if (ext == ".yft") return version == 171 ? true : version == 162 ? false : (bool?)null;
            if (ext == ".ytd") return version == 5 ? true : version == 13 ? false : (bool?)null;
            return null;
        }

        private static bool? FormatOfFile(string file)
        {
            try
            {
                using (var fs = File.OpenRead(file))
                {
                    var b = new byte[8];
                    if (fs.Read(b, 0, 8) < 8 || BitConverter.ToUInt32(b, 0) != 0x37435352) return null;   // "RSC7"
                    return FormatOf(Path.GetExtension(file), (int)BitConverter.ToUInt32(b, 4));
                }
            }
            catch { return null; }
        }

        /// <summary>Removes XML comments in one pass (an unclosed "&lt;!--" ends the text).</summary>
        private static string StripComments(string xml)
        {
            var sb = new StringBuilder(xml.Length);
            int i = 0;
            while (i < xml.Length)
            {
                int c = xml.IndexOf("<!--", i, StringComparison.Ordinal);
                if (c < 0) { sb.Append(xml, i, xml.Length - i); break; }
                sb.Append(xml, i, c - i);
                int end = xml.IndexOf("-->", c + 4, StringComparison.Ordinal);
                if (end < 0) break;
                i = end + 3;
            }
            return sb.ToString();
        }

        private static IEnumerable<string> ModelNames(string metaXml)
        {
            string xml = StripComments(metaXml ?? "");
            foreach (Match m in Regex.Matches(xml, @"<modelName>\s*([^<\s]{1,64})\s*</modelName>", RegexOptions.IgnoreCase))
            {
                string s = m.Groups[1].Value.ToLowerInvariant();
                if (IsSpawnName(s)) yield return s;
            }
        }

        private static bool? Combine(bool? a, bool? b) { return a == null ? b : b == null ? a : (a.Value && b.Value); }

        /// <param name="fallbackName">the archive's own name, for a pack whose spawn name can't be read</param>
        public static CarAnalysis Of(string root, string fallbackName)
        {
            var a = new CarAnalysis();
            root = Path.GetFullPath(root).TrimEnd('\\');
            var files = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Take(CarFiles.MaxUnpackFiles).ToList();
            foreach (string f in files)
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".ytd")
                {
                    string n = Regex.Replace(Path.GetFileNameWithoutExtension(f).ToLowerInvariant(), @"(\+hi|_hi)$", "");
                    if (IsSpawnName(n) && !CarPage.SharedTextures.Contains(n) && !a.YtdNames.Contains(n) && a.YtdNames.Count < 32) a.YtdNames.Add(n);
                }
                else if (ext == ".png" || ext == ".dds" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" || ext == ".tga")
                {
                    a.Pictures++;
                    if (Regex.IsMatch(f.Substring(root.Length).Replace('\\', '/'), @"liver|_sign|sign_\d|decal|wrap|paint|skin", RegexOptions.IgnoreCase)) a.LiveryPictures++;
                }
                else if (ext == ".oiv") a.HasOiv = true;
                else if (ext == ".zip" || ext == ".rar" || ext == ".7z") a.InnerArchives++;
            }
            Func<string, string> rel = p => p.Length > root.Length ? p.Substring(root.Length).TrimStart('\\') : "";
            var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string fallback = Regex.Replace((fallbackName ?? "").ToLowerInvariant(), "[^a-z0-9_]", "");

            // add-on packs: dlc.rpf
            // empty copies are skipped: WinRAR's "identical file" references come out of tar as 0-byte files
            foreach (string rpf in files.Where(f => Path.GetFileName(f).Equals("dlc.rpf", StringComparison.OrdinalIgnoreCase) && SizeOf(f) > 0).Take(8))
            {
                string folder = Path.GetDirectoryName(rpf);
                var v = new CarVariant { Kind = "Add-on", Folder = rel(folder) };
                var entries = new List<Rpf7.Entry>();
                bool open = false;
                try { open = Rpf7.List(rpf, entries); } catch { }
                if (!open) v.Note = L.T("The pack is encrypted, so its spawn name can't be read here.");
                int metas = 0;
                foreach (Rpf7.Entry e in entries)
                {
                    string n = Path.GetFileName(e.Path);
                    if (n.Equals("vehicles.meta", StringComparison.OrdinalIgnoreCase) && metas++ < MaxMetaFiles)
                    {
                        try
                        {
                            byte[] data = Rpf7.Read(rpf, e, MaxMetaBytes);
                            if (data != null) foreach (string s in ModelNames(Encoding.UTF8.GetString(data))) if (!v.SpawnNames.Contains(s)) v.SpawnNames.Add(s);
                        }
                        catch { }
                    }
                    else if (e.IsResource) v.Enhanced = Combine(v.Enhanced, FormatOf(Path.GetExtension(n), e.ResourceVersion));
                }
                if (v.SpawnNames.Count == 0)
                {
                    // the pack's folder is usually named after the car; at the archive's root use the archive's name
                    string guess = folder.Length > root.Length ? Regex.Replace(Path.GetFileName(folder).ToLowerInvariant(), "[^a-z0-9_]", "") : fallback;
                    if (IsSpawnName(guess)) v.SpawnNames.Add(guess);
                    v.Note = (v.Note + " " + L.T("The spawn name is a guess - check the car's page.")).Trim();
                }
                a.Variants.Add(v);
            }

            // FiveM resources: fxmanifest.lua / __resource.lua, data\*.meta, stream\*.yft
            foreach (string man in files.Where(f => Path.GetFileName(f).Equals("fxmanifest.lua", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(f).Equals("__resource.lua", StringComparison.OrdinalIgnoreCase)).Take(16))
            {
                string dir = Path.GetDirectoryName(man);
                var v = new CarVariant { Kind = "FiveM", Folder = rel(dir) };
                int metas = 0;
                foreach (string f in files.Where(f => f.StartsWith(dir + "\\", StringComparison.OrdinalIgnoreCase)))
                {
                    claimed.Add(f);
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (Path.GetFileName(f).Equals("vehicles.meta", StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            long len = SizeOf(f);
                            if (len > 0 && metas++ < MaxMetaFiles && len <= MaxMetaBytes)
                                foreach (string s in ModelNames(File.ReadAllText(f))) if (!v.SpawnNames.Contains(s)) v.SpawnNames.Add(s);
                        }
                        catch { }
                    }
                    else if (ext == ".yft" || ext == ".ytd") v.Enhanced = Combine(v.Enhanced, FormatOfFile(f));
                }
                a.Variants.Add(v);
            }

            // replacements: loose model files that no add-on or FiveM folder owns (name = the game car they replace)
            var loose = files.Where(f => !claimed.Contains(f) && Path.GetExtension(f).Equals(".yft", StringComparison.OrdinalIgnoreCase)).ToList();
            foreach (var group in loose.GroupBy(f => Path.GetDirectoryName(f), StringComparer.OrdinalIgnoreCase).Take(16))
            {
                var v = new CarVariant { Kind = "Replacement", Folder = rel(group.Key) };
                foreach (string f in group)
                {
                    string n = Path.GetFileNameWithoutExtension(f).ToLowerInvariant();
                    if (n.EndsWith("_hi")) n = n.Substring(0, n.Length - 3);
                    if (IsSpawnName(n) && !v.SpawnNames.Contains(n)) v.SpawnNames.Add(n);
                    v.Enhanced = Combine(v.Enhanced, FormatOfFile(f));
                }
                foreach (string f in Directory.EnumerateFiles(group.Key, "*.ytd").Take(32)) v.Enhanced = Combine(v.Enhanced, FormatOfFile(f));
                if (v.SpawnNames.Count == 0) continue;
                v.Note = L.F("Replaces the game's own {0}.", string.Join(", ", v.SpawnNames));
                a.Variants.Add(v);
            }
            return a;
        }
    }

    /// <summary>One car in the Cars list, saved as car.txt (key=value) next to a copy of its archive.</summary>
    internal sealed class CarRecord
    {
        public string Id = "", Title = "", Author = "", Version = "", PageUrl = "", File = "", Sha256 = "", Kind = "", SpawnNames = "", Format = "", Variants = "", Added = "";
        public string ForVehicle = "";      // a paint job: the model it is for ("" = not known yet; asked when it is installed)
        public string MenuWanted = "";      // the KhmerVoice.ini its Spawn menu entry couldn't be written to yet ("1": the game's not known); "0": done; "": older record

        public bool IsPaintJob { get { return Kind == "Paint job"; } }
        public string Folder;

        /// <summary>The exact Spawn menu entries this car added, each with the settings file it went into.
        /// Saved as "Menu=&lt;ini path&gt;&gt;&lt;entry&gt;" lines (a Windows path can't hold '&gt;').</summary>
        public readonly List<KeyValuePair<string, string>> Menu = new List<KeyValuePair<string, string>>();

        public bool Owns(string ini, string entry)
        {
            return Menu.Any(m => string.Equals(m.Key, ini, StringComparison.OrdinalIgnoreCase) && m.Value == entry);
        }

        public void AddMenu(string ini, string entry) { if (!Owns(ini, entry)) Menu.Add(new KeyValuePair<string, string>(ini, entry)); }

        public void RemoveMenu(string ini, string entry)
        {
            Menu.RemoveAll(m => string.Equals(m.Key, ini, StringComparison.OrdinalIgnoreCase) && m.Value == entry);
        }

        public static string Root { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KhmerVoiceManager", "cars"); } }

        public string[] Spawns { get { return SpawnNames.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Where(CarAnalysis.IsSpawnName).ToArray(); } }

        public void Save()
        {
            Directory.CreateDirectory(Folder);
            var lines = new List<string>();
            foreach (var f in typeof(CarRecord).GetFields().Where(x => x.FieldType == typeof(string) && x.Name != "Folder"))
                lines.Add(f.Name + "=" + Regex.Replace((string)f.GetValue(this) ?? "", @"[\r\n]+", " "));
            // only line breaks would break the file: zero-width spaces (Khmer typing), joiners and emoji in paths stay exact
            foreach (var m in Menu) lines.Add("Menu=" + Regex.Replace(m.Key, @"[\r\n>]+", " ") + ">" + Regex.Replace(m.Value, @"[\r\n]+", " "));
            CarFiles.WriteAllLinesSafely(Path.Combine(Folder, "car.txt"), lines, new UTF8Encoding(false));
        }

        public static CarRecord Load(string folder)
        {
            string txt = Path.Combine(folder, "car.txt");
            if (!System.IO.File.Exists(txt)) return null;
            var r = new CarRecord { Folder = folder };
            foreach (string line in System.IO.File.ReadAllLines(txt, Encoding.UTF8))
            {
                int i = line.IndexOf('=');
                if (i <= 0) continue;
                if (line.StartsWith("Menu="))
                {
                    int g = line.IndexOf('>', 5);
                    if (g > 5 && g < line.Length - 1) r.AddMenu(line.Substring(5, g - 5), line.Substring(g + 1));
                    continue;
                }
                var f = typeof(CarRecord).GetField(line.Substring(0, i));
                if (f != null && f.FieldType == typeof(string) && f.Name != "Folder") f.SetValue(r, line.Substring(i + 1));
            }
            return r;
        }

        public static List<CarRecord> LoadAll()
        {
            var list = new List<CarRecord>();
            if (!Directory.Exists(Root)) return list;
            foreach (string d in Directory.GetDirectories(Root))
                try { CarRecord r = Load(d); if (r != null) list.Add(r); } catch { }
            return list.OrderByDescending(r => r.Added).ToList();
        }

        public string ArchivePath { get { return string.IsNullOrEmpty(File) ? null : Path.Combine(Folder, Path.GetFileName(File)); } }
    }
}
