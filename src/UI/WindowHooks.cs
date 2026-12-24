// step 2b. How our window replaces the native 2,400-slot grid without changing how a chest is opened.
// Opening is untouched vanilla: E -> Container.Interact -> RPC_RequestOpen on the owner (refuses with $msg_inuse while another
// player has it open, then hands ZDO ownership to the opener) -> RPC_OpenResponse -> InventoryGui.Show(container) (game code).
// We only replace InventoryGui.UpdateContainer (private, called every frame while the inventory is shown) for OUR containers: the
// vanilla one rebuilds and refreshes every grid element every frame (InventoryGrid.UpdateGui, LIMITS.md section 4). Ours keeps the
// vanilla duties (SetInUse while owner, auto-close by distance, drop a drag that came from the container) and shows our window.
using HarmonyLib;
using StorageStructures.Logic;
using UnityEngine;

namespace StorageStructures.UI
{
    public static class GuiAccess
    {
        public static readonly AccessTools.FieldRef<InventoryGui, Container> Current = AccessTools.FieldRefAccess<InventoryGui, Container>("m_currentContainer");
        public static readonly AccessTools.FieldRef<InventoryGui, ItemDrop.ItemData> DragItem = AccessTools.FieldRefAccess<InventoryGui, ItemDrop.ItemData>("m_dragItem");
        public static readonly AccessTools.FieldRef<InventoryGui, GameObject> DragGo = AccessTools.FieldRefAccess<InventoryGui, GameObject>("m_dragGo");   // what the game itself tests for "a stack is in hand"
        public static readonly AccessTools.FieldRef<InventoryGui, Inventory> DragInventory = AccessTools.FieldRefAccess<InventoryGui, Inventory>("m_dragInventory");
        public static readonly AccessTools.FieldRef<InventoryGui, int> DragAmount = AccessTools.FieldRefAccess<InventoryGui, int>("m_dragAmount");
        // InventoryGui.Show sets this when the Use key is still down as the container opens (it always is: E opened it). While it is
        // true the client keeps the mouse captured (GameCamera.UpdateMouseCapture: "!InventoryGui.IsVisible() || WaitForStack()").
        // Only the vanilla UpdateContainer clears it, and we replace that for our buildings, so we must clear it ourselves.
        public static readonly AccessTools.FieldRef<InventoryGui, bool> WaitForStack = AccessTools.FieldRefAccess<InventoryGui, bool>("m_waitForContainerStack");
        public static bool UseHeld() => ZInput.GetButton("Use") || ZInput.GetButton("JoyUse");
        static readonly System.Reflection.MethodInfo setupDrag = AccessTools.Method(typeof(InventoryGui), "SetupDragItem");
        static readonly System.Reflection.MethodInfo closeContainer = AccessTools.Method(typeof(InventoryGui), "CloseContainer");

        // Is the inventory screen up? The game's own state: Show sets the animator's "visible" and Hide clears it (InventoryGui 1045,
        // 1065-1069), Update and UpdateContainer ask it. IsVisible() counts frames since then and still says yes right after a real close.
        static readonly AccessTools.FieldRef<InventoryGui, Animator> screen = AccessTools.FieldRefAccess<InventoryGui, Animator>("m_animator");
        public static bool ScreenUp(InventoryGui g) => g && screen(g) && screen(g).GetBool("visible");

        public static void ClearDrag(InventoryGui g) => setupDrag.Invoke(g, new object[] { null, null, 1 });
        public static void CloseContainer(InventoryGui g) => closeContainer.Invoke(g, null);

        public static Container OurOpen()
        {
            var g = InventoryGui.instance;
            if (!g || !InventoryGui.IsVisible()) return null;
            return Ours(g);
        }

        // The building our window serves: the game's container slot, or (with SeneaL UI, 0.5.0) the detached building
        // (Compat/SeneaL.cs). Null when the inventory screen is not showing one of ours.
        public static Container Ours(InventoryGui g)
        {
            if (!g) return null;
            var c = Current(g);
            if (Warehouse.Is(c)) return c;
            var d = Compat.SeneaL.Detached;
            return d && Warehouse.Is(d) ? d : null;
        }

        // Distance from the player to the building's nearest solid surface. The placeholder buildings are up to 12 m long, so the
        // vanilla rule (distance to the pivot > 4 m closes, InventoryGui.m_autoCloseDistance) would close them at the door.
        public static float Distance(Container c, Vector3 p)
        {
            float best = float.MaxValue;
            foreach (var col in c.GetComponentsInChildren<Collider>())
            {
                if (!col.enabled || col.isTrigger) continue;
                best = Mathf.Min(best, Vector3.Distance(col.ClosestPoint(p), p));
            }
            return best == float.MaxValue ? Vector3.Distance(c.transform.position, p) : best;
        }
    }

    [HarmonyPatch(typeof(InventoryGui), "UpdateContainer")]
    static class UpdateContainerPatch
    {
        static double farAsked = double.NegativeInfinity;

        static bool Prefix(InventoryGui __instance, Player player)
        {
            var c = GuiAccess.Ours(__instance);
            if (!c) return true;                            // any other container (or none): vanilla
            if (!InventoryGui.IsVisible()) return false;
            bool detached = GuiAccess.Current(__instance) != c;   // SeneaL UI mode: the game's slot is empty, we hold the building
            // Vanilla duty we took over: once Use is released, stop "waiting for stack" so the cursor is freed. (Hold-E-to-stack-all
            // is deliberately not offered on our buildings.)
            if (!GuiAccess.UseHeld()) GuiAccess.WaitForStack(__instance) = false;
            if (c.IsOwner())
            {
                WriteGuardHooks.CatchUp(c);   // safe-r1: newer stored contents are read before the building is marked in use
                c.SetInUse(true);
                __instance.m_container.gameObject.SetActive(false);   // the native grid panel stays hidden for our buildings
                WarehouseWindow.Show(c);
                bool tooFar = GuiAccess.Distance(c, player.transform.position) > Settings.WindowDistance.Value;
                if (!tooFar) farAsked = double.NegativeInfinity;
                else if (!detached) { WarehouseWindow.Hide(); GuiAccess.CloseContainer(__instance); }
                else if (CloseRules.AskClose(tooFar, Compat.SeneaL.Now - farAsked))
                {
                    farAsked = Compat.SeneaL.Now;
                    __instance.Hide();   // the Hide postfixes let go of building and window, when the screen really closed
                    if (CloseRules.LetGo(GuiAccess.ScreenUp(__instance))) farAsked = double.NegativeInfinity;
                }
            }
            else if (detached)
            {
                // Not (yet) the owner: like vanilla, hide the window but keep the building; ownership handed over by RPC_RequestOpen
                // may arrive a frame after the open response. Closing the screen releases it (Compat/SeneaL.cs HidePatch).
                WarehouseWindow.Hide();
                Reread.DropUse(c);   // else this game would skip every load of it, and be stale for good once it is the owner again
            }
            else
            {
                // Not (or no longer) the owner: vanilla hides the panel and drops a drag that came from the container.
                __instance.m_container.gameObject.SetActive(false);
                WarehouseWindow.Hide();
                Reread.DropUse(c);
                var di = GuiAccess.DragInventory(__instance);
                if (di != null && di != player.GetInventory()) GuiAccess.ClearDrag(__instance);
            }
            return false;
        }
    }

    // While the player types in our search or amount box, the inventory screen must not treat letters as its own keys (E = Use and
    // Tab = Inventory close it, InventoryGui.Update, game code). So InventoryGui.Update is skipped for exactly those frames. Escape
    // while typing leaves the box (WarehouseWindow), it does not close the screen.
    [HarmonyPatch(typeof(InventoryGui), "Update")]
    static class InventoryGuiUpdatePatch
    {
        static bool Prefix()
        {
            Compat.CtrlKey.EachFrame();   // r4: here, not in UpdateContainer, because that one is skipped while the player types
            return !WarehouseWindow.Typing && !WarehouseWindow.SwallowFrame;
        }
    }

    [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Hide))]
    static class HidePatch
    {
        static void Postfix(InventoryGui __instance) { if (CloseRules.LetGo(GuiAccess.ScreenUp(__instance))) WarehouseWindow.Hide(); }
    }
}
