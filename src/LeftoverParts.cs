// What is inside a leftover folder or key: how it looked when it was shown, what was chosen of it, and deleting exactly that.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;

namespace WinUtilityTools
{
    // One file, folder, key or value. "Id" is the full path. For a value, a zero character and its name follow, no path and no name can contain that.
    // "Stamp" says how it looks. 0: WUT does not touch it, "Pinned" says why.
    public class Spot { public string Id, Name; public bool Container; public long Size; public ulong Stamp; public Func<string> Pinned; public RawValue Value; }

    // A chosen part of a leftover. "Except" lists what is not chosen in it.
    public class LeftoverPart { public string Id; public List<string> Except = new List<string>(); }

    public static partial class Leftovers
    {
        internal static int RowsAtMost = 200; // per folder or key in the window
        const int LinesAtMost = 8; // per message

        // Is "id" inside the folder or key "p"?
        internal static bool Within(string id, string p) { return id.Length > p.Length && (id[p.Length] == '\\' || id[p.Length] == '\0') && id.StartsWith(p, StringComparison.OrdinalIgnoreCase); }
        internal static string ValueName(string name) { return name == "" ? Localization.T("(Default)", "(Standard)") : name; }
        internal static string Display(string id) { var i = id.IndexOf('\0'); return i < 0 ? id : id.Substring(0, i) + ": " + ValueName(id.Substring(i + 1)); }
        static string SubOf(Leftover r, string id) { return id.Substring(r.Root.Length + 1).Split('\0')[0]; }

        // Only the number is kept, so that even very large folders need little memory.
        static ulong Mark(string kind, string id, string state) { ulong h = 14695981039346656037; foreach (var c in kind + "|" + id.ToUpperInvariant() + "|" + state) h = unchecked((h ^ c) * 1099511628211); return h | 1; }
        static ulong KeyMark(string id, string permissions) { return Mark("K", id, permissions); }
        static ulong ValueMark(string id, int kind, string data) { return Mark("V", id, kind + ":" + data); }

        static string LinkText() { return Localization.T("It points to another place.", "Es verweist auf einen anderen Ort."); }
        static string NameText() { return Localization.T("Its name is unusual.", "Der Name ist ungewöhnlich."); }
        internal static string ChangedText() { return Localization.T("It is new or has changed since the search.", "Es ist neu oder hat sich seit der Suche geändert."); }

        static Spot FileSpot(FileSystemInfo x)
        {
            var s = new Spot { Id = x.FullName, Name = x.Name, Container = x is DirectoryInfo };
            if ((x.Attributes & FileAttributes.ReparsePoint) != 0) { s.Container = false; s.Pinned = LinkText; return s; }
            // "%x%", a space or a dot at the end: the same text could mean another file later.
            if (!x.FullName.Equals(Normal(x.FullName), StringComparison.OrdinalIgnoreCase)) { s.Container = false; s.Pinned = NameText; return s; }
            if (s.Container) s.Stamp = Mark("D", s.Id, ""); else { var f = (FileInfo)x; s.Size = f.Length; s.Stamp = Mark("F", s.Id, f.Length + ":" + f.LastWriteTimeUtc.Ticks); }
            return s;
        }
        static Spot ValueSpot(string key, string name, RawValue w)
        {
            var s = new Spot { Id = key + "\0" + name, Name = name, Value = w }; if (w == null || name.IndexOf('\0') >= 0) { s.Pinned = NameText; return s; }
            s.Stamp = ValueMark(s.Id, w.Kind, Convert.ToBase64String(w.Data)); return s;
        }
        static Spot KeySpot(string id, string name, RegistryKey k) { return new Spot { Id = id, Name = name, Container = true, Stamp = KeyMark(id, OwnPermissions(k)) }; }

        static RawValue RegistryValue(Leftover r, string id) { using (var k = Gone(r.Root, SubOf(r, id), false)) return k == null ? null : RegistryAccess.ReadRaw(k, id.Substring(id.IndexOf('\0') + 1)); }
        // How it looks now. null if it is gone.
        static Spot SpotOf(Leftover r, string id)
        {
            if (r.Kind == LeftoverKind.Ordner) return Directory.Exists(id) ? FileSpot(new DirectoryInfo(id)) : File.Exists(id) ? FileSpot(new FileInfo(id)) : null;
            var i = id.IndexOf('\0'); if (i >= 0) { var w = RegistryValue(r, id); return w == null ? null : ValueSpot(id.Substring(0, i), id.Substring(i + 1), w); }
            using (var k = Gone(r.Root, SubOf(r, id), false)) return k == null ? null : KeySpot(id, id.Substring(id.LastIndexOf('\\') + 1), k);
        }
        // What lies directly in a folder or key. Links are listed but never followed.
        static List<Spot> Level(Leftover r, string id)
        {
            if (r.Kind == LeftoverKind.Ordner) return new DirectoryInfo(id).EnumerateFileSystemInfos().Select(FileSpot).ToList();
            var l = new List<Spot>();
            using (var k = Gone(r.Root, SubOf(r, id), false))
            {
                if (k == null) throw Missing();
                foreach (var n in k.GetValueNames()) l.Add(ValueSpot(id, n, n.IndexOf('\0') >= 0 ? null : RegistryAccess.ReadRaw(k, n)));
                foreach (var n in k.GetSubKeyNames())
                {
                    var s = new Spot { Id = id + "\\" + n, Name = n, Pinned = NameText };
                    if (n.IndexOf('\0') < 0) try { using (var u = Child(k, n, false)) if (u != null) s = KeySpot(s.Id, n, u); } catch (Exception x) { if (!Access(x)) throw; var y = x; s.Pinned = () => y.Message; }
                    l.Add(s);
                }
            }
            return l;
        }

        // Remembers how a find looks, right before it is shown. Only what still looks like this is deleted later.
        public static void Look(Leftover r, Action check)
        {
            r.Seen = new HashSet<ulong>(); r.Pinned = new List<string>(); r.Sizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase); r.Size = 0; if (r.ShowOnly != null) return;
            if (!r.Container)
            {
                try { r.Seen.Add(State(r)); } catch (Exception x) { Log.Write(r.FullPath + ": " + x); r.ShowOnly = () => Localization.T("It can't be backed up.", "Es lässt sich nicht sichern."); }
                return;
            }
            var open = new Stack<Spot>(); try { var s = SpotOf(r, r.FullPath); if (s != null) open.Push(s); } catch (Exception x) { if (!Access(x)) throw; r.Pinned.Add(r.FullPath); }
            while (open.Count > 0)
            {
                check(); var s = open.Pop(); if (s.Stamp == 0) { r.Pinned.Add(s.Id); continue; }
                if (s.Container) try { foreach (var u in Level(r, s.Id)) open.Push(u); } catch (Exception x) { if (!Access(x)) throw; r.Pinned.Add(s.Id); continue; }
                r.Seen.Add(s.Stamp); r.Size += s.Size;
                if (s.Size > 0) for (var o = Path.GetDirectoryName(s.Id); o != null && o.Length >= r.FullPath.Length; o = Path.GetDirectoryName(o)) { long g; r.Sizes.TryGetValue(o, out g); r.Sizes[o] = g + s.Size; }
            }
        }
        // The same for finds without contents.
        static ulong State(Leftover r)
        {
            var f = r.Kind == LeftoverKind.Verknuepfung ? new FileInfo(r.FullPath) : null; if (f != null && !f.Exists) throw Missing();
            return Mark("X", r.K, f != null ? f.Length + ":" + f.LastWriteTimeUtc.Ticks : r.Kind == LeftoverKind.Autostart ? r.Start.Stamp : Json.Sorted(BackUp(r)));
        }

        // For the window: what is in there now, folders and keys first. "total" also counts what no longer fits.
        internal static List<Spot> Contents(Leftover r, string id, out int total)
        {
            if (r.Kind == LeftoverKind.Ordner && HasLink(id)) throw Missing();
            var l = Level(r, id); total = l.Count; l = l.OrderBy(s => !s.Container).ThenBy(s => s.Name, LetterGroups.Rule).Take(RowsAtMost).ToList();
            foreach (var s in l) { long g; if (s.Container && r.Sizes.TryGetValue(s.Id, out g)) s.Size = g; if (s.Pinned == null && !r.Seen.Contains(s.Stamp)) s.Pinned = ChangedText; }
            return l;
        }

        // Does everything in there still look as it was shown, with nothing new and nothing that WUT does not touch?
        static bool Same(Leftover r, Spot s)
        {
            if (s == null || s.Stamp == 0 || !r.Seen.Contains(s.Stamp)) return false; if (!s.Container) return true;
            try { return Level(r, s.Id).All(u => Same(r, u)); } catch (Exception x) { if (!Access(x)) throw; return false; }
        }
        // Splits a choice into what can go as a whole. Everything new, changed or protected stays and is listed in "left".
        static void Split(Leftover r, Spot s, HashSet<string> except, List<Spot> whole, List<KeyValuePair<string, string>> left)
        {
            if (except.Contains(s.Id)) return;
            if (!except.Any(x => Within(x, s.Id)) && Same(r, s)) { whole.Add(s); return; }
            if (s.Stamp == 0) { left.Add(new KeyValuePair<string, string>(s.Id, s.Pinned())); return; }
            if (!s.Container || !r.Seen.Contains(s.Stamp)) { left.Add(new KeyValuePair<string, string>(s.Id, ChangedText())); return; }
            List<Spot> l; try { l = Level(r, s.Id); } catch (Exception x) { if (!Access(x)) throw; left.Add(new KeyValuePair<string, string>(s.Id, x.Message)); return; }
            foreach (var u in l) Split(r, u, except, whole, left);
        }

        // Deletes the chosen parts of a folder or key and returns how many of them are completely gone. "note" gets the key for the history, once per leftover.
        static int RemoveParts(Leftover r, List<LeftoverPart> parts, List<KeyValuePair<string, string>> left, Action still, Action<string> note)
        {
            var gone = 0; var moved = false; var cuts = new List<Spot>(); if (r.Kind == LeftoverKind.Ordner && HasLink(r.FullPath)) throw Missing();
            try
            {
                foreach (var p in parts)
                {
                    var before = left.Count; var whole = new List<Spot>(); Spot s = null;
                    try { if (p.Id != r.FullPath && !Within(p.Id, r.FullPath)) throw Missing(); s = SpotOf(r, p.Id); if (s == null) throw Missing(); } catch (Exception x) { if (!Access(x)) throw; left.Add(new KeyValuePair<string, string>(p.Id, x.Message)); continue; }
                    Split(r, s, new HashSet<string>(p.Except, StringComparer.OrdinalIgnoreCase), whole, left);
                    if (r.Kind == LeftoverKind.Schluessel) cuts.AddRange(whole);
                    else for (int i = 0; i < whole.Count; i++)
                    {
                        still(); // With many files, time passes in between.
                        try { if (i > 0 && !Same(r, SpotOf(r, whole[i].Id))) throw Missing(); toRecycleBin(whole[i].Id); moved = true; }
                        catch (Exception x) { Log.Write(whole[i].Id + ": " + x); left.Add(new KeyValuePair<string, string>(whole[i].Id, x.Message)); }
                    }
                    if (left.Count == before) gone++;
                }
            }
            finally { if (moved) note(null); }
            // All keys and values of a leftover go into one backup.
            if (cuts.Count > 0) note(Remove(r, cuts));
            return gone;
        }

        // Does the backup contain exactly what was shown? Then nothing has slipped in since the comparison.
        static bool Known(Leftover r, LeftoverBackup s, List<Spot> cuts)
        {
            return s.Schluessel.All(k =>
            {
                var id = r.Root + "\\" + k.Unter; var own = cuts.Any(c => c.Container && (c.Id.Equals(id, StringComparison.OrdinalIgnoreCase) || Within(id, c.Id)));
                return (!own || r.Seen.Contains(KeyMark(id, k.Rechte))) && k.Werte.All(w => r.Seen.Contains(ValueMark(id + "\0" + w.Name, w.Art, w.Daten)));
            });
        }

        internal static string Total(int n) { return Localization.Total(n, "entry", "entries", "Eintrag", "Einträge"); }
        static string Title(Leftover r) { return r.Parts == null ? r.FullPath : r.Parts.Count == 1 && r.Parts[0].Except.Count == 0 ? Display(r.Parts[0].Id) : r.FullPath + " (" + Total(r.Parts.Count) + ")"; }
        static string Stayed(Leftover r, List<KeyValuePair<string, string>> left)
        {
            var l = left.Take(LinesAtMost).Select(x => x.Key == r.FullPath ? x.Value : Display(x.Key) + ": " + x.Value).ToList();
            if (left.Count > l.Count) l.Add(Localization.T("… and " + (left.Count - l.Count) + " more. The log lists them all.", "… und " + (left.Count - l.Count) + " weitere. Alle stehen im Protokoll."));
            foreach (var x in left) Log.Write(Display(x.Key) + ": " + x.Value);
            return string.Join("\n", l);
        }
    }

    // One line of the selection: a find, or something in a folder or key. A find that lies in another find is the same line in both places, so they never contradict each other.
    public class LeftoverNode
    {
        public string Id, Name; public Leftover Find; public bool Top, Container, Loaded; // Top: is itself a find
        public LeftoverNode Up; public List<LeftoverNode> Kids = new List<LeftoverNode>(); // before loading only finds that lie in here
        public long Size; public int Hidden; public Func<string> Pinned; public RawValue Value; // Hidden: how many entries have no line of their own
        bool own, pinnedInside; // own: the check mark for everything without a line

        bool HasOwn { get { return !Loaded || Hidden > 0 || Kids.All(k => k.Pinned != null); } }
        public bool Full { get { return Pinned == null && (!HasOwn || own) && Kids.All(k => k.Pinned != null || k.Full); } }
        bool Some { get { return Pinned == null && ((HasOwn && own) || Kids.Any(k => k.Some)); } }
        bool HasPinned { get { return pinnedInside || Kids.Any(k => k.Pinned != null || k.HasPinned); } }
        // null: only a part of it is chosen, or something in there stays in any case.
        public bool? State { get { return !Some ? false : Full && !HasPinned ? true : (bool?)null; } }
        public bool Rest { get { return own; } set { own = value; } }
        public void Set(bool on) { if (Pinned != null) return; own = on; foreach (var k in Kids) k.Set(on); }
        public long Chosen { get { return Pinned != null ? 0 : Full ? Size : (HasOwn && own ? Math.Max(0, Size - Kids.Sum(k => k.Size)) : 0) + Kids.Sum(k => k.Chosen); } }

        public static List<LeftoverNode> From(List<Leftover> l)
        {
            var n = l.Select(r => new LeftoverNode { Id = r.FullPath, Name = r.FullPath, Find = r, Top = true, Container = r.Container && r.ShowOnly == null, Size = r.Size, Pinned = r.ShowOnly, own = r.Safe && r.ShowOnly == null, pinnedInside = r.Pinned != null && r.Pinned.Count > 0 }).ToList();
            foreach (var x in n)
            {
                x.Up = n.Where(y => y.Container && (y.Find.Kind == LeftoverKind.Ordner || x.Find.Kind == LeftoverKind.Schluessel) && Leftovers.Within(x.Id, y.Id)).OrderByDescending(y => y.Id.Length).FirstOrDefault();
                if (x.Up != null) x.Up.Kids.Add(x);
            }
            return n;
        }

        // The lines after expanding. New ones take over the check mark of the folder or key.
        internal void Load(List<Spot> l, int total)
        {
            if (Loaded) return; var fresh = new List<LeftoverNode>();
            foreach (var x in l)
            {
                var s = x; var k = Kids.FirstOrDefault(y => y.Id.Equals(s.Id, StringComparison.OrdinalIgnoreCase)); if (k != null) { fresh.Add(k); continue; }
                k = new LeftoverNode { Id = s.Id, Name = s.Name, Find = Find, Up = this, Container = s.Container && s.Pinned == null, Size = s.Size, Pinned = s.Pinned, Value = s.Value, own = own && s.Pinned == null, pinnedInside = Find.Pinned.Any(p => Leftovers.Within(p, s.Id)) };
                if (k.Container) { k.Kids = Kids.Where(y => Leftovers.Within(y.Id, k.Id)).ToList(); foreach (var y in k.Kids) y.Up = k; } fresh.Add(k);
            }
            fresh.AddRange(Kids.Where(y => y.Up == this && !fresh.Contains(y))); Kids = fresh; Hidden = total - l.Count; Loaded = true;
        }

        void Collect(List<LeftoverPart> l)
        {
            if (Pinned != null) return; if (Full) { l.Add(new LeftoverPart { Id = Id }); return; }
            if (HasOwn && own) l.Add(new LeftoverPart { Id = Id, Except = Kids.Select(k => k.Id).ToList() });
            foreach (var k in Kids.Where(k => !k.Top)) k.Collect(l); // Finds stand for themselves.
        }
        // What is chosen of every find. "Value" is null if it is everything. What goes together with an outer find does not appear again.
        public static List<KeyValuePair<Leftover, List<LeftoverPart>>> Choice(List<LeftoverNode> n)
        {
            var r = new List<KeyValuePair<Leftover, List<LeftoverPart>>>();
            foreach (var x in n)
            {
                var covered = false; for (var u = x.Up; u != null; u = u.Up) covered |= u.Full; if (covered) continue;
                var l = new List<LeftoverPart>(); if (!x.Full) { x.Collect(l); if (l.Count == 0) continue; } r.Add(new KeyValuePair<Leftover, List<LeftoverPart>>(x.Find, x.Full ? null : l));
            }
            return r;
        }
    }
}
