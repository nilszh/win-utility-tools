// Writes small WIM files itself, according to Microsoft's description of the format. Windows can only do that with admin rights.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace WinUtilityTools
{
    // An image: description without the counts, plus path and content of every file.
    public class TestImage { public string Xml; public Dictionary<string, byte[]> Files; }

    public static class TestWim
    {
        class Node { public string Name = ""; public byte[] Content; public SortedDictionary<string, Node> Children = new SortedDictionary<string, Node>(StringComparer.OrdinalIgnoreCase); public long Position; }

        public static void Write(string path, IList<TestImage> images, int start = 0)
        {
            using (var sha = SHA1.Create())
            using (var f = new FileStream(path, FileMode.Create, FileAccess.ReadWrite))
            using (var w = new BinaryWriter(f))
            {
                w.Write(new byte[208]); var table = new MemoryStream(); var t = new BinaryWriter(table);
                Func<byte[], int, long[]> store = (b, kind) => { var location = f.Position; w.Write(b); while (f.Position % 8 != 0) w.Write((byte)0); return new[] { b.LongLength | (long)kind << 56, location, b.LongLength }; };
                Action<long[], int, byte[]> row = (r, number, hash) => { foreach (var x in r) t.Write(x); t.Write((short)1); t.Write(number); t.Write(hash); };
                // Every content is in the file only once.
                foreach (var g in images.SelectMany(b => b.Files.Values).Where(b => b.Length > 0).GroupBy(b => Convert.ToBase64String(sha.ComputeHash(b)))) row(store(g.First(), 0), g.Count(), Convert.FromBase64String(g.Key));
                var xml = new StringBuilder("<WIM>"); long[] splash = { 0, 0, 0 };
                for (int i = 0; i < images.Count; i++)
                {
                    var m = Directory(images[i].Files, sha); var r = store(m, 2); row(r, 1, sha.ComputeHash(m)); if (i + 1 == start) splash = r;
                    xml.Append("<IMAGE INDEX=\"" + (i + 1) + "\"><DIRCOUNT>1</DIRCOUNT><FILECOUNT>" + images[i].Files.Count + "</FILECOUNT><TOTALBYTES>" + images[i].Files.Values.Sum(b => b.LongLength) + "</TOTALBYTES>" + images[i].Xml + "</IMAGE>");
                }
                var tab = store(table.ToArray(), 2); var x1 = store(new byte[] { 0xFF, 0xFE }.Concat(Encoding.Unicode.GetBytes(xml + "</WIM>")).ToArray(), 2);
                f.Position = 0; w.Write(Encoding.ASCII.GetBytes("MSWIM\0\0\0")); w.Write(208); w.Write(0x10D00); w.Write(0); w.Write(0); w.Write(Guid.NewGuid().ToByteArray()); w.Write((short)1); w.Write((short)1); w.Write(images.Count);
                foreach (var x in tab.Concat(x1).Concat(splash)) w.Write(x); w.Write(start);
            }
        }

        static byte[] Directory(Dictionary<string, byte[]> files, SHA1 sha)
        {
            var root = new Node();
            foreach (var d in files) { var k = root; foreach (var n in d.Key.Split('\\')) { Node x; if (!k.Children.TryGetValue(n, out x)) k.Children[n] = x = new Node { Name = n }; k = x; } k.Content = d.Value; }
            // First the rights (empty), then the root, then folder by folder. Every list ends with a zero.
            Func<Node, int> length = k => (102 + (k.Name == "" ? 0 : k.Name.Length * 2 + 2) + 7) & ~7;
            long place = 8; place += length(root) + 8; var folder = new List<Node> { root };
            for (int i = 0; i < folder.Count; i++) { folder[i].Position = place; foreach (var k in folder[i].Children.Values) { place += length(k); if (k.Content == null) folder.Add(k); } place += 8; }
            var s = new MemoryStream(); var w = new BinaryWriter(s); w.Write(8); w.Write(0);
            Action<Node> entry = k =>
            {
                var end = s.Position + length(k); w.Write((long)length(k)); w.Write(k.Content == null ? 0x10 : 0x80); w.Write(-1); w.Write(k.Content == null ? k.Position : 0L); w.Write(0L); w.Write(0L);
                for (int i = 0; i < 3; i++) w.Write(new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc).ToFileTimeUtc());
                w.Write(k.Content == null || k.Content.Length == 0 ? new byte[20] : sha.ComputeHash(k.Content)); w.Write(0); w.Write(0L); w.Write((short)0); w.Write((short)0); w.Write((short)(k.Name.Length * 2));
                w.Write(Encoding.Unicode.GetBytes(k.Name)); while (s.Position < end) w.Write((byte)0);
            };
            entry(root); w.Write(0L); foreach (var o in folder) { foreach (var k in o.Children.Values) entry(k); w.Write(0L); }
            return s.ToArray();
        }
    }
}
