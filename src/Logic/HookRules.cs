// The decisions the game-side guard hooks (src/WriteGuardHooks.cs) make, as plain C# so tests reach them: each hook is a one-line
// call here with the facts it has (is this inventory a building of ours; the guard's verdict for it; is the game dropping a
// destroyed container's items). A hook that stops calling these is caught by the source pin of the whole hook file (tests).
namespace StorageStructures.Logic
{
    public enum MapState { Ok, Missing, Replaced }

    public static class HookRules
    {
        // An add or remove on an inventory: not a building of ours -> the game decides; ours -> only when the verdict is Ok.
        public static bool ChangeAllowed(bool isBuilding, WriteVerdict verdict) => !isBuilding || verdict == WriteVerdict.Ok;

        // A remove: the game's own drop of a destroyed container's items is the only bypass (Container.OnDestroyed loops while the
        // inventory holds items, game code), and an unloaded building is never destroyed by damage (MayHold).
        public static bool RemoveAllowed(int destroying, bool changeAllowed) => destroying > 0 || changeAllowed;

        // A move between two inventories (Inventory.MoveAll, MoveItemToThis, StackAll: game code adds to the target first and removes
        // from the source second): decided BEFORE anything moves, so a refused side never leaves a duplicate or a loss.
        public static bool MoveAllowed(int destroying, bool targetAllowed, bool sourceAllowed) => destroying > 0 || (targetAllowed && sourceAllowed);

        // Inventory.CanAddItem on a building of ours: "no room" while the guard refuses, so callers that ask first do not try.
        public static bool CanAdd(bool gameSaysRoom, bool isBuilding, WriteVerdict verdict) => gameSaysRoom && ChangeAllowed(isBuilding, verdict);

        // Inventory.Load on a building's inventory: only while the game's own Container.Load runs (the hook marks InLoad).
        public static bool LoadAllowed(bool inContainerLoad) => inContainerLoad;

        // The inventory -> building map, checked when a building is written: Missing = this inventory was never mapped (its Awake
        // hook did not run); Replaced = the building's inventory object is not the one mapped (a new Inventory was assigned after
        // Awake). Either leaves every inventory-side guard blind for that building until it is mapped again.
        public static MapState MapCheck(bool mapped, bool mappedToThisBuilding) => !mapped ? MapState.Missing : mappedToThisBuilding ? MapState.Ok : MapState.Replaced;
    }
}
