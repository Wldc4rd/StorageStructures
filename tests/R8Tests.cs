// real-r8: parchment rolls (one matt material), tags on backing plates, food and arrows in vessels, the dev look stock.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class R8Tests
{
    public static void Run(Action<bool, string> Check)
    {
        Parchment(Check);
        Tags(Check);
        FoodClass(Check);
        FoodPlan(Check);
        FoodGeometry(Check);
        HungLog(Check);
        Look(Check);
    }

    // Step 5: the dev look stock fills trays, bottle crates, a bar pile with a second course, and the food and arrow vessels.
    static void Look(Action<bool, string> Check)
    {
        var e = LookStock.Entries();
        var stock = System.IO.File.Exists("/dev/null") ? new[] { "PT_AlloyBogBronze", "PT_AlloyRimeSteel", "PT_AlloyThunderCopper", "TrinketBronzeHealth", "TrinketBronzeStamina", "PT_Unique_RingFirstSwarm" } : new string[0];
        Check(LookStock.Meads.Length == 6 && LookStock.Meads.All(m => e.Contains((m, 2))), "RULE look stock: 6 mead and potion kinds, 2 stacks each");
        Check(LookStock.Trinkets.Length == 8 && LookStock.Trinkets.All(t => e.Any(x => x.prefab == t && x.stacks >= 1 && x.stacks <= 2)) && e.Where(x => LookStock.Trinkets.Contains(x.prefab)).Select(x => x.stacks).Distinct().Count() == 2,
            "RULE look stock: 8 trinket kinds (rings, belts) at 1-2 stacks");
        Check(LookStock.Bars.Length == 3 && LookStock.Bars.All(b => e.Contains((b, 5))), "RULE look stock: 5 stacks each of 3 bar kinds");
        Check(stock.All(n => e.Any(x => x.prefab == n)) && e.Select(x => x.prefab).Distinct().Count() == e.Count, "RULE look stock: the live stock's bars and trinkets used; no kind twice");
        Check(LookStock.Slots() == e.Sum(x => x.stacks) && LookStock.Slots() < 100, $"RULE look stock: {LookStock.Slots()} slots");
        // Planned in a warehouse holding only the look stock: the bottle crates, trinket trays, a pile of more than one course, the food
        // and arrow vessels all appear.
        var items = new List<ItemFacts>();
        foreach (var (p, n) in e)
        {
            bool mead = LookStock.Meads.Contains(p), bar = LookStock.Bars.Contains(p), trink = LookStock.Trinkets.Contains(p), arrow = LookStock.Arrows.Contains(p);
            string type = trink ? (p.StartsWith("Belt") ? "Utility" : "Trinket") : arrow ? "Ammo" : bar ? "Material" : p.Contains("Flour") ? "Material" : p.StartsWith("Fish") ? "Fish" : "Consumable";
            string tag = mead ? "mead" : bar ? "modded" : p.Contains("Stew") ? "meal" : p.Contains("Meat") || p.Contains("Sausage") ? "meat" : "x";
            for (int k = 0; k < n; k++) items.Add(F(p, type, bar ? 30 : 10, bar ? 30 : 10, tag));
        }
        var plan = PlanOf(items, R8, out _, out _);
        var types = plan.Bays.Where(b => b.Type != null).Select(b => b.Type).Distinct().ToList();
        System.Console.WriteLine($"  look stock plan: {string.Join(", ", plan.Bays.Where(b => b.Type != null).GroupBy(b => b.Type).Select(g => g.Key + " " + g.Sum(b => b.Cells.Count) + " cells"))}");
        var pile = plan.Bays.Where(b => b.Type == CabinetFamilies.BarPile).SelectMany(b => b.Cells).ToList();
        Check(types.Contains(CabinetFamilies.BottleShelf) && types.Contains(CabinetFamilies.TrayShelf) && types.Contains(CabinetFamilies.BarPile)
              && types.Contains(CabinetFamilies.FoodBoard) && types.Contains(CabinetFamilies.FoodHooks) && types.Contains(CabinetFamilies.QuiverShelf),
            "RULE look stock: the plan draws bottle crates, trinket trays, a bar pile, food boards, the meat rail and quiver tubs");
        Check(pile.Any(c => BarStack.Courses(c.Models) >= 2), $"RULE look stock: a bar pile shows a second course (bars a cell: {string.Join(",", pile.Select(c => c.Models))})");
        string cmd = System.IO.File.ReadAllText(R4Tests.Src("Commands.cs"));
        int run = cmd.IndexOf("public override void Run(string[] args, Terminal context)", cmd.IndexOf("class FillCommand"));
        Check(run > 0 && cmd.IndexOf("if (!Dev.Gate(Name, context)) return;", run) > run && cmd.IndexOf("if (!Dev.Gate(Name, context)) return;", run) < cmd.IndexOf("Logic.LookStock.Word", run)
              && cmd.Contains("FillLook(inv, missing,"), "RULE look stock: behind the dev switch (the gate comes first in the fill command)");
    }

    // Step 4: the dev-only hung line names a dark material: colour, texture, skinned (bind pose), mirrored.
    static void HungLog(Action<bool, string> Check)
    {
        string dark = SizeLog.HungMat("ArmorPadded_mat", "Custom/Creature", null, true, 0.05f, 0.04f, 0.03f, true, false);
        string lit = SizeLog.HungMat("ArmorVest_mat", "Custom/Creature", "vest_d", true, 0.9f, 0.6f, 0.3f, false, true);
        Check(dark == "ArmorPadded_mat/Custom/Creature (no texture; colour 0.05,0.04,0.03 DARK; skinned, bind pose)", "RULE hung log: a dark untextured skinned part is named as such [" + dark + "]");
        Check(lit == "ArmorVest_mat/Custom/Creature (texture vest_d; colour 0.90,0.60,0.30; mirrored)", "RULE hung log: a lit textured part, mirrored [" + lit + "]");
        Check(SizeLog.Dark(0.19f, 0.1f, 0.1f) && !SizeLog.Dark(0.21f, 0.0f, 0.0f) && SizeLog.HungMat(null, null, "", false, 0, 0, 0, false, false) == "none/? (no texture; no colour)", "RULE hung log: DARK under 0.2 on the brightest channel; missing values said plainly");
        string look = System.IO.File.ReadAllText(R4Tests.Src("Display/ItemLook.cs"));
        Check(look.Contains("SizeLog.HungMat(") && look.Contains("look.Skinned.Add(r is SkinnedMeshRenderer);") && look.Contains("if (hang && face && Plugin.DevCommandsOn && hungSaid.Add(Prefab))"),
            "hung log glue: dev only, once a kind, each material described");
    }

    static ItemFacts F(string prefab, string type, int stack = 1, int max = 1, params string[] tags)
    {
        var f = new ItemFacts { Prefab = prefab, Token = "$item_" + prefab.ToLowerInvariant(), Type = type, Stack = stack, MaxStack = max, Quality = 1 };
        foreach (var t in tags) f.Tags.Add(t);
        return f;
    }
    static DisplayIndex Index(IEnumerable<ItemFacts> items) { var i = new DisplayIndex(SectionTable.Default()); i.Rebuild(items); return i; }
    public const Combined R7 = R7Tests.R7;
    public const Combined R8 = R7 | Combined.Food | Combined.Arrows;

    // Food and arrows as the live warehouse's loose shelves hold them (round 7's count: 27 food kinds, 12 arrows and bombs): many kinds
    // of one or two stacks, around the round 7 fixture.
    public static List<ItemFacts> Food()
    {
        var L = R7Tests.Loose();
        string[] meals = { "SerpentStew", "FishWraps", "BloodPudding", "Bread", "LoxPie", "MeatPlatter", "HoneyGlazedChicken", "MisthareSupreme", "Salad", "MushroomOmelette", "QueensJam", "TurnipStew" };
        for (int i = 0; i < meals.Length; i++) for (int k = 0; k <= i % 2; k++) L.Add(F(meals[i], "Consumable", 5, 10, "meal"));
        string[] meat = { "RawMeat", "DeerMeat", "NeckTail", "LoxMeat", "WolfMeat", "SerpentMeat", "CookedMeat", "CookedDeerMeat", "Sausages", "XY_BearSausage" };
        for (int i = 0; i < meat.Length; i++) for (int k = 0; k <= i % 2; k++) L.Add(F(meat[i], "Consumable", 10, 20, "meat"));
        string[] fish = { "Fish1", "Fish2", "FishCooked", "FishAnglerRaw" };
        for (int i = 0; i < fish.Length; i++) L.Add(F(fish[i], "Fish", 1, 1));
        string[] pantry = { "BarleyFlour", "BreadDough", "SpiceForests", "XY_RyeFlour" };
        for (int i = 0; i < pantry.Length; i++) L.Add(F(pantry[i], "Material", 10, 20));
        string[] arrows = { "ArrowWood", "ArrowFlint", "ArrowBronze", "ArrowIron", "ArrowFire", "ArrowPoison", "ArrowSilver", "ArrowObsidian", "BoltBone", "BoltIron", "XY_ArrowRunic" };
        for (int i = 0; i < arrows.Length; i++) for (int k = 0; k <= i % 2; k++) L.Add(F(arrows[i], "Ammo", 100, 100));
        L.Add(F("BombOoze", "Consumable", 5, 10));
        return L;
    }

    static UnitPlan PlanOf(List<ItemFacts> items, Combined on, out List<Rack> runs, out DisplayIndex idx) => R7Tests.PlanOf(items, on, out runs, out idx);
    static readonly string[] FoodIds = { CabinetFamilies.FoodBoard, CabinetFamilies.FoodHooks, CabinetFamilies.QuiverShelf };

    // Step 3: which vessel a food or arrow kind takes: SECTION first, then a name pattern; modded names fall in.
    static void FoodClass(Action<bool, string> Check)
    {
        Check(CombinedKinds.FoodVessel("meat", "RawMeat") == CabinetFamilies.FoodHooks && CombinedKinds.FoodVessel("meat", "XY_ElkHaunch") == CabinetFamilies.FoodHooks
              && CombinedKinds.FoodVessel("fish", "Fish3") == CabinetFamilies.FoodHooks && CombinedKinds.FoodVessel("meals", "Sausages") == CabinetFamilies.FoodHooks
              && CombinedKinds.FoodVessel("meat", "XY_BearSausage") == CabinetFamilies.FoodHooks,
            "RULE food: raw meat and fish (a modded haunch too) and every sausage hang from the rail");
        Check(CombinedKinds.FoodVessel("meat", "CookedLoxMeat") == CabinetFamilies.FoodBoard && CombinedKinds.FoodVessel("fish", "FishCooked") == CabinetFamilies.FoodBoard
              && CombinedKinds.FoodVessel("meals", "SerpentStew") == CabinetFamilies.FoodBoard && CombinedKinds.FoodVessel("meals", "XY_HoneyCake") == CabinetFamilies.FoodBoard,
            "RULE food: cooked meat and fish and every meal (modded too) lie on a board");
        Check(CombinedKinds.FoodVessel("pantry", "BarleyFlour") == CabinetFamilies.TubShelf && CombinedKinds.FoodVessel("pantry", "XY_RyeFlour") == CabinetFamilies.TubShelf,
            "RULE food: flour, spices and dough sit in a tub (a basket)");
        Check(CombinedKinds.FoodVessel("bombs", "BombOoze") == null && CombinedKinds.FoodVessel("produce", "Raspberry") == null && CombinedKinds.FoodVessel("meads", "MeadTasty") == null && CombinedKinds.FoodVessel("meat", null) == null,
            "RULE food: bombs, produce and meads are not food vessels' (their own rules)");
        Check(CombinedKinds.IsArrow("ammo", "ArrowWood") && CombinedKinds.IsArrow("ammo", "XY_ArrowRunic") && CombinedKinds.IsArrow("ammo", "BoltIron") && !CombinedKinds.IsArrow("bombs", "BombOoze") && !CombinedKinds.IsArrow("materials", "ArrowWood"),
            "RULE arrows: the ammo SECTION (a modded arrow, bolts) stands in quiver tubs; bombs never");
        Check(CabinetFamilies.ForCombined("ArrowWood", "ammo", Combined.Arrows) == CabinetFamilies.QuiverShelf && CabinetFamilies.ForCombined("ArrowWood", "ammo", R7) == null
              && CabinetFamilies.WithAlt(CabinetFamilies.Larder, Combined.Food, "meat", "RawMeat") == "larder+foodhooks" && CabinetFamilies.WithAlt(CabinetFamilies.Larder, R7, "meat", "RawMeat") == CabinetFamilies.Larder
              && CabinetFamilies.WithAlt(CabinetFamilies.Larder, Combined.Food, "meals", "Bread") == "larder+foodboard" && CabinetFamilies.WithAlt(CabinetFamilies.Larder, Combined.Food, "pantry", "BarleyFlour") == "larder+tubshelf",
            "RULE switches: arrows only with Arrow tubs on; food is the larder's second choice only with Food vessels on");
        var ids = FoodIds.Select(UnitTypes.Get).ToList();
        Check(ids.All(u => FoodIds.Contains(u.Id) && u.Cabinet && u.Fill && u.CellsPerLevel == 4 && u.MinModels >= 2 && FamilyShelf.IsFamily(u.Arrange)) && UnitTypes.Get(CabinetFamilies.QuiverShelf).MinModels == 3,
            "RULE food and arrow shelves: four kinds a level, filled, never one copy alone (a quiver at least three arrows)");
    }

    static void FoodPlan(Action<bool, string> Check)
    {
        var items = Food();
        var off = PlanOf(items, R7, out var runs, out var idx);
        var on = PlanOf(items, R8, out _, out var idx8);
        Func<string, bool> food = s => s == "meals" || s == "meat" || s == "fish" || s == "pantry" || s == "ammo";
        int looseOff = off.Bays.Where(b => b.Type == UnitTypes.Shelf && b.SectionId != null && food(b.SectionId.Split('/')[0])).Sum(b => b.Cells.Count);
        int looseOn = on.Bays.Where(b => b.Type == UnitTypes.Shelf && b.SectionId != null && food(b.SectionId.Split('/')[0])).Sum(b => b.Cells.Count);
        System.Console.WriteLine($"  food and arrows (Food fixture, warehouse): loose shelf cells {looseOff} -> {looseOn}; bays used {off.Bays.Count(b => b.Type != null)} -> {on.Bays.Count(b => b.Type != null)}; not shown {off.NotShownKinds} -> {on.NotShownKinds}");
        foreach (var id in FoodIds.Concat(new[] { CabinetFamilies.Larder, CabinetFamilies.TubShelf, UnitTypes.Shelf }))
            System.Console.WriteLine($"    {id}: bays {off.Bays.Count(b => b.Type == id)} -> {on.Bays.Count(b => b.Type == id)}, cells {off.Bays.Where(b => b.Type == id).Sum(b => b.Cells.Count)} -> {on.Bays.Where(b => b.Type == id).Sum(b => b.Cells.Count)}");
        var infos = ShelfLayout.BayInfos(runs);
        foreach (var bu in on.Bays.Where(b => FoodIds.Contains(b.Type)))
        {
            var pl = ShelfLayout.CellPlace(ShelfLayout.Places(runs), infos[bu.Bay], 4, 0, 0.9f);
            System.Console.WriteLine($"    where: {bu.Type} bay {bu.Bay} (rack {infos[bu.Bay].RackIndex}) first hole at x {pl.Cx:F1} z {pl.Cz:F1} m (+z = door), {bu.Cells.Count} kinds");
        }
        int larderOff = off.Bays.Where(b => b.Type == CabinetFamilies.Larder).Sum(b => b.Cells.Count), larderOn = on.Bays.Where(b => b.Type == CabinetFamilies.Larder).Sum(b => b.Cells.Count);
        Check(looseOff >= 10 && looseOn <= looseOff / 4 && larderOn < larderOff, $"RULE food and arrows: loose shelf cells and one-kind larder rows mostly go into vessels (shelf {looseOff} -> {looseOn}, larder {larderOff} -> {larderOn})");
        Check(FoodIds.All(id => on.Bays.Any(b => b.Type == id)), "RULE food and arrows: the warehouse draws food boards, a meat rail and quiver tubs");
        Check(!off.Bays.Any(b => FoodIds.Contains(b.Type)), "RULE switches off: no food or arrow vessel at all (round 7's plan)");
        Check(on.NotShownKinds <= off.NotShownKinds && on.Bays.Count(b => b.Type != null) <= off.Bays.Count(b => b.Type != null), $"RULE never worse: not shown {off.NotShownKinds} -> {on.NotShownKinds}, no more bays");
        Check(on.Bays.Where(b => FoodIds.Contains(b.Type)).SelectMany(b => b.Cells).All(c => c.Models >= 2)
              && on.Bays.Where(b => b.Type == CabinetFamilies.QuiverShelf).SelectMany(b => b.Cells).All(c => c.Models >= 3),
            "RULE food and arrows: never one copy alone; a quiver shows at least three arrows");
        // A bomb stays where it was.
        Check(on.Bays.Where(b => b.Type != null).SelectMany(b => b.Cells.Select(c => (b.Type, c.Prefab))).Where(x => x.Prefab == "BombOoze").All(x => !FoodIds.Contains(x.Type)), "RULE bombs stay as they are");
        // Bulk keeps its larder (a few food kinds of many stacks).
        var bulk = new List<ItemFacts>(); foreach (var n in new[] { "CookedMeat", "RawMeat", "SerpentStew" }) for (int k = 0; k < 40; k++) bulk.Add(F(n, "Consumable", 20, 20, n == "SerpentStew" ? "meal" : "meat"));
        var (s, w, h, d, top) = UnitTests.Sizes[1];
        var bp = UnitPlanner.Plan(Index(bulk), ShelfLayout.Runs(s, w, h, d), top, 1, top, ShownRules.CabinetLookup(true, null, true, true, true, true, R8));
        Check(bp.Bays.Any(b => b.Type == CabinetFamilies.Larder) && !bp.Bays.Any(b => b.Type == CabinetFamilies.FoodBoard || b.Type == CabinetFamilies.FoodHooks),
            "RULE bulk food keeps its larder (three kinds of 40 stacks)");
        var table = PickTableBuild.From(on, ShelfLayout.BayInfos(runs), ShelfLayout.Places(runs), idx8);
        Check(table.Boxes.Count == on.Bays.Sum(b => b.Cells.Count), $"RULE label: one pick box per cell ({table.Boxes.Count})");
        // Counts: the food fixture's warehouse, and the generic full warehouse.
        var a = R7Tests.CountsOf(off, runs, s = UnitTests.Sizes[2].s, UnitTests.Sizes[2].w, UnitTests.Sizes[2].h, UnitTests.Sizes[2].d);
        var b2 = R7Tests.CountsOf(on, runs, UnitTests.Sizes[2].s, UnitTests.Sizes[2].w, UnitTests.Sizes[2].h, UnitTests.Sizes[2].d);
        int ra = a.parts + a.cellParts + a.copies + a.lamps, rb = b2.parts + b2.cellParts + b2.copies + b2.lamps;
        System.Console.WriteLine($"  counts full warehouse (Food fixture): furniture {a.parts} -> {b2.parts}, cell parts {a.cellParts} -> {b2.cellParts}, copies {a.copies} -> {b2.copies}, lamps {a.lamps} -> {b2.lamps}; renderers (floor) {ra} -> {rb} ({(rb - ra) * 100.0 / Math.Max(1, ra):F1} %)");
        Check(rb <= ra * 1.25, $"RULE frame cost: a warehouse of small food and arrow families rises at most 25 % ({ra} -> {rb})");
        var (s2, w2, h2, d2, top2) = UnitTests.Sizes[2];
        var vi = Index(UnitTests.Variety(top2)); var r0 = ShelfLayout.Runs(s2, w2, h2, d2);
        var v0 = UnitPlanner.Plan(vi, r0, top2, 1, top2, ShownRules.CabinetLookup(true, null, true, true, true, true, R7));
        var v1 = UnitPlanner.Plan(vi, r0, top2, 1, top2, ShownRules.CabinetLookup(true, null, true, true, true, true, R8));
        var c0 = R7Tests.CountsOf(v0, r0, s2, w2, h2, d2); var c1 = R7Tests.CountsOf(v1, r0, s2, w2, h2, d2);
        int x0 = c0.parts + c0.cellParts + c0.copies + c0.lamps, x1 = c1.parts + c1.cellParts + c1.copies + c1.lamps;
        System.Console.WriteLine($"  counts full warehouse (Variety {top2} stacks): renderers (floor) {x0} -> {x1} ({(x1 - x0) * 100.0 / Math.Max(1, x0):F1} %), not shown {v0.NotShownKinds} -> {v1.NotShownKinds}");
        foreach (var one in new[] { Combined.Food, Combined.Arrows })
        {
            var vx = UnitPlanner.Plan(vi, r0, top2, 1, top2, ShownRules.CabinetLookup(true, null, true, true, true, true, R7 | one));
            var cx = R7Tests.CountsOf(vx, r0, s2, w2, h2, d2);
            System.Console.WriteLine($"    only {one}: renderers {cx.parts + cx.cellParts + cx.copies + cx.lamps} (furniture {cx.parts}, cell parts {cx.cellParts}, copies {cx.copies}), not shown {vx.NotShownKinds}, bays {string.Join(",", vx.Bays.Where(b => b.Type != null).GroupBy(b => b.Type).Select(g => g.Key + ":" + g.Count()))}");
        }
        // The generic fixture holds 300 one-stack ammo kinds (one kind in eight): quiver tubs hold four kinds a level where the shelf held
        // two, so kinds that had no place are shown, each as a tub and three arrows instead of one loose copy. The rise is bounded per kind:
        // at most a tub and ModelsFull arrows for every ammo kind in a quiver, and the rest of the warehouse within 15 %.
        int quiverKinds = v1.Bays.Where(b => b.Type == CabinetFamilies.QuiverShelf).Sum(b => b.Cells.Count);
        int perKind = 1 + UnitTypes.Get(CabinetFamilies.QuiverShelf).ModelsFull;
        System.Console.WriteLine($"    generic warehouse: {quiverKinds} ammo kinds in quivers; kinds shown {v0.NotShownKinds - v1.NotShownKinds} more; bound {x0} x 1.15 + {quiverKinds} x {perKind}");
        Check(x1 <= x0 * 1.15 + quiverKinds * perKind && v1.NotShownKinds <= v0.NotShownKinds, $"RULE frame cost: the generic full warehouse rises at most 15 % plus a tub and its arrows per quivered kind ({x0} -> {x1}), never worse");
    }

    // Every vessel part and copy of the three new arrangements inside its cell over every size; seeded; not a grid; meat hangs from
    // the rail (top within HungDrop under the rail's underside, centred on the rail's line); arrows stand with their feet in the tub.
    static void FoodGeometry(Action<bool, string> Check)
    {
        foreach (var id in FoodIds)
        {
            var t = UnitTypes.Get(id); string arr = t.Arrange;
            bool inside = true, same = true, hung = true, inTub = true; string why = null; int poses = 0;
            var places = new HashSet<string>(); var turns = new HashSet<int>();
            foreach (var (s, w, h, d, top) in UnitTests.Sizes)
            {
                var runs = ShelfLayout.Runs(s, w, h, d); var infos = ShelfLayout.BayInfos(runs); var pls = ShelfLayout.Places(runs); var st = Layout.StyleOf(s);
                foreach (var bi in infos)
                {
                    var run = runs[bi.RackIndex];
                    var bparts = UnitTypes.BayParts(t, run, bi.Bay - infos.First(x => x.RackIndex == bi.RackIndex).Bay, st);
                    for (int cell = 0; cell < UnitTypes.CellsPerBay(t, run.Levels); cell++)
                    {
                        var p = ShelfLayout.CellPlace(pls, bi, t.CellsPerLevel, cell, t.CellFillH);
                        float bx = p.Sx, by = p.Sy, bz = p.Sz;
                        if (!FamilyShelf.FullCell(arr)) { bx *= 0.9f; by *= 0.9f; bz *= 0.9f; }
                        bool ax = CabinetArrange.RunAlongX(p.Yaw);
                        foreach (var kind in new[] { "RawMeat", "Bread", "ArrowWood", "XY_Q" })
                        {
                            uint seed = ScrollRack.Seed(kind, bi.Bay, cell);
                            var ves = FamilyShelf.Vessel(arr, bx, by, bz, p.Yaw, seed);
                            foreach (var v in ves) if (!In(v.Cx, v.Cy, v.Cz, v.Sx, v.Sy, v.Sz, bx, by, bz)) { inside = false; why = $"{id} vessel {s} cell {cell}"; }
                            for (int n = 1; n <= t.ModelsFull; n++)
                            {
                                var a = FamilyShelf.Copies(arr, n, bx, by, bz, p.Yaw, seed); var b2 = FamilyShelf.Copies(arr, n, bx, by, bz, p.Yaw, seed);
                                if (a.Count != n) { inside = false; why = $"{id} {a.Count} of {n}"; }
                                for (int k = 0; k < a.Count; k++)
                                {
                                    var q = a[k]; poses++;
                                    if (!In(q.Cx, q.Cy, q.Cz, q.Sx, q.Sy, q.Sz, bx, by, bz)) { inside = false; why = $"{id} copy {k}/{n} {s} cell {cell}"; }
                                    if (q.Cx != b2[k].Cx || q.Cz != b2[k].Cz || q.Yaw != b2[k].Yaw) same = false;
                                    if (n == 1) { places.Add($"{q.Cx:F3},{q.Cz:F3}"); turns.Add((int)Math.Round(q.Yaw)); }
                                    if (arr == FamilyShelf.Hooks)
                                    {
                                        // The rail in footprint space; the copy's top under its underside, the copy across the rail's line.
                                        float qx = p.Cx + q.Cx, qz = p.Cz + q.Cz, qtop = p.Cy + q.Cy + q.Sy / 2f;
                                        bool onRail = bparts.Any(r => r.Fit == Fit.Panel && Math.Abs(r.Sy - FamilyShelf.RailT) < 1e-4f
                                            && qtop <= r.Cy - r.Sy / 2f + 1e-4f && qtop >= r.Cy - r.Sy / 2f - FamilyShelf.HungDrop - 1e-4f
                                            && Math.Abs((ax ? r.Cz : r.Cx) - (ax ? qz : qx)) <= (ax ? q.Sz : q.Sx) / 2f
                                            && Math.Abs((ax ? r.Cx : r.Cz) - (ax ? qx : qz)) <= (ax ? r.Sx : r.Sz) / 2f);
                                        if (!onRail) { hung = false; why = $"{id} copy {k}/{n} {s} bay {bi.Bay} cell {cell}: top {qtop:F3} at ({qx:F2},{qz:F2}) not under a rail; rails " + string.Join(" ", bparts.Where(r => Math.Abs(r.Sy - FamilyShelf.RailT) < 1e-4f).Select(r => $"({r.Cx:F2},{r.Cy - r.Sy / 2f:F3},{r.Cz:F2} {r.Sx:F2}x{r.Sz:F2})")); }
                                    }
                                    if (arr == FamilyShelf.Quiver)
                                    {
                                        var tub = ves[0];
                                        float dx = q.Cx - tub.Cx, dz = q.Cz - tub.Cz;
                                        if (Math.Sqrt(dx * dx + dz * dz) + q.Sx / 2f > tub.Sx / 2f + 1e-4f || q.Cy - q.Sy / 2f > tub.Cy + tub.Sy / 2f - 0.05f || q.Sy < 2f * tub.Sy * 0.8f)
                                        { inTub = false; why = $"{id} arrow {k}/{n} not standing in the tub"; }
                                    }
                                }
                            }
                        }
                    }
                }
            }
            Check(inside, $"RULE {id}: every vessel part and copy inside its cell over shed, storehouse, warehouse ({poses} poses)" + (inside ? "" : " [" + why + "]"));
            Check(same, $"RULE {id}: seeded, the same pose on every call");
            Check(places.Count > 50 && turns.Count > 10, $"RULE {id}: not a grid ({places.Count} places, {turns.Count} turns of a lone copy)");
            if (arr == FamilyShelf.Hooks) Check(hung, "RULE meat rail: every hung copy hangs from the rail (top just under it, across its line)" + (hung ? "" : " [" + why + "]"));
            if (arr == FamilyShelf.Quiver) Check(inTub, "RULE quiver: every arrow stands in its tub (its whole width inside the mouth), feet inside, taller than the tub" + (inTub ? "" : " [" + why + "]"));
        }
        // Furniture: the meat rail is one thin rail a level under the board above (and a lid board on top); vanilla names.
        var (s3, w3, h3, d3, _) = UnitTests.Sizes[2];
        var r3 = ShelfLayout.Runs(s3, w3, h3, d3); var st3 = Layout.StyleOf(s3);
        foreach (var id in FoodIds)
        {
            var parts = UnitTypes.BayParts(UnitTypes.Get(id), r3[0], 0, st3);
            int lv = r3[0].Levels, boards = r3[0].Outside ? lv : lv - 1;
            int want = 2 + boards + (id == CabinetFamilies.FoodHooks ? lv + 1 : 0);
            Check(parts.Count == want && parts.All(x => Layout.Parts.Contains(x.Name)), $"RULE {id}: {parts.Count} furniture parts a bay (want {want}), vanilla names");
        }
        Check(FamilyShelf.Hung(FamilyShelf.Hooks) && FamilyShelf.Hung(FamilyShelf.Quiver) && !FamilyShelf.Hung(FamilyShelf.Board) && !FamilyShelf.Hung(FamilyShelf.Tub), "RULE: meat hangs, arrows stand up longest axis vertical; food on a board lies");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        Check(pres.Contains("combined |= Combined.Food") && pres.Contains("combined |= Combined.Arrows") && pres.Contains("FamilyShelf.Hung(type.Arrange)") && pres.Contains("FamilyShelf.FullCell(type.Arrange)"),
            "food glue: switches read, hung and full-cell arrangements drawn as planned");
    }

    static bool In(float cx, float cy, float cz, float sx, float sy, float sz, float bx, float by, float bz)
        => Math.Abs(cx) + sx / 2f <= bx / 2f + 1e-4f && Math.Abs(cy) + sy / 2f <= by / 2f + 1e-4f && Math.Abs(cz) + sz / 2f <= bz / 2f + 1e-4f;

    // Step 2: every tag lies on its backing plate, and every plate hangs from a board of the rack (the next level's or the lid), over
    // every hole of every size, both facings; the plate stays clear of the dividers, above the rolls, and never reaches the aisle.
    static void Tags(Action<bool, string> Check)
    {
        bool onPlate = true, plateOnWood = true, clear = true, above = true, notOut = true; string why = null; int n = 0;
        var t = UnitTypes.Get(CabinetFamilies.ScrollRack);
        var alongs = new HashSet<int>();
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d); var infos = ShelfLayout.BayInfos(runs); var places = ShelfLayout.Places(runs); var st = Layout.StyleOf(s);
            foreach (var bi in infos)
            {
                var run = runs[bi.RackIndex];
                var parts = UnitTypes.BayParts(t, run, bi.Bay - infos.First(x => x.RackIndex == bi.RackIndex).Bay, st).Where(x => x.Fit == Fit.Panel).ToList();
                for (int cell = 0; cell < UnitTypes.CellsPerBay(t, run.Levels); cell++)
                {
                    var p = ShelfLayout.CellPlace(places, bi, t.CellsPerLevel, cell, t.CellFillH);
                    bool topLevel = cell / ScrollRack.Holes == run.Levels - 1;
                    uint seed = ScrollRack.Seed("PT_HallRoom_A" + cell, bi.Bay, cell);
                    var (tag, pl) = ScrollRack.TagOnPlate(p.Sx, p.Sy, p.Sz, p.Yaw, seed, ScrollRack.CeilAbove(topLevel));
                    n++;
                    bool ax = CabinetArrange.RunAlongX(p.Yaw);
                    double rr = p.Yaw * Math.PI / 180.0; float f = ax ? (float)Math.Round(Math.Cos(rr)) : (float)Math.Round(Math.Sin(rr));
                    // The tag: in front of the plate's front face by at most 4 mm, its tilted square inside the plate's face.
                    float plateFront = (ax ? pl.Cz + f * pl.Sz / 2f : pl.Cx + f * pl.Sx / 2f) * f;
                    float tagC = (ax ? tag.Cz : tag.Cx) * f;
                    float half = ScrollRack.TagHalf(tag.Sx);
                    float tagAlong = ax ? tag.Cx : tag.Cz, plAlong = ax ? pl.Cx : pl.Cz, plW = ax ? pl.Sx : pl.Sz;
                    alongs.Add((int)Math.Round(tagAlong * 1000));
                    if (tagC < plateFront - 1e-5f || tagC - plateFront > 0.004f || Math.Abs(tagAlong - plAlong) + half > plW / 2f + 1e-4f || Math.Abs(tag.Cy - pl.Cy) + half > pl.Sy / 2f + 1e-4f || Math.Abs(tag.Tilt) > ScrollRack.TagTilt + 1e-3f)
                    { onPlate = false; why = $"{s} bay {bi.Bay} cell {cell}: tag {tagC - plateFront:F4} m off the plate"; }
                    // The plate's top meets the underside of a panel (a level board or the lid) that covers it, in footprint space.
                    float px = p.Cx + pl.Cx, pz = p.Cz + pl.Cz, ptop = p.Cy + pl.Cy + pl.Sy / 2f;
                    bool hung = parts.Any(b => Math.Abs((b.Cy - b.Sy / 2f) - ptop) < 1e-3f && b.Sy <= ShelfLayout.BoardT + 1e-4f
                        && Math.Abs(b.Cx - px) + pl.Sx / 2f <= b.Sx / 2f + 1e-3f && Math.Abs(b.Cz - pz) + pl.Sz / 2f <= b.Sz / 2f + 1e-3f);
                    if (!hung) { plateOnWood = false; why = $"{s} bay {bi.Bay} cell {cell}: plate top {ptop:F3} under no board"; }
                    // Clear of the dividers (inside its hole along the run), never past the rack's front (nothing in the aisle).
                    float wAlong = ax ? p.Sx : p.Sz, depth = ax ? p.Sz : p.Sx;
                    if (Math.Abs(plAlong) + plW / 2f > wAlong / 2f - UnitTypes.DividerT / 2f + 1e-4f) { clear = false; why = $"plate into a divider {s} cell {cell}"; }
                    if (tagC + 1e-4f > depth / 2f) { notOut = false; why = $"tag past the rack front {s} cell {cell}"; }
                    // Above the highest pile of rolls a hole can show.
                    float topRoll = ScrollRack.RollParts(ScrollRack.RollMax, p.Sx, p.Sy, p.Sz, p.Yaw, seed).SelectMany(r => Layout.Corners(r)).Max(c => c.y);
                    if (pl.Cy - pl.Sy / 2f < topRoll) { above = false; why = $"plate bottom under the rolls {s} cell {cell}"; }
                }
            }
        }
        Check(onPlate, $"RULE tags: every tag lies flat on its backing plate, inside its face ({n} holes)" + (onPlate ? "" : " [" + why + "]"));
        Check(plateOnWood, "RULE tags: every backing plate hangs from the board above its hole (a level board or the rack's lid)" + (plateOnWood ? "" : " [" + why + "]"));
        Check(clear && notOut, "RULE tags: plates clear of the dividers, tags never past the rack's front" + (clear && notOut ? "" : " [" + why + "]"));
        Check(above, "RULE tags: the plate hangs above the highest pile of rolls" + (above ? "" : " [" + why + "]"));
        Check(alongs.Count > 20, $"RULE tags: the plates sit at seeded places along their holes ({alongs.Count} places)");
        Check(ScrollRack.TagHalf(ScrollRack.TagS) * 2f + 2f * ScrollRack.PlateMargin > ScrollRack.TagS && ScrollRack.PlateT > 0f && ScrollRack.PlateT < 0.03f, "RULE tags: the plate is thin and larger than the tilted tag");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        Check(pres.Contains("ScrollRack.TagOnPlate(p.Sx, p.Sy, p.Sz, p.Yaw, rs, ScrollRack.CeilAbove(c.Cell / ScrollRack.Holes == run.Levels - 1))") && pres.Contains("StorageStructures.Models.PlacePart(cell.transform, rolls.Count, tp.plate)"),
            "tag glue: the presenter draws each tag on its plate, hung from the board above (the lid on top)");
    }

    // Step 1: the rolls are a warm, matt parchment, one material shared by every roll, no borrowed item material.
    static void Parchment(Action<bool, string> Check)
    {
        Check(Math.Abs(ScrollRack.ParchR - 0.80f) < 0.03f && Math.Abs(ScrollRack.ParchG - 0.70f) < 0.03f && Math.Abs(ScrollRack.ParchB - 0.50f) < 0.03f
              && ScrollRack.ParchR > ScrollRack.ParchG && ScrollRack.ParchG > ScrollRack.ParchB,
            $"RULE parchment: a warm mid tint about (0.80, 0.70, 0.50), not near white ({ScrollRack.ParchR}, {ScrollRack.ParchG}, {ScrollRack.ParchB})");
        var ramp = ScrollRack.Ramp();
        bool ends = ramp.Length == ScrollRack.RampRows && ScrollRack.RampRows >= 4
            && ramp[0][0] < ramp[1][0] && ramp[ramp.Length - 1][0] < ramp[ramp.Length - 2][0]
            && Enumerable.Range(1, ramp.Length - 2).All(i => ramp[i][0] == ScrollRack.ParchR && ramp[i][1] == ScrollRack.ParchG && ramp[i][2] == ScrollRack.ParchB)
            && ramp.All(c => c.All(v => v > 0f && v <= 0.85f));
        Check(ends && ScrollRack.EndDark > 0.5f && ScrollRack.EndDark < 0.95f, "RULE parchment: the ramp is the tint with darker ends, nothing brighter than 0.85");
        Check(ScrollRack.RollShaderFrom == Layout.FallbackRoof && Layout.Parts.Contains(ScrollRack.RollShaderFrom), "RULE parchment: the shader is the shelf board's (a vanilla part the racks use)");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        int roll = pres.IndexOf("int Roll(Transform parent"), end = pres.IndexOf("// The one measurement log line");
        string body = roll >= 0 && end > roll ? pres.Substring(roll, end - roll) : "";
        Check(body.Length > 0 && pres.Contains("static Material rollMat;") && body.Contains("mr.sharedMaterial = rollMat;") && !body.Contains("SetPropertyBlock")
              && System.Text.RegularExpressions.Regex.Matches(pres, "new Material\\(").Count == 4 && pres.Contains("name = \"sstruct_cloth_base\"") && pres.Contains("new Material(from) { name = name }") && body.Contains("name = \"sstruct_parchment\""),
            "RULE parchment: ONE material made once and shared by every roll; no property block per roll (the other three material sites are the cloth base, the bounded per-kind cloths and the still copy of a door's own material, one a material)");
        Check(body.Contains("DisableKeyword(\"_EMISSION\")") && body.Contains("_EmissionColor") && body.Contains("ShaderPropertyType.Texture") && !body.Contains("ItemLook.Get"),
            "RULE parchment: emission off, every borrowed texture cleared, no item's material borrowed");
    }
}
