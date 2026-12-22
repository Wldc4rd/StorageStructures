// 0.9.0: shown contents, round 1. Pure checks of ShelfLayout (racks, slots, aisles, parts) and ShelfPlanner (contents ->
// shelf plan: capped, stable, honest about what is not shown). No Unity.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class ShelfTests
{
    static ItemFacts F(string prefab, string type, int stack = 1, params string[] tags)
    {
        var f = new ItemFacts { Prefab = prefab, Token = "$item_" + (prefab ?? "x").ToLowerInvariant(), Type = type, Stack = stack };
        foreach (var t in tags) f.Tags.Add(t);
        return f;
    }

    static DisplayIndex Index(IEnumerable<ItemFacts> items) { var i = new DisplayIndex(SectionTable.Default()); i.Rebuild(items); return i; }

    static readonly (Size s, float w, float h, float d)[] Sizes = { (Size.Shed, 4, 3, 4), (Size.Storehouse, 6, 4, 8), (Size.Warehouse, 10, 6, 12) };

    public static void Run(Action<bool, string> Check)
    {
        // ---- Layout
        foreach (var (s, w, h, d) in Sizes)
        {
            var racks = ShelfLayout.Racks(s, w, h, d);
            var places = ShelfLayout.Places(racks);
            int nb = ShelfLayout.Bays(racks), slots = ShelfLayout.Slots(racks);
            Check(racks.Count > 0 && nb > 0 && slots == places.Count && slots == nb * ShelfLayout.SlotsPerBay(racks), $"RULE racks {s}: {racks.Count} racks, {nb} bays, {slots} slots = places, whole bays of {ShelfLayout.SlotsPerBay(racks)}");
            Check(racks.All(r => !ShelfLayout.InEntry(r, s, d)), $"RULE racks {s}: no rack stands in the {Layout.StyleOf(s).DoorW} m entry inside the door");
            float aisle = ShelfLayout.NarrowestAisle(racks);
            Check(aisle >= ShelfLayout.MinAisle, $"RULE racks {s}: narrowest aisle {aisle:F2} m >= {ShelfLayout.MinAisle}");
            float hx = w / 2f - Layout.ColT, hz = d / 2f - Layout.ColT, eave = Layout.Eave(w, h);
            Check(racks.All(r => r.X0 >= -hx - 1e-3f && r.X1 <= hx + 1e-3f && r.Z0 >= -hz - 1e-3f && r.Z1 <= hz + 1e-3f), $"racks {s}: inside the clear interior");
            Check(places.All(p => p.Cy + p.Sy / 2f <= eave + 1e-3f && p.Cy - p.Sy / 2f >= Layout.FloorT - 1e-3f), $"slots {s}: between the floor top and the eave ({eave:F2} m)");
            Check(places.Select(p => p.Index).SequenceEqual(Enumerable.Range(0, places.Count)), $"slots {s}: index = plan order");
            // No two slots overlap (distinct centres at least SlotW apart along the run or a level apart).
            bool overlap = false;
            for (int i = 0; i < places.Count && !overlap; i++)
                for (int j = i + 1; j < places.Count; j++)
                {
                    var a = places[i]; var b = places[j];
                    if (Math.Abs(a.Cx - b.Cx) < 1e-3f && Math.Abs(a.Cy - b.Cy) < 1e-3f && Math.Abs(a.Cz - b.Cz) < 1e-3f) { overlap = true; break; }
                }
            Check(!overlap, $"slots {s}: no two slots at one place");
            var parts = ShelfLayout.Parts(s, w, h, d);
            var errs = Layout.Check(parts, w, h, d);
            Check(errs.Count == 0 && parts.Count <= ShelfLayout.RackBudget, $"RULE rack parts {s}: {parts.Count} parts from Layout.Parts inside the footprint, no duplicates, <= {ShelfLayout.RackBudget}" + (errs.Count > 0 ? " [" + errs[0] + "]" : ""));
            var cols = ShelfLayout.Colliders(s, w, h, d);
            Check(cols.Count <= ShelfLayout.RackColliderBudget && cols.All(c => c.Sx > 0 && c.Sy > 0 && c.Sz > 0), $"rack colliders {s}: {cols.Count} boxes <= {ShelfLayout.RackColliderBudget}");
            System.Console.WriteLine($"  {s}: {racks.Count} racks, {ShelfLayout.Levels(w, h)} levels, {nb} bays x {ShelfLayout.SlotsPerBay(racks)} = {slots} slots, aisle {aisle:F2} m, {parts.Count} parts, {cols.Count} colliders");
        }
        Check(ShelfLayout.Levels(4, 3) >= 2 && ShelfLayout.Levels(10, 6) >= 4, "levels: shed at least 2, warehouse at least 4");
        var shed = ShelfLayout.Racks(Size.Shed, 4, 3, 4);
        Check(shed.All(r => !r.Name.StartsWith("island")), "shed: wall racks only, no island");
        Check(ShelfLayout.Racks(Size.Warehouse, 10, 6, 12).Count(r => r.Name.StartsWith("island")) == 4, "warehouse: two islands (four faces)");

        // ---- Plan: fill levels and units
        Check(ShelfPlanner.FillLevel(1) == 1 && ShelfPlanner.FillLevel(2) == 2 && ShelfPlanner.FillLevel(5) == 3 && ShelfPlanner.FillLevel(80) == 4, "RULE fill: 1 stack -> 1, 2 -> 2, 5 -> 3, 80 -> 4");
        Check(ShelfPlanner.UnitsWanted(1) == 1 && ShelfPlanner.UnitsWanted(19) == 1 && ShelfPlanner.UnitsWanted(20) == 2 && ShelfPlanner.UnitsWanted(1000) == ShelfPlanner.MaxUnitsPerKind, "RULE units per kind: 1 up to 19 stacks, 2 at 20, capped");

        const int bays = 10, spb = 8, cap = 400;
        // Empty.
        var empty = ShelfPlanner.Plan(Index(new ItemFacts[0]), bays, spb, cap);
        Check(empty.UnitCount == 0 && empty.Bays.Count == bays && empty.Bays.All(b => b.SectionId == null) && empty.Unplaced.Count == 0 && empty.NotShownKinds == 0, "empty: no units, every bay empty, nothing unplaced");

        // One kind, one stack.
        var one = ShelfPlanner.Plan(Index(new[] { F("Wood", "Material", 50) }), bays, spb, cap);
        Check(one.UnitCount == 1 && one.Units.First().Key == "Wood" && one.Units.First().Fill == 1 && one.Units.First().Bay == 0 && one.Units.First().Slot == 0 && one.NotShownKinds == 0, "one kind, one stack: one unit at slot 0, fill 1");
        // One kind, 80 stacks: fill 4 and more units.
        var many = ShelfPlanner.Plan(Index(Enumerable.Range(0, 80).Select(_ => F("Wood", "Material", 50))), bays, spb, cap);
        Check(many.Units.All(u => u.Key == "Wood" && u.Fill == 4) && many.UnitCount == ShelfPlanner.MaxUnitsPerKind, $"RULE 80 stacks of one kind: fill 4 and {ShelfPlanner.MaxUnitsPerKind} units (1 stack looks different from 80)");

        // Mixed: three sections, each its bay(s), units in prefab order within a section, every kind shown once.
        var mixed = new List<ItemFacts> { F("Wood", "Material", 50), F("FineWood", "Material", 50), F("CopperOre", "Material", 30, "ore"), F("TinOre", "Material", 30, "ore"), F("TrophyDeer", "Trophy", 1) };
        var mp = ShelfPlanner.Plan(Index(mixed), bays, spb, cap);
        Check(mp.UnitCount == 5 && mp.Sections.Count == 3 && mp.NotShownKinds == 0, "mixed: 5 kinds in 3 sections, 5 units, nothing hidden");
        Check(mp.Sections.Select(s => s.Id).SequenceEqual(new[] { "trophies", "ore", "wood" }), "mixed: sections placed in table order (trophies, ore, wood)");
        var woodBay = mp.Bays.First(b => b.SectionId == "wood");
        Check(woodBay.Units.Select(u => u.Key).SequenceEqual(new[] { "FineWood", "Wood" }) && woodBay.Units[0].Slot < woodBay.Units[1].Slot, "mixed: kinds within a section in prefab-name order, slots ascending");
        Check(mp.Bays.Count(b => b.SectionId != null) == bays, "mixed: with bays to spare, every bay is given to some section (none left blank)");
        // Name order, not plentiful order: Wood (2 stacks) before FineWood (1) by amount, but FineWood stands first by name; when
        // FineWood grows past Wood the two keep their slots (only FineWood's fill moves).
        var ord0 = ShelfPlanner.Plan(Index(new[] { F("Wood", "Material", 50), F("Wood", "Material", 50), F("FineWood", "Material", 50) }), bays, spb, cap);
        Check(ord0.Units.Select(u => u.Key).SequenceEqual(new[] { "FineWood", "Wood" }), "RULE order: FineWood (1 stack) before Wood (2 stacks): prefab-name order, not amount");
        var ord1 = ShelfPlanner.Plan(Index(new[] { F("Wood", "Material", 50), F("Wood", "Material", 50), F("FineWood", "Material", 50), F("FineWood", "Material", 50), F("FineWood", "Material", 50) }), bays, spb, cap);
        Check(ord1.Units.Select(u => (u.Key, u.Slot)).SequenceEqual(ord0.Units.Select(u => (u.Key, u.Slot))) && ord1.Units.First(u => u.Key == "FineWood").Fill == 2 && ord1.Units.First(u => u.Key == "Wood").Fill == 2, "RULE order: FineWood overtaking Wood in stacks keeps both slots; only its fill changes");
        Check(mp.Units.All(u => u.Slot / spb == u.Bay && mp.Bays[u.Bay].SectionId == u.SectionId), "mixed: every unit's slot lies in its bay and its bay carries its section");

        // Over capacity: more kinds than slots in one section -> the plentiful shown, the rest counted on the sign, never silent.
        var over = Enumerable.Range(0, 30).Select(i => F("Mat" + i, "Material", 1 + i)).ToList();   // 30 kinds in 'materials', 1 bay x 8 slots when only 1 bay
        var op = ShelfPlanner.Plan(Index(over), 1, spb, cap);
        Check(op.UnitCount == spb && op.Section("materials").Shown == spb && op.Section("materials").NotShown == 30 - spb && op.Bays[0].NotShown == 30 - spb, $"RULE over capacity: {spb} shown, {30 - spb} counted on the bay sign");
        Check(op.Units.Select(u => u.Key).OrderBy(k => k, StringComparer.Ordinal).SequenceEqual(Enumerable.Range(22, 8).Select(i => "Mat" + i).OrderBy(k => k, StringComparer.Ordinal)), "over capacity: the most plentiful kinds are the ones shown");
        // More sections than bays: the sections with the most kinds get a bay; the rest are unplaced (door sign), counted.
        var secs = new List<ItemFacts> { F("Wood", "Material", 50), F("FineWood", "Material", 50), F("CopperOre", "Material", 30, "ore"), F("TrophyDeer", "Trophy", 1), F("TrophyBoar", "Trophy", 1), F("TrophyNeck", "Trophy", 1) };
        var sp = ShelfPlanner.Plan(Index(secs), 2, spb, cap);
        Check(sp.Sections.Select(s => s.Id).OrderBy(x => x).SequenceEqual(new[] { "trophies", "wood" }) && sp.Unplaced.Count == 1 && sp.Unplaced[0].id == "ore" && sp.Unplaced[0].kinds == 1 && sp.NotShownKinds == 1, "RULE more sections than bays: the two with most kinds get a bay, ore is listed as unplaced with its kind count");
        // Fuller-looking shelves, not hidden: with 2 bays the units of a 20-kind section fill 16 slots.
        var full = ShelfPlanner.Plan(Index(Enumerable.Range(0, 20).Select(i => F("Mat" + i, "Material", 5))), 2, spb, cap);
        Check(full.UnitCount == 16 && full.NotShownKinds == 4, "over capacity: both bays full (16 units), 4 kinds on the sign");

        // Cap: the building-wide unit cap wins over slots.
        var capped = ShelfPlanner.Plan(Index(Enumerable.Range(0, 60).Select(i => F("Mat" + i, "Material", 5))), bays, spb, 25);
        Check(capped.UnitCount == 25 && capped.NotShownKinds == 35, "RULE cap: 60 kinds, cap 25 -> 25 units, 35 counted as not shown");
        var capped0 = ShelfPlanner.Plan(Index(mixed), bays, spb, 0);
        Check(capped0.UnitCount == 0 && capped0.NotShownKinds == 5, "cap 0: nothing drawn, every kind counted");
        // Extras never exceed the cap: 1 kind x 80 stacks wants 4 units; cap 2 -> 2.
        Check(ShelfPlanner.Plan(Index(Enumerable.Range(0, 80).Select(_ => F("Wood", "Material", 50))), bays, spb, 2).UnitCount == 2, "cap: extra units stop at the cap");

        // No model: counted, never a unit.
        var noModel = new List<ItemFacts> { F("Wood", "Material", 50), F(null, "Material", 3) };
        var nm = ShelfPlanner.Plan(Index(noModel), bays, spb, cap);
        Check(nm.UnitCount == 1 && nm.NotShownKinds == 1 && nm.Units.All(u => u.Prefab != null), "a kind with no model is counted on the sign and never placed");

        // Stability: one stack added to an existing kind changes only its own section's bays.
        var baseItems = new List<ItemFacts>();
        for (int i = 0; i < 6; i++) baseItems.Add(F("Wood", "Material", 50));
        baseItems.Add(F("FineWood", "Material", 50)); baseItems.Add(F("CopperOre", "Material", 30, "ore")); baseItems.Add(F("TinOre", "Material", 30, "ore"));
        baseItems.Add(F("TrophyDeer", "Trophy", 1)); baseItems.Add(F("Bronze", "Material", 10, "bar"));
        var p0 = ShelfPlanner.Plan(Index(baseItems), bays, spb, cap);
        var plus = new List<ItemFacts>(baseItems) { F("CopperOre", "Material", 30, "ore") };   // ore: CopperOre 1 -> 2 stacks (fill 1 -> 2)
        var p1 = ShelfPlanner.Plan(Index(plus), bays, spb, cap);
        var changed = ShelfPlanner.ChangedBays(p0, p1);
        var oreBays = Enumerable.Range(p0.Section("ore").FirstBay, p0.Section("ore").Bays).ToList();
        Check(changed.Count > 0 && changed.All(b => oreBays.Contains(b)), $"RULE one stack added changes only its own section's bays (changed {string.Join(",", changed)}, ore bays {string.Join(",", oreBays)})");
        Check(p0.Units.Where(u => u.SectionId != "ore").Select(u => (u.Slot, u.Key, u.Fill)).SequenceEqual(p1.Units.Where(u => u.SectionId != "ore").Select(u => (u.Slot, u.Key, u.Fill))), "one stack added: every other unit keeps its slot, key and fill");
        // A stack added to a kind that stays in the same fill step changes nothing at all.
        var same = new List<ItemFacts>(baseItems) { F("Wood", "Material", 50) };   // Wood 6 -> 7 stacks: fill 3 either way, 1 unit either way
        Check(ShelfPlanner.ChangedBays(p0, ShelfPlanner.Plan(Index(same), bays, spb, cap)).Count == 0, "a stack within the same fill step redraws no bay");
        // Order stable: the same contents in any input order give the same plan.
        var shuffled = baseItems.AsEnumerable().Reverse().ToList();
        var pr = ShelfPlanner.Plan(Index(shuffled), bays, spb, cap);
        Check(ShelfPlanner.ChangedBays(p0, pr).Count == 0 && p0.Units.Select(u => (u.Slot, u.Key)).SequenceEqual(pr.Units.Select(u => (u.Slot, u.Key))), "RULE order stable: reversed input gives the identical plan");
        Check(p0.Bays.All(b => ShelfPlanner.Signature(b) == b.Signature), "bay signatures are what Signature() computes");

        // 2,400 stacks, 600 kinds, warehouse layout, within the cap and under 50 ms per plan (the build machine, .NET 10; Unity Mono slower).
        var wr = ShelfLayout.Racks(Size.Warehouse, 10, 6, 12);
        int wb = ShelfLayout.Bays(wr), ws = ShelfLayout.SlotsPerBay(wr);
        var big = new List<ItemFacts>();
        for (int i = 0; i < 2400; i++) big.Add(F("Mod" + (i % 600), i % 3 == 0 ? "Material" : i % 3 == 1 ? "OneHandedWeapon" : "Consumable", 1 + i % 50, i % 3 == 2 ? "meal" : "x"));
        var bigIdx = Index(big);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        ShelfPlan bp = null;
        for (int r = 0; r < 20; r++) bp = ShelfPlanner.Plan(bigIdx, wb, ws, 300);
        sw.Stop();
        double ms = sw.Elapsed.TotalMilliseconds / 20;
        Check(bp.UnitCount <= 300 && bp.UnitCount == Math.Min(300, wb * ws) && bp.NotShownKinds == 600 - bp.Sections.Sum(x => x.Shown), $"RULE 2,400 stacks / 600 kinds: {bp.UnitCount} units within cap 300 over {wb} bays x {ws} slots; {bp.NotShownKinds} kinds on signs");
        Check(ms < 50, $"2,400-stack plan in {ms:F2} ms (< 50 ms; the build machine, .NET 10, indicative)");
        Check(bp.Units.Select(u => u.Slot).Distinct().Count() == bp.UnitCount && bp.Units.All(u => u.Slot < wb * ws), "2,400 stacks: every unit its own slot, all slots in range");
        System.Console.WriteLine($"  warehouse plan of 2,400 stacks / 600 kinds: {ms:F2} ms, {bp.UnitCount} units, {bp.Sections.Count} sections placed, {bp.Unplaced.Count} unplaced");
    }
}
