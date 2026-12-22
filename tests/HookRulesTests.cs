// safe-r2: the decisions of the game-side guard hooks (src/Logic/HookRules.cs), one check per hook and per branch. The hooks
// themselves are pinned whole in GuardWiringTests.
using System;
using StorageStructures.Logic;

static class HookRulesTests
{
    public static void Run(Action<bool, string> Check)
    {
        var refusals = new[] { WriteVerdict.NotLoaded, WriteVerdict.EmptyOverFull, WriteVerdict.Stale, WriteVerdict.WrongWidth, WriteVerdict.TooFewRows };

        // adds / removes
        Check(HookRules.ChangeAllowed(false, WriteVerdict.NotLoaded) && HookRules.ChangeAllowed(true, WriteVerdict.Ok), "HOOK change: a chest that is not ours is the game's; ours with verdict Ok is allowed");
        bool allRefused = true; foreach (var v in refusals) allRefused &= !HookRules.ChangeAllowed(true, v);
        Check(allRefused, "HOOK change (S15 class): every refusing verdict refuses an add or remove on our building");
        Check(!HookRules.RemoveAllowed(0, false) && HookRules.RemoveAllowed(0, true), "HOOK remove: follows the change decision");
        Check(HookRules.RemoveAllowed(1, false), "HOOK remove: the game's drop of a destroyed container's items is the one bypass");

        // moves (S4 MoveAll, S5 StackAll, S13 MoveItemToThis)
        Check(HookRules.MoveAllowed(0, true, true), "HOOK move: both sides allowed -> the move runs");
        Check(!HookRules.MoveAllowed(0, false, true), "HOOK move (S4/S5/S13): target refused -> nothing moves");
        Check(!HookRules.MoveAllowed(0, true, false), "HOOK move (S4/S5/S13): source refused -> nothing moves");
        Check(!HookRules.MoveAllowed(0, false, false), "HOOK move: both refused -> nothing moves");
        Check(HookRules.MoveAllowed(1, false, false), "HOOK move: while the game drops a destroyed container's items its MoveAll runs");
        Check(!HookRules.MoveAllowed(-1, false, true), "HOOK move: a negative destroy count is not a bypass");

        // CanAddItem (S15)
        Check(!HookRules.CanAdd(false, false, WriteVerdict.Ok) && !HookRules.CanAdd(false, true, WriteVerdict.Ok), "HOOK no room: the game's own 'no room' stands");
        Check(HookRules.CanAdd(true, false, WriteVerdict.NotLoaded), "HOOK no room: a chest that is not ours keeps the game's answer");
        Check(HookRules.CanAdd(true, true, WriteVerdict.Ok), "HOOK no room: our loaded, in-sync building has room when the game says so (the deposit hotkey keeps working)");
        bool noRoom = true; foreach (var v in refusals) noRoom &= !HookRules.CanAdd(true, true, v);
        Check(noRoom, "HOOK no room (S15): every refusing verdict turns the game's 'room' into 'no room' on our building");

        // Inventory.Load outside Container.Load
        Check(HookRules.LoadAllowed(true), "HOOK load: the game's own Container.Load fills the inventory");
        Check(!HookRules.LoadAllowed(false), "HOOK load: Inventory.Load on our building by anyone else is refused (the list would not be what the guard knows)");

        // the inventory -> building map (S9)
        Check(HookRules.MapCheck(true, true) == MapState.Ok, "HOOK map: mapped to this building -> ok");
        Check(HookRules.MapCheck(false, false) == MapState.Missing, "HOOK map (S9): never mapped -> Missing (a missed Awake leaves every inventory guard off)");
        Check(HookRules.MapCheck(true, false) == MapState.Replaced, "HOOK map (S9): mapped to another building -> Replaced (the inventory object was swapped after Awake)");
        Check(HookRules.MapCheck(false, true) == MapState.Missing, "HOOK map: an unmapped inventory is Missing whatever the second flag says");

        // Model of the hole S9 found: the map is a table inventory -> building; an add asks the map for the building and, finding
        // none, lets the game decide (ChangeAllowed(false, ..)). With the Awake registration skipped the add on an UNLOADED building
        // passes; the self-check at the first load (MapCheck -> register) closes it before the next add.
        {
            var map = new System.Collections.Generic.Dictionary<object, object>();
            object inv = new object(), building = new object();
            var st = new WriteGuardState();   // never loaded
            bool Add() { bool isOurs = map.TryGetValue(inv, out var b) && ReferenceEquals(b, building); return HookRules.ChangeAllowed(isOurs, isOurs ? WriteGuard.DecideChange(st, new WriteFacts(), true) : WriteVerdict.Ok); }
            Check(Add(), "MODEL S9: with the Awake registration missing, an add on an unloaded building is NOT refused (the hole)");
            var state = HookRules.MapCheck(map.ContainsKey(inv), false);
            if (state != MapState.Ok) map[inv] = building;   // the self-check's repair
            Check(state == MapState.Missing && !Add(), "MODEL S9: the self-check at load finds the inventory unregistered, registers it, and the next add is refused");
            object newInv = new object(); map[newInv] = new object();   // a different building's inventory, or a replaced object mapped elsewhere
            Check(HookRules.MapCheck(true, false) == MapState.Replaced, "MODEL S9: an inventory mapped to another building is reported Replaced and re-mapped");
        }
    }
}
