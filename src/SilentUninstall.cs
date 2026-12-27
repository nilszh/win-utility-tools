// Programs that can remove themselves without a window but do not say so in their uninstall entry.
// WinGet uses "QuietUninstallString" by itself (UninstallFlow.cpp). This list is only for programs that have none, and nothing in it is guessed.
using System;
using System.IO;
using System.Linq;

namespace WinUtilityTools
{
    public static class SilentUninstall
    {
        class Known { public string Arp, Name, Folder, File, Usual, Silent; }
        // AirDeck: src/Program.cs and src/Uninstall.cs of the project. "--silent" asks nothing and keeps the settings.
        static readonly Known[] List = { new Known { Arp = @"ARP\User\X64\AirDeck", Name = "AirDeck", Folder = @"Programs\AirDeck", File = "AirDeck.exe", Usual = "--uninstall", Silent = "--uninstall --silent" } };

        // Tests put something else in here.
        internal static Func<string> local = () => LeftoverLocations.FullPath(Environment.SpecialFolder.LocalApplicationData);
        internal static Func<string, ArpEntry> entry = arp => InstalledApps.All().FirstOrDefault(e => e.Arp.Equals(arp, StringComparison.OrdinalIgnoreCase));

        // Every program of the user can change the entry. So it only confirms what WUT knows anyway: the place and the command have to match exactly. null means: remove it through WinGet as always.
        internal static string[] Command(string arp)
        {
            var k = List.FirstOrDefault(x => x.Arp.Equals(arp, StringComparison.OrdinalIgnoreCase)); if (k == null) return null;
            var e = entry(arp); if (e == null || e.Name != k.Name || e.Msi) return null;
            var folder = Path.Combine(local(), k.Folder); var exe = Path.Combine(folder, k.File);
            // The path goes through the command prompt.
            if (exe.IndexOfAny("%^!&\"".ToCharArray()) >= 0 || !exe.Equals(Leftovers.Normal(exe), StringComparison.OrdinalIgnoreCase)) return null;
            if (!folder.Equals(e.Location, StringComparison.OrdinalIgnoreCase) || !("\"" + exe + "\" " + k.Usual).Equals(e.Gone, StringComparison.OrdinalIgnoreCase)) return null;
            return File.Exists(exe) && !Leftovers.HasLink(exe) ? new[] { exe, k.Silent } : null;
        }

        // Never with administrator rights: the file belongs to the user. null if nothing was started.
        internal static RunResult Run(string arp, Action<string> row)
        {
            var c = Command(arp); if (c == null || Winget.otherAccount()) return null;
            try
            {
                Log.Write("Start: " + Path.GetFileName(c[0]) + " " + c[1]); var e = Winget.unelevated(c[0], c[1], row, 10);
                if (e.Reason == null) { Log.Write(Localization.T("End: code ", "Ende: Code ") + e.Code); return new RunResult { Code = e.Code, Text = e.Text, Unelevated = true }; }
                Log.Write("Not started: " + e.Reason);
            }
            catch (System.ComponentModel.Win32Exception x) { Log.Write("Not started: " + x.Message); }
            return null;
        }
    }
}
