// Tests for "Installed on" on the "Uninstall" page and for temporary files.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace WinUtilityTools
{
    public static partial class Tests
    {
        static string Short(DateFormat d) { return d == null ? "nichts" : Clock.Date(d.Day) + (d.Fallback ? " fallback" : ""); }

        static void InstallDate()
        {
            var today = DateTime.Today; Func<DateTime, string> unix = d => ((long)(d.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds).ToString();
            Action<string, string> read = (value, expected) => Is(Short(DateFormat.Read(value)) == expected, "date “" + value + "“: " + Short(DateFormat.Read(value)) + " instead of " + expected);
            // The three spellings, independent of the language.
            read("20260412", "12-04-2026"); read("20240229", "29-02-2024"); read("19950101", "01-01-1995"); read(today.ToString("yyyyMMdd"), Clock.Date(today));
            read("4/12/2026", "12-04-2026"); read("04/12/2026", "12-04-2026"); read("4/2/2026", "02-04-2026"); read("12/31/2025", "31-12-2025");
            read(unix(new DateTime(2026, 4, 12, 0, 0, 1)), "12-04-2026"); read(unix(new DateTime(2026, 4, 12, 23, 59, 59)), "12-04-2026"); read(unix(DateTime.Now.AddSeconds(-1)), Clock.Date(DateTime.Now.AddSeconds(-1)));
            // Impossible, too old and future ones
            foreach (var w in new[] { "", "0", "Probe", "20260230", "20251301", "20260400", "20230229", "00000000", "99999999", "2026041", "202604120", "2026-04-12", "12.04.2026", "13/12/2025", "2/30/2026", "4/12/26", "19941231", "12/31/1994", "0788800000", "0000000000", "9999999999", "-776649600", "20260412\n", "1775995201\n", "٢٠٢٦٠٤١٢",
                today.AddDays(1).ToString("yyyyMMdd"), today.AddDays(1).ToString("M/d/yyyy", System.Globalization.CultureInfo.InvariantCulture), unix(DateTime.Now.AddHours(1)) }) read(w, "nichts");
            Is(DateFormat.From(DateTime.MinValue, true) == null && DateFormat.From(DateTime.FromFileTime(0), true) == null && DateFormat.From(DateTime.Now.AddHours(1), true) == null, "fallback: nothing impossible here either");
            Is(DateFormat.Read("20260412").Text == T("Installed on 12-04-2026", "Installiert am 12-04-2026") && DateFormat.From(new DateTime(2026, 4, 12, 8, 0, 0), true).Text == T("Last changed on 12-04-2026", "Zuletzt geändert am 12-04-2026"), "label");

            // Entries from the test branch. The key is created now, so the fallback is from today.
            Func<string, object, ArpEntry> entry = (k, w) =>
            {
                var p = B + @"\Datum\" + k; RegistryAccess.Write(p, "DisplayName", "Probe", RegistryValueKind.String); if (w != null) RegistryAccess.Write(p, "InstallDate", w, w is int ? RegistryValueKind.DWord : RegistryValueKind.String);
                using (var u = Registry.CurrentUser.OpenSubKey(p.Substring(5))) { var t = RegistryAccess.Changed(u); var e = InstalledApps.Read(u, @"ARP\User\X64\" + k); Is(Math.Abs((DateTime.Now - t).TotalMinutes) < 2 && RegistryAccess.Changed(u) == t, "change time of the key, reading does not change it"); return e; }
            };
            var fallback = new[] { Clock.Date(DateTime.Now) + " fallback", Clock.Date(today) + " fallback" }; // shortly after midnight both are valid
            foreach (var x in new[] { Tuple.Create<string, object>("jjjjmmtt", "20260412"), Tuple.Create<string, object>("rand", " 20260412 "), Tuple.Create<string, object>("zahl", 20260412), Tuple.Create<string, object>("unix", unix(new DateTime(2026, 4, 12, 12, 0, 0))), Tuple.Create<string, object>("unixzahl", int.Parse(unix(new DateTime(2026, 4, 12, 12, 0, 0)))), Tuple.Create<string, object>("us", "4/12/2026") })
                Is(Short(entry(x.Item1, x.Item2).Date) == "12-04-2026", "from the registry: " + x.Item1);
            foreach (var x in new[] { Tuple.Create<string, object>("ohne", null), Tuple.Create<string, object>("leer", ""), Tuple.Create<string, object>("falsch", "20261399"), Tuple.Create<string, object>("alt", "19800101"), Tuple.Create<string, object>("morgen", today.AddDays(2).ToString("yyyyMMdd")) })
                Is(fallback.Contains(Short(entry(x.Item1, x.Item2).Date)), "fallback from the registry: " + x.Item1);

            // Combined entries
            var a = DateFormat.Read("20260412"); var early = DateFormat.Read("20251103"); var e1 = DateFormat.From(new DateTime(2024, 1, 5), true); var e2 = DateFormat.From(new DateTime(2025, 6, 7), true);
            Action<string, DateFormat[]> group = (expected, l) =>
            {
                foreach (var row in new[] { l, l.Reverse().ToArray() }) { int i = 0; var r = InstalledApps.List(row.Select(d => new ArpEntry { Arp = @"ARP\Machine\X64\P" + i++, Name = "Probe", Version = "1", Vendor = "x", Date = d })); Is(r.Count == 1 && Short(r[0].Date) == expected, "combined: " + Short(r[0].Date) + " instead of " + expected); }
            };
            group("03-11-2025", new[] { a, early }); group("12-04-2026", new[] { a, e1 }); group("12-04-2026", new[] { null, a, e1 }); group("07-06-2025 fallback", new[] { e1, e2, null }); group("nichts", new DateFormat[] { null, null });

            // Order. Without a date comes last, on the same day the name decides.
            Func<string, DateFormat, InstalledApp> p1 = (n, d) => new InstalledApp { Name = n, Version = "1", Date = d, Arp = new[] { "x" + n } };
            var list = new[] { p1("Zebra", a), p1("beta", null), p1("Mitte", e2), p1("Alt", e1), p1("Anfang", a), p1("Alpha", null), p1("Frueh", early) }; Func<bool, string> order = fresh => string.Join("|", InstalledApps.Sorted(list, fresh).Select(p => p.Name));
            Is(order(false) == "Alpha|Alt|Anfang|beta|Frueh|Mitte|Zebra", "by name: " + order(false)); Is(order(true) == "Anfang|Zebra|Frueh|Mitte|Alt|Alpha|beta", "newest first: " + order(true));

            // Details in the popup and in the confirmation
            var detail = MainWindow.ItemRemove(new InstalledApp { Name = "Probe", Version = "2.0", Vendor = "Probe GmbH", Date = a, Arp = new[] { @"ARP\User\X64\P" } }).Details();
            Is(detail == "Version 2.0\n" + T("Publisher: ", "Hersteller: ") + "Probe GmbH\n" + T("Installed on ", "Installiert am ") + "12-04-2026\n" + @"ARP\User\X64\P", "details with date: " + detail);
            Is(MainWindow.ItemRemove(new InstalledApp { Name = "Probe", App = "Probe.App", Date = e2 }).Details() == T("App package ", "App-Paket ") + "Probe.App\n" + T("Last changed on ", "Zuletzt geändert am ") + "07-06-2025" && MainWindow.ItemRemove(new InstalledApp { Name = "Probe", App = "Probe.App" }).Details() == T("App package ", "App-Paket ") + "Probe.App", "details of a Store app with and without a date");

            // Store apps: folder as fallback, plus the real package manager (read only).
            var o = NewFolder(); try { Directory.SetLastWriteTime(o, new DateTime(2025, 6, 7, 8, 9, 10)); Is(Short(WindowsApps.FolderDate(o)) == "07-06-2025 fallback" && WindowsApps.FolderDate(o + "x") == null && WindowsApps.FolderDate("") == null && WindowsApps.FolderDate("a\0b") == null, "package folder as fallback"); } finally { Directory.Delete(o, true); }
            string[] realOnes; using (var k = Registry.CurrentUser.OpenSubKey(IconStore.Packages)) realOnes = k == null ? new string[0] : k.GetSubKeyNames().Select(n => n.Split('_')[0]).Distinct(StringComparer.OrdinalIgnoreCase).Take(40).ToArray();
            var timer = Stopwatch.StartNew(); var data = WindowsApps.Data(realOnes.Concat(new[] { "WUT.Gibt.Es.Nicht" })); Console.WriteLine("Store apps: " + realOnes.Length + " packages in " + timer.ElapsedMilliseconds + " ms, " + data.Values.Count(d => d != null && !d.Fallback) + " with install time, " + data.Values.Count(d => d != null && d.Fallback) + " with fallback");
            Is(data["wut.gibt.es.nicht"] == null && data.Count == realOnes.Length + 1, "unknown package without a date"); if (realOnes.Length > 0) Is(data.Values.Any(d => d != null && !d.Fallback), "install time from the packages");

            // This PC: every entry gets a date, because the key always has a change time. Reading costs nothing noticeable.
            var all = InstalledApps.All(); Is(all.All(e => e.Date != null), "every entry of this PC has a date");
            timer.Restart(); for (int i = 0; i < 10; i++) InstalledApps.All(); var lengthy = timer.ElapsedMilliseconds / 10.0;
            timer.Restart(); for (int i = 0; i < 10; i++) using (var k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")) foreach (var n in k.GetSubKeyNames()) using (var u = k.OpenSubKey(n)) DateFormat.From(RegistryAccess.Changed(u), true);
            Console.WriteLine("uninstall entries: " + all.Count + " in " + lengthy.ToString("0.0") + " ms, of that change times at most " + (timer.ElapsedMilliseconds / 10.0).ToString("0.0") + " ms");
        }

        // ---------- Temporary file ----------
        // Runs as a separate process: the foreign program only writes after the end of Main.
        static int FileSample(string notes)
        {
            var ready = new System.Threading.ManualResetEvent(false);
            System.Threading.Tasks.Task.Run(() =>
            {
                using (var d = new TempFile(".json"))
                {
                    File.WriteAllText(notes, d.FullPath);
                    Runner.Start(Runner.System32("cmd.exe"), "/c ping -n 3 127.0.0.1 >nul & echo x> \"" + d.FullPath + "\"", null, null, p => { d.Started(p); ready.Set(); });
                }
            });
            return ready.WaitOne(10000) ? 0 : 1;
        }
        static void TempFiles()
        {
            string path; using (var d = new TempFile(".json")) { path = d.FullPath; File.WriteAllText(path, "x"); Is(System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(path), "^wut-[0-9a-f]{32}\\.json$") && path.StartsWith(AppLocation.Temp), "name of the temporary file"); } Is(!File.Exists(path), "temporary file gone after use");
            var o = NewFolder();
            try
            {
                var sheet = Path.Combine(o, "pfad.txt"); Is(RunProcess(System.Reflection.Assembly.GetExecutingAssembly().Location, "--file-sample \"" + sheet + "\"") == 0, "sample ran"); path = File.ReadAllText(sheet);
                System.Threading.Thread.Sleep(3500); Is(!File.Exists(path), "no temporary file is left behind at the end"); if (File.Exists(path)) File.Delete(path);
            }
            finally { Directory.Delete(o, true); }
        }

        // ---------- The page ----------
        static List<InstalledApp> DateSamples()
        {
            var today = DateTime.Today; Func<string, string, DateFormat, InstalledApp> p = (n, v, d) => new InstalledApp { Name = n, Version = v, Vendor = "Probe GmbH", Date = d, Arp = new[] { @"ARP\Machine\X64\WUT-Probe-" + n } }; Func<int, bool, DateFormat> prepare = (days, fallback) => DateFormat.From(today.AddDays(-days), fallback);
            var l = new List<InstalledApp> { p("7-Zip 26.01", "26.01", prepare(300, false)), p("Audacity", "3.7.7", prepare(12, false)), p("Blender", "5.0.1", prepare(45, true)), p("GIMP", "3.0.6", null), p("Inkscape", "1.4.3", prepare(0, false)), p("Microsoft Visual C++ 2015-2022 Redistributable (x64)", "14.50.35719.0", prepare(700, false)), p("Notepad++", "8.9", prepare(45, false)), p("WinSCP", "6.5.5", prepare(3, true)) };
            l[0].Pinned = true; return l;
        }
        static List<string> Lines(MainWindow f) { return All<CheckBox>(f).Where(x => x.IsVisible && x.Style == f.FindResource("RowCheck")).Select(x => ((DockPanel)x.Content).Children.OfType<Panel>().SelectMany(All<TextBlock>).First(t => t.FontWeight == FontWeights.SemiBold && t.IsVisible && t.Text != T("Will be removed", "Wird entfernt")).Text).ToList(); }

        // "Reload" on the "Uninstall" page. The PC is simulated, the window stays invisible.
        static void ReloadPage()
        {
            // Clicks come from the test here, not from the message loop. Without this, loading would continue on another thread.
            System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
            ValueStore.Write(MainWindow.Settings, "Sprache", Localization.German ? "de" : "en"); // a new window reads the language from here
            string reload = T("Reload", "Neu laden"), reading = T("Reading installed programs", "Installierte Programme werden gelesen"), newest = T("Newest first", "Neueste zuerst"); var location = MainWindow.Settings; ValueStore.Delete(location, "Reihenfolge"); var spoken = Accessibility.Spoken; var heard = new List<string>();
            Func<string, ArpEntry> arp = n => new ArpEntry { Arp = @"ARP\User\X64\" + n, Name = n, Version = "1", Vendor = "x", Gone = "x" }; var entries = new List<ArpEntry> { arp("Probe Alt"), arp("Probe Bleibt"), arp("Anderes") }; var packages = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Claude" }; int reads = 0; Exception fails = null;
            var f = new MainWindow { saveGroups = false }; var content = (FrameworkElement)f.Content; f.updates = new List<AppUpdate>(); var updates = f.updates;
            using (var tor = new System.Threading.ManualResetEvent(true)) using (var host = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("Probe", 1240, 800) { WindowStyle = 0 })) try
            {
                f.fetchInstalled = () => new HashSet<string>(StringComparer.OrdinalIgnoreCase); f.fetchEntries = () => { tor.WaitOne(20000); if (fails != null) throw fails; return entries.ToList(); }; f.fetchApps = () => { System.Threading.Interlocked.Increment(ref reads); return new HashSet<string>(packages, StringComparer.OrdinalIgnoreCase); };
                f.onThisPc = InstalledApps.List(entries); f.installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase); f.presentApps = packages; f.Content = null; host.RootVisual = content; Accessibility.Spoken = heard.Add; f.Open("Deinstallieren"); Pump(100);
                Func<string, ButtonBase> find = n => All<ButtonBase>(content).FirstOrDefault(x => x.IsVisible && (x.Content as string == n || AutomationProperties.GetName(x) == n)); Action<string> press = n => { var b = find(n); Is(b != null && b.IsEnabled, "reload, usable: " + n); if (b == null) return; var c = b as ToggleButton; if (c != null) c.IsChecked = c.IsChecked != true; b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); };
                Action ready = () => { for (int i = 0; i < 1000 && !f.Ready; i++) Pump(20); Pump(60); }; Func<string> list = () => string.Join("|", All<CheckBox>(content).Where(x => x.IsVisible && x.Style == f.FindResource("RowCheck")).Select(x => AutomationProperties.GetName(x).Split(',')[0] + (x.IsChecked == true ? "+" : ""))); Func<string, bool> stands = s => All<TextBlock>(content).Any(x => x.IsVisible && x.Text.Contains(s));
                var fresh = find(reload); var sort = find(T("Sort by date, newest first", "Nach Datum sortieren, neueste zuerst")); Is(list() == "Anderes 1|Claude|Probe Alt 1|Probe Bleibt 1" && fresh != null && fresh.IsTabStop && Math.Abs(fresh.ActualHeight - sort.ActualHeight) < .5, "button like the others there: " + list());
                var order = All<Button>(content).ToList(); Is(order.IndexOf((Button)fresh) == order.IndexOf((Button)sort) + 1, "with Tab right after the order");

                press("Probe Alt 1"); press("Probe Bleibt 1"); press("Claude"); press(T("Sort by date, newest first", "Nach Datum sortieren, neueste zuerst")); var field = All<TextBox>(content).Single(x => x.IsVisible); field.Text = "Pro"; Pump(30); Is(list() == "Probe Alt 1+|Probe Bleibt 1+", "before: " + list());
                // Outside of WUT, one program was removed and one was installed.
                entries.RemoveAt(0); entries.Add(arp("Probe Neu")); tor.Reset(); heard.Clear(); press(reload); Pump(60); Is(stands(reading) && list() == "" && heard.Count(x => x.Contains(reading)) == 1, "visible and audible that it is reading: " + string.Join("|", heard));
                press(reload); press(reload); Pump(60); tor.Set(); ready(); Is(reads == 1 && heard.Count(x => x.Contains(reading)) == 1, "several clicks read only once: " + reads); Is(heard.Contains(T("Uninstall: loaded", "Deinstallieren: geladen")), "the screen reader hears the end: " + string.Join("|", heard));
                Is(list() == "Probe Bleibt 1+|Probe Neu 1" && field.IsVisible && field.Text == "Pro" && f.newestFirst && find(reload) == fresh, "search, order, valid check mark and focus stay, gone and new programs are right: " + list()); field.Text = ""; Pump(30); Is(list().Contains("Claude+") && list().Contains("Anderes 1") && stands(T("2 changes", "2 Änderungen")), "apps stay queued too, the removed program dropped out: " + list()); Is(f.updates == updates, "updates are not searched again");
                // Afterwards it works again, also after an error. An app that is gone drops out.
                fails = new InvalidOperationException("Probefehler 77"); press(reload); ready(); Is(stands("Probefehler 77") && find(reload) == fresh, "error is shown"); fails = null; packages.Clear(); press(reload); ready(); Is(reads == 3 && !stands("Probefehler 77") && !list().Contains("Claude") && list().Contains("Probe Bleibt 1+") && stands(T("1 change", "1 Änderung")), "reads again after an error: " + reads + " " + list());
            }
            finally { tor.Set(); Accessibility.Spoken = spoken; f.Close(); }

            // Smallest window: nothing runs over the edge or over something else.
            f = new MainWindow { saveGroups = false }; try
            {
                f.onThisPc = InstalledApps.List(entries); f.presentApps = packages; f.installed = new HashSet<string>(); f.Open("Deinstallieren"); content = (FrameworkElement)f.Content;
                foreach (var size in new[] { f.MinWidth - 16, 1000, 1240 })
                {
                    for (int i = 0; i < 3; i++) { content.Measure(new Size(size, 700)); content.Arrange(new Rect(0, 0, size, 700)); content.UpdateLayout(); }
                    Func<FrameworkElement, Rect> at = x => x.TransformToAncestor(content).TransformBounds(new Rect(x.RenderSize)); var parts = All<Button>(content).Where(x => AutomationProperties.GetName(x) == reload || x.Content as string == newest || x.Content as string == "Name").Select(x => at(x)).Concat(All<TextBox>(content).Select(x => at(x))).ToList();
                    Is(parts.Count == 4 && parts.All(x => x.Width > 20 && x.Right <= size - 20) && parts.Last().Width > 150 && !parts.Any(x => parts.Any(y => x != y && x.IntersectsWith(y))), "row fits, width " + size + ": " + string.Join(" / ", parts));
                }
            }
            finally { f.Close(); ValueStore.Delete(location, "Reihenfolge"); }
            ReloadGlyphs();
        }

        // Buttons that only load or search again show the round arrow of the search button at the bottom left. Name and hint keep the text.
        static void ReloadGlyphs()
        {
            var f = new MainWindow { saveGroups = false }; var content = (FrameworkElement)f.Content; string again = T("Check again", "Neu suchen"), search = T("Check for updates", "Nach Updates suchen");
            Func<Button, System.Windows.Shapes.Path> glyph = b => All<System.Windows.Shapes.Path>(b).SingleOrDefault();
            Func<string, Button> find = n => All<Button>(content).SingleOrDefault(x => !IsRound(x) && x.Visibility == Visibility.Visible && (AutomationProperties.GetName(x) == n || x.Content as string == n));
            Action<string, string, string> check = (page, name, beside) =>
            {
                foreach (var size in Accessibility.Levels) foreach (var contrast in size == 100 ? new[] { false, true } : new[] { false })
                {
                    f.SetSize(size, false); f.SetAccessibility(contrast, null, null, false); f.Open(page);
                    for (int i = 0; i < 3; i++) { content.Measure(new Size(1240 * size / 100.0, 800)); content.Arrange(new Rect(0, 0, 1240 * size / 100.0, 800)); content.UpdateLayout(); }
                    var wo = page + ", " + size + "%" + (contrast ? ", contrast" : ""); var b = find(name); Is(b != null, "reload button: " + wo); if (b == null) continue;
                    var g = glyph(b); var model = glyph(All<Button>(content).Single(IsRound)); Is(g != null && g.Data.ToString() == model.Data.ToString() && g.ActualWidth == model.ActualWidth && Tint(g.Stroke) == Tint((Brush)f.Resources["Text"]), "same glyph as at the bottom left, in the text color: " + wo);
                    Is(b.ToolTip as string == name && AutomationProperties.GetName(b) == name && !All<TextBlock>(b).Any(t => t.Visibility == Visibility.Visible), "text only as hint and name: " + wo);
                    Is(b.IsEnabled && b.IsTabStop && b.Focusable && b.FocusVisualStyle == f.FindResource("Focus"), "keyboard and visible focus: " + wo);
                    var other = find(beside); Is(other != null && other.ActualHeight > 20 && Math.Abs(b.ActualHeight - other.ActualHeight) < .5, "as high as “" + beside + "”: " + wo + ": " + b.ActualHeight + " / " + (other == null ? 0 : other.ActualHeight));
                }
            };
            try
            {
                f.onThisPc = new List<InstalledApp>(); f.presentApps = new HashSet<string>(); f.installed = new HashSet<string>(); f.updates = new List<AppUpdate> { new AppUpdate { Name = "Probe", Id = "Probe.Probe", Old = "1", New = "2" } };
                check("Deinstallieren", T("Reload", "Neu laden"), T("Sort by name", "Nach Name sortieren")); check("Programm-Updates", again, T("Select all", "Alle auswählen")); check("Einstellungen", search, T("Open the logs folder", "Protokollordner öffnen"));
                f.updates = new List<AppUpdate>(); f.Open("Programm-Updates"); content.UpdateLayout(); var alone = find(again); Is(alone != null && glyph(alone) != null && alone.HorizontalAlignment == HorizontalAlignment.Left, "round arrow without a find too");
                f.newVersion = Rel("v99.0.0"); f.Open("Einstellungen"); content.UpdateLayout(); var now = find(T("Update now", "Jetzt aktualisieren")); Is(now != null && now.Content is string && find(search) == null, "“Update now” stays text");
            }
            finally { f.Close(); }
        }

        static void DatePage(MainWindow f, string image)
        {
            var wait = DateTime.Now.AddSeconds(90); do Pump(300); while (!f.Ready && DateTime.Now < wait); f.WithoutLoadError();
            var pc = f.onThisPc; var inst = f.installed; var present = f.presentApps; var ad = f.appData; var location = MainWindow.Settings; var file = Path.Combine(NewFolder(), "Einstellungen");
            try
            {
                f.onThisPc = DateSamples(); f.installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase); f.presentApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Claude" }; f.appData = new Dictionary<string, DateFormat> { { "Claude", DateFormat.From(DateTime.Today.AddDays(-20), false) } };
                var name = T("Sort by name", "Nach Name sortieren"); var latest = T("Sort by date, newest first", "Nach Datum sortieren, neueste zuerst"); const string redist = "Microsoft Visual C++ 2015-2022 Redistributable (x64)";
                const string byName = "7-Zip 26.01|Audacity|Blender|Claude|GIMP|Inkscape|" + redist + "|Notepad++|WinSCP", byDate = "Inkscape|WinSCP|Audacity|Claude|Blender|Notepad++|7-Zip 26.01|" + redist + "|GIMP";
                Func<string, NavButton> button = n => All<NavButton>(f).Single(x => x.IsVisible && AutomationProperties.GetName(x) == n); Func<string, ISelectionItemProvider> reader = n => (ISelectionItemProvider)UIElementAutomationPeer.CreatePeerForElement(button(n)).GetPattern(PatternInterface.SelectionItem);
                Action<bool, string, string> state = (fresh, expected, wo) =>
                {
                    Pump(80); var isMatch = string.Join("|", Lines(f)); Is(isMatch == expected, "order, " + wo + ": " + isMatch); Is(button(latest).IsOpen == fresh && button(name).IsOpen == !fresh && reader(latest).IsSelected == fresh && reader(name).IsSelected == !fresh, "selected for eye and screen reader, " + wo);
                    Is(Tint(button(fresh ? latest : name).BorderBrush) == Tint((Brush)f.Resources["Accent"]) && Tint(button(fresh ? name : latest).BorderBrush) == Tint((Brush)f.Resources["BtnBorder"]), "choice highlighted, " + wo);
                };
                Func<int, string> day = days => Clock.Date(DateTime.Today.AddDays(-days)); var audacity = "Audacity 3.7.7, " + T("Installed on ", "Installiert am ") + day(12); var blender = "Blender 5.0.1, " + T("Last changed on ", "Zuletzt geändert am ") + day(45);

                f.Open("Deinstallieren"); state(false, byName, "Vorgabe"); Is(ValueStore.Read(MainWindow.Settings, "Reihenfolge") == null, "the preset stores nothing");
                Is(Stands(f, T("Installed on ", "Installiert am ") + day(12)) && Stands(f, T("Last changed on ", "Zuletzt geändert am ") + day(45)) && Stands(f, T("Installed on ", "Installiert am ") + day(20)), "date per entry, fallback and Store app");
                Is(CheckBox(f, audacity) != null && CheckBox(f, blender) != null && CheckBox(f, "GIMP 3.0.6") != null && string.Join("|", All<TextBlock>(CheckBox(f, "GIMP 3.0.6")).Where(t => t.IsVisible).Select(t => t.Text).OrderBy(t => t, StringComparer.Ordinal)) == "3.0.6|G|GIMP", "date for screen readers, without a source nothing is shown");
                Capture(f, image + "-name.png");

                // Reordering with search, check marks and queued items
                Click(f, audacity); Click(f, blender); Click(f, latest); state(true, byDate, "after the click"); Is(Focus(f) == latest, "focus stays on the button"); Is(ValueStore.Read(MainWindow.Settings, "Reihenfolge") == "neueste", "choice stored");
                Action<string> remembered = wo => Is(CheckBox(f, audacity).IsChecked == true && CheckBox(f, blender).IsChecked == true && All<CheckBox>(f).Count(x => x.IsVisible && x.IsChecked == true) == 2 && Present(f, T("Remove 2 programs", "2 Programme entfernen")), "queued items stay, " + wo); remembered("newest first"); Capture(f, image + "-newest.png");
                var field = All<TextBox>(f).Single(x => x.IsVisible); field.Text = "in"; state(true, "Inkscape|WinSCP", "with search"); Click(f, name); state(false, "Inkscape|WinSCP", "with search by name"); field.Text = "e"; state(false, "Blender|Claude|Inkscape|" + redist + "|Notepad++", "other search"); Click(f, latest); state(true, "Inkscape|Claude|Blender|Notepad++|" + redist, "search stays"); Is(field.IsVisible && field.Text == "e", "search text stays"); field.Text = ""; state(true, byDate, "without search"); remembered("after the search");
                f.Open("Tweaks"); f.Open("Deinstallieren"); state(true, byDate, "after changing the page");

                // Keys and screen reader
                Is(new[] { name, latest }.All(n => button(n).Focusable && button(n).IsTabStop && button(n).FocusVisualStyle == f.FindResource("Focus")), "reachable with Tab, focus visible"); button(name).Focus(); button(name).MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)); Is(Focus(f) == latest, "tab order: " + Focus(f));
                Action<string> enter = n => { var k = button(n); k.Focus(); k.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(f), 0, Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent }); };
                enter(name); state(false, byName, "Eingabetaste"); Is(ValueStore.Read(MainWindow.Settings, "Reihenfolge") == "name", "stored back to name"); reader(latest).Select(); state(true, byDate, "Vorleseprogramm");
                var de = Localization.German; f.Speak(!de, false); Pump(100); Is(Stands(f, T("Installed on ", "Installiert am ") + day(12)) && Stands(f, T("Newest first", "Neueste zuerst")), "follows the language"); Readable(f, "date-other-language"); f.Speak(de, false); Pump(100); state(true, byDate, "after changing the language");

                // Details in the popup, smallest window
                Click(f, T("2 changes queued", "2 Änderungen vorgemerkt")); Click(f, T("Details about ", "Details zu ") + "Audacity"); Is(All<TextBlock>(f).Any(x => x.IsVisible && x.Text.Contains(T("Publisher: ", "Hersteller: ") + "Probe GmbH\n" + T("Installed on ", "Installiert am ") + day(12))), "date in the details"); Capture(f, image + "-details.png"); Click(f, T("Discard all", "Alle verwerfen"));
                var b = f.Width; var h = f.Height; f.Width = f.MinWidth; f.Height = f.MinHeight; f.Open("Deinstallieren"); Pump(200); state(true, byDate, "kleinstes Fenster"); Click(f, audacity);
                var space = Location(f, button(latest)); var left = Location(f, button(name)); var search = Location(f, All<TextBox>(f).Single(x => x.IsVisible)); Is(search.Width > 150 && !search.IntersectsWith(left) && left.Right < space.Left && space.Right <= search.Right + 300 && space.Right <= ((FrameworkElement)f.Content).ActualWidth, "search box and order fit side by side or one below the other: " + search + " " + left + " " + space);
                Capture(f, image + "-small.png"); All<ScrollViewer>(f).First(x => x.IsVisible && x.ScrollableHeight > 0 && Location(f, x).Left > 200).ScrollToVerticalOffset(330); Pump(150); Capture(f, image + "-small-list.png");
                var lines = All<CheckBox>(f).Where(x => x.IsVisible && x.Style == f.FindResource("RowCheck")).ToList(); var skewed = lines.SelectMany(x => ((DockPanel)x.Content).Children.OfType<Panel>().SelectMany(All<TextBlock>).Where(t => t.IsVisible && t.Text != "").Where(t => { var r = Location(f, t); var z = Location(f, x); return r.Right > z.Right || r.Left <= z.Left || r.Top < z.Top || r.Bottom > z.Bottom || r.Width <= 0; }).Select(t => t.Text)).ToList(); Is(lines.Count == 9 && skewed.Count == 0, "rows complete in the smallest window: " + lines.Count + ", " + string.Join("|", skewed));
                Click(f, audacity); f.Width = b; f.Height = h;

                // At the next start the choice still applies, in the portable version from the file next to the program.
                Is(new MainWindow { saveGroups = false }.newestFirst, "choice applies at the next start"); Click(f, name); Is(!new MainWindow { saveGroups = false }.newestFirst, "name applies at the next start");
                MainWindow.Settings = ValueStore.Prepare + file; Is(!new MainWindow { saveGroups = false }.newestFirst, "portable: preset name"); Click(f, latest); Is(File.ReadAllText(file + ".json").Contains("neueste") && new MainWindow { saveGroups = false }.newestFirst, "portable: choice in the file"); MainWindow.Settings = location; Is(ValueStore.Read(location, "Reihenfolge") == "name", "portable: registry unchanged");
                Click(f, name); ValueStore.Write(location, "Reihenfolge", "Unsinn"); Is(!new MainWindow { saveGroups = false }.newestFirst, "unknown choice: name"); ValueStore.Delete(location, "Reihenfolge");
            }
            finally { MainWindow.Settings = location; Directory.Delete(Path.GetDirectoryName(file), true); f.onThisPc = pc; f.installed = inst; f.presentApps = present; f.appData = ad; f.Open("Übersicht"); Pump(100); }
        }
    }
}
