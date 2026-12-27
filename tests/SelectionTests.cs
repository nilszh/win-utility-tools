// The selection for install package and Windows ISO. The window is not shown for this and reads nothing from this PC.
// What is "installed" or "active" here is invented. It only writes under HKCU\Software\WUT-Test.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace WinUtilityTools
{
    public static partial class Tests
    {
        static string ExpandAllTest { get { return T("Expand all", "Alle ausklappen"); } }
        static string TakeOwnership { get { return T("Add queued entries", "Vorgemerkte übernehmen"); } }
        static string ClearSelection { get { return T("Clear selection", "Auswahl leeren"); } }

        static void Put(MainWindow f) { var c = (FrameworkElement)f.Content; c.Measure(new Size(1240, 800)); c.Arrange(new Rect(0, 0, 1240, 800)); c.UpdateLayout(); }
        static ButtonBase SearchButton(MainWindow f, string name) { Put(f); return All<ButtonBase>(f.Content as DependencyObject).FirstOrDefault(x => !IsRound(x) && (AutomationProperties.GetName(x) == name || x.Content as string == name)); }
        // Like Click, but without a visible window.
        static void Press(MainWindow f, string name)
        {
            var b = SearchButton(f, name); Is(b != null && b.IsEnabled, "selection, usable: " + name); if (b == null || !b.IsEnabled) return;
            var t = b as ToggleButton; if (t != null) t.IsChecked = t.IsChecked != true; b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Put(f);
        }
        static CheckBox Choice(MainWindow f, string name) { return All<CheckBox>(f.Content as DependencyObject).FirstOrDefault(x => AutomationProperties.GetName(x) == name); }
        static bool Reads(MainWindow f, string text) { Put(f); return All<TextBlock>(f.Content as DependencyObject).Any(x => x.Text.Contains(text)); }
        static string Sorted(IEnumerable<string> l) { return string.Join("|", l.OrderBy(x => x, StringComparer.Ordinal)); }

        static void Selections()
        {
            var location = MainWindow.Settings; var de = Localization.German; ValueStore.Write(location, "Sprache", de ? "de" : "en"); // the new window reads it
            var f = new MainWindow { saveGroups = false }; f.iso = new IsoInfo { FullPath = @"C:\ISO\Win11.iso", Size = 7730941133, Architecture = "amd64", Editions = new[] { "Windows 11 Pro" } };
            try { SelectionList(f); SelectionSeparation(f); SelectionContent(f); } finally { f.Close(); Localization.German = de; }
        }

        // ---------- What can be checked ----------
        static void SelectionList(MainWindow f)
        {
            var pr = Json.Load<Dictionary<string, string[][]>>("programs.json").Values.SelectMany(x => x).ToList(); var ap = Json.Load<string[][]>("windows-apps.json"); var tw = Json.Load<Dictionary<string, Tweak[]>>("tweaks.json").Values.SelectMany(x => x).ToList();
            var direct = pr.Where(p => GitHub.Is(p[0]) || DirectDownload.Is(p[0])).Select(p => p[1]).ToList(); Func<string, string> gone = n => T("Remove " + n, n + " entfernen");
            foreach (var page in new[] { "Installationspaket", "Windows-ISO" })
            {
                var package = page == "Installationspaket"; var z = package ? f.forPackage : f.forIso; f.Open(page); Put(f); Is(z.K.Count == 0 && Reads(f, T("Nothing selected yet", "Noch nichts ausgewählt")), "starts empty: " + page);
                var expected = pr.Select(p => p[1]).Concat(tw.Select(t => t.Name)).Concat(package ? ap.Select(a => gone(AppEntry.AppName(a))) : new string[0]).ToList(); Press(f, ExpandAllTest);
                // The installation check is still running, WinGet does not answer, everything is already there: the list is always the same.
                foreach (var status in new Action[] { () => { f.installed = null; f.presentApps = null; }, () => { f.installed = new HashSet<string>(); f.presentApps = new HashSet<string>(); }, () => { f.installed = new HashSet<string>(pr.Select(p => p[0])); f.presentApps = new HashSet<string>(ap.Select(a => a[0])); } })
                {
                    status(); f.Open(page); Put(f); var l = expected.Select(n => Choice(f, n)).ToList(); Is(l.All(c => c != null), page + " shows everything, missing: " + string.Join(", ", expected.Where(n => Choice(f, n) == null).Take(5)));
                    Is(expected.All(n => Choice(f, n) == null || Choice(f, n).IsEnabled != direct.Contains(n)), page + ": only what is technically impossible is disabled: " + string.Join(", ", expected.Where(n => Choice(f, n) != null && Choice(f, n).IsEnabled == direct.Contains(n)).Take(5)));
                    Is(direct.All(n => AutomationProperties.GetHelpText(Choice(f, n)).Contains(T("straight from the developer", "direkt vom Hersteller"))) && Reads(f, T("Not possible here. Comes straight", "Hier nicht möglich. Kommt direkt")), "disabled with a reason: " + page);
                }
                Is(All<CheckBox>(f.Content as DependencyObject).Select(c => AutomationProperties.GetName(c)).GroupBy(n => n).All(g => g.Count() == 1), "every name only once: " + page); if (!package) Is(ap.All(a => Choice(f, gone(AppEntry.AppName(a))) == null), "the ISO has its own option for Windows apps");
                // Searching expands, afterwards it is as before.
                Press(f, T("Collapse all", "Alle einklappen")); Is(Choice(f, "Brave") == null, "collapsed: " + page); var field = All<TextBox>(f.Content as DependencyObject).First(x => AutomationProperties.GetName(x) == T("Search", "Suchen")); field.Text = "brave"; Put(f); Is(Choice(f, "Brave") != null && Choice(f, "Mozilla Firefox") == null && Choice(f, "Firefox") == null, "search finds collapsed items: " + page); Press(f, "Brave"); field.Text = ""; Put(f);
                Is(z.K.SetEquals(new[] { "p:Brave.Brave" }) && Choice(f, "Brave") == null && Reads(f, T("Selected: 1 program", "Ausgewählt: 1 Programm")) && AutomationProperties.GetItemStatus(SearchButton(f, Localization.Name("Browser"))) == T("1 selected", "1 ausgewählt"), "count is at the group and for the page: " + page); Press(f, Localization.Name("Browser")); Is(Choice(f, "Brave").IsChecked == true, "a group expands on its own: " + page);
                Press(f, ClearSelection); Is(z.K.Count == 0 && Choice(f, "Brave").IsChecked == false && Reads(f, T("Nothing selected yet", "Noch nichts ausgewählt")), "clear: " + page); Press(f, Localization.Name("Browser"));
            }
            f.installed = null; f.presentApps = null;
        }

        // ---------- Separate from the job and from each other ----------
        static void SelectionSeparation(MainWindow f)
        {
            var tw = Json.Load<Dictionary<string, Tweak[]>>("tweaks.json"); var site = tw["Datenschutz"].First(t => t.id == "standort"); var app = Json.Load<string[][]>("windows-apps.json")[0]; var save = T("Save package", "Paket speichern");
            f.Remember(AppItem("Valve.Steam")); f.Open("Installationspaket"); Is(f.forPackage.K.Count == 0 && !SearchButton(f, save).IsEnabled, "queued items do not go in by themselves"); Press(f, ExpandAllTest); Press(f, "Brave"); Press(f, site.Name);
            Is(SearchButton(f, save).IsEnabled && f.forPackage.K.SetEquals(new[] { "p:Brave.Brave", "t:standort" }) && f.forIso.K.Count == 0 && f.Export().SequenceEqual(new[] { "p:Valve.Steam" }), "checking only changes its own selection");
            f.Open("Windows-ISO"); Press(f, ExpandAllTest); Press(f, "Discord"); f.Open("Tweaks"); f.Open("Installationspaket"); Is(Choice(f, "Brave") != null && Choice(f, "Brave").IsChecked == true && Choice(f, "Discord").IsChecked == false && f.forIso.K.SetEquals(new[] { "p:Discord.Discord" }), "stays when changing the page, every page has its own");
            f.Unqueue("p:Valve.Steam"); Is(f.forPackage.K.Count == 2 && f.forIso.K.Count == 1 && f.Export().Count == 0, "Discard leaves the selection alone");

            // Take over: what fits is added, the rest is listed with a reason, the job stays.
            f.Adopt(f.forPackage); Is(f.forPackage.K.Count == 2 && Reads(f, T("Nothing is queued.", "Es ist nichts vorgemerkt.")), "nothing to take over without a job");
            f.Remember(AppItem("Valve.Steam")); f.Remember(AppItem("Brave.Brave")); f.Adopt(f.forPackage); Is(f.forPackage.K.Count == 3 && Reads(f, T("1 entry added to the selection.", "1 Eintrag in die Auswahl übernommen.")), "only counts what is new");
            f.Remember(AppItem("direkt:nvidia-app")); f.Remember(MainWindow.ItemWindowsApp(app)); f.Remember(MainWindow.ItemMode(tw["Windows Update"][1], tw["Windows Update"])); f.Remember(new QueueItem { K = "t:werbeid", Name = () => "Probe", Kind = () => "Probe" }); var before = f.Export();
            f.Open("Installationspaket"); Press(f, TakeOwnership); Is(f.forPackage.K.SetEquals(new[] { "p:Brave.Brave", "t:standort", "p:Valve.Steam", "a:" + app[0], "u:update-aus" }), "taken over: " + Sorted(f.forPackage.K));
            Is(Reads(f, T("Not everything fits", "Nicht alles passt hinein")) && Reads(f, T("Comes straight from the developer", "Kommt direkt vom Hersteller")) && Reads(f, T("Undoing a tweak", "Zum Rückgängigmachen")), "states what does not fit, an undo too"); f.OnKey(System.Windows.Input.Key.Escape, false);
            f.Adopt(f.forIso); Is(f.forIso.K.SetEquals(new[] { "p:Discord.Discord", "p:Brave.Brave", "p:Valve.Steam", "u:update-aus" }) && Reads(f, T("own option for this", "eine eigene Option")), "into the ISO without Windows apps: " + Sorted(f.forIso.K)); f.OnKey(System.Windows.Input.Key.Escape, false); Is(f.Export().SequenceEqual(before), "taking over leaves the job as it is");
            // The link in the popup leads to the page and takes over at the same time.
            f.Open("Tweaks"); f.forPackage.K.Clear(); Press(f, PackageButton); Is(f.forPackage.K.Count == 4 && SearchButton(f, save) != null, "the link in the popup opens the page and takes over"); f.OnKey(System.Windows.Input.Key.Escape, false);

            // Only one of the modes for Windows Update applies.
            var modes = tw["Windows Update"]; Is(Choice(f, modes[1].Name).IsChecked == true, "mode taken over"); Press(f, modes[0].Name); Is(f.forPackage.K.Contains("u:" + modes[0].id) && !f.forPackage.K.Contains("u:" + modes[1].id) && Choice(f, modes[1].Name).IsChecked == false && Choice(f, modes[0].Name).IsChecked == true, "the other mode switches off"); Press(f, modes[0].Name); Is(!f.forPackage.K.Any(k => k.StartsWith("u:")), "none works too");
            Press(f, ClearSelection); Is(f.forPackage.K.Count == 0 && f.forIso.K.Count == 4 && f.Export().SequenceEqual(before), "clearing only affects this page"); f.forIso.K.Clear(); foreach (var k in new[] { "p:Valve.Steam", "p:Brave.Brave", "p:direkt:nvidia-app", "a:" + app[0], "u:update-aus", "t:werbeid" }) f.Unqueue(k);
        }

        // ---------- What is in the .bat and the answer file in the end ----------
        static void SelectionContent(MainWindow f)
        {
            // This tweak counts as active on the PC: its value is already in the sample registry.
            var t = f.AllTweaks.First(x => x.id == "standort"); var real = t.reg; t.reg = new[] { B + @"\Aktiv|Probe|1|" }; RegistryAccess.Write(B + @"\Aktiv", "Probe", 1, Microsoft.Win32.RegistryValueKind.DWord); f.installed = new HashSet<string>(new[] { "Brave.Brave" }); IsoOptions w; List<string> k;
            try
            {
                Is(TweakCore.Active(t) && !MainWindow.ItemTweak(t).Export, "the tweak counts as active here, queueing would undo it");
                foreach (var page in new[] { "Installationspaket", "Windows-ISO" }) { f.Open(page); if (Choice(f, t.Name) == null) Press(f, ExpandAllTest); Press(f, t.Name); Press(f, "Brave"); }
                var l = f.Chosen(f.forPackage); Is(l.Select(p => p.K).SequenceEqual(new[] { "p:Brave.Brave", "t:standort" }) && l.All(p => p.Export && Package.Reason(p) == null) && l[1].Kind() == T("Turn on tweak", "Tweak einschalten"), "active ones are switched on, installed ones installed");
                var bat = Package.Script(l.Select(p => p.K), new Version(1, 0, 0), false); var e = RegEntry.Read(real[0]); Is(bat.Contains("'" + Winget.Installation("Brave.Brave") + "'") && bat.Contains(Package.Text(e.FullPath + "|" + e.Name + "|" + e.Value + "|" + (e.Text ? "REG_SZ" : "REG_DWORD"))), "the .bat contains the value from the list");
                w = f.IsoSelection(); Is(w.Tweaks.Single() == t && w.Package.Contains(Winget.Installation("Brave.Brave")) && WindowsIso.AnswerFile(w, "amd64").Contains(WindowsIso.RegCommand(RegEntry.Read(t.reg[0]))), "the ISO contains both");
            }
            finally { t.reg = real; f.installed = null; }
            // The value in this PC's registry changes nothing about the result, whether it fits, is foreign or not there.
            Func<string> everything = () => WindowsIso.AnswerFile(new IsoOptions { Tweaks = f.IsoSelection().Tweaks }, "amd64") + System.Text.RegularExpressions.Regex.Replace(Package.Script(f.Chosen(f.forPackage).Select(p => p.K), new Version(1, 0, 0), false), @"\d\d-\d\d-\d{4} \d\d:\d\d:\d\d", "");
            t.reg = new[] { B + @"\Aktiv|Probe|1|" }; try { var with = everything(); RegistryAccess.Write(B + @"\Aktiv", "Probe", 7, Microsoft.Win32.RegistryValueKind.DWord); Is(!TweakCore.Active(t) && everything() == with, "a different value on this PC changes nothing"); } finally { t.reg = real; }

            // Everything at once: every page takes everything it offers, and the limits of Windows hold.
            foreach (var x in f.AllTweaks) foreach (var z in new[] { f.forPackage, f.forIso }) z.Take((f.UpdateTweaks.Contains(x) ? "u:" : "t:") + x.id); var pr = Json.Load<Dictionary<string, string[][]>>("programs.json").Values.SelectMany(x => x).Where(p => !GitHub.Is(p[0]) && !DirectDownload.Is(p[0])).ToList(); foreach (var p in pr) foreach (var z in new[] { f.forPackage, f.forIso }) z.Take("p:" + p[0]);
            foreach (var a in Json.Load<string[][]>("windows-apps.json")) f.forPackage.Take("a:" + a[0]); k = f.Chosen(f.forPackage).Select(p => p.K).ToList(); Is(Sorted(k) == Sorted(f.forPackage.K) && Package.Script(k, new Version(1, 0, 0), false).Length > 10000 && k.Count(x => x.StartsWith("u:")) == 1, "everything at once into the package: " + k.Count);
            Is(string.Concat(k.Select(x => x[0]).Distinct()) == "patu", "order: programs, apps, tweaks");
            w = f.IsoSelection(); Is(w.Tweaks.Length == f.AllTweaks.Count() - 1 && w.Apps.Length > 0 && pr.All(p => w.Package.Contains("'" + Winget.Installation(p[0]) + "'")) && !w.Package.Contains("Kind = 'Tweak'; Name"), "everything at once into the ISO, tweaks not twice");
            w.Account = "Max Muster"; w.WithoutInternet = w.Privacy = w.WithoutEncryption = w.WithoutCheck = true; var answer = WindowsIso.AnswerFile(w, "amd64"); Is(w.Tweaks.SelectMany(x => x.reg ?? new string[0]).Select(RegEntry.Read).Where(e => e.FullPath.StartsWith("HKLM")).All(e => System.Xml.Linq.XDocument.Parse(answer).Descendants().Any(d => !d.HasElements && d.Value == WindowsIso.RegCommand(e))), "every value is in the answer file");
            Func<string, List<string>> commands = n => System.Xml.Linq.XDocument.Parse(answer).Descendants().Where(d => d.Name.LocalName == n && !d.HasElements).Select(d => d.Value).ToList(); Is(commands("Path").All(b => b.Length <= 259) && commands("CommandLine").All(b => b.Length <= 1024) && commands("Path").Count <= 500 && commands("CommandLine").Count <= 500, "limits of Microsoft with everything at once: " + commands("Path").Count);
            f.forPackage.K.Clear(); f.forIso.K.Clear(); w = f.IsoSelection(); Is(w.Tweaks.Length == 0 && w.Package == null, "without a selection neither tweaks nor package");
        }
    }
}
