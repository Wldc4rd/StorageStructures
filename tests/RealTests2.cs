// real-r2 step 2: the drawn-size cap per place (SizeCap.Apply), the boxed presentation for many kinds sharing one big model
// (SizeCap.Boxed, BoxParts, SampleBox), the switch (off = no cap, nothing boxed; the plan never sees either), never worse, and the
// label naming every boxed cell. The numbers below are the MEASURED ones from a full warehouse's size log (252 kinds).
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class RealTests2
{
    static ItemFacts F(string prefab, string type, int stack = 1, int max = 1, params string[] tags)
    {
        var f = new ItemFacts { Prefab = prefab, Token = "$item_" + (prefab ?? "x").ToLowerInvariant(), Type = type, Stack = stack, MaxStack = max };
        foreach (var t in tags) f.Tags.Add(t);
        return f;
    }
    static DisplayIndex Index(IEnumerable<ItemFacts> items) { var i = new DisplayIndex(SectionTable.Default()); i.Rebuild(items); return i; }
    static bool Near(float a, float b) => Math.Abs(a - b) < 1e-4f;

    // The measured shared signatures (prefab, extents): 39 hall-room tokens = the Stone model; 5 armour chests; 3 helmets; 10 jewels (small); 5 maps (thin).
    public static readonly (string prefab, float bx, float by, float bz)[] Measured = Build();
    static (string, float, float, float)[] Build()
    {
        var L = new List<(string, float, float, float)>();
        foreach (var n in new[] { "Armory_Forest", "Armory_Mist", "Armory_Mountain", "Armory_Plains", "Armory_Swamp", "BossRoom_Brenna", "BossRoom_Geirrhafa", "BossRoom_Meadows", "BossRoom_Mountain", "BossRoom_Swamp", "BossRoom_ZilThungr",
            "Burial_Forest", "Burial_Mountain", "Burial_Plains", "Cartographer_Forest", "Cartographer_Meadows", "Cartographer_Mountain", "Cartographer_Plains", "Cartographer_Swamp", "Forge_Forest", "Forge_Mist", "Forge_Mountain", "Forge_Plains", "Forge_Swamp",
            "Gemcutter_Forest", "Gemcutter_Mist", "Gemcutter_Mountain", "Gemcutter_Plains", "Gemcutter_Swamp", "OreHall_Forest", "OreHall_Mountain", "OreHall_Plains", "OreHall_Swamp", "Treasury_Forest", "Treasury_Plains", "Treasury_Swamp" })
            L.Add(("PT_HallRoom_" + n, 0.530f, 0.321f, 0.502f));
        foreach (var n in new[] { "BlightHall", "MarinerTomb", "MonolithHall" }) L.Add(("PT_HallRoomU_" + n, 0.530f, 0.321f, 0.502f));
        foreach (var n in new[] { "Frostcaller", "GraveMercenary", "Miner", "Plague", "Sailor" }) L.Add(("Armor" + n + "Chest_DO", 0.564f, 0.272f, 0.589f));
        L.Add(("HelmetTrollLeather", 0.515f, 0.304f, 0.498f)); L.Add(("SwampAssassinHelmet_RtD", 0.515f, 0.304f, 0.498f)); L.Add(("SwampMonkHelmet_RtD", 0.515f, 0.304f, 0.498f));
        foreach (var n in new[] { "RootSeed", "AmberOfTheFirstRoot", "BloodSeal", "ChoirOfTheUnburied", "DuskEye", "MirrorFacet", "StormKnot", "SunSplinter", "TideShell" }) L.Add(("PT_Jewel_" + n, 0.229f, 0.107f, 0.364f));
        L.Add(("PT_GemUncutEffect", 0.229f, 0.107f, 0.364f));
        foreach (var n in new[] { "BlackForest", "Meadows", "Mountain", "Plains", "Swamp" }) L.Add(("PoV_TreasureMap_" + n, 0.540f, 0.072f, 0.098f));
        L.Add(("ArmorMushroomcallerHelmet_DO", 0.394f, 0.382f, 0.433f));   // alone with its signature: never boxed
        L.Add(("Stone", 0.530f, 0.321f, 0.502f));                            // the same model as the hall rooms, but on an ore bin cell, not a shelf
        return L.ToArray();
    }

    public static void Run(Action<bool, string> Check)
    {
        // --- the cap per place ---
        var shelf = SizeCap.Apply(0.54f, 0.45f, 0.45f, "shelf cell", true);
        Check(Near(shelf.x, 0.3348f) && Near(shelf.y, 0.279f) && Near(shelf.z, 0.279f), $"RULE cap shelf: a 0.54 x 0.45 x 0.45 cell box caps at min(0.62 x cell, 0.34) = 0.3348 x 0.279 x 0.279 (got {shelf.x:F3} x {shelf.y:F3} x {shelf.z:F3})");
        // In that box the measured hall-room rock (0.530 x 0.321 x 0.502) fits at 0.279/0.502 = 0.556 -> drawn 0.29 x 0.18 x 0.28 m, a stone a third of the shelf; today 0.45 x 0.27 x 0.43 fills it.
        var rock = ShownOrient.Fit(0.530f, 0.321f, 0.502f, shelf.x, shelf.y, shelf.z, 0f, ShownOrient.MaxNatural);
        Check(rock.Scale < 0.6f && rock.Scale > 0.5f && 0.530f * rock.Scale <= 0.3348f + 1e-4f && 0.321f * rock.Scale <= 0.279f + 1e-4f, $"cap shelf: the measured hall-room rock is drawn at {rock.Scale:F3} (0.848 today), at most 0.335 m long");
        var basket = SizeCap.Apply(0.54f, 0.35f, 0.90f, "basket cell", true);
        Check(Near(basket.x, 0.35f) && Near(basket.y, 0.2275f) && Near(basket.z, 0.35f), $"RULE cap basket: min(0.65 x cell, 0.35): 0.35 x 0.2275 x 0.35 (got {basket.x:F3} x {basket.y:F4} x {basket.z:F3})");
        var bee = ShownOrient.Fit(0.232f, 0.247f, 0.831f, basket.x, basket.y, basket.z, 0f, 1f);
        Check(0.831f * bee.Scale <= 0.35f + 1e-4f, $"cap basket: QueenBee (0.83 m long) is drawn at most 0.35 m (was 0.83)");
        var bar = SizeCap.Apply(0.27f, 0.20f, 0.90f, "metalrack cell", true);
        Check(Near(bar.x, 0.2025f) && Near(bar.y, 0.15f) && Near(bar.z, 0.35f), $"RULE cap metal rack: min(0.75 x cell, 0.35 since real-r3): an ingot 0.62 m long is drawn 0.35 (got {bar.x:F4} x {bar.y:F2} x {bar.z:F2})");
        var crate = SizeCap.Apply(0.27f, 0.35f, 0.45f, "producecrate cell", true);
        Check(Near(crate.x, 0.27f) && Near(crate.y, 0.30f) && Near(crate.z, 0.30f), "RULE cap crate: the heap's sub-box keeps its footprint under 0.3 m, nothing in a crate above 0.3 m");
        foreach (var place in new[] { "weaponrack cell", "gable mount", "rafter segment", "lantern", SizeCap.SamplePlace, "unknown place", null })
        {
            var u = SizeCap.Apply(0.27f, 0.45f, 0.45f, place, true);
            Check(Near(u.x, 0.27f) && Near(u.y, 0.45f) && Near(u.z, 0.45f), $"RULE cap: no cap on '{place ?? "null"}' (weapons along the rails, mounts, rafters, lanterns, the sample; real-r4: hooks now capped, R4Tests)");
        }
        var off = SizeCap.Apply(0.54f, 0.45f, 0.45f, "shelf cell", false);
        Check(Near(off.x, 0.54f) && Near(off.y, 0.45f) && Near(off.z, 0.45f), "RULE cap switch: off = the box untouched (round 1's drawing)");
        var tiny = SizeCap.Apply(0.03f, 0.02f, 0.03f, "shelf cell", true);
        Check(Near(tiny.x, 0.03f) && Near(tiny.y, 0.02f) && Near(tiny.z, 0.03f) && SizeCap.Apply(0.1f, 0.1f, 0.1f, "shelf cell", true).x >= SizeCap.MinCap - 1e-6f, "RULE cap never worse: a box under MinCap is left alone, a cap never goes under MinCap (0.05 m): scale stays > 0, every copy is still drawn");
        Check(SizeCap.Rules.All(r => r.Frac > 0f && r.Frac <= 1f && r.Abs >= (r.Place.StartsWith("tubshelf") || r.Place.StartsWith("trayshelf") || r.Place.StartsWith("bottleshelf") || r.Place.StartsWith("foodboard") || r.Place.StartsWith("foodhooks") ? 0.10f : r.Place.StartsWith("quivershelf") ? 0.07f : StoreUnits.IsType(r.Place.Replace(" cell", "")) ? 0.07f : 0.20f) && r.Abs <= 0.35f && (r.Place.EndsWith(" cell") || r.Place.StartsWith("hook"))) && SizeCap.Rules.Length == 22 + StoreUnits.Types.Length, "cap table: 22 + 18 places (round 12: one per storehouse-store unit, 0.07-0.35 m) (section units: + dresser cell 0.33 m) (real-r8: + food boards, meat rail 0.14 m, quiver tubs 0.07 m across) (real-r7: + tubs, trinket trays, bottle crates at 0.12-0.14 m) (real-r3: + hide rack; real-r4: + bin, rail, hook, hook bunch; tray 0.20; real-r6: + armour pegs, bar pile), fractions in (0, 1], absolutes 0.20..0.35 m");
        var bad = SizeCap.Apply(0f, 0.45f, 0.45f, "shelf cell", true);
        Check(bad.x == 0f && bad.y == 0.45f, "cap: a degenerate box passes through (no throw, no NaN)");

        // --- many kinds, one model ---
        Check(SizeCap.IsBig(0.530f, 0.321f, 0.502f) && SizeCap.IsBig(0.564f, 0.272f, 0.589f) && SizeCap.IsBig(0.515f, 0.304f, 0.498f), "RULE big: the hall-room rock, the armour chest and the helmet signatures are big (longest >= 0.45, second >= 0.25)");
        Check(!SizeCap.IsBig(0.229f, 0.107f, 0.364f) && !SizeCap.IsBig(0.540f, 0.072f, 0.098f) && !SizeCap.IsBig(0.221f, 0.418f, 0.161f), "RULE big: a jewel (0.36 long), a treasure map (0.54 x 0.07 x 0.10) and an upgrader (0.42 x 0.22 x 0.16) are not big");
        Check(SizeCap.Signature(0.530f, 0.321f, 0.502f) == "0.530x0.321x0.502" && SizeCap.Signature(0.5301f, 0.321f, 0.502f) == SizeCap.Signature(0.530f, 0.321f, 0.502f) && SizeCap.Signature(0.531f, 0.321f, 0.502f) != SizeCap.Signature(0.530f, 0.321f, 0.502f), "RULE signature: extents to the millimetre");
        var shelfKinds = Measured.Where(m => m.prefab != "Stone").ToList();
        var boxed = SizeCap.Boxed(shelfKinds, true);
        Check(boxed.Count == 47 && boxed.Count(p => p.StartsWith("PT_HallRoom")) == 39 && boxed.Count(p => p.EndsWith("Chest_DO")) == 5 && boxed.Contains("HelmetTrollLeather") && boxed.Contains("SwampMonkHelmet_RtD"),
            $"RULE boxed: of the measured shelf kinds, the 39 hall rooms, 5 armour chests and 3 helmets are boxed (got {boxed.Count})");
        Check(!boxed.Any(p => p.StartsWith("PT_Jewel")) && !boxed.Any(p => p.StartsWith("PoV_TreasureMap")) && !boxed.Contains("ArmorMushroomcallerHelmet_DO"), "RULE boxed: jewels and maps (not big) and a big kind alone with its signature are not boxed");
        var two = SizeCap.Boxed(new[] { ("A", 0.53f, 0.32f, 0.50f), ("B", 0.53f, 0.32f, 0.50f) }, true);
        var three = SizeCap.Boxed(new[] { ("A", 0.53f, 0.32f, 0.50f), ("B", 0.53f, 0.32f, 0.50f), ("C", 0.53f, 0.32f, 0.50f), ("A", 0.53f, 0.32f, 0.50f) }, true);
        Check(two.Count == 0 && three.Count == 3, $"RULE boxed: fewer than {SizeCap.SharedMin} kinds sharing a signature stay as they are; {SizeCap.SharedMin} are boxed (a repeat of a kind counts once)");
        Check(SizeCap.Boxed(shelfKinds, false).Count == 0 && SizeCap.Boxed(null, true).Count == 0, "RULE boxed switch: off, or no kinds = nothing boxed");
        Check(SizeCap.SignatureOf(boxed) != 0 && SizeCap.SignatureOf(boxed) == SizeCap.SignatureOf(new HashSet<string>(boxed.Reverse())) && SizeCap.SignatureOf(two) == 0 && SizeCap.SignatureOf(three) != SizeCap.SignatureOf(boxed),
            "boxed signature: order-free, 0 for none, moves when the set moves");

        // --- the small crate and its sample sit inside the cell ---
        foreach (var (sx, sy, sz, ax) in new[] { (0.54f * 0.9f, 0.45f * 0.9f, 0.45f * 0.9f, true), (0.45f * 0.9f, 0.45f * 0.9f, 0.54f * 0.9f, false), (0.2f, 0.2f, 0.2f, true) })
        {
            var parts = SizeCap.BoxParts(sx, sy, sz, ax);
            bool inside = parts.All(p => Math.Abs(p.Cx) + p.Sx / 2f <= sx / 2f + 1e-4f && Math.Abs(p.Cz) + p.Sz / 2f <= sz / 2f + 1e-4f && p.Cy - p.Sy / 2f >= -sy / 2f - 1e-4f && p.Cy + p.Sy / 2f <= sy / 2f + 1e-4f);
            var smp = SizeCap.SampleBox(sx, sy, sz);
            float lidTop = parts[0].Cy + parts[0].Sy / 2f;
            bool sampleOk = smp.Sx <= SizeCap.SampleCap + 1e-6f && smp.Sx >= SizeCap.MinCap - 1e-6f && Near(smp.Cy - smp.Sy / 2f, lidTop) && smp.Cy + smp.Sy / 2f <= sy / 2f + 1e-4f;
            Check(parts.Count == 5 && parts.All(p => p.Name == Layout.FallbackRoof && p.Fit == Fit.Panel) && inside, $"RULE box {sx:F2}x{sy:F2}x{sz:F2}: five thin panels (lid and four sides) from Layout.Parts, all inside the cell box, standing on its floor");
            Check(sampleOk, $"RULE sample {sx:F2}x{sy:F2}x{sz:F2}: one copy on the lid, at most {SizeCap.SampleCap} m, inside the cell (got {smp.Sx:F3} at y {smp.Cy:F3})");
            float along = ax ? parts[0].Sx : parts[0].Sz, across = ax ? parts[0].Sz : parts[0].Sx;
            Check(along >= across - 1e-6f, $"box {sx:F2}x{sy:F2}x{sz:F2}: the crate's long side lies along the run");
        }

        // --- the plan never sees the cap or the box; never worse; the label names every boxed cell ---
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d); var infos = ShelfLayout.BayInfos(runs);
            var items = UnitTests.Mixed(top).ToList();
            foreach (var m in Measured) if (m.prefab != "Stone") for (int k = 0; k < 2; k++) items.Add(F(m.prefab, "Material", 10, 50, "modded"));
            var idx = Index(items);
            var plan = UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, null, true, true), null);
            // The presenter's boxed set from this plan's shelf cells (as ShelfPresenter.BoxedKinds does) with the measured extents.
            var ext = Measured.ToDictionary(m => m.prefab, m => m);
            var shelfCells = plan.Bays.Where(b => b.Type == UnitTypes.Shelf).SelectMany(b => b.Cells).Where(c => ext.ContainsKey(c.Prefab)).ToList();
            var set = SizeCap.Boxed(shelfCells.Select(c => ext[c.Prefab]).Distinct(), true);
            int boxedCells = shelfCells.Count(c => set.Contains(c.Prefab));
            Check(shelfCells.Count > 0 && boxedCells > 0 && boxedCells <= shelfCells.Count, $"RULE boxed {s}: {boxedCells} of {shelfCells.Count} measured shelf cells are drawn boxed; the plan is the same object either way");
            var tbl = PickTableBuild.From(plan, infos, ShelfLayout.Places(runs), idx);
            Check(shelfCells.Where(c => set.Contains(c.Prefab)).All(c => tbl.Boxes.Any(b => b.Prefab == c.Prefab && b.Token != null && b.Total > 0)), $"RULE label {s}: every boxed cell is still named under the crosshair with its count");
            Check(plan.Sections.Sum(g => g.Shown) + plan.NotShownKinds == idx.Models, $"RULE never worse {s}: no count lost ({plan.NotShownKinds} not shown of {idx.Models})");
        }

        // Source pins: the presenter applies the cap through SizeCap.Apply in ItemLook.Build and boxes shelf cells by SizeCap.Boxed; the switch is [Display] Size cap.
        string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../src/Display/"));
        Check(System.IO.File.Exists(root + "ItemLook.cs") && System.IO.File.Exists(root + "ShelfPresenter.cs") && System.IO.File.Exists(root + "IndexBinding.cs"), "source pin: the presenter sources are readable from the test");
        if (System.IO.File.Exists(root + "ItemLook.cs") && System.IO.File.Exists(root + "ShelfPresenter.cs") && System.IO.File.Exists(root + "IndexBinding.cs"))
        {
            string look = System.IO.File.ReadAllText(root + "ItemLook.cs"), pres = System.IO.File.ReadAllText(root + "ShelfPresenter.cs"), bind = System.IO.File.ReadAllText(root + "IndexBinding.cs");
            Check(look.Contains("SizeCap.Apply(") && pres.Contains("SizeCap.Boxed(") && pres.Contains("SizeCap.BoxParts(") && pres.Contains("SizeCap.SampleBox(") && bind.Contains("\"Size cap\", true"),
                "RULE source: ItemLook.Build caps through SizeCap.Apply; the presenter boxes through SizeCap.Boxed/BoxParts/SampleBox; [Display] Size cap defaults to true");
            // Switch-off equality at plan level: the planner never sees the cap or the boxed set (UnitPlan.cs does not name SizeCap; the
            // presenter's Plan call carries no cap argument), so on or off the plan is round 1's field for field; the drawing alone differs.
            string plan = System.IO.File.ReadAllText(root + "UnitPlan.cs"), pick = System.IO.File.ReadAllText(root + "PickTableBuild.cs");
            Check(!plan.Contains("SizeCap") && !pick.Replace("SizeCap.LabelBox(", "").Replace("SizeCap.Jitter(", "").Contains("SizeCap") && pres.Contains("var plan = UnitPlanner.Plan(idx, runs.All, tierSlots, mps, CapFor(container, mps), lookup, extras);") && pres.Contains("var lookup = ShownRules.CabinetLookup(cabinets, map, crates, trays, bunchCrates, jewels, combined);"),
                "RULE switch-off equality: the planner never sees the size cap and the pick table only the boxed crates' drawn box (off = round 1's plan field for field; on = the same plan, drawn smaller)");
        }
    }
}

// real-r2 step 4 (next item of round 1's list by live stock: the storehouse holds 18,000 barley, 10,000 carrots, 10,000 flax; the hooks
// hang one bunch per kind and the bulk stood in larder rows): a Bunch-class kind's bulk is heaped in produce crates when
// [Display] Produce bulk in crates is on; off = the larder as round 1; never worse; every crate cell named.
static class RealTests3
{
    public static void Run(Action<bool, string> Check)
    {
        Check(CabinetFamilies.For("Barley", "produce", null, false, true, true, true, true) == CabinetFamilies.ProduceCrate && CabinetFamilies.For("Carrot", "produce", null, false, true, true, true, true) == CabinetFamilies.ProduceCrate
            && CabinetFamilies.For("Barley", "produce", null, false, true, true, true, false) == CabinetFamilies.Larder && CabinetFamilies.For("Barley", "produce", null, false, true, true, true) == CabinetFamilies.Larder,
            "RULE bulk crates route: with the switch on, barley and carrots (bunch kinds) take the produce crate; off, or the 7-argument call, = the larder as round 1");
        Check(CabinetFamilies.For("Barley", "produce", null, false, true, false, true, true) == CabinetFamilies.Larder && CabinetFamilies.For("Raspberry", "produce", null, false, true, true, true, true) == CabinetFamilies.ProduceCrate
            && CabinetFamilies.For("Bronze", "metal", null, false, true, true, true, true) == CabinetFamilies.MetalRack && CabinetFamilies.For("Barley", "produce", p => "Larder Hutch", true, true, true, true, true) == CabinetFamilies.ProduceCrate,
            "RULE bulk crates route: needs Produce crates on; berries, metal and other sections untouched; the switch beats the other mod's store title as crates do");
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d); var infos = ShelfLayout.BayInfos(runs);
            var items = UnitTests.Mixed(top).ToList(); items.AddRange(RealTests.Produce(s == Size.Shed ? 20 : 400));
            var idx = Index(items);
            var hooks = HookPlan.Hooks(s, w, h, d, ShelfLayout.LevelY(ShelfLayout.Levels(w, h) - 1) + ShelfLayout.SlotH);
            var ex = ShownRules.ExtrasFor(true, true, 0, true, 0, true, hooks.Count, true, false);
            var exOn = ShownRules.ExtrasFor(true, true, 0, true, 0, true, hooks.Count, true, true);
            var on = UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, null, true, true, true), exOn);
            var off = UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, null, true, true, false), ex);
            var r1 = UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, null, true, true), ex);
            bool IsCrate(BayUnit b) => b.SectionId != null && b.SectionId.EndsWith("/" + CabinetFamilies.ProduceCrate);
            bool IsLarder(BayUnit b) => b.SectionId != null && b.SectionId.EndsWith("/" + CabinetFamilies.Larder);
            var onCrated = on.Bays.Where(IsCrate).SelectMany(b => b.Cells).Select(c => c.Prefab).Distinct().ToList();
            var offLarder = off.Bays.Where(IsLarder).SelectMany(b => b.Cells).Select(c => c.Prefab).Distinct().ToList();
            var onLarder = on.Bays.Where(IsLarder).SelectMany(b => b.Cells).Select(c => c.Prefab).Distinct().ToList();
            System.Console.WriteLine($"  bulk crates {s}: crated [{string.Join(",", onCrated)}]; larder with the switch on [{string.Join(",", onLarder)}]");
            bool hooked = on.Hooks.Any(e => e.Prefab == "Barley");
            Check(onCrated.Contains("Barley") && onCrated.Contains("Carrot") && onCrated.Contains("Flax") && onCrated.Contains("Raspberry") || s == Size.Shed && onCrated.Contains("Barley"), $"RULE bulk crates {s}: barley (7,200 units), carrots and flax have their bulk in produce crates beside the berries ({onCrated.Count} crated kinds; barley hooked: {hooked})");
            Check(s == Size.Shed || hooked && on.Hooks.Count == off.Hooks.Count, $"RULE bulk crates {s}: the one hung bunch per kind stays ({on.Hooks.Count} hooks)");
            Check(s == Size.Shed || on.Hooks.Any(e => e.Prefab == "Carrot_Golden") && !onCrated.Contains("Carrot_Golden"), $"RULE bulk crates {s}: a hooked bunch kind under {StoreKinds.BulkMin} units (Carrot_Golden, 30) hangs only; no crate for it");
            Check(s == Size.Shed ? offLarder.Contains("Barley") : !off.Bays.SelectMany(b => b.Cells).Any(c => c.Prefab == "Barley"), $"RULE bulk crates {s} off: round 1 (shed: larder rows; others: the hook shows the whole kind, no cell)");
            Check(UnitPlanner.ChangedBays(off, r1).Count == 0 && off.ExtrasSignature == r1.ExtrasSignature && off.NotShownKinds == r1.NotShownKinds, $"RULE bulk crates {s} off = round 1's plan field for field (0 bays differ)");
            Check(on.NotShownKinds <= off.NotShownKinds && on.Sections.Sum(g => g.Shown) + on.NotShownKinds == idx.Models && on.Hooks.Count == off.Hooks.Count, $"RULE bulk crates {s}: never worse ({on.NotShownKinds} <= {off.NotShownKinds} not shown), no count lost, the hooks unchanged ({on.Hooks.Count})");
            var tbl = PickTableBuild.From(on, infos, ShelfLayout.Places(runs), idx, null, null, null, hooks);
            Check(on.Bays.Where(IsCrate).SelectMany(b => b.Cells).All(c => tbl.Boxes.Any(bx => bx.Prefab == c.Prefab && bx.Token != null && bx.Total > 0)), $"RULE label {s}: every bulk crate cell is named under the crosshair");
        }
    }
    static ItemFacts F(string prefab, string type, int stack = 1, int max = 1, params string[] tags)
    {
        var f = new ItemFacts { Prefab = prefab, Token = "$item_" + (prefab ?? "x").ToLowerInvariant(), Type = type, Stack = stack, MaxStack = max };
        foreach (var t in tags) f.Tags.Add(t);
        return f;
    }
    static DisplayIndex Index(IEnumerable<ItemFacts> items) { var i = new DisplayIndex(SectionTable.Default()); i.Rebuild(items); return i; }
}
