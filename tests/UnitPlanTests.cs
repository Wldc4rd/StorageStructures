// 0.9.0 round 2: the unit planner. Rules named RULE are the ones the mutants in design-shown-r2.md section 6 target.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class UnitPlanTests
{
    static DisplayIndex Index(IEnumerable<ItemFacts> items) { var i = new DisplayIndex(SectionTable.Default()); i.Rebuild(items); return i; }
    static ItemFacts F(string prefab, string type, int stack = 1, int max = 50, params string[] tags)
    {
        var f = new ItemFacts { Prefab = prefab, Token = "$item_" + (prefab ?? "x").ToLowerInvariant(), Type = type, Stack = stack, MaxStack = max };
        foreach (var t in tags) f.Tags.Add(t);
        return f;
    }

    // Every stack has a cell: sum of cell stacks = stacks of shown kinds; every cell in range; no two cells at one place.
    static bool Sound(UnitPlan p, DisplayIndex idx, List<Rack> runs, out string why)
    {
        why = null;
        var infos = ShelfLayout.BayInfos(runs);
        foreach (var b in p.Bays)
        {
            if (b.Type == null) { if (b.Cells.Count > 0) { why = $"bay {b.Bay} has cells but no type"; return false; } continue; }
            int cells = UnitTypes.CellsPerBay(UnitTypes.Get(b.Type), runs[infos[b.Bay].RackIndex].Levels);
            if (b.Cells.Any(c => c.Cell < 0 || c.Cell >= cells)) { why = $"bay {b.Bay}: cell out of range"; return false; }
            if (b.Cells.Select(c => c.Cell).Distinct().Count() != b.Cells.Count) { why = $"bay {b.Bay}: two cells at one place"; return false; }
            if (b.Cells.Any(c => c.Models < 1 || c.Stacks < 1)) { why = $"bay {b.Bay}: empty cell drawn"; return false; }
        }
        long cellStacks = p.Bays.Sum(b => b.Cells.Sum(c => (long)c.Stacks));
        var shownKeys = new HashSet<string>(p.Bays.SelectMany(b => b.Cells).Select(c => c.Key));
        long want = idx.Sections.SelectMany(s => s.Models).Where(m => shownKeys.Contains(m.Key)).Sum(m => (long)m.Stacks);
        if (cellStacks != want) { why = $"cell stacks {cellStacks} != stacks of shown kinds {want}"; return false; }
        foreach (var s in p.Sections) if (s.Shown + s.NotShown != s.Kinds) { why = $"section {s.Id}: shown + not shown != kinds"; return false; }
        var used = p.Bays.Where(b => b.Type != null).Select(b => b.Bay).ToList();
        if (used.Count != used.Distinct().Count()) { why = "a bay used twice"; return false; }
        return true;
    }

    public static void Run(Action<bool, string> Check)
    {
        var wr = ShelfLayout.Runs(Size.Warehouse, 10, 6, 12);
        var sr = ShelfLayout.Runs(Size.Shed, 4, 3, 4);
        int wBays = ShelfLayout.BayInfos(wr).Count;

        // Empty.
        var empty = UnitPlanner.Plan(Index(new ItemFacts[0]), wr, 2400, 1, 2400);
        Check(empty.ModelCount == 0 && empty.BaysUsed == 0 && empty.Bays.Count == wBays && empty.NotShownKinds == 0, "empty: no models, no bay furnished");

        // One stack: one shelf bay inside, one cell, one model; the outside unused.
        var one = UnitPlanner.Plan(Index(new[] { F("SwordBronze", "OneHandedWeapon", 1, 1) }), wr, 2400, 1, 2400);
        Check(one.ModelCount == 1 && one.BaysUsed == 1 && one.Bays.First(b => b.Type != null).Type == UnitTypes.Shelf && !one.Bays.First(b => b.Type != null).Outside && one.Density == 1, "one sword: one inside shelf bay, one model, density 1");
        Check(!one.OutsideUsed(-1) && !one.OutsideUsed(1), "one sword: no lean-to roof drawn");

        // One stack of wood: a crib OUTSIDE (preferred pool), the room untouched.
        var wood1 = UnitPlanner.Plan(Index(new[] { F("Wood", "Material", 50) }), wr, 2400, 1, 2400);
        var wb = wood1.Bays.First(b => b.Type != null);
        Check(wb.Type == UnitTypes.Crib && wb.Outside && wood1.OutsideUsed(wood1.OutsideSide(wb)) && !wood1.OutsideUsed(-wood1.OutsideSide(wb)), "RULE pools: one stack of wood -> a crib under the lean-to, that side's roof only");

        // Models per slot (the author 3.1): a half-full stack draws 1 of 1, 2 of 4; a full one 4 of 4; a kind's mean fullness.
        var half = UnitPlanner.Plan(Index(new[] { F("SwordBronze", "OneHandedWeapon", 1, 1), F("ArrowWood", "Ammo", 50, 100) }), wr, 2400, 4, 9600);
        Check(half.Bays.SelectMany(b => b.Cells).First(c => c.Key == "SwordBronze").Models == 4 && half.Bays.SelectMany(b => b.Cells).First(c => c.Key == "ArrowWood").Models == 2, "RULE models per slot 4: a full sword stack -> 4 models, 50/100 arrows -> 2");
        // A bulk cell at models per slot 1 draws 1 or 2 (a heap); one stack of coins in a bin is a small heap of 1.
        Check(UnitPlanner.Plan(Index(new[] { F("Coins", "Material", 500, 999) }), wr, 2400, 1, 2400).ModelCount == 1, "bulk: one stack of coins in a bin -> 1 model");
        Check(UnitPlanner.Plan(Index(new[] { F("Coins", "Material", 500, 999) }), wr, 2400, 1, 2400).ModelCount == 1, "models per slot 1: one model");
        Check(UnitPlanner.Plan(Index(new[] { F("Coins", "Material", 500, 999) }), wr, 2400, 9, 2400).ModelsPerSlot == 4 && UnitPlanner.Plan(Index(new[] { F("Coins", "Material", 500, 999) }), wr, 2400, 0, 2400).ModelsPerSlot == 1, "models per slot clamped to 1..4");

        // Cap: a safety bound only; past it cells are counted, never drawn.
        var capped = UnitPlanner.Plan(Index(UnitTests.Variety(40)), wr, 2400, 1, 10);
        Check(capped.ModelCount == 10 && capped.NotShownKinds == 30, "RULE cap: 40 kinds, cap 10 -> 10 models, 30 counted as not shown");
        Check(UnitPlanner.Plan(Index(UnitTests.Variety(40)), wr, 2400, 1, 0).ModelCount == 0, "cap 0: nothing drawn");

        // Density ladder: 2,400 Wood in a warehouse fills the cribs, no kind dropped; fewer stacks -> lower density.
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d);
            var infos = ShelfLayout.BayInfos(runs);
            int inBays = infos.Count(i => !i.Outside), outBays = infos.Count(i => i.Outside);
            // (b) one kind: wood / greydwarf eyes / carrots.
            foreach (var (prefab, tag, unit) in new[] { ("Wood", "x", UnitTypes.Crib), ("GreydwarfEye", "x", UnitTypes.Basket), ("Carrot", "produce", UnitTypes.Basket) })
            {
                var idx = Index(UnitTests.OneKind(top, prefab, 50, tag));
                var p = UnitPlanner.Plan(idx, runs, top, 1, top);
                Check(Sound(p, idx, runs, out var why), $"one kind {s} {prefab}: sound ({why})");
                Check(p.NotShownKinds == 0 && p.BaysUsed == infos.Count && p.Bays.All(b => b.Type == unit), $"RULE one kind {s} {top} x {prefab}: every bay a {unit}, nothing not shown, density {p.Density}");
                Check(p.ModelCount <= top && p.ModelCount >= infos.Count, $"one kind {s} {prefab}: {p.ModelCount} models over {p.CellCount} cells (<= {top} stacks)");
                System.Console.WriteLine($"  (b) {s} {top} x {prefab}: density {p.Density}, {p.BaysUsed}/{infos.Count} bays, {p.CellCount} cells, {p.ModelCount} models");
            }
            // (a) max variety: every stack its own kind.
            {
                var idx = Index(UnitTests.Variety(top));
                var p = UnitPlanner.Plan(idx, runs, top, 1, top);
                Check(Sound(p, idx, runs, out var why), $"variety {s}: sound ({why})");
                int cells = infos.Sum(i => UnitTypes.CellsPerBay(UnitTypes.Get(UnitTypes.Shelf), runs[i.RackIndex].Levels));
                Check(p.NotShownKinds == Math.Max(0, top - p.Bays.Sum(b => b.Cells.Count)) && p.ModelCount + p.NotShownKinds == top, $"RULE variety {s} {top} kinds: {p.ModelCount} shown + {p.NotShownKinds} counted = {top}; never silent");
                Check(p.Density == UnitPlanner.Ladder.Last() || p.NotShownKinds == 0, $"variety {s}: the ladder was climbed to the top before anything was counted as not shown (density {p.Density})");
                System.Console.WriteLine($"  (a) {s} {top} kinds: density {p.Density}, {p.BaysUsed}/{infos.Count} bays, {p.ModelCount} shown, {p.NotShownKinds} not shown");
            }
            // (c) mixed realistic at top tier: everything placed.
            {
                var idx = Index(UnitTests.Mixed(top));
                var p = UnitPlanner.Plan(idx, runs, top, 1, top);
                Check(Sound(p, idx, runs, out var why), $"mixed {s}: sound ({why})");
                // The shed's top tier (240 stacks in 14 bays) cannot promise every kind a place: it is reported, not claimed.
                Check(s == Size.Shed ? p.NotShownKinds + p.Sections.Sum(x => x.Shown) == idx.Models : p.NotShownKinds == 0, $"RULE mixed {s} {top} stacks / {idx.Models} kinds: {(s == Size.Shed ? p.NotShownKinds + " counted, the rest shown" : "every kind shown")} (density {p.Density})");
                Check(p.Bays.Where(b => b.SectionId == "wood").All(b => b.Type == UnitTypes.Crib) && p.Bays.Where(b => b.SectionId == "ore").All(b => b.Type == UnitTypes.Bin), $"mixed {s}: wood in cribs, ore in bins");
                System.Console.WriteLine($"  (c) {s} {top} mixed / {idx.Models} kinds: density {p.Density}, {p.BaysUsed}/{infos.Count} bays ({p.Bays.Count(b => b.Type != null && b.Outside)} outside), {p.CellCount} cells, {p.ModelCount} models, sections {string.Join(" ", p.Sections.Select(x => x.Id + ":" + x.Type[0] + x.Bays.Count))}");
            }
        }
        // Density ladder (the overflow rule): a shed WITHOUT its lean-tos (24 crib cells x 8 = 192 < 240) climbs to density 2 for
        // 240 wood; with the lean-tos (42 cells, 336) it stays at 1; 100 wood stays at 1 either way; the lowest fitting rung is taken.
        {
            var shedIn = ShelfLayout.Racks(Size.Shed, 4, 3, 4);
            int cribCells = ShelfLayout.BayInfos(shedIn).Sum(i => UnitTypes.CellsPerBay(UnitTypes.Get(UnitTypes.Crib), shedIn[i.RackIndex].Levels));
            var p240 = UnitPlanner.Plan(Index(UnitTests.OneKind(240, "Wood")), shedIn, 240, 1, 240);
            var p100 = UnitPlanner.Plan(Index(UnitTests.OneKind(100, "Wood")), shedIn, 240, 1, 240);
            Check(p240.Density == 2 && p100.Density == 1 && p240.NotShownKinds == 0, $"RULE density ladder: 240 wood over {cribCells} crib cells -> density {p240.Density} (192 < 240 <= 384); 100 wood -> density {p100.Density}");
            Check(UnitPlanner.Plan(Index(UnitTests.OneKind(240, "Wood")), sr, 240, 1, 240).Density == 1, "RULE overflow: with the lean-tos (42 cells x 8 = 336) 240 wood stays at density 1");
            Check(p240.Bays.All(b => b.Type == UnitTypes.Crib) && p240.Bays.SelectMany(b => b.Cells).All(c => c.Stacks == 10) && p240.CellCount == 24, "240 wood at density 2: 24 crib cells of 10 stacks each (even spread)");
        }

        // Spread: 1,000 Wood + 1 sword in a warehouse: the sword keeps one shelf bay; the wood earns bays by its share.
        {
            var items = UnitTests.OneKind(1000, "Wood"); items.Add(F("SwordBronze", "OneHandedWeapon", 1, 1));
            var p = UnitPlanner.Plan(Index(items), wr, 2400, 1, 2400);
            Check(p.Section("onehanded").Bays.Count == 1 && p.Section("wood").Bays.Count > p.BaysUsed / 2 && p.NotShownKinds == 0, $"RULE spread: wood earns {p.Section("wood").Bays.Count} of {wBays} bays, the sword keeps 1");
        }

        // Stability.
        {
            var baseItems = UnitTests.Mixed(600);
            var p0 = UnitPlanner.Plan(Index(baseItems), wr, 2400, 1, 2400);
            // Same contents reversed: identical.
            var pr = UnitPlanner.Plan(Index(baseItems.AsEnumerable().Reverse()), wr, 2400, 1, 2400);
            Check(UnitPlanner.ChangedBays(p0, pr).Count == 0, "RULE order stable: reversed input gives the identical plan");
            // One more stack of a bulk kind that stays within its cell's look: no bay changes.
            var plus = new List<ItemFacts>(baseItems) { F("Wood", "Material", 50, 50) };
            var p1 = UnitPlanner.Plan(Index(plus), wr, 2400, 1, 2400);
            var ch = UnitPlanner.ChangedBays(p0, p1);
            Check(ch.All(b => p0.Bays[b].SectionId == "wood" || p1.Bays[b].SectionId == "wood"), $"RULE one stack added changes only its own section's bays (changed {ch.Count}: {string.Join(",", ch.Take(8))})");
            Check(p0.Bays.All(b => UnitPlanner.Signature(b) == b.Signature), "bay signatures are what Signature() computes");
            // A new KIND in a shelf section: at most that section's bays and the sections after it in its pool change.
            var newKind = new List<ItemFacts>(baseItems) { F("ZzzNewSword", "OneHandedWeapon", 1, 1) };
            var p2 = UnitPlanner.Plan(Index(newKind), wr, 2400, 1, 2400);
            var ch2 = UnitPlanner.ChangedBays(p0, p2);
            Check(ch2.Count > 0 && ch2.All(b => p2.Bays[b].SectionId == "onehanded" || p0.Bays[b].SectionId == "onehanded" || (p0.Bays[b].SectionId != null && IndexOf(p0, p0.Bays[b].SectionId) > IndexOf(p0, "onehanded"))), $"a new sword kind changes its section's bays or later ones only ({ch2.Count} bays)");
        }

        // Speed: 2,400 stacks / 600 kinds plan under 50 ms (the build machine, .NET 10; indicative).
        {
            var big = new List<ItemFacts>();
            for (int i = 0; i < 2400; i++) big.Add(F("Mod" + (i % 600), i % 3 == 0 ? "Material" : i % 3 == 1 ? "OneHandedWeapon" : "Consumable", 1 + i % 50, 50, i % 3 == 2 ? "meal" : "x"));
            var idx = Index(big);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            UnitPlan bp = null;
            for (int r = 0; r < 20; r++) bp = UnitPlanner.Plan(idx, wr, 2400, 1, 2400);
            sw.Stop();
            double ms = sw.Elapsed.TotalMilliseconds / 20;
            Check(ms < 50 && bp.NotShownKinds == 0, $"2,400 stacks / 600 kinds: {ms:F2} ms per plan, density {bp.Density}, {bp.ModelCount} models, nothing not shown");
            System.Console.WriteLine($"  warehouse plan of 2,400 stacks / 600 kinds: {ms:F2} ms, {bp.ModelCount} models, {bp.BaysUsed}/{wBays} bays");
        }

        // Shed, top tier 240 stacks of wood: everything placed (density climbs), nothing silent.
        {
            var idx = Index(UnitTests.OneKind(240, "Wood"));
            var p = UnitPlanner.Plan(idx, sr, 240, 1, 240);
            Check(p.NotShownKinds == 0 && Sound(p, idx, sr, out _), $"shed 240 wood: all placed at density {p.Density}, {p.ModelCount} models");
        }
    }

    static int IndexOf(UnitPlan p, string sectionId) => p.Sections.FindIndex(s => s.Id == sectionId);
}

static class ShownRuleTests
{
    public static void Run(Action<bool, string> Check)
    {
        Check(!ShownRules.MayAttach(true, true, true) && !ShownRules.MayAttach(false, false, true) && !ShownRules.MayAttach(false, true, false) && ShownRules.MayAttach(false, true, true),
            "RULE client only: a presenter attaches only on a non-headless client with the Shown part loaded and a valid ZNetView");
        Check(ShownRules.Cap(2400, 1) == 2400 && ShownRules.Cap(2400, 4) == 9600 && ShownRules.Cap(240, 2) == 480 && ShownRules.Cap(600, 0) == 600 && ShownRules.Cap(600, 9) == 2400,
            "RULE cap = current tier slots x models per slot (clamped 1..4): 2400x1, 2400x4, 240x2, 600x0->600, 600x9->2400");
    }
}
