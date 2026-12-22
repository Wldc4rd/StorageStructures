// real-r3 step 4: lights, third look. Every aisle of every size has a lantern hanging IN IT within LightPlan.ReachTarget of every
// point of its centre line (at 1 m), lanterns at head height or above, the count per size pinned, never fewer than round 2's, bounded.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Logic;

static class LightTests
{
    static float Lid(float w, float h) => ShelfLayout.LevelY(ShelfLayout.Levels(w, h) - 1) + ShelfLayout.SlotH;
    public static readonly Dictionary<Size, int> Want = new Dictionary<Size, int> { [Size.Shed] = 2, [Size.Storehouse] = 3, [Size.Warehouse] = 7 };

    public static void Run(Action<bool, string> Check)
    {
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            float lid = Lid(w, h);
            var L = LightPlan.For(s, w, h, d, lid);
            var racks = ShelfLayout.Racks(s, w, h, d);
            Check(L.Count == Want[s], $"RULE light count {s}: {Want[s]} lanterns (got {L.Count}: {string.Join("; ", L.Select(p => $"({p.Cx:F2},{p.Cz:F2})"))})");
            Check(L.All(p => p.Cy - p.Sy / 2f >= Layout.FloorT + HookPlan.HeadClear - 1e-3f), $"RULE light height {s}: every lantern's bottom at head height or above ({HookPlan.HeadClear} m)");
            if (L.All(p => p.Wall)) { Check(s == Size.Shed, $"light {s}: only the shed uses wall lamps (ties too low)"); continue; }
            var pts = LightPlan.AislePoints(racks, w, d);
            int dark = 0; string first = null;
            foreach (var p in pts) if (!L.Any(l => LightPlan.Covers(l, p, racks, w))) { dark++; first ??= $"({p.x:F2}, {p.z:F2})"; }
            Check(pts.Count > 20 && dark == 0, $"RULE light coverage {s}: every aisle point ({pts.Count}, every {LightPlan.Sample} m) has a lantern in its own aisle within {LightPlan.ReachTarget} m ({dark} dark{(first == null ? "" : ", first " + first)})");
            // Round 2's zigzag failed this rule (the reason for the change), and the reach rule stays under the light's range.
            var old = LightPlan.Round2For(s, w, h, d, lid);
            int oldDark = pts.Count(p => !old.Any(l => LightPlan.Covers(l, p, racks, w)));
            System.Console.WriteLine($"  light {s}: round 2's {old.Count} leave {oldDark} of {pts.Count} aisle points dark; now {L.Count} leave 0");
        }
        Check(LightPlan.ReachTarget < LightPlan.Range && LightPlan.MaxLamps <= 12 && LightPlan.Intensity < 2f, "RULE light cost: reach inside the range, at most 12 per building, intensity under 2");
        // Covers: a lantern over the next aisle (a rack between) does not light this one even when it is near.
        var wr = ShelfLayout.Racks(Size.Warehouse, 10, 6, 12);
        var near = new LampPlace { Cx = 3.38f, Cy = 3.45f, Cz = 0f, Sx = 0.22f, Sy = 0.3f, Sz = 0.22f };
        Check(!LightPlan.Covers(near, (0f, 0f), wr, 10f) && LightPlan.Covers(new LampPlace { Cx = 0f, Cy = 3.45f, Cz = 2f, Sx = 0.22f, Sy = 0.3f, Sz = 0.22f }, (0f, 0f), wr, 10f),
            "RULE light coverage: a lantern over the next aisle (a rack between) does not count; one in the same aisle 2 m along does");
        // A lantern over an island's run (x -2.3, z 2) and a point in the open front (0, 4.5, past the islands' end at 3.7): the same
        // gap at the point, 4.2 m apart, but the island's shelves stand between: not lit.
        var overIsland = new LampPlace { Cx = -2.3f, Cy = 3.45f, Cz = 2f, Sx = 0.22f, Sy = 0.3f, Sz = 0.22f };
        Check(!LightPlan.Covers(overIsland, (0f, 4.5f), wr, 10f), "RULE light coverage: a lantern with a rack's run between it and the point (along z) does not count");
    }
}
