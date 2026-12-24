// Round 17: sizes per sort of trinket, the unsorted table by the shelves' own size rule, what one gem put in by hand brings, the ember cabinet's kinds.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class R17Tests
{
    static string Read(string f) => System.IO.File.ReadAllText(R4Tests.Src(f));
    static float Longest((float x, float y, float z) b) => Math.Max(b.x, Math.Max(b.y, b.z));
    static IEnumerable<(string name, List<ItemFacts> items)> Stocks() { yield return ("real stock", LiveStock.Items()); yield return ("Loose", R7Tests.Loose()); yield return ("Storehouse stock", R12Tests.StorehouseStock()); }

    public static void Run(Action<bool, string> Check)
    {
        Trinkets(Check);
        Table(Check);
        Waits(Check);
        Ember(Check);
        Levels(Check);
        Long(Check);
        Split(Check);
    }

    // Display name; the worn model's size where a game log gave it, else the size in the other mod's own data for the same model ("anchors"). Metres.
    static readonly Dictionary<string, (string name, float x, float y, float z)> Known = new Dictionary<string, (string, float, float, float)>
    {
        ["TrinketBronzeHealth"] = ("Heart of the Forest", 0.155f, 0.025f, 0.120f), ["TrinketBronzeStamina"] = ("Bronze Pendant", 0.228f, 0.021f, 0.324f), ["TrinketIronHealth"] = ("Iron Brooch", 0.158f, 0.030f, 0.164f),
        ["TrinketIronStamina"] = ("Nimble Anklet", 0.165f, 0.023f, 0.176f), ["TrinketChitinSwim"] = ("Fins of Destiny", 0.531f, 0.185f, 0.262f), ["TrinketSilverDamage"] = ("Wolf Sight", 0.206f, 0.052f, 0.240f),
        ["TrinketSilverResist"] = ("Crystal Heart", 0.196f, 0.039f, 0.289f), ["TrinketBlackStamina"] = ("Evasion Mantle", 0.445f, 0.294f, 0.324f), ["TrinketBlackDamageHealth"] = ("Bracelets of the Brave", 0.286f, 0.044f, 0.183f),
        ["TrinketScaleStaminaDamage"] = ("Resounding Shackle", 0.147f, 0.038f, 0.147f), ["TrinketCarapaceEitr"] = ("Pulsating Earrings", 0.089f, 0.032f, 0.053f), ["TrinketFlametalEitr"] = ("Jormundling", 0.201f, 0.197f, 0.190f),
        ["TrinketFlametalStaminaHealth"] = ("Brimstone", 0.185f, 0.053f, 0.308f), ["TrinketBloodGoldHealth"] = ("Neckstabber", 0.138f, 0.033f, 0.068f), ["TrinketBloodGoldStamina"] = ("Witch Crown", 0.186f, 0.047f, 0.235f),
        ["ArmorInspirationTrinketBlackforest_DO"] = ("Bronze Inspiration Ring", 0.061f, 0.052f, 0.041f), ["ArmorInspirationTrinketMistlands_DO"] = ("?", 0.061f, 0.052f, 0.041f), ["ArmorCrusaderTrinket_DO"] = ("?", 0.049f, 0.033f, 0.049f),
        ["ArmorBloodcallerTrinket_DO"] = ("?", 0.058f, 0.046f, 0.038f), ["ArmorDemonHunterTrinket_DO"] = ("?", 0.068f, 0.051f, 0.038f), ["ArmorAshenExileTrinket_DO"] = ("?", 0.268f, 0.200f, 0.246f), ["ArmorFrostpeakHarrierTrinket_DO"] = ("?", 0.193f, 0.219f, 0.247f),
        ["SilverNecklace"] = ("Silver Necklace", 0.366f, 0.063f, 0.709f),
    };

    static void Trinkets(Action<bool, string> Check)
    {
        void Line(string stock, string p, string type)
        {
            if (WornUnits.IsRing(p)) return;
            bool known = Known.TryGetValue(p, out var k); if (!RealSize.IsKeepsake(p, type)) { if (type == "Trinket") System.Console.WriteLine($"  TRINKET {stock}: {p}: no small valuable (a word of its name says so), its model's size"); return; }
            var b = (k.x, k.y, k.z); float l = Longest(b);
            string unit = type == "Material" ? "casket" : WornUnits.Pick(WornUnits.ClassOf(type, null, p), known ? k.x : 0.1f, known ? k.y : 0.03f, known ? k.z : 0.1f) ?? "plain shelf";
            System.Console.WriteLine(known ? $"  TRINKET {stock}: {p} ({k.name}), model {k.x * 100:F1} x {k.y * 100:F1} x {k.z * 100:F1} cm, {unit}: round 16 {Math.Min(l, 0.18f) * 100:F1} -> {l * RealSize.Scale(p, type, null, k.x, k.y, k.z) * 100:F1} cm"
                                    : $"  TRINKET {stock}: {p}, size never measured, {unit}: at most 18 -> {RealSize.KeepsakeCap(p, type, 0.1f, 0.02f, 0.1f) * 100:F0} cm if small and flat, {RealSize.KeepsakeCap(p, type, 0.3f, 0.02f, 0.3f) * 100:F0} if not");
        }
        foreach (var (name, items) in Stocks()) foreach (var f in items.GroupBy(i => i.Prefab).Select(g => g.First())) Line(name, f.Prefab, f.Type);
        foreach (var p in Known.Keys) Line("known kinds", p, p == "SilverNecklace" ? "Material" : "Trinket");

        var places = new[] { "worntrinkets cell", "wornpegs cell", "shelf cell", "casket cell", "trayshelf cell", "armourcab cell", null };
        // The cap holds at every place, and the thing is drawn as large as its cap when its model is larger.
        bool Is(string p, string type, float cm, params (float x, float y, float z)[] sizes) => sizes.All(b => places.All(at => Math.Abs(Longest(b) * RealSize.Scale(p, type, at, b.x, b.y, b.z) - Math.Min(Longest(b), cm / 100f)) < 1e-4f));
        var flat = (0.155f, 0.025f, 0.120f); var big = (0.32f, 0.02f, 0.40f); var lump = (0.3f, 0.3f, 0.3f);
        Check(Is("TrinketBronzeHealth", "Trinket", 6, flat, big, lump) && Is("TrinketIronHealth", "Trinket", 6, flat, big), "RULE trinkets: the Heart of the Forest and the Iron Brooch are brooches: 6 cm at most, at every place");
        Check(new[] { "SomeMod_Brooch", "XY_LuckyCharm", "EarringsOfX", "GoldEarring_RtD", "WarMedal" }.All(p => Is(p, "Utility", 6, flat, big, lump) && Is(p, "Trinket", 6, flat, big, lump)), "RULE trinkets: a brooch, a charm, an earring, a medal by its name: 6 cm at most");
        Check(new[] { "IronBracelet_RtD", "SilverBangle", "TorcOfX" }.All(p => Is(p, "Utility", 9, flat, big, lump)) && Is("TrinketIronStamina", "Trinket", 9, flat, big) && Is("TrinketScaleStaminaDamage", "Trinket", 9, flat, big), "RULE trinkets: a bracelet, a bangle, a torc, the anklet and the shackle: 9 cm at most");
        Check(new[] { ("TrinketBronzeStamina", "Trinket"), ("SomeMod_Pendant", "Utility"), ("SilverNecklace", "Material"), ("AmuletOfX_DO", "Trinket") }.All(k => Is(k.Item1, k.Item2, 18, big, lump, flat)), "RULE trinkets: a pendant, a necklace, an amulet with its cord: a hand long at most; a shorter one keeps its size");
        Check(Is("ArmorInspirationTrinketBlackforest_DO", "Trinket", 5, (0.061f, 0.052f, 0.041f)), "RULE trinkets: a ring in the trinket slot is a ring's 5 cm");
        Check(Is("NoWordAtAll_DO", "Trinket", 6, flat) && Is("NoWordAtAll_DO", "Trinket", 18, big, lump) && Is("ArmorDemonHunterTrinket_DO", "Trinket", 18, (0.068f, 0.051f, 0.038f)), "RULE trinkets: a trinket whose name says nothing goes by its shape: small and flat a brooch, longer with its cord a pendant, a thick one a hand at most");
        Check(RealSize.KeepsakeCap("ArmorDeathcallerTome_DO", "Trinket", 0.2f, 0.1f, 0.3f) == 0f && RealSize.KeepsakeCap("SwordCharmed", "OneHandedWeapon", 0.2f, 0.1f, 1f) == 0f && RealSize.KeepsakeCap("CharmingThing", "Material", 0.2f, 0.1f, 1f) == 0f, "RULE trinkets: a tome, a weapon and a word inside a word are none");
        var seen = new HashSet<string>(); Check(RealSize.Keepsakes.SelectMany(k => k.words.Concat(k.kinds)).All(seen.Add), "RULE trinkets: one table, no word or kind twice");
        // Six brooches lie side by side on the board, none in another.
        var L = WornUnits.Copies(WornUnits.TrinketBoard, 6, 0.06f, 0.0097f, 0.0465f, 0.5f, 0.26f, 0.6f, 0f, 5);
        Check(L.Count == 6 && !L.SelectMany((p, i) => L.Skip(i + 1).Select(q => (p.Box, b2: q.Box))).Any(o => Math.Abs(o.Box.Cx - o.b2.Cx) < (o.Box.Sx + o.b2.Sx) / 2f - 1e-3f && Math.Abs(o.Box.Cz - o.b2.Cz) < (o.Box.Sz + o.b2.Sz) / 2f - 1e-3f), $"RULE trinkets: six brooches are six on the board, side by side ({L.Count})");
    }

    // The plan of a stock as the presenter makes it, with the other mod's lists (`map`) or without.
    static SectionPlan PlanOf(List<ItemFacts> items, CabinetMap map, int mps, out List<PackKind> worn)
    {
        worn = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, map, mps, out var g), R13Tests.Index(items), R13Tests.SizeOf, true);
        var with = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, map, mps, out _), R13Tests.Index(items), R13Tests.SizeOf, false);
        return SectionPlanBuild.Guarded(g, worn, with, null, mps, UnitTests.Sizes[2].top * mps, null);
    }
    static void Ember(Action<bool, string> Check)
    {
        foreach (var (name, items) in Stocks()) foreach (var map in new[] { null, R12Tests.Lists() })
        {
            var p = PlanOf(items, map, 1, out var worn); var em = p.OfSpec(StoreUnits.Ember).OrderBy(u => u.Ordinal).ToList(); var c = R11Tests.SectionCountsOf(p, UnitTests.Sizes[2].s);
            System.Console.WriteLine($"  CUBBIES {name}, {(map == null ? "our sections" : "the other mod's lists")}: density {p.Density}, {em.Count} cabinet(s); drawn {c.parts + c.cellParts + c.copies}; routed {string.Join(" ", worn.Where(k => k.Cabinet == StoreUnits.Ember).Select(k => k.Key + ":" + k.Stacks + "/" + k.Units))}");
            foreach (var u in em) System.Console.WriteLine($"  CUBBIES    cabinet {u.Ordinal} run {u.Run} col {u.Col} row {u.Row}: {string.Join(" | ", u.Cells.Select(x => $"{x.Cell} {x.Key} x{x.Models}"))}");
        }
        // The building of the game look: the same stock without the kinds the reader could not name, at the usual density.
        var seen = LiveStock.Items().Where(f => !f.Prefab.StartsWith("Unknown")).ToList(); var q = PlanOf(seen, R12Tests.Lists(), 1, out _); var cabs = q.OfSpec(StoreUnits.Ember).OrderBy(u => u.Ordinal).ToList();
        foreach (var u in cabs) System.Console.WriteLine($"  CUBBIES game look ({seen.Count} stacks, density {q.Density}) cabinet {u.Ordinal} run {u.Run} col {u.Col}: {string.Join(" ", u.Cells.GroupBy(x => x.Key).Select(g => g.Key + "=" + g.Count()))}");
        // Every place names what lies in it: a ray from two metres before each filled cubby, straight at its goods, finds that cubby's own kind first.
        string bad = null; int aims = 0; var idx = R13Tests.Index(seen); var picks = PickTableBuild.FromSections(q, null, idx, null, null, null, null, UnitTests.Sizes[2].s, null, false);
        foreach (var u in cabs)
        {
            var run = u.UnitRun(q.Grid); var type = UnitTypes.Get(StoreUnits.Ember); var runs = new List<Rack> { run }; var places = ShelfLayout.Places(runs); var infos = ShelfLayout.BayInfos(runs);
            foreach (var c in u.Cells)
            {
                aims++; var pl = ShelfLayout.CellPlaceIn(run, places, infos[0], type, c.Cell); float dx = run.FaceX, dz = run.FaceZ, ox = pl.Cx + 2.3f * dx, oz = pl.Cz + 2.3f * dz, y = pl.Cy - 0.1f;
                int i = CellPick.Nearest(picks.Boxes, ox, y, oz, -dx, 0f, -dz, 10f, 0f, ox, y, oz, out float d); if (i < 0 || picks.Boxes[i].Key != c.Key) bad ??= $"cubby {c.Cell} of cabinet {u.Ordinal} ({c.Key}) reads {(i < 0 ? "nothing" : picks.Boxes[i].Key)}";
                else if (CellPick.Blocked(picks.Blocks, ox, y, oz, -dx, 0f, -dz, 10f, 0f, ox, y, oz, d)) bad ??= $"cubby {c.Cell} of cabinet {u.Ordinal} is hidden by a board";
            }
        }
        Check(bad == null && aims > 20 && cabs.SelectMany(u => u.Cells).Select(c => c.Key).Distinct().Count() == 4, $"RULE ember: every filled cubby names its own kind; the look's stock shows four kinds over {cabs.Count} cabinets ({aims} aims; {bad ?? "ok"})");
    }

    // The unsorted table by the shelves' size rule: every measured kind of the three stocks, as the presenter asks it (its place from SectionPlanBuild.PlaceOf).
    static void Table(Action<bool, string> Check)
    {
        string bad = null; int kinds = 0, smaller = 0, unknown = 0; var worn = new HashSet<string>(); var look = ShownRules.CabinetLookup(true, null, true, true, true, true, R11Tests.AllOn); var shelfBox = (x: RealSize.ShelfW, y: RealSize.ShelfH, z: RealSize.ShelfD);
        string PlaceOf(DisplayIndex idx, ModelEntry m) => SectionPlanBuild.PlaceOf(m, idx.Sections.First(s => s.Models.Contains(m)).Section.Id, look, true, null);
        foreach (var (name, items) in Stocks())
        {
            var idx = R13Tests.Index(items); var lines = new List<string>();
            foreach (var se in idx.Sections) foreach (var m in se.Models)
            {
                if (GroundSizes.Of(m.Prefab) is not (float x, float y, float z) b) { unknown++; continue; }
                kinds++; string at = PlaceOf(idx, m); float l = Longest(b); var cls = WornUnits.ClassOf(m.Type, se.Section.Id, m.Prefab);
                float before = l * RealSize.Scale(m.Prefab, m.Type, null, b.x, b.y, b.z), after = l * RealSize.LooseScale(m.Prefab, m.Type, se.Section.Id, at, b.x, b.y, b.z, 0f, true);
                if (after < before - 5e-4f) { smaller++; lines.Add($"{m.Prefab} {before * 100:F0}>{after * 100:F0}"); }
                if (after > before + 1e-4f) bad ??= $"{m.Prefab} grew";
                if (cls != WornClass.None) { if (Math.Abs(after - before) > 1e-4f) bad ??= $"{m.Prefab}, worn, does not keep its size"; continue; }
                if (at == "timbercrib cell") { if (Math.Abs(after - before) > 1e-4f) bad ??= $"{m.Prefab}, a log, does not keep its size"; continue; }
                float shelf = l * ShownOrient.AtPlace(b.x, b.y, b.z, shelfBox.x, shelfBox.y, shelfBox.z, 0f, "shelf cell", true).Scale;
                if (after > shelf + 1e-4f) bad ??= $"{m.Prefab} {after:F2} m on the table, {shelf:F2} on the plain shelf";
                if (SizeCap.TryRule(at, out var r) && after > Math.Max(r.Abs, r.AbsY) + 1e-4f) bad ??= $"{m.Prefab} {after:F2} m on the table, at most {Math.Max(r.Abs, r.AbsY):F2} in its {at}";
            }
            System.Console.WriteLine($"  TABLE {name}, longest side in cm, round 16 > now, {lines.Count} kinds: {string.Join(", ", lines)}");
        }
        Check(bad == null && kinds > 250 && smaller > 100, $"RULE table size: nothing lies on the table (heap, crate) larger than on the plain shelf or than its own unit allows; worn things and logs keep their size, as on the racks ({kinds} measured kinds, {smaller} smaller than in round 16, {unknown} never measured; {bad ?? "ok"})");
        var stew = new ItemFacts { Prefab = "VC_BonemawStew", Token = "$s", Type = "Consumable", Skill = "None", Ammo = "", Stack = 10, MaxStack = 10, Quality = 1 }; stew.Tags.Add("meal"); var si = R13Tests.Index(new List<ItemFacts> { stew }); string sp = PlaceOf(si, si.Sections[0].Models[0]);
        float Stew(string place, bool cap) => 0.546f * RealSize.LooseScale("VC_BonemawStew", "Consumable", "meals", place, 0.546f, 0.199f, 0.546f, 0f, cap);
        Check(Stew(sp, true) <= 0.141f && Stew("shelf cell", true) <= 0.281f && Stew(null, true) <= 0.281f && Stew(sp, false) <= 0.451f, $"RULE table size: the bowl of stew, 55 cm in round 16, is {Stew(sp, true) * 100:F0} cm ({sp}); {Stew("shelf cell", true) * 100:F0} for a kind without a unit; with Size cap off no larger than the shelf draws it then");
        Check(Math.Abs(1.29f * RealSize.LooseScale("SwordSilver", "OneHandedWeapon", "onehanded", "wornwall cell", 0.204f, 0.054f, 1.294f, 1.10f, true) - 1.10f) < 5e-3f, "RULE table size: a wielded thing is no longer than on its rack (its worn model)");
        Check(Math.Abs(1.0f * RealSize.LooseScale("ArrowX", "Ammo", "ammo", "fletcher cell", 0.05f, 0.05f, 1.0f, 0f, true) - 0.279f) < 2e-3f, "RULE table size: an arrow is as long as on the shelf, not as short as its barrel is wide");
        Check(Math.Abs(0.30f * RealSize.LooseScale("NoWordAtAll_DO", "Trinket", "utility", "worntrinkets cell", 0.30f, 0.02f, 0.2f, 0.06f, true) - 0.06f) < 1e-3f && Read("Display/ShelfPresenter.cs").Contains("* w.MostScale(null);   // as long as it is drawn on its rack"), "RULE table size: a trinket whose ground model has another shape than its worn one lies there no longer than on its board");
        string pres = Read("Display/ShelfPresenter.cs"), il = Read("Display/ItemLook.cs"); int hold = pres.IndexOf("void Hold(HoldingSite site");
        Check(pres.Contains("var b = look.B.size * LooseScale(look, m.Key);") && pres.Contains("var b = bl.B.size * LooseScale(bl, waiting[i].m.Key);") && pres.Contains("lk.BuildLaid(at.transform, m.ShownVariant, p.L /") && pres.Contains("return RealSize.LooseScale(look.Prefab, look.ItemType, at.section, at.place,") && !pres.Substring(hold, 1500).Contains("MostScale(null)")
            && il.Contains("ShownOrient.AtPlace(B.size.x, B.size.y, B.size.z, uncut.x, uncut.y, uncut.z, yaw, place, Cap, onEdge)"), "glue: the heap asks one rule for what fits, what is settled and what is drawn; shelf and heap share ShownOrient.AtPlace");
    }

    // One gem, one ring: a single thing put in by hand waits on the table, whether its kind is new or already there; nothing about how many there are, or how small.
    static void Waits(Action<bool, string> Check)
    {
        ItemFacts I(string p, string type, int n) => new ItemFacts { Prefab = p, Token = "$" + p, Type = type, Skill = "None", Ammo = "", Stack = n, MaxStack = 20, Quality = 1 };
        string bad = null; int asked = 0; var look = ShownRules.CabinetLookup(true, null, true, true, true, true, R11Tests.AllOn);
        foreach (var z in UnitTests.Sizes) foreach (var mode in new[] { UnsortedMode.Table, UnsortedMode.FloorPile, UnsortedMode.OpenCrate }) foreach (var one in new[] { I("PT_Jewel_MirrorFacet", "Material", 1), I("Ruby", "Material", 5), I("PT_Ring_Frost", "Utility", 1), I("PT_Jewel_DuskEye", "Material", 1), I("SurtlingCore", "Material", 5) })
        {
            var site = HoldingSites.For(mode, z.s, z.w, z.h, z.d); var items = LiveStock.Items().Where(i => one.Prefab != "PT_Jewel_MirrorFacet" || i.Prefab != one.Prefab).ToList(); asked++;
            var stock = new UnsortedStock(); stock.Sorted(R13Tests.Index(items)); var now = R13Tests.Index(items.Append(one).ToList()); stock.Lower(now);
            var wait = now.Sections.SelectMany(s => s.Models.Select(m => (m, s.Section.Id, u: stock.Of(m)))).Where(x => x.u.units > 0).ToList();
            if (wait.Count != 1 || wait[0].m.Prefab != one.Prefab || wait[0].u.units != one.Stack) { bad ??= $"{one.Prefab}: {wait.Count} kinds wait"; continue; }
            var b = GroundSizes.Of(one.Prefab) ?? (0.229f, 0.107f, 0.364f); float k = RealSize.LooseScale(one.Prefab, one.Type, wait[0].Id, SectionPlanBuild.PlaceOf(wait[0].m, wait[0].Id, look, true, null), b.Item1, b.Item2, b.Item3, 0f, true);
            if (!HoldingPile.Fits(site, b.Item1 * k, b.Item2 * k, b.Item3 * k)) { bad ??= $"{one.Prefab} does not lie on the {mode}"; continue; }
            var L = HoldingPile.Settle(site, new List<(int, float, float, float, uint)> { (0, b.Item1 * k, b.Item2 * k, b.Item3 * k, 7u) }); if (L.Count != 1) bad ??= $"{one.Prefab} finds no rest on the {mode}";
            else if (StoreKinds.IsJewel(one.Prefab) && (L[0].L < 0.04f || L[0].L > 0.05f)) bad ??= $"{one.Prefab} lies there {L[0].L * 100:F1} cm long";
        }
        Check(bad == null, $"RULE unsorted: one gem or one ring put in by hand is enough: it waits, alone, on the table, in the heap, in the crate, at its real size ({asked} cases; {bad ?? "ok"})");
        string pres = Read("Display/ShelfPresenter.cs"); Check(pres.Contains("var u = stock.Of(m); if (u.units > 0 && Lies(site, m)) waiting.Add((m, u.stacks));") && pres.Contains("if (waiting.Count == 0) { heap = new List<HeapPiece>(); holdSite = null;"), "glue: the table stands while anything at all waits: no count, no filter by kind");
        Check(HoldingPile.Line(UnsortedMode.Table, new[] { new HeapPiece { Item = 0, L = 0.045f }, new HeapPiece { Item = 1, L = 0.05f }, new HeapPiece { Item = 0, L = 0.044f } }, i => i == 0 ? "Ruby" : "RingX") == "Shown unsorted: 3 pieces of 2 kinds lie there (Table): Ruby 4.5 cm, RingX 5.0 cm." && pres.Contains("if (Plugin.DevCommandsOn) Plugin.Log.LogInfo(HoldingPile.Line("), "RULE unsorted: the dev log says once a heap what lies there and how large");
    }

    // The meshes of four vanilla parts as a client's log lists them.
    static void Levels(Action<bool, string> Check)
    {
        string Kept(params (string, string)[] p) => string.Join(",", Layout.OneLevel(p).Select((k, i) => (k, i)).Where(x => x.k).Select(x => p[x.i].Item1));
        Check(Kept(("large_lod", "New"), ("_Combined Mesh [high]", "New"), ("plank", "high"), ("plank (5)", "high"), ("plank (6)", "high"), ("plank (7)", "high"), ("plank (8)", "high")) == "_Combined Mesh [high]", "RULE one level: a floor board is its combined mesh alone, not the plain box and the loose planks in the same place as well");
        Check(Kept(("high", "New"), ("med", "New"), ("low", "New")) == "high" && Kept(("log (1)", "New"), ("low (1)", "New")) == "log (1)", "RULE one level: iron beam, iron pole and log show their finest mesh only");
        Check(Kept(("low", "New")) == "low" && Kept(("New", "wood_pole2")) == "New" && Kept(("stone_high", "New")) == "stone_high" && Kept(("plank", "New"), ("plank (1)", "door")) == "plank,plank (1)" && Kept(("yellow", "a"), ("medal", "a")) == "yellow,medal" && Kept(("_Combined Mesh [high]", "New")) == "_Combined Mesh [high]", "RULE one level: a part with one mesh, or with planks only, keeps what it has");
        Check(Read("Models.cs").Contains("var one = Layout.OneLevel(left.Select(") && Read("Models.cs").Contains("if (!one[i]) seen[seen.IndexOf(left[i])] = (left[i].mf, \"another level of the same look\");") && Read("Models.cs").Contains("foreach (var (mf, why) in seen)"), "glue: the part reader draws one level");
    }

    // Every weapon and shield over 1.7 m that a size log of the test games holds (measured as worn or on the ground, whichever the log gave): name | x | y | z.
    static readonly string[] LongRows =
    {
        "AshLandsSpear_RtD|0.197|0.090|2.425", "AshLandsStaff1_RtD|0.212|0.175|2.118", "AtgeirBlackmetal|0.288|0.068|2.888", "MistlandsQuakeStaff_RtD|0.161|0.288|2.085",
        "MistlandsSpear_RtD|0.272|0.070|2.372", "MountainSpear_RtD|0.126|0.090|2.177", "AshLandsAxe2H_RtD|0.748|0.195|2.028", "BlackForestAxe2H_RtD|0.512|0.115|1.925",
        "MistlandsAxe2H_RtD|0.636|0.226|1.946", "AtgeirIron|0.199|0.077|3.020", "BattleaxeCrystal|0.760|0.141|1.771", "MeadowsAxe2H_RtD|0.552|0.100|1.851",
        "AtgeirWood|0.250|0.083|2.761", "BowEvoCoreSwamp_DO|0.455|0.094|2.270", "MeadowsAtgeir_RtD|0.230|0.116|2.874", "PT_StaffKindling|0.309|0.221|2.026",
        "SpearWood|0.072|0.083|2.839", "BowHuntsman|0.534|0.212|2.215", "ClubHeavyIronDO|0.747|0.362|2.270", "HealingStaff_T2_RtD|0.471|0.141|1.931",
        "HealingStaff_T3_RtD|0.473|0.131|1.937", "StaffTotemcallerTotem_DO|0.544|0.285|2.034", "BowDraugrFang|0.540|0.091|1.793",
        "CrossbowEvoRenegadeAshlandsSpirit_DO|1.605|0.474|1.831", "PlainsVoidStaff_RtD|0.295|0.201|2.094", "Battleaxe|0.404|0.096|1.701", "BowForestSentinel_DO|0.573|0.144|1.788",
        "BowEvoCoreMistlands_DO|0.801|0.094|2.457", "SwampAxe2H_RtD|0.891|0.220|1.823", "BowAshenExile_DO|0.550|0.150|2.320", "FW_BowDraugrFang|0.540|0.091|1.793",
        "MistlandsBow_RtD|0.674|0.217|1.830", "BowSapphireFalcon_DO|0.918|0.322|2.233", "DeepNorthShieldBow_RtD|0.972|0.372|1.778", "IoV_BrimHarpoon|0.270|0.219|2.322",
        "MeadowsSpear_RtD|0.115|0.047|2.243", "BowEvoCorePlains_DO|0.570|0.094|2.457", "BowFrostcallerIce_DO|0.719|0.124|2.049", "AshLandsStaff2_RtD|0.245|0.323|2.249",
        "AshLandsSword2H_RtD|0.357|0.157|1.744", "AtgeirGold|0.560|0.128|2.574", "BattleaxeGold|0.822|0.103|1.823", "BowGold|0.451|0.200|1.829",
        "CrossbowEvoCoreMistlands_DO|1.500|0.436|2.036", "CrossbowEvoCoreSwamp_DO|1.235|0.436|1.973", "CrossbowEvoRenegadeAshlandsFrost_DO|1.605|0.663|1.870",
        "DeepNorthSpear_RtD|0.197|0.149|2.425", "FW_StaffFireball|0.427|0.251|2.044", "FishingRod|0.283|0.123|3.691", "PT_StaffCinder|0.427|0.251|2.044",
        "PlainsAtgeir_RtD|0.413|0.159|3.068", "SpearCarapace|0.286|0.232|2.436", "SpearChitin|0.049|0.247|2.323", "SpearGold_BloodLightning|0.156|0.066|2.302",
        "SpearSplitner_Blood|0.261|0.175|2.967", "SpearSplitner_Lightning|0.254|0.176|2.987", "StaffClusterbomb|0.255|0.420|2.147", "StaffDeathcallerBlaster_DO|0.277|0.277|1.901",
        "StaffStonecallerBurst_DO|0.399|0.139|1.839", "SwampSpear_RtD|0.126|0.090|2.177", "THSwordSlayer|0.253|0.082|1.960", "CrossbowEvoCoreAshlandsBlood_DO|1.500|0.436|2.036",
        "CrossbowEvoCorePlains_DO|1.339|0.436|2.036", "MountainSword2H_RtD|0.301|0.069|1.747", "PlainsAxe2H_RtD|0.729|0.086|1.896", "ScytheHeavyFlametal_DO|1.158|0.121|2.010",
        "SeaShardStaff_RtD|0.113|0.134|1.788", "SpearFlametal_DO|0.161|0.141|2.836", "SpearWolfFang|0.058|0.166|2.328", "SwampEarthStaff_RtD|0.254|0.256|1.706",
        "THSwordSlayerNature|0.203|0.078|1.960",
    };
    static void Long(Action<bool, string> Check)
    {
        var none = new List<string>(); var by = new SortedDictionary<string, int>(); string bad = null;
        foreach (var r in LongRows)
        {
            var q = r.Split('|'); float F(int i) => float.Parse(q[i], System.Globalization.CultureInfo.InvariantCulture); float x = F(1), y = F(2), z = F(3); var k = q[0].Contains("Shield") && !q[0].Contains("Bow") ? WornClass.Shield : WornClass.Weapon;
            var id = WornUnits.Pick(k, x, y, z); if (id == null) { none.Add(q[0]); continue; }
            by[id] = (by.TryGetValue(id, out int n) ? n : 0) + 1; var s = SectionCatalogue.Get(id); var t = UnitTypes.Get(id); float len = t.Span > 0 ? t.Span : 1f / t.CellsPerLevel;
            // Hung in its place: at full size, inside the unit, out of it toward the room by no more than the unit may.
            foreach (var w in WornUnits.Copies(id, 1, x, y, z, len, s.SlotH, 0.5f, 0f, 3))
            {
                if (w.Box.Sx > len + 5e-3f || w.Box.Sy > s.SlotH + 5e-3f || Math.Abs(w.Box.Cx) + w.Box.Sx / 2f > len / 2f + 5e-3f || w.Box.Cz + w.Box.Sz / 2f > 0.25f + WornUnits.OutOf(id) + 5e-3f) bad ??= $"{q[0]} out of its {id}";
                if (Math.Abs(w.Box.Sx * w.Box.Sy * w.Box.Sz / (x * y * z) - 1f) > 0.01f) bad ??= $"{q[0]} not at its own size on {id}";
            }
        }
        System.Console.WriteLine($"  LONG over 1.7 m, {LongRows.Length} kinds of the size logs: {string.Join(" ", by.Select(k => k.Key + "=" + k.Value))}; no rack: {(none.Count == 0 ? "none" : string.Join(" ", none))}");
        // One is 0.66 m deep whichever way it hangs: it would stand farther into the aisle than anything may (WornUnits.EdgeOut), so it stays a crate with its picture.
        Check(none.SequenceEqual(new[] { "CrossbowEvoRenegadeAshlandsFrost_DO" }) && bad == null && by.ContainsKey(WornUnits.GreatWall), $"RULE long: every long weapon seen in a game so far has a rack at its own size, the great crossbows and the war scythe too, but one that is too deep for any aisle ({string.Join(" ", none)}; {bad ?? "ok"})");
        var g = R14Tests.Grid(UnitTests.Sizes[2]); var spec = SectionCatalogue.Get(WornUnits.GreatWall); Check(Enumerable.Range(0, g.Runs.Count).Count(r => g.Fits(r, 0, 0, spec.Wide, spec.Tall)) >= 4 && UnitFamilies.Of(WornUnits.GreatWall) == "weapons" && WornUnits.IsLongWall(WornUnits.GreatWall), "RULE long: the great wall fits the warehouse's racks and stands with the weapons");
    }

    // The split box: the window's code needs the game and does not run here; its text is pinned.
    static void Split(Action<bool, string> Check)
    {
        string w = Read("UI/WindowLogic.cs"); int a = w.IndexOf("bool StepAside()"), b = w.IndexOf("void HandleKeys()"); string body = a > 0 && b > a ? w.Substring(a, b - a) : "";
        Check(w.Contains("if (!aside) HandleKeys();") && body.Contains("InventoryGui.instance.m_splitDialog; bool up = CompatRules.StepAside(split && split.IsActive, Compat.SeneaL.DeleteBoxUp);") && body.Contains("asideGroup.alpha = up ? 0f : 1f; asideGroup.blocksRaycasts = !up;") && !body.Contains("SetActive") && !body.Contains("Close("), "glue: while the game's split box is up our window is not drawn, takes no click and no key, and stays open");
    }
}
