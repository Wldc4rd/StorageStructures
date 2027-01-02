// Round 12: a unit for every Storehouse store. The ORPHAN COUNT: how many kinds and stacks of a stock land on generic shelves in
// section mode, and how many units in use are modular against generic, on two stocks: round 7's Loose warehouse fixture (like the
// live store) and a stock built from the other mod's own default accept lists (every listed name, one stack each; a wildcard name
// is given one sample name). Both routes are measured: our sections alone, and the other mod's lists installed (CabinetMap over
// the same rows). The accept lists below are Storehouse's 0.8.8 defaults (MIT, see THIRD-PARTY.md).
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class R12Tests
{
    // (store title as its config section names it, default Accepts)
    public static readonly string[][] Accepts =
    {
        new[] { "Timber Crib", "Wood,FineWood,RoundLog,ElderBark,YggdrasilWood,Blackwood,Frostwood,Root,WrithanRoots,BarkaBranch,StorehouseBoard" },
        new[] { "Apothecary Rack", "Feathers,Needle,GreydwarfEye,GiantBloodSack,AskBladder,WolfFang,Carapace,WolfHairBundle,ElakingHairBundle,Chitin,CelestialFeather,MooseSinew,BjornPaw,WolfClaw,MorgenHeart,Bilebag,MorgenSinew,Mandible,SerpentScale,BonemawSerpentScale,FreezeGland,MoleClaws" },
        new[] { "Arrow Tubes", "Arrow*,VA*Arrow*,VA*arrow*" },
        new[] { "Bolt Crate", "Bolt*,VA*Bolt*,VA*bolt*" },
        new[] { "Bomb Crate", "Bomb*" },
        new[] { "Cloth Rack", "LinenThread,JuteRed,JuteBlue,NornThread,CandleWick" },
        new[] { "Coal & Stone Bunker", "Coal,Stone,Flint,Grausten,BlackMarble,Obsidian,SulfurStone,StoneRock,PungentPebbles,BFP_Clay,Ice,Crystal" },
        new[] { "Coopers Row", "Tar,Resin,Sap,Guck,Ooze,RoyalJelly,Honey,CharcoalResin,OozeMork,HatefulBlood,Voidplasm,BlobVial,Ectoplasm,ProustitePowder" },
        new[] { "Ember Cabinet", "Wisp,GlowWorm,FaderEmber,MemorialCoal,MoltenCore,BlackCore,FrostCore,ShieldCore,OrbFrostFire,OrbThunderBlood,SurtlingCore,FrozenFuel,Thunderstone,Eitr,DragonTear" },
        new[] { "Fletchers Barrels", "Arrow*,Bolt*,Bomb*,VA*Arrow*,VA*arrow*,VA*Bolt*,VA*bolt*,TurretBolt*,Catapult_*,FireworksRocket_*,Sparkler" },
        new[] { "Hide Rack", "TrollHide,WolfPelt,LoxPelt,DeerHide,LeatherScraps,AskHide,ScaleHide,BjornHide,MooseHide,SealHide,Leatherstraps" },
        new[] { "Jewellers Casket", "Amber,Ruby,AmberPearl,GemstoneBlue,GemstoneGreen,GemstoneRed,AncientGemstone*,SilverNecklace,CrownJewel,Pot_Shard*" },
        new[] { "Mead Rack", "BarleyWine,BarleyWineBase,MeadBase*" },
        new[] { "Meat Rack", "RawMeat,DeerMeat,NeckTail,WolfMeat,LoxMeat,SerpentMeat,ChickenMeat,HareMeat,BugMeat,AsksvinMeat,VoltureMeat,BoneMawSerpentMeat,FishRaw,Bloodclot,Entrails" },
        new[] { "Metal Pallet", "Copper,Tin,Bronze,Iron,Silver,BlackMetal,Flametal,FlametalNew" },
        new[] { "Metal Rack (low)", "Copper,Tin,Bronze,Iron,Silver,BlackMetal,Flametal,FlametalNew" },
        new[] { "Metal Rack (low, half)", "Copper,Tin,Bronze,Iron,Silver,BlackMetal,Flametal,FlametalNew" },
        new[] { "Metal Rack (tall)", "Copper,Tin,Bronze,Iron,Silver,BlackMetal,Flametal,FlametalNew" },
        new[] { "Metal Rack (tall, half)", "Copper,Tin,Bronze,Iron,Silver,BlackMetal,Flametal,FlametalNew" },
        new[] { "Open Coal & Stone Bunker", "Coal,Stone,Flint,Grausten,BlackMarble,Obsidian,SulfurStone,StoneRock,PungentPebbles,BFP_Clay,Ice,Crystal" },
        new[] { "Ore Bin", "CopperOre,TinOre,IronScrap,IronOre,SilverOre,BlackMetalScrap,FlametalOre,FlametalOreNew,CopperScrap,BronzeScrap" },
        new[] { "Ossuary Bin", "BoneFragments,CharredBone,WitheredBone,Charredskull,HardAntler,AsksvinCarrionSkull,BonemawSerpentTooth,AsksvinCarrionNeck,AsksvinCarrionPelvic,AsksvinCarrionRibcage,UndeadBjornRibcage,LargeBone,GhostSkull" },
        new[] { "Pantry Dresser", "SpiceForests,SpicePlains,SpiceMountains,SpiceOceans,SpiceMistlands,SpiceDeepNorth,SpiceAshlands,BarleyFlour,OatFlour,BreadDough,FragrantBundle,FeastAshlands_Material,FeastBlackforest_Material,FeastDeepNorth_Material,FeastMeadows_Material,FeastMistlands_Material,FeastMountains_Material,FeastOceans_Material,FeastPlains_Material,FeastSwamps_Material,BakedPoteitrUncooked,FishAndBreadUncooked,HoneyGlazedChickenUncooked,KaleChipsUncooked,LoxPieUncooked,MagicallyStuffedShroomUncooked,MeatPlatterUncooked,MisthareSupremeUncooked,OvenPancakeUncooked,PiquantPieUncooked,RoastedCrustPieUncooked,VikingCupcakeUncooked" },
        new[] { "Produce Crates", "Turnip,Onion,Carrot,Barley,Flax,Thistle,Dandelion,Fiddleheadfern,*Seeds,Mushroom*,*berries,Raspberry,Cloudberry,Acorn,AncientSeed,FirCone,FirConeFrost,PineCone,FreshSeaweed" },
        new[] { "Smiths Drawers", "BronzeNails,IronNails,Chain,BarrelRings,MechanicalSpring,AxeHead1,AxeHead2,ScytheHandle,CeramicPlate,CharredCogwheel,SharpeningStone,BellFragment" },
        new[] { "Stacking Coopers Row", "Tar,Resin,Sap,Guck,Ooze,RoyalJelly,Honey,CharcoalResin,OozeMork,HatefulBlood,Voidplasm,BlobVial,Ectoplasm,ProustitePowder" },
        new[] { "Tall Apothecary Rack", "Feathers,Needle,GreydwarfEye,GiantBloodSack,AskBladder,WolfFang,Carapace,WolfHairBundle,ElakingHairBundle,Chitin,CelestialFeather,MooseSinew,BjornPaw,WolfClaw,MorgenHeart,Bilebag,MorgenSinew,Mandible,SerpentScale,BonemawSerpentScale,FreezeGland,MoleClaws" },
        new[] { "Tall Trophy Hall", "Trophy*" },
        new[] { "Treasure Hoard", "Coins,AncientCoin,Gold" },
        new[] { "Trophy Hall 13x5", "Trophy*" },
    };

    // A store's tag and item type for the index (the section table reads type and tag rules; names do the rest).
    static (string type, string tag) TypeOf(string title)
    {
        if (title.StartsWith("Metal")) return ("Material", "bar");
        if (title == "Ore Bin") return ("Material", "ore");
        if (title == "Meat Rack") return ("Material", "meat");
        if (title == "Produce Crates") return ("Consumable", "produce");
        if (title == "Mead Rack") return ("Consumable", "mead");
        if (title.Contains("Trophy")) return ("Trophy", "x");
        if (title == "Arrow Tubes" || title == "Bolt Crate") return ("Ammo", "x");
        return ("Material", "x");
    }

    // The Storehouse stock: every name its default accept lists give, one stack each (a wildcard's '*' read as "Sample"), each name
    // once (the first store that lists it gives its type and tag).
    public static List<ItemFacts> StorehouseStock()
    {
        var L = new List<ItemFacts>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in Accepts)
        {
            var (type, tag) = TypeOf(r[0]);
            foreach (var raw in r[1].Split(','))
            {
                string n = raw.Trim().Replace("*", "Sample");
                if (n.Length == 0 || !seen.Add(n)) continue;
                var f = new ItemFacts { Prefab = n, Token = "$item_" + n.ToLowerInvariant(), Type = type, Stack = 10, MaxStack = 20, Quality = 1, Skill = "None", Ammo = "" };
                f.Tags.Add(tag); L.Add(f);
            }
        }
        return L;
    }

    public static CabinetMap Lists() => CabinetMap.Build(Accepts.Select(r => new KeyValuePair<string, string>(r[0], r[1])), CabinetFamilies.Preference);

    public sealed class Orphans { public int Kinds, GenericKinds, GenericStacks, Stacks, Modular, Generic, NotShown, Units; public string By, GenericBySection; }

    // The count the round is judged by: kinds and stacks whose cells are on generic shelves (strip boards included), units in use
    // modular against generic, kinds not shown; on the full warehouse.
    public static Orphans Count(List<ItemFacts> items, CabinetMap map) => Count(items, map, false);
    public static Orphans Count(List<ItemFacts> items, CabinetMap map, bool storeUnits)
    {
        var sz = UnitTests.Sizes[2];
        var (s, w, h, d, top) = sz;
        var runs = ShelfLayout.Runs(s, w, h, d);
        var idx = new DisplayIndex(SectionTable.Default()); idx.Rebuild(items);
        float lid = ShelfLayout.LevelY(ShelfLayout.Levels(w, h) - 1) + ShelfLayout.SlotH;
        var mounts = GableMounts.For(s, w, h, d, lid); var segs = RafterPlan.Segments(s, w, h, d, lid); var hooks = HookPlan.Hooks(s, w, h, d, lid);
        var extras = ShownRules.ExtrasFor(true, true, mounts.Count, true, segs.Count, true, hooks.Count, true, true);
        var look = ShownRules.CabinetLookup(true, map, true, true, true, true, R11Tests.AllOn);
        var bay = UnitPlanner.Plan(idx, runs, top, 1, top, look, extras);
        var grid = SectionGrid.Build(runs, w, h);
        var plan = SectionPlanBuild.Plan(idx, grid, look, bay, 1, top, null, storeUnits, map == null ? null : (Func<string, string>)map.For);
        var o = new Orphans { Kinds = idx.Sections.Sum(se => se.Models.Count), Stacks = idx.Stacks, NotShown = plan.NotShownKinds };
        var gen = plan.Units.Where(u => u.SpecId == SectionCatalogue.Generic).SelectMany(u => u.Cells).ToList();
        o.GenericKinds = gen.Select(c => c.Key).Distinct().Count(); o.GenericStacks = gen.Sum(c => c.Stacks);
        o.GenericBySection = string.Join(" ", gen.GroupBy(c => c.SectionId ?? "?").Select(g => (g.Key, n: g.Select(c => c.Key).Distinct().Count())).OrderByDescending(x => x.n).ThenBy(x => x.Key).Select(x => x.Key + "=" + x.n));
        o.Modular = plan.Units.Count(u => u.SpecId != SectionCatalogue.Generic && u.Cells.Count > 0);
        o.Generic = plan.Units.Count(u => u.SpecId == SectionCatalogue.Generic && u.Cells.Count > 0);
        o.Units = plan.Units.Count;
        o.By = string.Join(" ", plan.Units.Where(u => u.SpecId != SectionCatalogue.Generic && u.Cells.Count > 0).GroupBy(u => u.SpecId).OrderBy(g => g.Key).Select(g => g.Key + "=" + g.Count()));
        return o;
    }
    public static string Line(string name, Orphans o)
        => $"{name}: {o.Kinds} kinds / {o.Stacks} stacks; on generic shelves {o.GenericKinds} kinds / {o.GenericStacks} stacks; units in use {o.Modular} modular + {o.Generic} generic; not shown {o.NotShown}; modular by spec: {o.By}; generic kinds by section: {o.GenericBySection}";

    public static IEnumerable<(string name, List<ItemFacts> items, CabinetMap map)> Stocks()
    {
        yield return ("Loose warehouse, our sections", R7Tests.Loose(), null);
        yield return ("Loose warehouse, Storehouse lists", R7Tests.Loose(), Lists());
        yield return ("Storehouse stock, our sections", StorehouseStock(), null);
        yield return ("Storehouse stock, Storehouse lists", StorehouseStock(), Lists());
    }

    public static void Run(Action<bool, string> Check)
    {
        OrphanCount(Check);
        Catalogue(Check);
        Furniture(Check);
        Cells(Check);
        Routing(Check);
        OtherMods(Check);
        After(Check);
        Deposits(Check);
        Probe(Check);
        Survivors(Check);
        StatLine(Check);
        Switch(Check);
        NeverWorse(Check);
    }

    static readonly string[] Samples = { "SurtlingCore", "Feathers", "GreydwarfEye", "WolfFang", "Tar", "Honey", "BoneFragments", "Coal", "IronNails", "LinenThread", "ArrowWood", "BoltIron", "BombOoze", "TrophyDeer", "Coins", "Ruby", "HelmetBronze", "Bronze", "Hammer", "MeadTasty", "BarleyFlour", "Mod_X_Thing" };

    // Step 3: the catalogue of the new units: one per store that had no analog, ids distinct from every existing id, drawn only in
    // section mode (not in the bay planner's catalogue), each spec's levels inside its own sections, floor units the heavy ones.
    static void Catalogue(Action<bool, string> Check)
    {
        var ids = StoreUnits.Specs.Select(x => x.Id).ToList();
        var old = SectionCatalogue.Round11.Select(x => x.Id).Concat(UnitTypes.All.Select(t => t.Id)).Concat(UnitTypes.SectionOnly.Select(t => t.Id)).ToList();
        Check(ids.Count == 19 && ids.Distinct().Count() == 19 && !ids.Intersect(old).Any() && StoreUnits.Types.Select(t => t.Id).OrderBy(x => x).SequenceEqual(ids.OrderBy(x => x)),
            $"RULE store units: 19 units ({string.Join(" ", ids)}), ids new, a type for each spec");
        Check(SectionCatalogue.All.Length == SectionCatalogue.Round11.Length + 19 + WornUnits.Specs.Length + 1 && SectionCatalogue.All.Last().Id == SectionCatalogue.Pigeonholes && SectionCatalogue.Round11.Length == 17 && SectionCatalogue.All.Take(17).SequenceEqual(SectionCatalogue.Round11),
            "RULE store units: the catalogue is round 11's seventeen, unchanged and first, then the nineteen, then the worn units, then the pigeonholes");
        Check(StoreUnits.Types.All(t => !UnitTypes.All.Contains(t) && UnitTypes.Get(t.Id) == t && UnitTypes.IsCabinet(t.Id) && StoreUnits.IsArrange(t.Arrange)),
            "RULE store units: found by id, cabinets, never in the bay planner's catalogue (the switch off is round 10's plan), each with its own arrangement");
        UnitSpec G(string id) => SectionCatalogue.Get(id);
        Check(new[] { StoreUnits.Ossuary, StoreUnits.Bunker, StoreUnits.Cooper, StoreUnits.Fletcher, StoreUnits.Hoard, StoreUnits.Pallet }.All(id => G(id).FloorOnly)
            && new[] { StoreUnits.Ember, StoreUnits.Apothecary, StoreUnits.Brewer, StoreUnits.Pantry, StoreUnits.ArmourCab, StoreUnits.ClothRack }.All(id => G(id).Tall == 2 && G(id).Wide == 1)
            && G(StoreUnits.TrophyBoard).Wide == 2 && G(StoreUnits.TrophyBoard).Tall == 2,
            "RULE store units: bins, bunker, barrels, coffer and pallet on the floor row; the cabinets and racks 1 wide x 2 tall; the trophy board 2 x 2");
        Check(StoreUnits.Specs.All(x => x.Lift + (x.Levels - 1) * x.Pitch + x.SlotH <= x.Tall * SectionGrid.SectionH + 1e-4f && x.Cells > 0 && x.StacksPerCell > 0),
            "RULE store units: every spec's levels inside its own sections, with capacity");
    }

    // The furniture signature of one metre of a unit on a back run of the warehouse: (part, size to the centimetre) sorted.
    static string Sig(string drawId, out float height, out List<PartBox> parts)
    {
        var sz = UnitTests.Sizes[2]; var runs = ShelfLayout.Runs(sz.s, sz.w, sz.h, sz.d); var g = SectionGrid.Build(runs, sz.w, sz.h);
        var spec = SectionCatalogue.All.First(x => x.Draw == drawId);
        var sec = g.Sections.First(x => !x.Outside && x.Row == 0 && g.Fits(x.RunIndex, x.Col, 0, spec.Wide, spec.Tall));
        var u = SectionCatalogue.UnitRun(spec, runs[sec.RunIndex], sec);
        parts = UnitTypes.BayParts(UnitTypes.Get(spec.Draw), u, 0, Layout.StyleOf(sz.s));
        height = parts.Count == 0 ? 0f : parts.Max(q => q.Cy + q.Sy / 2f) - (sec.Cy - sec.Sy / 2f);
        return string.Join(";", parts.Select(q => q.Name + ":" + Math.Round(q.Sx, 2) + "x" + Math.Round(q.Sy, 2) + "x" + Math.Round(q.Sz, 2)).OrderBy(x => x, StringComparer.Ordinal));
    }

    // Step 3: each new unit reads as a DIFFERENT piece of furniture: its furniture signature differs from every other unit's and from
    // the generic shelf's, and from its catalogue neighbours it differs in height or in material (part names), not only in goods.
    static void Furniture(Action<bool, string> Check)
    {
        var sigs = new Dictionary<string, (string sig, float h, HashSet<string> names)>();
        foreach (var spec in SectionCatalogue.All)
        {
            if (sigs.ContainsKey(spec.Draw)) continue;
            var sg = Sig(spec.Draw, out float h, out var parts);
            sigs[spec.Draw] = (sg, h, new HashSet<string>(parts.Select(q => q.Name)));
        }
        string clash = null;
        foreach (var a in StoreUnits.Types) foreach (var b in sigs) if (b.Key != a.Id && b.Value.sig == sigs[a.Id].sig) clash = clash ?? a.Id + "=" + b.Key;
        Check(clash == null, $"RULE store units: every new unit's furniture differs from every other unit's and the generic shelf's ({clash ?? "none alike"})");
        Check(StoreUnits.Types.All(t => sigs[t.Id].sig.Length > 0 && sigs[t.Id].names.All(n => Layout.Parts.Contains(n))), "RULE store units: furniture of vanilla parts only (Layout.Parts), none empty");
        // Silhouette: height (to 5 cm) or materials differ from the generic shelf for every unit.
        var gen = sigs[UnitTypes.Shelf];
        Check(StoreUnits.Types.All(t => Math.Abs(sigs[t.Id].h - gen.h) > 0.05f || !sigs[t.Id].names.SetEquals(gen.names) || sigs[t.Id].sig.Split(';').Length != gen.sig.Split(';').Length),
            "RULE store units: each differs from the generic shelf in height, material or part count");
        Check(sigs[StoreUnits.Ember].names.Contains(StoreUnits.Iron) && sigs[StoreUnits.Ossuary].names.Contains(StoreUnits.Stone) && sigs[StoreUnits.Hoard].names.Contains(StoreUnits.IronBeam),
            "RULE store units: the ember cabinet is iron-framed, the ossuary stands on stone, the coffer is iron-banded");
        System.Console.WriteLine("  store unit furniture (parts a metre, height m): " + string.Join(" ", StoreUnits.Types.Select(t => $"{t.Id}={sigs[t.Id].sig.Split(';').Length}/{sigs[t.Id].h:F2}")));
    }

    // Step 3: every vessel part and copy of every new unit, over every cell of a unit on every run of the three sizes, for several kinds
    // and copy counts: inside its cell (a cubby's door or a drawer may stand out of the front by StoreUnits.OutMax); never a uniform
    // grid (two kinds in the same cell sit differently); deterministic (the same seed, the same boxes).
    static void Cells(Action<bool, string> Check)
    {
        bool inside = true, varied = true, same = true; string why = null, whyV = null; int cases = 0;
        foreach (var sz in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(sz.s, sz.w, sz.h, sz.d); var g = SectionGrid.Build(runs, sz.w, sz.h);
            foreach (var spec in StoreUnits.Specs)
                foreach (var sec in g.Sections.Where(x => g.Fits(x.RunIndex, x.Col, x.Row, spec.Wide, spec.Tall) && (!spec.FloorOnly || x.Floor)).Take(6))
                {
                    var u = SectionCatalogue.UnitRun(spec, runs[sec.RunIndex], sec); var t = UnitTypes.Get(spec.Draw);
                    var rl = new List<Rack> { u }; var places = ShelfLayout.Places(rl); var infos = ShelfLayout.BayInfos(rl);
                    foreach (var info in infos)
                        for (int cell = 0; cell < u.Levels * t.CellsPerLevel; cell++)
                        {
                            var p = ShelfLayout.CellPlace(places, info, t.CellsPerLevel, cell, t.CellFillH);
                            bool ax = CabinetArrange.RunAlongX(p.Yaw);
                            foreach (var pre in Samples)
                                foreach (int n in new[] { 1, 3, 8 })
                                {
                                    uint seed = ScrollRack.Seed(pre, info.Bay, cell);
                                    var ves = StoreUnits.Vessel(t.Id, pre, p.Sx, p.Sy, p.Sz, p.Yaw, seed);
                                    var cps = StoreUnits.Copies(t.Id, pre, n, p.Sx, p.Sy, p.Sz, p.Yaw, seed);
                                    cases++;
                                    float outA = t.Id == StoreUnits.Ember || t.Id == StoreUnits.Smith ? StoreUnits.OutMax + 1e-3f : 1e-3f;
                                    foreach (var b in ves.Select(q => (q.Cx, q.Cy, q.Cz, q.Sx, q.Sy, q.Sz)).Concat(cps.Select(q => (q.Cx, q.Cy, q.Cz, q.Sx, q.Sy, q.Sz))))
                                    {
                                        float along = ax ? b.Cx : b.Cz, sa = ax ? b.Sx : b.Sz, acr = ax ? b.Cz : b.Cx, sc = ax ? b.Sz : b.Sx;
                                        float len = ax ? p.Sx : p.Sz, dep = ax ? p.Sz : p.Sx;
                                        if (Math.Abs(along) + sa / 2f > len / 2f + 1e-3f || Math.Abs(acr) + sc / 2f > dep / 2f + outA || b.Cy - b.Sy / 2f < -p.Sy / 2f - 1e-3f || b.Cy + b.Sy / 2f > p.Sy / 2f + 1e-3f || sa <= 0f || b.Sy <= 0f || sc <= 0f)
                                        { inside = false; why = why ?? $"{sz.s} {t.Id} cell {cell} {pre} n={n}: box c({b.Cx:F2},{b.Cy:F2},{b.Cz:F2}) s({b.Sx:F2},{b.Sy:F2},{b.Sz:F2}) in cell {p.Sx:F2}x{p.Sy:F2}x{p.Sz:F2}"; }
                                    }
                                    if (cps.Count == 0) { inside = false; why = why ?? $"{t.Id} no copies for n={n}"; }
                                    var again = StoreUnits.Copies(t.Id, pre, n, p.Sx, p.Sy, p.Sz, p.Yaw, seed);
                                    if (!again.Select(q => (q.Cx, q.Cy, q.Cz, q.Yaw)).SequenceEqual(cps.Select(q => (q.Cx, q.Cy, q.Cz, q.Yaw)))) same = false;
                                }
                            if (t.Id != StoreUnits.TrophyBoard && t.Id != StoreUnits.Pallet)
                            {
                                var a = StoreUnits.Copies(t.Id, "KindA", 4, p.Sx, p.Sy, p.Sz, p.Yaw, ScrollRack.Seed("KindA", info.Bay, cell));
                                var b2 = StoreUnits.Copies(t.Id, "KindB", 4, p.Sx, p.Sy, p.Sz, p.Yaw, ScrollRack.Seed("KindB", info.Bay, cell));
                                if (a.Select(q => (q.Cx, q.Cz, q.Yaw)).SequenceEqual(b2.Select(q => (q.Cx, q.Cz, q.Yaw)))) { varied = false; whyV = whyV ?? $"{sz.s} {t.Id} cell {cell}: two kinds alike"; }
                            }
                        }
                }
        }
        Check(inside, $"RULE store units: every vessel part and copy inside its cell (doors and drawers out of the front by at most {StoreUnits.OutMax} m), at least one copy ({cases} cases; {why ?? "ok"})");
        Check(varied, $"RULE store units: never a uniform grid: two kinds in the same cell sit differently ({whyV ?? "ok"})");
        Check(same, "RULE store units: deterministic: the same kind and place give the same boxes");
        // Seeds swept on short cells (a vessel near the cell's height): the heap at its mouth never pokes out of the top; heap copies
        // are turned and tipped (a settled heap, not rows of copies all square to the run).
        bool capped = true, turned = true;
        foreach (var id in new[] { StoreUnits.Cooper, StoreUnits.Apothecary, StoreUnits.Pantry })
            foreach (float sy in new[] { 0.30f, 0.45f, 0.6f, 0.77f })
                for (uint k = 0; k < 400; k++)
                {
                    uint seed = k * 2654435761u + 17;
                    foreach (var pre in new[] { "Tar", "Honey", "ProustitePowder", "GreydwarfEye", "Chitin", "BarleyFlour" })
                        foreach (var q in StoreUnits.Copies(id, pre, 8, 1f, sy, 0.7f, 0f, seed)) if (q.Cy + q.Sy / 2f > sy / 2f + 1e-3f) capped = false;
                }
        foreach (var id in new[] { StoreUnits.Ossuary, StoreUnits.Bunker, StoreUnits.Ember, StoreUnits.Hoard })
        {
            var h = StoreUnits.Copies(id, "BoneFragments", 8, 0.33f, 0.7f, 0.7f, 0f, 99u);
            if (h.Select(q => Math.Round(q.Yaw)).Distinct().Count() < 4 || h.All(q => q.Tilt == 0f)) turned = false;
        }
        Check(capped, "RULE store units: a heap at a vessel's mouth never pokes out of the cell's top (short cells, 400 seeds)");
        Check(turned, "RULE store units: heap copies are turned (at least four different turns in eight) and tipped, never square in rows");
        // A drawer is never shut and never past OutMax; an ember door likewise.
        Check(Enumerable.Range(0, 200).All(i => { float o = StoreUnits.Pulled((uint)(i * 2654435761u)); return o >= 0.05f && o <= StoreUnits.OutMax + 1e-5f; }), $"RULE smith's drawers and ember doors: pulled out 0.05..{StoreUnits.OutMax} m, never shut");
        // Vessels by what the kind is.
        Check(StoreUnits.VesselFor(StoreUnits.Apothecary, "Feathers") == StoreUnits.VesselKind.Hook && StoreUnits.VesselFor(StoreUnits.Apothecary, "GreydwarfEye") == StoreUnits.VesselKind.Jar
            && StoreUnits.VesselFor(StoreUnits.Apothecary, "Chitin") != StoreUnits.VesselKind.Hook && StoreUnits.VesselFor(StoreUnits.Cooper, "Tar") == StoreUnits.VesselKind.Barrel
            && StoreUnits.VesselFor(StoreUnits.Cooper, "Honey") == StoreUnits.VesselKind.Keg && StoreUnits.VesselFor(StoreUnits.Cooper, "Guck") == StoreUnits.VesselKind.Barrel && StoreUnits.VesselFor(StoreUnits.Cooper, "ProustitePowder") == StoreUnits.VesselKind.Tub,
            "RULE vessels: feathers on a hook, eyes in a jar, chitin in a crock or basket; tar and guck in a barrel, honey in a keg, a powder in a tub");
    }

    // Step 3/4: routing. Each store title -> its unit; our sections -> the units; name patterns within a section and for catch-all
    // kinds; the kept routes (scrolls, weapons, garments, bars that are not bulk) unchanged; nothing routed without a prefab.
    static void Routing(Action<bool, string> Check)
    {
        string R(string sec, string pre, string store = null, string cab = null, int stacks = 1) => StoreUnits.Route(sec, pre, store, cab, stacks);
        // Every one of the other mod's 30 config titles with an accept list maps to a unit we draw (ours or a round-11 one).
        var unmapped = Accepts.Select(r => r[0]).Where(t => StoreUnits.ForTitle(t) == null && CabinetFamilies.ForTitle(t) == null).ToList();
        Check(unmapped.Count == 0, $"RULE routing: every store title with an accept list has an analog unit ({(unmapped.Count == 0 ? "all 30" : string.Join(", ", unmapped))})");
        Check(R("glowing", "SurtlingCore") == StoreUnits.Ember && R("apothecary", "Feathers") == StoreUnits.Apothecary && R("bones", "BoneFragments") == StoreUnits.Ossuary && R("stone", "Coal") == StoreUnits.Bunker
            && R("goo", "Tar") == StoreUnits.Cooper && R("meads", "MeadTasty", cab: CabinetFamilies.MeadRack) == StoreUnits.Brewer && R("pantry", "BarleyFlour") == StoreUnits.Pantry && R("bombs", "BombOoze") == StoreUnits.BombCrate
            && R("trophies", "TrophyDeer") == StoreUnits.TrophyBoard && R("tools", "Hammer") == StoreUnits.ToolWall,
            "RULE routing by section: glowing -> ember, apothecary -> apothecary, bones -> ossuary, stone -> bunker, goo -> cooper, meads -> brewer, pantry -> pantry, bombs -> bomb crate, trophies -> trophy board, tools -> tool wall");
        Check(R("hides", "LinenThread", cab: CabinetFamilies.HideRack) == StoreUnits.ClothRack && R("hides", "DeerHide", cab: CabinetFamilies.HideRack) == null
            && R("ammo", "BoltIron", cab: CabinetFamilies.QuiverShelf) == StoreUnits.BoltCrate && R("ammo", "ArrowFlint", cab: CabinetFamilies.QuiverShelf) == StoreUnits.Fletcher
            && R("valuables", "Coins", cab: CabinetFamilies.Tray) == StoreUnits.Hoard && R("valuables", "Ruby", cab: CabinetFamilies.Tray) == StoreUnits.Casket
            && R("metal", "IronNails", cab: CabinetFamilies.MetalRack) == StoreUnits.Smith && R("metal", "Bronze", cab: CabinetFamilies.MetalRack, stacks: 2) == null && R("metal", "Bronze", cab: CabinetFamilies.MetalRack, stacks: 20) == StoreUnits.Pallet
            && R("armour", "HelmetBronze", cab: CabinetFamilies.ArmourRack) == StoreUnits.ArmourCab && R("armour", "ArmorBronzeChest", cab: CabinetFamilies.ArmourRack) == null,
            "RULE routing within a section: cloth -> cloth rack (hides stay), bolts -> bolt crate and arrows -> barrels, coins -> coffer and gems -> casket, smith's parts -> drawers, bulk bars -> pallet, helmets -> armour cabinet (garments stay on the dresser)");
        Check(R("modded", "VC_TrollBone") == StoreUnits.Ossuary && R("materials", "PT_FrostCore") == StoreUnits.Ember && R("modded", "FairySilk_RtD") == StoreUnits.ClothRack && R("modded", "FittingsIron_DO") == StoreUnits.Smith
            && R("other", "PineResin_X") == StoreUnits.Cooper && R("other", "WoodResined_DO") == CabinetFamilies.TimberCrib && R("modded", "FaeTrophyWolf_RtD") == StoreUnits.TrophyBoard && R("modded", "PT_HallRoom_BossRoom_Swamp") == null && R("modded", "Item_GoldBar_RtD") == CabinetFamilies.BarPile
            && R("modded", "MeadowsToken_RtD") == StoreUnits.IdolCab && R("modded", "Upgrader1Armor") == StoreUnits.IdolCab && R("materials", "PT_MirrorTotem") == StoreUnits.IdolCab && R("materials", "TotemPoleMap") == null,
            "RULE routing of other mods' kinds by name in the catch-all sections (bone, core, silk, fittings, resin, trophy); a modded bar no list names takes the bar pile; hall rooms stay as they were; idols, totems and tokens take the idol cabinet");
        Check(R("stone", "Coal", "Ember Cabinet") == StoreUnits.Ember && R("modded", "Anything", "Coopers Row") == StoreUnits.Cooper && R("modded", "X", "Smiths Drawers") == StoreUnits.Smith && R("x", "X", "Jewellers Casket") == StoreUnits.Casket,
            "RULE routing: the other mod's store, when its lists name the kind, decides first (config titles without apostrophes)");
        Check(R("modded", "PT_BombTar") == null && R("modded", "Map_BoneIsland") == null && R("materials", "Item_CoreBar") == CabinetFamilies.BarPile && R("modded", "PT_HallRoom_Ossuary_Bone") == null,
            "RULE routing: a catch-all name that also says bomb, map, bar or hall room is not taken by a store unit's pattern (a bar takes the bar pile)");
        Check(StoreUnits.Specs.All(x => SectionCatalogue.SpecFor(x.Id, 3, 3) == x.Id && SectionCatalogue.SpecFor(x.Id, 1, 200) == x.Id), "RULE routing: a store unit's id is its own spec (the packer groups by it), small family or bulk");
        Check(R("other", "PT_EnchantScroll", cab: CabinetFamilies.ScrollRack) == null && R("onehanded", "SwordBronze", cab: CabinetFamilies.WeaponRack) == null && R("glowing", null) == null && R("nosuch", "Thing") == null,
            "RULE routing: scrolls and weapons keep their units; no prefab or no rule -> unchanged");
    }

    // Step 4: items from other mods. A kind no accept list names, while the lists are installed: our section route (a bar the bar pile,
    // meat the larder, ore the bin); a catch-all kind with no plain name stays generic.
    static void OtherMods(Action<bool, string> Check)
    {
        string R(string sec, string pre, string cab = null, int stacks = 1) => StoreUnits.Route(sec, pre, null, cab, stacks);
        Check(R("metal", "Item_ZincBar_RtD") == CabinetFamilies.BarPile && R("metal", "PT_AlloyWarSteel", null, 12) == StoreUnits.Pallet && R("meat", "VC_TrollMeat") == CabinetFamilies.Larder && R("ore", "Item_ZincOre_RtD") == CabinetFamilies.OreBin
            && R("wood", "CinderWood_RtD") == CabinetFamilies.TimberCrib && R("onehanded", "SwampSword_RtD") == null && R("materials", "Mat001") == null,
            "RULE other mods' kinds no list names: our section's unit (bars to the bar pile or the pallet, meat to the larder, ore to the bin, wood to the crib); weapons keep the stand's own route; nameless catch-all kinds stay generic");
        // The two stocks with the lists installed: every Loose bar has a unit.
        var o = Count(R7Tests.Loose(), Lists(), true);
        Check(o.GenericBySection.Split(' ').All(x => !x.StartsWith("metal=")), $"RULE with the other mod's lists: no bar left on a generic shelf ({o.GenericBySection})");
    }

    // Step 5: the orphan count AFTER (store units on) beside BEFORE (off, round 11), on both stocks with both routes, and the frame cost
    // of the full warehouse (furniture parts, cell parts, copies, as R11Tests counts them) before and after.
    static void After(Action<bool, string> Check)
    {
        foreach (var (name, items, map) in Stocks())
        {
            var b = Count(items, map, false); var a = Count(items, map, true);
            // The Loose fixture's own-sections case had only nameless kinds left on generic shelves before (40 "Mat###" materials and
            // a saddle: nothing in the name says what they are), so there it must not get worse; everywhere else it must improve.
            bool nameless = b.GenericBySection == "materials=40 utility=1";
            Check(nameless ? a.GenericKinds <= b.GenericKinds && a.Generic <= b.Generic && a.NotShown <= b.NotShown : a.GenericKinds < b.GenericKinds && a.NotShown <= b.NotShown && a.Generic < b.Generic, $"RULE orphans ({name}): fewer kinds on generic shelves (or, where only nameless kinds were there, no more) ({b.GenericKinds} -> {a.GenericKinds}), fewer generic units in use ({b.Generic} -> {a.Generic}), none more not shown ({b.NotShown} -> {a.NotShown})");
        }
        var so = Count(StorehouseStock(), Lists(), true);
        Check(so.GenericKinds <= 2, $"RULE orphans (Storehouse stock, lists installed): at most 2 kinds on generic shelves ({so.GenericKinds})");
        foreach (var (name, items) in new[] { ("Loose", R7Tests.Loose()), ("Storehouse stock", StorehouseStock()) })
        {
            var sz = UnitTests.Sizes[2];
            var (cb, cbN) = Frame(items, false); var (ca, caN) = Frame(items, true);
            int rb = cb.parts + cb.cellParts + cb.copies, ra = ca.parts + ca.cellParts + ca.copies;
            System.Console.WriteLine($"  FRAME full warehouse ({name}), round 11 -> round 12: furniture {cb.parts} -> {ca.parts}, cell parts {cb.cellParts} -> {ca.cellParts}, copies {cb.copies} -> {ca.copies}; renderers (floor, lamps aside) {rb} -> {ra} ({(ra - rb) * 100.0 / Math.Max(1, rb):F1} %); units in use {cbN} -> {caN}");
            Check(ra <= rb * 1.35, $"RULE frame cost ({name}): store units draw at most 35 % more renderers than round 11's sections ({rb} -> {ra})");
        }
    }
    static ((int parts, int cellParts, int copies) c, int units) Frame(List<ItemFacts> items, bool on)
    {
        var sz = UnitTests.Sizes[2]; var (s, w, h, d, top) = sz;
        var runs = ShelfLayout.Runs(s, w, h, d);
        var idx = new DisplayIndex(SectionTable.Default()); idx.Rebuild(items);
        float lid = ShelfLayout.LevelY(ShelfLayout.Levels(w, h) - 1) + ShelfLayout.SlotH;
        var extras = ShownRules.ExtrasFor(true, true, GableMounts.For(s, w, h, d, lid).Count, true, RafterPlan.Segments(s, w, h, d, lid).Count, true, HookPlan.Hooks(s, w, h, d, lid).Count, true, true);
        var look = ShownRules.CabinetLookup(true, null, true, true, true, true, R11Tests.AllOn);
        var bay = UnitPlanner.Plan(idx, runs, top, 1, top, look, extras);
        var plan = SectionPlanBuild.Plan(idx, SectionGrid.Build(runs, w, h), look, bay, 1, top, null, on, null);
        return (R11Tests.SectionCountsOf(plan, s), plan.UnitsUsed);
    }

    // Step 6a: a DEPOSIT keeps every placed unit where it stands. Over the Loose warehouse (and a crowded Variety one), deposits of 12
    // stacks of kinds drawn from a mixed pool (seeded, 30 trials each): every non-generic unit of the plan before is found after at the
    // same place with the same spec and ordinal; units may only be added. Bound stated: a deposit moves 0 placed units and adds at most
    // as many as its new families need; a repack that removes stock may remove that stock's units and nothing else moves.
    public static List<ItemFacts> Pool()
    {
        var L = new List<ItemFacts>();
        foreach (var x in StorehouseStock()) L.Add(x);
        foreach (var x in UnitTests.Mixed(200)) L.Add(x);
        for (int i = 0; i < 40; i++) L.Add(new ItemFacts { Prefab = "ModThing" + i, Token = "$m" + i, Type = i % 3 == 0 ? "Material" : i % 3 == 1 ? "Consumable" : "Misc", Stack = 5, MaxStack = 20, Skill = "None", Ammo = "" });
        return L;
    }
    static int Moved(SectionPlan a, SectionPlan b)
        => a.Units.Count(u => u.SpecId != SectionCatalogue.Generic && !b.Units.Any(v => v.SpecId == u.SpecId && v.Ordinal == u.Ordinal && v.PlaceKey == u.PlaceKey));
    static void Deposits(Action<bool, string> Check)
    {
        var sz = UnitTests.Sizes[2]; var pool = Pool();
        foreach (var (name, stock) in new[] { ("Loose", R7Tests.Loose()), ("Loose + Storehouse stock", R7Tests.Loose().Concat(StorehouseStock()).ToList()), ("crowded: Loose + Storehouse stock + Mixed 900", R7Tests.Loose().Concat(StorehouseStock()).Concat(UnitTests.Mixed(900)).ToList()) })
        {
            int worst = 0, fresh = 0, trials = 0, worseShown = 0, lifted = 0; string first = null;
            var p0 = Plan(stock, null);
            for (int t = 0; t < 30; t++)
            {
                var rng = new Random(4242 + t);
                var dep = stock.ToList();
                for (int k = 0; k < 12; k++) { var x = pool[rng.Next(pool.Count)]; dep.Add(new ItemFacts { Prefab = x.Prefab, Token = x.Token, Type = x.Type, Stack = x.Stack, MaxStack = x.MaxStack, Skill = "None", Ammo = "", Tags = new HashSet<string>(x.Tags) }); }
                var p1 = Plan(dep, p0);
                int m = R21Tests.MovedElse(p0, p1); trials++; if (Moved(p0, p1) > 0) lifted++;
                if (p1.Fresh) fresh++;
                if (p1.NotShownKinds > Plan(dep, null).NotShownKinds) worseShown++;
                if (m > worst) { worst = m; first = first ?? $"trial {t}: {m} placed units moved (fresh {p1.Fresh})"; }
            }
            System.Console.WriteLine($"  DEPOSITS {name} (density {p0.Density}, {p0.UnitsUsed} units in use): {trials} deposits of 12 stacks, placed units moved at most {worst}, packed afresh {fresh}, more not shown than a fresh pack {worseShown}");
            Check(worst == 0 && fresh == 0, $"RULE deposit ({name}): a 12-stack deposit never packs afresh and moves no placed unit, but for a family that would else stand in two places, with at most one other ({first ?? "no other moved"}; fresh {fresh}, a family lifted in {lifted} of {trials})");
            Check(worseShown == 0, $"RULE deposit ({name}): keeping the units never leaves more kinds unshown than a fresh pack would ({worseShown} of {trials})");
        }
    }
    static SectionPlan Plan(List<ItemFacts> items, SectionPlan prev)
    {
        var (s, w, h, d, top) = UnitTests.Sizes[2];
        var runs = ShelfLayout.Runs(s, w, h, d);
        var idx = new DisplayIndex(SectionTable.Default()); idx.Rebuild(items);
        float lid = ShelfLayout.LevelY(ShelfLayout.Levels(w, h) - 1) + ShelfLayout.SlotH;
        var extras = ShownRules.ExtrasFor(true, true, GableMounts.For(s, w, h, d, lid).Count, true, RafterPlan.Segments(s, w, h, d, lid).Count, true, HookPlan.Hooks(s, w, h, d, lid).Count, true, true);
        var look = ShownRules.CabinetLookup(true, null, true, true, true, true, R11Tests.AllOn);
        var bay = UnitPlanner.Plan(idx, runs, top, 1, top, look, extras);
        return SectionPlanBuild.Plan(idx, prev != null ? prev.Grid : SectionGrid.Build(runs, w, h), look, bay, 1, top, prev, true, null);
    }

    // Deposits on CROWDED stocks (888 to 2,221 stacks, density 1 to 16, every section taken), 20 seeded 12-stack deposits each: no
    // placed unit moves. Found by this probe before the fix: a crowded plan gave a new family a unit by taking one from a family that
    // still needed it (up to 2 moved), and a deposit that tipped the food family over the small-family line swapped all its food boards
    // for larder shelves (6 to 17 moved). Fixed: a group keeps the units it had first (Allocate `had`), and a family's second choice
    // is kept unless the other needs under half the units (AltKeep).
    static void Probe(Action<bool, string> Check)
    {
        var pool = Pool();
        foreach (int n in new[] { 300, 500, 700, 900, 1100, 1300 })
        {
            var stock = R7Tests.Loose().Concat(StorehouseStock()).Concat(UnitTests.Mixed(n)).Concat(UnitTests.Variety(n / 3)).ToList();
            var p0 = Plan(stock, null);
            int worst = 0, fresh = 0, dens = 0, removedOnly = 0;
            for (int t = 0; t < 20; t++)
            {
                var rng = new Random(77 + t); var dep = stock.ToList();
                for (int k = 0; k < 12; k++) { var x = pool[rng.Next(pool.Count)]; dep.Add(new ItemFacts { Prefab = x.Prefab, Token = x.Token, Type = x.Type, Stack = x.Stack, MaxStack = x.MaxStack, Skill = "None", Ammo = "", Tags = new HashSet<string>(x.Tags) }); }
                var p1 = Plan(dep, p0);
                int m = Moved(p0, p1); worst = Math.Max(worst, m); if (p1.Fresh) fresh++; if (p1.Density != p0.Density) dens++;
                if (m > 0 && !p1.Fresh) removedOnly++;
            }
            System.Console.WriteLine($"  PROBE n={n}: {stock.Count} stacks density {p0.Density}, {p0.UnitsUsed}/{p0.Units.Count} units; worst moved {worst}, fresh {fresh}, density changed {dens}, moved without fresh {removedOnly}");
            Check(worst == 0 && fresh == 0, $"RULE deposit (crowded, {stock.Count} stacks, density {p0.Density}): 20 deposits of 12 stacks move no placed unit (worst {worst}, fresh {fresh})");
        }
    }

    // Step 6b: tests for the surviving mutants of the round-11 review (J7, J8, J10), and the R13 surplus rule.
    static PackKind K(string key, string cab, int stacks) => new PackKind { Key = key, Prefab = key, SectionId = "x", Cabinet = cab, Stacks = stacks, Fullness = 1f };
    static void Survivors(Action<bool, string> Check)
    {
        var (s, w, h, d, top) = UnitTests.Sizes[2];
        var runs = ShelfLayout.Runs(s, w, h, d); var grid = SectionGrid.Build(runs, w, h);
        // J7: the model cap is honoured inside a unit's cells: with a cap of N models the plan draws at most N, and the cap is spent.
        var many = Enumerable.Range(0, 60).Select(i => K("Bar" + i.ToString("D2"), CabinetFamilies.BarPile, 6)).ToList();
        foreach (int cap in new[] { 7, 23, 50 })
        {
            var p = SectionPacker.Pack(grid, many, 1, cap);
            Check(p.ModelCount <= cap && p.ModelCount >= cap - 4, $"RULE J7 model cap inside units: cap {cap} -> {p.ModelCount} models drawn (never over the cap, the cap spent)");
        }
        // J8 (and R13): a group whose stock shrinks loses its surplus units on the repack: kept units never exceed the group's need,
        // the highest ordinals go first, and the lower ones stay where they stood.
        var big = Enumerable.Range(0, 30).Select(i => K("Ore" + i.ToString("D2"), CabinetFamilies.OreBin, 8)).ToList();
        var p0 = SectionPacker.Pack(grid, big, 1, 2400);
        var small = big.Take(3).ToList();
        var p1 = SectionPacker.Pack(grid, small, 1, 2400, p0);
        int need = SectionPacker.Units(SectionCatalogue.Get(SectionCatalogue.OreBin), 3, 24, 1);
        var b0 = p0.OfSpec(SectionCatalogue.OreBin).ToList(); var b1 = p1.OfSpec(SectionCatalogue.OreBin).ToList();
        Check(b0.Count > need && b1.Count == need && b1.All(u => u.Ordinal < need && b0.Any(v => v.Ordinal == u.Ordinal && v.PlaceKey == u.PlaceKey)),
            $"RULE J8 surplus units removed: a family that shrinks from {b0.Count} bins to a need of {need} keeps only ordinals 0..{need - 1}, where they stood ({b1.Count} kept)");
        // J10: the outside-preferring units (crib, ore bin) take the lean-to runs first while there is room outside.
        var wood = new List<PackKind> { K("Wood", CabinetFamilies.TimberCrib, 8), K("CopperOre", CabinetFamilies.OreBin, 8), K("TinOre", CabinetFamilies.OreBin, 8) };
        var pw = SectionPacker.Pack(grid, wood, 1, 2400);
        bool outside = pw.Units.Where(u => u.SpecId == SectionCatalogue.TimberCrib || u.SpecId == SectionCatalogue.OreBin).All(u => grid.Runs[u.Run].Outside);
        bool anyOutside = grid.Runs.Any(r => r.Outside);
        Check(anyOutside ? outside : true, $"RULE J10 crib and bins under the lean-tos first: {pw.Units.Count(u => u.SpecId == SectionCatalogue.TimberCrib || u.SpecId == SectionCatalogue.OreBin)} placed, all outside: {outside} (lean-tos on this size: {anyOutside})");
        // On a size whose lean-tos are present (storehouse) too.
        var (s2, w2, h2, d2, _) = UnitTests.Sizes[1]; var g2 = SectionGrid.Build(ShelfLayout.Runs(s2, w2, h2, d2), w2, h2);
        var pw2 = SectionPacker.Pack(g2, wood, 1, 1200);
        Check(g2.Runs.Any(r => r.Outside) && pw2.Units.Where(u => u.SpecId == SectionCatalogue.TimberCrib || u.SpecId == SectionCatalogue.OreBin).All(u => g2.Runs[u.Run].Outside), "RULE J10 (storehouse): crib and bins under the lean-tos");
    }

    // Step 6c: sstruct_stat speaks of units in section mode (a source read, as the earlier rounds pin their glue): the section line
    // when the presenter has a section plan, the bays' line only otherwise; the presenter's section line names modular and generic units.
    static void StatLine(Action<bool, string> Check)
    {
        string cmd = System.IO.File.ReadAllText(R4Tests.Src("Commands.cs")), pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        int a = cmd.IndexOf("else if (pr.Sections != null) Dev.Say(context, \"sstruct_stat: \" + pr.SectionStatLine("), b = cmd.IndexOf("else Dev.Say(context, \"sstruct_stat: \" + pr.StatLine(");
        Check(a > 0 && b > a, "RULE sstruct_stat: in section mode the section line (units, modular and generic) is printed before the bays' line is considered");
        Check(pres.Contains("public SectionPlan Sections => shownSections;") && pres.Contains("modular, {plan.Units.Count(u => u.SpecId == SectionCatalogue.Generic && u.Cells.Count > 0)} generic in use"), "RULE sstruct_stat: the section line comes from the drawn section plan and names modular and generic units");
    }

    // The switch: Store units OFF gives round 11's section plan exactly (the old Kinds path), unit for unit; the presenter reads the
    // switch and the other mod's lists for the route, and the switch is in the redraw key.
    static void Switch(Action<bool, string> Check)
    {
        foreach (var items in new[] { R7Tests.Loose(), StorehouseStock(), UnitTests.Variety(2400) })
        {
            var (s, w, h, d, top) = UnitTests.Sizes[2];
            var runs = ShelfLayout.Runs(s, w, h, d); var idx = new DisplayIndex(SectionTable.Default()); idx.Rebuild(items);
            var look = ShownRules.CabinetLookup(true, null, true, true, true, true, R11Tests.AllOn);
            var bay = UnitPlanner.Plan(idx, runs, top, 1, top, look);
            var g = SectionGrid.Build(runs, w, h);
            var a = SectionPlanBuild.Plan(idx, g, look, bay, 1, top);
            var b = SectionPlanBuild.Plan(idx, g, look, bay, 1, top, null, false, null);
            string D(SectionPlan p) => string.Join("|", p.Units.Select(u => u.PlaceKey + u.SpecId + u.Ordinal + ":" + u.Signature));
            Check(D(a) == D(b), $"RULE Store units off = round 11's section plan exactly ({a.Units.Count} units)");
        }
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs")), bind = System.IO.File.ReadAllText(R4Tests.Src("Display/IndexBinding.cs"));
        Check(bind.Contains("StoreUnits = config.Bind(\"Display\", \"Store units\", true,") && pres.Contains("var kinds = SectionPlanBuild.Kinds(idx, lookup, bayPlan, storeUnits, storeOf);") && pres.Contains("key = unchecked(key * 31 + (DisplayConfig.StoreUnits == null || DisplayConfig.StoreUnits.Value ? 1 : 0));"),
            "glue: [Display] Store units (default on) reaches the section kinds with the other mod's lists, and a flip re-plans");
        Check(pres.Contains("if (StoreUnits.IsArrange(type.Arrange))") && pres.Contains("StoreUnits.Vessel(type.Id, c.Prefab, fb.x, fb.y, fb.z, p.Yaw, seed)") && pres.Contains("StoreUnits.Copies(type.Id, c.Prefab, n, fb.x, fb.y, fb.z, p.Yaw, seed)"),
            "glue: the presenter draws the store units' vessels and copies from StoreUnits");
    }

    // Never worse with Store units ON: on every size and the deliberately crowded Variety stock, the section plan with the store units
    // counts no more kinds not shown than the bay planner (the round-11 rule, now with the switch on).
    static void NeverWorse(Action<bool, string> Check)
    {
        foreach (var sz in UnitTests.Sizes)
            foreach (var (name, items) in new[] { ("Variety", UnitTests.Variety(sz.top)), ("Storehouse stock", StorehouseStock()), ("Mixed", UnitTests.Mixed(sz.top)) })
            {
                var (s, w, h, d, top) = sz;
                var runs = ShelfLayout.Runs(s, w, h, d); var idx = new DisplayIndex(SectionTable.Default()); idx.Rebuild(items);
                float lid = ShelfLayout.LevelY(ShelfLayout.Levels(w, h) - 1) + ShelfLayout.SlotH;
                var extras = ShownRules.ExtrasFor(true, true, GableMounts.For(s, w, h, d, lid).Count, true, RafterPlan.Segments(s, w, h, d, lid).Count, true, HookPlan.Hooks(s, w, h, d, lid).Count, true, true);
                var look = ShownRules.CabinetLookup(true, null, true, true, true, true, R11Tests.AllOn);
                var bay = UnitPlanner.Plan(idx, runs, top, 1, top, look, extras);
                var g = SectionGrid.Build(runs, w, h);
                var on = SectionPlanBuild.Plan(idx, g, look, bay, 1, top, null, true, null);
                var off = SectionPlanBuild.Plan(idx, g, look, bay, 1, top, null, false, null);
                System.Console.WriteLine($"  NEVERWORSE {s} {name}: not shown bays {bay.NotShownKinds}, sections {off.NotShownKinds}, sections + store units {on.NotShownKinds}");
                Check(on.NotShownKinds <= bay.NotShownKinds, $"RULE never worse ({s}, {name}): with store units {on.NotShownKinds} kinds not shown <= bays {bay.NotShownKinds}");
            }
    }

    // Step 2: the count, printed (ORPHANS lines) and bounded by what this round promises (the bounds move with step 5).
    static void OrphanCount(Action<bool, string> Check)
    {
        foreach (var (name, items, map) in Stocks())
        {
            var o = Count(items, map);
            var o2 = Count(items, map, true);
            System.Console.WriteLine("  ORPHANS before (round 11) " + Line(name, o));
            System.Console.WriteLine("  ORPHANS after (round 12)  " + Line(name, o2));
            Check(o.GenericKinds + o.NotShown <= o.Kinds && o.Modular + o.Generic <= o.Units, $"orphan count ({name}) adds up");
        }
        Check(StorehouseStock().Count >= 220 && Accepts.Length == 30, $"Storehouse stock: {StorehouseStock().Count} names from {Accepts.Length} stores' default accept lists");
    }
}
