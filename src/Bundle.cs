// What goes into an install package or a Windows ISO. Both pages show the same list, each has its own selection.
// It has nothing to do with the job at the bottom right, and the state of this PC does not matter: this is about another one.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace WinUtilityTools
{
    // Only applies while WUT is running. "Apps": Windows apps to remove belong to it.
    public class Bundle
    {
        public readonly bool Apps; public readonly HashSet<string> K = new HashSet<string>(), IsOpen = new HashSet<string>(); // chosen identifiers, expanded groups
        public Bundle(bool apps) { Apps = apps; }
        // Only one of the modes for Windows Update ever applies.
        public void Take(string k) { if (k.StartsWith("u:")) K.RemoveWhere(x => x.StartsWith("u:")); K.Add(k); }
    }

    public partial class MainWindow
    {
        internal readonly Bundle forPackage = new Bundle(true), forIso = new Bundle(false);

        class ChoiceGroup { public string Ident, Key; public Func<string> Name; public List<ChoiceItem> Items; }
        class ChoiceItem { public QueueItem P; public string Text; }

        // Everything from the lists, in the order in which it runs later. "Export" is always true: a tweak is only switched on here, even if it is already active on this PC.
        IEnumerable<ChoiceGroup> ChoiceGroups(Bundle z)
        {
            foreach (var g in programs) yield return new ChoiceGroup { Ident = "p:", Key = "p:" + g.Key, Name = () => Localization.Name(g.Key), Items = g.Value.Select(p => new ChoiceItem { P = ItemApp(p), Text = AppEntry.Text(p) }).ToList() };
            if (z.Apps) yield return new ChoiceGroup { Ident = "a:", Key = "a:", Name = () => Localization.T("Preinstalled apps", "Vorinstallierte Apps"), Items = apps.Select(a => new ChoiceItem { P = ItemWindowsApp(a), Text = AppEntry.AppText(a) }).ToList() };
            foreach (var g in tweaks.OrderBy(x => x.Key == "Windows Update"))
            {
                var kind = g.Key == "Windows Update" ? "u:" : "t:";
                yield return new ChoiceGroup { Ident = kind, Key = "t:" + g.Key, Name = () => Localization.Name(g.Key), Items = g.Value.Select(t => new ChoiceItem { Text = t.Text, P = new QueueItem { K = kind + t.id, Export = true, Risk = t.risk, Name = () => t.Name, Kind = () => kind == "u:" ? Localization.T("Change Windows Update", "Windows Update umstellen") : Localization.T("Turn on tweak", "Tweak einschalten") } }).ToList() };
            }
        }
        internal List<QueueItem> Chosen(Bundle z) { return ChoiceGroups(z).SelectMany(g => g.Items).Select(w => w.P).Where(p => z.K.Contains(p.K)).ToList(); }
        // Why something does not go in. null = it works.
        static string ChoiceReason(Bundle z, QueueItem p) { return p.K.StartsWith("a:") && !z.Apps ? Localization.T("The ISO has its own option for this: “Leave out preinstalled apps”.", "Dafür hat die ISO eine eigene Option: „Vorinstallierte Apps weglassen“.") : Package.Reason(p); }

        static string ChoiceState(Bundle z)
        {
            Func<string, int> n = k => z.K.Count(x => k.Contains(x.Substring(0, 1))); var l = new List<string>();
            if (n("p") > 0) l.Add(Localization.Total(n("p"), "program", "programs", "Programm", "Programme")); if (n("a") > 0) l.Add(Localization.Total(n("a"), "Windows app to remove", "Windows apps to remove", "Windows-App zum Entfernen", "Windows-Apps zum Entfernen")); if (n("tu") > 0) l.Add(Localization.Total(n("tu"), "tweak", "tweaks", "Tweak", "Tweaks"));
            return l.Count == 0 ? Localization.T("Nothing selected yet", "Noch nichts ausgewählt") : Localization.T("Selected: ", "Ausgewählt: ") + string.Join(", ", l);
        }
        // Shows the state in this text. The return value refreshes it and tells the screen reader too.
        static Action RevealState(TextBlock t, Bundle z) { AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite); t.Text = ChoiceState(z); return () => Accessibility.Say(t, ChoiceState(z)); }

        // ---------- The list ----------
        // "after" runs after every change of the selection.
        void SelectionList(Bundle z, Action after)
        {
            content.Children.Add(new Border { Height = 14 }); var all = ChoiceGroups(z).ToList(); Button toggle = null;
            toggle = Button("", () => { if (all.All(g => z.IsOpen.Contains(g.Key))) z.IsOpen.Clear(); else z.IsOpen.UnionWith(all.Select(g => g.Key)); FillResults(); }); toggle.Tag = new List<string>();
            refreshResults = () => { toggle.Content = all.All(g => z.IsOpen.Contains(g.Key)) ? Localization.T("Collapse all", "Alle einklappen") : Localization.T("Expand all", "Alle ausklappen"); toggle.IsEnabled = search == ""; };
            Search(p =>
            {
                foreach (var kind in all.GroupBy(g => g.Ident == "u:" ? "t:" : g.Ident))
                {
                    StackPanel s = null;
                    foreach (var g in kind)
                    {
                        var l = g.Items.Where(w => Matches(w.P.Name(), w.Text)).ToList(); if (l.Count == 0) continue;
                        s = s ?? Section(p, kind.Key == "p:" ? Localization.T("Install programs", "Programme installieren") : kind.Key == "a:" ? Localization.T("Remove Windows apps", "Windows-Apps entfernen") : Localization.T("Turn on tweaks", "Tweaks einschalten"));
                        s.Children.Add(ChoiceBox(z, g, l, after));
                    }
                }
            }, toggle, Button(Localization.T("Add queued entries", "Vorgemerkte übernehmen"), () => Adopt(z)), Button(Localization.T("Clear selection", "Auswahl leeren"), () => { if (z.K.Count == 0) { Notify(Localization.T("Nothing is selected.", "Es ist nichts ausgewählt.")); return; } z.K.Clear(); after(); Refresh(); }));
        }

        // A group that expands and collapses. While searching everything is open.
        UIElement ChoiceBox(Bundle z, ChoiceGroup g, List<ChoiceItem> l, Action after)
        {
            var up = search != "" || z.IsOpen.Contains(g.Key); var i = new StackPanel { Margin = new Thickness(0, 4, 0, 8) }; var chosen = Text("", "Accent", true, "FsSmall"); chosen.Margin = new Thickness(12, 0, 0, 0);
            var total = Text(l.Count.ToString(), "Muted", false, "FsSmall"); total.Margin = new Thickness(8, 0, 0, 0); var header = new StackPanel { Orientation = Orientation.Horizontal }; header.Children.Add(Text(g.Name(), "Text", true)); header.Children.Add(total); header.Children.Add(chosen);
            var b = new Disclosure { Style = (Style)FindResource("Group"), Content = header, IsChecked = up, IsEnabled = search == "", Margin = new Thickness(6, 0, 0, 4) }; AutomationProperties.SetName(b, g.Name()); AutomationProperties.SetHeadingLevel(b, AutomationHeadingLevel.Level3);
            Action countUp = () => { var n = g.Items.Count(w => z.K.Contains(w.P.K)); chosen.Text = n == 0 ? "" : n + Localization.T(" selected", " ausgewählt"); AutomationProperties.SetItemStatus(b, chosen.Text); AutomationProperties.SetHelpText(b, chosen.Text); };
            Action fillThem = () =>
            {
                if (g.Ident == "u:") { var t = Text(Localization.T("Only one of these modes can apply.", "Von diesen Modi kann nur einer gelten."), "Muted", false, "FsSmall"); t.Margin = new Thickness(6, 0, 6, 8); i.Children.Add(t); }
                Func<ChoiceItem, string, UIElement> check = (w, reason) => ChoiceCheck(z, w, reason, () => { countUp(); after(); });
                Action<IEnumerable<UIElement>> add = x => { if (g.Ident == "p:" || g.Ident == "a:") i.Children.Add(MakeGrid(x)); else foreach (var e in x) i.Children.Add(e); };
                // Blocked items stand with their reason at the end of the group.
                foreach (var part in l.GroupBy(w => ChoiceReason(z, w.P) ?? "").OrderBy(x => x.Key != ""))
                {
                    if (part.Key != "") { if (i.Children.Count > 0) i.Children.Add(Line()); var t = Text(Localization.T("Not possible here. ", "Hier nicht möglich. ") + part.Key, "Muted", false, "FsSmall"); t.Margin = new Thickness(6, 0, 6, 8); i.Children.Add(t); }
                    add(part.Select(w => check(w, part.Key == "" ? null : part.Key)));
                }
            };
            Action show = () => { i.Children.Clear(); i.Visibility = b.IsChecked == true ? Visibility.Visible : Visibility.Collapsed; if (b.IsChecked == true) fillThem(); };
            countUp(); show(); b.Click += (o, e) => { if (b.IsChecked == true) z.IsOpen.Add(g.Key); else z.IsOpen.Remove(g.Key); show(); if (refreshResults != null) refreshResults(); };
            var s = new StackPanel(); s.Children.Add(b); s.Children.Add(i); return s;
        }

        CheckBox ChoiceCheck(Bundle z, ChoiceItem w, string reason, Action after)
        {
            var k = w.P.K; var gone = k.StartsWith("a:"); var name = w.P.Name(); var tweak = k[0] == 't' || k[0] == 'u';
            var row = Row(tweak ? null : IconOf(k, name), name, w.Text, w.P.Risk); var c = new CheckBox { Content = row, IsChecked = z.K.Contains(k), IsEnabled = reason == null, Style = (Style)FindResource("RowCheck"), Tag = gone ? "gone" : null };
            // Some programs and Windows apps have the same name.
            AutomationProperties.SetName(c, gone ? Localization.T("Remove " + name, name + " entfernen") : name); AutomationProperties.SetHelpText(c, reason ?? (w.P.Risk > 0 ? RiskText(w.P.Risk) + ". " : "") + w.Text); if (reason != null) Gray(row);
            c.Click += (o, e) =>
            {
                var others = z.K.Count; if (c.IsChecked == true) z.Take(k); else z.K.Remove(k); after();
                if (c.IsChecked == true && z.K.Count == others) Refresh(); // The other mode for Windows Update has just been dropped.
            };
            return c;
        }

        // ---------- Take over queued items ----------
        // The job stays as it is.
        internal void Adopt(Bundle z)
        {
            if (busy || overlay.Visibility == Visibility.Visible) return;
            if (job.Count == 0) { Notify(Localization.T("Nothing is queued.", "Es ist nichts vorgemerkt.")); return; }
            var incoming = job.Where(p => ChoiceReason(z, p) == null).ToList(); var outgoing = job.Except(incoming).ToList(); var fresh = incoming.Count(p => !z.K.Contains(p.K)); foreach (var p in incoming) z.Take(p.K); Draw();
            var state = Localization.Total(fresh, "entry added to the selection.", "entries added to the selection.", "Eintrag in die Auswahl übernommen.", "Einträge in die Auswahl übernommen."); if (outgoing.Count == 0) { Notify(state); return; }
            var s = new StackPanel(); var t = Text(state); t.Margin = new Thickness(0, 0, 0, 12); s.Children.Add(t);
            // Same reasons stand together.
            foreach (var g in outgoing.GroupBy(p => ChoiceReason(z, p))) { var x = Text(g.Key, "Muted", false, "FsSmall"); x.Margin = new Thickness(0, 0, 0, 10); s.Children.Add(Text(string.Join(", ", g.Select(p => p.Name())), "Text", true)); s.Children.Add(x); }
            var y = Ask(Localization.T("Not everything fits", "Nicht alles passt hinein"), s, null, Localization.T("Close", "Schließen"));
        }
    }
}
