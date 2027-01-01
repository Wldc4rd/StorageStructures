// Round 22 : the faults of the 0.9.26 game look.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class R22Tests
{
    public static void Run(Action<bool, string> Check)
    {
        Blades(Check); LookKinds(Check); Crossbows(Check); CrossedPairs(Check); Indoors(Check); SameGoods(Check); Fronts(Check);
    }

    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    // The end that hangs up of one row of HeldModels, its points not read (as the game has it for most), or with `pts`.
    static int Up(string row, List<float> pts = null)
    {
        var p = row.Split('|'); int ax = p[5][0] - 'x'; float len = F(p[6]), next = F(p[7]); bool hand = p[4] == "hand";
        var lo = new float[3]; var hi = new float[3]; for (int i = 0; i < 3; i++) { lo[i] = -0.02f; hi[i] = 0.02f; } lo[ax] = -len / 2f; hi[ax] = len / 2f; lo[(ax + 1) % 3] = -next / 2f; hi[(ax + 1) % 3] = next / 2f;
        var g = new float[3]; g[ax] = F(p[8]) * len; var z = new[] { 0f, 0f, 1f };
        return HungEnds.UpEnd(HungEnds.RuleFor(p[1], p[2], p[0]), new HungEnds.Model { Lo = lo, Hi = hi, Grip = hand ? g : null, Forward = hand ? z : null, Ground = hand ? null : z, Reversed = HungEnds.Reversed(p[2], p[3], p[1]), Points = pts });
    }
    static string Row(string name) => HeldModels.Rows.First(r => r.StartsWith(name + "|"));
    static List<float> Stick(float len, float w0, float wm, float w1)
    {
        var L = new List<float>(); for (int i = 0; i <= 40; i++) { float t = i / 40f, w = t < 0.25f ? w0 : t > 0.75f ? w1 : wm; foreach (int s in new[] { -1, 1 }) L.AddRange(new[] { s * w / 2f, s * 0.02f, (t - 0.5f) * len }); } return L;
    }

    // A thing with the game type of a shield whose shape is a blade or a haft hangs as that shape does.
    static void Blades(Action<bool, string> Check)
    {
        var def = HeldModels.Rows.Where(r => r.Contains("Defender_RtD|")).ToList(); var wrong = def.Where(r => Up(r) != -1).Select(r => r.Split('|')[0]).ToList();
        Check(def.Count == 8 && wrong.Count == 0, $"RULE blade: the eight parrying daggers with a shield's type hang hilt up, point down ({string.Join(" ", wrong)})");
        Check(Up("X|Shield|Blocking|-|hand|z|0.9|0.2|0.3|shut|0") == 1 && Up("X|Shield|Blocking|-|hand|z|0.9|0.2|0.02|shut|0") == -1, "RULE blade: held at its other end that end is up; held at its middle, the end behind the fist");
        Check(Up("X|Shield|Blocking|-|hand|z|0.9|0.25|-0.3|read|1", Stick(0.9f, 0.05f, 0.04f, 0.25f)) == 1 && Up("X|Shield|Blocking|-|hand|z|0.9|0.25|-0.3|read|-1", Stick(0.9f, 0.25f, 0.04f, 0.05f)) == -1, "RULE blade: a slender one with a head away from the hand hangs head up; with its guard at the hand, hilt up");
        var jav = HeldModels.Rows.Where(r => r.StartsWith("OffhandThrowingJavelin")).ToList(); var jw = jav.Where(r => Up(r) != -1).Select(r => r.Split('|')[0]).ToList();
        Check(jav.Count == 6 && jw.Count == 0, $"RULE blade: the six javelins for the other hand, held point back, hang point up like the spears ({string.Join(" ", jw)})");
        Check(HungEnds.RuleFor("Shield", "Knives", "X") == EndRule.GripUp && HungEnds.RuleFor("Shield", "Axes", "X") == EndRule.HeadUp && HungEnds.RuleFor("Shield", "Unarmed", "X") == EndRule.None && HungEnds.RuleFor("Shield", "Crossbows", "X") == EndRule.None, "RULE blade: with a weapon's skill it takes that weapon's rule; a fist weapon none");
        var broad = HeldModels.Rows.Where(r => r.Split('|')[1] == "Shield" && r.Split('|')[2] == "Blocking" && !r.Contains("Defender_RtD|") && F(r.Split('|')[6]) >= HungEnds.Slender * F(r.Split('|')[7])).ToList();
        Check(broad.Count == 0, "RULE blade: no measured shield is slender enough to be taken for a blade (the narrowest 2.6 times as long as broad)");
    }

    // The kinds the 0.9.26 look saw right: the end each had up then, by name. -1 / 1 = the low / high end of the model's long axis; 0 = left as it lies.
    static void LookKinds(Action<bool, string> Check)
    {
        foreach (var (name, end) in new[] { ("Hammer", 1), ("Club", 1), ("SledgeIron", 1), ("MaceBronze", 1), ("MaceSilver", 1), ("SwordIron", -1), ("SwordBronze", -1), ("SwordSilver", -1), ("THSwordKrom", -1), ("KnifeFlint", -1), ("KnifeCopper", -1), ("KnifeChitin", -1), ("KnifeBlackMetal", -1), ("KnifeWood", -1),
            ("ToolSignalBoarding_DO", 1), ("StaffFireball", 1), ("StaffIceShards", 1), ("ShieldBlackmetal", 1), ("ShieldIronTower", 1), ("AxeIron", 1), ("Battleaxe", 1), ("PickaxeBronze", 1), ("Tankard", 0) })
        {
            string r = HeldModels.Rows.FirstOrDefault(x => x.StartsWith(name + "|")); if (r == null) { Check(false, $"RULE look kinds: {name} is not among the measured models"); continue; }
            int up = Up(r); Check(up == end, $"RULE look kinds: {name} keeps the end it had up in the 0.9.26 look ({up}, was {end})");
        }
        // The three wards of the look, made by the modpack's own code: broad things of a shield's type, points readable; the bone staff and the crossed maces by round 21's numbers.
        foreach (var (name, len, w) in new[] { ("PT_BriarWard", 0.80f, 0.62f), ("a blue kite shield", 0.75f, 0.70f), ("a round amber shield", 0.75f, 0.75f) })
            Check(Up($"{name}|Shield|Blocking|-|hand|z|{len.ToString(CultureInfo.InvariantCulture)}|{w.ToString(CultureInfo.InvariantCulture)}|0.0|read|1", Stick(len, 0.05f, w, w)) == 1 && Up($"{name}|Shield|Blocking|-|hand|z|{len.ToString(CultureInfo.InvariantCulture)}|{w.ToString(CultureInfo.InvariantCulture)}|0.0|read|0", Stick(len, w, w, w)) == 0, $"RULE look kinds: {name} hangs narrow end down as before; a round one is left as it lies");
        Check(Up("PT_StaffWarboneCall|TwoHandedWeapon|ElementalMagic|-|hand|z|1.38|0.31|0.0|shut|1") == 1 && Up("BlackForestDualMaces|TwoHandedWeapon|Clubs|-|skin|z|0.755|0.629|0.0|shut|0") == 1 && Up("Lantern|Torch|Clubs|-|hand|y|0.5|0.3|0.4|shut|0") == 0, "RULE look kinds: PT_StaffWarboneCall skull up, BlackForestDualMaces heads up, Lantern as it hangs");
    }

    static float[] Turn(ShownPose p, float x, float y, float z)
    {
        float[] a = TrophyPose.Euler(p.Pitch, 0f, p.Roll), b = TrophyPose.Euler(0f, p.Yaw, 0f);
        float X = a[0] * x + a[1] * y + a[2] * z, Y = a[3] * x + a[4] * y + a[5] * z, Z = a[6] * x + a[7] * y + a[8] * z;
        return new[] { b[0] * X + b[1] * Y + b[2] * Z, b[3] * X + b[4] * Y + b[5] * Z, b[6] * X + b[7] * Y + b[8] * Z };
    }
    // Every crossbow hangs level, its upper side to the room, the bow at the same hand, at its own size.
    public static readonly (string name, float x, float y, float z)[] Bows =
    {
        ("CrossbowArbalest", 1.272f, 0.231f, 1.700f), ("CrossbowGold", 1.400f, 0.280f, 1.714f), ("CrossbowRipper", 1.4158f, 0.2933f, 1.8602f), ("CrossbowRipperBlood", 1.4158f, 0.2403f, 1.8602f), ("CrossbowRipperLightning", 1.305f, 0.231f, 1.710f), ("CrossbowRipperNature", 1.418f, 0.231f, 1.789f),
        ("CrossbowDemonHunter_DO", 0.202f, 0.456f, 2.073f), ("CrossbowEvoCoreAshlandsBlood_DO", 1.500f, 0.436f, 2.036f), ("CrossbowEvoCoreBlackforest_DO", 1.235f, 0.362f, 1.879f), ("CrossbowEvoCoreMountain_DO", 1.235f, 0.436f, 2.036f), ("CrossbowEvoCorePlains_DO", 1.339f, 0.436f, 2.036f), ("CrossbowEvoCoreSwamp_DO", 1.235f, 0.436f, 1.973f),
        ("CrossbowEvoRenegadeAshlandsSpirit_DO", 1.605f, 0.533f, 1.831f), ("CrossbowEvoRenegadeBlackforest_DO", 1.540f, 0.348f, 1.427f), ("CrossbowEvoRenegadeMountain_DO", 1.540f, 0.376f, 1.506f), ("CrossbowEvoRenegadePlains_DO", 1.540f, 0.376f, 1.724f), ("CrossbowEvoRenegadeSwamp_DO", 1.540f, 0.376f, 1.506f),
        ("OffhandCrossbowAshlands_DO", 0.416f, 0.369f, 0.491f), ("OffhandCrossbowBronze_DO", 0.398f, 0.225f, 0.391f), ("OffhandCrossbowMistlands_DO", 0.415f, 0.260f, 0.414f), ("OffhandCrossbowMountain_DO", 0.473f, 0.260f, 0.502f),
    };
    static void Crossbows(Action<bool, string> Check)
    {
        string bad = null; int n = 0; var racks = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var b in Bows)
        {
            Check(WornUnits.ClassOf(b.name.StartsWith("Off") ? "Shield" : "Bow", "x", b.name, "Crossbows") == WornClass.Crossbow, $"RULE crossbows: {b.name} is one by its skill");
            string id = WornUnits.Pick(WornClass.Crossbow, b.x, b.y, b.z); racks.TryGetValue(id ?? "none", out int c0); racks[id ?? "none"] = c0 + 1; if (id == null) { bad ??= b.name + ": no rack"; continue; }
            var spec = SectionCatalogue.Get(id); var t = UnitTypes.Get(id); if (!t.Hang) bad ??= $"{b.name} lies on {id}";
            foreach (float dep in new[] { 0.5f, 0.6f }) foreach (float yaw in new[] { 0f, 180f, 90f, -90f }) foreach (int many in new[] { 1, 3 })
            {
                bool ax = CabinetArrange.RunAlongX(yaw); float len = t.Span > 0 ? t.Span : 1f / t.CellsPerLevel, sx = ax ? len : dep, sz = ax ? dep : len; float fr = (float)Math.Round(ax ? Math.Cos(yaw * Math.PI / 180) : Math.Sin(yaw * Math.PI / 180));
                foreach (var q0 in WornUnits.Copies(id, many, b.x, b.y, b.z, sx, spec.SlotH, sz, yaw, 7u, true))
                {
                    var q = q0.Box; n++; var p = ShownOrient.FitLevel(b.x, b.y, b.z, q.Sx, q.Sy, q.Sz, yaw + q.Yaw); if (!q0.Hang || p.Scale < 0.9999f) bad ??= $"{b.name} on {id} yaw {yaw}: scale {p.Scale:F3}";
                    var stock = Turn(p, 0f, 0f, 1f); var top = Turn(p, 0f, 1f, 0f); var room = Turn(new ShownPose { Yaw = yaw }, 0f, 0f, 1f); var hand = Turn(new ShownPose { Yaw = yaw }, 1f, 0f, 0f);
                    if (Math.Abs(stock[1]) > 1e-4f || stock.Zip(hand, (u, v) => u * v).Sum() < 0.999f) bad ??= $"{b.name} yaw {yaw}: the bow end is not at the same hand"; if (top.Zip(room, (u, v) => u * v).Sum() < 0.999f) bad ??= $"{b.name} yaw {yaw}: its upper side is not to the room";
                    float al = Math.Abs(ax ? q.Cx : q.Cz) + (ax ? q.Sx : q.Sz) / 2f, ac = (ax ? q.Cz : q.Cx) * fr, ah = (ax ? q.Sz : q.Sx) / 2f;
                    if (al > len / 2f + 3e-3f || ac + ah > dep / 2f + WornUnits.OutOf(id) + 3e-3f || ac - ah < -dep / 2f - 3e-3f || Math.Abs(q.Cy) + q.Sy / 2f > spec.SlotH / 2f + 3e-3f) bad ??= $"{b.name} on {id} yaw {yaw}: out of its place";
                }
            }
        }
        Check(bad == null && n > 300, $"RULE crossbows: all {Bows.Length} hang level at their own size, upper side to the room, the bow end at the same hand ({string.Join(" ", racks.Select(r => r.Key + "=" + r.Value))}; {bad ?? "ok"})");
        var two = Bows.Where(b => b.z > 0.94f && b.z <= WornUnits.LongTwo && WornUnits.Pick(WornClass.Crossbow, b.x, b.y, b.z) != WornUnits.BigWall).Select(b => b.name).ToList(); var three = Bows.Where(b => b.z > WornUnits.LongTwo && !WornUnits.IsLongWall(WornUnits.Pick(WornClass.Crossbow, b.x, b.y, b.z))).Select(b => b.name).ToList();
        Check(two.Count == 0 && three.Count == 0 && Bows.Where(b => b.name.StartsWith("Off")).All(b => WornUnits.Pick(WornClass.Crossbow, b.x, b.y, b.z) == WornUnits.WidePeg), $"RULE crossbows: up to {WornUnits.LongTwo} m on two metres of wall, longer ones on three, the small ones on one ({string.Join(" ", two.Concat(three))})");
        Check(WornUnits.ClassOf("Bow", "x", "BowFineWood", "Bows") == WornClass.Weapon && WornUnits.ClassOf("Shield", "x", "ShieldWood", "Blocking") == WornClass.Shield && WornUnits.ClassOf("Material", "x", "MoldCrossbow", "Crossbows") == WornClass.None && WornUnits.Pick(WornClass.Weapon, 0.2f, 0.05f, 1.7f) == WornUnits.WeaponWall, "RULE crossbows: a bow, a shield and a mould are none, and keep their racks");
        // Whichever way a mod laid the model, the stock comes onto z with the bow in front, by a true quarter turn.
        string off = null; foreach (int a in new[] { 0, 1, 2 }) foreach (float s in new[] { 1f, -1f })
        {
            var v = new float[3]; v[a] = s; v[(a + 1) % 3] = 0.05f; var t = PartPose.ToFront(v); var w = Enumerable.Range(0, 3).Select(i => t[i * 3] * v[0] + t[i * 3 + 1] * v[1] + t[i * 3 + 2] * v[2]).ToArray();
            float det = t[0] * (t[4] * t[8] - t[5] * t[7]) - t[1] * (t[3] * t[8] - t[5] * t[6]) + t[2] * (t[3] * t[7] - t[4] * t[6]); if (w[2] < 0.99f || Math.Abs(det - 1f) > 1e-5f) off ??= $"axis {a} {s}: {w[2]:F2} det {det:F2}";
        }
        Check(off == null, $"RULE crossbows: any way it is modelled, the bow end comes to the front ({off ?? "ok"})");
        // In a plan: by the game's facts, through the index, a crossbow never gets an upright rack.
        ItemFacts I(string p, string type, string skill) => new ItemFacts { Prefab = p, Token = "$" + p, Type = type, Skill = skill, Ammo = "", Stack = 1, MaxStack = 1, Quality = 1 };
        var items = new List<ItemFacts> { I("CrossbowArbalest", "Bow", "Crossbows"), I("CrossbowRipper", "Bow", "Crossbows"), I("BowFineWood", "Bow", "Bows") }; var kinds = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, null, 1, out _), R13Tests.Index(items), p => p == "BowFineWood" ? (0.3f, 0.05f, 1.7f) : Bows.Where(b => b.name == p).Select(b => ((float, float, float)?)(b.x, b.y, b.z)).First(), true);
        Check(kinds.Where(k => k.Prefab.StartsWith("Cross")).All(k => k.Cabinet == WornUnits.BigWall) && kinds.Single(k => k.Prefab == "BowFineWood").Cabinet == WornUnits.WeaponWall, $"RULE crossbows: the Arbalest and the Ripper take the same rack ({string.Join(" ", kinds.Select(k => k.Prefab + "=" + k.Cabinet))})");
        string look = System.IO.File.ReadAllText(R4Tests.Src("Display/ItemLook.cs")), pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        Check(look.Contains(": hang && Level ? ShownOrient.FitLevel(") && look.IndexOf(": hang && Level ?") < look.IndexOf("WornUnits.IsLongWall(place") && look.Contains("PartPose.ToFront(stock)") && pres.Contains("ScrollRack.Seed(c.Prefab, b, c.Cell), wl.Level);"), "glue: a crossbow's own look says it hangs level, before any other pose is asked");
    }

    // The game's crossed axes, by the matrices of their two parts (rows; read from the model, in the prefab's own frame up to a slight tilt).
    static void CrossedPairs(Action<bool, string> Check)
    {
        float[] A(float x, float y, float z) { float l = (float)Math.Sqrt(x * x + y * y + z * z); x /= l; y /= l; z /= l; float ux = z, uz = -x, m = (float)Math.Sqrt(ux * ux + uz * uz); ux /= m; uz /= m; return new[] { ux, x, uz * y - 0f * z, 0f, 0f, y, ux * z - uz * x, 0f, uz, z, 0f * x - ux * y, 0f }; }   // the part's y along (x, y, z)
        var a = A(0.48f, -0.01f, 0.88f); var b = A(-0.35f, 0.07f, 0.93f); var s0 = new[] { 0.33f, 0.92f, 0.1f }; var s1 = new[] { 0.47f, 0.83f, 0.09f };
        Check(PartPose.Crossed(new[] { a, b }, new[] { s0, s1 }), "RULE crossed: two axes laid across each other (AxeBerzerkr) are not squared up to one of them");
        Check(!PartPose.Crossed(new[] { a }, new[] { s0 }) && !PartPose.Crossed(new[] { a, a }, new[] { s0, s1 }) && !PartPose.Crossed(new[] { a, b }, new[] { s0, new[] { 0.1f, 0.3f, 0.1f } }) && !PartPose.Crossed(new[] { A(-0.31f, -0.04f, 0.95f), A(-0.18f, -0.02f, -0.98f) }, new[] { s0, s0 }), "RULE crossed: one part, two side by side, a small second part, or the nearly parallel pair of knives of the look are as before");
        string look = System.IO.File.ReadAllText(R4Tests.Src("Display/ItemLook.cs")); Check(look.Contains("&& !(pair && PartPose.Crossed(ms, idx.ConvertAll(i => V(cands[i].mesh.bounds.size)))))"), "glue: only a pair held in both hands is asked");
    }

    static ItemFacts Fact(string p, string type, string skill) => new ItemFacts { Prefab = p, Token = "$" + p, Type = type, Skill = skill, Ammo = "", Stack = 1, MaxStack = 1, Quality = 1 };
    static ItemFacts Paper(int i) => Fact("PT_HallRoom_K" + i.ToString("D2"), "Material", "None");
    static SectionPlan Sorted(List<ItemFacts> items, SectionPlan prev)
    {
        var idx = R13Tests.Index(items); var worn = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, null, 1, out var g), idx, R13Tests.SizeOf, true); var with = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, null, 1, out _), idx, R13Tests.SizeOf, false);
        return SectionPlanBuild.Guarded(prev?.Grid ?? g, worn, with, null, 1, UnitTests.Sizes[2].top, prev);
    }
    static HashSet<int> Walls(SectionPlan p, string family) => new HashSet<int>(p.Units.Where(u => !u.Strip && UnitFamilies.Of(u.SpecId) == family).Select(u => u.Run));
    static bool Outside(SectionPlan p, string family) => Walls(p, family).Any(r => p.Grid.Runs[r].Outside);
    // A growing family stays on its wall, then takes another inside wall; outside last.
    static void Indoors(Action<bool, string> Check)
    {
        var pool = LiveStock.Items().Where(i => !CombinedKinds.IsScroll("materials", i.Prefab) && !i.Prefab.StartsWith("PT_HallRoom")).GroupBy(i => i.Prefab).Select(g => g.First()).ToList();
        // The look's numbers: 41, then 58 paper kinds. 90 other kinds: about 40 units; 120: about 48, the walls nearly full.
        string who = null; var said = new List<string>(); int outside90 = 0, inside90 = 0, outside120 = 0, inside120 = 0, sent = 0, torn = 0;
        foreach (int size in new[] { 90, 120 })
        {
            var rng = new Random(size); int units = 0, stayed = 0;
            for (int t = 0; t < 60; t++)
            {
                var gear = pool.OrderBy(_ => rng.Next()).Take(size).ToList(); SectionPlan a = null; foreach (int n in new[] { 0, 13, 41 }) a = Sorted(gear.Concat(Enumerable.Range(0, n).Select(Paper)).ToList(), a);
                var b = Sorted(gear.Concat(Enumerable.Range(0, 58).Select(Paper)).ToList(), a); units += b.Units.Count(u => u.SpecId != SectionCatalogue.Generic); if (UnitFamilies.Runs(b)["papers"] > 1) torn++;
                if (!b.Fresh) foreach (var f in UnitFamilies.Runs(a).Keys) if (f != "raw" && f != "papers" && !Outside(a, f) && Outside(b, f)) { sent++; who ??= $"{size}/{t} {f}"; }
                if (Outside(a, "papers")) continue; bool o = Outside(b, "papers"); if (size == 90) { inside90++; if (o) outside90++; } else { inside120++; if (o) outside120++; }
                if (Walls(b, "papers").SetEquals(Walls(a, "papers"))) stayed++;
            }
            said.Add($"{units / 60} units: stayed on the wall {stayed}");
        }
        System.Console.WriteLine($"  INDOORS 41 to 58 papers, 60 stocks each: {string.Join(", ", said)}; went outside {outside90} of {inside90} and, nearly full, {outside120} of {inside120}; other families sent out {sent}; torn {torn}");
        Check(inside90 == 60 && outside90 == 0, $"RULE indoors: growing from 41 to 58 kinds in a building of the look's size, no paper cabinet that stood inside goes outside ({outside90} of {inside90})");
        Check(sent == 0 && torn == 0, $"RULE indoors: no other family is sent outside to make room, and none is torn ({sent}, {torn}; {who ?? "ok"})");
        // Round 26 brings other families in while places are free, so these rooms are fuller: 11 of 51 (8 of 57 before).
        Check(inside120 >= 45 && outside120 <= 11, $"RULE indoors: with the walls nearly full most still stay in; the rest had no place inside with two neighbours lifted ({outside120} of {inside120})");
        // By hand: one wall with a free metre at its far end, goods between. The papers stay on their own wall, a neighbour makes room; another wall and the lean-to are both free.
        var g = SectionGrid.Build(ShelfLayout.Runs(UnitTests.Sizes[2].s, UnitTests.Sizes[2].w, UnitTests.Sizes[2].h, UnitTests.Sizes[2].d), UnitTests.Sizes[2].w, UnitTests.Sizes[2].h);
        PackKind K(string cab, int i) => new PackKind { Key = cab + i.ToString("D3"), Prefab = cab + i, SectionId = "x", Cabinet = cab, Stacks = 1, Fullness = 1f };
        int left = g.Runs.FindIndex(r => r.Name == "left"), back = g.Runs.FindIndex(r => r.Name == "back"); var sr = SectionCatalogue.Get(SectionCatalogue.ScrollRack); var em = SectionCatalogue.Get(SectionCatalogue.TubStack);
        SectionPlan Hand(int run, int blocked)
        {
            var p = new SectionPlan { Grid = g, Density = 1, Middle = MiddleUse.None }; int o = 0; void U(UnitSpec s, int ord, int c, int r) { var q = g.At(run, c, r); p.Units.Add(new PlacedUnit { SpecId = s.Id, GroupId = s.Id, Ordinal = ord, Run = run, Col = c, Row = r, Wide = s.Wide, Tall = s.Tall, Levels = s.Levels, Pitch = s.Pitch, SlotH = s.SlotH, Base = q.Cy - q.Sy / 2f + s.Lift, Lift = s.Lift }); }
            for (int r = 0; r < g.Rows(run); r++) U(sr, r, 0, r); for (int c = 1; c <= blocked; c++) for (int r = 0; r < g.Rows(run); r++) U(em, o++, c, r); return p;
        }
        List<PackKind> Stock(int papers, int embers) => Enumerable.Range(0, papers).Select(i => K(SectionCatalogue.ScrollRack, i)).Concat(Enumerable.Range(0, embers).Select(i => K(CabinetFamilies.TubShelf, i))).ToList();
        int rows = g.Rows(left); var before = Hand(left, 2); var after = SectionPacker.PackWallsFirst(g, Stock(sr.Cells * (rows + 2), em.Cells * 2 * rows), 1, 2400, before);
        Check(em.Tall == 1 && !after.Fresh && Walls(after, "papers").SetEquals(new[] { left }) && UnitFamilies.Runs(after)["papers"] == 1, $"RULE indoors: shut in by a neighbour, a growing family stays on its own wall ({string.Join(" ", Walls(after, "papers").Select(r => g.Runs[r].Name))}{(after.Fresh ? ", afresh" : "")})");
        // Too large for its own wall: another inside wall, though the lean-tos are empty.
        int most = g.Cols(back) * g.Rows(back); before = Hand(back, 1); after = SectionPacker.PackWallsFirst(g, Stock(sr.Cells * (most + 1), em.Cells * g.Rows(back)), 1, 2400, before);
        Check(most < g.Cols(left) * rows && !Outside(after, "papers") && UnitFamilies.Runs(after)["papers"] == 1 && !Walls(after, "papers").Contains(back), $"RULE indoors: too large for its own wall it takes another inside wall before any lean-to ({string.Join(" ", Walls(after, "papers").Select(r => g.Runs[r].Name))})");
        // Ore bins belong on a lean-to: ten of them, too many beside the other families there whichever two are lifted, go to the other lean-to, not into the room.
        int lo = g.Runs.FindIndex(r => r.Outside), lo2 = g.Runs.FindIndex(lo + 1, r => r.Outside); var bin = SectionCatalogue.Get(SectionCatalogue.OreBin); var food = SectionCatalogue.Get(SectionCatalogue.FoodBoard); var hand = new SectionPlan { Grid = g, Density = 1, Middle = MiddleUse.None };
        void V(UnitSpec s, int ord, int c) { var q = g.At(lo, c, 0); hand.Units.Add(new PlacedUnit { SpecId = s.Id, GroupId = s.Id, Ordinal = ord, Run = lo, Col = c, Row = 0, Wide = 1, Tall = 1, Levels = s.Levels, Pitch = s.Pitch, SlotH = s.SlotH, Base = q.Cy - q.Sy / 2f + s.Lift, Lift = s.Lift }); }
        V(em, 0, 0); V(em, 1, 1); V(bin, 0, 2); V(food, 0, 3); V(food, 1, 4); for (int c = 5; c < g.Cols(lo); c++) V(sr, c - 5, c);
        var stock2 = Enumerable.Range(0, 10 * bin.Cells).Select(i => K(CabinetFamilies.OreBin, i)).Concat(Enumerable.Range(0, 2 * em.Cells).Select(i => K(CabinetFamilies.TubShelf, i))).Concat(Enumerable.Range(0, 2 * food.Cells).Select(i => K(CabinetFamilies.FoodBoard, i))).Concat(Enumerable.Range(0, (g.Cols(lo) - 5) * sr.Cells).Select(i => K(SectionCatalogue.ScrollRack, i))).ToList();
        after = SectionPacker.PackWallsFirst(g, stock2, 1, 2400, hand);
        Check(!after.Fresh && after.Units.Count(u => u.SpecId == bin.Id) == 10 && Walls(after, "raw").SetEquals(new[] { lo2 }), $"RULE indoors: bins shut in on one lean-to go to the other, not into the room ({string.Join(" ", Walls(after, "raw").Select(r => g.Runs[r].Name))}{(after.Fresh ? ", afresh" : "")})");
    }

    // The same goods, first drawing: one plan, whatever order they came in. That a plan LEFT by a player can stand elsewhere is a known limit (RESULTS, round 22): it depends on
    // the sorts before it. Since round 23 the running game remembers the plan left (R23Tests); a rejoin, a restart and a second player still get a first drawing of their own. This pins both, so that a change of either is seen.
    static void SameGoods(Action<bool, string> Check)
    {
        var pool = LiveStock.Items().GroupBy(i => i.Prefab).Select(x => x.First()).ToList(); var rng = new Random(5); int order = 0, history = 0;
        for (int t = 0; t < 12; t++)
        {
            var some = pool.OrderBy(_ => rng.Next()).Take(60).ToList(); if (SectionPlan.UnitsMoved(Sorted(some, null), Sorted(some.OrderBy(_ => rng.Next()).ToList(), null)) > 0) order++;
            SectionPlan By(params int[] cuts) { SectionPlan p = null; foreach (int c in cuts) p = Sorted(some.Take(c).ToList(), p); return p; } if (SectionPlan.UnitsMoved(By(20, 40, 60), By(30, 45, 60)) > 0) history++;
        }
        Check(order == 0, $"RULE same goods: a first drawing depends on the goods alone, not on their order ({order} of 12 differ)");
        Check(history > 0, $"KNOWN LIMIT same goods: two ways to the same goods end in two layouts ({history} of 12), so after a rejoin, or for a second player, the layout can differ from the one left");
    }

    // Every closed front is one solid part, its line runs over its whole height and stands clear of it.
    static void Fronts(Action<bool, string> Check)
    {
        string solid = null, line = null, hidden = null; int fronts = 0, lines = 0; var pool = LiveStock.Items().GroupBy(i => i.Prefab).Select(x => x.First()).ToList(); var rng = new Random(524);
        for (int t = 0; t < 24; t++)
        {
            var p = Sorted(pool.OrderBy(_ => rng.Next()).Take(15 + 5 * t).ToList(), null);
            foreach (var cab in CabinetRuns.Of(p))
            {
                var r = p.Grid.Runs[cab.Run]; var parts = CabinetRuns.Parts(cab, p.Grid, Layout.StyleOf(Size.Warehouse)); float back = r.AlongZ ? (r.FaceX > 0 ? r.X0 : r.X1) : (r.FaceZ > 0 ? r.Z0 : r.Z1), sign = r.AlongZ ? r.FaceX : r.FaceZ;
                float A(PartBox q) => r.AlongZ ? q.Cz : q.Cx; float SA(PartBox q) => r.AlongZ ? q.Sz : q.Sx; float SC(PartBox q) => r.AlongZ ? q.Sx : q.Sz; float Face(PartBox q) => ((r.AlongZ ? q.Cx : q.Cz) - back) * sign + SC(q) / 2f;
                var felt = parts.Where(q => q.Name == RingBed.Felt).ToList();
                foreach (var d in parts.Where(q => q.Name != RingBed.Felt && Math.Abs(SC(q) - CabinetRuns.DoorT) < 1e-4f && Math.Abs(Face(q) - (r.Depth - CabinetRuns.DoorIn)) < 1e-3f && q.Sy > 0.05f && SA(q) > 0.5f))
                {
                    fronts++; if (!CabinetRuns.IsFront(d)) solid ??= $"stock {t} {r.Name}: {d.Name}"; if (d.Sy < 0.9f) continue;   // the strip over a low lid has no door
                    var own = felt.Where(q => Math.Abs(A(q) - A(d)) < SA(d) / 2f + 0.05f && q.Sy > 0.3f && Math.Abs(q.Cy - d.Cy) < 0.01f).ToList();
                    if (own.Count(q => Math.Abs(q.Sy - d.Sy) < 1e-3f) < (int)Math.Round(SA(d))) line ??= $"stock {t} {r.Name}: a front {d.Sy:F2} high and {SA(d):F0} wide has {own.Count} whole lines";
                    foreach (var q in own) { lines++; if (Face(q) < Face(d) + 0.006f) hidden ??= $"{(Face(q) - Face(d)) * 1000:F0} mm"; }
                }
            }
        }
        Check(solid == null && fronts > 50, $"RULE fronts: every closed front is the game's solid beam part, never the floor part with its slit ({fronts} fronts; {solid ?? "ok"})");
        Check(line == null && lines > 50, $"RULE fronts: a door's line runs over its front's whole height, one a metre ({lines} lines; {line ?? "ok"})");
        Check(hidden == null, $"RULE fronts: a line stands clear of its front ({hidden ?? "ok"})");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        Check(pres.Contains("if (CabinetRuns.IsFront(parts[i])) for (int k = had; k < r.childCount; k++) Still(r.GetChild(k));") && pres.Contains("s.SetFloat(\"_RippleDistance\", 0f);") && pres.Contains("still[ms[i]] = s = new Material(ms[i])"), "glue: a front is drawn with a copy of its material that does not move, one copy a material; the game's own is not written");
    }
}
