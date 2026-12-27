// Download Windows 11 on the "Windows ISO" page: selection, progress, continuing. Downloading and building itself is in IsoDownload.cs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

namespace WinUtilityTools
{
    public partial class MainWindow
    {
        internal IsoProgress isoState; bool isoStateRead, isoClosing; internal CancellationTokenSource isoStop; Task isoJob; IsoReport isoStatus; string isoError;
        TextBlock isoStep, isoDetail; ProgressBar isoBar;
        // Tests put something else in here.
        internal Func<CancellationToken, List<Edition>> fetchCatalog = IsoDownload.Catalog;
        internal Func<IsoProgress, Action<IsoReport>, CancellationToken, IsoInfo> loadIso = IsoDownload.Run;
        internal Func<string> isoFolder = Downloads, isoDownloadTarget = null;

        // The "Downloads" folder can be moved in Windows.
        static string Downloads()
        {
            var o = RegistryAccess.Read(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders", "{374DE290-123F-4565-9164-39C4925E467B}") as string;
            return o != null && Directory.Exists(o) ? o : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        }

        // ---------- On the page ----------
        void ReadIsoState() { if (!isoStateRead) { isoStateRead = true; isoState = IsoProgress.Read(); } }
        void DrawIsoDownload(Panel p)
        {
            isoStep = isoDetail = null; isoBar = null; if (isoState == null && isoError == null) return;
            var s = new StackPanel(); var loading = isoStop != null;
            if (isoState != null) s.Children.Add(Text(isoState.Was.Name + ", " + isoState.Was.LanguageName + ", " + isoState.Was.Processor, "Text", true));
            isoStep = Text("", "Text", false, "FsSmall"); AutomationProperties.SetLiveSetting(isoStep, AutomationLiveSetting.Polite); isoStep.Margin = new Thickness(0, 4, 0, 0); s.Children.Add(isoStep);
            if (isoState != null)
            {
                isoBar = new ProgressBar { Maximum = 1, Margin = new Thickness(0, 8, 0, 8) }; AutomationProperties.SetName(isoBar, Localization.T("Windows download", "Windows-Download")); s.Children.Add(isoBar);
                isoDetail = Text("", "Muted", false, "FsSmall"); s.Children.Add(isoDetail);
            }
            if (isoError != null) { var f = Text(isoError, "Red", true, "FsSmall"); f.Margin = new Thickness(0, 6, 0, 0); s.Children.Add(f); }
            if (isoState != null) s.Children.Add(Text(Localization.T("Target: ", "Ziel: ") + isoState.Ziel, "Muted", false, "FsSmall"));
            var k = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
            if (loading)
            {
                Button halted = null; halted = Button(Localization.T("Stop", "Anhalten"), () => { halted.IsEnabled = false; isoStop.Cancel(); Accessibility.Say(isoStep, Localization.T("Stopping …", "Wird angehalten …")); }); halted.IsEnabled = !isoStop.IsCancellationRequested; k.Children.Add(halted);
                AutomationProperties.SetName(halted, Localization.T("Stop the Windows download", "Windows-Download anhalten"));
            }
            else if (isoState != null)
            {
                var gone = Button(Localization.T("Discard", "Verwerfen"), () => { var y = IsoDiscard(); }); AutomationProperties.SetName(gone, Localization.T("Discard the Windows download", "Windows-Download verwerfen")); k.Children.Add(gone);
                var next = Button(Localization.T("Continue", "Fortsetzen"), () => { var y = IsoLoad(isoState); }, iso == null ? "Primary" : null); AutomationProperties.SetName(next, Localization.T("Continue the Windows download", "Windows-Download fortsetzen")); k.Children.Add(next);
            }
            if (k.Children.Count > 0) s.Children.Add(k);
            p.Children.Add(Card(s)); ShowIsoStatus();
        }
        // Refreshes only the texts. Drawing the whole page anew would disturb every click.
        void ShowIsoStatus()
        {
            if (isoStep == null) return; var l = isoStatus; var s = isoState;
            if (isoStop == null) Accessibility.Say(isoStep, s == null ? Localization.T("The download has been deleted.", "Der Download wurde gelöscht.") : s.Loaded ? Localization.T("Downloaded, but the ISO isn't built yet.", "Geladen, aber die ISO ist noch nicht gebaut.") : Localization.T("The download is paused.", "Der Download ist angehalten."));
            else if (!isoStop.IsCancellationRequested) Accessibility.Say(isoStep, l == null ? Localization.T("Starting …", "Wird gestartet …") : l.Step());
            if (isoBar == null) return; var share = isoStop == null ? (double)s.Sicher / s.Was.Groesse : l == null ? -1 : l.Share; var endless = share < 0;
            if (isoBar.IsIndeterminate != endless) Endless(isoBar, endless); if (!endless) isoBar.Value = share;
            isoDetail.Text = isoStop == null ? IsoDownload.State(s.Sicher, s.Was.Groesse, 0) : l == null ? " " : l.Detail();
        }
        void DrawIso() { if (!busy && page == "Windows-ISO") Draw(); } // otherwise the page shows it the next time it is opened

        // ---------- Selection ----------
        async Task IsoDownloadStart()
        {
            if (busy || isoStop != null || isoState != null) return;
            List<Edition> l = null; var title = Localization.T("Download Windows 11", "Windows 11 herunterladen");
            using (var halted = new CancellationTokenSource()) if (!await Wait(title, Localization.T("Getting the current versions from Microsoft …", "Die aktuellen Fassungen werden bei Microsoft abgefragt …"), (z, a) => l = fetchCatalog(halted.Token), halted.Cancel)) return;
            var s = await IsoSelection(title, l); if (s != null && !busy) await IsoLoad(s);
        }

        Task<IsoProgress> IsoSelection(string title, List<Edition> l)
        {
            var t = new TaskCompletionSource<IsoProgress>(); Action<IsoProgress> done = w => { Gone(); t.TrySetResult(w); };
            var s = new StackPanel { Tag = 560.0 }; Edition f = null; string folder = isoFolder(), name = null; Button go = null, location = null;
            Func<string, ComboBox> choice = n => { var x = Text(n, "Text", true); x.Margin = new Thickness(0, 0, 0, 5); s.Children.Add(x); var c = new ComboBox { Margin = new Thickness(0, 0, 0, 12) }; AutomationProperties.SetName(c, n); s.Children.Add(c); return c; };
            var languages = choice(Localization.T("Language", "Sprache")); var kinds = choice(Localization.T("Processor", "Prozessor"));
            var cultures = l.GroupBy(x => x.Kultur).Select(g => g.First()).ToList(); foreach (var x in cultures) languages.Items.Add(x.LanguageName);
            var what = Text("", "Text", true); s.Children.Add(what); var space = Text("", "Muted", false, "FsSmall"); s.Children.Add(space);
            var target = Text("", "Muted", false, "FsSmall"); location = Button(Localization.T("Change", "Ändern"), () => { }); AutomationProperties.SetName(location, Localization.T("Change the target", "Ziel ändern")); DockPanel.SetDock(location, Dock.Right);
            var row = new DockPanel { Margin = new Thickness(0, 12, 0, 0) }; row.Children.Add(location); var left2 = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; left2.Children.Add(Text(Localization.T("Save as", "Speichern unter"), "Text", true)); left2.Children.Add(target); row.Children.Add(left2); s.Children.Add(row);
            var error = Text("", "Red", true, "FsSmall"); error.Margin = new Thickness(0, 8, 0, 0); AutomationProperties.SetLiveSetting(error, AutomationLiveSetting.Polite); s.Children.Add(error);
            s.Children.Add(Hint(Localization.T("The file comes directly from Microsoft, the same one the Media Creation Tool uses. WUT checks it and builds the ISO from it, which takes from a few minutes up to an hour depending on the PC. You can keep using WUT and your PC, and stop and continue the download at any time.", "Die Datei kommt direkt von Microsoft, es ist dieselbe wie beim Media Creation Tool. WUT prüft sie und baut daraus die ISO, das dauert je nach PC wenige Minuten bis zu einer Stunde. WUT und deinen PC kannst du dabei weiter benutzen, den Download jederzeit anhalten und fortsetzen.")));
            s.Children.Add(Hint(Localization.T("To use Windows, you need a valid license. By downloading, you accept Microsoft's license terms.", "Um Windows zu benutzen, brauchst du eine gültige Lizenz. Mit dem Herunterladen stimmst du den Lizenzbedingungen von Microsoft zu.")));
            var license = Button(Localization.T("Read the license terms", "Lizenzbedingungen lesen"), () => openPage(IsoDownload.License), "Link"); license.HorizontalAlignment = HorizontalAlignment.Left; license.Margin = new Thickness(0, 4, 0, 0); s.Children.Add(license);
            Func<string> path = () => Path.Combine(folder, name ?? f.IsoName);
            Action show = () =>
            {
                what.Text = f.Name + ", " + Size(f.Groesse); target.Text = path(); string reason = null; long free = -1;
                try
                {
                    if (!Directory.Exists(folder)) reason = Localization.T("This folder doesn't exist.", "Diesen Ordner gibt es nicht.");
                    else { free = WindowsIso.Free(folder); IsoDownload.CheckSpace(folder, IsoDownload.Space(f)); if (File.Exists(path())) reason = Localization.T("There is already a file with this name. Please choose a different one.", "Es gibt schon eine Datei mit diesem Namen. Bitte wähle einen anderen."); }
                }
                catch (Exception x) { reason = x.Message; }
                space.Text = Localization.T("Download: " + Size(f.Groesse) + ". Needed while building: " + Size(IsoDownload.Space(f)) + " in total", "Download: " + Size(f.Groesse) + ". Beim Bauen nötig: insgesamt " + Size(IsoDownload.Space(f))) + (free < 0 ? "." : Localization.T(", free: ", ", frei: ") + Size(free) + ".") + Localization.T(" Only the ISO remains.", " Übrig bleibt nur die ISO.");
                error.Visibility = reason == null ? Visibility.Collapsed : Visibility.Visible; Accessibility.Say(error, reason ?? ""); if (go != null) go.IsEnabled = reason == null;
            };
            // Not every language has to exist for both processor types.
            var kind = WindowsIso.ThisPc; var silent = false; List<Edition> here = null;
            Action take = () => { if (silent || kinds.SelectedIndex < 0) return; f = here[kinds.SelectedIndex]; kind = f.Architektur; show(); };
            Action language = () => { here = l.Where(x => x.Kultur == cultures[languages.SelectedIndex].Kultur).OrderByDescending(x => x.Architektur == "amd64").ToList(); silent = true; kinds.Items.Clear(); foreach (var x in here) kinds.Items.Add(x.Architektur == "arm64" ? "ARM64" : Localization.T("x64 (Intel and AMD)", "x64 (Intel und AMD)")); kinds.SelectedIndex = Math.Max(0, here.FindIndex(x => x.Architektur == kind)); silent = false; take(); };
            var preset = IsoDownload.Preset(cultures.Select(x => x.Kultur)); languages.SelectedIndex = cultures.FindIndex(x => x.Kultur == preset); language(); languages.SelectionChanged += (o, e) => language(); kinds.SelectionChanged += (o, e) => take();
            location.Click += (o, e) =>
            {
                var p = isoDownloadTarget != null ? isoDownloadTarget() : IsoDialog(new SaveFileDialog { FileName = Path.GetFileName(path()), InitialDirectory = folder, OverwritePrompt = false }, Localization.T("Save the Windows ISO", "Windows-ISO speichern")); if (p == null) return;
                if (!p.EndsWith(".iso", StringComparison.OrdinalIgnoreCase)) p += ".iso"; folder = Path.GetDirectoryName(p); name = Path.GetFileName(p) == f.IsoName ? null : Path.GetFileName(p); show();
            };
            go = Button(Localization.T("Download", "Herunterladen"), () => { IsoProgress fresh; try { fresh = IsoDownload.Begin(f, path()); } catch (Exception x) { Log.Write("ISO: " + x); error.Visibility = Visibility.Visible; Accessibility.Say(error, x.Message); return; } done(fresh); }, "Primary");
            Overlay(title, s, Button(Localization.T("Cancel", "Abbrechen"), () => done(null)), go); cancel = () => { var c = new[] { languages, kinds }.FirstOrDefault(x => x.IsDropDownOpen); if (c != null) c.IsDropDownOpen = false; else done(null); }; show();
            return t.Task;
        }

        // ---------- Flow ----------
        // Runs in the background. WUT stays usable meanwhile.
        async Task IsoLoad(IsoProgress s)
        {
            if (isoStop != null) return; isoState = s; isoError = null; isoStatus = null; var halted = isoStop = new CancellationTokenSource(); IsoInfo fresh = null; var done = new TaskCompletionSource<bool>(); isoJob = done.Task; DrawIso();
            try
            {
                Log.Write("ISO: " + s.Was.Datei + ", " + s.Ziel);
                fresh = await Task.Run(() => loadIso(s, m => Dispatcher.BeginInvoke(new Action(() => { if (isoStop == halted) { isoStatus = m; ShowIsoStatus(); } })), halted.Token));
            }
            catch (OperationCanceledException) { }
            catch (Exception x) { Log.Write("ISO: " + x); isoError = x.Message; if (x is UnusableException) isoState = null; }
            isoStop = null; halted.Dispose(); if (fresh != null) { iso = fresh; isoState = null; Log.Write("ISO: " + fresh.FullPath); }
            if (!isoClosing)
            {
                DrawIso();
                if (fresh != null) Notify(Localization.T("The Windows ISO is ready and chosen as the original ISO.", "Die Windows-ISO ist fertig und als Original-ISO gewählt.")); else if (isoError != null) Notify(Localization.T("The Windows download didn't work. The reason is on the “Windows ISO” page.", "Der Windows-Download hat nicht geklappt. Der Grund steht auf der Seite „Windows-ISO“."));
            }
            done.SetResult(true);
        }

        async Task IsoDiscard()
        {
            var s = isoState; if (busy || isoStop != null || s == null) return;
            if (!await Ask(Localization.T("Discard download?", "Download verwerfen?"), Text(Localization.T("What has been downloaded so far (" + Size(s.Sicher) + ") will be deleted.", "Was bisher geladen ist (" + Size(s.Sicher) + "), wird gelöscht.")), Localization.T("Discard", "Verwerfen")) || isoStop != null || isoState != s) return;
            try { s.Discard(); isoState = null; isoError = null; } catch (Exception x) { Log.Write("ISO: " + x); isoError = x.Message; }
            DrawIso();
        }

        // When the window is closed: ask first, then stop properly.
        async Task IsoClose()
        {
            if (isoClosing) return; isoClosing = true;
            try
            {
                if (cancel != null) cancel();
                if (!await Ask(Localization.T("Close WUT?", "WUT schließen?"), Text(Localization.T("The Windows download is still running. It stops now, and you can continue it the next time.", "Der Windows-Download läuft noch. Er wird jetzt angehalten, und du kannst ihn beim nächsten Mal fortsetzen.")), Localization.T("Stop and close", "Anhalten und schließen"), Localization.T("Keep downloading", "Weiter laden"))) return;
                if (isoStop != null) { isoStop.Cancel(); Overlay(Localization.T("Close WUT?", "WUT schließen?"), Text(Localization.T("Stopping the download …", "Der Download wird angehalten …"))); await isoJob; Gone(); }
                var closed = Dispatcher.BeginInvoke(new Action(Close));
            }
            finally { isoClosing = false; }
            DrawIso();
        }
    }
}
