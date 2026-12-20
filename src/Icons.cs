// 0.8.4: each building's own picture in the hammer menu (the author, 12/18: "We need images for the hammer/build menu"),
// rendered on the CLIENT from the composed shell by Jotunn's RenderManager; the pure choices (angle per size, fill, fallback) are in
// Logic/IconRules.cs (tests/IconTests.cs).
// Load order: Pieces.Register runs on PrefabManager.OnVanillaPrefabsAvailable (Plugin.Awake -> AddPieces); Pieces.Add composes the
// shell (Models.Compose: mesh copies of vanilla parts under "sstruct_visual", the door leaf under "sstruct_hinge") and then calls
// Render here, before PieceManager.AddPiece, so the meshes to draw exist on the prefab at that moment. The prefab hangs under
// Jotunn's inactive "Prefabs" container (PrefabManager.cs 205-207, decompiled 2.30.3), which is where Jotunn's own tutorial renders
// pieces from (pieces.html "AddPieceCategories": CreateEmptyPrefab + RenderManager.Instance.Render); the mesh objects themselves
// are activeSelf, which is what Render's GetComponentsInChildren(includeInactive: false) traverses.
// RenderManager.Render (RenderManager.cs 171-199): throws ArgumentException on a null target; returns null when no Renderer or
// MeshFilter is found; returns a blank 1-pixel EmptySprite when GUIUtils.IsHeadless; else SpawnRenderClone (325-363: Instantiate,
// strip every component that is not MeshRenderer/SkinnedMeshRenderer/MeshFilter/Transform, layer 31, centre on the renderer bounds)
// and RenderSprite (248-268: camera at (max(x, y) + 0.1) / tan(fov) x DistanceMultiplier, Width x Height RGBA32, Sprite.Create).
// Headless: a dedicated server has no graphics and Models.Compose builds no visuals there; nothing is asked and nothing is logged
// (the EmptySprite would replace the chest picture with a blank). A null or a throw keeps the icon the cloned chest carries and is
// reported ONCE for all three buildings (IconRules.WarningLine) through Guard.Report.Warn, so it rides the self-check line without a
// part FAILED: a display fault never blocks storage (RESILIENCE.md).
// No cache (RenderRequest.UseCache false): three renders cost milliseconds (Jotunn's renderqueue tutorial), and a cached PNG under
// the save folder would outlive a DLL swap at the same version while the pictures are still being judged.
using System;
using System.Collections.Generic;
using Jotunn.Managers;
using StorageStructures.Logic;
using UnityEngine;

namespace StorageStructures
{
    public static class Icons
    {
        static readonly List<string> kept = new List<string>();
        static string reason;

        // Render `prefab` (W x H x D from `d`) and set it as the Piece's icon. Never throws.
        public static IconOutcome Render(SizeDef d, GameObject prefab)
        {
            bool headless = GUIManager.IsHeadless();
            bool threw = false;
            Sprite sprite = null;
            if (!headless)
            {
                try
                {
                    var view = IconRules.View(d.W, d.H, d.D);
                    var req = new RenderManager.RenderRequest(prefab)
                    {
                        Width = IconRules.Pixels,
                        Height = IconRules.Pixels,
                        Rotation = Quaternion.Euler(view.Pitch, view.Yaw, 0f),
                        FieldOfView = IconRules.FieldOfView,
                        DistanceMultiplier = IconRules.Distance,
                        UseCache = false,
                    };
                    sprite = RenderManager.Instance.Render(req);
                    if (!sprite) reason = reason ?? "render returned nothing";
                }
                catch (Exception ex)
                {
                    threw = true;
                    reason = reason ?? ex.GetType().Name + ": " + ex.Message;
                    Plugin.Log.LogDebug(ex.ToString());
                }
            }
            var outcome = IconRules.Outcome(headless, threw, sprite != null && sprite);   // Unity null-object aware
            if (outcome == IconOutcome.Set)
            {
                var piece = prefab.GetComponent<Piece>();
                if (piece) { piece.m_icon = sprite; Plugin.Log.LogInfo($"{d.Prefab}: hammer-menu picture rendered ({IconRules.Pixels} px, pitch {IconRules.Pitch}, yaw {IconRules.Yaw(d.W, d.H, d.D)})."); }
                else { outcome = IconOutcome.Kept; reason = reason ?? "no Piece component"; }
            }
            if (outcome == IconOutcome.Kept) kept.Add(d.Title);
            return outcome;
        }

        // After every size: the one warning line, if any.
        public static void Report()
        {
            string line = IconRules.WarningLine(kept, reason ?? "unknown");
            if (line == null) return;
            Plugin.Log.LogWarning(line);
            Guard.Report.Warn("hammer-menu picture kept from the chest for " + string.Join(", ", kept));
        }
    }
}
