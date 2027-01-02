// 0.4.0 task A. Read in the CLIENT assembly (internal design note client-1216/assembly_valheim.dll, decompiled to /tmp/h495/dec):
//  - Player.RemovePiece: when Piece.CanBeRemoved() is false it calls Message(Center, "$msg_cantremovenow") and returns false.
//    Piece.CanBeRemoved -> Container.CanBeRemoved (our postfix refuses a non-empty building). We swap that one message, only while
//    RemovePiece runs and only when our postfix refused one of ours in that same call. No other piece and no other message changes.
//  - Container.GetHoverText: name (+ "( $piece_container_empty )") + "[$KEY_Use] $piece_container_open $msg_stackall_hover", with
//    a guard-stone branch first. For our buildings we drop "$msg_stackall_hover"; the guard-stone branch stays vanilla.
using HarmonyLib;
using StorageStructures.Logic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StorageStructures.UI
{
    static class RemoveMessage
    {
        internal static bool InRemove, RefusedOurs;

        [HarmonyPatch(typeof(Player), "RemovePiece")]
        static class RemovePiecePatch
        {
            static void Prefix() { InRemove = true; RefusedOurs = false; }
            static void Finalizer() { InRemove = false; RefusedOurs = false; }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.Message))]
        static class MessagePatch
        {
            static void Prefix(ref string msg) => msg = SmallRules.RemoveMessage(msg, InRemove, RefusedOurs);
        }
    }

    [HarmonyPatch(typeof(Container), nameof(Container.GetHoverText))]
    static class HoverTextPatch
    {
        static bool Prefix(Container __instance, ref string __result)
        {
            if (!Warehouse.Is(__instance)) return true;
            if (__instance.m_checkGuardStone && !PrivateArea.CheckAccess(__instance.transform.position, 0f, flash: false)) return true;
            var inv = __instance.GetInventory();
            string text = SmallRules.HoverText(__instance.m_name, inv == null || inv.NrOfItems() == 0, Display.ShelfPresenter.NotShownIn(__instance));
            __result = Localization.instance != null ? Localization.instance.Localize(text) : text;
            return false;
        }
    }

    // A left click on a row's background (not on one of its buttons, which take their own clicks). Ctrl held = the row's "All".
    sealed class RowClick : MonoBehaviour, IPointerClickHandler
    {
        public System.Action<bool> OnClick;   // argument: Ctrl held
        public bool Plain;                    // 0.8.0: a plain left click fires too (the admin panel's copy rows: select)
        public void OnPointerClick(PointerEventData e)
        {
            bool left = e.button == PointerEventData.InputButton.Left;
            bool ctrl = ZInput.GetKey(KeyCode.LeftControl) || ZInput.GetKey(KeyCode.RightControl);
            if (Plain) { if (left) OnClick?.Invoke(ctrl); return; }
            if (SmallRules.RowClickTake(left, ctrl) == 0) OnClick?.Invoke(true);
        }
    }

    // Full text of a shortened button label, shown in the window's status line while the pointer is over the button.
    sealed class HoverHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public System.Func<string> Text;
        public System.Action<string> Show;     // Show(text) on enter, Show(null) on exit (the window clears its line if unchanged)
        public void OnPointerEnter(PointerEventData e) { var s = Text?.Invoke(); if (!string.IsNullOrEmpty(s)) Show?.Invoke(s); }
        public void OnPointerExit(PointerEventData e) => Show?.Invoke(null);
    }
}
