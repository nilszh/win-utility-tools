using System;
using System.Windows;

namespace WinUtilityTools
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            var afterUpdate = Array.IndexOf(args, SelfUpdate.Switches) >= 0;
            AppLocation.Determine();
            // Before everything else, even before Locked(): WUT-Data would already be created there. Localization.Read only reads.
            var archiv = ArchiveLaunch.Folder(AppLocation.Folder);
            if (archiv != null) { Localization.Read(); MessageBox.Show(ArchiveLaunch.Text(ArchiveLaunch.Data(archiv)), Project.Name, MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            if (AppLocation.Kind == RunMode.Portable) { var reason = AppLocation.Locked(); if (reason != null) { Localization.Read(); MessageBox.Show(AppLocation.LockedText(reason), Project.Name, MessageBoxButton.OK, MessageBoxImage.Warning); return; } }
            Localization.Read(); // Already for the message below. Only read here, otherwise the migration would be skipped.
            // After an update wait a moment until the old version has ended.
            using (var gate = InstanceLock.Take(InstanceLock.Names, afterUpdate ? 20000 : 0))
            {
                if (afterUpdate) System.Threading.Tasks.Task.Run(new Action(SelfUpdate.CleanUp));
                if (gate == null) { MessageBox.Show(Project.Name + Localization.T(" is already running.", " läuft schon."), Project.Name); return; }
                // Only here, not in the window: tests open the window and must not migrate anything.
                // The portable kind takes nothing over from the PC.
                if (AppLocation.Kind != RunMode.Portable)
                {
                    MainWindow.Settings = Migration.Location(MainWindow.Settings, @"HKCU\Software\" + Project.FormerName);
                    BackupStore.BaseDir = Migration.Location(BackupStore.BaseDir, @"HKLM\SOFTWARE\" + Project.FormerName);
                }
                Installation.Note(SelfUpdate.CurrentVersion);
                Localization.Read();
                var app = new Application();
                app.DispatcherUnhandledException += (o, e) =>
                {
                    Log.Write(Localization.T("Unexpected error: ", "Unerwarteter Fehler: ") + e.Exception);
                    MessageBox.Show(Localization.T("An unexpected error occurred:\n\n", "Es ist ein unerwarteter Fehler aufgetreten:\n\n") + e.Exception.Message + Localization.T("\n\nSee the log for details:\n", "\n\nDetails stehen im Protokoll unter\n") + Log.Folder, Project.Name, MessageBoxButton.OK, MessageBoxImage.Error);
                    e.Handled = true;
                };
                app.Run(new MainWindow());
            }
        }
    }
}
