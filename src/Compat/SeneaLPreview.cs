// round 19. SeneaL UI's chest preview (the grid of item pictures under the hover text) skips our buildings. Soft dependency, the
// Compat/SeneaL.cs shape: no SeneaL type referenced; bound once; any failure = ONE warning and SeneaL's preview as before.
// Read in SeneaL-UI.dll 1.2.10 (COMPAT.md 1d): SeneaLUI.Hud.HoverView lays out one cell per slot of the container under the crosshair, with
// no upper limit, and fills all of them again every 8th frame, also while the inventory screen is open. A warehouse has up to 2,560 slots.
// Its own question "may this container be previewed", HoverView.Previewable(Container), private static, is asked only when the object under
// the crosshair changes (or its preview setting does), never per frame. We answer "no" there for OUR buildings. Nothing in SeneaL UI or its
// API lets a container decline without a patch.
// A picture only: no access rule, ownership, in-use flag or content is read or changed. The hover text is made elsewhere and stays.
using System;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using StorageStructures.Logic;

namespace StorageStructures.Compat
{
    public static class SeneaLPreview
    {
        static ConfigEntry<bool> setting;
        static PreviewHook hook = PreviewHook.NotTried;

        public static void Bind(ConfigFile config)
        {
            setting = config.Bind(Names.CfgCompat, Names.CfgCompatPreview, false,
                "With SeneaL UI installed: show its chest preview (the grid of item pictures under the hover text) on our storage buildings too. Client only. "
                + "OFF by default: SeneaL UI redraws one cell for every slot several times a second, so a large building makes the game stutter while you look at it "
                + "or have its window open. Fine for a small building. Other chests always keep their preview. After a change look away from the building and back. "
                + "No effect without SeneaL UI.");
        }

        // Once, from Plugin.Awake: SeneaL UI is loaded before us when it is there (soft dependency). Never throws.
        public static void Install(Harmony harmony)
        {
            if (hook != PreviewHook.NotTried) return;
            try
            {
                bool loaded = !Jotunn.Managers.GUIManager.IsHeadless() && Chainloader.PluginInfos.TryGetValue(SeneaL.UiGuid, out var info) && info.Instance;
                string why = null;
                var target = loaded ? CompatRules.PreviewTarget(Chainloader.PluginInfos[SeneaL.UiGuid].Instance.GetType().Assembly.GetType(CompatRules.PreviewType), out why) : null;
                var found = CompatRules.HookFor(loaded, target != null);
                if (found == PreviewHook.Failed) { Fail(why); return; }
                if (found == PreviewHook.Bound)
                {
                    harmony.Patch(target, prefix: new HarmonyMethod(typeof(SeneaLPreview), nameof(Ask)));
                    Plugin.Log.LogInfo("SeneaL UI: its chest preview skips our storage buildings (setting [" + Names.CfgCompat + "] " + Names.CfgCompatPreview + " = " + (SettingOn ? "true: shown" : "false") + ").");
                }
                hook = found;
            }
            catch (Exception e) { Fail(e.GetType().Name + ": " + e.Message); }
        }

        static bool SettingOn => setting != null && setting.Value;

        static void Fail(string why)
        {
            if (hook == PreviewHook.Failed) return;
            hook = PreviewHook.Failed;
            Plugin.Log.LogWarning(CompatRules.PreviewWarning(why));
        }

        // Before HoverView.Previewable. __0 is its container (by place, not by name). Cost: a name compared with three strings.
        static bool Ask(Container __0, ref bool __result)
        {
            try
            {
                if (!CompatRules.SkipPreview(hook, Warehouse.Is(__0), SettingOn)) return true;
                __result = false;
                return false;
            }
            catch (Exception e) { Fail(e.GetType().Name + ": " + e.Message); return true; }
        }
    }
}
