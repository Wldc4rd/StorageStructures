// 0.6.2: checks of src/Logic/CratePlan.cs, where sstruct_evacuate lays its crates. At 27e08d4 (0.6.1) the crates were laid
// at the building's own position in world axes (inside the solid shell); these lines were red against that arithmetic first.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Logic;

static class CrateTests
{
    static readonly (Size s, float w, float d)[] Sizes = { (Size.Shed, 4, 4), (Size.Storehouse, 6, 8), (Size.Warehouse, 10, 12) };
    static readonly float[] Yaws = { 0f, 90f, 180f, 37f };
    static readonly int[] Counts = { 1, 4, 5, 60 };
    const float MinClear = 1.0f, MinApart = 1.2f;

    // World offset -> the building's own frame (inverse of Unity's Ry(yaw), the same turn Layout.Corners applies).
    static (float x, float z) Local(CrateSpot c, float yawDeg)
    {
        double a = yawDeg * Math.PI / 180.0, cy = Math.Cos(a), sy = Math.Sin(a);
        return ((float)(c.X * cy - c.Z * sy), (float)(c.X * sy + c.Z * cy));
    }

    // Problems with a plan, empty when sound: every centre at least MinClear outside the footprint rectangle, on the door (+z)
    // side, at Lift height, and no two closer than MinApart.
    public static List<string> Problems(List<CrateSpot> L, float w, float d, float yawDeg, int count)
    {
        var errs = new List<string>();
        const float eps = 1e-3f;
        if (L.Count != count) errs.Add($"{L.Count} spots for {count} crates");
        for (int i = 0; i < L.Count; i++)
        {
            var (x, z) = Local(L[i], yawDeg);
            float outside = Math.Max(Math.Abs(x) - w / 2f, Math.Abs(z) - d / 2f);
            if (outside < MinClear - eps) errs.Add($"crate {i} at {L[i]} (local {x:F2},{z:F2}) is only {outside:F2} m outside the {w}x{d} footprint");
            if (z < d / 2f + MinClear - eps) errs.Add($"crate {i} at {L[i]} (local {x:F2},{z:F2}) is not {MinClear} m beyond the door (+z) face");
            if (Math.Abs(L[i].Y - CratePlan.Lift) > eps) errs.Add($"crate {i} height {L[i].Y:F2} is not {CratePlan.Lift}");
            for (int j = 0; j < i; j++)
            {
                float dx = L[i].X - L[j].X, dz = L[i].Z - L[j].Z, dist = (float)Math.Sqrt(dx * dx + dz * dz);
                if (dist < MinApart - eps) errs.Add($"crates {j} and {i} are {dist:F2} m apart");
            }
        }
        return errs;
    }

    public static void Run(Action<bool, string> Check)
    {
        foreach (var (s, w, d) in Sizes)
            foreach (var yaw in Yaws)
                foreach (var n in Counts)
                {
                    var L = CratePlan.Positions(w, d, yaw, n);
                    var errs = Problems(L, w, d, yaw, n);
                    foreach (var e in errs.Take(2)) System.Console.WriteLine($"  {s} yaw {yaw} x{n}: {e}");
                    Check(errs.Count == 0, $"RULE crates {s} ({w}x{d}) yaw {yaw} x{n}: every crate >= {MinClear} m outside the footprint, on the door side, >= {MinApart} m apart, at +{CratePlan.Lift}");
                }
        // Shape: at most PerRow per row, rows going away from the building, the row centred on the door.
        var p = CratePlan.Positions(4, 4, 0, 5);
        Check(p.Take(4).All(c => Math.Abs(c.Z - p[0].Z) < 1e-3f) && p[4].Z > p[0].Z + 1f && Math.Abs(p.Take(4).Average(c => c.X)) < 1e-3f && Math.Abs(p[4].X) < 1e-3f,
            "RULE crates: 5 crates = a row of 4 centred on the door and a 5th in a further row, also centred");
        var big = CratePlan.Positions(10, 12, 0, 60);
        Check(big.Select(c => (float)Math.Round(c.Z, 3)).Distinct().Count() == 15 && big.All(c => Math.Abs(c.X) <= 1.5f * CratePlan.Spacing + 1e-3f), "RULE crates: 60 crates = 15 rows of 4, no row wider than 4");
        // Rotation really turns the pattern: yaw 90 puts the door side on world +x, 180 on -z.
        var r90 = CratePlan.Positions(4, 4, 90, 1)[0]; var r180 = CratePlan.Positions(4, 4, 180, 1)[0];
        Check(r90.X > 3f && Math.Abs(r90.Z) < 1e-3f && r180.Z < -3f && Math.Abs(r180.X) < 1e-3f, $"crates: yaw 90 -> +x side ({r90}), yaw 180 -> -z side ({r180})");
        Check(CratePlan.Positions(4, 4, 0, 0).Count == 0, "crates: no crates, no spots");
        // Negative controls: Problems catches what it claims to.
        var inside = new List<CrateSpot> { new CrateSpot { X = 0f, Y = 0.3f, Z = 0f } };
        var back = new List<CrateSpot> { new CrateSpot { X = 0f, Y = 0.3f, Z = -4f } };
        var close = new List<CrateSpot> { new CrateSpot { X = 0f, Y = 0.3f, Z = 4f }, new CrateSpot { X = 0.5f, Y = 0.3f, Z = 4f } };
        Check(Problems(inside, 4, 4, 0, 1).Any(e => e.Contains("outside")) && Problems(back, 4, 4, 0, 1).Any(e => e.Contains("door")) && Problems(close, 4, 4, 0, 2).Any(e => e.Contains("apart")),
            "crate check: catches a crate inside, one behind the building and two too close");
    }
}
