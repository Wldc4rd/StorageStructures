// 0.9.0. The "Shown" load part (LoadReport Part.Shown): at start-up the runs of all three sizes are computed and checked
// under Guard.Run, so a fault in the layout numbers is ONE ERROR line in the self-check and the shown units are left out, while
// Prefabs, Size and the rest load as before and every building works as storage. IndexBinding asks `Ok` before attaching a presenter.
// Round 2: the runs are inside racks + outside lean-tos (ShelfLayout.Runs); the furniture of every unit type on every bay is checked
// against the footprint (inside) or the footprint widened by LeanDepth (outside); nothing physical is built from this any more
// (no rack colliders; Models.cs builds neither racks nor their boxes). Everything shown is made at run time per building by
// ShelfPresenter from the plan, client only.
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Logic;

namespace StorageStructures.Display
{
    public static class ShownPart
    {
        public sealed class Runs
        {
            public List<Rack> All;                  // inside first, then lean-left, lean-right
            public List<SlotPlace> Places;
            public List<ShelfLayout.BayInfo> Bays;
            public PartBox RoofLeft, RoofRight;     // the lean-to roof strips
            public int InsideBays, OutsideBays, InsideSlots, OutsideSlots;
            public List<Mount> Mounts;              // wow-r1 step 3: the gable mounts (trophies), in filling order
            public List<Segment> Segments;          // wow-r1 step 4: the rafter bundle segments (wood), in filling order
            public List<PartBox> Ties;              // wow-r1 step 4: the tie beams the bundles lie on
            public List<Hook> Hooks;                // wow-r1 step 5: hooks under the ties (produce, seeds), in filling order
            public List<LampPlace> Lamps;           // real-r1 step 4: the interior lanterns' places
            public float TopShelfLid;
        }

        static readonly Dictionary<Size, Runs> cache = new Dictionary<Size, Runs>();

        public static bool Ok => Guard.Report.Ok(Part.Shown);

        public static void Prepare()
        {
            cache.Clear();
            foreach (var d in Settings.Sizes)
            {
                var all = ShelfLayout.Runs(d.Size, d.W, d.H, d.D);
                var r = new Runs
                {
                    All = all, Places = ShelfLayout.Places(all), Bays = ShelfLayout.BayInfos(all),
                    RoofLeft = ShelfLayout.OutsideRoof(d.Size, d.W, d.H, d.D, -1), RoofRight = ShelfLayout.OutsideRoof(d.Size, d.W, d.H, d.D, 1),
                };
                // wow-r1: the extra places. The inside racks' top slot lid bounds the mounts and the ties from below.
                int levels = ShelfLayout.Levels(d.W, d.H);
                r.TopShelfLid = ShelfLayout.LevelY(levels - 1) + ShelfLayout.SlotH;
                r.Mounts = GableMounts.For(d.Size, d.W, d.H, d.D, r.TopShelfLid);
                r.Segments = RafterPlan.Segments(d.Size, d.W, d.H, d.D, r.TopShelfLid);
                r.Ties = RafterPlan.Ties(d.Size, d.W, d.H, d.D, r.TopShelfLid);
                r.Hooks = HookPlan.Hooks(d.Size, d.W, d.H, d.D, r.TopShelfLid);
                r.Lamps = LightPlan.For(d.Size, d.W, d.H, d.D, r.TopShelfLid);
                var inside = all.Where(x => !x.Outside).ToList();
                var outside = all.Where(x => x.Outside).ToList();
                r.InsideBays = ShelfLayout.Bays(inside); r.OutsideBays = ShelfLayout.Bays(outside);
                r.InsideSlots = ShelfLayout.Slots(inside); r.OutsideSlots = ShelfLayout.Slots(outside);
                if (inside.Count == 0 || r.Places.Count == 0 || r.Places.Count != ShelfLayout.Slots(all)) throw new System.InvalidOperationException($"{d.Prefab} runs: no slots");
                if (ShelfLayout.NarrowestAisle(inside) < ShelfLayout.MinAisle || inside.Any(x => ShelfLayout.InEntry(x, d.Size, d.D)))
                    throw new System.InvalidOperationException($"{d.Prefab} runs: a walkway is blocked");
                // Every unit type's furniture on every bay: inside within the footprint, outside within W + 2 x LeanDepth.
                var st = Layout.StyleOf(d.Size);
                var inParts = new List<PartBox>(); var outParts = new List<PartBox> { r.RoofLeft, r.RoofRight };
                foreach (var b in r.Bays)
                {
                    var run = all[b.RackIndex];
                    int bayInRun = b.Bay - r.Bays.First(x => x.RackIndex == b.RackIndex).Bay;
                    foreach (var t in UnitTypes.All) (b.Outside ? outParts : inParts).AddRange(UnitTypes.BayParts(t, run, bayInRun, st));
                }
                // wow-r1: the mount boards (inside ones within the footprint; the front ones within the roof overhang) and the ties.
                var frontParts = new List<PartBox>();
                foreach (var m in r.Mounts) { var to = m.Outside ? frontParts : inParts; to.Add(GableMounts.Board(m)); if (GableMounts.Cleat(d.Size, m) is PartBox cl) to.Add(cl); }
                inParts.AddRange(r.Ties);
                foreach (var k in r.Hooks) inParts.Add(HookPlan.Peg(k, st));
                foreach (var l in r.Lamps) inParts.Add(LightPlan.Peg(l, st));
                var errs = Layout.Check(inParts, d.W, d.H, d.D).Concat(ShelfLayout.CheckOutside(outParts, d.W, d.H, d.D)).Concat(Layout.Check(frontParts, d.W, d.H, d.D + 2f * Layout.Overhang))
                    .Where(e => !e.StartsWith("duplicate") && !e.Contains("parts > budget")).ToList();
                if (errs.Count > 0) throw new System.InvalidOperationException($"{d.Prefab} unit furniture: {errs[0]}");
                float eave = Layout.Eave(d.W, d.H);
                foreach (var p in r.Places)
                    if (p.Cy + p.Sy / 2f > eave + 1e-3f || System.Math.Abs(p.Cx) > d.W / 2f + ShelfLayout.LeanDepth + Layout.RackBack(d.Size) + 1e-3f || System.Math.Abs(p.Cz) > d.D / 2f)
                        throw new System.InvalidOperationException($"{d.Prefab} runs: slot {p.Index} outside the shell and lean-tos");
                cache[d.Size] = r;
            }
            Plugin.Log.LogInfo("Shown contents: runs ready: " + string.Join("; ", cache.Select(kv => $"{kv.Key} {kv.Value.InsideBays}+{kv.Value.OutsideBays} bays, {kv.Value.InsideSlots}+{kv.Value.OutsideSlots} slots (inside+outside), {kv.Value.Mounts.Count} gable mounts, {kv.Value.Segments.Count} rafter segments, {kv.Value.Hooks.Count} hooks")) + ".");
        }

        public static bool TryGet(Size s, out Runs runs)
        {
            if (Ok && cache.TryGetValue(s, out runs)) return true;
            runs = null;
            return false;
        }
    }
}
