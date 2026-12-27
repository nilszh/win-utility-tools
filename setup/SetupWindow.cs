// The window of setup and uninstall. Colors and building blocks come from WUT.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;

namespace WinUtilityTools
{
    public class SetupWindow : Window
    {
        readonly SetupArguments details; readonly StackPanel content = new StackPanel(), buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        readonly TextBlock subtitle = MainWindow.Text("", "Muted", false, "FsSmall"); readonly Button language; readonly Region surface = new Region(AutomationControlType.Group) { FocusVisualStyle = null };
        Action page; string folder, doneIn; bool desktop, data, launch = true, stays, running; Exception error;
        internal int Result = ExitCodes.Cancelled;
        internal bool Busy { get { return running; } }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr f, int a, ref int w, int n);

        public static int Show(SetupArguments a)
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            var f = new SetupWindow(a); app.Run(f); return f.Result;
        }

        public SetupWindow(SetupArguments a)
        {
            details = a; Width = Math.Min(640, SystemParameters.WorkArea.Width); Height = Math.Min(520, SystemParameters.WorkArea.Height); ResizeMode = ResizeMode.CanMinimize; WindowStartupLocation = WindowStartupLocation.CenterScreen; UseLayoutRounding = true; TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(Json.Resource("Style.xaml"))); Paint();
            MainWindow.ColorOf(this, BackgroundProperty, "Bg"); MainWindow.ColorOf(this, ForegroundProperty, "Text"); SetResourceReference(FontFamilyProperty, "Font"); SetResourceReference(FontSizeProperty, "Fs");
            folder = a.Folder ?? Installer.Existing ?? Installer.DefaultValue; desktop = Installer.DesktopDefault;

            var header = new DockPanel { Margin = new Thickness(28, 22, 28, 18), LastChildFill = false };
            language = new Button { Style = (Style)FindResource("Link"), VerticalAlignment = VerticalAlignment.Top }; DockPanel.SetDock(language, Dock.Right); language.Click += (o, e) => { Localization.German = !Localization.German; Draw(); }; header.Children.Add(language);
            header.Children.Add(MainWindow.Glyph(44)); var n = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; var name = MainWindow.Text(Project.Name, "Text", true); name.FontSize = 19; n.Children.Add(name); n.Children.Add(subtitle); header.Children.Add(n);
            var bottom = new Border { Child = buttons, Padding = new Thickness(28, 14, 28, 16), BorderThickness = new Thickness(0, 1, 0, 0) }; MainWindow.ColorOf(bottom, Border.BorderBrushProperty, "Border"); MainWindow.ColorOf(bottom, Border.BackgroundProperty, "Surface");
            var d = new DockPanel(); DockPanel.SetDock(header, Dock.Top); DockPanel.SetDock(bottom, Dock.Bottom); d.Children.Add(header); d.Children.Add(bottom);
            surface.Children.Add(content); // holds the focus while there is no button
            var scroller = new ScrollViewer { Content = surface, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, FocusVisualStyle = (Style)FindResource("FocusInner"), Padding = new Thickness(28, 6, 28, 12) }; AutomationProperties.SetName(scroller, "Setup"); scroller.ScrollChanged += (o, e) => scroller.Focusable = scroller.ScrollableHeight > 0; // can then be scrolled with the arrow keys
            d.Children.Add(scroller); Content = d;

            SourceInitialized += (o, e) => TitleBar(); Accessibility.Listen(this, Paint, () => { });
            Loaded += (o, e) => SetFocus();
            Closing += (o, e) => { if (running) e.Cancel = true; }; // do not cancel in the middle of copying
            if (a.Uninstall) { folder = Installer.Target(a.Folder); page = PageRemove; } else page = PageStart;
            Draw();
        }

        // Always dark, unless a contrast theme of Windows demands something else.
        void Paint() { MainWindow.Paint(Resources, "Türkis"); TitleBar(); }
        void TitleBar() { var h = new WindowInteropHelper(this).Handle; int on = Accessibility.Brightness(((SolidColorBrush)Resources["Bg"]).Color) < .18 ? 1 : 0; if (h != IntPtr.Zero) DwmSetWindowAttribute(h, 20, ref on, 4); }

        // The button that had the focus disappears with the page. The focus goes to the most important new button but never to one that removes something.
        void Go(Action s) { page = s; Draw(); SetFocus(); Accessibility.Announcement(this, title); }
        void SetFocus()
        {
            if (!IsLoaded) return; var l = buttons.Children.OfType<Button>().ToList(); buttons.UpdateLayout();
            surface.Focusable = l.Count == 0; if (l.Count == 0) surface.Focus(); else (l.FirstOrDefault(b => b.IsDefault) ?? l[0]).Focus();
        }
        string title = "";
        void Draw()
        {
            Language = XmlLanguage.GetLanguage(Localization.Culture.Name);
            Title = details.Uninstall ? Localization.T("Uninstall " + Project.Name, Project.Name + " deinstallieren") : Project.Name + " Setup";
            subtitle.Text = (details.Uninstall ? Localization.T("Uninstall", "Deinstallieren") : "Setup, Version " + Installer.Version);
            language.Content = Localization.German ? "English" : "Deutsch"; language.Visibility = running ? Visibility.Collapsed : Visibility.Visible;
            content.Children.Clear(); buttons.Children.Clear(); page();
        }

        // ---------- Building blocks ----------
        void Heading(string s) { title = s; AutomationProperties.SetName(surface, s); var t = MainWindow.Text(s, "Text", true); t.FontSize = 22; t.Margin = new Thickness(0, 0, 0, 8); AutomationProperties.SetHeadingLevel(t, AutomationHeadingLevel.Level1); content.Children.Add(t); }
        void Paragraph(string s) { var t = MainWindow.Text(s); t.Margin = new Thickness(0, 0, 0, 12); content.Children.Add(t); }
        void Muted(string s) { content.Children.Add(MainWindow.Hint(s)); }
        Button Button(string s, Action a, string kind = null) { var b = new Button { Content = s, Margin = new Thickness(8, 0, 0, 0) }; if (kind != null) b.Style = (Style)FindResource(kind); b.Click += (o, e) => a(); return b; }
        // The last one is the most important, the Enter key triggers it if it removes nothing. Escape closes.
        void Buttons(Button no, Button yes) { if (no != null) { no.IsCancel = true; buttons.Children.Add(no); } yes.IsDefault = yes.Style != FindResource("PrimaryRemove"); if (no == null) yes.IsCancel = true; buttons.Children.Add(yes); }
        CheckBox CheckBox(string s, bool on, Action<bool> perform, string kind = "RowCheck")
        {
            var c = new CheckBox { Style = (Style)FindResource(kind), IsChecked = on, Content = MainWindow.Text(s) }; AutomationProperties.SetName(c, s);
            c.Click += (o, e) => perform(c.IsChecked == true); content.Children.Add(c); return c;
        }

        // ---------- Install ----------
        void PageStart()
        {
            var present = Installer.Existing; Version old = present == null ? null : SelfUpdate.ReadVersion(Installer.ExistingVersion); var fresh = Installer.Version;
            Heading(present == null ? Localization.T("Install WUT", "WUT installieren") : old == null || old == fresh ? Localization.T("Install WUT again", "WUT neu installieren") : old < fresh ? Localization.T("Update WUT", "WUT aktualisieren") : Localization.T("Go back to an older version", "Zu einer älteren Version wechseln"));
            Paragraph(present == null ? Localization.T("Programs, tweaks, and driver pages for Windows 11 in one window. WUT works with administrator rights, so its folder is protected against changes by others.", "Programme, Tweaks und Treiberseiten für Windows 11 in einem Fenster. WUT arbeitet mit Adminrechten, deshalb wird sein Ordner vor Änderungen durch andere geschützt.")
                : Localization.T("Installed: ", "Installiert: ") + (old == null ? "?" : old.ToString()) + Localization.T(". This setup: ", ". Dieses Setup: ") + fresh + Localization.T(". Your settings, history, and backups are kept.", ". Einstellungen, Verlauf und Sicherungen bleiben erhalten."));
            var l = MainWindow.Text(Localization.T("Folder", "Ordner"), "Text", true); l.Margin = new Thickness(0, 4, 0, 6); content.Children.Add(l);
            var field = MainWindow.Field(folder, Localization.T("Folder", "Ordner")); field.IsEnabled = present == null; field.TextChanged += (o, e) => folder = field.Text;
            var z = new DockPanel { Margin = new Thickness(0, 0, 0, 14) }; if (present == null) { var w = Button(Localization.T("Browse …", "Durchsuchen …"), () => Choose(field)); DockPanel.SetDock(w, Dock.Right); z.Children.Add(w); } z.Children.Add(field); content.Children.Add(z);
            CheckBox(Localization.T("Create a desktop icon", "Symbol auf dem Desktop anlegen"), desktop, w => desktop = w);
            var standalone = Installer.Singles; if (present == null && standalone != null) Muted(Localization.T("There is also a WUT that you started through PowerShell, in " + standalone + ". It stays there, and both use the same settings.", "Es gibt schon eine WUT, die du über PowerShell gestartet hast, in " + standalone + ". Sie bleibt dort, und beide benutzen dieselben Einstellungen."));
            Buttons(Button(Localization.T("Cancel", "Abbrechen"), Close), Button(present == null ? Localization.T("Install", "Installieren") : old != null && old < fresh ? Localization.T("Update", "Aktualisieren") : Localization.T("Replace", "Ersetzen"), () => { var x = Work(PageStart, m => doneIn = Installer.Install(folder, desktop, m), PageDone); }, "Primary"));
        }
        void Choose(TextBox field)
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = Localization.T("Where should WUT be installed? A folder for it is created there.", "Wo soll WUT installiert werden? Dort entsteht ein eigener Ordner."), SelectedPath = Directory.Exists(folder) ? folder : Path.GetDirectoryName(Installer.DefaultValue) })
                if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) field.Text = Inside(d.SelectedPath);
        }
        // Whoever chooses an existing folder usually means the place for it.
        internal static string Inside(string chosen) { return Path.GetFileName(chosen).Equals(Project.Name, StringComparison.OrdinalIgnoreCase) ? chosen : Path.Combine(chosen, Project.Name); }

        void PageDone()
        {
            Heading(Localization.T("WUT is installed", "WUT ist installiert")); Paragraph(Localization.T("You can find it in the Start menu. New versions are offered in WUT itself, so you don't need this setup again.", "Du findest es im Startmenü. Neue Versionen bietet WUT selbst an, dieses Setup brauchst du dafür nicht mehr."));
            CheckBox(Localization.T("Start WUT now", "WUT jetzt starten"), launch, w => launch = w);
            Muted(Localization.T("To remove WUT, open “Installed apps” in Windows Settings.", "Entfernen kannst du WUT in Windows unter „Installierte Apps“."));
            Buttons(null, Button(Localization.T("Finish", "Fertig"), () => { if (launch) Start(Path.Combine(doneIn, Installation.ExeName)); Close(); }, "Primary"));
        }
        // The setup already has admin rights, so Windows does not ask again here.
        internal Action<string> Start = exe => { using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) })) { } };

        // ---------- Uninstall ----------
        void PageRemove()
        {
            Heading(Localization.T("Uninstall WUT?", "WUT deinstallieren?")); Paragraph(Localization.T("WUT is removed from this folder, along with its shortcuts:", "WUT wird mit seinen Verknüpfungen aus diesem Ordner entfernt:"));
            var k = (FrameworkElement)MainWindow.Box(folder); k.Margin = new Thickness(0, 0, 0, 14); content.Children.Add(k); Paragraph(Localization.T("Changes you made to Windows with WUT stay as they are.", "Was du mit WUT an Windows geändert hast, bleibt so."));
            var c = CheckBox(Localization.T("Also delete settings, logs, and backups", "Auch Einstellungen, Protokolle und Sicherungen löschen"), data, w => data = w); c.Tag = "gone";
            Muted(Localization.T("Without the backups, you can no longer undo tweaks or bring back deleted startup entries. This also applies to a WUT that you use as a single file.", "Ohne die Sicherungen kannst du Tweaks nicht mehr rückgängig machen und gelöschte Autostart-Einträge nicht zurückholen. Das gilt auch für eine WUT, die du als einzelne Datei benutzt."));
            Buttons(Button(Localization.T("Cancel", "Abbrechen"), Close), Button(Localization.T("Uninstall", "Deinstallieren"), () => { var x = Work(PageRemove, m => stays = Installer.Remove(folder, data, m), PageRemoveDone); }, "PrimaryRemove"));
        }
        void PageRemoveDone()
        {
            Heading(Localization.T("WUT is uninstalled", "WUT ist deinstalliert")); Paragraph(data ? Localization.T("Settings, logs, and backups are deleted too.", "Einstellungen, Protokolle und Sicherungen sind auch gelöscht.") : Localization.T("Your settings, logs, and backups are still there. WUT uses them again if you install it later.", "Einstellungen, Protokolle und Sicherungen sind noch da. WUT benutzt sie wieder, falls du es später installierst."));
            if (stays) Muted(Localization.T("The folder contains files that are not part of WUT, so it was kept: ", "In dem Ordner liegen Dateien, die nicht zu WUT gehören. Er ist deshalb noch da: ") + folder);
            Buttons(null, Button(Localization.T("Close", "Schließen"), Close, "Primary"));
        }

        // ---------- Flow ----------
        internal string State = "";
        async Task Work(Action back, Action<Action<string>> perform, Action after)
        {
            if (running) return;
            running = true; TextBlock text = null; State = Localization.T("One moment …", "Einen Moment …");
            Go(() =>
            {
                Heading(details.Uninstall ? Localization.T("Uninstalling WUT", "WUT wird deinstalliert") : Localization.T("Installing WUT", "WUT wird installiert")); var b = new ProgressBar { Margin = new Thickness(0, 10, 0, 12) }; AutomationProperties.SetName(b, title); MainWindow.Endless(b, true); content.Children.Add(b);
                text = MainWindow.Text(State); AutomationProperties.SetLiveSetting(text, AutomationLiveSetting.Polite); content.Children.Add(text);
            });
            error = null;
            try { await Task.Run(() => perform(s => Dispatcher.BeginInvoke(new Action(() => { State = s; Accessibility.Say(text, s); })))); }
            catch (Exception x) { error = x; }
            running = false;
            if (error == null) { Result = ExitCodes.Good; if (!details.Uninstall) Installer.RememberLanguage(); Go(after); return; }
            Log.Write("Setup: " + error); Result = error is ExitCodeException ? ((ExitCodeException)error).Value : ExitCodes.Error;
            Go(() =>
            {
                Heading(Result == ExitCodes.Running ? Localization.T("Please close WUT first", "Bitte schließe zuerst WUT") : Localization.T("That didn't work", "Das hat nicht geklappt"));
                if (error is ExitCodeException) Paragraph(error.Message); else { Paragraph(details.Uninstall ? Localization.T("WUT could not be removed completely. You can try again.", "WUT ließ sich nicht ganz entfernen. Du kannst es noch einmal versuchen.") : Localization.T("Nothing was changed, everything is as it was before.", "Es wurde nichts geändert, alles ist wie vorher.")); content.Children.Add(MainWindow.Box(error.Message)); }
                Buttons(Button(Localization.T("Close", "Schließen"), Close), Result == ExitCodes.Running ? Button(Localization.T("Try again", "Erneut versuchen"), () => { var y = Work(back, perform, after); }, "Primary") : Button(Localization.T("Back", "Zurück"), () => Go(back), "Primary"));
            });
        }
    }
}
