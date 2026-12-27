// Choosing single things in leftover folders and keys, and removing AirDeck without a window. Nothing real is removed: own temp folder, sample keys, a simulated recycle bin and simulated launches.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using Microsoft.Win32;

namespace WinUtilityTools
{
    public static partial class Tests
    {
        static LeftoverPart Part(string id, params string[] except) { return new LeftoverPart { Id = id, Except = except.ToList() }; }
        static LeftoverNode Kid(LeftoverNode n, string name) { return n.Kids.Single(k => k.Name == name); }
        static void Expand(LeftoverNode n) { int total; var l = Leftovers.Contents(n.Find, n.Id, out total); n.Load(l, total); }
        static string Chosen(List<LeftoverNode> n, string o) { return string.Join("; ", LeftoverNode.Choice(n).Select(x => x.Key.FullPath + (x.Value == null ? "" : " {" + string.Join(", ", x.Value.Select(p => p.Id + (p.Except.Count == 0 ? "" : " -" + p.Except.Count))) + "}"))).Replace(o, "").Replace(RB, "").Replace('\0', ':'); }
        // Moves files and folders aside instead of into the recycle bin.
        static List<string> WithBin(string o, string cut, Action perform)
        {
            var gone = new List<string>(); var old = Leftovers.toRecycleBin; Leftovers.toRecycleBin = p => { gone.Add(p.Replace(cut, "")); var target = o + @"\korb-" + Guid.NewGuid().ToString("N"); if (Directory.Exists(p)) Directory.Move(p, target); else File.Move(p, target); return target; };
            try { perform(); } finally { Leftovers.toRecycleBin = old; } return gone;
        }

        // Check marks only, without files.
        static void LeftoverTree()
        {
            Func<string> g = () => "x"; Func<string, bool, LeftoverKind, Leftover> find = (p, safe, k) => new Leftover { Kind = k, FullPath = p, Safe = safe, Reason = g, Program = "x", Size = 100, Seen = new HashSet<ulong> { 1 }, Pinned = new List<string>(), Sizes = new Dictionary<string, long>() };
            Func<string, bool, long, Spot> spot = (id, folder, size) => new Spot { Id = id, Name = Path.GetFileName(id), Container = folder, Size = size, Stamp = 1 };
            var n = LeftoverNode.From(new List<Leftover> { find(@"C:\a", false, LeftoverKind.Ordner) }); var a = n[0]; Is(a.State == false && Chosen(n, "~") == "", "unsure is not preselected");
            a.Set(true); Is(a.State == true && Chosen(n, "~") == @"C:\a" && a.Chosen == 100, "whole folder"); a.Load(new List<Spot> { spot(@"C:\a\u", true, 60), spot(@"C:\a\x", false, 30), spot(@"C:\a\y", false, 10) }, 3); Is(a.State == true && a.Kids.All(k => k.State == true) && Chosen(n, "~") == @"C:\a", "expanding changes nothing about the choice");
            Kid(a, "x").Set(false); Is(a.State == null && !a.Full && Chosen(n, "~") == @"C:\a {C:\a\u, C:\a\y}" && a.Chosen == 70, "third state and exactly the rest: " + Chosen(n, "~") + a.Chosen);
            var u = Kid(a, "u"); u.Load(new List<Spot> { spot(@"C:\a\u\1", false, 20), spot(@"C:\a\u\2", false, 40) }, 2); Kid(u, "1").Set(false); Is(u.State == null && a.State == null && a.Chosen == 50 && Chosen(n, "~") == @"C:\a {C:\a\u\2, C:\a\y}", "third state goes through all levels"); Kid(u, "2").Set(false); Is(u.State == false && a.State == null, "inner folder empty, outer one partly");
            foreach (var k in new[] { Kid(u, "1"), Kid(u, "2"), Kid(a, "x") }) k.Set(true); Is(a.State == true && Chosen(n, "~") == @"C:\a", "everything single is the whole again"); a.Set(false); Is(a.State == false && u.State == false && Kid(u, "2").State == false && Chosen(n, "~") == "", "unchecking reaches all levels");
            // Too many entries: the rest has a check mark of its own.
            n = LeftoverNode.From(new List<Leftover> { find(@"C:\a", true, LeftoverKind.Ordner) }); a = n[0]; Is(a.State == true, "safe is preselected"); a.Load(new List<Spot> { spot(@"C:\a\x", false, 30) }, 5); Is(a.Hidden == 4 && a.State == true && a.Rest, "the rest belongs to the folder"); Kid(a, "x").Set(false); Is(a.State == null && Chosen(n, "~") == @"C:\a {C:\a -1}" && a.Chosen == 70, "rest without the single one: " + Chosen(n, "~"));
            a.Rest = false; Is(a.State == false, "rest unchecked"); Kid(a, "x").Set(true); Is(a.State == null && Chosen(n, "~") == @"C:\a {C:\a\x}", "only the single one, not the rest");
            // A find in another one: never two different answers.
            n = LeftoverNode.From(new List<Leftover> { find(@"C:\a", false, LeftoverKind.Ordner), find(@"C:\a\u\i", true, LeftoverKind.Ordner), find(@"C:\ab", true, LeftoverKind.Ordner) }); a = n[0]; var inner = n[1]; Is(a.State == null && inner.State == true && inner.Up == a && n[2].Up == null && Chosen(n, "~") == @"C:\a\u\i; C:\ab", "outer unsure, inner safe: only the inner one: " + Chosen(n, "~"));
            a.Set(true); Is(inner.State == true && Chosen(n, "~") == @"C:\a; C:\ab", "the outer one is enough"); inner.Set(false); Is(a.State == null && Chosen(n, "~") == @"C:\a {C:\a -1}; C:\ab", "the outer one without the inner one: " + Chosen(n, "~"));
            a.Load(new List<Spot> { spot(@"C:\a\u", true, 50), spot(@"C:\a\x", false, 50) }, 2); u = Kid(a, "u"); Is(u.State == null && u.Kids.Single() == inner && inner.Up == u, "moves below the folder in between"); u.Load(new List<Spot> { spot(@"C:\a\u\i", true, 50) }, 1); Is(u.Kids.Single() == inner && u.State == false && a.State == null && Chosen(n, "~") == @"C:\a {C:\a\x}; C:\ab", "the same line in both places: " + Chosen(n, "~"));
            // What is only shown can never be chosen.
            var service = find("Dienst", true, LeftoverKind.Dienst); service.ShowOnly = g; var link = find(@"C:\l", true, LeftoverKind.Ordner); link.Pinned.Add(@"C:\l\k"); n = LeftoverNode.From(new List<Leftover> { service, link }); foreach (var x in n) x.Set(true); Is(n[0].State == false && n[1].State == null && Chosen(n, "~") == @"C:\l", "only shown: not selectable, its folder is never fully checked");
            n[1].Load(new List<Spot> { new Spot { Id = @"C:\l\k", Name = "k", Pinned = g }, spot(@"C:\l\x", false, 1) }, 2); Kid(n[1], "k").Set(true); Is(Kid(n[1], "k").State == false && n[1].State == null, "link in the folder not selectable");
        }

        static void LeftoverFiles(string o)
        {
            var p = o + @"\Roaming\Teilprobe"; var locations = SampleLocations(o); var s = Remembered(Arp("t", "Teilprobe", "")); var traces = new List<Trace> { s }; Leftover r = null;
            Action build = () => { if (Directory.Exists(p + @"\u\Link")) Directory.Delete(p + @"\u\Link"); if (Directory.Exists(p)) Directory.Delete(p, true); foreach (var x in new[] { "a.txt", "b.txt", @"u\c.txt", @"u\d.txt", @"u\v\e.txt", @"w\f.txt" }) FilePath(p + "\\" + x, x); r = Lookup(o, s).Single(x => x.FullPath == p); };
            Func<string> rest = () => string.Join(" ", Directory.GetFiles(p, "*", SearchOption.AllDirectories).Select(x => x.Substring(p.Length + 1)).OrderBy(x => x, StringComparer.Ordinal)); LeftoverResult e = null;
            Func<LeftoverPart[], Action, List<string>> delete = (parts, between) => { r.Parts = parts == null ? null : parts.ToList(); return WithBin(o, p, () => e = Leftovers.Delete(traces, new List<Leftover> { r }, locations, z => { if (between != null) between(); }, z => { })); };
            build(); Is(r.Size == 5 + 5 + 7 * 2 + 9 + 7 && r.Sizes[p + @"\u"] == 7 * 2 + 9 && r.Pinned.Count == 0, "sizes per folder: " + r.Size);
            var gone = delete(new[] { Part(p + @"\a.txt"), Part(p + @"\u\v"), Part(p + @"\u\c.txt") }, null); Is(e.Gone == 3 && e.Total == 3 && e.Bin && e.Error.Count == 0 && rest() == @"b.txt u\d.txt w\f.txt" && gone.Count == 3, "exactly the chosen files and folders: " + rest() + string.Join("|", e.Error)); Is(BackupStore.History()[0].Name == p + " (3 " + T("entries", "Einträge") + ")" && BackupStore.History()[0].Schluessel == null, "one line in the history");
            build(); gone = delete(new[] { Part(p, p + @"\u\d.txt", p + @"\a.txt") }, null); Is(e.Gone == 1 && e.Error.Count == 0 && rest() == @"a.txt u\d.txt" && gone.Contains(@"\w") && gone.Contains(@"\u\v"), "everything except two files, untouched folders in one piece: " + string.Join("|", gone));
            // Between showing and deleting: new and changed things stay, in a whole folder too.
            build(); gone = delete(null, () => { FilePath(p + @"\u\neu.txt"); File.WriteAllText(p + @"\b.txt", "anders"); Directory.CreateDirectory(p + @"\w\neu"); }); Is(e.Gone == 0 && e.Total == 1 && e.Bin && rest() == @"b.txt u\neu.txt" && Directory.Exists(p + @"\w\neu") && e.Error.Single().Contains(@"neu.txt") && e.Error.Single().Contains(@"\b.txt") && e.Error.Single().Contains(Leftovers.ChangedText()), "new and changed files stay: " + rest() + string.Join("|", e.Error));
            build(); gone = delete(new[] { Part(p + @"\a.txt"), Part(p + @"\b.txt") }, () => { File.Delete(p + @"\a.txt"); File.WriteAllText(p + @"\b.txt", "anders"); }); Is(e.Gone == 0 && gone.Count == 0 && e.Error.Count == 1 && File.ReadAllText(p + @"\b.txt") == "anders", "chosen file gone or changed: nothing happens");
            build(); File.SetLastWriteTimeUtc(p + @"\a.txt", new DateTime(2020, 1, 1)); gone = delete(new[] { Part(p + @"\a.txt") }, null); Is(e.Gone == 0 && gone.Count == 0, "same size, other time: stays");
            build(); r.Seen = null; gone = delete(null, null); Is(e.Gone == 0 && gone.Count == 0 && e.Error.Count == 1, "never shown: never deleted");
            // Links are listed, never followed, never chosen.
            var remote = o + @"\Fern2"; FilePath(remote + @"\wichtig.txt"); build(); Junction(p + @"\u\Link", remote); Leftovers.Look(r, () => { }); int total; var l = Leftovers.Contents(r, p + @"\u", out total); var link = l.Single(x => x.Name == "Link"); Is(link.Pinned != null && !link.Container && link.Stamp == 0 && r.Pinned.Single() == p + @"\u\Link" && total == 4, "link is only shown");
            gone = delete(null, null); Is(File.Exists(remote + @"\wichtig.txt") && Directory.Exists(p + @"\u\Link") && !File.Exists(p + @"\u\c.txt") && !Directory.Exists(p + @"\w") && e.Error.Single().Contains(@"\u\Link"), "the link stays, everything else goes: " + string.Join("|", gone));
            build(); Junction(p + @"\u\Link", remote); Leftovers.Look(r, () => { }); foreach (var x in new[] { p + @"\u\Link", p + @"\u\Link\wichtig.txt", remote + @"\wichtig.txt", o + @"\Local", p + @"\..\Teilprobe2" }) { gone = delete(new[] { Part(x) }, null); Is(e.Gone == 0 && gone.Count == 0 && e.Error.Count == 1 && File.Exists(remote + @"\wichtig.txt"), "nothing behind a link or outside: " + x); }
            // A folder becomes a link after it was shown: also with the real recycle bin nothing leaves its place.
            build(); FilePath(remote + @"\c.txt", @"u\c.txt"); File.SetLastWriteTimeUtc(remote + @"\c.txt", File.GetLastWriteTimeUtc(p + @"\u\c.txt")); r.Parts = new List<LeftoverPart> { Part(p + @"\u\c.txt") }; var old = Leftovers.toRecycleBin; Leftovers.toRecycleBin = RecycleBin.Put;
            try { e = Leftovers.Delete(traces, new List<Leftover> { r }, locations, z => { Directory.Delete(p + @"\u", true); Junction(p + @"\u", remote); }, z => { }); } finally { Leftovers.toRecycleBin = old; Directory.Delete(p + @"\u"); } Is(e.Gone == 0 && e.Error.Count == 1 && File.Exists(remote + @"\c.txt"), "swapped for a link: stays: " + string.Join("|", e.Error));
            // Names that can mean something else.
            build(); FilePath(p + @"\%TEMP%.txt"); Leftovers.Look(r, () => { }); Is(Leftovers.Contents(r, p, out total).Single(x => x.Name == "%TEMP%.txt").Pinned != null, "unusual name is only shown"); gone = delete(null, null); Is(File.Exists(p + @"\%TEMP%.txt") && !File.Exists(p + @"\a.txt"), "unusual name stays");
            // Another program is there by now, or this one again.
            foreach (var other in new[] { Arp("n", "Nachbar", "", p + @"\u"), Arp("t", "Teilprobe", "") }) { build(); gone = delete(new[] { Part(p + @"\a.txt") }, () => Leftovers.all = () => new List<ArpEntry> { other }); Leftovers.all = () => new List<ArpEntry>(); Is(e.Gone == 0 && gone.Count == 0 && e.Error.Count == 1, "single file, but " + other.Name + " is installed"); }
            // Many changes: the message stays short.
            build(); gone = delete(null, () => { for (int i = 0; i < 30; i++) FilePath(p + @"\neu" + i); }); Is(e.Error.Single().Split('\n').Length == 10 && e.Error.Single().Contains(T("and 22 more", "und 22 weitere")), "short message: " + e.Error.Single()); Directory.Delete(p, true); Directory.Delete(remote, true);
        }

        static void LeftoverKeys(string o)
        {
            var p = RB + @"\HKCU\Schluesselprobe"; var locations = SampleLocations(o); var s = Remembered(Arp("k", "Schluesselprobe", "")); var traces = new List<Trace> { s }; Leftover r = null; LeftoverResult e = null; string before = null;
            Action clear = () => { using (var k = Registry.CurrentUser.OpenSubKey(RB.Substring(5) + @"\HKCU", true)) k.DeleteSubKeyTree("Schluesselprobe", false); };
            Action build = () => { clear(); RegistryAccess.Write(p, "", "Standard", RegistryValueKind.String); RegistryAccess.Write(p, "Zahl", 7, RegistryValueKind.DWord); RegistryAccess.Write(p, "unter", "Wert", RegistryValueKind.String); RegistryAccess.WriteRaw(p, "roh", new RawValue { Kind = 2, Data = new byte[] { 65, 0, 66 } }); RegistryAccess.Write(p + @"\unter", "a", "1", RegistryValueKind.String); RegistryAccess.Write(p + @"\unter\tief", "b", "2", RegistryValueKind.String); RegistryAccess.Write(p + @"\zwei", "c", "3", RegistryValueKind.String); before = Image(p); r = Lookup(o, s).Single(x => x.FullPath == p); };
            Action<LeftoverPart[], Action> delete = (parts, between) => { r.Parts = parts == null ? null : parts.ToList(); e = Leftovers.Delete(traces, new List<Leftover> { r }, locations, z => { if (between != null) between(); }, z => { }); }; Func<string> id = () => BackupStore.History()[0].Schluessel.Substring(2); Func<string, string, bool> there = (k, w) => RegistryAccess.ReadRaw(p + k, w) != null;
            // A value and a subkey may have the same name.
            build(); delete(new[] { Part(p + "\0unter"), Part(p + "\0"), Part(p + @"\unter\tief") }, null); Is(e.Gone == 3 && e.Error.Count == 0 && !e.Bin && !there("", "unter") && !there("", "") && there("", "Zahl") && there("", "roh") && there(@"\unter", "a") && !RegistryAccess.Exists(p + @"\unter\tief") && there(@"\zwei", "c"), "exactly the chosen values and subkeys: " + string.Join("|", e.Error));
            var v = BackupStore.History()[0]; var b = Leftovers.BackedUp(id()); Is(v.Name.StartsWith(p + " (3 ") && b.Art == "Schluessel" && b.Unter == "Schluesselprobe" && b.Schluessel.Count == 2 && b.Schluessel.Sum(k => k.Werte.Count) == 3, "one backup with only these parts in the known format"); Leftovers.Fetch(id(), locations); Is(Image(p) == before && Leftovers.BackedUp(v.Schluessel.Substring(2)) == null, "brought back from the history exactly");
            build(); delete(new[] { Part(p + "\0roh") }, null); Is(e.Gone == 1 && BackupStore.History()[0].Name == p + ": roh", "a single value states its name"); RegistryAccess.Write(p, "Zahl", 8, RegistryValueKind.DWord); Leftovers.Fetch(id(), locations); Is(Convert.ToInt32(RegistryAccess.Read(p, "Zahl")) == 8 && RegistryAccess.ReadRaw(p, "roh").Data.Length == 3, "bringing back touches nothing else");
            build(); delete(new[] { Part(p + "\0Zahl") }, null); clear(); Leftovers.Fetch(id(), locations); Is(Convert.ToInt32(RegistryAccess.Read(p, "Zahl")) == 7 && !RegistryAccess.Exists(p + @"\unter"), "brought back although the key is gone by now");
            build(); delete(new[] { Part(p, p + @"\unter", p + "\0Zahl") }, null); Is(e.Gone == 1 && there("", "Zahl") && there(@"\unter\tief", "b") && !there("", "roh") && !RegistryAccess.Exists(p + @"\zwei"), "everything except a value and a subkey"); Leftovers.Fetch(id(), locations); Is(Image(p) == before, "brought back everything except");
            // Between showing and deleting.
            build(); delete(null, () => { RegistryAccess.Write(p, "Zahl", 9, RegistryValueKind.DWord); RegistryAccess.Write(p + @"\unter", "neu", "x", RegistryValueKind.String); RegistryAccess.Write(p + @"\frisch", "x", "x", RegistryValueKind.String); }); Is(e.Gone == 0 && e.Error.Single().Contains(Leftovers.ChangedText()) && there("", "Zahl") && there(@"\unter", "neu") && !there(@"\unter", "a") && there(@"\frisch", "x") && !there("", "roh") && !RegistryAccess.Exists(p + @"\zwei"), "new and changed values stay: " + string.Join("|", e.Error)); Leftovers.Fetch(id(), locations); Is(there(@"\unter", "a") && there("", "roh") && Convert.ToInt32(RegistryAccess.Read(p, "Zahl")) == 9, "the deleted rest comes back");
            build(); var history = BackupStore.History().Count; delete(new[] { Part(p + "\0Zahl") }, () => RegistryAccess.Write(p, "Zahl", 9, RegistryValueKind.DWord)); Is(e.Gone == 0 && there("", "Zahl") && BackupStore.History().Count == history, "changed value: nothing deleted, nothing in the history");
            foreach (var x in new[] { RB + @"\HKCU", RB + @"\Run", p + "2" }) { delete(new[] { Part(x) }, null); Is(e.Gone == 0 && e.Error.Count == 1 && RegistryAccess.Exists(RB + @"\Run"), "nothing outside of the find: " + x); }
            // A link is only shown and stays.
            build(); RegistryAccess.Write(p + @"\zwei", "SymbolicLinkValue", "x", RegistryValueKind.String); Seen(new List<Leftover> { r }); int total; Is(Leftovers.Contents(r, p, out total).Single(x => x.Name == "zwei").Pinned != null && total == 6, "linked key is only shown"); delete(null, null); Is(e.Gone == 0 && RegistryAccess.Exists(p + @"\zwei") && !RegistryAccess.Exists(p + @"\unter"), "linked key stays");
            // The second part fails: the first one comes back at once.
            build(); history = BackupStore.History().Count; var old = Leftovers.treeGone; Leftovers.treeGone = (x, u) => { throw new InvalidOperationException("Probe 46."); }; try { delete(new[] { Part(p + "\0Zahl"), Part(p + @"\zwei") }, null); } finally { Leftovers.treeGone = old; } Is(e.Gone == 0 && e.Error.Single().Contains("Probe 46.") && Image(p) == before && BackupStore.History().Count == history, "broken off: everything as before");
            // Backups of older versions contain the whole key. They are read as always.
            BackupStore.Put("rest-frueher", Json.Read<LeftoverBackup>("{\"Art\":\"Schluessel\",\"Wurzel\":" + Json.Write(RB + @"\HKCU") + ",\"Unter\":\"Schluesselprobe\",\"Xml\":null,\"Rechte\":null,\"Konto\":null,\"Anmeldung\":0,\"Wert\":null,\"Schluessel\":[{\"Unter\":\"Schluesselprobe\",\"Rechte\":null,\"Werte\":[{\"Name\":\"alt\",\"Daten\":\"BwAAAA==\",\"Art\":4}]}]}")); clear(); Leftovers.Fetch("rest-frueher", locations); Is(Convert.ToInt32(RegistryAccess.Read(p, "alt")) == 7, "older backup still readable"); clear();
            // A service that changes after it was shown.
            var d = RB + @"\Dienste\StudioDienst"; var st = Remembered(Arp("ps", "Probe Studio 5.0.1", "Probewerk GmbH", o + @"\PF\Probewerk\Probe Studio")); FilePath(o + @"\PF\Probewerk\Probe Studio\studio.exe"); var service = Lookup(o, st).Single(x => x.Sub == "StudioDienst"); e = Leftovers.Delete(new List<Trace> { st }, new List<Leftover> { service }, locations, z => RegistryAccess.Write(d, "Start", 4, RegistryValueKind.DWord), z => { }); Is(e.Gone == 0 && e.Error.Count == 1 && RegistryAccess.Exists(d), "changed service stays");
        }

        static void LeftoverLimit(string o)
        {
            var p = o + @"\Roaming\Grenzprobe"; for (int i = 1; i <= 7; i++) FilePath(p + @"\" + i + ".txt"); FilePath(p + @"\z\x.txt"); var s = Remembered(Arp("g", "Grenzprobe", "")); var most = Leftovers.RowsAtMost; Leftovers.RowsAtMost = 3;
            try
            {
                var n = LeftoverNode.From(Lookup(o, s)); var a = n.Single(); Expand(a); Is(string.Join(" ", a.Kids.Select(k => k.Name)) == "z 1.txt 2.txt" && a.Hidden == 5, "limit, folders first"); a.Set(true); Kid(a, "1.txt").Set(false); LeftoverResult e = null;
                foreach (var x in LeftoverNode.Choice(n)) { x.Key.Parts = x.Value; WithBin(o, o, () => e = Leftovers.Delete(new List<Trace> { s }, new List<Leftover> { x.Key }, SampleLocations(o), z => { }, z => { })); } Is(e.Gone == 3 && e.Error.Count == 0 && string.Join(" ", Directory.GetFileSystemEntries(p).Select(Path.GetFileName)) == "1.txt", "the rest goes with it, the unchecked one stays: " + e.Gone + string.Join("|", e.Error));
            }
            finally { Leftovers.RowsAtMost = most; Directory.Delete(p, true); }
            Is(most == 200, "limit per folder");
        }

        // The window with real sample files, not shown.
        static void LeftoverSelection(string o)
        {
            var p = o + @"\Roaming\Fensterprobe"; var key = RB + @"\HKCU\Fensterprobe"; FilePath(p + @"\a.txt"); FilePath(p + @"\u\b.txt"); FilePath(p + @"\u\c.txt"); RegistryAccess.Write(key, "", "Inhalt", RegistryValueKind.String); RegistryAccess.Write(key + @"\tief", "Zahl", 42, RegistryValueKind.DWord); var s = Remembered(Arp("f", "Fensterprobe", ""));
            var f = new MainWindow(); List<Leftover> chosen = null; f.findLeftovers = (l, c) => { var r = Lookup(o, s); r.Add(new Leftover { Kind = LeftoverKind.Dienst, FullPath = "Probedienst", Safe = true, Reason = () => "x", ShowOnly = () => "Nur Anzeige.", Program = "x" }); return r; }; f.deleteLeftovers = (l, w, z) => { chosen = w; return new LeftoverResult { Gone = 1, Total = 1 }; };
            Action<Func<bool>> until = q => { for (int i = 0; i < 150 && !q(); i++) Pump(20); Put(f); }; string on = T("Select all", "Alle auswählen"), off = T("Deselect all", "Alle abwählen"), files = T("Files and folders", "Dateien und Ordner"), registry = T("Registry entries", "Registry-Einträge"), keep = T("Keep all", "Alle behalten"), inside = T("Contents of ", "Inhalt von "), warning = T("contains entries marked", "enthält Einträge unter");
            Func<int, string> go = n => T("Delete selected (", "Ausgewählte löschen (") + n + ")"; Func<string, bool?> state = n => { Put(f); return Choice(f, n).IsChecked; }; Func<bool> warned = () => { Put(f); return All<TextBlock>(f.Content as System.Windows.DependencyObject).Single(x => x.Text.Contains(warning)).Visibility == System.Windows.Visibility.Visible; };
            Action<string> expand = n => { var a = All<Disclosure>(f.Content as System.Windows.DependencyObject).Single(x => AutomationProperties.GetName(x) == inside + n); var t = (IExpandCollapseProvider)UIElementAutomationPeer.CreatePeerForElement(a).GetPattern(PatternInterface.ExpandCollapse); t.Expand(); Is(t.ExpandCollapseState == ExpandCollapseState.Expanded, "expanded for the screen reader"); };
            try
            {
                var a = f.FindLeftovers(new List<Trace> { s }); until(() => SearchButton(f, keep) != null); Is(Reads(f, files) && Reads(f, registry) && Reads(f, T("Services, tasks", "Dienste, Aufgaben")) && Reads(f, T("Unsure", "Unsicher")) && Reads(f, p) && Reads(f, key), "separate sections with full paths");
                Is(state(p) == false && state(key) == false && !Choice(f, "Probedienst").IsEnabled && SearchButton(f, go(0)) != null && !SearchButton(f, go(0)).IsEnabled && !warned(), "nothing unsure is preselected"); Is(Choice(f, p + @"\a.txt") == null, "contents only after expanding");
                expand(p); until(() => Choice(f, p + @"\a.txt") != null); Is(state(p + @"\a.txt") == false && AutomationProperties.GetHelpText(Choice(f, p + @"\a.txt")) == T("File, 1 KB", "Datei, 1 KB"), "file with its size: " + AutomationProperties.GetHelpText(Choice(f, p + @"\a.txt")));
                Press(f, p + @"\a.txt"); Is(state(p) == null && SearchButton(f, go(1)) != null && warned() && Reads(f, T("1 entry selected, 1 KB", "1 Eintrag ausgewählt, 1 KB")), "third state, count, size and warning"); var toggle = (IToggleProvider)UIElementAutomationPeer.CreatePeerForElement(Choice(f, p)).GetPattern(PatternInterface.Toggle); Is(toggle.ToggleState == ToggleState.Indeterminate, "screen reader hears partly checked");
                toggle.Toggle(); Is(state(p) == true && state(p + @"\a.txt") == true && state(p + @"\u") == true && SearchButton(f, go(1)) != null, "partly checked becomes fully checked, without a mouse too"); toggle.Toggle(); Is(state(p) == false && state(p + @"\u") == false, "and then unchecked");
                Press(f, on); Is(state(p) == true && state(key) == true && Choice(f, "Probedienst").IsChecked == false && SearchButton(f, go(2)) != null && warned(), "select all takes unsure ones along, the warning is there, only shown ones stay out"); Press(f, off + ": " + files); Is(state(p) == false && state(key) == true, "deselect only one section"); Press(f, off); Is(state(key) == false && !SearchButton(f, go(0)).IsEnabled, "deselect all"); Press(f, on + ": " + registry); Is(state(p) == false && state(key) == true, "select only one section");
                expand(key); until(() => Choice(f, key + @"\tief") != null); Is(Reads(f, T("(Default)", "(Standard)")) && Reads(f, T("Value: Inhalt", "Wert: Inhalt")), "value with its content"); expand(key + @"\tief"); until(() => Choice(f, key + @"\tief: Zahl") != null); Is(Reads(f, T("Value: 42", "Wert: 42")), "subkey expanded"); Press(f, key + ": " + T("(Default)", "(Standard)")); Is(state(key) == null && state(key + @"\tief") == true, "single value unchecked");
                // The folder cannot be read at first. Expanding again reads again.
                Func<string, Disclosure> arrow = n => All<Disclosure>(f.Content as System.Windows.DependencyObject).Single(x => AutomationProperties.GetName(x) == inside + n); Directory.Move(p + @"\u", p + "-weg"); expand(p + @"\u"); until(() => !Reads(f, T("Reading …", "Wird gelesen …"))); Is(Choice(f, p + @"\u\b.txt") == null, "not readable: no lines");
                Directory.Move(p + "-weg", p + @"\u"); ((IExpandCollapseProvider)UIElementAutomationPeer.CreatePeerForElement(arrow(p + @"\u")).GetPattern(PatternInterface.ExpandCollapse)).Collapse(); expand(p + @"\u"); until(() => Choice(f, p + @"\u\b.txt") != null); Is(Choice(f, p + @"\u\b.txt") != null && Choice(f, p + @"\u\b.txt").IsEnabled, "expanding again reads again");
                expand(p); until(() => Choice(f, p + @"\u") != null); Press(f, p + @"\u"); Press(f, go(2)); until(() => a.IsCompleted); Is(chosen != null && chosen.Count == 2 && chosen.Single(x => x.FullPath == p).Parts.Single().Id == p + @"\u" && chosen.Single(x => x.FullPath == key).Parts.Single().Id == key + @"\tief", "exactly the choice is handed over");
            }
            finally { f.Close(); Directory.Delete(p, true); using (var k = Registry.CurrentUser.OpenSubKey(RB.Substring(5) + @"\HKCU", true)) k.DeleteSubKeyTree("Fensterprobe"); }
        }

        // AirDeck is not started and not touched: folder, entry and launch are simulated.
        static void SilentRemoval(string o)
        {
            const string arp = @"ARP\User\X64\AirDeck"; var folder = o + @"\Local\Programs\AirDeck"; var exe = folder + @"\AirDeck.exe"; FilePath(exe); var local = SilentUninstall.local; var entry = SilentUninstall.entry; var un = Winget.unelevated; var other = Winget.otherAccount; var winget = Winget.Exe;
            Func<string, string, string, ArpEntry> with = (name, location, command) => new ArpEntry { Arp = arp, Name = name, Location = location, Gone = command }; var good = with("AirDeck", folder, "\"" + exe + "\" --uninstall"); var e = good; var calls = new List<string>(); var lines = new List<string>(); int looks = 0, gone = 0, pauses = 0; Unelevated.LaunchResult result = null; Exception error = null;
            using (var sample = new PackageSample()) try
            {
                SilentUninstall.local = () => o + @"\Local"; SilentUninstall.entry = a => e; Winget.otherAccount = () => false; Winget.Exe = sample.Winget; File.WriteAllText(sample.Location + @"\--exact.code", "0"); Winget.unelevated = (x, a, z, w) => { calls.Add(x + " " + a); if (error != null) throw error; return result; };
                Func<int, string> remove = after => { looks = pauses = 0; gone = after; calls.Clear(); lines.Clear(); sample.ForgetCalls(); try { Winget.Remove(arp, lines.Add, x => looks++ < gone, ms => pauses++); return "ok"; } catch (InvalidOperationException x) { return x.Message; } }; Func<bool> throughWinget = () => sample.Calls.Length == 1 && sample.Calls[0].StartsWith("uninstall --id \"" + arp + "\"");
                result = new Unelevated.LaunchResult(); var r = remove(0); Is(r == "ok" && calls.SequenceEqual(new[] { exe + " --uninstall --silent" }) && sample.Calls.Length == 0, "AirDeck without a window, only without administrator rights, without WinGet: " + r + string.Join("|", calls));
                r = remove(3); Is(r == "ok" && pauses == 3 && sample.Calls.Length == 0, "waits until the entry is gone"); r = remove(999); Is(r.Contains(T("The program is still there", "Das Programm ist noch da")) && r.Contains(T("may still be running", "Vielleicht läuft es noch")) && !r.Contains(T("window", "Fenster")) && pauses == 10 && sample.Calls.Length == 0 && !lines.Any(z => z.Contains(T("window", "Fenster"))), "still there: the hint that it may be running, no second try with a window: " + r);
                result = new Unelevated.LaunchResult { Code = 5 }; r = remove(999); Is(r.Contains(T("may still be running", "Vielleicht läuft es noch")) && pauses == 0, "its uninstaller fails: " + r);
                foreach (var reason in new[] { "shell", "account", "elevated" }) { result = new Unelevated.LaunchResult { Reason = reason }; Is(remove(0) == "ok" && throughWinget(), "not started: through WinGet, " + reason); } result = new Unelevated.LaunchResult(); error = new System.ComponentModel.Win32Exception(5); Is(remove(0) == "ok" && throughWinget(), "start fails: through WinGet"); error = null;
                Winget.otherAccount = () => true; Is(remove(0) == "ok" && calls.Count == 0 && throughWinget(), "other account: through WinGet"); Winget.otherAccount = () => false;
                // The entry can be written by any program of the user. Only the exact known one counts.
                FilePath(o + @"\Local\Programs\Fremd\AirDeck.exe"); FilePath(folder + @"\boese.exe"); var q = "\"" + exe + "\"";
                foreach (var x in new[] { null, with("AirDeck 2", folder, good.Gone), with("AirDeck", "", good.Gone), with("AirDeck", o + @"\Local\Programs\Fremd", good.Gone), with("AirDeck", folder, ""), with("AirDeck", folder, q), with("AirDeck", folder, q + " --uninstall --silent"), with("AirDeck", folder, q + " --uninstall & calc"), with("AirDeck", folder, q + "  --uninstall"), with("AirDeck", folder, exe + " --uninstall"), with("AirDeck", folder, "\"" + folder + "\\boese.exe\" --uninstall"), with("AirDeck", folder, "\"" + folder + "\\..\\Fremd\\AirDeck.exe\" --uninstall"), with("AirDeck", folder, "\"C:\\Windows\\System32\\cmd.exe\" --uninstall"), new ArpEntry { Arp = arp, Name = "AirDeck", Location = folder, Gone = good.Gone, Msi = true } })
                { e = x; Is(SilentUninstall.Command(arp) == null && remove(0) == "ok" && calls.Count == 0 && throughWinget(), "entry does not match: through WinGet: " + (x == null ? "null" : x.Name + "|" + x.Location + "|" + x.Gone)); }
                e = good; foreach (var x in new[] { @"ARP\Machine\X64\AirDeck", @"ARP\User\X64\AirDeck2", @"ARP\User\X64\WUT Probe" }) Is(SilentUninstall.Command(x) == null, "other key: " + x); foreach (var x in new[] { @"%TEMP%", @"\a & b", @"\a^b" }) { SilentUninstall.local = () => x.StartsWith("%") ? x : o + x; Is(SilentUninstall.Command(arp) == null, "place not suitable for the command prompt: " + x); } SilentUninstall.local = () => o + @"\Local";
                var app = new InstalledApp { Name = "AirDeck", Arp = new[] { arp } }; Is(MainWindow.Consequences(MainWindow.ItemRemove(app)).Contains(T("doesn't open a window", "kein Fenster öffnet")) && !Wrong(MainWindow.Consequences(MainWindow.ItemRemove(app)), Localization.German), "the confirmation says so"); e = null; Is(MainWindow.Consequences(MainWindow.ItemRemove(app)).Contains(T("own window", "eigenes Fenster")), "otherwise the hint about the window stays"); e = good;
                File.Delete(exe); Is(SilentUninstall.Command(arp) == null, "file missing: through WinGet"); Directory.Delete(folder, true); FilePath(o + @"\Fern3\AirDeck.exe"); Junction(folder, o + @"\Fern3"); Is(SilentUninstall.Command(arp) == null, "folder is a link: through WinGet"); Directory.Delete(folder);
            }
            finally { SilentUninstall.local = local; SilentUninstall.entry = entry; Winget.unelevated = un; Winget.otherAccount = other; Winget.Exe = winget; }
        }

        // The entry never disappears. The window is not shown, but its content lies in an invisible one, so the messages for screen readers can be heard.
        static void RemovalWaiting(string o)
        {
            var winget = Winget.Exe; var spoken = Accessibility.Spoken; var heard = new List<string>(); string stop = T("Stop waiting", "Nicht weiter warten"), at = T("until the program is gone", "bis das Programm weg ist"), still = T("The program is still there", "Das Programm ist noch da"), close = T("Close", "Schließen");
            var f = new MainWindow { reload = () => { } }; var content = (System.Windows.FrameworkElement)f.Content; var exists = true; var hold = true; var looks = 0; int ms = 60;
            using (var sample = new PackageSample()) using (var host = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("Probe", 1240, 800) { WindowStyle = 0 })) try
            {
                Winget.Exe = sample.Winget; File.WriteAllText(sample.Location + @"\--exact.code", "0"); f.Content = null; host.RootVisual = content; Accessibility.Spoken = heard.Add;
                Func<string, bool> reads = s => All<TextBlock>(content).Any(x => x.IsVisible && x.Text.Contains(s)); Func<string, Button> button = s => All<Button>(content).FirstOrDefault(x => x.IsVisible && x.Content as string == s); Action<Func<bool>> until = q => { for (int i = 0; i < 400 && !q(); i++) Pump(20); };
                Action<string> press = s => { var b = button(s); Is(b != null && b.IsEnabled, "usable: " + s); if (b != null) b.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); };
                var wait = new Patience(); var item = new QueueItem { K = "d:Probe", Wait = wait, Name = () => "Probe", Kind = () => "Probe", Action = z => Winget.Remove(@"ARP\User\X64\WUT Probe", z, x => { looks++; return exists; }, x => { while (hold && looks == 4) System.Threading.Thread.Sleep(10); wait.Pause(ms); }, wait) }; f.Remember(item);
                Func<string> rest = () => All<TextBlock>(content).Where(x => x.IsVisible && x.Text.Contains(at)).Select(x => x.Text).FirstOrDefault();

                var run = f.Run(new List<QueueItem> { item }, false); Is(button(stop) == null && rest() == null, "at first only the step"); until(() => button(stop) != null); Is(looks == 4 && button(stop) != null && button(T("Stop after this step", "Nach diesem Schritt anhalten")) == null, "a single step gets a way out after three seconds: " + looks); var first = rest();
                Is(first != null && first.Contains(T("57 seconds", "57 Sekunden")) && !Wrong(first, Localization.German) && reads(T("Is a window of the program open?", "Ist ein Fenster des Programms offen?")) && All<ProgressBar>(content).Any(x => x.IsVisible && x.IsIndeterminate), "remaining time, question and moving bar: " + first);
                hold = false; until(() => rest() != first); ms = 5000; Is(rest() != null && rest() != first, "the time runs"); Is(heard.Count(x => x.Contains(at)) == 1 && heard.Count(x => x.Contains(T("Is a window", "Ist ein Fenster"))) == 1, "the screen reader says it once, not every second: " + string.Join("|", heard));
                var timer = System.Diagnostics.Stopwatch.StartNew(); Pump(100); press(stop); Is(button(stop) == null && rest() == null, "gone right after the click"); until(() => button(close) != null); Is(timer.ElapsedMilliseconds < 3000 && reads(still) && reads(T("stays queued", "bleibt vorgemerkt")), "message at once, not at the end of the second: " + timer.ElapsedMilliseconds); press(close); until(() => run.IsCompleted); Is(run.IsCompleted && sample.Calls.Length == 1, "nothing is started again");

                // The same queued item once more: it waits anew. Escape stops too, and the next step still runs.
                ms = 150; heard.Clear(); var ran = false; run = f.Run(new List<QueueItem> { item, new QueueItem { K = "x:2", Name = () => "Probe 2", Kind = () => "Probe", Action = z => ran = true } }, false); until(() => button(stop) != null); Is(button(stop) != null && button(T("Stop after this step", "Nach diesem Schritt anhalten")) != null, "both ways out with several steps"); Is(f.OnKey(System.Windows.Input.Key.Escape, false), "Escape stops waiting"); until(() => button(close) != null); Is(ran && reads(still) && reads(T("Applied 1 of 2", "1 von 2")), "the next step runs"); press(close); until(() => run.IsCompleted);
                // Not stopped: the end of the time, and the entry that disappears.
                ms = 1; run = f.Run(new List<QueueItem> { item }, false); until(() => button(close) != null); Is(reads(still) && button(stop) == null, "time is over"); press(close); until(() => run.IsCompleted);
                ms = 150; run = f.Run(new List<QueueItem> { item }, false); until(() => button(stop) != null); exists = false; until(() => button(close) != null); Is(reads(T("Probe: done.", "Probe: erledigt.")), "gone while waiting: done"); press(close); until(() => run.IsCompleted); Is(!f.OnKey(System.Windows.Input.Key.Escape, false), "Escape is free again");
            }
            finally { Accessibility.Spoken = spoken; Winget.Exe = winget; f.Close(); }
        }

        // AirDeck's file only disappears about two seconds after its entry.
        static void LeftoverQuiet(string o)
        {
            var folder = o + @"\Local\Programs\Spaetling"; var exe = folder + @"\Spaetling.exe"; FilePath(exe); var s = Remembered(Arp("s", "Spaetling", "", folder, "\"" + exe + "\" --uninstall", exe, true)); Is(s.Removers.SequenceEqual(new[] { exe }), "its uninstaller is remembered");
            var later = System.Threading.Tasks.Task.Run(() => { System.Threading.Thread.Sleep(600); File.Delete(exe); System.Threading.Thread.Sleep(30); Directory.Delete(folder); }); Leftovers.WaitUntilQuiet(new[] { s }, 100, () => { }); Is(!File.Exists(exe), "waits for the uninstaller to be gone"); later.Wait(); Is(!Lookup(o, s).Any(r => r.FullPath == folder), "folder is not reported");
            FilePath(exe); var timer = System.Diagnostics.Stopwatch.StartNew(); Leftovers.WaitUntilQuiet(new[] { s }, 100, () => { }); Is(timer.ElapsedMilliseconds > 900 && timer.ElapsedMilliseconds < 6000 && Lookup(o, s).Any(r => r.Safe && r.FullPath == folder), "if it stays, it is a leftover: " + timer.ElapsedMilliseconds); Is(Remembered(Arp("m", "Msi", "", folder, @"MsiExec.exe /X{1}")).Removers.Count == 0, "Windows Installer is not waited for"); Directory.Delete(folder, true);
        }
    }
}
