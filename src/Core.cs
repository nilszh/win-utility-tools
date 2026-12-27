// Core: load lists, change registry and services, back up first, run programs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace WinUtilityTools
{
    public class Tweak
    {
        public string id, restart, command, undo, check;
        public string[] name, text; // English, German
        public string Name { get { return Localization.T(name); } }
        public string Text { get { return Localization.T(text); } }
        public int risk;
        public string[] reg, services;
    }

    public class Tool
    {
        public string id, command, launch;
        public string[] name, text, button; // English, German
        public string Name { get { return Localization.T(name); } }
        public string Text { get { return Localization.T(text); } }
        public string Button { get { return Localization.T(button); } }
        public int risk;
        public bool restart;
    }

    // A program in the list: identifier, name, description in English, description in German, app package, additional program, section. The last three may be missing.
    public static class AppEntry
    {
        static string Field(string[] p, int i) { return p.Length > i ? p[i] : null; }
        public static string Text(string[] p) { return Localization.T(p[2], p[3]); }
        public static string Package(string[] p) { return Field(p, 4); }
        public static string Extra(string[] p) { return Field(p, 5); }
        public static string Section(string[] p) { return Field(p, 6); }
        // A Windows app: identifier, name in English and German, description in English and German.
        public static string AppName(string[] a) { return Localization.T(a[1], a[2]); }
        public static string AppText(string[] a) { return Localization.T(a[3], a[4]); }
    }

    public class Vendor { public string search, name, url; }

    // Backups and history are stored as JSON under these member names and read by every version, so the names stay German.
    public class RegOld { public bool Da; public string Pfad, Name, Wert, Art, NeuAb; }
    public class ServiceOld { public string Name, Start; }
    public class Backup
    {
        public string Zeit;
        public List<RegOld> Registry = new List<RegOld>();
        public List<ServiceOld> Dienste = new List<ServiceOld>();
    }

    public class HistoryEntry { public string Zeit, Name, Art, Schluessel; }

    public static class Json
    {
        static readonly JavaScriptSerializer S = new JavaScriptSerializer { MaxJsonLength = 20000000 };
        public static T Read<T>(string text) { return S.Deserialize<T>(text); }
        public static string Write(object o) { return S.Serialize(o); }
        // For comparing. The order of the fields in Write can change while the program runs, because .NET fills its cache again after a garbage collection.
        public static string Sorted(object o) { return Write(Sort(S.DeserializeObject(Write(o)))); }
        static object Sort(object o)
        {
            var d = o as Dictionary<string, object>; if (d != null) return new SortedDictionary<string, object>(d.ToDictionary(x => x.Key, x => Sort(x.Value)), StringComparer.Ordinal);
            var l = o as object[]; return l == null ? o : l.Select(Sort).ToArray();
        }

        public static string Resource(string name)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (s == null) throw new FileNotFoundException(Localization.T("Missing resource: ", "Ressource fehlt: ") + name);
                using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
            }
        }
        public static T Load<T>(string name) { return Read<T>(Resource(name)); }
    }

    public static class Clock
    {
        public static string Now() { return Full(DateTime.Now); }
        public static string Full(DateTime d) { return d.ToString("dd-MM-yyyy HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture); }
        public static string Date(DateTime d) { return d.ToString("dd-MM-yyyy", System.Globalization.CultureInfo.InvariantCulture); }
    }

    // Sorted from A to Z by the rules of the chosen language, ignoring case. Numbers count as numbers: 9 comes before 10.
    public class LetterGroups : IComparer<string>
    {
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int CompareStringEx(string language, uint kind, string a, int la, string b, int lb, IntPtr v, IntPtr r, IntPtr p);
        public static readonly LetterGroups Rule = new LetterGroups();
        public int Compare(string a, string b) { return CompareStringEx(Localization.Culture.Name, 0x10 | 0x8, a ?? "", -1, b ?? "", -1, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero) - 2; }

        // Programs per category. Separate sections such as "Games" stay at the end.
        public static Dictionary<string, string[][]> Programs(Dictionary<string, string[][]> d)
        {
            return d.ToDictionary(g => g.Key, g => g.Value.GroupBy(AppEntry.Section).OrderBy(t => t.Key != null).SelectMany(t => t.OrderBy(p => p[1], Rule)).ToArray());
        }
        public static Dictionary<string, T[]> Groups<T>(Dictionary<string, T[]> d, Func<T, string> name, string except = null)
        {
            return d.ToDictionary(g => g.Key, g => g.Key == except ? g.Value : g.Value.OrderBy(name, Rule).ToArray());
        }
    }

    public static class Project
    {
        public const string Name = "Win Utility Tools", FormerName = "Windows Utility Tools"; // WUT's name before 0.4.0.
        public static bool Own(string name) { return new[] { Name, FormerName }.Any(n => name.StartsWith(n, StringComparison.OrdinalIgnoreCase)); }
    }

    public static class Log
    {
        static readonly object Gate = new object();
        public static string Folder { get { return Path.Combine(AppLocation.Data, "Logs"); } }
        static readonly string FilePath = DateTime.Now.ToString("dd-MM-yyyy_HH-mm-ss", System.Globalization.CultureInfo.InvariantCulture) + ".log";
        internal static bool Off { get; set; } // After deleting all data no new log should appear.
        public static void Write(string text)
        {
            if (Off) return;
            lock (Gate)
            {
                try
                {
                    Directory.CreateDirectory(Folder);
                    File.AppendAllText(Path.Combine(Folder, FilePath), Clock.Now() + "  " + text + Environment.NewLine, Encoding.UTF8);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    // A registry entry from the lists: "path|name|new value|Windows default|type".
    // An empty default means: the value normally does not exist. Type s = text, otherwise DWORD.
    public class RegEntry
    {
        public string FullPath, Name, Value, DefaultValue;
        public bool Text;

        static readonly Dictionary<string, string> Short = new Dictionary<string, string>
        {
            { "{CV}", @"HKCU\Software\Microsoft\Windows\CurrentVersion" },
            { "{ADV}", @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" },
            { "{CDM}", @"HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager" },
            { "{POL}", @"HKLM\SOFTWARE\Policies\Microsoft\Windows" }
        };

        public static RegEntry Read(string s)
        {
            var t = s.Split('|');
            if (t.Length < 4) throw new FormatException(Localization.T("Incomplete registry entry: ", "Registry-Eintrag unvollständig: ") + s);
            var p = t[0];
            foreach (var k in Short) if (p.StartsWith(k.Key)) p = k.Value + p.Substring(k.Key.Length);
            if (p.Contains("{POL}") || p.Contains("{CV}")) throw new FormatException(Localization.T("Unknown abbreviation: ", "Unbekanntes Kürzel: ") + s);
            return new RegEntry { FullPath = p, Name = t[1], Value = t[2], DefaultValue = t[3].Length == 0 ? null : t[3], Text = t.Length > 4 && t[4] == "s" };
        }

        public object AsValue(string s) { return Text ? (object)s : unchecked((int)uint.Parse(s)); }
        public string Display { get { return Name.Length == 0 ? Localization.T("(Default)", "(Standard)") : Name; } }
    }

    // A value with type number and raw bytes, so that rare or faulty values are kept exactly too.
    public class RawValue
    {
        public int Kind; public byte[] Data;
        public string Stamp { get { return Kind + ":" + Convert.ToBase64String(Data); } }
        // Only for REG_SZ and REG_EXPAND_SZ, otherwise null. Environment variables are left as they are.
        public string Text { get { return Kind == 1 || Kind == 2 ? Encoding.Unicode.GetString(Data, 0, Data.Length & ~1).Split('\0')[0] : null; } }
    }

    public static class RegistryAccess
    {
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegQueryValueExW(Microsoft.Win32.SafeHandles.SafeRegistryHandle k, string name, IntPtr free, out int kind, byte[] data, ref int length);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegSetValueExW(Microsoft.Win32.SafeHandles.SafeRegistryHandle k, string name, int free, int kind, byte[] data, int length);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegQueryInfoKeyW(Microsoft.Win32.SafeHandles.SafeRegistryHandle k, IntPtr className, IntPtr classLength, IntPtr free, IntPtr key, IntPtr keyLength, IntPtr classLen, IntPtr values, IntPtr nameLength, IntPtr dataLength, IntPtr permissions, out long changed);
        // When a value or subkey was last changed. Only reads. Unknown is DateTime.MinValue.
        public static DateTime Changed(RegistryKey k)
        {
            long t; var n = IntPtr.Zero;
            return RegQueryInfoKeyW(k.Handle, n, n, n, n, n, n, n, n, n, n, out t) == 0 && t > 0 ? DateTime.FromFileTime(t) : DateTime.MinValue;
        }
        static void Check(int code) { if (code != 0) throw new System.ComponentModel.Win32Exception(code); }

        // null if the value does not exist.
        public static RawValue ReadRaw(string path, string name)
        {
            string remainder;
            using (var w = Root(path, out remainder))
            using (var k = w.OpenSubKey(remainder)) return k == null ? null : ReadRaw(k, name);
        }
        internal static RawValue ReadRaw(RegistryKey k, string name)
        {
            int kind, l = 0; var c = RegQueryValueExW(k.Handle, name, IntPtr.Zero, out kind, null, ref l); if (c == 2) return null; Check(c);
            var d = new byte[l]; c = RegQueryValueExW(k.Handle, name, IntPtr.Zero, out kind, d, ref l); if (c == 2) return null; Check(c);
            Array.Resize(ref d, l); return new RawValue { Kind = kind, Data = d };
        }
        public static void WriteRaw(string path, string name, RawValue value)
        {
            string remainder;
            using (var w = Root(path, out remainder))
            using (var k = w.CreateSubKey(remainder)) WriteRaw(k, name, value);
        }
        // For text without a terminator, Windows reads past the end of the data and appends two bytes if there happens to be a zero there.
        // So bytes that are not zero stand behind it. Only the real length is written.
        internal static void WriteRaw(RegistryKey k, string name, RawValue value)
        {
            int l = value.Data.Length; var d = new byte[l + 4]; value.Data.CopyTo(d, 0); for (int i = l; i < d.Length; i++) d[i] = 255;
            Check(RegSetValueExW(k.Handle, name, 0, value.Kind, d, l));
        }

        public static RegistryKey Root(string path, out string remainder)
        {
            int i = path.IndexOf('\\');
            remainder = path.Substring(i + 1);
            RegistryHive h;
            switch (path.Substring(0, i))
            {
                case "HKCU": h = RegistryHive.CurrentUser; break;
                case "HKLM": h = RegistryHive.LocalMachine; break;
                case "HKU": h = RegistryHive.Users; break;
                default: throw new FormatException(Localization.T("Unknown registry hive: ", "Unbekannter Registry-Zweig: ") + path);
            }
            return RegistryKey.OpenBaseKey(h, RegistryView.Registry64);
        }

        public static object Read(string path, string name)
        {
            string remainder;
            using (var w = Root(path, out remainder))
            using (var k = w.OpenSubKey(remainder))
                return k == null ? null : k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        }

        public static void Write(string path, string name, object value, RegistryValueKind kind)
        {
            string remainder;
            using (var w = Root(path, out remainder))
            using (var k = w.CreateSubKey(remainder)) k.SetValue(name, value, kind);
        }

        public static void DeleteValue(string path, string name)
        {
            string remainder;
            using (var w = Root(path, out remainder))
            using (var k = w.OpenSubKey(remainder, true)) if (k != null) k.DeleteValue(name, false);
        }

        // Deletes the key only if it is empty.
        public static bool DeleteEmpty(string path)
        {
            string remainder;
            using (var w = Root(path, out remainder))
            {
                using (var k = w.OpenSubKey(remainder))
                {
                    if (k == null) return true;
                    if (k.ValueCount > 0 || k.SubKeyCount > 0) return false;
                }
                w.DeleteSubKey(remainder, false);
                return true;
            }
        }

        public static bool Exists(string path)
        {
            string remainder;
            using (var w = Root(path, out remainder))
            using (var k = w.OpenSubKey(remainder)) return k != null;
        }

        // Topmost key on the way that does not exist yet. Otherwise null.
        public static string FirstMissing(string path)
        {
            string missing = null;
            while (path.IndexOf('\\') > 0 && !Exists(path)) { missing = path; path = path.Substring(0, path.LastIndexOf('\\')); }
            return missing;
        }

        public static string ToText(object v)
        {
            if (v == null) return null;
            if (v is int) return unchecked((uint)(int)v).ToString();
            if (v is long) return unchecked((ulong)(long)v).ToString();
            if (v is byte[]) return Convert.ToBase64String((byte[])v);
            if (v is string[]) return string.Join("\0", (string[])v);
            return v.ToString();
        }

        public static object FromText(string s, RegistryValueKind kind)
        {
            switch (kind)
            {
                case RegistryValueKind.DWord: return unchecked((int)uint.Parse(s));
                case RegistryValueKind.QWord: return unchecked((long)ulong.Parse(s));
                case RegistryValueKind.Binary: case RegistryValueKind.None: return Convert.FromBase64String(s);
                case RegistryValueKind.MultiString: return s.Length == 0 ? new string[0] : s.Split('\0');
                default: return s;
            }
        }

        public static RegOld Remember(RegEntry e)
        {
            var a = new RegOld { Pfad = e.FullPath, Name = e.Name, NeuAb = FirstMissing(e.FullPath) };
            string remainder;
            using (var w = Root(e.FullPath, out remainder))
            using (var k = w.OpenSubKey(remainder))
            {
                var v = k == null ? null : k.GetValue(e.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (v != null) { a.Da = true; a.Art = k.GetValueKind(e.Name).ToString(); a.Wert = ToText(v); }
            }
            return a;
        }

        public static void Place(RegEntry e, RegOld a)
        {
            if (a != null && a.Da)
            {
                var kind = (RegistryValueKind)Enum.Parse(typeof(RegistryValueKind), a.Art);
                Write(e.FullPath, e.Name, FromText(a.Wert, kind), kind);
                return;
            }
            if (a == null && e.DefaultValue != null) { Set(e, e.DefaultValue); return; }
            DeleteValue(e.FullPath, e.Name);
            // Only clean up keys that we created ourselves. Without a backup at most the innermost one.
            var until = a == null ? e.FullPath : a.NeuAb;
            if (until == null || !(e.FullPath + "\\").StartsWith(until + "\\", StringComparison.OrdinalIgnoreCase)) return;
            var p = e.FullPath;
            while (p.Length >= until.Length && DeleteEmpty(p)) p = p.Substring(0, p.LastIndexOf('\\'));
        }

        public static void Set(RegEntry e, string value)
        {
            Write(e.FullPath, e.Name, e.AsValue(value), e.Text ? RegistryValueKind.String : RegistryValueKind.DWord);
        }
    }

    public static class ServiceControl
    {
        const string FullPath = @"HKLM\SYSTEM\CurrentControlSet\Services\";
        static readonly Dictionary<string, string> Sc = new Dictionary<string, string> { { "Automatic", "auto" }, { "AutomaticDelayed", "delayed-auto" }, { "Manual", "demand" }, { "Disabled", "disabled" } };
        static readonly Dictionary<string, Func<string>> Names = new Dictionary<string, Func<string>> { { "Automatic", () => Localization.T("Automatic", "Automatisch") }, { "AutomaticDelayed", () => Localization.T("Automatic (Delayed Start)", "Automatisch (verzögert)") }, { "Manual", () => Localization.T("Manual", "Manuell") }, { "Disabled", () => Localization.T("Disabled", "Deaktiviert") } };
        public static string Display(string start) { return start != null && Names.ContainsKey(start) ? Names[start]() : Localization.T("unknown", "unbekannt"); }
        public static bool Known(string start) { return Sc.ContainsKey(start); }

        public static string Start(string name)
        {
            var v = RegistryAccess.Read(FullPath + name, "Start");
            if (!(v is int)) return null;
            switch ((int)v)
            {
                case 2: var d = RegistryAccess.Read(FullPath + name, "DelayedAutostart"); return d is int && (int)d == 1 ? "AutomaticDelayed" : "Automatic";
                case 3: return "Manual";
                case 4: return "Disabled";
                default: return null;
            }
        }

        public static string Arguments(string name, string start) { return "config \"" + name + "\" start= " + Sc[start]; }
        // This is how the startup type is stored in the registry.
        internal static int Number(string start) { return start == "Disabled" ? 4 : start == "Manual" ? 3 : 2; }
        public static void Set(string name, string start)
        {
            var r = Runner.Start(Runner.System32("sc.exe"), Arguments(name, start), null);
            if (r.Code != 0) throw new UserError("The " + name + " service could not be changed (code " + r.Code + ").", "Dienst " + name + " ließ sich nicht umstellen (Code " + r.Code + ").");
            try
            {
                using (var d = new ServiceController(name))
                {
                    if (start == "Disabled" && d.Status == ServiceControllerStatus.Running && d.CanStop)
                    {
                        d.Stop(); d.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20));
                    }
                    else if (start.StartsWith("Automatic") && d.Status == ServiceControllerStatus.Stopped) d.Start();
                }
            }
            // The startup type is set; stopping or starting works at the next restart at the latest.
            catch (InvalidOperationException x) { Log.Write(Localization.T("Service ", "Dienst ") + name + ": " + x.Message); }
            catch (System.ServiceProcess.TimeoutException x) { Log.Write(Localization.T("Service ", "Dienst ") + name + ": " + x.Message); }
        }
    }

    // Backups and history are under HKLM. Only administrators can write there. With the portable kind they are in one file per PC, see AppLocation.
    public static class BackupStore
    {
        public static string BaseDir = @"HKLM\SOFTWARE\" + Project.Name;
        static string Sid { get { return System.Security.Principal.WindowsIdentity.GetCurrent().User.Value; } }
        // "Sicherung" and "Verlauf" are stored names that older versions use too.
        static string BackupPath { get { return ValueStore.ToFile(BaseDir) ? BaseDir : BaseDir + @"\Sicherung\" + Sid; } }

        public static Backup Fetch(string id) { return Fetch<Backup>(id); }
        public static T Fetch<T>(string id) where T : class
        {
            var s = ValueStore.Read(BackupPath, id);
            return s == null ? null : Json.Read<T>(s);
        }
        public static void Put(string id, object s) { ValueStore.Write(BackupPath, id, Json.Write(s)); }
        public static void Delete(string id) { ValueStore.Delete(BackupPath, id); }

        public static List<HistoryEntry> History()
        {
            var s = ValueStore.Read(BackupPath, "Verlauf");
            return s == null ? new List<HistoryEntry>() : Json.Read<List<HistoryEntry>>(s);
        }
        public static void Note(string name, string kind, string key)
        {
            var l = History();
            l.Insert(0, new HistoryEntry { Zeit = Clock.Now(), Name = name, Art = kind, Schluessel = key });
            // What drops out of the history no longer needs a backup either.
            foreach (var x in l.Skip(200).Where(x => x.Schluessel != null && x.Schluessel.StartsWith("l:"))) Startup.Forget(x.Schluessel.Substring(2));
            foreach (var x in l.Skip(200).Where(x => x.Schluessel != null && x.Schluessel.StartsWith(Leftovers.Ident))) Delete(x.Schluessel.Substring(2));
            ValueStore.Write(BackupPath, "Verlauf", Json.Write(l.Take(200).ToList()));
        }
    }

    public static class TweakCore
    {
        static IEnumerable<RegEntry> Entries(Tweak t) { return (t.reg ?? new string[0]).Select(RegEntry.Read); }
        static IEnumerable<string[]> ServiceList(Tweak t) { return (t.services ?? new string[0]).Select(s => s.Split('|')).Where(d => ServiceControl.Start(d[0]) != null); }
        static bool IsMatching(RegEntry e) { return RegistryAccess.ToText(RegistryAccess.Read(e.FullPath, e.Name)) == e.Value; }

        public static bool Active(Tweak t)
        {
            var r = Entries(t).ToList();
            if (t.check != null) r.Add(RegEntry.Read(t.check));
            var d = ServiceList(t).ToList();
            return r.Count + d.Count > 0 && r.All(IsMatching) && d.All(x => ServiceControl.Start(x[0]) == x[1]);
        }

        // Shows the old and the new value for the preview.
        public static string Preview(Tweak t, bool enable)
        {
            var z = new List<string>();
            var s = enable ? null : BackupStore.Fetch(t.id);
            foreach (var e in Entries(t))
            {
                var old = s == null ? null : s.Registry.FirstOrDefault(a => a.Pfad == e.FullPath && a.Name == e.Name);
                var fresh = enable ? e.Value : old != null ? (old.Da ? old.Wert : null) : e.DefaultValue;
                z.Add(e.FullPath + "\n    " + e.Display + ": " + Value(RegistryAccess.ToText(RegistryAccess.Read(e.FullPath, e.Name))) + " → " + Value(fresh));
            }
            foreach (var d in ServiceList(t))
            {
                var old = s == null ? null : s.Dienste.FirstOrDefault(a => a.Name == d[0]);
                z.Add(Localization.T("Service ", "Dienst ") + d[0] + ": " + ServiceControl.Display(ServiceControl.Start(d[0])) + " → " + ServiceControl.Display(enable ? d[1] : old != null ? old.Start : d[2]));
            }
            var b = Localization.Set(enable ? t.command : t.undo);
            if (b != null) z.Add(Localization.T("Command: ", "Befehl: ") + b);
            if (!enable && s == null && t.command == null) z.Add(Localization.T("No backup available, the Windows defaults apply.", "Keine Sicherung vorhanden, es gelten die Standardwerte von Windows."));
            return string.Join("\n", z);
        }
        static string Value(string s) { return s == null ? Localization.T("not set", "nicht gesetzt") : s.Length == 0 ? Localization.T("(empty)", "(leer)") : s; }

        public static void Enable(Tweak t)
        {
            var e = Entries(t).ToList();
            var d = ServiceList(t).ToList();
            var old = BackupStore.Fetch(t.id);
            var s = old ?? new Backup { Zeit = Clock.Now(), Registry = e.Select(RegistryAccess.Remember).ToList(), Dienste = d.Select(x => new ServiceOld { Name = x[0], Start = ServiceControl.Start(x[0]) }).ToList() };
            if (old == null) BackupStore.Put(t.id, s);
            try
            {
                foreach (var x in e) RegistryAccess.Set(x, x.Value);
                foreach (var x in d) ServiceControl.Set(x[0], x[1]);
                if (t.command != null) Runner.PowerShell(Localization.Set(t.command), null);
            }
            catch (Exception error)
            {
                Log.Write(t.Name + ": " + error);
                if (old == null)
                {
                    try { Disable(t); }
                    catch (Exception x) { throw new InvalidOperationException(error.Message + Localization.T(" Undoing it failed too: ", " Auch das Zurücksetzen ging schief: ") + x.Message); }
                }
                throw;
            }
        }

        public static void Disable(Tweak t)
        {
            var s = BackupStore.Fetch(t.id);
            foreach (var e in Entries(t).Reverse())
                RegistryAccess.Place(e, s == null ? null : s.Registry.FirstOrDefault(a => a.Pfad == e.FullPath && a.Name == e.Name));
            foreach (var d in ServiceList(t))
            {
                var a = s == null ? null : s.Dienste.FirstOrDefault(x => x.Name == d[0]);
                var target = a != null && a.Start != null && ServiceControl.Known(a.Start) ? a.Start : d[2];
                if (ServiceControl.Start(d[0]) != target) ServiceControl.Set(d[0], target);
            }
            if (t.undo != null) Runner.PowerShell(Localization.Set(t.undo), null);
            BackupStore.Delete(t.id);
        }
    }

    public class RunResult { public int Code; public string Text; public bool Unelevated; }

    // A file in the temp folder that another program fills. If WUT ends earlier, that program is ended,
    // otherwise it would write the file only afterwards and nobody would clean it up.
    public sealed class TempFile : IDisposable
    {
        public readonly string FullPath;
        readonly string own; // folder only for this file if AppLocation.Temp is not usable
        readonly object mutex = new object(); Process running; bool closed;
        public TempFile(string extension)
        {
            var name = "wut-" + Guid.NewGuid().ToString("N"); if (!AppLocation.TempUsable(name.Length + extension.Length)) own = AppLocation.Fallback(name);
            FullPath = Path.Combine(own ?? AppLocation.Temp, name + extension);
            AppDomain.CurrentDomain.ProcessExit += End;
        }
        public void Started(Process p) { lock (mutex) { running = p; if (closed) Keep(); } }
        void End(object o, EventArgs e)
        {
            lock (mutex) { closed = true; Keep(); }
            // Windows sometimes releases the file only a moment later. On exit there are two seconds for everything together.
            for (int i = 0; i < 10; i++) try { Delete(); return; } catch (IOException) { System.Threading.Thread.Sleep(50); } catch (UnauthorizedAccessException) { System.Threading.Thread.Sleep(50); }
        }
        void Keep()
        {
            try { if (running != null && !running.HasExited) { running.Kill(); running.WaitForExit(1000); } }
            catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
        }
        public void Dispose() { AppDomain.CurrentDomain.ProcessExit -= End; Delete(); }
        // If the folder itself is already gone, there is nothing left to do.
        void Delete() { try { File.Delete(FullPath); if (own != null) Directory.Delete(own, true); } catch (DirectoryNotFoundException) { } }
    }

    public static class Runner
    {
        public static string System32(string file) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), file); }

        public static RunResult Start(string exe, string arguments, Action<string> row, Func<bool> halted = null, Action<Process> started = null)
        {
            Log.Write("Start: " + Path.GetFileName(exe) + " " + (arguments.Contains("-EncodedCommand") ? Localization.T("(script)", "(Skript)") : arguments));
            var everything = new StringBuilder();
            var i = new ProcessStartInfo(exe, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
            using (var p = new Process { StartInfo = i })
            {
                DataReceivedEventHandler h = (o, e) =>
                {
                    if (e.Data == null) return;
                    var z = e.Data.Replace("\0", "").TrimEnd();
                    if (!z.Any(char.IsLetter)) { if (z.Length > 0) lock (everything) everything.AppendLine(z); return; }
                    lock (everything) everything.AppendLine(z);
                    if (row != null) row(z.Trim());
                };
                p.OutputDataReceived += h; p.ErrorDataReceived += h;
                p.Start(); if (started != null) started(p); p.BeginOutputReadLine(); p.BeginErrorReadLine();
                while (halted != null && !p.WaitForExit(200)) if (halted()) { try { p.Kill(); } catch (InvalidOperationException) { } break; }
                p.WaitForExit();
                Log.Write(Localization.T("End: code ", "Ende: Code ") + p.ExitCode);
                return new RunResult { Code = p.ExitCode, Text = everything.ToString() };
            }
        }

        // Runs a script. An error in it becomes an exception with the message from the script.
        public static string PowerShell(string script, Action<string> row)
        {
            const string marker = "##ERROR##";
            var s = "[Console]::OutputEncoding=[Text.Encoding]::UTF8;$ProgressPreference='SilentlyContinue';$ErrorActionPreference='Stop';try{\n" + script + "\n}catch{Write-Output ('" + marker + "'+$_.Exception.Message);exit 1};exit 0";
            var r = Start(System32(@"WindowsPowerShell\v1.0\powershell.exe"), "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(s)), z => { if (row != null && !z.StartsWith(marker)) row(z); });
            if (r.Code != 0)
            {
                Log.Write(r.Text);
                int i = r.Text.IndexOf(marker);
                if (i < 0) throw new UserError("The command failed (code " + r.Code + ").", "Der Befehl ist fehlgeschlagen (Code " + r.Code + ").");
                throw new InvalidOperationException(r.Text.Substring(i + marker.Length).Trim());
            }
            return r.Text;
        }

        // Opened through Explorer so that browser and folders do not run with administrator rights.
        public static void Open(string target)
        {
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + target + "\"") { UseShellExecute = false });
        }

        public static void RestartExplorer()
        {
            foreach (var p in Process.GetProcessesByName("explorer")) using (p)
                if (p.SessionId == Process.GetCurrentProcess().SessionId) try { p.Kill(); p.WaitForExit(5000); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
            // Windows restarts the desktop itself. We only help if it does not.
            for (int i = 0; i < 20; i++) { System.Threading.Thread.Sleep(250); if (Process.GetProcessesByName("explorer").Length > 0) return; }
            Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"));
        }
    }
}
