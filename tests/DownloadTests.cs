// Downloading Windows 11: catalog, download, continuing and building. The answers always come from this PC, never from Microsoft.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace WinUtilityTools
{
    public static partial class Tests
    {
        // A small web server that can also send parts of a file, break off in the middle and redirect.
        class DownloadServer : IDisposable
        {
            public class Request { public string Kind, FullPath, Content = ""; public Dictionary<string, string> Header = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); public string From { get { string s; return Header.TryGetValue("Range", out s) ? s : ""; } } }
            readonly TcpListener l = new TcpListener(IPAddress.Loopback, 0); public volatile Action<Request, Stream> Reply; readonly List<Request> asked = new List<Request>();
            public string Address; public List<Request> Asked { get { lock (asked) return asked.ToList(); } } public void Forget() { lock (asked) asked.Clear(); }
            public DownloadServer() { l.Start(); Address = "http://127.0.0.1:" + ((IPEndPoint)l.LocalEndpoint).Port + "/"; new Thread(() => { try { while (true) { var c = l.AcceptTcpClient(); System.Threading.Tasks.Task.Run(() => Serve(c)); } } catch (SocketException) { } }) { IsBackground = true }.Start(); }
            public void Dispose() { l.Stop(); }
            void Serve(TcpClient c)
            {
                try
                {
                    using (c) using (var n = c.GetStream())
                    {
                        Func<string> row = () => { var s = new StringBuilder(); int b; while ((b = n.ReadByte()) >= 0 && b != '\n') if (b != '\r') s.Append((char)b); return s.ToString(); };
                        var e = row().Split(' '); if (e.Length < 2) return; var f = new Request { Kind = e[0], FullPath = e[1] }; string k; while ((k = row()) != "") f.Header[k.Substring(0, k.IndexOf(':'))] = k.Substring(k.IndexOf(':') + 1).Trim();
                        if (f.Header.ContainsKey("Expect")) Header(n, "100 Continue"); if (f.Header.ContainsKey("Content-Length")) { var b = new byte[int.Parse(f.Header["Content-Length"])]; int i = 0, m; while (i < b.Length && (m = n.Read(b, i, b.Length - i)) > 0) i += m; f.Content = Encoding.UTF8.GetString(b); }
                        lock (asked) asked.Add(f); Reply(f, n);
                    }
                }
                catch (IOException) { } // The caller has given up.
            }
            public static void Header(Stream n, string state, params string[] more) { var b = Encoding.ASCII.GetBytes("HTTP/1.1 " + state + "\r\n" + string.Concat(more.Select(m => m + "\r\n")) + "\r\n"); n.Write(b, 0, b.Length); }
            public static void FullArea(Stream n, string state, byte[] b, params string[] more) { Header(n, state, new[] { "Content-Length: " + b.Length, "Connection: close" }.Concat(more).ToArray()); n.Write(b, 0, b.Length); }
            // Like Microsoft's server: partial request with If-Range. "atMost" breaks off after that many bytes.
            public static void FilePath(Request f, Stream n, byte[] b, string etag = "\"a\"", int atMost = int.MaxValue, bool parts = true)
            {
                var ab = 0; string when; if (parts && f.From != "" && (!f.Header.TryGetValue("If-Range", out when) || when == etag)) ab = int.Parse(f.From.Substring(6).TrimEnd('-'));
                var header = new List<string> { "Content-Type: application/octet-stream", "Content-Length: " + (b.Length - ab), "Connection: close", "ETag: " + etag }; if (ab > 0) header.Add("Content-Range: bytes " + ab + "-" + (b.Length - 1) + "/" + b.Length);
                Header(n, ab > 0 ? "206 Partial Content" : "200 OK", header.ToArray()); n.Write(b, ab, Math.Min(b.Length - ab, atMost)); n.Flush();
            }
        }

        // ---------- Invented catalog ----------
        const string EsdHost = "http://dl.delivery.mp.microsoft.com/files/";
        static string EsdName(string culture, bool arm, string build = "26300.10251", string output = "CLIENTCONSUMER_RET") { return build + ".261209-2346.26h2_ge_release_svc_refresh_" + output + "_" + (arm ? "A64" : "x64") + "FRE_" + culture + ".esd"; }
        static string CatalogRow(string file, string culture, bool arm, byte[] content, string url = null, string edition = "Core") { return "<File id=\"\"><FileName>" + file + "</FileName><LanguageCode>" + culture + "</LanguageCode><Edition>" + edition + "</Edition><Architecture>" + (arm ? "ARM64" : "x64") + "</Architecture><Size>" + content.Length + "</Size><Sha256>" + Hash(content) + "</Sha256><FilePath>" + (url ?? EsdHost + file) + "</FilePath></File>"; }
        static string CatalogXml(params string[] lines) { return "<MCT><Catalogs><Catalog version=\"2.1\"><PublishedMedia><Files>" + string.Concat(lines) + "</Files></PublishedMedia></Catalog></Catalogs></MCT>"; }
        static byte[] CabFrom(string xml, string folder)
        {
            var input = Path.Combine(folder, "products.xml"); var off = Path.Combine(folder, "products.cab"); File.WriteAllText(input, xml, new UTF8Encoding(true));
            using (var p = Process.Start(new ProcessStartInfo(Runner.System32("makecab.exe"), "/V0 /D CompressionType=LZX /D CompressionMemory=21 \"" + input + "\" \"" + off + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })) { p.StandardOutput.ReadToEnd(); p.WaitForExit(); }
            return File.ReadAllBytes(off);
        }
        static string ServiceAnswer(byte[] cab, string url = "http://tlu.dl.delivery.mp.microsoft.com/products.cab", string digest = null, int more = 0) { using (var s = SHA256.Create()) return "[{\"FileLocations\":[{\"FileName\":\"products.cab\",\"Size\":" + (cab.Length + more) + ",\"Digest\":\"" + (digest ?? Convert.ToBase64String(s.ComputeHash(cab))) + "\",\"Url\":\"" + url + "\"}]}]"; }

        // ---------- Invented ESD ----------
        [DllImport("wimgapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr WIMCreateFile(string path, uint access, uint how, uint switches, uint compression, out uint result);
        [DllImport("wimgapi.dll", CharSet = CharSet.Unicode)] static extern bool WIMSetTemporaryPath(IntPtr wim, string folder);
        [DllImport("wimgapi.dll")] static extern IntPtr WIMLoadImage(IntPtr wim, uint number);
        [DllImport("wimgapi.dll")] static extern bool WIMExportImage(IntPtr image, IntPtr wim, uint switches);
        [DllImport("wimgapi.dll")] static extern bool WIMCloseHandle(IntPtr h);
        // Setup medium, Windows PE, Setup and editions, compressed as by Microsoft (LZMS, all in one piece).
        static byte[] TestEsd(string folder, bool arm, bool reversed = false, Action<List<TestImage>> change = null)
        {
            Func<string, string, string, string, string> xml = (name, edition, flags, kind) => "<WINDOWS><ARCH>" + (arm ? 12 : 9) + "</ARCH><PRODUCTNAME>Microsoft® Windows® Operating System</PRODUCTNAME><EDITIONID>" + edition + "</EDITIONID><INSTALLATIONTYPE>" + kind + "</INSTALLATIONTYPE><PRODUCTTYPE>WinNT</PRODUCTTYPE><VERSION><MAJOR>10</MAJOR><MINOR>0</MINOR><BUILD>26300</BUILD></VERSION></WINDOWS><NAME>" + name + "</NAME><DISPLAYNAME>" + name + "</DISPLAYNAME><FLAGS>" + flags + "</FLAGS>";
            Func<int, Dictionary<string, byte[]>> files = n => { var b = new byte[60000]; new Random(n).NextBytes(b); return new Dictionary<string, byte[]> { { @"Windows\gemeinsam.bin", new byte[90000] }, { @"Windows\eigen" + n + ".bin", b } }; };
            var medium = TestContent().Where(x => x.Value != null && !x.Key.EndsWith(".wim")).ToDictionary(x => x.Key, x => x.Value); if (arm) { medium.Remove(@"boot\etfsboot.com"); medium.Remove(@"efi\boot\bootx64.efi"); medium[@"efi\boot\bootaa64.efi"] = new byte[9]; }
            var l = new List<TestImage> { new TestImage { Xml = "<NAME>Windows Setup Media</NAME>", Files = medium }, new TestImage { Xml = xml("Microsoft Windows PE", "WindowsPE", "9", "WindowsPE"), Files = files(1) }, new TestImage { Xml = xml("Microsoft Windows Setup", "WindowsPE", "2", "WindowsPE"), Files = files(2) }, new TestImage { Xml = xml("Windows 11 Home", "Core", "Core", "Client"), Files = files(3) }, new TestImage { Xml = xml("Windows 11 Pro", "Professional", "Professional", "Client"), Files = files(4) } };
            if (reversed) l.Reverse(); if (change != null) change(l); var raw = Path.Combine(folder, "roh.wim"); var esd = Path.Combine(folder, "probe.esd"); TestWim.Write(raw, l); uint e;
            var q = WIMCreateFile(raw, 0x80000000, 3, 0, 0, out e); var z = WIMCreateFile(esd, 0xC0000000, 2, 0x20000000, 3, out e); Is(q != IntPtr.Zero && z != IntPtr.Zero, "test ESD created"); WIMSetTemporaryPath(q, folder); WIMSetTemporaryPath(z, folder);
            for (uint n = 1; n <= l.Count; n++) { var b = WIMLoadImage(q, n); Is(WIMExportImage(b, z, 0), "test ESD, image " + n); WIMCloseHandle(b); } WIMCloseHandle(z); WIMCloseHandle(q); File.Delete(raw); var d = File.ReadAllBytes(esd); File.Delete(esd); return d;
        }

        static void Downloads()
        {
            var o = NewFolder(); Directory.CreateDirectory(o); Func<string, string> afterwards = d => Path.Combine(o, d); var around = IsoDownload.Redirect; var pauses = IsoDownload.Pauses; var chunk = IsoDownload.Chunk; var smallest = IsoDownload.Smallest; var free = WindowsIso.Free; var fat = WindowsIso.IsFat; var awake = IsoDownload.KeepAwake; var language = IsoDownload.WindowsLanguage;
            using (var s = new DownloadServer()) try
            {
                IsoDownload.Redirect = u => new Uri(s.Address + u.Host + u.PathAndQuery); IsoDownload.Pauses = new[] { 0, 0, 0 }; IsoDownload.Chunk = 100000; IsoDownload.Smallest = 1; var invoke = new List<uint>(); IsoDownload.KeepAwake = x => { lock (invoke) invoke.Add(x); return 0; };
                Catalogs(s, o); Downloader(s, afterwards, invoke); Builds(s, afterwards);
            }
            finally { IsoDownload.Redirect = around; IsoDownload.Pauses = pauses; IsoDownload.Chunk = chunk; IsoDownload.Smallest = smallest; WindowsIso.Free = free; WindowsIso.IsFat = fat; IsoDownload.KeepAwake = awake; IsoDownload.WindowsLanguage = language; IsoProgress.Forget(); GC.Collect(); GC.WaitForPendingFinalizers(); Directory.Delete(o, true); }
        }

        static void Catalogs(DownloadServer s, string o)
        {
            var none = CancellationToken.None; byte[] a = { 1, 2, 3 }, b = { 4, 5 }; const string service = "/fe3.delivery.mp.microsoft.com/UpdateMetadataService/updates/search/v1/bydeviceinfo/";
            foreach (var u in new[] { "https://fe3.delivery.mp.microsoft.com/x", "http://dl.delivery.mp.microsoft.com/x", "http://DL.Delivery.MP.Microsoft.com/x", "http://download.windowsupdate.com/x" }) Is(IsoDownload.Allowed(new Uri(u)), "host of Microsoft: " + u);
            foreach (var u in new[] { "http://microsoft.com.example/x", "http://evilmicrosoft.com/x", "http://example.com/microsoft.com", "http://dl.microsoft.com@example.com/", "http://a:b@dl.microsoft.com/", "http://dl.microsoft.com:8080/", "ftp://dl.microsoft.com/", "file:///C:/x", "http://127.0.0.1/" }) Is(!IsoDownload.Allowed(new Uri(u)), "foreign address: " + u);
            // Two languages, two processor types, every file for several editions. Plus what WUT does not offer: companies, China, an older edition, Windows 10, contradictions and foreign hosts.
            Func<string, bool, string[]> both = (k, arm) => new[] { "Core", "Professional" }.Select(e => CatalogRow(EsdName(k, arm), k, arm, a, null, e)).ToArray();
            var lines = both("de-de", false).Concat(both("de-de", true)).Concat(both("en-us", false)).Concat(both("en-us", true)).Concat(new[] { CatalogRow(EsdName("de-de", false, "26300.999"), "de-de", false, b), CatalogRow(EsdName("fr-fr", false, output: "CLIENTBUSINESS_VOL"), "fr-fr", false, a), CatalogRow(EsdName("zh-cn", false, output: "CLIENTCHINA_RET"), "zh-cn", false, a), CatalogRow(EsdName("it-it", false, "19045.1"), "it-it", false, a), CatalogRow(EsdName("es-es", false), "es-es", false, a), CatalogRow(EsdName("es-es", false), "es-es", false, b), CatalogRow(EsdName("pl-pl", false), "pl-pl", false, a, "http://dl.example.com/x.esd"), CatalogRow(EsdName("ja-jp", false), "ja-jp", true, a), CatalogRow(@"..\" + EsdName("ko-kr", false), "ko-kr", false, a) }).ToArray();
            var cab = CabFrom(CatalogXml(lines), o); string answer = ServiceAnswer(cab); byte[] file = cab; s.Reply = (f, n) => { if (f.FullPath == service) DownloadServer.FullArea(n, "200 OK", Encoding.UTF8.GetBytes(answer)); else DownloadServer.FullArea(n, "200 OK", file); };
            s.Forget(); var l = IsoDownload.Catalog(none); Is(string.Join("|", l.Select(f => f.Kultur + " " + f.Processor).OrderBy(x => x, StringComparer.Ordinal)) == "de-de ARM64|de-de x64|en-us ARM64|en-us x64", "catalog read: " + string.Join("|", l.Select(f => f.Datei)));
            var de = l.First(f => f.Kultur == "de-de" && f.Architektur == "amd64"); Is(de.Build == "26300.10251" && de.Version == "26H2" && de.Groesse == 3 && de.Sha256 == Hash(a) && de.Name == "Windows 11 26H2, Build 26300.10251" && de.IsoName == "Win11_26H2_26300.10251_x64_de-de.iso" && de.LanguageName == "Deutsch (Deutschland)", "details, highest build: " + de.Build + " " + de.LanguageName);
            var g = s.Asked; Is(g.Count == 2 && g[0].Kind == "POST" && g[0].FullPath == service && g[0].Content == "{\"Products\":\"PN=Windows.Products.Cab.amd64&V=0.0.0.0\",\"DeviceAttributes\":\"DUScan=1;OSVersion=10.0.26100.1\"}" && g[0].Header["Content-Type"] == "application/json" && g[1].Kind == "GET", "request without details about the PC"); Is(g.All(x => x.Header["User-Agent"] == "WinUtilityTools" && x.Header.Keys.All(k => new[] { "User-Agent", "Host", "Content-Type", "Accept", "Content-Length", "Expect", "Connection" }.Contains(k))), "no further headers: " + string.Join("|", g.SelectMany(x => x.Header.Keys)));
            Func<string> error = () => ErrorText(() => IsoDownload.Catalog(none)); var differs = T("looks different than expected", "anders aufgebaut als erwartet"); var corrupt = T("list is damaged", "Liste von Microsoft ist beschädigt"); var gone = T("can't be reached", "nicht erreichbar"); var foreign = T("doesn't belong to Microsoft", "nicht zu Microsoft gehört");
            file = (byte[])cab.Clone(); file[cab.Length / 2] ^= 1; Is(error().Contains(corrupt), "damaged catalog"); answer = ServiceAnswer(file); var f2 = error(); Is(f2 != "", "damaged CAB with a matching checksum: " + f2); file = cab;
            answer = ServiceAnswer(cab, digest: Convert.ToBase64String(new byte[32])); Is(error().Contains(corrupt), "wrong digest"); answer = ServiceAnswer(cab, more: 1); Is(error().Contains(corrupt), "wrong size"); answer = ServiceAnswer(cab, "http://dl.example.com/products.cab"); s.Forget(); Is(error().Contains(foreign) && s.Asked.Count == 1, "catalog from a foreign host not even downloaded");
            foreach (var x in new[] { "", "x", "[]", "{}", "null", "[null]", "[{}]", "[{\"FileLocations\":[]}]", "[{\"FileLocations\":[{\"FileName\":\"other.cab\"}]}]", "[{\"FileLocations\":[{\"FileName\":\"products.cab\"}]}]", "[{\"FileLocations\":[{\"FileName\":\"products.cab\",\"Digest\":\"x\",\"Url\":\"x\"}]}]", "<html></html>" }) { answer = x; var t = error(); Is(t.Contains(differs), "unknown answer “" + x + "“: " + t); }
            foreach (var x in new[] { "<x/>", "<MCT><Files/></MCT>", "no XML", CatalogXml(lines.Skip(9).ToArray()), "<!DOCTYPE x [<!ENTITY a \"b\">]><MCT>&a;</MCT>" }) { file = CabFrom(x, o); answer = ServiceAnswer(file); var t = error(); Is(t.Contains(differs), "unknown structure: " + t); }
            file = Encoding.ASCII.GetBytes("not a CAB file"); answer = ServiceAnswer(file); Is(error().Contains(T("can't be unpacked", "lässt sich nicht auspacken")), "not a CAB");
            s.Reply = (f, n) => DownloadServer.FullArea(n, "500 error", new byte[0]); Is(error().Contains(gone), "service does not answer"); s.Reply = (f, n) => { }; Is(error().Contains(gone), "connection breaks off"); s.Forget(); s.Reply = (f, n) => DownloadServer.FullArea(n, "302 Woanders", new byte[0], "Location: https://example.com/"); Is(error().Contains(foreign) && s.Asked.Count == 1, "redirect of the service to a foreign host");
            using (var halted = new CancellationTokenSource()) { s.Reply = (f, n) => { halted.Cancel(); Thread.Sleep(300); }; var ab = false; try { IsoDownload.Catalog(halted.Token); } catch (OperationCanceledException) { ab = true; } Is(ab, "request cancelled"); }
            // Preset of the language
            var all = new[] { "de-de", "en-gb", "en-us", "es-es", "es-mx", "fr-ca", "fr-fr", "pt-br", "pt-pt", "sr-latn-rs" };
            foreach (var x in new[] { "de-DE de-de", "de-AT de-de", "en-US en-us", "en-AU en-gb", "es-AR es-es", "es-MX es-mx", "fr-BE fr-fr", "pt-AO pt-pt", "sr-Latn-RS sr-latn-rs", "sw-KE en-us" }) { IsoDownload.WindowsLanguage = () => x.Split(' ')[0]; Is(IsoDownload.Preset(all) == x.Split(' ')[1], "preset " + x + ": " + IsoDownload.Preset(all)); }
            Is(IsoDownload.Preset(new[] { "fi-fi" }) == "fi-fi", "preset without English");
        }

        static Edition SampleEdition(byte[] b, string culture = "de-de", bool arm = false) { var n = EsdName(culture, arm); return new Edition { Datei = n, Kultur = culture, Architektur = arm ? "arm64" : "amd64", Version = "26H2", Build = "26300.10251", Url = EsdHost + n, Sha256 = Hash(b), Groesse = b.Length }; }

        static void Downloader(DownloadServer s, Func<string, string> afterwards, List<uint> invoke)
        {
            var none = CancellationToken.None; var b = new byte[1500000]; new Random(7).NextBytes(b); var f = SampleEdition(b); var target = afterwards("Win11.iso"); Action<IsoReport> silent = m => { };
            Func<IsoProgress> fresh = () => { foreach (var d in Directory.GetFiles(Path.GetDirectoryName(target))) File.Delete(d); s.Forget(); return IsoDownload.Begin(f, target); }; Func<string> regions = () => string.Join("|", s.Asked.Select(x => x.From)); Func<IsoProgress, bool> fullArea = x => File.ReadAllBytes(x.Datei).SequenceEqual(b) && x.Loaded;
            Func<IsoProgress, string> load = x => ErrorText(() => IsoDownload.Load(x, silent, none)); Func<IsoProgress, bool> stays = x => File.Exists(x.Datei) && IsoProgress.Read() != null && IsoProgress.Read().Sicher == new FileInfo(x.Datei).Length;

            var messages = new List<IsoReport>(); s.Reply = (q, n) => DownloadServer.FilePath(q, n, b); var st = fresh(); Is(st.Datei == afterwards("Win11.esd.part") && IsoProgress.Read().Ziel == target, "state remembered"); IsoDownload.Load(st, messages.Add, none); Is(fullArea(st) && regions() == "" && IsoProgress.Read().Loaded && IsoProgress.Read().Was.LanguageName == f.LanguageName, "downloaded in one piece"); using (var p = IsoDownload.Check(st, silent, none)) { var locked = false; try { File.WriteAllText(st.Datei, "x"); } catch (IOException) { locked = true; } Is(p.Length == b.Length && locked, "checked and locked against swapping"); }
            Is(messages.Last().Share == 1 && messages.Last().Step() == T("Step 1 of 3: Downloading", "Schritt 1 von 3: Herunterladen") && messages.Last().Detail().StartsWith(T("100%", "100 %")), "progress: " + messages.Last().Detail());
            Is(IsoDownload.State(3L << 30, 6L << 30, 10 << 20) == T("50%, 3.0 GB of 6.0 GB, 10.0 MB/s, about 6 minutes left", "50 %, 3,0 GB von 6,0 GB, 10,0 MB/s, noch etwa 6 Minuten"), "speed and remaining time: " + IsoDownload.State(3L << 30, 6L << 30, 10 << 20)); Is(IsoDownload.Duration(30) == T("less than a minute left", "noch weniger als eine Minute") && IsoDownload.Duration(60) == T("about 1 minute left", "noch etwa 1 Minute") && IsoDownload.Duration(3600) == T("about 1 hour left", "noch etwa 1 Stunde") && IsoDownload.Duration(9000).Contains("2") && IsoDownload.Duration(1e9) == T("more than two days left", "noch über zwei Tage"), "remaining time in words");

            // Dropouts
            s.Reply = (q, n) => DownloadServer.FilePath(q, n, b, atMost: 400000); st = fresh(); Is(load(st) == "" && fullArea(st) && regions() == "|bytes=400000-|bytes=800000-|bytes=1200000-", "continued after dropouts: " + regions()); Is(s.Asked.Skip(1).All(x => x.Header["If-Range"] == "\"a\""), "only the same file continued");
            var times = 0; s.Reply = (q, n) => { if (++times < 3) DownloadServer.FullArea(n, "503 Pause", new byte[0]); else DownloadServer.FilePath(q, n, b); }; st = fresh(); Is(load(st) == "" && fullArea(st), "server briefly overloaded");
            var gone = T("can't be reached", "nicht erreichbar"); s.Reply = (q, n) => { if (q.From == "") DownloadServer.FilePath(q, n, b, atMost: 400000); }; st = fresh(); var r = load(st); Is(r.Contains(gone) && s.Asked.Count >= 4 && s.Asked.Count <= 8 && stays(st) && st.Sicher == 400000, "gone for long: message, part stays: " + r + " " + s.Asked.Count);
            // Cancel, restart WUT, continue
            s.Reply = (q, n) => { DownloadServer.FilePath(q, n, b, atMost: 700000); Thread.Sleep(3000); }; st = fresh(); using (var halted = new CancellationTokenSource()) { var timer = Stopwatch.StartNew(); var ab = false; try { halted.CancelAfter(500); IsoDownload.Load(st, silent, halted.Token); } catch (OperationCanceledException) { ab = true; } Is(ab && timer.ElapsedMilliseconds < 2500 && stays(st) && st.Sicher > 0, "cancelled, part stays: " + st.Sicher + ", " + timer.ElapsedMilliseconds + " ms"); }
            using (var d = new FileStream(st.Datei, FileMode.Append)) d.Write(new byte[5000], 0, 5000); var again = IsoProgress.Read(); s.Reply = (q, n) => DownloadServer.FilePath(q, n, b); s.Forget(); Is(load(again) == "" && fullArea(again) && regions() == "bytes=" + st.Sicher + "-", "continued after a restart, unsaved rest discarded: " + regions());
            using (var d = new FileStream(again.Datei, FileMode.Open)) d.SetLength(1000); s.Forget(); Is(load(again) == "" && fullArea(again) && regions() == "bytes=1000-", "part shorter than remembered: " + regions());
            // Server without partial requests
            times = 0; s.Reply = (q, n) => DownloadServer.FilePath(q, n, b, atMost: ++times == 1 ? 400000 : int.MaxValue, parts: false); st = fresh(); Is(load(st) == "" && fullArea(st), "without partial requests from the start"); s.Reply = (q, n) => DownloadServer.FilePath(q, n, b, atMost: 400000, parts: false); st = fresh(); Is(load(st).Contains(gone) && s.Asked.Count < 8, "without partial requests not endless: " + s.Asked.Count);
            // Changed file
            var changed = T("has changed this file", "hat diese Datei inzwischen geändert"); var others = new byte[900000]; times = 0; s.Reply = (q, n) => { if (++times == 1) DownloadServer.FilePath(q, n, b, atMost: 400000); else DownloadServer.FilePath(q, n, others, "\"b\""); }; st = fresh(); r = ErrorText(() => IsoDownload.Run(st, silent, none)); Is(r.Contains(changed) && !File.Exists(st.Datei) && IsoProgress.Read() == null, "changed file: everything discarded: " + r);
            times = 0; s.Reply = (q, n) => { if (++times == 1) DownloadServer.FilePath(q, n, b, atMost: 400000); else DownloadServer.FullArea(n, "206 Teil", new byte[10], "Content-Range: bytes 400000-400009/999"); }; st = fresh(); Is(load(st).Contains(changed), "part of another file"); times = 0; s.Reply = (q, n) => { if (++times == 1) DownloadServer.FilePath(q, n, b, atMost: 400000); else DownloadServer.FullArea(n, "206 Teil", new byte[10], "Content-Range: bytes 0-9/1500000"); }; st = fresh(); Is(load(st).Contains("Content-Range") && stays(st) && st.Sicher == 400000, "wrong position not appended");
            times = 0; s.Reply = (q, n) => { if (++times == 1) DownloadServer.FilePath(q, n, b, atMost: 400000); else DownloadServer.FullArea(n, "200 OK", new byte[50], "Content-Type: text/html"); }; st = fresh(); Is(load(st).Contains(gone) && stays(st) && st.Sicher == 400000, "sign-in page of a network does not destroy the part"); s.Reply = (q, n) => DownloadServer.FullArea(n, "404 Weg", new byte[0]); st = fresh(); r = load(st); Is(r.Contains(T("no longer offers this file", "bietet diese Datei nicht mehr an")) && s.Asked.Count == 1, "no longer there: " + r);
            // Redirects
            s.Reply = (q, n) => { if (q.FullPath.Contains("/files/")) DownloadServer.FullArea(n, "302 Woanders", new byte[0], "Location: http://tlu.dl.delivery.mp.microsoft.com/b"); else DownloadServer.FilePath(q, n, b); }; st = fresh(); Is(load(st) == "" && fullArea(st) && s.Asked.Count == 2, "redirect within Microsoft");
            foreach (var x in new[] { "http://dl.example.com/b", "https://microsoft.com.example/b", "file:///C:/b", "http://dl.microsoft.com:81/b" }) { s.Reply = (q, n) => DownloadServer.FullArea(n, "302 Woanders", new byte[0], "Location: " + x); st = fresh(); r = load(st); Is(r.Contains(T("doesn't belong to Microsoft", "nicht zu Microsoft gehört")) && s.Asked.Count == 1, "redirect to " + x + ": " + r); }
            s.Reply = (q, n) => DownloadServer.FullArea(n, "302 Woanders", new byte[0], "Location: http://dl.delivery.mp.microsoft.com/files/x"); st = fresh(); Is(load(st).Contains("3xx") && s.Asked.Count == 6, "redirect in circles");
            // Checksum
            var wrong = (byte[])b.Clone(); wrong[777] ^= 1; s.Reply = (q, n) => DownloadServer.FilePath(q, n, wrong); st = fresh(); lock (invoke) invoke.Clear(); r = ErrorText(() => IsoDownload.Run(st, silent, none)); Is(r.Contains(T("checksum doesn't match", "Prüfsumme stimmt nicht")) && Directory.GetFileSystemEntries(Path.GetDirectoryName(target)).Length == 0 && IsoProgress.Read() == null, "wrong checksum: nothing stays: " + r); lock (invoke) Is(invoke.SequenceEqual(new[] { 0x80000001, 0x80000000 }), "PC only stays awake that long");
            // Space and drive
            var free = WindowsIso.Free; var fat = WindowsIso.IsFat; s.Reply = (q, n) => DownloadServer.FilePath(q, n, b); var full = T("not enough free space", "freie Speicherplatz reicht nicht");
            try
            {
                WindowsIso.Free = p => IsoDownload.Space(f) - 1; Is(ErrorText(() => fresh()).Contains(full) && Directory.GetFiles(Path.GetDirectoryName(target)).Length == 0 && IsoProgress.Read() == null, "too little space: not even started"); WindowsIso.Free = p => IsoDownload.Space(f); st = fresh(); WindowsIso.Free = p => 1000; r = ErrorText(() => IsoDownload.Run(st, silent, none)); Is(r.Contains(full) && s.Asked.Count == 0, "checked again when continuing"); r = load(st); Is(r.Contains(T("drive is full", "Laufwerk ist voll")) && stays(st) && st.Sicher > 0, "full on the way, part stays: " + r + " " + st.Sicher);
                WindowsIso.Free = free; Is(load(st) == "" && fullArea(st), "continued after cleaning up"); WindowsIso.IsFat = p => true; Is(ErrorText(() => fresh()).Contains("FAT32"), "FAT32 rejected");
            }
            finally { WindowsIso.Free = free; WindowsIso.IsFat = fat; }
            var deep = Path.GetDirectoryName(target); while (deep.Length <= 190) deep = Path.Combine(deep, "ordner-mit-langem-namen"); Directory.CreateDirectory(deep); Is(ErrorText(() => IsoDownload.Begin(f, Path.Combine(deep, "x.iso"))).Contains(T("too long", "zu lang")) && Directory.GetFiles(deep).Length == 0, "path too long rejected right away"); Directory.Delete(Path.Combine(Path.GetDirectoryName(target), "ordner-mit-langem-namen"), true);
            IsoProgress.Forget(); File.WriteAllText(target, "x"); Is(ErrorText(() => IsoDownload.Begin(f, target)).Contains(T("already a file", "schon eine Datei")) && File.ReadAllText(target) == "x", "existing file stays"); st = fresh(); using (new FileStream(st.Datei, FileMode.Open, FileAccess.Read, FileShare.Read)) { var used = false; try { IsoDownload.Run(st, silent, none); } catch (IOException) { used = true; } Is(used && s.Asked.Count == 0, "a second WUT does not work on the same file"); }
            // A modified state does not count.
            foreach (var x in new Action<IsoProgress>[] { y => y.Was.Url = "http://dl.example.com/x", y => y.Was.Sha256 = "x", y => y.Was.Datei = "x", y => y.Datei = afterwards("wichtig.txt"), y => y.Sicher = -1, y => y.Sicher = b.Length + 1, y => y.Was = null }) { st.Remember(); var y = IsoProgress.Read(); x(y); y.Remember(); Is(IsoProgress.Read() == null, "unusable state"); } st.Remember(); st.Discard(); Is(!File.Exists(st.Datei) && IsoProgress.Read() == null, "discarded");
        }

        static void Builds(DownloadServer s, Func<string, string> afterwards)
        {
            var none = CancellationToken.None; var target = afterwards("Fertig.iso"); var sample = afterwards("probe"); Directory.CreateDirectory(sample); Action<IsoReport> silent = m => { }; Func<string> leftovers = () => string.Join("|", Directory.GetFileSystemEntries(afterwards("")).Select(Path.GetFileName).Where(x => x != "probe").OrderBy(x => x, StringComparer.Ordinal));
            foreach (var arm in new[] { false, true })
            {
                var b = TestEsd(sample, arm, arm); var f = SampleEdition(b, arm ? "en-us" : "de-de", arm); s.Reply = (q, n) => DownloadServer.FilePath(q, n, b, atMost: b.Length / 2 + 1); var m = new List<IsoReport>(); File.Delete(target); var st = IsoDownload.Begin(f, target); var priority = Process.GetCurrentProcess().PriorityClass; var i = IsoDownload.Run(st, m.Add, none); var wo = f.Processor + ": ";
                Is(i.FullPath == target && i.Architecture == f.Architektur && string.Join("|", i.Editions.OrderBy(x => x)) == "Windows 11 Home|Windows 11 Pro" && leftovers() == "Fertig.iso" && IsoProgress.Read() == null, wo + "ISO done, only it stays: " + leftovers()); Is(Process.GetCurrentProcess().PriorityClass == priority, wo + "priority reset");
                Is(m.Select(x => x.Step()).Distinct().Count() == 3 && m.All(x => x.Detail() != "" && x.Share <= 1) && m.SkipWhile(x => !x.Step().Contains("3 ")).Select(x => x.Share).Where(x => x >= 0).Last() >= .98, wo + "progress per step");
                Is(WindowsIso.Check(target).Editions.Length == 2, wo + "passes the check"); using (var l = new IsoReader(target))
                {
                    Is(l.Name == "WIN11_" + (arm ? "ARM64_EN-US" : "X64_DE-DE"), wo + "name: " + l.Name); Is(l.Boots().Count == (arm ? 1 : 2), wo + "boot entries: " + l.Boots().Count); foreach (var x in TestContent().Where(x => x.Value != null && !x.Key.EndsWith(".wim") && l.Files.ContainsKey(x.Key))) Is(l.Read(l.Files[x.Key]).SequenceEqual(x.Value), wo + "unchanged: " + x.Key); Is(l.Files.Count == (arm ? 7 : 8), wo + "all files there: " + string.Join("|", l.Files.Keys));
                    var boot = l.Read(l.Files[@"sources\boot.wim"]); Is(BitConverter.ToInt32(boot, 44) == 2 && BitConverter.ToInt32(boot, 120) == 2, wo + "two boot images, setup starts"); var images = WindowsIso.Images(new MemoryStream(boot)); Is((string)images[0].Element("FLAGS") == "9" && (string)images[1].Element("FLAGS") == "2", wo + "first Windows PE, then setup");
                    var install = l.Read(l.Files[@"sources\install.wim"]); Is((BitConverter.ToInt32(install, 16) & 0x40002) == 0x40002, wo + "install.wim with LZX"); Is(WindowsIso.Images(new MemoryStream(install)).All(x => (string)x.Element("WINDOWS").Element("INSTALLATIONTYPE") == "Client"), wo + "only editions");
                }
            }
            // Cancel while building, then continue. By now there is a file with the same name at the target.
            var esd = TestEsd(sample, false); File.Delete(target); var fa = SampleEdition(esd); s.Reply = (q, n) => DownloadServer.FilePath(q, n, esd); var state = IsoDownload.Begin(fa, target);
            foreach (var part in new[] { "medium.wim", "install.wim", "new.iso" }) using (var halted = new CancellationTokenSource()) { var ab = false; try { IsoDownload.Run(state, m => { if (state.Arbeit != null && File.Exists(Path.Combine(state.Arbeit, part))) halted.Cancel(); }, halted.Token); } catch (OperationCanceledException) { ab = true; } Is(ab && leftovers() == "Fertig.esd.part" && IsoProgress.Read().Loaded, "cancelled at " + part + ": " + leftovers()); }
            File.WriteAllText(target, "fremd"); s.Forget(); var old = afterwards("wut-iso-alt"); Directory.CreateDirectory(old); File.WriteAllText(Path.Combine(old, "x"), "x"); state.Arbeit = old; var done = IsoDownload.Run(state, silent, none); Is(done.FullPath == afterwards("Fertig (2).iso") && File.ReadAllText(target) == "fremd" && leftovers() == "Fertig (2).iso|Fertig.iso" && s.Asked.Count == 0, "continued without downloading again, foreign file stays, remains gone: " + leftovers()); File.Delete(done.FullPath); File.Delete(target);
            // Unexpected content: stop with a clear message, keep the download.
            var differs = T("built differently than WUT expects", "anders aufgebaut, als WUT erwartet"); var cases = new Dictionary<string, Func<byte[]>> { { "no Windows PE", () => TestEsd(sample, false, false, l => l.RemoveAt(1)) }, { "no setup medium", () => TestEsd(sample, false, false, l => l.RemoveAt(0)) }, { "no edition", () => TestEsd(sample, false, false, l => l.RemoveRange(3, 2)) }, { "wrong processor type", () => TestEsd(sample, true) }, { "Server", () => TestEsd(sample, false, false, l => l[3].Xml = l[3].Xml.Replace(">Client<", ">Server<")) }, { "Windows 10", () => TestEsd(sample, false, false, l => l[3].Xml = l[3].Xml.Replace("26300", "19045")) }, { "setup medium incomplete", () => TestEsd(sample, false, false, l => l[0].Files.Remove("setup.exe")) }, { "not a WIM", () => new byte[5000] } };
            foreach (var x in cases) { var b = x.Value(); s.Reply = (q, n) => DownloadServer.FilePath(q, n, b); var st = IsoDownload.Begin(SampleEdition(b), target); var r = ErrorText(() => IsoDownload.Run(st, silent, none)); Is(r.Contains(differs) && leftovers() == "Fertig.esd.part" && IsoProgress.Read().Loaded, x.Key + ": " + r + " " + leftovers()); st.Discard(); }
            // Space only runs out while building.
            var free = WindowsIso.Free; try { s.Reply = (q, n) => DownloadServer.FilePath(q, n, esd); var st = IsoDownload.Begin(fa, target); WindowsIso.Free = p => st.Arbeit != null && Directory.Exists(st.Arbeit) ? 1000 : long.MaxValue; var r = ErrorText(() => IsoDownload.Run(st, silent, none)); Is(r.Contains(T("not enough free space", "freie Speicherplatz reicht nicht")) && leftovers() == "Fertig.esd.part", "too little space while building: " + r); st.Discard(); } finally { WindowsIso.Free = free; }
            // Several ISOs at once do not disturb each other.
            var atOnce = System.Threading.Tasks.Task.WhenAll(Enumerable.Range(0, 4).Select(n => System.Threading.Tasks.Task.Run(() => { var q = Path.Combine(sample, "q" + n + ".iso"); TestIso(q, TestContent()); for (var i = 0; i < 4; i++) WindowsIso.Create(q, Path.Combine(sample, "z" + n + ".iso"), true, new IsoOptions { Apps = new[] { "Clipchamp.Clipchamp" } }, z => { }, w => { }, () => false); })));
            try { atOnce.Wait(); } catch (AggregateException) { } Is(atOnce.Exception == null, "four ISOs at once: " + (atOnce.Exception == null ? "" : string.Join(" | ", atOnce.Exception.Flatten().InnerExceptions.Select(x => x.GetType().Name + " " + x.HResult.ToString("x") + " " + x.Message + " " + (x.StackTrace ?? "").Split((char)10).FirstOrDefault(y => y.Contains("WinUtilityTools"))))));
            // Our own reader for uncompressed images
            var wim = Path.Combine(sample, "klein.wim"); TestWim.Write(wim, new[] { new TestImage { Xml = "", Files = new Dictionary<string, byte[]> { { "a.txt", Encoding.ASCII.GetBytes("INHALT DER DATEI") }, { @"ordner\leer.txt", new byte[0] }, { @"ordner\b.txt", Encoding.ASCII.GetBytes("INHALT DER DATEI") } } } });
            using (var w = new WimMedium(wim, "x")) { w.CheckContent(() => { }); Is(string.Join("|", w.Files.Keys.OrderBy(x => x)) == @"a.txt|ordner\b.txt|ordner\leer.txt" && w.Folder.Single() == "ordner" && Encoding.ASCII.GetString(w.Read(w.Files[@"ordner\b.txt"])) == "INHALT DER DATEI" && w.Files[@"ordner\leer.txt"].Size == 0, "files in the image read"); }
            var raw = File.ReadAllBytes(wim); Func<byte[], string> reads = x => { File.WriteAllBytes(wim, x); try { using (var w = new WimMedium(wim, "x")) w.CheckContent(() => { }); return "gut"; } catch (InvalidDataException) { return "kaputt"; } }; var text = Encoding.GetEncoding(28591).GetString(raw); var k1 = (byte[])raw.Clone(); k1[text.IndexOf("INHALT")] ^= 1; Is(reads(k1) == "kaputt", "modified content detected");
            var random = new Random(3); var results = new List<string>(); for (var i = 0; i < 300; i++) { var x = (byte[])raw.Clone(); for (var j = 0; j < 4; j++) x[random.Next(x.Length)] = (byte)random.Next(256); results.Add(reads(x)); } Is(results.Contains("kaputt") && results.All(x => x == "gut" || x == "kaputt"), "damaged images never lead to a different error"); var until = BitConverter.ToInt64(raw, 56) + (BitConverter.ToInt64(raw, 48) & 0xFFFFFFFFFFFFFF); for (var i = 0; i < until; i += 97) Is(reads(raw.Take(i).ToArray()) == "kaputt", "cut off at " + i);
        }

        // ---------- On the page ----------
        static List<Edition> SampleCatalog()
        {
            return new[] { "de-de", "en-us", "fr-fr", "ja-jp", "pt-br" }.SelectMany(k => new[] { false, true }.Where(a => !a || k != "ja-jp").Select(a => { var f = SampleEdition(new byte[1], k, a); f.Groesse = 6558350982; return f; })).ToList();
        }
        static IsoProgress SampleState(long safe) { return new IsoProgress { Was = SampleCatalog()[0], Datei = @"C:\ISO\Win11_26H2_26300.10251_x64_de-de.esd.part", Ziel = @"C:\ISO\Win11_26H2_26300.10251_x64_de-de.iso", Sicher = safe }; }
        static ComboBox List(MainWindow f, string name) { return All<ComboBox>(f).Single(x => AutomationProperties.GetName(x) == name); }
        static void ClickIn(MainWindow f, string name) { var b = All<Button>(Room(f)).First(x => x.IsVisible && x.IsEnabled && x.Content as string == name); b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Pump(150); }

        static void DownloadFlow(MainWindow f, string folder)
        {
            var o = NewFolder(); Directory.CreateDirectory(o); var catalog = f.fetchCatalog; var load = f.loadIso; var free = WindowsIso.Free; var fat = WindowsIso.IsFat; var open = f.openPage; var wo = f.isoFolder; var iso = f.iso; var language = IsoDownload.WindowsLanguage; var targets = new List<string>(); Func<string, string> image = n => Path.Combine(folder, "flow-iso-" + n + ".png");
            string doLoad = T("Download Windows 11", "Windows 11 herunterladen"), go = T("Download", "Herunterladen"), halted = T("Stop the Windows download", "Windows-Download anhalten"), next = T("Continue the Windows download", "Windows-Download fortsetzen"), gone = T("Discard the Windows download", "Windows-Download verwerfen"), pause = T("The download is paused.", "Der Download ist angehalten."), kind = T("Processor", "Prozessor"), spr = T("Language", "Sprache");
            Action<string> waitFor = t => { var end = DateTime.Now.AddSeconds(20); while (!Stands(f, t) && DateTime.Now < end) Pump(50); Is(Stands(f, t), "appears: " + t); }; Func<Button> button = () => All<Button>(Room(f)).First(x => x.Content as string == go);
            try
            {
                f.iso = null; f.openPage = targets.Add; f.isoFolder = () => o; WindowsIso.Free = p => 200L << 30; WindowsIso.IsFat = p => false; IsoDownload.WindowsLanguage = () => "de-AT"; f.Open("Windows-ISO"); Pump(100);
                f.fetchCatalog = t => { throw new UserError("Probe 51.", "Probe 51."); }; Click(f, doLoad); waitFor("Probe 51."); Click(f, T("Close", "Schließen")); Is(Present(f, doLoad) && Present(f, T("Microsoft website", "Webseite von Microsoft")), "without a catalog the way through the website stays");
                f.fetchCatalog = t => { t.WaitHandle.WaitOne(20000); t.ThrowIfCancellationRequested(); return null; }; Click(f, doLoad); Pump(100); f.OnKey(Key.Escape, false); Pump(200); Is(Room(f) == f.Content && Present(f, doLoad), "request cancelled");
                f.fetchCatalog = t => SampleCatalog(); Click(f, doLoad); waitFor(T("Save as", "Speichern unter")); var sp = List(f, spr); var ar = List(f, kind); Is((string)sp.SelectedItem == "Deutsch (Deutschland)" && sp.Items.Count == 5 && ar.Items.Count == 2 && ((string)ar.SelectedItem).StartsWith(WindowsIso.ThisPc == "arm64" ? "ARM64" : "x64"), "preset like Windows: " + sp.SelectedItem + ", " + ar.SelectedItem);
                Is(Stands(f, "Windows 11 26H2, Build 26300.10251, " + MainWindow.Size(6558350982)) && Stands(f, MainWindow.Size(4 * 6558350982)) && Stands(f, T("free: ", "frei: ") + MainWindow.Size(200L << 30)) && Stands(f, "Win11_26H2_26300.10251_x64_de-de.iso") && Stands(f, T("valid license", "gültige Lizenz")), "size, space, target and license stated"); Capture(f, image("load")); Click(f, T("Read the license terms", "Lizenzbedingungen lesen")); Is(targets.Last() == T("https://www.microsoft.com/en-us/useterms", "https://www.microsoft.com/de-de/useterms"), "license: " + targets.Last());
                // Open the list and close only it with Escape
                ar.SelectedIndex = 1; Pump(50); Is(Stands(f, "_ARM64_de-de.iso"), "ARM64 chosen"); sp.SelectedItem = sp.Items.Cast<string>().First(x => x.StartsWith("日")); Pump(50); Is(ar.Items.Count == 1 && Stands(f, "_x64_ja-jp.iso"), "language only for x64"); sp.Focus(); sp.IsDropDownOpen = true; Pump(200); Is(f.OnKey(Key.Escape, false) && !sp.IsDropDownOpen && Room(f) != f.Content, "Escape closes the list first"); Pump(100); sp.SelectedIndex = sp.Items.IndexOf("Deutsch (Deutschland)"); Pump(50);
                // What speaks against it is shown right away and disables the button.
                Action<string, string> no = (what, text) => { Is(Stands(f, text) && !button().IsEnabled, what); }; WindowsIso.Free = p => 5L << 30; ar.SelectedIndex = 1; Pump(50); no("too little space", T("not enough free space", "freie Speicherplatz reicht nicht")); Capture(f, image("load-space")); WindowsIso.Free = p => 200L << 30; WindowsIso.IsFat = p => true; ar.SelectedIndex = 0; Pump(50); no("FAT32", "FAT32"); WindowsIso.IsFat = p => false;
                f.isoDownloadTarget = () => Path.Combine(o, "Meins"); Click(f, T("Change the target", "Ziel ändern")); Is(Stands(f, Path.Combine(o, "Meins.iso")) && button().IsEnabled, "own name"); File.WriteAllText(Path.Combine(o, "da.iso"), "x"); f.isoDownloadTarget = () => Path.Combine(o, "da.iso"); Click(f, T("Change the target", "Ziel ändern")); no("file already exists", T("already a file with this name", "schon eine Datei mit diesem Namen")); f.isoDownloadTarget = () => @"C:\gibt es nicht\x.iso"; Click(f, T("Change the target", "Ziel ändern")); no("folder missing", T("folder doesn't exist", "Ordner gibt es nicht")); f.isoDownloadTarget = () => null; Click(f, T("Change the target", "Ziel ändern")); f.isoDownloadTarget = () => Path.Combine(o, "Win.iso"); Click(f, T("Change the target", "Ziel ändern"));

                // Download in the background: the other pages stay usable.
                Action<IsoReport> say = null; var end = new ManualResetEventSlim(); Func<IsoInfo> result = null; f.loadIso = (s, m, t) => { say = m; m(new IsoReport { Step = () => T("Step 1 of 3: Downloading", "Schritt 1 von 3: Herunterladen"), Detail = () => IsoDownload.State(2L << 30, s.Was.Groesse, 12 << 20), Share = .33 }); WaitHandle.WaitAny(new[] { end.WaitHandle, t.WaitHandle }, 60000); if (t.IsCancellationRequested) { s.Sicher = 2L << 30; s.Remember(); throw new OperationCanceledException(); } return result(); };
                ClickIn(f, go); waitFor(T("Step 1 of 3", "Schritt 1 von 3")); Is(Room(f) == f.Content && Present(f, halted) && !Present(f, doLoad) && Stands(f, "12") && IsoProgress.Read() != null && IsoProgress.Read().Ziel == Path.Combine(o, "Win.iso"), "runs in the background, state remembered"); Is(Math.Abs(All<ProgressBar>(f).Single(x => x.IsVisible).Value - .33) < .001, "bar"); Capture(f, image("running")); f.Open("Tweaks"); Pump(80); Is(!Stands(f, T("Step 1 of 3", "Schritt 1 von 3")), "other page"); say(new IsoReport { Step = () => T("Step 3 of 3: Building the ISO", "Schritt 3 von 3: ISO bauen"), Detail = () => "Probe 52", Share = -1 }); Pump(80); f.Open("Windows-ISO"); Pump(80); Is(Stands(f, "Probe 52") && All<ProgressBar>(f).Single(x => x.IsVisible).IsIndeterminate, "back on the page the state is right");
                // No self-update and no closing without confirmation
                f.Close(); Pump(150); Is(f.IsVisible && Stands(f, T("Close WUT?", "WUT schließen?")), "asked when closing"); Capture(f, image("close")); ClickIn(f, T("Keep downloading", "Weiter laden")); Is(f.IsVisible && f.isoStop != null && !f.isoStop.IsCancellationRequested, "download continues");
                Click(f, halted); waitFor(pause); Is(Present(f, next) && Present(f, gone) && Stands(f, MainWindow.Size(2L << 30)), "stopped"); Capture(f, image("stopped")); Click(f, next); waitFor(T("Step 1 of 3", "Schritt 1 von 3"));
                result = () => { throw new UserError("Probe 53.", "Probe 53."); }; end.Set(); waitFor("Probe 53."); Is(Present(f, next), "can be continued after an error"); result = () => { throw new UnusableException("Probe 54.", "Probe 54."); }; Click(f, next); waitFor("Probe 54."); Is(Present(f, doLoad) && !Present(f, next) && f.isoState == null, "download again after an unusable file");
                // Discard
                f.isoState = IsoProgress.Read(); f.Open("Windows-ISO"); Click(f, gone); waitFor(T("Discard download?", "Download verwerfen?")); f.OnKey(Key.Escape, false); Pump(150); Is(f.isoState != null && File.Exists(f.isoState.Datei), "not discarded after all"); var part = f.isoState.Datei; Click(f, gone); ClickIn(f, T("Discard", "Verwerfen")); Pump(150); Is(f.isoState == null && !File.Exists(part) && IsoProgress.Read() == null && Present(f, doLoad), "discarded");
                // Done
                var done = Path.Combine(o, "Win.iso"); result = () => { TestIso(done, TestContent()); return WindowsIso.Check(done); }; f.isoFolder = () => o; f.isoDownloadTarget = null; Click(f, doLoad); waitFor(T("Save as", "Speichern unter")); ClickIn(f, go); waitFor("Windows 11 Home, Pro"); Is(f.iso != null && f.iso.FullPath == done && Stands(f, T("2. Customize", "2. Anpassen")) && Stands(f, T("is ready and chosen", "ist fertig und als Original-ISO gewählt")) && f.isoState == null, "finished ISO selected right away"); Capture(f, image("loaded")); foreach (var d in Directory.GetFiles(o, "*.part")) File.Delete(d);
            }
            finally { f.fetchCatalog = catalog; f.loadIso = load; f.isoDownloadTarget = null; WindowsIso.Free = free; WindowsIso.IsFat = fat; f.openPage = open; f.isoFolder = wo; f.iso = iso; f.isoState = null; IsoDownload.WindowsLanguage = language; IsoProgress.Forget(); Directory.Delete(o, true); f.Open("Windows-ISO"); Pump(80); }
        }
    }
}
