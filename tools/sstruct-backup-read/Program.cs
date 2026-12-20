// 0.6.0 task E. Reads one .sstruct backup file (or every one in a folder) and prints its header and items as text,
// with no game and no mod. Prefab names are hashes in the game's format; pass a text file of prefab names (one per line, e.g.
// from a server's `ZNetScene` prefab list or the Thunderstore wiki) to see names instead of hashes. Exit 0 = all files read,
// 1 = at least one file could not be read (damaged, truncated, newer format).
using System;
using System.Collections.Generic;
using System.IO;
using StorageStructures.Logic;

static class Program
{
    static int Main(string[] args)
    {
        if (args.Length < 1) { Console.Error.WriteLine("usage: sstruct-backup-read <file.sstruct | folder> [prefab-names.txt]"); return 2; }
        var names = new Dictionary<int, string>();
        if (args.Length > 1 && File.Exists(args[1]))
            foreach (var line in File.ReadAllLines(args[1])) { var n = line.Trim(); if (n.Length > 0) names[ItemBytes.StableHash(n)] = n; }
        var files = new List<string>();
        if (Directory.Exists(args[0])) { files.AddRange(Directory.GetFiles(args[0], "*" + Journal.Extension)); files.Sort(StringComparer.Ordinal); }
        else files.Add(args[0]);
        int bad = 0;
        foreach (var f in files)
        {
            Console.WriteLine("== " + f);
            try
            {
                var r = Journal.Decode(File.ReadAllBytes(f));
                Console.WriteLine($"building {r.Prefab} zdo {r.Id} at ({r.X:0.#}, {r.Y:0.#}, {r.Z:0.#}) tier {r.Tier} rows {r.Rows} data-version {r.DataVersion} mod {r.ModVersion} item-format {r.ItemFormat}");
                Console.WriteLine($"copied {r.Utc:yyyy-MM-dd HH:mm:ss}Z, {r.Stacks} stacks, {r.Items.Length} item bytes, sha256 {r.ShaHex} (verified)");
                var list = ItemBytes.Parse(r.Items);
                Console.WriteLine($"items: {list.Stacks} stacks, {list.Units} units");
                foreach (var it in list.Items) Console.WriteLine("  " + ItemBytes.Describe(it, names));
            }
            catch (Exception ex) { bad++; Console.WriteLine("CANNOT READ: " + ex.Message); }
        }
        return bad == 0 ? 0 : 1;
    }
}
