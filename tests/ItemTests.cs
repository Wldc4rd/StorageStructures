// 0.5.0 task B (COMPAT.md C2): item fidelity. Pure stack planning (src/Logic/StackPlan.cs) plus checks against the REAL
// game type ItemDrop.ItemData from refs/assembly_valheim.dll (Clone, field list, ItemKeys.Of). The game's Inventory cannot be
// driven here (its AddItem touches Player, whose static constructor needs Unity), so the moves themselves are not run.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using StorageStructures;
using StorageStructures.Logic;

static class ItemTests
{
    static ItemDrop.ItemData Item(string name, int stack, int max = 50)
    {
        var it = new ItemDrop.ItemData();
        it.m_shared = new ItemDrop.ItemData.SharedData { m_name = name, m_maxStackSize = max, m_maxQuality = 1 };
        it.m_stack = stack;
        it.m_worldLevel = 0;
        return it;
    }

    static StackKey K(string name, string custom = "") => new StackKey { Name = name, Custom = custom };

    public static void Run(Action<bool, string> Check)
    {
        // --- pure planning ---
        var held = new List<Held>
        {
            new Held { X = 0, Y = 0, Stack = 40, Max = 50, Key = K("$wood", "1:a=1") },
            new Held { X = 1, Y = 0, Stack = 10, Max = 50, Key = K("$wood") },
            new Held { X = 2, Y = 0, Stack = 50, Max = 50, Key = K("$wood") },
        };
        var plain = K("$wood");
        var m = StackPlan.Merges(held, plain, 30, 50);
        Check(m.Count == 1 && m[0].X == 1 && m[0].Amount == 30, "RULE merge only into an equal key with room (not the custom-data stack, not the full one)");
        Check(StackPlan.Merges(held, plain, 60, 50).Sum(s => s.Amount) == 40, "merge never exceeds the room of equal stacks (rest goes to empty cells)");
        Check(StackPlan.Merges(held, K("$wood", "1:a=2"), 5, 50).Count == 0, "RULE two items differing only in custom data never merge");
        Check(StackPlan.Merges(held, plain, 5, 1).Count == 0, "non-stackables (max 1) never merge");
        Check(StackPlan.GameMergeWouldLose(held, plain, 50), "detects that the game's name/quality/level merge could hit the custom-data stack");
        Check(!StackPlan.GameMergeWouldLose(held.Skip(1).ToList(), plain, 50), "no differing stack with room: the game's path is kept");
        Check(!StackPlan.GameMergeWouldLose(held, K("$stone"), 50), "other names never count");
        var free = StackPlan.EmptyCells(new[] { new Cell(0, 0), new Cell(1, 0), new Cell(2, 0) }, 3, 2);
        Check(free.Count == 3 && free[0].X == 0 && free[0].Y == 1, "empty cells: top row first, left to right, skipping used cells");
        Check(StackPlan.Room(held, plain, 50, 2) == 140, "room = equal-key room (40) + 2 free cells x 50");
        Check(StackPlan.Room(held, K("$wood", "1:a=9"), 50, 0) == 0, "no room in stacks of another key");
        Check(StackKey.Canon(new Dictionary<string, string> { { "b", "2" }, { "a", "1" } }) == StackKey.Canon(new Dictionary<string, string> { { "a", "1" }, { "b", "2" } }),
            "custom data compared regardless of dictionary order");
        Check(StackKey.Canon(new Dictionary<string, string> { { "a=b", "c" } }) != StackKey.Canon(new Dictionary<string, string> { { "a", "b=c" } }),
            "custom data canon is unambiguous (key length prefix)");

        // --- real game ItemData ---
        var a = Item("$item_test", 7);
        a.m_quality = 3; a.m_variant = 2; a.m_durability = 55.5f; a.m_worldLevel = 4; a.m_pickedUp = true;
        a.m_crafterID = 123456789L; a.m_crafterName = "Builder"; a.m_cheated = true; a.m_customData["socket"] = "ruby"; a.m_customData["lvl"] = "12";
        var b = a.Clone();
        var fields = typeof(ItemDrop.ItemData).GetFields(BindingFlags.Instance | BindingFlags.Public);
        var differ = fields.Where(f => f.Name != "m_customData" && !Equals(f.GetValue(a), f.GetValue(b))).Select(f => f.Name).ToList();
        Check(differ.Count == 0, "ROUND TRIP: ItemData.Clone (our withdrawal copy) keeps every public field (" + fields.Length + " fields; differ: " + string.Join(",", differ) + ")");
        Check(!ReferenceEquals(a.m_customData, b.m_customData) && StackKey.Canon(a.m_customData) == StackKey.Canon(b.m_customData),
            "ROUND TRIP: custom data copied entry for entry into its own dictionary");
        Check(ItemKeys.Of(a).Equals(ItemKeys.Of(b)), "a clone has the same stack key");
        string[] saved = { "m_stack", "m_durability", "m_quality", "m_variant", "m_worldLevel", "m_pickedUp", "m_crafterID", "m_crafterName",
            "m_customData", "m_gridPos", "m_equipped", "m_cheated", "m_dropPrefab", "m_shared" };
        Check(saved.All(n => fields.Any(f => f.Name == n)), "every field ItemData.Save writes exists on the game type we build against");

        // Each identity field alone changes the key; stack, grid position, pickedUp and equipped do not.
        Func<Action<ItemDrop.ItemData>, bool> differs = change => { var c = a.Clone(); change(c); return !ItemKeys.Of(c).Equals(ItemKeys.Of(a)); };
        Check(differs(c => c.m_customData["socket"] = "jade"), "key: custom data value");
        Check(differs(c => c.m_customData.Remove("lvl")), "key: custom data entry missing");
        Check(differs(c => c.m_quality = 2) && differs(c => c.m_variant = 1) && differs(c => c.m_worldLevel = 5), "key: quality, variant, world level");
        Check(differs(c => c.m_crafterID = 1L) && differs(c => c.m_crafterName = "Other") && differs(c => c.m_cheated = false), "key: crafter id, crafter name, cheat flag");
        Check(!differs(c => c.m_stack = 1) && !differs(c => c.m_pickedUp = false) && !differs(c => c.m_gridPos = new Vector2i(3, 3)), "key ignores stack, pickedUp, grid position");
        a.m_shared.m_useDurability = true;
        Check(differs(c => c.m_durability = 10f), "key: durability when the item uses it");
        a.m_shared.m_useDurability = false;
        Check(!differs(c => c.m_durability = 10f), "durability ignored when the item does not use it");
    }
}

// 0.5.0 task A: checks of src/Logic/CompatRules.cs (the decisions of Compat/SeneaL.cs).
static class CompatTests
{
    public static void Run(Action<bool, string> Check)
    {
        Check(CompatRules.Detach(true, true, true, true, true), "RULE SeneaL loaded + setting on: our granted open goes without the container slot");
        Check(!CompatRules.Detach(true, true, true, false, true), "RULE no SeneaL UI: the 0.4.0 open path, unchanged");
        Check(!CompatRules.Detach(true, true, true, true, false), "setting off: the 0.4.0 open path");
        Check(!CompatRules.Detach(true, false, true, true, true), "RULE other containers are never touched");
        Check(!CompatRules.Detach(false, true, true, true, true), "a refused open ($msg_inuse) stays vanilla");
        Check(!CompatRules.Detach(true, true, false, true, true), "no local player (server): vanilla");
        Check(CompatRules.CtrlClickHandled(true, true, true, false), "RULE Ctrl+click in the player grid while detached is ours (never the vanilla ground drop)");
        Check(!CompatRules.CtrlClickHandled(false, true, true, false), "no detached building: vanilla Ctrl+click");
        Check(!CompatRules.CtrlClickHandled(true, false, true, false), "plain clicks and splits: vanilla");
        Check(!CompatRules.CtrlClickHandled(true, true, false, false), "clicks outside the player grid: vanilla");
        Check(!CompatRules.CtrlClickHandled(true, true, true, true), "while dragging: vanilla drop handling");
        Check(CompatRules.CtrlClickDeposits(true, false, false), "Ctrl+click deposits a plain stack as owner");
        Check(!CompatRules.CtrlClickDeposits(true, true, false) && !CompatRules.CtrlClickDeposits(true, false, true) && !CompatRules.CtrlClickDeposits(false, false, false),
            "equipped, quest items and non-owner: not deposited (and not dropped)");
    }
}
