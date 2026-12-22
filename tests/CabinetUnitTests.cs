// Cabinets r1 step 4: the six cabinet unit types (vanilla parts only) and their arrangement rules (src/Logic/CabinetArrange.cs).
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Logic;

static class CabinetUnitTests
{
    static readonly string[] Ids = { CabinetFamilies.MetalRack, CabinetFamilies.OreBin, CabinetFamilies.TimberCrib, CabinetFamilies.MeadRack, CabinetFamilies.Larder, CabinetFamilies.HideRack };

    static bool Inside(CopyBox b, float sx, float sy, float sz)
    {
        const float e = 1e-4f;
        return b.Sx > 0 && b.Sy > 0 && b.Sz > 0
            && Math.Abs(b.Cx) + b.Sx / 2f <= sx / 2f + e && Math.Abs(b.Cy) + b.Sy / 2f <= sy / 2f + e && Math.Abs(b.Cz) + b.Sz / 2f <= sz / 2f + e;
    }

    static bool Overlap(CopyBox a, CopyBox b)
    {
        const float e = 1e-4f;
        return Math.Abs(a.Cx - b.Cx) < (a.Sx + b.Sx) / 2f - e && Math.Abs(a.Cy - b.Cy) < (a.Sy + b.Sy) / 2f - e && Math.Abs(a.Cz - b.Cz) < (a.Sz + b.Sz) / 2f - e;
    }

    public static void Run(Action<bool, string> Check)
    {
        // ---- Catalogue
        Check(Ids.All(id => UnitTypes.Get(id).Id == id && UnitTypes.IsCabinet(id)), "RULE cabinets: the six family ids are unit types, marked Cabinet");
        Check(!UnitTypes.IsCabinet(UnitTypes.Shelf) && !UnitTypes.IsCabinet(UnitTypes.Crib) && !UnitTypes.IsCabinet("nosuch") && !UnitTypes.IsCabinet(null), "RULE cabinets: the round-2 types and unknown ids are not cabinets");
        Check(UnitTypes.All.Where(t => t.Cabinet).All(t => t.Arrange != null && t.CellsPerLevel == (t.Id == "weaponrack" || t.Id == "barpile" ? 2 : t.Id == "scrollrack" || FamilyShelf.IsFamily(t.Arrange) ? 4 : t.Id == "armourrack" ? 3 : 1) && t.StacksPerCell >= 1 && t.ModelsFull >= 1 && t.ModelsFull <= CabinetArrange.MaxCopies),
            "cabinets: every cabinet has an arrangement, one cell per level (the weapon rack two, as the shelf; the scroll rack and the family shelves four, armour pegs three, bar piles two), positive capacity, at most 8 copies");
        Check(UnitTypes.All.Where(t => !t.Cabinet).All(t => t.Arrange == null), "RULE cabinets: the round-2 types keep the presenter's grid (no arrangement)");
        Check(new[] { "wood", "metal", "ore", "meads", "hides", "pantry" }.All(s => UnitTypes.TypesFor(s).All(id => !UnitTypes.IsCabinet(id))), "RULE cabinets are never in a section's TypesFor list (chosen per kind only)");
        Check(UnitTypes.Get(CabinetFamilies.MetalRack).Arrange == CabinetArrange.Lie && UnitTypes.Get(CabinetFamilies.TimberCrib).Arrange == CabinetArrange.Lie
            && UnitTypes.Get(CabinetFamilies.OreBin).Arrange == CabinetArrange.Heap && UnitTypes.Get(CabinetFamilies.MeadRack).Arrange == CabinetArrange.Rows
            && UnitTypes.Get(CabinetFamilies.Larder).Arrange == CabinetArrange.Rows && UnitTypes.Get(CabinetFamilies.HideRack).Arrange == CabinetArrange.Hang,
            "RULE arrangements: bars and logs lie, ore heaps, bottles and larder goods stand in rows, hides hang");

        // ---- Furniture: vanilla parts only, inside the footprint (or lean-to), within the per-bay budget, every level furnished.
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d);
            var infos = ShelfLayout.BayInfos(runs);
            var st = Layout.StyleOf(s);
            foreach (var id in Ids)
            {
                var t = UnitTypes.Get(id);
                var inParts = new List<PartBox>(); var outParts = new List<PartBox>();
                int maxBay = 0, minBay = int.MaxValue; bool levelsOk = true;
                foreach (var bi in infos)
                {
                    var run = runs[bi.RackIndex];
                    var parts = UnitTypes.BayParts(t, run, bi.Bay - infos.First(x => x.RackIndex == bi.RackIndex).Bay, st);
                    (bi.Outside ? outParts : inParts).AddRange(parts);
                    maxBay = Math.Max(maxBay, parts.Count); minBay = Math.Min(minBay, parts.Count);
                    if (parts.Count < 2 + run.Levels) levelsOk = false;
                }
                var errs = Layout.Check(inParts, w, h, d).Concat(ShelfLayout.CheckOutside(outParts, w, h, d)).Where(e => !e.StartsWith("duplicate") && !e.Contains("parts > budget")).ToList();
                Check(errs.Count == 0, $"RULE cabinet {id} {s}: vanilla part names only, inside the footprint / lean-to" + (errs.Count > 0 ? " [" + errs[0] + "]" : ""));
                Check(maxBay <= 2 + 3 * ShelfLayout.MaxLevels && maxBay <= 4 + 3 * ShelfLayout.MaxLevels, $"RULE cabinet {id} {s}: at most {maxBay} parts per bay (budget 2 posts + 3 a level = {2 + 3 * ShelfLayout.MaxLevels})");
                Check(levelsOk, $"RULE cabinet {id} {s}: every level has furniture (posts + at least one part a level; fewest {minBay})");
                // Exact parts: 2 posts + per level its parts, a board only where the floor slab is not (inside, level 0).
                bool exact = true, inBay = true, underPosts = true; string why = null, whyPost = null;
                foreach (var bi in infos)
                {
                    var run = runs[bi.RackIndex];
                    int bay = bi.Bay - infos.First(x => x.RackIndex == bi.RackIndex).Bay;
                    var parts = UnitTypes.BayParts(t, run, bay, st);
                    int boards = run.Outside ? run.Levels : run.Levels - 1;
                    int want = 2 + (id == CabinetFamilies.MetalRack ? 2 * run.Levels + boards : id == CabinetFamilies.OreBin ? 2 * run.Levels + boards
                        : id == CabinetFamilies.TimberCrib ? 3 * run.Levels : id == CabinetFamilies.HideRack ? 2 * run.Levels : run.Levels + boards);
                    if (parts.Count != want) { exact = false; why = $"{parts.Count} != {want}"; }
                    // Every part inside its own bay: along the run within the bay, up from the run's base to the posts' top.
                    float used = ShelfLayout.ColsPerBay * ShelfLayout.SlotW;
                    float a0 = run.AlongZ ? run.Z1 - (bay + 1) * used : run.X0 + bay * used, a1 = a0 + used;
                    float postTop = ShelfLayout.LevelY(run, run.Levels - 1) + ShelfLayout.SlotH;   // the top level's slot
                    foreach (var q in parts)
                    {
                        float c = run.AlongZ ? q.Cz : q.Cx, half = (run.AlongZ ? q.Sz : q.Sx) / 2f;
                        if (c - half < a0 - 1e-3f || c + half > a1 + 1e-3f || q.Cy + q.Sy / 2f > postTop + 1e-3f || q.Cy - q.Sy / 2f < run.BaseY - ShelfLayout.BoardT - 1e-3f) { inBay = false; why = q.ToString(); }
                    }
                    // Hide rack: its poles hang from its posts, so no part stands higher than the posts' REAL top (not the slot's).
                    if (id != CabinetFamilies.HideRack) continue;
                    float realTop = parts.Where(q => q.Fit == Fit.Post).Select(q => q.Cy + q.Sy / 2f).DefaultIfEmpty(float.MinValue).Max();
                    foreach (var q in parts.Where(q => q.Fit != Fit.Post))
                        if (q.Cy + q.Sy / 2f > realTop + 1e-3f) { underPosts = false; whyPost = $"{q} above posts' top {realTop:F2}"; }
                }
                Check(exact, $"RULE cabinet {id} {s}: exact parts per bay (posts + its parts a level; no board on the inside floor)" + (exact ? "" : " [" + why + "]"));
                Check(inBay, $"RULE cabinet {id} {s}: every part within its own bay and within the run's slots (a board below the base to the top slot's top)" + (inBay ? "" : " [" + why + "]"));
                if (id == CabinetFamilies.HideRack) Check(underPosts, $"RULE cabinet {id} {s}: no pole stands above its own posts' real top" + (underPosts ? "" : " [" + whyPost + "]"));
            }
        }

        // ---- Arrangement: n copies -> n boxes, every one inside the cell, none overlapping; both run directions.
        var cells = new[] { (1.0f, 0.44f, 0.6f, true), (0.6f, 0.44f, 1.0f, false), (1.0f, 0.5f, 0.5f, true), (0.5f, 0.385f, 1.0f, false) };
        foreach (var arr in new[] { CabinetArrange.Lie, CabinetArrange.Heap, CabinetArrange.Rows, CabinetArrange.Hang })
        {
            bool allIn = true, counts = true, apart = true;
            foreach (var (sx, sy, sz, ax) in cells)
                for (int n = 1; n <= CabinetArrange.MaxCopies; n++)
                {
                    var B = CabinetArrange.Boxes(arr, n, sx, sy, sz, ax);
                    if (B.Count != n) counts = false;
                    if (!B.All(b => Inside(b, sx, sy, sz))) allIn = false;
                    for (int i = 0; i < B.Count; i++) for (int j = i + 1; j < B.Count; j++) if (Overlap(B[i], B[j])) apart = false;
                }
            Check(counts, $"RULE arrange {arr}: n copies (1..8) -> n boxes");
            Check(allIn, $"RULE arrange {arr}: every copy's box inside its cell, both run directions");
            Check(apart, $"RULE arrange {arr}: no two copies share space");
        }
        Check(CabinetArrange.Boxes(CabinetArrange.Lie, 99, 1f, 0.5f, 0.5f, true).Count == CabinetArrange.MaxCopies && CabinetArrange.Boxes(CabinetArrange.Rows, 0, 1f, 0.5f, 0.5f, true).Count == 1, "arrange: n clamped to 1..8");
        Check(CabinetArrange.Boxes(null, 3, 1f, 1f, 1f, true).Count == 0 && CabinetArrange.Boxes("nosuch", 3, 1f, 1f, 1f, true).Count == 0 && CabinetArrange.Boxes(CabinetArrange.Lie, 3, 0f, 1f, 1f, true).Count == 0,
            "arrange: no arrangement, an unknown one or an empty cell -> no boxes, no throw");

        // Shapes.
        var lieX = CabinetArrange.Boxes(CabinetArrange.Lie, 4, 1f, 0.4f, 0.6f, true);
        var lieZ = CabinetArrange.Boxes(CabinetArrange.Lie, 4, 0.6f, 0.4f, 1f, false);
        Check(lieX.All(b => Math.Abs(b.Sx - 1f) < 1e-4f && b.Sz < 0.6f) && lieZ.All(b => Math.Abs(b.Sz - 1f) < 1e-4f && b.Sx < 0.6f),
            "RULE lie: each copy's box runs the cell's full length ALONG the run (bars and logs on the rails), split across the depth");
        Check(lieX.Select(b => b.Cy).Distinct().Count() == 2 && lieX.Min(b => b.Cy - b.Sy / 2f) > -0.2f - 1e-4f, "lie: four copies -> two layers of two, from the floor");
        Check(CabinetArrange.Boxes(CabinetArrange.Lie, 1, 1f, 0.4f, 0.6f, true).All(b => Math.Abs(b.Sz - 0.6f) < 1e-4f), "lie: one copy has the whole cell");
        var heap = CabinetArrange.Boxes(CabinetArrange.Heap, 8, 1f, 0.4f, 0.6f, true);
        var layers = heap.GroupBy(b => Math.Round(b.Cy, 4)).OrderBy(g => g.Key).Select(g => g.Count()).ToList();
        Check(layers.SequenceEqual(new[] { 4, 3, 1 }), $"RULE heap: a mound of 4, 3, 1 from the floor up (got {string.Join(",", layers)})");
        Check(heap.GroupBy(b => Math.Round(b.Cy, 4)).All(g => Math.Abs(g.Sum(b => b.Cx)) < 1e-3f), "RULE heap: each layer centred along the run");
        var rows = CabinetArrange.Boxes(CabinetArrange.Rows, 6, 1f, 0.4f, 0.6f, true);
        Check(rows.All(b => Math.Abs(b.Sy - 0.4f) < 1e-4f && Math.Abs(b.Cy) < 1e-4f) && rows.Select(b => b.Cz).Distinct().Count() == 2 && rows.Count(b => b.Cz < 0) == 4,
            "RULE rows: copies stand the cell's full height, four along the front row, the rest behind");
        var hang = CabinetArrange.Boxes(CabinetArrange.Hang, 3, 1f, 0.5f, 0.6f, true);
        Check(hang.All(b => Math.Abs(b.Sy - 0.5f) < 1e-4f && Math.Abs(b.Cz) < 1e-4f) && hang.Select(b => b.Cx).Distinct().Count() == 3, "RULE hang: hides side by side along the run, each the full height");
        Check(CabinetArrange.RunAlongX(0f) && CabinetArrange.RunAlongX(180f) && !CabinetArrange.RunAlongX(90f) && !CabinetArrange.RunAlongX(-90f), "RULE arrange: facing 0/180 runs along x, +-90 along z");
    }
}
