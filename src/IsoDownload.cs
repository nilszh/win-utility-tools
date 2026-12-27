// Download Windows 11 straight from Microsoft: read the catalog, download and check the file, build an ISO from it. The user interface is in IsoDownloadPage.cs.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;
using System.Xml.Linq;

namespace WinUtilityTools
{
    // A Windows 11 from the catalog: one language for one processor type, with all editions for home and Pro.
    public class Edition
    {
        // Stored together with an unfinished download, so the member names stay German.
        public string Datei, Kultur, Architektur, Version, Build, Url, Sha256; public long Groesse; // architecture as in Windows: amd64 or arm64
        [System.Web.Script.Serialization.ScriptIgnore] public string LanguageName { get { try { return CultureInfo.GetCultureInfo(Kultur).NativeName; } catch (CultureNotFoundException) { return Kultur; } } } // every language in its own language
        [System.Web.Script.Serialization.ScriptIgnore] public string Processor { get { return Architektur == "arm64" ? "ARM64" : "x64"; } }
        [System.Web.Script.Serialization.ScriptIgnore] public string Name { get { return ("Windows 11 " + Version).Trim() + ", Build " + Build; } }
        [System.Web.Script.Serialization.ScriptIgnore] public string IsoName { get { return "Win11_" + (Version == "" ? "" : Version + "_") + Build + "_" + Processor + "_" + Kultur + ".iso"; } }
    }

    // A download that was started. It is stored where the backups are too: with the installed kind, only administrators can change that place.
    // That is why the checksum may be stored here too, and why continuing works if Microsoft offers a newer edition by then.
    public class IsoProgress
    {
        const string Location = "IsoDownload";
        // Stored names, see Edition.
        public Edition Was; public string Datei, Ziel, Arbeit, Etag; public long Sicher; // this many bytes are safely on the disk
        [System.Web.Script.Serialization.ScriptIgnore] public bool Loaded { get { return Sicher == Was.Groesse; } }

        public static IsoProgress Read()
        {
            try
            {
                var s = BackupStore.Fetch<IsoProgress>(Location); if (s == null) return null;
                if (s.Was != null && s.Datei != null && s.Ziel != null && IsoDownload.Valid(s.Was) && s.Datei.EndsWith(IsoDownload.Extension) && s.Sicher >= 0 && s.Sicher <= s.Was.Groesse) return s;
            }
            catch (ArgumentException) { } catch (InvalidOperationException) { }
            return null;
        }
        public void Remember() { BackupStore.Put(Location, this); }
        public static void Forget() { BackupStore.Delete(Location); }
        // Deletes only what WUT itself created for this download.
        public void Discard() { IsoDownload.CleanWork(this); if (File.Exists(Datei)) File.Delete(Datei); Forget(); }
    }

    // What is happening right now. Share from 0 to 1, less than 0 means unknown. The texts follow the language.
    public class IsoReport { public Func<string> Step, Detail; public double Share = -1; }

    // The downloaded file is of no use, continuing does not help.
    public class UnusableException : UserError { public UnusableException(string en, string de) : base(en, de) { } }

    public static class IsoDownload
    {
        // Microsoft's Media Creation Tool asks the same service. The details are the same for everyone, nothing leaves the PC.
        internal const string Service = "https://fe3.delivery.mp.microsoft.com/UpdateMetadataService/updates/search/v1/bydeviceinfo/";
        internal const string Ask = "{\"Products\":\"PN=Windows.Products.Cab.amd64&V=0.0.0.0\",\"DeviceAttributes\":\"DUScan=1;OSVersion=10.0.26100.1\"}";
        public const string Extension = ".esd.part";
        public static string License { get { return Localization.T("https://www.microsoft.com/en-us/useterms", "https://www.microsoft.com/de-de/useterms"); } }

        // Tests put something else in here.
        internal static Func<Uri, Uri> Redirect = u => u; // The real address is checked first.
        internal static int[] Pauses = { 1, 2, 5, 10, 20, 30, 30, 30, 30, 30 }; // seconds until the next attempt while nothing arrives any more
        internal static int Chunk = 64 << 20; // the state is saved this often
        internal static long Smallest = 1L << 30, Largest = 30L << 30;
        internal static Func<uint, uint> KeepAwake = SetThreadExecutionState;

        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint kind);
        [DllImport("kernel32.dll")] static extern ushort GetUserDefaultUILanguage();

        // ---------- Network ----------
        internal static bool Allowed(Uri u)
        {
            return (u.Scheme == "http" || u.Scheme == "https") && u.IsDefaultPort && u.UserInfo == "" && new[] { ".microsoft.com", ".windowsupdate.com" }.Any(h => u.Host.EndsWith(h, StringComparison.OrdinalIgnoreCase));
        }
        static UserError Unreachable(string reason) { return new UserError("Microsoft's server can't be reached: " + reason, "Der Server von Microsoft ist nicht erreichbar: " + reason); }
        static UserError Foreign(Uri u) { return new UserError("The download leads to an address that doesn't belong to Microsoft (" + u.Host + "). WUT stopped it.", "Der Download führt zu einer Adresse, die nicht zu Microsoft gehört (" + u.Host + "). WUT hat ihn angehalten."); }
        static UserError Differs() { return new UserError("Microsoft's list looks different than expected. Please get the ISO from Microsoft's website.", "Die Liste von Microsoft ist anders aufgebaut als erwartet. Bitte lade die ISO über die Webseite von Microsoft."); }

        class Connection : IDisposable { public HttpWebResponse Answer; public CancellationTokenRegistration Cancellation; public void Dispose() { Cancellation.Dispose(); if (Answer != null) Answer.Dispose(); } }
        // Follows redirects itself so that every address is checked before WUT calls it.
        static Connection Open(Uri u, byte[] ask, Action<HttpWebRequest> add, CancellationToken halted)
        {
            for (int i = 0; i < 6; i++)
            {
                halted.ThrowIfCancellationRequested(); if (!Allowed(u)) throw Foreign(u);
                var a = GitHub.Request(Redirect(u).AbsoluteUri); a.AllowAutoRedirect = false; a.ReadWriteTimeout = 30000; if (add != null) add(a);
                var v = new Connection { Cancellation = halted.Register(a.Abort) }; var good = false;
                try
                {
                    if (ask != null) { a.Method = "POST"; a.ContentType = "application/json"; a.Accept = "application/json"; a.ContentLength = ask.Length; using (var s = a.GetRequestStream()) s.Write(ask, 0, ask.Length); }
                    v.Answer = (HttpWebResponse)a.GetResponse(); var code = (int)v.Answer.StatusCode; if (code < 300) { good = true; return v; }
                    var location = v.Answer.Headers["Location"]; Uri fresh; if (code > 399 || location == null || !Uri.TryCreate(u, location, out fresh)) throw Unreachable("HTTP " + code); u = fresh; ask = null;
                }
                finally { if (!good) v.Dispose(); }
            }
            throw Unreachable("HTTP 3xx");
        }
        static byte[] Fetch(Uri u, byte[] ask, int atMost, CancellationToken halted)
        {
            try
            {
                using (var v = Open(u, ask, null, halted)) using (var s = v.Answer.GetResponseStream()) using (var m = new MemoryStream())
                {
                    var p = new byte[81920]; int n; while ((n = s.Read(p, 0, p.Length)) > 0) { m.Write(p, 0, n); if (m.Length > atMost) throw Differs(); }
                    return m.ToArray();
                }
            }
            catch (WebException x) { halted.ThrowIfCancellationRequested(); throw Unreachable(x.Message); }
            catch (IOException x) { halted.ThrowIfCancellationRequested(); throw Unreachable(x.Message); }
        }

        // ---------- Catalog ----------
        public class Response { public Location[] FileLocations; }
        public class Location { public string FileName, Digest, Url; public long Size; }

        // All editions that Microsoft currently offers for the Media Creation Tool.
        public static List<Edition> Catalog(CancellationToken halted)
        {
            Location o; Uri u; var text = Encoding.UTF8.GetString(Fetch(new Uri(Service), Encoding.UTF8.GetBytes(Ask), 1 << 20, halted));
            try { o = Json.Read<Response[]>(text).SelectMany(a => a.FileLocations).Single(f => string.Equals(f.FileName, "products.cab", StringComparison.OrdinalIgnoreCase)); }
            catch (Exception x) { Log.Write("ISO: " + x.Message); throw Differs(); }
            if (o.Digest == null || !Uri.TryCreate(o.Url, UriKind.Absolute, out u)) throw Differs();
            var cab = Fetch(u, null, 16 << 20, halted); string hash; using (var s = SHA256.Create()) hash = Convert.ToBase64String(s.ComputeHash(cab));
            if (cab.Length != o.Size || hash != o.Digest) throw new UserError("Microsoft's list is damaged (the checksum doesn't match). Please try again.", "Die Liste von Microsoft ist beschädigt (die Prüfsumme stimmt nicht). Versuch es noch einmal.");
            return ReadCatalog(Cab.Extract(cab));
        }

        // For example 26300.10251.261209-2346.26h2_ge_release_svc_refresh_CLIENTCONSUMER_RET_x64FRE_de-de.esd. WUT does not offer other releases, for example for companies.
        static readonly Regex FileName = new Regex(@"^(\d{5})\.(\d{1,6})\.[\w.-]*?_CLIENTCONSUMER_RET_(x64|A64)FRE_([a-z]{2,3}(?:-[a-z]{2,8}){1,2})\.esd\z", RegexOptions.IgnoreCase);
        internal static bool Valid(Edition f)
        {
            Uri u; return FileName.IsMatch(f.Datei ?? "") && f.Groesse >= Smallest && f.Groesse <= Largest && Regex.IsMatch(f.Sha256 ?? "", @"^[0-9a-f]{64}\z") && Uri.TryCreate(f.Url, UriKind.Absolute, out u) && Allowed(u);
        }
        internal static List<Edition> ReadCatalog(byte[] xml)
        {
            var l = new List<Edition>();
            try
            {
                XDocument d; using (var m = new MemoryStream(xml)) using (var r = XmlReader.Create(m)) d = XDocument.Load(r);
                // The same file is listed once more for every edition.
                foreach (var g in d.Descendants("File").GroupBy(x => (string)x.Element("FileName") ?? ""))
                {
                    var n = FileName.Match(g.Key); if (!n.Success || int.Parse(n.Groups[1].Value) < 22000) continue; var x0 = g.First(); long size;
                    var arm = n.Groups[3].Value.Equals("A64", StringComparison.OrdinalIgnoreCase); var v = Regex.Match(g.Key, @"\.(\d\dh\d)_", RegexOptions.IgnoreCase);
                    var f = new Edition { Datei = g.Key, Kultur = n.Groups[4].Value.ToLowerInvariant(), Architektur = arm ? "arm64" : "amd64", Version = v.Groups[1].Value.ToUpperInvariant(), Build = n.Groups[1].Value + "." + n.Groups[2].Value, Url = (string)x0.Element("FilePath"), Sha256 = ((string)x0.Element("Sha256") ?? "").ToLowerInvariant(), Groesse = long.TryParse((string)x0.Element("Size"), NumberStyles.None, CultureInfo.InvariantCulture, out size) ? size : 0 };
                    // If the entries contradict each other or a detail does not fit, only this edition is missing.
                    var same = g.All(x => (string)x.Element("Size") == (string)x0.Element("Size") && string.Equals((string)x.Element("Sha256"), f.Sha256, StringComparison.OrdinalIgnoreCase) && string.Equals((string)x.Element("LanguageCode"), f.Kultur, StringComparison.OrdinalIgnoreCase) && string.Equals((string)x.Element("Architecture"), f.Processor, StringComparison.OrdinalIgnoreCase));
                    if (same && Valid(f)) l.Add(f); else Log.Write("ISO: " + g.Key + " ?");
                }
            }
            catch (XmlException x) { Log.Write("ISO: " + x.Message); throw Differs(); }
            if (l.Count == 0) throw Differs();
            return l.GroupBy(f => f.Kultur + f.Architektur).Select(g => g.OrderBy(f => new Version(f.Build)).Last()).OrderBy(f => f.LanguageName, LetterGroups.Rule).ToList();
        }

        // The language of Windows, otherwise another edition of the same language, otherwise English.
        internal static Func<string> WindowsLanguage = () => { try { return CultureInfo.GetCultureInfo(GetUserDefaultUILanguage()).Name; } catch (CultureNotFoundException) { return "en-US"; } };
        public static string Preset(IEnumerable<string> languages)
        {
            var w = WindowsLanguage().ToLowerInvariant(); var l = languages.ToList(); var brief = w.Split('-')[0] + "-";
            return l.FirstOrDefault(s => s == w) ?? (brief == "en-" ? l.FirstOrDefault(s => s == "en-gb") : null) ?? l.FirstOrDefault(s => s == brief + brief.TrimEnd('-')) ?? l.FirstOrDefault(s => s.StartsWith(brief)) ?? l.FirstOrDefault(s => s == "en-us") ?? l.First();
        }

        // ---------- Space ----------
        // While building, three things exist at the same time: the download, the repacked parts and the new ISO. Repacking makes it larger, because the download is compressed more strongly.
        internal static long BuildSpace(long esd) { return esd * 3; }
        public static long Space(IsoProgress s) { return s.Was.Groesse - s.Sicher + BuildSpace(s.Was.Groesse); }
        public static long Space(Edition f) { return f.Groesse + BuildSpace(f.Groesse); }
        public static void CheckSpace(string folder, long needs)
        {
            // Building adds folders and file names, and Windows allows only 260 characters. That should not show up only after the download.
            if (folder.Length > 190) throw new UserError("The path of this folder is too long. Please choose a folder closer to the root of the drive.", "Der Pfad dieses Ordners ist zu lang. Bitte wähle einen Ordner weiter oben auf dem Laufwerk.");
            WindowsIso.CheckSpace(folder, needs, true);
        }

        public static IsoProgress Begin(Edition f, string target)
        {
            target = Path.GetFullPath(target); CheckSpace(Path.GetDirectoryName(target), Space(f)); if (File.Exists(target)) throw new UserError("There is already a file with this name: " + target, "Es gibt schon eine Datei mit diesem Namen: " + target);
            var file = Free(Path.ChangeExtension(target, null) + Extension, Extension); using (new FileStream(file, FileMode.CreateNew)) { }
            var s = new IsoProgress { Was = f, Datei = file, Ziel = target }; try { s.Remember(); } catch (Exception) { File.Delete(file); throw; }
            return s;
        }
        // Appends a number until the name does not exist yet.
        internal static string Free(string path, string extension) { var k = path.Substring(0, path.Length - extension.Length); for (int i = 2; File.Exists(path); i++) path = k + " (" + i + ")" + extension; return path; }

        // ---------- Flow ----------
        // Continues downloading, checks and builds. After that the download is deleted. If something stops it, it continues later in the same place.
        public static IsoInfo Run(IsoProgress s, Action<IsoReport> notify, CancellationToken halted)
        {
            KeepAwake(0x80000001); // The PC does not go to sleep while this thread is working. The screen may turn off.
            try
            {
                IsoInfo info; var folder = Path.GetDirectoryName(s.Ziel); if (!Directory.Exists(folder)) throw new UserError("The folder is not available: " + folder, "Der Ordner ist nicht erreichbar: " + folder);
                // Fails if a second WUT is working on it right now. Its temporary files stay untouched that way.
                using (var f = new FileStream(s.Datei, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)) s.Sicher = Math.Min(s.Sicher, f.Length);
                CleanWork(s); CheckSpace(folder, Space(s));
                try
                {
                    Load(s, notify, halted); using (var esd = Check(s, notify, halted)) info = Build(s, esd, notify, halted);
                }
                catch (UnusableException) { WindowsIso.Tidy(s.Discard); throw; }
                WindowsIso.Tidy(s.Discard); return info;
            }
            finally { KeepAwake(0x80000000); }
        }
        internal static void CleanWork(IsoProgress s)
        {
            if (s.Arbeit == null) return;
            WindowsIso.Tidy(() => { if (Directory.Exists(s.Arbeit)) Directory.Delete(s.Arbeit, true); });
        }

        // ---------- Download ----------
        static string Number(double w, string format) { return w.ToString(format, Localization.Culture); }
        internal static string Duration(double seconds)
        {
            if (seconds < 60) return Localization.T("less than a minute left", "noch weniger als eine Minute"); var m = (int)Math.Ceiling(seconds / 60);
            if (m < 60) return Localization.T("about " + m + (m == 1 ? " minute left" : " minutes left"), "noch etwa " + m + (m == 1 ? " Minute" : " Minuten"));
            var h = (int)Math.Round(seconds / 3600); return h > 48 ? Localization.T("more than two days left", "noch über zwei Tage") : Localization.T("about " + h + (h == 1 ? " hour left" : " hours left"), "noch etwa " + h + (h == 1 ? " Stunde" : " Stunden"));
        }
        internal static string State(long present, long everything, double tempo) // tempo in bytes per second, 0 = still unknown
        {
            var t = MainWindow.Percent((int)(present * 100 / everything)) + ", " + MainWindow.Size(present) + Localization.T(" of ", " von ") + MainWindow.Size(everything); if (tempo <= 0) return t;
            return t + ", " + (tempo >= 1048576 ? Number(tempo / 1048576, "0.0") + " MB/s" : Number(tempo / 1024, "0") + " KB/s") + ", " + Duration((everything - present) / tempo);
        }

        // Reports at most four times a second. The speed is that of the last ten seconds.
        class ProgressDisplay
        {
            readonly Action<IsoReport> notify; readonly Func<string> step; readonly long everything; readonly Stopwatch timer = Stopwatch.StartNew(); readonly Queue<long[]> values = new Queue<long[]>(); long last = -1000;
            public ProgressDisplay(Action<IsoReport> notify, Func<string> step, long everything) { this.notify = notify; this.step = step; this.everything = everything; }
            public void Show(long present)
            {
                var t = timer.ElapsedMilliseconds; if (t - last < 250 && present < everything) return; last = t; values.Enqueue(new[] { t, present }); while (values.Count > 2 && t - values.Peek()[0] > 10000) values.Dequeue();
                var ab = values.Peek(); var tempo = t - ab[0] < 1000 ? 0 : (present - ab[1]) * 1000.0 / (t - ab[0]); notify(new IsoReport { Step = step, Detail = () => State(present, everything, tempo), Share = (double)present / everything });
            }
            public void Fresh() { values.Clear(); } // after a pause
        }

        internal static void Load(IsoProgress s, Action<IsoReport> notify, CancellationToken halted)
        {
            var f = s.Was; var folder = Path.GetDirectoryName(s.Datei); Func<string> step = () => Localization.T("Step 1 of 3: Downloading", "Schritt 1 von 3: Herunterladen");
            using (var off = new FileStream(s.Datei, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read, 1 << 16))
            {
                // After a crash there can be something half-finished behind the saved state. If the file is shorter, only what is there counts.
                if (off.Length != s.Sicher) { if (off.Length > s.Sicher) off.SetLength(s.Sicher); else s.Sicher = off.Length; }
                off.Position = s.Sicher; var show = new ProgressDisplay(notify, step, f.Groesse); int without = 0, fromStart = 0; show.Show(s.Sicher);
                Action backUp = () => { off.Flush(true); s.Sicher = off.Position; s.Remember(); };
                try
                {
                    while (off.Position < f.Groesse)
                    {
                        halted.ThrowIfCancellationRequested(); long ab = off.Position; string reason;
                        try { reason = LoadChunk(s, off, show, backUp, halted); }
                        catch (WebException x)
                        {
                            halted.ThrowIfCancellationRequested(); var r = x.Response as HttpWebResponse; var code = r == null ? 0 : (int)r.StatusCode; if (r != null) r.Dispose(); reason = code == 0 ? x.Message : "HTTP " + code;
                            if (code == 404 || code == 410) throw new UserError("Microsoft no longer offers this file. Discard the download and start it again.", "Microsoft bietet diese Datei nicht mehr an. Verwirf den Download und starte ihn neu.");
                            if (code >= 400 && code < 500 && code != 408 && code != 429) throw Unreachable(reason);
                        }
                        if (off.Position >= f.Groesse) break;
                        // A server without partial requests starts from the beginning every time. That should not go on forever.
                        if (off.Position <= ab && ab > 0 && off.Position > 0 && ++fromStart > 3) throw Unreachable(reason);
                        if (off.Position > ab) without = 0; Log.Write("ISO: " + off.Position + ", " + reason); if (without >= Pauses.Length) throw Unreachable(reason);
                        var present = off.Position; notify(new IsoReport { Step = step, Detail = () => State(present, f.Groesse, 0) + Localization.T(". Connection lost, trying again …", ". Verbindung unterbrochen, neuer Versuch …"), Share = (double)present / f.Groesse });
                        if (halted.WaitHandle.WaitOne(Pauses[without++] * 1000)) throw new OperationCanceledException(); show.Fresh();
                    }
                }
                finally { WindowsIso.Tidy(backUp); }
            }
        }

        // Continues downloading from the current end. Returns the reason if the connection breaks before the end.
        static string LoadChunk(IsoProgress s, FileStream off, ProgressDisplay show, Action backUp, CancellationToken halted)
        {
            var f = s.Was; long ab = off.Position;
            // With If-Range the server sends the whole file if it has changed. That only works with a strong identifier.
            using (var v = Open(new Uri(f.Url), null, a => { if (ab > 0) { a.AddRange(ab); if (s.Etag != null && s.Etag.StartsWith("\"")) a.Headers["If-Range"] = s.Etag; } }, halted))
            {
                var r = v.Answer; var part = Regex.Match(r.Headers["Content-Range"] ?? "", @"^bytes (\d{1,18})-\d{1,18}/(\d{1,18})$"); var etag = r.Headers["ETag"];
                if (r.StatusCode == HttpStatusCode.PartialContent) { if (!part.Success || long.Parse(part.Groups[1].Value) != ab) throw Unreachable("Content-Range"); if (long.Parse(part.Groups[2].Value) != f.Groesse) throw Changed(); }
                else if (r.StatusCode != HttpStatusCode.OK) throw Unreachable("HTTP " + (int)r.StatusCode);
                else
                {
                    if ((r.ContentType ?? "").StartsWith("text/")) throw Unreachable("HTTP 200, " + r.ContentType); // the sign-in page of a network, not the file
                    if (r.ContentLength >= 0 && r.ContentLength != f.Groesse) throw Changed();
                    if (ab > 0) { Log.Write("ISO: 200"); off.Position = 0; off.SetLength(0); backUp(); show.Fresh(); }
                }
                if (etag != s.Etag) { s.Etag = etag; s.Remember(); }
                using (var input = r.GetResponseStream())
                {
                    var p = new byte[1 << 18]; long backedUp = off.Position;
                    while (true)
                    {
                        int n; try { n = input.Read(p, 0, p.Length); } catch (IOException x) { halted.ThrowIfCancellationRequested(); return x.Message; }
                        halted.ThrowIfCancellationRequested(); if (n == 0) return off.Position < f.Groesse ? "EOF" : null;
                        if (off.Position + n > f.Groesse) throw Changed();
                        try { off.Write(p, 0, n); if (off.Position - backedUp >= Chunk) { backUp(); backedUp = off.Position; } } catch (IOException x) { throw WriteError(x); }
                        if (backedUp == off.Position && WindowsIso.Free(Path.GetDirectoryName(s.Datei)) < f.Groesse - off.Position) throw Full();
                        show.Show(off.Position); if (off.Position == f.Groesse) return null;
                    }
                }
            }
        }
        static UnusableException Changed() { return new UnusableException("Microsoft has changed this file in the meantime. Please start the download again.", "Microsoft hat diese Datei inzwischen geändert. Bitte starte den Download neu."); }
        static UserError Full() { return new UserError("The drive is full. Free up space, then continue the download.", "Das Laufwerk ist voll. Schaffe Platz und setze den Download dann fort."); }
        static Exception WriteError(IOException x) { var c = x.HResult & 0xFFFF; return c == 112 ? Full() : c == 223 ? WindowsIso.TooLarge() : new UserError("The file can't be saved: " + x.Message, "Die Datei lässt sich nicht speichern: " + x.Message); }

        // Compares with the checksum from the catalog. The returned handle locks the file against being swapped until the ISO is done.
        internal static FileStream Check(IsoProgress s, Action<IsoReport> notify, CancellationToken halted)
        {
            var f = new FileStream(s.Datei, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan); var good = false;
            try
            {
                var show = new ProgressDisplay(notify, () => Localization.T("Step 2 of 3: Checking the download", "Schritt 2 von 3: Download prüfen"), s.Was.Groesse);
                using (var h = SHA256.Create())
                {
                    var p = new byte[1 << 20]; int n; while ((n = f.Read(p, 0, p.Length)) > 0) { halted.ThrowIfCancellationRequested(); h.TransformBlock(p, 0, n, null, 0); show.Show(f.Position); }
                    h.TransformFinalBlock(p, 0, 0);
                    if (f.Length != s.Was.Groesse || BitConverter.ToString(h.Hash).Replace("-", "").ToLowerInvariant() != s.Was.Sha256) throw new UnusableException("The download is damaged (the checksum doesn't match) and has been deleted. Please start it again.", "Der Download ist beschädigt (die Prüfsumme stimmt nicht) und wurde gelöscht. Bitte starte ihn neu.");
                }
                good = true; return f;
            }
            finally { if (!good) f.Dispose(); }
        }

        // ---------- Build ----------
        internal class Plan { public uint Medium, Pe, Setup; public uint[] Editions; }
        // Which image is which is stated in their description: the setup medium (only files, no Windows), Windows PE twice and the editions.
        internal static Plan Schedule(List<XElement> images, string architecture)
        {
            Func<XElement, string, string> w = (x, n) => { foreach (var t in n.Split('/')) x = x == null ? null : x.Element(t); return x == null ? "" : x.Value; }; Func<XElement, uint> nr = x => { uint n; return uint.TryParse((string)x.Attribute("INDEX"), out n) ? n : 0; };
            var arch = architecture == "arm64" ? "12" : "9"; int build; var medium = images.Where(x => x.Element("WINDOWS") == null).ToList(); var windows = images.Except(medium).ToList(); var pe = windows.Where(x => w(x, "WINDOWS/EDITIONID") == "WindowsPE").ToList(); var editions = windows.Except(pe).ToList();
            var without = pe.Where(x => w(x, "FLAGS") == "9").ToList(); var setup = pe.Where(x => w(x, "FLAGS") == "2").ToList(); // This is how Microsoft marks Windows PE without and with Setup.
            var good = medium.Count == 1 && pe.Count == 2 && without.Count == 1 && setup.Count == 1 && editions.Count > 0 && windows.All(x => w(x, "WINDOWS/ARCH") == arch) && images.Select(nr).OrderBy(n => n).SequenceEqual(Enumerable.Range(1, images.Count).Select(n => (uint)n))
                && editions.All(x => w(x, "WINDOWS/PRODUCTTYPE") == "WinNT" && w(x, "WINDOWS/INSTALLATIONTYPE") == "Client" && int.TryParse(w(x, "WINDOWS/VERSION/BUILD"), out build) && build >= 22000);
            if (!good) throw OtherContent("INDEX"); return new Plan { Medium = nr(medium[0]), Pe = nr(without[0]), Setup = nr(setup[0]), Editions = editions.Select(nr).OrderBy(n => n).ToArray() };
        }
        internal static UserError OtherContent(string wo) { Log.Write("ISO: ESD, " + wo); return new UserError("The file from Microsoft is built differently than WUT expects. Please get the ISO from Microsoft's website.", "Die Datei von Microsoft ist anders aufgebaut, als WUT erwartet. Bitte lade die ISO über die Webseite von Microsoft."); }

        internal static IsoInfo Build(IsoProgress s, FileStream esd, Action<IsoReport> notify, CancellationToken halted)
        {
            var folder = Path.GetDirectoryName(s.Ziel); Action next = halted.ThrowIfCancellationRequested; double last = -1;
            Action<Func<string>, double, double, double> show = (what, from, until, w) => { var a = from + (until - from) * Math.Min(1, w); if (w > 0 && w < 1 && a - last < .002) return; last = a; notify(new IsoReport { Step = () => Localization.T("Step 3 of 3: Building the ISO", "Schritt 3 von 3: ISO bauen"), Detail = () => MainWindow.Percent((int)(a * 100)) + ", " + what(), Share = a }); };
            Func<string> unpack = () => Localization.T("collecting the setup files", "Setup-Dateien werden gesammelt"), repack = () => Localization.T("repacking the editions, this takes the longest", "Editionen werden umgepackt, das dauert am längsten"), write = () => Localization.T("writing the ISO", "ISO wird geschrieben"), check = () => Localization.T("checking the ISO", "ISO wird geprüft");
            s.Arbeit = Path.Combine(folder, "wut-iso-" + Guid.NewGuid().ToString("N")); s.Remember(); Directory.CreateDirectory(s.Arbeit); Func<string, string> afterwards = n => Path.Combine(s.Arbeit, n);
            var own = Process.GetCurrentProcess(); var priority = own.PriorityClass;
            try
            {
                own.PriorityClass = ProcessPriorityClass.BelowNormal; // Repacking uses all cores. Other programs go first.
                Plan plan; try { plan = Schedule(WindowsIso.Images(esd), s.Was.Architektur); } catch (UserError) { throw OtherContent("XML"); }
                show(unpack, 0, .02, 0); Wim.Export(s.Datei, afterwards("medium.wim"), Wim.Raw, 0, s.Arbeit, w => show(unpack, 0, .02, w), halted, plan.Medium);
                Wim.Export(s.Datei, afterwards("boot.wim"), Wim.Lzx, 2, s.Arbeit, w => show(unpack, .02, .1, w), halted, plan.Pe, plan.Setup); // The second one is booted, as with Microsoft.
                Wim.Export(s.Datei, afterwards("install.wim"), Wim.Lzx, 0, s.Arbeit, w => show(repack, .1, .75, w), halted, plan.Editions);
                using (var m = new WimMedium(afterwards("medium.wim"), ("WIN11_" + s.Was.Processor + "_" + s.Was.Kultur).ToUpperInvariant()))
                {
                    m.Add(@"sources\boot.wim", afterwards("boot.wim")); m.Add(@"sources\install.wim", afterwards("install.wim")); m.CheckContent(next);
                    var info = new IsoInfo { Architecture = s.Was.Architektur }; if (!WindowsIso.Complete(m, info.Architecture == "arm64")) throw OtherContent("setup");
                    CheckSpace(folder, m.Files.Values.Sum(d => d.Size) + (64L << 20)); var part = afterwards("new.iso");
                    using (var off = new FileStream(part, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16)) WindowsIso.WriteOut(m, info, null, null, afterwards("imapi"), off, w => show(write, .75, .98, w), next);
                    show(check, .98, 1, 0); WindowsIso.Compare(m, info, null, null, part); info = WindowsIso.Check(part); next();
                    var target = Free(s.Ziel, ".iso"); if (!WindowsIso.MoveFileEx(part, target, 0)) { var x = new Win32Exception(); throw new UserError("The new ISO could not be saved under this name: " + x.Message, "Die neue ISO ließ sich nicht unter diesem Namen speichern: " + x.Message); }
                    info.FullPath = target; return info;
                }
            }
            catch (InvalidDataException x) { throw OtherContent(x.Message); }
            catch (IOException x) { throw WriteError(x); }
            finally { own.PriorityClass = priority; GC.Collect(); GC.WaitForPendingFinalizers(); /* IMAPI only releases the files then. */ CleanWork(s); }
        }
    }

    // Copies images into a new file with wimgapi.dll from Windows. Nothing is mounted for that.
    // Described at learn.microsoft.com, "Windows Imaging Interface Reference": WIMCreateFile, WIMLoadImage, WIMExportImage, WIMSetBootImage, WIMRegisterMessageCallback.
    static class Wim
    {
        public const uint Raw = 0, Lzx = 2;
        delegate uint Callback(uint kind, IntPtr w, IntPtr l, IntPtr own);
        [DllImport("wimgapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr WIMCreateFile(string path, uint access, uint how, uint switches, uint compression, out uint result);
        [DllImport("wimgapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool WIMSetTemporaryPath(IntPtr wim, string folder);
        [DllImport("wimgapi.dll", SetLastError = true)] static extern IntPtr WIMLoadImage(IntPtr wim, uint number);
        [DllImport("wimgapi.dll", SetLastError = true)] static extern bool WIMExportImage(IntPtr image, IntPtr wim, uint switches);
        [DllImport("wimgapi.dll", SetLastError = true)] static extern bool WIMSetBootImage(IntPtr wim, uint number);
        [DllImport("wimgapi.dll", SetLastError = true)] static extern bool WIMCloseHandle(IntPtr h);
        [DllImport("wimgapi.dll", SetLastError = true)] static extern uint WIMRegisterMessageCallback(IntPtr wim, Callback r, IntPtr own);
        [DllImport("wimgapi.dll", SetLastError = true)] static extern bool WIMUnregisterMessageCallback(IntPtr wim, Callback r);

        static Exception Error(CancellationToken halted)
        {
            var code = Marshal.GetLastWin32Error(); if (halted.IsCancellationRequested) return new OperationCanceledException(); if (code == 112) return new IOException("", unchecked((int)0x80070070));
            return new UserError("Windows could not repack the image (code " + code + "): " + new Win32Exception(code).Message, "Windows konnte das Abbild nicht umpacken (Code " + code + "): " + new Win32Exception(code).Message);
        }
        static IntPtr Open(string path, bool fresh, uint compression, string temp, CancellationToken halted)
        {
            uint e; var h = WIMCreateFile(path, fresh ? 0xC0000000 : 0x80000000, fresh ? 1u : 3u, 0, compression, out e); if (h == IntPtr.Zero) throw Error(halted);
            if (!WIMSetTemporaryPath(h, temp)) { var x = Error(halted); WIMCloseHandle(h); throw x; } return h;
        }

        // "start": number of the bootable image in the new file, 0 = none.
        public static void Export(string from, string afterwards, uint compression, uint start, string temp, Action<double> share, CancellationToken halted, params uint[] numbers)
        {
            // The editions share almost all files, so the first one does most of the work.
            double done = 0, now = 1; var everything = 1 + (numbers.Length - 1) * .15; const uint progress = 0x8000 + 0x1476 + 2, cancellation = 0xFFFFFFFF;
            Callback r = (kind, w, l, x) => { if (halted.IsCancellationRequested) return cancellation; if (kind == progress) share((done + now * Math.Min(100, w.ToInt64()) / 100) / everything); return 0; };
            IntPtr source = IntPtr.Zero, target = IntPtr.Zero;
            try
            {
                halted.ThrowIfCancellationRequested(); source = Open(from, false, 0, temp, halted); target = Open(afterwards, true, compression, temp, halted);
                foreach (var h in new[] { source, target }) if (WIMRegisterMessageCallback(h, r, IntPtr.Zero) == 0xFFFFFFFF) throw Error(halted);
                foreach (var n in numbers)
                {
                    var b = WIMLoadImage(source, n); if (b == IntPtr.Zero) throw Error(halted);
                    try { if (!WIMExportImage(b, target, 0)) throw Error(halted); } finally { WIMCloseHandle(b); }
                    done += now; now = .15; share(Math.Min(1, done / everything));
                }
                if (start > 0 && !WIMSetBootImage(target, start)) throw Error(halted);
                WIMUnregisterMessageCallback(target, r); var z = target; target = IntPtr.Zero; if (!WIMCloseHandle(z)) throw Error(halted);
            }
            finally
            {
                if (target != IntPtr.Zero) { WIMUnregisterMessageCallback(target, r); WIMCloseHandle(target); }
                if (source != IntPtr.Zero) { WIMUnregisterMessageCallback(source, r); WIMCloseHandle(source); }
                GC.KeepAlive(r);
            }
        }
    }

    // Reads the files of a single uncompressed image directly from the WIM file. So nothing has to be unpacked, and Windows demands no special rights.
    // Layout according to "Windows Imaging File Format (WIM)" by Microsoft.
    public sealed class WimMedium : Medium
    {
        class Content { public long Location, Size; }
        readonly Dictionary<string, Content> contents = new Dictionary<string, Content>(); readonly List<FileStream> more = new List<FileStream>(); // the key is the SHA-1 of the content
        static long LongPath(byte[] b, long i) { var w = BitConverter.ToInt64(b, checked((int)i)); Demand(w >= 0); return w; }

        public WimMedium(string path, string name)
        {
            f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16); Name = name;
            try
            {
                var k = Read(0, 208); Demand(Encoding.ASCII.GetString(k, 0, 8) == "MSWIM\0\0\0" && (U32(k, 16) & 2) == 0 && U32(k, 44) == 1); // bit 2: compressed
                var t = Part(k, 48); Content directory = null; Demand(t.Size % 50 == 0 && t.Size < 1 << 26); var b = Read(t.Location, (int)t.Size);
                for (int i = 0; i < b.Length; i += 50) { var x = Part(b, i); if ((b[i + 7] & 2) != 0) { Demand(directory == null); directory = x; } else contents[BitConverter.ToString(b, i + 30, 20)] = x; }
                Demand(directory != null && directory.Size < 1 << 26); b = Read(directory.Location, (int)directory.Size);
                var root = (Math.Max(8, (long)U32(b, 0)) + 7) & ~7; Demand(root + 24 <= b.Length); ReadFolder(b, LongPath(b, root + 16), "", new HashSet<long>()); // The access rights come before it.
            }
            catch (Exception x) { f.Dispose(); if (x is ArgumentException || x is EndOfStreamException || x is OverflowException || x is IndexOutOfRangeException) throw new InvalidDataException(x.Message); throw; }
        }
        // Size (7 bytes), kind, location and original size.
        Content Part(byte[] b, int i) { var x = new Content { Size = BitConverter.ToInt64(b, i) & 0xFFFFFFFFFFFFFF, Location = LongPath(b, i + 8) }; Demand((b[i + 7] & 0x1C) == 0 && LongPath(b, i + 16) == x.Size && x.Location <= f.Length && x.Size <= f.Length - x.Location); return x; }

        void ReadFolder(byte[] b, long i, string path, HashSet<long> seen)
        {
            Demand(seen.Add(i) && seen.Count < 50000 && path.Length < 1000);
            while (true)
            {
                var n = LongPath(b, i); if (n == 0) return; Demand(n >= 102 && i + n <= b.Length); var j = (int)i; var kind = U32(b, j + 8); int streams = U16(b, j + 96), length = U16(b, j + 100); Demand(102 + length <= n && length > 0 && (kind & 0x400) == 0); // no links
                var name = Encoding.Unicode.GetString(b, j + 102, length); Demand(name != "." && name != ".." && name.IndexOfAny(new[] { '\\', '/', '\0' }) < 0); var full = path == "" ? name : path + "\\" + name; var hash = BitConverter.ToString(b, j + 64, 20);
                i += (n + 7) & ~7;
                // Additional data streams follow right behind it. Only the one without a name is the content of the file.
                for (; streams > 0; streams--) { var m = LongPath(b, i); Demand(m >= 38 && i + m <= b.Length); if (U16(b, (int)i + 36) == 0) hash = BitConverter.ToString(b, (int)i + 16, 20); i += (m + 7) & ~7; }
                if ((kind & 0x10) != 0) { Folder.Add(full); var children = LongPath(b, j + 16); if (children != 0) ReadFolder(b, children, full, seen); continue; }
                var d = new IsoFile { FullPath = full }; Demand(!Files.ContainsKey(full));
                if (hash.Trim('0', '-') != "") { Content x; Demand(contents.TryGetValue(hash, out x)); d.Size = x.Size; d.Parts.Add(new[] { x.Location, x.Size }); }
                Files.Add(full, d);
            }
        }

        // Adds a file from the disk. The ESD brings none of its own in this place.
        public void Add(string path, string file)
        {
            Demand(!Files.ContainsKey(path)); var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16); more.Add(s);
            var o = Path.GetDirectoryName(path); if (!Folder.Contains(o, StringComparer.OrdinalIgnoreCase)) Folder.Add(o);
            var d = new IsoFile { FullPath = path, Size = s.Length, From = s }; d.Parts.Add(new[] { 0, s.Length }); Files.Add(path, d);
        }
        // Compares every content with its SHA-1 from the WIM file.
        public void CheckContent(Action next)
        {
            using (var h = SHA1.Create()) foreach (var x in contents) { next(); var d = new IsoFile { Size = x.Value.Size }; d.Parts.Add(new[] { x.Value.Location, x.Value.Size }); using (var s = new IsoStream(this, d)) Demand(BitConverter.ToString(h.ComputeHash(s)) == x.Key); }
        }
        public override void Dispose() { foreach (var s in more) s.Dispose(); base.Dispose(); }
    }

    // Unpacks a CAB file in memory, with cabinet.dll from Windows (learn.microsoft.com, "FDICopy"). On the disk somebody could swap it.
    static class Cab
    {
        const int AtMost = 64 << 20;
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr AllocCallback(uint n);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void FreeCallback(IntPtr p);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr OpenCallback(IntPtr name, int how, int permissions);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate uint DataCallback(IntPtr h, IntPtr p, uint n);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int CloseCallback(IntPtr h);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SeekCallback(IntPtr h, int far, int from);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr NotifyCallback(int kind, IntPtr what);
        [DllImport("cabinet.dll", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr FDICreate(AllocCallback a, FreeCallback b, OpenCallback c, DataCallback read, DataCallback write, CloseCallback d, SeekCallback e, int processor, [Out] int[] error);
        [DllImport("cabinet.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)] static extern bool FDICopy(IntPtr h, string name, string folder, int switches, NotifyCallback m, IntPtr decrypt, IntPtr own);
        [DllImport("cabinet.dll", CallingConvention = CallingConvention.Cdecl)] static extern bool FDIDestroy(IntPtr h);

        // Returns the largest file inside. The catalog contains only one.
        public static byte[] Extract(byte[] cab)
        {
            var isOpen = new Dictionary<long, MemoryStream>(); long number = 0; var done = new List<MemoryStream>(); long hash = 0;
            Func<MemoryStream, IntPtr> fresh = s => { isOpen[++number] = s; return new IntPtr(number); };
            AllocCallback take = n => Marshal.AllocHGlobal(new IntPtr(n)); FreeCallback give = Marshal.FreeHGlobal; OpenCallback up = (n, w, r) => fresh(new MemoryStream(cab, false));
            DataCallback read = (h, p, n) => { var b = new byte[n]; var k = isOpen[h.ToInt64()].Read(b, 0, (int)n); Marshal.Copy(b, 0, p, k); return (uint)k; };
            DataCallback write = (h, p, n) => { hash += n; if (hash > AtMost) return uint.MaxValue; var b = new byte[n]; Marshal.Copy(p, b, 0, (int)n); isOpen[h.ToInt64()].Write(b, 0, (int)n); return n; };
            CloseCallback closed = h => { isOpen.Remove(h.ToInt64()); return 0; }; SeekCallback seek = (h, far, from) => { try { return (int)isOpen[h.ToInt64()].Seek(far, (SeekOrigin)from); } catch (IOException) { return -1; } };
            NotifyCallback notify = (kind, what) =>
            {
                if (kind == 2) { var s = new MemoryStream(); done.Add(s); return fresh(s); } // fdintCOPY_FILE
                if (kind == 3) { isOpen.Remove(Marshal.ReadIntPtr(what, IntPtr.Size == 8 ? 40 : 20).ToInt64()); return new IntPtr(1); } // fdintCLOSE_FILE_INFO, field hf
                return new IntPtr(kind == 1 || kind == 4 ? -1 : 0); // Parts spread over several CAB files do not occur here.
            };
            var fdi = FDICreate(take, give, up, read, write, closed, seek, -1, new int[3]); if (fdi == IntPtr.Zero) throw new OutOfMemoryException(); bool good;
            try { good = FDICopy(fdi, "products.cab", "", 0, notify, IntPtr.Zero, IntPtr.Zero); } finally { FDIDestroy(fdi); foreach (var x in new Delegate[] { take, give, up, read, write, closed, seek, notify }) GC.KeepAlive(x); }
            if (!good || done.Count == 0) throw new UserError("Microsoft's list can't be unpacked. Please get the ISO from Microsoft's website.", "Die Liste von Microsoft lässt sich nicht auspacken. Bitte lade die ISO über die Webseite von Microsoft.");
            return done.OrderBy(s => s.Length).Last().ToArray();
        }
    }
}
