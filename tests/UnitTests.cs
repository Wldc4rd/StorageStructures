// 0.9.0 round 2: unit types, outside lean-tos, the unit planner (density ladder, pools, spread, cap, stability) and the
// three named cases (max variety, one kind, mixed) at top tier for every size. No Unity.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class UnitTests
{
    static ItemFacts F(string prefab, string type, int stack = 1, int max = 50, params string[] tags)
    {
        var f = new ItemFacts { Prefab = prefab, Token = "$item_" + (prefab ?? "x").ToLowerInvariant(), Type = type, Stack = stack, MaxStack = max };
        foreach (var t in tags) f.Tags.Add(t);
        return f;
    }

    static DisplayIndex Index(IEnumerable<ItemFacts> items) { var i = new DisplayIndex(SectionTable.Default()); i.Rebuild(items); return i; }

    public static readonly (Size s, float w, float h, float d, int top)[] Sizes = { (Size.Shed, 4, 3, 4, 240), (Size.Storehouse, 6, 4, 8, 1200), (Size.Warehouse, 10, 6, 12, 2400) };

    // Every stack a different kind, spread over every section: trophies, weapons, materials, food...
    public static List<ItemFacts> Variety(int n)
    {
        string[] types = { "Material", "OneHandedWeapon", "Consumable", "Trophy", "Shield", "Helmet", "Ammo", "Tool" };
        var L = new List<ItemFacts>();
        for (int i = 0; i < n; i++) L.Add(F("Kind" + i, types[i % types.Length], 1 + i % 20, 20, i % 11 == 0 ? "ore" : i % 13 == 0 ? "meal" : "x"));
        return L;
    }

    public static List<ItemFacts> OneKind(int n, string prefab, int max = 50, params string[] tags)
        => Enumerable.Range(0, n).Select(_ => F(prefab, "Material", max, max, tags)).ToList();

    // A realistic mixed store: some bulk (wood, ore, stone), a spread of gear, food and odds and ends.
    public static List<ItemFacts> Mixed(int n)
    {
        var L = new List<ItemFacts>();
        var rng = new Random(495);
        string[] bulk = { "Wood", "FineWood", "RoundLog", "Stone", "CopperOre", "TinOre", "IronScrap", "Coal", "Resin", "GreydwarfEye", "Feathers", "DeerHide", "Carrot", "Turnip", "Honey" };
        string[] bulkTag = { "", "", "", "", "ore", "ore", "ore", "fuel", "", "", "", "", "produce", "produce", "" };
        for (int i = 0; i < n; i++)
        {
            if (i % 10 < 7) { int k = rng.Next(bulk.Length); L.Add(F(bulk[k], "Material", 10 + rng.Next(41), 50, bulkTag[k] == "" ? "x" : bulkTag[k])); }
            else if (i % 10 < 9) { bool wpn = rng.Next(2) == 0; L.Add(F((wpn ? "Sword" : "Helmet") + rng.Next(60), wpn ? "OneHandedWeapon" : "Helmet", 1, 1)); }
            else L.Add(F("Food" + rng.Next(40), "Consumable", 1 + rng.Next(10), 10, "meal"));
        }
        return L;
    }

    public static void Run(Action<bool, string> Check)
    {
        // ---- Unit types
        Check(UnitTypes.All.Length == 23 && UnitTypes.All.Select(t => t.Id).Distinct().Count() == 23 && UnitTypes.All[0].Id == UnitTypes.Shelf && UnitTypes.All.Count(t => !t.Cabinet) == 5, "catalogue: five round-2 unit types plus eighteen cabinets (food boards, meat rail, quiver tubs added in round 8; weapon rack, produce crate, tray, scroll rack, armour pegs, bar pile, tubs, trinket trays, bottle crates added), distinct ids, shelf first");
        Check(UnitTypes.Preferred("wood").Id == UnitTypes.Crib && UnitTypes.Preferred("ore").Id == UnitTypes.Bin && UnitTypes.Preferred("apothecary").Id == UnitTypes.Basket && UnitTypes.Preferred("hides").Id == UnitTypes.Rail, "RULE sections -> units: wood crib, ore bin, apothecary basket, hides rail");
        Check(UnitTypes.Preferred("onehanded").Id == UnitTypes.Shelf && UnitTypes.Preferred("nosuch").Id == UnitTypes.Shelf && UnitTypes.Preferred(null).Id == UnitTypes.Shelf, "RULE unlisted or unknown section -> shelf (nothing without a place)");
        Check(UnitTypes.All.All(t => UnitTypes.TypesFor("wood").Contains(UnitTypes.Shelf) && t.StacksPerCell >= 1 && t.CellsPerLevel >= 1 && t.ModelsFull >= 1), "every section may fall back to the shelf; every type has positive capacity");
        // Models per cell (the author 3.1): shelf at 1 model per slot -> 1; at 4 by fullness 0.1 -> 1, 0.5 -> 2, 1.0 -> 4; bulk by stacks / capacity.
        Check(UnitTypes.Models(1, 1, 1, 1, 0.1f) == 1 && UnitTypes.Models(1, 1, 1, 1, 1f) == 1, "RULE models per slot 1: always one model per occupied cell");
        Check(UnitTypes.Models(1, 1, 1, 4, 0.1f) == 1 && UnitTypes.Models(1, 1, 1, 4, 0.5f) == 2 && UnitTypes.Models(1, 1, 1, 4, 1f) == 4 && UnitTypes.Models(1, 1, 1, 2, 0.5f) == 1, "RULE models per slot 4 by fullness: 0.1 -> 1, 0.5 -> 2, 1.0 -> 4; at 2: half -> 1");
        Check(UnitTypes.Models(1, 8, 1, 2, 1f) == 1 && UnitTypes.Models(4, 8, 1, 2, 1f) == 1 && UnitTypes.Models(5, 8, 1, 2, 1f) == 2 && UnitTypes.Models(8, 8, 2, 2, 1f) == 1 && UnitTypes.Models(16, 8, 2, 2, 1f) == 2, "RULE bulk cell: stacks / (per x density) -> 1 or 2 models; density halves the look");
        Check(UnitTypes.Models(0, 1, 1, 4, 1f) == 0, "an empty cell draws nothing");

        // ---- Outside runs and bay furniture
        foreach (var (s, w, h, d, top) in Sizes)
        {
            var inside = ShelfLayout.Racks(s, w, h, d);
            var outside = ShelfLayout.OutsideRacks(s, w, h, d);
            var runs = ShelfLayout.Runs(s, w, h, d);
            Check(outside.Count == 2 && outside.All(r => r.Outside) && inside.All(r => !r.Outside) && runs.Count == inside.Count + 2, $"RULE outside {s}: two lean-to runs after the inside racks");
            Check(outside.All(r => Math.Abs(r.X0) >= w / 2f - 1e-3f && Math.Abs(r.X1) >= w / 2f - 1e-3f && Math.Max(Math.Abs(r.X0), Math.Abs(r.X1)) <= w / 2f + ShelfLayout.LeanDepth + Layout.RackBack(s) + 1e-3f && r.Z0 >= -d / 2f + ShelfLayout.LeanEnd - 1e-3f && r.Z1 <= d / 2f - ShelfLayout.LeanEnd + 1e-3f),
                $"RULE outside {s}: lean-tos lie outside the side walls, at most {ShelfLayout.LeanDepth} m out, {ShelfLayout.LeanEnd} m clear of each corner");
            Check(outside.All(r => (r.FaceX < 0) == (r.X1 <= -w / 2f + 1e-3f)), $"outside {s}: each lean-to faces away from its wall");
            var places = ShelfLayout.Places(runs);
            Check(places.Count == ShelfLayout.Slots(runs) && places.Where(p => runs[p.RackIndex].Outside).All(p => p.Cy - p.Sy / 2f >= -1e-3f && p.Cy + p.Sy / 2f <= Layout.Eave(w, h) - ShelfLayout.LeanRoofDrop + 1e-3f),
                $"outside {s}: slots from the ground to under the lean-to roof ({ShelfLayout.OutsideLevels(w, h)} levels)");
            var roofL = ShelfLayout.OutsideRoof(s, w, h, d, -1); var roofR = ShelfLayout.OutsideRoof(s, w, h, d, 1);
            var outParts = new List<PartBox> { roofL, roofR };
            var st = Layout.StyleOf(s);
            var infos = ShelfLayout.BayInfos(runs);
            foreach (var bi in infos) foreach (var t in UnitTypes.All) outParts.AddRange(UnitTypes.BayParts(t, runs[bi.RackIndex], bi.Bay - infos.First(x => x.RackIndex == bi.RackIndex).Bay, st));
            var errs = ShelfLayout.CheckOutside(outParts.Where(p => Math.Abs(p.Cx) > w / 2f - 0.01f || p.Fit == Fit.Slope).Distinct().ToList(), w, h, d);
            errs.RemoveAll(e => e.StartsWith("duplicate") || e.Contains("parts > budget"));
            Check(errs.Count == 0, $"RULE outside {s}: roof strips and lean-to furniture within W + 2 x {ShelfLayout.LeanDepth} m (+ overhang for the roof)" + (errs.Count > 0 ? " [" + errs[0] + "]" : ""));
            // Inside furniture of every type on every inside bay stays inside the footprint and uses only Layout.Parts names.
            var inParts = new List<PartBox>();
            foreach (var bi in infos.Where(x => !x.Outside)) foreach (var t in UnitTypes.All) inParts.AddRange(UnitTypes.BayParts(t, runs[bi.RackIndex], bi.Bay - infos.First(x => x.RackIndex == bi.RackIndex).Bay, st));
            var inErrs = Layout.Check(inParts, w, h, d); inErrs.RemoveAll(e => e.StartsWith("duplicate") || e.Contains("parts > budget"));
            Check(inErrs.Count == 0, $"RULE furniture {s}: every unit type on every inside bay inside the footprint, Layout.Parts names only" + (inErrs.Count > 0 ? " [" + inErrs[0] + "]" : ""));
            int maxPerBay = infos.Where(x => !x.Outside).Max(bi => UnitTypes.All.Max(t => UnitTypes.BayParts(t, runs[bi.RackIndex], 0, st).Count));
            Check(maxPerBay <= 4 + 3 * ShelfLayout.MaxLevels, $"furniture {s}: at most {maxPerBay} parts per bay");
            // Walkways unchanged by the outside runs: NarrowestAisle over inside racks only; the lean-tos never enter the entry.
            Check(ShelfLayout.NarrowestAisle(inside) >= ShelfLayout.MinAisle && runs.All(r => !ShelfLayout.InEntry(r, s, d)), $"RULE walkways {s}: aisle >= {ShelfLayout.MinAisle} m, no run in the entry");
            // Cell places: a bulk cell spans the bay's two slots; a shelf cell is one slot; both within the bay's slots' box.
            var bay0 = infos[0];
            var shelfCell = ShelfLayout.CellPlace(places, bay0, 2, 1, 0.9f);
            var bulkCell = ShelfLayout.CellPlace(places, bay0, 1, 0, 0.7f);
            Check(Math.Abs(shelfCell.Sz - ShelfLayout.SlotW) < 1e-3f || Math.Abs(shelfCell.Sx - ShelfLayout.SlotW) < 1e-3f, $"cell {s}: a shelf cell is one slot wide");
            Check((Math.Abs(bulkCell.Sz - 2 * ShelfLayout.SlotW) < 1e-3f || Math.Abs(bulkCell.Sx - 2 * ShelfLayout.SlotW) < 1e-3f) && Math.Abs(bulkCell.Sy - 0.7f * ShelfLayout.SlotH) < 1e-3f, $"cell {s}: a bulk cell spans both slots of its level, 0.7 of the height");
            System.Console.WriteLine($"  {s}: inside {ShelfLayout.Bays(inside)} bays / {ShelfLayout.Slots(inside)} slots, outside {ShelfLayout.Bays(outside)} bays / {ShelfLayout.Slots(outside)} slots ({ShelfLayout.OutsideLevels(w, h)} levels), {infos.Count} bays total");
        }
        Check(ShelfLayout.Levels(10, 6) == 6 && ShelfLayout.Levels(6, 4) == 4 && ShelfLayout.Levels(4, 3) == 3, "levels: warehouse 6 (eave 3.75), storehouse 4, shed 3");

        UnitPlanTests.Run(Check);
    }
}
