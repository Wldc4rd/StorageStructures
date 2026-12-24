// Round 15: trophies face the room, gems at real size, the idol cabinet, names that say their store, the middle racks only when needed.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class R15Tests
{
    static readonly (Size s, float w, float h, float d, int top) WH = UnitTests.Sizes[2];
    static string Read(string f) => System.IO.File.ReadAllText(R4Tests.Src(f));

    public static void Run(Action<bool, string> Check)
    {
        Trophies(Check);
        Gems(Check);
        Idols(Check);
        Names(Check);
        Middle(Check);
    }

    // A point through a 3 x 4 turn-and-move.
    static float[] To(float[] m, float x, float y, float z) => new[] { m[0] * x + m[1] * y + m[2] * z + m[3], m[4] * x + m[5] * y + m[6] * z + m[7], m[8] * x + m[9] * y + m[10] * z + m[11] };
    static bool Near(float[] a, float x, float y, float z, float e = 1e-4f) => Math.Abs(a[0] - x) < e && Math.Abs(a[1] - y) < e && Math.Abs(a[2] - z) < e;
    // A quaternion about one axis (0 x, 1 y, 2 z), degrees: written out here, not taken from the code under test.
    static float[] About(int axis, float deg) { var q = new float[4]; double h = deg * Math.PI / 360.0; q[axis] = (float)Math.Sin(h); q[3] = (float)Math.Cos(h); return q; }

    static void Gems(Action<bool, string> Check)
    {
        // The measured stone, 0.229 x 0.107 x 0.364 m: 1 to 2 inches wherever it lies loose; worn and bulky things are left alone.
        float Long(string p, string type, string place) => 0.364f * RealSize.Scale(p, type, place, 0.229f, 0.107f, 0.364f);
        var places = new[] { "casket cell", "tray cell", "trayshelf cell", "shelf cell", null };
        var gems = new[] { "PT_Jewel_StormKnot", "PT_GemUncutEffect", "PT_Gem_echo", "GemstoneRed", "Ruby", "Amber", "AmberPearl", "GemstoneCelestine_DO" };
        Check(gems.All(g => places.All(p => Long(g, "Material", p) >= 0.025f && Long(g, "Material", p) <= 0.0509f)), "RULE gems: 1 to 2 inches long in a casket, a tray, on a shelf and in the unsorted heap");
        Check(Long("PT_Jewel_X", "Utility", "casket cell") > 0.3f && Long("SwordGemmed", "OneHandedWeapon", "shelf cell") > 0.3f && Long("PT_HallRoom_Gemcutter_Mist", "Material", "shelf cell") > 0.3f && Long("Coins", "Material", "hoard cell") > 0.3f && Long("Crystal", "Material", "bunker cell") > 0.3f && Long("CrystalRoseheart_DO", "Material", "casket cell") < 0.05f,
            "RULE gems: only loose stones: not what is worn, not a hall room, not coins; a crystal is a gem in the casket and a lump in the bunker");
        Check(RealSize.Scale("Ruby", "Material", "casket cell", 0.02f, 0.01f, 0.03f) == 1f, "RULE gems: a model smaller than a gem is not blown up");
        Check(new[] { null, "trayshelf cell", "shelf cell" }.All(p => Math.Abs(0.16f * RealSize.Scale("PT_Ring_Frost", "Utility", p, 0.16f, 0.159f, 0.1f) - 0.05f) < 1e-4f), "RULE rings: at finger size wherever they lie, the unsorted heap too");
        // Quantity at a glance: one for one while few, more for more, never past the cap.
        int prev = 0; bool grows = true; for (long u = 1; u <= 3000; u++) { int c = RealSize.Copies(u, 32, 500); if (c < prev || c > u || c > 32) grows = false; prev = c; }
        Check(grows && Enumerable.Range(1, 10).All(u => RealSize.Copies(u, 32, 500) == u) && RealSize.Copies(20, 32, 500) < RealSize.Copies(60, 32, 500) && RealSize.Copies(60, 32, 500) < RealSize.Copies(200, 32, 500) && RealSize.Copies(500, 32, 500) == 32 && RealSize.Copies(0, 32, 500) == 0,
            $"RULE quantity: 1 to 10 show themselves, then more for more, 32 at 500 ({RealSize.Copies(20, 32, 500)}, {RealSize.Copies(60, 32, 500)}, {RealSize.Copies(200, 32, 500)} for 20, 60, 200)");
        // Through the packer and the patch: a tray's copies follow the units, wherever the kind lies; other goods keep their count.
        var g = SectionGrid.Build(ShelfLayout.Runs(WH.s, WH.w, WH.h, WH.d), WH.w, WH.h);
        PackKind K(string p, string cab, int stacks, long units) => new PackKind { Key = p, Prefab = p, SectionId = "x", Cabinet = cab, Stacks = stacks, Units = units, Fullness = 1f };
        var ks = new List<PackKind> { K("PT_Jewel_A", StoreUnits.Casket, 1, 3), K("PT_Jewel_B", StoreUnits.Casket, 5, 400), K("SilverNecklace", StoreUnits.Casket, 2, 40), K("Thing", null, 1, 50) };
        SectionCell C(SectionPlan q, string k) => q.Units.SelectMany(u => u.Cells).Where(c => c.Key == k).OrderByDescending(c => c.Models).First(); int All(SectionPlan q, string k) => q.Units.SelectMany(u => u.Cells).Where(c => c.Key == k).Sum(c => c.Models);
        var p0 = SectionPacker.Pack(g, ks, 1, 2400);
        Check(All(p0, "PT_Jewel_A") == 3 && All(p0, "PT_Jewel_B") > 24 && C(p0, "SilverNecklace").Models <= 4 && C(p0, "Thing").Models == 1, $"RULE quantity: three gems are three, 400 a full tray; a necklace and a plain good keep the usual count ({All(p0, "PT_Jewel_A")}, {All(p0, "PT_Jewel_B")}, {C(p0, "SilverNecklace").Models})");
        var more = new List<PackKind> { K("PT_Jewel_A", StoreUnits.Casket, 1, 9), ks[1], ks[2], ks[3], K("Ruby", StoreUnits.Casket, 1, 6) };
        var p1 = RestructureRule.Patch(p0, more, 1, 2400);
        Check(All(p1, "PT_Jewel_A") == 9 && All(p1, "Ruby") == 4 && p1.Patched == 1, $"RULE quantity: six more gems in a tray show at once, and six new ones waiting on a plain shelf are a small heap, not one stone ({All(p1, "PT_Jewel_A")}, {All(p1, "Ruby")})");
        // Every full tray of the casket and the shelf holds its cap: nothing over the rim, nothing left out, and a heap.
        string bad = null;
        foreach (var (id, n) in new[] { (StoreUnits.Casket, 32), (StoreUnits.Casket, 6) }) foreach (float yaw in new[] { 0f, 90f }) for (uint s = 0; s < 8; s++)
        {
            var spec = SectionCatalogue.Get(id); var t = UnitTypes.Get(id); float len = 1f / t.CellsPerLevel, dep = 0.6f, sy = spec.SlotH * t.CellFillH; bool ax = yaw == 0f;
            StoreUnits.PileIn(id, ax ? len : dep, sy, ax ? dep : len, yaw, s, out var r); const float x = 0.045f, y = 0.013f, z = 0.028f;
            float w = RealSize.Spread(n, x, z, r.W), d = RealSize.Spread(n, x, z, r.D); var L = Settle.Pile(n, x, y, z, w, d, 0f, r.High, s * 2654435761u + 7u);
            if (L.Count != n) bad ??= $"{L.Count} of {n} lie"; if (L.Any(q => Math.Abs(q.X) > w / 2f || Math.Abs(q.Z) > d / 2f)) bad ??= "out of the tray"; if (n > 20 && L.Max(q => q.Y) < 1.5f * y) bad ??= $"{n} lie in one layer";
        }
        Check(bad == null, $"RULE gems: 32 stones lie in one tray, all of them, inside it, in a heap ({bad ?? "ok"})");
        string pres = Read("Display/ShelfPresenter.cs"), look = Read("Display/ItemLook.cs");
        Check(look.Contains("pose.Scale = Mathf.Min(pose.Scale, MostScale(place));") && look.Contains("turn.transform.localScale = Vector3.one * Mathf.Min(1f, scale);") && pres.Contains("ItemLook.Life = sections;") && pres.Contains("Mathf.Clamp(c.Models, 1, UnitTypes.MostCopies(type, c.Prefab))") && pres.Contains("RealSize.Spread(n, d.x, d.z, r.W)")
            && Read("Display/SectionPlanBuild.cs").Contains("Units = m.Total"), "glue: every copy, the unsorted heap's too, is cut to life size; the units reach the packer; the tray draws as many as planned");
    }

    static void Idols(Action<bool, string> Check)
    {
        string R(string sec, string p) => StoreUnits.Route(sec, p, null, null, 1);
        var yes = new[] { "Upgrader0Armor", "Upgrader5Weapon", "GoblinTotem", "PT_MirrorTotem", "MeadowsFairyTotem_RtD", "SomeIdol", "SwampToken_RtD", "BoarFigurine" };
        Check(yes.All(p => R("materials", p) == StoreUnits.IdolCab && R("modded", p) == StoreUnits.IdolCab) && R("long", "StaffTotemcallerTotem_DO") != StoreUnits.IdolCab && R("modded", "ArmorTotemcallerLegs_DO") != StoreUnits.IdolCab && R("modded", "PT_HallRoom_Totem_Hall") != StoreUnits.IdolCab,
            "RULE idols: upgrade idols, totems, tokens and figures go to the idol cabinet; a staff, armour or hall room named so does not");
        // The real stock: 62 stacks of 14 idols and 43 of 5 tokens, 32 sections of plain shelving in round 14.
        var items = LiveStock.Items(); var kinds = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, null, 1, out var g), R13Tests.Index(items), R13Tests.SizeOf, true);
        var plan = SectionPacker.Pack(g, kinds, 1, WH.top); var cab = plan.OfSpec(StoreUnits.IdolCab).ToList(); var cells = cab.SelectMany(u => u.Cells).ToList();
        var ks = kinds.Where(k => k.Cabinet == StoreUnits.IdolCab).ToList();
        Check(ks.Count >= 19 && cab.Count <= 3 && ks.All(k => cells.Any(c => c.Key == k.Key)), $"RULE idols: {ks.Count} kinds, {ks.Sum(k => k.Stacks)} stacks stand in {cab.Count} cabinets ({cab.Count * 2} sections)");
        int Shown(string p) => cells.Where(c => c.Key == p).Sum(c => c.Models);
        Check(Shown("GoblinTotem") >= 4 && Shown("GoblinTotem") < Shown("Upgrader5Armor") && Shown("Upgrader5Armor") < Shown("Upgrader4Weapon") && Shown("Upgrader4Weapon") < Shown("Upgrader1Weapon") && Shown("Upgrader1Weapon") >= 12, $"RULE idols: quantity reads: 11, 21, 73, 140 of a kind are {Shown("GoblinTotem")}, {Shown("Upgrader5Armor")}, {Shown("Upgrader4Weapon")}, {Shown("Upgrader1Weapon")} figures");
        // Every figure on its own step, none through another, none out of the cell or into the back board, each row seen over the last.
        string bad = null; int n = 0;
        foreach (var u in cab.Take(2)) foreach (float yaw in new[] { 0f, 90f, 180f, -90f }) foreach (var p in new[] { "Upgrader0Armor", "GoblinTotem", "SwampToken_RtD" }) for (uint s = 0; s < 6; s++)
        {
            var z = MeasuredSizes.Of(p) ?? (0.221f, 0.413f, 0.165f); const float len = 0.5f, dep = 0.6f, sy = 0.42f; bool ax = yaw == 0f || yaw == 180f; float f = yaw == 0f || yaw == 90f ? 1f : -1f;
            var L = StoreUnits.Copies(StoreUnits.IdolCab, p, 12, ax ? len : dep, sy, ax ? dep : len, yaw, s * 7919u + 3u); if (L.Count != 12) bad ??= $"{L.Count} of 12";
            var at = new List<(float a, float c, float y, float sa, float sc, float h)>();
            foreach (var q in L)
            {
                var pose = ShownOrient.Fit(z.Item1, z.Item2, z.Item3, q.Sx, q.Sy, q.Sz, yaw, 1f); float sa = (ax ? pose.FootX : pose.FootZ) * pose.Scale, sc = (ax ? pose.FootZ : pose.FootX) * pose.Scale;
                at.Add((ax ? q.Cx : q.Cz, f * (ax ? q.Cz : q.Cx), q.Cy - q.Sy / 2f + sy / 2f, sa, sc, pose.Height * pose.Scale)); n++;
            }
            for (int i = 0; i < at.Count; i++)
            {
                var q = at[i]; int row = i / 3; float back = dep / 2f - StoreUnits.IdolFront - (row + 1) * StoreUnits.IdolRow(dep);
                if (Math.Abs(q.y - row * StoreUnits.IdolStep) > 1e-3f) bad ??= $"{p} {i} at {q.y:F3} off its step"; if (q.c - q.sc / 2f < back - 1e-3f || q.c + q.sc / 2f > back + StoreUnits.IdolRow(dep) + 1e-3f) bad ??= $"{p} {i} over the edge of its step";
                if (Math.Abs(q.a) + q.sa / 2f > len / 2f || q.y + q.h > sy) bad ??= $"{p} {i} out of its place";
                for (int j = 0; j < i; j++) if (Math.Abs(at[j].a - q.a) < (at[j].sa + q.sa) / 2f - 1e-3f && Math.Abs(at[j].c - q.c) < (at[j].sc + q.sc) / 2f - 1e-3f) bad ??= $"{p}: {i} through {j}";
            }
        }
        Check(bad == null, $"RULE idols: every figure stands on its own step, clear of the others and of the cabinet ({n} figures; {bad ?? "ok"})");
        var run = cab[0].UnitRun(g); var parts = UnitTypes.BayParts(UnitTypes.Get(StoreUnits.IdolCab), run, 0, Layout.StyleOf(WH.s));
        var steps = parts.Where(b => b.Sy > 0.04f && b.Sy < 0.14f && (run.AlongZ ? b.Sx : b.Sz) < 0.2f && b.Fit == Fit.Panel).ToList(); bool match = true;
        for (int k = 1; k < 4; k++) { float want = ShelfLayout.LevelY(run, 0) + k * StoreUnits.IdolStep; if (!steps.Any(b => Math.Abs(b.Cy + b.Sy / 2f - want) < 1e-3f)) match = false; }
        Check(match && steps.Count == 12, $"RULE idols: the steps drawn are the steps the figures stand on ({steps.Count} boards)");
        Check(Read("Display/ShelfPresenter.cs").Contains("type.Arrange != StoreUnits.ASteps) { made += SetDown") && ShownOrient.MayTurnOver("idolcab cell"), "glue: figures stay on their steps; one made head down is turned over as on a shelf");
    }

    static void Names(Action<bool, string> Check)
    {
        string W(string n) => string.Join(" ", StoreUnits.Words(n));
        Check(W("Item_ZincOre_RtD") == "Item Zinc Ore Rt D" && W("FairyCoreMeadows_RtD") == "Fairy Core Meadows Rt D" && W("frost_core") == "frost core" && W("PTOreX2") == "PT Ore X" && W("") == "" && W(null) == "", $"RULE names: a name is read in whole words ({W("Item_ZincOre_RtD")} | {W("PTOreX2")})");
        string R(string p, string sec = "modded") => StoreUnits.Route(sec, p, null, null, 1);
        // Names other mods give, by what they say: the same store the other mod's players chose for them.
        var want = new (string unit, string[] names)[]
        {
            (StoreUnits.Ember, new[] { "MeadowsCore_RtD", "FairyCoreMeadows_RtD", "DragonCore_RtD", "DimEitr_DO", "DimEitrRemnant_DO" }),
            (StoreUnits.Apothecary, new[] { "FaeWolfFang_RtD", "DemonHorn_RtD", "BurningGland_RtD", "SpiritHeart_RtD" }),
            (CabinetFamilies.OreBin, new[] { "Item_ZincOre_RtD", "Item_GoldOre_RtD", "ArcaneOre_RtD", "PT_OreBogScrap", "PT_OreThunderCopper" }),
            (CabinetFamilies.TimberCrib, new[] { "CinderWood_RtD", "FroWood_RtD", "WoodResined_DO", "WoodTarred_DO" }),
            (CabinetFamilies.HideRack, new[] { "DemonHide_RtD", "FaeWolfPelt_RtD", "LeatherResined_DO", "LeatherTarred_DO" }),
            (StoreUnits.Pantry, new[] { "VC_BoneMeal", "VC_Butter", "VC_LoxMilk", "VC_ChoppedVeggies", "VC_UnbakedPie", "VC_CookingSupplies", "VC_SpiceSnow" }),
            (StoreUnits.Smith, new[] { "FittingsIron_DO" }), (StoreUnits.ClothRack, new[] { "FairySilk_RtD", "CoarseThread_DO" }),
        };
        var wrong = want.SelectMany(x => x.names.Where(n => R(n) != x.unit).Select(n => $"{n} -> {R(n)}")).ToList();
        Check(wrong.Count == 0, $"RULE names: core, fang, ore, wood, hide, milk and their like go where the name says ({(wrong.Count == 0 ? "all " + want.Sum(x => x.names.Length) : string.Join(", ", wrong))})");
        Check(new[] { "YuleSnowball", "DecemberGift", "AbsorbStone", "Woodpecker_X", "Heartless", "SomeModThing" }.All(n => R(n) == null), "RULE names: a word inside another word says nothing (December is no ember, Woodpecker no wood)");
        Check(StoreUnits.Route("modded", "PT_Jewel_EmberHeart", null, CabinetFamilies.Tray, 1) == StoreUnits.Casket, "RULE names: a jewel is a jewel whatever else its name says");
        // With the other mod's lists its store decides, for every store: also one that an older unit of ours stands for.
        var map = CabinetMap.Build(new[] { new KeyValuePair<string, string>("Hide Rack", "ModCore_X"), new KeyValuePair<string, string>("Timber Crib", "ModSap_X"), new KeyValuePair<string, string>("Ember Cabinet", "ModCrystal_X") }, CabinetFamilies.Preference);
        var look = ShownRules.CabinetLookup(true, map, true, true, true, true, R11Tests.AllOn);
        var items = new[] { "ModCore_X", "ModSap_X", "ModCrystal_X" }.Select(n => { var f = new ItemFacts { Prefab = n, Token = "$" + n, Type = "Material", Skill = "None", Ammo = "", Stack = 5, MaxStack = 50, Quality = 1 }; f.Tags.Add("modded"); return f; }).ToList();
        string got = string.Join(" ", SectionPlanBuild.Kinds(R13Tests.Index(items), look, null, true, map.For).OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + "=" + k.Cabinet));
        Check(got == "ModCore_X=hiderack ModCrystal_X=ember ModSap_X=timbercrib", $"RULE names: the other mod's lists come before any name of ours ({got})");
        // The three units asked about are reached, without and with the lists.
        foreach (var (name, m) in new[] { ("our sections", (CabinetMap)null), ("the other mod's lists", R12Tests.Lists()) })
        {
            var ks = R13Tests.KindsOf(LiveStock.Items(), m, 1, out _).Concat(R13Tests.KindsOf(R12Tests.StorehouseStock(), m, 1, out _)).ToList(); int N(string id) => ks.Where(k => k.Cabinet == id).Select(k => k.Key).Distinct().Count();
            Check(N(StoreUnits.Ember) >= 15 && N(StoreUnits.Apothecary) >= 22 && N(StoreUnits.Casket) >= 20, $"RULE stores ({name}): kinds in the ember cabinet {N(StoreUnits.Ember)}, on the apothecary shelves {N(StoreUnits.Apothecary)}, in the jeweller's casket {N(StoreUnits.Casket)}");
        }
    }

    static (List<PackKind> worn, List<PackKind> with, SectionGrid g) Lists(List<ItemFacts> items, CabinetMap map, int mps, (Size, float, float, float, int) z)
    {
        var worn = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, map, mps, out var g, z), R13Tests.Index(items), R13Tests.SizeOf, true);
        return (worn, SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, map, mps, out _, z), R13Tests.Index(items), R13Tests.SizeOf, false), g);
    }
    static void Middle(Action<bool, string> Check)
    {
        SectionPlan Now(List<ItemFacts> items, CabinetMap map, int mps, SectionPlan prev = null) { var (worn, with, g) = Lists(items, map, mps, WH); return SectionPlanBuild.Guarded(prev?.Grid ?? g, worn, with, null, mps, WH.top * mps, prev); }
        // The three stocks: everything stands on the walls and under the lean-tos, the middle of the room is bare floor, no kind is lost.
        foreach (var (name, items) in new[] { ("real stock", LiveStock.Items()), ("Loose", R7Tests.Loose()), ("Storehouse stock", R12Tests.StorehouseStock()) })
            foreach (var map in new[] { null, R12Tests.Lists() }) foreach (int mps in new[] { 1, 4 })
            {
                var (worn, _, g) = Lists(items, map, mps, WH); var was = SectionPacker.Pack(g, worn, mps, WH.top * mps); var p = Now(items, map, mps);
                System.Console.WriteLine($"  MIDDLE {name}{(map == null ? "" : ", lists")}, {mps} a slot: sections used {was.SectionsUsed(false)} ({was.SectionsUsed(true)} in the middle) -> {p.SectionsUsed(false)} ({p.SectionsUsed(true)}); density {p.Density}; models {was.ModelCount} -> {p.ModelCount}");
                Check(was.SectionsUsed(true) > 0 && p.SectionsUsed(true) == 0 && !p.Units.Any(u => u.Cells.Count > 0 && SectionPacker.InMiddle(p.Grid, u.Run)) && p.NotShownKinds == 0 && p.Density <= 2, $"RULE middle racks ({name}, {(map == null ? "our sections" : "lists")}, {mps} a slot): empty, nothing drawn there, every kind shown");
            }
        // A growing stock opens the middle only when the walls are full, and then for the rest only; never fewer kinds shown than with every rack alike.
        int opened = 0, least = int.MaxValue; string bad = null; bool stays = true, order = true; SectionPlan last = null;
        for (int n = 0; n <= 1400; n += 100)
        {
            var items = R7Tests.Loose().Concat(UnitTests.Variety(WH.top).Take(n)).ToList(); var (worn, with, g) = Lists(items, null, 1, WH);
            var p = SectionPlanBuild.Guarded(g, worn, with, null, 1, WH.top, null); var any = SectionPacker.Pack(g, worn, 1, WH.top); int mid = p.SectionsUsed(true), walls = g.Sections.Count(s => !SectionPacker.InMiddle(g, s.RunIndex));
            if (p.NotShownKinds > any.NotShownKinds) bad ??= $"{n}: {p.NotShownKinds} not shown, {any.NotShownKinds} with every rack alike";
            if (mid > 0) { opened++; least = Math.Min(least, p.SectionsUsed(false) - mid); if (p.Middle == MiddleUse.Last && p.SectionsUsed(false) - mid < walls - 12) bad ??= $"{n}: {mid} sections in the middle and only {p.SectionsUsed(false) - mid} of {walls} on the walls"; } else if (opened > 0) order = false;
            last = p;
        }
        Check(bad == null && opened > 0 && order, $"RULE middle racks: opened only when the walls are full ({opened} of 15 stocks; at least {least} of 156 wall sections in use then), no kind lost by it ({bad ?? "ok"})");
        foreach (var z in UnitTests.Sizes) foreach (var (name, items) in new[] { ("real stock", LiveStock.Items()), ("Loose", R7Tests.Loose()), ("Storehouse stock", R12Tests.StorehouseStock()), ("Variety", UnitTests.Variety(z.top)) })
        {
            var (worn, with, g) = Lists(items, null, 1, z); int a = SectionPlanBuild.Guarded(g, worn, with, null, 1, z.top, null).NotShownKinds, b = new[] { worn, with }.Min(k => SectionPacker.Pack(g, k, 1, z.top).NotShownKinds);
            if (a > b) stays = false;
        }
        Check(stays, "RULE middle racks: in every size and stock no more kinds go unshown than with every rack alike");
        // At the edge: once open, the middle is cleared only with room to spare, and a deposit never moves a unit.
        var pnone = Now(R12Tests.StorehouseStock(), null, 1); var kinds = new List<PackKind>(); PackKind K(int i) => new PackKind { Key = "Map" + i.ToString("D4"), Prefab = "Map" + i, SectionId = "x", Cabinet = CabinetFamilies.BarPile, Stacks = 8, Fullness = 1f };
        var gw = SectionGrid.Build(ShelfLayout.Runs(WH.s, WH.w, WH.h, WH.d), WH.w, WH.h); SectionPlan prev = null; int flips = 0, moved = 0, at = -1;
        for (int i = 0; i < 1200 && at < 0; i++) { kinds.Add(K(i)); if (i % 6 != 5) continue; var p = SectionPacker.PackWallsFirst(gw, kinds, 1, 24000, prev); if (prev != null) moved += prev.Units.Count(u => u.SpecId != SectionCatalogue.Generic && !p.Units.Any(v => v.SpecId == u.SpecId && v.Ordinal == u.Ordinal && v.PlaceKey == u.PlaceKey) && p.OfSpec(u.SpecId).Count() > u.Ordinal); prev = p; if (p.SectionsUsed(true) > 0) at = i; }
        var scratch = SectionPacker.PackWallsFirst(gw, kinds, 1, 24000); int wallsUsed = scratch.SectionsUsed(false) - scratch.SectionsUsed(true);
        Check(scratch.Middle == MiddleUse.Last && scratch.SectionsUsed(true) > 0 && scratch.SectionsUsed(true) <= 12 && wallsUsed == 104, $"RULE middle racks: just past what the walls hold (racks two sections high on walls of three: 104 of 156), only the rest stands in the middle ({scratch.SectionsUsed(true)} sections, {wallsUsed} on the walls)");
        // Goods taken out make nothing wait: the timer looks all the same while the middle racks stand, and not when they do not.
        var ck = new ResortClock(); ck.Done(10, 1); bool early = ck.Sort(200, 5, 2, scratch), due = ck.Sort(310, 5, 2, scratch); var ck2 = new ResortClock(); ck2.Done(10, 1); ck2.Sort(200, 5, 2, pnone); bool idle = ck2.Sort(310, 5, 2, pnone);
        Check(!early && due && !idle, "RULE middle racks: while they stand a change of the goods has the building looked at again at the end of the interval");
        var open = prev.Middle; for (int r = 0; r < 12; r++) { if (r % 2 == 0) kinds.RemoveRange(kinds.Count - 6, 6); else for (int i = 0; i < 6; i++) kinds.Add(K(at - 5 + i)); var p = SectionPacker.PackWallsFirst(gw, kinds, 1, 24000, prev); if (p.Middle != prev.Middle) flips++; prev = p; }
        kinds.RemoveRange(kinds.Count / 2, kinds.Count / 2); var half = SectionPacker.PackWallsFirst(gw, kinds, 1, 24000, prev);
        Check(at > 0 && open == MiddleUse.Last && flips <= 1 && half.SectionsUsed(true) == 0, $"RULE middle racks: a stock at the edge does not swing them open and shut ({flips} changes in 12 small moves); half the goods gone clears them ({half.SectionsUsed(true)} left)");
        Check(moved == 0, $"RULE middle racks: opening them moves no unit that stands ({moved})");
        foreach (var (name, stock) in new[] { ("real stock", LiveStock.Items()), ("Loose", R7Tests.Loose()) })
        {
            var p0 = Now(stock, null, 1); var pool = R12Tests.Pool(); int worst = 0, inMid = 0, anew = 0;
            for (int t = 0; t < 12; t++)
            {
                var rng = new Random(77 + t); var dep = stock.ToList(); for (int k = 0; k < 12; k++) dep.Add(pool[rng.Next(pool.Count)]); var p1 = Now(dep, null, 1, p0);
                int mv = p0.Units.Count(u => u.SpecId != SectionCatalogue.Generic && !p1.Units.Any(v => v.SpecId == u.SpecId && v.Ordinal == u.Ordinal && v.PlaceKey == u.PlaceKey)); if (mv > 0) { anew++; if (p1.SectionsUsed(true) > 0) worst = Math.Max(worst, mv); } inMid = Math.Max(inMid, p1.SectionsUsed(true));
            }
            Check(worst == 0, $"RULE middle racks ({name}): units that stand are moved by a 12-stack deposit only where that keeps the middle empty ({anew} of 12; {worst} moved and the middle opened all the same; middle sections after it at most {inMid})");
        }
        // Between sorts: what comes in waits on the walls' plain shelves first, and in the middle rather than unseen.
        var full = SectionPacker.PackWallsFirst(gw, Enumerable.Range(0, 5).Select(K).ToList(), 1, 24000); PackKind Loose(int i) => new PackKind { Key = "New" + i.ToString("D4"), Prefab = "New" + i, SectionId = "y", Stacks = 1, Fullness = 1f };
        var few = RestructureRule.Patch(full, Enumerable.Range(0, 5).Select(K).Concat(Enumerable.Range(0, 30).Select(Loose)).ToList(), 1, 24000); var many = RestructureRule.Patch(full, Enumerable.Range(0, 5).Select(K).Concat(Enumerable.Range(0, 900).Select(Loose)).ToList(), 1, 24000);
        Check(few.SectionsUsed(true) == 0 && few.Patched == 30 && many.SectionsUsed(true) > 0 && many.Patched == 900, $"RULE middle racks: 30 new kinds wait on the walls; 900 fill them and the rest wait in the middle ({many.SectionsUsed(true)} sections), none unseen");
        var idx = R13Tests.Index(LiveStock.Items()); var pn = Now(LiveStock.Items(), null, 1); var picks = PickTableBuild.FromSections(pn, null, idx, null, null, null, null, WH.s, null, false);
        float ix = pn.Grid.Runs.Where(r => r.Name.StartsWith("island")).Max(r => r.X1), iz0 = pn.Grid.Runs.First(r => r.Name.StartsWith("island")).Z0, iz1 = pn.Grid.Runs.First(r => r.Name.StartsWith("island")).Z1;
        Check(picks.Boxes.Count > 100 && !picks.Boxes.Concat(picks.Blocks).Any(b => Math.Abs(b.Cx) < ix && b.Cz > iz0 && b.Cz < iz1), "RULE middle racks: nothing is named or in the way where they stood");
        Check(Read("Display/SectionPlanBuild.cs").Contains("SectionPacker.PackWallsFirst(grid, kinds, modelsPerSlot, cap, previous)") && Read("Display/ShelfPresenter.cs").Contains("SectionPlanBuild.Guarded(grid, kindsWorn, kinds, kindsPlain,"), "glue: the building's plan is packed walls first");
        foreach (var mode in new[] { UnsortedMode.Table, UnsortedMode.FloorPile, UnsortedMode.OpenCrate }) Check(HoldingSites.For(mode, WH.s, WH.w, WH.h, WH.d) != null, $"RULE middle racks: the {mode} for unsorted goods has its place, clear of the middle racks whether they stand or not");
    }

    static void Trophies(Action<bool, string> Check)
    {
        float[] none = { 0f, 0f, 0f, 1f }, zero = { 0f, 0f, 0f }, one = { 1f, 1f, 1f };
        // The other end of the known: Unity's Euler(90, 0, 0) takes up to +z and +z to down; Euler(0, 90, 0) takes +z to +x; z before x before y.
        var e = TrophyPose.Euler(90f, 0f, 0f); var ey = TrophyPose.Euler(0f, 90f, 0f); var ex = TrophyPose.Euler(90f, 90f, 0f);
        float[] V(float[] r, float x, float y, float z) => new[] { r[0] * x + r[1] * y + r[2] * z, r[3] * x + r[4] * y + r[5] * z, r[6] * x + r[7] * y + r[8] * z };
        Check(Near(V(e, 0f, 1f, 0f), 0f, 0f, 1f) && Near(V(e, 0f, 0f, 1f), 0f, -1f, 0f) && Near(V(ey, 0f, 0f, 1f), 1f, 0f, 0f) && Near(V(ex, 0f, 1f, 0f), 1f, 0f, 0f), "RULE trophies: turns in the game's own order (z, x, y) and sense");
        // A head whose face looks up in its own frame (+y), hung by a child turned a quarter: the face to the room, whatever its shape.
        var m = TrophyPose.Hung(none, zero, About(0, 90f), one, zero, zero, one);
        Check(Near(To(m, 0f, 1f, 0f), 0f, 0f, 1f), "RULE trophies: the attach child's own turn brings the face out of the wall");
        // Two kinds that differ only in their data hang differently: the kind's own offset is applied after the child's turn, in the child's frame.
        var o = TrophyPose.Hung(none, zero, About(0, 90f), one, new[] { 0.1f, 0.2f, 0.3f }, new[] { 0f, 0f, 90f }, new[] { 2f, 2f, 2f });
        Check(Near(To(o, 0f, 0f, 0f), 0.1f, 0.2f, 0.3f) && Near(To(o, 1f, 0f, 0f), 0.1f, 0.2f, 2.3f), "RULE trophies: a kind's own move, turn and size for an upright stand are applied on top of its child's");
        // The stand's attach point is itself turned: everything turns with it, the move included.
        var w = TrophyPose.Hung(About(1, 90f), new[] { 0f, 0f, 1f }, none, new[] { 3f, 1f, 1f }, zero, zero, one);
        Check(Near(To(w, 0f, 0f, 0f), 1f, 0f, 0f) && Near(To(w, 1f, 0f, 0f), 1f, 0f, -3f), "RULE trophies: the stand's own turn carries the child and its move");
        var l = TrophyPose.Lying();
        Check(Near(To(l, 0f, 1f, 0f), 0f, 0f, 1f) && Near(To(l, 0f, 0f, 1f), 0f, 1f, 0f), "RULE trophies: without stand data the drop model is tipped forward: the side that looked up looks into the room");
        // Fitted, never turned: the measured trophies' boxes in the gable place and on the plaque.
        string bad = null; int kinds = 0;
        foreach (var r in LiveStock.Rows.Select(x => x.Split('|')).Where(x => x[1] == "Trophy" && MeasuredSizes.Of(x[0]) != null))
        {
            var z = MeasuredSizes.Of(r[0]).Value; kinds++;
            foreach (var (pw, ph, pd) in new[] { (0.41f, 0.41f, 0.28f), (0.35f, 0.30f, 0.35f) }) foreach (float back in new[] { 0f, 0.5f })
            {
                float x0 = -0.3f * z.x, y0 = -0.6f * z.z, z0 = -back * z.y;   // as hung: x along, its length up, its thickness out
                var f = TrophyPose.Fit(x0, y0, z0, x0 + z.x, y0 + z.z, z0 + z.y, pw, ph, pd);
                float a0 = f.X + x0 * f.Scale, a1 = a0 + z.x * f.Scale, b0 = f.Y + y0 * f.Scale, b1 = b0 + z.z * f.Scale, c0 = f.Z + z0 * f.Scale, c1 = c0 + z.y * f.Scale;
                if (f.Scale > 1f || a0 < -pw / 2f - 1e-3f || a1 > pw / 2f + 1e-3f || b0 < -ph / 2f - 1e-3f || b1 > ph / 2f + 1e-3f || c1 > pd / 2f + 1e-3f) bad ??= r[0] + " leaves its place";
                float sunk = -pd / 2f - c0; if (sunk < -1e-3f || sunk > 0.0301f || (back == 0f && sunk > 1e-3f)) bad ??= $"{r[0]} is {sunk:F3} m in the board";
                var s = TrophyPose.Fit(x0, y0, z0, x0 + z.x, y0 + z.z, z0 + z.y, pw, ph, pd, true);
                if (Math.Abs(s.Y + y0 * s.Scale + ph / 2f) > 1e-3f) bad ??= r[0] + " does not stand on its shelf";
            }
        }
        Check(bad == null && kinds > 30, $"RULE trophies: every measured kind is fitted inside its place, its back on the board (at most 3 cm of neck in it), never above its own size ({kinds} kinds; {bad ?? "ok"})");
        string pres = Read("Display/ShelfPresenter.cs"), look = Read("Display/ItemLook.cs");
        Check(pres.Contains("var look = ItemLook.GetHung(e.Prefab);") && pres.Contains("look.BuildHung(at.transform, box.Sx, box.Sy, box.Sz, m.Yaw, e.Variant, \"gable mount\")") && pres.Contains("hung.BuildHung(at.transform, axh ? q.Sx : q.Sz, q.Sy, axh ? q.Sz : q.Sx, p.Yaw + q.Yaw")
            && pres.Contains("look.ItemType == \"Trophy\" && ItemLook.GetHung(c.Prefab) is ItemLook head"), "glue: the gables, the trophy boards and a trophy waiting on a plain shelf all draw the hung look");
        Check(look.Contains("TrophyPose.Hung(wall, V(attach.localPosition), Q(attach.localRotation), V(attach.localScale), V(off.m_position), V(off.m_rotation), V(off.m_scale))") && look.Contains("GetPrefab(\"itemstand\")") && look.Contains("ItemStand.Orientation.Vertical")
            && look.Contains("if (big >= 0 && worn == null && hung == null)") && look.Contains("look.HeadDown = hung == null && "), "glue: the turn comes from the game's upright item stand and the kind's own data, and nothing squares it up or turns it over afterwards");
    }
}
