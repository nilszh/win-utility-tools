// Setup and uninstall. The same .exe does both: as "Uninstall.exe" in the program folder it uninstalls.
// It is built from src and this folder, WUT is inside as a resource.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace WinUtilityTools
{
    // Return values, as far as possible the same as with Windows Installer.
    public static class ExitCodes { public const int Good = 0, Details = 87, Cancelled = 1602, Error = 1603, NotThere = 1605, Running = 1618; }

    public class ExitCodeException : UserError { public readonly int Value; public ExitCodeException(int value, string en, string de) : base(en, de) { Value = value; } }

    // What is on the command line: /S, /D=<folder>, /uninstall. The folder may contain spaces without quotation marks, then /D comes last.
    public class SetupArguments
    {
        public bool Silent, Uninstall; public string Folder;
        public static SetupArguments Read(string[] a, string own)
        {
            var r = new SetupArguments { Uninstall = string.Equals(Path.GetFileName(own), Installation.UninstallName, StringComparison.OrdinalIgnoreCase), Silent = a.Any(x => x.Equals("/S", StringComparison.OrdinalIgnoreCase)) };
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i].Equals("/S", StringComparison.OrdinalIgnoreCase)) continue;
                if (a[i].Equals("/uninstall", StringComparison.OrdinalIgnoreCase)) { r.Uninstall = true; continue; }
                if (!a[i].StartsWith("/D=", StringComparison.OrdinalIgnoreCase) || r.Folder != null) throw Wrong(a[i], r.Silent);
                r.Folder = a[i].Substring(3); while (i + 1 < a.Length && !a[i + 1].StartsWith("/")) r.Folder += " " + a[++i];
                r.Folder = r.Folder.Trim('"', ' '); if (r.Folder == "") throw Wrong("/D=", r.Silent);
            }
            return r;
        }
        static ExitCodeException Wrong(string s, bool silent) { return new ExitCodeException(ExitCodes.Details, "Unknown option: " + s + "\n\nPossible options are /S (no window), /D=<folder>, and /uninstall.", "Unbekannte Angabe: " + s + "\n\nMöglich sind /S (ohne Fenster), /D=<Ordner> und /uninstall."); }
    }

    // WUT runs with admin rights. If somebody without these rights could swap the files, they would get them at the next start.
    public static class Permissions
    {
        static readonly SecurityIdentifier Windows = new SecurityIdentifier("S-1-5-18"), Admins = new SecurityIdentifier("S-1-5-32-544"), User = new SecurityIdentifier("S-1-5-32-545");
        // System, administrators, TrustedInstaller. "Creator" and "owner" are included because the owner itself is checked.
        static readonly HashSet<string> Trusted = new HashSet<string> { Windows.Value, Admins.Value, "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464", "S-1-3-0", "S-1-3-4" };
        const int Delete = 0x10000, DeleteContent = 0x40, ChangePermissions = 0x40000, TakeOwnership = 0x80000, Everything = 0x10000000, Write = 0x40000000 | 2 | 4 | 0x10 | 0x100;
        public const int Above = Delete | DeleteContent | ChangePermissions | TakeOwnership | Everything, Self = Above | Write; // Above the folder only counts whether somebody can swap it.

        // Does somebody without admin rights have one of these rights? Denials do not count, rather too strict once.
        public static bool IsOpen(FileSystemSecurity s, int danger)
        {
            var b = s.GetOwner(typeof(SecurityIdentifier)); if (b == null || !Trusted.Contains(b.Value)) return true;
            return s.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().Any(r => r.AccessControlType == AccessControlType.Allow
                && (r.PropagationFlags & PropagationFlags.InheritOnly) == 0 && ((int)r.FileSystemRights & danger) != 0 && !Trusted.Contains(r.IdentityReference.Value));
        }

        // The first folder on the way in which somebody without admin rights could swap something, otherwise null. What does not exist yet, the setup creates safely.
        public static string WeakSpot(string folder)
        {
            for (var d = new DirectoryInfo(folder); d != null; d = d.Parent)
                if (d.Exists && ((d.Parent != null && (d.Attributes & FileAttributes.ReparsePoint) != 0) || IsOpen(d.GetAccessControl(AccessControlSections.Access | AccessControlSections.Owner), d.FullName.Length == new DirectoryInfo(folder).FullName.Length ? Self : d.Parent == null ? Above & ~Delete : Above))) return d.FullName;
            return null;
        }

        public static DirectorySecurity Strict(SecurityIdentifier owner)
        {
            var s = new DirectorySecurity(); s.SetAccessRuleProtection(true, false); s.SetOwner(owner);
            Action<SecurityIdentifier, FileSystemRights> may = (w, r) => s.AddAccessRule(new FileSystemAccessRule(w, r, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            may(Windows, FileSystemRights.FullControl); may(Admins, FileSystemRights.FullControl); may(User, FileSystemRights.ReadAndExecute); return s;
        }
        // Created together with the rights so that there is no moment in which the folder is open.
        public static void Put(string folder)
        {
            Directory.CreateDirectory(folder, Strict(Admins));
            if (IsOpen(Directory.GetAccessControl(folder, AccessControlSections.Access | AccessControlSections.Owner), Self)) throw new ExitCodeException(ExitCodes.Error, "The folder could not be protected against changes: " + folder, "Der Ordner ließ sich nicht vor Änderungen schützen: " + folder);
        }
    }

    // Shortcuts (.lnk) through the Windows shell.
    public static class Shortcut
    {
        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int length, IntPtr data, uint kind);
            void GetIDList(out IntPtr l); void SetIDList(IntPtr l);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int length); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int length); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int length); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetHotkey(out short t); void SetHotkey(short t); void GetShowCmd(out int a); void SetShowCmd(int a);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int length, out int nr); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int nr);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, uint free); void Resolve(IntPtr window, uint kind); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
        }
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }

        public static void Write(string file, string target)
        {
            var l = new ShellLink(); try { var s = (IShellLinkW)l; s.SetPath(target); s.SetWorkingDirectory(Path.GetDirectoryName(target)); s.SetIconLocation(target, 0); ((System.Runtime.InteropServices.ComTypes.IPersistFile)l).Save(file, true); } finally { Marshal.ReleaseComObject(l); }
        }
        // null if the file is not a readable shortcut.
        public static string Target(string file)
        {
            var l = new ShellLink();
            try { ((System.Runtime.InteropServices.ComTypes.IPersistFile)l).Load(file, 0); var b = new StringBuilder(1024); ((IShellLinkW)l).GetPath(b, b.Capacity, IntPtr.Zero, 4); return Environment.ExpandEnvironmentVariables(b.ToString()); }
            catch (COMException) { return null; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; }
            finally { Marshal.ReleaseComObject(l); }
        }
        public static bool PointsTo(string file, string target) { if (!File.Exists(file)) return false; var z = Target(file); return !string.IsNullOrEmpty(z) && Installation.Same(z, target); }
    }

    public static class Installer
    {
        // All places and actions that tests replace with simulated ones.
        static string FullPath(Environment.SpecialFolder o) { return Environment.GetFolderPath(o, Environment.SpecialFolderOption.DoNotVerify); }
        internal static string DefaultValue = Path.Combine(FullPath(Environment.SpecialFolder.ProgramFiles), Project.Name);
        internal static string StartMenu = FullPath(Environment.SpecialFolder.CommonPrograms), Desktop = FullPath(Environment.SpecialFolder.CommonDesktopDirectory);
        internal static string Local = FullPath(Environment.SpecialFolder.LocalApplicationData);
        internal static string[] LockDown = InstanceLock.Names, DataLocations = { MainWindow.Settings, @"HKCU\Software\" + Project.FormerName, BackupStore.BaseDir, @"HKLM\SOFTWARE\" + Project.FormerName };
        internal static Func<string, string> WeakSpot = Permissions.WeakSpot;
        internal static Action<string> CreateFolder = Permissions.Put;
        internal static Func<byte[]> Program = () => { using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(Installation.ExeName)) using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); } };
        internal static string OwnItems = Assembly.GetExecutingAssembly().Location;
        internal static Version Version = SelfUpdate.CurrentVersion;
        internal static Action beforeStep = () => { }; // Tests stop here, before every single change.

        const string Shortcuts = "WutShortcuts", CreatedItems = "WutFolders"; // own values under "Installed apps": what the setup has created
        static readonly string[] Values = { "DisplayName", "Publisher", "DisplayIcon", "InstallLocation", "UninstallString", "QuietUninstallString", "URLInfoAbout", "InstallDate", "EstimatedSize", "NoModify", "NoRepair", "VersionMajor", "VersionMinor", Shortcuts, CreatedItems, "DisplayVersion" };
        static string Key { get { return Installation.Key; } }
        public static string LinkStart { get { return Path.Combine(StartMenu, Project.Name + ".lnk"); } }
        public static string LinkDesktop { get { return Path.Combine(Desktop, Project.Name + ".lnk"); } }

        // The folder of an existing installation, otherwise null.
        public static string Existing { get { var o = Installation.Folder; return o != null && (File.Exists(Path.Combine(o, Installation.UninstallName)) || File.Exists(Path.Combine(o, Installation.ExeName))) ? o : null; } }
        public static string ExistingVersion { get { return RegistryAccess.Read(Key, "DisplayVersion") as string; } }
        // On an update what is there counts: whoever deleted the icon does not get it back unasked.
        public static bool DesktopDefault { get { return Existing == null || File.Exists(LinkDesktop); } }
        public static string Singles { get { var o = Path.Combine(Local, "Programs", Project.Name); return File.Exists(Path.Combine(o, Installation.ExeName)) ? o : null; } }

        // Returns the folder in clean spelling or says why it is not possible.
        public static string Check(string folder)
        {
            Func<string, string, ExitCodeException> no = (en, de) => new ExitCodeException(ExitCodes.Details, en, de); string o;
            var invalid = no("Please enter a full path such as " + DefaultValue + ".", "Bitte gib einen vollständigen Pfad an, zum Beispiel " + DefaultValue + ".");
            if (!Regex.IsMatch(folder ?? "", @"^[A-Za-z]:[\\/]")) throw invalid;
            try { o = Path.GetFullPath(folder).TrimEnd('\\'); } catch (ArgumentException) { throw invalid; } catch (NotSupportedException) { throw invalid; } catch (PathTooLongException) { throw invalid; }
            if (o.Length > 200 || o.IndexOf('|') >= 0) throw invalid;
            if (o.Length < 4) throw no("WUT needs a folder of its own, for example " + o + "\\" + Project.Name + ".", "WUT braucht einen eigenen Ordner, zum Beispiel " + o + "\\" + Project.Name + ".");
            var present = Existing; if (present != null && !Installation.Same(present, o)) throw no("WUT is already installed in " + present + ". To use a different folder, uninstall it first. Your settings are kept.", "WUT ist schon in " + present + " installiert. Für einen anderen Ordner deinstalliere es zuerst. Deine Einstellungen bleiben dabei erhalten.");
            var win = FullPath(Environment.SpecialFolder.Windows); if ((o + "\\").StartsWith(win + "\\", StringComparison.OrdinalIgnoreCase)) throw no("WUT can't be installed in the Windows folder.", "In den Windows-Ordner lässt sich WUT nicht installieren.");
            DriveInfo l = new DriveInfo(o.Substring(0, 2)); if (!l.IsReady || l.DriveType != DriveType.Fixed || (l.DriveFormat != "NTFS" && l.DriveFormat != "ReFS")) throw no("WUT can only be installed on a built-in drive with NTFS, because the folder has to be protected against changes. For a USB drive, use the portable version.", "WUT lässt sich nur auf einem eingebauten Laufwerk mit NTFS installieren, weil der Ordner vor Änderungen geschützt sein muss. Für einen USB-Stick gibt es die portable Version.");
            if (File.Exists(o)) throw invalid;
            if (present == null && Directory.Exists(o) && !IsOwn(o) && Directory.EnumerateFileSystemEntries(o).Any()) throw no("This folder already contains other files. Please choose an empty or new folder.", "In diesem Ordner liegen schon andere Dateien. Bitte wähle einen leeren oder neuen Ordner.");
            // An empty folder is created anew, for it only the way there counts.
            var place = WeakSpot(Directory.Exists(o) && Directory.EnumerateFileSystemEntries(o).Any() ? o : Path.GetDirectoryName(o));
            if (place != null) throw no("WUT runs with administrator rights, so only administrators may change its folder. In " + place + ", others can replace files too. Please use " + DefaultValue + " or a new folder directly on a drive, such as " + o.Substring(0, 3) + Project.Name + ".",
                "WUT läuft mit Adminrechten, deshalb dürfen nur Administratoren den Ordner ändern. In " + place + " können auch andere Dateien austauschen. Nimm bitte " + DefaultValue + " oder einen neuen Ordner direkt auf einem Laufwerk, zum Beispiel " + o.Substring(0, 3) + Project.Name + ".");
            return o;
        }
        static bool IsOwn(string o) { return Installation.Is(o) || File.Exists(Path.Combine(o, Installation.UninstallName)) && (File.Exists(Path.Combine(o, Installation.ExeName)) || File.Exists(Path.Combine(o, Installation.ExeName + ".alt"))); }

        // While held, no WUT and no second setup starts.
        static InstanceLock Take()
        {
            InstanceLock s = null; try { s = InstanceLock.Take(LockDown, 0); } catch (UnauthorizedAccessException) { }
            if (s == null) throw new ExitCodeException(ExitCodes.Running, "WUT is still open, or another setup is running. Please close it, then try again.", "WUT ist noch offen, oder ein anderes Setup läuft. Bitte schließe es und versuche es dann noch einmal.");
            return s;
        }

        // Either everything works, or it stays at the previous state.
        public static string Install(string folder, bool desktop, Action<string> row)
        {
            using (Take())
            {
                var o = Check(folder); var exe = Path.Combine(o, Installation.ExeName); var gone = Path.Combine(o, Installation.UninstallName);
                var undo = new Stack<Action>(); var createdItems = (RegistryAccess.Read(Key, CreatedItems) as string ?? "").Split('|').Where(x => x != "" && Existing != null).ToList();
                Log.Write("Setup " + Version + ": " + o);
                try
                {
                    row(Localization.T("Preparing the folder …", "Der Ordner wird vorbereitet …"));
                    if (Directory.Exists(o) && !Directory.EnumerateFileSystemEntries(o).Any()) { beforeStep(); var right = Directory.GetAccessControl(o, AccessControlSections.Access); Directory.Delete(o); undo.Push(() => { if (!Directory.Exists(o)) { var old = new DirectorySecurity(); old.SetSecurityDescriptorSddlForm(right.GetSecurityDescriptorSddlForm(AccessControlSections.Access), AccessControlSections.Access); Directory.CreateDirectory(o, old); } }); }
                    var missingOnes = new Stack<string>(); for (var d = o; !Directory.Exists(d); d = Path.GetDirectoryName(d)) missingOnes.Push(d);
                    foreach (var d in missingOnes) { beforeStep(); var x = d; CreateFolder(x); createdItems.Insert(0, x); undo.Push(() => Directory.Delete(x)); }
                    if (!createdItems.Any(x => Installation.Same(x, o))) createdItems.Insert(0, o); // Only a folder that a setup created gets here.

                    row(Localization.T("Copying files …", "Dateien werden kopiert …"));
                    // Remains of a crash: if the .exe is missing, the one put aside counts.
                    foreach (var d in new[] { exe, gone }) if (!File.Exists(d) && File.Exists(d + ".alt")) File.Move(d + ".alt", d);
                    foreach (var x in new[] { new { D = exe, B = Program() }, new { D = gone, B = File.ReadAllBytes(OwnItems) } })
                    {
                        var fresh = x.D + ".neu"; beforeStep(); undo.Push(() => File.Delete(fresh));
                        using (var f = new FileStream(fresh, FileMode.Create, FileAccess.Write)) { f.Write(x.B, 0, x.B.Length); f.Flush(true); }
                        if (!File.ReadAllBytes(fresh).SequenceEqual(x.B)) throw new IOException(Localization.T("A file was not written correctly.", "Eine Datei wurde nicht richtig geschrieben."));
                    }
                    foreach (var d in new[] { exe, gone })
                    {
                        var x = d; var old = x + ".alt";
                        if (File.Exists(x)) { beforeStep(); File.Delete(old); File.Move(x, old); undo.Push(() => File.Move(old, x)); }
                        beforeStep(); File.Move(x + ".neu", x); undo.Push(() => File.Delete(x));
                    }

                    row(Localization.T("Creating shortcuts …", "Verknüpfungen werden angelegt …")); var left = new List<string> { LinkStart }; if (desktop) left.Add(LinkDesktop);
                    foreach (var l in new[] { LinkStart, LinkDesktop })
                    {
                        var x = l; if (!left.Contains(x) && !Shortcut.PointsTo(x, exe)) continue;
                        var before = File.Exists(x) ? File.ReadAllBytes(x) : null; beforeStep();
                        undo.Push(() => { if (before == null) File.Delete(x); else File.WriteAllBytes(x, before); });
                        if (left.Contains(x)) { Directory.CreateDirectory(Path.GetDirectoryName(x)); Shortcut.Write(x, exe); } else File.Delete(x);
                    }

                    row(Localization.T("Adding WUT to “Installed apps” …", "WUT wird unter „Installierte Apps“ eingetragen …"));
                    var existed = RegistryAccess.Exists(Key); var remember = Values.Select(n => new { N = n, W = RegistryAccess.ReadRaw(Key, n) }).ToList();
                    undo.Push(() => { foreach (var m in remember) if (m.W == null) RegistryAccess.DeleteValue(Key, m.N); else RegistryAccess.WriteRaw(Key, m.N, m.W); if (!existed) RegistryAccess.DeleteEmpty(Key); });
                    var texts = new Dictionary<string, string>
                    {
                        { "DisplayName", Project.Name }, { "Publisher", "nilszh" }, { "DisplayIcon", exe }, { "InstallLocation", o }, { "UninstallString", "\"" + gone + "\"" }, { "QuietUninstallString", "\"" + gone + "\" /S" }, { "URLInfoAbout", SelfUpdate.Page },
                        { "InstallDate", DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) }, /* Windows demands this form. */ { Shortcuts, string.Join("|", left) }, { CreatedItems, string.Join("|", createdItems) }, { "DisplayVersion", Version.ToString() }
                    };
                    var numbers = new Dictionary<string, int> { { "EstimatedSize", Installation.SizeKB(o) }, { "NoModify", 1 }, { "NoRepair", 1 }, { "VersionMajor", Version.Major }, { "VersionMinor", Version.Minor } };
                    foreach (var n in Values) { beforeStep(); if (numbers.ContainsKey(n)) RegistryAccess.Write(Key, n, numbers[n], RegistryValueKind.DWord); else RegistryAccess.Write(Key, n, texts[n], RegistryValueKind.String); }
                    beforeStep();
                }
                catch (Exception x)
                {
                    Log.Write("Setup: " + x); var isOpen = 0;
                    while (undo.Count > 0) try { undo.Pop()(); } catch (Exception y) { isOpen++; Log.Write("Setup: " + y); }
                    if (isOpen > 0) throw new ExitCodeException(ExitCodes.Error, x.Message + "\n\nNot everything could be put back. Please run the setup again.", x.Message + "\n\nNicht alles ließ sich zurückstellen. Bitte führe das Setup noch einmal aus.");
                    throw;
                }
                foreach (var d in new[] { exe, gone }) try { File.Delete(d + ".alt"); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                Log.Write("Setup: OK"); return o;
            }
        }

        // ---------- Uninstall ----------
        static readonly List<string> afterwards = new List<string>(); // folders that can only go when this program has ended
        // Where WUT is installed. Without an entry under "Installed apps" the folder that contains Uninstall.exe counts.
        public static string Target(string argument)
        {
            string o = null; try { o = argument == null ? null : Path.GetFullPath(argument).TrimEnd('\\'); } catch (ArgumentException) { } catch (NotSupportedException) { } catch (PathTooLongException) { }
            var present = Installation.Folder; /* even if the files are already missing */ if (argument == null) o = present ?? Path.GetDirectoryName(OwnItems);
            if (o == null || !(Installation.Same(present, o) || IsOwn(o))) throw new ExitCodeException(argument == null ? ExitCodes.NotThere : ExitCodes.Details, "WUT is not installed" + (argument == null ? "." : " in this folder."), "WUT ist " + (argument == null ? "nicht installiert." : "in diesem Ordner nicht installiert."));
            return o;
        }

        // Removes only what the setup has created. Returns true if the folder stays because of foreign files.
        public static bool Remove(string o, bool data, Action<string> row)
        {
            using (Take())
            {
                Log.Write("Uninstall: " + o); row(Localization.T("Removing WUT …", "WUT wird entfernt …"));
                var exe = Path.Combine(o, Installation.ExeName); var gone = Path.Combine(o, Installation.UninstallName); var here = Installation.Is(o);
                var left = here ? (RegistryAccess.Read(Key, Shortcuts) as string ?? "").Split('|').Where(x => x != "").ToList() : new List<string> { LinkStart, LinkDesktop };
                var folder = here ? (RegistryAccess.Read(Key, CreatedItems) as string ?? "").Split('|').Where(x => x != "").ToList() : new List<string> { o };
                // The .exe first: if it does not go, nothing has changed yet. The entry in Windows disappears late so that a second attempt stays possible.
                foreach (var d in new[] { exe, exe + ".alt", exe + ".neu", gone + ".alt", gone + ".neu" }) { beforeStep(); if (File.Exists(d)) File.Delete(d); }
                foreach (var l in left) { beforeStep(); if (Shortcut.PointsTo(l, exe)) File.Delete(l); }
                if (data) { row(Localization.T("Deleting settings and backups …", "Einstellungen und Sicherungen werden gelöscht …")); DeleteData(); }
                var self = Installation.Same(gone, OwnItems); if (!self) { beforeStep(); if (File.Exists(gone)) File.Delete(gone); }
                if (here) { beforeStep(); foreach (var n in Values) RegistryAccess.DeleteValue(Key, n); RegistryAccess.DeleteEmpty(Key); }
                if (self) afterwards.AddRange(new[] { gone }.Concat(folder)); else foreach (var d in folder) RemoveIfEmpty(d);
                return Directory.Exists(o) && Directory.EnumerateFileSystemEntries(o).Any(x => !(self && Installation.Same(x, gone)));
            }
        }
        static void RemoveIfEmpty(string d) { try { if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

        // Everything WUT has stored for this account, under the former name too. Backups of other accounts stay. Files only if their name comes from WUT.
        static void DeleteData()
        {
            Log.Off = true; var self = WindowsIdentity.GetCurrent().User.Value; string remainder;
            for (int i = 0; i < DataLocations.Length; i++)
            {
                beforeStep(); var location = DataLocations[i]; using (var w = RegistryAccess.Root(location + Migration.Marker, out remainder)) w.DeleteSubKeyTree(remainder, false);
                if (i < 2) { using (var w = RegistryAccess.Root(location, out remainder)) w.DeleteSubKeyTree(remainder, false); continue; }
                using (var w = RegistryAccess.Root(location + @"\Sicherung\" + self, out remainder)) w.DeleteSubKeyTree(remainder, false);
                if (RegistryAccess.DeleteEmpty(location + @"\Sicherung")) RegistryAccess.DeleteEmpty(location);
            }
            foreach (var name in new[] { Project.Name, Project.FormerName })
            {
                var o = Path.Combine(Local, name);
                foreach (var m in new Dictionary<string, string> { { "Logs", @"^\d\d-\d\d-\d{4}_\d\d-\d\d-\d\d\.log$" }, { "Icons", @"^[0-9A-Fa-f]{32}\.img$" }, { "Startup", @"^start-[0-9A-Fa-f]{32}$" } })
                {
                    var u = new DirectoryInfo(Path.Combine(o, m.Key)); if (!u.Exists || (u.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    beforeStep(); foreach (var f in u.GetFiles().Where(f => Regex.IsMatch(f.Name, m.Value))) try { f.Attributes = FileAttributes.Normal; f.Delete(); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                    RemoveIfEmpty(u.FullName);
                }
                RemoveIfEmpty(o);
            }
        }

        // A running .exe cannot delete itself. PowerShell does that as soon as this program has ended: the one file and empty folders, nothing else.
        public static void Finish()
        {
            if (afterwards.Count == 0) return;
            var list = Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join("|", afterwards)));
            var s = "$l=[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('" + list + "')).Split('|');$p=Get-Process -Id " + Process.GetCurrentProcess().Id + " -ErrorAction SilentlyContinue;if($p){[void]$p.WaitForExit(60000)}\n"
                + "for($i=0;$i -lt 40 -and [IO.File]::Exists($l[0]);$i++){try{[IO.File]::Delete($l[0])}catch{Start-Sleep -Milliseconds 250}}\nforeach($d in ($l|Select-Object -Skip 1)){try{[IO.Directory]::Delete($d)}catch{}}";
            using (Process.Start(new ProcessStartInfo(Runner.System32(@"WindowsPowerShell\v1.0\powershell.exe"), "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(s))) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory })) { }
        }

        // ---------- Language ----------
        // Preselection by the language of Windows. When uninstalling, what is set in WUT counts first.
        public static bool German(bool gone, string windows) { var s = gone ? ValueStore.Read(DataLocations[0], "Sprache") : null; return s != null ? s == "de" : windows == "de"; }
        // Passes the chosen language on to a fresh WUT. If WUT already has settings, under the former name too, everything stays as it is.
        public static void RememberLanguage() { if (!RegistryAccess.Exists(DataLocations[0]) && !RegistryAccess.Exists(DataLocations[1])) ValueStore.Write(DataLocations[0], "Sprache", Localization.German ? "de" : "en"); }

        // ---------- Start ----------
        [STAThread]
        public static int Main(string[] args) { try { return Run(args); } finally { Finish(); } }
        internal static int Run(string[] args)
        {
            Environment.CurrentDirectory = Environment.SystemDirectory; // otherwise our own process would hold the folder
            Localization.German = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de"; var silent = args.Any(x => x.Equals("/S", StringComparison.OrdinalIgnoreCase));
            try
            {
                var a = SetupArguments.Read(args, OwnItems); Localization.German = German(a.Uninstall, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
                if (!a.Silent) return SetupWindow.Show(a);
                if (a.Uninstall) Remove(Target(a.Folder), false, z => { }); else Install(a.Folder ?? Existing ?? DefaultValue, DesktopDefault, z => { });
                return ExitCodes.Good;
            }
            catch (Exception x)
            {
                Log.Write("Setup: " + x);
                if (!silent) System.Windows.MessageBox.Show(x.Message, Project.Name, System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
                return x is ExitCodeException ? ((ExitCodeException)x).Value : ExitCodes.Error;
            }
        }
    }
}
