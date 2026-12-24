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
        Natural(Check);
        Hung(Check);
    }

    // real-r1 step 3: orientation rules. Hung: the longest axis goes vertical (pitch for z, roll for x, none for y), the fit uses the
    // turned extents, never above natural size; lying and standing poses keep pitch and roll 0; the rules are named as data.
    static void Hung(Action<bool, string> Check)
    {
        var p = ShownOrient.FitHung(0.1f, 0.1f, 0.5f, 0.35f, 0.35f, 0.35f, 0f);   // long in its z (a carrot lying along z in its prefab)
        Check(Math.Abs(p.Pitch - 90f) < 1e-4f && p.Roll == 0f && Math.Abs(p.Height - 0.5f) < 1e-4f && Math.Abs(p.Scale - 0.7f) < 1e-3f,
            $"RULE hung: a look long in its z is pitched 90 so it hangs lengthwise (pitch {p.Pitch}, height {p.Height:F2}, scale {p.Scale:F2} = 0.35 / 0.5)");
        p = ShownOrient.FitHung(0.6f, 0.1f, 0.1f, 0.35f, 0.35f, 0.35f, 30f);     // long in its x
        Check(p.Pitch == 0f && Math.Abs(p.Roll - 90f) < 1e-4f && Math.Abs(p.Height - 0.6f) < 1e-4f && Math.Abs(p.Yaw - 30f) < 1e-4f,
            $"RULE hung: a look long in its x is rolled 90 (roll {p.Roll}); the given yaw is kept ({p.Yaw})");
        p = ShownOrient.FitHung(0.1f, 0.4f, 0.1f, 0.35f, 0.35f, 0.35f, 0f);      // already tall
        Check(p.Pitch == 0f && p.Roll == 0f && Math.Abs(p.Height - 0.4f) < 1e-4f, "RULE hung: a look already tallest in its y is not turned");
        p = ShownOrient.FitHung(0.3f, 0.3f, 0.3f, 0.35f, 0.35f, 0.35f, 0f);      // a cube
        Check(p.Pitch == 0f && p.Roll == 0f && Math.Abs(p.Scale - 1f) < 1e-6f, "RULE hung: a square look is not turned and stays at natural size");
        // Property: the turned extents fit the box; the scale never above 1; the vertical extent is the longest side.
        int bad = 0, n = 0;
        float[] dims = { 0.05f, 0.2f, 0.5f, 1.2f };
        foreach (float bx in dims) foreach (float by in dims) foreach (float bz in dims) foreach (float yaw in new[] { 0f, 45f, 120f })
        {
            n++;
            var q = ShownOrient.FitHung(bx, by, bz, 0.35f, 0.35f, 0.35f, yaw);
            float longest = Math.Max(bx, Math.Max(by, bz));
            if (Math.Abs(q.Height - longest) > 1e-4f) bad++;
            if (q.Scale > 1f + 1e-6f || q.Height * q.Scale > 0.35f + 1e-4f || q.FootX * q.Scale > 0.35f + 1e-4f || q.FootZ * q.Scale > 0.35f + 1e-4f) bad++;
            if ((q.Pitch != 0f && q.Roll != 0f)) bad++;
        }
        Check(bad == 0, $"RULE hung: {n} looks: the longest side hangs vertical, the turned look fits the box at scale <= 1, never both a pitch and a roll ({bad} bad)");
        var lying = ShownOrient.Fit(0.25f, 0.2f, 1.5f, 1.0f, 0.4f, 0.5f, 0f, 1f);
        Check(lying.Pitch == 0f && lying.Roll == 0f && Math.Abs(lying.Height - 0.2f) < 1e-4f, "RULE lying / standing: Fit never pitches or rolls (a log lies as its prefab lies; a bottle stands as its prefab stands)");
        Check(ShownOrient.RuleLying.StartsWith("lying: longest horizontal side along the run") && ShownOrient.RuleStanding.StartsWith("standing: yaw only") && ShownOrient.RuleHung.StartsWith("hung: longest axis vertical") && ShownOrient.RuleMounted.StartsWith("mounted: faces +z"),
            "orientation rules named as data: lying, standing, hung, mounted");
        // Mounted: every gable mount faces +z (into the room from the back gable; out over the door).
        bool faces = true;
        foreach (var (s, w, h, d, top) in UnitTests.Sizes) foreach (var m in GableMounts.For(s, w, h, d, ShelfLayout.LevelY(ShelfLayout.Levels(w, h) - 1) + ShelfLayout.SlotH)) if (m.Yaw != 0f) faces = false;
        Check(faces, "RULE mounted: every gable mount's trophy faces +z (yaw 0), upright");
    }

    // real-r1 step 1: NATURAL SIZE. A copy is never drawn larger than the ground model (scale 1 = the quality-1 drop prefab, whose
    // root scale the game sets to exactly 1: decomp/ItemDrop.cs 1852), whatever a caller asks; the presenter's Build has no scale
    // argument any more (source pin); the dev size log gives one line per kind, capped.
    static void Natural(Action<bool, string> Check)
    {
        Check(Math.Abs(ShownOrient.MaxNatural - 1f) < 1e-6f, "RULE natural size: MaxNatural is 1 (the ground model at quality 1)");
        // A tiny look in a huge box with a caller asking for 10x: still 1.
        var p = ShownOrient.Fit(0.05f, 0.05f, 0.05f, 2f, 2f, 2f, 0f, 10f);
        Check(p.Scale <= 1f + 1e-6f, $"RULE natural size: a caller asking maxScale 10 still gets at most 1 (got {p.Scale:F2})");
        int over = 0, n = 0;
        foreach (float ms in new[] { 0.5f, 1f, 1.5f, 4f, float.MaxValue })
            foreach (float b in new[] { 0.02f, 0.1f, 0.4f, 1f })
                foreach (float box in new[] { 0.3f, 0.5f, 1f, 3f })
                    foreach (float yaw in new[] { 0f, 90f, 180f, -90f })
                    {
                        n++;
                        var q = ShownOrient.Fit(b, b * 0.7f, b * 1.3f, box, box, box, yaw, ms);
                        if (q.Scale > 1f + 1e-6f) over++;
                        if (ms < 1f && q.Scale > ms + 1e-6f) over++;   // a smaller cap is still honoured
                    }
        Check(over == 0, $"RULE natural size: {n} fits, none above 1 and none above a smaller cap ({over} over)");
        // Source pin: ItemLook.Build fits with MaxNatural and no call site in the presenter passes a scale of its own.
        string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../src/Display/"));
        if (System.IO.File.Exists(root + "ItemLook.cs") && System.IO.File.Exists(root + "ShelfPresenter.cs"))
        {
            string look = System.IO.File.ReadAllText(root + "ItemLook.cs"), pres = System.IO.File.ReadAllText(root + "ShelfPresenter.cs");
            Check(look.Contains(": ShownOrient.AtPlace(B.size.x") && System.IO.File.ReadAllText(root + "../Logic/ShownOrient.cs").Contains(": Fit(bx, by, bz, c.x, c.y, c.z, faceYaw, MaxNatural);") && look.Contains("public int Build(Transform parent, Vector3 boxSize, float yaw, int variant, string place, bool hang = false, bool face = false, bool onEdge = false)"),
                "RULE natural size: ItemLook.Build fits with ShownOrient.MaxNatural and takes no scale argument");
            int calls = 0, withScale = 0;
            foreach (var line in pres.Split('\n'))
                if (line.Contains("look.Build(")) { calls++; if (System.Text.RegularExpressions.Regex.IsMatch(line, @"look\.Build\([^;]*,\s*1f\s*,")) withScale++; }
            Check(calls >= 6 && withScale == 0, $"RULE natural size: every presenter Build call ({calls}) names its place type and passes no scale ({withScale} with)");
        }
        else System.Console.WriteLine("  (skip: src/Display not found for the source pin)");
        // The dev size log: one line per kind, capped, invariant text.
        var seen = new System.Collections.Generic.HashSet<string>();
        Check(SizeLog.Take(seen, "Raspberry") && !SizeLog.Take(seen, "Raspberry") && SizeLog.Take(seen, "Carrot") && !SizeLog.Take(seen, null) && !SizeLog.Take(null, "x"),
            "size log: a kind is logged once; null or no set never");
        for (int i = 0; i < SizeLog.Cap + 10; i++) SizeLog.Take(seen, "k" + i);
        Check(seen.Count == SizeLog.Cap && !SizeLog.Take(seen, "one more"), $"RULE size log: capped at {SizeLog.Cap} kinds a session");
        string l = SizeLog.Line("Raspberry", 0.2345f, 0.1f, 0.3f, 0.35f, 0.4f, 0.35f, 1f, "hook");
        Check(l == "Shown size: Raspberry measures 0.235 x 0.100 x 0.300 m (x/y/z, ground model at quality 1); fitted into 0.35 x 0.40 x 0.35 m at scale 1.000 on a hook.", "size log line: prefab, bounds, box, scale, place (invariant): " + l);
    }
}
