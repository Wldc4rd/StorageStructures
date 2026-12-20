// 0.8.4: the hammer-menu picture of each building, the pure part (tests/IconTests.cs). src/Icons.cs asks Jotunn's
// RenderManager to draw the composed shell into a Sprite; these rules decide the camera angle per building, say how much of
// Jotunn's frame the building fills, and fix what happens when nothing comes back.
// Jotunn 2.30.3 RenderManager (decompiled refs/Jotunn.dll, /tmp/h495-icons/RenderManager.cs): SetupRendering puts the camera at the
// origin turned 180 degrees about y (it stands on +z and looks toward -z) with a 0.5 degree field of view; SpawnRenderClone sets the
// clone's rotation to RenderRequest.Rotation and measures the renderer bounds; RenderSprite moves the camera to
// (max(size.x, size.y) + 0.1) / tan(fov) x DistanceMultiplier, so the frame (what the picture shows edge to edge) is the larger of the
// building's screen width and height plus 0.1 m, the same in both axes: a near-orthographic view that the building fills in its
// longer screen axis. So "filling the frame" is a matter of the angle only; the distance is Jotunn's and the same for all sizes.
// Rotation = Quaternion.Euler(Pitch, Yaw, 0) = Ry(yaw) Rx(pitch), the same order Layout.Corners uses. With the camera on +z the
// building's +z face (the door side, Layout: "the door is on the +z face") faces the camera at yaw 0; a positive pitch tips the roof
// toward the camera; a positive yaw turns the -x side into view (the +x side turns away).
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageStructures.Logic
{
    public enum IconOutcome { Skipped, Set, Kept }

    public struct IconView { public float Pitch, Yaw; }

    public static class IconRules
    {
        public const float Pitch = 22f;         // roof visible, walls still tall (Jotunn's own isometric is 23)
        public const int YawMin = 20, YawMax = 45, YawStep = 5;
        public const float SideRatio = 0.6f;    // wanted: the visible side about 0.6 as wide on screen as the door side
        public const float SideShare = 0.3f;    // tests: never less than this (a side that thin reads as a flat front at 64 px)
        public const int Pixels = 128;          // rendered size; the hammer menu draws it at about 64 px
        public const float Distance = 1f;       // Jotunn's own framing (DistanceMultiplier 1): no crop, no shrink
        public const float FieldOfView = 0.5f;  // Jotunn's default; kept explicit
        public const float Margin = 0.1f;       // RenderSprite: frame = larger extent + 0.1 m

        // The axis-aligned extent of the footprint box W x H x D on the camera's screen (x across, y up), rotation Ry(yaw) Rx(pitch).
        public static (float w, float h) Silhouette(float w, float h, float d, float pitch, float yaw)
        {
            double p = pitch * Math.PI / 180.0, yw = yaw * Math.PI / 180.0;
            double cp = Math.Cos(p), sp = Math.Sin(p), cy = Math.Cos(yw), sy = Math.Sin(yw);
            double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
            for (int i = 0; i < 8; i++)
            {
                double x = ((i & 1) == 0 ? -0.5 : 0.5) * w, y = ((i & 2) == 0 ? -0.5 : 0.5) * h, z = ((i & 4) == 0 ? -0.5 : 0.5) * d;
                double y1 = y * cp - z * sp, z1 = y * sp + z * cp;       // Rx
                double x2 = x * cy + z1 * sy;                            // Ry (x only; z is depth)
                minX = Math.Min(minX, x2); maxX = Math.Max(maxX, x2); minY = Math.Min(minY, y1); maxY = Math.Max(maxY, y1);
            }
            return ((float)(maxX - minX), (float)(maxY - minY));
        }

        // Share of Jotunn's square frame taken across and up.
        public static (float x, float y) Fill(float w, float h, float d, float pitch, float yaw)
        {
            var (sw, sh) = Silhouette(w, h, d, pitch, yaw);
            float frame = Math.Max(sw, sh) + Margin;
            return (sw / frame, sh / frame);
        }

        // The yaw that makes the visible side's screen width about SideRatio of the door side's (d sin y = SideRatio x w cos y),
        // on the YawStep grid, within [YawMin, YawMax]. A square shed needs more turn than a long storehouse for the same look.
        public static int Yaw(float w, float h, float d)
        {
            double y = Math.Atan2(SideRatio * w, d) * 180.0 / Math.PI;
            int snapped = (int)Math.Round(y / YawStep) * YawStep;
            return Math.Max(YawMin, Math.Min(YawMax, snapped));
        }

        public static IconView View(float w, float h, float d) => new IconView { Pitch = Pitch, Yaw = Yaw(w, h, d) };

        // Face normals after Ry(yaw) Rx(pitch); a face is seen when its normal has a +z (toward the camera) component.
        public static bool FrontVisible(float pitch, float yaw) => Math.Cos(pitch * Math.PI / 180.0) * Math.Cos(yaw * Math.PI / 180.0) > 1e-6;
        public static bool TopVisible(float pitch, float yaw) => Math.Sin(pitch * Math.PI / 180.0) * Math.Cos(yaw * Math.PI / 180.0) > 1e-6;
        public static bool SideVisible(float pitch, float yaw) => Math.Abs(Math.Sin(yaw * Math.PI / 180.0)) > 1e-6;

        // What src/Icons.cs does with the render's result. Headless (a dedicated server): nothing is asked, nothing is said (Jotunn's
        // Render would hand back a blank EmptySprite there, which must never replace the icon). A throw or a null keeps the icon the
        // cloned chest carries; the building registers and stores items either way (RESILIENCE.md: a display fault never blocks storage).
        public static IconOutcome Outcome(bool headless, bool threw, bool gotSprite)
        {
            if (headless) return IconOutcome.Skipped;
            if (threw || !gotSprite) return IconOutcome.Kept;
            return IconOutcome.Set;
        }

        // ONE warning line for every building whose picture was not rendered; null when there is nothing to say.
        public static string WarningLine(IEnumerable<string> titles, string reason)
        {
            var list = titles.ToList();
            if (list.Count == 0) return null;
            return $"Storage Structures: hammer-menu picture not rendered for {string.Join(", ", list)} ({reason}); the chest picture is kept, storage is unaffected.";
        }
    }
}
