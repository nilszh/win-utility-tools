// The pages of the program and the data behind them.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace WinUtilityTools
{
    public class PageInfo { public string Icon, Ident; public Func<string> Name, Short; }
    // Format of exported selections. The keys stay German so that old files can still be read.
    public class Selection { public string programm; public int version; public List<string> auswahl; }

    public partial class MainWindow
    {
        // Inside the program the pages always have these names, whatever the language. Some of these keys are also stored ("Eingeklappt"), so they stay German. Page(…) is what gets shown.
        static readonly Tuple<Func<string>, string[]>[] Groups =
        {
            Tuple.Create<Func<string>, string[]>(() => Localization.T("Programs", "Programme"), new[] { "Programme", "Deinstallieren", "Programm-Updates", "Windows-Apps", "Autostart" }),
            Tuple.Create<Func<string>, string[]>(() => Localization.T("Windows", "Windows"), new[] { "Tweaks", "Windows Update", "Werkzeuge", "Aufräumen", "Installationspaket", "Windows-ISO" }),
            Tuple.Create<Func<string>, string[]>(() => Localization.T("Your PC", "Dein PC"), new[] { "Hardware", "Verlauf", "Wiederherstellung" })
        }; // The gear at the bottom left opens the settings, see BottomBar.cs.
        string Page(string key) { return Info[key].Name(); }
        Dictionary<string, PageInfo> info;
        Dictionary<string, PageInfo> Info
        {
            get
            {
                return info ?? (info = new Dictionary<string, PageInfo>
                {
                    { "Übersicht", new PageInfo { Name = () => Localization.T("Overview", "Übersicht"), Icon = "M4 11 L12 4 20 11 V20 H4 Z" } },
                    { "Programme", new PageInfo { Name = () => Localization.T("Programs", "Programme"), Ident = "p:", Icon = "M4 4h6v6H4z M14 4h6v6h-6z M4 14h6v6H4z M17 14v6 M14 17h6" } },
                    { "Deinstallieren", new PageInfo { Name = () => Localization.T("Uninstall", "Deinstallieren"), Ident = "d:", Icon = "M4 4h6v6H4z M14 4h6v6h-6z M4 14h6v6H4z M14.5 14.5l5 5 M19.5 14.5l-5 5" } },
                    { "Programm-Updates", new PageInfo { Name = () => Localization.T("Program updates", "Programm-Updates"), Ident = "v:", Icon = "M20 11 A8 8 0 1 0 18 17 M20 5v6h-6", Short = () => updates == null ? Localization.T("Checking …", "Wird gesucht …") : OpenUpdates.Count == 0 ? (updates.Count == 0 ? Localization.T("Everything is up to date", "Alles aktuell") : Localization.T("No new updates", "Keine neuen Updates")) : Localization.Total(OpenUpdates.Count, "update available", "updates available", "Update verfügbar", "Updates verfügbar") } },
                    { "Windows-Apps", new PageInfo { Name = () => Localization.T("Windows apps", "Windows-Apps"), Ident = "a:", Icon = "M4 5h16v14H4z M4 9h16" } },
                    { "Autostart", new PageInfo { Name = () => Localization.T("Startup", "Autostart"), Ident = "s:", Icon = "M12 3v9 M6.5 7 A8 8 0 1 0 17.5 7", Short = () => { if (!startupReady) return Localization.T("Reading …", "Wird gelesen …"); var n = startup.Count(x => x.Broken); return Localization.Total(startup.Count(x => x.On && !x.Broken), "program starts with Windows", "programs start with Windows", "Programm startet mit", "Programme starten mit") + (n == 0 ? "" : Localization.T(", " + n + " broken", ", " + n + " defekt")); } } },
                    { "Tweaks", new PageInfo { Name = () => Localization.T("Tweaks", "Tweaks"), Ident = "t:", Icon = "M4 8h9 M17 8h3 M4 16h3 M11 16h9 M15 6v4 M9 14v4" } },
                    { "Windows Update", new PageInfo { Name = () => Localization.T("Windows Update", "Windows Update"), Ident = "u:", Icon = "M12 3 L19 6 V11 C19 16 16 19 12 21 8 19 5 16 5 11 V6 Z M9 12l2 2 4-4", Short = () => Localization.T("Mode: ", "Modus: ") + UpdateMode().Name } },
                    { "Werkzeuge", new PageInfo { Name = () => Localization.T("Tools", "Werkzeuge"), Icon = "M20 7 A4.5 4.5 0 0 1 14 12 L8 20 4 16 12 10 A4.5 4.5 0 0 1 17 4 L14.5 6.5 17.5 9.5 Z" } },
                    { "Aufräumen", new PageInfo { Name = () => Localization.T("Cleanup", "Aufräumen"), Ident = "c:", Icon = "M5 7h14 M10 4h4 M7 7l1 13h8l1-13 M10 11v5 M14 11v5", Short = () => junkReady ? Size(junk.Sum(x => x.Size)) + Localization.T(" can be deleted", " löschbar") : Localization.T("Measuring …", "Wird gemessen …") } },
                    { "Installationspaket", new PageInfo { Name = () => Localization.T("Installation package", "Installationspaket"), Icon = "M4 8 L12 4 L20 8 V16 L12 20 L4 16 Z M4 8 L12 12 L20 8 M12 12 V20" } },
                    { "Windows-ISO", new PageInfo { Name = () => Localization.T("Windows ISO", "Windows-ISO"), Icon = "M12 3 A9 9 0 1 0 12.01 3 Z M12 10 A2 2 0 1 0 12.01 10 Z" } },
                    { "Hardware", new PageInfo { Name = () => Localization.T("Hardware", "Hardware"), Icon = "M7 7h10v10H7z M10 3v4 M14 3v4 M10 17v4 M14 17v4 M3 10h4 M3 14h4 M17 10h4 M17 14h4", Short = () => { if (devices == null) return Localization.T("Reading …", "Wird gelesen …"); var n = devices.Count(g => g.Missing); return n == 0 ? Localization.T("All devices have drivers", "Alle Geräte haben Treiber") : Localization.Total(n, "device without a driver", "devices without drivers", "Gerät ohne Treiber", "Geräte ohne Treiber"); } } },
                    { "Verlauf", new PageInfo { Name = () => Localization.T("History", "Verlauf"), Icon = "M12 4 A8 8 0 1 0 12.01 4 Z M12 8v4l3 2" } },
                    { "Wiederherstellung", new PageInfo { Name = () => Localization.T("Restore", "Wiederherstellung"), Icon = "M4 13 A8 8 0 1 0 6 7 M4 5v5h5 M12 9v4l3 2" } },
                    { "Einstellungen", new PageInfo { Name = () => Localization.T("Settings", "Einstellungen"), Icon = "M10.5 5.5 L10.6 3.1 L13.4 3.1 L13.5 5.5 L15.6 6.3 L17.3 4.7 L19.3 6.7 L17.7 8.4 L18.5 10.5 L20.9 10.6 L20.9 13.4 L18.5 13.5 L17.7 15.6 L19.3 17.3 L17.3 19.3 L15.6 17.7 L13.5 18.5 L13.4 20.9 L10.6 20.9 L10.5 18.5 L8.4 17.7 L6.7 19.3 L4.7 17.3 L6.3 15.6 L5.5 13.5 L3.1 13.4 L3.1 10.6 L5.5 10.5 L6.3 8.4 L4.7 6.7 L6.7 4.7 L8.4 6.3 Z M12 9 A3 3 0 1 0 12.01 9 Z" } }
                });
            }
        }
        Dictionary<string, Action> pages;
        Dictionary<string, Action> Pages
        {
            get
            {
                return pages ?? (pages = new Dictionary<string, Action>
                {
                    { "Übersicht", PageOverview }, { "Programme", PageApps }, { "Deinstallieren", PageUninstall }, { "Programm-Updates", PageUpdates }, { "Windows-Apps", PageWindowsApps }, { "Autostart", PageStartup },
                    { "Tweaks", PageTweaks }, { "Windows Update", PageWindowsUpdate }, { "Werkzeuge", PageTools }, { "Aufräumen", PageCleanup }, { "Installationspaket", PagePackage }, { "Windows-ISO", PageIso },
                    { "Hardware", PageHardware }, { "Verlauf", PageHistory }, { "Wiederherstellung", PageRestore }, { "Einstellungen", PageSettings }
                });
            }
        }
        public IEnumerable<string> PageNames { get { return Pages.Keys; } }
        public void Open(string s) { Go(s); }
        internal void ExpandAll() { collapsed.Clear(); Draw(); }
        internal IEnumerable<string> WithoutIcon() { return programs.Values.SelectMany(x => x).Where(p => !images.ContainsKey("p:" + p[0])).Select(p => p[1]).Concat(apps.Where(a => presentApps != null && presentApps.Contains(a[0]) && !images.ContainsKey("a:" + a[0])).Select(AppEntry.AppName)); }
        internal void WithoutLoadError() { loadError.Clear(); }

        // ---------- Data ----------
        Dictionary<string, string[][]> programs = Json.Load<Dictionary<string, string[][]>>("programs.json");
        Dictionary<string, Tweak[]> tweaks = Json.Load<Dictionary<string, Tweak[]>>("tweaks.json");
        Dictionary<string, Tool[]> tools = Json.Load<Dictionary<string, Tool[]>>("tools.json");
        string[][] apps = Json.Load<string[][]>("windows-apps.json");
        // Sorted by the names in the chosen language, so anew after every switch.
        void Arrange()
        {
            programs = LetterGroups.Programs(programs); tweaks = LetterGroups.Groups(tweaks, t => t.Name, "Windows Update"); tools = LetterGroups.Groups(tools, w => w.Name);
            apps = apps.OrderBy(AppEntry.AppName, LetterGroups.Rule).ToArray();
        }
        readonly Dictionary<string, string[]> profiles = Json.Load<Dictionary<string, string[]>>("profiles.json");
        readonly Dictionary<string, string> iconSources = Json.Load<Dictionary<string, string>>("icons.json");
        readonly HashSet<string> collapsed = new HashSet<string>((ValueStore.Read(Settings, "Eingeklappt") ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries));
        readonly HashSet<string> isOpen = new HashSet<string>();
        internal HashSet<string> installed, presentApps;
        internal List<InstalledApp> onThisPc;
        internal Dictionary<string, DateFormat> appData = new Dictionary<string, DateFormat>(); // per app package, see Removable
        internal bool newestFirst = ValueStore.Read(Settings, "Reihenfolge") == "neueste";
        List<AppUpdate> OpenUpdates { get { return updates.Where(u => u.Aside == null).ToList(); } } // without those that WUT has already tried
        internal List<AppUpdate> updates; internal List<UnverifiedException> updatesPending = new List<UnverifiedException>();
        internal List<StartupEntry> startup = new List<StartupEntry>(); internal bool startupReady;
        internal Func<List<StartupEntry>> fetchStartup = () => Startup.Read(); // Tests put in sample places.
        List<Junk> junk = Cleanup.List();
        internal List<Device> devices;
        internal List<RestorePoint> points;
        internal GitHub.Release newVersion; Func<string> updateState; bool updateSearched, searching; internal bool verified;
        bool junkReady;
        internal readonly Dictionary<string, Exception> loadError = new Dictionary<string, Exception>();
        readonly Dictionary<ImageSource, double> brightness = new Dictionary<ImageSource, double>();
        readonly Dictionary<string, ImageSource> images = new Dictionary<string, ImageSource>();
        int round;
        public bool Ready { get { return loadCount == 0; } }
        int loadCount;

        void LoadAll(bool latestList = false)
        {
            round++; loadError.Clear(); IconStore.Forget();
            startup = new List<StartupEntry>(); startupReady = false;
            junk = Cleanup.List(); junkReady = false; installed = null; onThisPc = null; updates = null; points = null; presentApps = null;
            Draw();
            LoadPrograms(); LoadRemovable();
            Load("Programm-Updates", () => { var isOpen = new List<UnverifiedException>(); var l = GitHubUpdates.All(AllApps, isOpen, latestList); return Tuple.Create(l, l.ToDictionary(u => u, u => IconStore.Load(IconStore.PathFor(u.Name.TrimEnd('…', ' ')))), isOpen); },
                x => { updates = x.Item1; updatesPending = x.Item3; ImageSource b; foreach (var u in x.Item2) if (u.Value != null && !(images.TryGetValue("p:" + u.Key.Id, out b) && b != null)) images["p:" + u.Key.Id] = u.Value; }, "Übersicht", "Programme");
            Load("Aufräumen", () => { foreach (var m in junk) m.Size = m.Measure(); return true; }, x => junkReady = true, "Übersicht");
            Load("Autostart", fetchStartup, x => { startup = x; startupReady = true; foreach (var a in x) if (a.Picture != null) images["s:" + a.Key] = a.Picture; Clean(); }, "Übersicht", "Verlauf");
            Load("Wiederherstellung", RestorePoints.List, x => points = x);
            if (!updateSearched && SearchOnStart) { updateSearched = true; var y = SearchUpdate(false); }
            if (devices == null) Load("Hardware", Hardware.Read, x => devices = x, "Übersicht");
            Load("Icons", () =>
            {
                var d = new Dictionary<string, ImageSource>();
                foreach (var p in programs.Values.SelectMany(x => x)) d["p:" + p[0]] = IconStore.Load(IconStore.PathFor(p[1]));
                foreach (var a in apps) d["a:" + a[0]] = IconStore.App(a[0]);
                return d;
            }, x => { foreach (var k in x) if (k.Value != null) images[k.Key] = k.Value; LoadNetworkIcons(); }, "Programme", "Windows-Apps", "Installationspaket", "Windows-ISO");
        }
        // Tests put something else in here so that they do not read the PC.
        internal Func<HashSet<string>> fetchInstalled = Winget.Installed; internal Func<List<ArpEntry>> fetchEntries = InstalledApps.All; internal Func<HashSet<string>> fetchApps = () => WindowsApps.Existing(Admin());
        void LoadPrograms()
        {
            Load("Programme", () => { var i = fetchInstalled(); foreach (var p in AllApps) if (IconStore.Installed(p[1], !GitHub.Is(p[0])) || Runtimes.Present(p[0])) i.Add(p[0]); Detection.Correct(i, fetchEntries()); return i; }, x => { installed = x; Clean(); }, "Übersicht", "Deinstallieren");
        }
        // What the "Uninstall" page shows: programs and apps.
        void LoadRemovable()
        {
            Load("Deinstallieren", () => { var l = InstalledApps.List(fetchEntries()); return Tuple.Create(l, l.ToDictionary(p => p.K, p => IconStore.Load(p.Icon))); },
                x => { onThisPc = x.Item1; foreach (var b in x.Item2) if (b.Value != null) images[b.Key] = b.Value; Clean(); });
            Load("Windows-Apps", () => { var present = fetchApps(); return Tuple.Create(present, WindowsApps.Data(AllApps.Select(p => AppPackage(p, present)).Where(a => a != null))); }, x => { presentApps = x.Item1; appData = x.Item2; Clean(); }, "Programme", "Deinstallieren");
        }
        // Reads only the installed programs anew. Updates, restore points and everything else stay as they are.
        // The old list of WinGet and of the apps stays until the new one is there. Otherwise valid check marks would drop out in between.
        void ReloadPrograms()
        {
            if (loading.Contains("Deinstallieren") || loading.Contains("Windows-Apps")) return; IconStore.Forget(); onThisPc = null; foreach (var s in new[] { "Programme", "Deinstallieren", "Windows-Apps" }) loadError.Remove(s);
            if (!loading.Contains("Programme")) LoadPrograms(); LoadRemovable(); FillResults(); Accessibility.Announcement(this, ReadingPrograms());
        }
        static string ReadingPrograms() { return Localization.T("Reading installed programs …", "Installierte Programme werden gelesen …"); }
        // Queued items that have been settled in the meantime drop out of the job.
        void Clean()
        {
            var present = new HashSet<string>(AllApps.Where(IsInstalled).Select(p => "p:" + p[0]));
            var gone = onThisPc == null || presentApps == null ? null : new HashSet<string>(Removable().Select(p => p.K));
            if (job.RemoveAll(p => present.Contains(p.K) || (gone != null && p.K.StartsWith("d:") && !gone.Contains(p.K)) || (startupReady && p.Start != null && !startup.Any(e => e.Key == p.Start.Key && e.Stamp == p.Start.Stamp && (p.Deletes || e.On == p.Start.On)))) > 0) { DrawNav(); DrawBottom(); }
        }
        // What has no icon on this PC gets one from the internet.
        void LoadNetworkIcons()
        {
            var missing = iconSources.Where(x => !images.ContainsKey("p:" + x.Key)).ToList(); if (missing.Count == 0) return;
            Load("Icons (Internet)", () => IconStore.Network(missing.Select(x => x.Value)), d => { ImageSource b; foreach (var x in missing) if (d.TryGetValue(x.Value, out b)) images["p:" + x.Key] = b; }, "Programme", "Programm-Updates", "Installationspaket", "Windows-ISO");
        }
        internal static bool Admin() { using (var i = System.Security.Principal.WindowsIdentity.GetCurrent()) return new System.Security.Principal.WindowsPrincipal(i).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator); }

        string waitingFor; // This page showed "Reading …". Once it is there, the screen reader learns of it too.
        readonly List<string> loading = new List<string>(); // a name can be in here twice, from two rounds
        async void Load<T>(string name, Func<T> fetch, Action<T> set, params string[] also)
        {
            var r = round; loadCount++; loading.Add(name);
            try { var x = await Task.Run(fetch); if (r == round) set(x); }
            catch (Exception x) { Log.Write(Localization.T("Loading ", "Laden ") + (Info.ContainsKey(name) ? Page(name) : name) + ": " + x); if (r == round) loadError[name] = x; }
            finally { loadCount--; loading.Remove(name); }
            // While somebody is typing, do not redraw in between: only refresh the results.
            if (r != round || busy || (page != name && !also.Contains(page))) return;
            if (results != null && results.IsLoaded) Refresh(); else Draw();
            if (waitingFor == name) { waitingFor = null; if (page == name || page == "Übersicht") Accessibility.Announcement(this, Page(page) + ": " + (loadError.ContainsKey(name) ? Localization.T("Loading failed", "Laden fehlgeschlagen") : Localization.T("loaded", "geladen"))); }
        }

        internal IEnumerable<Tweak> AllTweaks { get { return tweaks.Values.SelectMany(x => x); } }
        IEnumerable<string[]> AllApps { get { return programs.Values.SelectMany(x => x); } }
        bool IsInstalled(string[] p) { var a = AppEntry.Package(p); return a != null ? presentApps != null && presentApps.Contains(a) : installed != null && (installed.Contains(p[0]) || (AppPackages.TryGetValue(p[0], out a) && presentApps != null && presentApps.Contains(a))); }

        // Programs from the uninstall keys, plus those from our own list that are installed as an Appx package (Xbox, for example).
        // The package is fixed in the list, is named like the identifier or is stated here. The display name alone could hit a foreign package.
        // iTunes and EarTrumpet are in the Store too, WinGet does not match those versions.
        static readonly Dictionary<string, string> AppPackages = new Dictionary<string, string>
        {
            { "Anthropic.Claude", "Claude" }, { "Microsoft.Teams", "MSTeams" }, { "SlackTechnologies.Slack", "com.tinyspeck.slackdesktop" }, { "Proton.ProtonPass", "ProtonPass" },
            { "M2Team.NanaZip", "40174MouriNaruto.NanaZip" }, { "File-New-Project.EarTrumpet", "40459File-New-Project.EarTrumpet" }, { "LocalSend.LocalSend", "11157TienDoNam.LocalSend" }, { "Apple.iTunes", "AppleInc.iTunes" }
        };
        internal static string AppPackage(string[] p, ICollection<string> present)
        {
            var a = AppEntry.Package(p); if (a == null && !AppPackages.TryGetValue(p[0], out a)) a = p[0];
            return present.Contains(a) ? a : null;
        }
        List<InstalledApp> Removable()
        {
            var l = new List<InstalledApp>(onThisPc);
            if (presentApps != null) foreach (var p in AllApps.Where(IsInstalled))
            {
                var app = AppPackage(p, presentApps);
                DateFormat d; if (app != null) l.Add(new InstalledApp { Date = appData.TryGetValue(app, out d) ? d : null, Name = p[1], App = app, IconImage = "p:" + p[0] });
            }
            return InstalledApps.Sorted(l, newestFirst);
        }

        // ---------- Items ----------
        // Every kind of change explains itself: "What" in simple words, "Details" with the technical part. Only what WUT really does is stated here.
        // Where a program comes from and how it is installed. Applies to installing and to updates.
        static string Origin(string id)
        {
            if (DirectDownload.Is(id)) return DirectDownload.Details(id);
            if (GitHub.Is(id)) return Localization.T("WUT downloads the latest installer from the program's GitHub project and checks it against the checksum from GitHub. The installer opens its own window.", "WUT lädt den neuesten Installer aus dem GitHub-Projekt des Programms und vergleicht ihn mit der Prüfsumme von GitHub. Der Installer öffnet ein eigenes Fenster.");
            return (Winget.Source(id) == "msstore" ? Localization.T("WUT gets the latest version from the Microsoft Store, using WinGet from Microsoft.", "WUT holt die neueste Version mit WinGet von Microsoft aus dem Microsoft Store.") : Localization.T("WUT gets the latest version with WinGet, Microsoft's package manager.", "WUT holt die neueste Version mit WinGet, der Paketverwaltung von Microsoft."))
                + Localization.T(" It is installed in the background. Some programs still open their own window.", " Installiert wird im Hintergrund. Manche Programme öffnen trotzdem ein eigenes Fenster.");
        }
        static string Identifier(string id)
        {
            if (DirectDownload.Is(id)) return Localization.T("Download: ", "Download: ") + DirectDownload.Sources[id].url + Localization.T("\nSigned by: ", "\nSigniert von: ") + DirectDownload.Sources[id].company;
            if (!GitHub.Is(id)) return Localization.T("Package ID: ", "Paketkennung: ") + id + Localization.T("\nSource: ", "\nQuelle: ") + (Winget.Source(id) == "msstore" ? "Microsoft Store (msstore)" : "WinGet (winget)");
            var g = GitHub.Remembered(id); return Localization.T("Installer from ", "Installer von ") + "github.com/" + GitHub.Project(id) + (g == null ? "" : Localization.T("\nLast known version: ", "\nZuletzt bekannte Version: ") + g.tag_name.TrimStart('v', 'V'));
        }
        internal static QueueItem ItemRemove(InstalledApp p)
        {
            QueueItem q = null; var wait = new Patience();
            return q = new QueueItem { Wait = wait, K = p.K, Name = () => p.Name, Kind = () => Localization.T("Uninstall program", "Programm deinstallieren"), HistoryKind = () => Localization.T("Program uninstalled", "Programm deinstalliert"),
                Action = z =>
                {
                    // If remembering goes wrong, only the search for leftovers is dropped.
                    if (p.App == null) try { q.Trace = Leftovers.Remember(p, InstalledApps.All()); } catch (Exception x) { Log.Write(p.Name + ": " + x); }
                    InstalledApps.Remove(p, z, wait);
                },
                What = () => p.App != null ? Localization.T("The app is removed for all users. To get it back, you have to install it again.", "Die App wird für alle Benutzer entfernt. Zurück bekommst du sie nur, wenn du sie neu installierst.")
                    : p.Arp.Length == 1 && SilentUninstall.Command(p.Arp[0]) != null ? Localization.T("WUT starts the program's own uninstaller so that it doesn't open a window. Your settings are kept. If you look for leftovers afterwards, you can choose them there. To get the program back, you have to install it again.", "WUT startet das eigene Deinstallationsprogramm so, dass es kein Fenster öffnet. Deine Einstellungen bleiben erhalten. Suchst du danach nach Resten, kannst du sie dort auswählen. Zurück bekommst du das Programm nur, wenn du es neu installierst.")
                    : Localization.T("WUT starts the program's own uninstaller through WinGet. Some programs open their own window for this. To get the program back, you have to install it again.", "WUT startet über WinGet das eigene Deinstallationsprogramm. Manche Programme öffnen dafür ein eigenes Fenster. Zurück bekommst du das Programm nur, wenn du es neu installierst."),
                Details = () => ((p.App != null ? Localization.T("App package ", "App-Paket ") + p.App + "\n" : "") + (string.IsNullOrEmpty(p.Version) ? "" : "Version " + p.Version + "\n") + (string.IsNullOrEmpty(p.Vendor) ? "" : Localization.T("Publisher: ", "Hersteller: ") + p.Vendor + "\n") + (p.Date == null ? "" : p.Date.Text + "\n") + string.Join("\n", p.Arp)).TrimEnd('\n') };
        }
        internal static QueueItem ItemApp(string[] p)
        {
            var id = p[0];
            return new QueueItem { K = "p:" + id, Name = () => p[1], Export = true, Kind = () => Localization.T("Install program", "Programm installieren"), HistoryKind = () => Localization.T("Program installed", "Programm installiert"), Action = z => { if (GitHub.Is(id)) GitHub.Install(id, z); else if (DirectDownload.Is(id)) DirectDownload.Install(id, z); else Winget.Install(id, z); },
                What = () => AppEntry.Text(p) + ". " + Origin(id), Details = () => Identifier(id), Page = DirectDownload.Is(id) ? () => DirectDownload.Page(id) : (Func<string>)null };
        }
        // Some programs need a second one. It goes into the job first.
        void QueueApp(string[] p)
        {
            var id = AppEntry.Extra(p); var add = id != null && !IsInstalled(p) ? AllApps.First(x => x[0] == id) : null;
            if (add != null && !IsInstalled(add)) Remember(ItemApp(add));
            Remember(ItemApp(p));
        }
        internal static QueueItem ItemTweak(Tweak t)
        {
            var on = TweakCore.Active(t);
            return new QueueItem { K = "t:" + t.id, Name = () => t.Name, Export = !on, Kind = () => on ? Localization.T("Undo tweak", "Tweak rückgängig machen") : Localization.T("Turn on tweak", "Tweak einschalten"), HistoryKind = () => on ? Localization.T("Tweak undone", "Tweak rückgängig gemacht") : Localization.T("Tweak turned on", "Tweak eingeschaltet"), HistoryKey = "t:" + t.id, Restart = t.restart, Risk = on ? 0 : t.risk,
                What = () => !on ? t.Text + Localization.T(" You can undo this from the history.", " Über den Verlauf machst du das rückgängig.") : t.reg == null && t.services == null ? Localization.T("Windows is set back with the command below.", "Windows wird mit dem Befehl unten zurückgestellt.") : BackupStore.Fetch(t.id) != null ? Localization.T("Your previous values are restored from the backup.", "Deine bisherigen Werte werden aus der Sicherung wiederhergestellt.") : Localization.T("The Windows defaults are set, because there is no backup of your previous values.", "Es werden die Standardwerte von Windows gesetzt, weil es keine Sicherung deiner bisherigen Werte gibt."),
                Details = () => TweakCore.Preview(t, !on), Action = z => { if (on) TweakCore.Disable(t); else TweakCore.Enable(t); } };
        }
        internal static QueueItem ItemWindowsApp(string[] a) { return new QueueItem { K = "a:" + a[0], Name = () => AppEntry.AppName(a), Export = true, Kind = () => Localization.T("Remove Windows app for all users", "Windows-App für alle Benutzer entfernen"), HistoryKind = () => Localization.T("Windows app removed", "Windows-App entfernt"),
            What = () => AppEntry.AppText(a) + ". " + Localization.T("The app is removed for all users and no longer set up for new ones. You can get it back from the Microsoft Store.", "Die App wird für alle Benutzer entfernt und für neue nicht mehr eingerichtet. Über den Microsoft Store bekommst du sie zurück."), Details = () => Localization.T("App package ", "App-Paket ") + a[0], Action = z => WindowsApps.Remove(a[0]) }; }
        internal static QueueItem ItemStartup(StartupEntry e)
        {
            var on = !e.On;
            return new QueueItem { K = "s:" + e.Key, Name = () => e.Display, Kind = () => on ? Localization.T("Turn on startup", "Autostart einschalten") : Localization.T("Turn off startup", "Autostart ausschalten"), HistoryKind = () => on ? Localization.T("Startup turned on", "Autostart eingeschaltet") : Localization.T("Startup turned off", "Autostart ausgeschaltet"), HistoryKey = "s:" + e.Key, Start = e,
                What = () => on ? Localization.T("The entry starts together with Windows again. You can turn it off at any time.", "Der Eintrag startet wieder zusammen mit Windows. Du kannst ihn jederzeit ausschalten.") : Localization.T("The entry no longer starts together with Windows. The program stays installed and opens normally. You can turn it back on at any time.", "Der Eintrag startet nicht mehr zusammen mit Windows. Das Programm bleibt installiert und lässt sich normal öffnen. Du kannst ihn jederzeit wieder einschalten."),
                Details = () => e.Source() + ": " + StartCommand(e.Command) + "\n" + (on ? Localization.T("Off → On", "Aus → An") : Localization.T("On → Off", "An → Aus")), Action = z => Startup.Set(e, on) };
        }
        // The same identifier as for switching: both at once is not possible.
        internal static QueueItem ItemDelete(StartupEntry e)
        {
            var id = "start-" + Guid.NewGuid().ToString("N"); 
            return new QueueItem { K = "s:" + e.Key, Deletes = true, Start = e, Name = () => e.Display, Kind = () => Localization.T("Delete startup entry", "Autostart-Eintrag löschen"), HistoryKind = () => Localization.T("Startup entry deleted", "Autostart-Eintrag gelöscht"), HistoryKey = "l:" + id,
                What = () => (e.Broken ? Localization.T("Only the broken startup entry is deleted. You can bring it back from the history.", "Nur der defekte Autostart-Eintrag wird gelöscht. Über den Verlauf bekommst du ihn zurück.") : Localization.T("Only the startup entry is deleted, not the program. Turning it off is often enough. You can bring it back from the history.", "Nur der Autostart-Eintrag wird gelöscht, nicht das Programm. Ausschalten reicht oft. Über den Verlauf bekommst du ihn zurück.")),
                Details = () => (e.Reason == null ? "" : e.Reason() + "\n") + e.Source() + ": " + StartCommand(e.Command), Action = z => Startup.Delete(e, id) };
        }
        internal static QueueItem ItemUndo(string id, StartupBackup s)
        {
            return new QueueItem { K = "r:" + id, Name = () => new StartupEntry { Name = s.Name }.Display, Kind = () => Localization.T("Restore startup entry", "Autostart-Eintrag wiederherstellen"), HistoryKind = () => Localization.T("Startup entry restored", "Autostart-Eintrag wiederhergestellt"),
                What = () => Localization.T("The deleted entry comes back exactly as it was, turned on or off as before.", "Der gelöschte Eintrag kommt genau so zurück, wie er war, ein- oder ausgeschaltet wie vorher."), Details = () => (s.Pfad == null ? "" : s.Pfad + "\n") + StartCommand(s.Befehl), Action = z => Startup.Fetch(id) };
        }
        static string StartCommand(string s) { return string.IsNullOrWhiteSpace(s) ? Localization.T("(empty)", "(leer)") : s; }
        internal static QueueItem ItemUpdate(AppUpdate u) { QueueItem q = null; string now = null; return q = new QueueItem { K = "v:" + u.Id, Name = () => u.Name, Kind = () => Localization.T("Update from " + u.Old + " to " + u.New, "Von " + u.Old + " auf " + u.New + " aktualisieren"), HistoryKind = () => now == null ? Localization.T("Updated from " + u.Old + " to " + u.New, "Aktualisiert von " + u.Old + " auf " + u.New) : Localization.T("Update to " + u.New + " ran, program reports version " + now, "Update auf " + u.New + " ausgeführt, Programm meldet Version " + now),
            Action = z => { now = TriedUpdates.Update(u, z); q.Note = now == null ? (Func<string>)null : () => Localization.T("The update ran without an error, but the program reports version " + now + " instead of " + u.New + ". That's why it is still offered. You can find it at the end of the “Program updates” page.", "Das Update lief ohne Fehler durch, aber das Programm meldet Version " + now + " statt " + u.New + ". Deshalb wird es weiter angeboten. Du findest es am Ende der Seite „Programm-Updates“."); },
            What = () => Localization.T("Version " + u.Old + " is replaced with " + u.New + ". ", "Version " + u.Old + " wird durch " + u.New + " ersetzt. ") + Origin(u.Id), Details = () => Identifier(u.Id) }; }
        internal static QueueItem ItemJunk(Junk m) { return new QueueItem { K = "c:" + m.Id, Name = m.Name, Kind = () => Localization.T("Delete, ", "Löschen, ") + Size(m.Size), HistoryKind = () => Localization.T("Deleted, about ", "Gelöscht, etwa ") + Size(m.Size), Risk = m.Risk, Action = z => m.Delete(),
            What = () => m.Text() + ". " + Localization.T("This frees about " + Size(m.Size) + ". Deleted files can't be brought back.", "Das gibt etwa " + Size(m.Size) + " frei. Gelöschte Dateien lassen sich nicht zurückholen."), Details = m.Location }; }
        // A mode for Windows Update. What applied before is taken back first.
        internal static QueueItem ItemMode(Tweak x, Tweak[] all)
        {
            return new QueueItem
            {
                K = "u:" + x.id, Name = () => x.Name, Kind = () => Localization.T("Change Windows Update", "Windows Update umstellen"), HistoryKind = () => Localization.T("Windows Update changed", "Windows Update umgestellt"), Risk = x.risk,
                What = () => x.Text + Localization.T(" You can switch back at any time on the “Windows Update” page.", " Auf der Seite „Windows Update“ kannst du jederzeit wieder wechseln."),
                Details = () => string.Join("\n", all.Where(u => u.id != x.id && TweakCore.Active(u)).Select(u => TweakCore.Preview(u, false)).Concat(x.reg == null ? new string[0] : new[] { TweakCore.Preview(x, true) })),
                Action = z => { foreach (var u in all.Where(u => u.id != x.id && (TweakCore.Active(u) || BackupStore.Fetch(u.id) != null))) TweakCore.Disable(u); if (x.reg != null) TweakCore.Enable(x); }
            };
        }
        internal static QueueItem ItemTool(Tool w) { return new QueueItem { K = "w:" + w.id, Name = () => w.Name, Kind = () => w.Button,
            What = () => (w.id.StartsWith("dns-") ? Localization.T("Changes the DNS server of all connected network adapters. ", "Stellt den DNS-Server aller verbundenen Netzwerkadapter um. ") : "") + w.Text.TrimEnd('.') + ".", Risk = w.risk, Details = () => w.id == "winget" ? WingetRepair.Details(w.command) : Localization.Set(w.command), Restart = w.restart ? "pc" : null, HistoryKind = () => Localization.T("Tool run", "Werkzeug ausgeführt"), Action = z => Runner.PowerShell(Localization.Set(w.command), z) }; }

        // ---------- Rows ----------
        internal static string Size(long b) { return b >= 1073741824 ? (b / 1073741824.0).ToString("0.0", Localization.Culture) + " GB" : Math.Round(b / 1048576.0) + " MB"; }

        void Header(string t, string u)
        {
            var h = Text(t, "Text", true); h.FontSize = 25; h.Margin = new Thickness(0, 0, 0, 3); AutomationProperties.SetHeadingLevel(h, AutomationHeadingLevel.Level1);
            content.Children.Add(h);
            if (u == null) return;
            var x = Text(u, "Muted"); x.MaxWidth = 720; x.HorizontalAlignment = HorizontalAlignment.Left; x.Margin = new Thickness(0, 0, 0, 14); content.Children.Add(x);
        }

        // Stands above pages on which a check mark means remove.
        void HintGone(string s)
        {
            var i = new StackPanel(); i.Children.Add(Text(Localization.T("This page uninstalls, it doesn't install.", "Hier wird deinstalliert, nicht installiert."), "Red", true)); i.Children.Add(Text(s, "Text", false, "FsSmall"));
            content.Children.Add(RedBox(i));
        }
        static Border RedBox(UIElement x)
        {
            var b = new Border { Child = x, BorderThickness = new Thickness(1), Padding = new Thickness(16, 10, 16, 11), Margin = new Thickness(0, 0, 0, 14) };
            ColorOf(b, Border.BackgroundProperty, "RedZone"); ColorOf(b, Border.BorderBrushProperty, "RedBorder"); b.SetResourceReference(Border.CornerRadiusProperty, "R3"); return b;
        }

        UIElement TitleText(string s)
        {
            var t = Text(s, "Text", true); AutomationProperties.SetHeadingLevel(t, AutomationHeadingLevel.Level2);
            return new Border { Child = t, Margin = new Thickness(0, 22, 0, 8) };
        }
        // The rows of a list go in here. They lie together on a round surface. Its padding keeps them away from the corners.
        StackPanel List(Panel p, double top = 0)
        {
            var i = new StackPanel(); p.Children.Add(Surface(i, top)); return i;
        }
        Border Surface(UIElement x, double top)
        {
            var b = new Border { Child = x, Padding = new Thickness(8, 8, 8, 8 - Spacing), Margin = new Thickness(0, top, 0, 0) };
            ColorOf(b, Border.BackgroundProperty, "Surface"); b.SetResourceReference(Border.CornerRadiusProperty, "R3"); return b;
        }
        // Heading with list, both on the same surface.
        StackPanel Section(Panel p, string s)
        {
            var i = List(p, 14); var t = Text(s, "Text", true); t.Margin = new Thickness(6, 4, 6, 9); AutomationProperties.SetHeadingLevel(t, AutomationHeadingLevel.Level2); i.Children.Add(t); return i;
        }

        // Heading that expands and collapses. "group" is the key from the lists.
        // While searching everything is always open.
        void Group(StackPanel p, string group, int total, UIElement right, Action<StackPanel> fillThem)
        {
            var k = page + "/" + group; var name = Localization.Name(group); var up = search != "" || !collapsed.Contains(k);
            var t = Text(name, "Text", true);
            var z = Text(total.ToString(), "Muted", false, "FsSmall"); z.Margin = new Thickness(8, 0, 0, 0); z.VerticalAlignment = VerticalAlignment.Center;
            var s = new StackPanel { Orientation = Orientation.Horizontal }; s.Children.Add(t); s.Children.Add(z);
            var b = new Disclosure { Style = (Style)FindResource("Group"), Content = s, IsChecked = up, IsEnabled = search == "", TabIndex = 0 }; AutomationProperties.SetName(b, name); AutomationProperties.SetHeadingLevel(b, AutomationHeadingLevel.Level2);
            var d = new DockPanel(); KeyboardNavigation.SetTabNavigation(d, KeyboardNavigationMode.Local); if (right != null && up) { DockPanel.SetDock(right, Dock.Right); d.Children.Add(right); }
            d.Children.Add(b); var i = new StackPanel();
            // If there is no space for the heading next to the button, the button moves below it.
            if (right != null) d.SizeChanged += (o, e) => { var bottom = Narrow && e.NewSize.Width - right.DesiredSize.Width < 230; DockPanel.SetDock(right, bottom ? Dock.Bottom : Dock.Right); };
            d.Margin = new Thickness(6, 2, 0, 7); var h = List(p, 14); h.Children.Add(d); h.Children.Add(i);
            if (up) fillThem(i);
            b.Click += (o, e) =>
            {
                if (b.IsChecked == true) { collapsed.Remove(k); i.Children.Clear(); fillThem(i); } else { collapsed.Add(k); i.Children.Clear(); }
                if (right != null) { if (!d.Children.Contains(right)) { DockPanel.SetDock(right, Dock.Right); d.Children.Insert(0, right); } right.Visibility = b.IsChecked == true ? Visibility.Visible : Visibility.Collapsed; }
                QueueGroups();
            };
        }
        void QueueGroups() { if (saveGroups) ValueStore.Write(Settings, "Eingeklappt", string.Join("|", collapsed)); }
        internal bool saveGroups = true;
        // One button for all groups of the page.
        Button ToggleAll(IEnumerable<string> names)
        {
            var l = names.Select(n => page + "/" + n).ToList(); Button b = null;
            b = Button("", () => { if (l.All(collapsed.Contains)) collapsed.ExceptWith(l); else collapsed.UnionWith(l); QueueGroups(); FillResults(); }); b.Tag = l;
            Action text = () => b.Content = l.All(collapsed.Contains) ? Localization.T("Expand all", "Alle ausklappen") : Localization.T("Collapse all", "Alle einklappen"); text();
            refreshResults = () => { text(); b.IsEnabled = search == ""; };
            return b;
        }
        Action refreshResults;

        FrameworkElement IconOf(string k, string name)
        {
            const double g = 32; ImageSource b;
            if (images.TryGetValue(k, out b) && b != null)
            {
                var i = new SilentImage { Source = b, Width = g, Height = g, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
                RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
                // Black icons on a dark and white ones on a light background get a surface behind them.
                double l; if (!brightness.TryGetValue(b, out l)) brightness[b] = l = IconStore.Brightness((System.Windows.Media.Imaging.BitmapSource)b);
                if (l < 0 || (Dark ? l > 55 : l < 225)) return i;
                i.Margin = new Thickness(0); i.Width = i.Height = g * .78;
                var u = new Border { Child = i, Width = g, Height = g, Margin = new Thickness(0, 0, 12, 0), Background = Dark ? Brushes.White : new SolidColorBrush(C("#2b3038")), VerticalAlignment = VerticalAlignment.Center };
                u.SetResourceReference(Border.CornerRadiusProperty, "R2"); return u;
            }
            int h = 7; foreach (var c in name) h = unchecked(h * 31 + c); h = ((h % 360) + 360) % 360;
            var t = new SilentText { Text = name.Substring(0, 1).ToUpper(Localization.Culture), Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = g * .47, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var r = new Border { Child = t, Width = g, Height = g, Margin = new Thickness(0, 0, 12, 0), Background = new SolidColorBrush(Tint(h)), VerticalAlignment = VerticalAlignment.Center };
            r.SetResourceReference(Border.CornerRadiusProperty, "R2");
            return r;
        }
        static Color Tint(double h)
        {
            Func<double, byte> f = n => { var k = (n + h / 30) % 12; return (byte)(255 * (.29 - .145 * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1)))); };
            return Color.FromRgb(f(0), f(8), f(4));
        }

        // Content of a row: icon, name with marker, description, any elements on the right.
        FrameworkElement Row(FrameworkElement icon, string name, string text, int risk, params UIElement[] right)
        {
            return Row(icon, name, text, risk > 0 ? Marker(RiskText(risk), risk) : null, right);
        }
        FrameworkElement Row(FrameworkElement icon, string name, string text, Border m, params UIElement[] right)
        {
            var d = new DockPanel();
            if (icon != null) d.Children.Add(icon);
            var r = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (var x in right) if (x != null) r.Children.Add(x);
            DockPanel.SetDock(r, Dock.Right); d.Children.Add(r);
            var header = new DockPanel { LastChildFill = false }; var n = Text(name, "Text", true);
            if (m != null) { DockPanel.SetDock(m, Dock.Right); header.LastChildFill = true; var g = new Grid { HorizontalAlignment = HorizontalAlignment.Left }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); Grid.SetColumn(m, 1); g.Children.Add(n); g.Children.Add(m); header.Children.Add(g); }
            else header.Children.Add(n);
            if (string.IsNullOrEmpty(text)) { d.Children.Add(header); Stacked(d, r); return d; }
            var t = Text(text, "Muted", false, "FsSmall");
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; s.Children.Add(header); s.Children.Add(t); d.Children.Add(s);
            d.Tag = t; Stacked(d, r); return d;
        }
        // If there is hardly any space for the text next to buttons, they move below it. That only happens if the chosen size goes beyond the screen.
        void Stacked(DockPanel d, StackPanel r)
        {
            if (r.Children.Count == 0) return;
            d.SizeChanged += (o, e) =>
            {
                var bottom = Narrow && e.NewSize.Width - r.DesiredSize.Width < 230; if (bottom == (DockPanel.GetDock(r) == Dock.Bottom)) return;
                DockPanel.SetDock(r, bottom ? Dock.Bottom : Dock.Right); r.HorizontalAlignment = bottom ? HorizontalAlignment.Right : HorizontalAlignment.Stretch; r.Margin = new Thickness(0, bottom ? 6 : 0, 0, 0);
            };
        }

        // "alone": the only row of its section. The surface below is already its card, a second border inside would be double.
        Border Card(UIElement x, bool alone = false)
        {
            if (alone) return new Border { Child = x, Padding = new Thickness(6, 0, 6, 5), Margin = new Thickness(0, 0, 0, Spacing) };
            return new Border { Child = x, Style = (Style)FindResource("Row") };
        }

        // What a set check mark means is stated on the right of the row. Its space stays free so that nothing jumps.
        // Narrow tiles have no space on the right, there it takes the place of the description meanwhile.
        CheckBox CheckBox(string k, string name, FrameworkElement row, Func<QueueItem> p, Action after = null, bool tile = false)
        {
            var gone = Removed(page); var c = new CheckBox { Content = row, IsChecked = Queued(k), Style = (Style)FindResource("RowCheck"), Tag = gone ? "gone" : null };
            AutomationProperties.SetName(c, name);
            var v = Text(gone ? Localization.T("Will be removed", "Wird entfernt") : Localization.T("Queued", "Vorgemerkt"), gone ? "Red" : "Accent", true, "FsSmall"); var t = tile ? row.Tag as TextBlock : null;
            StackPanel r = null;
            if (t == null) { v.Margin = new Thickness(12, 0, 0, 0); r = ((DockPanel)row).Children.OfType<StackPanel>().First(x => DockPanel.GetDock(x) == Dock.Right); r.Children.Insert(0, v); foreach (FrameworkElement x in r.Children) x.HorizontalAlignment = HorizontalAlignment.Right; }
            else { var e = (Panel)t.Parent; var i = e.Children.IndexOf(t); e.Children.RemoveAt(i); var g = new Grid(); g.Children.Add(t); g.Children.Add(v); v.VerticalAlignment = VerticalAlignment.Top; e.Children.Insert(i, g); }
            Action show = () =>
            {
                var on = c.IsChecked == true; v.Visibility = on ? Visibility.Visible : r != null && r.Orientation == Orientation.Vertical ? Visibility.Collapsed : Visibility.Hidden; if (t != null) t.Visibility = on ? Visibility.Hidden : Visibility.Visible;
                AutomationProperties.SetItemStatus(c, on ? v.Text : ""); AutomationProperties.SetHelpText(c, on ? v.Text : gone ? Localization.T("Check to remove", "Zum Entfernen anhaken") : "");
            };
            // In a narrow window it moves above what is on the right so that the name keeps enough space.
            if (r != null && r.Children.Count > 1) row.SizeChanged += (o, e) => { r.Orientation = e.NewSize.Width < 500 ? Orientation.Vertical : Orientation.Horizontal; show(); };
            show(); c.Click += (o, e) => { if (c.IsChecked == true) Remember(p()); else Unqueue(k); show(); if (after != null) after(); };
            return c;
        }

        // Grays out the content of a row. What is on the right stays easy to read.
        static void Gray(FrameworkElement row) { foreach (FrameworkElement e in ((DockPanel)row).Children) if (DockPanel.GetDock(e) != Dock.Right) e.SetResourceReference(OpacityProperty, "Dim"); }

        UIElement SwitchRow(string k, bool on, FrameworkElement icon, string name, string text, int risk, Func<QueueItem> p, UIElement extra = null)
        {
            var v = Text(Localization.T("Queued", "Vorgemerkt"), "Accent", true, "FsSmall"); v.Margin = new Thickness(8, 0, 0, 0);
            var s = new CheckBox { Style = (Style)FindResource("Switch"), IsChecked = on != Queued(k), Margin = new Thickness(10, 0, 0, 0) };
            AutomationProperties.SetName(s, name);
            var b = Card(Row(icon, name, text, risk, v, extra, s));
            Action show = () => { var w = Queued(k); v.Visibility = w ? Visibility.Visible : Visibility.Hidden; b.Tag = w ? "on" : null; s.IsChecked = on != w; AutomationProperties.SetItemStatus(s, w ? v.Text : ""); AutomationProperties.SetHelpText(s, w ? v.Text : ""); };
            show(); s.Click += (o, e) => { if (Queued(k)) Unqueue(k); else Remember(p()); show(); };
            return b;
        }

        Action startRefresh; // refreshes the button "Clean up broken entries"
        // A row in startup: switching and deleting exclude each other. What is queued for deletion cannot be switched.
        UIElement StartupRow(StartupEntry e)
        {
            var k = "s:" + e.Key; var name = e.Display + (e.Broken ? Localization.T(", broken", ", defekt") : "");
            // Both texts lie on top of each other so that nothing jumps on switching.
            var on = Text(Localization.T("Queued", "Vorgemerkt"), "Accent", true, "FsSmall"); var gone = Text(Localization.T("Will be deleted", "Wird gelöscht"), "Red", true, "FsSmall"); on.HorizontalAlignment = gone.HorizontalAlignment = HorizontalAlignment.Right;
            var v = new Grid { Margin = new Thickness(12, 0, 0, 0) }; v.Children.Add(on); v.Children.Add(gone);
            var s = new CheckBox { Style = (Style)FindResource("Switch"), Margin = new Thickness(10, 0, 0, 0) }; AutomationProperties.SetName(s, name);
            var l = Button("", () => { }, "LinkRemove"); l.MinWidth = 78; l.HorizontalAlignment = HorizontalAlignment.Right;
            var keys = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; keys.Children.Add(l); keys.Children.Add(s);
            var r = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; r.Children.Add(v); r.Children.Add(keys);
            var text = (e.Reason == null ? "" : (e.Broken ? "" : Localization.T("Can't be checked: ", "Nicht prüfbar: ")) + e.Reason() + "\n") + e.Source() + ": " + StartCommand(e.Command);
            var z = Row(IconOf(k, e.Display), e.Display, text, e.Broken ? Marker(Localization.T("Broken", "Defekt"), 1) : null, r); var b = Card(z);
            Action show = () =>
            {
                var p = job.FirstOrDefault(x => x.K == k); var deletes = p != null && p.Deletes; var state = p == null ? "" : deletes ? gone.Text : on.Text;
                on.Visibility = p != null && !deletes ? Visibility.Visible : Visibility.Hidden; gone.Visibility = deletes ? Visibility.Visible : Visibility.Hidden; v.Visibility = p == null && r.Orientation == Orientation.Vertical ? Visibility.Collapsed : Visibility.Visible;
                b.Tag = p == null ? null : deletes ? "gone" : "on"; s.IsChecked = e.On != (p != null && !deletes); s.IsEnabled = !deletes && e.Name.Length > 0;
                l.Content = deletes ? Localization.T("Keep", "Behalten") : Localization.T("Delete", "Löschen"); AutomationProperties.SetName(l, deletes ? Localization.T("Keep " + e.Display, e.Display + " behalten") : Localization.T("Delete " + e.Display, e.Display + " löschen"));
                foreach (var c in new Control[] { s, l }) { AutomationProperties.SetItemStatus(c, state); AutomationProperties.SetHelpText(c, state != "" ? state : e.Broken ? e.Reason() : ""); }
            };
            z.SizeChanged += (o, x) => { r.Orientation = x.NewSize.Width < 560 ? Orientation.Vertical : Orientation.Horizontal; show(); };
            show(); s.Click += (o, x) => { if (Queued(k)) Unqueue(k); else Remember(ItemStartup(e)); show(); };
            l.Click += (o, x) => { var w = job.Any(p => p.K == k && p.Deletes); Unqueue(k); if (!w) Remember(ItemDelete(e)); show(); if (startRefresh != null) startRefresh(); };
            return b;
        }

        Panel MakeGrid(IEnumerable<UIElement> l, double width = 0)
        {
            // The spacing of the last column sticks out on the right so that everything lines up with the search box.
            
            var g = new System.Windows.Controls.Primitives.UniformGrid { VerticalAlignment = VerticalAlignment.Top, Columns = 3, Margin = new Thickness(0, 0, -Spacing, 0) };
            foreach (var x in l) { g.Children.Add(x); var f = x as FrameworkElement; if (f != null) f.Margin = new Thickness(0, 0, Spacing, Spacing); }
            g.SizeChanged += (o, e) => { var n = Math.Max(1, (int)(e.NewSize.Width / (width > 0 ? width : 275))); if (width > 0) n = Halves(n); if (g.Columns != n) g.Columns = n; };
            return g;
        }

        // Short choice of eight boxes: 8, 4, 2 or 1 per row, so that none is left over alone.
        static int Halves(int n) { return n >= 8 ? 8 : n >= 4 ? 4 : Math.Min(n, 2); }
        // Every row has its own height here so that a long description does not stretch all the others.
        static Panel GridFree(IEnumerable<UIElement> l)
        {
            var g = new Grid { VerticalAlignment = VerticalAlignment.Top };
            foreach (var x in l) { g.Children.Add(x); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); }
            Action<int> put = n =>
            {
                if (g.ColumnDefinitions.Count == n) return;
                g.ColumnDefinitions.Clear(); for (int i = 0; i < n; i++) g.ColumnDefinitions.Add(new ColumnDefinition());
                for (int i = 0; i < g.Children.Count; i++) { Grid.SetColumn(g.Children[i], i % n); Grid.SetRow(g.Children[i], i / n); }
            };
            put(4); g.SizeChanged += (o, e) => put(Math.Max(1, (int)(e.NewSize.Width / 215)));
            return g;
        }

        // Separates sections within a category.
        UIElement Line() { var b = new Border { Height = 1, Margin = new Thickness(6, 6, 6, 12) }; ColorOf(b, Border.BackgroundProperty, "Border"); return b; }

        UIElement EmptyNote(string s) { var t = Text(s, "Muted"); t.Margin = new Thickness(0, 10, 0, 10); return t; }

        // ---------- Search ----------
        StackPanel results; Action fill;
        void Search(Action<StackPanel> f, params FrameworkElement[] buttons)
        {
            var d = new DockPanel(); KeyboardNavigation.SetTabNavigation(d, KeyboardNavigationMode.Local); if (!buttons.Any(b => b.Tag is List<string>)) refreshResults = null;
            // Enough space for typing stays next to the buttons, otherwise they slip below the search box.
            var r = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right }; foreach (var b in buttons) r.Children.Add(b);
            DockPanel.SetDock(r, Dock.Right); d.Children.Add(r); double width = 0;
            d.SizeChanged += (o, e) =>
            {
                width = Math.Max(width, r.Children.Cast<UIElement>().Sum(x => x.DesiredSize.Width)); var narrow = e.NewSize.Width - width < 180;
                DockPanel.SetDock(r, narrow ? Dock.Bottom : Dock.Right); foreach (FrameworkElement b in r.Children) b.Margin = new Thickness(8, narrow ? 8 : 0, 0, 0);
            };
            var t = Field(search, Localization.T("Search", "Suchen")); t.TabIndex = 0;
            var h = Text(Localization.T("Search", "Suchen"), "Muted"); h.IsHitTestVisible = false; h.Margin = new Thickness(16, 0, 0, 0); h.Visibility = search == "" ? Visibility.Visible : Visibility.Hidden;
            var g = new Grid(); g.Children.Add(t); g.Children.Add(h); d.Children.Add(g); content.Children.Add(d);
            var p = new StackPanel(); content.Children.Add(p); results = p; fill = () => f(p);
            t.TextChanged += (o, e) => { search = t.Text; h.Visibility = search == "" ? Visibility.Visible : Visibility.Hidden; FillResults(); hitTimer.Stop(); if (search != "") hitTimer.Start(); };
            FillResults();
        }
        // The screen reader only says how many hits there are once the input rests for a moment.
        System.Windows.Threading.DispatcherTimer hitTimer;
        void AnnounceHits()
        {
            hitTimer.Stop(); if (search == "" || results == null || !results.IsLoaded) return;
            var n = Elements(results).Count(x => x.Style != null && (x.Style == FindResource("Row") || x.Style == FindResource("RowCheck"))); Accessibility.Announcement(this, Localization.Total(n, "result", "results", "Treffer", "Treffer"));
        }
        static IEnumerable<FrameworkElement> Elements(DependencyObject o) { foreach (var k in LogicalTreeHelper.GetChildren(o).OfType<FrameworkElement>()) { yield return k; foreach (var x in Elements(k)) yield return x; } }
        void FillResults()
        {
            results.Children.Clear(); fill(); if (refreshResults != null) refreshResults();
            if (results.Children.Count == 0) results.Children.Add(EmptyNote(search == "" ? Localization.T("There is nothing here.", "Hier ist nichts vorhanden.") : Localization.T("Nothing found for “" + search + "”.", "Nichts gefunden für „" + search + "“.")));
        }
        // After loading: focus and scroll position stay, even if rows move.
        internal void Refresh()
        {
            var state = scroller.VerticalOffset; var old = System.Windows.Input.FocusManager.GetFocusedElement(this) as Control; if (old != null && !results.IsAncestorOf(old)) old = null;
            FillResults(); results.UpdateLayout();
            var fresh = old == null ? null : Controls(results).FirstOrDefault(x => x.GetType() == old.GetType() && Named(x) == Named(old) && x.IsEnabled); if (old != null) (fresh ?? Controls(results).FirstOrDefault(x => x.Focusable && x.IsEnabled && x.IsVisible) ?? navCurrent).Focus();
            scroller.ScrollToVerticalOffset(state);
        }
        static string Named(Control c) { var n = AutomationProperties.GetName(c); var i = c as ContentControl; return n != "" || i == null ? n : i.Content as string ?? ""; }
        static IEnumerable<Control> Controls(DependencyObject o)
        {
            foreach (var k in LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>()) { if (k is Control) yield return (Control)k; foreach (var x in Controls(k)) yield return x; }
        }
        bool Matches(params string[] t) { return Localization.Culture.CompareInfo.IndexOf(string.Join(" ", t), search.Trim(), System.Globalization.CompareOptions.IgnoreCase) >= 0; }
        Button Retry() { var b = Button(Localization.T("Try again", "Neu versuchen"), () => LoadAll(true)); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 4, 0, 8); return b; }
        bool Status(Panel p, string name, bool present, string waits)
        {
            Exception f;
            if (loadError.TryGetValue(name, out f)) { p.Children.Add(Box(Localization.T("Loading failed: ", "Laden fehlgeschlagen: ") + f.Message)); p.Children.Add(Retry()); return false; }
            if (!present) { p.Children.Add(EmptyNote(waits)); waitingFor = name; }
            return present;
        }

        // ---------- Pages ----------
        void PageOverview()
        {
            Header(Page("Übersicht"), null);
            if (newVersion != null) { var u = Card(Row(null, Localization.T("Version " + SelfUpdate.ReadVersion(newVersion.tag_name) + " is here", "Version " + SelfUpdate.ReadVersion(newVersion.tag_name) + " ist da"), Localization.T("You are using version ", "Du benutzt Version ") + current + ".", 0, Button(Localization.T("Update now", "Jetzt aktualisieren"), () => { var y = SwitchTo(newVersion); }, "Primary")), true); List(content, 12).Children.Add(u); }
            if (Account.Different) content.Children.Add(Box(Localization.T("The program is running as “" + Environment.UserName + "”, but “" + Account.SignedIn() + "” is signed in. Personal settings would be changed in the wrong account.",
                "Das Programm läuft unter dem Konto „" + Environment.UserName + "“, angemeldet ist aber „" + Account.SignedIn() + "“. Persönliche Einstellungen würden im falschen Konto geändert.")));
            var k = new Border { Padding = new Thickness(19, 15, 5, 3), BorderThickness = new Thickness(1), Margin = new Thickness(0, 12, 0, 0) };
            ColorOf(k, Border.BackgroundProperty, "Surface"); ColorOf(k, Border.BorderBrushProperty, "CardBorder"); k.SetResourceReference(Border.CornerRadiusProperty, "R3");
            content.Children.Add(k);
            var wait = new StackPanel();
            if (!Status(wait, "Hardware", devices != null, Localization.T("Reading hardware …", "Hardware wird gelesen …"))) k.Child = wait;
            else
            {
                var g = new List<UIElement>();
                foreach (var x in devices.Where(x => !x.Missing))
                {
                    var s = new StackPanel { Margin = new Thickness(0, 0, 14, 12) };
                    s.Children.Add(Text(x.Kind(), "Muted", false, "FsSmall"));
                    var m = Text(x.Title, "Accent", true); s.Children.Add(m);
                    if (x.Details() != "") s.Children.Add(Text(x.Details(), "Muted", false, "FsSmall"));
                    g.Add(s);
                }
                // Every row is only as high as needed, otherwise an empty surface is left at the bottom.
                k.Child = GridFree(g);
            }
            content.Children.Add(TitleText(Localization.T("At a glance", "Auf einen Blick")));
            var l = new List<UIElement>();
            foreach (var n in new[] { "Programm-Updates", "Hardware", "Autostart", "Aufräumen", "Windows Update" })
            {
                var s = n; var i = Picture(Info[s].Icon, 22); ColorOf(i, Shape.StrokeProperty, "Accent"); i.Margin = new Thickness(0, 0, 13, 0);
                var b = new Button { Content = Row(i, Page(s), loadError.ContainsKey(s) ? Localization.T("Loading failed", "Laden fehlgeschlagen") : Info[s].Short(), 0), Style = (Style)FindResource("Tile"), HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(15, 12, 15, 12), VerticalAlignment = VerticalAlignment.Stretch };
                AutomationProperties.SetName(b, Page(s) + ": " + Info[s].Short()); b.Click += (o, e) => Go(s); l.Add(b);
            }
            var gi = MakeGrid(l); gi.Margin = new Thickness(0, 0, -9, 0); foreach (FrameworkElement f in gi.Children) f.Margin = new Thickness(0, 0, 9, 9);
            content.Children.Add(gi);
        }

        // Only the question of what is already installed got no answer. The search for updates shows that WinGet works otherwise: it asks the same source.
        bool OnlyCheckMissing { get { return installed == null && loadError.ContainsKey("Programme") && Winget.Present && updates != null; } }

        void PageApps()
        {
            Header(Page("Programme"), Localization.T("Check what you want to install. Installed programs are grayed out. You can remove them under “Uninstall”.", "Hake an, was du installieren möchtest. Installierte Programme sind ausgegraut. Entfernen kannst du sie unter „Deinstallieren“."));
            Search(p =>
            {
                Exception f; if (loadError.TryGetValue("Programme", out f)) p.Children.Add(Box(OnlyCheckMissing
                    ? Localization.T("WUT could not find out which programs are already installed. You can still install programs. Message: ", "WUT konnte nicht feststellen, welche Programme schon installiert sind. Du kannst trotzdem Programme installieren. Meldung: ") + f.Message
                    : Localization.T("WinGet is not responding: ", "WinGet antwortet nicht: ") + f.Message));
                if (f != null)
                {
                    var k = new WrapPanel(); k.Children.Add(Retry()); var rep = Button(Localization.T("Repair WinGet", "WinGet reparieren"), () => { var y = RepairWinget(); }); rep.Margin = new Thickness(8, 4, 0, 8); k.Children.Add(rep); p.Children.Add(k);
                }
                if (f == null && installed == null) p.Children.Add(EmptyNote(Localization.T("Still checking what is already installed …", "Es wird noch geprüft, was schon installiert ist …")));
                // Installed ones come last in each section. A to Z applies before that so that rows are only moved once.
                var allChecked = (installed != null || f != null) && (presentApps != null || loadError.ContainsKey("Windows-Apps"));
                foreach (var g in programs)
                {
                    var l = g.Value.Where(x => Matches(x[1], AppEntry.Text(x))).ToList(); if (l.Count == 0) continue;
                    Button all = null; var vc = l.Where(x => x[0].StartsWith("Microsoft.VCRedist") && !IsInstalled(x)).ToList();
                    if (vc.Count > 1) all = Button(Localization.T("Queue all Visual C++ runtimes", "Alle Visual-C++-Runtimes vormerken"), () => { foreach (var x in vc) Remember(ItemApp(x)); Refresh(); });
                    Group(p, g.Key, l.Count, all, i => { foreach (var part in l.GroupBy(AppEntry.Section)) { if (i.Children.Count > 0) i.Children.Add(Line()); i.Children.Add(MakeGrid(part.OrderBy(x => allChecked && IsInstalled(x)).Select(x =>
                    {
                        var k = "p:" + x[0];
                        var done = IsInstalled(x); UIElement present = null; if (done) { var t = Text(Localization.T("Installed", "Installiert"), "Accent", true, "FsSmall"); t.Margin = new Thickness(8, 0, 0, 0); present = t; }
                        // For installed ones the version would be misleading: a different one can be on the PC.
                        var z = Row(IconOf(k, x[1]), x[1], AppEntry.Text(x) + (DirectDownload.Is(x[0]) && !done ? ". " + DirectDownload.State(x[0]) : ""), 0, present);
                        var c = CheckBox(k, x[1] + (done ? Localization.T(", installed", ", installiert") : ""), z, () => ItemApp(x), () => { if (AppEntry.Extra(x) != null && Queued(k)) { Unqueue(k); QueueApp(x); Refresh(); } }, true);
                        var verified = (installed != null || OnlyCheckMissing) && (AppEntry.Package(x) == null || presentApps != null || loadError.ContainsKey("Windows-Apps"));
                        c.IsEnabled = verified && !done; if (!c.IsEnabled) Gray(z); return (UIElement)c;
                    }))); } });
                }
            }, ProfileButtons(programs.Keys));
        }

        Button[] ProfileButtons(IEnumerable<string> groups) { return new[] { ToggleAll(groups), Button(Localization.T("Load profile", "Profil laden"), () => { var x = ProfileLoad(); }), Button(Localization.T("Import", "Importieren"), ImportFile), Button(Localization.T("Export", "Exportieren"), ExportFile) }; }

        async Task ProfileLoad()
        {
            var s = new StackPanel(); string choice = null;
            foreach (var p in profiles)
            {
                var q = p; var names = q.Value.Select(NameOf).Where(x => x != null);
                var b = new Button { Content = Row(null, Localization.Name(q.Key), string.Join(", ", names), 0), Style = (Style)FindResource("Option"), HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(14, 9, 14, 10), Margin = new Thickness(0, 0, 0, 8) };
                AutomationProperties.SetName(b, Localization.Name(q.Key)); b.Click += (o, e) => { choice = q.Key; cancel(); }; s.Children.Add(b);
            }
            var ask = Ask(Localization.T("Load profile", "Profil laden"), s, null); FocusOn(s.Children[0]); await ask;
            if (choice != null) QueueUp(profiles[choice], Localization.T("Profile “" + Localization.Name(choice) + "”", "Profil „" + Localization.Name(choice) + "“"));
        }
        string NameOf(string k)
        {
            var id = k.Substring(2);
            if (k.StartsWith("t:")) return AllTweaks.Where(t => t.id == id).Select(t => t.Name).FirstOrDefault();
            if (k.StartsWith("p:")) return AllApps.Where(p => p[0] == id).Select(p => p[1]).FirstOrDefault();
            return k.StartsWith("a:") ? apps.Where(a => a[0] == id).Select(AppEntry.AppName).FirstOrDefault() : null;
        }
        // Only queues what is still missing. Unknown entries are skipped.
        internal void QueueUp(IEnumerable<string> l, string source)
        {
            if ((installed == null && !OnlyCheckMissing) || presentApps == null) { Notify(Localization.T("Please wait a moment, the program list is still loading.", "Bitte warte kurz, die Programmliste wird noch geladen.")); return; }
            int fresh = 0, foreign = 0;
            foreach (var k in l.Select(DirectDownload.Current).Distinct())
            {
                if (k == null || k.Length < 3 || NameOf(k) == null) { foreign++; continue; }
                var id = k.Substring(2); QueueItem p = null;
                if (k[0] == 't') { var t = AllTweaks.First(x => x.id == id); if (!TweakCore.Active(t)) p = ItemTweak(t); }
                else if (k[0] == 'p') { var x = AllApps.First(y => y[0] == id); if (!IsInstalled(x)) p = ItemApp(x); }
                else if (presentApps.Contains(id)) p = ItemWindowsApp(apps.First(x => x[0] == id));
                if (p != null && !Queued(p.K)) { Remember(p); fresh++; }
            }
            Draw();
            Notify(source + ": " + Number(fresh) + Localization.T(" queued.", " vorgemerkt.") + (foreign > 0 ? " " + Localization.Total(foreign, "unknown entry skipped.", "unknown entries skipped.", "unbekannter Eintrag übergangen.", "unbekannte Einträge übergangen.") : ""));
        }
        // The field "programm" is not checked so that files under the former name are valid too.
        internal static List<string> ReadSelection(string json)
        {
            var a = Json.Read<Selection>(json);
            if (a == null || a.auswahl == null) throw new InvalidDataException();
            return a.auswahl;
        }
        void ImportFile()
        {
            var d = new OpenFileDialog { Filter = Localization.T("Selection (*.json)|*.json", "Auswahl (*.json)|*.json"), Title = Localization.T("Import selection", "Auswahl importieren") };
            if (d.ShowDialog(this) != true) return;
            try
            {
                if (new FileInfo(d.FileName).Length > 1000000) throw new InvalidDataException();
                QueueUp(ReadSelection(File.ReadAllText(d.FileName, Encoding.UTF8)), Localization.T("Import", "Import"));
            }
            catch (Exception x) { Log.Write("Import: " + x); Notify(Localization.T("This file contains no readable selection.", "Diese Datei enthält keine lesbare Auswahl.")); }
        }
        internal List<string> Export() { return job.Where(p => p.Export).Select(p => p.K).ToList(); }
        void ExportFile()
        {
            var l = Export();
            if (l.Count == 0) { Notify(Localization.T("Queue programs, tweaks, or apps first. They will then be saved.", "Merke zuerst Programme, Tweaks oder Apps vor. Sie werden dann gespeichert.")); return; }
            var d = new SaveFileDialog { Filter = Localization.T("Selection (*.json)|*.json", "Auswahl (*.json)|*.json"), FileName = Localization.T("Selection ", "Auswahl ") + Clock.Date(DateTime.Now) + ".json", Title = Localization.T("Export selection", "Auswahl exportieren") };
            if (d.ShowDialog(this) != true) return;
            try { File.WriteAllText(d.FileName, Json.Write(new Selection { programm = Project.Name, version = 1, auswahl = l }), Encoding.UTF8); Notify(Localization.Total(l.Count, "entry saved.", "entries saved.", "Eintrag gespeichert.", "Einträge gespeichert.")); }
            catch (Exception x) { Log.Write("Export: " + x); Notify(Localization.T("Saving failed: ", "Speichern fehlgeschlagen: ") + x.Message); }
        }

        void PageUninstall()
        {
            Header(Page("Deinstallieren"), Localization.T("All programs on this PC. Check what you want to remove. You can find preinstalled apps under “Windows apps”.", "Alle Programme auf diesem PC. Hake an, was weg soll. Vorinstallierte Apps findest du unter „Windows-Apps“."));
            HintGone(Localization.T("Checked programs are removed from this PC. To get one back, you have to install it again.", "Angehakte Programme werden von diesem PC entfernt. Zurück bekommst du sie nur, wenn du sie neu installierst."));
            Search(p =>
            {
                if (!Status(p, "Deinstallieren", onThisPc != null, ReadingPrograms())) return;
                var l = Removable().Where(y => Matches(y.Name, y.Version)).ToList(); if (l.Count == 0) return;
                var i = List(p, 14);
                foreach (var y in l)
                {
                    var x = y; var v = Text(x.Pinned ? Localization.T("Can't be removed", "Nicht entfernbar") : x.Version ?? "", x.Pinned ? "Muted" : "Accent", false, "FsSmall"); v.Margin = new Thickness(12, 0, 0, 0);
                    var am = x.Date == null ? null : x.Date.Text;
                    var z = Row(IconOf(x.IconImage ?? x.K, x.Name), x.Name, am, 0, v); var c = CheckBox(x.K, (x.Name + " " + x.Version).Trim() + (am == null ? "" : ", " + am), z, () => ItemRemove(x));
                    if (x.Pinned) { c.IsEnabled = false; Gray(z); } i.Children.Add(c);
                }
            }, SortChoice(), ReloadButton(Localization.T("Reload", "Neu laden"), ReloadPrograms));
        }
        // Next to the search box. Only the list is filled anew: search, queued items and focus stay.
        FrameworkElement SortChoice()
        {
            var t = Text(Localization.T("Sort by", "Sortieren"), "Muted", false, "FsSmall"); var s = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; s.Children.Add(t);
            Func<string, string, bool, NavButton> choice = (text, name, latest) =>
            {
                var k = new NavButton { Content = text, Style = (Style)FindResource("Choice"), Margin = new Thickness(8, 0, 0, 0), IsOpen = newestFirst == latest }; AutomationProperties.SetName(k, name); s.Children.Add(k); return k;
            };
            var a = choice(Localization.T("Name", "Name"), Localization.T("Sort by name", "Nach Name sortieren"), false); var n = choice(Localization.T("Newest first", "Neueste zuerst"), Localization.T("Sort by date, newest first", "Nach Datum sortieren, neueste zuerst"), true);
            Action<bool> place = latest => { if (newestFirst == latest) return; newestFirst = latest; a.IsOpen = !latest; n.IsOpen = latest; ValueStore.Write(Settings, "Reihenfolge", latest ? "neueste" : "name"); FillResults(); };
            a.Click += (o, e) => place(false); n.Click += (o, e) => place(true); return s;
        }

        void PageUpdates()
        {
            Header(Page("Programm-Updates"), Localization.T("New versions of programs that WinGet knows or that come from GitHub.", "Neue Versionen für Programme, die WinGet kennt oder die von GitHub kommen."));
            if (!Status(content, "Programm-Updates", updates != null, Localization.T("Checking for updates …", "Es wird nach Updates gesucht …"))) return;
            foreach (var g in updatesPending.GroupBy(x => x.Reason.Message)) content.Children.Add(Box(Localization.T("Not checked on GitHub: ", "Auf GitHub nicht geprüft: ") + string.Join(", ", g.Select(x => x.Name)) + ".\n" + g.Key));
            var fresh = ReloadButton(Localization.T("Check again", "Neu suchen"), () => LoadAll(true));
            var open = OpenUpdates; var aside = updates.Except(open).ToList();
            if (open.Count == 0) { fresh.Margin = new Thickness(0, 0, 0, 12); fresh.HorizontalAlignment = HorizontalAlignment.Left; content.Children.Add(fresh); content.Children.Add(EmptyNote(updatesPending.Count > 0 || aside.Count > 0 ? Localization.T("All other programs are up to date.", "Sonst sind alle Programme auf dem neuesten Stand.") : Localization.T("All programs are up to date.", "Alle Programme sind auf dem neuesten Stand."))); }
            else
            {
                var k = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
                var all = Button(Localization.T("Select all", "Alle auswählen"), () => { foreach (var u in open) Remember(ItemUpdate(u)); Draw(); }, "Primary"); all.Margin = new Thickness(0); k.Children.Add(all);
                k.Children.Add(fresh); content.Children.Add(k); AddUpdates(List(content), open);
            }
            if (aside.Count == 0) return;
            var s = Section(content, Localization.T("Already tried", "Schon versucht"));
            var h = Text(Localization.T("WUT has already tried these updates, but they are still offered. Once there is a newer version, the program is back in the normal list. To try one again, check it.", "Diese Updates hat WUT schon versucht, sie werden aber weiter angeboten. Sobald es eine neuere Version gibt, steht das Programm wieder in der normalen Liste. Hake eins an, um es noch einmal zu versuchen."), "Muted", false, "FsSmall"); h.Margin = new Thickness(6, 0, 6, 9); s.Children.Add(h);
            AddUpdates(s, aside);
        }
        void AddUpdates(StackPanel list, List<AppUpdate> l)
        {
            foreach (var u in l)
            {
                var x = u; var v = Text(x.Old + " → " + x.New, "Accent"); v.Margin = new Thickness(12, 0, 0, 0);
                var reason = x.Aside == null ? null : x.Aside == TriedUpdates.None ? Localization.T("WinGet offers this version but has no matching update. Nothing was changed.", "WinGet bietet diese Version an, hat aber kein passendes Update. Es wurde nichts geändert.") : Localization.T("The update ran, but the program reports a different version number.", "Das Update lief durch, aber das Programm meldet eine andere Versionsnummer.");
                list.Children.Add(CheckBox("v:" + x.Id, x.Name + (reason == null ? "" : ", " + reason), Row(IconOf("p:" + x.Id, x.Name), x.Name, reason, 0, v), () => ItemUpdate(x)));
            }
        }

        void PageWindowsApps()
        {
            Header(Localization.T("Remove Windows apps", "Windows-Apps entfernen"), Localization.T("These apps came with Windows. Check what you want to remove.", "Diese Apps hat Windows mitgebracht. Hake an, was weg soll."));
            HintGone(Localization.T("Checked apps are removed for all users. You can get them back from the Microsoft Store.", "Angehakte Apps werden für alle Benutzer entfernt. Über den Microsoft Store bekommst du sie zurück."));
            Search(p =>
            {
                if (!Status(p, "Windows-Apps", presentApps != null, Localization.T("Looking for installed apps …", "Vorhandene Apps werden gesucht …"))) return;
                var l = apps.Where(a => presentApps.Contains(a[0]) && Matches(AppEntry.AppName(a), AppEntry.AppText(a))).ToList(); if (l.Count == 0) return;
                var g = MakeGrid(l.Select(a => (UIElement)CheckBox("a:" + a[0], AppEntry.AppName(a), Row(IconOf("a:" + a[0], AppEntry.AppName(a)), AppEntry.AppName(a), AppEntry.AppText(a), 0), () => ItemWindowsApp(a), null, true))); List(p, 14).Children.Add(g);
            });
        }

        void PageStartup()
        {
            Header(Page("Autostart"), Localization.T("What starts together with Windows. Programs you turn off stay installed and open normally.", "Was zusammen mit Windows startet. Ausgeschaltete Programme bleiben installiert und lassen sich normal öffnen."));
            if (!Status(content, "Autostart", startupReady, Localization.T("Reading startup entries …", "Autostart-Einträge werden gelesen …"))) return;
            startRefresh = null; var broken = startup.Where(e => e.Broken).ToList(); Func<StartupEntry, bool> deletes = e => job.Any(p => p.Deletes && p.K == "s:" + e.Key);
            if (broken.Count > 0)
            {
                var all = Button(Localization.T("Clean up broken entries (" + broken.Count + ")", "Defekte Einträge aufräumen (" + broken.Count + ")"), () =>
                {
                    foreach (var e in broken.Where(e => !deletes(e))) { Unqueue("s:" + e.Key); Remember(ItemDelete(e)); }
                    Draw(); FocusOn(popupOn);
                });
                all.Margin = new Thickness(0, 0, 14, 0); startRefresh = () => all.IsEnabled = !broken.All(deletes); startRefresh();
                var t = Text(Localization.T("Only queues them. They are deleted when you apply it.", "Merkt sie nur vor. Gelöscht wird erst beim Anwenden."), "Muted", false, "FsSmall");
                var d = new DockPanel { Margin = new Thickness(0, 0, 0, 12) }; d.Children.Add(all); d.Children.Add(t); content.Children.Add(d);
            }
            if (startup.Count == 0) content.Children.Add(EmptyNote(Localization.T("Nothing starts on its own.", "Es startet nichts von selbst.")));
            else { var i = List(content); foreach (var e in startup.OrderBy(x => !x.Broken)) i.Children.Add(StartupRow(e)); }
        }

        void PageTweaks()
        {
            Header(Page("Tweaks"), Localization.T("What you switch is queued first and only changed when you apply it.", "Was du umlegst, wird erst vorgemerkt und beim Anwenden geändert."));
            Search(p =>
            {
                foreach (var g in tweaks.Where(x => x.Key != "Windows Update"))
                {
                    var l = g.Value.Where(t => Matches(t.Name, t.Text)).ToList(); if (l.Count == 0) continue;
                    Group(p, g.Key, l.Count, null, i => { foreach (var x in l)
                    {
                        var t = x; var on = TweakCore.Active(t); var space = new Border();
                        Action show = () => { space.Child = isOpen.Contains(t.id) ? Box(TweakCore.Preview(t, !on)) : null; space.Margin = space.Child == null ? new Thickness(0) : new Thickness(0, 0, 0, Spacing); };
                        var b = new Disclosure { Content = "Details", Style = (Style)FindResource("LinkCollapse"), IsChecked = isOpen.Contains(t.id), Margin = new Thickness(8, 0, 0, 0) }; b.Click += (o, e) => { if (b.IsChecked == true) isOpen.Add(t.id); else isOpen.Remove(t.id); show(); }; AutomationProperties.SetName(b, Localization.T("Details about ", "Details zu ") + t.Name);
                        i.Children.Add(SwitchRow("t:" + t.id, on, null, t.Name, t.Text, t.risk, () => ItemTweak(t), b)); i.Children.Add(space); show();
                    } });
                }
            }, ProfileButtons(tweaks.Keys.Where(x => x != "Windows Update")));
        }

        internal Tweak[] UpdateTweaks { get { return tweaks["Windows Update"]; } }
        static readonly Tweak UpdateStandard = new Tweak { id = "standard", name = new[] { "Default", "Standard" }, text = new[] { "Windows installs all updates as intended.", "Windows installiert alle Updates wie vorgesehen." } };
        Tweak UpdateMode() { return UpdateTweaks.Reverse().FirstOrDefault(TweakCore.Active) ?? UpdateStandard; }
        void PageWindowsUpdate()
        {
            Header(Page("Windows Update"), Localization.T("Choose how your PC gets updates.", "Lege fest, wie dein PC Updates bekommt."));
            var now = UpdateMode().id; var prepare = job.FirstOrDefault(p => p.K.StartsWith("u:")); var choice = prepare == null ? now : prepare.K.Substring(2);
            var list = List(content);
            foreach (var t in new[] { UpdateStandard }.Concat(UpdateTweaks))
            {
                var x = t; UIElement a = null; if (x.id == now) { var s = Text(Localization.T("Current", "Aktuell"), "Accent", true, "FsSmall"); s.Margin = new Thickness(12, 0, 0, 0); a = s; }
                var r = new RadioButton { Style = (Style)FindResource("RowChoice"), GroupName = "update", IsChecked = x.id == choice, Content = Row(null, x.Name, x.Text, x.risk, a) };
                AutomationProperties.SetName(r, x.Name); if (x.id == now) AutomationProperties.SetItemStatus(r, Localization.T("Current", "Aktuell"));
                r.Click += (o, e) =>
                {
                    job.RemoveAll(p => p.K.StartsWith("u:"));
                    if (x.id != now) job.Add(ItemMode(x, UpdateTweaks));
                    DrawNav(); DrawBottom();
                };
                list.Children.Add(r);
            }
        }

        void PageTools()
        {
            Header(Page("Werkzeuge"), Localization.T("Single actions that start right after you confirm.", "Einzelne Aktionen, die nach einer Rückfrage sofort starten."));
            Search(p =>
            {
                foreach (var g in tools)
                {
                    var l = g.Value.Where(w => Matches(w.Name, w.Text)).ToList(); if (l.Count == 0) continue;
                    Group(p, g.Key, l.Count, null, i => { foreach (var x in l) { var w = x; var b = Button(w.Button, () => { var y = Start(w); }); AutomationProperties.SetName(b, w.Name + ": " + w.Button); i.Children.Add(Card(Row(null, w.Name, w.Text, w.risk, b))); } });
                }
            }, ToggleAll(tools.Keys));
        }
        async Task Start(Tool w)
        {
            if (w.launch != null)
            {
                if (w.launch.StartsWith("shell:")) { Runner.Open(w.launch); return; } // Folders of Windows, for example "Printers"
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Runner.System32(w.launch)) { UseShellExecute = true }); }
                catch (System.ComponentModel.Win32Exception x) { Notify(Localization.T("Could not be opened: ", "Ließ sich nicht öffnen: ") + x.Message); }
                return;
            }
            if (w.id == "winget") await RepairWinget(); else await Run(new List<QueueItem> { ItemTool(w) }, true);
        }

        void PageCleanup()
        {
            Header(Page("Aufräumen"), Localization.T("Deleted items can't be brought back. Your own files and downloads stay untouched unless they are in the Recycle Bin.", "Gelöschtes lässt sich nicht zurückholen. Deine eigenen Dateien und Downloads bleiben unberührt, solange sie nicht im Papierkorb liegen."));
            if (!Status(content, "Aufräumen", junkReady, Localization.T("Measuring disk space …", "Der Speicherplatz wird gemessen …"))) return;
            var l = junk.Where(m => m.Size > 0).ToList(); if (l.Count == 0) { content.Children.Add(EmptyNote(Localization.T("There is nothing to clean up here.", "Hier gibt es nichts aufzuräumen."))); return; }
            var s = Text("", "Text", true); s.Margin = new Thickness(0, 14, 0, 0); AutomationProperties.SetLiveSetting(s, AutomationLiveSetting.Polite);
            Action hash = () => Accessibility.Say(s, Size(l.Where(m => Queued("c:" + m.Id)).Sum(m => m.Size)) + Localization.T(" selected", " ausgewählt"));
            var list = List(content);
            foreach (var x in l) { var m = x; var g = Text(Size(m.Size), "Accent"); g.Margin = new Thickness(12, 0, 0, 0); list.Children.Add(CheckBox("c:" + m.Id, m.Name(), Row(null, m.Name(), m.Text(), m.Risk, g), () => ItemJunk(m), hash)); }
            hash(); content.Children.Add(s);
        }

        void PageHardware()
        {
            Header(Page("Hardware"), Localization.T("What is inside your PC and which driver is installed. The buttons open the manufacturer's site in your browser.", "Was in deinem PC steckt und welcher Treiber installiert ist. Die Knöpfe öffnen die Seite des Herstellers im Browser."));
            Search(p =>
            {
                if (!Status(p, "Hardware", devices != null, Localization.T("Reading hardware …", "Hardware wird gelesen …"))) return;
                foreach (var part in new[] { true, false })
                {
                    var l = devices.Where(g => g.Missing == part && Matches(g.Kind(), g.Title, g.Details())).ToList(); if (l.Count == 0) continue;
                    var i = Section(p, part ? Localization.T("Without a driver", "Ohne Treiber") : Localization.T("Detected devices", "Erkannte Geräte"));
                    foreach (var x in l)
                    {
                        var g = x; Button b = null;
                        if (g.Url != null) { b = Button(g.Missing ? Localization.T("Search at Microsoft", "Bei Microsoft suchen") : (g.Drive ? Localization.T("Firmware from ", "Firmware bei ") : Localization.T("Drivers from ", "Treiber bei ")) + g.Vendor, () => Runner.Open(Localization.Set(g.Url))); AutomationProperties.SetName(b, b.Content + ", " + g.Title); }
                        var t = string.Join("\n", new[] { g.Kind() + (g.Details() == "" ? "" : ", " + g.Details()), g.Drivers == null ? null : g.Drivers() }.Where(s => !string.IsNullOrEmpty(s)));
                        i.Children.Add(Card(Row(null, g.Title, t, 0, g.Missing ? Marker(Localization.T("Driver missing", "Treiber fehlt"), 1) : null, b)));
                    }
                }
            }, Button(Localization.T("Copy all", "Alles kopieren"), () =>
            {
                if (devices == null) return;
                try { Clipboard.SetText(string.Join(Environment.NewLine, devices.Select(g => g.Kind() + ": " + g.Title + (g.Details() == "" ? "" : ", " + g.Details()) + (g.Drivers == null ? "" : ", " + g.Drivers())))); Notify(Localization.T("All details copied.", "Alle Angaben sind kopiert.")); }
                catch (System.Runtime.InteropServices.COMException) { Notify(Localization.T("The clipboard is busy. Please try again.", "Die Zwischenablage ist gerade belegt. Versuch es noch einmal.")); }
            }));
        }

        void PageHistory()
        {
            Header(Page("Verlauf"), Localization.T("Your previous values are backed up before every tweak. You can restore them here, and deleted startup entries and leftovers too.", "Vor jedem Tweak werden deine bisherigen Werte gesichert. Hier stellst du sie wieder her, auch gelöschte Autostart-Einträge und Reste."));
            var l = BackupStore.History(); if (l.Count == 0) { content.Children.Add(EmptyNote(Localization.T("No changes yet.", "Noch keine Änderungen."))); return; }
            var i = List(content);
            var seen = new HashSet<string>();
            foreach (var x in l)
            {
                var v = x; Button b = null; Func<QueueItem> back = null;
                if (v.Schluessel != null && seen.Add(v.Schluessel))
                {
                    var id = v.Schluessel.Substring(2);
                    if (v.Schluessel.StartsWith("t:")) { var t = AllTweaks.FirstOrDefault(y => y.id == id); if (t != null && TweakCore.Active(t)) back = () => ItemTweak(t); }
                    else if (v.Schluessel.StartsWith("l:")) { var s = Startup.BackedUp(id); if (s != null) back = () => ItemUndo(id, s); }
                    else if (v.Schluessel.StartsWith(Leftovers.Ident)) { var s = Leftovers.BackedUp(id); if (s != null) back = () => ItemRestoreLeftover(id, v.Name, s); }
                    else { var a = startup.FirstOrDefault(y => y.Key == id); if (a != null && !a.On) back = () => ItemStartup(a); }
                }
                if (back != null) { b = Button(Localization.T("Undo", "Rückgängig"), () => { var y = Run(new List<QueueItem> { back() }, true); }); AutomationProperties.SetName(b, Localization.T("Undo: " + v.Name, v.Name + " rückgängig machen")); }
                i.Children.Add(Card(Row(null, v.Name, v.Art + ", " + v.Zeit, 0, b)));
            }
        }

        void PageRestore()
        {
            Header(Page("Wiederherstellung"), Localization.T("A restore point remembers system files, settings, and installed programs. Your own files stay unchanged when you restore it.", "Ein Wiederherstellungspunkt merkt sich Systemdateien, Einstellungen und installierte Programme. Deine eigenen Dateien bleiben beim Laden unverändert."));
            var k = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) }; content.Children.Add(k);
            if (!RestorePoints.ProtectionOn)
            {
                var on = Button(Localization.T("Turn on system protection", "Systemschutz einschalten"), () => { var y = PointJob(Localization.T("Turn on system protection", "Systemschutz einschalten"), Localization.T("Turning on system protection …", "Der Systemschutz wird eingeschaltet …"), RestorePoints.EnableProtection); }, "Primary"); on.Margin = new Thickness(0); k.Children.Add(on);
                content.Children.Add(Hint(Localization.T("System protection is turned off, so Windows can't create new restore points.", "Der Systemschutz ist ausgeschaltet. Windows kann deshalb keine neuen Punkte anlegen.")));
            }
            else { var fresh = Button(Localization.T("Create restore point", "Punkt erstellen"), () => { var y = PointCreate(); }, "Primary"); fresh.Margin = new Thickness(0); k.Children.Add(fresh); }
            if (!Status(content, "Wiederherstellung", points != null, Localization.T("Reading restore points …", "Wiederherstellungspunkte werden gelesen …"))) return;
            if (points.Count == 0) { content.Children.Add(EmptyNote(Localization.T("There are no restore points yet.", "Es gibt noch keine Wiederherstellungspunkte."))); return; }
            var i = List(content);
            foreach (var x in points)
            {
                var p = x; var time = Clock.Full(p.CreatedAt);
                var doLoad = Button(Localization.T("Restore", "Laden"), () => { var y = PointLoad(p, time); }); AutomationProperties.SetName(doLoad, Localization.T("Restore " + p.Name + " from " + time, p.Name + " vom " + time + " laden"));
                var gone = Button(Localization.T("Delete", "Löschen"), () => { var y = PointDelete(p, time); }); AutomationProperties.SetName(gone, Localization.T("Delete " + p.Name + " from " + time, p.Name + " vom " + time + " löschen"));
                i.Children.Add(Card(Row(null, p.Name, time, 0, doLoad, gone)));
            }
        }
        async Task PointJob(string title, string text, Action perform)
        {
            var good = await Wait(title, text, z => perform()); LoadAll();
            if (good) Notify(title + Localization.T(": done.", ": erledigt."));
        }
        async Task PointCreate()
        {
            var t = Field(Localization.T("My restore point", "Eigener Punkt"), Localization.T("Restore point name", "Name des Punktes")); t.MaxLength = 100; t.Margin = new Thickness(0, 6, 0, 0);
            var s = new StackPanel(); s.Children.Add(Text(Localization.T("Name", "Name"))); s.Children.Add(t);
            var ask = Ask(Localization.T("Create a restore point", "Wiederherstellungspunkt erstellen"), s, Localization.T("Create", "Erstellen")); t.SelectAll(); FocusOn(t);
            if (!await ask) return;
            var n = t.Text.Trim(); if (n == "") n = Localization.T("My restore point", "Eigener Punkt");
            await PointJob(Localization.T("Create restore point", "Punkt erstellen"), Localization.T("Creating the restore point …", "Der Wiederherstellungspunkt wird erstellt …"), () => RestorePoints.Create(n));
        }
        async Task PointDelete(RestorePoint p, string time)
        {
            if (!await Ask(Localization.T("Delete restore point?", "Wiederherstellungspunkt löschen?"), Text(Localization.T("“" + p.Name + "” from " + time + " will be deleted permanently. This can't be undone.", "„" + p.Name + "“ vom " + time + " wird endgültig gelöscht. Das lässt sich nicht rückgängig machen.")), Localization.T("Delete", "Löschen"))) return;
            await PointJob(Localization.T("Delete restore point", "Punkt löschen"), Localization.T("Deleting the restore point …", "Der Wiederherstellungspunkt wird gelöscht …"), () => RestorePoints.Delete(p));
        }
        async Task PointLoad(RestorePoint p, string time)
        {
            var s = new StackPanel(); s.Children.Add(Text(Localization.T("Windows will be returned to the state of “" + p.Name + "” from " + time + ".", "Windows wird auf den Stand von „" + p.Name + "“ vom " + time + " zurückgesetzt.")));
            s.Children.Add(Hint(Localization.T("Your PC will restart for this. Save all open files first.", "Der PC startet dafür neu. Speichere vorher alle offenen Dateien.")));
            s.Children.Add(Hint(Localization.T("Programs, drivers, and tweaks added after that will be gone. Don't turn off your PC while this is running.", "Programme, Treiber und Tweaks, die danach dazukamen, sind dann wieder weg. Schalte den PC währenddessen nicht aus.")));
            if (!await Ask(Localization.T("Restore to this point?", "Wiederherstellungspunkt laden?"), s, Localization.T("Restore and restart", "Laden und neu starten"))) return;
            if (await Wait(Localization.T("Restore", "Punkt laden"), Localization.T("Preparing the restore …", "Die Wiederherstellung wird vorbereitet …"), z => RestorePoints.Load(p))) Notify(Localization.T("Your PC will restart in 15 seconds.", "Der PC startet in 15 Sekunden neu."));
        }

        // ---------- Own updates ----------
        static bool SearchOnStart { get { return ValueStore.Read(Settings, "UpdateSuche") != "aus"; } }
        async Task SearchUpdate(bool notify)
        {
            if (searching) return;
            GitHub.Release found = null; var focus = FocusManager.GetFocusedElement(this) == searchFor;
            searching = true; updateState = () => Localization.T("Checking for updates …", "Es wird nach Updates gesucht …"); DrawBottom(); if (page == "Einstellungen") Draw();
            try { newVersion = found = await Task.Run(() => SelfUpdate.Search(notify)); var v = newVersion == null ? null : SelfUpdate.ReadVersion(newVersion.tag_name); updateState = () => v == null ? Localization.T("You have the latest version.", "Du hast die neueste Version.") : Localization.T("Version " + v + " is available.", "Version " + v + " ist verfügbar."); verified = true; }
            // An error does not hide an update that is already known.
            catch (Exception x) { verified = false; newVersion = newVersion ?? SelfUpdate.Remembered(); Log.Write(Localization.T("Update check: ", "Update-Suche: ") + x); updateState = () => x is InvalidOperationException ? x.Message : Localization.T("The check failed: ", "Die Suche ist fehlgeschlagen: ") + x.Message; }
            searching = false; DrawBottom();
            if (busy) return;
            if (page == "Einstellungen" || (page == "Übersicht" && newVersion != null)) Draw();
            // The disabled button has lost the focus. It gets it back if nothing else has it by now.
            if (focus) { var here = FocusManager.GetFocusedElement(this); if (here == null || here == this || here == searchFor) searchFor.Focus(); }
            if (!notify) return;
            // Above an open dialog, one from Windows too, only the short message appears.
            if (found == null || overlay.Visibility == Visibility.Visible || ComponentDispatcher.IsThreadModal) Notify(updateState());
            else if (await AskSwitch(found, true)) await SwitchTo(found, true);
        }
        // Update and older version take the same path: look at GitHub afresh, download, compare the checksum, swap, restart.
        // "asked": the user has already agreed.
        async Task SwitchTo(GitHub.Release chosen, bool asked = false)
        {
            if (busy) return; if (isoStop != null) { Notify(Localization.T("Please stop the Windows download first. You can continue it afterwards.", "Bitte halte zuerst den Windows-Download an. Danach kannst du ihn fortsetzen.")); return; }
            var v = SelfUpdate.ReadVersion(chosen.tag_name); var back = v < current; GitHub.Release r = null;
            if (!await Wait(back ? Localization.T("Switch version", "Version wechseln") : Localization.T("Update", "Update"), Localization.T("Getting version " + v + " from GitHub …", "Version " + v + " wird bei GitHub abgefragt …"), z => r = fetchVersion(chosen.tag_name))) return;
            if (!asked && !await AskSwitch(r, false)) return;
            if (await Wait(back ? Localization.T("Switch version", "Version wechseln") : Localization.T("Update", "Update"), Localization.T("Downloading version " + v + " …", "Version " + v + " wird geladen …"), z => install(r, z))) Close();
        }
        // "found": the question comes right after the search.
        Task<bool> AskSwitch(GitHub.Release r, bool found)
        {
            var v = SelfUpdate.ReadVersion(r.tag_name); var back = v < current; var s = new StackPanel();
            if (found) { var t = Text(Localization.T("You are using version ", "Du benutzt Version ") + current + ".", "Text", true); t.Margin = new Thickness(0, 0, 0, 8); s.Children.Add(t); }
            s.Children.Add(Text((back ? Localization.T("The older version", "Die ältere Version") : Localization.T("The new version", "Die neue Version")) + Localization.T(" is downloaded from GitHub, checked against its checksum, and replaces this file. The program then restarts.", " wird von GitHub geladen, mit der Prüfsumme verglichen und ersetzt diese Datei. Danach startet das Programm neu.")));
            if (back) s.Children.Add(Hint(Localization.T("Newer features will be missing. You will still be offered the update, but it won't be installed on its own.", "Neuere Funktionen fehlen dann. Das Update wird dir weiter angeboten, aber nicht von selbst installiert.")));
            if (job.Count > 0) s.Children.Add(Hint(Number(job.Count) + Localization.T(" queued. The queue is lost when the program restarts.", " vorgemerkt. Der Auftrag geht beim Neustart verloren.")));
            if (!string.IsNullOrWhiteSpace(r.body)) s.Children.Add(Box(r.body.Length > 1500 ? r.body.Substring(0, 1500) + " …" : r.body.Trim()));
            if (found) return Ask(Localization.T("Version " + v + " is available", "Version " + v + " ist verfügbar"), s, Localization.T("Install now", "Jetzt installieren"), Localization.T("Later", "Später"));
            return Ask(back ? Localization.T("Switch to version " + v + "?", "Zu Version " + v + " wechseln?") : Localization.T("Update to version " + v + "?", "Auf Version " + v + " aktualisieren?"), s, back ? Localization.T("Switch", "Wechseln") : Localization.T("Update", "Aktualisieren"));
        }
        // Tests put in invented releases and another running version.
        internal Func<List<GitHub.Release>> fetchReleases = SelfUpdate.All;
        internal Func<string, GitHub.Release> fetchVersion = SelfUpdate.Fetch;
        internal Action<GitHub.Release, Action<string>> install = SelfUpdate.Install;
        internal Version current = SelfUpdate.CurrentVersion;
        async Task OlderVersion()
        {
            List<GitHub.Release> l = null; var earlier = false;
            if (!await Wait(Localization.T("Older versions", "Ältere Versionen"), Localization.T("Getting the versions from GitHub …", "Die Versionen werden von GitHub geholt …"), z => { var all = fetchReleases(); l = SelfUpdate.Older(all, current); earlier = SelfUpdate.EarlierExists(all); })) return;
            var s = new StackPanel(); GitHub.Release choice = null; Button first = null;
            if (l.Count == 0) s.Children.Add(Text(Localization.T("There is no older version that can be downloaded with a checksum.", "Es gibt keine ältere Version, die sich mit Prüfsumme laden lässt.")));
            else { var h = Hint(Localization.T("Older versions don't have newer features. You are using version ", "Ältere Versionen kennen neuere Funktionen nicht. Du benutzt Version ") + current + "."); ((FrameworkElement)h).Margin = new Thickness(0, 0, 0, 12); s.Children.Add(h); }
            foreach (var x in l)
            {
                var r = x; var name = "Version " + SelfUpdate.ReadVersion(r.tag_name); var d = Text(SelfUpdate.Date(r), "Muted"); d.Margin = new Thickness(24, 0, 0, 0);
                var b = new Button { Content = Row(null, name, null, 0, d), Style = (Style)FindResource("Option"), HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(14, 9, 14, 10), Margin = new Thickness(0, 0, 0, 8) };
                AutomationProperties.SetName(b, name + Localization.T(" from ", " vom ") + SelfUpdate.Date(r)); b.Click += (o, e) => { choice = r; cancel(); }; s.Children.Add(b);
                first = first ?? b;
            }
            if (AppLocation.Kind == RunMode.Portable) s.Children.Add(Hint(Localization.T("Only versions from " + SelfUpdate.FirstPortable + " are listed here. Earlier ones don't know the portable version and would save their data on this PC.",
                "Hier stehen nur Versionen ab " + SelfUpdate.FirstPortable + ". Frühere kennen die portable Art nicht und würden ihre Daten auf diesem PC ablegen.")));
            else if (earlier) s.Children.Add(Hint(Localization.T("Versions before " + SelfUpdate.First + " were released under the old name “" + Project.FormerName + "”. You can only download them manually from GitHub.",
                "Versionen vor " + SelfUpdate.First + " sind noch unter dem alten Namen „" + Project.FormerName + "“ erschienen. Du kannst sie nur von Hand über GitHub laden.")));
            var ask = Ask(Localization.T("Older version", "Ältere Version"), s, null, l.Count == 0 ? Localization.T("Close", "Schließen") : Localization.T("Cancel", "Abbrechen")); if (first != null) FocusOn(first);
            await ask;
            if (choice != null) await SwitchTo(choice);
        }

        void PageSettings()
        {
            Header(Page("Einstellungen"), Localization.T("Applies right away and stays saved after you close the program.", "Gilt sofort und bleibt nach dem Schließen gespeichert."));
            Func<string, string, string, bool, FrameworkElement, Action, RadioButton> choice = (group, n, t, on, sym, perform) =>
            {
                var r = new RadioButton { Style = (Style)FindResource("RowChoice"), GroupName = group, IsChecked = on, Content = Row(sym, n, t, 0) };
                AutomationProperties.SetName(r, n); if (t != null) AutomationProperties.SetHelpText(r, t); r.Click += (o, e) => perform(); return r;
            };
            // Both languages are always written in their own language so that everybody finds the way back.
            Func<string, UIElement> add = s => { var t = EmptyNote(s); ((FrameworkElement)t).Margin = new Thickness(6, 0, 6, 9); return t; };
            Section(content, "Language / Sprache").Children.Add(MakeGrid(new UIElement[] { choice("language", "English", null, !Localization.German, null, () => Speak(false, true)), choice("language", "Deutsch", null, Localization.German, null, () => Speak(true, true)) }));
            var system = Accessibility.SystemPalette() != null;
            var i = Section(content, Localization.T("Accent color", "Akzentfarbe"));
            if (system) i.Children.Add(add(Localization.T("Comes from the contrast theme in Windows.", "Kommt vom Kontrastdesign in Windows.")));
            else i.Children.Add(MakeGrid(Accents.Select(a =>
            {
                var k = a.Key; var f = new Ellipse { Width = 18, Height = 18, Fill = new SolidColorBrush(C(contrast ? ContrastAccents[k] : a.Value[0])), Margin = new Thickness(0, 0, 10, 0) };
                return (UIElement)choice("accent", Localization.T(a.Value[1], a.Value[2]), null, accent == k, f, () => Place(k, true));
            })));
            SizeChoice(choice, add); AccessibilityChoice();
            i = Section(content, Localization.T("Updates", "Updates"));
            var button = newVersion != null ? Button(Localization.T("Update now", "Jetzt aktualisieren"), () => { var y = SwitchTo(newVersion); }, "Primary") : ReloadButton(Localization.T("Check for updates", "Nach Updates suchen"), () => { var y = SearchUpdate(true); });
            i.Children.Add(Card(Row(null, "Version " + current, updateState != null ? updateState() : Localization.T("New versions come from GitHub.", "Neue Versionen kommen von GitHub."), 0, button)));
            var auto = new CheckBox { Style = (Style)FindResource("Switch"), IsChecked = SearchOnStart }; AutomationProperties.SetName(auto, Localization.T("Check for updates at startup", "Beim Start nach Updates suchen"));
            auto.Click += (o, e) => ValueStore.Write(Settings, "UpdateSuche", auto.IsChecked == true ? "an" : "aus");
            i.Children.Add(Card(Row(null, Localization.T("Check for updates at startup", "Beim Start nach Updates suchen"), Localization.T("Only asks GitHub for the latest version.", "Fragt nur die neueste Version bei GitHub ab."), 0, auto)));
            var folder = Button(Localization.T("Open folder", "Ordner öffnen"), () => openPage(AppLocation.Folder)); AutomationProperties.SetName(folder, Localization.T("Open the program folder", "Programmordner öffnen"));
            i = Section(content, Localization.T("About this copy", "Diese Kopie"));
            i.Children.Add(Card(Row(null, AppLocation.KindName, AppLocation.KindText, 0, folder)));
            i.Children.Add(Card(Row(null, Localization.T("Where the data is stored", "Wo die Daten liegen"), AppLocation.DataText, 0)));
            content.Children.Add(Hint(Localization.T("WUT is a private project and is not affiliated with Microsoft. Windows is a trademark of Microsoft.", "WUT ist ein privates Projekt und gehört nicht zu Microsoft. Windows ist eine Marke von Microsoft.")));
            var protocols = Button(Localization.T("Open folder", "Ordner öffnen"), () => { Directory.CreateDirectory(Log.Folder); Runner.Open(Log.Folder); }); AutomationProperties.SetName(protocols, Localization.T("Open the logs folder", "Protokollordner öffnen"));
            Section(content, Localization.T("Logs", "Protokolle")).Children.Add(Card(Row(null, Localization.T("Logs", "Protokolle"), Log.Folder, 0, protocols), true));
        }
    }
}
