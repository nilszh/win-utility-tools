// Windows ISO: read the original, write the answer file, create a new ISO. The original is only read and never mounted, the Windows image inside stays unchanged.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Win32.SafeHandles;

namespace WinUtilityTools
{
    // A file in the ISO. Parts: start and length of the pieces in which it is stored there.
    public class IsoFile { public string FullPath; public long Size; public List<long[]> Parts = new List<long[]>(); public FileStream From; } // From: a file other than the ISO itself
    public class IsoStart { public int Platform; public long Location; } // 0 = BIOS, 239 = UEFI

    // What a new ISO is made from: an existing ISO (IsoReader) or the setup medium from an ESD (WimMedium in IsoDownload.cs).
    public abstract class Medium : IDisposable
    {
        protected FileStream f;
        public readonly Dictionary<string, IsoFile> Files = new Dictionary<string, IsoFile>(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> Folder = new List<string>(); // each one comes after the one it lies in
        public string Name = "";
        public virtual void Dispose() { f.Dispose(); }

        protected static uint U32(byte[] b, int i) { return BitConverter.ToUInt32(b, i); }
        protected static int U16(byte[] b, int i) { return BitConverter.ToUInt16(b, i); }
        protected static void Demand(bool w) { if (!w) throw new InvalidDataException(); }
        public byte[] Read(long location, int length)
        {
            var b = new byte[length]; int n = 0; Demand(location >= 0); f.Position = location;
            while (n < length) { var k = f.Read(b, n, length - n); if (k == 0) throw new EndOfStreamException(); n += k; }
            return b;
        }
        public byte[] Read(IsoFile d) { Demand(d.Size <= 1 << 26); using (var s = new IsoStream(this, d)) { var b = new byte[d.Size]; int n = 0, k; while (n < b.Length && (k = s.Read(b, n, b.Length - n)) > 0) n += k; Demand(n == b.Length); return b; } }
        internal int Partial(IsoFile d, long place, byte[] b, int i, int n)
        {
            var off = d.From ?? f; foreach (var t in d.Parts) { if (place < t[1]) { off.Position = t[0] + place; return off.Read(b, i, (int)Math.Min(n, t[1] - place)); } place -= t[1]; }
            return 0;
        }
    }

    // Reads the UDF file system (ECMA-167) directly from the file, the way Microsoft and IMAPI write it.
    public sealed class IsoReader : Medium
    {
        const int Block = 2048;
        long begin; // start of the partition

        public IsoReader(string path)
        {
            f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);
            try { ReadLayout(); }
            catch (Exception x)
            {
                f.Dispose(); if (!(x is InvalidDataException || x is EndOfStreamException || x is ArgumentException || x is OverflowException || x is IndexOutOfRangeException)) throw;
                Log.Write("ISO: " + x); throw new UserError("This file is not a readable Windows ISO, or it is damaged.", "Diese Datei ist keine lesbare Windows-ISO oder sie ist beschädigt.");
            }
        }
        byte[] Entry(long number, params int[] kinds) { var b = Read(begin + number * Block, Block); Demand(kinds.Contains(U16(b, 0))); return b; }

        void ReadLayout()
        {
            var a = Read(256L * Block, Block); Demand(U16(a, 0) == 2);
            long from = U32(a, 20), parts = U32(a, 16) / Block; byte[] band = null; Demand(parts <= 1024);
            for (long i = 0; i < parts; i++)
            {
                var b = Read((from + i) * Block, Block); var kind = U16(b, 0);
                if (kind == 5) begin = (long)U32(b, 188) * Block; else if (kind == 6) band = b; else if (kind == 8) break;
            }
            // Only one simple partition. The additions from UDF 1.50 on do not occur in Windows ISOs.
            Demand(begin > 0 && band != null && U32(band, 212) == Block && U32(band, 268) == 1 && band[440] == 1);
            Name = Text(band, 84, Math.Min((int)band[84 + 127], 127));
            ReadFolder(U32(Entry(U32(band, 252), 256), 404), "", new HashSet<long>());
        }

        static string Text(byte[] b, int i, int n) { if (n < 2) return ""; Demand(b[i] == 8 || b[i] == 16); return b[i] == 8 ? Encoding.GetEncoding(28591).GetString(b, i + 1, n - 1) : Encoding.BigEndianUnicode.GetString(b, i + 1, n - 1); }

        void ReadFolder(long number, string path, HashSet<long> seen)
        {
            Demand(seen.Add(number) && seen.Count < 50000 && path.Length < 1000);
            bool folder; var b = Read(ReadFile(number, path, out folder)); Demand(folder);
            for (int i = 0; i + 38 <= b.Length;)
            {
                Demand(U16(b, i) == 257); int kind = b[i + 18], n = b[i + 19], extra = U16(b, i + 36);
                if ((kind & 12) == 0) // neither deleted nor the link upwards
                {
                    var name = Text(b, i + 38 + extra, n); Demand(name != "" && name != "." && name != ".." && name.IndexOfAny(new[] { '\\', '/', '\0' }) < 0); var full = path == "" ? name : path + "\\" + name;
                    if ((kind & 2) != 0) { Folder.Add(full); ReadFolder(U32(b, i + 24), full, seen); }
                    else { var d = ReadFile(U32(b, i + 24), full, out folder); Demand(!folder && Files.Count < 200000 && !Files.ContainsKey(full)); Files.Add(full, d); }
                }
                i += (38 + extra + n + 3) & ~3;
            }
        }

        IsoFile ReadFile(long number, string path, out bool folder)
        {
            var b = Entry(number, 261, 266); int header = U16(b, 0) == 261 ? 176 : 216, kind = b[34] & 7; folder = b[27] == 4;
            var d = new IsoFile { FullPath = path, Size = checked((long)BitConverter.ToUInt64(b, 56)) };
            long i = header + (long)U32(b, header - 8), end = i + U32(b, header - 4), remainder = d.Size; Demand(i <= Block && end <= Block && (kind == 0 || kind == 1 || kind == 3));
            if (kind == 3) { Demand(end - i >= remainder); d.Parts.Add(new[] { begin + number * Block + i, remainder }); return d; }
            for (int rounds = 0, step = kind == 0 ? 8 : 16; i + step <= end && remainder > 0; i += step)
            {
                var n = U32(b, (int)i); long length = n & 0x3FFFFFFF, location = begin + (long)U32(b, (int)i + 4) * Block; if (length == 0) break;
                if (n >> 30 == 3) { Demand(++rounds < 10000); b = Read(location, Block); Demand(U16(b, 0) == 258); i = 24 - step; end = 24 + (long)U32(b, 20); Demand(end <= Block); continue; } // the list continues in another block
                Demand(n >> 30 == 0); length = Math.Min(length, remainder); Demand(location + length <= f.Length); d.Parts.Add(new[] { location, length }); remainder -= length;
            }
            Demand(remainder == 0); return d;
        }

        // Boot entries according to "El Torito", only those without an emulated floppy. Windows needs them this way.
        public List<IsoStart> Boots()
        {
            var l = new List<IsoStart>(); var b = Read(17L * Block, Block); if (b[0] != 0 || Encoding.ASCII.GetString(b, 1, 29) != "CD001\u0001EL TORITO SPECIFICATION") return l;
            b = Read((long)U32(b, 71) * Block, Block); if (b[0] != 1 || U16(b, 30) != 0xAA55) return l;
            Action<int, int> add = (i, p) => { if (b[i] == 0x88 && (b[i + 1] & 15) == 0) l.Add(new IsoStart { Platform = p, Location = (long)U32(b, i + 8) * Block }); };
            add(32, b[1]);
            for (int i = 64; i + 32 <= Block && (b[i] == 0x90 || b[i] == 0x91);) { int p = b[i + 1], n = U16(b, i + 2), last = b[i]; for (i += 32; n > 0 && i + 32 <= Block; n--, i += 32) add(i, p); if (last == 0x91) break; }
            return l;
        }
    }

    // A file in the ISO as a data stream, for reading and for the Windows interface IMAPI.
    sealed class IsoStream : Stream, IStream
    {
        readonly Medium l; readonly IsoFile d; long position;
        public IsoStream(Medium l, IsoFile d) { this.l = l; this.d = d; }
        public override bool CanRead { get { return true; } }
        public override bool CanSeek { get { return true; } }
        public override bool CanWrite { get { return false; } }
        public override long Length { get { return d.Size; } }
        public override long Position { get { return position; } set { if (value < 0) throw new IOException(); position = value; } }
        public override int Read(byte[] b, int i, int n) { lock (l) { var k = n == 0 ? 0 : l.Partial(d, position, b, i, n); position += k; return k; } }
        public override long Seek(long w, SeekOrigin from) { return Position = from == SeekOrigin.Begin ? w : from == SeekOrigin.Current ? position + w : d.Size + w; }
        public override void Flush() { }
        public override void SetLength(long w) { throw new NotSupportedException(); }
        public override void Write(byte[] b, int i, int n) { throw new NotSupportedException(); }

        void IStream.Read(byte[] b, int n, IntPtr bytesRead) { int s = 0, k; while (s < n && (k = Read(b, s, n - s)) > 0) s += k; if (bytesRead != IntPtr.Zero) Marshal.WriteInt32(bytesRead, s); }
        void IStream.Seek(long w, int from, IntPtr fresh) { var p = Seek(w, (SeekOrigin)from); if (fresh != IntPtr.Zero) Marshal.WriteInt64(fresh, p); }
        void IStream.Stat(out System.Runtime.InteropServices.ComTypes.STATSTG s, int kind) { s = new System.Runtime.InteropServices.ComTypes.STATSTG { type = 2, cbSize = d.Size }; }
        void IStream.Clone(out IStream s) { s = new IsoStream(l, d) { position = position }; }
        void IStream.Commit(int kind) { }
        void IStream.CopyTo(IStream s, long n, IntPtr a, IntPtr b) { throw new NotSupportedException(); }
        void IStream.LockRegion(long a, long n, int kind) { throw new NotSupportedException(); }
        void IStream.UnlockRegion(long a, long n, int kind) { throw new NotSupportedException(); }
        void IStream.Revert() { throw new NotSupportedException(); }
        void IStream.SetSize(long n) { throw new NotSupportedException(); }
        void IStream.Write(byte[] b, int n, IntPtr k) { throw new NotSupportedException(); }
    }

    public class IsoInfo { public string FullPath, Architecture; public long Size; public string[] Editions; }
    public class IsoOptions { public string[] Apps = new string[0]; public Tweak[] Tweaks = new Tweak[0]; public bool Drivers;
        // Windows setup. "Account" is the name of the local account or null.
        public string Package; // Script with the programs for the first sign-in, see Package.cs. null = none
        public string Account; public bool WithoutInternet, Privacy, WithoutEncryption, WithoutCheck;
        public bool SetupPass { get { return Account != null || WithoutInternet || Privacy || WithoutEncryption || WithoutCheck; } }
        public bool Answer { get { return Apps.Length + Tweaks.Length > 0 || SetupPass || Package != null; } }
    }

    public static class WindowsIso
    {
        public const string Answer = "Autounattend.xml", DriverFolder = "$WinPEDriver$";
        const string BiosStart = @"boot\etfsboot.com", UefiStart = @"efi\microsoft\boot\efisys.bin";
        const long Reserve = 64L << 20; // for the file system's own data
        public static string Page { get { return Localization.T("https://www.microsoft.com/en-us/software-download/windows11", "https://www.microsoft.com/de-de/software-download/windows11"); } }

        // ---------- Check ----------
        public static IsoInfo Check(string path) { using (var l = new IsoReader(path)) return Check(l, path); }
        static IsoFile MainImage(Medium l) { IsoFile d; if (!l.Files.TryGetValue(@"sources\install.wim", out d)) l.Files.TryGetValue(@"sources\install.esd", out d); return d; }
        // Is everything there for the PC to boot from it and for Windows Setup to run?
        internal static bool Complete(Medium l, bool arm)
        {
            return MainImage(l) != null && l.Files.ContainsKey(@"sources\boot.wim") && l.Files.ContainsKey("setup.exe") && l.Files.ContainsKey(UefiStart) && (arm ? l.Files.ContainsKey(@"efi\boot\bootaa64.efi") : l.Files.ContainsKey(@"efi\boot\bootx64.efi") && l.Files.ContainsKey(BiosStart));
        }
        static IsoInfo Check(IsoReader l, string path)
        {
            var image = MainImage(l);
            var arm = l.Files.ContainsKey(@"efi\boot\bootaa64.efi");
            if (!Complete(l, arm))
                throw new UserError("This is not a Windows 11 installation ISO. Files that belong to it are missing.", "Das ist keine Installations-ISO von Windows 11. Es fehlen Dateien, die dazugehören.");
            // Foreign answer files could wipe disks, for example. So only unchanged ISOs.
            if (l.Files.Keys.Concat(l.Folder).Any(p => Regex.IsMatch(p, @"^((sources\\)?(auto)?unattend\.xml|\$WinPEDriver\$|(sources\\)?\$OEM\$)$", RegexOptions.IgnoreCase)))
                throw new UserError("This ISO has already been customized. Please choose the original ISO from Microsoft.", "Diese ISO ist schon angepasst. Bitte wähle die Original-ISO von Microsoft.");
            var images = Images(l, image); Func<XElement, string, string> value = (x, n) => { foreach (var t in n.Split('/')) x = x == null ? null : x.Element(t); return x == null ? "" : x.Value; };
            int build; if (images.Count == 0 || !images.All(b => value(b, "WINDOWS/PRODUCTTYPE") == "WinNT" && value(b, "WINDOWS/ARCH") == (arm ? "12" : "9") && int.TryParse(value(b, "WINDOWS/VERSION/BUILD"), out build) && build >= 22000))
                throw new UserError("This ISO contains Windows, but not Windows 11.", "Diese ISO enthält Windows, aber nicht Windows 11.");
            return new IsoInfo { FullPath = path, Size = new FileInfo(path).Length, Architecture = arm ? "arm64" : "amd64", Editions = images.Select(b => new[] { "DISPLAYNAME", "NAME", "WINDOWS/EDITIONID" }.Select(n => value(b, n)).FirstOrDefault(n => n != "") ?? "?").Distinct().ToArray() };
        }

        // Header of a Windows image (WIM or ESD). It says where the description of the editions is.
        static List<XElement> Images(IsoReader l, IsoFile d) { using (var s = new IsoStream(l, d)) return Images(s); }
        internal static List<XElement> Images(Stream s)
        {
            var corrupt = new UserError("The Windows image in this ISO can't be read.", "Das Windows-Abbild in dieser ISO ist nicht lesbar.");
            try
            {
                var k = new byte[208]; s.Position = 0; if (s.Read(k, 0, 208) != 208 || Encoding.ASCII.GetString(k, 0, 8) != "MSWIM\0\0\0") throw corrupt;
                long n = BitConverter.ToInt64(k, 72) & 0xFFFFFFFFFFFFFF, location = BitConverter.ToInt64(k, 80); if (n < 2 || n > 1 << 24 || location < 208 || location + n > s.Length) throw corrupt;
                var b = new byte[n]; s.Position = location; int i = 0, m; while (i < n && (m = s.Read(b, i, (int)n - i)) > 0) i += m;
                using (var r = XmlReader.Create(new StringReader(Encoding.Unicode.GetString(b).TrimStart('\uFEFF').TrimEnd('\0')))) return XDocument.Load(r).Root.Elements("IMAGE").ToList();
            }
            catch (XmlException) { throw corrupt; }
        }

        // ---------- Answer file ----------
        // Windows Setup asks for disk, edition, key and license itself as always. Account, privacy questions and hardware check are only skipped if that was chosen.
        // Blocked names: built-in accounts and groups in English, German and some other languages, plus folders that already exist under C:\Users.
        static readonly HashSet<string> Taken = new HashSet<string>(("NONE|Administrator|Administrateur|Administrador|Amministratore|Guest|Gast|Invité|Invitado|Ospite|DefaultAccount|WDAGUtilityAccount|defaultuser0|SYSTEM|LOCAL SERVICE|LocalService|NETWORK SERVICE|NetworkService|Lokaler Dienst|Netzwerkdienst|" +
            "Administrators|Administratoren|Users|Benutzer|Guests|G\u00e4ste|Power Users|Hauptbenutzer|Backup Operators|Replicator|IIS_IUSRS|Everyone|Jeder|INTERACTIVE|NETWORK|SERVICE|BATCH|Public|Default|Default User|All Users").Split('|'), StringComparer.OrdinalIgnoreCase);
        // Rules for the account name from Microsoft's documentation (LocalAccount Name, NetUserAdd, file names). null = allowed.
        public static string AccountError(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return Localization.T("Enter a name for the account.", "Gib einen Namen für das Konto ein.");
            if (s != s.Trim()) return Localization.T("The name can't start or end with a space.", "Der Name darf nicht mit einem Leerzeichen beginnen oder enden.");
            if (s.Length > 20) return Localization.T("The name is too long. Windows allows up to 20 characters.", "Der Name ist zu lang. Windows erlaubt höchstens 20 Zeichen.");
            if (s.IndexOfAny("\"/\\[]:;|=,+*?<>@%".ToCharArray()) >= 0) return Localization.T("These characters aren't allowed: ", "Diese Zeichen sind nicht erlaubt: ") + "\" / \\ [ ] : ; | = , + * ? < > @ %";
            if (s.Any(c => char.IsSurrogate(c) || char.IsControl(c) || c != ' ' && char.IsWhiteSpace(c) || new[] { UnicodeCategory.Format, UnicodeCategory.PrivateUse, UnicodeCategory.OtherNotAssigned, UnicodeCategory.LineSeparator, UnicodeCategory.ParagraphSeparator }.Contains(char.GetUnicodeCategory(c)))) return Localization.T("The name can't contain emoji or invisible characters.", "Der Name darf keine Emojis und keine unsichtbaren Zeichen enthalten.");
            if (s.EndsWith(".")) return Localization.T("The name can't end with a period.", "Der Name darf nicht mit einem Punkt enden.");
            if (Taken.Contains(s) || Regex.IsMatch(s, @"^(CON|PRN|AUX|NUL|(COM|LPT)[0-9¹²³])\s*(\..*)?$", RegexOptions.IgnoreCase)) return Localization.T("Windows uses this name itself. Please choose a different one.", "Diesen Namen verwendet Windows selbst. Bitte wähle einen anderen.");
            return null;
        }
        // What Setup checks before the installation. Microsoft does not describe these values.
        static readonly string[] Checks = { "BypassTPMCheck", "BypassSecureBootCheck", "BypassCPUCheck", "BypassRAMCheck", "BypassStorageCheck" };
        // Personal answers to the privacy questions, with the same values as the tweaks. ProtectYourPC settles the rest.
        static readonly string[] Answers = { "werbeid", "angepasst", "eingabedaten" };
        static readonly XNamespace N = "urn:schemas-microsoft-com:unattend", Wcm = "http://schemas.microsoft.com/WMIConfig/2002/State";
        const int MaxSystem = 259, MaxSignIn = 1024; // limits from Microsoft's documentation

        public static string AnswerFile(IsoOptions w, string architecture)
        {
            var system = AppCommands(w.Apps); var logon = new List<string>(); var personal = new List<string>();
            var before = w.WithoutCheck ? Checks.Select(p => RegCommand(Number(@"HKLM\SYSTEM\Setup\LabConfig", p))).ToList() : new List<string>();
            if (w.WithoutInternet) system.Add(RegCommand(Number(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\OOBE", "BypassNRO")));
            if (w.WithoutEncryption) system.Add(RegCommand(Number(@"HKLM\SYSTEM\CurrentControlSet\Control\BitLocker", "PreventDeviceEncryption")));
            if (w.Privacy)
            {
                system.Add(RegCommand(Number(@"HKLM\SOFTWARE\Policies\Microsoft\Windows\OOBE", "DisablePrivacyExperience")));
                personal.AddRange(Json.Load<Dictionary<string, Tweak[]>>("tweaks.json").Values.SelectMany(t => t).Where(t => Answers.Contains(t.id)).SelectMany(t => t.reg).Select(x => RegCommand(RegEntry.Read(x))));
            }
            if (w.Account != null)
            {
                if (AccountError(w.Account) != null) throw new ArgumentException(AccountError(w.Account)); // without the name, because messages can end up in the log
                // First, so that the password is demanded even if a later command hangs. It changes nothing for the current sign-in.
                // Without the first command the new password would expire after 42 days.
                logon.Add("net.exe accounts /maxpwage:unlimited"); logon.Add("net.exe user \"" + w.Account + "\" /logonpasswordchg:yes");
            }
            foreach (var t in w.Tweaks)
            {
                foreach (var e in (t.reg ?? new string[0]).Select(RegEntry.Read)) (e.FullPath.StartsWith("HKCU\\") ? personal : system).Add(RegCommand(e));
                foreach (var d in (t.services ?? new string[0]).Select(x => x.Split('|'))) system.Add("sc.exe " + ServiceControl.Arguments(d[0], d[1]));
                if (t.command != null) logon.Add("powershell.exe -NoProfile -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(Localization.Set(t.command))));
            }
            // Combined, so that the first sign-in does not open a separate window for every value.
            logon.AddRange(Combine(personal.Distinct(), x => "cmd.exe /c \"" + string.Join(" & ", x) + "\"", MaxSignIn));
            system = system.Distinct().ToList(); // An option and a tweak can set the same thing.
            // At the very end: the setup should not wait for programs, and every piece has to stay in its place.
            if (w.Package != null) { system.AddRange(Package.Storage(w.Package)); logon.Add(Package.Start); }
            if (system.Count > 500) throw new InvalidOperationException("Autounattend.xml"); // Windows does not allow more
            if (before.Concat(system).Any(b => b.Length > MaxSystem) || logon.Any(b => b.Length > MaxSignIn)) throw new InvalidOperationException("Autounattend.xml");

            Func<string, string, object, XElement> part = (section, name, x) => new XElement(N + "settings", new XAttribute("pass", section), new XElement(N + "component", new XAttribute("name", name), new XAttribute("processorArchitecture", architecture),
                new XAttribute("publicKeyToken", "31bf3856ad364e35"), new XAttribute("language", "neutral"), new XAttribute("versionScope", "nonSxS"), x));
            Func<string, string, List<string>, IEnumerable<XElement>> list = (kind, field, l) => l.Select((b, i) => new XElement(N + kind, new XAttribute(Wcm + "action", "add"), new XElement(N + "Order", i + 1), new XElement(N + field, b)));
            var everything = new XElement(N + "unattend", new XAttribute(XNamespace.Xmlns + "wcm", Wcm.NamespaceName),
                // The default value of Windows. Setup only accepts an answer file if there is already something in it for the first pass.
                part("windowsPE", "Microsoft-Windows-Setup", new object[] { before.Count == 0 ? null : new XElement(N + "RunSynchronous", list("RunSynchronousCommand", "Path", before)), new XElement(N + "UseConfigurationSet", "false") }));
            if (system.Count > 0) everything.Add(part("specialize", "Microsoft-Windows-Deployment", new XElement(N + "RunSynchronous", list("RunSynchronousCommand", "Path", system))));
            var oobe = new List<XElement>(); if (w.Account != null) oobe.Add(new XElement(N + "HideOnlineAccountScreens", "true")); if (w.Privacy) oobe.Add(new XElement(N + "ProtectYourPC", 3));
            var shell = new List<XElement>(); if (oobe.Count > 0) shell.Add(new XElement(N + "OOBE", oobe));
            // Empty password. Windows translates the English group name itself.
            if (w.Account != null) shell.Add(new XElement(N + "UserAccounts", new XElement(N + "LocalAccounts", new XElement(N + "LocalAccount", new XAttribute(Wcm + "action", "add"),
                new XElement(N + "Password", new XElement(N + "Value", ""), new XElement(N + "PlainText", "true")), new XElement(N + "Group", "Administrators"), new XElement(N + "Name", w.Account)))));
            if (logon.Count > 0) shell.Add(new XElement(N + "FirstLogonCommands", list("SynchronousCommand", "CommandLine", logon)));
            if (shell.Count > 0) everything.Add(part("oobeSystem", "Microsoft-Windows-Shell-Setup", shell));
            return "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n" + everything;
        }

        static RegEntry Number(string path, string name) { return new RegEntry { FullPath = path, Name = name, Value = "1" }; }
        static List<string> AppCommands(string[] apps)
        {
            foreach (var a in apps) if (!Winget.Valid(a)) throw new ArgumentException(Localization.T("Invalid app name: ", "Ungültiger App-Name: ") + a);
            return Combine(apps, x => "powershell.exe -NoProfile -EP Bypass -C \"Get-AppxProvisionedPackage -Online|?{$_.DisplayName -in " + string.Join(",", x.Select(a => "'" + a + "'")) + "}|Remove-AppxProvisionedPackage -Online;exit 0\"", MaxSystem);
        }
        // Spreads the parts over as few commands as the maximum length allows.
        static List<string> Combine(IEnumerable<string> parts, Func<List<string>, string> command, int max)
        {
            var l = new List<string>(); var x = new List<string>();
            foreach (var t in parts) { x.Add(t); if (x.Count > 1 && command(x).Length > max) { x.RemoveAt(x.Count - 1); l.Add(command(x)); x = new List<string> { t }; } }
            if (x.Count > 0) l.Add(command(x)); return l;
        }
        internal static string RegCommand(RegEntry e)
        {
            // These characters would have a meaning of their own in a command line. The lists do not contain them.
            if ((e.FullPath + e.Name + e.Value).IndexOfAny("\"%&|<>^\r\n".ToCharArray()) >= 0 || e.Value.EndsWith("\\")) throw new FormatException(e.FullPath);
            return "reg.exe add \"" + e.FullPath + "\" " + (e.Name == "" ? "/ve" : "/v \"" + e.Name + "\"") + " /t " + (e.Text ? "REG_SZ" : "REG_DWORD") + " /d \"" + e.Value + "\" /f";
        }

        // ---------- Create ----------
        // Tests put something else in here.
        internal static Func<string, long> Free = folder => { ulong free, b, c; if (!GetDiskFreeSpaceEx(folder, out free, out b, out c)) throw new System.ComponentModel.Win32Exception(); return (long)Math.Min(free, long.MaxValue); };
        internal static Action<string, Func<bool>> ExportDrivers = (folder, halted) =>
        {
            var r = Runner.Start(Runner.System32("pnputil.exe"), "/export-driver * \"" + folder + "\"", null, halted);
            if (halted()) throw new OperationCanceledException();
            if (r.Code != 0) { Log.Write(r.Text); throw new UserError("The drivers could not be exported (code " + r.Code + ").", "Die Treiber ließen sich nicht exportieren (Code " + r.Code + ")."); }
        };
        internal static string ThisPc { get { return (RegistryAccess.Read(@"HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Environment", "PROCESSOR_ARCHITECTURE") as string ?? "").ToLowerInvariant(); } }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool GetDiskFreeSpaceEx(string folder, out ulong free, out ulong everything, out ulong approvalAll);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] internal static extern bool MoveFileEx(string from, string afterwards, int kind);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetFileInformationByHandle(SafeFileHandle h, [Out] uint[] info);

        // Recognizes the same file through another path too, for example through a link in the file system or another drive letter.
        public static bool Same(string a, string b)
        {
            if (string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase)) return true;
            if (!File.Exists(a) || !File.Exists(b)) return false;
            Func<string, string> identifier = p => { using (var f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { var i = new uint[13]; if (!GetFileInformationByHandle(f.SafeFileHandle, i)) throw new System.ComponentModel.Win32Exception(); return i[7] + "|" + i[11] + "|" + i[12]; } };
            return identifier(a) == identifier(b);
        }
        internal static UserError TooLarge() { return new UserError("The file is too large for this drive (FAT32). Please choose a drive with NTFS or exFAT.", "Die Datei ist zu groß für dieses Laufwerk (FAT32). Bitte wähle ein Laufwerk mit NTFS oder exFAT."); }
        internal static Func<string, bool> IsFat = folder => { try { return new DriveInfo(folder).DriveFormat.StartsWith("FAT"); } catch (ArgumentException) { return false; } }; // Network folders have no drive letter. Tests put something else in here.
        internal static void CheckSpace(string folder, long needs, bool large = false)
        {
            if ((large || needs >= 1L << 32) && IsFat(folder)) throw TooLarge();
            var free = Free(folder); if (free >= needs) return;
            throw new UserError("There is not enough free space. Needed: " + MainWindow.Size(needs) + ", free: " + MainWindow.Size(free) + ".", "Der freie Speicherplatz reicht nicht. Nötig: " + MainWindow.Size(needs) + ", frei: " + MainWindow.Size(free) + ".");
        }

        // Writes to a separate file next to it first. It only gets the right name once it has been checked.
        public static void Create(string source, string target, bool replace, IsoOptions w, Action<string> row, Action<double> share, Func<bool> halted)
        {
            if (Same(source, target)) throw new UserError("The new ISO can't replace the original. Please choose a different name.", "Die neue ISO darf das Original nicht ersetzen. Bitte wähle einen anderen Namen.");
            target = Path.GetFullPath(target); var besideIt = Path.GetDirectoryName(target); Action next = () => { if (halted()) throw new OperationCanceledException(); };
            var identifier = Guid.NewGuid().ToString("N"); var part = Path.Combine(besideIt, "wut-" + identifier + ".tmp"); var work = AppLocation.NewFolder("wut-iso-" + identifier, 100); var drivers = Path.Combine(work, "t"); var imapi = Path.Combine(work, "i"); var createdItems = false;
            try
            {
                using (var l = new IsoReader(source))
                {
                    var info = Check(l, source); var large = l.Files.Values.Sum(d => d.Size) + Reserve; CheckSpace(besideIt, large);
                    if (w.Drivers)
                    {
                        if (ThisPc != info.Architecture) throw new UserError("The drivers of this PC don't fit this ISO, because it is for a different processor type.", "Die Treiber dieses PCs passen nicht zu dieser ISO, denn sie ist für eine andere Prozessorart.");
                        row(Localization.T("Collecting the drivers of this PC …", "Die Treiber dieses PCs werden gesammelt …")); Directory.CreateDirectory(drivers); ExportDrivers(drivers, halted); next();
                        var files = new DirectoryInfo(drivers).GetFiles("*", SearchOption.AllDirectories);
                        if (!files.Any(d => d.Extension.Equals(".inf", StringComparison.OrdinalIgnoreCase))) throw new UserError("This PC has no additional drivers. Windows brings along all of them.", "Dieser PC hat keine zusätzlichen Treiber. Windows bringt alle selbst mit.");
                        CheckSpace(besideIt, large + files.Sum(d => d.Length + 4096));
                    }
                    next(); row(Localization.T("Writing the new ISO …", "Die neue ISO wird geschrieben …"));
                    var answer = !w.Answer ? null : new UTF8Encoding(false).GetBytes(AnswerFile(w, info.Architecture));
                    using (var off = new FileStream(part, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16)) { createdItems = true; WriteOut(l, info, answer, w.Drivers ? drivers : null, imapi, off, share, next); }
                    next(); row(Localization.T("Checking the new ISO …", "Die neue ISO wird geprüft …")); Compare(l, info, answer, w.Drivers ? drivers : null, part);
                }
                next();
                if (!MoveFileEx(part, target, replace ? 1 : 0)) { var x = new System.ComponentModel.Win32Exception(); throw new UserError("The new ISO could not be saved under this name: " + x.Message, "Die neue ISO ließ sich nicht unter diesem Namen speichern: " + x.Message); }
                createdItems = false;
            }
            catch (IOException x)
            {
                if ((x.HResult & 0xFFFF) == 112) throw new UserError("The drive is full. The unfinished file has been deleted.", "Das Laufwerk ist voll. Die unfertige Datei ist gelöscht.");
                if ((x.HResult & 0xFFFF) == 223) throw TooLarge();
                throw;
            }
            finally
            {
                GC.Collect(); GC.WaitForPendingFinalizers(); // IMAPI only releases the driver files then.
                Tidy(() => { if (createdItems) File.Delete(part); });
                Tidy(() => { if (!Directory.Exists(work)) return; foreach (var d in new DirectoryInfo(work).GetFiles("*", SearchOption.AllDirectories)) d.Attributes = FileAttributes.Normal; Directory.Delete(work, true); });
            }
        }
        // IMAPI and virus scanners sometimes release files only a moment later.
        internal static void Tidy(Action a)
        {
            for (var n = 0; ; n++)
                try { a(); return; }
                catch (Exception x) { if (!(x is IOException || x is UnauthorizedAccessException)) throw; if (n == 5) { Log.Write("ISO: " + x); return; } GC.Collect(); GC.WaitForPendingFinalizers(); System.Threading.Thread.Sleep(40 << n); }
        }

        // A separate folder for every operation: IMAPI always hands out the same file names, two at the same time would disturb each other.
        // On creation it still uses the temp folder for a moment. If another one is there right now (0xC0AAB138), a new attempt helps.
        internal static object NewImage(string own)
        {
            Directory.CreateDirectory(own);
            for (var n = 0; ; n++)
                try { dynamic b = Activator.CreateInstance(Type.GetTypeFromProgID("IMAPI2FS.MsftFileSystemImage", true)); b.WorkingDirectory = own; return b; }
                catch (COMException x) { if (x.ErrorCode != unchecked((int)0xC0AAB138) || n >= 50) throw; System.Threading.Thread.Sleep(20 + n * 7 % 50); }
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void WriteOut(Medium l, IsoInfo info, byte[] answer, string drivers, string own, Stream off, Action<double> share, Action next)
        {
            Func<string, object> fresh = n => Activator.CreateInstance(Type.GetTypeFromProgID("IMAPI2FS." + n, true));
            dynamic image = NewImage(own);
            image.FileSystemsToCreate = 4; image.UDFRevision = 0x102; // Only UDF: ISO 9660 cannot hold files from 4 GB on.
            image.FreeMediaBlocks = 0; image.StageFiles = false; // no upper limit, no intermediate copy
            if (l.Name != "") image.VolumeName = l.Name.Length > 32 ? l.Name.Substring(0, 32) : l.Name;
            // BIOS first, then UEFI, as in the original. ISOs for ARM only boot through UEFI.
            var boots = BootFiles(l, info).Select(d => { dynamic s = fresh("BootOptions"); s.Manufacturer = "Microsoft"; s.PlatformId = d.Key; s.AssignBootImage(new IsoStream(l, d.Value)); s.Emulation = 0; /* only afterwards: at 1.44 MB IMAPI would otherwise switch to floppy */ return (object)s; }).ToArray();
            image.BootImageOptionsArray = boots;
            dynamic root = image.Root;
            foreach (var o in l.Folder) root.AddDirectory(o);
            foreach (var d in l.Files.Values) { next(); root.AddFile(d.FullPath, new IsoStream(l, d)); }
            if (answer != null) { var s = SHCreateMemStream(answer, answer.Length); root.AddFile(Answer, s); }
            if (drivers != null) { root.AddDirectory(DriverFolder); root.Item[DriverFolder].AddTree(drivers, false); }
            next();
            dynamic done = image.CreateResultImage(); var stream = (IStream)done.ImageStream; long everything = (long)done.TotalBlocks * done.BlockSize, present = 0;
            var b = new byte[1 << 20]; var z = Marshal.AllocCoTaskMem(4);
            try
            {
                while (true)
                {
                    next(); stream.Read(b, b.Length, z); var n = Marshal.ReadInt32(z); if (n == 0) break;
                    off.Write(b, 0, n); present += n; share((double)present / everything);
                }
            }
            finally { Marshal.FreeCoTaskMem(z); }
            if (present != everything) throw new InvalidDataException("IMAPI: " + present + " / " + everything);
        }
        [DllImport("shlwapi.dll")] static extern IStream SHCreateMemStream(byte[] b, int n);
        static List<KeyValuePair<int, IsoFile>> BootFiles(Medium l, IsoInfo i)
        {
            var s = new List<KeyValuePair<int, IsoFile>>(); if (i.Architecture == "amd64") s.Add(new KeyValuePair<int, IsoFile>(0, l.Files[BiosStart]));
            s.Add(new KeyValuePair<int, IsoFile>(0xEF, l.Files[UefiStart])); return s;
        }

        // Reads the new ISO again and compares names, sizes, answer file and boot files.
        internal static void Compare(Medium old, IsoInfo info, byte[] answer, string drivers, string file)
        {
            var expected = old.Files.Values.ToDictionary(d => d.FullPath, d => d.Size, StringComparer.OrdinalIgnoreCase); if (answer != null) expected[Answer] = answer.Length;
            if (drivers != null) foreach (var d in new DirectoryInfo(drivers).GetFiles("*", SearchOption.AllDirectories)) expected[DriverFolder + d.FullName.Substring(drivers.TrimEnd('\\').Length)] = d.Length;
            using (var fresh = new IsoReader(file))
            {
                IsoFile x; var good = fresh.Files.Count == expected.Count && expected.All(s => fresh.Files.TryGetValue(s.Key, out x) && x.Size == s.Value) && (answer == null || fresh.Read(fresh.Files[Answer]).SequenceEqual(answer));
                var boots = fresh.Boots(); var awaited = BootFiles(old, info);
                good = good && boots.Count == awaited.Count && awaited.Select((e, i) => boots[i].Platform == e.Key && fresh.Read(boots[i].Location, (int)e.Value.Size).SequenceEqual(old.Read(e.Value))).All(g => g);
                if (!good) throw new UserError("The new ISO is incomplete and has been deleted.", "Die neue ISO ist unvollständig und wurde gelöscht.");
            }
        }
    }
}
