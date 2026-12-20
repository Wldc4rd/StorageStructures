// Cabinet map tests: item kind -> Storehouse store, from an accept table (src/Logic/CabinetMap.cs). The inputs
// are what the bridge would read from Storehouse's config ("Accepts" per store section); no Storehouse code or file is used.
using System;
using System.Collections.Generic;
using StorageStructures.Logic;

static class CabinetTests
{
    static KeyValuePair<string, string> A(string store, string accepts) => new KeyValuePair<string, string>(store, accepts);

    public static void Run(Action<bool, string> Check)
    {
        var table = new[]
        {
            A("2 - Timber Crib", "Wood,FineWood,RoundLog, Blackwood ,"),
            A("4 - Metal Rack (tall)", "Copper,Tin,Bronze,Iron"),
            A("4 - Metal Pallet", "Copper,Tin,Bronze,Iron"),
            A("4 - Mead Rack", "BarleyWine,MeadBase*,VC_*Mead"),
            A("4 - Fletchers Barrels", "Arrow*,Bolt*"),
            A("4 - Arrow Tubes", "Arrow*"),
            A("4 - Ore Bin", "CopperOre,TinOre"),
            A("4 - Weapon Rack A", ""),          // by type only in Storehouse: nothing named, contributes nothing here
            A("4 - Smiths Drawers", "BronzeNails,ArrowheadSpecial"),
        };
        var pref = new List<string> { "4 - Metal Pallet", "4 - Arrow Tubes" };
        var m = CabinetMap.Build(table, pref);

        Check(m.For("Wood") == "2 - Timber Crib" && m.For("RoundLog") == "2 - Timber Crib", "RULE a named kind lands in the store whose list names it");
        Check(m.For("Blackwood") == "2 - Timber Crib", "RULE names are trimmed (' Blackwood ' in the list)");
        Check(m.For("wood") == "2 - Timber Crib", "RULE a plain name matches without case (Storehouse resolves names through ObjectDB, case-insensitive)");
        Check(m.For("MeadBaseTasty") == "4 - Mead Rack" && m.For("VC_HoneyMead") == "4 - Mead Rack", "RULE '*' matches any letters, anchored at both ends");
        Check(m.For("meadbasetasty") == null, "RULE a pattern is case-sensitive, as Storehouse's Regex is");
        Check(m.For("XMeadBaseTasty") == null && m.For("VC_HoneyMeadX") == null, "RULE a pattern is anchored (no match in the middle)");
        Check(m.For("Bronze") == "4 - Metal Pallet", "RULE several stores take it: the preferred one wins (Metal Pallet before Metal Rack)");
        Check(m.For("ArrowWood") == "4 - Arrow Tubes", "RULE several patterns: the preferred store wins (Arrow Tubes before Fletcher's)");
        Check(m.For("BoltBone") == "4 - Fletchers Barrels", "a kind only one pattern takes lands there");
        Check(m.For("ArrowheadSpecial") == "4 - Smiths Drawers", "RULE an exact name beats a pattern in a preferred store (ArrowheadSpecial is named by the Drawers, Arrow* is a pattern)");
        Check(m.For("SwordIron") == null, "RULE a kind no store names falls back (null = our shelf)");
        Check(m.For(null) == null && m.For("") == null, "RULE no prefab name -> fallback, no throw");
        Check(m.Stores == 8, $"RULE a store with an empty list is not counted as a cabinet (8 of 9; got {m.Stores})");

        var blank = CabinetMap.Build(new[] { A("4 - Blank", " , ,"), A("4 - Crib", "Wood") }, null);
        Check(blank.Stores == 1 && blank.For("Wood") == "4 - Crib", $"RULE a list of only commas and spaces is no cabinet (1 store; got {blank.Stores})");

        var noPref = CabinetMap.Build(table, null);
        Check(noPref.For("Bronze") == "4 - Metal Rack (tall)", "RULE no preference: table order decides (Metal Rack (tall) is listed first)");

        var empty = CabinetMap.Build(null, null);
        Check(empty.For("Wood") == null && empty.Stores == 0, "RULE Storehouse absent (no table): everything falls back, no throw");

        var odd = CabinetMap.Build(new[] { A(null, "Wood"), A("4 - X", null), A("4 - Y", "*"), A("4 - Z", "a(b)[c]+?") }, null);
        Check(odd.For("a(b)[c]+?") == "4 - Z", "RULE regex characters in a list are literal");
        Check(odd.For("Anything") == "4 - Y", "a lone '*' takes everything (as Storehouse's would)");
        Check(odd.For("Wood") == "4 - Y", "RULE a row with no store name is skipped, no throw");
    }
}
