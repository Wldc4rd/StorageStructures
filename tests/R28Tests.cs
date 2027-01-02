// Round 28 : the shed that drew nothing ("The given key 'armour' was not present in the dictionary").
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static partial class R28Tests
{
    public static void Run(Action<bool, string> Check) { Small(Check); Stays(Check); Kept(Check); Filled(Check); }

    // The shed of the look: 4 x 3 x 4 m, 120 places (its first tier), one model a place.
    static readonly (Size s, float w, float h, float d, int top) Shed = (Size.Shed, 4, 3, 4, 120);
    static (float x, float y, float z)? SizeOf(string p) { if (Over.TryGetValue(p, out var ov)) return ov; var r = HeldModels.Rows.FirstOrDefault(x => x.StartsWith(p + "|"))?.Split('|'); return r != null ? (F(r[7]), 0.12f, F(r[6])) : R13Tests.SizeOf(p); }
    static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

    // One pass of the presenter's planning (ShelfPresenter.Sections_): the three lists of kinds, the goods put to wait over the plan before, then the packing over it. `first` = the
    // building was empty until now, so nothing is put to wait (the presenter sorts at once).
    public static SectionPlan Sorted(List<ItemFacts> items, SectionPlan prev, CabinetMap map, (Size s, float w, float h, float d, int top) z, bool first)
    {
        var idx = R13Tests.Index(items); List<PackKind> K(out SectionGrid g) => R13Tests.KindsOf(items, map, 1, out g, z);
        var worn = SectionPlanBuild.WornRoutes(K(out var grid), idx, SizeOf, true); var with = SectionPlanBuild.WornRoutes(K(out _), idx, SizeOf, false); var plain = SectionPlanBuild.WornRoutes(Plain(items, map, z), idx, SizeOf, false);
        if (prev != null && !first) prev = RestructureRule.Patch(prev, prev.Variant == 0 ? worn : prev.Variant == 2 ? plain : with, 1, z.top);
        return SectionPlanBuild.Guarded(prev?.Grid ?? grid, worn, with, plain, 1, z.top, prev);
    }
    // The kinds as the variant that was chosen saw them (round 30 counts them).
    public static List<PackKind> KindsOf(List<ItemFacts> items, CabinetMap map, (Size s, float w, float h, float d, int top) z, int variant) => SectionPlanBuild.WornRoutes(variant == 2 ? Plain(items, map, z) : R13Tests.KindsOf(items, map, 1, out _, z), R13Tests.Index(items), SizeOf, variant == 0);
    // The kinds without the store units: the guard's comparison.
    static List<PackKind> Plain(List<ItemFacts> items, CabinetMap map, (Size s, float w, float h, float d, int top) z)
    {
        var (s, w, h, d, top) = z; var runs = ShelfLayout.Runs(s, w, h, d); var idx = R13Tests.Index(items); float lid = ShelfLayout.LevelY(ShelfLayout.Levels(w, h) - 1) + ShelfLayout.SlotH;
        var extras = ShownRules.ExtrasFor(true, true, GableMounts.For(s, w, h, d, lid).Count, true, RafterPlan.Segments(s, w, h, d, lid).Count, true, HookPlan.Hooks(s, w, h, d, lid).Count, true, true);
        var look = ShownRules.CabinetLookup(true, map, true, true, true, true, R11Tests.AllOn);
        return SectionPlanBuild.Kinds(idx, look, UnitPlanner.Plan(idx, runs, top, 1, top, look, extras));
    }
    static (SectionPlan p, string error) Try(Func<SectionPlan> f) { try { return (f(), null); } catch (Exception e) { return (null, e.GetType().Name + ": " + e.Message + " at " + e.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("SectionPacker"))?.Trim()); } }

    // Sizes for the twelve worn kinds of the shed that nobody measured: one draw of many under which the packer stops at the look's own family, 'armour' (with the usual sizes of
    // R13Tests.SizeOf it stops at another family). ASSUMED, not read from the models.
    static readonly Dictionary<string, (float, float, float)> Assumed = new Dictionary<string, (float, float, float)>
    {
        ["ArmorDemonHunterQuiver_DO"] = (0.49f, 0.1f, 0.3f), ["ArmorGraveMercenaryBag_DO"] = (0.256f, 0.1f, 0.3f), ["AshLandsArcherHelmet_RtD"] = (0.551f, 0.3f, 0.409f), ["AshLandsAxe2H_RtD"] = (0.95f, 0.1f, 1.909f),
        ["AshLandsShieldBow_RtD"] = (0.751f, 0.1f, 1.758f), ["DvergerArbalest_shoot"] = (0.485f, 0.1f, 1.987f), ["FW_StaffLightning"] = (0.902f, 0.1f, 1.554f), ["IoV_GrimrAxe_charge"] = (0.408f, 0.1f, 1.092f),
        ["MountainAxe1H_RtD"] = (0.481f, 0.1f, 1.541f), ["MountainDualSwords"] = (0.764f, 0.1f, 1.711f), ["PT_BeltDeepNorth"] = (0.284f, 0.1f, 0.3f), ["SlingshotMeadows_DO"] = (0.4f, 0.1f, 1.633f),
    };
    static Dictionary<string, (float, float, float)> Over = new Dictionary<string, (float, float, float)>();

    // AS IN THE LOOK: the shed drawn empty, then 115 stacks at once.
    static void Kept(Action<bool, string> Check)
    {
        var all = ShedStock.Items(); var kinds = all.Select(x => x.Prefab).Distinct().Count();
        foreach (var (name, map, sizes) in new[] { ("ours, usual sizes", (CabinetMap)null, false), ("ours, assumed sizes", null, true), ("lists, usual sizes", R12Tests.Lists(), false), ("lists, assumed sizes", R12Tests.Lists(), true) })
        {
            Over = sizes ? Assumed : new Dictionary<string, (float, float, float)>(); var empty = Sorted(new List<ItemFacts>(), null, map, Shed, true); var (p, error) = Try(() => Sorted(all, empty, map, Shed, true)); Over = new Dictionary<string, (float, float, float)>();
            int shown = p == null ? 0 : p.Units.SelectMany(u => u.Cells).Select(c => c.Key).Distinct().Count();
            System.Console.WriteLine($"  SHED {name}: {all.Count} stacks, {kinds} kinds, {empty.Grid.Count} sections, {empty.Units.Count} units empty: {error ?? $"{p.UnitsUsed} of {p.Units.Count} units in use, {shown} kinds in them, {p.NotShownKinds} not shown"}");
            Check(error == null, $"RULE shed ({name}): the kept shed's 115 stacks, put into the empty shed, are planned without an error ({error ?? "ok"})");
            var (_, after) = Try(() => { foreach (var c in CabinetRuns.Of(p)) CabinetRuns.Parts(c, p.Grid, Layout.StyleOf(Size.Shed)); SectionPlan.ChangedUnits(empty, p); p.Units.ToDictionary(u => u.PlaceKey); return RestructureRule.Patch(p, new List<PackKind>(), 1, Shed.top); });
            Check(p != null && after == null, $"RULE shed ({name}): and the cabinets, the changed places and the next patch are worked out from it ({after ?? "ok"})");
            Check(p != null && shown > 50, $"RULE shed ({name}): and it shows goods ({shown} kinds)");
        }
    }

    // What a player of the plain game has by the time of bronze and iron: the game's own prefab names, no other mod's; types and tags written by hand.
    static readonly string[] Ordinary =
    {
        "Material||Wood RoundLog FineWood Stone Flint Coal Resin LeatherScraps DeerHide TrollHide BoneFragments Feathers GreydwarfEye SurtlingCore Ruby Amber AmberPearl Coins Obsidian Guck Entrails Ooze WitheredBone ElderBark Needle Chain BarrelRings BronzeNails IronNails AncientSeed HardAntler CarrotSeeds TurnipSeeds LinenThread WolfPelt WolfFang",
        "Material|ore|CopperOre TinOre IronScrap SilverOre", "Material|bar|Copper Tin Bronze Iron Silver", "Material|meat|RawMeat DeerMeat NeckTail", "Consumable|food+meat|CookedMeat CookedDeerMeat NeckTailGrilled",
        "Consumable|food+produce|Raspberry Blueberries Mushroom Carrot Turnip Honey Cloudberry", "Consumable|food+meal|QueensJam CarrotSoup TurnipStew Sausages DeerStew", "Consumable|mead|MeadHealthMinor MeadPoisonResist MeadStaminaMinor", "Material||Thistle Dandelion",
        "Trophy||TrophyBoar TrophyDeer TrophyNeck TrophyGreydwarf TrophyGreydwarfBrute TrophySkeleton TrophyEikthyr TrophyTheElder TrophyDraugr TrophyBlob TrophyLeech",
        "OneHandedWeapon||Club AxeStone AxeFlint AxeBronze AxeIron SwordBronze SwordIron MaceBronze MaceIron KnifeFlint KnifeCopper SpearFlint SpearBronze", "TwoHandedWeapon||AtgeirBronze AtgeirIron SledgeStagbreaker SledgeIron Battleaxe PickaxeAntler PickaxeBronze PickaxeIron",
        "Bow||Bow BowFineWood BowHuntsman", "Ammo||ArrowWood ArrowFlint ArrowBronze ArrowFire ArrowIron", "Tool||Hammer Hoe Cultivator", "Torch||Torch", "Shield||ShieldWood ShieldBronzeBuckler ShieldBanded ShieldWoodTower",
        "Helmet||HelmetLeather HelmetTrollLeather HelmetBronze HelmetIron", "Chest||ArmorLeatherChest ArmorTrollLeatherChest ArmorBronzeChest ArmorIronChest", "Legs||ArmorLeatherLegs ArmorTrollLeatherLegs ArmorBronzeLegs ArmorIronLegs", "Shoulder||CapeDeerHide CapeTrollHide", "Utility||Wishbone BeltStrength",
    };
    public static List<ItemFacts> Plainly() => Ordinary.SelectMany(r => { var p = r.Split('|'); return p[2].Split(' ').Select(n => { var f = new ItemFacts { Prefab = n, Token = "$" + n, Type = p[0], Skill = n.StartsWith("Pickaxe") ? "Pickaxes" : n.StartsWith("Spear") ? "Spears" : n.StartsWith("Atgeir") ? "Polearms" : n.StartsWith("Bow") ? "Bows" : "None", Ammo = "", Stack = 1, MaxStack = 1, Quality = 1 }; foreach (var t in p[1].Split('+')) if (t != "") f.Tags.Add(t); return f; }); }).ToList();

    // A player's own sheds: filled a few stacks at a time, sorted after each time. Most kinds once, some twice or three times.
    static void Filled(Action<bool, string> Check)
    {
        foreach (var (who, pool) in new[] { ("plain game", Plainly().Concat(Plainly()).Concat(Plainly()).ToList()), ("the live warehouse's goods", LiveStock.Items()) }) foreach (var (name, map) in new[] { ("ours", (CabinetMap)null), ("lists", R12Tests.Lists()) }) foreach (int step in new[] { 4, 12 })
        {
            var rng = new Random(28); int sheds = 20, bad = 0, sorts = 0, least = 999, afresh = 0, moved = 0, lost = 0; string gone = null; string first = null, silent = null; var keys = new SortedDictionary<string, int>();
            for (int t = 0; t < sheds; t++)
            {
                var mix = pool.OrderBy(_ => rng.Next()).Take(120).ToList(); var p = Sorted(new List<ItemFacts>(), null, map, Shed, true);
                for (int n = step; n <= 120; n += step)
                {
                    var q = p; var some = mix.Take(n).ToList(); var (r, e) = Try(() => Sorted(some, q, map, Shed, n == step)); sorts++;
                    if (e != null) { bad++; least = Math.Min(least, n); first ??= e; var k = e.Contains("given key") ? e.Split('\'')[1] : e; keys.TryGetValue(k, out int c); keys[k] = c + 1; break; }
                    if (n > step) { if (r.Fresh) afresh++; moved += SectionPlan.Moves(p, r).moved; if (!r.Fresh && r.Variant == p.Variant) { var now = UnitFamilies.Runs(r); foreach (var f in UnitFamilies.Runs(p).Keys) if (!now.ContainsKey(f)) { lost++; gone ??= $"shed {t}, {n} stacks: {f}"; } } } p = r; int given = Given(some, map, r.Variant), has = r.Units.SelectMany(u => u.Cells).Select(c => c.Key).Distinct().Count(); if (has + r.NotShownKinds != given) silent ??= $"{n} stacks: {given} kinds, {has} shown, {r.NotShownKinds} counted";
                }
            }
            System.Console.WriteLine($"  FILLED {who}, {name}, {step} at a time: {bad} of {sheds} sheds stop{(bad > 0 ? $", the earliest at {least} stacks" : "")}; {afresh} of {sorts} sorts packed afresh, {moved} racks moved, {lost} families left without a rack ({gone}); family: {string.Join(", ", keys.Select(k => k.Key + " " + k.Value))}");
            Check(bad == 0 && sorts == sheds * 120 / step, $"RULE filled ({who}, {name}, {step} at a time): every sort is planned without an error ({bad} of {sheds} stop; {first ?? "ok"})");
            Check(silent == null, $"RULE filled ({who}, {name}, {step} at a time): every kind is in a place or counted as not shown ({silent ?? "ok"})");
        }
    }
    // THE ROOM STAYS. To let such a way through instead of refusing it makes no error either, but the family it lost is then missing, and the whole shed is packed afresh for it: 9 racks moved
    // in this shed where 2 are enough.
    static void Stays(Action<bool, string> Check)
    {
        var rng = new Random(28); var pool = Plainly().Concat(Plainly()).Concat(Plainly()).ToList(); List<ItemFacts> mix = null; for (int t = 0; t <= 15; t++) mix = pool.OrderBy(_ => rng.Next()).Take(120).ToList();
        SectionPlan p = Sorted(new List<ItemFacts>(), null, null, Shed, true), r = null; string error = null;
        for (int n = 4; n <= 28 && error == null; n += 4) { if (r != null) p = r; var q = p; (r, error) = Try(() => Sorted(mix.Take(n).ToList(), q, null, Shed, n == 4)); }
        int moved = r == null ? -1 : SectionPlan.Moves(p, r).moved;
        Check(error == null && !r.Fresh && moved >= 0 && moved <= 3, $"RULE stays: four more stacks in a nearly full shed move few racks, the shed is not packed afresh ({moved} moved, afresh {r?.Fresh}; {error ?? "ok"})");
    }
    static int Given(List<ItemFacts> items, CabinetMap map, int variant) => (variant == 2 ? Plain(items, map, Shed) : R13Tests.KindsOf(items, map, 1, out _, Shed)).Count;

    // THE SMALLEST CASE, by hand: a shed with an arrow, a bow, a bar and a bone, each on its own rack; then one mead comes in. Its rack (two rows high) has no free place; of the ways to make
    // room, one left the bar without a rack, and that stopped the display. Every family that stood still stands, and the mead is shown.
    static void Small(Action<bool, string> Check)
    {
        var all = Plainly(); List<ItemFacts> Of(string names) => names.Split(' ').Select(n => all.First(x => x.Prefab == n)).ToList();
        var four = Sorted(Of("WitheredBone ArrowWood Tin BowHuntsman"), null, null, Shed, true); var (five, error) = Try(() => Sorted(Of("WitheredBone ArrowWood Tin BowHuntsman MeadHealthMinor"), four, null, Shed, false));
        string F(SectionPlan p) => p == null ? "none" : string.Join(", ", p.Units.Where(u => u.Cells.Count > 0).Select(u => UnitFamilies.Of(u.SpecId) ?? "plain shelf").Distinct().OrderBy(x => x, StringComparer.Ordinal));
        System.Console.WriteLine($"  SMALL four kinds: {F(four)}; and a mead: {error ?? F(five)}");
        Check(F(four) == "ammunition, craft goods, metal, weapons", $"RULE small: the shed of four kinds has four racks ({F(four)})");
        Check(error == null, $"RULE small: a mead comes in: planned without an error ({error ?? "ok"})");
        Check(five != null && five.NotShownKinds == 0 && five.Units.SelectMany(u => u.Cells).Select(c => c.Key).Distinct().Count() == 5 && F(four).Split(", ").All(F(five).Split(", ").Contains), $"RULE small: and every kind is shown, no family lost its rack ({F(five)})");
    }
}
