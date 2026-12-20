// Cabinets r1 step 3: our family table (src/Logic/CabinetFamilies.cs): store title -> our cabinet unit, and our own section route.
using System;
using System.Collections.Generic;
using StorageStructures.Logic;

static class CabinetFamilyTests
{
    static KeyValuePair<string, string> A(string store, string accepts) => new KeyValuePair<string, string>(store, accepts);

    public static void Run(Action<bool, string> Check)
    {
        Check(CabinetFamilies.ForTitle("Metal Rack (tall)") == CabinetFamilies.MetalRack && CabinetFamilies.ForTitle("Metal Pallet") == CabinetFamilies.MetalRack
            && CabinetFamilies.ForTitle("Ore Bin") == CabinetFamilies.OreBin && CabinetFamilies.ForTitle("Timber Crib") == CabinetFamilies.TimberCrib
            && CabinetFamilies.ForTitle("Mead Rack") == CabinetFamilies.MeadRack && CabinetFamilies.ForTitle("Larder Hutch") == CabinetFamilies.Larder
            && CabinetFamilies.ForTitle("Hide Rack") == CabinetFamilies.HideRack, "RULE families: each store title -> its cabinet unit");
        Check(CabinetFamilies.ForTitle(" ore bin ") == CabinetFamilies.OreBin, "RULE families: titles trimmed, case-insensitive");
        Check(CabinetFamilies.ForTitle("Weapon Rack A") == null && CabinetFamilies.ForTitle("Apothecary Rack") == null && CabinetFamilies.ForTitle(null) == null && CabinetFamilies.ForTitle("") == null,
            "RULE families: an unknown title, or none -> no cabinet (fallback)");
        Check(CabinetFamilies.ForSection("wood") == CabinetFamilies.TimberCrib && CabinetFamilies.ForSection("metal") == CabinetFamilies.MetalRack && CabinetFamilies.ForSection("meads") == CabinetFamilies.MeadRack
            && CabinetFamilies.ForSection("hides") == CabinetFamilies.HideRack && CabinetFamilies.ForSection("pantry") == CabinetFamilies.Larder && CabinetFamilies.ForSection("ore") == CabinetFamilies.OreBin,
            "RULE section route: wood, metal, meads, hides, pantry, ore -> their cabinets");
        Check(CabinetFamilies.ForSection("shields") == null && CabinetFamilies.ForSection("Wood") == null && CabinetFamilies.ForSection(null) == null, "RULE section route: other sections (and case-different ids) -> no cabinet");
        Check(CabinetFamilies.Preference.Count > 0 && CabinetFamilies.Preference.TrueForAll(t => CabinetFamilies.ForTitle(t) != null), "every preferred title has a family");

        var map = CabinetMap.Build(new[] { A("Ore Bin", "CopperOre"), A("Weapon Rack A", "SwordIron"), A("Metal Rack (tall)", "Bronze") }, CabinetFamilies.Preference);
        Check(CabinetFamilies.For("CopperOre", "ore", map.For, true, true) == CabinetFamilies.OreBin, "RULE route: with lists, the kind's store decides");
        Check(CabinetFamilies.For("Bronze", "onehanded", map.For, true, false) == CabinetFamilies.MetalRack, "RULE route: with lists the store beats our section");
        Check(CabinetFamilies.For("SwordIron", "metal", map.For, true, true) == null, "RULE route: with lists, a store we do not draw -> no cabinet (not our section)");
        Check(CabinetFamilies.For("Wood", "wood", map.For, true, true) == null, "RULE route: with lists, a kind no store takes -> no cabinet");
        Check(CabinetFamilies.For("Wood", "wood", map.For, false, true) == CabinetFamilies.TimberCrib, "RULE route: without lists, the section route decides");
        Check(CabinetFamilies.For("Wood", "wood", map.For, false, false) == null && CabinetFamilies.For("CopperOre", "ore", null, false, false) == null, "RULE route: no lists and the section route off -> no cabinet");
        Check(CabinetFamilies.For("X", "wood", _ => throw new InvalidOperationException(), true, true) == null, "RULE route: a throwing lookup -> no cabinet, no throw");
        Check(CabinetFamilies.For(null, "wood", map.For, true, true) == null, "route: no prefab with lists -> no cabinet");
    }
}
