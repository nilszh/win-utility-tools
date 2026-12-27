// The "Windows ISO" page. What happens to the files is in Iso.cs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;

namespace WinUtilityTools
{
    public partial class MainWindow
    {
        internal IsoInfo iso; bool isoApps = true, isoDrivers;
        // Windows setup. The name only applies while WUT is running. It is not in any setting, log or exported selection.
        bool isoAccount, isoOffline, isoPrivacy, isoPlainText, isoHardware; string isoName = "";
        // Tests put fixed files in here.
        internal Func<string> isoSource = null, isoTarget = null;

        static string IsoAppsName { get { return Localization.T("Install programs", "Programme installieren"); } }

        void PageIso()
        {
            Header(Page("Windows-ISO"), Localization.T("Create your own Windows 11 installation medium. Your original ISO is not changed.", "Erstelle ein eigenes Installationsmedium für Windows 11. Deine Original-ISO wird dabei nicht verändert."));
            ReadIsoState(); var i = Section(content, Localization.T("1. Original ISO", "1. Original-ISO"));
            var choose = Button(iso == null ? Localization.T("Choose file", "Datei wählen") : Localization.T("Choose another", "Andere wählen"), () => { var y = IsoChoose(); }, iso == null && isoState == null && isoError == null ? "Primary" : null);
            var doLoad = isoState != null || isoStop != null ? null : Button(Localization.T("Download", "Herunterladen"), () => { var y = IsoDownloadStart(); }); if (doLoad != null) AutomationProperties.SetName(doLoad, Localization.T("Download Windows 11", "Windows 11 herunterladen"));
            i.Children.Add(Card(Row(null, iso == null ? Localization.T("No file chosen", "Keine Datei gewählt") : Path.GetFileName(iso.FullPath), iso == null ? Localization.T("Choose an ISO you already have, or let WUT download Windows 11 from Microsoft for free.", "Wähle eine ISO, die du schon hast, oder lass WUT Windows 11 kostenlos bei Microsoft laden.") : Size(iso.Size) + ", " + IsoEditions(iso), 0, doLoad, choose)));
            DrawIsoDownload(i);
            i.Children.Add(Card(Row(null, Localization.T("Get it yourself", "Selbst laden"), Localization.T("Microsoft also offers the finished ISO on its website.", "Microsoft bietet die fertige ISO auch auf seiner Webseite an."), 0, Button(Localization.T("Microsoft website", "Webseite von Microsoft"), () => openPage(WindowsIso.Page)))));
            if (iso == null) return;

            i = Section(content, Localization.T("2. Customize", "2. Anpassen")); Button go = null;
            Action check = () => go.IsEnabled = (isoApps || isoDrivers || forIso.K.Count > 0 || isoAccount || isoOffline || isoPrivacy || isoPlainText || isoHardware) && (!isoAccount || WindowsIso.AccountError(isoName) == null);
            Action<string, string, int, bool, Action<bool>> addWith = (name, text, risk, on, set) =>
            {
                var z = Row(null, name, text, risk); var c = new CheckBox { Content = z, IsChecked = on, Style = (Style)FindResource("RowCheck") };
                AutomationProperties.SetName(c, name); AutomationProperties.SetHelpText(c, (risk > 0 ? RiskText(risk) + ". " : "") + text); c.Click += (o, e) => { set(c.IsChecked == true); check(); }; i.Children.Add(c);
            };
            Action<string, string, bool, Action<bool>> add = (name, text, on, set) => addWith(name, text, 0, on, set);
            add(Localization.T("Leave out preinstalled apps", "Vorinstallierte Apps weglassen"), Localization.T("All apps from the “Windows apps” page", "Alle Apps aus dem Bereich „Windows-Apps“"), isoApps, w => isoApps = w);
            add(Localization.T("Include the drivers of this PC", "Treiber dieses PCs übernehmen"), Localization.T("Useful if you reinstall Windows on the same PC", "Praktisch, wenn du denselben PC neu aufsetzt"), isoDrivers, w => isoDrivers = w);

            var u = Text(Localization.T("Windows setup", "Windows-Einrichtung"), "Text", true); u.Margin = new Thickness(6, 10, 0, 9); AutomationProperties.SetHeadingLevel(u, AutomationHeadingLevel.Level3); i.Children.Add(u);
            FrameworkElement field = null;
            add(IsoAccountName, Localization.T("Windows creates it during setup, with administrator rights. The page for the Microsoft account is skipped.", "Windows legt es bei der Einrichtung an, mit Administratorrechten. Die Seite für das Microsoft-Konto entfällt."), isoAccount, w => { isoAccount = w; field.Visibility = w ? Visibility.Visible : Visibility.Collapsed; });
            i.Children.Add(field = IsoNameBox(() => check())); field.Visibility = isoAccount ? Visibility.Visible : Visibility.Collapsed;
            add(IsoOfflineName, IsoOfflineText + IsoNoAccountText, isoOffline, w => isoOffline = w);
            add(IsoPrivacyName, IsoPrivacyText, isoPrivacy, w => isoPrivacy = w);
            addWith(IsoPlainTextName, IsoPlainTextText, 2, isoPlainText, w => isoPlainText = w);
            addWith(IsoHardwareName, IsoHardwareText, 2, isoHardware, w => isoHardware = w);

            i = Section(content, Localization.T("3. Programs and tweaks", "3. Programme und Tweaks"));
            var what = Text(Localization.T("Choose what the new Windows should bring along. It doesn't matter what is already installed or active here. Tweaks apply right after the installation. Programs are installed at the first sign-in and need the internet.", "Wähle, was das neue Windows mitbringen soll. Was hier schon installiert oder aktiv ist, spielt keine Rolle. Tweaks gelten direkt nach der Installation. Programme kommen bei der ersten Anmeldung und brauchen Internet."), "Muted", false, "FsSmall"); what.Margin = new Thickness(6, 0, 6, 6); i.Children.Add(what);
            var chosen = Text("", "Accent", true); chosen.Margin = new Thickness(6, 0, 6, 6); i.Children.Add(chosen); var state = RevealState(chosen, forIso);
            SelectionList(forIso, () => { state(); check(); });

            i = Section(content, Localization.T("4. Target", "4. Ziel"));
            go = Button(Localization.T("Create ISO", "ISO erstellen"), () => { var y = IsoCreate(); }, "Primary"); check();
            i.Children.Add(Card(Row(null, Localization.T("ISO file", "ISO-Datei"), Localization.T("WUT doesn't write to USB drives. Use a tool of your choice to put the finished ISO on one. That erases the USB drive.", "Einen USB-Stick beschreibt WUT nicht. Bring die fertige ISO mit einem Werkzeug deiner Wahl darauf. Dabei wird der Stick gelöscht."), 0, go), true));
        }

        // ---------- Windows setup ----------
        // The same texts are on the page and in the confirmation.
        static string IsoAccountName { get { return Localization.T("Create a local account", "Lokales Konto anlegen"); } }
        static string IsoOfflineName { get { return Localization.T("Set up without internet", "Ohne Internet einrichten"); } }
        static string IsoOfflineText { get { return Localization.T("The network page can still appear. Choose “I don't have internet” there.", "Die Netzwerkseite kann trotzdem erscheinen. Klicke dort auf „Ich habe kein Internet“."); } }
        static string IsoNoAccountText { get { return Localization.T(" Without a local account from WUT, Windows then asks for a name itself.", " Ohne lokales Konto von WUT fragt Windows danach selbst nach einem Namen."); } }
        static string IsoPrivacyName { get { return Localization.T("Skip privacy questions", "Datenschutzfragen überspringen"); } }
        static string IsoPrivacyText { get { return Localization.T("WUT answers no to location, advertising ID, tailored experiences, speech, typing, and inking data, and optional reports to Microsoft. Windows always sends required diagnostic data.", "WUT antwortet mit Nein: Standort, Werbe-ID, angepasste Angebote, Sprach-, Eingabe- und Freihanddaten, freiwillige Berichte an Microsoft. Erforderliche Diagnosedaten sendet Windows immer."); } }
        static string IsoPlainTextName { get { return Localization.T("Prevent automatic device encryption", "Automatische Geräteverschlüsselung verhindern"); } }
        static string IsoPlainTextText { get { return Localization.T("If the PC is stolen, your data is less protected. You can turn on BitLocker or device encryption yourself later.", "Bei Diebstahl sind deine Daten weniger geschützt. BitLocker oder die Geräteverschlüsselung kannst du später selbst einschalten."); } }
        static string IsoHardwareName { get { return Localization.T("Bypass the hardware check", "Hardwareprüfung umgehen"); } }
        static string IsoHardwareText { get { return Localization.T("Skips TPM, Secure Boot, processor, memory, and storage. Microsoft doesn't support this. Updates, including security updates, may not arrive.", "Überspringt TPM, Secure Boot, Prozessor, Arbeitsspeicher und Speicherplatz. Microsoft unterstützt das nicht. Updates können ausbleiben, auch für die Sicherheit."); } }
        static string IsoPasswordText { get { return Localization.T("WUT doesn't ask for a password, because anyone could read it in the ISO. The first time, Windows signs you in without one. Restart your PC after that, and Windows asks for a new password. Leave the field for the old one empty.", "WUT fragt kein Kennwort ab, denn in der ISO könnte es jeder lesen. Beim ersten Mal meldet dich Windows ohne Kennwort an. Starte den PC danach neu, dann verlangt Windows ein neues. Das Feld für das alte bleibt leer."); } }

        static string IsoAppsText { get { return Localization.T("After the first sign-in, a window opens and installs them one after another. It needs the internet and waits up to 10 minutes for it. If something is missing, you can start it again with the shortcut “WUT finish setup” on the desktop. By installing, you accept the license terms of the programs.", "Nach der ersten Anmeldung öffnet sich ein Fenster und installiert sie nacheinander. Das braucht Internet und wartet bis zu 10 Minuten darauf. Fehlt danach etwas, startest du es mit der Verknüpfung „WUT Einrichtung fortsetzen“ auf dem Desktop noch einmal. Beim Installieren stimmst du den Lizenzbedingungen der Programme zu."); } }

        // Input of the account name with an immediate check. Spaces at the edges are simply dropped, otherwise every first and last name would briefly cause a message.
        FrameworkElement IsoNameBox(Action after)
        {
            var s = new StackPanel(); var name = Localization.T("Account name", "Kontoname"); s.Children.Add(Text(name, "Text", true));
            var t = Field(isoName, name); t.MaxWidth = 340; t.HorizontalAlignment = HorizontalAlignment.Left; t.Width = 340; t.Margin = new Thickness(0, 6, 0, 0); AutomationProperties.SetIsRequiredForForm(t, true);
            var m = Text("", "Red", true, "FsSmall"); m.Margin = new Thickness(0, 6, 0, 0); AutomationProperties.SetLiveSetting(m, AutomationLiveSetting.Polite);
            Action show = () => { var f = WindowsIso.AccountError(isoName); m.Visibility = f == null ? Visibility.Collapsed : Visibility.Visible; Accessibility.Say(m, f ?? ""); AutomationProperties.SetHelpText(t, f ?? ""); };
            t.TextChanged += (o, e) => { isoName = t.Text.Trim(); show(); after(); }; show();
            s.Children.Add(t); s.Children.Add(m); s.Children.Add(Hint(IsoPasswordText)); return Card(s);
        }

        // "Windows 11" stands in front only once.
        internal static string IsoEditions(IsoInfo i) { const string w = "Windows 11 "; return i.Editions.All(e => e.StartsWith(w)) ? w + string.Join(", ", i.Editions.Select(e => e.Substring(w.Length))) : string.Join(", ", i.Editions); }

        string IsoDialog(FileDialog d, string title) { d.Filter = "ISO (*.iso)|*.iso"; d.Title = title; return d.ShowDialog(this) == true ? d.FileName : null; }
        async Task IsoChoose()
        {
            if (busy) return;
            var p = isoSource != null ? isoSource() : IsoDialog(new OpenFileDialog(), Localization.T("Choose the original ISO", "Original-ISO wählen")); if (p == null) return;
            IsoInfo fresh = null; if (await Wait(Localization.T("Original ISO", "Original-ISO"), Localization.T("Checking the ISO …", "Die ISO wird geprüft …"), z => fresh = WindowsIso.Check(p))) { iso = fresh; Draw(); }
        }

        // Everything that is chosen on the page.
        internal IsoOptions IsoSelection()
        {
            var g = Chosen(forIso); var pr = g.Where(p => p.K.StartsWith("p:")).ToList(); var tw = g.Except(pr).Select(p => AllTweaks.First(t => t.id == p.K.Substring(2)));
            var choice = new IsoOptions { Apps = isoApps ? apps.Select(a => a[0]).ToArray() : new string[0], Tweaks = tw.ToArray(), Drivers = isoDrivers, Account = isoAccount ? isoName : null, WithoutInternet = isoOffline, Privacy = isoPrivacy, WithoutEncryption = isoPlainText, WithoutCheck = isoHardware };
            if (pr.Count > 0) choice.Package = Package.Script(pr.Select(p => p.K), current, true); return choice;
        }

        async Task IsoCreate()
        {
            if (busy) return;
            var q = iso; var choice = IsoSelection(); var pr = Chosen(forIso).Where(p => p.K.StartsWith("p:")).ToList(); var tw = choice.Tweaks;
            var target = isoTarget != null ? isoTarget() : IsoDialog(new SaveFileDialog { FileName = Path.GetFileNameWithoutExtension(q.FullPath) + "_WUT.iso", InitialDirectory = Path.GetDirectoryName(q.FullPath), OverwritePrompt = false }, Localization.T("Save the new ISO", "Neue ISO speichern")); if (target == null) return;
            var replace = File.Exists(target); var s = new StackPanel();
            Action<string, string, int, string> add = (name, text, risk, box) =>
            {
                var k = new StackPanel { Orientation = Orientation.Horizontal }; k.Children.Add(Text(name, "Text", true)); if (risk > 0) k.Children.Add(Marker(RiskText(risk), risk));
                s.Children.Add(k); s.Children.Add(Text(text, "Muted", false, "FsSmall")); s.Children.Add(box == null ? new Border { Height = 10 } : Box(box));
            };
            add(replace ? Localization.T("This file will be replaced", "Diese Datei wird ersetzt") : Localization.T("New ISO", "Neue ISO"), target, replace ? 1 : 0, null);
            if (choice.Apps.Length > 0) add(Localization.T("Leave out preinstalled apps", "Vorinstallierte Apps weglassen"), Localization.T("Removed during the installation for all users. You can get them back from the Microsoft Store.", "Werden bei der Installation für alle Benutzer entfernt. Über den Microsoft Store bekommst du sie zurück."), 0, string.Join(", ", apps.Select(AppEntry.AppName)));
            if (choice.Drivers) add(Localization.T("Include the drivers of this PC", "Treiber dieses PCs übernehmen"), Localization.T("Windows Setup loads them already while it starts. Only use this ISO for this PC.", "Windows Setup lädt sie schon beim Start. Nimm diese ISO nur für diesen PC."), 0, null);
            if (choice.Account != null) add(IsoAccountName, Localization.T("An administrator, no Microsoft account needed. ", "Ein Administrator, ein Microsoft-Konto ist nicht nötig. ") + IsoPasswordText + " " + Localization.T("Until then, anyone can use the PC. Passwords on this Windows don't expire.", "Bis dahin kommt jeder an den PC. Kennwörter laufen in diesem Windows nicht ab."), 1, choice.Account);
            if (choice.WithoutInternet) add(IsoOfflineName, IsoOfflineText + (choice.Account == null ? IsoNoAccountText : ""), 0, null);
            if (choice.Privacy) add(IsoPrivacyName, IsoPrivacyText + " " + Localization.T("According to Microsoft, this can also turn off the protection against malicious websites. Check SmartScreen in Windows Security afterwards. Accounts you add later aren't asked either.", "Laut Microsoft kann das auch den Schutz vor schädlichen Webseiten ausschalten. Prüfe danach SmartScreen in der Windows-Sicherheit. Auch später angelegte Konten werden nicht gefragt."), 1, null);
            if (choice.WithoutEncryption) add(IsoPlainTextName, IsoPlainTextText, 2, null);
            if (choice.WithoutCheck) add(IsoHardwareName, IsoHardwareText, 2, null);
            if (pr.Count > 0) add(IsoAppsName, IsoAppsText, 0, string.Join(", ", pr.Select(p => p.Name())));
            foreach (var t in tw) add(t.Name, t.Text, t.risk, null);
            if (choice.Account == null && (choice.Privacy || tw.Any(t => t.command != null || (t.reg ?? new string[0]).Any(r => RegEntry.Read(r).FullPath.StartsWith("HKCU\\"))))) s.Children.Add(Hint(Localization.T("Personal settings apply to the account that signs in first.", "Persönliche Einstellungen gelten für das Konto, das sich zuerst anmeldet.")));
            if (tw.Length + pr.Count > 0) s.Children.Add(Hint(Localization.T("Nothing changes on this PC.", "An diesem PC ändert sich nichts.")));
            s.Children.Add(Hint(Localization.T("This takes a while and needs at least " + Size(q.Size) + " of free space. You choose the drive and the edition yourself in Windows Setup, as usual.", "Das dauert eine Weile und braucht mindestens " + Size(q.Size) + " freien Speicher. Laufwerk und Edition wählst du wie gewohnt selbst im Windows Setup.")));
            if (!await Ask(Localization.T("Create ISO?", "ISO erstellen?"), s, Localization.T("Create ISO", "ISO erstellen")) || busy) return;

            var halted = false; var title = Localization.T("Creating ISO", "ISO wird erstellt"); var percent = -1;
            if (!await Wait(title, Localization.T("Checking the ISO …", "Die ISO wird geprüft …"), (z, a) => WindowsIso.Create(q.FullPath, target, replace, choice, z, w => { var n = (int)(w * 200); if (n != percent) { percent = n; a(w); } }, () => System.Threading.Volatile.Read(ref halted)), () => System.Threading.Volatile.Write(ref halted, true)))
            {
                if (halted) Notify(Localization.T("Cancelled. The unfinished file has been deleted.", "Abgebrochen. Die unfertige Datei ist gelöscht.")); return;
            }
            Log.Write(title + ": " + target);
            var e = new StackPanel(); e.Children.Add(Text(Localization.T("The new ISO is ready.", "Die neue ISO ist fertig."))); e.Children.Add(Box(target + "\n" + Size(new FileInfo(target).Length)));
            if (pr.Count > 0) e.Children.Add(Hint(Localization.T("After the installation, connect the PC to the internet so that your programs can be installed.", "Verbinde den PC nach der Installation mit dem Internet, damit deine Programme installiert werden können.")));
            e.Children.Add(Hint(Localization.T("Try it out before you need it, for example in a virtual machine. Back up your files before you reinstall Windows.", "Probier sie aus, bevor du sie brauchst, zum Beispiel in einer virtuellen Maschine. Sichere deine Dateien, bevor du Windows neu installierst.")));
            if (await Ask(Localization.T("Done", "Fertig"), e, Localization.T("Open folder", "Ordner öffnen"), Localization.T("Close", "Schließen"))) openPage(Path.GetDirectoryName(target));
        }
    }
}
