// Search for leftovers after uninstalling. Everything is in its own temp folder and under HKCU\Software\WUT-Test, the programs are invented.
// Services and firewall rules are only sample keys, the restore point is simulated, tasks are not created.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;

namespace WinUtilityTools
{
    public static partial class Tests
    {
        const string RB = B + @"\Reste";
        static LeftoverLocations SampleLocations(string o)
        {
            Func<string, bool, bool, LeftoverLocations.Location> location = (p, b, g) => new LeftoverLocations.Location { FullPath = p, User = b, Programs = g };
            return new LeftoverLocations
            {
                Folder = new[] { location(o + @"\PF", false, true), location(o + @"\Daten", false, false), location(o + @"\Local", true, false), location(o + @"\Roaming", true, false) }, Shortcuts = new[] { o + @"\Start" },
                Software = new[] { location(RB + @"\HKCU", true, false), location(RB + @"\HKLM", false, false) }, AppPaths = new[] { RB + @"\AppPaths" }, Services = RB + @"\Dienste", Rules = RB + @"\Regeln",
                Startup = new[] { new StartupLocation { FullPath = RB + @"\Run", Approval = RB + @"\Frei", Source = () => "Probe" }, new StartupLocation { Folder = o + @"\Start\Autostart", Approval = RB + @"\Frei", Source = () => "Probe" } }
            };
        }
        static ArpEntry Arp(string key, string name, string company = "", string location = "", string gone = "", string icon = null, bool user = false) { return new ArpEntry { Arp = (user ? @"ARP\User\X64\" : @"ARP\Machine\X64\") + key, Name = name, Version = "1.0", Vendor = company, Location = location, Gone = gone, Icon = icon }; }
        static Trace Remembered(params ArpEntry[] e) { return Leftovers.Remember(InstalledApps.List(e)[0], e); }
        static void FilePath(string p, string content = "x") { Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllText(p, content); }
        static void Junction(string link, string target) { Is(Runner.Start(Runner.System32("cmd.exe"), "/c mklink /J \"" + link + "\" \"" + target + "\"", null).Code == 0, "junction created"); }
        static string Throws(Action a) { try { a(); return null; } catch (OperationCanceledException) { return "abgebrochen"; } catch (Exception x) { return x.Message; } }

        static void LeftoverSearch()
        {
            var o = Path.Combine(Leftovers.Normal(Path.GetTempPath()), "wut-reste-" + Guid.NewGuid().ToString("N").Substring(0, 8)); foreach (var x in new[] { "PF", "Daten", "Local", "Roaming", @"Start\Autostart" }) Directory.CreateDirectory(o + "\\" + x);
            var service = Leftovers.serviceGone; var rule = Leftovers.ruleGone; var all = Leftovers.all; var bin = Leftovers.toRecycleBin; var storage = Startup.Storage; Startup.Storage = o + @"\Ablage";
            Leftovers.serviceGone = n => { using (var k = Registry.CurrentUser.OpenSubKey(RB.Substring(5) + @"\Dienste", true)) k.DeleteSubKeyTree(n); }; Leftovers.ruleGone = n => RegistryAccess.DeleteValue(RB + @"\Regeln", n); Leftovers.all = () => new List<ArpEntry>(); Leftovers.toRecycleBin = p => { throw new InvalidOperationException("No recycle bin in the test."); };
            try { LeftoverNames(); LeftoverBlocks(); LeftoverHits(o); LeftoverNeighbors(o); LeftoverLinked(o); LeftoverBackup(o); LeftoverCancel(o); LeftoverDelete(o); LeftoverTasks(); LeftoverBin(o); LeftoverWindow(); LeftoverTree(); LeftoverFiles(o); LeftoverKeys(o); LeftoverLimit(o); LeftoverSelection(o); SilentRemoval(o); RemovalWaiting(o); LeftoverQuiet(o); }
            finally
            {
                Leftovers.serviceGone = service; Leftovers.ruleGone = rule; Leftovers.all = all; Leftovers.toRecycleBin = bin; Startup.Storage = storage;
                foreach (var l in new[] { @"\Local\Kreuzfirma", @"\PF\Kreuzprobe", @"\Halt\Link" }) if (Directory.Exists(o + l) && (File.GetAttributes(o + l) & FileAttributes.ReparsePoint) != 0) Directory.Delete(o + l); // only the link
                Directory.Delete(o, true);
            }
        }

        static void LeftoverNames()
        {
            Func<string, bool, string> w = (s, v) => Leftovers.Core(string.Concat(Leftovers.Words(s, v)));
            Is(w("Probe Studio 5.0.1", false) == "probestudio" && w("Notepad++ (64-bit x64)", false) == "notepad++" && w("7-Zip 24.09 (x64)", false) == "7zip" && w("Paint.NET", false) == "paintnet" && w("2048 Probe", false) == "2048probe" && w("Probe 4.2", true) == "probe4.2", "name without version and architecture");
            Is(string.Join(" ", Leftovers.Vendor("Probe Werke GmbH")) == "Probe Werke" && string.Concat(Leftovers.Vendor("Probe, Inc.")).Trim(',') == "Probe", "vendor without legal form");
            foreach (var x in new[] { "Update", "Player", "App", "VLC", "Git", "123456", "", "Launcher", "Microsoft" }) Is(!Leftovers.Usable(Leftovers.Core(x)), "too short or too general: " + x); Is(Leftovers.Usable("probestudio"), "usable name");
            Is(Leftovers.ProgramFile("\"C:\\P a\\x.exe\" /S") == @"C:\P a\x.exe" && Leftovers.ProgramFile(@"C:\P a\x.exe /S") == @"C:\P a\x.exe" && Leftovers.ProgramFile(@"C:\P a\x.exe") == @"C:\P a\x.exe", "file at the start of a command");
        }

        static void LeftoverBlocks()
        {
            Func<Environment.SpecialFolder, string> f = LeftoverLocations.FullPath; var s = new BlockList(); var win = f(Environment.SpecialFolder.Windows); var c = Path.GetPathRoot(win); var pf = f(Environment.SpecialFolder.ProgramFiles); var pf32 = f(Environment.SpecialFolder.ProgramFilesX86); var pd = f(Environment.SpecialFolder.CommonApplicationData); var self = f(Environment.SpecialFolder.UserProfile); var local = f(Environment.SpecialFolder.LocalApplicationData); var roam = f(Environment.SpecialFolder.ApplicationData);
            var closed = new List<string> { null, "", "C:", c, "\"" + c + "\"", @"\\server\freigabe\x", "relativ", @"C:x", win, win + @"\System32", win.ToUpperInvariant() + @"\Temp\x", pf, pf + "\\", pf.ToLowerInvariant(), pf.Replace('\\', '/'), pf + @"\Probe\..", pf + @"\Probe\..\..\Windows", pf + @"\.", @"\\?\" + pf, pf32, pf + @"\Common Files", pf + @"\Common Files\Probe", pf32 + @"\Common Files\Probe", pf + @"\Windows Defender", pf + @"\WindowsApps\x", pf + @"\Microsoft Office", pf32 + @"\Microsoft\Edge", pd, pd + @"\Microsoft\x", pd + @"\Package Cache\{x}", self, Path.GetDirectoryName(self), Path.GetDirectoryName(self) + @"\Public\x", Path.GetDirectoryName(self) + @"\wut-anderer\AppData\Local\Probe", self + @"\Documents\Probe", self + @"\Desktop", self + @"\Downloads\Probe", self + @"\Saved Games\Probe", self + @"\AppData", local, local + @"\Programs", local + @"\Temp", local + @"\Microsoft\x", local + @"\Packages\x", LeftoverLocations.LocalLow, roam, roam + @"\Microsoft\Windows", f(Environment.SpecialFolder.StartMenu), f(Environment.SpecialFolder.Programs), f(Environment.SpecialFolder.Startup), f(Environment.SpecialFolder.CommonDesktopDirectory), c + "$Recycle.Bin\\x", c + "System Volume Information", c + "Windows.old\\x", AppLocation.Data, AppLocation.PerPc, AppLocation.Folder, "%ProgramFiles%", "%windir%\\x" };
            foreach (var x in closed) Is(s.Closed(Leftovers.Normal(x)), "blocked: " + (x ?? "null"));
            var brief = Runner.Start(Runner.System32("cmd.exe"), "/c for %I in (\"" + pf + "\") do @echo %~sI", null).Text.Trim(); Is(Leftovers.Normal(brief).Equals(pf, StringComparison.OrdinalIgnoreCase) && s.Closed(Leftovers.Normal(brief)) && s.Closed(Leftovers.Normal(brief + @"\Common Files")), "short name: " + brief);
            foreach (var x in new[] { pf + @"\Probe Studio", pf32 + @"\Probe\Studio", pd + @"\Probe Studio", local + @"\Probe Studio", local + @"\Programs\Probe Studio", roam + @"\Probe Studio", c + "ProbeStudio" }) Is(!s.Closed(Leftovers.Normal(x)), "not blocked: " + x);
            var o = LeftoverLocations.Real(); const string h = @"HKLM\SOFTWARE", u = @"HKCU\Software";
            foreach (var x in new[] { "", null, "Microsoft", @"Microsoft\Windows", "Classes", @"Classes\CLSID", "Policies", "WOW6432Node", @"wow6432node\Probe", "Win Utility Tools", "Windows Probe", @"Probe\a\b", @"Probe\", @"\Probe", "RegisteredApplications" }) Is(BlockList.KeyClosed(h, x, o) && BlockList.KeyClosed(u, x, o), "key blocked: " + x);
            Is(BlockList.KeyClosed(@"HKLM\SYSTEM", "Probe", o) && BlockList.KeyClosed("HKLM", "SOFTWARE", o), "foreign root blocked"); Is(!BlockList.KeyClosed(h, "Probe", o) && !BlockList.KeyClosed(u, @"Probe\Studio", o) && !BlockList.KeyClosed(o.AppPaths[1], "probe.exe", o) && BlockList.KeyClosed(o.AppPaths[1], @"probe.exe\x", o), "key allowed");
            // An entry with such a place leads to nothing, even if its name fits.
            foreach (var x in new[] { c, pf, win, self, pf + @"\Common Files" }) { var l = Leftovers.Search(new[] { Remembered(Arp("a", Path.GetFileName(x) == "" ? "drive C" : Path.GetFileName(x), "", x)) }, new LeftoverLocations(), new List<ArpEntry>(), () => { }); Is(l.Count == 0, "install folder " + x + " is not a match"); }
        }

        static string Show(List<Leftover> l, string o) { return string.Join("; ", l.Select(r => r.Kind + (r.Safe ? "! " : "? ") + r.FullPath.Replace(o, "").Replace(RB, "")).OrderBy(x => x, StringComparer.Ordinal)); }
        static List<Leftover> Lookup(string o, Trace s, params ArpEntry[] others) { return Seen(Leftovers.Search(new[] { s }, SampleLocations(o), others.ToList(), () => { })); }
        // As in the window: how everything looks is remembered right after the search.
        static List<Leftover> Seen(List<Leftover> l) { foreach (var r in l) Leftovers.Look(r, () => { }); return l; }

        static void LeftoverHits(string o)
        {
            var target = o + @"\PF\Probewerk\Probe Studio"; FilePath(target + @"\studio.exe"); FilePath(target + @"\unins000.exe"); FilePath(o + @"\Roaming\Probe Studio\einstellung.txt"); FilePath(o + @"\Local\Probewerk\Probe Studio\x"); FilePath(o + @"\Local\Probe Studio Plus\x"); FilePath(o + @"\Daten\Mein Probe Studio\x"); FilePath(o + @"\Local\Update\x");
            var e = Arp("ps", "Probe Studio 5.0.1", "Probewerk GmbH", target + "\\", "\"" + target + "\\unins000.exe\"", target + @"\studio.exe"); var s = Remembered(e);
            Is(s.Folder.SequenceEqual(new[] { target }) && s.Exes.Contains("studio") && !s.UserOnly, "remembered before"); Is(Lookup(o, s, e).Count == 0, "entry still there: no search");
            RegistryAccess.Write(RB + @"\HKCU\Probe Studio", "a", 1, RegistryValueKind.DWord); RegistryAccess.Write(RB + @"\HKLM\Probewerk\Probe Studio", "a", 1, RegistryValueKind.DWord); RegistryAccess.Write(RB + @"\HKLM\Probe Studio Plus", "a", 1, RegistryValueKind.DWord);
            RegistryAccess.Write(RB + @"\AppPaths\studio.exe", "", target + @"\studio.exe", RegistryValueKind.String); RegistryAccess.Write(RB + @"\AppPaths\fremd.exe", "", o + @"\PF\Fremd\fremd.exe", RegistryValueKind.String);
            RegistryAccess.Write(RB + @"\Run", "Studio", "\"" + target + "\\studio.exe\" -auto", RegistryValueKind.String); RegistryAccess.Write(RB + @"\Run", "Fremd", "\"" + target + "\\..\\..\\Fremd\\x.exe\"", RegistryValueKind.String); RegistryAccess.Write(RB + @"\Run", "Aehnlich", "\"" + target + " Plus\\x.exe\"", RegistryValueKind.String);
            RegistryAccess.Write(RB + @"\Dienste\StudioDienst", "ImagePath", target + @"\dienst.exe -k", RegistryValueKind.ExpandString); RegistryAccess.Write(RB + @"\Dienste\StudioDienst", "Type", 16, RegistryValueKind.DWord); RegistryAccess.Write(RB + @"\Dienste\StudioDienst", "ObjectName", "LocalSystem", RegistryValueKind.String);
            RegistryAccess.Write(RB + @"\Dienste\StudioTreiber", "ImagePath", @"\??\" + target + @"\t.sys", RegistryValueKind.ExpandString); RegistryAccess.Write(RB + @"\Dienste\StudioTreiber", "Type", 1, RegistryValueKind.DWord); RegistryAccess.Write(RB + @"\Dienste\Fremd", "ImagePath", @"C:\Windows\System32\svchost.exe -k x", RegistryValueKind.ExpandString);
            RegistryAccess.Write(RB + @"\Regeln", "{11111111-1111-1111-1111-111111111111}", "v2.31|Action=Allow|App=" + target + @"\studio.exe|Name=Probe|", RegistryValueKind.String); RegistryAccess.Write(RB + @"\Regeln", "{2}", @"v2.31|Action=Allow|App=System|Name=Probe|", RegistryValueKind.String);
            Directory.CreateDirectory(o + @"\Start\Probe"); File.WriteAllBytes(o + @"\Start\Probe\Studio.lnk", Link(0, null, target + @"\studio.exe")); File.WriteAllBytes(o + @"\Start\Fremd.lnk", Link(0, null, o + @"\PF\Fremd\x.exe")); File.WriteAllBytes(o + @"\Start\Autostart\Studio.lnk", Link(0, null, target + @"\studio.exe"));
            var l = Lookup(o, s); var expected = @"Autostart! \Run\Studio; Autostart! \Start\Autostart\Studio.lnk; Dienst! \Dienste\StudioDienst; Dienst! \Dienste\StudioTreiber; Ordner! \PF\Probewerk\Probe Studio; Ordner? \Local\Probewerk; Ordner? \Local\Probewerk\Probe Studio; Ordner? \PF\Probewerk; Ordner? \Roaming\Probe Studio; Regel! {11111111-1111-1111-1111-111111111111} → \PF\Probewerk\Probe Studio\studio.exe; Schluessel! \AppPaths\studio.exe; Schluessel? \HKCU\Probe Studio; Schluessel? \HKLM\Probewerk; Schluessel? \HKLM\Probewerk\Probe Studio; Verknuepfung! \Start\Probe\Studio.lnk";
            Is(Show(l, o) == expected, "matches: " + Show(l, o)); Is(l.Where(r => r.ShowOnly != null).Select(r => r.Sub).SequenceEqual(new[] { "StudioTreiber" }), "drivers are only shown"); Is(l.All(r => !string.IsNullOrEmpty(r.Reason()) && r.KindName != ""), "every find with a reason");
            Is(Throws(() => Leftovers.Search(new[] { s }, SampleLocations(o), new List<ArpEntry>(), () => { throw new OperationCanceledException(); })) == "abgebrochen", "search can be cancelled");
            // With the portable kind the backup is in a file that anybody can change.
            var baseDir = BackupStore.BaseDir; try { BackupStore.BaseDir = ValueStore.Prepare + o + @"\p"; Is(Lookup(o, s).Where(r => r.Kind == LeftoverKind.Dienst || r.Kind == LeftoverKind.Regel).All(r => r.ShowOnly != null), "portable: only show services and rules"); } finally { BackupStore.BaseDir = baseDir; }
            // An entry only under HKCU never leads to protected places.
            var b = Remembered(Arp("ps", "Probe Studio 5.0.1", "Probewerk GmbH", target, "", null, true)); Is(b.UserOnly && Show(Lookup(o, b), o) == @"Ordner? \Local\Probewerk; Ordner? \Local\Probewerk\Probe Studio; Ordner? \Roaming\Probe Studio; Schluessel? \HKCU\Probe Studio", "user entry stays with the user: " + Show(Lookup(o, b), o));
            var pf = LeftoverLocations.FullPath(Environment.SpecialFolder.ProgramFiles) + @"\WUT Probeopfer"; var both = Remembered(Arp("m", "Doppelt", "", target), Arp("b", "Doppelt", "", pf, "\"" + pf + "\\weg.exe\"", pf + @"\x.exe", true)); Is(!both.UserOnly && both.Folder.SequenceEqual(new[] { target }) && both.Alongside.Count == 0, "the user entry next to it names no protected folder: " + string.Join("|", both.Folder.Concat(both.Alongside)));
            // Generic names and collective folders
            Is(Lookup(o, Remembered(Arp("u", "Update", "")) ).Count == 0, "general name results in nothing"); FilePath(o + @"\Sammlung\anderes\y.exe"); FilePath(o + @"\Sammlung\x.exe"); File.WriteAllBytes(o + @"\Start\Sammlung.lnk", Link(0, null, o + @"\Sammlung\anderes\y.exe"));
            Is(Show(Lookup(o, Remembered(Arp("z", "Zauberding", "", o + @"\Sammlung"))), o) == @"Ordner? \Sammlung; Verknuepfung? \Start\Sammlung.lnk", "collective folder is unsafe");
            // Even if the program or its file is named like the collective folder: generic and too short names are never safe.
            foreach (var n in new[] { "Tools", "Games", "Abc" })
            {
                FilePath(o + @"\Sammel\" + n + @"\" + n.ToLowerInvariant() + ".exe"); FilePath(o + @"\Sammel\" + n + @"\Fremdes\portabel.exe"); var location = o + @"\Sammel\" + n; var exe = location + @"\" + n.ToLowerInvariant() + ".exe";
                foreach (var name in new[] { n, "Zauberding" }) { var hits = Lookup(o, Remembered(Arp("t", name, "", location, "\"" + exe + "\" /weg", exe))); Is(hits.Count(r => r.FullPath == location) == 1 && hits.All(r => !r.Safe), "general folder name is never safe: " + n + ", " + name + ": " + Show(hits, o)); }
            }
            FilePath(o + @"\Sammel\Zauberding\z.exe"); Is(Lookup(o, Remembered(Arp("t", "Zauberding", "", o + @"\Sammel\Zauberding"))).Any(r => r.Safe && r.FullPath == o + @"\Sammel\Zauberding"), "own name stays safe"); Directory.Delete(o + @"\Sammel", true);
        }

        static void LeftoverNeighbors(string o)
        {
            var target = o + @"\PF\Probewerk\Probe Studio"; var s = Remembered(Arp("ps", "Probe Studio 5.0.1", "Probewerk GmbH", target)); Func<ArpEntry, string> with = a => Show(Lookup(o, s, a), o);
            var company = with(Arp("n", "Ganz Anderes", "Probewerk Inc.")); Is(!company.Contains(@"\Probewerk;") && !company.EndsWith(@"\Probewerk") && company.Contains(@"\Local\Probewerk\Probe Studio") && company.Contains(@"Ordner! \PF\Probewerk\Probe Studio"), "same vendor: only its own, never the folder above: " + company);
            var without = with(Arp("n", "Probewerk Maler", "")); Is(!(without + ";").Contains(@"\Probewerk;"), "vendor only in the name of the other one");
            FilePath(o + @"\Local\Probewerk\Maler\x"); Is(!(with(Arp("n", "Maler", "Jemand")) + ";").Contains(@"\Local\Probewerk;"), "another program is in the vendor folder"); Directory.Delete(o + @"\Local\Probewerk\Maler", true);
            Is(!(with(Arp("n", "Nachbar", "", o + @"\PF\Probewerk\Nachbar")) + ";").Contains(@"\PF\Probewerk;"), "another program is inside");
            foreach (var a in new[] { Arp("n", "Nachbar", "", target), Arp("n", "Nachbar", "", target + @"\plugin"), Arp("n", "Nachbar", "", "", "\"" + target + "\\weg.exe\" /x"), Arp("n", "Nachbar", "", "", "rundll32.exe \"" + target + "\\a.dll\",Weg"), Arp("n", "Nachbar", "", "", "", target + @"\n.exe"), Arp("n", "Nachbar", "", o + @"\PF\Probewerk") })
                Is(!with(a).Contains("!"), "folder is still needed: " + a.Location + a.Gone + a.Icon + ": " + with(a));
            Is(with(Arp("n", "Nachbar", "", Path.GetPathRoot(o))).Contains(@"Ordner! \PF\Probewerk\Probe Studio"), "a nonsensical place of the neighbor does not block everything");
            var name = with(Arp("n", "Probe Studio 4.9", "Probewerk GmbH")); Is(!name.Contains("?"), "other version still there: no name matches: " + name); Is(with(Arp("neu", "Probe Studio 5.0.1", "x")) == "", "installed again under a different key");
        }

        static void LeftoverLinked(string o)
        {
            var remote = o + @"\Fern"; FilePath(remote + @"\Kreuzding\wichtig.txt"); Junction(o + @"\Local\Kreuzfirma", remote); Junction(o + @"\PF\Kreuzprobe", remote + @"\Kreuzding");
            Is(Lookup(o, Remembered(Arp("k", "Kreuzding", "Kreuzfirma"))).Count == 0, "junction is not entered"); Is(Lookup(o, Remembered(Arp("k", "Kreuzprobe", "", o + @"\PF\Kreuzprobe"))).Count == 0 && Lookup(o, Remembered(Arp("k", "Kreuzding", "", o + @"\Local\Kreuzfirma\Kreuzding"))).Count == 0, "install folder is a junction or lies behind one");
            Is(Leftovers.Measure(o + @"\Local", () => { }) < 100 && Leftovers.HasLink(o + @"\Local\Kreuzfirma\Kreuzding") && !Leftovers.HasLink(remote), "junction detected");
            foreach (var p in new[] { o + @"\Local\Kreuzfirma\Kreuzding", o + @"\PF\Kreuzprobe", LeftoverLocations.FullPath(Environment.SpecialFolder.ProgramFiles), Path.GetPathRoot(o) }.Where(x => Leftovers.In(x, o) || new BlockList().Closed(Leftovers.Normal(x)))) Is(Throws(() => RecycleBin.Put(p)) != null, "recycle bin refuses: " + p); Is(File.Exists(remote + @"\Kreuzding\wichtig.txt"), "target of the junction intact");
            // While WUT is deleting, the path cannot be swapped.
            FilePath(o + @"\Halt\a\b\x.txt"); using (new RecycleBin.Hold(o + @"\Halt\a\b"))
            {
                Is(Throws(() => Directory.Move(o + @"\Halt\a", o + @"\Halt\c")) != null && Throws(() => Directory.Move(o + @"\Halt", o + @"\Halt2")) != null, "folders above are held"); Directory.Move(o + @"\Halt\a\b", o + @"\Halt\b"); Is(Throws(() => Directory.Delete(o + @"\Halt\a", true)) != null && Directory.Exists(o + @"\Halt\a"), "the innermost one cannot be emptied");
            }
            Is(Directory.GetFiles(o + @"\Halt\a").Length == 0, "own file is gone again"); Junction(o + @"\Halt\Link", remote); Is(Throws(() => { using (new RecycleBin.Hold(o + @"\Halt\Link\Kreuzding")) { } }) != null, "holding notices the junction");
        }

        // Every kind of value, unknown and faulty ones too, plus empty names and subkeys.
        static string Image(string path)
        {
            string remainder; var z = new List<string>(); using (var w = RegistryAccess.Root(path, out remainder)) using (var k = w.OpenSubKey(remainder))
            {
                if (k == null) return null; foreach (var n in k.GetValueNames().OrderBy(x => x, StringComparer.Ordinal)) z.Add(n + "=" + RegistryAccess.ReadRaw(path, n).Stamp);
                foreach (var n in k.GetSubKeyNames().OrderBy(x => x, StringComparer.Ordinal)) z.Add("[" + n + "]" + Image(path + "\\" + n));
            }
            return string.Join("\n", z);
        }
        static void LeftoverBackup(string o)
        {
            var p = RB + @"\HKCU\Sicherprobe"; var locations = SampleLocations(o); var everything = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray();
            for (int kind = 0; kind <= 11; kind++) if (kind != 6) RegistryAccess.WriteRaw(p + @"\Arten", "kind " + kind, new RawValue { Kind = kind, Data = everything.Take(kind * 7 + 1).ToArray() }); RegistryAccess.WriteRaw(p, "", new RawValue { Kind = 1, Data = new byte[] { 65, 0, 66 } }); RegistryAccess.WriteRaw(p, "ohne Daten", new RawValue { Kind = 3, Data = new byte[0] }); RegistryAccess.WriteRaw(p, "eigene Art", new RawValue { Kind = 0x12345, Data = everything }); RegistryAccess.WriteRaw(p + @"\tief\ä ß 漢", "Text\"\\<>", new RawValue { Kind = 2, Data = System.Text.Encoding.Unicode.GetBytes("%TEMP%\\ü\0\0rest") });
            foreach (var kind in new[] { 1, 2, 7 }) { RegistryAccess.WriteRaw(p, "ohne Ende", new RawValue { Kind = kind, Data = new byte[] { 65, 0 } }); Is(RegistryAccess.ReadRaw(p, "ohne Ende").Data.Length == 2, "text without a terminator stays exactly the same: kind " + kind); }
            string remainder; using (var w = RegistryAccess.Root(p + @"\leer", out remainder)) w.CreateSubKey(remainder).Dispose();
            using (var k = Registry.CurrentUser.CreateSubKey(p.Substring(5) + @"\Rechte")) { var r = k.GetAccessControl(); r.AddAccessRule(new System.Security.AccessControl.RegistryAccessRule(new System.Security.Principal.SecurityIdentifier("S-1-1-0"), System.Security.AccessControl.RegistryRights.ReadKey, System.Security.AccessControl.AccessControlType.Allow)); k.SetAccessControl(r); }
            Func<string> permissions = () => { using (var k = Registry.CurrentUser.OpenSubKey(p.Substring(5) + @"\Rechte")) return k.GetAccessControl().GetSecurityDescriptorSddlForm(System.Security.AccessControl.AccessControlSections.Access); };
            var before = Image(p); var right = permissions(); var s = Remembered(Arp("s", "Sicherprobe", "")); var l = Lookup(o, s); Is(Show(l, o) == @"Schluessel? \HKCU\Sicherprobe", "sample key found: " + Show(l, o)); string name = null;
            var e = Leftovers.Delete(new List<Trace> { s }, l, locations, n => { name = n; Is(Image(p) == before, "point comes before deleting"); }, z => { }); Is(e.Gone == 1 && e.Error.Count == 0 && !RegistryAccess.Exists(p) && name.Contains("Sicherprobe"), "key deleted: " + string.Join("|", e.Error));
            var v = BackupStore.History()[0]; var id = v.Schluessel.Substring(2); Is(v.Name == p && v.Schluessel.StartsWith(Leftovers.Ident) && v.Art == T("Leftover deleted", "Rest gelöscht"), "is in the history"); RegistryAccess.Write(p, "ohne Daten", 1, RegistryValueKind.DWord); Is(Throws(() => Leftovers.Fetch(id, locations)) != null && Convert.ToInt32(RegistryAccess.Read(p, "ohne Daten")) == 1 && Image(p + @"\Arten") != null && Leftovers.BackedUp(id) != null, "existing things are not overwritten"); using (var k = Registry.CurrentUser.OpenSubKey(RB.Substring(5) + @"\HKCU", true)) k.DeleteSubKeyTree("Sicherprobe");
            Is(MainWindow.ItemRestoreLeftover(id, v.Name, Leftovers.BackedUp(id)).Restart == null, "item for bringing back"); Leftovers.Fetch(id, locations); Is(Image(p) == before && permissions() == right, "all kinds of values and rights brought back exactly"); Is(Leftovers.BackedUp(id) == null && Throws(() => Leftovers.Fetch(id, locations)) != null, "backup is used up");

            // After a garbage collection .NET can write the same fields in another order from the second time on. That is no faulty backup.
            for (int i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); } Json.Read<LeftoverBackup>("{\"Rechte\":null,\"Konto\":null,\"Schluessel\":null}"); e = Leftovers.Delete(new List<Trace> { s }, l, locations, n => { }, z => { }); Is(e.Gone == 1 && e.Error.Count == 0, "order of the fields does not matter: " + string.Join("|", e.Error));
            if (e.Gone == 1) Leftovers.Fetch(BackupStore.History()[0].Schluessel.Substring(2), locations); Is(Image(p) == before, "brought back after another order of the fields");

            // A modified backup writes nowhere else.
            foreach (var x in new[] { new LeftoverBackup { Art = "Schluessel", Wurzel = B, Unter = "Woanders" }, new LeftoverBackup { Art = "Schluessel", Wurzel = RB + @"\HKCU", Unter = @"Microsoft\x" }, new LeftoverBackup { Art = "Dienst", Wurzel = B, Unter = "Woanders" }, new LeftoverBackup { Art = "Schluessel", Wurzel = RB + @"\HKCU", Unter = "Gut" } }) { x.Schluessel = new List<KeyOld> { new KeyOld { Unter = x.Unter == "Gut" ? "Woanders" : x.Unter } }; BackupStore.Put("rest-boese", x); Is(Throws(() => Leftovers.Fetch("rest-boese", locations)) != null && !RegistryAccess.Exists(B + @"\Woanders") && !RegistryAccess.Exists(RB + @"\HKCU\Woanders") && !RegistryAccess.Exists(RB + @"\HKCU\Microsoft"), "invalid backup rejected: " + x.Art + " " + x.Unter); } BackupStore.Delete("rest-boese");

            // If something cannot be backed up, it stays: too large, or a link to another key.
            RegistryAccess.WriteRaw(p, "gross", new RawValue { Kind = 3, Data = new byte[2200000] }); Seen(l); e = Leftovers.Delete(new List<Trace> { s }, l, locations, n => { }, z => { }); Is(e.Gone == 0 && e.Error.Count == 1 && RegistryAccess.ReadRaw(p, "gross").Data.Length == 2200000, "too large for the backup: stays"); RegistryAccess.DeleteValue(p, "gross");
            RegistryAccess.Write(p + @"\tief", "SymbolicLinkValue", "x", RegistryValueKind.String); Seen(l); e = Leftovers.Delete(new List<Trace> { s }, l, locations, n => { }, z => { }); Is(e.Gone == 0 && e.Error.Count == 1 && RegistryAccess.Exists(p + @"\tief\ä ß 漢"), "link in the key: stays"); using (var k = Registry.CurrentUser.OpenSubKey(RB.Substring(5) + @"\HKCU", true)) k.DeleteSubKeyTree("Sicherprobe");
        }

        // The deletion breaks off in the middle, once it can be written back, once it cannot.
        static void LeftoverCancel(string o)
        {
            var p = RB + @"\HKCU\Abbruchprobe"; var locations = SampleLocations(o); foreach (var u in new[] { "a", @"a\innen", "b", "c" }) RegistryAccess.Write(p + "\\" + u, "Wert", u, RegistryValueKind.String); RegistryAccess.Write(p, "oben", 1, RegistryValueKind.DWord);
            var self = System.Security.Principal.WindowsIdentity.GetCurrent().User; Action<string, System.Security.AccessControl.RegistryRights, bool> ban = (path, what, on) =>
            {
                using (var k = Registry.CurrentUser.OpenSubKey(path.Substring(5), RegistryKeyPermissionCheck.ReadWriteSubTree, System.Security.AccessControl.RegistryRights.ReadPermissions | System.Security.AccessControl.RegistryRights.ChangePermissions))
                { var r = k.GetAccessControl(System.Security.AccessControl.AccessControlSections.Access); var rule = new System.Security.AccessControl.RegistryAccessRule(self, what, System.Security.AccessControl.AccessControlType.Deny); if (on) r.AddAccessRule(rule); else r.RemoveAccessRuleSpecific(rule); k.SetAccessControl(r); }
            };
            var s = Remembered(Arp("a", "Abbruchprobe", "")); var traces = new List<Trace> { s }; var l = Lookup(o, s); Is(l.Count == 1, "sample key found"); var history = BackupStore.History().Count; LeftoverResult e; string before;
            // "b" cannot be deleted, "a" is already gone by then and comes back at once.
            ban(p + @"\b", System.Security.AccessControl.RegistryRights.Delete, true);
            try { before = Image(p); Seen(l); e = Leftovers.Delete(traces, l, locations, n => { }, z => { }); } finally { ban(p + @"\b", System.Security.AccessControl.RegistryRights.Delete, false); }
            Is(e.Gone == 0 && e.Error.Count == 1 && Image(p) == before && BackupStore.History().Count == history, "broken off and completely written back: no backup stays: " + string.Join("|", e.Error));
            // Writing back fails too: "a" is missing, the backup has to stay.
            var old = Leftovers.treeGone; Leftovers.treeGone = (w, u) => { using (var k = Registry.CurrentUser.OpenSubKey(p.Substring(5), true)) k.DeleteSubKeyTree("a"); ban(p, System.Security.AccessControl.RegistryRights.CreateSubKey, true); throw new InvalidOperationException("Probe 44."); };
            Seen(l); try { e = Leftovers.Delete(traces, l, locations, n => { }, z => { }); } finally { Leftovers.treeGone = old; ban(p, System.Security.AccessControl.RegistryRights.CreateSubKey, false); }
            var v = BackupStore.History()[0]; var id = (v.Schluessel ?? "x:").Substring(2); Is(e.Gone == 0 && !RegistryAccess.Exists(p + @"\a") && RegistryAccess.Exists(p + @"\b") && BackupStore.History().Count == history + 1 && v.Name == p && v.Schluessel.StartsWith(Leftovers.Ident) && Leftovers.BackedUp(id) != null, "half deleted: backup stays and is in the history");
            Is(e.Error.Single().Contains("Probe 44.") && e.Error.Single().Contains(T("could not be put back completely", "nicht ganz zurückschreiben")) && e.Error.Single().Contains(T("in the history", "im Verlauf")), "both errors are stated: " + e.Error.Single());
            // Adding overwrites nothing that is different by now, and then keeps the backup.
            RegistryAccess.Write(p + @"\b", "Wert", "anders", RegistryValueKind.String); RegistryAccess.Write(p, "neu", 2, RegistryValueKind.DWord); var reason = Throws(() => Leftovers.Fetch(id, locations));
            Is(reason != null && (string)RegistryAccess.Read(p + @"\a\innen", "Wert") == @"a\innen" && (string)RegistryAccess.Read(p + @"\b", "Wert") == "anders" && RegistryAccess.Read(p, "neu") != null && Leftovers.BackedUp(id) != null, "missing things added, deviating ones stay: " + reason);
            var center = Image(p); Is(Throws(() => Leftovers.Fetch(id, locations)) != null && Image(p) == center && Leftovers.BackedUp(id) != null, "nothing more to add: nothing changes");
            // If nothing deviates, everything is back afterwards and the backup is used up.
            RegistryAccess.Write(p + @"\b", "Wert", "b", RegistryValueKind.String); RegistryAccess.DeleteValue(p, "neu"); RegistryAccess.DeleteValue(p + @"\c", "Wert"); using (var k = Registry.CurrentUser.OpenSubKey(p.Substring(5), true)) k.DeleteSubKeyTree("a");
            Leftovers.Fetch(id, locations); Is(Image(p) == before && Leftovers.BackedUp(id) == null, "partly existing key completed"); using (var k = Registry.CurrentUser.OpenSubKey(RB.Substring(5) + @"\HKCU", true)) k.DeleteSubKeyTree("Abbruchprobe");
        }

        static void LeftoverDelete(string o)
        {
            var target = o + @"\PF\Probewerk\Probe Studio"; var locations = SampleLocations(o); var s = Remembered(Arp("ps", "Probe Studio 5.0.1", "Probewerk GmbH", target)); var traces = new List<Trace> { s }; var l = Lookup(o, s); var before = Image(RB); var history = BackupStore.History().Count; var gone = new List<string>(); Func<string, string> bin = x => { gone.Add(x); Directory.Move(x, o + @"\korb" + gone.Count); return ""; };
            Func<string> files = () => string.Join("|", Directory.GetFiles(o, "*", SearchOption.AllDirectories)); var disk = files();
            // Without a point nothing happens.
            var reason = Throws(() => Leftovers.Delete(traces, l, locations, n => { throw new InvalidOperationException("Probe 42."); }, z => { })); Is(reason != null && reason.Contains("Probe 42.") && reason.Contains(T("Nothing was deleted", "nichts gelöscht")) && Image(RB) == before && files() == disk && BackupStore.History().Count == history, "point failed: nothing deleted: " + reason);
            var points = 0; var empty = Leftovers.Delete(traces, new List<Leftover>(), locations, n => points++, z => { }); Is(empty.Gone == 0 && points == 0 && Image(RB) == before, "nothing happens without a selection");
            // While the point is being created, the program is installed again or a neighbor is added.
            Leftovers.all = () => new List<ArpEntry> { Arp("ps", "Probe Studio 5.0.1", "Probewerk GmbH", target) }; var e = Leftovers.Delete(traces, l, locations, n => { }, z => { }); Is(e.Gone == 0 && e.Error.Count > 0 && Image(RB) == before && files() == disk, "installed again: nothing deleted");
            Leftovers.all = () => new List<ArpEntry> { Arp("n", "Nachbar", "", target) }; e = Leftovers.Delete(traces, l.Where(r => r.Safe).ToList(), locations, n => { }, z => { }); Is(e.Gone == 0 && Image(RB) == before && files() == disk, "folder belongs to another one by now: nothing deleted"); Leftovers.all = () => new List<ArpEntry>();
            // The recycle bin accepts nothing: the folders stay, the rest is deleted and can be brought back.
            e = Leftovers.Delete(traces, l.Where(r => r.Safe).ToList(), locations, n => { }, z => { }); Is(e.Gone == 5 && !e.Bin && e.Error.Count == 3 && Directory.Exists(target) && File.Exists(o + @"\Start\Probe\Studio.lnk"), "without a recycle bin folder, shortcut and driver stay: " + e.Gone + ", " + string.Join("|", e.Error));
            Is(!RegistryAccess.Exists(RB + @"\Dienste\StudioDienst") && RegistryAccess.Exists(RB + @"\Dienste\StudioTreiber") && RegistryAccess.ReadRaw(RB + @"\Regeln", "{11111111-1111-1111-1111-111111111111}") == null && RegistryAccess.ReadRaw(RB + @"\Run", "Studio") == null && RegistryAccess.ReadRaw(RB + @"\Run", "Fremd") != null && !RegistryAccess.Exists(RB + @"\AppPaths\studio.exe") && !File.Exists(o + @"\Start\Autostart\Studio.lnk"), "exactly the selection is gone");
            foreach (var v in BackupStore.History().Take(5)) { var id = v.Schluessel.Substring(2); if (v.Schluessel.StartsWith("l:")) Startup.Fetch(id); else { Is(Leftovers.NeedsRestart(Leftovers.BackedUp(id)) == !v.Name.Contains("AppPaths"), "restart only for service and rule"); Leftovers.Fetch(id, locations); } } Is(Image(RB) == before && files() == disk, "everything brought back through the history");
            // If the deletion fails, the entry stays and no backup is left behind.
            var service = Leftovers.serviceGone; Leftovers.serviceGone = n => { throw new InvalidOperationException("Probe 43."); }; history = BackupStore.History().Count; e = Leftovers.Delete(traces, l.Where(r => r.Sub == "StudioDienst").ToList(), locations, n => { }, z => { }); Leftovers.serviceGone = service; Is(e.Gone == 0 && e.Error.Single().Contains("Probe 43.") && Image(RB) == before && BackupStore.History().Count == history, "deletion failed: everything stays");
            // Outer and inner folder chosen: only the outer one is moved.
            var old = Leftovers.toRecycleBin; Leftovers.toRecycleBin = bin; e = Leftovers.Delete(traces, l.Where(r => r.Kind == LeftoverKind.Ordner && r.FullPath.Contains("Probewerk")).ToList(), locations, n => { }, z => { }); Leftovers.toRecycleBin = old; Is(e.Gone == 2 && e.Bin && string.Join("|", gone.OrderBy(x => x, StringComparer.Ordinal)) == o + @"\Local\Probewerk|" + o + @"\PF\Probewerk" && BackupStore.History()[0].Schluessel == null, "folder with its content only once: " + string.Join("|", gone));
            // If the entry drops out of the history, the backup goes too.
            BackupStore.Put("rest-alt", new LeftoverBackup()); BackupStore.Note("Probe", "Probe", Leftovers.Ident + "rest-alt"); for (int i = 0; i < 200; i++) BackupStore.Note("Probe", "Probe", null); Is(Leftovers.BackedUp("rest-alt") == null, "old backup is cleared away");
        }

        static string TaskXml(string who, string action) { return "<?xml version=\"1.0\" encoding=\"UTF-16\"?><Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\"><Principals><Principal id=\"A\">" + who + "</Principal></Principals><Actions Context=\"A\">" + action + "</Actions></Task>"; }
        static void LeftoverTasks()
        {
            const string exec = "<Exec><Command>\"C:\\Probe\\a.exe\"</Command><Arguments>-x</Arguments></Exec>"; Func<string, string, ScheduledTask> a = (w, t) => ScheduledTask.Read(@"\Probe", TaskXml(w, t));
            var i = a("<UserId>S-1-5-21-1-2-3-1001</UserId><LogonType>InteractiveToken</LogonType>", exec); Is(i.Logon == 3 && i.Pinned == null && Leftovers.ProgramFile(i.Commands.Single()) == @"C:\Probe\a.exe", "task of the user"); Is(a("<UserId>S-1-5-18</UserId>", exec).Logon == 5 && a("<GroupId>S-1-5-32-545</GroupId>", exec).Logon == 4, "task of system and group");
            foreach (var x in new[] { "Password", "S4U", "InteractiveTokenOrPassword" }) Is(a("<UserId>S-1-5-21-1-2-3-1001</UserId><LogonType>" + x + "</LogonType>", exec).Pinned != null, "only show: " + x); Is(a("<UserId>S-1-5-18</UserId>", exec + "<ComHandler><ClassId>{00000000-0000-0000-0000-000000000000}</ClassId></ComHandler>").Commands.Count == 0, "task with other content does not count");
            // Windows only checks, nothing is created.
            var self = System.Security.Principal.WindowsIdentity.GetCurrent().User.Value; var name = "WUT-Test-" + Guid.NewGuid().ToString("N"); var good = new LeftoverBackup { Unter = "\\" + name, Anmeldung = 3, Xml = TaskXml("<UserId>" + self + "</UserId><LogonType>InteractiveToken</LogonType>", exec) };
            var f = Throws(() => ScheduledTask.Check(good)); Is(f == null, "Windows would accept the backup: " + f); good.Xml = good.Xml.Replace("<Exec>", "<Falsch>").Replace("</Exec>", "</Falsch>"); Is(Throws(() => ScheduledTask.Check(good)) != null && !ScheduledTask.Exists(good.Unter) && !ScheduledTask.Exists(@"\WUT-Test-gibt-es-nicht\x"), "faulty backup is noticed before");
            Is(Leftovers.ServiceProtected("Probe", 16, "LocalSystem") == null && Leftovers.ServiceProtected("Probe", 32, @"NT AUTHORITY\LocalService") == null && Leftovers.ServiceProtected("Probe", 16, @".\jemand") != null && Leftovers.ServiceProtected("Probe", 2, null) != null && Leftovers.ServiceProtected("a\" & b", 16, null) != null, "which services can be brought back"); Is(Leftovers.RuleValid(@"TCP Query User{1}C:\p\a.exe") && !Leftovers.RuleValid("a' ; b") && !Leftovers.RuleValid("*") && !Leftovers.RuleValid("a’b"), "names of firewall rules");
        }

        // Only moves its own sample files to the real recycle bin and takes them out again right away.
        static void LeftoverBin(string o)
        {
            var h = new RecycleBin.Listener(); Is(h.PreDeleteItem(0, null) < 0 && h.Permanent, "permanent deletion is cancelled"); h = new RecycleBin.Listener(); Is(h.PreDeleteItem(0x80, null) == 0 && !h.Permanent, "recycle bin is allowed");
            var p = o + @"\Korbprobe\Unter"; FilePath(p + @"\a\b.txt", "Probe"); string location = null; var f = Throws(() => location = RecycleBin.Put(p));
            if (f != null) { Console.WriteLine("recycle bin not usable here: " + f); Is(File.Exists(p + @"\a\b.txt"), "without a recycle bin everything stays"); return; }
            Is(!Directory.Exists(p) && location.IndexOf(@"\$Recycle.Bin\", StringComparison.OrdinalIgnoreCase) > 0 && File.ReadAllText(location + @"\a\b.txt") == "Probe", "folder is completely in the recycle bin"); EmptyBin(location); Is(Directory.GetFileSystemEntries(o + @"\Korbprobe").Length == 0, "nothing of our own stays next to it");
            FilePath(p + @"\a\b.txt", "Probe"); using (new FileStream(p + @"\a\b.txt", FileMode.Open, FileAccess.Read, FileShare.Read)) { f = Throws(() => location = RecycleBin.Put(p)); Is(f != null && File.Exists(p + @"\a\b.txt"), "file in use: stays and is reported"); }
        }
        static void EmptyBin(string location)
        {
            var n = Path.GetFileName(location); Is(n.StartsWith("$R") && File.Exists(location + @"\a\b.txt"), "own sample in the recycle bin"); if (!n.StartsWith("$R")) return;
            Directory.Delete(location, true); File.Delete(Path.Combine(Path.GetDirectoryName(location), "$I" + n.Substring(2)));
        }

        // The window is not shown.
        static void LeftoverWindow()
        {
            System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext()); var de = Localization.German; ValueStore.Write(MainWindow.Settings, "Sprache", de ? "de" : "en"); var f = new MainWindow(); var sp = new List<Trace> { new Trace { Name = "Probe", Arp = new[] { "x" } } }; Func<string> g = () => "Probegrund."; List<Leftover> chosen = null; var delete = 0;
            f.deleteLeftovers = (l, w, z) => { delete++; chosen = w; return new LeftoverResult { Gone = w.Count - 1, Bin = true, Error = new List<string> { "Probefehler 44" } }; };
            Func<List<Leftover>> three = () => new List<Leftover> { new Leftover { Kind = LeftoverKind.Ordner, FullPath = @"C:\Probe\sicher", Safe = true, Reason = g, Program = "Probe" }, new Leftover { Kind = LeftoverKind.Dienst, FullPath = "Treiber", Safe = true, Reason = g, ShowOnly = g, Program = "Probe" }, new Leftover { Kind = LeftoverKind.Schluessel, FullPath = @"HKCU\Software\unsicher", Reason = g, Program = "Probe" } };
            Func<List<System.Windows.UIElement>, string> text = l => string.Join(" ", l.SelectMany(x => x is TextBlock ? new[] { ((TextBlock)x).Text } : new[] { ((TextBlock)((Border)x).Child).Text }));
            Func<System.Threading.Tasks.Task, bool> end = t => { for (int i = 0; i < 100 && !t.IsCompleted; i++) Pump(20); return t.IsCompleted; }; Action<string> wait = n => { for (int i = 0; i < 100 && SearchButton(f, n) == null; i++) Pump(20); };
            try
            {
                f.findLeftovers = (l, p) => new List<Leftover>(); var a = f.FindLeftovers(sp); Is(end(a) && text(a.Result) == T("No leftovers found.", "Keine Reste gefunden."), "a short sentence without finds");
                f.findLeftovers = (l, p) => { while (true) { p(); System.Threading.Thread.Sleep(5); } }; a = f.FindLeftovers(sp); wait(T("Cancel", "Abbrechen")); Press(f, T("Cancel", "Abbrechen")); Is(end(a) && text(a.Result).Contains(T("not completed", "nicht beendet")) && delete == 0, "search cancelled");
                f.findLeftovers = (l, p) => three(); a = f.FindLeftovers(sp); var keep = T("Keep all", "Alle behalten"); wait(keep); Put(f); var h = new[] { @"C:\Probe\sicher", "Treiber", @"HKCU\Software\unsicher" }.Select(n => Choice(f, n)).ToArray();
                Is(h.All(x => x != null) && h[0].IsChecked == true && h[1].IsChecked == false && !h[1].IsEnabled && h[2].IsChecked == false && h[2].IsEnabled, "only safe ones are preselected"); Is(h.All(x => AutomationProperties.GetHelpText(x).Contains("Probegrund.")) && Reads(f, T("saved games", "Spielstände")) && Reads(f, "0 KB"), "reason, size and hint"); Press(f, keep); Is(end(a) && delete == 0 && text(a.Result).Contains(T("were kept", "wurden behalten")), "keep all deletes nothing");
                a = f.FindLeftovers(sp); wait(keep); Press(f, @"C:\Probe\sicher"); var go = SearchButton(f, T("Delete selected (0)", "Ausgewählte löschen (0)")); Is(go != null && !go.IsEnabled, "disabled without a selection"); Press(f, @"C:\Probe\sicher"); Press(f, @"HKCU\Software\unsicher"); Press(f, T("Delete selected (2)", "Ausgewählte löschen (2)"));
                Is(end(a) && delete == 1 && chosen.Count == 2 && chosen.All(r => r.ShowOnly == null) && text(a.Result).Contains(T("Recycle Bin", "Papierkorb")) && text(a.Result).Contains("Probefehler 44"), "exactly the selection is deleted, errors are reported");
                f.deleteLeftovers = (l, w, z) => { throw new UserError("Probe 45.", "Probe 45."); }; a = f.FindLeftovers(sp); wait(keep); Press(f, T("Delete selected (1)", "Ausgewählte löschen (1)")); wait(T("Close", "Schließen")); Is(Reads(f, "Probe 45."), "failed point is reported"); Press(f, T("Close", "Schließen")); Is(end(a) && text(a.Result).Contains(T("No leftovers were deleted", "keine Reste gelöscht")), "after that it goes to the final dialog");
            }
            finally { f.Close(); Localization.German = de; }
        }
    }
}
