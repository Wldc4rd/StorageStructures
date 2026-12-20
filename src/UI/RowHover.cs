// item detail r1. Hovering a row shows the item's full detail. Text source: the game's own ItemDrop.ItemData.GetTooltip
// (RowDetail.Tooltip), built ONLY on pointer enter, so any mod that patches GetTooltip (Forge of Enchantment :7898, Path of
// Valheiman) shows through. Default path: the game's UITooltip, added to the row and fed on enter (UITooltip.OnHoverStart,
// assembly_guiutils). perf-r1 correction: the 0.9.0 comment here said the card is made under the row's own canvas and so draws above
// our window. That is not guaranteed: the card is one static object shared by every UITooltip, made under the hovered element's
// canvas only when none exists and reused where it is otherwise, and the prefab may carry its own sorting canvas (the two causes are
// in HoverLift.cs; which one a player hit is not proven). It was seen behind the item list. HoverLift.cs now moves and lifts it
// above the window on every show and, while a row is hovered, whenever the card object changes. SeneaL UI's UITooltip.Set prefix (ui.cs :9803) only blanks tooltips on an
// InventoryElement and its Harvest hover (:9794) only acts on tooltips it marked, so it does not replace the card on our rows; with
// SeneaL's option on, its own card is lifted the same way (HoverLift.SeneaL). Optional SeneaL path: Compat/SeneaLHover.cs.
// Any failure: one ERROR line per session, then this row's hover shows the item name in the status line, and the rows, take and
// deposit work as 0.9.0.
using System;
using StorageStructures.Logic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StorageStructures.UI
{
    sealed class RowHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Func<(string topic, string text, object item)> Provide;   // null item = nothing to show
        public Action<string> Status;                                   // the window's status line (fallback path)
        static GameObject tooltipPrefab;
        static bool prefabLooked, failed;
        UITooltip tip;
        bool hovering;

        static GameObject Prefab()
        {
            if (prefabLooked) return tooltipPrefab;
            prefabLooked = true;
            try
            {
                var g = InventoryGui.instance;
                var el = g && g.m_playerGrid ? g.m_playerGrid.m_elementPrefab : null;
                var ut = el ? el.GetComponent<UITooltip>() : null;
                tooltipPrefab = ut ? ut.m_tooltipPrefab : null;
                if (!tooltipPrefab) Plugin.Log.LogWarning("Storage Structures: the game's tooltip prefab was not found; item hover shows the name in the status line instead.");
            }
            catch (Exception e) { Fail("tooltip prefab", e); }
            return tooltipPrefab;
        }

        static void Fail(string what, Exception e)
        {
            if (failed) return;
            failed = true;
            Plugin.Log.LogError($"Storage Structures: item hover ({what}) failed ({e.GetType().Name}: {e.Message}); hover shows the name in the status line for the rest of the session. Rows, take and deposit are unaffected.");
        }

        public void OnPointerEnter(PointerEventData e) { hovering = true; Show(); }

        public void OnPointerExit(PointerEventData e)
        {
            hovering = false;
            HoverLift.Drop();
            try
            {
                if (Compat.SeneaLHover.Active) Compat.SeneaLHover.Exit(transform as RectTransform);
                if (tip) { tip.m_text = ""; tip.m_topic = ""; }
                UITooltip.HideTooltip();
            }
            catch (Exception ex) { Fail("hide", ex); }
            Status?.Invoke(null);
        }

        // The row was re-pointed at another entry while the pointer stays on it (scrolling): refresh what it shows.
        public void Refresh() { if (hovering) Show(); }

        // perf-r1: while hovered, keep the card above the window (another mod or the game may re-parent or re-create it after the
        // show; SeneaL creates and attaches its card in its own update). HoverLift never throws.
        void LateUpdate()
        {
            if (!hovering) return;
            if (Compat.SeneaLHover.Active) HoverLift.SeneaL(transform);
            else if (tip) HoverLift.Vanilla(transform);
        }

        void OnDisable() { if (hovering) { hovering = false; HoverLift.Drop(); } }

        void Show()
        {
            try
            {
                var (topic, text, item) = Provide != null ? Provide() : (null, null, null);
                if (item == null) { OnPointerExit(null); return; }
                var path = HoverRules.Choose(Compat.SeneaLHover.Loaded, Compat.SeneaLHover.SettingOn, Compat.SeneaLHover.Bound, !failed && Prefab());
                if (path == HoverPath.SeneaL && Compat.SeneaLHover.Show(transform as RectTransform, item)) { HoverLift.SeneaL(transform); return; }
                if (path == HoverPath.SeneaL) path = HoverRules.AfterFailure(!failed && Prefab());   // one warning already logged there
                if (path == HoverPath.Vanilla)
                {
                    if (!tip) { tip = gameObject.AddComponent<UITooltip>(); tip.m_tooltipPrefab = tooltipPrefab; }
                    tip.m_topic = topic ?? "";
                    tip.m_text = text ?? "";
                    tip.OnHoverStart(gameObject);
                    HoverLift.Vanilla(transform);   // perf-r1: the shared card may sit under another canvas: move and lift it
                    return;
                }
                Status?.Invoke(topic);
            }
            catch (Exception ex) { Fail("show", ex); Status?.Invoke(null); }
        }
    }
}
