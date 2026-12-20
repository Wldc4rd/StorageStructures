// step 2b: checks of the window, deposit, upgrade-cost and size rules (src/Logic/*.cs), no Unity. Each rule has at least
// one check that fails if the rule is removed (named "RULE:" below).
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Logic;

static class LogicTests
{
    static StackInfo S(string key, string name, string type, int typeOrder, int stack, int q = 1) =>
        new StackInfo { Key = key, Name = name, Prefab = key, Type = type, TypeOrder = typeOrder, Stack = stack, Quality = q };

    public static void Run(Action<bool, string> Check)
    {
        // --- dev command gate (Logic/DevGate.cs): always-registered commands refuse at run time unless the synced setting is on
        foreach (var cmd in DevGate.Commands)
        {
            Check(DevGate.Refusal(cmd, true) == null, $"RULE dev gate: {cmd} runs when [Dev] Console commands is on");
            string r = DevGate.Refusal(cmd, false);
            Check(r != null && r.StartsWith(cmd + ":") && !r.Contains("\n") && r.Contains("admin-only"), $"RULE dev gate: {cmd} refuses with ONE line naming the command and the admin-only setting when off");
        }
        Check(DevGate.Commands.SequenceEqual(new[] { "sstruct_fill", "sstruct_stat", "sstruct_upgrade" }), "dev gate: the three command names are sstruct_fill, sstruct_stat, sstruct_upgrade");

        // --- search
        Check(StoreView.Matches("", "Wood", "Wood", "Material"), "RULE search: empty query matches everything");
        Check(StoreView.Matches("WOO", "Wood", "Wood", "Material"), "RULE search: case-insensitive substring of the name");
        Check(StoreView.Matches("blackmetal", "Black metal", "BlackMetal", "Material"), "RULE search: prefab name is searched too");
        Check(StoreView.Matches("trophy", "Deer trophy", "TrophyDeer", "Trophy") && StoreView.Matches("ammo", "Wood arrow", "ArrowWood", "Ammo"), "RULE search: item type is searched");
        Check(!StoreView.Matches("fine wood", "Wood", "Wood", "Material"), "RULE search: every word must match (AND), 'fine wood' is not 'Wood'");
        Check(StoreView.Matches("fine wood", "Fine wood", "FineWood", "Material"), "search: two words both present");
        Check(!StoreView.Matches("bronze", "Wood", "Wood", "Material"), "RULE search: a non-matching word excludes");

        // --- grouping and totals
        var stacks = new List<StackInfo>
        {
            S("Wood", "Wood", "Material", 1, 50), S("Wood", "Wood", "Material", 1, 50), S("Wood", "Wood", "Material", 1, 7),
            S("SpearBronze", "Bronze spear", "OneHandedWeapon", 3, 1, 2), S("SpearBronze", "Bronze spear", "OneHandedWeapon", 3, 1, 4),
            S("ArrowWood", "Wood arrow", "Ammo", 9, 100), S("Bronze", "Bronze", "Material", 1, 30),
            S("MeadHealthMinor", "Minor healing mead", "Consumable", 2, 10),
        };
        var g = StoreView.Group(stacks, null);
        var wood = g.Single(x => x.Key == "Wood");
        Check(g.Count == 5, "RULE grouping: one group per key (8 stacks -> 5 kinds)");
        Check(wood.Total == 107 && wood.Stacks.Count == 3, "RULE grouping: total is the sum of the group's stacks (50+50+7)");
        Check(g.Sum(x => x.Total) == stacks.Sum(s => (long)s.Stack), "grouping: every item counted once");
        var spear = g.Single(x => x.Key == "SpearBronze");
        Check(spear.Stacks[0].Quality == 4, "RULE grouping: inside a group the best quality comes first");
        Check(wood.Stacks[0].Stack == 50 && wood.Stacks[2].Stack == 7, "grouping: then the fullest stack first");

        // --- the three sort orders
        var byName = StoreView.Group(stacks, null); StoreView.Sort(byName, SortBy.Name);
        Check(string.Join(",", byName.Select(x => x.Key)) == "Bronze,SpearBronze,MeadHealthMinor,Wood,ArrowWood", "RULE sort name: alphabetical by shown name, case-insensitive");
        var byAmount = StoreView.Group(stacks, null); StoreView.Sort(byAmount, SortBy.Amount);
        Check(byAmount[0].Key == "Wood" && byAmount[1].Key == "ArrowWood" && byAmount.Last().Key == "SpearBronze", "RULE sort amount: largest total first");
        var byType = StoreView.Group(stacks, null); StoreView.Sort(byType, SortBy.Type);
        Check(string.Join(",", byType.Select(x => x.Key)) == "Bronze,Wood,MeadHealthMinor,SpearBronze,ArrowWood", "RULE sort type: by type order, then name");
        var pinned = StoreView.Group(stacks, new HashSet<string> { "ArrowWood" }); StoreView.Sort(pinned, SortBy.Name);
        Check(pinned[0].Key == "ArrowWood" && pinned[0].Pinned, "RULE pins: pinned kinds come first under any sort");
        var tie = StoreView.Group(new[] { S("B", "Same", "Material", 1, 5), S("A", "Same", "Material", 1, 5) }, null); StoreView.Sort(tie, SortBy.Amount);
        Check(tie[0].Key == "A", "sort: ties broken by key, so the order is stable");

        // --- rows: search filter + expand
        var rows = StoreView.Rows(byName, "", null);
        Check(rows.Count == 5 && rows.All(r => r.IsGroup), "rows: one row per group when nothing is expanded");
        rows = StoreView.Rows(byName, "", new HashSet<string> { "Wood" });
        Check(rows.Count == 8 && rows.Count(r => !r.IsGroup && r.Group.Key == "Wood") == 3, "RULE expand: an expanded group lists its single stacks under it");
        rows = StoreView.Rows(byName, "bronze", null);
        Check(rows.Count == 2 && rows.All(r => r.Group.Name.ToLowerInvariant().Contains("bronze")), "RULE rows: the search filters the groups");

        // --- virtualisation
        Check(StoreView.Window(2400, 14, 0f) == (0, 14), "RULE virtual: at the top only 14 rows are built of 2,400");
        Check(StoreView.Window(2400, 14, 1f) == (2386, 14), "virtual: at the bottom, the last 14");
        Check(StoreView.Window(5, 14, 0.5f) == (0, 5), "virtual: fewer rows than the window");
        Check(StoreView.Window(0, 14, 0f) == (0, 0), "virtual: empty");

        // --- take X across stacks
        var plan = StoreView.TakePlan(wood, 60);
        Check(plan.Count == 2 && plan[0].amount == 50 && plan[1].amount == 10, "RULE take X: 60 wood = 50 from the first stack + 10 from the next");
        Check(StoreView.TakePlan(wood, 1000).Sum(p => p.amount) == 107, "RULE take X: never more than is stored");

        // --- deposit exclusions
        var kinds = new HashSet<string> { "Wood", "Stone" };
        var pins = new HashSet<string> { "Resin" };
        var mine = new List<PlayerStack>
        {
            new PlayerStack { Key = "Wood", Row = 0 },                    // hotbar
            new PlayerStack { Key = "Wood", Row = 2 },
            new PlayerStack { Key = "Stone", Row = 1, Equipped = true },  // equipped
            new PlayerStack { Key = "Resin", Row = 3 },                    // pinned
            new PlayerStack { Key = "Flint", Row = 2 },
            new PlayerStack { Key = "Wishbone", Row = 2, Quest = true },
            new PlayerStack { Key = "Stone", Row = 3 },
        };
        var all = DepositRules.Select(mine, DepositMode.EverythingElse, kinds, pins);
        Check(!all.Any(s => s.Row == 0), "RULE deposit all: hotbar row kept");
        Check(!all.Any(s => s.Equipped), "RULE deposit all: equipped items kept");
        Check(!all.Any(s => s.Key == "Resin"), "RULE deposit all: pinned kinds kept");
        Check(!all.Any(s => s.Quest), "RULE deposit all: quest items kept");
        Check(all.Count == 3 && all.Any(s => s.Key == "Flint"), "deposit all: everything else goes (Wood row 2, Flint, Stone row 3)");
        var same = DepositRules.Select(mine, DepositMode.AllOfStoredKinds, kinds, pins);
        Check(same.All(s => kinds.Contains(s.Key)) && !same.Any(s => s.Key == "Flint"), "RULE deposit kinds: only kinds already stored");
        Check(same.Any(s => s.Row == 0) && !same.Any(s => s.Equipped), "deposit kinds: hotbar stacks of a stored kind do go (as vanilla place-stacks), equipped never");
        // 0.8.5: reserved slots (inventory mods' equipment / food / quiver / ring cells)
        var slotted = new List<PlayerStack>
        {
            new PlayerStack { Key = "Wood", Row = 2 },
            new PlayerStack { Key = "Wood", Row = 6, Reserved = true },
            new PlayerStack { Key = "ArrowWood", Row = 5, Reserved = true },
        };
        Check(DepositRules.Select(slotted, DepositMode.EverythingElse, kinds, pins).Count == 1, "RULE deposit all: a reserved-slot stack is kept");
        Check(DepositRules.Select(slotted, DepositMode.AllOfStoredKinds, kinds, pins).Count == 1, "RULE deposit kinds: a reserved-slot stack is kept even when its kind is stored");
        Check(DepositRules.Reserved(1, true, false) && DepositRules.Reserved(7, true, true), "RULE reserved: the inventory mod's 'keep' is followed in any row");
        Check(!DepositRules.Reserved(7, false, true) && !DepositRules.Reserved(1, false, true), "reserved: the inventory mod's 'may go' is followed in any row");
        Check(DepositRules.Reserved(4, null, true) && DepositRules.Reserved(9, null, true), "RULE reserved: no answer from a mod -> rows past the game's four are kept");
        Check(!DepositRules.Reserved(3, null, true) && !DepositRules.Reserved(0, null, true), "reserved: no answer -> the game's own four rows are not reserved");
        Check(!DepositRules.Reserved(4, null, false), "reserved: setting off and no answer -> extra rows go");
        Check(DepositRules.FormatPins(DepositRules.ParsePins("b|a||a")) == "a|b", "pins: stored sorted, duplicates and empties dropped");

        // --- upgrade cost parsing
        var c = Cost.Parse("Wood:120, Stone:20", out string err);
        Check(err == null && c.Count == 2 && c[0].Prefab == "Wood" && c[0].Amount == 120 && c[1].Amount == 20, "RULE cost: 'Wood:120, Stone:20' parses");
        Check(Cost.Parse("", out err).Count == 0 && err == null, "cost: blank = free");
        var twice = Cost.Parse("Wood:10,Wood:5", out err);
        Check(twice.Count == 1 && twice[0].Amount == 15, "RULE cost: the same item twice is summed");
        Check(Cost.Parse("Wood120", out err) == null && err != null, "RULE cost: missing colon refused (no guessed cost)");
        Check(Cost.Parse("Wood:0", out err) == null && Cost.Parse("Wood:-3", out err) == null && Cost.Parse("Wood:x", out err) == null, "RULE cost: amount must be a positive whole number");
        Check(Cost.Parse(":5", out err) == null, "cost: missing name refused");

        // --- pay from stock
        var cost = Cost.Parse("Wood:120,Stone:20,Bronze:10", out err);
        var inP = new Dictionary<string, int> { ["Wood"] = 100, ["Stone"] = 30 };
        var inS = new Dictionary<string, int> { ["Wood"] = 500, ["Bronze"] = 4 };
        var pay = Cost.Plan(cost, k => inP.TryGetValue(k, out var v) ? v : 0, k => inS.TryGetValue(k, out var v) ? v : 0);
        Check(pay[0].FromPlayer == 100 && pay[0].FromStore == 20 && pay[0].Missing == 0, "RULE pay: player's inventory first, the rest from storage (100 + 20 wood)");
        Check(pay[1].FromPlayer == 20 && pay[1].FromStore == 0, "RULE pay: storage untouched when the player has enough");
        Check(pay[2].Missing == 6 && !Cost.Affordable(pay), "RULE pay: 10 bronze with 4 stored -> 6 missing, refused");
        inS["Bronze"] = 10;
        pay = Cost.Plan(cost, k => inP.TryGetValue(k, out var v) ? v : 0, k => inS.TryGetValue(k, out var v) ? v : 0);
        Check(Cost.Affordable(pay) && pay.Sum(p => p.FromPlayer + p.FromStore) == 150, "pay: affordable, exactly the cost taken (150)");

        // --- tier ranges per piece (the author's choice 1)
        var cap = new[] { 120, 240, 600, 1200, 2400 };
        Check(cap[Tiers.Min(Size.Shed)] == 120 && cap[Tiers.Max(Size.Shed)] == 240, "RULE sizes: shed 120 to 240");
        Check(cap[Tiers.Min(Size.Storehouse)] == 600 && cap[Tiers.Max(Size.Storehouse)] == 1200, "RULE sizes: storehouse 600 to 1,200");
        Check(cap[Tiers.Min(Size.Warehouse)] == 2400 && cap[Tiers.Max(Size.Warehouse)] == 2400, "RULE sizes: warehouse 2,400");
        Check(Tiers.Effective(Size.Storehouse, 0) == 2, "RULE sizes: a new storehouse starts at its first tier (600), not 120");
        Check(Tiers.Effective(Size.Warehouse, 0) == 4, "sizes: a step 1a sstruct_warehouse (stored tier 0) runs at 2,400");
        Check(Tiers.CanUpgrade(Size.Shed, 0) && !Tiers.CanUpgrade(Size.Shed, 1), "RULE sizes: a shed upgrades once, then must be replaced");
        Check(Tiers.Next(Size.Shed, 0) == 1 && Tiers.Next(Size.Storehouse, 2) == 3, "sizes: next tier inside the size");
        Check(!Tiers.CanUpgrade(Size.Warehouse, 4), "sizes: the warehouse has no upgrade");
        Check(Tiers.Effective(Size.Shed, 3) == 3, "RULE never shrink: a stored tier above the size's range is kept, not clamped down");
    }
}
