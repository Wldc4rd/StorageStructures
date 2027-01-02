// FAMILIES OF UNITS, as pure logic (no Unity; tests/R13Tests.cs). The packer places units family by family, each next to its own kind, so all the metal
// stands together, all the weapons, all the idols. Of(spec) names the family; Runs counts how many separate groups a family stands in: the
// measure the grouping is judged by (1 = all together). Two sections touch when they share an edge on the same face of a rack.
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageStructures.Logic
{
    public static class UnitFamilies
    {
        static readonly (string family, string[] specs)[] table =
        {
            ("raw", new[] { SectionCatalogue.TimberCrib, SectionCatalogue.OreBin, StoreUnits.Bunker }),
            ("metal", new[] { StoreUnits.Pallet, SectionCatalogue.MetalRack, StoreUnits.Smith }),
            ("weapons", new[] { SectionCatalogue.WeaponStand, StoreUnits.ToolWall, WornUnits.BigWall, WornUnits.WeaponWall, WornUnits.WideWall, WornUnits.LongRack, WornUnits.LongWall, WornUnits.LongWall4, WornUnits.LongWall6, WornUnits.GreatWall, WornUnits.BigStand, WornUnits.ShieldRack, WornUnits.WidePeg, WornUnits.ToolWall }),
            ("ammunition", new[] { StoreUnits.Fletcher, StoreUnits.BoltCrate, StoreUnits.BombCrate, SectionCatalogue.Quivers }),
            ("armour", new[] { SectionCatalogue.Dresser, StoreUnits.ArmourCab, WornUnits.HelmShelf, WornUnits.HelmWide }),
            ("jewellery", new[] { StoreUnits.Hoard, StoreUnits.Casket, SectionCatalogue.Tray, SectionCatalogue.TrayShelf, WornUnits.TrinketBoard, WornUnits.RingTray }),
            ("papers", new[] { SectionCatalogue.ScrollRack }),
            ("food", new[] { SectionCatalogue.Larder, StoreUnits.Pantry, StoreUnits.Brewer, SectionCatalogue.FoodBoard, SectionCatalogue.MeatRail, SectionCatalogue.ProduceCrate, SectionCatalogue.Bottles }),
            ("craft goods", new[] { StoreUnits.Ossuary, StoreUnits.Cooper, StoreUnits.Apothecary, StoreUnits.Ember, StoreUnits.ClothRack, SectionCatalogue.HideRack, SectionCatalogue.TubStack }),
            ("idols", new[] { StoreUnits.IdolCab }),
            ("trophies", new[] { StoreUnits.TrophyBoard }),
        };
        static readonly Dictionary<string, string> bySpec = table.SelectMany(t => t.specs.Select(s => (s, t.family))).ToDictionary(x => x.s, x => x.family, StringComparer.Ordinal);

        // The family of a spec; a spec of no family is its own; the plain shelf and the pigeonholes, which hold goods of any sort, have none (null).
        public static string Of(string specId) => specId == null || specId == SectionCatalogue.Generic || specId == SectionCatalogue.Pigeonholes ? null : bySpec.TryGetValue(specId, out var f) ? f : specId;

        // Per family: how many separate groups its placed units stand in.
        public static SortedDictionary<string, int> Runs(SectionPlan plan)
        {
            var at = new Dictionary<(int run, int col, int row), string>();
            foreach (var u in plan.Units) { var f = u.Strip ? null : Of(u.SpecId); if (f == null) continue; for (int c = 0; c < u.Wide; c++) for (int r = 0; r < u.Tall; r++) at[(u.Run, u.Col + c, u.Row + r)] = f; }
            var n = new SortedDictionary<string, int>(StringComparer.Ordinal); var seen = new HashSet<(int, int, int)>();
            foreach (var kv in at)
            {
                if (!seen.Add(kv.Key)) continue;
                n.TryGetValue(kv.Value, out int k); n[kv.Value] = k + 1;
                var q = new Queue<(int run, int col, int row)>(); q.Enqueue(kv.Key);
                while (q.Count > 0)
                {
                    var (run, col, row) = q.Dequeue();
                    foreach (var o in new[] { (run, col + 1, row), (run, col - 1, row), (run, col, row + 1), (run, col, row - 1) }) if (at.TryGetValue(o, out var f) && f == kv.Value && seen.Add(o)) q.Enqueue(o);
                }
            }
            return n;
        }
        public static int Total(SectionPlan plan) => Runs(plan).Values.Sum();
    }
}
