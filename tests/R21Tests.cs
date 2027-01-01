// Round 21 : the faults of the 0.9.25 game look.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class R21Tests
{
    public static void Run(Action<bool, string> Check)
    {
        Heads(Check); Parts(Check); HeldKinds(Check); OnePlace(Check); Off(Check); Doors(Check); Boards(Check);
    }

    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    static HungEnds.Model M(float len, float next, float grip, bool hand = true, bool reversed = false, IReadOnlyList<float> pts = null, IReadOnlyList<float[]> heads = null)
        => new HungEnds.Model { Lo = new[] { -next / 2f, -0.05f, -len / 2f }, Hi = new[] { next / 2f, 0.05f, len / 2f }, Grip = hand ? new[] { 0f, 0f, grip * len } : null, Forward = hand ? new[] { 0f, 0f, 1f } : null, Ground = hand ? null : new[] { 0f, 0f, 1f }, Reversed = reversed, Points = pts, PartHeads = heads };

    // The four kinds that hung head down in 0.9.25, by the numbers of their own models (HeldModels; the staff's and the maces' from the mods' files).
    static void Heads(Action<bool, string> Check)
    {
        Check(HungEnds.UpEnd(EndRule.HeadUp, M(1.70f, 1.27f, 0.077f)) == 1, "RULE heads: the arbalest (squat, held near its middle, points shut) hangs bow up, by the joint's direction");
        Check(HungEnds.UpEnd(EndRule.HeadUp, M(1.60f, 0.23f, 0.076f)) == 1, "RULE heads: the signal pole, held a little ABOVE its middle, hangs cage up: a hand near the middle says nothing");
        Check(HungEnds.UpEnd(EndRule.HeadUp, M(1.38f, 0.31f, 0f)) == 1, "RULE heads: the bone staff, held at its middle, hangs skull up");
        Check(HungEnds.UpEnd(EndRule.HeadUp, M(0.755f, 0.629f, 0f, false)) == 1 && HungEnds.UpEnd(EndRule.GripUp, M(0.755f, 0.629f, 0f, false)) == 0, "RULE heads: a crossed pair bound to the body, points shut: axes and maces lie with their heads to +z; nothing is claimed of twin knives");
        // The order of the witnesses.
        Check(HungEnds.UpEnd(EndRule.HeadUp, M(1f, 0.2f, -0.34f)) == 1 && HungEnds.UpEnd(EndRule.GripUp, M(1f, 0.2f, -0.39f)) == -1 && HungEnds.UpEnd(EndRule.GripUp, M(0.5f, 0.17f, 0.255f)) == 1, "RULE heads: held clearly off its middle, the hand decides, also of a dagger held point back");
        Check(HungEnds.UpEnd(EndRule.HeadUp, M(2.4f, 0.16f, -0.057f, true, true)) == -1 && HungEnds.Reversed("Spears", "spear_poke") && HungEnds.Reversed("Spears", "spear_throw") && !HungEnds.Reversed("Spears", "dualaxes") && !HungEnds.Reversed("Polearms", "atgeir_attack") && !HungEnds.Reversed("Spears", null),
            "RULE heads: the game's spears are held point back; a mod's spear swung like an axe is not");
        var tall = new HungEnds.Model { Lo = new[] { 0f, 0f, 0f }, Hi = new[] { 0.65f, 1.81f, 1.05f }, Grip = new[] { 0.3f, 1.0f, 0.5f }, Forward = new[] { 0f, 0f, 1f } };
        Check(HungEnds.UpEnd(EndRule.HeadUp, tall) == 0, "RULE heads: a model lying across the joint's direction with its points shut stays as it is; nothing is guessed");
        Check(HungEnds.UpEnd(EndRule.NarrowDown, M(1.44f, 0.89f, 0.04f)) == 1, "RULE heads: a shield whose points are shut hangs as it is held upright");
        Check(HungEnds.RuleFor("Shield", "Spears", "OffhandJavelin") == EndRule.HeadUp && HungEnds.RuleFor("Shield", "Crossbows", "OffhandCrossbow") == EndRule.None && HungEnds.RuleFor("Shield", "Blocking", "ShieldWood") == EndRule.NarrowDown, "RULE heads: a javelin or crossbow for the other hand is no shield");
        string look = System.IO.File.ReadAllText(R4Tests.Src("Display/ItemLook.cs"));
        Check(look.Contains("|| SkinFirst(prefab)) { if (SkinFirst(prefab)) look.ground =") && look.Contains("Reversed = HungEnds.Reversed(l.Skill, shared.m_attack?.m_attackAnimation, l.ItemType)") && look.Contains("PartPose.Tighter(b.size.x, b.size.y, b.size.z, own.Value.size.x, own.Value.size.y, own.Value.size.z)) look.trueBox = own;") && look.Contains("if (look.trueBox != null && !look.Paired) look.B = look.trueBox.Value;"),
            "glue: no hand is read of a thing bound to the body; a model its maker turned straight is not squared up to its mesh's askew axes");
        // The bone staff's three boxes: as its maker turned it by its meshes' boxes, squared up, and by its own points.
        Check(PartPose.Tighter(1.429f, 0.301f, 1.429f, 1.007f, 0.300f, 1.014f) && PartPose.Tighter(1.007f, 0.300f, 1.014f, 0.31f, 0.30f, 1.38f) && WornUnits.Pick(WornClass.Weapon, 0.31f, 0.30f, 1.38f) == WornUnits.WeaponWall, "RULE heads: the bone staff's own points are tighter than the squared box, so it hangs straight, on an ordinary weapon wall");
    }

    // Two crossed maces: as broad at the hafts as at the heads, but each has a clear head.
    static void Parts(Action<bool, string> Check)
    {
        List<float> One(float w0, float w1, float wm) { var L = new List<float>(); for (int i = 0; i <= 40; i++) { float t = i / 40f, w = t < 0.25f ? w0 : t > 0.75f ? w1 : t > 0.29f && t < 0.45f ? wm : 0.04f; foreach (int s in new[] { -1, 1 }) L.AddRange(new[] { s * w / 2f, t - 0.5f, s * 0.02f }); } return L; }
        float[] Turn(double deg) { float c = (float)Math.Cos(deg * Math.PI / 180), s = (float)Math.Sin(deg * Math.PI / 180); return new[] { c, s, 0f, 0f, 0f, -1f, -s, c, 0f }; }   // the part's y to (sin, 0, cos)
        var a = HungEnds.PartHead(One(0.05f, 0.2f, 0.05f), Turn(35)); var b = HungEnds.PartHead(One(0.05f, 0.2f, 0.05f), Turn(-35));
        Check(a != null && b != null && HungEnds.PartsEnd(new[] { a, b }, 2) == 1 && HungEnds.PartsEnd(new[] { a, null }, 2) == 1, "RULE parts: two crossed maces both have their head at the high end");
        var back = HungEnds.PartHead(One(0.05f, 0.2f, 0.05f), Turn(180)); Check(HungEnds.PartsEnd(new[] { a, back }, 2) == 0 && HungEnds.PartsEnd(new[] { a, b }, 1) == 0 && HungEnds.PartsEnd(null, 2) == 0, "RULE parts: laid head to tail, or across the axis: no answer");
        var sword = HungEnds.PartHead(One(0.05f, 0.05f, 0.2f), Turn(0)); Check(sword != null && sword[2] < -0.9f, "RULE parts: of a sword the guard's end is the broad one, though the guard sits a third of the way up");
        Check(HungEnds.UpEnd(EndRule.HeadUp, M(0.76f, 0.63f, 0f, false, false, null, new[] { back, back })) == -1, "RULE parts: what the parts show goes before how such things usually lie");
        Check(HungEnds.PartHead(One(0.05f, 0.05f, 0.05f), Turn(0)) == null && HungEnds.PartHead(null, null) == null, "RULE parts: ends alike or no points: the part does not speak");
    }

    // Every held model of the game and of four mods (HeldModels): the head comes up wherever its outline shows a clear one, although the rule may not see it.
    static void HeldKinds(Action<bool, string> Check)
    {
        // Their outline misleads, read from a drawing of their points: broad at the blade's point, at the reel, a flap at the foot, a boomerang.
        var odd = new HashSet<string> { "KnifeChitin", "KnifeWood", "KnifeBlackMetal", "THSwordSlayerLightning", "KatanaHeavyBronze_DO", "KatanaHeavyFlametal_DO", "KatanaHeavyBlackmetal_DO", "FishingRod", "ShieldCarapaceBuckler", "StaffTotemcallerBoomerang_DO" };
        int clear = 0, silent = 0; var wrong = new List<string>(); var none = new List<string>();
        foreach (var r in HeldModels.Rows)
        {
            var p = r.Split('|'); var rule = HungEnds.RuleFor(p[1], p[2], p[0]); if (rule == EndRule.None) continue;
            int ax = p[5][0] - 'x'; float len = F(p[6]), next = F(p[7]), grip = F(p[8]); bool hand = p[4] == "hand"; int broad = int.Parse(p[10]);
            var lo = new float[3]; var hi = new float[3]; for (int i = 0; i < 3; i++) { lo[i] = -0.02f; hi[i] = 0.02f; } lo[ax] = -len / 2f; hi[ax] = len / 2f; hi[(ax + 1) % 3] = next - 0.02f;
            var g = new float[3]; g[ax] = grip * len; if (!hand) continue;   // the box here has its middle at 0, so the hand is where the joint is seen from it
            int up = HungEnds.UpEnd(rule, new HungEnds.Model { Lo = lo, Hi = hi, Grip = g, Forward = new[] { 0f, 0f, 1f }, Reversed = HungEnds.Reversed(p[2], p[3], p[1]) });
            if (up == 0) { silent++; none.Add(p[0]); continue; }
            if (broad == 0 || odd.Contains(p[0])) continue;
            clear++; if (up != broad) wrong.Add(p[0]);
        }
        System.Console.WriteLine($"  HELD MODELS {clear} with a clear head, {wrong.Count} wrong; no answer for {silent}: {string.Join(" ", none)}");
        Check(clear > 150 && wrong.Count == 0, $"RULE heads: without reading one point, every held model with a clear head hangs head up ({clear}; wrong: {string.Join(" ", wrong.Take(8))})");
        Check(silent <= 14, $"RULE heads: no answer only for models lying across the joint's direction ({silent})");
    }

    // Placed units that no longer stand where they stood, but for those of a family that stands whole after as before (it was moved whole, not to be torn).
    public static int MovedElse(SectionPlan a, SectionPlan b)
    {
        var x = UnitFamilies.Runs(a); var y = UnitFamilies.Runs(b); bool Whole(string f) => x.TryGetValue(f, out int m) && y.TryGetValue(f, out int n) && m == 1 && n == 1;
        // One more family may have been lifted with it, never into more places.
        var moved = a.Units.Where(u => u.SpecId != SectionCatalogue.Generic && !b.Units.Any(v => v.SpecId == u.SpecId && v.Ordinal == u.Ordinal && v.PlaceKey == u.PlaceKey) && !Whole(UnitFamilies.Of(u.SpecId)) && b.Units.Any(v => v.SpecId == u.SpecId && v.Ordinal == u.Ordinal)).ToList();
        var other = moved.GroupBy(u => UnitFamilies.Of(u.SpecId)).Where(g => x.TryGetValue(g.Key, out int m) && y.TryGetValue(g.Key, out int n) && n <= m).OrderByDescending(g => g.Count()).FirstOrDefault();
        bool lifted = a.Units.Any(u => u.SpecId != SectionCatalogue.Generic && Whole(UnitFamilies.Of(u.SpecId)) && !b.Units.Any(v => v.SpecId == u.SpecId && v.Ordinal == u.Ordinal && v.PlaceKey == u.PlaceKey)) || y.Any(k => k.Value == 1 && !x.ContainsKey(k.Key)) || y.Any(k => k.Value == 1 && x.TryGetValue(k.Key, out int m) && m == 1 && b.Units.Count(v => UnitFamilies.Of(v.SpecId) == k.Key) > a.Units.Count(v => UnitFamilies.Of(v.SpecId) == k.Key));
        return moved.Count - (other != null && lifted ? other.Count() : 0);
    }

    static readonly (Size s, float w, float h, float d, int top) WH = UnitTests.Sizes[2];
    static ItemFacts Fact(string p, string type, string skill, int stack = 1) => new ItemFacts { Prefab = p, Token = "$" + p, Type = type, Skill = skill, Ammo = "", Stack = stack, MaxStack = Math.Max(1, stack), Quality = 1 };
    static SectionPlan Sorted(List<ItemFacts> items, SectionPlan prev)
    {
        var idx = R13Tests.Index(items); var worn = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, null, 1, out var g), idx, R13Tests.SizeOf, true); var with = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, null, 1, out _), idx, R13Tests.SizeOf, false);
        return SectionPlanBuild.Guarded(prev?.Grid ?? g, worn, with, null, 1, WH.top, prev);
    }
    // The places a family's CELLS stand in, plain shelves too: what a player who looks for his papers finds.
    static int PlacesOfPapers(SectionPlan p)
    {
        var at = new HashSet<(int, int, int)>(); foreach (var u in p.Units.Where(u => u.Cells.Any(c => c.Prefab.StartsWith("PT_HallRoom")))) for (int c = 0; c < u.Wide; c++) for (int r = 0; r < Math.Max(1, u.Tall); r++) at.Add((u.Run, u.Col + c, u.Row + r));
        int n = 0; while (at.Count > 0) { n++; var q = new Queue<(int, int, int)>(); var f = at.First(); at.Remove(f); q.Enqueue(f); while (q.Count > 0) { var (a, b, c) = q.Dequeue(); foreach (var o in new[] { (a, b + 1, c), (a, b - 1, c), (a, b, c + 1), (a, b, c - 1) }) if (at.Remove(o)) q.Enqueue(o); } }
        return n;
    }
    static void OnePlace(Action<bool, string> Check)
    {
        // The game look's own warehouse: forty pieces of gear, then paper kinds coming in, each sort over the plan before.
        ItemFacts Paper(int i) => Fact("PT_HallRoom_K" + i.ToString("D2"), "Material", "None");
        string[] look = { "Hammer|Tool|None", "Club|OneHandedWeapon|Clubs", "AxeIron|OneHandedWeapon|Axes", "MaceBronze|OneHandedWeapon|Clubs", "PickaxeIron|TwoHandedWeapon|Pickaxes", "Cultivator|Tool|None", "SledgeIron|TwoHandedWeapon|Clubs", "Battleaxe|TwoHandedWeapon|Axes", "AtgeirIron|TwoHandedWeapon|Polearms",
            "SpearBronze|OneHandedWeapon|Spears", "StaffFireball|TwoHandedWeapon|ElementalMagic", "StaffIceShards|TwoHandedWeapon|ElementalMagic", "CrossbowArbalest|Bow|Crossbows", "SwordIron|OneHandedWeapon|Swords", "SwordBronze|OneHandedWeapon|Swords", "KnifeFlint|OneHandedWeapon|Knives", "KnifeCopper|OneHandedWeapon|Knives", "THSwordKrom|TwoHandedWeapon|Swords",
            "BowDraugrFang|Bow|Bows", "SpearFlint|OneHandedWeapon|Spears", "SwordSilver|OneHandedWeapon|Swords", "BowFineWood|Bow|Bows", "MaceSilver|OneHandedWeapon|Clubs", "BlackForestDualMaces|TwoHandedWeapon|Clubs", "Torch|Torch|Clubs", "PT_BriarWard|Shield|Blocking", "ShieldBlackmetal|Shield|Blocking", "Lantern|Torch|Clubs", "Tankard|OneHandedWeapon|Swords", "FistFenrirClaw|TwoHandedWeapon|Unarmed", "PT_StaffWarboneCall|TwoHandedWeapon|ElementalMagic", "ShieldIronTower|Shield|Blocking" };
        List<ItemFacts> Gear(IEnumerable<string> rows) => rows.Select(r => { var p = r.Split('|'); return Fact(p[0], p[1], p[2]); }).ToList();
        var gear = Gear(look); string bad = null; var said = new List<string>(); var prev = Sorted(gear, null);
        foreach (int n in new[] { 13, 41, 60 })
        {
            var stock = gear.Concat(Enumerable.Range(0, n).Select(Paper)).ToList(); prev = Sorted(stock, prev); int k = PlacesOfPapers(prev), f = PlacesOfPapers(Sorted(stock, null)), wide = prev.OfSpec(SectionCatalogue.ScrollRack).Select(u => (u.Run, u.Col)).Distinct().Count();
            said.Add($"{n} kinds {wide} m"); if (k != 1 || f != 1 || prev.NotShownKinds > 0) bad ??= $"{n} kinds: {k} places (packed afresh {f})";
        }
        Check(bad == null, $"RULE one place: 13, 41, then 60 paper kinds among the look's gear stand in ONE place after each sort ({bad ?? string.Join(", ", said)})");
        // The same over sixty other stocks: any gear, a live-like part, papers in the same three steps.
        var pool = LiveStock.Items().Where(i => !CombinedKinds.IsScroll("materials", i.Prefab) && !i.Prefab.StartsWith("PT_HallRoom")).GroupBy(i => i.Prefab).Select(g => g.First()).ToList(); int[] split = new int[3]; int lifted = 0, sorts = 0, others = 0; var rng = new Random(21);
        for (int t = 0; t < 60; t++)
        {
            var some = (t % 2 == 0 ? gear.OrderBy(_ => rng.Next()).Take(16 + rng.Next(17)) : pool.OrderBy(_ => rng.Next()).Take(20 + rng.Next(160))).ToList(); var p = Sorted(some, null); int k = 0;
            foreach (int n in new[] { 13, 41, 60 }) { var q = Sorted(some.Concat(Enumerable.Range(0, n).Select(Paper)).ToList(), p); sorts++; if (PlacesOfPapers(q) > 1) split[k]++; if (!q.Fresh) others += MovedElse(p, q); if (q.Fresh) lifted++; p = q; k++; }
        }
        System.Console.WriteLine($"  ONE PLACE sixty stocks, papers in two places at 13/41/60 kinds: {split[0]}/{split[1]}/{split[2]}; packed afresh {lifted} of {sorts} sorts");
        Check(split.Sum() == 0, $"RULE one place: over sixty stocks no paper family stands in two places at 13, 41 or 60 kinds ({split[0]}/{split[1]}/{split[2]})");
        Check(others == 0, $"RULE one place: to make room for one family at most one other is moved, never into more places, unless everything is packed afresh ({others})");
        // A family that comes in new, and at once too large for the places left between the others.
        int tornNew = 0; for (int t = 0; t < 40; t++) { var r2 = new Random(t); var some = pool.OrderBy(_ => r2.Next()).Take(60 + 4 * t).ToList(); var q = Sorted(some.Concat(Enumerable.Range(0, 90).Select(Paper)).ToList(), Sorted(some, null)); if (UnitFamilies.Runs(q)["papers"] > 1) tornNew++; }
        Check(tornNew == 0, $"RULE one place: a family that comes in new, ninety kinds at once, stands in one place too ({tornNew} of 40 torn)");
        // Small and middling deposits into full stocks: a sort that keeps the plan leaves every family whole that stood whole. (One that fills several racks already, as the weapons do, may spread:
        // holding it to its number of places moved whole weapon walls on ordinary deposits.)
        int sorts2 = 0, grew = 0; string who = null; var goods = R12Tests.Pool();
        foreach (var (name, stock, size) in new[] { ("real stock", LiveStock.Items(), 3), ("Loose", R7Tests.Loose(), 40) })
        {
            var p0 = Sorted(stock, null); var x = UnitFamilies.Runs(p0);
            for (int t = 0; t < 40; t++) { var r3 = new Random(900 + t); var q = Sorted(stock.Concat(Enumerable.Range(0, size).Select(_ => goods[r3.Next(goods.Count)])).ToList(), p0); if (q.Fresh) continue; sorts2++; foreach (var f in UnitFamilies.Runs(q)) if (f.Value > 1 && (!x.TryGetValue(f.Key, out int m) || m == 1)) { grew++; who ??= $"{name} {t}: {f.Key} {f.Value}"; } }
        }
        Check(sorts2 > 50 && grew == 0, $"RULE one place: a sort that keeps the plan leaves every family whole that stood whole ({grew} in {sorts2} sorts; {who ?? "ok"})");
        // With room beside it a cabinet grows where it stands.
        var few = Sorted(Enumerable.Range(0, 13).Select(Paper).ToList(), null); var more = Sorted(Enumerable.Range(0, 41).Select(Paper).ToList(), few);
        Check(!more.Fresh && few.OfSpec(SectionCatalogue.ScrollRack).All(u => more.Units.Any(v => v.SpecId == u.SpecId && v.PlaceKey == u.PlaceKey)) && PlacesOfPapers(more) == 1, "RULE one place: with free room beside it a cabinet grows where it stands, nothing moves");
        // Sorted again over itself, nothing moves (no swinging to and fro).
        var again = Sorted(gear.Concat(Enumerable.Range(0, 60).Select(Paper)).ToList(), prev); Check(!again.Fresh && SectionPlan.UnitsMoved(prev, again) == 0, "RULE one place: a sort over a sorted plan moves nothing");
    }

    // Section units turned off: every bay with goods is drawn again, although the bay plan was already remembered as shown.
    static void Off(Action<bool, string> Check)
    {
        var items = LiveStock.Items(); var (s, w, h, d, top) = WH; var runs = ShelfLayout.Runs(s, w, h, d);
        UnitPlan Bays() => UnitPlanner.Plan(R13Tests.Index(items), runs, top, 1, top, ShownRules.CabinetLookup(true, null, true, true, true, true, R11Tests.AllOn), ShownRules.ExtrasFor(true, false, 0, false, 0, false, 0, false, false));
        UnitPlan shown = null; bool was = false; int Pass(bool sections) { shown = SectionMode.ShownBefore(sections, was, shown); was = sections; var plan = Bays(); int n = sections ? 0 : UnitPlanner.ChangedBays(shown, plan).Count; shown = plan; return n; }
        int first = Pass(false), same = Pass(false), on = Pass(true), on2 = Pass(true), off = Pass(false), rest = Pass(false);
        Check(first > 20 && same == 0 && on == 0 && on2 == 0 && off == first && rest == 0, $"RULE switch: section units turned off draws all {first} bays of the older drawing again (drawn {off}), once");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs")); int a = pres.IndexOf("shown = SectionMode.ShownBefore(sections, sectionsOn, shown);"), b = pres.IndexOf("sectionsOn = sections;"), c = pres.IndexOf("UnitPlanner.ChangedBays(shown, plan)");
        Check(a > 0 && a < b && b < c, "glue: what is shown is asked before the mode is noted and before the bays are compared");
    }

    static IEnumerable<(string name, SectionPlan p, SectionGrid g, Size s)> Buildings()
    {
        foreach (var z in UnitTests.Sizes) foreach (var (name, items) in new[] { ("real stock", LiveStock.Items()), ("Loose", R7Tests.Loose()), ("Storehouse stock", R12Tests.StorehouseStock()), ("Variety", UnitTests.Variety(z.top)) })
        {
            var map = z.s == Size.Warehouse ? R12Tests.Lists() : null; var idx = R13Tests.Index(items); var worn = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, map, 1, out var g, z), idx, R13Tests.SizeOf, true);
            yield return (z.s + " " + name, SectionPlanBuild.Guarded(g, worn, SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, map, 1, out _, z), idx, R13Tests.SizeOf, false), null, 1, z.top, null), g, z.s);
        }
    }
    // Lightly filled warehouses, as the game look's own: there closed cupboards are many.
    static IEnumerable<(string name, SectionPlan p, SectionGrid g, Size s)> Sparse()
    {
        var pool = LiveStock.Items().GroupBy(i => i.Prefab).Select(x => x.First()).ToList(); var rng = new Random(524);
        for (int t = 0; t < 24; t++) { var p = Sorted(pool.OrderBy(_ => rng.Next()).Take(15 + 5 * t).ToList(), null); yield return ("sparse " + t, p, p.Grid, Size.Warehouse); }
    }

    // Closed cupboards read as doors and are closed all round; no strip of wall between two rows.
    static void Doors(Action<bool, string> Check)
    {
        string bad = null, inside = null, strip = null, far = null; int doors = 0, faces = 0, strips = 0, plain = 0;
        foreach (var (name, p, g, s) in Buildings().Concat(Sparse())) foreach (var cab in CabinetRuns.Of(p))
        {
            var st = Layout.StyleOf(s); var r = g.Runs[cab.Run]; var parts = CabinetRuns.Parts(cab, g, st); float dep = r.Depth, back = r.AlongZ ? (r.FaceX > 0 ? r.X0 : r.X1) : (r.FaceZ > 0 ? r.Z0 : r.Z1), sign = r.AlongZ ? r.FaceX : r.FaceZ;
            float At(float col) => r.AlongZ ? r.Z1 - col : r.X0 + col; float A(PartBox q) => r.AlongZ ? q.Cz : q.Cx; float SA(PartBox q) => r.AlongZ ? q.Sz : q.Sx; float C(PartBox q) => ((r.AlongZ ? q.Cx : q.Cz) - back) * sign; float SC(PartBox q) => r.AlongZ ? q.Sx : q.Sz;
            var own = cab.Units.Where(u => u.Cells.Count > 0).SelectMany(u => { var ur = u.UnitRun(g); return Enumerable.Range(0, u.Wide).SelectMany(b => UnitTypes.BayParts(UnitTypes.Get(SectionCatalogue.Get(u.SpecId).Draw), ur, b, st)); }).ToList(); var all = parts.Concat(own).ToList();
            bool Hit(float a, float c, float y) => all.Any(q => Math.Abs(a - A(q)) <= SA(q) / 2f + 0.026f && Math.Abs(c - C(q)) <= SC(q) / 2f + 1e-3f && Math.Abs(y - q.Cy) <= q.Sy / 2f + 1e-3f);
            bool Shut(int col, int row) { var u = cab.Units.FirstOrDefault(x => !x.Strip && x.Covers(cab.Run, col, row)); return u != null && u.Cells.Count == 0; }
            var felt = parts.Where(q => q.Name == RingBed.Felt).ToList(); if (felt.Any(q => C(q) - SC(q) / 2f < dep - CabinetRuns.DoorIn - CabinetRuns.DoorT || C(q) + SC(q) / 2f > dep + 0.02f)) far ??= name + " " + r.Name;
            for (int col = cab.Col; col < cab.Col + cab.Wide; col++) for (int row = 0; row < cab.Rows; row++)
            {
                float y0 = r.BaseY + row, m = At(col + 0.5f);
                if (!Shut(col, row)) { if (!all.Any(q => SC(q) < 0.06f && q.Sy > 0.3f && Math.Abs(m - A(q)) < SA(q) / 2f)) plain++; }
                else
                {
                    doors++;
                    // Its own line at its edge, over its whole height, and one handle on it or on the same door above or below.
                    if (!felt.Any(q => q.Sy > 0.6f && SA(q) < 0.03f && Math.Abs(A(q) - At(col)) < 0.06f && Math.Abs(y0 + 0.5f - q.Cy) < q.Sy / 2f)) bad ??= $"{name} {r.Name} {col}/{row}: no line";
                    if (!felt.Any(q => q.Sy < 0.3f && Math.Abs(A(q) - At(col + 0.08f)) < 0.05f && q.Cy > r.BaseY && q.Cy < r.BaseY + cab.Rows)) bad ??= $"{name} {r.Name} {col}/{row}: no handle";
                    // Every side toward an open place is closed.
                    foreach (float c in new[] { 0.2f, 0.5f, 0.8f })
                    {
                        if (col > cab.Col && !Shut(col - 1, row)) { faces++; if (!Hit(At(col), c * dep, y0 + 0.5f)) inside ??= $"{name} {r.Name} {col}/{row}: open to the left"; }
                        if (col + 1 < cab.Col + cab.Wide && !Shut(col + 1, row)) { faces++; if (!Hit(At(col + 1), c * dep, y0 + 0.5f)) inside ??= $"{name} {r.Name} {col}/{row}: open to the right"; }
                        bool Flat(float yy) => Enumerable.Range(0, 13).Any(k => all.Any(q => Math.Abs(m - A(q)) < SA(q) / 2f && Math.Abs(c * dep - C(q)) < SC(q) / 2f && Math.Abs(yy - 0.12f + 0.02f * k - q.Cy) <= q.Sy / 2f + 1e-3f));
                        if (row > 0 && !Shut(col, row - 1)) { faces++; if (!Flat(y0)) inside ??= $"{name} {r.Name} {col}/{row}: open below"; }
                        if (row + 1 < cab.Rows && !Shut(col, row + 1)) { faces++; if (!Flat(y0 + 1f)) inside ??= $"{name} {r.Name} {col}/{row}: open above"; }
                    }
                }
                if (row > 0) foreach (float da in new[] { 0.08f, 0.5f, 0.92f }) foreach (float dy in new[] { -0.045f, -0.025f, -0.005f }) { strips++; float a = At(col + da), y = y0 + dy; if (!all.Any(q => q.Fit == Fit.Panel && Math.Abs(a - A(q)) <= SA(q) / 2f && Math.Abs(y - q.Cy) <= q.Sy / 2f)) strip ??= $"{name} {r.Name} {col}/{row} at {dy}"; }
            }
        }
        System.Console.WriteLine($"  DOORS {doors} closed places, {faces} side points, {strips} strip points");
        Check(bad == null && doors > 100, $"RULE doors: every closed place has a door line at its edge and a handle ({doors} places; {bad ?? "ok"})");
        Check(inside == null && faces > 200, $"RULE doors: a closed cupboard is closed on every side toward an open place ({faces} points; {inside ?? "ok"})");
        Check(strip == null && strips > 3000, $"RULE no gap: no strip of wall shows between two rows ({strips} points; {strip ?? "ok"})");
        Check(far == null, $"RULE doors: lines and handles lie on the door, never 2 cm past the rack's front ({far ?? "ok"})");
        // The rack itself, without any cabinet round it: over another unit its board starts where the lower one's ends.
        var gr = SectionGrid.Build(ShelfLayout.Runs(Size.Warehouse, 10, 6, 12), 10, 6); string rack = null;
        foreach (string id in new[] { WornUnits.ToolWall, WornUnits.WidePeg, WornUnits.ShieldRack, WornUnits.WeaponWall }) foreach (int row in new[] { 0, 1 }) { var u = SectionCatalogue.UnitRun(SectionCatalogue.Get(id), gr.Runs[0], gr.At(0, 0, row)); var b = UnitTypes.BayParts(UnitTypes.Get(id), u, 0, Layout.StyleOf(Size.Warehouse)).First(q => q.Fit == Fit.Panel); float foot = b.Cy - b.Sy / 2f, want = gr.Runs[0].BaseY + row - (row > 0 ? ShelfLayout.BoardT : 0f); if (Math.Abs(foot - want) > 1e-3f) rack ??= $"{id} row {row}: {foot:F2}, not {want:F2}"; }
        Check(rack == null, $"RULE no gap: a hung rack's back board reaches down to the rack under it ({rack ?? "ok"})");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs")); Check(pres.Contains("if (parts[i].Name != RingBed.Felt) { int had = r.childCount; StorageStructures.Models.PlacePart(r, i, parts[i]);") && pres.Contains("FeltBed(r, parts.FindAll(p => p.Name == RingBed.Felt));"), "glue: the lines and handles are drawn as plain cubes of one shared dark material");
    }

    // One plane, one board.
    static void Boards(Action<bool, string> Check)
    {
        var need = new int[4, 3]; for (int c = 0; c < 4; c++) for (int r = 0; r < 3; r++) need[c, r] = 1; need[2, 1] = 0;
        var j = CabinetRuns.Join(need, 1, 4); var hit = new int[4, 3]; foreach (var (c, e, r0, r1) in j) for (int x = c; x < e; x++) for (int k = r0; k <= r1; k++) hit[x, k]++;
        bool once = true; for (int c = 0; c < 4; c++) for (int r = 0; r < 3; r++) if (hit[c, r] != need[c, r]) once = false;
        Check(once && j.Count <= 4, $"RULE boards: joined boards cover each place that needs one exactly once ({j.Count} for 11 places)");
        for (int c = 0; c < 4; c++) for (int r = 0; r < 3; r++) need[c, r] = 1; Check(CabinetRuns.Join(need, 1, 4).Count == 1 && CabinetRuns.Join(need, 1, 2).Count == 2, "RULE boards: rows and metres join up to the width asked");
        int boards = 0, metres = 0; string twice = null, wide = null;
        foreach (var (name, p, g, s) in Buildings()) foreach (var cab in CabinetRuns.Of(p))
        {
            var st = Layout.StyleOf(s); var r = g.Runs[cab.Run]; var parts = CabinetRuns.Parts(cab, g, st); boards += parts.Count(q => q.Name != RingBed.Felt); metres += cab.Wide; if (parts.Any(q => (r.AlongZ ? q.Sz : q.Sx) > 2.001f)) wide ??= name; float top = r.BaseY + cab.Rows;
            var lids = cab.Units.Where(u => u.Cells.Count > 0).SelectMany(u => { var ur = u.UnitRun(g); return Enumerable.Range(0, u.Wide).SelectMany(b => UnitTypes.BayParts(UnitTypes.Get(SectionCatalogue.Get(u.SpecId).Draw), ur, b, st)); }).Concat(parts).Where(q => q.Sy < 0.1f && Math.Abs(q.Cy + q.Sy / 2f - top) < 1e-3f && (r.AlongZ ? q.Sx : q.Sz) > r.Depth - 0.05f).ToList();
            for (int i = 0; i < lids.Count; i++) for (int k = i + 1; k < lids.Count; k++) { float d = r.AlongZ ? Math.Abs(lids[i].Cz - lids[k].Cz) - (lids[i].Sz + lids[k].Sz) / 2f : Math.Abs(lids[i].Cx - lids[k].Cx) - (lids[i].Sx + lids[k].Sx) / 2f; if (d < -0.01f) twice ??= $"{name} {r.Name} {cab.Col}"; }
        }
        System.Console.WriteLine($"  BOARDS {boards} carcass boards over {metres} metres in 12 buildings ({boards / (float)metres:F2} a metre; round 20: 913, 2.2 a metre)");
        Check(boards < 1.9f * metres && wide == null, $"RULE boards: the carcasses need clearly fewer boards than in round 20, 913, and none is wider than two metres (a wider one has a slit too wide between its planks) ({boards} over {metres} metres)");
        Check(twice == null, $"RULE boards: no two top boards lie in one plane ({twice ?? "ok"})");
    }
}
