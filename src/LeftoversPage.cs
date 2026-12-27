// Leftovers after uninstalling: have them found, choose and show the result.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace WinUtilityTools
{
    public partial class MainWindow
    {
        // Tests put something else in here so that they never search or delete real places or create a point.
        internal Func<List<Trace>, Action, List<Leftover>> findLeftovers = (l, check) => { Leftovers.WaitUntilQuiet(l, 1000, check); var r = Leftovers.Search(l, LeftoverLocations.Real(), InstalledApps.All(), check); foreach (var x in r) Leftovers.Look(x, check); return r; };
        internal Func<List<Trace>, List<Leftover>, Action<string>, LeftoverResult> deleteLeftovers = (l, selection, row) => Leftovers.Delete(l, selection, LeftoverLocations.Real(), RestorePoints.Create, row);
        bool withLeftovers, leftoversGone; // the check mark in the confirmation, and whether something may have changed afterwards

        // Returns what is shown at the top of the final dialog.
        internal async Task<List<UIElement>> FindLeftovers(List<Trace> traces)
        {
            var e = new List<UIElement>(); List<Leftover> found = null; var halted = false;
            var done = await Wait(Localization.T("Looking for leftovers", "Suche nach Resten"), Localization.T("WUT is looking for folders and entries that were left behind. Nothing is deleted yet.", "WUT sucht nach Ordnern und Einträgen, die übrig geblieben sind. Dabei wird noch nichts gelöscht."),
                (z, a) => found = findLeftovers(traces, () => { if (Volatile.Read(ref halted)) throw new OperationCanceledException(); }), () => Volatile.Write(ref halted, true));
            if (!done) { e.Add(Hint(Localization.T("The search for leftovers was not completed. Nothing was deleted.", "Die Suche nach Resten wurde nicht beendet. Es wurde nichts gelöscht."))); return e; }
            if (found.Count == 0) { e.Add(Hint(Localization.T("No leftovers found.", "Keine Reste gefunden."))); return e; }
            var choice = await ChooseLeftovers(found); if (choice.Count == 0) { e.Add(Hint(Localization.T("The leftovers were kept.", "Die Reste wurden behalten."))); return e; }
            LeftoverResult r = null;
            if (!await Wait(Localization.T("Deleting leftovers", "Reste werden gelöscht"), "", z => r = deleteLeftovers(traces, choice, z))) { e.Add(Hint(Localization.T("No leftovers were deleted.", "Es wurden keine Reste gelöscht."))); return e; }
            e.Add(Hint(Localization.T("Deleted leftovers: ", "Gelöschte Reste: ") + r.Gone + Localization.T(" of ", " von ") + r.Total + "." + (r.Bin ? Localization.T(" Files, folders and shortcuts are in the Recycle Bin.", " Dateien, Ordner und Verknüpfungen liegen im Papierkorb.") : "") + (r.Gone > 0 ? Localization.T(" You can restore other entries from the history.", " Andere Einträge holst du über den Verlauf zurück.") : "")));
            leftoversGone = r.Gone > 0 || r.Error.Count > 0; foreach (var x in r.Error) e.Add(Box(x));
            return e;
        }

        internal static string Amount(long b) { return b < 1048576 ? (b + 1023) / 1024 + " KB" : Size(b); }
        // What stands below the path of a line.
        static string LeftoverInfo(LeftoverNode n)
        {
            var r = n.Find; var file = r.Kind == LeftoverKind.Ordner; string s;
            if (n.Top) s = r.KindName + (file ? ", " + Amount(n.Size) : "") + ". " + r.Reason();
            else if (n.Value != null) s = Localization.T("Value: ", "Wert: ") + LeftoverValue(n.Value);
            else if (!file) s = n.Container || n.Pinned == null ? Localization.T("Registry key", "Registry-Schlüssel") : Localization.T("Registry entry", "Registry-Eintrag");
            else s = n.Container ? Localization.T("Folder", "Ordner") + ", " + Amount(n.Size) : n.Pinned != null && n.Size == 0 ? Localization.T("File or folder", "Datei oder Ordner") : Localization.T("File", "Datei") + ", " + Amount(n.Size);
            return s + (n.Pinned == null ? "" : (n.Top ? "" : ".") + Localization.T(" WUT only shows this: ", " WUT zeigt das nur an: ") + n.Pinned());
        }
        static string LeftoverValue(RawValue w)
        {
            var s = w.Text ?? (w.Kind == 4 && w.Data.Length == 4 ? BitConverter.ToUInt32(w.Data, 0).ToString() : w.Kind == 11 && w.Data.Length == 8 ? BitConverter.ToUInt64(w.Data, 0).ToString() : w.Data.Length + Localization.T(" bytes", " Bytes"));
            s = new string(s.Select(c => char.IsControl(c) ? ' ' : c).ToArray()); return s == "" ? Localization.T("(empty)", "(leer)") : s.Length > 80 ? s.Substring(0, 80) + " …" : s;
        }

        Task<List<Leftover>> ChooseLeftovers(List<Leftover> l)
        {
            var t = new TaskCompletionSource<List<Leftover>>(); var nodes = LeftoverNode.From(l); var closed = false; var show = new List<Action>();
            Action<bool> done = yes =>
            {
                closed = true; var w = new List<Leftover>(); if (yes) foreach (var x in LeftoverNode.Choice(nodes)) { x.Key.Parts = x.Value; w.Add(x.Key); } Gone(); t.TrySetResult(w);
            };
            Action changed = () => { foreach (var a in show.ToList()) a(); }; Func<IEnumerable<LeftoverNode>, long> size = g => g.Where(n => n.Up == null).Sum(n => n.Chosen);
            Func<IEnumerable<LeftoverNode>, string> amount = g => { var c = LeftoverNode.Choice(nodes).Where(x => g.Any(n => n.Find == x.Key)).Sum(x => x.Value == null ? 1 : x.Value.Count); var b = size(g); return Leftovers.Total(c) + Localization.T(" selected", " ausgewählt") + (b > 0 ? ", " + Amount(b) : ""); };
            var s = new StackPanel { Tag = 630.0 }; s.Children.Add(Text(Localization.T("This was left behind. Nothing is deleted unless you choose it. Expand folders and keys to choose single things in them.", "Das ist übrig geblieben. Gelöscht wird nur, was du auswählst. Klappe Ordner und Schlüssel auf, um Einzelnes darin auszuwählen.")));
            Func<List<LeftoverNode>, string, string, UIElement> both = (g, name, kind) =>
            {
                var k = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; string on = Localization.T("Select all", "Alle auswählen"), off = Localization.T("Deselect all", "Alle abwählen");
                foreach (var w in new[] { true, false }) { var x = w; var b = Button(x ? on : off, () => { foreach (var n in g) n.Set(x); changed(); }, kind); AutomationProperties.SetName(b, (x ? on : off) + (name == null ? "" : ": " + name)); k.Children.Add(b); }
                return k;
            };
            var everything = both(nodes, null, null); ((FrameworkElement)everything).Margin = new Thickness(0, 12, 0, 0); s.Children.Add(everything);
            Action<string, Func<LeftoverNode, bool>> section = (title, belongs) =>
            {
                var g = nodes.Where(belongs).ToList(); if (g.Count == 0) return;
                var i = new StackPanel(); var top = new DockPanel { Margin = new Thickness(6, 2, 0, 4) }; var right = both(g, title, "Link"); DockPanel.SetDock(right, Dock.Right); top.Children.Add(right);
                var u = Text(title, "Text", true); u.FontSize = 16; AutomationProperties.SetHeadingLevel(u, AutomationHeadingLevel.Level2); top.Children.Add(u); i.Children.Add(top);
                var z = Text("", "Muted", false, "FsSmall"); z.Margin = new Thickness(6, 0, 6, 0); show.Add(() => z.Text = amount(g)); i.Children.Add(z);
                foreach (var safe in new[] { true, false })
                {
                    var part = g.Where(n => n.Find.Safe == safe).ToList(); if (part.Count == 0) continue;
                    var v = Text(safe ? Localization.T("Clearly belongs to it", "Gehört sicher dazu") : Localization.T("Unsure", "Unsicher"), "Text", true); v.Margin = new Thickness(6, 12, 6, 2); AutomationProperties.SetHeadingLevel(v, AutomationHeadingLevel.Level3); i.Children.Add(v);
                    var h = Text(safe ? Localization.T("The old installation folder and entries that point to it.", "Der alte Installationsordner und Einträge, die darauf zeigen.")
                        : Localization.T("Mostly found only by name. This may contain your settings or saved games, or belong to something else. Look at it before you choose it.", "Meist nur am Namen erkannt. Hier können deine Einstellungen oder Spielstände liegen, oder es gehört zu etwas anderem. Sieh es dir an, bevor du es auswählst."), "Muted", false, "FsSmall");
                    h.Margin = new Thickness(6, 0, 6, 8); i.Children.Add(h); foreach (var n in part) LeftoverRow(i, n, 0, show, changed, () => closed);
                }
                s.Children.Add(Surface(i, 14));
            };
            Func<LeftoverNode, bool> file = n => n.Find.Kind == LeftoverKind.Ordner || n.Find.Kind == LeftoverKind.Verknuepfung || (n.Find.Kind == LeftoverKind.Autostart && n.Find.Start != null && n.Find.Start.FilePath != null), registry = n => n.Find.Kind == LeftoverKind.Schluessel || (n.Find.Kind == LeftoverKind.Autostart && !file(n));
            section(Localization.T("Files and folders", "Dateien und Ordner"), file); section(Localization.T("Registry entries", "Registry-Einträge"), registry);
            section(Localization.T("Services, tasks, and firewall rules", "Dienste, Aufgaben und Firewall-Regeln"), n => !file(n) && !registry(n));

            var go = Button("", () => done(true), "Primary"); var sum = Text("", "Text", true); AutomationProperties.SetLiveSetting(sum, AutomationLiveSetting.Polite);
            var warning = Text(Localization.T("Your selection contains entries marked “Unsure”. They may contain your settings or saved games, or belong to something else.", "Deine Auswahl enthält Einträge unter „Unsicher“. Darin können deine Einstellungen oder Spielstände liegen, oder sie gehören zu etwas anderem."), "Yellow", false, "FsSmall"); warning.Margin = new Thickness(0, 4, 0, 0);
            show.Add(() =>
            {
                var c = LeftoverNode.Choice(nodes); var n = c.Sum(x => x.Value == null ? 1 : x.Value.Count); go.IsEnabled = n > 0; go.Content = Localization.T("Delete selected (", "Ausgewählte löschen (") + n + ")";
                Accessibility.Say(sum, amount(nodes)); warning.Visibility = c.Any(x => !x.Key.Safe) ? Visibility.Visible : Visibility.Collapsed;
            });
            var bottom = new StackPanel { Margin = new Thickness(0, 12, 0, 0) }; bottom.Children.Add(sum); bottom.Children.Add(warning);
            bottom.Children.Add(Hint(Localization.T("WUT creates a restore point first. Without it, nothing is deleted. Files, folders, and shortcuts go to the Recycle Bin, other entries can be restored from the history. What is new or has changed by then stays.", "Vorher erstellt WUT einen Wiederherstellungspunkt. Ohne ihn wird nichts gelöscht. Dateien, Ordner und Verknüpfungen kommen in den Papierkorb, andere Einträge holst du über den Verlauf zurück. Was bis dahin neu ist oder sich geändert hat, bleibt liegen.")
                + (RestorePoints.ProtectionOn ? "" : Localization.T(" System protection is turned off. Turn it on under “Restore” in WUT first.", " Der Systemschutz ist ausgeschaltet. Schalte ihn in WUT zuerst unter „Wiederherstellung“ ein."))));
            changed(); Overlay(Localization.T("Leftovers found", "Reste gefunden"), s, bottom, new UIElement[] { Button(Localization.T("Keep all", "Alle behalten"), () => done(false)), go });
            cancel = () => done(false); return t.Task;
        }

        // A line with its check mark and, for folders and keys, the arrow in front of it. What is inside is only read when it is expanded.
        void LeftoverRow(Panel p, LeftoverNode n, int level, List<Action> show, Action changed, Func<bool> closed)
        {
            var name = Leftovers.Display(n.Id); var below = new StackPanel { Visibility = Visibility.Collapsed };
            var c = LeftoverCheck(n.Top ? name : n.Value != null ? Leftovers.ValueName(n.Name) : n.Name, name, LeftoverInfo(n), () => n.State, () => n.Set(!n.Full), show, changed); c.IsEnabled = n.Pinned == null;
            var d = new DockPanel { Margin = new Thickness(level * 20, 0, 0, 0) }; FrameworkElement front = new Border { Width = 26 };
            if (n.Container)
            {
                var a = new Disclosure { Style = (Style)FindResource("Group"), Width = 26, MinHeight = 26, VerticalAlignment = VerticalAlignment.Center }; AutomationProperties.SetName(a, Localization.T("Contents of ", "Inhalt von ") + name); front = a; var failed = false;
                a.Click += async (o, e) =>
                {
                    below.Visibility = a.IsChecked == true ? Visibility.Visible : Visibility.Collapsed; if (a.IsChecked != true) return;
                    if (failed) { failed = false; below.Children.Clear(); } if (below.Children.Count > 0) return; // after an error, expanding again reads again
                    if (!n.Loaded)
                    {
                        var wait = LeftoverHint(Localization.T("Reading …", "Wird gelesen …"), level); below.Children.Add(wait); int total = 0; List<Spot> l = null; string error = null;
                        try { l = await Task.Run(() => Leftovers.Contents(n.Find, n.Id, out total)); } catch (Exception x) { Log.Write(name + ": " + x); error = x.Message; }
                        if (closed()) return; below.Children.Clear(); if (error != null) { failed = true; below.Children.Add(LeftoverHint(error, level)); return; }
                        n.Load(l, total);
                    }
                    foreach (var k in n.Kids) LeftoverRow(below, k, level + 1, show, changed, closed);
                    if (n.Hidden > 0)
                    {
                        var text = Localization.Total(n.Hidden, "more entry", "more entries", "weiterer Eintrag", "weitere Einträge");
                        var r = LeftoverCheck(text, text + ": " + name, Localization.T("There are too many to show them all. You can only choose these together.", "Es sind zu viele, um alle zu zeigen. Diese kannst du nur zusammen auswählen."), () => n.Rest, () => n.Rest = !n.Rest, show, changed); r.Margin = new Thickness(level * 20 + 46, r.Margin.Top, r.Margin.Right, r.Margin.Bottom); below.Children.Add(r);
                    }
                    if (below.Children.Count == 0) below.Children.Add(LeftoverHint(Localization.T("It is empty.", "Hier ist nichts drin."), level));
                    changed();
                };
            }
            DockPanel.SetDock(front, Dock.Left); d.Children.Add(front); d.Children.Add(c); p.Children.Add(d); p.Children.Add(below);
        }
        static UIElement LeftoverHint(string s, int level) { var h = (FrameworkElement)Hint(s); h.Margin = new Thickness(level * 20 + 46, 2, 6, 8); return h; }
        CheckBox LeftoverCheck(string text, string name, string info, Func<bool?> state, Action toggle, List<Action> show, Action changed)
        {
            var c = new CheckBox { Content = Row(null, text, info, 0), Style = (Style)FindResource("RowCheck"), Tag = "gone" }; AutomationProperties.SetName(c, name); AutomationProperties.SetHelpText(c, info);
            // Not "Click": screen readers switch the check mark without a click.
            var self = false; Action draw = () => { self = true; c.IsChecked = state(); self = false; }; RoutedEventHandler h = (o, e) => { if (self) return; toggle(); changed(); }; c.Checked += h; c.Unchecked += h;
            show.Add(draw); draw(); return c;
        }

        internal static QueueItem ItemRestoreLeftover(string id, string name, LeftoverBackup s)
        {
            return new QueueItem { K = "r:" + id, Name = () => name, Restart = Leftovers.NeedsRestart(s) ? "pc" : null, Kind = () => Localization.T("Restore leftover", "Rest wiederherstellen"), HistoryKind = () => Localization.T("Leftover restored", "Rest wiederhergestellt"),
                What = () => Localization.T("The deleted entry comes back as it was. Anything that exists again is not overwritten. The program itself is not installed again.", "Der gelöschte Eintrag kommt so zurück, wie er war. Was schon wieder da ist, wird nicht überschrieben. Das Programm selbst wird nicht wieder installiert."), Action = z => Leftovers.Fetch(id, LeftoverLocations.Real()) };
        }
    }
}
