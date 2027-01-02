// Section units, step 3: the PACKER. From what is stored (kinds with their cabinet route, as the bay planner groups them) and the
// section grid to a SectionPlan: how many units of each spec the goods need, where each stands, and what every cell shows.
//
// The rules:
// - GROUPS: kinds are grouped by the catalogue spec their cabinet id maps to (SectionCatalogue.SpecFor over the id the existing
//   routes give: another mod's accept lists or our sections, the combined containers first); a kind with no cabinet, and every kind
//   whose cabinet has no spec, is a GENERIC kind. Kinds within a group stand in prefab-name order (the same contents in any order
//   give the same plan).
// - NEED: a group needs units for its kinds (one cell each) and its stacks (StacksPerCell x Density stacks a cell): units =
//   ceil(max(kinds, ceil(stacks / (StacksPerCell x density))) / cells per unit). Density climbs the Ladder until the units of every
//   group fit the grid together; at the top rung what still does not fit is counted (NotShown), never dropped.
// - ALLOCATE (counts, before geometry): every group ONE unit first in placement order, then rounds of one more each up to its need
//   while the grid's area lasts, so no family is left without a place while room lasts and a crowded building shares fairly.
// - PLACE: family by family (UnitFamilies, PlaceFamilies), each unit beside its own kind. Where that leaves a unit out, the older order is tried:
//   floor-only specs first (largest area first, then by id), then the tallest, then the rest by id; each unit takes the first
//   free rectangle in grid order (run, column from the door end, row from the floor) where its WHOLE rectangle is free and a floor
//   unit is on the floor row; an outside-preferring spec (crib, bin) tries the lean-to runs first. Everything left is generic shelves,
//   one per free section, and a generic board on every usable top strip.
// - STABLE: with a previous plan, every unit of it whose spec still needs that ordinal keeps its place (its rectangle is still legal:
//   the grid is the same building); surplus units are removed (highest ordinal first) and only missing ones are added in the free
//   room. So a change that adds or removes k units moves at most k non-generic units and no kept unit moves (tested bound), but for one case: a family that
//   stood whole and finds no room beside itself is moved whole, alone or with one other, so that it still stands in ONE place (Torn, below). When a
//   missing unit finds no free rectangle, the plan is packed afresh (Fresh = true), which may move units; this is said in the dev line.
// - CELLS: a group's kinds take its units' cells in unit order (lowest ordinal first), the most plentiful kinds first when there are
//   more kinds than cells, each at least one cell, then the rest by stacks (as the bay planner shares cells); the models per cell as
//   UnitTypes.Models, never under MinModels. Generic kinds take the generic cells in grid order. The cap bounds the models drawn.
// Pure, no Unity; tests/R11Tests.cs.
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageStructures.Logic
{
    // One kind as the packer sees it: the index's model entry reduced to what placement needs.
    public sealed class PackKind
    {
        public bool Worn;   // a thing drawn at worn size or not at all (a crate with its picture where no unit holds it)
        public string Type;   // the game's item type (null: not known), for the order on the plain shelves (GoodsSort)
        public string Key, Prefab, SectionId, Cabinet;   // Cabinet: the id the routes gave (may carry "+alt"), null = none
        public int Variant, Stacks; public float Fullness; public long Units;   // Units: the things in those stacks (0 = not known)
        public bool HasModel = true;
    }

    // How a packing uses the racks in the middle of the room: like any other, only for what the walls and lean-tos leave over, or not at all.
    public enum MiddleUse { Any, Last, None }

    public static class SectionPacker
    {
        public static readonly int[] Ladder = { 1, 2, 3, 4, 6, 8, 12, 16 };
        public const string GenericGroup = "generic";

        sealed class Group { public string Id, SpecId; public UnitSpec Spec; public List<PackKind> Kinds = new List<PackKind>(); public int Stacks, UnitsNeeded, Allocated, Density; public List<PlacedUnit> Units = new List<PlacedUnit>(); }

        public static SectionPlan Pack(SectionGrid grid, List<PackKind> kinds, int modelsPerSlot, int cap, SectionPlan previous = null) => Pack(grid, kinds, modelsPerSlot, cap, previous, MiddleUse.Any, 1);

        // THE MIDDLE RACKS ONLY WHEN NEEDED. The walls and the lean-tos are planned first, as if there were no middle racks: when every family's units find room
        // there, at the usual density or with a place standing for up to WallDensity times as many stacks, the middle of the room stays empty floor. Only what
        // finds no room there goes to the middle racks. The units that stand are kept where that leaves the middle empty; else the walls are packed anew; else
        // the units that stand are kept and the rest goes to the middle. A building whose middle is in use is cleared only when the walls would hold one unit
        // more of every family that stands there, and CloseSpare sections beside, so a stock at the edge does not swing to and fro; and when a kept plan uses
        // clearly more of the middle than a new one would, it is packed anew.
        public const int WallDensity = 2, CloseSpare = 4, MiddleOver = 6;
        public static bool InMiddle(SectionGrid g, int run) => g.Runs[run].Name != null && g.Runs[run].Name.StartsWith("island", StringComparison.Ordinal);
        public static SectionPlan PackWallsFirst(SectionGrid grid, List<PackKind> kinds, int modelsPerSlot, int cap, SectionPlan previous = null)
        {
            if (grid == null || !Enumerable.Range(0, grid.Runs.Count).Any(r => InMiddle(grid, r))) return Pack(grid, kinds, modelsPerSlot, cap, previous);
            bool open = previous != null && previous.Middle != MiddleUse.None;
            var inMiddle = open ? new HashSet<string>(previous.Units.Where(u => u.Cells.Count > 0 && InMiddle(grid, u.Run)).Select(u => u.GroupId ?? ""), StringComparer.Ordinal) : null;
            foreach (int d in Ladder)
            {
                if (d > WallDensity) break;
                bool Holds(SectionPlan x) => !x.Short && x.Density <= WallDensity && x.NotShownKinds <= x.NoModel;
                if (inMiddle != null) { var room = Pack(grid, kinds, modelsPerSlot, cap, null, MiddleUse.None, d, inMiddle); if (!Holds(room) || room.WallFree < CloseSpare) continue; }
                var p = Pack(grid, kinds, modelsPerSlot, cap, previous, MiddleUse.None, d);
                if (Holds(p)) return p;
            }
            var q = Pack(grid, kinds, modelsPerSlot, cap, previous, MiddleUse.Last, WallDensity);
            if (open && !q.Fresh)
            {
                var anew = Pack(grid, kinds, modelsPerSlot, cap, null, MiddleUse.Last, WallDensity);
                if (q.SectionsUsed(true) > anew.SectionsUsed(true) + MiddleOver && anew.NotShownKinds <= q.NotShownKinds) q = anew;
            }
            if (q.NotShownKinds <= q.NoModel) return q;
            // So full that a kind has no place: every rack alike, when that shows more kinds.
            var all = Pack(grid, kinds, modelsPerSlot, cap, previous, MiddleUse.Any, 1);
            return all.NotShownKinds < q.NotShownKinds ? all : q;
        }

        static SectionPlan Pack(SectionGrid grid, List<PackKind> kinds, int modelsPerSlot, int cap, SectionPlan previous, MiddleUse middle, int fromDensity, HashSet<string> oneMore = null, HashSet<string> dense = null)
        {
            modelsPerSlot = Math.Max(1, Math.Min(4, modelsPerSlot));
            var plan = new SectionPlan { Grid = grid, ModelsPerSlot = modelsPerSlot, Cap = Math.Max(0, cap), Density = 1, Middle = middle };
            if (grid == null) return plan;
            var fits = new Dictionary<string, List<CabinetFit.Box>>(StringComparer.Ordinal);   // cabinets already worked out: the same ones are asked for again and again
            var all = (kinds ?? new List<PackKind>()).Where(k => k != null && k.Key != null).ToList();   // FillCells orders the kinds; no order of the input matters
            var groups = Groups(all, previous, plan, dense);
            var generic = groups.FirstOrDefault(g => g.Id == GenericGroup);
            var gs = SectionCatalogue.Get(SectionCatalogue.Generic);

            // Density: the first rung at which every group's units fit the grid together; at the top rung whatever does not fit is counted.
            int room = middle == MiddleUse.None ? grid.Sections.Count(s => !InMiddle(grid, s.RunIndex)) : grid.Count;
            int density = Ladder[Ladder.Length - 1];
            foreach (int d in Ladder)
            {
                if (d < fromDensity) continue;
                int need = 0; foreach (var g in groups) need += Units(g, d) * g.Spec.Area;
                if (need <= room) { density = d; break; }
            }
            plan.Density = density;
            foreach (var g in groups) { g.Density = density; g.UnitsNeeded = Units(g, density); if (oneMore != null && g.Id != GenericGroup && oneMore.Contains(g.Id)) g.UnitsNeeded++; }
            // Allocation (counts, before any geometry): every group ONE unit first (so no family is without a place while room
            // lasts), then round by round one more each up to its need, while the grid's area lasts; in the placement order.
            // With a previous plan, every group first keeps the units it had (up to its need), so a deposit never takes a placed unit
            // away from a family to make room for a new one: the new family takes what area is left, else shows on generic shelves.
            Dictionary<string, int> had = null;
            if (previous != null && previous.Grid != null && previous.Grid.Count == grid.Count)
            {
                had = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var u in previous.Units) if (!u.Strip && u.SpecId != SectionCatalogue.Generic) { had.TryGetValue(u.GroupId ?? "", out int n); had[u.GroupId ?? ""] = n + 1; }
            }
            Allocate(groups, room, had);

            // Place: keep the previous plan's units where the spec still has that ordinal, then add the missing ones.
            var shut = new bool[grid.Count]; if (middle == MiddleUse.None) for (int i = 0; i < shut.Length; i++) shut[i] = InMiddle(grid, grid.Sections[i].RunIndex);
            var taken = (bool[])shut.Clone();
            bool fresh = previous == null || previous.Grid == null || previous.Grid.Count != grid.Count;
            if (!fresh)
            {
                foreach (var g in groups)
                {
                    var keep = previous.Units.Where(u => !u.Strip && u.SpecId == g.SpecId && u.GroupId == g.Id && u.Ordinal < g.Allocated && !(middle == MiddleUse.None && InMiddle(grid, u.Run))).OrderBy(u => u.Ordinal).ToList();
                    foreach (var u in keep)
                    {
                        if (!Free(grid, taken, u.Run, u.Col, u.Row, u.Wide, u.Tall)) { fresh = true; break; }
                        g.Units.Add(Clone(u, g)); Mark(grid, taken, u.Run, u.Col, u.Row, u.Wide, u.Tall, true);
                    }
                    if (fresh) break;
                }
                if (!fresh) PlaceAll(grid, taken, groups, middle, fits);
                // A family with a unit that found no room anywhere is helped the same way (Missing); only when that fails is everything packed afresh.
                bool Missing(string f) => groups.Any(g => g.Id != GenericGroup && (f == null || (UnitFamilies.Of(g.SpecId) ?? "") == f) && g.Units.Count < g.Allocated);
                // ONE PLACE A FAMILY. A plan kept unit by unit takes for each new unit what is free, and a cabinet with goods all round it cannot grow: the rest of the
                // family then stood on another part of the wall (papers in a low cabinet AND in a row over the weapons). So a family that stood whole (or is new) and would
                // now stand in two places (Torn) is lifted and set down again together, all others staying where they are. Where no stretch takes it, it is
                // lifted with ONE other family, the one that lets the fewest units move, which never stands in more places for it. One torn family after another, and a
                // lifting that does not make its family whole is not done at all. Where one stays torn, everything is packed afresh, if that keeps every
                // such family whole: that moves units, once, on a sort that was due anyway; else the racks are too full for it, and it stays in two places.
                // A new unit that finds room beside its family moves nothing.
                // WHERE IT GOES (Rank). One that sends ANOTHER family from inside to a lean-to is the last choice, one that sends the growing family there the last but one. Then
                // THE REST OF THE ROOM STAYS: the fewest units of other families moved; only then the family's own wall before another inside wall, and the fewest units of its own.
                // (The wall was asked before the count: 24 new papers stayed on their wall and thirty weapons went to others, though another wall had room for the papers.)
                // Tried in turn: the family alone, on its own wall, then on the inside walls. No free stretch inside takes it: every stretch of the inside walls that would, and
                // only the units standing IN that stretch give way, each to a free place beside its own family (Stretches). Only where that fails too are one or two other
                // families lifted whole.
                if (!fresh)
                {
                    var before = UnitFamilies.Runs(previous);
                    HashSet<string> Torn() => new HashSet<string>(PlacesOf(groups, grid).Where(k => k.Value > 1 && (!before.TryGetValue(k.Key, out int n) || n == 1)).Select(k => k.Key), StringComparer.Ordinal);
                    var torn = Torn(); foreach (var g in groups) if (g.Id != GenericGroup && g.Units.Count < g.Allocated) torn.Add(UnitFamilies.Of(g.SpecId) ?? "");
                    if (torn.Count > 0)
                    {
                        List<List<PlacedUnit>> Now() => groups.Select(g => g.Units.ToList()).ToList();
                        void Put(List<List<PlacedUnit>> x) { for (int i = 0; i < groups.Count; i++) { groups[i].Units.Clear(); groups[i].Units.AddRange(x[i]); } }
                        int Own() => groups.Where(g => g.Id != GenericGroup).Sum(g => g.Units.Count);   // the plain shelves are set out after this, from what is free
                        var stood = new HashSet<(string, int, string)>(previous.Units.Select(u => (u.SpecId, u.Ordinal, u.PlaceKey)));
                        int MovedOf(Func<Group, bool> which) => groups.Where(g => g.Id != GenericGroup && which(g)).Sum(g => g.Units.Count(u => !stood.Contains((u.SpecId, u.Ordinal, u.PlaceKey))));
                        string Fam(Group g) => UnitFamilies.Of(g.SpecId) ?? "";
                        int units = Own(); bool searched = false;
                        foreach (string f in torn.OrderBy(x => x, StringComparer.Ordinal))
                        {
                            var was = Now(); var places = PlacesOf(groups, grid); places.TryGetValue(f, out int now); if (now <= 1 && !Missing(f)) continue;
                            int may = before.TryGetValue(f, out int stoodIn) ? Math.Max(1, stoodIn) : 1; units = Own();   // the places it may stand in: as many as before
                            List<List<PlacedUnit>> best = null; bool[] bt = null; (int, int, int, int) rank = default;
                            var home = new HashSet<int>(previous.Units.Where(u => !u.Strip && UnitFamilies.Of(u.SpecId) == f).Select(u => u.Run));
                            var insideBefore = new HashSet<string>(places.Keys.Where(x => !previous.Units.Any(u => !u.Strip && UnitFamilies.Of(u.SpecId) == x && grid.Runs[u.Run].Outside)), StringComparer.Ordinal);
                            int Moved(bool own) => MovedOf(g => Fam(g) == f == own);
                            // Cribs and bins belong on the lean-tos: a family that is mostly of those is not kept inside.
                            var mine = groups.Where(g => Fam(g) == f).ToList(); bool outdoors = mine.Where(g => g.Spec.Outside).Sum(g => g.Units.Count * g.Spec.Area) * 2 > mine.Sum(g => g.Units.Count * g.Spec.Area);
                            (int, int, int, int) Rank(string[] with)
                            {
                                var at = mine.SelectMany(g => g.Units).Select(u => u.Run).Distinct().ToList();
                                bool Out(string x) => insideBefore.Contains(x) && groups.Any(g => Fam(g) == x && g.Units.Any(u => grid.Runs[u.Run].Outside));
                                int wall = at.All(home.Contains) ? 0 : at.All(x => PassOf(grid, x, middle) == 0) ? 1 : 2;
                                return (with.Any(Out) ? 2 : !outdoors && Out(f) ? 1 : 0, Moved(false), wall, Moved(true));
                            }
                            // `on` = the runs the family itself may take; null = any.
                            void Lift(string[] with, Func<int, bool> on)
                            {
                                Put(was); var t = (bool[])taken.Clone(); var lifted = groups.Where(g => Fam(g) == f || Array.IndexOf(with, Fam(g)) >= 0).ToList();
                                foreach (var g in lifted) { foreach (var u in g.Units) Mark(grid, t, u.Run, u.Col, u.Row, u.Wide, u.Tall, false); g.Units.Clear(); }
                                if (on != null)
                                {
                                    var only = (bool[])t.Clone(); for (int i = 0; i < only.Length; i++) if (!on(grid.Sections[i].RunIndex)) only[i] = true;
                                    PlaceAll(grid, only, mine, middle, fits); foreach (var g in mine) foreach (var u in g.Units) Mark(grid, t, u.Run, u.Col, u.Row, u.Wide, u.Tall, true);
                                    PlaceAll(grid, t, lifted.Where(g => Fam(g) != f).ToList(), middle, fits);
                                }
                                else PlaceAll(grid, t, lifted, middle, fits);
                                var p = PlacesOf(groups, grid);
                                if (Own() < units || Missing(f) || p[f] > may || with.Any(x => !p.TryGetValue(x, out int n) || n > places[x])) return;   // a family lifted with it that finds no place at all is not in `p`: no way either
                                var k = Rank(with); if (best == null || k.CompareTo(rank) < 0) { best = Now(); bt = t; rank = k; }
                            }
                            void Try(params string[] with)
                            {
                                if (home.Count > 0) Lift(with, home.Contains);
                                if (!outdoors && (best == null || rank.Item1 + rank.Item3 > 0)) Lift(with, x => PassOf(grid, x, middle) == 0);
                                if (best == null) Lift(with, null);
                            }
                            // The stretches of rack as wide as the family needs, or up to two metres more: the family set down there as if no other stood in it (`stay`: its units that stand
                            // already stay, the new ones beside them), then the units it stands on give way. The stretch that asks fewest to go is tried first.
                            void Stretches(bool more)
                            {
                                var at = new List<(int go, int wall, int own, List<List<PlacedUnit>> mine, List<PlacedUnit> evict)>(); var seen = new HashSet<string>(StringComparer.Ordinal); int area = mine.Sum(g => g.Allocated * g.Spec.Area), lack = mine.Sum(g => (g.Allocated - g.Units.Count(u => stood.Contains((u.SpecId, u.Ordinal, u.PlaceKey)))) * g.Spec.Area);
                                bool Over(PlacedUnit a, PlacedUnit b) => a.Run == b.Run && a.Col < b.Col + b.Wide && b.Col < a.Col + a.Wide && a.Row < b.Row + b.Tall && b.Row < a.Row + a.Tall;
                                var rest = groups.Where(g => g.Id != GenericGroup && Fam(g) != f).ToList();
                                for (int run = 0; run < grid.Runs.Count; run++)
                                {
                                    if (grid.Rows(run) == 0 || PassOf(grid, run, middle) != (outdoors ? 1 : 0) || (middle != MiddleUse.Any && InMiddle(grid, run))) continue;
                                    int Metres(int a) => (a + grid.Rows(run) - 1) / grid.Rows(run);
                                    for (int w = Math.Max(1, Metres(lack)); w <= Math.Min(Metres(area) + 2, grid.Cols(run)); w++) for (int c0 = 0; c0 + w <= grid.Cols(run); c0++) foreach (bool stay in new[] { true, false })
                                    {
                                        if (stay ? !home.Contains(run) : w < Metres(area)) continue;
                                        Put(was); var only = new bool[grid.Count]; for (int i = 0; i < only.Length; i++) { var q = grid.Sections[i]; only[i] = q.RunIndex != run || q.Col < c0 || q.Col >= c0 + w; }
                                        foreach (var g in groups) if (g.Id == GenericGroup) foreach (var u in g.Units) Mark(grid, only, u.Run, u.Col, u.Row, u.Wide, u.Tall, true);   // plain shelves in use stay
                                        foreach (var g in mine) { if (!stay) g.Units.Clear(); else g.Units.RemoveAll(u => !stood.Contains((u.SpecId, u.Ordinal, u.PlaceKey))); foreach (var u in g.Units) Mark(grid, only, u.Run, u.Col, u.Row, u.Wide, u.Tall, true); }
                                        if (!PlaceAll(grid, only, mine, middle, fits) || PlacesOf(mine, grid)[f] > may) continue;
                                        var set = mine.SelectMany(g => g.Units).ToList(); if (!seen.Add(string.Join(" ", set.Select(u => u.SpecId + u.PlaceKey).OrderBy(k => k, StringComparer.Ordinal)))) continue;   // the same places by another stretch
                                        var evict = rest.SelectMany(g => g.Units).Where(u => set.Any(x => Over(x, u))).ToList();
                                        at.Add((evict.Count, home.Contains(run) ? 0 : 1, Moved(true), mine.Select(g => g.Units.ToList()).ToList(), evict));
                                    }
                                }
                                // `all`: where those few find no place beside their own, their whole families are set down again.
                                foreach (string also in more ? places.Keys.Where(k => k != f).ToArray() : new[] { "" }) foreach (bool all in more ? new[] { true } : new[] { false, true }) foreach (var x in at.OrderBy(x => x.go).ThenBy(x => x.wall).ThenBy(x => x.own).Take(all ? MostStretches : 2 * MostStretches))
                                {
                                    if (all && best != null && rank.Item1 == 0) return;
                                    var hit = new HashSet<string>(x.evict.Select(u => UnitFamilies.Of(u.SpecId) ?? "")); if (more && !hit.Add(also)) continue; var go = all ? was.SelectMany(u => u).Where(u => u.GroupId != GenericGroup && hit.Contains(UnitFamilies.Of(u.SpecId) ?? "")).ToList() : x.evict;
                                    Put(was); var t = (bool[])taken.Clone(); foreach (var u in mine.SelectMany(g => g.Units).Concat(go)) Mark(grid, t, u.Run, u.Col, u.Row, u.Wide, u.Tall, false);
                                    for (int i = 0; i < mine.Count; i++) { mine[i].Units.Clear(); mine[i].Units.AddRange(x.mine[i]); foreach (var u in x.mine[i]) Mark(grid, t, u.Run, u.Col, u.Row, u.Wide, u.Tall, true); }
                                    foreach (var g in rest) g.Units.RemoveAll(go.Contains);
                                    PlaceAll(grid, t, all ? rest.Where(g => hit.Contains(Fam(g))).ToList() : rest, middle, fits); var p = PlacesOf(groups, grid);
                                    if (Own() < units || Missing(f) || p[f] > may || places.Any(k => k.Key != f && (!p.TryGetValue(k.Key, out int n) || n > k.Value))) continue;
                                    var r = Rank(places.Keys.Where(k => k != f).ToArray()); if (best == null || r.CompareTo(rank) < 0) { best = Now(); bt = t; rank = r; }
                                    if (rank.Item1 == 0) return;
                                }
                            }
                            Try();
                            if (best == null || rank.Item1 > 0) Stretches(false);
                            var others = places.Keys.Where(x => x != f).ToList();
                            if (best == null || rank.Item1 > 0) foreach (string other in others) Try(other);
                            // Still no place inside for a family that stood inside: with two others; not tried where all that belongs inside is more than the walls inside hold.
                            int Inside(PlacedUnit u) => u.GroupId != GenericGroup && PassOf(grid, u.Run, middle) == 0 && !shut[grid.At(u.Run, u.Col, u.Row).Index] ? u.Wide * u.Tall : 0;
                            bool holds = was.SelectMany(x => x).Where(u => (UnitFamilies.Of(u.SpecId) ?? "") != f).Sum(Inside) + mine.Sum(g => g.Allocated * g.Spec.Area) <= Enumerable.Range(0, grid.Count).Count(i => !shut[i] && PassOf(grid, grid.Sections[i].RunIndex, middle) == 0);
                            if ((holds || best == null) && !outdoors && insideBefore.Contains(f) && (best == null || rank.Item1 > 0)) for (int i = 0; i < others.Count; i++) for (int j = i + 1; j < others.Count; j++) Try(others[i], others[j]);
                            if (holds && !searched && !outdoors && insideBefore.Contains(f) && best != null && rank.Item1 > 0) { searched = true; Stretches(true); }   // for one family a packing: it takes the longest
                            Put(best ?? was); if (best != null) taken = bt;
                        }
                        if (Missing(null)) fresh = true;
                        else if (Torn().Count > 0)
                        {
                            var was = Now(); var t2 = (bool[])shut.Clone(); foreach (var g in groups) g.Units.Clear();
                            PlaceAll(grid, t2, groups, middle, fits);
                            if (Own() >= units && Torn().Count == 0) { taken = t2; fresh = true; plan.Fresh = true; }
                            else Put(was);
                        }
                    }
                }
                // REGROUP: when the families as a whole stand in clearly more separate groups than a plan packed afresh would, this repack packs afresh.
                if (!fresh)
                {
                    int kept = Groups_(groups, grid), families = groups.Where(g => g.Units.Count > 0).Select(g => UnitFamilies.Of(g.SpecId)).Where(f => f != null).Distinct().Count();
                    if (kept > families + RegroupOver)
                    {
                        var was = groups.Select(g => g.Units.ToList()).ToList();
                        var t2 = (bool[])shut.Clone(); foreach (var g in groups) g.Units.Clear();
                        bool everyUnit = PlaceAll(grid, t2, groups, middle, fits);
                        bool better = everyUnit && Groups_(groups, grid) + RegroupOver < kept; var anew = groups.Select(g => g.Units.ToList()).ToList();
                        void Put(List<List<PlacedUnit>> x) { for (int i = 0; i < groups.Count; i++) { groups[i].Units.Clear(); groups[i].Units.AddRange(x[i]); } }
                        var stood = new HashSet<(string, int, string)>(previous.Units.Select(u => (u.SpecId, u.Ordinal, u.PlaceKey))); int Moved() => groups.Where(g => g.Id != GenericGroup).Sum(g => g.Units.Count(u => !stood.Contains((u.SpecId, u.Ordinal, u.PlaceKey))));
                        int most = Moved(); Put(was);
                        if (better)
                        {
                            // Only the scattered families, the most scattered first: each lifted alone and set down in fewer places, the others staying. Where that is enough and
                            // moves at most half as many units, it is what is done; else everything afresh.
                            int left = kept; var t = (bool[])taken.Clone();
                            foreach (string f in PlacesOf(groups, grid).Where(k => k.Value > 1).OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key).ToList())
                            {
                                var mine = groups.Where(g => g.Id != GenericGroup && UnitFamilies.Of(g.SpecId) == f).ToList(); var own = mine.Select(g => g.Units.ToList()).ToList(); int places = PlacesOf(mine, grid)[f], n = mine.Sum(g => g.Units.Count);
                                bool Out() => mine.Any(g => g.Units.Any(u => grid.Runs[u.Run].Outside)); bool o = Out(); var t1 = (bool[])t.Clone();
                                foreach (var g in mine) { foreach (var u in g.Units) Mark(grid, t1, u.Run, u.Col, u.Row, u.Wide, u.Tall, false); g.Units.Clear(); }
                                PlaceAll(grid, t1, mine, middle, fits);
                                if (mine.Sum(g => g.Units.Count) >= n && PlacesOf(mine, grid)[f] < places && (o || !Out())) t = t1;
                                else for (int i = 0; i < mine.Count; i++) { mine[i].Units.Clear(); mine[i].Units.AddRange(own[i]); }
                                if ((left = Groups_(groups, grid)) <= families + RegroupOver) break;
                            }
                            if (left <= families + RegroupOver && Moved() * 2 <= most) taken = t; else { Put(anew); taken = t2; fresh = true; plan.Fresh = true; }
                        }
                    }
                }
            }
            if (fresh && !plan.Fresh)
            {
                Array.Copy(shut, taken, taken.Length);
                foreach (var g in groups) g.Units.Clear();
                PlaceAll(grid, taken, groups, middle, fits);   // a unit that finds no room even now is not drawn: its group's kinds past its cells are counted
            }
            BringIn(grid, taken, shut, groups, middle, fits, previous);
            plan.Fresh = fresh; plan.Short = groups.Any(g => g.Id != GenericGroup && g.Units.Count < g.UnitsNeeded) || (generic != null && generic.Units.Count + Enumerable.Range(0, grid.Count).Count(i => !taken[i]) < generic.UnitsNeeded); plan.NoModel = all.Count(k => !k.HasModel);
            for (int i = 0; i < grid.Count; i++) if (!taken[i] && !InMiddle(grid, grid.Sections[i].RunIndex)) plan.WallFree++;
            foreach (var g in groups) foreach (var u in g.Units) plan.Units.Add(u);

            // Generic shelves on every section still free (beyond the generic group's own units), and a board on every usable top strip.
            if (generic == null) { generic = new Group { Id = GenericGroup, SpecId = SectionCatalogue.Generic, Spec = gs }; groups.Add(generic); }
            // Inside before outside: a plain shelf under a lean-to came before a free place over a family's cabinet inside.
            // Plain goods stand together: the metres no family has come first, then what is free in a family's cabinet, the boards on top of the racks last.
            var famCol = new HashSet<(int, int)>(); foreach (var u in plan.Units) if (u.SpecId != SectionCatalogue.Generic) for (int c = 0; c < u.Wide; c++) famCol.Add((u.Run, u.Col + c));
            foreach (int i in Enumerable.Range(0, grid.Count).OrderBy(i => grid.Sections[i].Outside ? 1 : 0).ThenBy(i => famCol.Contains((grid.Sections[i].RunIndex, grid.Sections[i].Col)) ? 1 : 0).ThenBy(i => i))
            {
                if (taken[i] || (middle != MiddleUse.Any && InMiddle(grid, grid.Sections[i].RunIndex))) continue;
                var s = grid.Sections[i];
                var u = NewUnit(gs, generic.Units.Count, s.RunIndex, s.Col, s.Row, grid, GenericGroup);
                generic.Units.Add(u); plan.Units.Add(u); taken[i] = true;
            }
            foreach (var st in grid.Strips)
                if (st.Usable && (middle == MiddleUse.Any || !InMiddle(grid, st.RunIndex)))
                    for (int c = 0; c < grid.Cols(st.RunIndex); c++)
                    {
                        var u = NewUnit(gs, generic.Units.Count, st.RunIndex, c, grid.Rows(st.RunIndex), grid, GenericGroup);
                        u.Strip = true; u.Tall = 0; u.Levels = 1; u.Pitch = st.H; u.SlotH = Math.Max(0.1f, st.H - ShelfLayout.BoardT); u.Base = st.Y0; u.Lift = 0f;
                        generic.Units.Add(u); plan.Units.Add(u);
                    }

            // The middle's free sections stay in the plan as empty plain shelves, after all others: nothing is drawn there, but what comes in while the walls are
            // full is shown there at once until the next sort (RestructureRule.Patch takes them last).
            if (middle != MiddleUse.Any)
                for (int i = 0, o = generic.Units.Count; i < grid.Count; i++)
                    if (InMiddle(grid, grid.Sections[i].RunIndex) && (!taken[i] || shut[i])) { var s = grid.Sections[i]; plan.Units.Add(NewUnit(gs, o++, s.RunIndex, s.Col, s.Row, grid, GenericGroup)); }

            // Cells, group by group; the generic group last, over every generic shelf and strip board, taking also the OVERFLOW: the
            // kinds a group's units could not house (more kinds than cells), which show on a generic shelf rather than being counted.
            int modelsLeft = plan.Cap, owed = all.Count(k => k.HasModel);   // owed: the kinds that have no copy yet
            var overflow = new List<PackKind>();
            foreach (var g in groups.OrderBy(g => g.Id == GenericGroup ? 1 : 0).ThenBy(g => g.Id, StringComparer.Ordinal))
            {
                var sg = new SectionGroup { Id = g.Id, SpecId = g.SpecId, Kinds = g.Kinds.Count, Stacks = g.Stacks, Units = g.Units.Count };
                var cells = new List<(PlacedUnit u, int cell)>();
                foreach (var u in g.Units.OrderBy(u => u.Ordinal)) for (int c = 0; c < u.CellCount(g.Spec); c++) cells.Add((u, c));
                sg.Cells = cells.Count;
                var kindsHere = g.Id == GenericGroup ? g.Kinds.Concat(overflow).OrderBy(k => k.Key, StringComparer.Ordinal).ToList() : g.Kinds;
                if (g.Id == GenericGroup) { sg.Kinds = kindsHere.Count; sg.Stacks = kindsHere.Sum(k => k.Stacks); }
                if (dense != null && g.Id == GenericGroup) kindsHere = Holes(plan, g, kindsHere, ref cells, sg, density, modelsPerSlot, ref modelsLeft, ref owed);
                var left = FillCells(kindsHere, g.Spec, cells, density, modelsPerSlot, ref modelsLeft, ref owed, sg, plan, g.Id != GenericGroup);
                if (g.Id != GenericGroup) { overflow.AddRange(left); sg.Overflow = left.Count; sg.Kinds -= left.Count; sg.NotShown = 0; }
                plan.Groups.Add(sg);
            }
            foreach (var u in plan.Units) u.Signature = SectionPlan.Signature(u);
            return plan;
        }

        // EVERYTHING IS SHOWN. A building so full that the usual plan leaves a kind without a place gets DENSE cabinets, as few as show every kind: a plain shelf of four places gives way to
        // PIGEONHOLES, twelve on the same metre, the shelves inside first, side by side along a rack. Small goods go into the holes, like beside like (GoodsSort); what is big or worn keeps the
        // plain shelves that are left. Where all the plain shelves together do not reach, racks that hold few kinds for their room give way too (Dense), the emptiest first.
        static List<PackKind> Holes(SectionPlan plan, Group g, List<PackKind> kinds, ref List<(PlacedUnit u, int cell)> cells, SectionGroup sg, int density, int modelsPerSlot, ref int modelsLeft, ref int owed)
        {
            var spec = SectionCatalogue.Get(SectionCatalogue.Pigeonholes); int want = kinds.Count(k => k.HasModel), gain = spec.Cells - g.Spec.Cells;
            int n = (Math.Max(0, want - cells.Count) + gain - 1) / gain; if (n == 0) return kinds;
            var give = g.Units.Where(u => !u.Strip).OrderBy(u => plan.Grid.Runs[u.Run].Outside ? 1 : 0).ThenBy(u => u.Run).ThenBy(u => u.Col).ThenBy(u => u.Row).Take(n).ToList(); var holes = new List<(PlacedUnit u, int cell)>(); int o = 0;
            foreach (var u in give)
            {
                var h = NewUnit(spec, o++, u.Run, u.Col, u.Row, plan.Grid, SectionCatalogue.Pigeonholes); plan.Units[plan.Units.IndexOf(u)] = h; g.Units.Remove(u);
                for (int c = 0; c < h.CellCount(spec); c++) holes.Add((h, c));
            }
            cells = cells.Where(c => !give.Contains(c.u)).ToList();
            var small = new HashSet<PackKind>(kinds.Where(k => k.HasModel).OrderBy(GoodsSort.HoleRank).ThenBy(k => k.Key, StringComparer.Ordinal).Take(holes.Count));
            var hg = new SectionGroup { Id = spec.Id, SpecId = spec.Id, Kinds = small.Count, Stacks = small.Sum(k => k.Stacks), Units = give.Count, Cells = holes.Count }; plan.Groups.Add(hg);
            FillCells(small.ToList(), spec, holes, density, modelsPerSlot, ref modelsLeft, ref owed, hg, plan, false);
            sg.Cells = cells.Count; sg.Units = g.Units.Count; var rest = kinds.Where(k => !small.Contains(k)).ToList(); sg.Kinds = rest.Count; sg.Stacks = rest.Sum(k => k.Stacks); return rest;
        }
        // The dense plan: as Holes says, giving up as few racks as it takes. `previous` = the plan before this one; its racks stay where they stand as in any sort.
        public static SectionPlan Dense(SectionGrid grid, List<PackKind> kinds, int modelsPerSlot, int cap, SectionPlan previous = null)
        {
            var plainly = new HashSet<string>(StringComparer.Ordinal); SectionPlan best = null; int per = SectionCatalogue.Get(SectionCatalogue.Pigeonholes).Cells;
            while (true)
            {
                var p = Pack(grid, kinds, modelsPerSlot, cap, previous, MiddleUse.Any, 1, null, plainly);
                if (best == null || p.NotShownKinds < best.NotShownKinds) best = p;
                int lack = p.NotShownKinds - p.NoModel; if (lack <= 0) return p;
                var racks = p.Units.Where(u => !u.Strip && u.SpecId != SectionCatalogue.Generic && u.SpecId != SectionCatalogue.Pigeonholes).GroupBy(u => u.SpecId)
                    .Select(x => (id: x.Key, area: x.Sum(u => u.Wide * u.Tall), held: x.SelectMany(u => u.Cells).Select(c => c.Key).Distinct().Count())).Select(x => (x.id, x.area, gain: per * x.area - x.held)).Where(x => x.gain > 0)
                    .OrderByDescending(x => x.gain / (float)x.area).ThenBy(x => x.area).ThenBy(x => x.id, StringComparer.Ordinal).ToList();
                if (racks.Count == 0) return best;
                foreach (var x in racks) { if (lack <= 0) break; plainly.Add(x.id); lack -= x.gain; }
            }
        }

        // Whether a plan has a family (cribs and bins aside) with goods under a lean-to although at least as many places are free inside: then a sort is of use (ResortClock).
        public static int FreeInside(SectionPlan p) => p.Units.Where(u => u.SpecId == SectionCatalogue.Generic && !u.Strip && u.Cells.Count == 0 && !p.Grid.Runs[u.Run].Outside && !(p.Middle != MiddleUse.Any && InMiddle(p.Grid, u.Run))).Sum(u => u.Wide * u.Tall);
        // Whether so many can stand inside at all: a unit two rows high takes two rows of its metres, so a wall three rows high holds one over every metre, and what is free above is of no use to
        // the next; a unit that must stand on the floor takes floor. (What is asked is only the count: true does not promise a way.)
        public static bool Stands(SectionGrid g, IEnumerable<PlacedUnit> units, MiddleUse middle)
        {
            int high = 0, floor = 0, wantHigh = 0, wantFloor = 0;
            for (int r = 0; r < g.Runs.Count; r++) if (!g.Runs[r].Outside && !(middle != MiddleUse.Any && InMiddle(g, r))) { high += g.Cols(r) * (g.Rows(r) / 2); if (g.Rows(r) > 0) floor += g.Cols(r); }
            foreach (var u in units) { if (u.Tall > 1) wantHigh += u.Wide * (u.Tall / 2); if (SectionCatalogue.Get(u.SpecId).FloorOnly) wantFloor += u.Wide; }
            return wantHigh <= high && wantFloor <= floor;
        }
        public static bool OutNeedless(SectionPlan p)
        {
            if (p?.Grid == null || !p.Units.Any(u => u.Cells.Count > 0 && p.Grid.Runs[u.Run].Outside)) return false; int free = FreeInside(p);
            foreach (var f in p.Units.Where(u => u.Cells.Count > 0 && !u.Strip).GroupBy(u => UnitFamilies.Of(u.SpecId) ?? ""))
            {
                if (f.Where(u => SectionCatalogue.Get(u.SpecId).Outside).Sum(u => u.Wide * u.Tall) * 2 > f.Sum(u => u.Wide * u.Tall)) continue;
                int need = f.Where(u => p.Grid.Runs[u.Run].Outside).Sum(u => u.Wide * u.Tall); if (need > 0 && need <= free && Stands(p.Grid, p.Units.Where(u => u.Cells.Count > 0 && !u.Strip && !p.Grid.Runs[u.Run].Outside && !(p.Middle != MiddleUse.Any && InMiddle(p.Grid, u.Run))).Concat(f.Where(u => p.Grid.Runs[u.Run].Outside)), p.Middle)) return true;
            }
            return false;
        }

        // NOTHING OUTSIDE WHILE THERE IS ROOM INSIDE. A unit is asked for a free place of its own size: with single places free over every weapon rack, one two metres wide and high found none
        // inside and went under a lean-to, four weapons outdoors and the rest indoors. So when everything is placed, each family with a unit outside (cribs and bins aside: they belong there) is
        // brought in, the smallest first, when the free places inside (behind the closed doors too) are as many as it needs. Tried in turn, and of what a step finds, that which leaves the families in the fewest places and
        // then moves the fewest units of others:
        // 1. its units outside go to free places inside;  2. a stretch of a wall gives way, unit by unit, each to a free place inside;  3. the family set down inside alone, with one, with two others;
        // 4. all families set down inside anew. No family is sent outside by it, and no unit is lost. What finds no way in stays where it is.
        // The middle racks are no free place here where they come last (PackWallsFirst): the middle of the room stays open floor as long as the walls and the lean-tos hold the goods.
        public const int MostWindows = 24;
        static void BringIn(SectionGrid grid, bool[] taken, bool[] shut, List<Group> groups, MiddleUse middle, Dictionary<string, List<CabinetFit.Box>> fits, SectionPlan previous)
        {
            string Fam(Group g) => UnitFamilies.Of(g.SpecId) ?? "";
            bool Outer(PlacedUnit u) => grid.Runs[u.Run].Outside;
            // A family that is mostly cribs and bins belongs under the lean-tos and stays there whole.
            bool Outdoors(IEnumerable<Group> f) => f.Where(g => g.Spec.Outside).Sum(g => g.Units.Count * g.Spec.Area) * 2 > f.Sum(g => g.Units.Count * g.Spec.Area);
            var home = groups.Where(g => g.Id != GenericGroup && g.Units.Count > 0).GroupBy(Fam).Where(f => !Outdoors(f)).SelectMany(f => f).ToList();
            var outs = home.Where(g => g.Units.Any(Outer)).Select(Fam).Distinct().ToList(); if (outs.Count == 0) return;
            bool mid = middle == MiddleUse.Any;
            var closed = new bool[grid.Count]; for (int i = 0; i < closed.Length; i++) { int r = grid.Sections[i].RunIndex; closed[i] = shut[i] || grid.Runs[r].Outside || (!mid && InMiddle(grid, r)); }
            // The plain shelves set out already (a plain family's own units) stay; the rest of them comes after this.
            var fams = home.Select(Fam).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
            List<List<PlacedUnit>> Now() => home.Select(g => g.Units.ToList()).ToList();
            void Put(List<List<PlacedUnit>> x) { for (int i = 0; i < home.Count; i++) { home[i].Units.Clear(); home[i].Units.AddRange(x[i]); } }
            var stood = new HashSet<(string, int, string)>(); if (previous != null) foreach (var u in previous.Units) stood.Add((u.SpecId, u.Ordinal, u.PlaceKey));
            foreach (string f in outs.OrderBy(x => home.Where(g => Fam(g) == x).Sum(g => g.Units.Count(Outer) * g.Spec.Area)).ThenBy(x => x, StringComparer.Ordinal))
            {
                var mine = home.Where(g => Fam(g) == f).ToList(); int need = mine.Sum(g => g.Units.Count(Outer) * g.Spec.Area); if (need == 0) continue;   // it came in with another
                if (Enumerable.Range(0, grid.Count).Count(i => !taken[i] && !closed[i]) < need) continue;
                if (!Stands(grid, home.SelectMany(g => g.Units).Where(u => !Outer(u)).Concat(mine.SelectMany(g => g.Units.Where(Outer))), middle)) continue;
                var was = Now(); var t0 = (bool[])taken.Clone(); var places = PlacesOf(home, grid); int units = home.Sum(g => g.Units.Count), outside = home.Where(g => Fam(g) != f).Sum(g => g.Units.Count(Outer));
                var at0 = new HashSet<(string, int, string)>(was.SelectMany(x => x).Select(u => (u.SpecId, u.Ordinal, u.PlaceKey)));
                List<List<PlacedUnit>> best = null; bool[] bt = null; (int, int, int) rank = default;
                var gone = mine.SelectMany(g => g.Units.Where(Outer)).ToList();
                bool[] Without(IEnumerable<PlacedUnit> go) { var t = (bool[])t0.Clone(); foreach (var u in go) Mark(grid, t, u.Run, u.Col, u.Row, u.Wide, u.Tall, false); return t; }
                bool[] Only(bool[] t) { var o = (bool[])t.Clone(); for (int i = 0; i < o.Length; i++) o[i] |= closed[i]; return o; }
                // Kept if every unit has a place, the family is inside, and no other family has more units outside than before.
                void Judge(bool[] t)
                {
                    if (home.Sum(g => g.Units.Count) < units || mine.Any(g => g.Units.Any(Outer)) || home.Where(g => Fam(g) != f).Sum(g => g.Units.Count(Outer)) > outside) return;
                    var p = PlacesOf(home, grid); int more = 0; foreach (var k in p) { places.TryGetValue(k.Key, out int n); more += Math.Max(0, k.Value - Math.Max(1, n)); }
                    int Moved(bool own) => home.Where(g => Fam(g) == f == own).Sum(g => g.Units.Count(u => !(stood.Count > 0 ? stood : at0).Contains((u.SpecId, u.Ordinal, u.PlaceKey))));
                    if (more > 0) return;   // a family that stood whole is not torn for it
                    var r = (0, Moved(false), Moved(true)); if (best != null && r.CompareTo(rank) >= 0) return;
                    best = Now(); rank = r; bt = (bool[])t.Clone();
                }
                void MarkAll(bool[] t, IEnumerable<PlacedUnit> us) { foreach (var u in us) Mark(grid, t, u.Run, u.Col, u.Row, u.Wide, u.Tall, true); }
                // 1. Only what is outside.
                foreach (var g in mine) g.Units.RemoveAll(gone.Contains);
                var t1 = Without(gone); if (PlaceAll(grid, Only(t1), mine, middle, fits)) { MarkAll(t1, mine.SelectMany(g => g.Units)); Judge(t1); }
                // 2. A stretch gives way.
                if (best == null || rank.Item1 > 0)
                {
                    var ways = new List<(int go, List<List<PlacedUnit>> mine, List<PlacedUnit> evict)>(); var seen = new HashSet<string>(StringComparer.Ordinal); int area = was.Where((x, i) => Fam(home[i]) == f).Sum(x => x.Sum(u => u.Wide * u.Tall));
                    var rest = home.Where(g => Fam(g) != f).ToList();
                    foreach (bool stay in area > need ? new[] { true, false } : new[] { false }) for (int run = 0; run < grid.Runs.Count; run++)
                    {
                        int rows = grid.Rows(run); if (rows == 0 || closed[grid.At(run, 0, 0).Index]) continue; int m = ((stay ? need : area) + rows - 1) / rows;
                        for (int w = Math.Max(1, m); w <= Math.Min(m + 2, grid.Cols(run)); w++) for (int c0 = 0; c0 + w <= grid.Cols(run); c0++)
                        {
                            Put(was); var only = new bool[grid.Count]; for (int i = 0; i < only.Length; i++) { var q = grid.Sections[i]; only[i] = closed[i] || q.RunIndex != run || q.Col < c0 || q.Col >= c0 + w; }
                            foreach (var g in groups) if (!home.Contains(g)) MarkAll(only, g.Units);
                            foreach (var g in mine) { if (stay) g.Units.RemoveAll(u => Outer(u)); else g.Units.Clear(); MarkAll(only, g.Units); }
                            int left = mine.Sum(g => g.Units.Count); if (!PlaceAll(grid, only, mine, middle, fits) || mine.Sum(g => g.Units.Count) - left == 0) continue;
                            var set = mine.SelectMany(g => g.Units).ToList(); if (!seen.Add(string.Join(" ", set.Select(u => u.SpecId + u.PlaceKey).OrderBy(k => k, StringComparer.Ordinal)))) continue;
                            var evict = rest.SelectMany(g => g.Units).Where(u => set.Any(x => x.Run == u.Run && x.Col < u.Col + u.Wide && u.Col < x.Col + x.Wide && x.Row < u.Row + u.Tall && u.Row < x.Row + x.Tall)).ToList();
                            ways.Add((evict.Count, mine.Select(g => g.Units.ToList()).ToList(), evict));
                        }
                    }
                    foreach (var x in ways.OrderBy(x => x.go).Take(MostWindows))
                    {
                        if (best != null && rank.Item1 == 0 && x.go > rank.Item2) break;
                        Put(was); var t = Without(was.Where((_, i) => Fam(home[i]) == f).SelectMany(u => u).Concat(x.evict)); for (int i = 0; i < mine.Count; i++) { mine[i].Units.Clear(); mine[i].Units.AddRange(x.mine[i]); }
                        MarkAll(t, mine.SelectMany(g => g.Units)); foreach (var g in rest) g.Units.RemoveAll(x.evict.Contains);
                        if (x.evict.Count > 0 && !PlaceAll(grid, Only(t), rest.Where(g => g.Units.Count < g.Allocated).ToList(), middle, fits) && home.Sum(g => g.Units.Count) < units) continue;
                        MarkAll(t, rest.SelectMany(g => g.Units)); Judge(t);
                    }
                }
                // 3 and 4. Whole families set down again inside.
                void Lift(IEnumerable<string> with)
                {
                    Put(was); var lifted = home.Where(g => Fam(g) == f || with.Contains(Fam(g))).ToList(); var t = Without(lifted.SelectMany(g => g.Units)); foreach (var g in lifted) g.Units.Clear();
                    if (!PlaceAll(grid, Only(t), lifted, middle, fits)) return;
                    MarkAll(t, lifted.SelectMany(g => g.Units)); Judge(t);
                }
                bool Good() => best != null && rank.Item1 == 0;
                var others = fams.Where(x => x != f).ToList();
                if (!Good()) Lift(new string[0]);
                if (!Good()) foreach (var o in others) Lift(new[] { o });
                if (!Good()) for (int i = 0; i < others.Count; i++) for (int j = i + 1; j < others.Count; j++) Lift(new[] { others[i], others[j] });
                if (!Good()) Lift(others);
                if (best != null) { Put(best); Array.Copy(bt, taken, taken.Length); } else Put(was);
            }
        }

        // The unit counts each group may place, pure arithmetic over counts. Every group one unit first (placement order) while the
        // area lasts; then rounds of one more each up to its need. A SPARSE spec (fewer cells a section than the generic shelf: the
        // weapon stand, the ore bin) is granted a further unit only while the area left after it still holds, as generic shelving,
        // every kind not yet housed by any group's units: a display unit that shows one kind a section never costs another kind its
        // place. Kinds a group cannot house in its units take generic cells (FillCells' overflow), as a deposit does.
        static void Allocate(List<Group> groups, int area) => Allocate(groups, area, null);
        // `had` (a previous plan's unit count per group, or null): each group is first granted min(had, need) units while the area lasts,
        // before any group's first unit; then the usual passes. Null = exactly the rule above.
        static void Allocate(List<Group> groups, int area, Dictionary<string, int> had)
        {
            var order = Order(groups);
            foreach (var g in order) g.Allocated = 0;
            int left = area;
            if (had != null)
                foreach (var g in order)
                {
                    if (!had.TryGetValue(g.Id, out int n)) continue;
                    int keep = Math.Min(n, g.UnitsNeeded);
                    while (g.Allocated < keep && g.Spec.Area <= left) { g.Allocated++; left -= g.Spec.Area; }
                }
            float genericDensity = GenericCellsPerSection;
            int Unhoused() { int n = 0; foreach (var g in order) n += Math.Max(0, g.Kinds.Count(k => k.HasModel) - g.Allocated * g.Spec.Cells); return n; }
            foreach (var g in order) if (g.UnitsNeeded > 0 && g.Allocated == 0 && g.Spec.Area <= left) { g.Allocated = 1; left -= g.Spec.Area; }
            bool any = true;
            while (any)
            {
                any = false;
                foreach (var g in order)
                {
                    if (g.Allocated >= g.UnitsNeeded || g.Spec.Area > left) continue;
                    bool sparse = g.Spec.Cells / (float)g.Spec.Area < genericDensity - 1e-4f;
                    if (sparse)
                    {
                        int housedByIt = Math.Min(g.Spec.Cells, Math.Max(0, g.Kinds.Count(k => k.HasModel) - g.Allocated * g.Spec.Cells));
                        int needGeneric = (int)Math.Ceiling((Unhoused() - housedByIt) / genericDensity);
                        if (left - g.Spec.Area < needGeneric) continue;
                    }
                    g.Allocated++; left -= g.Spec.Area; any = true;
                }
            }
        }
        public static float GenericCellsPerSection => SectionCatalogue.Get(SectionCatalogue.Generic).Cells;

        // The placement order: floor-only specs first (largest area first), then the tallest, then by id.
        static List<Group> Order(List<Group> groups)
            => groups.OrderByDescending(g => g.Spec.FloorOnly).ThenByDescending(g => g.Spec.FloorOnly ? g.Spec.Area : 0).ThenByDescending(g => g.Spec.Tall).ThenByDescending(g => g.Spec.Area).ThenBy(g => g.Id, StringComparer.Ordinal).ToList();

        // The groups: by spec id; kinds without a model are counted in their group but never take a cell.
        static List<Group> Groups(List<PackKind> kinds) => Groups(kinds, null, null);
        // HYSTERESIS for a cabinet id with a second choice: with a previous plan, the spec it took then is kept unless the other choice
        // would need fewer than half the units (AltKeep), so one deposit that tips a family over the small-family line does not swap its
        // food boards for larder shelves (every one of its units moved). The choice is recorded in `into`.
        public const int AltKeep = 2, MostStretches = 12;
        static List<Group> Groups(List<PackKind> kinds, SectionPlan previous, SectionPlan into, HashSet<string> plainly = null)
        {
            var by = new SortedDictionary<string, Group>(StringComparer.Ordinal);
            foreach (var k in kinds)
            {
                // The spec needs the group's size to resolve a second choice, so group by the cabinet id first, then map.
                string cab = k.Cabinet ?? "";
                if (!by.TryGetValue(cab, out var g)) by[cab] = g = new Group { Id = cab };
                g.Kinds.Add(k); g.Stacks += k.Stacks;
            }
            var merged = new SortedDictionary<string, Group>(StringComparer.Ordinal);
            foreach (var g in by.Values)
            {
                string spec = SectionCatalogue.SpecFor(g.Id, g.Kinds.Count, g.Stacks);
                if (g.Id.IndexOf(CabinetFamilies.AltMark) >= 0)
                {
                    if (previous != null && previous.AltChoice.TryGetValue(g.Id, out var was) && was != spec)
                    {
                        int k = g.Kinds.Count(x => x.HasModel), st = g.Kinds.Where(x => x.HasModel).Sum(x => x.Stacks);
                        int keepN = Units(SectionCatalogue.Get(was), k, st, 1), newN = Units(SectionCatalogue.Get(spec), k, st, 1);
                        if (newN * AltKeep > keepN) spec = was;
                    }
                    if (into != null) into.AltChoice[g.Id] = spec;
                }
                if (plainly != null && plainly.Contains(spec)) spec = SectionCatalogue.Generic;   // a dense plan gave this unit up
                string id = spec == SectionCatalogue.Generic ? GenericGroup : spec;
                if (!merged.TryGetValue(id, out var m)) merged[id] = m = new Group { Id = id, SpecId = spec, Spec = SectionCatalogue.Get(spec) };
                m.Kinds.AddRange(g.Kinds); m.Stacks += g.Stacks;
            }
            // No sort here: FillCells orders the kinds itself (most plentiful first for the choice, by name for the places).
            return merged.Values.ToList();
        }

        // Units a group needs at a density: cells for its kinds (one each) and for its stacks, over the spec's cells per unit.
        public static int Units(UnitSpec spec, int kindsWithModel, int stacks, int density)
        {
            if (kindsWithModel <= 0) return 0;
            int per = Math.Max(1, spec.StacksPerCell * density);
            int cells = Math.Max(kindsWithModel, (stacks + per - 1) / per);
            return (cells + spec.Cells - 1) / spec.Cells;
        }
        static int Units(Group g, int density) => Units(g.Spec, g.Kinds.Count(k => k.HasModel), g.Kinds.Where(k => k.HasModel).Sum(k => k.Stacks), density);

        // How many more separate groups than a fresh pack a kept plan may have before a repack brings the families together again.
        public const int RegroupOver = 6;
        static SortedDictionary<string, int> PlacesOf(List<Group> groups, SectionGrid grid) { var p = new SectionPlan { Grid = grid }; foreach (var g in groups) p.Units.AddRange(g.Units); return UnitFamilies.Runs(p); }
        static int Groups_(List<Group> groups, SectionGrid grid) => PlacesOf(groups, grid).Values.Sum();

        // The ways to place what is missing, tried in turn: the one that places most is used, and of those the one whose families stand best together
        // (Apart). While units stand already, the first way that places everything. The two older ways (family by family, spec by spec) are always among them, so a cabinet
        // never costs a unit its place. False when a unit found no room.
        static bool PlaceAll(SectionGrid grid, bool[] taken, List<Group> groups, MiddleUse middle, Dictionary<string, List<CabinetFit.Box>> fitted)
        {
            groups = groups.Where(g => g.Id != GenericGroup).ToList();   // plain shelves take what is left (Pack), after every cabinet
            var t0 = (bool[])taken.Clone(); var had = groups.Select(g => g.Units.ToList()).ToList(); bool fresh = had.All(u => u.Count == 0);
            int want = groups.Sum(g => Math.Max(g.Allocated, g.Units.Count));
            var ways = new List<Func<bool>>();
            if (fresh) foreach (bool wait in new[] { false, true }) for (int o = 0; o < CabinetOrders; o++) { int k = o; bool w = wait; ways.Add(() => PlaceCabinets(grid, taken, groups, middle, k, w, fitted)); }
            ways.Add(() => PlaceFamilies(grid, taken, groups, middle, true)); ways.Add(() => PlaceFamilies(grid, taken, groups, middle, false)); ways.Add(() => PlaceMissing(grid, taken, groups, middle));
            void Put(List<List<PlacedUnit>> u, bool[] t) { Array.Copy(t, taken, t.Length); for (int i = 0; i < groups.Count; i++) { groups[i].Units.Clear(); groups[i].Units.AddRange(u[i]); } }
            int most = -1, apart = 0; List<List<PlacedUnit>> best = null; bool[] bt = null;
            foreach (var way in ways)
            {
                Put(had, t0); way();
                int n = groups.Sum(g => g.Units.Count), a = fresh ? Apart(groups, grid) : 0;
                if (n > most || (n == most && a < apart)) { most = n; apart = a; best = groups.Select(g => g.Units.ToList()).ToList(); bt = (bool[])taken.Clone(); }
                if (!fresh && n >= want) break;
                if (fresh && n >= want && apart <= 4 * groups.Where(g => g.Units.Count > 0).Select(g => UnitFamilies.Of(g.SpecId)).Where(f => f != null).Distinct().Count()) break;   // every family in one place, no metre shared: no later way can be better, and of equals the first is used
            }
            Put(best, bt);
            return most >= want;
        }
        public const int CabinetOrders = 6;
        // How far a placing is from one cabinet a family: the separate groups its families stand in, and the metres of rack that hold more than one family.
        static int Apart(List<Group> groups, SectionGrid grid)
        {
            var at = new Dictionary<(int, int), HashSet<string>>();
            foreach (var g in groups) foreach (var u in g.Units) for (int c = 0; c < u.Wide; c++) { var f = UnitFamilies.Of(g.SpecId); if (f == null) continue; if (!at.TryGetValue((u.Run, u.Col + c), out var h)) at[(u.Run, u.Col + c)] = h = new HashSet<string>(StringComparer.Ordinal); h.Add(f); }
            return 4 * Groups_(groups, grid) + at.Values.Sum(h => h.Count - 1);
        }

        // GROUPED BY FAMILY: the largest family first; within it the floor units, then the largest. A unit goes where it touches most of its own family's
        // units (then most of what is taken or the rack's edge, so no holes are left); the family's first unit goes to the start of the smallest free
        // stretch of rack that holds the whole family, or of the largest there is. Cribs and bins keep to the lean-tos while there is room.
        static bool PlaceFamilies(SectionGrid grid, bool[] taken, List<Group> groups, MiddleUse middle, bool within)
        {
            bool all = true;
            var own = new string[grid.Count];
            void Own(PlacedUnit u, string f) { for (int c = u.Col; c < u.Col + u.Wide; c++) for (int r = u.Row; r < u.Row + u.Tall; r++) own[grid.At(u.Run, c, r).Index] = f; }
            foreach (var g in groups) foreach (var u in g.Units) Own(u, UnitFamilies.Of(g.SpecId));
            var fams = groups.Where(g => g.Allocated > 0 || g.Units.Count > 0).GroupBy(g => UnitFamilies.Of(g.SpecId) ?? "", StringComparer.Ordinal)
                .Select(f => (id: f.Key, groups: f.ToList(), area: f.Sum(g => g.Allocated * g.Spec.Area))).OrderBy(f => f.id == "" ? 1 : 0).ThenByDescending(f => f.area).ThenBy(f => f.id, StringComparer.Ordinal).ToList();
            foreach (var f in fams)
            {
                var todo = new List<(Group g, int o)>();
                foreach (var g in f.groups) for (int o = 0; o < g.Allocated; o++) if (!g.Units.Any(u => u.Ordinal == o)) todo.Add((g, o));
                int left = todo.Sum(t => t.g.Spec.Area);
                foreach (var (g, o) in todo.OrderByDescending(t => t.g.Spec.FloorOnly).ThenByDescending(t => t.g.Spec.Outside).ThenByDescending(t => t.g.Spec.Area).ThenByDescending(t => t.g.Spec.Tall).ThenBy(t => t.g.Id, StringComparer.Ordinal).ThenBy(t => t.o))
                {
                    var at = Best(grid, taken, own, f.id, g.Spec, left, middle, within);
                    left -= g.Spec.Area;
                    if (at == null) { all = false; continue; }
                    var u = NewUnit(g.Spec, o, at.Value.run, at.Value.col, at.Value.row, grid, g.Id);
                    g.Units.Add(u); Mark(grid, taken, u.Run, u.Col, u.Row, u.Wide, u.Tall, true); Own(u, f.id);
                }
            }
            return all;
        }

        // ONE CABINET A FAMILY (CabinetFit): the largest family first. All its cabinets go side by side on one rack, on the shortest free stretch that takes them;
        // no stretch takes them all: as many as the longest one takes, the rest on the next. A cabinet that finds no stretch at all gives its units
        // up to single free places beside their family. False when a unit found none.
        static bool PlaceCabinets(SectionGrid grid, bool[] taken, List<Group> groups, MiddleUse middle, int order, bool wait, Dictionary<string, List<CabinetFit.Box>> fitted)
        {
            // What a rack's own place changes in a fitting is only whether a wall-only unit may stand there, and how many rows it has.
            List<CabinetFit.Box> Fitted(List<(Group g, int o)> items, int run)
            {
                var rk = grid.Runs[run]; string key = (rk.Outside || rk.Name == "left" || rk.Name == "right" ? "w" : "-") + grid.Rows(run) + ":" + string.Join(",", items.Select(x => x.g.SpecId + "#" + x.o));
                if (!fitted.TryGetValue(key, out var b)) fitted[key] = b = CabinetFit.Into(items.Select(x => new CabinetFit.Item { Spec = x.g.Spec, Ordinal = x.o }).ToList(), rk, grid.Rows(run));
                return b;
            }
            bool all = true; var own = new string[grid.Count];
            var fams = groups.Where(g => g.Allocated > 0).GroupBy(g => UnitFamilies.Of(g.SpecId) ?? "", StringComparer.Ordinal).Where(f => f.Key != "")
                .Select(f => (id: f.Key, items: f.SelectMany(g => Enumerable.Range(0, g.Allocated).Select(o => (g, o))).ToList())).OrderByDescending(f => f.items.Sum(x => x.g.Spec.Area)).ThenBy(f => f.id, StringComparer.Ordinal).ToList();
            // Other orders of the families (the same ones every time): the largest first, then with one after another drawn forward.
            if (order > 0 && order < fams.Count) { var x = fams[order]; fams.RemoveAt(order); fams.Insert(0, x); }
            void Set(string id, (Group g, int o) x, int run, int col, int row)
            {
                var u = NewUnit(x.g.Spec, x.o, run, col, row, grid, x.g.Id); x.g.Units.Add(u); Mark(grid, taken, run, col, row, u.Wide, u.Tall, true);
                for (int c = col; c < col + u.Wide; c++) for (int r = row; r < row + u.Tall; r++) own[grid.At(run, c, r).Index] = id;
            }
            // Whole cabinets on the racks of one pass; what found no stretch stays in `todo`.
            void Cabinets(string id, List<(Group g, int o)> todo, int pass)
            {
                while (todo.Count > 0)
                {
                    (int run, int col, int free, int units, List<CabinetFit.Box> boxes, List<(Group g, int o)> can)? best = null;
                    for (int run = 0; run < grid.Runs.Count; run++)
                    {
                        if (PassOf(grid, run, middle) != pass || grid.Rows(run) == 0) continue;
                        var can = todo.Where(x => x.g.Spec.Wide <= grid.Cols(run) && x.g.Spec.Tall <= grid.Rows(run) && x.g.Spec.MayStandOn(grid.Runs[run], 0)).ToList(); if (can.Count == 0) continue;
                        var boxes = Fitted(can, run);
                        for (int c = 0; c < grid.Cols(run); )
                        {
                            if (!ColFree(grid, taken, run, c)) { c++; continue; }
                            int e = c; while (e < grid.Cols(run) && ColFree(grid, taken, run, e)) e++;
                            var fit = new List<CabinetFit.Box>(); int wide = 0, units = 0;
                            foreach (var b in boxes) if (wide + b.Wide <= e - c) { fit.Add(b); wide += b.Wide; units += b.Held.Count; }
                            if (units > 0 && (best == null || units > best.Value.units || (units == best.Value.units && e - c < best.Value.free))) best = (run, c, e - c, units, fit, can);
                            c = e;
                        }
                    }
                    if (best == null) return;
                    var B = best.Value; int at = B.col;
                    foreach (var b in B.boxes) { foreach (var h in b.Held) { Set(id, B.can[h.Item], B.run, at + h.Col, h.Row); todo.Remove(B.can[h.Item]); } at += b.Wide; }
                }
            }
            void Single(string id, List<(Group g, int o)> todo, int upTo)
            {
                int left = todo.Sum(x => x.g.Spec.Area);
                foreach (var x in todo.ToList())
                {
                    var p = Best(grid, taken, own, id, x.g.Spec, left, middle, true, upTo); left -= x.g.Spec.Area;
                    if (p != null) { Set(id, x, p.Value.run, p.Value.col, p.Value.row); todo.Remove(x); }
                }
            }
            // The walls and the lean-tos first: whole cabinets, then single places beside the family for what found no stretch (at once, or when every family has its
            // cabinets). Only what is left after that goes to the middle, there too in whole cabinets first.
            foreach (var f in fams)
            {
                bool outside = f.items.Where(x => x.g.Spec.Outside).Sum(x => x.g.Spec.Area) * 2 > f.items.Sum(x => x.g.Spec.Area);
                foreach (int pass in outside ? new[] { 1, 0 } : new[] { 0, 1 }) Cabinets(f.id, f.items, pass);
                if (!wait) Single(f.id, f.items, 1);
            }
            foreach (var f in fams) Single(f.id, f.items, 1);
            foreach (var f in fams) { Cabinets(f.id, f.items, 2); Single(f.id, f.items, 2); all &= f.items.Count == 0; }
            return all;
        }
        static bool ColFree(SectionGrid grid, bool[] taken, int run, int col) { for (int r = 0; r < grid.Rows(run); r++) if (taken[grid.At(run, col, r).Index]) return false; return true; }

        // The racks to look on, in turn: 0 inside, 1 the lean-tos, 2 the middle when it comes last.
        static int[] Passes(UnitSpec spec, MiddleUse middle) => middle == MiddleUse.Last ? spec.Outside ? new[] { 1, 0, 2 } : new[] { 0, 1, 2 } : spec.Outside ? new[] { 1, 0 } : new[] { 0, 1 };
        static int PassOf(SectionGrid grid, int run, MiddleUse middle) => grid.Runs[run].Outside ? 1 : middle == MiddleUse.Last && InMiddle(grid, run) ? 2 : 0;

        static (int run, int col, int row)? Best(SectionGrid grid, bool[] taken, string[] own, string family, UnitSpec spec, int need, MiddleUse middle, bool within, int upTo = 2)
        {
            foreach (int pass in Passes(spec, middle))
            {
                if (pass > upTo) continue;
                (int run, int col, int row)? best = null; long bestScore = long.MinValue; int[] room = null;
                for (int run = 0; run < grid.Runs.Count; run++)
                {
                    if (PassOf(grid, run, middle) != pass) continue;
                    for (int col = 0; col + spec.Wide <= grid.Cols(run); col++)
                        for (int row = 0; row < grid.Rows(run) && spec.MayStandOn(grid.Runs[run], row); row++)
                        {
                            if (!Free(grid, taken, run, col, row, spec.Wide, spec.Tall)) continue;
                            int mine = 0, snug = 0;
                            void Look(int c, int r) { if (!grid.Has(run, c, r)) { snug++; return; } int i = grid.At(run, c, r).Index; if (!taken[i]) return; snug++; if (family != "" && own[i] == family) mine++; }
                            for (int c = col; c < col + spec.Wide; c++) { Look(c, row - 1); Look(c, row + spec.Tall); }
                            for (int r = row; r < row + spec.Tall; r++) { Look(col - 1, r); Look(col + spec.Wide, r); }
                            long score;
                            // In its own family's cabinet first (a metre that already holds the family), then beside it.
                            bool inside = within && family != "" && Enumerable.Range(col, spec.Wide).All(c => Enumerable.Range(0, grid.Rows(run)).Any(r => own[grid.At(run, c, r).Index] == family));
                            if (mine > 0 || inside) score = 1000000000L + (inside ? 5000000L : 0L) + mine * 100000L + snug * 1000L;
                            else
                            {
                                room = room ?? Room(grid, taken);
                                int free = room[grid.At(run, col, row).Index];
                                score = (free >= need ? 500000L - free * 100L : free * 100L) + snug;
                            }
                            score = score * 1000L - (col * 10 + row);
                            if (score > bestScore) { bestScore = score; best = (run, col, row); }
                        }
                }
                if (best != null) return best;
            }
            return null;
        }
        // For every free section, how many free sections its stretch of rack has (touching by an edge on the same face).
        static int[] Room(SectionGrid grid, bool[] taken)
        {
            var n = new int[grid.Count]; var seen = new bool[grid.Count];
            for (int s = 0; s < grid.Count; s++)
            {
                if (taken[s] || seen[s]) continue;
                var part = new List<int> { s }; seen[s] = true;
                for (int k = 0; k < part.Count; k++)
                {
                    var q = grid.Sections[part[k]];
                    foreach (var (c, r) in new[] { (q.Col + 1, q.Row), (q.Col - 1, q.Row), (q.Col, q.Row + 1), (q.Col, q.Row - 1) })
                        if (grid.Has(q.RunIndex, c, r)) { int i = grid.At(q.RunIndex, c, r).Index; if (!taken[i] && !seen[i]) { seen[i] = true; part.Add(i); } }
                }
                foreach (int i in part) n[i] = part.Count;
            }
            return n;
        }

        // Place the units each group still lacks (ordinals from its count up to its need): floor-only specs first, largest area
        // first, then the tallest, then by id; outside-preferring specs try the lean-to runs first. False when one found no room.
        static bool PlaceMissing(SectionGrid grid, bool[] taken, List<Group> groups, MiddleUse middle)
        {
            bool all = true;
            foreach (var g in Order(groups))
                for (int o = 0; o < g.Allocated; o++)
                {
                    if (g.Units.Any(u => u.Ordinal == o)) continue;
                    var at = FirstFree(grid, taken, g.Spec, middle);
                    if (at == null) { all = false; continue; }
                    var (run, col, row) = at.Value;
                    g.Units.Add(NewUnit(g.Spec, o, run, col, row, grid, g.Id));
                    Mark(grid, taken, run, col, row, g.Spec.Wide, g.Spec.Tall, true);
                }
            return all;
        }

        static (int run, int col, int row)? FirstFree(SectionGrid grid, bool[] taken, UnitSpec spec, MiddleUse middle)
        {
            foreach (int pass in Passes(spec, middle))
                for (int run = 0; run < grid.Runs.Count; run++)
                {
                    if (PassOf(grid, run, middle) != pass) continue;
                    for (int col = 0; col < grid.Cols(run); col++)
                        for (int row = 0; row < grid.Rows(run) && spec.MayStandOn(grid.Runs[run], row); row++)
                            if (grid.Fits(run, col, row, spec.Wide, spec.Tall) && Free(grid, taken, run, col, row, spec.Wide, spec.Tall)) return (run, col, row);
                }
            return null;
        }

        static bool Free(SectionGrid grid, bool[] taken, int run, int col, int row, int wide, int tall)
        {
            if (!grid.Fits(run, col, row, wide, tall)) return false;
            for (int c = col; c < col + wide; c++) for (int r = row; r < row + tall; r++) if (taken[grid.At(run, c, r).Index]) return false;
            return true;
        }
        static void Mark(SectionGrid grid, bool[] taken, int run, int col, int row, int wide, int tall, bool v)
        { for (int c = col; c < col + wide; c++) for (int r = row; r < row + tall; r++) taken[grid.At(run, c, r).Index] = v; }

        static PlacedUnit NewUnit(UnitSpec spec, int ordinal, int run, int col, int row, SectionGrid grid, string group)
        {
            var s = grid.At(run, col, Math.Min(row, grid.Rows(run) - 1));
            float bottom = row >= grid.Rows(run) ? grid.Strips[run].Y0 : s.Cy - s.Sy / 2f;
            return new PlacedUnit { SpecId = spec.Id, Ordinal = ordinal, Run = run, Col = col, Row = row, Wide = spec.Wide, Tall = spec.Tall, Levels = spec.Levels, Pitch = spec.Pitch, SlotH = spec.SlotH, Base = bottom + spec.Lift, Lift = spec.Lift, GroupId = group };
        }
        static PlacedUnit Clone(PlacedUnit u, Group g)
            => new PlacedUnit { SpecId = u.SpecId, Ordinal = u.Ordinal, Run = u.Run, Col = u.Col, Row = u.Row, Wide = u.Wide, Tall = u.Tall, Levels = u.Levels, Pitch = u.Pitch, SlotH = u.SlotH, Base = u.Base, Lift = u.Lift, GroupId = g.Id };

        // Kinds over cells: the most plentiful first when kinds outnumber cells (each at least one cell), the rest of the cells by
        // stacks (largest remainders first, ties by name); the kinds in name order over the cells in unit order. A kind that gets no
        // cell, or no model under the cap, is counted NotShown in its group and its display section.
        static List<PackKind> FillCells(List<PackKind> kinds, UnitSpec spec, List<(PlacedUnit u, int cell)> cells, int density, int modelsPerSlot, ref int modelsLeft, ref int owed, SectionGroup sg, SectionPlan plan, bool overflowToGeneric)
        {
            var t = UnitTypes.Get(spec.Draw);
            var withModel = kinds.Where(k => k.HasModel).ToList();
            int showN = Math.Min(withModel.Count, cells.Count);
            var shown = withModel.OrderByDescending(k => k.Stacks).ThenBy(k => k.Key, StringComparer.Ordinal).Take(showN).ToList();
            var per = Share(shown, cells.Count);
            foreach (var k in shown) per[k.Key] = Math.Min(per[k.Key], Math.Max(1, k.Stacks));   // no place without a stack: such places stood empty between the goods while things lay on the top boards
            // The plain shelves hold what has no cabinet: like beside like there (GoodsSort), by name inside a sort.
            bool plain = spec.Id == SectionCatalogue.Generic || spec.Id == SectionCatalogue.Pigeonholes;
            var ordered = (plain ? shown.OrderBy(GoodsSort.Rank) : shown.OrderBy(k => 0)).ThenBy(k => k.Key, StringComparer.Ordinal).ToList();
            // The same places as ever, but taken along the boards of a rack, not metre by metre: a sort that filled a metre's two boards had another sort beside it on both.
            if (plain) cells = GoodsSort.Along(cells.Take(per.Values.Sum()).ToList(), t.CellsPerLevel);
            int modelsFull = UnitTypes.FullOf(t, modelsPerSlot);
            int ci = 0; var placed = new HashSet<string>(StringComparer.Ordinal);
            foreach (var k in ordered)
            {
                int n = per[k.Key];
                for (int c = 0; c < n && ci < cells.Count; c++, ci++)
                {
                    int stacks = k.Stacks / n + (c < k.Stacks % n ? 1 : 0);
                    if (stacks <= 0) continue;
                    int models = UnitTypes.CopiesOf(t, stacks, density, modelsFull, k.Fullness, k.Prefab, UnitsIn(k.Units, stacks, k.Stacks), k.Worn);
                    // THE CAP IS SHARED OUT: one copy of every kind first, more copies of a kind only from what is over. (The first racks took two and three copies a kind until the cap was
                    // reached, and the kinds after them were left out though their places stood free: 120 copies, 80 places, 32 kinds not shown in a shed.)
                    bool first = c == 0; int may = first ? Math.Max(modelsLeft - (owed - 1), Math.Min(1, modelsLeft)) : modelsLeft - owed;
                    if (models > may) { models = may; plan.Tight = true; }
                    if (models <= 0) break;
                    modelsLeft -= models; if (first) owed--;   // counted when it has its copy: a kind its own rack had none for is asked again on the plain shelves
                    var (u, cell) = cells[ci];
                    u.Cells.Add(new SectionCell { Cell = cell, Key = k.Key, Prefab = k.Prefab, SectionId = k.SectionId, Variant = k.Variant, Models = models, Stacks = stacks, Room = stacks });
                    sg.Models += models; placed.Add(k.Key);
                }
            }
            sg.Shown = placed.Count;
            var unplaced = kinds.Where(k => !placed.Contains(k.Key)).ToList();
            // A kind with a model that found no cell here goes to the generic shelves (returned); one without a model is counted here.
            var toGeneric = overflowToGeneric ? unplaced.Where(k => k.HasModel).ToList() : new List<PackKind>();
            foreach (var k in unplaced) if (!toGeneric.Contains(k)) { sg.NotShown++; plan.SectionNotShown.TryGetValue(k.SectionId ?? "", out int v); plan.SectionNotShown[k.SectionId ?? ""] = v + 1; }
            return toGeneric;
        }

        // The units of `part` of a kind's `all` stacks (rounded up: a place that shows something never stands for nothing).
        public static long UnitsIn(long units, int part, int all) => units <= 0 || all <= 0 ? 0 : (units * Math.Min(part, all) + all - 1) / all;

        public static Dictionary<string, int> Share(List<PackKind> shown, int cells)
        {
            var per = shown.ToDictionary(k => k.Key, k => 1, StringComparer.Ordinal);
            int left = cells - shown.Count;
            long stacks = shown.Sum(k => (long)k.Stacks);
            if (left <= 0 || stacks <= 0) return per;
            var rem = new List<(string key, double frac)>(); int given = 0;
            foreach (var k in shown) { double exact = left * (double)k.Stacks / stacks; int whole = (int)Math.Floor(exact); per[k.Key] += whole; given += whole; rem.Add((k.Key, exact - whole)); }
            foreach (var r in rem.OrderByDescending(r => r.frac).ThenBy(r => r.key, StringComparer.Ordinal)) { if (given >= left) break; per[r.key]++; given++; }
            return per;
        }
    }
}
