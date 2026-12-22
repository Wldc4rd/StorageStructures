// 0.5.0 task A (COMPAT.md section 1, conflict C1). SeneaL UI as a SOFT dependency: nothing here references a SeneaL type.
// Presence is read at run time from BepInEx (Chainloader.PluginInfos, by GUID); no SeneaL API call is made at all, so there is no
// reference (direct or by reflection) that a changed API could break: if SeneaL changes how it decides to show its panel, the worst
// case is the 0.4.0 behaviour (two windows), never an exception. Any failure in our own hooks here logs one warning and falls back.
// SeneaL API features not used, and why (COMPAT.md section 1): containers.dock (does not stop the panel; only titles small bag
// containers and keeps them out of smelter feed), notices (SeneaL already restyles our Player.Message lines by intercepting
// MessageHud.ShowMessage), dialogs (we have no confirmation dialog), theme and settings (cosmetic; not worth an API dependency).
//
// The conflict, read in SeneaL-UI.dll 1.2.10: its Chest panel shows for any container the inventory screen has open and we own
// (ContainerView.Tick, condition at SUI 54977: Slots.Current set, owner, InventoryGui.IsContainerOpen() = m_currentContainer != null),
// so it would draw next to our window. The containers.dock API does not stop that (COMPAT.md section 1), so no dock is registered.
// Fix: while SeneaL UI is loaded, a GRANTED open of one of OUR buildings opens the inventory screen with no container in the game's
// container slot (InventoryGui.Show(null)) and we keep the building ourselves ("detached"). The vanilla ownership hand-off before it
// (Container.RPC_RequestOpen on the owner: in-use refusal, SetOwner(asker), game code) is untouched. Our window, the in-use flag, the
// distance close and Ctrl-click deposit then work from Detached instead of m_currentContainer (UI/WindowHooks.cs). SeneaL sees an
// inventory with no chest and draws no Chest panel. Without SeneaL UI, or with [Compatibility] SeneaL UI chest panel off = false,
// nothing here runs and opening is the 0.4.0 path.
using System;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace StorageStructures.Compat
{
    public static class SeneaL
    {
        public const string UiGuid = "seneaL.valheim.ui", ApiGuid = "seneaL.valheim.api";

        static ConfigEntry<bool> detachSetting, keepExtraRows;
        static int keepState;                    // 0 unread, 1 bound, -1 not available
        static Func<Inventory, ItemDrop.ItemData, bool> keepFn;
        public static bool KeepExtraRows => keepExtraRows == null || keepExtraRows.Value;

        // 0.8.5: SeneaL UI's own rule for what its "Put all" leaves with the player (its equipment, quick-food and locked slots, and the
        // hotbar unless its TransferHotbar setting is on): SeneaLUI.Inv.Transfer.Keep(Inventory, ItemData), public static, read in
        // SeneaL-UI.dll as installed on 12/18. This is the ONE call into SeneaL, by reflection, bound once; when the type or method is
        // not there (another SeneaL version) or it throws, the answer is null and DepositRules.Reserved falls back to "rows past the
        // game's four are kept". Without SeneaL UI: null.
        public static bool? Keeps(Inventory inv, ItemDrop.ItemData it)
        {
            if (!UiLoaded || keepState < 0) return null;
            try
            {
                if (keepState == 0)
                {
                    keepState = -1;
                    var asm = Chainloader.PluginInfos[UiGuid].Instance.GetType().Assembly;
                    var m = asm.GetType("SeneaLUI.Inv.Transfer")?.GetMethod("Keep", BindingFlags.Public | BindingFlags.Static, null,
                        new[] { typeof(Inventory), typeof(ItemDrop.ItemData) }, null);
                    if (m != null && m.ReturnType == typeof(bool))
                    {
                        keepFn = (Func<Inventory, ItemDrop.ItemData, bool>)Delegate.CreateDelegate(typeof(Func<Inventory, ItemDrop.ItemData, bool>), m);
                        keepState = 1;
                        Plugin.Log.LogInfo("SeneaL UI: deposit buttons follow its own kept-slot rule (equipment, quick and locked slots stay with the player).");
                    }
                    else Plugin.Log.LogWarning("SeneaL UI: its kept-slot rule was not found in this version; deposit buttons keep every inventory row past the game's four instead.");
                }
                return keepState == 1 ? keepFn(inv, it) : (bool?)null;
            }
            catch (Exception e)
            {
                keepState = -1;
                Plugin.Log.LogWarning($"SeneaL UI: kept-slot rule failed ({e.GetType().Name}: {e.Message}); deposit buttons keep every inventory row past the game's four instead.");
                return null;
            }
        }
        static int present = -1;                 // -1 unread, 0 absent, 1 loaded (read lazily: every plugin is loaded by then)
        static bool warned;

        // The building our window has open while the game's container slot is empty (only ever set with SeneaL UI loaded).
        public static Container Detached { get; private set; }

        public static void Bind(ConfigFile config)
        {
            detachSetting = config.Bind("Compatibility", "Hide SeneaL UI chest panel", true,
                "With SeneaL UI installed: open our buildings without SeneaL's own chest panel (our window only). Client only. "
                + "False = the 0.4.0 way (SeneaL may then draw its chest panel next to our window). No effect without SeneaL UI.");
        }

        public static void BindDeposit(ConfigFile config)
        {
            keepExtraRows = config.Bind("Compatibility", "Deposit keeps extra inventory rows", true,
                "Deposit buttons leave alone anything in inventory rows past the game's own four (equipment, food, quiver and ring slots added "
                + "by inventory mods). Client only. With SeneaL UI installed its own rule is used instead. False = those rows are deposited too.");
        }

        public static bool UiLoaded
        {
            get
            {
                if (present < 0)
                {
                    present = Chainloader.PluginInfos != null && Chainloader.PluginInfos.ContainsKey(UiGuid) ? 1 : 0;
                    Plugin.Log.LogInfo(present == 1 ? "SeneaL UI found: our buildings open without its chest panel (setting [Compatibility])."
                                                    : "SeneaL UI not installed; buildings open the 0.4.0 way.");
                }
                return present == 1;
            }
        }

        public static void Warn(string what, Exception e)
        {
            if (warned) return;
            warned = true;
            Plugin.Log.LogWarning($"SeneaL compatibility: {what} failed ({e?.GetType().Name}: {e?.Message}); falling back to the 0.4.0 way.");
        }

        // Owner only: in use for as long as our window has it (vanilla UpdateContainer does the same for the slot container).
        public static void Keep(Container c) { if (c && c.IsOwner()) { WriteGuardHooks.CatchUp(c); c.SetInUse(true); } }

        public static void Release()
        {
            var c = Detached;
            Detached = null;
            try { if (c && c.IsOwner()) c.SetInUse(false); }
            catch (Exception e) { Warn("release", e); }
        }

        // Container.RPC_OpenResponse (private, game code): granted -> InventoryGui.instance.Show(this). For OUR buildings with SeneaL UI
        // loaded we show the inventory without a container and keep the building ourselves. Refusals ($msg_inuse) stay vanilla. Other
        // mods' prefixes and postfixes on this method still run (Harmony); only the original body is skipped.
        [HarmonyPatch(typeof(Container), "RPC_OpenResponse")]
        static class OpenResponse
        {
            [HarmonyPriority(Priority.Low)]
            static bool Prefix(Container __instance, bool granted)
            {
                if (!Logic.CompatRules.Detach(granted, Warehouse.Is(__instance), Player.m_localPlayer && InventoryGui.instance,
                        UiLoaded, detachSetting == null || detachSetting.Value)) return true;
                try
                {
                    Release();
                    // A chest still in the game's slot (vanilla Show would overwrite it without releasing it): release it first.
                    var cur = UI.GuiAccess.Current(InventoryGui.instance);
                    if (cur && cur != __instance && cur.IsOwner()) cur.SetInUse(false);
                    InventoryGui.instance.Show(null);
                    // Another mod may refuse to show the screen (SocialSystem's Show prefix while its windows are open, SocialSystem
                    // 16504): vanilla's own Show(this) would be refused the same way, so nothing opens and nothing is kept.
                    if (!InventoryGui.IsVisible()) return false;
                    Detached = __instance;
                    Keep(__instance);
                    return false;
                }
                catch (Exception e) { Detached = null; Warn("open", e); return true; }
            }
        }

        // Anything that opens a real container or closes the screen ends the detached state.
        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Show))]
        static class ShowPatch
        {
            static void Postfix(Container container) { if (container && Detached && container != Detached) Release(); }
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Hide))]
        static class HidePatch
        {
            static void Postfix() { if (Detached) Release(); }
        }
    }
}

namespace StorageStructures.Compat
{
    // Ctrl+click (InventoryGrid.Modifier.Move) on a stack in the player's grid: vanilla InventoryGui.OnSelectedItem moves it into
    // m_currentContainer, or DROPS IT ON THE GROUND when that slot is empty (game code, client assembly InventoryGui 970-992). In the
    // detached mode the slot is empty, so for the player's grid we deposit into the detached building instead and never let the
    // vanilla drop run. SeneaL UI's own Ctrl+click selection replays this same method later (SUI 73374-73380); the replay lands here
    // too, finds the stack already stored, and is blocked as well. Equipped and quest items stay (our deposit rules).
    [HarmonyPatch(typeof(InventoryGui), "OnSelectedItem")]
    static class CtrlClickDeposit
    {
        static bool Prefix(InventoryGui __instance, InventoryGrid grid, ItemDrop.ItemData item, InventoryGrid.Modifier mod)
        {
            var c = SeneaL.Detached;
            var p = Player.m_localPlayer;
            if (item == null || !grid || !p) return true;
            if (!Logic.CompatRules.CtrlClickHandled(c, mod == InventoryGrid.Modifier.Move, grid.GetInventory() == p.GetInventory(),
                    UI.GuiAccess.DragItem(__instance) != null)) return true;
            try
            {
                if (Logic.CompatRules.CtrlClickDeposits(c.IsOwner(), p.IsItemEquiped(item), item.m_shared.m_questItem) && p.GetInventory().ContainsItem(item))
                {
                    int n = 0;
                    Transfer.Batch(c, () => n = Transfer.DepositStack(c, p, item, item.m_stack));
                    if (n > 0) __instance.m_moveItemEffects.Create(__instance.transform.position, Quaternion.identity);
                }
            }
            catch (Exception e) { SeneaL.Warn("ctrl-click deposit", e); }
            return false;   // never the vanilla ground drop while one of our buildings is open
        }
    }
}
