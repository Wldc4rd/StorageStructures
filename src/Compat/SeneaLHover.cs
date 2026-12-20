// item detail r1. SeneaL UI's own item hover on our rows, as a SOFT dependency (the Compat/SeneaL.cs shape: no SeneaL
// type referenced; bound once by reflection; any failure = one warning, then the game's tooltip for the rest of the session).
// Read in SeneaL-UI.dll 1.2.10 (/tmp/h495-sui/ui.cs):
//  - SeneaLUI.Inv.Tips.ForItem(ItemData, int ctx, bool locked, int quickIndex) :86039, public static: builds its Tip from
//    item.GetTooltip(-1) (:86172), so mod affix lines show; ctx 4 returns before any key hint is added (:86225).
//  - SeneaLUI.Components.Tooltip.Show(RectTransform anchor, Func<Tip> provider, bool left) :170989 and Exit(RectTransform) :170981,
//    public static; its Tick (:171011, run from the InventoryGui update patch :9093 while HudRoot.InventoryOpen) draws the panel.
// WHY IT IS OFF BY DEFAULT: that panel is a child of the InventoryGui canvas (Tooltip.Attach :9090, no Canvas of its own :170938),
// while our window sits on Jotunn's CustomGUIFront canvas (sortingOrder 2000, Jotunn GUIManager.CreateCustomGUI). Unity draws the
// higher sorting order on top, so SeneaL's tooltip would appear BEHIND our window. perf-r1: UI/HoverLift.cs now gives that panel
// (found by its object name, no reflection) a Canvas one order above our window while one of our rows shows it, and takes it off
// again when the hover ends. Still not seen in a client; still off by default. Default = the game's own tooltip.
using System;
using System.Linq.Expressions;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using UnityEngine;

namespace StorageStructures.Compat
{
    public static class SeneaLHover
    {
        static ConfigEntry<bool> setting;
        static int state;    // 0 unread, 1 bound, -1 not available / failed
        static Func<object, object> forItem;              // ItemData -> Tip
        static Action<RectTransform, object, bool> show;  // anchor, Func<Tip>, left
        static Action<RectTransform> exit;
        static Type funcTip;
        static Func<Func<object>, Delegate> wrap;   // our Func<object> -> SeneaL's Func<Tip>, compiled once at bind

        public static void Bind(ConfigFile config)
        {
            setting = config.Bind("Compatibility", "SeneaL UI item hover", false,
                "With SeneaL UI installed: hovering a row in our window shows SeneaL's own item card instead of the game's tooltip. Client only. "
                + "OFF by default: SeneaL's card is drawn on the game's inventory canvas, below our window, so it may be hidden behind it. "
                + "Any failure falls back to the game's tooltip for the session. No effect without SeneaL UI.");
        }

        public static bool Loaded => SeneaL.UiLoaded;
        public static bool SettingOn => setting != null && setting.Value;
        public static bool Active => state == 1;

        // True when the three entry points were found with the expected shapes. Bound once; never retried after a failure.
        public static bool Bound
        {
            get
            {
                if (state != 0 || !Loaded || !SettingOn) return state == 1;
                state = -1;
                try
                {
                    var asm = Chainloader.PluginInfos[SeneaL.UiGuid].Instance.GetType().Assembly;
                    var tipsT = asm.GetType("SeneaLUI.Inv.Tips");
                    var tipT = asm.GetType("SeneaLUI.Components.Tip");
                    var ttT = asm.GetType("SeneaLUI.Components.Tooltip");
                    if (tipsT == null || tipT == null || ttT == null) throw new MissingMemberException("Tips / Tip / Tooltip types");
                    funcTip = typeof(Func<>).MakeGenericType(tipT);
                    var fi = tipsT.GetMethod("ForItem", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(ItemDrop.ItemData), typeof(int), typeof(bool), typeof(int) }, null)
                             ?? throw new MissingMethodException("Tips.ForItem");
                    var sh = ttT.GetMethod("Show", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(RectTransform), funcTip, typeof(bool) }, null)
                             ?? throw new MissingMethodException("Tooltip.Show");
                    var ex = ttT.GetMethod("Exit", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(RectTransform) }, null)
                             ?? throw new MissingMethodException("Tooltip.Exit");
                    if (fi.ReturnType != tipT) throw new MissingMethodException("Tips.ForItem returns " + fi.ReturnType.Name);
                    forItem = it => fi.Invoke(null, new object[] { it, 4, false, 0 });   // ctx 4: details only, no key hints
                    show = (a, f, l) => sh.Invoke(null, new object[] { a, f, l });
                    exit = a => ex.Invoke(null, new object[] { a });
                    // (Func<object> inner) => (Func<Tip>)(() => (Tip)inner()), compiled once; Show only invokes it.
                    var innerP = Expression.Parameter(typeof(Func<object>), "inner");
                    var body = Expression.Lambda(funcTip, Expression.Convert(Expression.Invoke(innerP), tipT));
                    wrap = Expression.Lambda<Func<Func<object>, Delegate>>(Expression.Convert(body, typeof(Delegate)), innerP).Compile();
                    state = 1;
                    Plugin.Log.LogInfo("SeneaL UI: item hover in the storage window uses SeneaL's item card (setting [Compatibility] SeneaL UI item hover).");
                }
                catch (Exception e) { Fail("bind", e); }
                return state == 1;
            }
        }

        static void Fail(string what, Exception e)
        {
            state = -1;
            Plugin.Log.LogWarning(Logic.HoverRules.FailMessage(what, $"{e.GetType().Name}: {e.Message}"));
        }

        // Show SeneaL's card for the item at this anchor. False (after one warning) = the caller uses the game's tooltip.
        public static bool Show(RectTransform anchor, object item)
        {
            if (state != 1) return false;
            try
            {
                var it = item as ItemDrop.ItemData;
                if (it == null || !anchor) return false;
                // Func<Tip> built around our own closure: () => (Tip)forItem(it). The item is captured at hover time only.
                Func<object> inner = () => forItem(it);
                show(anchor, wrap(inner), false);
                return true;
            }
            catch (Exception e) { Fail("show", e); return false; }
        }

        public static void Exit(RectTransform anchor)
        {
            if (state != 1 || !anchor) return;
            try { exit(anchor); }
            catch (Exception e) { Fail("exit", e); }
        }
    }
}
