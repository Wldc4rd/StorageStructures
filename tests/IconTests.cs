// 0.8.4: checks of src/Logic/IconRules.cs, the pure part of the hammer-menu pictures (view angle per building, how much of
// Jotunn's render frame each building fills, which faces the camera sees, and the fallback outcome when the render gives nothing).
using System;
using System.Linq;
using StorageStructures.Logic;

static class IconTests
{
    static readonly (string n, float w, float h, float d)[] Sizes = { ("shed", 4, 3, 4), ("storehouse", 6, 4, 8), ("warehouse", 10, 6, 12) };

    public static void Run(Action<bool, string> Check)
    {
        // Silhouette = the axis-aligned extent of the rotated footprint box as the render camera sees it (x across, y up).
        var (sw, sh) = IconRules.Silhouette(4, 3, 4, 0, 0);
        Check(Math.Abs(sw - 4) < 1e-3 && Math.Abs(sh - 3) < 1e-3, "silhouette: unrotated box shows its width and height");
        (sw, sh) = IconRules.Silhouette(4, 3, 4, 0, 90);
        Check(Math.Abs(sw - 4) < 1e-3 && Math.Abs(sh - 3) < 1e-3, "silhouette: turned a quarter, a square box shows its depth as width");
        (sw, sh) = IconRules.Silhouette(6, 4, 8, 0, 90);
        Check(Math.Abs(sw - 8) < 1e-3, "silhouette: turned a quarter, the storehouse shows its 8 m depth across");
        (sw, sh) = IconRules.Silhouette(4, 3, 4, 0, 45);
        Check(Math.Abs(sw - 4 * Math.Sqrt(2)) < 1e-3, "silhouette: at 45 degrees a square box spans its diagonal");
        (sw, sh) = IconRules.Silhouette(4, 3, 4, 90, 0);
        Check(Math.Abs(sh - 4) < 1e-3, "silhouette: pitched a quarter, the depth stands up");

        // Fill = share of Jotunn's square frame (max(x, y) + 0.1 m, RenderManager.RenderSprite) taken in each axis.
        var (fx, fy) = IconRules.Fill(4, 3, 4, 0, 0);
        Check(Math.Abs(fx - 4 / 4.1) < 1e-3 && Math.Abs(fy - 3 / 4.1) < 1e-3, "fill: Jotunn frames the larger extent plus 0.1 m");

        // Which faces the camera sees (camera on +z looking at -z, object turned by Ry(yaw) Rx(pitch) as Quaternion.Euler(pitch, yaw, 0)).
        Check(IconRules.FrontVisible(0, 0) && IconRules.FrontVisible(22, 30) && !IconRules.FrontVisible(0, 120), "faces: the door side (+z) faces the camera until it is turned past 90 degrees");
        Check(!IconRules.TopVisible(0, 30) && IconRules.TopVisible(22, 30) && !IconRules.TopVisible(-22, 30), "faces: the roof shows only with a positive pitch");
        Check(!IconRules.SideVisible(22, 0) && IconRules.SideVisible(22, 30), "faces: a side shows only when turned");

        // The view chosen per building: door side leading, roof and one side visible, and the frame well filled, for all three.
        foreach (var (n, w, h, d) in Sizes)
        {
            var v = IconRules.View(w, h, d);
            Check(v.Yaw >= IconRules.YawMin && v.Yaw <= IconRules.YawMax && v.Yaw % IconRules.YawStep == 0, $"RULE view {n}: yaw {v.Yaw} within [{IconRules.YawMin}, {IconRules.YawMax}] on the {IconRules.YawStep}-degree grid");
            Check(IconRules.FrontVisible(v.Pitch, v.Yaw) && IconRules.TopVisible(v.Pitch, v.Yaw) && IconRules.SideVisible(v.Pitch, v.Yaw), $"RULE view {n}: door side, roof and one side all visible");
            var (x, y) = IconRules.Fill(w, h, d, v.Pitch, v.Yaw);
            Check(x >= 0.9f && y >= 0.6f, $"RULE view {n}: fills the frame (across {x:F2}, up {y:F2}; at least 0.90 and 0.60)");
            float front = w * (float)Math.Cos(v.Yaw * Math.PI / 180), side = d * (float)Math.Sin(v.Yaw * Math.PI / 180);
            Check(side >= IconRules.SideShare * front && front > side, $"RULE view {n}: the visible side is at least {IconRules.SideShare:P0} as wide as the door side ({side:F1} of {front:F1} m) and the door side leads");
            Check(IconRules.Yaw(w, h, d) == IconRules.Yaw(w, h, d), $"view {n}: deterministic");
            System.Console.WriteLine($"  icon {n}: pitch {v.Pitch} yaw {v.Yaw}, silhouette {IconRules.Silhouette(w, h, d, v.Pitch, v.Yaw).w:F1} x {IconRules.Silhouette(w, h, d, v.Pitch, v.Yaw).h:F1} m, fill {x:F2} x {y:F2}");
        }
        Check(IconRules.Yaw(4, 3, 4) > IconRules.Yaw(6, 4, 8), "RULE a square shed is turned more than a long storehouse (the long side needs less turn to show)");
        Check(IconRules.Yaw(4, 3, 40) == IconRules.YawMin && IconRules.Yaw(40, 3, 4) == IconRules.YawMax, "yaw: clamped to the grid ends for extreme shapes");
        Check(IconRules.Pitch > 0 && IconRules.Pitch < 45, "pitch: a positive, modest tilt (roof seen, walls still tall)");
        Check(IconRules.Pixels >= 64 && IconRules.Distance == 1f, "render: at least 64 px, Jotunn's own framing distance (no crop, no shrink)");

        // Fallback: a dedicated server renders nothing and says nothing; a null or thrown render keeps the chest icon with ONE warning.
        Check(IconRules.Outcome(true, false, false) == IconOutcome.Skipped && IconRules.Outcome(true, true, false) == IconOutcome.Skipped, "RULE headless: the render is skipped, whatever else");
        Check(IconRules.Outcome(false, false, true) == IconOutcome.Set, "client with a sprite: set");
        Check(IconRules.Outcome(false, false, false) == IconOutcome.Kept, "RULE client, render returned null: present icon kept");
        Check(IconRules.Outcome(false, true, false) == IconOutcome.Kept && IconRules.Outcome(false, true, true) == IconOutcome.Kept, "RULE client, render threw: present icon kept (even if something came back)");
        string line = IconRules.WarningLine(new[] { "Storage shed", "Warehouse" }, "render returned nothing");
        Check(line.Contains("Storage shed") && line.Contains("Warehouse") && line.Contains("render returned nothing") && line.Contains("chest") && !line.Contains("\n"), "warning: one line naming the buildings, the reason and that the chest picture stays");
        Check(IconRules.WarningLine(new string[0], "x") == null, "warning: none when every building got its picture");

        // Load report: a warning rides the self-check line without failing a part (a picture never blocks storage).
        var r = new LoadReport();
        foreach (Part part in Enum.GetValues(typeof(Part))) r.Set(part, true);
        r.Warn("hammer icons: chest picture kept");
        Check(r.Failed == 0 && r.MayOpen && r.Summary("0.8.4").Contains("all parts active") && r.Summary("0.8.4").Contains("hammer icons: chest picture kept"), "RULE load report: an icon warning is in the self-check line, no part FAILED, buildings open");
        Check(!new LoadReport().Summary("0.8.4").Contains("warning"), "load report: no warning text when none was given");
    }
}
