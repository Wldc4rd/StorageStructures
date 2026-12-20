// 0.5.0 task A: the decisions of Compat/SeneaL.cs as plain C# (checked in tests/).
namespace StorageStructures.Logic
{
    public static class CompatRules
    {
        // Open one of our buildings without the game's container slot (so SeneaL UI draws no chest panel)? Only for a granted open
        // of OUR building, on a client with a local player, with SeneaL UI loaded and the setting on. Everything else: vanilla.
        public static bool Detach(bool granted, bool ours, bool hasPlayer, bool uiLoaded, bool setting)
            => granted && ours && hasPlayer && uiLoaded && setting;

        // Ctrl+click on the player's grid while a detached building is open: deposit into the building (true) instead of the
        // vanilla branch, which drops the item on the ground when the container slot is empty. Equipped and quest items are not
        // deposited, but the vanilla ground drop is still blocked.
        public static bool CtrlClickHandled(bool detachedOpen, bool moveModifier, bool fromPlayerGrid, bool dragging)
            => detachedOpen && moveModifier && fromPlayerGrid && !dragging;

        public static bool CtrlClickDeposits(bool owner, bool equipped, bool quest) => owner && !equipped && !quest;
    }
}
