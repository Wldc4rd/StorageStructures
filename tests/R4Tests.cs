// real-r4 (realism round 4). Step 2: every place a copy is drawn has a size rule or a commented exemption (a scan of every Build
// call in src/), no non-exempt place draws a copy over 0.35 m across, and gem-like kinds of any section go in the low trays as a few
// small copies (seen in a client: rows of single gems lying a pace apart on a rack's top board).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using StorageStructures.Display;
using StorageStructures.Logic;

static class R4Tests
{
    static ItemFacts F(string prefab, string type, int stack = 1, int max = 1, params string[] tags)
    {
        var f = new ItemFacts { Prefab = prefab, Token = "$item_" + prefab.ToLowerInvariant(), Type = type, Stack = stack, MaxStack = max, Quality = 1 };
        foreach (var t in tags) f.Tags.Add(t);
        return f;
    }
    static DisplayIndex Index(IEnumerable<ItemFacts> items) { var i = new DisplayIndex(SectionTable.Default()); i.Rebuild(items); return i; }
    public static string Src(string rel) => System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../src/" + rel));

    // Every place string a Build call in src/ can pass: literals, SizeCap.SamplePlace, and "<unit id> cell" for every unit type.
    public static List<string> DrawnPlaces(out int calls)
    {
        var places = new List<string>();
        calls = 0;
        foreach (var file in System.IO.Directory.GetFiles(Src(""), "*.cs", System.IO.SearchOption.AllDirectories))
        {
            if (file.Contains("/obj/") || file.Contains("/bin/")) continue;
            foreach (Match m in Regex.Matches(System.IO.File.ReadAllText(file), @"\.Build\(([^;]*?)\)\s*;"))
            {
                string args = m.Groups[1].Value;
                if (!args.Contains("Vector3") && !args.Contains("box")) continue;   // the unit planner's own Build(idx, ...) is not a draw
                calls++;
                var lit = Regex.Matches(args, "\"([a-z ]+)\"").Cast<Match>().Select(x => x.Groups[1].Value).ToList();
                if (args.Contains("type.Id + \" cell\"")) places.AddRange(UnitTypes.All.Concat(UnitTypes.SectionOnly).Concat(StoreUnits.Types).Concat(WornUnits.Types).Select(t => t.Id + " cell"));
                else if (args.EndsWith("variant, place")) continue;   // and Pile's
                  // SetDown's own: its callers' places are read below
                else if (args.Contains("WornUnits.TrinketBoard + \" cell\"")) places.Add(WornUnits.TrinketBoard + " cell");
                else if (args.Contains("SizeCap.SamplePlace")) places.Add(SizeCap.SamplePlace);
                else if (lit.Count > 0) places.Add(lit.Last());
                else places.Add("<unread: " + args.Trim() + ">");
            }
        }
        // The set-down helper passes its place on: every caller names a unit's cell.
        var down = Regex.Matches(System.IO.File.ReadAllText(Src("Display/ShelfPresenter.cs")), @"(?:SetDown|= Pile)\(cell\.transform[^;]*;").Cast<Match>().ToList();
        if (down.Count == 0 || down.Any(m => !m.Value.Contains("type.Id + \" cell\""))) places.Add("<unread: SetDown>");
        return places.Distinct().ToList();
    }

    // real-r4 step 3: the pale flat patches beside the crates = a big sheet kind in many shelf cells (72 stacks of one scroll in the live
    // warehouse), each one copy lying flat at 0.28 m. Now boxed like the shared-model kinds when it fills SheetCells or more cells.
    public static void Sheets(Action<bool, string> Check)
    {
        var scroll = ("PT_EnchantScroll", 0.843f, 0.178f, 0.838f);
        Check(SizeCap.IsSheet(0.843f, 0.178f, 0.838f) && !ShownOrient.IsFlat(0.843f, 0.178f, 0.838f), "sheet: the measured scroll (y 0.211 of its width) is a sheet, and NOT flat by the on-edge rule (so it lay flat on the board)");
        Check(!SizeCap.IsSheet(0.229f, 0.107f, 0.364f) && !SizeCap.IsSheet(0.530f, 0.321f, 0.502f) && !SizeCap.IsSheet(0.221f, 0.418f, 0.161f) && !SizeCap.IsSheet(0.232f, 0.091f, 0.236f),
            "RULE sheet: a gem, the hall-room rock, a tall vessel and a small token are not sheets (only BIG and thin)");
        // Small thin things are not sheets (they stand on edge by the flat rule): a treasure map (71 stacks live) and a trinket.
        Check(!SizeCap.IsSheet(0.540f, 0.072f, 0.098f) && !SizeCap.IsSheet(0.155f, 0.025f, 0.120f)
              && !SizeCap.Boxed(Enumerable.Repeat(("PoV_TreasureMap_BlackForest", 0.540f, 0.072f, 0.098f), 71).ToList(), true, true).Contains("PoV_TreasureMap_BlackForest"),
            "RULE sheet is big: a treasure map in 71 cells and a small trinket are not sheets (they stand on edge instead)");
        var cells = Enumerable.Repeat(scroll, 72).ToList();
        var set = SizeCap.Boxed(cells, true, true);
        Check(set.Contains("PT_EnchantScroll"), "RULE sheets in crates: a sheet kind in 72 shelf cells is boxed (crate + its picture card)");
        Check(!SizeCap.Boxed(Enumerable.Repeat(scroll, SizeCap.SheetCells - 1).ToList(), true, true).Contains("PT_EnchantScroll") && SizeCap.Boxed(Enumerable.Repeat(scroll, SizeCap.SheetCells).ToList(), true, true).Contains("PT_EnchantScroll"),
            $"RULE sheet threshold: boxed from {SizeCap.SheetCells} cells on, not below");
        Check(!SizeCap.Boxed(cells, true, false).Contains("PT_EnchantScroll") && SizeCap.Boxed(cells, false, true).Count == 0, "RULE sheets switch: off = round 3's boxed set; Size cap off = nothing boxed");
        var measuredCells = RealTests2.Measured.Where(m => m.prefab != "Stone").SelectMany(m => Enumerable.Repeat(m, 2)).ToList();
        var before = SizeCap.Boxed(measuredCells, true); var after = SizeCap.Boxed(measuredCells, true, true);
        Check(before.IsSubsetOf(after), "RULE sheets never undo: every kind boxed in round 3 is still boxed");
        string pres = System.IO.File.ReadAllText(Src("Display/ShelfPresenter.cs"));
        Check(pres.Contains("return SizeCap.Boxed(kinds, true, sheets);") && pres.Contains("sheets = sizeCap && DisplayConfig.SheetCrates != null && DisplayConfig.SheetCrates.Value;") && pres.Contains("(sheets ? 4 : 0)")
              && System.IO.File.ReadAllText(Src("Display/IndexBinding.cs")).Contains("SheetCrates = config.Bind(\"Display\", \"Sheets in crates\", true,"),
            "RULE sheets source: the presenter boxes with the switch (needs Size cap), the flip redraws; [Display] Sheets in crates default true; the planner never sees it");
        // Own check after the round: the jewel switch's wiring in the presenter had no test (a presenter that never passes it survived).
        Check(pres.Contains("bool jewels = trays && DisplayConfig.JewelTrays != null && DisplayConfig.JewelTrays.Value;") && pres.Contains("ShownRules.CabinetLookup(cabinets, map, crates, trays, bunchCrates, jewels, combined)")
              && System.IO.File.ReadAllText(Src("Display/IndexBinding.cs")).Contains("JewelTrays = config.Bind(\"Display\", \"Jewels in trays\", true,"),
            "RULE jewels source: the presenter passes the switch (needs Gem trays) to the cabinet lookup; [Display] Jewels in trays default true");
    }

    // real-r4 step 4: lid samples only where they tell something; off = round 3 (a sample on every crate).
    public static void Lids(Action<bool, string> Check)
    {
        string rock = SizeCap.Signature(0.530f, 0.321f, 0.502f), chest = SizeCap.Signature(0.564f, 0.272f, 0.589f), scroll = SizeCap.Signature(0.843f, 0.178f, 0.838f);
        var bay = new List<string> { rock, rock, rock, chest, scroll };
        Check(!SizeCap.LidSample(bay, rock, true) && SizeCap.LidSample(bay, chest, true) && SizeCap.LidSample(bay, scroll, true),
            "RULE lid samples: three rock-model crates in one bay show no sample; a chest and a scroll alone with their model keep theirs");
        Check(bay.All(sg => SizeCap.LidSample(bay, sg, false)) && SizeCap.LidSample(null, rock, true), "RULE lid samples off: a sample on every crate (round 3)");
        Check(SizeCap.LidSample(new List<string> { rock }, rock, true) && !SizeCap.LidSample(new List<string> { rock, rock }, rock, true), "RULE lid samples: alone keeps it, two alike lose it");
        string pres = System.IO.File.ReadAllText(Src("Display/ShelfPresenter.cs"));
        // Off = round 3 field for field: the sample code inside the guard is round 3's lines; the plan, pick table and card do not change.
        Check(pres.Contains("if (SizeCap.LidSample(boxedSigs, SizeCap.Signature(look.B.size.x, look.B.size.y, look.B.size.z), lidOnlyDifferent))")
              && pres.Contains("made += look.Build(smp.transform, new Vector3(sb.Sx, sb.Sy, sb.Sz), p.Yaw, c.Variant, SizeCap.SamplePlace);")
              && pres.Contains("if (cards) made += Card(jit.transform, c.Prefab, c.Variant, SizeCap.CardBox(")
              && pres.Contains("lidOnlyDifferent = cards && DisplayConfig.LidSamples != null && DisplayConfig.LidSamples.Value;") && pres.Contains("(lidOnlyDifferent ? 8 : 0)")
              && System.IO.File.ReadAllText(Src("Display/IndexBinding.cs")).Contains("LidSamples = config.Bind(\"Display\", \"Lid samples only when different\", true,")
              && !System.IO.File.ReadAllText(Src("Display/UnitPlan.cs")).Contains("LidSample") && !System.IO.File.ReadAllText(Src("Display/PickTableBuild.cs")).Contains("LidSample"),
            "RULE lid samples source: only the sample is guarded (crate and card drawn as before), the switch needs Crate cards and redraws; the planner and the label never see it (every kind and count stays named)");
        // In the measured warehouse: how many boxed crates lose their sample, by bay of the real plan.
        var runs = ShelfLayout.Runs(Size.Warehouse, 10, 6, 12);
        var items = UnitTests.Mixed(2400).ToList();
        foreach (var m in RealTests2.Measured) if (m.prefab != "Stone") for (int k = 0; k < 2; k++) items.Add(F(m.prefab, "Material", 10, 50, "modded"));
        var idx = Index(items);
        var plan = UnitPlanner.Plan(idx, runs, 2400, 1, 2400, ShownRules.CabinetLookup(true, null, true, true, true, true), null);
        var ext = RealTests2.Measured.ToDictionary(m => m.prefab, m => m);
        var shelfCells = plan.Bays.Where(b => b.Type == UnitTypes.Shelf).SelectMany(b => b.Cells).Where(c => ext.ContainsKey(c.Prefab)).ToList();
        var set = SizeCap.Boxed(shelfCells.Select(c => ext[c.Prefab]).ToList(), true, true);
        int boxedN = 0, kept = 0;
        foreach (var b in plan.Bays.Where(b => b.Type == UnitTypes.Shelf))
        {
            var sigs = b.Cells.Where(c => set.Contains(c.Prefab)).Select(c => SizeCap.Signature(ext[c.Prefab].bx, ext[c.Prefab].by, ext[c.Prefab].bz)).ToList();
            foreach (var sg in sigs) { boxedN++; if (SizeCap.LidSample(sigs, sg, true)) kept++; }
        }
        Check(boxedN > 20 && kept < boxedN / 2, $"lid samples, measured warehouse: {kept} of {boxedN} boxed crates keep a sample (the rest show only their card)");
    }

    // real-r4 step 5: effect-named mesh parts are not copied; nothing but meshes is ever copied; never worse.
    public static void Effects(Action<bool, string> Check)
    {
        string[] fx = { "GlowFX", "vfx_sparkle", "Flare", "halo (1)", "Shadow", "blob_shadow", "Decal", "Projector", "Particles", "ground_glow", "Aura", "lightning_beam" };
        string[] mesh = { "default", "Cube", "body", "crystal_mesh", "Raspberry", "flowfx_x", "Glowberry", "shadowmetal_bar", "high", "New", "plank (5)", "Effector" };
        Check(fx.All(LookParts.IsEffectName) && !mesh.Any(LookParts.IsEffectName),
            $"RULE effect names: whole words only ({string.Join(", ", fx.Where(n => !LookParts.IsEffectName(n)).Concat(mesh.Where(LookParts.IsEffectName)).DefaultIfEmpty("all right"))})");
        var chains = new List<IReadOnlyList<string>> { new[] { "model" }, new[] { "plane", "shadow" }, new[] { "quad", "GlowFX" }, new[] { "gem", "model" } };
        var keep = LookParts.Keep(chains, true);
        Check(keep.SequenceEqual(new[] { true, false, false, true }), "RULE strip: a part under a shadow or glow parent is not copied; the item's own meshes are");
        var onlyFx = new List<IReadOnlyList<string>> { new[] { "Glow" }, new[] { "flare" } };
        Check(LookParts.Keep(onlyFx, true).All(k => k) && LookParts.Keep(chains, false).All(k => k), "RULE strip never worse: a look made only of effect-named parts keeps them all (still drawn); off keeps everything");
        string look = System.IO.File.ReadAllText(Src("Display/ItemLook.cs"));
        Check(look.Contains("var keep = LookParts.Keep(chains, true);") && look.Contains("if (!keep[ci]) { look.Stripped.Add(cands[ci].r.name); continue; }")
              && !look.Contains("AddComponent<Light") && !look.Contains("AddComponent<ParticleSystem") && !look.Contains("AddComponent<Animator") && !look.Contains("CopyComponent")
              && System.Text.RegularExpressions.Regex.Matches(look, @"AddComponent<").Count == 2,
            "RULE copies are meshes only: ItemLook adds exactly a MeshFilter and a MeshRenderer per part (no light, particle system or animator of the item's own), effect-named parts dropped by LookParts");
        string line = SizeLog.Line("X", 1, 1, 1, 1, 1, 1, 1, "shelf cell", new[] { "Glow" });
        Check(line.EndsWith("on a shelf cell; stripped: Glow.") && SizeLog.Line("X", 1, 1, 1, 1, 1, 1, 1, "shelf cell", new string[0]) == SizeLog.Line("X", 1, 1, 1, 1, 1, 1, 1, "shelf cell"),
            "RULE size log: a kind with stripped parts says so on its line; others unchanged");
    }

    // real-r4 step 6: the size log is never cut silently; card lines carry their place.
    public static void Log(Action<bool, string> Check)
    {
        var seen = new HashSet<string>(); var over = new HashSet<string>();
        for (int i = 0; i < SizeLog.Cap + 7; i++) SizeLog.Take(seen, over, "k" + i);
        SizeLog.Take(seen, over, "k0"); SizeLog.Take(seen, over, "k" + (SizeLog.Cap + 1));
        Check(seen.Count == SizeLog.Cap && over.Count == 7, $"RULE size log tail: {SizeLog.Cap} logged, the 7 kinds past the cap counted once each ({over.Count}), a logged kind is never counted as left out");
        Check(SizeLog.Tail(300, 7) == "Shown size: 300 kinds logged, 7 more kinds NOT logged (the size log stops at 10000 kinds a session).", "RULE size log tail line");
        Check(SizeLog.CardLine("PT_EnchantScroll", 0.13f, SizeLog.CardPlace) == "Shown size: PT_EnchantScroll card 0.130 m square on a crate front.", "RULE size log: a card line names its place");
        string pres = System.IO.File.ReadAllText(Src("Display/ShelfPresenter.cs")), look = System.IO.File.ReadAllText(Src("Display/ItemLook.cs"));
        Check(pres.Contains("ItemLook.SizeTail();") && pres.Contains("ItemLook.CardSize(prefab, q.Sx);") && look.Contains("SizeLog.Take(sized, NotLogged, Prefab)") && look.Contains("if (!Plugin.DevCommandsOn || NotLogged.Count <= tailSaid) return;"),
            "RULE size log glue: dev-only, the tail after each drawing pass when the left-out count grew, a line per card kind");
    }

    public static void Run(Action<bool, string> Check)
    {
        Log(Check);
        Effects(Check);
        Sheets(Check);
        Lids(Check);
        // --- every drawn place has a rule or an exemption ---
        var places = DrawnPlaces(out int calls);
        var none = places.Where(p => !SizeCap.TryRule(p, out _) && !SizeCap.IsExempt(p)).ToList();
        Check(calls >= 8 && none.Count == 0, $"RULE every place: each of {places.Count} places the {calls} Build calls in src/ can draw on has a SizeCap rule or a commented exemption (none: {string.Join(", ", none)})");
        Check(SizeCap.Exempt.All(e => e.Length == 2 && e[1].Length > 10) && SizeCap.Exempt.Select(e => e[0]).Intersect(SizeCap.Rules.Select(r => r.Place)).Count() == 0,
            "RULE exemptions: each has a reason, and no place is both capped and exempt");
        foreach (var e in new[] { "weaponrack cell", "gable mount", "rafter segment" })
            Check(SizeCap.IsExempt(e), $"exempt by design: {e}");
        // --- no non-exempt place draws a copy over 0.35 m across; only a hung hide is taller, at most 0.90 m ---
        int over = 0; string firstOver = null;
        foreach (var r in SizeCap.Rules)
        {
            var c = SizeCap.Apply(3f, 3f, 3f, r.Place, true);
            float across = Math.Max(c.x, c.z), up = c.y;
            bool ok = across <= SizeCap.MaxAcross + 1e-6f && (up <= SizeCap.MaxAcross + 1e-6f || (r.AbsY > 0f && up <= SizeCap.MaxHungY + 1e-6f));
            if (!ok) { over++; firstOver ??= $"{r.Place} {c.x:F2} x {c.y:F2} x {c.z:F2}"; }
        }
        Check(over == 0, $"RULE 0.35 m: no capped place draws a copy wider than {SizeCap.MaxAcross} m in a 3 m box; only hung hides are taller, to {SizeCap.MaxHungY} m ({over} over{(firstOver == null ? "" : "; first " + firstOver)})");
        Check(SizeCap.TryRule("hook", out var hk) && SizeCap.TryRule("hook bunch", out _) && SizeCap.TryRule("bin cell", out _) && SizeCap.TryRule("rail cell", out var rl) && rl.AbsY > 0f && hk.Abs <= 0.35f,
            "RULE holes closed: hook, hook bunch, bin and rail cells have rules (rail hangs like the hide rack)");

        // --- gems: which kinds are jewels (name patterns, modded names in) ---
        string[] yes = { "PT_Jewel_BloodSeal", "PT_Jewel_TideShell", "PT_GemUncutEffect", "MeadowsCrystal_RtD", "BlackForestCrystal_RtD", "GemstoneBlue", "AncientGemstoneRed", "SomeMod_JewelOfFoo" };
        string[] no = { "PT_HallRoom_Gemcutter_Forest", "PT_HallRoomU_MonolithHall", "CopperOre", "Upgrader1Weapon", "PT_EnchantScroll", "Stone", "CrystalSeed", "Raspberry" };
        Check(yes.All(StoreKinds.IsJewel) && !no.Any(StoreKinds.IsJewel), $"RULE jewel class: {string.Join(", ", yes.Where(p => !StoreKinds.IsJewel(p)).Concat(no.Where(StoreKinds.IsJewel)).DefaultIfEmpty("all right"))}");
        Check(CabinetFamilies.For("PT_Jewel_BloodSeal", "modded", null, false, true, true, true, true, true) == CabinetFamilies.Tray
              && CabinetFamilies.For("PT_Jewel_BloodSeal", "modded", null, false, true, true, true, true, false) == null
              && CabinetFamilies.For("PT_Jewel_BloodSeal", "modded", null, false, true, true, false, true, true) == null
              && CabinetFamilies.For("Upgrader1Weapon", "modded", null, false, true, true, true, true, true) == null,
            "RULE jewel route: with Gem trays and Jewels in trays on, a modded jewel takes the tray; either switch off = no change; a vessel does not");

        // --- the plan: a warehouse holding the measured shelf kinds plus the live crystals ---
        var runs = ShelfLayout.Runs(Size.Warehouse, 10, 6, 12); var infos = ShelfLayout.BayInfos(runs);
        var items = UnitTests.Mixed(2400).ToList();
        foreach (var m in RealTests2.Measured) if (m.prefab != "Stone") for (int k = 0; k < 2; k++) items.Add(F(m.prefab, "Material", 10, 50, "modded"));
        foreach (var p in new[] { "MeadowsCrystal_RtD", "BlackForestCrystal_RtD" }) for (int k = 0; k < 4; k++) items.Add(F(p, "Material", 40, 50, "modded"));
        var idx = Index(items);
        var on = UnitPlanner.Plan(idx, runs, 2400, 1, 2400, ShownRules.CabinetLookup(true, null, true, true, true, true), null);
        var off = UnitPlanner.Plan(idx, runs, 2400, 1, 2400, ShownRules.CabinetLookup(true, null, true, true, true, false), null);
        var r3 = UnitPlanner.Plan(idx, runs, 2400, 1, 2400, ShownRules.CabinetLookup(true, null, true, true, true), null);
        var jewelCells = on.Bays.SelectMany(b => b.Cells.Select(c => (b, c))).Where(x => StoreKinds.IsJewel(x.c.Prefab)).ToList();
        Check(jewelCells.Count > 0 && jewelCells.All(x => x.b.Type == CabinetFamilies.Tray && x.c.Models >= 1 && x.c.Models <= 4),
            $"RULE jewels in trays: every jewel cell ({jewelCells.Count}) is a tray with 1..4 small copies, none on a shelf board alone ({jewelCells.Count(x => x.b.Type != CabinetFamilies.Tray)} not)");
        Check(on.NotShownKinds <= off.NotShownKinds && on.Sections.Sum(g => g.Shown) + on.NotShownKinds == idx.Models,
            $"RULE jewels never worse: {on.NotShownKinds} <= {off.NotShownKinds} kinds not shown; no count lost");
        Check(CabinetPlanTests.Digest(off) == CabinetPlanTests.Digest(r3), "RULE jewels switch off: the plan is round 3's field for field");
        var tbl = PickTableBuild.From(on, infos, ShelfLayout.Places(runs), idx);
        Check(jewelCells.All(x => tbl.Boxes.Any(b => b.Prefab == x.c.Prefab && b.Token != null && b.Total > 0)), "RULE label: every jewel tray cell is named with its count");

        // --- drawn sizes: a jewel in a tray, a vessel (Upgrader) on a shelf cell ---
        var places2 = ShelfLayout.Places(runs);
        var tray = UnitTypes.Get(CabinetFamilies.Tray);
        var tp = ShelfLayout.CellPlace(places2, infos[0], tray.CellsPerLevel, 0, tray.CellFillH);
        float worst = 0f;
        for (int n = 1; n <= 4; n++)
            foreach (var q in CabinetArrange.Boxes(tray.Arrange, n, tp.Sx * 0.9f, tp.Sy * 0.9f, tp.Sz * 0.9f, CabinetArrange.RunAlongX(tp.Yaw)))
            {
                var c = SizeCap.Apply(q.Sx, q.Sy, q.Sz, "tray cell", true);
                var pose = ShownOrient.Fit(0.229f, 0.107f, 0.364f, c.x, c.y, c.z, tp.Yaw + q.Yaw, ShownOrient.MaxNatural);
                worst = Math.Max(worst, Math.Max(pose.FootX, Math.Max(pose.FootZ, pose.Height)) * pose.Scale);
            }
        Check(worst > 0.05f && worst <= 0.20f + 1e-4f, $"RULE jewel size: a gem in a tray is drawn at most 0.20 m long (largest {worst:F3} m; it was 0.28 m alone on a shelf)");
        var sp = ShelfLayout.CellPlace(places2, infos[0], 2, 0, UnitTypes.Get(UnitTypes.Shelf).CellFillH);
        var sc = SizeCap.Apply(sp.Sx * 0.9f, sp.Sy * 0.9f, sp.Sz * 0.9f, "shelf cell", true);
        bool flat = ShownOrient.FlatOnEdge(0.221f, 0.418f, 0.161f, "shelf cell", true);
        var vp = ShownOrient.Fit(0.221f, 0.418f, 0.161f, sc.x, sc.y, sc.z, sp.Yaw, ShownOrient.MaxNatural);
        Check(!flat && vp.Pitch == 0f && vp.Roll == 0f && vp.Height * vp.Scale <= SizeCap.MaxAcross + 1e-4f && vp.Height * vp.Scale > 0.2f,
            $"RULE vessel: a tall vessel (0.42 m natural) stands upright on a shelf at the cap ({vp.Height * vp.Scale:F3} m tall)");
    }
}
