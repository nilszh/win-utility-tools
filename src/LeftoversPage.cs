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
        internal Func<List<Trace>, Action, List<Leftover>> findLeftovers = (l, check) => { Leftovers.WaitUntilQuiet(l, 1000, check); var r = Leftovers.Search(l, LeftoverLocations.Real(), InstalledApps.All(), check); foreach (var x in r.Where(x => x.Kind == LeftoverKind.Ordner)) x.Size = Leftovers.Measure(x.FullPath, check); return r; };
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
            e.Add(Hint(Localization.T("Deleted leftovers: ", "Gelöschte Reste: ") + r.Gone + Localization.T(" of ", " von ") + choice.Count + "." + (r.Bin ? Localization.T(" Folders and shortcuts are in the Recycle Bin.", " Ordner und Verknüpfungen liegen im Papierkorb.") : "") + (r.Gone > 0 ? Localization.T(" You can restore other entries from the history.", " Andere Einträge holst du über den Verlauf zurück.") : "")));
            leftoversGone = r.Gone > 0 || r.Error.Count > 0; foreach (var x in r.Error) e.Add(Box(x));
            return e;
        }

        Task<List<Leftover>> ChooseLeftovers(List<Leftover> l)
        {
            var t = new TaskCompletionSource<List<Leftover>>(); var choice = new HashSet<Leftover>(l.Where(r => r.Safe && r.ShowOnly == null)); Action<bool> done = yes => { Gone(); t.TrySetResult(yes ? l.Where(choice.Contains).ToList() : new List<Leftover>()); };
            var go = Button("", () => done(true), "Primary"); Action state = () => { go.IsEnabled = choice.Count > 0; go.Content = Localization.T("Delete selected (", "Ausgewählte löschen (") + choice.Count + ")"; }; state();
            var s = new StackPanel { Tag = 600.0 }; s.Children.Add(Text(Localization.T("This was left behind. Nothing is deleted unless you choose it.", "Das ist übrig geblieben. Gelöscht wird nur, was du auswählst.")));
            Action<bool, string, string> group = (safe, title, text) =>
            {
                var g = l.Where(r => r.Safe == safe).ToList(); if (g.Count == 0) return;
                var u = Text(title, "Text", true); u.Margin = new Thickness(0, 16, 0, 2); AutomationProperties.SetHeadingLevel(u, AutomationHeadingLevel.Level2); s.Children.Add(u); var h = Text(text, "Muted", false, "FsSmall"); h.Margin = new Thickness(0, 0, 0, 8); s.Children.Add(h);
                foreach (var x in g)
                {
                    var r = x; var size = r.Kind != LeftoverKind.Ordner ? null : r.Size < 1048576 ? Localization.T("under 1 MB", "unter 1 MB") : Size(r.Size);
                    var info = r.KindName + (size == null ? "" : ", " + size) + ". " + r.Reason() + (r.ShowOnly == null ? "" : Localization.T(" WUT only shows this: ", " WUT zeigt das nur an: ") + r.ShowOnly());
                    var c = new CheckBox { Content = Row(null, r.FullPath, info, 0), IsChecked = choice.Contains(r), IsEnabled = r.ShowOnly == null, Style = (Style)FindResource("RowCheck"), Tag = "gone" };
                    AutomationProperties.SetName(c, r.FullPath); AutomationProperties.SetHelpText(c, info); c.Click += (o, e) => { if (c.IsChecked == true) choice.Add(r); else choice.Remove(r); state(); }; s.Children.Add(c);
                }
            };
            group(true, Localization.T("Clearly belongs to it", "Gehört sicher dazu"), Localization.T("The old installation folder and entries that point to it.", "Der alte Installationsordner und Einträge, die darauf zeigen."));
            group(false, Localization.T("Unsure", "Unsicher"), Localization.T("Mostly found only by name. This may contain your settings or saved games, or belong to something else. Look at it before you choose it.", "Meist nur am Namen erkannt. Hier können deine Einstellungen oder Spielstände liegen, oder es gehört zu etwas anderem. Sieh es dir an, bevor du es auswählst."));
            var bottom = Hint(Localization.T("WUT creates a restore point first. Without it, nothing is deleted. Folders and shortcuts go to the Recycle Bin, other entries can be restored from the history.", "Vorher erstellt WUT einen Wiederherstellungspunkt. Ohne ihn wird nichts gelöscht. Ordner und Verknüpfungen kommen in den Papierkorb, andere Einträge holst du über den Verlauf zurück.")
                + (RestorePoints.ProtectionOn ? "" : Localization.T(" System protection is turned off. Turn it on under “Restore” in WUT first.", " Der Systemschutz ist ausgeschaltet. Schalte ihn in WUT zuerst unter „Wiederherstellung“ ein.")));
            Overlay(Localization.T("Leftovers found", "Reste gefunden"), s, (FrameworkElement)bottom, new UIElement[] { Button(Localization.T("Keep all", "Alle behalten"), () => done(false)), go });
            cancel = () => done(false); return t.Task;
        }

        internal static QueueItem ItemRestoreLeftover(string id, string name, LeftoverBackup s)
        {
            return new QueueItem { K = "r:" + id, Name = () => name, Restart = Leftovers.NeedsRestart(s) ? "pc" : null, Kind = () => Localization.T("Restore leftover", "Rest wiederherstellen"), HistoryKind = () => Localization.T("Leftover restored", "Rest wiederhergestellt"),
                What = () => Localization.T("The deleted entry comes back as it was. Anything that exists again is not overwritten. The program itself is not installed again.", "Der gelöschte Eintrag kommt so zurück, wie er war. Was schon wieder da ist, wird nicht überschrieben. Das Programm selbst wird nicht wieder installiert."), Action = z => Leftovers.Fetch(id, LeftoverLocations.Real()) };
        }
    }
}
