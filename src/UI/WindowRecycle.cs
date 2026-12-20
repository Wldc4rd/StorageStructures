// recycle r2 (internal design note design-recycle-r1.md). The Recycle button on a row: shown only while SeneaL Recycle offers
// recycling (Compat/SeneaLRecycle.cs) and, on a group row, only when every stack in the group is identical for this purpose
// (RecycleRules.GroupUniform; otherwise the expanded stack rows carry it). A click asks the mod's rules and the game for that one stack
// and either shows the refusal in the status line or the confirm box (the admin panel's box, AdminPanelView.ShowConfirm) with what is
// destroyed and exactly what comes back. Confirm re-asks (the item or the rules may have changed since) and recycles inside the same
// building through Transfer.Recycle, all or nothing. No recycle-all, no multi-row, no key that skips the confirm. Any failure here is
// caught at the button: one ERROR line, the window otherwise works as 395bfd7 does. Not run in a client.
using System;
using StorageStructures.Logic;

namespace StorageStructures.UI
{
    public sealed partial class WarehouseWindow
    {
        static bool recycleFailed;

        // Read once per Redraw (one reflection property read; the mod's On is a few field reads).
        bool recycleOffered;

        void RefreshRecycleOffered()
        {
            try { recycleOffered = Compat.SeneaLRecycle.Offered; }
            catch (Exception e) { recycleOffered = false; RecycleError("offer", e); }
        }

        bool RecycleShownFor(ViewRow v) => recycleOffered && (!v.IsGroup || RecycleRules.GroupUniform(v.Group.Stacks));

        void OnRecycle(int rowSlot)
        {
            try
            {
                int index = rows[rowSlot].Index;
                var p = Player.m_localPlayer;
                if (!p || !open || !open.IsOwner() || index < 0 || index >= view.Count) return;
                var v = view[index];
                if (!RecycleShownFor(v)) { SetStatus("Recycling is not available for this row."); return; }
                var s = v.IsGroup ? v.Group.Stacks[0] : v.Stack;   // a uniform group: its first stack (the same as every other)
                var it = (ItemDrop.ItemData)s.Ref;
                var a = Compat.SeneaLRecycle.Ask(p, it);
                if (a == null) { dirty = true; SetStatus("Recycling is not available (see the log)."); return; }
                string no = RecycleRules.Refusal(a);
                if (no != null) { SetStatus(no); return; }
                int amount = RecycleRules.RemoveAmount(a);
                var inv = open.GetInventory();
                if (!RecycleRules.Fits(a.Gives, Transfer.Room(inv, a.Gives), inv.GetEmptySlots(), amount == it.m_stack))
                {
                    SetStatus(RecycleRules.NoRoom(a.Gives, Transfer.Room(inv, a.Gives), inv.GetEmptySlots(), amount == it.m_stack));
                    return;
                }
                string name = v.Group.Name;
                string rarity = v.IsGroup ? v.Group.Cells.Rarity : s.Cells.Rarity;
                string before = RecycleRules.Done(name, amount, a.Gives);
                ShowConfirm(RecycleRules.Confirm(name, it.m_quality, s.MaxQuality, amount, a.Gives, rarity), () => DoRecycle(it, name, before));
            }
            catch (Exception e) { RecycleError("button", e); SetStatus("Recycling failed; see the log. Nothing was changed."); }
        }

        // On Confirm: ask again and recycle only when the answer is the same one the player confirmed.
        void DoRecycle(ItemDrop.ItemData it, string name, string confirmed)
        {
            try
            {
                var p = Player.m_localPlayer;
                if (!p || !open || !open.IsOwner()) { SetStatus("The building is no longer open; nothing was changed."); return; }
                var a = Compat.SeneaLRecycle.Ask(p, it);
                string no = a == null ? "Recycling is not available (see the log)." : RecycleRules.Refusal(a);
                if (no != null) { SetStatus(no + " Nothing was changed."); return; }
                int amount = RecycleRules.RemoveAmount(a);
                if (RecycleRules.Done(name, amount, a.Gives) != confirmed) { SetStatus("The item or the recycling rules changed since you were asked; nothing was changed. Try again."); return; }
                string result = Transfer.Recycle(open, it, a);
                dirty = true;
                SetStatus(result ?? confirmed);
            }
            catch (Exception e) { RecycleError("confirm", e); dirty = true; SetStatus("Recycling failed; see the log."); }
        }

        static void RecycleError(string where, Exception e)
        {
            if (recycleFailed) return;
            recycleFailed = true;
            Plugin.Log.LogError($"Storage Structures: recycle ({where}) failed ({e.GetType().Name}: {e.Message}); the Recycle button may not work this session. Rows, take and deposit are unaffected.");
        }
    }
}
