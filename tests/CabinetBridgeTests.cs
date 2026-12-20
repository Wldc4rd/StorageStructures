// Cabinets r1 step 2: the pure half of the Storehouse bridge (src/Logic/StorehouseAccepts.cs). The triples stand in for what the
// bridge reads from the other mod's public config; no file or text of that mod is used.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Logic;

static class CabinetBridgeTests
{
    public static void Run(Action<bool, string> Check)
    {
        Check(StorehouseAccepts.Title("4 - Metal Rack (tall)") == "Metal Rack (tall)" && StorehouseAccepts.Title("2 - Timber Crib") == "Timber Crib"
            && StorehouseAccepts.Title("12 -  Ore Bin ") == "Ore Bin", "RULE bridge: section '<n> - <Title>' -> title (number and spaces dropped)");
        Check(StorehouseAccepts.Title("General") == "General" && StorehouseAccepts.Title(" Shelf ") == "Shelf" && StorehouseAccepts.Title(null) == null
            && StorehouseAccepts.Title("4-Bin") == "4-Bin" && StorehouseAccepts.Title("4 -Bin") == "4 -Bin", "RULE bridge: a section without the '<n> - ' head is kept (trimmed); null stays null");

        var triples = new List<(string, string, string)>
        {
            ("4 - Ore Bin", "Accepts", "CopperOre,TinOre"),
            ("4 - Ore Bin", "Never", "Stone"),
            ("2 - Timber Crib", "Accepts", "Wood"),
            ("4 - Shelf", "accepts", "Bronze"),          // key match is exact: not "accepts"
            ("9 - Debug", "Log", "true"),
            (null, "Accepts", "Wood"),
            ("4 - Empty", "Accepts", null),
        };
        var rows = StorehouseAccepts.Rows(triples);
        Check(rows.Count == 3 && rows[0].Key == "Timber Crib" && rows[0].Value == "Wood" && rows[1].Key == "Empty" && rows[1].Value == "" && rows[2].Key == "Ore Bin",
            $"RULE bridge: only key 'Accepts' (exact), titles stripped, sorted by section, null value -> empty, no section -> skipped ({string.Join("|", rows.Select(r => r.Key + "=" + r.Value))})");
        var again = StorehouseAccepts.Rows(triples.AsEnumerable().Reverse());
        Check(StorehouseAccepts.Joined(rows) == StorehouseAccepts.Joined(again) && StorehouseAccepts.Joined(rows).Length > 0, "RULE bridge: the same entries in any order give the same joined string");
        var changed = new List<(string, string, string)>(triples) { ("4 - Hide Rack", "Accepts", "DeerHide") };
        Check(StorehouseAccepts.Joined(StorehouseAccepts.Rows(changed)) != StorehouseAccepts.Joined(rows), "RULE bridge: a new store changes the joined string (map rebuilt)");
        var edited = triples.Select(t => t.Item1 == "4 - Ore Bin" && t.Item2 == "Accepts" ? (t.Item1, t.Item2, "CopperOre,TinOre,IronOre") : t).ToList();
        Check(StorehouseAccepts.Joined(StorehouseAccepts.Rows(edited)) != StorehouseAccepts.Joined(rows), "RULE bridge: an edited list changes the joined string");
        Check(StorehouseAccepts.Joined(new[] { new KeyValuePair<string, string>("a", "b,c") }) != StorehouseAccepts.Joined(new[] { new KeyValuePair<string, string>("a,b", "c") }),
            "RULE bridge: the joined string keeps title and list apart (no collision across the boundary)");
        Check(StorehouseAccepts.Joined(new[] { new KeyValuePair<string, string>("a", ""), new KeyValuePair<string, string>("b", "") }) != StorehouseAccepts.Joined(new[] { new KeyValuePair<string, string>("a0:\nb", "") }),
            "RULE bridge: two rows never join to the same string as one row (titles are length-prefixed)");
        Check(StorehouseAccepts.Rows(null).Count == 0 && StorehouseAccepts.Joined(null) == "", "RULE bridge: nothing read -> no rows, empty joined string, no throw");

        // Built into a map: the titles are the store names.
        var map = CabinetMap.Build(rows, null);
        Check(map.For("TinOre") == "Ore Bin" && map.For("Wood") == "Timber Crib" && map.For("Bronze") == null && map.Stores == 2, "bridge rows -> CabinetMap by title; the empty list is no store");

        // The count line.
        var kinds = new[] { "Wood", "TinOre", "Bronze", "Wood", "", null, "SwordIron" };
        var (n, m) = StorehouseAccepts.Count(kinds, map.For);
        Check(n == 2 && m == 4, $"RULE count: distinct non-empty kinds 4, with a store 2 (got {n} of {m})");
        Check(StorehouseAccepts.Count(null, map.For) == (0, 0) && StorehouseAccepts.Count(kinds, null) == (0, 4), "count: no kinds or no map -> 0 with a store, no throw");
        Check(StorehouseAccepts.Count(new[] { "X" }, _ => throw new InvalidOperationException()) == (0, 1), "RULE count: a throwing lookup counts as no store, never throws");
        Check(StorehouseAccepts.CountLine(2, 4) == "Cabinets: 2 of 4 item kinds have a store, 2 fall back.", "RULE count line text: 'Cabinets: N of M item kinds have a store, K fall back.'");
    }
}
