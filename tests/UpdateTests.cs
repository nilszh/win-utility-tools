// Tests for the results on the "Program updates" page. WinGet is a dummy, nothing is ever updated and no window is shown.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Controls;

namespace WinUtilityTools
{
    public static partial class Tests
    {
        // Like the real WinGet: "upgrade" without an identifier shows the table, with one it updates. After that, the file "<id>.after" becomes the new table.
        class UpdatePc : IDisposable
        {
            public readonly string O = NewFolder(); readonly string exe = Winget.Exe; readonly Action<int> pause = Winget.pause; public readonly List<int> Pauses = new List<int>();
            readonly Func<string, string, Action<string>, Func<bool>, Action<System.Diagnostics.Process>, RunResult> start = Winget.start;
            public string[] Calls { get { var d = Path.Combine(O, "calls.txt"); return File.Exists(d) ? File.ReadAllLines(d).Select(x => x.Trim()).ToArray() : new string[0]; } }
            public string[] Updated { get { return Calls.Where(x => x.Contains("--id")).Select(x => x.Split(' ')[3]).ToArray(); } }
            public UpdatePc()
            {
                Winget.Exe = Path.Combine(O, "winget.cmd"); Winget.pause = Pauses.Add; Offer("table.txt");
                File.WriteAllText(Winget.Exe, "@echo off\r\necho %*>>\"%~dp0calls.txt\"\r\nif \"%3\"==\"--id\" goto one\r\ntype \"%~dp0table.txt\"\r\nexit /b 0\r\n:one\r\nset C=0\r\nif exist \"%~dp0%4.code\" set /p C=<\"%~dp0%4.code\"\r\nif exist \"%~dp0%4.after\" copy /y \"%~dp0%4.after\" \"%~dp0table.txt\" >nul\r\nexit /b %C%\r\n", Encoding.ASCII);
            }
            // Rows: id, installed, offered. The name is the identifier with spaces.
            public void Offer(string file, params string[][] rows) { File.WriteAllText(Path.Combine(O, file), "Name                ID                  Version             Available\r\n" + new string('-', 70) + "\r\n" + string.Concat(rows.Select(r => r[0].Replace('.', ' ').PadRight(20) + r[0].PadRight(20) + r[1].PadRight(20) + r[2] + "\r\n")), Encoding.ASCII); }
            public void Code(string id, int code) { File.WriteAllText(Path.Combine(O, id + ".code"), code.ToString()); }
            public void Dispose() { Winget.Exe = exe; Winget.pause = pause; Winget.start = start; Directory.Delete(O, true); }
        }
        static string[] Offered(string id, string old, string fresh) { return new[] { id, old, fresh }; }
        static AppUpdate Upd(string id, string old, string fresh) { return new AppUpdate { Id = id, Name = id.Replace('.', ' '), Old = old, New = fresh }; }

        static void UpdateResults()
        {
            SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext()); var de = Localization.German; ValueStore.Write(MainWindow.Settings, "Sprache", de ? "de" : "en");
            try { UpdateOutcomes(); StartRetries(); UpdateMemory(); UpdateRun(); UpdatePage(); } finally { Localization.German = de; }
        }

        const int NoUpdateCode = unchecked((int)0x8A15002B);
        static string Outcome(AppUpdate u) { try { return TriedUpdates.Update(u, z => { }) ?? "ok"; } catch (NoUpdateException x) { return "none: " + x.Message; } catch (InvalidOperationException x) { return "error: " + x.Message; } }

        static void UpdateOutcomes()
        {
            var nothing = T("has no matching update for the installed program. Nothing was changed.", "hat aber kein passendes Update für das installierte Programm. Es wurde nichts geändert.");
            using (var pc = new UpdatePc())
            {
                pc.Code("Probe.None", NoUpdateCode); pc.Offer("table.txt", Offered("Probe.None", "1.0", "2.0")); var r = Outcome(Upd("Probe.None", "1.0", "2.0"));
                Is(r.StartsWith("none: ") && r.Contains("2.0") && r.Contains(nothing), "no applicable update is no success: " + r); Is(TriedUpdates.Read(Upd("Probe.None", "1.0", "2.0")) == TriedUpdates.None, "no matching update: remembered");
                r = "ok"; try { Winget.Install("Probe.None", z => { }); } catch (InvalidOperationException x) { r = x.Message; } Is(r == "ok", "already up to date stays a success when installing: " + r);

                pc.Offer("table.txt", Offered("Probe.Good", "1.0", "2.0"), Offered("Probe.Other", "1.0", "1.1")); pc.Offer("Probe.Good.after", Offered("Probe.Other", "1.0", "1.1")); r = Outcome(Upd("Probe.Good", "1.0", "2.0"));
                Is(r == "ok" && TriedUpdates.Read(Upd("Probe.Good", "1.0", "2.0")) == null, "no longer offered: updated: " + r);

                pc.Offer("table.txt", Offered("Probe.Number", "6.7", "2026.1")); pc.Offer("Probe.Number.after", Offered("Probe.Number", "6.11", "2026.1")); r = Outcome(Upd("Probe.Number", "6.7", "2026.1"));
                Is(r == "6.11" && TriedUpdates.Read(Upd("Probe.Number", "6.11", "2026.1")) == TriedUpdates.Number && TriedUpdates.Read(Upd("Probe.Number", "6.7", "2026.1")) == null, "updated, but another version number: " + r);
                pc.Offer("table.txt", Offered("Probe.Same", "1.0", "2.0")); r = Outcome(Upd("Probe.Same", "1.0", "2.0")); Is(r == "1.0", "code 0, but the version is still the old one: " + r);
                pc.Offer("table.txt", Offered("Probe.Newer", "2.0", "3.0")); r = Outcome(Upd("Probe.Newer", "1.0", "2.0")); Is(r == "ok", "an even newer offer is a normal one: " + r);
                pc.Offer("table.txt", Offered("Probe.Twice", "1.0", "2.0"), Offered("Probe.Twice", "1.5", "2.0")); r = Outcome(Upd("Probe.Twice", "1.0", "2.0")); Is(r == "ok" && TriedUpdates.Read(Upd("Probe.Twice", "1.5", "2.0")) == null, "installed twice: no statement: " + r);

                pc.Code("Probe.Error", 1603); pc.Offer("table.txt", Offered("Probe.Error", "1.0", "2.0")); r = Outcome(Upd("Probe.Error", "1.0", "2.0")); Is(r.StartsWith("error: ") && r.Contains("0x00000643") && TriedUpdates.Read(Upd("Probe.Error", "1.0", "2.0")) == null, "a real error stays one and is not set aside: " + r);
            }
            // If only the check afterwards fails, the update still worked.
            using (var pc = new UpdatePc()) { var real = Winget.start; Winget.start = (x, a, z, h, s) => { if (!a.Contains("--id")) throw new Win32Exception(5); return real(x, a, z, h, s); }; var r = Outcome(Upd("Probe.Check", "1.0", "2.0")); Is(r == "ok", "check fails: the update counts: " + r); }

            // GitHub: compared with the uninstall entry.
            var tail = Json.Load<Dictionary<string, string[][]>>("programs.json").Values.SelectMany(x => x).First(p => p[1] == "TailRemote"); var t = new AppUpdate { Id = tail[0], Name = tail[1], Old = "2.5.0", New = "2.6.1" };
            Func<string, string, ArpEntry[]> entry = (version, vendor) => new[] { new ArpEntry { Arp = @"ARP\User\X64\Probe", Name = "TailRemote", Version = version, Vendor = vendor } };
            Is(GitHubUpdates.StillOlder(t, entry("2.6.0", "TailRemote")) == "2.6.0" && GitHubUpdates.StillOlder(t, entry("2.6.1", "TailRemote")) == null && GitHubUpdates.StillOlder(t, entry("2.7", "TailRemote")) == null, "GitHub: entry below the release is noticed");
            Is(GitHubUpdates.StillOlder(t, entry("1.0", "Fremd")) == null && GitHubUpdates.StillOlder(t, new ArpEntry[0]) == null, "GitHub: foreign or missing entry says nothing");
        }

        // Only "cannot access the file" on starting winget.exe is tried again.
        static void StartRetries()
        {
            Func<int, int, string> run = (code, failures) =>
            {
                using (var pc = new UpdatePc())
                {
                    int n = 0; Winget.start = (x, a, z, h, s) => { if (++n <= failures) throw new Win32Exception(code); return new RunResult { Code = 0, Text = "" }; }; var end = "ok";
                    try { Winget.Install("Probe.Start", null); } catch (Win32Exception x) { end = x.NativeErrorCode.ToString(); } return end + " " + n + " " + string.Join(",", pc.Pauses);
                }
            };
            Is(run(1920, 0) == "ok 1 ", "WinGet starts at once: no waiting"); Is(run(1920, 2) == "ok 3 1000,2000", "not accessible for a moment: started again: " + run(1920, 2));
            Is(run(1920, 99) == "1920 5 1000,2000,4000,8000", "gives up in the end: " + run(1920, 99)); Is(run(2, 99) == "2 1 " && run(5, 99) == "5 1 ", "other start errors come at once");
        }

        // Every program can write there, so only exactly matching values count.
        static void UpdateMemory()
        {
            var u = Upd("Probe.Memory", "1.0", "2.0"); var place = MainWindow.Settings + @"\Updates"; Func<string, string> read = s => { ValueStore.Write(place, u.Id, s); return TriedUpdates.Read(u); };
            Is(TriedUpdates.Read(u) == null, "nothing remembered"); Is(read("none|2.0|1.0") == TriedUpdates.None && read("version|2.0|1.0") == TriedUpdates.Number, "remembered for this offer");
            foreach (var s in new[] { "", "none", "none|2.1|1.0", "none|2.0|1.1", "none|2.0|1.0|x", "NONE|2.0|1.0", "x|2.0|1.0", "none|2.0|1.0\n", " none|2.0|1.0", "none|2.0|1.0 & calc", new string('x', 9000) }) Is(read(s) == null, "does not count: " + (s.Length > 40 ? "long" : s));
            read("none|2.0|1.0"); Is(TriedUpdates.Read(Upd("Probe.Memory", "1.0", "3.0")) == null && TriedUpdates.Read(Upd("Probe.Memory", "1.5", "2.0")) == null && TriedUpdates.Read(Upd("Probe.Memory2", "1.0", "2.0")) == null, "newer offer, other installed version and other program are normal");
        }

        // A whole run: order, dialog, history and job.
        static void UpdateRun()
        {
            using (var pc = new UpdatePc())
            {
                pc.Code("Probe.None", NoUpdateCode); var rows = new[] { Offered("Microsoft.AppInstaller", "1.0", "2.0"), Offered("Probe.None", "1.0", "2.0"), Offered("Probe.Number", "1.0", "9.9"), Offered("Probe.Good", "1.0", "2.0") }; pc.Offer("table.txt", rows);
                pc.Offer("Probe.Number.after", rows[0], rows[1], Offered("Probe.Number", "1.5", "9.9"), rows[3]); pc.Offer("Probe.Good.after", rows[0], rows[1], Offered("Probe.Number", "1.5", "9.9")); pc.Offer("Microsoft.AppInstaller.after", rows[1], Offered("Probe.Number", "1.5", "9.9"));
                var f = new MainWindow { saveGroups = false }; f.reload = () => { }; f.createPoint = n => { }; var l = rows.Select(r => MainWindow.ItemUpdate(Upd(r[0], r[1], r[2]))).ToList(); foreach (var q in l) f.Remember(q); var before = BackupStore.History().Count;
                try
                {
                    var t = f.Run(l, false); var closed = T("Close", "Schließen"); for (int i = 0; i < 1500 && SearchButton(f, closed) == null; i++) Pump(15);
                    Is(string.Join("|", pc.Updated) == "Probe.None|Probe.Number|Probe.Good|Microsoft.AppInstaller", "WinGet itself comes last: " + string.Join("|", pc.Updated));
                    Is(Reads(f, T("Not everything worked", "Nicht alles hat geklappt")) && Reads(f, T("Applied 3 of 4", "3 von 4")), "the result counts only real updates"); Is(Reads(f, "Probe None\n" + T("WinGet offers version 2.0", "WinGet bietet Version 2.0 an")), "program without a matching update is named");
                    Is(Reads(f, "Probe Number\n") && Reads(f, T("reports version 1.5 instead of 9.9", "meldet Version 1.5 statt 9.9")) && !Reads(f, "Probe Good\n"), "other version number is named, a normal update is not"); Is(!Reads(f, T("stays queued", "bleibt vorgemerkt")), "nothing stays queued");
                    Press(f, closed); Pump(30); Is(SearchButton(f, T("0 changes queued", "0 Änderungen vorgemerkt")) != null, "job is empty");
                    var history = BackupStore.History(); Is(history.Count == before + 3 && !history.Any(h => h.Name == "Probe None"), "no history entry without an update"); Is(history.Single(h => h.Name == "Probe Good").Art == T("Updated from 1.0 to 2.0", "Aktualisiert von 1.0 auf 2.0") && history.Single(h => h.Name == "Probe Number").Art == T("Update to 9.9 ran, program reports version 1.5", "Update auf 9.9 ausgeführt, Programm meldet Version 1.5"), "history says what happened");
                }
                finally { f.Close(); }

                // The list of the page knows it from then on.
                var list = GitHubUpdates.All(new string[0][], new List<UnverifiedException>(), false); Is(string.Join("|", list.Select(u => u.Id + " " + u.Aside)) == "Probe.None none|Probe.Number version", "next search: " + string.Join("|", list.Select(u => u.Id + " " + u.Aside)));
                pc.Offer("table.txt", Offered("Probe.None", "1.0", "2.1"), Offered("Probe.Number", "1.5", "10")); list = GitHubUpdates.All(new string[0][], new List<UnverifiedException>(), false); Is(list.Count == 2 && list.All(u => u.Aside == null), "newer versions are normal updates again");
            }
        }

        static void UpdatePage()
        {
            var none = T("WinGet offers this version but has no matching update. Nothing was changed.", "WinGet bietet diese Version an, hat aber kein passendes Update. Es wurde nichts geändert."); var number = T("The update ran, but the program reports a different version number.", "Das Update lief durch, aber das Programm meldet eine andere Versionsnummer.");
            string heading = T("Already tried", "Schon versucht"), all = T("Select all", "Alle auswählen"); var f = new MainWindow { saveGroups = false };
            try
            {
                AppUpdate a = Upd("Probe.A", "1.0", "2.0"), b = Upd("Probe.B", "1.0", "2.0"), c = Upd("Probe.C", "1.0", "2.0"); a.Aside = TriedUpdates.None; b.Aside = TriedUpdates.Number; Func<string, bool> on = n => Choice(f, n).IsChecked == true;
                f.updates = new List<AppUpdate> { a, b, c }; f.Open("Übersicht"); Is(SearchButton(f, T("Program updates: 1 update available", "Programm-Updates: 1 Update verfügbar")) != null, "only the normal update is counted");
                f.Open("Programm-Updates"); Put(f); var names = All<CheckBox>(f.Content as System.Windows.DependencyObject).Select(x => AutomationProperties.GetName(x)).Where(n => n.StartsWith("Probe")).ToList();
                Is(string.Join("|", names) == "Probe C|Probe A, " + none + "|Probe B, " + number, "tried ones at the end, with the reason for screen readers: " + string.Join("|", names)); Is(Reads(f, heading) && Reads(f, none) && Reads(f, number), "section and reasons are visible");
                Press(f, all); Is(on("Probe C") && !on("Probe A, " + none) && !on("Probe B, " + number), "Select all leaves the tried ones out");
                Press(f, "Probe A, " + none); Is(on("Probe A, " + none) && SearchButton(f, T("2 changes queued", "2 Änderungen vorgemerkt")) != null, "one can be tried again");
                f.Unqueue("v:Probe.A"); f.Unqueue("v:Probe.C"); f.updates = new List<AppUpdate> { a }; f.Open("Programm-Updates"); Is(Reads(f, T("All other programs are up to date.", "Sonst sind alle Programme auf dem neuesten Stand.")) && SearchButton(f, all) == null && Reads(f, heading), "only tried ones: nothing to select");
                f.Open("Übersicht"); Is(SearchButton(f, T("Program updates: No new updates", "Programm-Updates: Keine neuen Updates")) != null, "overview does not claim that everything is up to date");
                f.updates = new List<AppUpdate> { c }; f.Open("Programm-Updates"); Is(!Reads(f, heading), "no section without tried ones");
            }
            finally { f.Close(); }
        }
    }
}
