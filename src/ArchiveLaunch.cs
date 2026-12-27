// Detects whether WUT was started straight from a ZIP. The .exe is then in a folder that soon disappears again.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace WinUtilityTools
{
    public static class ArchiveLaunch
    {
        // Names of the folders that appear in the temp folder when a file inside an archive is opened.
        // Explorer: "<GUID>_WUT.zip.a45", formerly "Temp1_WUT.zip". 7-Zip: "7zO4A8B2C1D". WinRAR: "Rar$EXa3040.42090".
        // Explorer often unpacks only the .exe there, without the file that makes WUT portable. So only the folder counts.
        static readonly Regex Pattern = new Regex(@"^([0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}_.+\.[0-9a-z]+\.[0-9a-z]{3}|Temp\d+_.+\.zip|7zO[0-9a-f]+(\.tmp)?|Rar\$EX[a-z]*\d[\d.]*(\.rartemp)?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        // The temp folder of every account, on servers with a number per session below it.
        static readonly Regex Usual = new Regex(@"\\AppData\\Local\\Temp(\\\d+)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // Relocated temp folders of all signed-in accounts: WUT may run under a different one than Explorer.
        internal static Func<IEnumerable<string>> Relocated = () =>
        {
            var l = new List<string> { Path.GetTempPath(), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp") };
            foreach (var sid in Registry.Users.GetSubKeyNames())
                try
                {
                    using (var k = Registry.Users.OpenSubKey(sid + @"\Environment"))
                        if (k != null) l.AddRange(new[] { "TEMP", "TMP" }.Select(n => k.GetValue(n, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string).Where(s => s != null && s.IndexOf("%USERPROFILE%", StringComparison.OrdinalIgnoreCase) < 0));
                }
                catch (System.Security.SecurityException) { }
                catch (UnauthorizedAccessException) { }
                catch (IOException) { }
            return l;
        };

        // The temporary folder that contains "folder" or that it is itself. Otherwise null.
        public static string Folder(string folder)
        {
            List<string> temp = null;
            for (var o = Leftovers.Normal(folder); o != null; o = Path.GetDirectoryName(o))
            {
                var name = Path.GetFileName(o); if (name.Length == 0 || !Pattern.IsMatch(name)) continue;
                var top = Path.GetDirectoryName(o); if (Usual.IsMatch(top)) return o;
                if (temp == null) temp = Relocated().Select(Leftovers.Normal).Where(x => x != null).ToList();
                if (temp.Contains(top, StringComparer.OrdinalIgnoreCase)) return o;
            }
            return null;
        }

        // Data of earlier starts from the ZIP, newest first. Every start gets a new folder, so the ones next to it count too. Only reads.
        public static List<string> Data(string archiv)
        {
            try
            {
                return new DirectoryInfo(Path.GetDirectoryName(archiv)).GetDirectories().Where(d => Pattern.IsMatch(d.Name)).Select(d => new DirectoryInfo(Path.Combine(d.FullName, AppLocation.DataName)))
                    .Where(d => d.Exists).OrderByDescending(d => d.LastWriteTimeUtc).Select(d => d.FullName).Take(3).ToList();
            }
            catch (IOException) { return new List<string>(); }
            catch (UnauthorizedAccessException) { return new List<string>(); }
        }

        public static string Text(List<string> data)
        {
            return Localization.T("You started WUT from inside the ZIP file. Please extract it first:\n\n1. Right-click the ZIP file and choose “Extract All”.\n2. Start WUT from the new folder.\n\nOtherwise your settings and backups would be lost. Nothing on this PC has been changed.",
                "Du hast WUT direkt aus der ZIP-Datei gestartet. Bitte entpacke sie zuerst:\n\n1. Klicke mit der rechten Maustaste auf die ZIP-Datei und wähle „Alle extrahieren“.\n2. Starte WUT aus dem neuen Ordner.\n\nSonst gehen deine Einstellungen und Sicherungen verloren. An diesem PC wurde nichts geändert.")
                + (data.Count == 0 ? "" : Localization.T("\n\nAn earlier start already saved data. Copy this WUT-Data folder next to WUT in the new folder:\n", "\n\nEin früherer Start hat schon Daten gespeichert. Kopiere diesen Ordner WUT-Data im neuen Ordner neben WUT:\n") + string.Join("\n", data));
        }
    }
}
