// Programs that WUT downloads straight from the vendor, and how a file is checked first.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace WinUtilityTools
{
    // Identifier "direkt:name". Address, version and checksum are in direct.json, so the identifier stays the same for a new version.
    public static class DirectDownload
    {
        // Without "version" the vendor always delivers the latest file. There is no fixed checksum then, and the signature counts.
        public class Source { public string vendor, company, version, url, sha256, referer, page; public string[] hosts, after; }
        internal static readonly Dictionary<string, Source> Sources = Json.Load<Dictionary<string, Source>>("direct.json");
        public static bool Is(string id) { return Sources.ContainsKey(id); }
        public static string Page(string id) { return Localization.Set(Sources[id].page); }

        // These programs used to be in the list only as a web address.
        static readonly Dictionary<string, string> Earlier = new Dictionary<string, string>
        {
            { "https://teamspeak.com/«en|de»/downloads/", "XPDCJ80KGNRVSS" },
            { "https://mpv.io/installation/", "shinchiro.mpv" },
            { "https://www.roblox.com/download", "direkt:roblox" },
            { "https://www.nvidia.com/«en-us|de-de»/software/nvidia-app/", "direkt:nvidia-app" },
            { "https://www.amd.com/«en|de»/products/software/adrenalin.html", "direkt:amd-software" }
        };
        // For entries from older exports, for example "p:https://…".
        public static string Current(string k) { string fresh; return k != null && k.StartsWith("p:") && Earlier.TryGetValue(k.Substring(2), out fresh) ? "p:" + fresh : k; }

        public static string State(string id)
        {
            var v = Sources[id].version; return v == null ? Localization.T("Always the latest version", "Immer die neueste Version") : "Version " + v;
        }
        public static string Details(string id)
        {
            var q = Sources[id];
            return State(id) + (q.after == null ? "" : ", " + Localization.T(q.after)) + ".\n"
                + Localization.T("Downloaded directly from " + q.vendor + " (" + q.hosts.Last() + ").\n", "Wird direkt bei " + q.vendor + " geladen (" + q.hosts.Last() + ").\n")
                + (q.sha256 == null ? Localization.T("The digital signature is checked first.", "Vorher wird die digitale Signatur geprüft.") : Localization.T("The checksum and digital signature are checked first.", "Vorher werden Prüfsumme und digitale Signatur geprüft."))
                + Localization.T(" The installer opens its own window.", " Der Installer öffnet ein eigenes Fenster.");
        }

        // ---------- Download ----------
        internal static Func<Uri, Uri> Redirect = u => u; // Tests put in a local substitute. The real address is checked first.

        static bool Allowed(Source q, Uri u) { return u.Scheme == "https" && u.IsDefaultPort && u.UserInfo == "" && q.hosts.Contains(u.Host, StringComparer.OrdinalIgnoreCase); }
        static UserError NoFile(Source q, string reason)
        {
            Log.Write(q.vendor + ": " + reason);
            return new UserError(q.vendor + " no longer offers this file or refuses the download (" + reason + "). Nothing was started. You can get the program from the official website.",
                q.vendor + " bietet diese Datei nicht mehr an oder verweigert den Download (" + reason + "). Es wurde nichts gestartet. Auf der offiziellen Webseite bekommst du das Programm.");
        }
        static UserError Unreachable(Source q, Exception x) { return new UserError(q.vendor + " can't be reached: " + x.Message, q.vendor + " ist nicht erreichbar: " + x.Message); }

        // Follows redirects itself so that every address is checked before WUT calls it.
        static HttpWebResponse Open(Source q, Action<HttpWebRequest> placed)
        {
            var u = new Uri(q.url);
            for (int i = 0; i < 6; i++)
            {
                if (!Allowed(q, u)) throw NoFile(q, u.Scheme + "://" + u.Authority);
                var a = GitHub.Request(Redirect(u).AbsoluteUri); a.AllowAutoRedirect = false; if (q.referer != null) a.Referer = q.referer; placed(a);
                HttpWebResponse r;
                try { r = (HttpWebResponse)a.GetResponse(); }
                catch (WebException x)
                {
                    var f = x.Response as HttpWebResponse; if (f == null) throw Unreachable(q, x);
                    using (f) throw NoFile(q, "HTTP " + (int)f.StatusCode);
                }
                var code = (int)r.StatusCode; var kind = r.ContentType ?? "";
                if (code == 200 && !kind.StartsWith("text/", StringComparison.OrdinalIgnoreCase)) return r;
                var location = r.Headers["Location"]; r.Close();
                if (code < 300 || code > 399) throw NoFile(q, code == 200 ? kind : "HTTP " + code);
                if (location == null || !Uri.TryCreate(u, location, out u)) throw NoFile(q, "HTTP " + code);
            }
            throw NoFile(q, "HTTP 3xx");
        }

        internal static long Limit = 1L << 30; // 1 GB, applies to the unpacked data. Tests put in less.
        static UserError TooLarge(Source q) { return new UserError("The file from " + q.vendor + " is larger than " + MainWindow.Size(Limit) + ". The download was canceled, and nothing was started.", "Die Datei von " + q.vendor + " ist größer als " + MainWindow.Size(Limit) + ". Der Download wurde abgebrochen und nichts gestartet."); }
        static UserError Incomplete() { return new UserError("The download is incomplete or damaged. Nothing was started. Please try again.", "Der Download ist unvollständig oder beschädigt. Es wurde nichts gestartet. Versuch es noch einmal."); }

        // Counts what really comes from the network and remembers the last four bytes as a number.
        class Counter : Stream
        {
            readonly Stream s; public long BytesRead; public uint End;
            public Counter(Stream s) { this.s = s; }
            public override int Read(byte[] p, int ab, int total)
            {
                var n = s.Read(p, ab, total); BytesRead += n;
                for (int i = Math.Max(0, n - 4); i < n; i++) End = End >> 8 | (uint)p[ab + i] << 24;
                return n;
            }
            protected override void Dispose(bool everything) { if (everything) s.Dispose(); base.Dispose(everything); }
            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { throw new NotSupportedException(); } }
            public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
            public override void Flush() { }
            public override long Seek(long o, SeekOrigin w) { throw new NotSupportedException(); }
            public override void SetLength(long l) { throw new NotSupportedException(); }
            public override void Write(byte[] p, int ab, int total) { throw new NotSupportedException(); }
        }

        // "state" receives the bytes loaded. Cancelling ends with OperationCanceledException.
        internal static void Load(Source q, string file, Action<string> row, Action<long> state = null, CancellationToken halted = default(CancellationToken))
        {
            HttpWebRequest running = null;
            using (halted.Register(() => { var a = running; if (a != null) a.Abort(); }))
                try { Load(q, file, row, state, a => { running = a; halted.ThrowIfCancellationRequested(); }); }
                catch (Exception) { halted.ThrowIfCancellationRequested(); throw; } // Cancelling shows up as a network error.
        }
        static void Load(Source q, string file, Action<string> row, Action<long> state, Action<HttpWebRequest> placed)
        {
            using (var r = Open(q, placed))
                try
                {
                    // Some servers always pack the file, even unasked. ContentLength is then the packed size.
                    var packed = Regex.IsMatch(r.ContentEncoding ?? "", @"^\s*(x-)?gzip\s*$", RegexOptions.IgnoreCase);
                    using (var network = new Counter(r.GetResponseStream())) using (var input = packed ? new GZipStream(network, CompressionMode.Decompress) : (Stream)network) using (var off = File.Create(file))
                    {
                        var p = new byte[81920]; int n; long present = 0, shown = -1;
                        while ((n = input.Read(p, 0, p.Length)) > 0)
                        {
                            present += n; if (present > Limit) throw TooLarge(q);
                            off.Write(p, 0, n); if (r.ContentLength <= 0 || network.BytesRead * 100 / r.ContentLength == shown) continue;
                            shown = network.BytesRead * 100 / r.ContentLength; if (state != null) state(network.BytesRead);
                            row(packed ? Localization.T("Downloading, " + shown + "%", "Wird geladen, " + shown + " %") : Localization.T("Downloading, " + shown + "% of ", "Wird geladen, " + shown + " % von ") + MainWindow.Size(r.ContentLength));
                        }
                        if (packed)
                        {
                            // GZipStream does not report a missing end. The last four bytes state the unpacked size.
                            while (network.Read(p, 0, p.Length) > 0) if (network.BytesRead > Limit) throw TooLarge(q);
                            if (network.BytesRead < 18 || network.End != (uint)present) throw Incomplete();
                        }
                    }
                }
                catch (InvalidDataException) { throw Incomplete(); }
                catch (WebException x) { throw Unreachable(q, x); }
                catch (IOException x) { throw Unreachable(q, x); }
        }

        // The returned handle locks the file against being swapped until the installer is done.
        internal static FileStream Check(Source q, string file)
        {
            var f = q.sha256 != null ? GitHub.Check(new GitHub.Asset { digest = "sha256:" + q.sha256 }, file, FileShare.Read) : new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
            try
            {
                var company = Signature.Company(file);
                if (company != q.company) throw new UserError("The file is signed by “" + company + "” instead of “" + q.company + "”. Nothing was started.", "Die Datei ist von „" + company + "“ signiert statt von „" + q.company + "“. Es wurde nichts gestartet.");
                return f;
            }
            catch (Exception) { f.Dispose(); throw; }
        }

        public static void Install(string id, Action<string> row)
        {
            var q = Sources[id];
            GitHub.InFolder(file =>
            {
                row(Localization.T("Downloading from " + q.vendor + " …", "Wird bei " + q.vendor + " geladen …"));
                Load(q, file, row);
                row(Localization.T("Checking the file …", "Die Datei wird geprüft …"));
                using (Check(q, file))
                {
                    Log.Write(id + " " + q.version + " " + q.sha256);
                    GitHub.Start(file, row);
                }
            });
        }
    }

    // Programs that are called something else under "Uninstall" than in the list, or that WinGet mixes up.
    public static class Detection
    {
        static Func<ArpEntry, bool> Rule(string name, string vendor)
        {
            return e => Regex.IsMatch(e.Name, name, RegexOptions.IgnoreCase) && (e.Vendor ?? "").StartsWith(vendor, StringComparison.OrdinalIgnoreCase);
        }
        static bool ViaOverwolf(ArpEntry e) { return Regex.IsMatch(e.Arp ?? "", @"\\Overwolf_[^\\]*$", RegexOptions.IgnoreCase); }
        const string AirDeck = @"github:Hxze420/AirDeck#^AirDeck-Setup\.exe$";
        internal static readonly Dictionary<string, Func<ArpEntry, bool>> Rules = new Dictionary<string, Func<ArpEntry, bool>>
        {
            { "TeamSpeakSystems.TeamSpeakClient", Rule(@"^TeamSpeak 3\b", "TeamSpeak") },
            { "XPDCJ80KGNRVSS", e => Rule(@"^TeamSpeak( 6\b.*)?$", "TeamSpeak")(e) && (e.Version ?? "").StartsWith("6.") },
            { "direkt:nvidia-app", Rule(@"^NVIDIA App( \d[\d.]*)?$", "NVIDIA") }, // not "NVIDIA App driver settings"
            { "direkt:amd-software", Rule(@"^AMD Software$", "Advanced Micro Devices") },
            { "direkt:roblox", Rule(@"^Roblox( Player\b.*)?$", "Roblox") }, // not "Roblox Studio"
            // Single Overwolf apps have the key "Overwolf_…". CurseForge is a separate program by the same vendor.
            { "direkt:overwolf", e => Rule(@"^Overwolf$", "Overwolf")(e) && !ViaOverwolf(e) },
            { "direkt:opgg", e => Rule(@"^OP\.GG( \d[\d.]*)?$", "OP.GG")(e) && !ViaOverwolf(e) },
            { AirDeck, e => GitHubUpdates.Belongs(e, new[] { AirDeck, "AirDeck" }) == true } // There are several programs with this name.
        };
        // For these programs only the entry in Windows counts, no matter what WinGet thinks.
        public static void Correct(ISet<string> installed, IEnumerable<ArpEntry> all)
        {
            var l = all.ToList();
            foreach (var r in Rules) if (l.Any(r.Value)) installed.Add(r.Key); else installed.Remove(r.Key);
        }
    }

    // Checks the Authenticode signature of a file with Windows itself.
    public static class Signature
    {
        internal static bool Revocation = true; // Tests switch the online query off.

        // Name of the organization that signed. Without a valid signature there is a message.
        public static string Company(string file)
        {
            var i = new TrustFileInfo { Size = (uint)Marshal.SizeOf(typeof(TrustFileInfo)), FullPath = file }; var pointer = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(TrustFileInfo)));
            Marshal.StructureToPtr(i, pointer, false);
            // No window (2), one file (1), keep the result (1). With revocation: whole chain without the root certificate (0x80), otherwise only what is already on the PC (0x1000).
            var d = new TrustData { Size = (uint)Marshal.SizeOf(typeof(TrustData)), UserInterface = 2, Revocation = Revocation ? 1u : 0u, Kind = 1, FilePath = pointer, Step = 1, Switches = Revocation ? 0x80u : 0x1000u };
            var action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"); var noOne = new IntPtr(-1);
            try
            {
                var code = WinVerifyTrust(noOne, ref action, ref d);
                if (code != 0) throw new UserError("The digital signature is missing or not valid (code 0x" + code.ToString("X8") + "). Nothing was started.", "Die digitale Signatur fehlt oder ist nicht gültig (Code 0x" + code.ToString("X8") + "). Es wurde nichts gestartet.");
                // The name comes from exactly the certificate that Windows has just checked.
                var signer = WTHelperGetProvSignerFromChain(WTHelperProvDataFromStateData(d.Status), 0, false, 0);
                var z = signer == IntPtr.Zero ? IntPtr.Zero : WTHelperGetProvCertFromChain(signer, 0);
                var name = new StringBuilder(512);
                if (z != IntPtr.Zero) CertGetNameStringW(Marshal.ReadIntPtr(z, IntPtr.Size), 3, 0, "2.5.4.10", name, name.Capacity); // field "O"
                return name.ToString();
            }
            finally
            {
                d.Step = 2; WinVerifyTrust(noOne, ref action, ref d);
                Marshal.DestroyStructure(pointer, typeof(TrustFileInfo)); Marshal.FreeHGlobal(pointer);
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct TrustFileInfo { public uint Size; [MarshalAs(UnmanagedType.LPWStr)] public string FullPath; public IntPtr Access, Subject; }
        [StructLayout(LayoutKind.Sequential)]
        struct TrustData { public uint Size; public IntPtr Rule, Sip; public uint UserInterface, Revocation, Kind; public IntPtr FilePath; public uint Step; public IntPtr Status, Url; public uint Switches, Context; public IntPtr Settings; }
        [DllImport("wintrust.dll")] static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);
        [DllImport("wintrust.dll")] static extern IntPtr WTHelperProvDataFromStateData(IntPtr status);
        [DllImport("wintrust.dll")] static extern IntPtr WTHelperGetProvSignerFromChain(IntPtr data, uint number, [MarshalAs(UnmanagedType.Bool)] bool counter, uint counterNumber);
        [DllImport("wintrust.dll")] static extern IntPtr WTHelperGetProvCertFromChain(IntPtr signer, uint number);
        [DllImport("crypt32.dll", CharSet = CharSet.Unicode)] static extern int CertGetNameStringW(IntPtr certificate, uint kind, uint switches, [MarshalAs(UnmanagedType.LPStr)] string field, StringBuilder name, int length);
    }
}
