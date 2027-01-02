// Round 29 : the long things on the shed's roof beams, and goods not shown that nobody is told about.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static partial class R29Tests
{
    public static void Run(Action<bool, string> Check) { Roof(Check); Same(Check); Count(Check); Word(Check); }
    static readonly (Size s, float w, float h, float d, int top) Shed = (Size.Shed, 4, 3, 4, 120);
    static float Lid(float w, float h) => ShelfLayout.LevelY(ShelfLayout.Levels(w, h) - 1) + ShelfLayout.SlotH;

    static UnitPlan Bay(List<ItemFacts> items, CabinetMap map, (Size s, float w, float h, float d, int top) z, int mps = 1)
    {
        var (s, w, h, d, top) = z; float lid = Lid(w, h);
        var extras = ShownRules.ExtrasFor(true, true, GableMounts.For(s, w, h, d, lid).Count, true, RafterPlan.Segments(s, w, h, d, lid).Count, true, HookPlan.Hooks(s, w, h, d, lid).Count, true, true);
        return UnitPlanner.Plan(R13Tests.Index(items), ShelfLayout.Runs(s, w, h, d), top, mps, top * mps, ShownRules.CabinetLookup(true, map, true, true, true, true, R11Tests.AllOn), extras);
    }
    // Every planned model's box (the pick table's: the places the presenter draws in), by kind.
    static List<(string kind, string where, PickBox b)> Boxes(SectionPlan p, UnitPlan bay, DisplayIndex idx, (Size s, float w, float h, float d, int top) z)
    {
        var (s, w, h, d, _) = z; float lid = Lid(w, h); var L = new List<(string, string, PickBox)>();
        void Add(string where, SectionPlan sp, List<Mount> m, List<Segment> g, List<Hook> k) { foreach (var b in PickTableBuild.FromSections(sp, bay, idx, null, m, g, k, s, null, false).Boxes) L.Add((b.Prefab, where, b)); }
        foreach (var u in p.Units.Where(u => u.Cells.Count > 0)) { var one = new SectionPlan { Grid = p.Grid }; one.Units.Add(u); Add($"{u.SpecId} at {u.PlaceKey}{(p.Grid.Runs[u.Run].Outside ? " lean-to" : "")}", one, null, null, null); }
        var none = new SectionPlan { Grid = p.Grid };
        Add("gable", none, GableMounts.For(s, w, h, d, lid), null, null); Add("rafters", none, null, RafterPlan.Segments(s, w, h, d, lid), null); Add("hook", none, null, null, HookPlan.Hooks(s, w, h, d, lid));
        return L;
    }

    // What the presenter draws of a cell, at its real size where that is not the cell's box: worn and wielded things (WornUnits.Copies, the presenter's own call).
    static IEnumerable<PickBox> Worn(SectionPlan p, bool level = false)
    {
        foreach (var u in p.Units.Where(u => u.Cells.Count > 0))
        {
            var type = UnitTypes.Get(SectionCatalogue.Get(u.SpecId).Draw); if (type.Arrange != WornUnits.AWorn || type.Id == WornUnits.RingTray) continue;
            var run = u.UnitRun(p.Grid); var runs = new List<Rack> { run }; var places = ShelfLayout.Places(runs); var infos = ShelfLayout.BayInfos(runs); int per = run.Levels * type.CellsPerLevel;
            foreach (var c in u.Cells)
            {
                int bi = c.Cell / Math.Max(1, per), at = c.Cell % Math.Max(1, per); if (bi >= infos.Count || R13Tests.SizeOf(c.Prefab) is not (float x, float y, float z)) continue;
                var q = ShelfLayout.CellPlaceIn(run, places, infos[bi], type, at);
                foreach (var w in WornUnits.Copies(type.Id, c.Models, x, y, z, q.Sx, q.Sy, q.Sz, q.Yaw, ScrollRack.Seed(c.Prefab, PickTableBuild.UnitSeed(u, bi), at), level))
                    yield return new PickBox { Prefab = c.Prefab, Cx = q.Cx + w.Box.Cx, Cy = q.Cy + w.Box.Cy, Cz = q.Cz + w.Box.Cz, Sx = w.Box.Sx, Sy = w.Box.Sy, Sz = w.Box.Sz };
            }
        }
    }
    // Past the inner box: above the eave (in the roof), or through a wall. What stands under a lean-to is outside by design and is asked only for its height.
    static string Past(PickBox b, (Size s, float w, float h, float d, int top) z)
    {
        float top = b.Cy + b.Sy / 2f, eave = Layout.Eave(z.w, z.h), ix = z.w / 2f - Layout.Inset - Layout.WallT, iz = z.d / 2f - Layout.Inset - Layout.WallT;
        if (top > eave + 1e-3f) return $"top at {top:F2} m, the walls end at {eave:F2}";
        if (Math.Abs(b.Cx) > z.w / 2f) return null;
        return Math.Abs(b.Cx) + b.Sx / 2f > ix + 0.021f || Math.Abs(b.Cz) + b.Sz / 2f > iz + 0.021f ? $"through a wall: x {b.Cx:F2} +- {b.Sx / 2f:F2} of {ix:F2}, z {b.Cz:F2} +- {b.Sz / 2f:F2} of {iz:F2}" : null;
    }
    public static string Digest(SectionPlan p, UnitPlan bay)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var u in p.Units.OrderBy(u => u.PlaceKey, StringComparer.Ordinal)) { sb.Append(u.PlaceKey).Append(u.SpecId); foreach (var c in u.Cells) sb.Append('|').Append(c.Cell).Append(c.Key).Append(c.Models).Append(',').Append(c.Stacks); sb.Append('\n'); }
        foreach (var L in new[] { bay.Mounts, bay.Rafters, bay.Hooks }) { foreach (var e in L) sb.Append(e.Slot).Append(e.Key).Append(';'); sb.Append('\n'); }
        using var sha = System.Security.Cryptography.SHA256.Create(); return Convert.ToHexString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(sb.ToString()))).Substring(0, 16).ToLowerInvariant();
    }

    // THE ROOF. The shed of the look (empty, then 115 stacks): no model above the walls or through them. What lay up there was the one stack of Wood, by "Lumber in rafters".
    static void Roof(Action<bool, string> Check)
    {
        foreach (var (name, map) in new[] { ("ours", (CabinetMap)null), ("lists", R12Tests.Lists()) })
        {
            var items = ShedStock.Items(); var idx = R13Tests.Index(items); var bay = Bay(items, map, Shed); var p = R28Tests.Sorted(items, R28Tests.Sorted(new List<ItemFacts>(), null, map, Shed, true), map, Shed, true);
            var all = Boxes(p, bay, idx, Shed); var worn = Worn(p).ToList();
            var bad = all.Where(x => x.where != "rafters" && Past(x.b, Shed) != null)   // round 30: the wood lies under the roof again (R30Tests.Wood)
                .Select(x => $"{x.kind} [{x.where}] {Past(x.b, Shed)}").Concat(worn.Where(b => Past(b, Shed) != null).Select(b => $"{b.Prefab} [worn] {Past(b, Shed)}")).ToList();
            var wood = all.Where(x => x.kind == "Wood").Select(x => x.where).Distinct().ToList();
            System.Console.WriteLine($"  ROOF {name}: {all.Count} places, {worn.Count} worn copies, {bad.Count} past the walls or the eave; {p.NotShownKinds} kinds not shown; Wood: {string.Join(", ", wood.DefaultIfEmpty("not shown"))}; rack places under the lean-tos {all.Count(x => x.where.EndsWith("lean-to"))}");
            foreach (var b in bad) System.Console.WriteLine("  ROOF " + name + ": " + b);
            // And with every weapon and garment on a rack of its own, which this shed is too full for: at their own sizes, lying and standing.
            var kinds = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items.Where(x => x.Type != "Material" && x.Type != "Consumable").ToList(), map, 1, out var grid, Shed), idx, R13Tests.SizeOf, true); var racks = SectionPacker.PackWallsFirst(grid, kinds, 1, Shed.top, null);
            var on = Worn(racks).Concat(Worn(racks, true)).ToList(); var off = on.Where(b => Past(b, Shed) != null).Select(b => $"{b.Prefab} {Past(b, Shed)}").Distinct().ToList();
            System.Console.WriteLine($"  ROOF {name}: on racks of their own {on.Count} copies, the longest {on.Select(b => Math.Max(b.Sx, Math.Max(b.Sy, b.Sz))).DefaultIfEmpty(0f).Max():F2} m, {off.Count} past the walls or the eave: {string.Join("; ", off.Take(6))}");
            Check(on.Count > 10 && off.Count == 0, $"RULE roof ({name}): nor is a weapon or a garment on a rack of its own ({off.Count} of {on.Count}: {string.Join("; ", off.Take(3))})");
            Check(all.Count > 50 && bad.Count == 0, $"RULE roof ({name}): in the kept shed no model is drawn above the walls or through them ({bad.Count}: {string.Join("; ", bad.Take(3))})");
        }
        foreach (var z in UnitTests.Sizes)
        {
            var seg = RafterPlan.Segments(z.s, z.w, z.h, z.d, Lid(z.w, z.h)); float under = RafterPlan.LumberY(z.w, z.h, Lid(z.w, z.h)) - Layout.FloorT;   // round 30: the beams the lumber lies on
            System.Console.WriteLine($"  ROOF {z.s}: {seg.Count} places for lumber, the beams' underside {under:F2} m over the floor");
            Check(under >= 1.9f || seg.Count == 0, $"RULE roof {z.s}: no lumber on beams that hang lower than a hung thing may ({under:F2} m over the floor, {seg.Count} places)");
        }
    }
    // THE WAREHOUSE'S PICTURE, and the storehouse's, as 0.9.32 plans them (sums taken on 3d877ea before the change).
    static void Same(Action<bool, string> Check)
    {
        var want = new[] { "a5483aafe989b551", "71c9d97fd8fa10f0", "2ee1833ee75bae0e", "2b85cc5b644cb9a4" }; int i = 0;
        foreach (var (z, stock) in new[] { (UnitTests.Sizes[2], LiveStock.Items()), (UnitTests.Sizes[1], LiveStock.Items().Where((x, n) => n % 2 == 0).ToList()) })   // W as kept was fuller than its racks and is planned anew (R30Tests.Table, and .Same for three quarters of it)
            foreach (var (name, map) in new[] { ("ours", (CabinetMap)null), ("lists", R12Tests.Lists()) })
        {
            var p = R28Tests.Sorted(stock, null, map, z, true); var bay = Bay(stock, map, z); string g = Digest(p, bay);
            System.Console.WriteLine($"  SAME {z.s} {name}: {stock.Count} stacks, {p.CellCount} cells, {bay.Rafters.Count} bundles, {bay.Mounts.Count} heads, {bay.Hooks.Count} hooks, {p.NotShownKinds} kinds not shown: {g}");
            Check(g == want[i], $"RULE same picture ({z.s}, {name}): the plan is 0.9.32's, place for place ({g}, {want[i]})"); i++;
        }
    }
    // THE COUNT. Kinds given to the plan that have no place, by looking: a sort and a patch over it (a building loaded again, goods come in) say the same true number.
    static void Count(Action<bool, string> Check)
    {
        foreach (var (name, map) in new[] { ("ours", (CabinetMap)null), ("lists", R12Tests.Lists()) })
        {
            var items = ShedStock.Items().Concat(UnitTests.Variety(260)).ToList();   // round 30: the kept shed alone shows everything; this is more than any shed holds
            var kinds = R13Tests.KindsOf(items, map, 1, out _, Shed); int True(SectionPlan q, List<PackKind> ks) { var has = new HashSet<string>(q.Units.SelectMany(u => u.Cells).Select(c => c.Key)); return ks.Count(k => !has.Contains(k.Key)); }
            var p = R28Tests.Sorted(items, null, map, Shed, true); var r = RestructureRule.Patch(p, kinds, 1, Shed.top);
            System.Console.WriteLine($"  COUNT {name}: after the sort {p.NotShownKinds} (true {True(p, kinds)}), loaded again {r.NotShownKinds} (true {True(r, kinds)}), {p.CellCount} and {r.CellCount} places");
            Check(True(p, kinds) > 0 && p.NotShownKinds == True(p, kinds), $"RULE count ({name}): after a sort the number of kinds not shown is the true one ({p.NotShownKinds}, {True(p, kinds)})");
            Check(r.NotShownKinds == True(r, kinds) && r.NotShownKinds == p.NotShownKinds, $"RULE count ({name}): and the same after the building is loaded again, with the same goods ({r.NotShownKinds}, true {True(r, kinds)}, before {p.NotShownKinds})");
            var none = new PackKind { Key = "NoMesh", Prefab = "NoMesh", SectionId = "materials", Stacks = 1, HasModel = false, Units = 1 }; var with = kinds.Concat(new[] { none }).ToList(); var n = RestructureRule.Patch(p, with, 1, Shed.top);
            Check(n.NotShownKinds == True(n, with) && n.NotShownKinds == p.NotShownKinds + 1, $"RULE count ({name}): a kind the game cannot draw is counted as well ({n.NotShownKinds})");
            // More of a kind that IS shown than its places hold, in a full shed: it waits for the sort, but it is on display.
            var shownKey = p.Units.First(u => u.SpecId != SectionCatalogue.Generic && u.Cells.Count > 0).Cells[0].Key; var more = R13Tests.KindsOf(items, map, 1, out _, Shed); more.First(k => k.Key == shownKey).Stacks = 500;
            var m = RestructureRule.Patch(p, more, 1, Shed.top); Check(m.NotShownKinds == True(m, more) && m.NotShownKinds == p.NotShownKinds, $"RULE count ({name}): a shown kind with more stacks than its places hold is not counted as not shown ({m.NotShownKinds}, true {True(m, more)})");
            Check(m.Crowded && !r.Crowded && new SectionPlan { Crowded = true }.Waiting && !new SectionPlan().Waiting, $"RULE count ({name}): but it still asks for a sort, as before (crowded {m.Crowded}, without the new stacks {r.Crowded})");
            var few = kinds.Take(20).ToList(); var f = RestructureRule.Patch(p, few, 1, Shed.top);
            Check(f.NotShownKinds == True(f, few), $"RULE count ({name}): goods taken out are not counted any more ({f.NotShownKinds}, true {True(f, few)})");
            var small = SectionPacker.PackWallsFirst(p.Grid, few, 1, Shed.top, null); var s = RestructureRule.Patch(small, few.Concat(new[] { none }).ToList(), 1, Shed.top); var calm = RestructureRule.Patch(small, few, 1, Shed.top);
            Check(calm.NotShownKinds == 0 && !calm.Waiting && s.NotShownKinds == 1 && !s.Waiting, $"RULE count ({name}): with room for all it is 0, and a kind that can never be drawn asks for no sort ({calm.NotShownKinds}, {s.NotShownKinds}, waiting {s.Waiting})");
        }
    }

    // THE WORD. Under the building's name, only when the number is above 0; the number is the log line's.
    static void Word(Action<bool, string> Check)
    {
        string none = SmallRules.HoverText("$sstruct_shed", false), zero = SmallRules.HoverText("$sstruct_shed", false, 0), many = SmallRules.HoverText("$sstruct_shed", false, 32), one = SmallRules.HoverText("$sstruct_shed", false, 1);
        string pieces = System.IO.File.ReadAllText(R4Tests.Src("Pieces.cs")), fixes = System.IO.File.ReadAllText(R4Tests.Src("UI/WindowFixes.cs")), pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        string Read(string text) { foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(pieces, "\\{ \"(sstruct_kinds?_notshown)\", \"([^\"]+)\" \\}")) text = text.Replace("$" + m.Groups[1].Value, m.Groups[2].Value); return text; }
        System.Console.WriteLine("  WORD " + Read(many).Replace("\n", " / ") + " ; " + Read(one).Split('\n').Last());
        Check(zero == none && zero.Split('\n').Length == 2, $"RULE word: nothing left out gives no line ({zero.Split('\n').Length} lines)");
        Check(Read(many).Split('\n').Length == 3 && Read(many).Split('\n')[2] == "32 kinds inside are not on display", $"RULE word: 32 left out gives the line with 32 ({Read(many).Split('\n').Last()})");
        Check(Read(one).Split('\n').Last() == "1 kind inside is not on display", $"RULE word: one kind ({Read(one).Split('\n').Last()})");
        Check(fixes.Contains("Display.ShelfPresenter.NotShownIn(__instance)") && pres.Contains("NotShown = sections ? shownSections.NotShownKinds : plan.NotShownKinds;") && pres.Split("{NotShown} kinds not shown").Length == 3 && pres.Contains("return p && p.Drawn ? p.NotShown : 0;"), "glue: the line under the crosshair and both log lines take the presenter's one number; nothing drawn, no line");
    }
}
