// wow-r1 steps 3 and 4: trophies on the gables (GableMounts) and lumber in the rafters (RafterPlan), and the planner's extras:
// counts per size, every place inside the shell, the fill order (biggest lowest and centre), never worse, off = the racks-r1 plan.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class ExtrasTests
{
    static ItemFacts F(string prefab, string type, int stack = 1, int max = 1, params string[] tags)
    {
        var f = new ItemFacts { Prefab = prefab, Token = "$item_" + (prefab ?? "x").ToLowerInvariant(), Type = type, Stack = stack, MaxStack = max };
        foreach (var t in tags) f.Tags.Add(t);
        return f;
    }
    static DisplayIndex Index(IEnumerable<ItemFacts> items) { var i = new DisplayIndex(SectionTable.Default()); i.Rebuild(items); return i; }
    static float Lid(float w, float h) => ShelfLayout.LevelY(ShelfLayout.Levels(w, h) - 1) + ShelfLayout.SlotH;

    public static void Run(Action<bool, string> Check)
    {
        Gables(Check);
        Rafters(Check);
        Planner(Check);
        HooksTest(Check);
    }

    // Step 5: produce and seeds on hooks under the ties. Counts (Shed 0: too low over a player's head; Storehouse 12; Warehouse 40);
    // every hook clear of the racks, outside the entry, bottom at least HeadClear above the floor, under its tie; the planner gives one
    // hook per kind across produce and seeds, most plentiful first; off = the plan as before; never worse.
    static void HooksTest(Action<bool, string> Check)
    {
        var want = new Dictionary<Size, int> { [Size.Shed] = 0, [Size.Storehouse] = 8, [Size.Warehouse] = 24 };   // real-r1: 12 / 40 less the aisle centres
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            float lid = Lid(w, h);
            var H = HookPlan.Hooks(s, w, h, d, lid);
            Check(H.Count == want[s], $"RULE hooks {s}: {want[s]} hooks (got {H.Count})");
            if (H.Count == 0) continue;
            var racks = ShelfLayout.Racks(s, w, h, d);
            var zs = RafterPlan.TieZs(d);
            float tieY = RafterPlan.TieY(w, h, lid), zEntry = d / 2f - Layout.ColT - ShelfLayout.EntryDepth;
            bool clear = true, high = true, underTie = true, entry = true, apart = true, order = true; string why = null;
            for (int i = 0; i < H.Count; i++)
            {
                var k = H[i];
                foreach (var r in racks)
                    if (k.Cx + k.Sx / 2f > r.X0 + 1e-3f && k.Cx - k.Sx / 2f < r.X1 - 1e-3f && k.Cz + k.Sz / 2f > r.Z0 + 1e-3f && k.Cz - k.Sz / 2f < r.Z1 - 1e-3f) { clear = false; why = $"hook {i} over rack {r.Name}"; }
                if (k.Cy - k.Sy / 2f < Layout.FloorT + HookPlan.HeadClear - 1e-3f) { high = false; why = $"hook {i} bottom {k.Cy - k.Sy / 2f:F2}"; }
                if (Math.Abs(k.Cy + k.Sy / 2f + HookPlan.PegH - tieY) > 1e-3f || k.Tie < 0 || k.Tie >= zs.Count || Math.Abs(zs[k.Tie] - k.Cz) > 1e-3f) { underTie = false; why = $"hook {i} not under its tie"; }
                if (k.Cz + k.Sz / 2f > zEntry + 1e-3f) { entry = false; why = $"hook {i} in the entry"; }
                for (int j = 0; j < i; j++) { var o = H[j]; if (Math.Abs(k.Cx - o.Cx) < (k.Sx + o.Sx) / 2f - 1e-3f && Math.Abs(k.Cz - o.Cz) < (k.Sz + o.Sz) / 2f - 1e-3f) apart = false; }
                if (i > 0 && H[i - 1].Tie == k.Tie && Math.Abs(k.Cx) < Math.Abs(H[i - 1].Cx) - 1e-3f) { order = false; why = $"hook {i} nearer the centre than {i - 1}"; }
                if (i > 0 && H[i - 1].Tie < k.Tie) { order = false; why = $"hook {i} on a tie farther from the door than {i - 1}"; }
            }
            Check(clear, $"RULE hooks {s}: every hook clear of every inside rack (nothing hangs into a shelf)" + (clear ? "" : " [" + why + "]"));
            Check(high, $"RULE hooks {s}: every hook's bottom at least {HookPlan.HeadClear} m above the floor" + (high ? "" : " [" + why + "]"));
            Check(underTie && entry, $"RULE hooks {s}: every hook hangs from its tie by a peg and none is in the entry" + (underTie && entry ? "" : " [" + why + "]"));
            Check(apart && order, $"RULE hooks {s}: no two hooks share space; order = nearest the door first, centre outward" + (apart && order ? "" : " [" + why + "]"));
            var pegs = H.Select(k => HookPlan.Peg(k, Layout.StyleOf(s))).ToList();
            Check(Layout.Check(pegs, w, h, d).Count(e => !e.StartsWith("duplicate")) == 0 && pegs.All(p => p.Name == Layout.StyleOf(s).Beam), $"RULE hooks {s}: pegs are the style's vanilla beam inside the footprint");

            // Planner: produce and seeds kinds take hooks, most plentiful first across both sections; one kind per hook; shown, no cell.
            var runs = ShelfLayout.Runs(s, w, h, d);
            var items = UnitTests.Mixed(top).ToList();
            items.Add(F("Carrot", "Consumable", 50, 50, "produce")); items.Add(F("Carrot", "Consumable", 50, 50, "produce")); items.Add(F("TurnipSeeds", "Material", 50, 50)); items.Add(F("Barley", "Material", 20, 50, "produce"));
            var idx = Index(items);
            var route = ShownRules.CabinetLookup(true, null);
            var ex = ShownRules.ExtrasFor(true, false, 0, false, 0, true, H.Count);
            var plan = UnitPlanner.Plan(idx, runs, top, 1, top, route, ex);
            var plain = UnitPlanner.Plan(idx, runs, top, 1, top, route);
            var all = new[] { "produce", "seeds" }.Select(idx.Get).Where(se => se != null).SelectMany(se => se.Models).Where(m => m.HasModel).OrderByDescending(m => m.Total).ThenBy(m => m.Key, StringComparer.Ordinal).ToList();
            int expect = Math.Min(H.Count, all.Count);
            Check(plan.Hooks.Count == expect && plan.Hooks.Select(x => x.Key).SequenceEqual(all.Take(expect).Select(m => m.Key)), $"RULE hooks {s}: {expect} hooks used, the most plentiful produce and seed kinds first across both sections");
            var hung = new HashSet<string>(plan.Hooks.Select(x => x.Key));
            Check(!plan.Bays.Any(b => b.Cells.Any(c => hung.Contains(c.Key))), $"RULE hooks {s}: a hung kind takes no basket or shelf cell");
            Check(plan.NotShownKinds <= plain.NotShownKinds && plan.Sections.Sum(g => g.Shown) + plan.NotShownKinds == idx.Models, $"RULE hooks {s}: never worse and no count lost ({plan.NotShownKinds} <= {plain.NotShownKinds})");
            Check(CabinetPlanTests.Digest(UnitPlanner.Plan(idx, runs, top, 1, top, route, ShownRules.ExtrasFor(true, false, 0, false, 0, false, H.Count))) == CabinetPlanTests.Digest(plain), $"RULE hooks {s}: Produce on hooks off -> the plan as before");
            var few = UnitPlanner.Plan(idx, runs, top, 1, top, route, ShownRules.ExtrasFor(true, false, 0, false, 0, true, 1));
            Check(few.Hooks.Count == 1 && few.Hooks[0].Key == all[0].Key && few.Bays.Any(b => b.Cells.Any(c => c.Key == all[1].Key)), $"RULE hooks {s}: with one hook only the most plentiful kind hangs and the next keeps its cell");
        }
        // The head-room rule on its own: a shed with a top shelf lid pushed to the ties' height gives no hooks (the bottom would hang at
        // 1.38 m); the storehouse with a lower lid (ties at the eave) gives hooks; a lid high enough to lift the bottom above HeadClear gives some.
        Check(!HookPlan.HeadRoom(1.99f) && HookPlan.HeadRoom(2.00f) && !HookPlan.HeadRoom(1.38f) && HookPlan.HeadRoom(3.13f),
            "RULE hooks head room: a hook's bottom must be 1.9 m above the floor top (real-r1; 1.99 no, 2.00 yes; the shed's would be 1.4: none; the warehouse's 3.2: yes)");
        Check(HookPlan.Hooks(Size.Shed, 4, 3, 4, 1.85f).Count == 0 && HookPlan.Hooks(Size.Storehouse, 6, 4, 8, 2.45f).Count == 8 && Math.Abs(HookPlan.Hooks(Size.Storehouse, 6, 4, 8, 2.45f)[0].Cy - HookPlan.Hooks(Size.Storehouse, 6, 4, 8, 2.45f)[0].Sy / 2f - 2.02f) < 1e-3f,
            "hooks head room: the shed gets none (its ties are too low); the storehouse's hooks hang with their bottom at 2.02 m");
        Check(HookPlan.Sections.SequenceEqual(new[] { "produce", "seeds" }), "hooks: the sections are produce and seeds (the live storehouse's bulk: barley, carrots, flax, turnips, onions and seeds)");
    }

    // The gable mounts: counts (Shed 2 inside / 0 outside; Storehouse 7 / 7; Warehouse 29 / 29), rows that follow the roof, inside the
    // shell, above the top shelf lid and the lintel, filling order from the lowest row's centre outward.
    static void Gables(Action<bool, string> Check)
    {
        var want = new Dictionary<Size, (int inside, int outside)> { [Size.Shed] = (2, 0), [Size.Storehouse] = (7, 7), [Size.Warehouse] = (29, 29) };
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            float lid = Lid(w, h);
            var M = GableMounts.For(s, w, h, d, lid);
            int inside = M.Count(m => !m.Outside), outside = M.Count(m => m.Outside);
            Check(inside == want[s].inside && outside == want[s].outside, $"RULE gables {s}: {want[s].inside} mounts inside on the back gable, {want[s].outside} outside above the door (got {inside} / {outside})");
            float eave = Layout.Eave(w, h), rise = Layout.Rise(w, h), hx = w / 2f, hz = d / 2f;
            float drop = Layout.RoofT * (float)Math.Sqrt(hx * hx + rise * rise) / hx;
            bool underRoof = true, aboveLid = true, inWall = true, order = true, apart = true; string why = null;
            var st = Layout.StyleOf(s);
            for (int i = 0; i < M.Count; i++)
            {
                var m = M[i];
                float top0 = m.Cy + m.Sy / 2f, halfAtTop = (h - drop - top0) * hx / rise;
                if (Math.Abs(m.Cx) + m.Sx / 2f > halfAtTop + 1e-3f) { underRoof = false; why = $"mount {i} at x {m.Cx:F2} y {top0:F2} past the roof underside ({halfAtTop:F2})"; }
                if (!m.Outside && m.Cy - m.Sy / 2f < lid - 1e-3f) { aboveLid = false; why = $"mount {i} below the top shelf lid"; }
                if (m.Outside && m.Cy - m.Sy / 2f < Layout.FloorT + st.DoorH + Layout.BeamT - 1e-3f) { aboveLid = false; why = $"outside mount {i} below the lintel"; }
                if (!m.Outside && (m.Cz - m.Sz / 2f < -hz + Layout.Inset + Layout.WallT - 1e-3f || m.Cz > 0f)) { inWall = false; why = $"inside mount {i} not against the back wall"; }
                if (m.Outside && (m.Cz - m.Sz / 2f < hz - Layout.Inset - 1e-3f || m.Cz + m.Sz / 2f > hz + Layout.Overhang + (Layout.StoneWall(s) ? GableMounts.NoseOut : 0f) + 1e-3f)) { inWall = false; why = $"outside mount {i} not within the front overhang"; }
                for (int j = 0; j < i; j++)
                {
                    var o = M[j];
                    if (Math.Abs(m.Cx - o.Cx) < (m.Sx + o.Sx) / 2f - 1e-3f && Math.Abs(m.Cy - o.Cy) < (m.Sy + o.Sy) / 2f - 1e-3f && Math.Abs(m.Cz - o.Cz) < (m.Sz + o.Sz) / 2f - 1e-3f) apart = false;
                }
            }
            // Filling order: every inside mount before any outside one; within a side, rows bottom first; within a row, |x| not decreasing.
            var ins = M.Where(m => !m.Outside).ToList(); var outs = M.Where(m => m.Outside).ToList();
            if (M.Take(ins.Count).Any(m => m.Outside)) order = false;
            foreach (var side in new[] { ins, outs })
                for (int i = 1; i < side.Count; i++)
                    if (side[i].Cy < side[i - 1].Cy - 1e-3f || (Math.Abs(side[i].Cy - side[i - 1].Cy) < 1e-3f && Math.Abs(side[i].Cx) < Math.Abs(side[i - 1].Cx) - 1e-3f)) { order = false; why = $"mount {i} out of order"; }
            Check(underRoof, $"RULE gables {s}: every mount under the roof underside at its top (the gable's triangle)" + (underRoof ? "" : " [" + why + "]"));
            Check(aboveLid, $"RULE gables {s}: inside mounts above the top shelf lid ({lid:F2}); outside ones above the lintel" + (aboveLid ? "" : " [" + why + "]"));
            Check(inWall, $"RULE gables {s}: inside mounts against the back wall's inner face; outside ones on the front face within the roof overhang" + (inWall ? "" : " [" + why + "]"));
            Check(apart, $"gables {s}: no two mounts share space");
            Check(order, $"RULE gables {s}: filling order = inside first, lowest row first, centre outward (the biggest counts hang lowest and in the middle)" + (order ? "" : " [" + why + "]"));
            var boards = M.Select(GableMounts.Board).ToList();
            var errsIn = Layout.Check(boards.Where((b, i) => !M[i].Outside).ToList(), w, h, d).Where(e => !e.StartsWith("duplicate")).ToList();
            var errsOut = Layout.Check(boards.Where((b, i) => M[i].Outside).ToList(), w, h, d + 2f * Layout.Overhang).Where(e => !e.StartsWith("duplicate")).ToList();
            Check(errsIn.Count == 0 && errsOut.Count == 0 && boards.All(b => b.Name == Layout.FallbackRoof), $"RULE gables {s}: mount boards are vanilla wood_floor, inside the footprint (front ones within the overhang)" + (errsIn.Count + errsOut.Count == 0 ? "" : " [" + (errsIn.Concat(errsOut)).First() + "]"));
            Check(M.All(m => { var b = GableMounts.ItemBox(m); return b.Sx > 0 && b.Sy > 0 && b.Sz > 0 && b.Sx <= m.Sx && b.Sy <= m.Sy && b.Sz <= m.Sz && b.Cz - b.Sz / 2f >= m.Cz - m.Sz / 2f + GableMounts.BoardT - 1e-3f; }),
                $"gables {s}: the trophy's box lies inside its mount, in front of the board");
        }
    }

    // The rafters: tie beams at or above the top shelf lid, never above the eave minus a beam; segments on the ties, under the roof,
    // between ties; counts (Shed 3: small bundles on collar ties, round 30; Storehouse 21 = 3 x 7, Warehouse 70 = 5 x 14); SegmentsFor: one each, then by units, capped.
    static void Rafters(Action<bool, string> Check)
    {
        var want = new Dictionary<Size, int> { [Size.Shed] = 3, [Size.Storehouse] = 21, [Size.Warehouse] = 70 };
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            float lid = Lid(w, h);
            var ties = RafterPlan.Ties(s, w, h, d, lid);
            var segs = RafterPlan.Segments(s, w, h, d, lid);
            float eave = Layout.Eave(w, h), rise = Layout.Rise(w, h), hx = w / 2f;
            float drop = Layout.RoofT * (float)Math.Sqrt(hx * hx + rise * rise) / hx;
            Check(segs.Count == want[s], $"RULE rafters {s}: {want[s]} bundle segments (got {segs.Count}; {ties.Count} ties)");
            Check(ties.Count >= 2 && ties.All(t => t.Cy - t.Sy / 2f >= lid - 1e-3f && t.Cy - t.Sy / 2f >= eave - Layout.BeamT - 1e-3f), $"RULE rafters {s}: tie beams above the top shelf lid ({lid:F2}) and never below the eave minus a beam");
            Check(ties.All(t => Math.Abs(t.Cx) + t.Sx / 2f <= RafterPlan.HalfAt(w, h, t.Cy + t.Sy / 2f) + 1e-3f) && Layout.Check(ties, w, h, d).Count(e => !e.StartsWith("duplicate")) == 0, $"RULE rafters {s}: ties within the room at their top (cut to the roof as collar ties when above the eave), vanilla beam, inside the footprint");
            bool onTies = true, under = true, between = true, apart = true, order = true; string why = null;
            float tieTop = ties.Count > 0 ? ties[0].Cy + ties[0].Sy / 2f : 0f;
            var zs = ties.Select(t => t.Cz).OrderBy(z => z).ToList();
            for (int i = 0; i < segs.Count; i++)
            {
                var g = segs[i];
                if (Math.Abs(g.Cy - g.Sy / 2f - tieTop) > 1e-3f) { onTies = false; why = $"segment {i} bottom {g.Cy - g.Sy / 2f:F2} not on the ties' top {tieTop:F2}"; }
                float top0 = g.Cy + g.Sy / 2f;
                if (Math.Abs(g.Cx) + g.Sx / 2f > RafterPlan.HalfAt(w, h, top0) + 1e-3f) { under = false; why = $"segment {i} past the roof"; }
                float z0 = g.Cz - g.Sz / 2f, z1 = g.Cz + g.Sz / 2f;
                if (RafterPlan.LowRoof(w, h, lid) ? z0 > zs.First() || z1 < zs.Last() : !zs.Any(z => Math.Abs(z - Layout.BeamT / 2f - z0) < 1e-3f) || !zs.Any(z => Math.Abs(z + Layout.BeamT / 2f - z1) < 1e-3f)) { between = false; why = $"segment {i} does not rest on two neighbouring ties"; }
                for (int j = 0; j < i; j++)
                {
                    var o = segs[j];
                    // Segments of one row touch at the shared tie (they overlap by the beam's width there), so only x and y must separate rows.
                    if (Math.Abs(g.Cx - o.Cx) < (g.Sx + o.Sx) / 2f - 1e-3f && Math.Abs(g.Cz - o.Cz) < (g.Sz + o.Sz) / 2f - Layout.BeamT - 1e-3f) apart = false;
                }
                if (i > 0 && Math.Abs(g.Cx) < Math.Abs(segs[i - 1].Cx) - 1e-3f) { order = false; why = $"segment {i} nearer the centre than {i - 1}"; }
            }
            Check(onTies, $"RULE rafters {s}: every bundle lies on the ties' top" + (onTies ? "" : " [" + why + "]"));
            Check(under, $"RULE rafters {s}: every bundle under the roof underside at its top" + (under ? "" : " [" + why + "]"));
            Check(between, $"RULE rafters {s}: every bundle spans two neighbouring ties (lengthwise along the ridge)" + (between ? "" : " [" + why + "]"));
            Check(apart && order, $"RULE rafters {s}: rows do not overlap; filling order centre row first" + (apart && order ? "" : " [" + why + "]"));
            Check(segs.All(g => g.Sz > g.Sx && g.Sz > g.Sy), $"rafters {s}: a segment is longer along the ridge than across (a bundle lies lengthwise)");
        }
        // A top shelf lid above the eave (a lower roof or a taller rack than today's) pushes the inside rows up and never cuts a shelf.
        var tall = GableMounts.For(Size.Warehouse, 10, 6, 12, 4.4f);
        Check(tall.Where(m => !m.Outside).All(m => m.Cy - m.Sy / 2f >= 4.4f - 1e-3f) && tall.Count(m => !m.Outside) < 29 && tall.Count(m => m.Outside) == 29,
            $"RULE gables: inside rows start above the top shelf lid even when it is above the eave (lid 4.4: {tall.Count(m => !m.Outside)} inside, 29 outside)");
        // SegmentsFor.
        int[] per = RafterPlan.SegmentsFor(new long[] { 950, 120, 30 }, 20);
        Check(per.SequenceEqual(new[] { 10, 2, 1 }), $"RULE rafter rule: 950, 120, 30 units with 20 segments -> 10, 2, 1 (ceil(units / 100), one each at least) (got {string.Join(",", per)})");
        per = RafterPlan.SegmentsFor(new long[] { 5000, 5000 }, 9);
        Check(per.SequenceEqual(new[] { 8, 1 }), $"RULE rafter cap: two big kinds with 9 segments -> 8, 1 (each at least one, the rest to the first; sum = 9) (got {string.Join(",", per)})");
        per = RafterPlan.SegmentsFor(new long[] { 10, 10, 10, 10 }, 2);
        Check(per.SequenceEqual(new[] { 1, 1, 0, 0 }), $"RULE rafter rule: more kinds than segments -> the most plentiful get one each, the rest none (they keep their crib) (got {string.Join(",", per)})");
        per = RafterPlan.SegmentsFor(new long[] { 1 }, 0);
        Check(per.SequenceEqual(new[] { 0 }) && RafterPlan.SegmentsFor(null, 5).Length == 0 && RafterPlan.SegmentsFor(new long[] { 0, -5 }, 3).SequenceEqual(new[] { 1, 1 }), "rafter rule: 0 segments -> none; null -> empty; a zero or negative total still gets its one (never hidden)");
        Check(RafterPlan.SegmentsFor(new long[] { 100, 101, 1 }, 100).SequenceEqual(new[] { 1, 2, 1 }), "rafter rule: exactly 100 units = 1 segment, 101 = 2");
    }

    // The planner with extras: trophies take mounts (most plentiful first, in slot order), wood takes segments; both are counted as
    // shown and take no cell; never more kinds not shown than without extras; off = exactly the racks-r1 plan; a count is never lost.
    static void Planner(Action<bool, string> Check)
    {
        // Off-switch equality: null extras and an Extras with both counts 0 give the same digest as the 5-argument Plan on every fixture.
        bool same = true; int fixtures = 0;
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d);
            foreach (int mps in new[] { 1, 3 })
                foreach (var items in new[] { UnitTests.Mixed(top), UnitTests.Variety(top), UnitTests.OneKind(top, "Wood"), UnitTests.Mixed(top / 8) })
                {
                    var idx = Index(items.Concat(Trophies(12, 7)));
                    int cap = ShownRules.Cap(top, mps);
                    var route = ShownRules.CabinetLookup(true, null);
                    string a = CabinetPlanTests.Digest(UnitPlanner.Plan(idx, runs, top, mps, cap, route));
                    string b = CabinetPlanTests.Digest(UnitPlanner.Plan(idx, runs, top, mps, cap, route, (Extras)null));
                    string c = CabinetPlanTests.Digest(UnitPlanner.Plan(idx, runs, top, mps, cap, route, ShownRules.ExtrasFor(true, false, 29, false, 90)));
                    string e = CabinetPlanTests.Digest(UnitPlanner.Plan(idx, runs, top, mps, cap, route, ShownRules.ExtrasFor(false, true, 29, true, 90)));
                    if (a != b || a != c || a != e) same = false;
                    fixtures++;
                }
        }
        Check(same, $"RULE extras off: with Trophies on gables and Lumber in rafters off (or Cabinets off) the plan equals the racks-r1 plan field for field ({fixtures} fixtures)");
        Check(ShownRules.ExtrasFor(true, true, 29, true, 90) is Extras x1 && x1.Mounts == 29 && x1.RafterSegments == 90 && ShownRules.ExtrasFor(true, true, 29, false, 90).RafterSegments == 0
            && ShownRules.ExtrasFor(true, false, 29, true, 90).Mounts == 0 && ShownRules.ExtrasFor(false, true, 29, true, 90) == null && ShownRules.ExtrasFor(true, false, 29, false, 90) == null,
            "RULE extras switches: Cabinets off -> none; each feature's switch zeroes its own count only; both off -> none");

        // Trophies on a warehouse: the 29 most plentiful trophy kinds take the 29 inside mounts in slot order; the rest stay in the shelf
        // group; every trophy kind is shown or counted; mounted kinds are in no cell.
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d);
            float lid = Lid(w, h);
            int mounts = GableMounts.For(s, w, h, d, lid).Count, segs = RafterPlan.Segments(s, w, h, d, lid).Count;
            var items = UnitTests.Mixed(top).Concat(Trophies(40, 3)).Concat(Woods()).ToList();
            var idx = Index(items);
            var ex = ShownRules.ExtrasFor(true, true, mounts, true, segs);
            var plan = UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, null), ex);
            var plain = UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, null));
            var tro = idx.Get("trophies");
            int expect = Math.Min(mounts, tro.Models.Count(m => m.HasModel));
            Check(plan.Mounts.Count == expect && plan.Mounts.Select(m => m.Slot).SequenceEqual(Enumerable.Range(0, expect)), $"RULE trophies {s}: {expect} mounts used (of {mounts}), slots 0.. in order (got {plan.Mounts.Count})");
            Check(plan.Mounts.Select(m => m.Key).SequenceEqual(tro.Models.Where(m => m.HasModel).Take(expect).Select(m => m.Key)), $"RULE trophies {s}: the most plentiful trophy kinds take the mounts, in the index's order (biggest lowest and centre)");
            var mounted = new HashSet<string>(plan.Mounts.Select(m => m.Key));
            Check(!plan.Bays.Any(b => b.Cells.Any(c => mounted.Contains(c.Key))), $"RULE trophies {s}: a mounted kind takes no cell");
            var troSec = plan.Section("trophies");
            Check(troSec != null && troSec.Kinds == tro.Models.Count && troSec.Shown + troSec.NotShown == troSec.Kinds && troSec.Shown >= plan.Mounts.Count, $"RULE trophies {s}: the trophies group counts every kind (shown {troSec?.Shown} + not shown {troSec?.NotShown} = {troSec?.Kinds}); mounted kinds are shown");
            Check(plan.NotShownKinds <= plain.NotShownKinds, $"RULE extras never worse {s}: not shown {plan.NotShownKinds} <= {plain.NotShownKinds} without extras");
            Check(plan.Sections.Sum(g => g.Shown) + plan.NotShownKinds == idx.Models && plan.Sections.Sum(g => g.Kinds) == idx.Models, $"RULE extras {s}: no count lost (shown + not shown = kinds)");
            // Wood: the wood section's kinds (the fixture's own wood plus Woods(): Wood +950, FineWood 120, RoundLog 30 units), most
            // plentiful first, take ceil(units / 100) segments each after one each, capped by the size's segments.
            var woodKinds = idx.Get("wood").Models.Where(m => m.HasModel).ToList();
            var per = RafterPlan.SegmentsFor(woodKinds.Select(m => m.Total).ToList(), segs);
            Check(plan.Rafters.Count == per.Sum() && plan.Rafters.Select(r => r.Slot).SequenceEqual(Enumerable.Range(0, per.Sum())), $"RULE rafters {s}: {per.Sum()} segments used (rule {string.Join(",", per)} of {segs}), slots in order");
            Check(woodKinds.Select((m, i) => plan.Rafters.Count(r => r.Key == m.Key) == per[i]).All(x => x), $"RULE rafters {s}: segments per kind by the rule ({string.Join(", ", woodKinds.Select((m, i) => m.Key + " " + per[i]))})");
            var inRafters = new HashSet<string>(plan.Rafters.Select(r => r.Key));
            Check(!plan.Bays.Any(b => b.Cells.Any(c => inRafters.Contains(c.Key))), $"RULE rafters {s}: a kind in the rafters takes no crib or shelf cell");
            // A wood kind past the segments stays in the crib: a size with fewer segments than wood kinds.
            var tiny = ShownRules.ExtrasFor(true, false, 0, true, 2);
            var p2 = UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, null), tiny);
            Check(p2.Rafters.Count == 2 && p2.Rafters.Select(r => r.Key).Distinct().SequenceEqual(woodKinds.Take(2).Select(m => m.Key)) && p2.Bays.Any(b => b.Cells.Any(c => c.Key == woodKinds[2].Key)),
                $"RULE rafters {s}: with 2 segments the two most plentiful wood kinds go up and the third ({woodKinds[2].Key}) keeps its cell (falls back to today's unit)");
            // wow-r2 pins (own mutants 1 and 11 survived round 1's tests): a trophy kind the game cannot draw never takes a mount (it
            // would be counted shown with nothing hanging), and the signature moves when a mount's KIND changes at the same slot.
            if (mounts > 0)
            {
                var noMesh = F("TrophyNoMesh", "Trophy", 9999, 20); noMesh.Tags.Add("nomesh");
                var idxN = Index(items.Concat(new[] { noMesh }));
                var planN = UnitPlanner.Plan(idxN, runs, top, 1, top, ShownRules.CabinetLookup(true, null), ex);
                Check(idxN.Get("trophies").Models.Any(m => m.Key == noMesh.Prefab || m.Prefab == "TrophyNoMesh") && !planN.Mounts.Any(m => m.Prefab == "TrophyNoMesh"), $"RULE trophies {s}: a trophy kind with no model takes no mount, however many are stored");
                var a = new List<ExtraShow> { new ExtraShow { Slot = 0, Key = "TrophyA", Variant = 0 } };
                var b = new List<ExtraShow> { new ExtraShow { Slot = 0, Key = "TrophyB", Variant = 0 } };
                Check(UnitPlanner.Signature(a, null) != UnitPlanner.Signature(b, null), $"RULE extras {s}: the signature moves when a mount shows another kind in the same slot (the group is redrawn)");
            }
            Check(plan.ExtrasSignature != plain.ExtrasSignature && UnitPlanner.Signature(plan.Mounts, plan.Rafters) == plan.ExtrasSignature, $"extras {s}: the extras signature moves when extras appear");
        }

        // Never worse, probe: trophy-heavy and wood-heavy shapes in every size, section route and lists route, mps 1 and 3.
        int cases = 0, worse = 0, lost = 0; string first = null;
        var map = CabinetMap.Build(new[] { new KeyValuePair<string, string>("Timber Crib", "Wood"), new KeyValuePair<string, string>("Ore Bin", "CopperOre"), new KeyValuePair<string, string>("Mead Rack", "MeadHealthMinor") }, CabinetFamilies.Preference);
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d);
            float lid = Lid(w, h);
            int mounts = GableMounts.For(s, w, h, d, lid).Count, segs = RafterPlan.Segments(s, w, h, d, lid).Count;
            foreach (int trophies in new[] { 0, 3, 30, 60 })
                foreach (int woods in new[] { 0, 1, 4, 12 })
                    foreach (int mps in new[] { 1, 3 })
                    {
                        var rng = new Random(cases);
                        var items = new List<ItemFacts>();
                        for (int i = 0; i < trophies; i++) items.Add(F("Trophy" + i.ToString("D3"), "Trophy", 1 + rng.Next(20), 20));
                        for (int i = 0; i < woods; i++) for (int k = 0; k < 1 + rng.Next(6); k++) items.Add(F(i == 0 ? "Wood" : "Wood" + i, "Material", 50, 50));
                        int mats = Math.Max(0, top - items.Count);
                        for (int i = 0; i < mats; i++) items.Add(F("Mat" + i.ToString("D4"), "Material", 1 + rng.Next(50), 50));
                        var table = SectionTable.Default();
                        var idx = new DisplayIndex(table); idx.Rebuild(items);
                        int cap = ShownRules.Cap(top, mps);
                        foreach (var cm in new[] { (CabinetMap)null, map })
                        {
                            cases++;
                            var route = ShownRules.CabinetLookup(true, cm);
                            var ex = ShownRules.ExtrasFor(true, true, mounts, true, segs);
                            var p = UnitPlanner.Plan(idx, runs, top, mps, cap, route, ex);
                            var p0 = UnitPlanner.Plan(idx, runs, top, mps, cap, route);
                            if (p.NotShownKinds > p0.NotShownKinds) { worse++; first ??= $"{s} {trophies} trophies {woods} woods mps{mps}: {p0.NotShownKinds}->{p.NotShownKinds}"; }
                            if (p.Sections.Sum(g => g.Shown) + p.NotShownKinds != idx.Models || p.Sections.Sum(g => g.Kinds) != idx.Models) lost++;
                        }
                    }
        }
        // The guard compares like with like: the plan with cabinets and extras is set against the PLAIN plan with the SAME extras, so the
        // guarded result is never worse than the plain plan with extras, and when it picks the plain plan that plan carries the mounts.
        // Shapes: crowded sheds with trophies, bars and ore (the yardsticks differ), and the racks-r1 Mixed shed with weapons under the
        // lists route (where the guard is known to choose the plain plan).
        {
            var runs = ShelfLayout.Runs(Size.Shed, 4, 3, 4);
            int tried = 0, guardWorse = 0, decided = 0, triggered = 0, lostMounts = 0; string firstG = null;
            var lists = CabinetMap.Build(new[] { new KeyValuePair<string, string>("Metal Rack (tall)", "Bronze,Iron"), new KeyValuePair<string, string>("Ore Bin", "CopperOre"), new KeyValuePair<string, string>("Timber Crib", "Wood"), new KeyValuePair<string, string>("Mead Rack", "MeadHealthMinor"), new KeyValuePair<string, string>("Weapon Rack A", "") }, CabinetFamilies.Preference);
            for (int seed = 0; seed < 220; seed++)
            {
                var rng = new Random(1000 + seed);
                List<ItemFacts> items;
                CabinetMap cm = null;
                if (seed >= 200)
                {
                    items = UnitTests.Mixed(240);
                    items.Add(F("AtgeirBronze", "TwoHandedWeapon")); items.Add(F("BowFineWood", "Bow")); items.Add(F("ShieldWood", "Shield")); items.Add(F("Hammer", "Tool"));
                    for (int i = 0; i < seed - 200; i++) items.Add(F("Trophy" + i, "Trophy", 5, 20));
                    cm = lists;
                }
                else
                {
                    items = new List<ItemFacts>();
                    for (int i = 0; i < 1 + rng.Next(3); i++) items.Add(F("Trophy" + i, "Trophy", 5, 20));
                    for (int i = 0; i < 1 + rng.Next(8); i++) for (int k = 0; k < 1 + rng.Next(5); k++) items.Add(F("Bar" + i, "Material", 50, 50, "bar"));
                    for (int i = 0; i < rng.Next(5); i++) for (int k = 0; k < 1 + rng.Next(5); k++) items.Add(F("Ore" + i, "Material", 50, 50, "ore"));
                    int mats = Math.Max(0, 240 - items.Count);
                    for (int i = 0; i < mats; i++) items.Add(F("Mat" + i.ToString("D4"), "Material", 1 + rng.Next(50), 50));
                }
                var idx = Index(items);
                var route = ShownRules.CabinetLookup(true, cm);
                var ex = ShownRules.ExtrasFor(true, true, 2, false, 0);
                var guarded = UnitPlanner.Plan(idx, runs, 240, 1, 240, route, ex);
                var plainEx = UnitPlanner.Plan(idx, runs, 240, 1, 240, null, ex);
                var plainNo = UnitPlanner.Plan(idx, runs, 240, 1, 240, null);
                var withEx = UnitPlanner.Plan(idx, runs, 240, 1, 240, route, ex, keepCabinets: true);
                tried++;
                if (guarded.NotShownKinds > plainEx.NotShownKinds) { guardWorse++; firstG ??= $"seed {seed}: guarded {guarded.NotShownKinds} > plain with extras {plainEx.NotShownKinds} (plain without {plainNo.NotShownKinds})"; }
                if (plainEx.NotShownKinds != plainNo.NotShownKinds) decided++;
                if (withEx.NotShownKinds > plainEx.NotShownKinds) triggered++;
                if (guarded.Mounts.Count != plainEx.Mounts.Count) { lostMounts++; firstG ??= $"seed {seed}: guarded plan has {guarded.Mounts.Count} mounts, {plainEx.Mounts.Count} expected"; }
            }
            Check(guardWorse == 0, $"RULE extras guard: the guarded plan is never worse than the plain plan WITH the same extras ({tried} sheds; {decided} where the yardsticks differ; worse {guardWorse}{(firstG == null ? "" : ", first " + firstG)})");
            Check(lostMounts == 0, $"RULE extras guard: when the guard picks the plain plan it is the plain plan WITH the mounts (mounts kept in every case; lost {lostMounts})");
            Check(decided > 0 && triggered > 0, $"extras guard: the probe holds cases where the yardsticks differ ({decided} of {tried}) and where the guard fires ({triggered})");
        }
        Check(worse == 0, $"RULE extras never worse ({cases} trophy/wood-heavy cases, 3 sizes, both routes): never more kinds not shown than without the gables and rafters (worse {worse}{(first == null ? "" : ", first " + first)})");
        Check(lost == 0, $"RULE extras never worse: no count lost in any case ({lost})");
        System.Console.WriteLine($"  extras never worse: {cases} cases, worse {worse}");
    }

    static IEnumerable<ItemFacts> Trophies(int kinds, int seed)
    {
        var rng = new Random(seed);
        for (int i = 0; i < kinds; i++) { int n = 1 + rng.Next(30); yield return F("Trophy" + i.ToString("D3"), "Trophy", n, 20); }
    }
    // Wood 950 units (in 19 stacks of 50), FineWood 120 (3 stacks), RoundLog 30 (1 stack).
    static IEnumerable<ItemFacts> Woods()
    {
        for (int i = 0; i < 19; i++) yield return F("Wood", "Material", 50, 50);
        for (int i = 0; i < 3; i++) yield return F("FineWood", "Material", 40, 50);
        yield return F("RoundLog", "Material", 30, 50);
    }
}
