// CABINETS OF ONE RUN, as pure logic (no Unity; tests/R20Tests.cs).
// THE RULE WAS: every placed unit drew its own furniture and nothing else. A crate rack, a cloth rack or a bar rack has no back; lids stood at 1.86, 1.79,
// 0.90 m as each type had it; a shelf without goods drew nothing. Side by side they had bare wall behind and between them and no common top.
// THE RULE NOW: the part of a run from its first to its last place in use is divided into CABINETS (Of), and each gets one CARCASS (Parts) round the units in
// it: two closed ends, a back wherever the unit there has none, one top board, all of the run's own depth and up to the run's own top line (the highest row in use
// on that run, the same for all its cabinets). Free places are closed cupboards (a rack just emptied is an open bay till the next sort): a door a metre, each with a dark line at its edge and a handle beside
// it (bare boards read as a blank wall). The gap between a unit's lid and its section's top is closed too, and so is the strip of the board's thickness between two rows.
// FEW BOARDS: what is one plane is one board (Join): backs and doors over all rows that need one, two metres wide at most (BoardWide says why).
// FRONTS are drawn from the game's beam (Front), one solid piece: its floor part has a slit between two planks in its upper half, where the wall showed through a door, and
// its lower half lies a centimetre back. The building material moves the drawn surface by up to three centimetres (_RippleDistance 0.03, as the game's files have it), over a
// line that stands out four millimetres: so the presenter draws a front with that distance at 0 (ShelfPresenter.Still), as the game does with a piece about to be built.
// A cabinet holds one family (UnitFamilies) and is 1, 2, 3 or 4 metres wide; wider only where one unit is (a six metre wall for one long weapon), or where a crowded
// building's units interlock. It is read from the plan each time, never stored: no unit is moved by it.
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageStructures.Logic
{
    public sealed class Cabinet
    {
        public int Run, Col, Wide, Rows;      // Rows: up to the run's top line
        public string Family;                 // null: plain shelves
        public bool First, Last;              // of its run's part in use (under a lean-to: of units that stand side by side)
        public int EndRows;                   // how high the board at its start stands: a lower cabinet beside a higher one shares the higher one's end
        public readonly List<PlacedUnit> Units = new List<PlacedUnit>();   // that stand in it (plain shelves too)
        public string Key => Run + ":" + Col;
        public int Signature
        {
            get { unchecked { int h = ((((Wide * 31 + Rows) * 31 + EndRows) * 31 + (First ? 1 : 0)) * 31 + (Last ? 1 : 0)) * 31 + Run; foreach (var u in Units) h = ((h * 31 + SectionPlan.StableHash(u.SpecId)) * 31 + SectionPlan.StableHash(u.PlaceKey)) * 31 + (u.Cells.Count > 0 ? 1 : 0); return h; } }
        }
    }

    public static class CabinetRuns
    {
        public const int MaxWide = 4;
        public const float CornerT = 0.09f, CornerUp = 0.02f, RoofOver = 0.25f;
        public const string Front = "wood_beam";
        public static bool IsFront(PartBox p) => p.Name == Front && p.Fit == Fit.Panel;
        public const float EndT = 0.03f, Proud = 0.01f, BackT = 0.02f, BackIn = 0.005f, DoorT = 0.025f, DoorIn = 0.02f, SideT = 0.02f, GapMin = 0.07f, Skin = 0.005f,
            LineW = 0.015f, LineT = 0.008f, Sunk = 0.012f, HandleW = 0.025f, HandleH = 0.16f, HandleT = 0.03f, HandleIn = 0.07f, HandleY = 1.1f;   // a door's line and handle, let Sunk into it; the handle about 1.1 m up, or as near as its door allows
        // Metres one board is drawn over. The game's floor part has a slit of a hundredth of its width between two of its planks: two metres, two centimetres. Upward
        // it has none, so boards are joined over any number of rows.
        public const int BoardWide = 2;   // Skin: an outer end stands a hair outside a unit's own cheek, so the two never flicker in one plane

        public static List<Cabinet> Of(SectionPlan plan)
        {
            var L = new List<Cabinet>(); if (plan?.Grid == null) return L;
            var g = plan.Grid;
            foreach (var run in plan.Units.GroupBy(u => u.Run).OrderBy(x => x.Key))
            {
                var used = run.Where(u => u.Cells.Count > 0).ToList(); if (used.Count == 0) continue;
                int c0 = used.Min(u => u.Col), c1 = used.Max(u => u.Col + u.Wide), rows = used.Max(u => u.Strip ? g.Rows(run.Key) : u.Row + u.Tall);
                // The columns no unit's edge divides stay together.
                var cut = new bool[g.Cols(run.Key) + 1]; for (int c = c0; c <= c1; c++) cut[c] = true;
                foreach (var u in used) for (int c = u.Col + 1; c < u.Col + u.Wide; c++) cut[c] = false;
                if (g.Runs[run.Key].Outside) { Outside(L, run.Key, run.ToList(), used, cut, g, c0, c1); continue; }
                Cabinet cab = null;
                for (int c = c0; c < c1; )
                {
                    int e = c + 1; while (!cut[e]) e++;
                    int a = c, b = e;
                    string fam = used.Where(u => !u.Strip && u.Col < b && u.Col + u.Wide > a).GroupBy(u => UnitFamilies.Of(u.SpecId)).Where(f => f.Key != null)
                        .OrderByDescending(f => f.Sum(u => u.Wide * u.Tall)).ThenBy(f => f.Key, StringComparer.Ordinal).Select(f => f.Key).FirstOrDefault();
                    if (cab == null || cab.Family != fam || cab.Wide + (e - c) > MaxWide) L.Add(cab = new Cabinet { Run = run.Key, Col = c, Rows = rows, EndRows = rows, Family = fam, First = c == c0 });
                    cab.Wide += e - c; c = e;
                }
                cab.Last = true;
                foreach (var k in L.Where(k => k.Run == run.Key)) k.Units.AddRange(run.Where(u => u.Col >= k.Col && u.Col + u.Wide <= k.Col + k.Wide).OrderBy(u => u.Row).ThenBy(u => u.Col));
            }
            return L;
        }

        // UNDER A LEAN-TO there is a cabinet only where goods stand: a metre without any is open wall, not a row of closed doors, and each cabinet is as high as its own units. The columns of
        // one cabinet are all as high; where the next is lower the board between them is the higher one's end.
        static void Outside(List<Cabinet> L, int run, List<PlacedUnit> all, List<PlacedUnit> used, bool[] cut, SectionGrid g, int c0, int c1)
        {
            var high = new int[c1]; foreach (var u in used) for (int c = u.Col; c < u.Col + u.Wide; c++) high[c] = Math.Max(high[c], u.Strip ? g.Rows(run) : u.Row + u.Tall);
            Cabinet cab = null, prev = null;
            for (int c = c0; c < c1; )
            {
                int e = c + 1; while (!cut[e]) e++;
                int a = c, b = e, rows = Enumerable.Range(a, b - a).Max(k => high[k]); c = e;
                if (rows == 0) { if (cab != null) cab.Last = true; cab = prev = null; continue; }
                string fam = used.Where(u => !u.Strip && u.Col < b && u.Col + u.Wide > a).GroupBy(u => UnitFamilies.Of(u.SpecId)).Where(f => f.Key != null).OrderByDescending(f => f.Sum(u => u.Wide * u.Tall)).ThenBy(f => f.Key, StringComparer.Ordinal).Select(f => f.Key).FirstOrDefault();
                if (cab == null || cab.Family != fam || cab.Rows != rows || cab.Wide + (b - a) > MaxWide) { prev = cab; L.Add(cab = new Cabinet { Run = run, Col = a, Rows = rows, EndRows = Math.Max(rows, prev?.Rows ?? 0), Family = fam, First = prev == null }); }
                cab.Wide += b - a;
            }
            if (cab != null) cab.Last = true;
            foreach (var k in L.Where(k => k.Run == run)) k.Units.AddRange(used.Where(u => u.Col >= k.Col && u.Col + u.Wide <= k.Col + k.Wide).OrderBy(u => u.Row).ThenBy(u => u.Col));
        }

        // The lean-to's roof over what stands there: `whole` = the strip along the whole side (ShelfLayout.OutsideParts), cut to the part in use and RoofOver at each end. Null = nothing there.
        public static PartBox? Roof(PartBox whole, SectionPlan plan, int side)
        {
            float z0 = float.MaxValue, z1 = float.MinValue;
            foreach (var u in plan.Units) { var r = plan.Grid.Runs[u.Run]; if (u.Cells.Count == 0 || !r.Outside || (r.FaceX < 0 ? -1 : 1) != side) continue; z1 = Math.Max(z1, r.Z1 - u.Col * SectionGrid.SectionW); z0 = Math.Min(z0, r.Z1 - (u.Col + u.Wide) * SectionGrid.SectionW); }
            if (z1 < z0) return null;
            z0 = Math.Max(z0 - RoofOver, whole.Cz - whole.Sx / 2f); z1 = Math.Min(z1 + RoofOver, whole.Cz + whole.Sx / 2f);
            whole.Cz = (z0 + z1) / 2f; whole.Sx = z1 - z0; return whole;
        }

        // The carcass: vanilla boards (Layout.FallbackRoof) in footprint space, beside what the units draw themselves.
        public static List<PartBox> Parts(Cabinet cab, SectionGrid g, Style st)
        {
            var L = new List<PartBox>(); var r = g.Runs[cab.Run]; float W = SectionGrid.SectionW, H = SectionGrid.SectionH, dep = r.Depth, y0 = r.BaseY, top = y0 + cab.Rows * H;
            float sign = r.AlongZ ? r.FaceX : r.FaceZ, back = r.AlongZ ? (r.FaceX > 0 ? r.X0 : r.X1) : (r.FaceZ > 0 ? r.Z0 : r.Z1);
            float At(float col) => r.AlongZ ? r.Z1 - col * W : r.X0 + col * W;   // along the run, columns as the bays are counted
            void P(float colA, float colB, float from, float thick, float yA, float yB, string name = Layout.FallbackRoof)   // `from` = how far its back face is from the rack's back
            {
                float a = (At(colA) + At(colB)) / 2f, sa = Math.Abs(At(colB) - At(colA)), c = back + sign * (from + thick / 2f);
                L.Add(r.AlongZ ? new PartBox { Name = name, Fit = Fit.Panel, Cx = c, Cy = (yA + yB) / 2f, Cz = a, Sx = thick, Sy = yB - yA, Sz = sa }
                               : new PartBox { Name = name, Fit = Fit.Panel, Cx = a, Cy = (yA + yB) / 2f, Cz = c, Sx = sa, Sy = yB - yA, Sz = thick });
            }
            // Ends: one board between two cabinets, on the line they share; at the ends of the part in use a hair outside it.
            float t = EndT / 2f;
            P(cab.First ? cab.Col - Skin : cab.Col - t, cab.First ? cab.Col + EndT - Skin : cab.Col + t, 0f, dep + Proud, y0, y0 + Math.Max(cab.Rows, cab.EndRows) * H);
            if (cab.Last) P(cab.Col + cab.Wide - EndT + Skin, cab.Col + cab.Wide + Skin, 0f, dep + Proud, y0, top);
            // Under a lean-to a free end is seen from the side: a corner post stands before the board's bare edge.
            void Corner(float a0, float a1) { P(a0, a1, dep + Proud - CornerT, CornerT, y0, top + CornerUp, st.Post); var q = L[L.Count - 1]; q.Fit = Fit.Post; L[L.Count - 1] = q; }
            if (r.Outside && cab.First) Corner(cab.Col - Skin - CornerT, cab.Col - Skin);
            if (r.Outside && cab.Last) Corner(cab.Col + cab.Wide + Skin, cab.Col + cab.Wide + Skin + CornerT);
            // What each place needs: 1 a back, 2 a door.
            // Under a lean-to only units with goods are in a cabinet (Outside): a place without any has neither, one sees the wall there, as under a table.
            // Inside, A FRONT ONLY ON A FREE PLACE, never on a rack whose goods were taken out (until the next sort it stands empty: an open bay with a back), nor over such a bay: its doors hung at
            // waist height over the bare stone. An emptied rack that lies over two cabinets is in neither (Of cuts only where goods stand): its places, covered by no unit here, are open bays too.
            var need = new int[cab.Wide, cab.Rows]; var owns = new List<PartBox>[cab.Wide, cab.Rows]; var covered = new bool[cab.Wide, cab.Rows]; var lids = new List<(int col, float lid, float roof)>();
            foreach (var u in cab.Units)
            {
                if (u.Strip) continue;
                for (int c = 0; c < u.Wide; c++)
                {
                    List<PartBox> own = null; Rack ur = null; int cc = u.Col - cab.Col + c;
                    if (u.Cells.Count > 0) { ur = u.UnitRun(g); own = UnitTypes.BayParts(UnitTypes.Get(SectionCatalogue.Get(u.SpecId).Draw), ur, c, st); }
                    for (int row = u.Row; row < Math.Min(cab.Rows, u.Row + u.Tall); row++) { owns[cc, row] = own; covered[cc, row] = true; need[cc, row] = own == null ? (u.SpecId == SectionCatalogue.Generic ? 2 : 1) : Backed(own, r, back, sign, At(u.Col + c + 0.5f), y0 + row * H) ? 0 : 1; }
                    if (own == null) continue;
                    float lid = ShelfLayout.LevelY(ur, ur.Levels - 1) + ur.SlotH, roof = Math.Min(top, y0 + (u.Row + u.Tall) * H) - ShelfLayout.BoardT;
                    if (roof + ShelfLayout.BoardT - lid > GapMin && !own.Any(p => p.Cy + p.Sy / 2f > lid + 0.02f)) lids.Add((cc, lid, roof));
                }
            }
            if (!r.Outside) for (int c = 0; c < cab.Wide; c++)
            {
                bool open = false;
                for (int row = 0; row < cab.Rows; row++) { if (!covered[c, row]) need[c, row] = 1; if (need[c, row] == 1 && owns[c, row] == null) open = true; else if (need[c, row] == 2 && open) need[c, row] = 1; }
            }
            for (int i = 0; i < lids.Count; ) { int e = i + 1; while (e < lids.Count && e - i < BoardWide && lids[e].col == lids[e - 1].col + 1 && lids[e].lid == lids[i].lid && lids[e].roof == lids[i].roof) e++; P(cab.Col + lids[i].col, cab.Col + lids[e - 1].col + 1, dep - DoorIn - DoorT, DoorT, lids[i].lid, lids[i].roof, Front); i = e; }
            // A back or a door over another row starts where a shelf has its board, the last one ends under the top board.
            float Low(int row) => y0 + row * H - (row > 0 ? ShelfLayout.BoardT : 0f); float High(int row) => y0 + (row + 1) * H - ShelfLayout.BoardT;
            foreach (var (c, e, r0, r1) in Join(need, 1, BoardWide)) P(cab.Col + c, cab.Col + e, BackIn, BackT, Low(r0), High(r1));
            foreach (var (c, e, r0, r1) in Join(need, 2, BoardWide))
            {
                float lo = Low(r0), hi = High(r1), y = Math.Max(lo + 0.2f, Math.Min(hi - 0.2f, y0 + HandleY));
                P(cab.Col + c, cab.Col + e, dep - DoorIn - DoorT, DoorT, lo, hi, Front);
                for (int k = c; k < e; k++)
                {
                    float line = cab.Col + k + (k == 0 ? 0.04f : need[k - 1, r0] == 2 ? 0f : 0.01f), hand = line + HandleIn;
                    P(line - LineW / 2f, line + LineW / 2f, dep - DoorIn - Sunk, Sunk + LineT, lo, hi, RingBed.Felt); P(hand - HandleW / 2f, hand + HandleW / 2f, dep - DoorIn - Sunk, Sunk + HandleT, y - HandleH / 2f, y + HandleH / 2f, RingBed.Felt);
                }
            }
            // A closed cupboard beside, over or under an open place is closed on that side too: past its door's edge one looked in, at the bare wall.
            for (int c = 1; c < cab.Wide; c++) for (int row = 0; row < cab.Rows; )
            {
                bool Side(int k) => k < cab.Rows && (need[c, k] == 2) != (need[c - 1, k] == 2);
                if (!Side(row)) { row++; continue; }
                int k1 = row; bool right = need[c, row] == 2; while (Side(k1 + 1) && need[c, k1 + 1] == 2 == right) k1++;
                float s0 = cab.Col + c + (right ? 0f : -SideT); P(s0, s0 + SideT, 0f, dep - DoorIn - DoorT, Low(row), High(k1)); row = k1 + 1;
            }
            for (int row = 1; row < cab.Rows; row++)
            {
                bool Shelf(int c) => (owns[c, row] ?? owns[c, row - 1] ?? none).Any(q => q.Sy < 0.1f && (r.AlongZ ? q.Sx : q.Sz) > 0.7f * dep && Math.Abs(q.Cy - (y0 + row * H)) < 0.1f && Math.Abs(At(cab.Col + c + 0.5f) - (r.AlongZ ? q.Cz : q.Cx)) < (r.AlongZ ? q.Sz : q.Sx) / 2f);
                bool Flat(int c) => (need[c, row] == 2) != (need[c, row - 1] == 2) && !Shelf(c);
                for (int c = 0; c < cab.Wide; ) { if (!Flat(c)) { c++; continue; } int e = c + 1; while (e < cab.Wide && e < c + BoardWide && Flat(e)) e++; P(cab.Col + c, cab.Col + e, 0f, dep - DoorIn - DoorT, y0 + row * H - ShelfLayout.BoardT, y0 + row * H - ShelfLayout.BoardT + SideT); c = e; }
            }
            // The strip between two rows that neither the unit over it nor the one under it closes (a trophy board over a cloth rack).
            for (int row = 1; row < cab.Rows; row++)
            {
                float y = y0 + row * H - ShelfLayout.BoardT / 2f;
                bool Open(int c)
                {
                    if (r.Outside && (owns[c, row] == null || owns[c, row - 1] == null)) return false;
                    foreach (float da in new[] { 0.1f, 0.5f, 0.9f })
                    {
                        float a = At(cab.Col + c + da); bool shut = false;
                        foreach (var q in L.Concat(owns[c, row] ?? none).Concat(owns[c, row - 1] ?? none)) if (Math.Abs(a - (r.AlongZ ? q.Cz : q.Cx)) <= (r.AlongZ ? q.Sz : q.Sx) / 2f && Math.Abs(y - q.Cy) <= q.Sy / 2f && q.Fit == Fit.Panel) { shut = true; break; }
                        if (!shut) return true;
                    }
                    return false;
                }
                for (int c = 0; c < cab.Wide; ) { if (!Open(c)) { c++; continue; } int e = c + 1; while (e < cab.Wide && e < c + BoardWide && Open(e)) e++; P(cab.Col + c, cab.Col + e, BackIn, BackT, y - ShelfLayout.BoardT / 2f, y + ShelfLayout.BoardT / 2f); c = e; }
            }
            // One top line; a plain board in use up there is the top of its own metre.
            for (int c = 0; c < cab.Wide; )
            {
                bool own(int k) => cab.Units.Any(u => u.Strip && u.Cells.Count > 0 && u.Col == cab.Col + k);
                if (own(c)) { c++; continue; }
                int e = c + 1; while (e < cab.Wide && e < c + BoardWide && !own(e)) e++;
                P(cab.Col + c, cab.Col + e, 0f, dep, top - ShelfLayout.BoardT, top); c = e;
            }
            return L;
        }
        static readonly List<PartBox> none = new List<PartBox>();

        // The places that need `what`, as few rectangles (columns c to e, rows r0 to r1): from each lowest free place up as far as it goes, then along as far as every row does, `most` at most.
        public static List<(int c, int e, int r0, int r1)> Join(int[,] need, int what, int most)
        {
            int cols = need.GetLength(0), rows = need.GetLength(1); var done = new bool[cols, rows]; var L = new List<(int, int, int, int)>();
            bool Is(int c, int row) => c < cols && row < rows && need[c, row] == what && !done[c, row];
            for (int row = 0; row < rows; row++) for (int c = 0; c < cols; c++)
            {
                if (!Is(c, row)) continue;
                int r1 = row, e = c + 1; while (Is(c, r1 + 1)) r1++;
                while (e - c < most && Enumerable.Range(row, r1 - row + 1).All(k => Is(e, k)) && !Is(e, r1 + 1)) e++;
                for (int x = c; x < e; x++) for (int k = row; k <= r1; k++) done[x, k] = true;
                L.Add((c, e, row, r1));
            }
            return L;
        }

        // Whether a unit's own boards close the wall behind one metre of one row: asked at fifteen points of it.
        static bool Backed(List<PartBox> own, Rack r, float back, float sign, float along, float y)
        {
            foreach (float dy in new[] { 0.08f, 0.3f, 0.5f, 0.7f, 0.92f }) foreach (float da in new[] { -0.4f, 0f, 0.4f })
            {
                bool hit = false;
                foreach (var p in own)
                {
                    float pa = r.AlongZ ? p.Cz : p.Cx, sa = r.AlongZ ? p.Sz : p.Sx, pc = r.AlongZ ? p.Cx : p.Cz, sc = r.AlongZ ? p.Sx : p.Sz;
                    if (p.Fit == Fit.Panel && sc <= 0.08f && (pc - back) * sign <= 0.1f && Math.Abs(along + da - pa) <= sa / 2f && Math.Abs(y + dy - p.Cy) <= p.Sy / 2f) { hit = true; break; }
                }
                if (!hit) return false;
            }
            return true;
        }

        // The cabinets to draw again between two plans, and the keys that are gone.
        public static (List<Cabinet> draw, List<string> clear) Changed(Dictionary<string, int> drawn, List<Cabinet> now)
        {
            var keys = new HashSet<string>(now.Select(c => c.Key), StringComparer.Ordinal);
            return (now.Where(c => !drawn.TryGetValue(c.Key, out int s) || s != c.Signature).ToList(), drawn.Keys.Where(k => !keys.Contains(k)).ToList());
        }
    }

    // ONE CABINET A FAMILY: how the units of one family are put into as few and as narrow cabinets as hold them. A cabinet is up to MaxWide metres wide and as high as
    // the rack; what is left free in the last one is cut off (sizes 1, 2, 3 and 4). Two-row units stand on the floor row first, so the lines run through.
    public static class CabinetFit
    {
        public struct Item { public UnitSpec Spec; public int Ordinal; public string Group; }
        public struct At { public int Item, Col, Row; }
        public sealed class Box { public int Wide; public readonly List<At> Held = new List<At>(); }

        // The cabinets for `items` on rack `r` of `rows` rows; null when one of them cannot stand there at all.
        public static List<Box> Into(IReadOnlyList<Item> items, Rack r, int rows)
        {
            var order = Enumerable.Range(0, items.Count).OrderByDescending(i => items[i].Spec.Wide).ThenByDescending(i => items[i].Spec.FloorOnly).ThenByDescending(i => items[i].Spec.Tall).ThenBy(i => items[i].Spec.Id, StringComparer.Ordinal).ThenBy(i => items[i].Ordinal).ToList();
            var L = new List<(Box b, bool[,] t)>();
            foreach (int i in order)
            {
                var s = items[i].Spec; bool done = false;
                foreach (var (b, t) in L) if (Put(b, t, i, s, r, rows, b.Wide)) { done = true; break; }
                if (done) continue;
                var n = new Box { Wide = Math.Max(CabinetRuns.MaxWide, s.Wide) }; var nt = new bool[n.Wide, rows];
                if (!Put(n, nt, i, s, r, rows, n.Wide)) return null;
                L.Add((n, nt));
            }
            // Each cut to the narrowest that still holds its own.
            foreach (var (b, _) in L)
                for (int w = b.Held.Max(h => items[h.Item].Spec.Wide); w < b.Wide; w++)
                {
                    var n = new Box { Wide = w }; var t = new bool[w, rows];
                    if (!b.Held.Select(h => h.Item).ToList().All(i => Put(n, t, i, items[i].Spec, r, rows, w))) continue;
                    b.Wide = w; b.Held.Clear(); b.Held.AddRange(n.Held); break;
                }
            return L.Select(x => x.b).ToList();
        }
        static bool Put(Box b, bool[,] t, int item, UnitSpec s, Rack r, int rows, int wide)
        {
            for (int c = 0; c + s.Wide <= wide; c++) for (int row = 0; row + s.Tall <= rows && s.MayStandOn(r, row); row++)
            {
                bool free = true;
                for (int x = c; x < c + s.Wide && free; x++) for (int y = row; y < row + s.Tall; y++) if (t[x, y]) { free = false; break; }
                if (!free) continue;
                for (int x = c; x < c + s.Wide; x++) for (int y = row; y < row + s.Tall; y++) t[x, y] = true;
                b.Held.Add(new At { Item = item, Col = c, Row = row }); return true;
            }
            return false;
        }
    }
}
