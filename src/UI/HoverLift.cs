// perf-r1 (hover behind the window). Keeps the row's hover card above our window. Why it can be behind (UITooltip, assembly_guiutils,
// read in the decompile; the tooltip PREFAB itself could not be read, so which of the two applies is not proven):
// (a) the card is ONE static object shared by every UITooltip in the game (UITooltip.m_tooltip). OnHoverStart creates it under the
//     hovered element's nearest Canvas only when none exists, and otherwise reuses it where it is, so a card made under the inventory
//     screen's canvas (e.g. a player-grid slot still current under its 0.5 s show delay) is reused for our row and drawn with that
//     canvas, below Jotunn's CustomGUIFront (override sorting, order 2000) where our window is;
// (b) if the prefab carries its own Canvas with override sorting below 2000, the card draws behind our window wherever it is put.
// The fix, on our rows only, while the pointer is on one: the card is moved under our window's canvas when it is elsewhere, and every
// canvas on or in it that would draw at or below the window (or gets none of its own) is set to override sorting one order above
// the window's (HoverRules.CardOrder). No GraphicRaycaster is added: a nested canvas without one is not hit by the pointer, so the
// card can never take the pointer off the row (which would end the hover and flicker).
// The game destroys the card when the hover ends (UITooltip.HideTooltip), so nothing we add outlives it.
// SeneaL UI's own card (optional path, [Compatibility] SeneaL UI item hover) is a child of the inventory screen that SeneaL attaches
// itself; it is found by its object name (no reflection into SeneaL) and gets the same Canvas while our row shows it, taken off again
// when the hover ends. Any failure: one ERROR line for the session, the hover keeps working as before (maybe behind), never a throw.
using System;
using HarmonyLib;
using StorageStructures.Logic;
using UnityEngine;

namespace StorageStructures.UI
{
    static class HoverLift
    {
        // UITooltip.m_tooltip: private static GameObject, game code (assembly_guiutils).
        static AccessTools.FieldRef<GameObject> card;
        static bool failed, looked;
        public const string SeneaLCardName = "SeneaLUI_Tooltip";   // the object SeneaL UI's Tooltip.Init creates (read in its decompile)
        static Canvas seneaLAdded;
        static GameObject seneaLDone;   // SeneaL's card already lifted for this hover (no tree walk every frame)
        static GameObject lifted;   // the game's card last lifted (a new card after HideTooltip is a new object)

        static GameObject Card()
        {
            if (!looked)
            {
                looked = true;
                card = AccessTools.StaticFieldRefAccess<GameObject>(AccessTools.Field(typeof(UITooltip), "m_tooltip"));
            }
            return card != null ? card() : null;
        }

        static void Fail(Exception e)
        {
            if (failed) return;
            failed = true;
            Plugin.Log.LogError($"Storage Structures: lifting the item hover above the window failed ({e.GetType().Name}: {e.Message}); the hover may draw behind the window for the rest of the session. Rows, take and deposit are unaffected.");
        }

        static int OrderOf(Canvas c) => HoverRules.DrawOrder(c.isRootCanvas, c.overrideSorting, c.sortingOrder, c.rootCanvas ? c.rootCanvas.sortingOrder : 0);

        // The game's card: under our canvas and above it. `row` is the hovered row (any transform under our window).
        public static void Vanilla(Transform row)
        {
            if (failed || !row) return;
            try
            {
                var go = Card();
                var ours = row.GetComponentInParent<Canvas>();
                if (!go || !ours) return;
                if (go == lifted && go.transform.parent == ours.transform) return;   // done for this card already
                if (HoverRules.NeedsMove(go.transform.parent == ours.transform)) go.transform.SetParent(ours.transform, true);
                go.transform.SetAsLastSibling();
                Lift(go, ours);
                lifted = go;
            }
            catch (Exception e) { Fail(e); }
        }

        // SeneaL's card: found by name under the inventory screen (where SeneaL attaches it); lifted while our row shows it.
        public static void SeneaL(Transform row)
        {
            if (failed || !row) return;
            try
            {
                if (seneaLDone) return;
                var ours = row.GetComponentInParent<Canvas>();
                var gui = InventoryGui.instance;
                var t = gui ? FindDeep(gui.transform, SeneaLCardName) : null;
                if (!ours || !t) return;
                seneaLAdded = Lift(t.gameObject, ours);
                seneaLDone = t.gameObject;
            }
            catch (Exception e) { Fail(e); }
        }

        // The hover ended: take our Canvas off SeneaL's card again (the game's card is destroyed by the game).
        public static void Drop()
        {
            try { if (seneaLAdded) UnityEngine.Object.Destroy(seneaLAdded); }
            catch (Exception e) { Fail(e); }
            seneaLAdded = null;
            seneaLDone = null;
        }

        // Every canvas on or in the card that would draw at or below our window is raised to one above it. Returns the Canvas this
        // call added (null when the card already had one).
        static Canvas Lift(GameObject go, Canvas ours)
        {
            int window = OrderOf(ours);
            Canvas added = null;
            if (!go.GetComponent<Canvas>()) added = go.AddComponent<Canvas>();
            foreach (var c in go.GetComponentsInChildren<Canvas>(true))
            {
                if (!HoverRules.NeedsLift(c.overrideSorting, c.sortingOrder, window)) continue;
                c.overrideSorting = true;
                c.sortingLayerID = ours.sortingLayerID;
                c.sortingOrder = HoverRules.CardOrder(window);
            }
            return added;
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (!t) return null;
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++) { var f = FindDeep(t.GetChild(i), name); if (f) return f; }
            return null;
        }
    }
}
