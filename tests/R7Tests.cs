// real-r7: containers by family for the loose pairs (tubs, trinket trays, bottle crates), and the counts of a full warehouse.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class R7Tests
{
    static ItemFacts F(string prefab, string type, int stack = 1, int max = 1, params string[] tags)
    {
        var f = new ItemFacts { Prefab = prefab, Token = "$item_" + prefab.ToLowerInvariant(), Type = type, Stack = stack, MaxStack = max, Quality = 1 };
        foreach (var t in tags) f.Tags.Add(t);
        return f;
    }
    public static DisplayIndex Index(IEnumerable<ItemFacts> items) { var i = new DisplayIndex(SectionTable.Default()); i.Rebuild(items); return i; }

    public const Combined R6 = Combined.Scrolls | Combined.Armour | Combined.Bars;
    public const Combined R7 = R6 | Combined.Tubs | Combined.Trays | Combined.Bottles;

    // A store like the live warehouse's loose shelves (size log): many small kinds of one or two stacks per family, plus weapons,
    // armour, bars, scroll tokens and plain materials around them.
    public static List<ItemFacts> Loose()
    {
        var L = new List<ItemFacts>();
        string[] seeds = { "BeechSeeds", "KaleSeeds", "PT_SeedLingonberry", "PT_SeedRaspberry", "PT_SeedThistle", "PineCone", "PlantSeedMistlands_RtD", "Seed_Cucumber_RtD", "CarrotSeeds", "TurnipSeeds", "OnionSeeds", "BirchSeeds" };
        for (int i = 0; i < seeds.Length; i++) for (int k = 0; k <= i % 3; k++) L.Add(F(seeds[i], "Material", 10 + i, 100));
        string[] produce = { "Cloudberry", "Lingonberry", "Raspberry", "MushroomYellow", "Blueberries", "Vegetable_Corn_RtD" };
        for (int i = 0; i < produce.Length; i++) L.Add(F(produce[i], "Consumable", 20, 50, "produce"));
        string[] apo = { "Feathers", "GreydwarfEye", "WolfFang", "Needle", "Hook", "QueenBee", "SerpentScale", "WolfHairBundle", "Chitin", "Carapace" };
        for (int i = 0; i < apo.Length; i++) for (int k = 0; k <= i % 4; k++) L.Add(F(apo[i], "Material", 30, 50));
        string[] glow = { "SurtlingCore", "Thunderstone", "Wisp", "BlackCore" };
        for (int i = 0; i < glow.Length; i++) L.Add(F(glow[i], "Material", 10, 20));
        for (int i = 0; i < 20; i++) L.Add(F(i % 3 == 0 ? "PT_Ring_T" + i : i % 3 == 1 ? "ArmorTrinket" + i + "_DO" : "BeltKey" + i, i % 2 == 0 ? "Utility" : "Trinket", 1, 1));
        L.Add(F("SaddleLox", "Utility", 1, 1));
        string[] meads = { "MeadHealthMinor", "MeadStaminaMinor", "VC_HerbalRemedy", "VC_TyrBoozyMead", "VC_VitkiMead", "VC_ShroomMead", "MeadPoisonResist", "MeadFrostResist", "MeadEitrMinor", "MeadTasty", "VC_FulingMedicine", "MeadBugRepellent", "MeadLightfoot", "MeadStrength" };
        for (int i = 0; i < meads.Length; i++) L.Add(F(meads[i], "Consumable", 5, 10, "mead"));
        for (int i = 0; i < 30; i++) L.Add(F("Sword" + i, "OneHandedWeapon", 1, 1));
        for (int i = 0; i < 12; i++) L.Add(F("ArmorX" + i, i % 2 == 0 ? "Chest" : "Helmet", 1, 1));
        for (int i = 0; i < 6; i++) for (int k = 0; k < 3; k++) L.Add(F("Item_Bar" + i, "Material", 30, 30, "bar"));
        L.AddRange(R6Tests.Papers(20, 10, 40));
        return L;
    }

    static (Size s, float w, float h, float d, int top) WH => UnitTests.Sizes[2];

    public static UnitPlan PlanOf(List<ItemFacts> items, Combined on, out List<Rack> runs, out DisplayIndex idx)
    {
        var (s, w, h, d, top) = WH;
        runs = ShelfLayout.Runs(s, w, h, d);
        idx = Index(items);
        return UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, null, true, true, true, true, on));
    }

    // Loose pairs: cells of a plain shelf bay holding a kind of the given sections.
    static int ShelfCells(UnitPlan p, Func<string, bool> sec)
        => p.Bays.Where(b => b.Type == UnitTypes.Shelf && b.SectionId != null && sec(b.SectionId.Split('/')[0])).Sum(b => b.Cells.Count);

    public static void Run(Action<bool, string> Check)
    {
        Classifier(Check);
        Planner(Check);
        Geometry(Check);
        Counts(Check);
        Scrolls(Check);
        Bars(Check);
        Armour(Check);
    }

    // Step 4: hung armour faces the room and hangs at the front, under the aisle's light. Shapes from the size log (x, y, z in metres).
    static readonly float[][] ArmourShapes =
    {
        new[] { 0.607f, 0.144f, 0.627f }, new[] { 0.564f, 0.272f, 0.589f }, new[] { 0.701f, 0.316f, 0.686f }, new[] { 0.643f, 0.599f, 0.625f },
        new[] { 0.782f, 0.306f, 0.713f }, new[] { 0.719f, 0.247f, 0.669f }, new[] { 0.515f, 0.304f, 0.498f }, new[] { 0.355f, 0.116f, 0.367f },
        new[] { 0.480f, 0.587f, 0.615f }, new[] { 0.312f, 0.054f, 0.368f },
    };
    static void Armour(Action<bool, string> Check)
    {
        bool faces = true, oldEdge = false; string why = null;
        foreach (var yaw in new[] { 0f, 90f, 180f, -90f })
        {
            double r = yaw * Math.PI / 180.0; float rx = (float)Math.Round(Math.Sin(r)), rz = (float)Math.Round(Math.Cos(r));   // the room direction
            foreach (var a in ArmourShapes)
            {
                var p = ShownOrient.FitHungFace(a[0], a[1], a[2], 0.3f, 0.45f, 0.3f, yaw);
                var (ux, uz) = ShownOrient.UpFaceDir(p);
                if (ux * rx + uz * rz < 0.99f) { faces = false; why = $"shape {a[0]}x{a[1]}x{a[2]} yaw {yaw}: up face ({ux:F2},{uz:F2})"; }
                var o = ShownOrient.FitHung(a[0], a[1], a[2], 0.3f, 0.45f, 0.3f, yaw);
                var (ox, oz) = ShownOrient.UpFaceDir(o);
                if (Math.Abs(ox * rx + oz * rz) < 0.5f) oldEdge = true;
            }
        }
        Check(faces, "RULE armour pegs: every hung garment shape from the size log shows its broad face to the room" + (why == null ? "" : " [" + why + "]"));
        Check(oldEdge, "READ armour pegs: with round 6's hang some garment shapes hung edge-on to the aisle (the cause this step fixes)");
        // The pole at the front, the pieces in front of the cell, inside it.
        bool front = true, inside = true;
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d); var infos = ShelfLayout.BayInfos(runs); var places = ShelfLayout.Places(runs); var st = Layout.StyleOf(s);
            var t = UnitTypes.Get(CabinetFamilies.ArmourRack);
            foreach (var bi in infos)
            {
                var run = runs[bi.RackIndex];
                foreach (var pt in UnitTypes.BayParts(t, run, bi.Bay - infos.First(x => x.RackIndex == bi.RackIndex).Bay, st).Where(x => x.Fit == Fit.Beam))
                {
                    float frontEdge = run.AlongZ ? (run.FaceX > 0 ? run.X1 : run.X0) : (run.FaceZ > 0 ? run.Z1 : run.Z0);
                    float c = run.AlongZ ? pt.Cx : pt.Cz;
                    if (Math.Abs(Math.Abs(c - frontEdge) - CabinetArrange.PegIn) > 1e-3f) front = false;
                }
                for (int cell = 0; cell < UnitTypes.CellsPerBay(t, run.Levels); cell++)
                {
                    var p = ShelfLayout.CellPlace(places, bi, t.CellsPerLevel, cell, t.CellFillH);
                    float bx = p.Sx * 0.9f, by = p.Sy * 0.9f, bz = p.Sz * 0.9f;
                    bool ax = CabinetArrange.RunAlongX(p.Yaw);
                    double rr = p.Yaw * Math.PI / 180.0; float f = ax ? (float)Math.Round(Math.Cos(rr)) : (float)Math.Round(Math.Sin(rr));
                    for (int n = 1; n <= t.ModelsFull; n++)
                        foreach (var q in CabinetArrange.FrontHang(n, bx, by, bz, p.Yaw))
                        {
                            if (Math.Abs(q.Cx) + q.Sx / 2f > bx / 2f + 1e-4f || Math.Abs(q.Cy) + q.Sy / 2f > by / 2f + 1e-4f || Math.Abs(q.Cz) + q.Sz / 2f > bz / 2f + 1e-4f) inside = false;
                            if ((ax ? q.Cz : q.Cx) * f <= 0f) front = false;
                        }
                }
            }
        }
        Check(front, "RULE armour pegs: the pole is 0.16 m in from the rack's front and the pieces hang in the front of the cell (toward the aisle lights)");
        Check(inside, "RULE armour pegs: every hung piece inside its cell");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        Check(pres.Contains("CabinetArrange.FrontHang(n, box.x, box.y, box.z, p.Yaw)") && pres.Contains("type.Id + \" cell\", true, true);"), "armour glue: front hang, broad face to the room");
    }

    // Step 3: bar piles. No furniture above the battens; bars in alternating courses; the pile's height follows stock; inside the cell.
    static void Bars(Action<bool, string> Check)
    {
        var t = UnitTypes.Get(CabinetFamilies.BarPile);
        bool noLog = true, inside = true, alternate = true, onBattens = true; string why = null;
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d); var infos = ShelfLayout.BayInfos(runs); var places = ShelfLayout.Places(runs); var st = Layout.StyleOf(s);
            foreach (var bi in infos)
            {
                var run = runs[bi.RackIndex];
                var parts = UnitTypes.BayParts(t, run, bi.Bay - infos.First(x => x.RackIndex == bi.RackIndex).Bay, st);
                for (int lv = 0; lv < run.Levels; lv++)
                {
                    float y = ShelfLayout.LevelY(run, lv);
                    foreach (var pt in parts.Where(x => x.Fit != Fit.Post))
                    {
                        float bottom = pt.Cy - pt.Sy / 2f, topY = pt.Cy + pt.Sy / 2f;
                        if (bottom >= y - ShelfLayout.BoardT - 1e-3f && bottom < y + ShelfLayout.SlotH - 0.06f && topY > y + BarStack.BattenH + 1e-3f) { noLog = false; why = $"{pt} above the battens of level {lv}"; }
                    }
                }
                for (int cell = 0; cell < UnitTypes.CellsPerBay(t, run.Levels); cell++)
                {
                    var p = ShelfLayout.CellPlace(places, bi, t.CellsPerLevel, cell, t.CellFillH);
                    for (int n = 1; n <= t.ModelsFull; n++)
                    {
                        var bars = BarStack.Bars(n, p.Sx, p.Sy, p.Sz, p.Yaw, ScrollRack.Seed("Bronze", bi.Bay, cell));
                        for (int k = 0; k < bars.Count; k++)
                        {
                            var q = bars[k];
                            if (Math.Abs(q.Cx) + q.Sx / 2f > p.Sx / 2f + 1e-4f || Math.Abs(q.Cz) + q.Sz / 2f > p.Sz / 2f + 1e-4f || q.Cy + q.Sy / 2f > p.Sy / 2f + 1e-4f) { inside = false; why = $"bar {k}/{n} {s}"; }
                            if (q.Cy - q.Sy / 2f < -p.Sy / 2f + BarStack.BattenH - 1e-4f) { onBattens = false; why = "a bar under the batten top"; }
                            bool across = Math.Abs(Math.IEEERemainder(q.Yaw, 180.0)) > 45.0;
                            if (across != ((k / 2) % 2 == 0)) { alternate = false; why = $"bar {k} course {k / 2}"; }
                        }
                    }
                }
            }
        }
        Check(noLog, "RULE bar pile: no furniture part above the battens (no beam lying on or beside the bars)" + (noLog ? "" : " [" + why + "]"));
        Check(onBattens, "RULE bar pile: the first course lies on the battens");
        Check(alternate, "RULE bar pile: courses alternate, the first across the battens, the next along" + (alternate ? "" : " [" + why + "]"));
        Check(inside, "RULE bar pile: every bar inside its cell, every size and count" + (inside ? "" : " [" + why + "]"));
        Check(BarStack.Height(2) < BarStack.Height(4) && BarStack.Height(4) < BarStack.Height(6) && BarStack.Height(6) <= ShelfLayout.SlotH * t.CellFillH,
            $"RULE bar pile: the pile grows a course with stock and fits under the level above ({BarStack.Height(2):F2}, {BarStack.Height(4):F2}, {BarStack.Height(6):F2} m)");
        Check(UnitTypes.Models(1, t.StacksPerCell, 1, t.ModelsFull, 1f) < UnitTypes.Models(t.StacksPerCell, t.StacksPerCell, 1, t.ModelsFull, 1f) && t.MinModels == 2,
            "RULE bar pile: more stacks, more bars; never one bar alone");
        var b1 = BarStack.Bars(4, 0.5f, 0.5f, 0.6f, 90f, 1u); var b2 = BarStack.Bars(4, 0.5f, 0.5f, 0.6f, 90f, 2u);
        Check(b1.Select(q => q.Cx + q.Cz).Distinct().Count() > 1 && Enumerable.Range(0, 4).Any(k => b1[k].Yaw != b2[k].Yaw), "RULE bar pile: each bar a little nudged and turned (seeded), not a grid");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        Check(pres.Contains("BarStack.Bars(n, p.Sx, p.Sy, p.Sz, p.Yaw, ScrollRack.Seed(c.Prefab, b, c.Cell))"), "bar glue: the presenter lays the bars from the pure pile");
    }

    // Step 2: the scroll rack's rolls are parchment and uneven, the tags are pinned at the hole's front a little askew.
    static void Scrolls(Action<bool, string> Check)
    {
        bool inside = true, tagFront = true, tagAbove = true, tagIn = true; string why = null;
        var lens = new HashSet<int>(); var skews = new HashSet<int>(); var tilts = new HashSet<int>(); var counts = new Dictionary<int, HashSet<int>>();
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d); var infos = ShelfLayout.BayInfos(runs); var places = ShelfLayout.Places(runs);
            var t = UnitTypes.Get(CabinetFamilies.ScrollRack);
            foreach (var bi in infos) for (int cell = 0; cell < 4 * runs[bi.RackIndex].Levels; cell++)
            {
                var p = ShelfLayout.CellPlace(places, bi, 4, cell, t.CellFillH);
                bool ax = CabinetArrange.RunAlongX(p.Yaw);
                float depth = ax ? p.Sz : p.Sx;
                foreach (var kind in new[] { "PT_HallRoom_A", "PT_EnchantScroll", "PoV_TreasureMap_Swamp" })
                {
                    uint seed = ScrollRack.Seed(kind, bi.Bay, cell);
                    for (int st = 1; st <= 12; st++)
                    {
                        int n = ScrollRack.RollsVaried(st, seed);
                        if (!counts.ContainsKey(st)) counts[st] = new HashSet<int>();
                        counts[st].Add(n);
                        if (n < ScrollRack.RollMin || n > ScrollRack.RollMax) { inside = false; why = $"{n} rolls for {st} stacks"; }
                    }
                    var rolls = ScrollRack.RollParts(ScrollRack.RollMax, p.Sx, p.Sy, p.Sz, p.Yaw, seed);
                    float topRoll = float.MinValue;
                    foreach (var r in rolls)
                    {
                        lens.Add((int)Math.Round(r.Sy * 1000)); skews.Add((int)Math.Round((r.Yaw % 90 + 90) % 90 > 45 ? (r.Yaw % 90 + 90) % 90 - 90 : (r.Yaw % 90 + 90) % 90));
                        foreach (var cn in Layout.Corners(r))
                        {
                            if (Math.Abs(cn.x) > p.Sx / 2f + 1e-3f || Math.Abs(cn.z) > p.Sz / 2f + 1e-3f || cn.y < -p.Sy / 2f - 1e-3f || cn.y > p.Sy / 2f + 1e-3f) { inside = false; why = $"roll {r} out of hole"; }
                            topRoll = Math.Max(topRoll, cn.y);
                        }
                    }
                    var tg = ScrollRack.TagOnPlate(p.Sx, p.Sy, p.Sz, p.Yaw, seed, ScrollRack.CeilAbove(false)).tag;
                    tilts.Add((int)Math.Round(tg.Tilt));
                    float across = ax ? tg.Cz : tg.Cx, along = ax ? tg.Cx : tg.Cz, diag = tg.Sx * 0.71f;
                    if (Math.Abs(Math.Abs(across) - depth / 2f) > 0.01f) { tagFront = false; why = $"tag at {across:F3} of depth {depth:F3}"; }
                    if (tg.Cy - diag < topRoll) { tagAbove = false; why = $"tag bottom {tg.Cy - diag:F3} under the top roll {topRoll:F3}"; }
                    float wAlong = ax ? p.Sx : p.Sz;
                    if (Math.Abs(along) + diag > wAlong / 2f + 1e-3f || tg.Cy + diag > -p.Sy / 2f + ShelfLayout.SlotH + 1e-3f || Math.Abs(tg.Tilt) > ScrollRack.TagTilt + 1e-3f) { tagIn = false; why = "tag out of its hole"; }
                }
            }
        }
        Check(inside, "RULE scroll rack: varied rolls (count, length, thickness, skew) stay inside their hole, 2..6 a hole" + (why == null ? "" : " [" + why + "]"));
        Check(skews.All(k => Math.Abs(k) <= ScrollRack.MaxSkew + 0.5f), $"RULE scroll rack: a roll is skewed at most {ScrollRack.MaxSkew} degrees off square");
        Check(lens.Count > 50 && skews.Count >= 8, $"RULE scroll rack: rolls are not all equal ({lens.Count} lengths, {skews.Count} skews)");
        Check(counts.Where(kv => ScrollRack.Rolls(kv.Key) > ScrollRack.RollMin && ScrollRack.Rolls(kv.Key) < ScrollRack.RollMax).All(kv => kv.Value.Count >= 2),
            "RULE scroll rack: holes with the same stock do not all show the same pile (count +-1 by seed)");
        Check(tagFront, "RULE scroll rack: the tag sits on the hole's front plane (pinned at the divider), never on the back board" + (tagFront ? "" : " [" + why + "]"));
        Check(tagAbove, "RULE scroll rack: the tag hangs above the highest roll" + (tagAbove ? "" : " [" + why + "]"));
        Check(tagIn && tilts.Count >= 10, $"RULE scroll rack: the tag is inside its hole, askew within 8 degrees ({tilts.Count} different tilts)");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        Check(pres.Contains("PrimitiveType.Cylinder") && pres.Contains("ScrollRack.TagOnPlate(p.Sx, p.Sy, p.Sz, p.Yaw, rs,") && pres.Contains("Quaternion.Euler(0f, 0f, q.Tilt)"),
            "scroll glue: rolls drawn as rods (cylinder mesh), tags pinned and tilted");
    }

    static void Classifier(Action<bool, string> Check)
    {
        Check(CombinedKinds.IsTub("apothecary", "Feathers") && CombinedKinds.IsTub("glowing", "XY_EmberCore") && !CombinedKinds.IsTub("materials", "Feathers") && !CombinedKinds.IsTub("apothecary", null),
            "RULE tubs: the SECTION decides (creature parts, cores), any name, a modded core too; not the catch-all materials");
        Check(CombinedKinds.IsTrinket("utility", "PT_Ring_Fire") && CombinedKinds.IsTrinket("utility", "XY_LuckyCharm") && !CombinedKinds.IsTrinket("utility", "SaddleLox") && !CombinedKinds.IsTrinket("utility", "XY_LeatherBackpack") && !CombinedKinds.IsTrinket("armour", "PT_Ring_Fire"),
            "RULE trays: the utility section's trinkets, rings, belts, keys (a modded charm too), never saddles or backpacks");
        Check(CabinetFamilies.ForCombined("Feathers", "apothecary", Combined.Tubs) == CabinetFamilies.TubShelf && CabinetFamilies.ForCombined("Feathers", "apothecary", R6) == null
              && CabinetFamilies.ForCombined("PT_Ring_Fire", "utility", Combined.Trays) == CabinetFamilies.TrayShelf && CabinetFamilies.ForCombined("PT_Ring_Fire", "utility", R6 | Combined.Tubs) == null,
            "RULE family shelves follow their own switches");
        Check(CabinetFamilies.WithAlt(CabinetFamilies.ProduceCrate, Combined.Tubs) == "producecrate+tubshelf" && CabinetFamilies.WithAlt(CabinetFamilies.ProduceCrate, R6) == CabinetFamilies.ProduceCrate
              && CabinetFamilies.WithAlt(CabinetFamilies.MeadRack, Combined.Bottles) == "meadrack+bottleshelf" && CabinetFamilies.WithAlt(CabinetFamilies.Tray, Combined.Trays) == "tray+trayshelf"
              && CabinetFamilies.WithAlt(CabinetFamilies.Larder, R7) == CabinetFamilies.Larder && CabinetFamilies.WithAlt(null, R7) == null,
            "RULE second choice: seeds and produce may take tubs, meads bottle crates, gems the tray shelf; each only with its switch");
        var t = UnitTypes.Get(CabinetFamilies.TubShelf);
        Check(new[] { CabinetFamilies.TubShelf, CabinetFamilies.TrayShelf, CabinetFamilies.BottleShelf }.All(id => { var u = UnitTypes.Get(id); return u.Id == id && u.Cabinet && u.Fill && u.CellsPerLevel == 4 && u.MinModels == 2 && FamilyShelf.IsFamily(u.Arrange); }),
            "RULE family shelves: cabinets of four kinds a level, filled, never one copy alone");
        Check(UnitTypes.Models(1, t.StacksPerCell, 1, t.ModelsFull, 0.1f) < UnitTypes.Models(3, t.StacksPerCell, 1, t.ModelsFull, 0.1f),
            "RULE uneven fill: a tub of three stacks shows more copies than a tub of one");
    }

    static void Planner(Action<bool, string> Check)
    {
        var items = Loose();
        var off = PlanOf(items, R6, out var runs, out var idx);
        var on = PlanOf(items, R7, out _, out _);
        Func<string, bool> fam = s => s == "seeds" || s == "produce" || s == "apothecary" || s == "glowing" || s == "utility" || s == "meads";
        int looseOff = ShelfCells(off, fam), looseOn = ShelfCells(on, fam);
        int bayOff = off.Bays.Count(b => b.Type != null), bayOn = on.Bays.Count(b => b.Type != null);
        System.Console.WriteLine($"  family shelves (Loose fixture, warehouse): loose shelf cells of the families {looseOff} -> {looseOn}; bays used {bayOff} -> {bayOn}; not shown {off.NotShownKinds} -> {on.NotShownKinds}");
        foreach (var id in new[] { CabinetFamilies.TubShelf, CabinetFamilies.TrayShelf, CabinetFamilies.BottleShelf, CabinetFamilies.ProduceCrate, CabinetFamilies.MeadRack, UnitTypes.Shelf })
            System.Console.WriteLine($"    {id}: bays {off.Bays.Count(b => b.Type == id)} -> {on.Bays.Count(b => b.Type == id)}, cells {off.Bays.Where(b => b.Type == id).Sum(b => b.Cells.Count)} -> {on.Bays.Where(b => b.Type == id).Sum(b => b.Cells.Count)}");
        Check(looseOff >= 20 && looseOn <= looseOff / 4, $"RULE family shelves: the families' loose shelf cells mostly go into vessels ({looseOff} -> {looseOn})");
        Check(on.Bays.Any(b => b.Type == CabinetFamilies.TubShelf) && on.Bays.Any(b => b.Type == CabinetFamilies.TrayShelf) && on.Bays.Any(b => b.Type == CabinetFamilies.BottleShelf),
            "RULE family shelves: the warehouse draws tubs, trinket trays and bottle crates");
        var infos0 = ShelfLayout.BayInfos(runs);
        foreach (var bu in on.Bays.Where(b => b.Type == CabinetFamilies.TubShelf || b.Type == CabinetFamilies.TrayShelf || b.Type == CabinetFamilies.BottleShelf))
        {
            var rk = runs[infos0[bu.Bay].RackIndex]; var pl = ShelfLayout.CellPlace(ShelfLayout.Places(runs), infos0[bu.Bay], 4, 0, 0.9f);
            System.Console.WriteLine($"    where: {bu.Type} bay {bu.Bay} (rack {infos0[bu.Bay].RackIndex}, {(rk.AlongZ ? "along z" : "along x")}, {rk.Levels} levels) first hole at x {pl.Cx:F1} z {pl.Cz:F1} m from the building centre (+z = door), {bu.Cells.Count} kinds");
        }
        Check(on.NotShownKinds <= off.NotShownKinds, $"RULE never worse: kinds not shown {off.NotShownKinds} -> {on.NotShownKinds}");
        Check(!off.Bays.Any(b => b.Type == CabinetFamilies.TubShelf || b.Type == CabinetFamilies.TrayShelf || b.Type == CabinetFamilies.BottleShelf),
            "RULE switches off: no family shelf at all (round 6's plan)");
        Check(on.Bays.Where(b => b.Type == CabinetFamilies.TubShelf || b.Type == CabinetFamilies.TrayShelf || b.Type == CabinetFamilies.BottleShelf).SelectMany(b => b.Cells).All(c => c.Models >= 2),
            "RULE family shelves: never one copy alone");
        // A family of few kinds with many stacks (the storehouse's seeds) keeps its wide produce crate.
        var bulk = new List<ItemFacts>(); foreach (var n in new[] { "TurnipSeeds", "OnionSeeds", "CarrotSeeds" }) for (int k = 0; k < 40; k++) bulk.Add(F(n, "Material", 100, 100));
        var (s, w, h, d, top) = UnitTests.Sizes[1];
        var sr = ShelfLayout.Runs(s, w, h, d);
        var bp = UnitPlanner.Plan(Index(bulk), sr, top, 1, top, ShownRules.CabinetLookup(true, null, true, true, true, true, R7));
        Check(bp.Bays.Any(b => b.Type == CabinetFamilies.ProduceCrate) && !bp.Bays.Any(b => b.Type == CabinetFamilies.TubShelf),
            "RULE second choice only when it needs fewer bays: three seed kinds of 40 stacks keep their produce crates");
        // One pick box per kind's cell, at its place.
        var table = PickTableBuild.From(on, ShelfLayout.BayInfos(runs), ShelfLayout.Places(runs), idx);
        int famCells = on.Bays.Where(b => b.Type == CabinetFamilies.TubShelf || b.Type == CabinetFamilies.TrayShelf || b.Type == CabinetFamilies.BottleShelf).Sum(b => b.Cells.Count);
        Check(table.Boxes.Count == on.Bays.Sum(b => b.Cells.Count) && famCells > 0, $"RULE label: one pick box per cell, {famCells} family cells each named");
        // Neighbouring pick boxes never overlap (cells of one level are side by side).
        bool overlap = false;
        var fb = table.Boxes.Where(x => x.Sx < 0.3f || x.Sz < 0.3f).ToList();
        for (int i = 0; i < fb.Count && !overlap; i++) for (int j = i + 1; j < fb.Count; j++)
            if (Math.Abs(fb[i].Cx - fb[j].Cx) < (fb[i].Sx + fb[j].Sx) / 2f - 1e-3f && Math.Abs(fb[i].Cy - fb[j].Cy) < (fb[i].Sy + fb[j].Sy) / 2f - 1e-3f && Math.Abs(fb[i].Cz - fb[j].Cz) < (fb[i].Sz + fb[j].Sz) / 2f - 1e-3f) { overlap = true; break; }
        Check(!overlap, "RULE label: no two narrow pick boxes overlap");
    }

    // Every vessel part and every copy box of every family arrangement, in every cell of a full warehouse (and shed and storehouse),
    // with six kind names and one to six copies, stays inside its cell's drawn box; poses are seeded (same every call) and not a grid.
    static void Geometry(Action<bool, string> Check)
    {
        foreach (var arr in new[] { FamilyShelf.Tub, FamilyShelf.Tray, FamilyShelf.Bottles })
        {
            bool inside = true, same = true; string why = null; int poses = 0;
            var offsets = new HashSet<string>(); var turns = new HashSet<int>();
            foreach (var (s, w, h, d, top) in UnitTests.Sizes)
            {
                var runs = ShelfLayout.Runs(s, w, h, d); var infos = ShelfLayout.BayInfos(runs); var places = ShelfLayout.Places(runs);
                foreach (var bi in infos) for (int cell = 0; cell < 4 * runs[bi.RackIndex].Levels; cell++)
                {
                    var p = ShelfLayout.CellPlace(places, bi, 4, cell, 0.9f);
                    float bx = p.Sx * 0.9f, by = p.Sy * 0.9f, bz = p.Sz * 0.9f;
                    foreach (var kind in new[] { "A", "Feathers", "PT_Ring_Fire", "MeadX", "Seed_Q", "Z" })
                    {
                        uint seed = ScrollRack.Seed(kind, bi.Bay, cell);
                        foreach (var v in FamilyShelf.Vessel(arr, bx, by, bz, p.Yaw, seed))
                            if (!In(v.Cx, v.Cy, v.Cz, v.Sx, v.Sy, v.Sz, bx, by, bz)) { inside = false; why = $"{arr} vessel {s} bay {bi.Bay} cell {cell}"; }
                        for (int n = 1; n <= 6; n++)
                        {
                            var a = FamilyShelf.Copies(arr, n, bx, by, bz, p.Yaw, seed);
                            var b2 = FamilyShelf.Copies(arr, n, bx, by, bz, p.Yaw, seed);
                            if (a.Count != n) { inside = false; why = $"{arr} {n} copies asked, {a.Count} given"; }
                            for (int k = 0; k < a.Count; k++)
                            {
                                var q = a[k]; poses++;
                                if (!In(q.Cx, q.Cy, q.Cz, q.Sx, q.Sy, q.Sz, bx, by, bz)) { inside = false; why = $"{arr} copy {k}/{n} {s} bay {bi.Bay} cell {cell}"; }
                                if (q.Cx != b2[k].Cx || q.Cz != b2[k].Cz || q.Yaw != b2[k].Yaw) same = false;
                                if (n == 1) { offsets.Add($"{q.Cx:F3},{q.Cz:F3}"); turns.Add((int)Math.Round(q.Yaw)); }
                            }
                        }
                    }
                }
            }
            Check(inside, $"RULE {arr}: every vessel part and copy inside its cell over shed, storehouse, warehouse ({poses} copy poses)" + (why == null ? "" : " [" + why + "]"));
            Check(same, $"RULE {arr}: seeded, the same pose on every call");
            Check(offsets.Count > 100 && turns.Count > 20, $"RULE {arr}: not a grid ({offsets.Count} different places, {turns.Count} different turns of a lone copy)");
            // Tubs and trays: a copy lies any way round (a seeded base turn over the whole circle), not only within the small jitter.
            if (arr != FamilyShelf.Bottles)
                Check(turns.Max() - turns.Min() > 2 * FamilyShelf.JitTurn + 60, $"RULE {arr}: lone copies lie any way round (turns {turns.Min()} .. {turns.Max()} degrees)");
            else Check(turns.All(t => Math.Abs(t) <= 12), $"RULE {arr}: bottles stand nearly square to the room (turns within 12 degrees)");
        }
        // Furniture: vanilla names, inside the bay, the exact parts.
        var (s2, w2, h2, d2, _) = UnitTests.Sizes[2];
        var r2 = ShelfLayout.Runs(s2, w2, h2, d2); var st = Layout.StyleOf(s2);
        foreach (var id in new[] { CabinetFamilies.TubShelf, CabinetFamilies.TrayShelf, CabinetFamilies.BottleShelf })
        {
            var parts = UnitTypes.BayParts(UnitTypes.Get(id), r2[0], 0, st);
            int lv = r2[0].Levels, boards = r2[0].Outside ? lv : lv - 1;
            int want = 2 + boards + (id == CabinetFamilies.TubShelf ? 0 : 2 * lv);
            Check(parts.Count == want && parts.All(x => Layout.Parts.Contains(x.Name)) && parts.Count <= 20, $"RULE {id}: {parts.Count} furniture parts a bay (want {want}, budget 20), vanilla names");
        }
        Check(FamilyShelf.Vessel(FamilyShelf.Tub, 0.25f, 0.5f, 0.6f, 0f, 1).Count == 1 && FamilyShelf.Vessel(FamilyShelf.Bottles, 0.25f, 0.5f, 0.6f, 0f, 1).Count == 1 && FamilyShelf.Vessel(FamilyShelf.Tray, 0.25f, 0.5f, 0.6f, 0f, 1).Count == 0,
            "RULE vessels: one tub a kind; a bottle crate's divider a kind; the tray's rims are the bay's");
    }

    static bool In(float cx, float cy, float cz, float sx, float sy, float sz, float bx, float by, float bz)
        => Math.Abs(cx) + sx / 2f <= bx / 2f + 1e-4f && Math.Abs(cy) + sy / 2f <= by / 2f + 1e-4f && Math.Abs(cz) + sz / 2f <= bz / 2f + 1e-4f;

    // The full warehouse's drawn objects, as the presenter makes them (furniture parts per bay, the per-cell parts (rolls, tubs,
    // dividers, crate panels), one renderer per copy as a floor (a real item has 1-4 meshes), the cards) and its lamps.
    public static (int parts, int cellParts, int copies, int lamps) CountsOf(UnitPlan plan, List<Rack> runs, Size s, float w, float h, float d)
    {
        var infos = ShelfLayout.BayInfos(runs); var places = ShelfLayout.Places(runs); var st = Layout.StyleOf(s);
        int parts = 0, cellParts = 0, copies = 0;
        foreach (var bu in plan.Bays)
        {
            if (bu.Type == null) continue;
            var t = UnitTypes.Get(bu.Type); var bi = infos[bu.Bay];
            parts += UnitTypes.BayParts(t, runs[bi.RackIndex], bu.Bay - infos.First(x => x.RackIndex == bi.RackIndex).Bay, st).Count;
            foreach (var c in bu.Cells)
            {
                var p = ShelfLayout.CellPlace(places, bi, t.CellsPerLevel, c.Cell, t.CellFillH);
                uint seed = ScrollRack.Seed(c.Prefab, bu.Bay, c.Cell);
                if (t.Arrange == CabinetArrange.Scroll) { cellParts += ScrollRack.RollParts(ScrollRack.RollsVaried(c.Stacks, seed), p.Sx, p.Sy, p.Sz, p.Yaw, seed).Count + 2; continue; }   // + the tag and its backing plate
                if (FamilyShelf.IsFamily(t.Arrange)) cellParts += FamilyShelf.Vessel(t.Arrange, p.Sx * 0.9f, p.Sy * 0.9f, p.Sz * 0.9f, p.Yaw, seed).Count;
                copies += Math.Max(1, Math.Min(8, c.Models));
            }
        }
        float lid = ShelfLayout.LevelY(ShelfLayout.Levels(w, h) - 1) + ShelfLayout.SlotH;
        return (parts, cellParts, copies, LightPlan.For(s, w, h, d, lid).Count);
    }

    static void Counts(Action<bool, string> Check)
    {
        var (s, w, h, d, top) = WH;
        var items = Loose();
        var off = PlanOf(items, R6, out var runs, out _);
        var on = PlanOf(items, R7, out _, out _);
        var a = CountsOf(off, runs, s, w, h, d); var b = CountsOf(on, runs, s, w, h, d);
        int ra = a.parts + a.cellParts + a.copies + a.lamps, rb = b.parts + b.cellParts + b.copies + b.lamps;
        System.Console.WriteLine($"  counts full warehouse (Loose fixture): furniture {a.parts} -> {b.parts}, cell parts {a.cellParts} -> {b.cellParts}, copies {a.copies} -> {b.copies}, lamps {a.lamps} -> {b.lamps}; renderers (floor) {ra} -> {rb} ({(rb - ra) * 100.0 / Math.Max(1, ra):F1} %)");
        // Over 15 % on this fixture, by design: a kind in a vessel shows a heap of 2-3 copies where the shelf showed one, plus its tub.
        // Bound 25 % on a store that is all small families; the generic full warehouse below must stay within 15 %.
        Check(rb <= ra * 1.25, $"RULE frame cost: drawn renderers of a warehouse of small families rise at most 25 % ({ra} -> {rb})");
        var idx = Index(UnitTests.Variety(top));
        var r0 = ShelfLayout.Runs(s, w, h, d);
        var v0 = UnitPlanner.Plan(idx, r0, top, 1, top, ShownRules.CabinetLookup(true, null, true, true, true, true, R6));
        var v1 = UnitPlanner.Plan(idx, r0, top, 1, top, ShownRules.CabinetLookup(true, null, true, true, true, true, R7));
        var c0 = CountsOf(v0, r0, s, w, h, d); var c1 = CountsOf(v1, r0, s, w, h, d);
        int x0 = c0.parts + c0.cellParts + c0.copies + c0.lamps, x1 = c1.parts + c1.cellParts + c1.copies + c1.lamps;
        System.Console.WriteLine($"  counts full warehouse (Variety {top} stacks): furniture {c0.parts} -> {c1.parts}, cell parts {c0.cellParts} -> {c1.cellParts}, copies {c0.copies} -> {c1.copies}, lamps {c0.lamps} -> {c1.lamps}; renderers (floor) {x0} -> {x1}");
        Check(x1 <= x0 * 1.15, $"RULE frame cost: the generic full warehouse rises at most 15 % ({x0} -> {x1})");
    }
}
