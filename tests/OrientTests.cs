// storehouse-r1 Part A: how a shown item copy is turned and scaled in its cell (src/Logic/ShownOrient.cs). the author 12/19
// 05:26Z: "many of the items aren't rotated correctly causing the wood and metal to be perpendicular to the rack they are supposed to
// be on". Footprint axes: a back-rack cell faces yaw 0/180 and its run is along x; a side, island or lean-to cell faces +-90 and its
// run is along z. Unity's Euler(0, yaw, 0) takes the item's x to (cos, 0, -sin) and its z to (sin, 0, cos). No Unity here.
using System;
using StorageStructures.Logic;

static class OrientTests
{
    // The item's horizontal extent in footprint x and z after turning it by `yaw` (independent of ShownOrient's own FootX/FootZ).
    static (float x, float z) Turned(float bx, float bz, float yaw)
    {
        double r = yaw * Math.PI / 180.0, c = Math.Abs(Math.Cos(r)), s = Math.Abs(Math.Sin(r));
        return ((float)(c * bx + s * bz), (float)(s * bx + c * bz));
    }

    static bool RunAlongX(float faceYaw) => Math.Abs(Math.IEEERemainder(faceYaw, 180.0)) < 1e-3;

    public static void Run(Action<bool, string> Check)
    {
        // A log-like look, long in its own z (bounds 0.25 x 0.2 x 1.5 m), on a back-rack bulk cell (1.0 along the run x, 0.5 deep).
        var p = ShownOrient.Fit(0.25f, 0.2f, 1.5f, 1.0f, 0.4f, 0.5f, 0f, 1f);
        var t = Turned(0.25f, 1.5f, p.Yaw);
        Check(t.x > t.z, $"RULE back rack: a look long in its z lies ALONG the run (x), not across the shelf (yaw {p.Yaw}, footprint {t.x:F2} x {t.z:F2})");
        Check(Math.Abs(p.Scale - 1.0f / 1.5f) < 1e-3f, $"back rack: scaled so its length fills the cell's run (scale {p.Scale:F3}, want 0.667)");

        // The same look on a side-wall / lean-to cell facing +90 (run along z: 0.5 deep in x, 1.0 along z).
        p = ShownOrient.Fit(0.25f, 0.2f, 1.5f, 0.5f, 0.4f, 1.0f, 90f, 1f);
        t = Turned(0.25f, 1.5f, p.Yaw);
        Check(t.z > t.x, $"RULE side rack +90: a look long in its z lies along the run (z) (yaw {p.Yaw}, footprint {t.x:F2} x {t.z:F2})");
        Check(t.x * p.Scale <= 0.5f + 1e-4f && t.z * p.Scale <= 1.0f + 1e-4f, $"RULE side rack +90: the turned, scaled look stays inside the cell ({t.x * p.Scale:F2} x {t.z * p.Scale:F2} in 0.50 x 1.00)");

        // A look long in its x (a bar lying along x) facing -90: already along the run when turned by the facing alone.
        p = ShownOrient.Fit(1.2f, 0.15f, 0.3f, 0.5f, 0.4f, 1.0f, -90f, 1f);
        t = Turned(1.2f, 0.3f, p.Yaw);
        Check(t.z > t.x && Math.Abs(Math.IEEERemainder(p.Yaw - (-90f), 360.0)) < 1e-3, $"side rack -90: a look long in its x keeps the facing yaw (yaw {p.Yaw})");

        // A square look keeps the facing (no needless quarter turn), so round things still face the walkway as before.
        p = ShownOrient.Fit(0.3f, 0.2f, 0.3f, 0.5f, 0.5f, 0.5f, 180f, 1f);
        Check(Math.Abs(Math.IEEERemainder(p.Yaw - 180f, 360.0)) < 1e-3, $"a square look keeps the facing yaw 180 (got {p.Yaw})");

        // Never above maxScale (a tiny look in a big cell is not blown up).
        p = ShownOrient.Fit(0.1f, 0.1f, 0.2f, 1.0f, 0.5f, 0.5f, 0f, 1f);
        Check(p.Scale <= 1f + 1e-6f, $"RULE scale capped at maxScale 1 (got {p.Scale:F2})");

        // Copies of a lying log: side by side across its length, so each keeps the cell's whole run.
        var lg = ShownOrient.Fit(0.25f, 0.2f, 1.5f, 1.0f, 0.4f, 0.5f, 0f, 1f);
        Check(!ShownOrient.GridAlongX(1.0f, 0.5f, lg), "RULE back rack: copies of a log lying along x are spread across the depth (z), not cut along the run");
        lg = ShownOrient.Fit(0.25f, 0.2f, 1.5f, 0.5f, 0.4f, 1.0f, 90f, 1f);
        Check(ShownOrient.GridAlongX(0.5f, 1.0f, lg), "RULE side rack: copies of a log lying along z are spread across x");
        var sq = ShownOrient.Fit(0.3f, 0.2f, 0.3f, 1.0f, 0.4f, 0.5f, 0f, 1f);
        Check(ShownOrient.GridAlongX(1.0f, 0.5f, sq) && !ShownOrient.GridAlongX(0.5f, 1.0f, sq), "a square look: the grid follows the cell's longer side, as before");

        // Property over sizes, facings and cells: inside the cell, and the longer side along the run (ties: either).
        int bad = 0, badFit = 0, n = 0;
        float[] faces = { 0f, 180f, 90f, -90f };
        float[] dims = { 0.1f, 0.3f, 0.7f, 1.5f };
        foreach (float f in faces)
            foreach (float bx in dims) foreach (float bz in dims) foreach (float by in new[] { 0.1f, 0.6f })
                    {
                        bool ax = RunAlongX(f);
                        float sx = ax ? 1.0f : 0.5f, sz = ax ? 0.5f : 1.0f, sy = 0.45f;
                        var q = ShownOrient.Fit(bx, by, bz, sx, sy, sz, f, 1f);
                        var tt = Turned(bx, bz, q.Yaw);
                        n++;
                        if (Math.Abs(bx - bz) > 1e-4f && (ax ? tt.x < tt.z : tt.z < tt.x)) bad++;
                        if (tt.x * q.Scale > sx + 1e-4f || tt.z * q.Scale > sz + 1e-4f || by * q.Scale > sy + 1e-4f) badFit++;
                    }
        Check(bad == 0, $"RULE {n} poses: the longer horizontal side always lies along the run ({bad} across)");
        Check(badFit == 0, $"RULE {n} poses: every turned, scaled look fits its cell ({badFit} poke out)");
    }
}
