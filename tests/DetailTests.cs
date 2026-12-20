// item detail r1: the detail columns, the range text, the rarity parse, the new sorts with direction and the search match
// (src/Logic/ItemDetail.cs, src/Logic/StoreView.cs). Each rule has a check that fails if the rule is removed ("RULE:").
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Logic;

static class DetailTests
{
    static StackInfo S(string key, string name, string type, int stack, int q = 1, int maxQ = 4, int dur = -1, StatKind kind = StatKind.None, float stat = 0f, float weight = 0f, RarityInfo rarity = null) =>
        new StackInfo { Key = key, Name = name, Prefab = key, Type = type, TypeOrder = type.GetHashCode() & 0xff, Stack = stack, Quality = q, MaxQuality = maxQ, DurabilityPct = dur, Kind = kind, Stat = stat, Weight = weight, Rarity = rarity ?? RarityInfo.None };

    static string Keys(List<GroupInfo> g) => string.Join(",", g.Select(x => x.Key));

    public static void Run(Action<bool, string> Check)
    {
        // --- single-stack cells
        Check(Columns.Quality(3, 4) == "q3", "RULE cell quality: q3");
        Check(Columns.Quality(1, 1) == "", "RULE cell quality: blank for an item that cannot level (wood)");
        Check(Columns.Quality(2, 1) == "q2", "cell quality: a mod-levelled item past its max still shows (Reforged Potential)");
        Check(Columns.Durability(-1) == "" && Columns.Durability(73) == "73%", "RULE cell durability: percent, blank without durability");
        Check(Columns.Weight(0f) == "" && Columns.Weight(2.5f) == "2.5" && Columns.Weight(100.4f) == "100" && Columns.Weight(12f) == "12", "RULE cell weight: one decimal under 100, whole above, blank at 0");
        Check(Columns.Stat(StatKind.Damage, 35.4f) == "35 dmg" && Columns.Stat(StatKind.Armor, 12f) == "12 arm" && Columns.Stat(StatKind.Block, 20f) == "20 blk", "RULE cell stat: damage / armor / block with a unit");
        Check(Columns.Stat(StatKind.Food, 40f, 15f) == "40/15" && Columns.Stat(StatKind.Food, 25f, 25f, 40f) == "25/25/40", "RULE cell stat: food health/stamina, eitr only when it has some");
        Check(Columns.Stat(StatKind.None, 99f) == "" && Columns.Stat(StatKind.Damage, 0f) == "", "RULE cell stat: blank for materials and for a zero");
        Check(Columns.KindOf("OneHandedWeapon") == StatKind.Damage && Columns.KindOf("Bow") == StatKind.Damage && Columns.KindOf("Ammo") == StatKind.Damage, "RULE stat kind: weapons, bows and ammo are damage");
        Check(Columns.KindOf("Chest") == StatKind.Armor && Columns.KindOf("Helmet") == StatKind.Armor && Columns.KindOf("Shield") == StatKind.Block && Columns.KindOf("Consumable") == StatKind.Food, "RULE stat kind: armour, shield, food");
        Check(Columns.KindOf("Material") == StatKind.None && Columns.KindOf("Trophy") == StatKind.None && Columns.KindOf(null) == StatKind.None, "stat kind: everything else none");

        // --- range text on group rows
        Check(Columns.QualityRange(1, 4, 4) == "q1-4", "RULE range: differing qualities show q1-4, never one value");
        Check(Columns.QualityRange(3, 3, 4) == "q3" && Columns.QualityRange(1, 1, 1) == "", "range: equal qualities collapse to one cell");
        Check(Columns.DurabilityRange(40, 100) == "40-100%" && Columns.DurabilityRange(-1, -1) == "" && Columns.DurabilityRange(80, 80) == "80%", "RULE range: durability span, blank when none");
        Check(Columns.Range(StatKind.Damage, 12f, 35f, "12 dmg") == "12-35 dmg", "RULE range: stat span with the unit");
        Check(Columns.Range(StatKind.Damage, 35f, 35f, "35 dmg") == "35 dmg" && Columns.Range(StatKind.None, 0f, 9f, "x") == "", "range: equal stat is the one cell; none is blank");
        Check(Columns.Range(StatKind.Food, 20f, 40f, null) == "20-40", "range: food span has no unit");

        // --- rarity parse: Forge of Enchantment sockets
        var foe = RarityRules.ParseFoe("2|TrophyDeer:3:fire.aura:0.7:0,TrophyBoar:5:-:0.2:1");
        Check(foe.Rank == 5 && foe.Name == "Legendary" && foe.Affixes == 1 && foe.Source == "foe", "RULE rarity foe: highest socket rarity names the item (5 = Legendary), effects counted (one '-' socket has none)");
        Check(foe.Text == "Legendary \u27261", "RULE rarity text: name + affix count");
        Check(RarityRules.ParseFoe("1|TrophyDeer:2:?a=0.5/b=0.7:0:0").Affixes == 0 && RarityRules.ParseFoe("1|TrophyDeer:2:?a=0.5/b=0.7:0:0").Rank == 2, "rarity foe: a pending (?) socket has no effect yet but keeps its rarity");
        Check(RarityRules.ParseFoe("2|").Rank == 0, "RULE rarity foe: open sockets, none filled = no rarity (the mod shows none either)");
        Check(RarityRules.ParseFoe(null).Rank == 0 && RarityRules.ParseFoe("").Rank == 0, "RULE rarity foe: missing = blank");
        Check(RarityRules.ParseFoe("garbage").Rank == 0 && RarityRules.ParseFoe("x|a:b:c:d:e").Rank == 0 && RarityRules.ParseFoe("1|TrophyDeer:0:-:0:0").Rank == 0 && RarityRules.ParseFoe("1|TrophyDeer:3:-").Rank == 0, "RULE rarity foe: garbled data = blank, never a throw");
        Check(RarityRules.ParseFoe("1|TrophyDeer:9:-:0:0").Rank == 6 && RarityRules.ParseFoe("1|TrophyDeer:9:-:0:0").Name == "Mythic", "rarity foe: a rarity past 6 clamps to Mythic (the mod clamps the same)");
        // --- rarity parse: Path of Valheiman pt.rarity
        var pov = RarityRules.ParsePov("rare", null);
        Check(pov.Rank == 3 && pov.Name == "Rare" && pov.Affixes == 0 && pov.Source == "pov", "RULE rarity pov: id ranks common<magic<rare<unique<legendary; shown capitalised");
        Check(RarityRules.ParsePov("legendary", "aff").Text == "Legendary \u2726" && RarityRules.ParsePov("Unique ", null).Rank == 4, "rarity pov: affix data present = a star without a count; id trimmed, case-free");
        Check(RarityRules.ParsePov("weird", null).Rank == 1 && RarityRules.ParsePov("weird", null).Name == "weird" && RarityRules.ParsePov("  ", null).Rank == 0, "rarity pov: an unknown id still shows as a mark of rank 1; blank id = none");
        // --- the entry point
        var custom = new Dictionary<string, string> { [RarityRules.FoeKey] = "1|TrophyDeer:4:fire:0.5:0", [RarityRules.PovKey] = "magic" };
        Check(RarityRules.Parse(custom, false, 1).Name == "Epic", "RULE rarity: with two mods marking, the higher rank wins the cell");
        Check(RarityRules.Parse(null, false, 3).Rank == 0 && RarityRules.Parse(new Dictionary<string, string>(), false, 3).Rank == 0, "RULE rarity: no custom data = blank (vanilla items)");
        Check(RarityRules.Parse(new Dictionary<string, string> { ["other.mod"] = "x" }, false, 1).Rank == 0, "rarity: unrelated keys ignored");
        Check(RarityRules.Parse(null, true, 4).Name == "Epic" && RarityRules.Parse(null, true, 1).Name == "Normal", "RULE rarity: a Forge of Enchantment trophy's rarity is its quality");
        Check(RarityRules.Parse(null, false, 4).Rank == 0, "rarity: a trophy without Forge of Enchantment has no rarity");

        // --- group cells
        var sword1 = S("SwordBronze", "Bronze sword", "OneHandedWeapon", 1, 1, 4, 100, StatKind.Damage, 35f, 2f);
        var sword4 = S("SwordBronze", "Bronze sword", "OneHandedWeapon", 1, 4, 4, 40, StatKind.Damage, 53f, 2f, RarityRules.ParseFoe("1|TrophyDeer:4:fire:0.5:0"));
        var wood = S("Wood", "Wood", "Material", 50, 1, 1, -1, StatKind.None, 0f, 100f);
        var wood2 = S("Wood", "Wood", "Material", 20, 1, 1, -1, StatKind.None, 0f, 40f);
        var g = StoreView.Group(new[] { sword1, sword4, wood, wood2 }, null);
        var sw = g.Single(x => x.Key == "SwordBronze"); var wd = g.Single(x => x.Key == "Wood");
        Check(sw.Cells.Quality == "q1-4" && sw.Cells.Durability == "40-100%" && sw.Cells.Stat == "35-53 dmg", "RULE group cells: differing stacks show ranges");
        Check(sw.Cells.Weight == "4" && wd.Cells.Weight == "140", "RULE group cells: weight is the group's total");
        Check(sw.Cells.Rarity == "1 Epic", "RULE group cells: rarity names how many stacks are marked when not all are");
        Check(wd.Cells.Quality == "" && wd.Cells.Durability == "" && wd.Cells.Stat == "" && wd.Cells.Rarity == "", "RULE group cells: a material's cells are blank, not a wrong value");
        Check(sw.TopQuality == 4 && sw.TopDurability == 100 && sw.TopStat == 53f && sw.TopRarity == 4 && sw.RarityWords == "Epic", "group values: best of each for the sort, rarity words for the search");
        Check(sword4.Cells.Quality == "q4" && sword4.Cells.Durability == "40%" && sword4.Cells.Stat == "53 dmg" && sword4.Cells.Rarity == "Epic \u27261", "RULE stack cells: a single stack's own values");
        var same = StoreView.Group(new[] { S("A", "A", "Shield", 1, 2, 4, 90, StatKind.Block, 20f, 1f), S("A", "A", "Shield", 1, 2, 4, 90, StatKind.Block, 20f, 1f) }, null)[0];
        Check(same.Cells.Quality == "q2" && same.Cells.Durability == "90%" && same.Cells.Stat == "20 blk", "group cells: equal stacks show the one value");
        var allRare = StoreView.Group(new[] { S("B", "B", "Bow", 1, 1, 4, 50, StatKind.Damage, 10f, 1f, RarityRules.ParsePov("rare", null)), S("B", "B", "Bow", 1, 1, 4, 50, StatKind.Damage, 10f, 1f, RarityRules.ParsePov("rare", null)) }, null)[0];
        Check(allRare.Cells.Rarity == "Rare", "group cells: every stack the same rarity = that name");
        var mixed = StoreView.Group(new[] { S("C", "C", "Bow", 1, 1, 4, 50, StatKind.Damage, 10f, 1f, RarityRules.ParsePov("magic", null)), S("C", "C", "Bow", 1, 1, 4, 50, StatKind.Damage, 10f, 1f, RarityRules.ParsePov("unique", null)) }, null)[0];
        Check(mixed.Cells.Rarity == "Magic-Unique", "group cells: all marked but differing = a span");
        var span2 = StoreView.Group(new[] { S("D", "D", "Bow", 1, 1, 4, 50, StatKind.Damage, 10f, 1f, RarityRules.ParsePov("legendary", null)), S("D", "D", "Bow", 1, 1, 4, 50, StatKind.Damage, 10f, 1f, RarityRules.ParsePov("rare", null)) }, null)[0];
        Check(span2.Cells.Rarity == "Rare-Legendary", "RULE group cells: the span runs from the LOWEST rank to the highest, not by alphabet");

        // --- sorts with direction
        var set = new List<StackInfo>
        {
            S("Wood", "Wood", "Material", 50, 1, 1, -1, StatKind.None, 0f, 100f),
            S("SwordBronze", "Bronze sword", "OneHandedWeapon", 1, 3, 4, 80, StatKind.Damage, 45f, 2f, RarityRules.ParsePov("rare", null)),
            S("ArmorBronzeChest", "Bronze plate", "Chest", 1, 1, 4, 30, StatKind.Armor, 8f, 10f, RarityRules.ParsePov("legendary", null)),
            S("Bow", "Crude bow", "Bow", 1, 2, 4, 55, StatKind.Damage, 22f, 1.5f),
        };
        var q = StoreView.Group(set, null); StoreView.Sort(q, SortBy.Quality, true);
        Check(Keys(q) == "SwordBronze,Bow,ArmorBronzeChest,Wood", "RULE sort quality desc: best quality first, ties by name");
        StoreView.Sort(q, SortBy.Quality, false);
        Check(Keys(q) == "ArmorBronzeChest,Wood,Bow,SwordBronze", "RULE sort quality asc: reversed, ties still by name");
        var d = StoreView.Group(set, null); StoreView.Sort(d, SortBy.Durability, true);
        Check(Keys(d) == "SwordBronze,Bow,ArmorBronzeChest,Wood", "RULE sort durability desc: 80, 55, 30, none last");
        StoreView.Sort(d, SortBy.Durability, false);
        Check(Keys(d) == "Wood,ArmorBronzeChest,Bow,SwordBronze", "RULE sort durability asc: none (-1) first, then 30, 55, 80");
        var st = StoreView.Group(set, null); StoreView.Sort(st, SortBy.Stat, true);
        Check(Keys(st) == "SwordBronze,Bow,ArmorBronzeChest,Wood", "RULE sort stat desc: 45, 22, 8, none");
        StoreView.Sort(st, SortBy.Stat, false);
        Check(Keys(st) == "Wood,ArmorBronzeChest,Bow,SwordBronze", "RULE sort stat asc");
        var w = StoreView.Group(set, null); StoreView.Sort(w, SortBy.Weight, true);
        Check(Keys(w) == "Wood,ArmorBronzeChest,SwordBronze,Bow", "RULE sort weight desc: 100, 10, 2, 1.5");
        StoreView.Sort(w, SortBy.Weight, false);
        Check(Keys(w) == "Bow,SwordBronze,ArmorBronzeChest,Wood", "RULE sort weight asc");
        var r = StoreView.Group(set, null); StoreView.Sort(r, SortBy.Rarity, true);
        Check(Keys(r) == "ArmorBronzeChest,SwordBronze,Bow,Wood", "RULE sort rarity desc: legendary, rare, then unmarked by name");
        StoreView.Sort(r, SortBy.Rarity, false);
        Check(Keys(r) == "Bow,Wood,SwordBronze,ArmorBronzeChest", "RULE sort rarity asc");
        var n = StoreView.Group(set, null); StoreView.Sort(n, SortBy.Name, true);
        Check(Keys(n) == "Wood,Bow,SwordBronze,ArmorBronzeChest", "RULE sort name desc: Z to A");
        var am = StoreView.Group(set, null); StoreView.Sort(am, SortBy.Amount, false);
        Check(Keys(am).EndsWith(",Wood") && am[0].Key == "ArmorBronzeChest", "RULE sort amount asc: smallest total first, ties by name");
        StoreView.Sort(am, SortBy.Amount);
        Check(am[0].Key == "Wood", "sort amount: the one-argument Sort keeps the 0.9.0 direction (largest first)");
        Check(StoreView.DefaultDescending(SortBy.Amount) && StoreView.DefaultDescending(SortBy.Quality) && StoreView.DefaultDescending(SortBy.Rarity) && !StoreView.DefaultDescending(SortBy.Name) && !StoreView.DefaultDescending(SortBy.Type), "RULE default direction: values descend, names and types ascend");
        var pinned = StoreView.Group(set, new HashSet<string> { "Wood" }); StoreView.Sort(pinned, SortBy.Quality, true);
        Check(pinned[0].Key == "Wood" && pinned[1].Key == "SwordBronze", "RULE pins: the pinned kind stays on top under the new sorts");
        StoreView.Sort(pinned, SortBy.Rarity, false);
        Check(pinned[0].Key == "Wood", "RULE pins: on top in the ascending direction too");
        Check(StoreView.Label(SortBy.Quality, true) == "Quality \u25bc" && StoreView.Label(SortBy.Name, false) == "Name \u25b2", "sort label: name and an arrow");
        Check(StoreView.AnyRarity(r) && !StoreView.AnyRarity(StoreView.Group(new[] { wood }, null)), "RULE rarity sort offered only when some stack carries a rarity");

        // --- stacks inside an expanded group follow the sort
        var grp = StoreView.Group(new[] {
            S("SwordBronze", "Bronze sword", "OneHandedWeapon", 1, 4, 4, 20, StatKind.Damage, 53f, 2f),
            S("SwordBronze", "Bronze sword", "OneHandedWeapon", 1, 1, 4, 100, StatKind.Damage, 35f, 2f),
            S("SwordBronze", "Bronze sword", "OneHandedWeapon", 1, 2, 4, 60, StatKind.Damage, 41f, 2f) }, null);
        StoreView.Sort(grp, SortBy.Durability, true);
        Check(string.Join(",", grp[0].Stacks.Select(s => s.DurabilityPct)) == "100,60,20", "RULE expanded stacks: follow the sort (durability desc)");
        StoreView.Sort(grp, SortBy.Durability, false);
        Check(string.Join(",", grp[0].Stacks.Select(s => s.DurabilityPct)) == "20,60,100", "expanded stacks: and its direction");
        StoreView.Sort(grp, SortBy.Type, false);
        Check(string.Join(",", grp[0].Stacks.Select(s => s.Quality)) == "4,2,1", "expanded stacks: a sort without a stack value keeps best quality first");
        StoreView.Sort(grp, SortBy.Durability, true);   // view: q1 (100%) first, q4 (20%) last
        Check(grp[0].Stacks[0].Quality == 1, "take order setup: the view lists the q1 stack first");
        var plan = StoreView.TakePlan(grp[0], 2);
        Check(plan[0].stack.Quality == 4 && plan[1].stack.Quality == 2, "RULE take order: best quality first whatever the view's sort (nothing in the container moves)");

        // --- search matches rarity words
        Check(StoreView.Matches("epic", "Bronze sword", "SwordBronze", "OneHandedWeapon", "Epic"), "RULE search: the rarity word matches");
        Check(!StoreView.Matches("epic", "Bronze sword", "SwordBronze", "OneHandedWeapon", ""), "RULE search: no rarity, no match on the word");
        Check(StoreView.Matches("sword rare", "Bronze sword", "SwordBronze", "OneHandedWeapon", "Rare"), "search: name and rarity words together");
        var rows = StoreView.Rows(r, "legendary", null);
        Check(rows.Count == 1 && rows[0].Group.Key == "ArmorBronzeChest", "RULE rows: the search reaches the group's rarity words");

        // --- the Sort button and the header clicks
        Check(Columns.NextSort(SortBy.Type, false) == SortBy.Amount && Columns.NextSort(SortBy.Name, false) == SortBy.Quality && Columns.NextSort(SortBy.Weight, true) == SortBy.Rarity, "RULE sort button: steps through every sort in order");
        Check(Columns.NextSort(SortBy.Weight, false) == SortBy.Type && Columns.NextSort(SortBy.Rarity, true) == SortBy.Type, "RULE sort button: Rarity skipped when nothing stored has one; wraps to Type");
        Check(Columns.HeaderClick(SortBy.Quality, true, SortBy.Quality) == (SortBy.Quality, false) && Columns.HeaderClick(SortBy.Quality, false, SortBy.Quality) == (SortBy.Quality, true), "RULE header: the same column again reverses");
        Check(Columns.HeaderClick(SortBy.Quality, false, SortBy.Name) == (SortBy.Name, false) && Columns.HeaderClick(SortBy.Name, true, SortBy.Weight) == (SortBy.Weight, true), "RULE header: another column starts in its default direction");

        // --- which hover path
        Check(HoverRules.Choose(true, true, true, true) == HoverPath.SeneaL, "RULE hover: SeneaL's card only when loaded, switched on and bound");
        Check(HoverRules.Choose(true, true, false, true) == HoverPath.Vanilla && HoverRules.Choose(true, false, true, true) == HoverPath.Vanilla && HoverRules.Choose(false, true, true, true) == HoverPath.Vanilla, "RULE hover: SeneaL reflection not bound, setting off, or not installed = the game's tooltip");
        Check(HoverRules.Choose(false, false, false, false) == HoverPath.StatusLine && HoverRules.AfterFailure(true) == HoverPath.Vanilla && HoverRules.AfterFailure(false) == HoverPath.StatusLine, "RULE hover: after a SeneaL failure the game's tooltip; the status line when even its prefab is missing");
        Check(HoverRules.FailMessage("bind", "X: y").Contains("rest of the session") && !HoverRules.FailMessage("bind", "X").Contains("\n"), "hover: one-line failure message naming the fallback");

        // --- hover text
        Check(Columns.HoverText("desc", 1) == "desc" && Columns.HoverText("desc", 3).Contains("3 stacks") && Columns.HoverText(null, 1) == "", "RULE hover: the game's text, plus the stack count on a group of several");
        Check(Columns.HoverTopic("Bronze sword", "Epic \u27261") == "Bronze sword \u00b7 Epic \u27261" && Columns.HoverTopic("Wood", "") == "Wood", "hover topic: name, with the rarity when there is one");
    }
}
