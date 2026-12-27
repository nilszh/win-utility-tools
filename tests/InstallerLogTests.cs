// Tests for the message after a failed installer. WinGet and all logs are simulated, nothing is ever installed.
using System;
using System.IO;
using System.Linq;
using System.Text;

namespace WinUtilityTools
{
    public static partial class Tests
    {
        const string InnoStamp = "2026-12-27 05:13:45.239   ", InnoIndent = "                          ";
        static string GitLog(params string[] names)
        {
            return InnoStamp + "Setup version: Inno Setup\r\n" + InnoStamp + "Defaulting to Cancel for suppressed message box (Retry/Cancel):\r\n" + InnoIndent + "The following process(es) use Git for Windows:\r\n" + InnoIndent + "\r\n"
                + string.Concat(names.Select((n, i) => InnoIndent + n + " (PID " + (100 + i) + ")\r\n")) + InnoIndent + "\r\n" + InnoIndent + "Please terminate those processes and retry.\r\n" + InnoIndent + "Alternatively, cancel to abandon setup altogether.\r\n" + InnoStamp + "Failed to proceed to next wizard page; aborting.\r\n";
        }
        static string InnoLog(bool stuck, params string[] names)
        {
            return string.Concat(names.Select(n => InnoStamp + "RestartManager found an application using one of our files: " + n + "\r\n")) + InnoStamp + "Shutting down applications using our files.\r\n" + (stuck ? InnoStamp + "Some applications could not be shut down.\r\n" : "") + InnoStamp + "Log closed.\r\n";
        }

        static void InstallerLogs()
        {
            var root = InstallerLog.Root; var exe = Winget.Exe; var o = NewFolder(); var utf8 = new UTF8Encoding(true);
            try
            {
                InstallerLog.Root = o; var folder = Path.Combine(o, InstallerLog.Place); Directory.CreateDirectory(folder); var log = Path.Combine(folder, "Git.Git.2.56.1.2-26-12-27-05-13-43.log");
                var u = new AppUpdate { Id = "Git.Git", Name = "Git", Old = "1", New = "2" }; const int failed = unchecked((int)0x8A150006);
                Func<string, string, string> english = (p, c) => "Starting package install...\r\nInstaller failed with exit code: " + c + "\r\nInstaller log is available at: " + p + "\r\n", german = (p, c) => "Paketinstallation wird gestartet...\r\nInstallation fehlgeschlagen mit Exitcode: " + c + "\r\nDas Installationsprotokoll ist verfügbar unter: " + p + "\r\n";
                Func<string, string> message = text => { try { Winget.Update(u, null, (a, q, l) => new RunResult { Code = failed, Text = text }, () => null); return "ok"; } catch (InvalidOperationException x) { return x.Message; } };
                string code = T("(code 0x8A150006)", "(Code 0x8A150006)"), close = T(" Close these programs and try again. ", " Schließ diese Programme und versuch es noch einmal. ") + code, uses = T("Git is being used by: ", "Git wird gerade benutzt von: ");
                Func<string, string> plain = p => "Installer failed with exit code: 1 " + code + T("\nInstaller log: ", "\nInstaller-Log: ") + p; Action<string, string> stays = (p, what) => { var m = message(english(p, "1")); Is(m == plain(p), what + ": " + m); };

                // Git, in both languages of WinGet.
                var git = uses + "bash.exe, sed.exe, tail.exe." + close; File.WriteAllText(log, GitLog("bash.exe", "bash.exe", "tail.exe", "sed.exe", "Bash.exe"), utf8);
                foreach (var w in new[] { english, german }) { var m = message(w(log, "1")); Is(m == git, "Git: programs named once, without PID: " + m); }
                Winget.Exe = Path.Combine(o, "winget.cmd"); File.WriteAllText(Path.Combine(o, "text.txt"), german(log, "1"), new UTF8Encoding(false)); File.WriteAllText(Winget.Exe, "@type \"%~dp0text.txt\"\r\n@exit /b " + failed + "\r\n", Encoding.ASCII);
                string through = "ok"; try { Winget.Install("Git.Git", null); } catch (InvalidOperationException x) { through = x.Message; } Is(through == git, "the same when installing: " + through);
                var change = Localization.German; try { Localization.German = false; var e = InstallerLog.Explain(new RunResult { Code = failed, Text = english(log, "1") }); Localization.German = true; Is(e.Message.StartsWith("Git wird gerade"), "message follows the language"); } finally { Localization.German = change; }
                foreach (var enc in new[] { new UnicodeEncoding(false, true), Encoding.Default }) { File.WriteAllText(log, GitLog("Müller.exe"), enc); Is(message(english(log, "1")) == uses + "Müller.exe." + close, "encoding " + enc.WebName); }
                File.WriteAllText(log, GitLog("old.exe") + GitLog("new.exe").Replace("\r\n", "\n"), utf8); Is(message(english(log, "1")) == uses + "new.exe." + close, "the last list counts");
                using (new FileStream(log, FileMode.Open, FileAccess.Write, FileShare.ReadWrite)) Is(message(english(log, "1")) == uses + "new.exe." + close, "readable while the installer still has it open");
                File.WriteAllText(log, GitLog("a\u202Eb\u0007.exe", new string('x', 90)), utf8); Is(message(english(log, "1")) == uses + "ab.exe, " + new string('x', 60) + "…." + close, "no control characters, limited length");
                File.WriteAllText(log, GitLog(Enumerable.Range(10, 11).Select(i => "p" + i).ToArray()), utf8); Is(message(english(log, "1")).Contains("p17, … (+3)."), "limited number");

                // Other Inno Setup installers.
                File.WriteAllText(log, InnoLog(true, "Probe Player", "Probe Editor", "Probe Player"), utf8); var inno = message(english(log, "5")); Is(inno == T("These programs are using files that need to be replaced: ", "Diese Programme benutzen Dateien, die ersetzt werden müssen: ") + "Probe Editor, Probe Player." + close, "Inno Setup: " + inno);
                File.WriteAllText(log, InnoLog(false, "Probe Player"), utf8); stays(log, "closed programs block nothing");
                File.WriteAllText(log, InnoStamp + "Some applications could not be shut down.\r\n", utf8); stays(log, "no names");

                // Nothing usable in the log: WinGet's own sentence, then the path.
                File.WriteAllText(log, ""); stays(log, "empty log"); File.WriteAllText(log, InnoStamp + "Log closed.\r\n"); stays(log, "nothing known in the log"); File.Delete(log); stays(log, "missing log"); Directory.CreateDirectory(log); stays(log, "folder instead of a log"); Directory.Delete(log);
                File.WriteAllText(log, GitLog("bash.exe").PadRight(InstallerLog.Limit + 1), Encoding.ASCII); stays(log, "log too large"); File.WriteAllText(log, GitLog("bash.exe").PadRight(InstallerLog.Limit), Encoding.ASCII); Is(message(english(log, "1")).StartsWith(uses), "log just small enough");
                using (new FileStream(log, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) stays(log, "locked log");
                var de = message(german(Path.Combine(folder, "none.log"), "1")); Is(de.StartsWith("Installation fehlgeschlagen mit Exitcode: 1 " + code + "\n"), "sentence of a German WinGet: " + de);

                // Foreign places are never read, although the matching log is there.
                var outside = Path.Combine(o, "outside"); Directory.CreateDirectory(outside); foreach (var f in new[] { Path.Combine(outside, "a.log"), Path.Combine(o, "a.log") }) File.WriteAllText(f, GitLog("bash.exe"), utf8);
                Directory.CreateDirectory(Path.Combine(folder, "sub")); File.WriteAllText(Path.Combine(folder, @"sub\a.log"), GitLog("bash.exe"), utf8);
                foreach (var p in new[] { Path.Combine(outside, "a.log"), folder + @"\..\..\..\..\a.log", folder + @"\sub\a.log", folder + "\\" + Path.GetFileName(log) + ":x.log", @"\\localhost\share\a.log", @"\\?\" + log, @"\\.\" + log }) { Is(InstallerLog.Read(p) == null, "not read: " + p); stays(p, "foreign path"); }
                Is(InstallerLog.Read(log) != null, "the real place is read"); Directory.Delete(folder, true); Junction(folder, outside); Is(File.Exists(Path.Combine(folder, "a.log")), "junction leads to the log"); stays(Path.Combine(folder, "a.log"), "junction"); Directory.Delete(folder);

                // Without a path everything stays as it was.
                Is(message("No package found.\r\n") == "No package found. " + code, "no log path"); Is(message("") == T("WinGet reported an error. ", "WinGet meldet einen Fehler. ") + code, "no text at all");
            }
            finally { InstallerLog.Root = root; Winget.Exe = exe; Directory.Delete(o, true); }
        }
    }
}
