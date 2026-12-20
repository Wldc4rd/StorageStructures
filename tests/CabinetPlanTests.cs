// Cabinets r1 step 5: the planner with cabinets. A kind's cell uses its cabinet type; a mixed section splits by family; the shelf
// (the section's own unit) is the fallback; no count is lost or hidden by the choice of unit; with no cabinet for any kind the plan
// is byte-for-byte the plan before cabinets (digests recorded from the planner at storehouse-r1, before this step).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using StorageStructures.Display;
using StorageStructures.Logic;

static class CabinetPlanTests
{
    static DisplayIndex Index(IEnumerable<ItemFacts> items) { var i = new DisplayIndex(SectionTable.Default()); i.Rebuild(items); return i; }

    // Every field of a plan, in order, as text, then its SHA-256 (first 16 hex).
    public static string Dump(UnitPlan p)
    {
        var sb = new StringBuilder();
        sb.Append($"D{p.Density} M{p.ModelsPerSlot} C{p.Cap} B{p.BayCount}\n");
        foreach (var b in p.Bays)
        {
            sb.Append($"b{b.Bay} {b.Type} {b.SectionId} {b.Outside} {b.Signature}:");
            foreach (var c in b.Cells) sb.Append($" {c.Cell}/{c.Key}/{c.Prefab}/{c.Variant}/{c.Models}/{c.Stacks}");
            sb.Append('\n');
        }
        foreach (var s in p.Sections) sb.Append($"s {s.Id} {s.Type} [{string.Join(",", s.Bays)}] {s.Kinds} {s.Shown} {s.NotShown} {s.Stacks} {s.Cells} {s.Models}\n");
        return sb.ToString();
    }

    public static string Digest(UnitPlan p)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(Dump(p)))).Replace("-", "").Substring(0, 16);
    }

    // The fixtures whose plans are pinned: every size at top tier with mixed, variety and one-kind contents; models per slot 1 and 3.
    public static IEnumerable<(string name, DisplayIndex idx, List<Rack> runs, int top, int mps)> Fixtures()
    {
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d);
            foreach (int mps in new[] { 1, 3 })
            {
                yield return ($"{s} mixed mps{mps}", Index(UnitTests.Mixed(top)), runs, top, mps);
                yield return ($"{s} variety mps{mps}", Index(UnitTests.Variety(top)), runs, top, mps);
                yield return ($"{s} wood mps{mps}", Index(UnitTests.OneKind(top, "Wood")), runs, top, mps);
                yield return ($"{s} mixed-small mps{mps}", Index(UnitTests.Mixed(top / 8)), runs, top, mps);
            }
        }
    }

    // Recorded from the planner before cabinets (UnitPlan.cs as on storehouse-r1).
    static readonly Dictionary<string, string> Before = new Dictionary<string, string>
    {
            ["Shed mixed mps1"] = "E21F6D58DEFD9E1C",
            ["Shed variety mps1"] = "3D929F8FD84EEC3C",
            ["Shed wood mps1"] = "0A8C5460E6143D90",
            ["Shed mixed-small mps1"] = "DBE7DB97C05543C0",
            ["Shed mixed mps3"] = "FBC65B13985CB5C3",
            ["Shed variety mps3"] = "5395A3AEF8E33CA6",
            ["Shed wood mps3"] = "F7B0EE02CB02ED3F",
            ["Shed mixed-small mps3"] = "69B9D6E2BEA42DFD",
            ["Storehouse mixed mps1"] = "560FF0FE28D06218",
            ["Storehouse variety mps1"] = "3A0F41EF70D07A03",
            ["Storehouse wood mps1"] = "3E476A10A09FFD16",
            ["Storehouse mixed-small mps1"] = "FE563B5B87BB377B",
            ["Storehouse mixed mps3"] = "E0444AF3CF43CA28",
            ["Storehouse variety mps3"] = "9BB0434FC21A363A",
            ["Storehouse wood mps3"] = "5D62D2F094DB6516",
            ["Storehouse mixed-small mps3"] = "B343D8F8D4FF99C9",
            ["Warehouse mixed mps1"] = "29FBDB334F3B746D",
            ["Warehouse variety mps1"] = "BFD3A7653A1161E3",
            ["Warehouse wood mps1"] = "C7B2A8DFF8EE7447",
            ["Warehouse mixed-small mps1"] = "A5BA673A0D355661",
            ["Warehouse mixed mps3"] = "10DFF7E7A899D4FF",
            ["Warehouse variety mps3"] = "C38465B13DE50158",
            ["Warehouse wood mps3"] = "119E9F5F2A8FD3A2",
            ["Warehouse mixed-small mps3"] = "68523BD496989891"
    };

    static ItemFacts F(string prefab, string type, int stack = 1, int max = 50, params string[] tags)
    {
        var f = new ItemFacts { Prefab = prefab, Token = "$item_" + (prefab ?? "x").ToLowerInvariant(), Type = type, Stack = stack, MaxStack = max };
        foreach (var t in tags) f.Tags.Add(t);
        return f;
    }

    // What the presenter passes: the family of a kind by a map (with lists) or by our sections (without), as CabinetFamilies decides.
    static Func<ModelEntry, string, string> Route(CabinetMap map, bool sectionRoute)
        => (m, sid) => CabinetFamilies.For(m.Prefab, sid, map == null ? (Func<string, string>)null : map.For, map != null && map.Stores > 0, sectionRoute);

    // No count lost or hidden: per section, the groups' kinds add up to the section's kinds and shown + not shown = kinds; every
    // stack of a shown kind has a cell; every kind appears in exactly one group.
    static bool Whole(UnitPlan p, DisplayIndex idx, out string why)
    {
        why = null;
        foreach (var se in idx.Sections)
        {
            var groups = p.Sections.Where(g => g.Id == se.Section.Id || g.Id.StartsWith(se.Section.Id + "/", StringComparison.Ordinal)).ToList();
            if (groups.Sum(g => g.Kinds) != se.Models.Count) { why = $"{se.Section.Id}: group kinds {groups.Sum(g => g.Kinds)} != {se.Models.Count}"; return false; }
            if (groups.Sum(g => g.Shown + g.NotShown) != se.Models.Count) { why = $"{se.Section.Id}: shown + not shown != kinds"; return false; }
        }
        if (p.Sections.Sum(g => g.Kinds) != idx.Models) { why = "kinds across groups != index kinds"; return false; }
        var cells = p.Bays.SelectMany(b => b.Cells).ToList();
        foreach (var m in idx.Sections.SelectMany(x => x.Models))
        {
            var mine = cells.Where(c => c.Key == m.Key).ToList();
            if (mine.Count > 0 && mine.Sum(c => c.Stacks) != m.Stacks) { why = $"{m.Key}: cell stacks {mine.Sum(c => c.Stacks)} != {m.Stacks}"; return false; }
            if (p.Bays.Where(b => b.Cells.Any(c => c.Key == m.Key)).Select(b => b.SectionId).Distinct().Count() > 1) { why = $"{m.Key} in two groups"; return false; }
        }
        if (p.Bays.Any(b => b.Type != null && b.Cells.Count > 0 && b.Cells.Any(c => c.Models < 1))) { why = "an empty cell drawn"; return false; }
        int shownKinds = p.Sections.Sum(g => g.Shown);
        if (cells.Select(c => c.Key).Distinct().Count() != shownKinds) { why = $"distinct drawn kinds {cells.Select(c => c.Key).Distinct().Count()} != shown {shownKinds}"; return false; }
        return true;
    }

    static KeyValuePair<string, string> A(string store, string accepts) => new KeyValuePair<string, string>(store, accepts);

    public static void Run(Action<bool, string> Check)
    {
        // ---- Byte for byte: no cabinet for any kind -> the plan before cabinets.
        var emptyMap = CabinetMap.Build(null, null);
        bool same = true, sameNull = true, sameRoute = true; string first = null;
        foreach (var f in Fixtures())
        {
            int cap = ShownRules.Cap(f.top, f.mps);
            string a = Digest(UnitPlanner.Plan(f.idx, f.runs, f.top, f.mps, cap));
            string b = Digest(UnitPlanner.Plan(f.idx, f.runs, f.top, f.mps, cap, null));
            string c = Digest(UnitPlanner.Plan(f.idx, f.runs, f.top, f.mps, cap, Route(emptyMap, false)));
            if (a != Before[f.name]) { same = false; first ??= f.name + " " + a; }
            if (b != Before[f.name]) sameNull = false;
            if (c != Before[f.name]) { sameRoute = false; first ??= f.name + " route " + c; }
        }
        Check(same && sameNull, $"RULE byte for byte: without cabinets the plan is the plan before cabinets ({Before.Count} fixtures)" + (same ? "" : " [" + first + "]"));
        Check(sameRoute, $"RULE byte for byte: an empty map and the section route off give the plan before cabinets ({Before.Count} fixtures)" + (sameRoute ? "" : " [" + first + "]"));

        // ---- [Display] Cabinets switch: off = no lookup at all = the plan before cabinets on all 24 fixtures, whatever the map; on =
        // the lookup the presenter used before the switch (lists when the map has a store, else our sections).
        {
            var someMap = CabinetMap.Build(new[] { A("Timber Crib", "Wood"), A("Ore Bin", "CopperOre,TinOre") }, CabinetFamilies.Preference);
            bool offNull = ShownRules.CabinetLookup(false, someMap) == null && ShownRules.CabinetLookup(false, null) == null;
            bool offSame = true, onSame = true; string firstOff = null, firstOn = null;
            foreach (var f in Fixtures())
            {
                int cap = ShownRules.Cap(f.top, f.mps);
                foreach (var mp in new[] { null, emptyMap, someMap })
                {
                    string off = Digest(UnitPlanner.Plan(f.idx, f.runs, f.top, f.mps, cap, ShownRules.CabinetLookup(false, mp)));
                    if (off != Before[f.name]) { offSame = false; firstOff ??= f.name + " " + off; }
                    string on = Digest(UnitPlanner.Plan(f.idx, f.runs, f.top, f.mps, cap, ShownRules.CabinetLookup(true, mp)));
                    string want = Digest(UnitPlanner.Plan(f.idx, f.runs, f.top, f.mps, cap, Route(mp, true)));
                    if (on != want) { onSame = false; firstOn ??= f.name + " " + on + " != " + want; }
                }
            }
            Check(offNull, "RULE [Display] Cabinets off: no cabinet lookup at all (null), with or without the other mod's lists");
            Check(offSame, $"RULE [Display] Cabinets off: the plan before cabinets, byte for byte ({Before.Count} fixtures x 3 maps)" + (offSame ? "" : " [" + firstOff + "]"));
            Check(onSame, $"RULE [Display] Cabinets on: lists when the map has a store, else our sections ({Before.Count} fixtures x 3 maps)" + (onSame ? "" : " [" + firstOn + "]"));
            var gw = Index(UnitTests.Mixed(600));
            var wrr = ShelfLayout.Runs(Size.Warehouse, 10, 6, 12);
            Check(Digest(UnitPlanner.Plan(gw, wrr, 2400, 1, 2400, ShownRules.CabinetLookup(true, emptyMap))) != Digest(UnitPlanner.Plan(gw, wrr, 2400, 1, 2400)),
                "RULE [Display] Cabinets on (default) with no lists: a mixed warehouse is drawn with cabinets (differs from the plan without)");
        }
        Check(Digest(UnitPlanner.Plan(Index(UnitTests.Mixed(600)), ShelfLayout.Runs(Size.Warehouse, 10, 6, 12), 2400, 1, 2400, (m, s) => "nosuch"))
              == Digest(UnitPlanner.Plan(Index(UnitTests.Mixed(600)), ShelfLayout.Runs(Size.Warehouse, 10, 6, 12), 2400, 1, 2400)),
            "RULE an id that is not a cabinet unit (here 'nosuch') is ignored: the plan before cabinets");
        Check(Digest(UnitPlanner.Plan(Index(UnitTests.Mixed(600)), ShelfLayout.Runs(Size.Warehouse, 10, 6, 12), 2400, 1, 2400, (m, s) => throw new InvalidOperationException()))
              == Digest(UnitPlanner.Plan(Index(UnitTests.Mixed(600)), ShelfLayout.Runs(Size.Warehouse, 10, 6, 12), 2400, 1, 2400)),
            "RULE a throwing lookup is ignored (no throw): the plan before cabinets");

        // ---- Section route (no Storehouse): wood in timber cribs, bars on metal racks, meads in mead racks, hides on hide racks.
        var wr = ShelfLayout.Runs(Size.Warehouse, 10, 6, 12);
        var goods = new List<ItemFacts>();
        goods.AddRange(UnitTests.OneKind(40, "Wood")); goods.AddRange(UnitTests.OneKind(20, "Bronze", 50, "bar")); goods.AddRange(UnitTests.OneKind(10, "CopperOre", 50, "ore"));
        goods.Add(F("MeadHealthMinor", "Consumable", 5, 10, "mead")); goods.Add(F("DeerHide", "Material", 20)); goods.Add(F("BreadDough", "Material", 5));
        goods.Add(F("SwordBronze", "OneHandedWeapon", 1, 1)); goods.Add(F("BronzeNails", "Material", 50, 100)); goods.Add(F(null, "Material", 3));
        var gi = Index(goods);
        var routed = UnitPlanner.Plan(gi, wr, 2400, 1, 2400, Route(null, true));
        string TypeOf(UnitPlan p, string key) => p.Bays.FirstOrDefault(b => b.Cells.Any(c => c.Key == key))?.Type;
        Check(TypeOf(routed, "Wood") == CabinetFamilies.TimberCrib && TypeOf(routed, "Bronze") == CabinetFamilies.MetalRack && TypeOf(routed, "CopperOre") == CabinetFamilies.OreBin
            && TypeOf(routed, "MeadHealthMinor") == CabinetFamilies.MeadRack && TypeOf(routed, "DeerHide") == CabinetFamilies.HideRack && TypeOf(routed, "BreadDough") == CabinetFamilies.Larder,
            $"RULE section route: a kind's cell uses its cabinet (wood {TypeOf(routed, "Wood")}, bronze {TypeOf(routed, "Bronze")}, ore {TypeOf(routed, "CopperOre")}, mead {TypeOf(routed, "MeadHealthMinor")}, hide {TypeOf(routed, "DeerHide")}, dough {TypeOf(routed, "BreadDough")})");
        Check(TypeOf(routed, "SwordBronze") == CabinetFamilies.WeaponRack, "RULE section route: a sword hangs on a weapon rack (weapon racks r1; was the shelf)");
        Check(Whole(routed, gi, out var w1), $"RULE no count lost or hidden (section route) ({w1})");

        // ---- Lists (Storehouse present): a mixed section splits by family; a kind no store takes keeps the section's own unit.
        var map = CabinetMap.Build(new[] { A("Metal Rack (tall)", "Bronze,Iron"), A("Smiths Drawers", "BronzeNails"), A("Ore Bin", "CopperOre"), A("Timber Crib", "Wood") }, CabinetFamilies.Preference);
        var listed = UnitPlanner.Plan(gi, wr, 2400, 1, 2400, Route(map, true));
        Check(TypeOf(listed, "Bronze") == CabinetFamilies.MetalRack && TypeOf(listed, "Wood") == CabinetFamilies.TimberCrib && TypeOf(listed, "CopperOre") == CabinetFamilies.OreBin,
            "RULE lists: a kind's store family decides its cabinet");
        var metalGroups = listed.Sections.Where(g => g.Id == "metal" || g.Id.StartsWith("metal/")).Select(g => g.Id).ToList();
        Check(metalGroups.SequenceEqual(new[] { "metal", "metal/metalrack" }) && TypeOf(listed, "BronzeNails") != CabinetFamilies.MetalRack,
            $"RULE lists: a mixed section splits by family; the kind whose store we do not draw (nails, drawers) keeps the section's own unit ({string.Join(",", metalGroups)}; nails {TypeOf(listed, "BronzeNails")})");
        Check(TypeOf(listed, "MeadHealthMinor") != CabinetFamilies.MeadRack && TypeOf(listed, "DeerHide") != CabinetFamilies.HideRack, "RULE lists: with lists, a kind no store takes is not routed by our sections");
        Check(listed.Bays.Where(b => b.Type != null).All(b => b.Cells.All(c => listed.Bays.Where(x => x.SectionId == b.SectionId).All(x => x.Type == b.Type))), "every group's bays share one unit type");
        Check(Whole(listed, gi, out var w2), $"RULE no count lost or hidden (lists) ({w2})");

        // Group order within a section is by cabinet id (ordinal), not by which kind is more plentiful, so a count crossing another
        // does not reorder the groups (and move every later bay).
        {
            Func<ModelEntry, string, string> two = (m, sid) => m.Prefab == "KindA" ? CabinetFamilies.OreBin : m.Prefab == "KindB" ? CabinetFamilies.MetalRack : null;
            var aMore = Index(new[] { F("KindA", "Material", 50, 50), F("KindA", "Material", 50, 50), F("KindB", "Material", 10, 50) });
            var bMore = Index(new[] { F("KindA", "Material", 10, 50), F("KindB", "Material", 50, 50), F("KindB", "Material", 50, 50) });
            var oa = UnitPlanner.Plan(aMore, wr, 2400, 1, 2400, two).Sections.Select(g => g.Id).ToList();
            var ob = UnitPlanner.Plan(bMore, wr, 2400, 1, 2400, two).Sections.Select(g => g.Id).ToList();
            Check(oa.SequenceEqual(ob) && oa.IndexOf("materials/metalrack") < oa.IndexOf("materials/orebin") && oa.IndexOf("materials/metalrack") >= 0,
                $"RULE groups in a section stand in cabinet-id order, whichever kind is more plentiful ({string.Join(",", oa)} / {string.Join(",", ob)})");
        }

        // ---- Stability and NotShown at top tier, every size, both routes: every kind accounted for, the ladder before counting.
        foreach (var f in Fixtures())
        {
            if (!f.name.Contains("mps1")) continue;
            foreach (var (rname, route) in new[] { ("sections", Route(null, true)), ("lists", Route(map, true)) })
            {
                var p0 = UnitPlanner.Plan(f.idx, f.runs, f.top, 1, f.top);
                var p = UnitPlanner.Plan(f.idx, f.runs, f.top, 1, f.top, route);
                Check(Whole(p, f.idx, out var why), $"RULE {f.name} {rname}: no count lost or hidden ({why})");
                Check(p.NotShownKinds <= p0.NotShownKinds, $"RULE {f.name} {rname}: cabinets never mean more kinds not shown in total (not shown {p0.NotShownKinds} without, {p.NotShownKinds} with)");
                Check(p.Density == UnitPlanner.Ladder.Last() || p.NotShownKinds == 0, $"{f.name} {rname}: nothing counted as not shown before the top of the ladder (density {p.Density}, {p.NotShownKinds} not shown)");
                Check(p.Sections.Sum(g => g.Shown) + p.NotShownKinds == f.idx.Models, $"RULE {f.name} {rname}: shown {p.Sections.Sum(g => g.Shown)} + not shown {p.NotShownKinds} = {f.idx.Models} kinds");
                System.Console.WriteLine($"  cab {f.name} {rname}: density {p0.Density}->{p.Density}, not shown {p0.NotShownKinds}->{p.NotShownKinds}, bays {p0.BaysUsed}->{p.BaysUsed}, groups {p.Sections.Count}");
            }
        }
        {
            var baseItems = UnitTests.Mixed(600);
            var r = Route(null, true);
            var p0 = UnitPlanner.Plan(Index(baseItems), wr, 2400, 1, 2400, r);
            var pr = UnitPlanner.Plan(Index(baseItems.AsEnumerable().Reverse()), wr, 2400, 1, 2400, r);
            Check(UnitPlanner.ChangedBays(p0, pr).Count == 0, "RULE cabinets order stable: reversed input gives the identical plan");
            var plus = new List<ItemFacts>(baseItems) { F("Wood", "Material", 50, 50) };
            var ch = UnitPlanner.ChangedBays(p0, UnitPlanner.Plan(Index(plus), wr, 2400, 1, 2400, r));
            var p1 = UnitPlanner.Plan(Index(plus), wr, 2400, 1, 2400, r);
            Check(ch.All(b => (p0.Bays[b].SectionId ?? "").StartsWith("wood") || (p1.Bays[b].SectionId ?? "").StartsWith("wood")), $"RULE cabinets: one wood stack added changes only wood's bays ({ch.Count})");
        }
        CrowdedRuns(Check);
        VersionCheck(Check);

        // ---- Group bookkeeping. A section whose every kind takes one cabinet has no (empty) own group; a cabinet group's Stacks is
        // the sum of its kinds' stacks, not the number of kinds.
        {
            var bars = new List<ItemFacts>();
            bars.AddRange(UnitTests.OneKind(7, "Bronze", 50, "bar")); bars.AddRange(UnitTests.OneKind(5, "Iron", 50, "bar")); bars.AddRange(UnitTests.OneKind(30, "Wood"));
            var bi = Index(bars);
            var bp = UnitPlanner.Plan(bi, wr, 2400, 1, 2400, Route(null, true));
            var ids = bp.Sections.Select(g => g.Id).ToList();
            Check(ids.SequenceEqual(new[] { "metal/metalrack", "wood/timbercrib" }) || ids.SequenceEqual(new[] { "wood/timbercrib", "metal/metalrack" }),
                $"RULE all-routed sections: only their cabinet groups, no empty own group ({string.Join(",", ids)})");
            var mg = bp.Section("metal/metalrack");
            Check(mg != null && mg.Stacks == 12 && mg.Kinds == 2, $"RULE a cabinet group's Stacks is the sum of its kinds' stacks (metal/metalrack: {mg?.Stacks} stacks of 2 kinds, want 12)");
            var wg = bp.Section("wood/timbercrib");
            Check(wg != null && wg.Stacks == 30, $"RULE one-kind cabinet group: Stacks = the kind's stacks (wood/timbercrib {wg?.Stacks}, want 30)");
        }
    }

    // A crowded Warehouse at top tier, section route: `bars` bar kinds (each `barStacks` stacks, so every kind of the metal section
    // takes ONE cabinet and the section's own group is dropped) beside `mats` one-stack material kinds, so the materials shelf is
    // already past the top of the ladder. The shape in which the guard was once skipped (review r1, F1).
    public static (UnitPlan plain, UnitPlan with) Crowded(int bars, int barStacks, int mats, int seed)
    {
        var rng = new Random(seed);
        var items = new List<ItemFacts>();
        for (int i = 0; i < bars; i++) { int k = Math.Max(1, barStacks + rng.Next(3) - 1); for (int s = 0; s < k; s++) items.Add(F("Bar" + i, "Material", 50, 50, "bar")); }
        for (int i = 0; i < mats; i++) items.Add(F("Mat" + i.ToString("D4"), "Material", 1 + rng.Next(50), 50));
        var idx = Index(items);
        var runs = ShelfLayout.Runs(Size.Warehouse, 10, 6, 12);
        return (UnitPlanner.Plan(idx, runs, 2400, 1, 2400), UnitPlanner.Plan(idx, runs, 2400, 1, 2400, Route(null, true)));
    }

    static void CrowdedRuns(Action<bool, string> Check)
    {
        // F1: the reviewer's case, then a sweep of the same shape (40 cases: 1-8 bar kinds x 1-5 stacks each, 900-1100 materials).
        var (a, b) = Crowded(1, 1, 1000, 495);
        Check(b.NotShownKinds <= a.NotShownKinds, $"RULE crowded warehouse, all bars in one cabinet: cabinets never mean more kinds not shown in total (not shown {a.NotShownKinds} without, {b.NotShownKinds} with)");
        int worse = 0, cases = 0, perKind = 0; string firstWorse = null;
        for (int bars = 1; bars <= 8; bars++)
            for (int st = 1; st <= 5; st++)
            {
                cases++;
                var (p0, p1) = Crowded(bars, st, 900 + 25 * ((bars * 5 + st) % 9), bars * 100 + st);
                if (p1.NotShownKinds > p0.NotShownKinds) { worse++; firstWorse ??= $"bars {bars} x{st}: {p0.NotShownKinds}->{p1.NotShownKinds}"; }
                var shown0 = new HashSet<string>(p0.Bays.SelectMany(x => x.Cells).Select(c => c.Key));
                var shown1 = new HashSet<string>(p1.Bays.SelectMany(x => x.Cells).Select(c => c.Key));
                if (shown0.Any(k => !shown1.Contains(k))) perKind++;
            }
        Check(worse == 0, $"RULE crowded sweep ({cases} cases): cabinets never mean more kinds not shown in total (worse {worse}{(firstWorse == null ? "" : ", first " + firstWorse)})");
        // Documented, not a rule: the guard compares the TOTAL. A kind shown without cabinets may be not shown with them while
        // another kind is shown in its place; this line prints how often that happens in the sweep.
        System.Console.WriteLine($"  cab crowded sweep: {perKind} of {cases} cases show a different set of kinds with cabinets (the rule is on the total)");

        // Per kind (documented, not a rule): a random cabinet per kind in a crowded Shed or Storehouse. The total is asserted; the
        // number of cases in which some kind shown without cabinets is not shown with them is printed only.
        string[] cabs = { CabinetFamilies.MetalRack, CabinetFamilies.OreBin, CabinetFamilies.TimberCrib, CabinetFamilies.MeadRack, CabinetFamilies.Larder, CabinetFamilies.HideRack, null };
        int pkWorse = 0, pkSwapped = 0, pkCases = 0;
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            if (s == Size.Warehouse) continue;
            var runs = ShelfLayout.Runs(s, w, h, d);
            for (int seed = 0; seed < 20; seed++)
            {
                pkCases++;
                var idx = Index(UnitTests.Variety(top / 2 + seed * top / 20));
                Func<ModelEntry, string, string> rnd = (m, sid) => cabs[(int)((Hash(m.Key) + (uint)(seed * 7919)) % (uint)cabs.Length)];
                var p0 = UnitPlanner.Plan(idx, runs, top, 1, top);
                var p1 = UnitPlanner.Plan(idx, runs, top, 1, top, rnd);
                if (p1.NotShownKinds > p0.NotShownKinds) pkWorse++;
                var k0 = new HashSet<string>(p0.Bays.SelectMany(x => x.Cells).Select(c => c.Key));
                var k1 = new HashSet<string>(p1.Bays.SelectMany(x => x.Cells).Select(c => c.Key));
                if (k0.Any(k => !k1.Contains(k))) pkSwapped++;
            }
        }
        Check(pkWorse == 0, $"RULE random cabinet per kind, crowded Shed and Storehouse ({pkCases} cases): never more kinds not shown in total (worse {pkWorse})");
        System.Console.WriteLine($"  cab per kind: in {pkSwapped} of {pkCases} cases a kind shown without cabinets is not shown with them (another shown instead; total never worse)");
    }

    // The test build is 0.9.3 (a patch step: not to be mistaken for the published 0.9.0, the 0.9.1 or the two 0.9.2 test files); network compatibility unchanged.
    static void VersionCheck(Action<bool, string> Check)
    {
        string plugin = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../src/Plugin.cs"));
        if (!System.IO.File.Exists(plugin)) { System.Console.WriteLine("  (skip: Plugin.cs not found: " + plugin + ")"); return; }
        string src = System.IO.File.ReadAllText(plugin);
        Check(src.Contains("public const string Version = \"0.9.3\";"), "version: Plugin.Version is 0.9.3");
        Check(src.Contains("[NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]"), "version: NetworkCompatibility unchanged (EveryoneMustHaveMod, Minor)");
    }

    // A stable string hash (string.GetHashCode is randomised per process).
    static uint Hash(string s) { uint h = 2166136261; foreach (char c in s) { h ^= c; h *= 16777619; } return h; }
}
