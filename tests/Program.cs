using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;

static class Program
{
    static int fails;
    static void Check(bool ok, string what) { System.Console.WriteLine((ok ? "PASS " : "FAIL ") + what); if (!ok) fails++; }

    static ItemFacts F(string prefab, string type, int stack = 1, int q = 1, int variant = 0, string skill = "None", string ammo = "", params string[] tags)
    {
        var f = new ItemFacts { Prefab = prefab, Token = "$item_" + (prefab ?? "x").ToLowerInvariant(), Type = type, Stack = stack, Quality = q, Variant = variant, Skill = skill, Ammo = ammo };
        foreach (var t in tags) f.Tags.Add(t);
        return f;
    }

    static int Main()
    {
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "pack") > 0) { R22Tests.Run(Check); R24Tests.Run(Check); R26Tests.Run(Check); System.Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAILED"); return fails == 0 ? 0 : 1; }   // the packer's rounds
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "r28") > 0) { R28Tests.Run(Check); System.Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAILED"); return fails == 0 ? 0 : 1; }   // round 28 alone, for its mutants
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "r29") > 0) { R29Tests.Run(Check); System.Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAILED"); return fails == 0 ? 0 : 1; }   // round 29 alone, for its mutants
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "r30") > 0) { R30Tests.Run(Check); System.Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAILED"); return fails == 0 ? 0 : 1; }   // round 30 alone, for its mutants
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "r27") > 0) { R27Tests.Run(Check); System.Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAILED"); return fails == 0 ? 0 : 1; }   // round 27 alone, for its mutants
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "r26") > 0) { R26Tests.Run(Check); System.Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAILED"); return fails == 0 ? 0 : 1; }   // round 26 alone, for its mutants
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "r24") > 0) { R24Tests.Run(Check); System.Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAILED"); return fails == 0 ? 0 : 1; }   // round 24 alone, for its mutants
        var table = SectionTable.Default();
        var idx = new DisplayIndex(table);
        var items = new List<ItemFacts>();
        // 100 bronze spears of different quality / crafter / durability: one model.
        for (int i = 0; i < 100; i++) items.Add(F("SpearBronze", "OneHandedWeapon", 1, 1 + i % 4, 0, "Spears"));
        items.Add(F("ShieldWood", "Shield", 1, 1, 2)); items.Add(F("ShieldWood", "Shield", 1, 3, 2)); items.Add(F("ShieldWood", "Shield", 1, 1, 0));
        items.Add(F("ArrowWood", "Ammo", 100, ammo: "$ammo_arrows")); items.Add(F("BombOoze", "OneHandedWeapon", 10));
        items.Add(F("TrophyDeer", "Trophy", 5)); items.Add(F("Wood", "Material", 50)); items.Add(F("Wood", "Material", 50));
        items.Add(F("CopperOre", "Material", 30, tags: "ore")); items.Add(F("Bronze", "Material", 10, tags: "bar"));
        items.Add(F("Feathers", "Material", 40)); items.Add(F("MeadHealthMinor", "Consumable", 5, tags: "mead"));
        items.Add(F("Pukeberries", "Material", 5)); items.Add(F(null, "Material", 3));
        items.Add(F("VAarrow_surtling_fire", "Ammo", 20, ammo: "$ammo_arrows", tags: "modded"));
        items.Add(F("SomeModThing", "Misc", 1, tags: "modded"));
        items.Add(F("Fish1", "Fish", 1, 3)); items.Add(F("Fish1", "Fish", 1, 1));
        idx.Rebuild(items);

        var spears = idx.Get("long");
        Check(spears != null && spears.Models.Count == 1 && spears.Models[0].Total == 100 && spears.Models[0].Stacks == 100 && spears.Models[0].TopQuality == 4, "100 bronze spears -> one model in 'long', total 100, top quality 4");
        var shields = idx.Get("shields");
        Check(shields != null && shields.Models.Count == 1 && shields.Models[0].ShownVariant == 2, "shield variants collapse to one model; shown variant = most plentiful");
        Check(idx.Get("bombs")?.Models.Count == 1, "bombs go to 'bombs' before 'onehanded'");
        Check(idx.Get("ammo")?.Models.Count == 2, "arrows incl. a modded arrow go to 'ammo' (type beats 'modded')");
        Check(idx.Get("trophies")?.Total == 5, "trophy -> trophies");
        Check(idx.Get("wood")?.Models.Count == 1 && idx.Get("wood").Total == 100 && idx.Get("wood").Stacks == 2, "two wood stacks -> one model, 100");
        Check(idx.Get("ore")?.Total == 30 && idx.Get("metal")?.Total == 10, "ore and bars by tag");
        Check(idx.Get("apothecary")?.Total == 40, "feathers -> apothecary");
        Check(idx.Get("meads")?.Total == 5, "mead by tag");
        Check(idx.Get("fish")?.Models.Count == 1 && idx.Get("fish").Models[0].TopQuality == 3, "fish sizes -> one model, top quality kept");
        Check(idx.Get("modded")?.Total == 1, "modded misc -> 'modded'");
        var other = idx.Get("materials");
        Check(other != null && other.Models.Any(m => m.Key == "Pukeberries") && other.Models.Any(m => m.Key.StartsWith("?") && !m.HasModel), "unlisted material and a no-prefab item land in 'materials'; no-prefab has no model");
        Check(idx.Stacks == items.Count && idx.Sections.Sum(s => s.Stacks) == items.Count, "every stack counted exactly once");
        Check(idx.Sections.Sum(s => s.Total) == items.Sum(i => (long)i.Stack), "every item counted exactly once");

        // Places and the count sign.
        idx.Allot(new Dictionary<string, int> { ["ammo"] = 1, ["wood"] = 4 });
        Check(idx.Get("ammo").Shown == 1 && idx.Get("ammo").NotShown == 1 && idx.Get("ammo").Models[0].Key == "ArrowWood", "1 place, 2 arrow kinds: most plentiful shown, 1 counted as not shown");
        Check(idx.Get("trophies").Shown == 0 && idx.Get("trophies").NotShown == 1, "section with no place: all counted, none silent");
        var left = idx.AllotShared(4, 6);
        Check(left.Count == idx.Sections.Count - 4 && idx.Sections.Count(s => s.Places > 0) == 4, "small shed: 4 fixtures to the 4 biggest sections, the rest listed");

        // Admin re-map: trophies to 'other', and a table edit dirties the version.
        int v = table.Version;
        table.SetRule("trophies", "Nothing*");
        Check(table.Version > v, "SetRule bumps the table version");
        idx.Rebuild(items);
        Check(idx.Get("trophies") == null && idx.Get(SectionTable.OtherId)?.Total == 5, "re-mapped trophies fall through to 'other'");

        // Signature: stable for the same content, moves only on a fill step.
        idx.Allot(new Dictionary<string, int> { ["wood"] = 4 });
        int s1 = DisplayIndex.Signature(idx.Get("wood"));
        items.Add(F("Wood", "Material", 1)); idx.Rebuild(items); idx.Allot(new Dictionary<string, int> { ["wood"] = 4 });
        int s2 = DisplayIndex.Signature(idx.Get("wood"));
        Check(s1 == s2, "one more wood (100 -> 101) does not redraw the wood section");
        Check(DisplayIndex.FillStep(1, 4) == 1 && DisplayIndex.FillStep(4, 4) == 2 && DisplayIndex.FillStep(1000, 4) == 4, "fill steps by doubling");

        // Wildcards.
        var t2 = new SectionTable(); t2.Add("x", "X", "shelf", "*Seed*,VA*arrow*,!*Bad");
        Check(t2.Classify(F("CarrotSeeds", "Material")).Id == "x" && t2.Classify(F("Seed_RtD", "Material")).Id == "x" && t2.Classify(F("VAArrowBone", "Ammo")).Id == "x", "wildcards, case-insensitive");
        Check(t2.Classify(F("SeedBad", "Material")).Id == SectionTable.OtherId, "except term and implicit 'other'");

        // Section count and coverage of every vanilla ItemType.
        string[] types = { "None", "Material", "Consumable", "OneHandedWeapon", "Bow", "Shield", "Helmet", "Chest", "Ammo", "Customization", "Legs", "Hands", "Trophy", "TwoHandedWeapon", "Torch", "Misc", "Shoulder", "Utility", "Tool", "Attach_Atgeir", "Fish", "TwoHandedWeaponLeft", "AmmoNonEquipable", "Trinket" };
        var fresh = SectionTable.Default();
        foreach (var t in types) System.Console.WriteLine($"  type {t,-20} -> {fresh.Classify(F("Unlisted" + t, t)).Id}");
        System.Console.WriteLine($"sections: {fresh.Sections.Count}");

        // Scale: 2,400 stacks, 600 distinct models.
        var big = new List<ItemFacts>();
        for (int i = 0; i < 2400; i++) big.Add(F("Mod" + (i % 600), i % 3 == 0 ? "Material" : i % 3 == 1 ? "OneHandedWeapon" : "Consumable", 1 + i % 50, tags: i % 3 == 2 ? "meal" : "x"));
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var bi = new DisplayIndex(SectionTable.Default());
        for (int r = 0; r < 20; r++) bi.Rebuild(big);
        sw.Stop();
        Check(bi.Models == 600 && bi.Stacks == 2400, "2,400 stacks -> 600 models");
        System.Console.WriteLine($"  rebuild of 2,400 stacks: {sw.Elapsed.TotalMilliseconds / 20:F2} ms on the build machine, (server CPU, .NET 10, not Unity Mono; indicative only)");

        LogicTests.Run(Check);   // step 2b
        FixTests.RunA(Check);    // 0.4.0 task A
        ToughTests.Run(Check);   // 0.4.0 task C
        LayoutTests.Run(Check);  // 0.4.0 task B
        ItemTests.Run(Check);    // 0.5.0 task B
        CompatTests.Run(Check);  // 0.5.0 task A
        CtrlClickTests.Run(Check); // a Ctrl-click with a building open deposits or does nothing
        CloseTests.Run(Check);   // r2 A: a refused close keeps the building
        RereadTests.Run(Check);  // r2 B: an open window recovers from changed contents
        FreezeTests.Run(Check);  // 0.6.0 task C
        ResilienceTests.Run(Check); // 0.6.0 tasks A, B
        HarmonyClaimTests.Run(Check); // 0.6.0 task A: every patch class is claimed by a part
        JournalTests.Run(Check); // 0.6.0 task D
        JournalDiskTests.Run(Check);
        SeedTests.Run(Check);    // 0.6.1: no duplicate copy on restart
        RestoreTests.Run(Check); // 0.6.0 task E
        RepackTests.Run(Check);
        CrateTests.Run(Check);   // 0.6.2: evacuate crates outside the building
        DoorTests.Run(Check);    // 0.7.0: doorway, door leaf, floor
        EvacuateTests.Run(Check);   // 0.8.0: evacuate goes ahead on an identical copy held
        AdminPanelTests.Run(Check); // 0.8.0: admin panel rules
        ShelfTests.Run(Check);      // 0.9.0: shelf layout and shown-contents plan
        UnitTests.Run(Check);       // 0.9.0 round 2: unit types, lean-tos, planner
        ShownRuleTests.Run(Check);  // 0.9.0 round 2: client-only attach, cap formula
        IconTests.Run(Check);       // 0.8.4: hammer-menu pictures
        DetailTests.Run(Check);     // item detail r1: columns, range text, rarity parse, sorts with direction, search
        RecycleTests.Run(Check);    // recycle r2: offered, refusal order, group row, fit, all-or-nothing execute, confirm text
        OrientTests.Run(Check);     // storehouse-r1 Part A: a shown item lies along its run and fits its cell
        CabinetTests.Run(Check);    // storehouse-r1 Part B step 1: item kind -> Storehouse store from its accept lists
        CabinetBridgeTests.Run(Check); // cabinets r1 step 2: the Storehouse bridge's pure half
        CabinetFamilyTests.Run(Check); // cabinets r1 step 3: our family table
        CabinetUnitTests.Run(Check);   // cabinets r1 step 4: cabinet unit types and arrangements
        CabinetPlanTests.Run(Check);   // cabinets r1 step 5: the planner with cabinets
        PerfTests.Run(Check);          // perf-r1: identical reloads keep the index; real changes always rebuild
        RackTests.Run(Check);          // weapon racks r1: unit, arrangement, routing, never worse
        PickTests.Run(Check);          // wow-r1 step 2: the item under the crosshair (ray vs cell boxes, limit, switch, text)
        WriteGuardTests.Run(Check);    // safe-r1 A: the owner never writes contents it did not load
        DropGuardTests.Run(Check);     // safe-r1 B-D: drop guard, held copies, rotation keeps the last full copy
        GuardWiringTests.Run(Check);   // safe-r1: the guards' game-side wiring pinned in the source
        HookRulesTests.Run(Check);     // safe-r2: the hooks' decisions as plain C
        ItemSetTests.Run(Check);       // safe-r3: join-time item-type check (rule, client state machine, server verdict, texts)
        ExtrasTests.Run(Check);        // wow-r1 steps 3-5: trophies on the gables, lumber in the rafters, produce on hooks, planner extras
        ReloadTests.Run(Check);        // lag-r2: reload meter, identical-reload skip
        ReloadSplitTests.Run(Check);   // lag-r3: the log-only split of a reload, the meter line, the marker rule
        ReloadExplainTests.Run(Check); // lag-r3: what refused, for the log
        ReloadOnceTests.Run(Check);    // lag round 4: one change notice per reload (the hold, the flow, the real Inventory)
        RealTests.Run(Check);          // real-r1 step 2: kind classes, produce crates, bunches on hooks, hook head height and aisle centre, never worse
        RealTests2.Run(Check);         // real-r2 step 2: drawn-size cap per place, boxed shared-model kinds, switch, never worse, label
        CardTests.Run(Check);          // real-r3 step 2: the picture card on each boxed crate
        FlatTests.Run(Check);          // real-r3 step 3: flat kinds on edge, cap holes closed
        LightTests.Run(Check);         // real-r3 step 4: a lantern in every aisle
        R4Tests.Run(Check);            // real-r4: every drawn place has a size rule; jewels in trays
        R5Tests.Run(Check);
        R6Tests.Run(Check);            // real-r6: combined containers (scroll racks), irregular crates, label boxes
        R7Tests.Run(Check);            // real-r7: family shelves (tubs, trinket trays, bottle crates), counts of a full warehouse
        R8Tests.Run(Check);            // real-r8: parchment rolls, tags on wood, food and arrows in vessels, dev look stock
        R9Tests.Run(Check);            // real-r9: layout pins, hung garment detail and folded fallback, emission cap, weapons stood and hung
        R10Tests.Run(Check);           // real-r10: round 9 pins, cloth folds with a baked tint, the bright cap at its cause, shields leaning
        R11Tests.Run(Check);           // section units: the 1 m grid, the unit catalogue, the packer, deposits and restructuring, drawing and picking
        R12Tests.Run(Check);           // round 12: a unit for every storehouse store (orphan count, new units, routing)
        R13Tests.Run(Check);           // round 13: goods at rest, worn sizes, units grouped by family, settled piles, ring tray, maps as scrolls
        R14Tests.Run(Check);           // round 14: closed fronts, helmets on stands, twin weapons, long things, felt ring tray, re-sort timer, holding place
        R15Tests.Run(Check);           // round 15: trophies face the room, gems at real size, idol cabinet, routing, middle racks only when needed
        R16Tests.Run(Check);           // round 16: clear of uneven stone, casket lid, small valuables, ember cubbies, hoods, the table
        R17Tests.Run(Check);           // round 17: sizes per sort of trinket, the table by the shelves' size rule, one gem brings the table, ember cubbies
        R18Tests.Run(Check);           // round 18: served dishes 20 cm at most by every way a thing is drawn, the late Ctrl, the delete box
        R19Tests.Run(Check);           // round 19: SeneaL UI's chest preview skips our buildings
        R20Tests.Run(Check);           // round 20: one end up a kind, no magenta copy, closed level cabinets, one sized cabinet a family
        R21Tests.Run(Check);           // round 21: the head by four witnesses, one family in one place, doors, no gap, the older drawing back, fewer boards
        R23Tests.Run(Check);           // round 23: the plan a building was left with is remembered in memory and handed back
        R22Tests.Run(Check);           // round 22: a blade typed as a shield, crossbows alike, a family stays indoors, whole door fronts
        R24Tests.Run(Check);           // round 24: a batch of new kinds does not rearrange the room; whole door lines
        R26Tests.Run(Check);           // round 26: goods on their stands, effect sheets, nothing outside while there is room inside, like beside like
        R27Tests.Run(Check);           // round 27: the stump's real top, a sort after goods leave, no doors over bare stone, arms under a long thing
        R28Tests.Run(Check);           // round 28: the shed that drew nothing: a way to pack that leaves a family without a place
        R29Tests.Run(Check);           // round 29: nothing past the roof or the walls of a low building; the number of kinds not shown, and its word
        R30Tests.Run(Check);           // round 30: wood on the beams; everything shown
        LabelTests.Run(Check);         // real-r3 step 1: the stuck crosshair label (eye inside a box, behind the view, empty when nothing)
        RealTests3.Run(Check);         // real-r2 step 4: bunch kinds' bulk in produce crates; off = round 1; never worse; label
        System.Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAILED");
        return fails == 0 ? 0 : 1;
    }
}
