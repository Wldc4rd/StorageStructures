// Round 20 : one end up per hung kind, no magenta copy, cabinets of one run alike and closed, one sized cabinet a family.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class R20Tests
{
    public static void Run(Action<bool, string> Check)
    {
        Ends(Check); Poses(Check); Magenta(Check);
        Carcass(Check); Fit(Check); OneCabinet(Check); Plain(Check);
    }

    // A stick from lo to hi along an axis, `w0` broad in the low quarter, `w1` in the high one, thin between.
    static List<float> Stick(int axis, float lo, float hi, float w0, float w1)
    {
        var L = new List<float>();
        for (int i = 0; i <= 40; i++)
        {
            float t = i / 40f, w = t <= 0.2f ? w0 : t >= 0.8f ? w1 : 0.04f;
            foreach (int s in new[] { -1, 1 }) { var q = new float[3]; q[axis] = lo + t * (hi - lo); q[(axis + 1) % 3] = s * w / 2f; q[(axis + 2) % 3] = s * 0.02f; L.AddRange(q); }
        }
        return L;
    }

    static int UpEnd(EndRule r, float[] lo, float[] hi, float[] grip, List<float> pts) => HungEnds.UpEnd(r, new HungEnds.Model { Lo = lo, Hi = hi, Grip = grip, Points = pts });
    static void Ends(Action<bool, string> Check)
    {
        EndRule R(string t, string s, string p = "X") => HungEnds.RuleFor(t, s, p);
        Check(new[] { ("OneHandedWeapon", "Axes"), ("OneHandedWeapon", "Clubs"), ("TwoHandedWeapon", "Axes"), ("TwoHandedWeapon", "Clubs"), ("TwoHandedWeapon", "Polearms"), ("OneHandedWeapon", "Spears"), ("TwoHandedWeapon", "Pickaxes"), ("TwoHandedWeapon", "ElementalMagic"), ("TwoHandedWeapon", "BloodMagic"), ("Tool", "Swords"), ("Torch", "Clubs"), ("Bow", "Crossbows"), ("TwoHandedWeaponLeft", "Crossbows") }.All(x => R(x.Item1, x.Item2) == EndRule.HeadUp),
            "RULE ends: everything with a haft hangs head up (axe, mace, pick, tool, torch, spear, polearm, staff, crossbow)");
        Check(R("OneHandedWeapon", "Swords") == EndRule.GripUp && R("TwoHandedWeapon", "Swords") == EndRule.GripUp && R("OneHandedWeapon", "Knives") == EndRule.GripUp, "RULE ends: swords and knives hang hilt up, point down");
        Check(R("Shield", "Blocking") == EndRule.NarrowDown, "RULE ends: a shield's narrow end is down");
        Check(R("Bow", "Bows") == EndRule.None && R("TwoHandedWeaponLeft", "Bows") == EndRule.None && R("TwoHandedWeapon", "Unarmed") == EndRule.None && R("Trinket", "Swords") == EndRule.None && R("Material", "Swords") == EndRule.None && R(null, null) == EndRule.None, "RULE ends: bows, fists and what is no weapon hang as before");
        Check(R("Torch", "Clubs", "Lantern") == EndRule.None && R("OneHandedWeapon", "Swords", "Tankard_dvergr") == EndRule.None && R("OneHandedWeapon", "Clubs", "ClubIron") == EndRule.HeadUp, "RULE ends: a lantern and a mug stay as they hang");
        Check(HungEnds.GripEnd(0f, 1f, 0.1f) == -1 && HungEnds.GripEnd(0f, 1f, 0.9f) == 1 && HungEnds.GripEnd(0f, 1f, 0.42f) == 0 && HungEnds.GripEnd(-1f, 0.2f, 0f) == 1, "RULE ends: the end nearer the hand is the grip; held at the middle: neither");
        // Every rule on every axis, laid both ways round: the same end comes up.
        string bad = null; int n = 0;
        foreach (int ax in new[] { 0, 1, 2 }) foreach (bool turned in new[] { false, true })
        {
            float w0 = turned ? 0.3f : 0.05f, w1 = turned ? 0.05f : 0.3f; var pts = Stick(ax, -0.5f, 0.5f, w0, w1); int head = turned ? -1 : 1;
            var lo = new[] { -0.15f, -0.15f, -0.15f }; var hi = new[] { 0.15f, 0.15f, 0.15f }; lo[ax] = -0.5f; hi[ax] = 0.5f;
            var grip = new float[3]; grip[ax] = -0.35f * head; var mid = new float[3];
            void Is(int got, int want, string what) { n++; if (got != want) bad ??= $"{what} axis {ax} turned {turned}: {got}"; }
            Is(UpEnd(EndRule.HeadUp, lo, hi, grip, null), head, "axe by its grip");
            Is(UpEnd(EndRule.HeadUp, lo, hi, mid, pts), head, "polearm held at its middle, by its broad end");
            Is(UpEnd(EndRule.HeadUp, lo, hi, null, pts), head, "axe without a hand's place");
            Is(UpEnd(EndRule.GripUp, lo, hi, grip, null), -head, "sword by its grip");
            Is(UpEnd(EndRule.NarrowDown, lo, hi, null, pts), head, "shield");
            Is(UpEnd(EndRule.HeadUp, lo, hi, null, null), 0, "nothing known");
            Is(UpEnd(EndRule.None, lo, hi, grip, pts), 0, "no rule");
        }
        Check(bad == null && n == 42, $"RULE ends: the same end comes up however the model is laid ({n} cases; {bad ?? "ok"})");
        Check(UpEnd(EndRule.HeadUp, new[] { 0f, 0f, 0f }, new[] { 0.3f, 0.35f, 0.2f }, new[] { 0.1f, 0.2f, 0.1f }, Stick(1, 0f, 0.35f, 0.3f, 0.05f)) == 0, "RULE ends: a squat thing held near its middle is left as it is");
    }

    // A point of the look after Unity's Euler(pitch, 0, roll) and the holder's yaw.
    static float[] Turn(ShownPose p, float x, float y, float z)
    {
        float[] a = TrophyPose.Euler(p.Pitch, 0f, p.Roll), b = TrophyPose.Euler(0f, p.Yaw, 0f);
        float X = a[0] * x + a[1] * y + a[2] * z, Y = a[3] * x + a[4] * y + a[5] * z, Z = a[6] * x + a[7] * y + a[8] * z;
        return new[] { b[0] * X + b[1] * Y + b[2] * Z, b[3] * X + b[4] * Y + b[5] * Z, b[6] * X + b[7] * Y + b[8] * Z };
    }
    static void Poses(Action<bool, string> Check)
    {
        string bad = null; int n = 0;
        foreach (var (x, y, z) in new[] { (1f, 0.1f, 0.3f), (0.3f, 0.1f, 1f), (0.3f, 1f, 0.1f), (0.1f, 1f, 0.3f) }) foreach (float yaw in new[] { 0f, 90f, 180f, -90f }) foreach (bool face in new[] { true, false }) foreach (int up in new[] { -1, 0, 1 })
        {
            var p0 = face ? ShownOrient.FitHungFace(x, y, z, 2f, 2f, 2f, yaw) : ShownOrient.FitHung(x, y, z, 2f, 2f, 2f, yaw); var p = ShownOrient.EndUp(p0, up); n++;
            int ax = ShownOrient.HungAxis(x, y, z); var e = new float[3]; e[ax] = 1f; float h = Turn(p, e[0], e[1], e[2])[1];
            int want = up == 0 ? ShownOrient.HungUp(ax) : up;
            if (Math.Abs(h - want) > 1e-4f) bad ??= $"({x} {y} {z}) yaw {yaw} up {up}: the high end is at {h:F2}";
            // The side toward the room stays the same one, and no size changes.
            var f = ax == 1 ? new[] { 0f, 0f, 1f } : new[] { 0f, 1f, 0f }; var r0 = Turn(p0, f[0], f[1], f[2]); var r = Turn(p, f[0], f[1], f[2]);
            if (Enumerable.Range(0, 3).Any(i => Math.Abs(r[i] - r0[i]) > 1e-4f) || p.Scale != p0.Scale || p.Height != p0.Height || p.FootX != p0.FootX || p.FootZ != p0.FootZ) bad ??= $"({x} {y} {z}) yaw {yaw} up {up}: another side to the room";
        }
        Check(bad == null && n == 96, $"RULE ends: turned over, the chosen end is up and the same side faces the room, at the same size ({n} poses; {bad ?? "ok"})");
        string look = System.IO.File.ReadAllText(R4Tests.Src("Display/ItemLook.cs"));
        Check(System.Text.RegularExpressions.Regex.Matches(look, @"ShownOrient\.EndUp\(ShownOrient\.FitHung").Count == 2 && !look.Contains(": ShownOrient.FitHung"), "glue: both ways of hanging a thing go through the one rule");
        Check(look.Contains("l.UpEnd = HungEnds.UpEnd(HungEnds.RuleFor(l.ItemType, l.Skill, l.Prefab), new HungEnds.Model { Lo = V(l.B.min), Hi = V(l.B.max), Grip = l.grip, Forward = l.forward, Ground = l.ground,") && look.Contains("prefab.transform.Find(\"equipoffset\")"), "glue: the end is worked out once a kind from the game's own hand place and the model's points");
    }

    static void Magenta(Action<bool, string> Check)
    {
        Check(DrawableMaterial.Fault(true, "Custom/Creature", true) == null && DrawableMaterial.Fault(false, null, false) != null && DrawableMaterial.Fault(true, null, false) != null && DrawableMaterial.Fault(true, "", true) != null
            && DrawableMaterial.Fault(true, DrawableMaterial.ErrorShader, true) != null && (DrawableMaterial.Fault(true, "Some/Shader", false) ?? "").Contains("Some/Shader"), "RULE magenta: no material, no shader, the error shader or a shader this card cannot run is a fault; anything else is not");
        Check(DrawableMaterial.Line("SomeFists", "mesh", "no shader").Contains("'SomeFists'"), "RULE magenta: the log line names the prefab");
        PackKind K(string p, string s, string cab) => new PackKind { Key = p, Prefab = p, SectionId = s, Cabinet = cab, Stacks = 1, Fullness = 1f };
        var L = SectionPlanBuild.BrokenRoutes(new List<PackKind> { K("BadFists", "x", WornUnits.ToolWall), K("Good", "x", WornUnits.ToolWall), K("PT_EnchantScroll", "materials", SectionCatalogue.ScrollRack) }, p => p != "Good");
        Check(L[0].Cabinet == null && L[0].Worn && L[1].Cabinet == WornUnits.ToolWall && !L[1].Worn && L[2].Cabinet == SectionCatalogue.ScrollRack, "RULE magenta: such a kind goes to a plain shelf; a good one and a scroll (drawn as a roll) keep their place");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs")), look = System.IO.File.ReadAllText(R4Tests.Src("Display/ItemLook.cs"));
        int at = pres.IndexOf("ItemLook.IsBroken(c.Prefab)) { made += PictureCrate(");
        Check(at > 0 && at < pres.IndexOf("if (type.Arrange == WornUnits.AWorn)") && pres.Contains("SectionPlanBuild.BrokenRoutes(ks, ItemLook.IsBroken);"), "glue: a broken kind is drawn as a crate with its picture before any way of drawing its model");
        Check(look.IndexOf("if (SayBroken())") > 0 && look.IndexOf("if (SayBroken())") < look.IndexOf("mr.sharedMaterials = p.Mats;") && look.Contains("warned.Add(\"magenta:\" + Prefab)"), "glue: no broken look is ever built, and the log has one line a kind");
    }

    static (SectionPlan p, SectionGrid g) Packed(List<ItemFacts> items, CabinetMap map, (Size s, float w, float h, float d, int top) z)
    {
        var idx = R13Tests.Index(items); var worn = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, map, 1, out var g, z), idx, R13Tests.SizeOf, true);
        var with = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, map, 1, out _, z), idx, R13Tests.SizeOf, false);
        return (SectionPlanBuild.Guarded(g, worn, with, null, 1, z.top, null), g);
    }
    static IEnumerable<(string name, SectionPlan p, SectionGrid g, (Size s, float w, float h, float d, int top) z)> Buildings()
    {
        foreach (var z in UnitTests.Sizes) foreach (var (name, items) in new[] { ("real stock", LiveStock.Items()), ("Loose", R7Tests.Loose()), ("Storehouse stock", R12Tests.StorehouseStock()), ("Variety", UnitTests.Variety(z.top)) })
        { var (p, g) = Packed(items, z.s == Size.Warehouse ? R12Tests.Lists() : null, z); yield return (z.s + " " + name, p, g, z); }
    }

    // The boards of a building's cabinets, against every place of every rack in use.
    static void Carcass(Action<bool, string> Check)
    {
        string hidden = null, open = null, bare = null, line = null, ends = null, outside = null, inWay = null, wide = null; int places = 0, cabinets = 0, boards = 0, metres = 0, gaps = 0;
        foreach (var (name, p, g, z) in Buildings())
        {
            var st = Layout.StyleOf(z.s); var cabs = CabinetRuns.Of(p); var all = cabs.ToDictionary(c => c, c => CabinetRuns.Parts(c, g, st)); cabinets += cabs.Count; boards += all.Values.Sum(x => x.Count); metres += cabs.Sum(c => c.Wide);
            foreach (var run in cabs.GroupBy(c => c.Run))
            {
                var r = g.Runs[run.Key]; float back = r.AlongZ ? (r.FaceX > 0 ? r.X0 : r.X1) : (r.FaceZ > 0 ? r.Z0 : r.Z1), sign = r.AlongZ ? r.FaceX : r.FaceZ;
                float A(PartBox q) => r.AlongZ ? q.Cz : q.Cx; float SA(PartBox q) => r.AlongZ ? q.Sz : q.Sx; float C(PartBox q) => ((r.AlongZ ? q.Cx : q.Cz) - back) * sign; float SC(PartBox q) => r.AlongZ ? q.Sx : q.Sz;
                var L = run.OrderBy(c => c.Col).ToList(); var parts = L.SelectMany(c => all[c]).ToList(); float top = r.BaseY + L[0].Rows * SectionGrid.SectionH;
                bool lean = r.Outside;   // since round 26 a lean-to has cabinets only where goods stand, each as high as its own units (R26Tests.LeanTos)
                // One after another with nothing between, all as high; the first starts and the last ends the part in use.
                for (int i = 1; i < L.Count && !lean; i++) if (L[i].Col != L[i - 1].Col + L[i - 1].Wide || L[i].Rows != L[0].Rows) line ??= $"{name} {r.Name}: a gap or another height at {L[i].Col}";
                if (!lean && parts.Any(q => q.Cy + q.Sy / 2f > top + 1e-3f)) line ??= $"{name} {r.Name}: a board over the top line";
                // Closed ends: one full board of the whole depth and height at both ends and between every two cabinets.
                var up = parts.Where(q => Math.Abs(q.Sy - (top - r.BaseY)) < 1e-3f && SC(q) > r.Depth && SA(q) < 0.05f).ToList();
                float At(int col) => r.AlongZ ? r.Z1 - col : r.X0 + col;
                if (!lean && (up.Count != L.Count + 1 || L.Any(c => !up.Any(q => Math.Abs(A(q) - At(c.Col)) < 0.03f)) || !up.Any(q => Math.Abs(A(q) - At(L[^1].Col + L[^1].Wide)) < 0.03f))) ends ??= $"{name} {r.Name}: {up.Count} ends for {L.Count} cabinets";
                var own = p.Units.Where(u => u.Run == run.Key && u.Cells.Count > 0).SelectMany(u => { var ur = u.UnitRun(g); return Enumerable.Range(0, u.Wide).SelectMany(b => UnitTypes.BayParts(UnitTypes.Get(SectionCatalogue.Get(u.SpecId).Draw), ur, b, st)); }).ToList();
                // No bare wall: at 12 points of every place something upright stands between the room and the wall: a back or a door. And one top over every metre.
                for (int col = L[0].Col; col < L[^1].Col + L[^1].Wide && !lean; col++)
                {
                    for (int row = 0; row < L[0].Rows; row++) foreach (float da in new[] { 0.05f, 0.12f, 0.5f, 0.88f, 0.95f }) foreach (float dy in new[] { 0.1f, 0.35f, 0.6f, 0.9f, 0.96f, 0.975f, 0.99f })
                    {
                        places++; float a = At(col) + (r.AlongZ ? -da : da), y = r.BaseY + row + dy;
                        if (!parts.Concat(own).Any(q => (SC(q) <= 0.13f || dy > 0.95f) && Math.Abs(a - A(q)) <= SA(q) / 2f && Math.Abs(y - q.Cy) <= q.Sy / 2f)) bare ??= $"{name} {r.Name} metre {col} row {row} at {da} {dy} ({p.CoverOf(run.Key, col, row)?.SpecId})";
                    }
                    float m = At(col) + (r.AlongZ ? -0.5f : 0.5f);
                    if (!parts.Concat(own).Any(q => Math.Abs(q.Cy + q.Sy / 2f - top) < 0.011f && SC(q) > r.Depth - 0.05f && Math.Abs(m - A(q)) <= SA(q) / 2f)) line ??= $"{name} {r.Name} metre {col}: no top at the line";
                }
                if (L.Any(c => c.Wide > CabinetRuns.MaxWide && !p.Units.Any(u => u.Run == run.Key && u.Cells.Count > 0 && u.Col > c.Col - 1 && u.Col + u.Wide <= c.Col + c.Wide && u.Wide > 1))) wide ??= $"{name} {r.Name}";
                // No board of ours through the goods: their places keep clear of every back, door and top.
                foreach (var u in p.Units.Where(u => u.Run == run.Key && u.Cells.Count > 0))
                {
                    var t = UnitTypes.Get(SectionCatalogue.Get(u.SpecId).Draw); var ur = u.UnitRun(g); var one = new List<Rack> { ur }; var pl = ShelfLayout.Places(one); var inf = ShelfLayout.BayInfos(one); int per = ur.Levels * t.CellsPerLevel;
                    // A gap between a unit's own lid and the top of its section is closed at the front (nothing of the unit's own stands up there).
                    float lid = ShelfLayout.LevelY(ur, ur.Levels - 1) + ur.SlotH, roof = r.BaseY + u.Row + u.Tall;
                    for (int b = 0; b < u.Wide && !u.Strip; b++)
                        if (roof - lid > 0.1f && !UnitTypes.BayParts(t, ur, b, st).Any(q => q.Cy + q.Sy / 2f > lid + 0.02f)) { gaps++; float m = At(u.Col + b) + (r.AlongZ ? -0.5f : 0.5f), y = (lid + roof - 0.05f) / 2f; if (!parts.Any(q => C(q) > r.Depth / 2f && SC(q) < 0.05f && Math.Abs(m - A(q)) <= SA(q) / 2f && Math.Abs(y - q.Cy) <= q.Sy / 2f)) open ??= $"{name} {r.Name} {u.SpecId} at {u.PlaceKey}"; }
                    foreach (var c in u.Cells)
                    {
                        // No door before goods: nothing thin at the front of the rack over the middle of a place with something in it.
                        { var v = ShelfLayout.CellPlaceIn(ur, pl, inf[Math.Min(inf.Count - 1, c.Cell / per)], t, c.Cell % per); float va = r.AlongZ ? v.Cz : v.Cx; if (parts.Any(q => C(q) > r.Depth / 2f && SC(q) < 0.05f && Math.Abs(va - A(q)) < SA(q) / 2f && Math.Abs(v.Cy - q.Cy) < q.Sy / 2f)) hidden ??= $"{name} {r.Name} {u.SpecId} at {u.PlaceKey}"; }
                        var q = ShelfLayout.CellPlaceIn(ur, pl, inf[Math.Min(inf.Count - 1, c.Cell / per)], t, c.Cell % per); float sx = q.Sx - 0.13f, sy = q.Sy - 0.02f, sz = q.Sz - 0.13f;
                        var hit = parts.FirstOrDefault(b => Math.Abs(b.Cx - q.Cx) < (b.Sx + sx) / 2f && Math.Abs(b.Cy - q.Cy) < (b.Sy + sy) / 2f && Math.Abs(b.Cz - q.Cz) < (b.Sz + sz) / 2f); if (hit.Name != null) inWay ??= $"{name} {r.Name} {u.SpecId} at {u.PlaceKey}: {hit}";
                    }
                }
                var bad = (r.Outside ? ShelfLayout.CheckOutside(parts, z.w + 2f * CabinetRuns.Proud, z.h, z.d) : Layout.Check(parts, z.w, z.h, z.d)).Where(e => !e.Contains("parts > budget") && e != "unknown part " + RingBed.Felt).ToList(); if (bad.Count > 0) outside ??= $"{name} {r.Name}: {bad[0]}";
            }
        }
        System.Console.WriteLine($"  CARCASS {cabinets} cabinets over {metres} metres in 12 buildings, {boards} boards ({boards / (float)metres:F1} a metre)");
        Check(bare == null && places > 10000, $"RULE cabinets: no bare wall behind or between the units of a run ({places} points; {bare ?? "ok"})");
        Check(line == null, $"RULE cabinets: one after another with no gap, one height and one top line a run ({line ?? "ok"})");
        Check(ends == null, $"RULE cabinets: both ends closed, one board between two cabinets, all of one depth ({ends ?? "ok"})");
        Check(inWay == null, $"RULE cabinets: no board of a cabinet stands in the goods ({inWay ?? "ok"})");
        Check(hidden == null, $"RULE cabinets: no closed door stands before goods ({hidden ?? "ok"})");
        Check(open == null && gaps > 20, $"RULE cabinets: the gap over a unit's own lid is closed ({gaps} gaps; {open ?? "ok"})");
        Check(outside == null, $"RULE cabinets: every board is a game part, inside the building or its lean-to, none twice ({outside ?? "ok"})");
        Check(wide == null, $"RULE cabinets: wider than four metres only where units interlock ({wide ?? "ok"})");
        // Drawn again only when a unit came, went, or fell empty.
        var (q0, _) = Packed(R7Tests.Loose(), null, UnitTests.Sizes[2]); var was = CabinetRuns.Of(q0).ToDictionary(c => c.Key, c => c.Signature);
        foreach (var u in q0.Units) foreach (var c in u.Cells) { c.Stacks += 3; c.Models++; }
        var (same, gone) = CabinetRuns.Changed(was, CabinetRuns.Of(q0));
        q0.Units.First(u => u.Cells.Count > 0 && u.Col > 0).Cells.Clear(); var (some, _) = CabinetRuns.Changed(was, CabinetRuns.Of(q0));
        Check(same.Count == 0 && gone.Count == 0 && some.Count >= 1, $"RULE cabinets: more goods in the same units draw no board again; an emptied unit redraws its cabinet ({same.Count}, {some.Count} of {was.Count})");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs")), pick = System.IO.File.ReadAllText(R4Tests.Src("Display/PickTableBuild.cs"));
        Check(pres.Contains("Carcasses(next);") && pres.Contains("cabRoots.Clear(); cabDrawn.Clear();") && pick.Contains("CabinetRuns.Parts(c, plan.Grid, st)"), "glue: the carcasses follow the section plan, go with the units, and close the crosshair name");
    }

    static void Fit(Action<bool, string> Check)
    {
        var g = SectionGrid.Build(ShelfLayout.Runs(Size.Warehouse, 10, 6, 12), 10, 6); var left = g.Runs[0]; int rows = g.Rows(0);
        List<CabinetFit.Box> Into(params (string id, int n)[] x) => CabinetFit.Into(x.SelectMany(y => Enumerable.Range(0, y.n).Select(o => new CabinetFit.Item { Spec = SectionCatalogue.Get(y.id), Ordinal = o })).ToList(), left, rows);
        string W(List<CabinetFit.Box> b) => string.Join("+", b.Select(x => x.Wide));
        string tub = SectionCatalogue.TubStack, larder = SectionCatalogue.Larder;
        Check(rows == 3 && W(Into((tub, 1))) == "1" && W(Into((tub, 3))) == "1" && W(Into((tub, 4))) == "2" && W(Into((tub, 7))) == "3" && W(Into((tub, 12))) == "4", "RULE sizes: a cabinet is as wide as its goods need, 1 to 4 metres, three units high");
        Check(W(Into((tub, 13))) == "4+1" && W(Into((tub, 26))) == "4+4+1", "RULE sizes: past four metres a second cabinet, then a third");
        Check(W(Into((larder, 2), (tub, 2))) == "2" && Into((larder, 2), (tub, 2))[0].Held.Where(h => h.Item < 2).All(h => h.Row == 0), "RULE sizes: two-row units on the floor row, one-row units over them, in one cabinet");
        Check(W(Into((WornUnits.LongWall6, 1))) == "6", "RULE sizes: one unit wider than that keeps its own width");
        string bad = null; int n = 0; var rng = new Random(20); var ids = SectionCatalogue.All.Where(s => s.Id != SectionCatalogue.Generic).Select(s => s.Id).ToArray();
        for (int t = 0; t < 400; t++)
        {
            var items = Enumerable.Range(0, 1 + rng.Next(14)).Select(o => new CabinetFit.Item { Spec = SectionCatalogue.Get(ids[rng.Next(ids.Length)]), Ordinal = o }).ToList(); var b = CabinetFit.Into(items, left, rows); if (b == null) { bad ??= "none"; continue; }
            if (!b.SelectMany(x => x.Held.Select(h => h.Item)).OrderBy(i => i).SequenceEqual(Enumerable.Range(0, items.Count))) bad ??= "a unit lost or twice";
            foreach (var x in b)
            {
                var c = new HashSet<(int, int)>(); if (x.Wide > 4 && x.Held.All(h => items[h.Item].Spec.Wide <= 4)) bad ??= $"{x.Wide} wide";
                foreach (var h in x.Held) { var s = items[h.Item].Spec; n++; if (!s.MayStandOn(left, h.Row) || h.Col + s.Wide > x.Wide || h.Row + s.Tall > rows) bad ??= $"{s.Id} out of place"; for (int i = 0; i < s.Wide; i++) for (int j = 0; j < s.Tall; j++) if (!c.Add((h.Col + i, h.Row + j))) bad ??= $"{s.Id} in another unit"; }
            }
        }
        Check(bad == null && n > 2000, $"RULE sizes: every unit once, in its cabinet, through no other, where it may stand ({n} units; {bad ?? "ok"})");
    }

    static readonly string[] Cabs = { CabinetFamilies.TubShelf, CabinetFamilies.ScrollRack, CabinetFamilies.TrayShelf, CabinetFamilies.FoodBoard, StoreUnits.IdolCab };
    static PackKind Kind(string cab, int i) => new PackKind { Key = cab + i.ToString("D4"), Prefab = cab + i, SectionId = "x", Cabinet = cab, Stacks = 1, Fullness = 1f };
    static void OneCabinet(Action<bool, string> Check)
    {
        SectionGrid G() => SectionGrid.Build(ShelfLayout.Runs(Size.Warehouse, 10, 6, 12), 10, 6);
        // Five families of small kinds: one cabinet each, nothing else in its metres.
        var kinds = Cabs.SelectMany(c => Enumerable.Range(0, 30).Select(i => Kind(c, i))).ToList(); var p = SectionPacker.PackWallsFirst(G(), kinds, 1, 2400); var cabs = CabinetRuns.Of(p).Where(c => c.Family != null).ToList();
        System.Console.WriteLine($"  ONE CABINET five families of 30 kinds: {string.Join(", ", cabs.Select(c => $"{c.Family} {c.Wide} m on {p.Grid.Runs[c.Run].Name}"))}");
        bool pure = p.Units.Where(u => u.SpecId != SectionCatalogue.Generic).GroupBy(u => (u.Run, u.Col)).All(x => x.Select(u => UnitFamilies.Of(u.SpecId)).Distinct().Count() == 1);
        Check(cabs.Count == 5 && cabs.Select(c => c.Family).Distinct().Count() == 5 && cabs.All(c => c.Wide <= 4) && pure && p.NotShownKinds == 0, $"RULE one cabinet: five families stand in five cabinets, no two in one metre ({cabs.Count})");
        // One family growing: 1, 2, 3, 4 metres, then a second cabinet right beside the first, on the same rack.
        string bad = null; var widths = new List<int>();
        for (int n = 6; n <= 324; n += 6)
        {
            var q = SectionPacker.PackWallsFirst(G(), Enumerable.Range(0, n).Select(i => Kind(CabinetFamilies.TubShelf, i)).ToList(), 1, 2400); var c = CabinetRuns.Of(q); int units = (n + 11) / 12;
            if (c.Select(x => x.Run).Distinct().Count() != 1 || c.Sum(x => x.Wide) != (units + 2) / 3) bad ??= $"{n} kinds: {string.Join("+", c.Select(x => x.Wide))} metres on {c.Select(x => x.Run).Distinct().Count()} racks";
            for (int i = 1; i < c.Count; i++) if (c[i].Col != c[i - 1].Col + c[i - 1].Wide || c[i - 1].Wide != 4) bad ??= $"{n} kinds: the second not beside a full first";
            widths.Add(c.Sum(x => x.Wide));
        }
        Check(bad == null && widths.Contains(1) && widths.Contains(4) && widths.Contains(5), $"RULE one cabinet: a family's cabinet grows by the metre to four, the next stands beside it ({string.Join(" ", widths.Distinct())}; {bad ?? "ok"})");
        // Goods that come later: what stands stays, the new unit goes into its own family's cabinet or beside it.
        var more = kinds.Concat(Enumerable.Range(100, 14).Select(i => Kind(CabinetFamilies.ScrollRack, i))).ToList(); var later = SectionPacker.PackWallsFirst(p.Grid, more, 1, 2400, p);
        Check(!later.Fresh && UnitFamilies.Runs(later)["papers"] == 1 && p.Units.Where(u => u.SpecId != SectionCatalogue.Generic).All(u => later.Units.Any(v => v.PlaceKey == u.PlaceKey && v.SpecId == u.SpecId)), "RULE one cabinet: fourteen more kinds move no unit and stand with their family");
        // Never worse: the older ways are still tried, so no stock shows fewer kinds, in any size.
        int over = 0, stocks = 0; foreach (var (name, q, g, z) in Buildings()) { stocks++; if (UnitFamilies.Total(q) > UnitFamilies.Runs(q).Count + 6 && q.Density == 1) over++; }
        Check(over == 0 && stocks == 12, $"RULE one cabinet: in every size and stock families stand together ({over} of {stocks} scattered)");
    }

    // Goods of no family: side by side, on shelves with goods on them, not on the top boards.
    static void Plain(Action<bool, string> Check)
    {
        var g = SectionGrid.Build(ShelfLayout.Runs(Size.Warehouse, 10, 6, 12), 10, 6); PackKind K(int i) => new PackKind { Key = "Odd" + i.ToString("D3"), Prefab = "Odd" + i, SectionId = "y", Stacks = 1, Fullness = 1f };
        var p = SectionPacker.PackWallsFirst(g, Cabs.Take(2).SelectMany(c => Enumerable.Range(0, 30).Select(i => Kind(c, i))).Concat(Enumerable.Range(0, 30).Select(K)).ToList(), 1, 2400);
        var plain = p.Units.Where(u => u.SpecId == SectionCatalogue.Generic && u.Cells.Count > 0).ToList();
        Check(plain.Count == 8 && plain.All(u => !u.Strip) && plain.Select(u => (u.Run, u.Col)).Distinct().Count() == 3 && plain.Select(u => u.Run).Distinct().Count() == 1, $"RULE plain goods: thirty odd kinds fill eight places of three metres side by side, none lies on a top board ({plain.Count} places, {plain.Select(u => (u.Run, u.Col)).Distinct().Count()} metres, {plain.Count(u => u.Strip)} on top)");
        // Small families standing on the rack where the plain goods would come first: their cabinets have free places, and those are left free.
        var r = SectionPacker.PackWallsFirst(g, Cabs.Skip(1).Take(1).Concat(Cabs.Skip(3)).SelectMany(c => Enumerable.Range(0, 30).Select(i => Kind(c, i))).Concat(new[] { Cabs[0], Cabs[2] }.SelectMany(c => Enumerable.Range(0, 14).Select(i => Kind(c, i)))).Concat(Enumerable.Range(0, 30).Select(K)).ToList(), 1, 2400);
        var fam = new HashSet<(int, int)>(r.Units.Where(u => u.SpecId != SectionCatalogue.Generic).SelectMany(u => Enumerable.Range(u.Col, u.Wide).Select(c => (u.Run, c)))); var odd = r.Units.Where(u => u.SpecId == SectionCatalogue.Generic && u.Cells.Count > 0).ToList();
        int freeIn = r.Units.Count(u => u.SpecId == SectionCatalogue.Generic && !u.Strip && u.Run == 0 && fam.Contains((u.Run, u.Col)));
        Check(freeIn > 0 && odd.Count == 8 && !odd.Any(u => fam.Contains((u.Run, u.Col))), $"RULE plain goods: they have metres of their own while there are any, not the free places in a family's cabinet ({freeIn} such places on the first rack)");
        var few = p.Units.SelectMany(u => u.Cells).ToList(); Check(few.All(c => c.Stacks > 0), "RULE plain goods: no place is given to a kind beyond its stacks");
    }
}
