// Reads the log of a failed installer and names the programs that block it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace WinUtilityTools
{
    // The path comes from the output of another program, and WUT runs with administrator rights. So WUT only reads, and only directly in the folder where WinGet puts its logs.
    public static class InstallerLog
    {
        internal static string Root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); // Tests use a folder of their own.
        internal const string Place = @"Packages\Microsoft.DesktopAppInstaller_8wekyb3d8bbwe\LocalState\DiagOutputDir";
        internal const int Limit = 2 * 1024 * 1024, Most = 8;
        // WinGet translates its sentences, so only the path at the end of the line identifies it.
        static readonly Regex PathLine = new Regex(@"(?:[A-Z]:\\|\\\\)[^\r\n]*\.log\z", RegexOptions.IgnoreCase);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFileW(string path, uint access, int share, IntPtr security, int kind, uint attribute, IntPtr template);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern int GetFinalPathNameByHandleW(SafeFileHandle h, StringBuilder path, int length, int kind);

        // The message for a failed WinGet call, always with the code.
        internal static UserError Explain(RunResult r)
        {
            var lines = r.Text.Split('\n').Select(s => s.Trim()).Where(s => s.Any(char.IsLetter)).ToList();
            var path = lines.Select(s => PathLine.Match(s)).Where(m => m.Success).Select(m => m.Value).LastOrDefault();
            var last = lines.LastOrDefault(s => !PathLine.IsMatch(s)); var code = r.Code.ToString("X8") + ")"; string en = " (code 0x" + code, de = " (Code 0x" + code;
            var found = path == null ? null : Blocking(Read(path), en, de);
            return found ?? new UserError((last ?? "WinGet reported an error.") + en + (path == null ? "" : "\nInstaller log: " + path), (last ?? "WinGet meldet einen Fehler.") + de + (path == null ? "" : "\nInstaller-Log: " + path));
        }

        // null if the file is not a readable log of WinGet. Whatever goes wrong here must not hide the actual message.
        internal static string Read(string path)
        {
            try
            {
                var folder = Path.Combine(Root, Place); var name = path.Substring(path.LastIndexOf('\\') + 1);
                if (!path.Equals(folder + "\\" + name, StringComparison.OrdinalIgnoreCase) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
                using (var root = CreateFileW(@"\\?\" + Root, 0, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero))
                using (var file = CreateFileW(@"\\?\" + path, 0x80000000, 7, IntPtr.Zero, 3, 0, IntPtr.Zero))
                {
                    // The opened file itself is checked. A link anywhere below the root gives it a different final path.
                    var really = root.IsInvalid || file.IsInvalid ? null : Final(root); if (really == null || !string.Equals(Final(file), really + "\\" + Place + "\\" + name, StringComparison.OrdinalIgnoreCase)) return null;
                    using (var s = new FileStream(file, FileAccess.Read))
                    {
                        if (s.Length > Limit) return null;
                        var b = new byte[(int)s.Length]; int n = 0, more; while (n < b.Length && (more = s.Read(b, n, b.Length - n)) > 0) n += more;
                        using (var t = new StreamReader(new MemoryStream(b, 0, n), Encoding.Default, true)) return t.ReadToEnd();
                    }
                }
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (ArgumentException) { return null; }
            catch (NotSupportedException) { return null; }
        }
        static string Final(SafeFileHandle h) { var b = new StringBuilder(32768); var n = GetFinalPathNameByHandleW(h, b, b.Capacity, 0); return n == 0 || n >= b.Capacity ? null : b.ToString().TrimEnd('\\'); }

        const string Stamp = @"^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d\.\d{3}   ";
        static readonly Regex GitName = new Regex(@"^\s+(\S.*) \(PID \d+\)$"), InnoName = new Regex(Stamp + "RestartManager found an application using one of our files: (.+)$"), GitList = new Regex(@"^\s+The following process\S+ use Git for Windows:$"), InnoStuck = new Regex(Stamp + @"Some applications could not be shut down\.$");

        // The message with the code in both languages, or null. Only messages known from source code are used:
        // Git for Windows, installer/install.iss, and Inno Setup, Setup.WizardForm.pas and Setup.Install.HelperFunc.pas. Neither is translated.
        static UserError Blocking(string log, string en, string de)
        {
            if (log == null) return null;
            var lines = log.Split('\n').Select(s => s.TrimEnd()).ToArray();
            // After a retry the list is there again. The last one counts.
            var start = Array.FindLastIndex(lines, s => GitList.IsMatch(s));
            if (start >= 0)
            {
                var git = Names(lines.Skip(start + 1).SkipWhile(s => s.Length == 0).Select(s => GitName.Match(s)).TakeWhile(m => m.Success));
                if (git != null) return new UserError("Git is being used by: " + git + ". Close these programs and try again." + en, "Git wird gerade benutzt von: " + git + ". Schließ diese Programme und versuch es noch einmal." + de);
            }
            // Inno Setup also lists programs that it can close afterwards. They only block if that failed.
            var stuck = Array.FindLastIndex(lines, s => InnoStuck.IsMatch(s));
            var inno = stuck < 0 ? null : Names(lines.Take(stuck).Select(s => InnoName.Match(s)).Where(m => m.Success));
            return inno == null ? null : new UserError("These programs are using files that need to be replaced: " + inno + ". Close these programs and try again." + en, "Diese Programme benutzen Dateien, die ersetzt werden müssen: " + inno + ". Schließ diese Programme und versuch es noch einmal." + de);
        }
        // Without duplicates, control characters and characters that reverse the direction of the text.
        static string Names(IEnumerable<Match> matches)
        {
            var l = matches.Select(m => Regex.Replace(m.Groups[1].Value, @"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]", "").Trim()).Where(n => n.Length > 0).Select(n => n.Length > 60 ? n.Substring(0, 60) + "…" : n)
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
            return l.Count == 0 ? null : string.Join(", ", l.Take(Most)) + (l.Count > Most ? ", … (+" + (l.Count - Most) + ")" : "");
        }
    }
}
