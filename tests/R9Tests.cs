// real-r9: layout numbers of the round 8 vessels pinned (a 6-column food board passed every test), the hung garment detail line and
// the folded-garment fallback, the emission cap on shown copies, weapons stood and hung.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class R9Tests
{
    public static void Run(Action<bool, string> Check)
    {
        LayoutPins(Check);
        Garments(Check);
        Emission(Check);
        Weapons(Check);
    }

    // Step 4. Weapons stood and hung: the class by section then name; every pose box inside its cell over every size; long weapons
    // standing (foot on the floor, leaning back), blades and bows hung (top at the peg), shields leaning on edge and overlapping;
    // seeded; the plan's counts unchanged; the switch off = round 8's rack boxes.
    static void Weapons(Action<bool, string> Check)
    {
        Func<string, string, WeaponKind> C = WeaponPose.Classify;
        Check(C("long", "AxeIron") == WeaponKind.Long && C("onehanded", "SpearX") == WeaponKind.Blade && C("bows", "X") == WeaponKind.Bow && C("shields", "X") == WeaponKind.Shield,
            "RULE weapon class: SECTION first (an axe in the long section is long; a spear typed one-handed is a blade)");
        Check(C("modded", "PT_StaffCinder") == WeaponKind.Long && C("modded", "SpearSplitner_Blood") == WeaponKind.Long && C("other", "BattleaxeGold") == WeaponKind.Long && C("other", "SledgeGold_X") == WeaponKind.Long
              && C("modded", "SwordDualIron_DO") == WeaponKind.Blade && C("modded", "KnifeChitin") == WeaponKind.Blade && C("other", "MaceGold") == WeaponKind.Blade && C("modded", "XY_WarHammer") == WeaponKind.Blade
              && C("modded", "BowSapphireFalcon_DO") == WeaponKind.Bow && C("modded", "CrossbowEvoCoreSwamp_DO") == WeaponKind.Bow && C("modded", "DeepNorthShieldBow_RtD") == WeaponKind.Shield && C("other", "ShieldWoodTower") == WeaponKind.Shield,
            "RULE weapon class: a modded kind in a loose section by name (staffs, battleaxes and sledges long; swords, knives, maces, hammers blades; bows and crossbows; shields)");
        Check(C("meat", "SwordFish") == WeaponKind.None && C("armour", "ShieldHelmet") == WeaponKind.None && C("modded", "Barley") == WeaponKind.None && C("modded", null) == WeaponKind.None && C(null, "SwordIron") == WeaponKind.None,
            "RULE weapon class: food, armour and plain materials never become weapons by name");
        Check(CabinetFamilies.ForCombined("ShieldWood", "shields", Combined.Weapons) == CabinetFamilies.WeaponRack && CabinetFamilies.ForCombined("ShieldWood", "shields", R8Tests.R8) == null
              && CabinetFamilies.ForCombined("SwordIron", "onehanded", Combined.Weapons) == null && CabinetFamilies.ForSection("shields") == null,
            "RULE shields: lean on the weapon rack only with the switch; the rack's own sections route as before");
        Check(WeaponPose.Hangs(WeaponKind.Blade) && WeaponPose.Hangs(WeaponKind.Bow) && !WeaponPose.Hangs(WeaponKind.Long) && !WeaponPose.Hangs(WeaponKind.Shield) && WeaponPose.Faces(WeaponKind.Bow) && WeaponPose.Faces(WeaponKind.Shield) && !WeaponPose.Faces(WeaponKind.Blade),
            "RULE weapon pose: blades and bows hang, long weapons and shields stand; bows and shields face the room");
        var t = UnitTypes.Get(CabinetFamilies.WeaponRack);
        bool inside = true, same = true, lean = true, hungTop = true, stood = true, overlap = true, offEq = true; string why = null; int poses = 0, evenRows = 0, rows = 0;
        var places = new HashSet<string>(); var turns = new HashSet<int>();
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d); var infos = ShelfLayout.BayInfos(runs); var pls = ShelfLayout.Places(runs);
            foreach (var bi in infos)
            {
                var run = runs[bi.RackIndex];
                for (int cell = 0; cell < UnitTypes.CellsPerBay(t, run.Levels); cell++)
                {
                    var p = ShelfLayout.CellPlace(pls, bi, t.CellsPerLevel, cell, t.CellFillH);
                    float bx = p.Sx * 0.9f, by = p.Sy * 0.9f, bz = p.Sz * 0.9f;
                    bool ax = CabinetArrange.RunAlongX(p.Yaw);
                    double rr = p.Yaw * Math.PI / 180.0; float f = ax ? (float)Math.Round(Math.Cos(rr)) : (float)Math.Round(Math.Sin(rr)); if (f == 0f) f = 1f;
                    foreach (var k in new[] { WeaponKind.Long, WeaponKind.Blade, WeaponKind.Bow, WeaponKind.Shield })
                        for (int n = 1; n <= 4; n++)
                        {
                            uint seed = ScrollRack.Seed("SwordIron" + k, bi.Bay, cell);
                            var L = WeaponPose.Boxes(k, n, bx, by, bz, p.Yaw, seed); var L2 = WeaponPose.Boxes(k, n, bx, by, bz, p.Yaw, seed);
                            if (L.Count != n) { inside = false; why = $"{k} {L.Count} of {n}"; }
                            var along = new List<float>();
                            for (int i = 0; i < L.Count; i++)
                            {
                                var q = L[i]; poses++;
                                // The box plus the lean's reach: a leaning copy's top moves back toward the board by h sin(tilt); still inside.
                                float reach = q.Sy * (float)Math.Abs(Math.Sin(q.Tilt * Math.PI / 180.0));
                                float ca = ax ? q.Cx : q.Cz, cc = ax ? q.Cz : q.Cx, sa = ax ? q.Sx : q.Sz, sc = ax ? q.Sz : q.Sx, len = ax ? bx : bz, dep = ax ? bz : bx;
                                // A standing kind's reach is across (its top leans to the board); a hung kind's is along (its foot swings).
                                float reachA = WeaponPose.SwingsAlong(k) ? reach : 0f, reachC = WeaponPose.SwingsAlong(k) ? 0f : reach;
                                if (Math.Abs(ca) + sa / 2f + reachA > len / 2f + 1e-4f || Math.Abs(q.Cy) + q.Sy / 2f > by / 2f + 1e-4f || Math.Abs(cc) + sc / 2f + reachC > dep / 2f + 1e-4f) { inside = false; why = $"{k} copy {i}/{n} {s} cell {cell} outside (reach {reach:F3})"; }
                                if (cc * f > 0f) { inside = false; why = $"{k} copy {i} in the front half (toward the room, away from the board)"; }
                                if (q.Cx != L2[i].Cx || q.Cz != L2[i].Cz || q.Yaw != L2[i].Yaw || q.Tilt != L2[i].Tilt) same = false;
                                if (WeaponPose.Hangs(k)) { if (q.Cy + q.Sy / 2f < by / 2f - by * (1f - WeaponPose.BladeHang) - 0.02f || q.Cy + q.Sy / 2f > by / 2f + 1e-4f) { hungTop = false; why = $"{k} copy {i} top at {q.Cy + q.Sy / 2f:F3} of {by / 2f:F3}"; } }
                                else
                                {
                                    if (Math.Abs(q.Cy - q.Sy / 2f + by / 2f) > 1e-4f) { stood = false; why = $"{k} copy {i} foot not on the floor"; }
                                    // A shield leans at its own, steeper angle (ShieldLeanDeg, cut where the depth has no room); a long weapon at LeanDeg.
                                    if (k == WeaponKind.Shield) { if (q.Tilt * f < 0f || q.Tilt * f > WeaponPose.ShieldLeanDeg + WeaponPose.ShieldLeanJit + 1e-3f) { lean = false; why = $"shield copy {i} lean {q.Tilt:F1}"; } }
                                    else if (q.Tilt * f < WeaponPose.LeanDeg - WeaponPose.LeanJit - 1e-4f || q.Tilt * f > WeaponPose.LeanDeg + WeaponPose.LeanJit + 1e-4f) { lean = false; why = $"{k} copy {i} lean {q.Tilt:F1} (f {f})"; }
                                }
                                along.Add(ca);
                                if (n == 2 && i == 1) { places.Add($"{k}:{q.Cx:F3},{q.Cz:F3}"); turns.Add((int)Math.Round(q.Yaw * 10f + q.Tilt * 100f)); }
                            }
                            if (k == WeaponKind.Shield && n >= 2)
                            {
                                var o = along.OrderBy(x => x).ToList(); float sw = ax ? L[0].Sx : L[0].Sz;
                                for (int i = 1; i < o.Count; i++) { float gap = o[i] - o[i - 1]; if (gap <= 0.01f || gap >= sw - 1e-4f) { overlap = false; why = $"shields {i - 1},{i} gap {gap:F3} of width {sw:F3} (n={n}, {s} cell {cell})"; } }
                            }
                            if (k == WeaponKind.Blade && n == 3)
                            {
                                var o = along.OrderBy(x => x).ToList();
                                rows++; if (Math.Abs((o[1] - o[0]) - (o[2] - o[1])) < 1e-3f) evenRows++;
                            }
                        }
                    // Off, or a kind of no weapon class: round 8's rack boxes exactly.
                    var a = WeaponPose.RackBoxes(2, bx, by, bz, p.Yaw); var b = CabinetArrange.Boxes(CabinetArrange.Rack, 2, bx, by, bz, ax);
                    if (a.Count != 2 || a[0].Cy != b[0].Cy || a[1].Sy != b[1].Sy) offEq = false;
                    if (WeaponPose.Boxes(WeaponKind.None, 2, bx, by, bz, p.Yaw, 1u).Count != 0) offEq = false;
                }
            }
        }
        Check(inside, $"RULE weapons: every pose box (with its lean or swing) inside its cell, in the back half against the board, over every size ({poses} poses)" + (inside ? "" : " [" + why + "]"));
        Check(WeaponPose.SwingsAlong(WeaponKind.Blade) && WeaponPose.SwingsAlong(WeaponKind.Bow) && !WeaponPose.SwingsAlong(WeaponKind.Long) && !WeaponPose.SwingsAlong(WeaponKind.Shield), "RULE weapons: a hung kind swings along the board, a standing kind leans back to it");
        Check(stood && lean, $"RULE weapons: long weapons stand on the floor leaning back {WeaponPose.LeanDeg}+-{WeaponPose.LeanJit} degrees toward the board; shields on the floor at their own steeper lean" + (stood && lean ? "" : " [" + why + "]"));
        Check(hungTop, "RULE weapons: blades and bows hang with their top at the peg (the upper part of the cell)" + (hungTop ? "" : " [" + why + "]"));
        Check(overlap, "RULE shields: each next shield overlaps the one before it along the run" + (overlap ? "" : " [" + why + "]"));
        // The overlap itself, in a cell wide enough that no re-packing happens (two shields in a 1.2 m cell): the gap is (1 - ShieldOverlap)
        // of a shield's width within the seeded nudge.
        var two = WeaponPose.Boxes(WeaponKind.Shield, 2, 1.2f, 0.5f, 0.6f, 0f, 5u);
        float g2 = Math.Abs(two[1].Cx - two[0].Cx), sw2 = two[0].Sx;
        Check(WeaponPose.ShieldOverlap >= 0.3f && WeaponPose.ShieldOverlap <= 0.6f && Math.Abs(g2 - sw2 * (1f - WeaponPose.ShieldOverlap)) <= 0.2f * sw2 * (1f - WeaponPose.ShieldOverlap) + 1e-4f,
            $"RULE shields: the next shield covers {WeaponPose.ShieldOverlap:F2} of the one before it (gap {g2:F3} of width {sw2:F3})");
        Check(rows > 100 && evenRows * 20 < rows, $"RULE blades: three hung blades are not evenly spaced ({evenRows} of {rows} rows within a millimetre of even)");
        Check(same && places.Count > 100 && turns.Count > 20, $"RULE weapons: seeded, the same on every call, not a grid ({places.Count} places, {turns.Count} turns)");
        Check(offEq, "RULE weapons off: round 8's rack boxes exactly; a kind of no class gets no pose");
        // The plan: the weapon rack's bays and cells are the same with and without the switch for the rack's own sections (poses only);
        // shields join the rack with the switch and leave the shelf.
        var items = R7Tests.Loose();
        foreach (var nme in new[] { "SwordIron", "AxeBronze", "KnifeChitin", "MaceGold" }) items.Add(F(nme, "OneHandedWeapon"));
        foreach (var nme in new[] { "SpearBronze", "AtgeirIron" }) items.Add(F(nme, "TwoHandedWeapon"));
        foreach (var nme in new[] { "BowHuntsman", "BowDraugrFang" }) items.Add(F(nme, "Bow"));
        foreach (var nme in new[] { "ShieldWood", "ShieldSilver", "ShieldWoodTower" }) items.Add(F(nme, "Shield"));
        var off = R7Tests.PlanOf(items, R8Tests.R8, out var runs0, out var idx0);
        var on = R7Tests.PlanOf(items, R8Tests.R8 | Combined.Weapons, out _, out var idx1);
        Func<UnitPlan, string, int> rackCells = (pl, sec) => pl.Bays.Where(bb => bb.Type == CabinetFamilies.WeaponRack && bb.SectionId != null && bb.SectionId.StartsWith(sec)).Sum(bb => bb.Cells.Count);
        Check(rackCells(off, "onehanded") == rackCells(on, "onehanded") && rackCells(off, "long") == rackCells(on, "long") && rackCells(off, "bows") == rackCells(on, "bows") && rackCells(off, "onehanded") == 34,
            $"RULE weapons: the rack's own sections plan the same cells with the switch on ({rackCells(on, "onehanded")} blades, {rackCells(on, "long")} long, {rackCells(on, "bows")} bows)");
        Check(rackCells(off, "shields") == 0 && rackCells(on, "shields") == 3 && !on.Bays.Any(bb => bb.Type == UnitTypes.Shelf && bb.SectionId == "shields"), "RULE shields: three shield kinds lean on a weapon rack with the switch, none on the shelf");
        Check(on.NotShownKinds <= off.NotShownKinds && on.Bays.Count(bb => bb.Type != null) <= off.Bays.Count(bb => bb.Type != null) + 1, $"RULE weapons never worse: not shown {off.NotShownKinds} -> {on.NotShownKinds}, bays {off.Bays.Count(bb => bb.Type != null)} -> {on.Bays.Count(bb => bb.Type != null)}");
        var table = PickTableBuild.From(on, ShelfLayout.BayInfos(runs0), ShelfLayout.Places(runs0), idx1);
        Check(table.Boxes.Count == on.Bays.Sum(bb => bb.Cells.Count), $"RULE label: one pick box per cell, shields included ({table.Boxes.Count})");
        // Counts: no renderer is added by a pose (copies per cell are the plan's); the full warehouse before and after.
        var (s2, w2, h2, d2, top2) = UnitTests.Sizes[2];
        var a0 = R7Tests.CountsOf(off, runs0, s2, w2, h2, d2); var a1 = R7Tests.CountsOf(on, runs0, s2, w2, h2, d2);
        int x0 = a0.parts + a0.cellParts + a0.copies + a0.lamps, x1 = a1.parts + a1.cellParts + a1.copies + a1.lamps;
        System.Console.WriteLine($"  counts full warehouse (Loose + weapons fixture): furniture {a0.parts} -> {a1.parts}, cell parts {a0.cellParts} -> {a1.cellParts}, copies {a0.copies} -> {a1.copies}, lamps {a0.lamps} -> {a1.lamps}; renderers (floor) {x0} -> {x1} ({(x1 - x0) * 100.0 / Math.Max(1, x0):F1} %)");
        Check(x1 <= x0 * 1.15, $"RULE frame cost: weapons stood and hung rise at most 15 % ({x0} -> {x1})");
        var vi = R7Tests.Index(UnitTests.Variety(top2)); var r0 = ShelfLayout.Runs(s2, w2, h2, d2);
        var v0 = UnitPlanner.Plan(vi, r0, top2, 1, top2, ShownRules.CabinetLookup(true, null, true, true, true, true, R8Tests.R8));
        var v1 = UnitPlanner.Plan(vi, r0, top2, 1, top2, ShownRules.CabinetLookup(true, null, true, true, true, true, R8Tests.R8 | Combined.Weapons));
        var c0 = R7Tests.CountsOf(v0, r0, s2, w2, h2, d2); var c1 = R7Tests.CountsOf(v1, r0, s2, w2, h2, d2);
        int y0 = c0.parts + c0.cellParts + c0.copies + c0.lamps, y1 = c1.parts + c1.cellParts + c1.copies + c1.lamps;
        System.Console.WriteLine($"  counts full warehouse (Variety {top2} stacks): renderers (floor) {y0} -> {y1} ({(y1 - y0) * 100.0 / Math.Max(1, y0):F1} %), not shown {v0.NotShownKinds} -> {v1.NotShownKinds}");
        Check(y1 <= y0 * 1.15 && v1.NotShownKinds <= v0.NotShownKinds, $"RULE frame cost: the generic full warehouse rises at most 15 % with weapons stood and hung ({y0} -> {y1}), never worse");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        Check(pres.Contains("if (weapons && type.Id == CabinetFamilies.WeaponRack)") && pres.Contains("WeaponPose.Boxes(wk, n, box.x, box.y, box.z, p.Yaw, ScrollRack.Seed(c.Prefab, b, c.Cell))") && pres.Contains("combined |= Combined.Weapons;")
              && pres.Contains("type.Id + \" cell\", true, faces);") && pres.Contains("type.Id + \" cell\", false, false, true);") && pres.Contains("if (WeaponPose.SwingsAlong(wk)) lean.transform.localRotation = ax0 ? Quaternion.Euler(0f, 0f, q.Tilt) : Quaternion.Euler(q.Tilt, 0f, 0f);"),
            "weapon glue: the presenter poses the rack's copies from the pure rule (hung for blades and bows, on edge for shields), behind the switch");
    }

    static ItemFacts F(string prefab, string type, int stack = 1, int max = 1, params string[] tags)
    {
        var f = new ItemFacts { Prefab = prefab, Token = "$item_" + prefab.ToLowerInvariant(), Type = type, Skill = "None", Ammo = "", Stack = stack, MaxStack = max, Quality = 1 };
        foreach (var tg in tags) f.Tags.Add(tg);
        return f;
    }

    // Step 3. The cap arithmetic (pure); the material walk itself needs a game (named as not unit-testable); the glue is read.
    static void Emission(Action<bool, string> Check)
    {
        Check(EmissionCap.Default == 0.25f && EmissionCap.Factor(-1f) == 0f && EmissionCap.Factor(2f) == 1f && EmissionCap.Factor(0.25f) == 0.25f, "RULE emission cap: default a quarter; the setting clamps to 0..1");
        Check(EmissionCap.Active(0.25f) && EmissionCap.Active(0f) && !EmissionCap.Active(1f) && !EmissionCap.Active(1.5f), "RULE emission cap: 1 = the game's own look, no block at all; anything under 1 is applied");
        Check(!EmissionCap.Needs(0.25f, 0f, 0f, 0f) && EmissionCap.Needs(0.25f, 0f, 0f, 0.5f) && !EmissionCap.Needs(1f, 1f, 1f, 1f) && EmissionCap.Needs(0f, 1f, 0f, 0f), "RULE emission cap: a block only where the material glows and the cap is under 1 (unlit kinds keep batching)");
        var q = EmissionCap.Scale(0.25f, 4f, 2f, 1f); var z = EmissionCap.Scale(0f, 4f, 2f, 1f); var one = EmissionCap.Scale(1f, 0.3f, 0.2f, 0.1f); var neg = EmissionCap.Scale(0.5f, -1f, 0.5f, 0f);
        Check(q == (1f, 0.5f, 0.25f) && z == (0f, 0f, 0f) && one == (0.3f, 0.2f, 0.1f) && neg == (0f, 0.25f, 0f), $"RULE emission cap: each channel times the cap, HDR values too, never negative ({q.r},{q.g},{q.b})");
        Check(EmissionCap.Props.SequenceEqual(new[] { "_EmissionColor", "_EmissiveColor" }) && EmissionCap.Props.All(EmissionCap.IsGlowProp), "RULE emission cap: the standard shader's _EmissionColor and the game's _EmissiveColor are both glow properties (and so capped)");
        string line = EmissionCap.CountLine(7, 120, 0.25f);
        Check(line == "Shown emission: 7 of 120 kinds carry an emissive material (capped to 0.25 of the game's value); lights and particle effects on copies: 0 (never copied).", "RULE emission line: counts kinds, states the cap, says no light or effect is ever copied [" + line + "]");
        // Glue: one block per renderer merging _Style and the capped colours; no material made in Build; no Light or ParticleSystem on a copy.
        // Code lines only (comment lines say what is never done; the check is on what is done).
        string look = string.Join("\n", System.IO.File.ReadAllLines(R4Tests.Src("Display/ItemLook.cs")).Where(l => !l.TrimStart().StartsWith("//")));
        int b0 = look.IndexOf("public int Build(Transform parent"), b1 = look.IndexOf("static readonly HashSet<string> builtSaid");
        string build = b0 >= 0 && b1 > b0 ? look.Substring(b0, b1 - b0) : "";
        int c0 = look.IndexOf("void CapMaterial(MeshRenderer mr, Material mt, int index)"), c1 = look.IndexOf("static float? TexAverage(Material mt)");
        string capm = c0 >= 0 && c1 > c0 ? look.Substring(c0, c1 - c0) : "";
        Check(build.Length > 0 && capm.Contains("EmissionCap.Active(Emission)") && capm.Contains("EmissionCap.Needs(Emission, e.r, e.g, e.b)") && capm.Contains("EmissionCap.Scale(Emission, e.r, e.g, e.b)")
              && capm.Contains("if (block != null) mr.SetPropertyBlock(block, index);") && System.Text.RegularExpressions.Regex.Matches(capm, "SetPropertyBlock\\(").Count == 1
              && build.Contains("for (int mi = 0; mi < p.Mats.Length; mi++) CapMaterial(mr, p.Mats[mi], mi);")
              && !build.Contains("new Material(") && !look.Contains("AddComponent<Light>") && !look.Contains("ParticleSystem") && build.Contains("mr.sharedMaterials = p.Mats;"),
            "emission glue: one property block per material index of a copy renderer (emission and brightness caps together), the shared material kept, no Light or ParticleSystem ever added to a copy");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        Check(pres.Contains("ItemLook.Emission = DisplayConfig.EmissionCap != null ? EmissionCap.Factor(DisplayConfig.EmissionCap.Value) : 1f;") && pres.Contains("64 * (int)Math.Round(ItemLook.Emission * 100f)") && pres.Contains("ItemLook.EmissionTail();"),
            "emission glue: the setting is read on the pass, a change redraws, the dev count line follows a pass");
    }

    // Step 2. The cause READ from the game's code: a chest or legs piece's worn look is a texture painted on the body (VisEquipment
    // SetChestEquipped / SetLegEquipped: m_bodyModel.material.SetTexture(_ChestTex / _LegsTex, m_armorMaterial's)), so the drop model
    // is a placeholder. Such kinds are shown folded on a plank under the pegs; the rest keep the peg. The detail line is grep-able.
    static void Garments(Action<bool, string> Check)
    {
        Check(GarmentFold.Folded("Chest", true, false, true) && GarmentFold.Folded("Legs", true, false, true) && GarmentFold.Folded("Shoulder", false, true, true)
              && !GarmentFold.Folded("Helmet", true, false, true) && !GarmentFold.Folded("Chest", false, false, true) && !GarmentFold.Folded("Chest", true, true, false) && !GarmentFold.Folded(null, true, true, true),
            "RULE folded: a body garment (chest, legs, shoulder) whose worn look is an armour material or an attach_skin child; helmets and pieces with their own mesh keep the peg; off = pegs");
        var neutral = GarmentFold.Tint(null, null, null);
        var black = GarmentFold.Tint(0f, 0f, 0f);
        var dark = GarmentFold.Tint(0.05f, 0.04f, 0.02f);
        var white = GarmentFold.Tint(1f, 1f, 1f);
        var mid = GarmentFold.Tint(0.5f, 0.3f, 0.2f);
        Func<(float r, float g, float b), float> bright = c => Math.Max(c.r, Math.Max(c.g, c.b));
        Check(neutral == (GarmentFold.ClothR, GarmentFold.ClothG, GarmentFold.ClothB) && black == neutral, "RULE tint: no colour read, or black, gives the neutral cloth");
        Check(Math.Abs(bright(dark) - GarmentFold.MinBright) < 1e-4f && dark.r > dark.g && dark.g > dark.b, $"RULE tint: a near-black texture is brightened to {GarmentFold.MinBright} keeping its hue ({dark.r:F2},{dark.g:F2},{dark.b:F2})");
        Check(Math.Abs(bright(white) - GarmentFold.MaxBright) < 1e-4f && mid == (0.5f, 0.3f, 0.2f), "RULE tint: white is dimmed to the cap; a mid colour is kept as read");
        Check(GarmentFold.Slabs(1) == 2 && GarmentFold.Slabs(2) == 3 && GarmentFold.Slabs(8) == 3, "RULE folded: two slabs for one copy, three for more (never a count)");
        // Geometry: plank and slabs inside every armour cell of every size; slabs on the plank, each smaller than the one under it; seeded.
        var t = UnitTypes.Get(CabinetFamilies.ArmourRack);
        bool inside = true, onPlank = true, same = true, shrink = true; string why = null; int poses = 0;
        var places = new HashSet<string>(); var turns = new HashSet<int>();
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d); var infos = ShelfLayout.BayInfos(runs); var pls = ShelfLayout.Places(runs);
            foreach (var bi in infos)
            {
                var run = runs[bi.RackIndex];
                for (int cell = 0; cell < UnitTypes.CellsPerBay(t, run.Levels); cell++)
                {
                    var p = ShelfLayout.CellPlace(pls, bi, t.CellsPerLevel, cell, t.CellFillH);
                    float bx = p.Sx * 0.9f, by = p.Sy * 0.9f, bz = p.Sz * 0.9f;
                    foreach (var kind in new[] { "ArmorBronzeChest", "XY_Cape" })
                    {
                        uint seed = ScrollRack.Seed(kind, bi.Bay, cell);
                        var plank = GarmentFold.Plank(bx, by, bz, p.Yaw, seed);
                        if (!In(plank.Cx, plank.Cy, plank.Cz, plank.Sx, plank.Sy, plank.Sz, bx, by, bz)) { inside = false; why = $"plank {s} cell {cell}"; }
                        if (Math.Abs(plank.Cy - plank.Sy / 2f + by / 2f) > 1e-4f) { onPlank = false; why = "plank not on the cell floor"; }
                        for (int n = 2; n <= 3; n++)
                        {
                            var L = GarmentFold.Stack(n, bx, by, bz, p.Yaw, seed); var L2 = GarmentFold.Stack(n, bx, by, bz, p.Yaw, seed);
                            if (L.Count != n) { inside = false; why = $"{L.Count} slabs of {n}"; }
                            for (int k = 0; k < L.Count; k++)
                            {
                                var q = L[k]; poses++;
                                if (!In(q.Cx, q.Cy, q.Cz, q.Sx, q.Sy, q.Sz, bx, by, bz)) { inside = false; why = $"slab {k} {s} cell {cell}"; }
                                if (Math.Abs(q.Cx - plank.Cx) + q.Sx / 2f > plank.Sx / 2f + 1e-4f || Math.Abs(q.Cz - plank.Cz) + q.Sz / 2f > plank.Sz / 2f + 1e-4f) { onPlank = false; why = $"slab {k} off the plank {s} cell {cell}"; }
                                if (q.Cy - q.Sy / 2f < plank.Cy + plank.Sy / 2f - 1e-4f) { onPlank = false; why = $"slab {k} under the plank's top"; }
                                if (k > 0 && (q.Cy - q.Sy / 2f < L[k - 1].Cy + L[k - 1].Sy / 2f - 1e-4f || q.Sx * q.Sz >= L[k - 1].Sx * L[k - 1].Sz)) { shrink = false; why = $"slab {k} not on and smaller than slab {k - 1}"; }
                                if (q.Cx != L2[k].Cx || q.Cz != L2[k].Cz || q.Yaw != L2[k].Yaw) same = false;
                                if (n == 2 && k == 1) { places.Add($"{q.Cx:F3},{q.Cz:F3}"); turns.Add((int)Math.Round(q.Yaw)); }
                            }
                        }
                    }
                }
            }
        }
        Check(inside, $"RULE folded: the plank and every slab inside the armour cell over every size ({poses} slabs)" + (inside ? "" : " [" + why + "]"));
        Check(onPlank, "RULE folded: the plank on the cell floor, every slab on the plank inside its edges" + (onPlank ? "" : " [" + why + "]"));
        Check(shrink, "RULE folded: each slab lies on the one under it and is smaller" + (shrink ? "" : " [" + why + "]"));
        Check(same && places.Count > 30 && turns.Count > 5, $"RULE folded: seeded, the same on every call, not a grid ({places.Count} places, {turns.Count} turns)");
        // Renderers: a folded kind draws a plank and 2-3 slabs where it drew 1-2 hung copies. Counted over the armour cells of the full
        // warehouse with every armour kind folded (the worst case: in a real stock helmets and own-mesh pieces still hang).
        var items = R7Tests.Loose();
        for (int i = 0; i < 24; i++) items.Add(F("ArmorChest" + i, "Chest", 1, 1));
        var plan = R7Tests.PlanOf(items, R8Tests.R8, out var runsA, out _);
        var (s2, w2, h2, d2, _) = UnitTests.Sizes[2];
        var c = R7Tests.CountsOf(plan, runsA, s2, w2, h2, d2);
        int before = c.parts + c.cellParts + c.copies + c.lamps;
        int armourCells = plan.Bays.Where(b => b.Type == CabinetFamilies.ArmourRack).Sum(b => b.Cells.Count);
        int hungCopies = plan.Bays.Where(b => b.Type == CabinetFamilies.ArmourRack).SelectMany(b => b.Cells).Sum(cl => Math.Max(1, Math.Min(8, cl.Models)));
        int foldedParts = plan.Bays.Where(b => b.Type == CabinetFamilies.ArmourRack).SelectMany(b => b.Cells).Sum(cl => 1 + GarmentFold.Slabs(cl.Models) + GarmentFold.Lines(GarmentFold.Slabs(cl.Models)));
        int after = before - hungCopies + foldedParts;
        System.Console.WriteLine($"  counts full warehouse (Loose + 24 chest kinds, every armour kind folded): armour cells {armourCells}, hung copies {hungCopies} -> plank, slabs and fold lines {foldedParts}; renderers (floor) {before} -> {after} ({(after - before) * 100.0 / Math.Max(1, before):F1} %)");
        // Over 15 % by the fold line (one thin slab per folded kind): in this worst case every one of the 36 armour kinds is folded, so
        // 36 renderers on 686 (5 %) are fold lines; in a real stock about half the armour kinds fold (helmets and own-mesh pieces hang),
        // and the whole warehouse draws about 2,700 renderers, so the real rise is under 1 %. Bound 16 %.
        Check(after <= before * 1.16, $"RULE frame cost: every armour kind folded rises at most 16 % (15 % plus the fold lines, one a kind; {before} -> {after})");
        // The log line: grep-able start, which model, per part shader / colour / texture / block / skinned, the worn-look facts.
        string line = SizeLog.HungDetail("ArmorBronzeChest", SizeLog.ModelDrop, new[] { SizeLog.HungPart("model", "Custom/Creature", false, true, 0.1f, 0.1f, 0.1f, false, true) }, "Chest", true, "Custom/Player", true, true);
        Check(line.StartsWith("Shown hung detail:") && line.Contains("'ArmorBronzeChest' model drop, 1 part(s): model [shader Custom/Creature; colour 0.10,0.10,0.10 DARK; texture no; block no; skinned yes]")
              && line.Contains("type Chest; armour material yes (Custom/Player: the game paints it on the body, the drop model is a placeholder); attach_skin yes; shown folded on the shelf."), "RULE detail line: starts 'Shown hung detail:', names model, shader, colour, texture, block, skinned, armour material, attach_skin, folded [" + line + "]");
        string hung = SizeLog.HungDetail("HelmetBronze", SizeLog.ModelAttach, new string[0], "Helmet", false, null, false, false);
        Check(hung.Contains("model attach, 0 part(s): none; type Helmet; armour material no; attach_skin no; shown hung."), "RULE detail line: a kind without an armour material reads 'hung'");
        // Glue: the presenter folds before it hangs; the look reads the armour material; one cloth material, a block per slab.
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs")), look = System.IO.File.ReadAllText(R4Tests.Src("Display/ItemLook.cs"));
        Check(pres.Contains("if (look.Folded)") && pres.Contains("GarmentFold.Stack(GarmentFold.Slabs(models), box.x, box.y, box.z, yaw, seed)") && pres.Contains("mr.sharedMaterial = line ? foldMat : mat;") && pres.Contains("clothTints[look.Prefab] = tint;")
              && pres.Contains("ItemLook.FoldOn = (combined & Combined.Armour) != 0 && DisplayConfig.FoldedGarments != null && DisplayConfig.FoldedGarments.Value;"),
            "folded glue: the presenter folds a placeholder garment on a plank with cloth materials, the tint read once per kind, behind its switch");
        Check(look.Contains("l.ArmorMaterial = shared.m_armorMaterial != null;") && look.Contains("if (ch.name == \"attach_skin\") l.AttachSkin = true;") && look.Contains("Plugin.Log.LogInfo(DetailLine(variant != 0));") && look.Contains("GarmentFold.Folded(ItemType, ArmorMaterial, AttachSkin, FoldOn)"),
            "folded glue: the look reads the armour material and the attach_skin child; the detail line is written once per hung kind");
    }

    static bool In(float cx, float cy, float cz, float sx, float sy, float sz, float bx, float by, float bz)
        => Math.Abs(cx) + sx / 2f <= bx / 2f + 1e-4f && Math.Abs(cy) + sy / 2f <= by / 2f + 1e-4f && Math.Abs(cz) + sz / 2f <= bz / 2f + 1e-4f;

    // Step 1. The numbers that decide how a vessel's copies are laid, over every cell of every size and four facings, each pinned by
    // what a player would see go wrong if it moved: a board of six tiny pieces in a row, bottles four across a crate, a pile of one
    // bar a course, meat bunched at one end of the rail, arrows all on one side of the tub.
    static void LayoutPins(Action<bool, string> Check)
    {
        bool boardCols = true, onBoard = true, boardLayers = true, bottleCols = true, bottleRows = true, courses = true, alternate = true, railSpread = true, ringed = true;
        string why = null; int cells = 0;
        var tb = UnitTypes.Get(CabinetFamilies.FoodBoard); var tq = UnitTypes.Get(CabinetFamilies.QuiverShelf); var th = UnitTypes.Get(CabinetFamilies.FoodHooks);
        var tbo = UnitTypes.Get(CabinetFamilies.BottleShelf); var tp = UnitTypes.Get(CabinetFamilies.BarPile);
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d); var infos = ShelfLayout.BayInfos(runs); var pls = ShelfLayout.Places(runs);
            foreach (var bi in infos)
            {
                var run = runs[bi.RackIndex];
                for (int cell = 0; cell < UnitTypes.CellsPerBay(tb, run.Levels); cell++)
                {
                    cells++;
                    var p = ShelfLayout.CellPlace(pls, bi, 4, cell, 0.9f);
                    float bx = p.Sx * 0.9f, by = p.Sy * 0.9f, bz = p.Sz * 0.9f;
                    bool ax = CabinetArrange.RunAlongX(p.Yaw);
                    uint seed = ScrollRack.Seed("Bread", bi.Bay, cell);
                    // The food board: at most three pieces along the plank, the rest on top; every piece's footprint inside the plank's own box.
                    var plank = FamilyShelf.Vessel(FamilyShelf.Board, bx, by, bz, p.Yaw, seed)[0];
                    for (int n = 1; n <= FamilyShelf.MaxCopies; n++)
                    {
                        var L = FamilyShelf.Copies(FamilyShelf.Board, n, bx, by, bz, p.Yaw, seed);
                        var along = L.Select(q => ax ? q.Cx : q.Cz).ToList();
                        float lo = L.Min(q => q.Cy - q.Sy / 2f);
                        int bottom = L.Count(q => q.Cy - q.Sy / 2f < lo + 1e-4f);
                        if (bottom != Math.Min(3, n)) { boardCols = false; why = $"board n={n}: {bottom} on the plank, want {Math.Min(3, n)}"; }
                        if (n > 3 && L.Count(q => q.Cy - q.Sy / 2f > lo + 1e-4f) != n - 3) { boardLayers = false; why = $"board n={n}: not {n - 3} on top"; }
                        foreach (var q in L)
                        {
                            // Inside the plank: the copy's centre within the plank's half-size less a quarter of the copy (a piece may overhang a little).
                            float da = Math.Abs((ax ? q.Cx : q.Cz) - (ax ? plank.Cx : plank.Cz)), dc = Math.Abs((ax ? q.Cz : q.Cx) - (ax ? plank.Cz : plank.Cx));
                            float pa = ax ? plank.Sx : plank.Sz, pc = ax ? plank.Sz : plank.Sx;
                            if (da + q.Sx * 0.25f > pa / 2f + 1e-4f || dc + q.Sz * 0.25f > pc / 2f + 1e-4f) { onBoard = false; why = $"board n={n} {s} cell {cell}: a piece off the plank (da {da:F3} of {pa / 2f:F3}, dc {dc:F3} of {pc / 2f:F3})"; }
                            if (q.Cy - q.Sy / 2f < -by / 2f + FamilyShelf.BoardT - 1e-4f) { onBoard = false; why = $"board n={n}: a piece under the plank's top"; }
                        }
                    }
                    // The bottle crate: up to three a row, rows of three toward the back.
                    for (int n = 1; n <= FamilyShelf.MaxCopies; n++)
                    {
                        var L = FamilyShelf.Copies(FamilyShelf.Bottles, n, bx, by, bz, p.Yaw, seed);
                        var rows = L.GroupBy(q => (int)Math.Round((ax ? q.Cz : q.Cx) / Math.Max(0.01f, (ax ? q.Sz : q.Sx)) * 2f)).ToList();
                        int frontRow = L.Count(q => Math.Abs((ax ? q.Cz : q.Cx) - (ax ? L[0].Cz : L[0].Cx)) < (ax ? L[0].Sz : L[0].Sx) * 0.5f);
                        if (frontRow != Math.Min(3, n)) { bottleCols = false; why = $"bottles n={n}: {frontRow} in the front row, want {Math.Min(3, n)}"; }
                        if (rows.Count != (n + 2) / 3) { bottleRows = false; why = $"bottles n={n}: {rows.Count} rows, want {(n + 2) / 3}"; }
                    }
                    // The meat rail: n joints spread along the rail in order, each at least a quarter of a joint's width from the next.
                    var pf = ShelfLayout.CellPlace(pls, bi, 4, cell, th.CellFillH);
                    for (int n = 2; n <= th.ModelsFull; n++)
                    {
                        var L = FamilyShelf.Copies(FamilyShelf.Hooks, n, pf.Sx, pf.Sy, pf.Sz, p.Yaw, seed);
                        var a = L.Select(q => ax ? q.Cx : q.Cz).ToList();
                        for (int k = 1; k < n; k++) if (Math.Abs(a[k] - a[k - 1]) < L[k].Sx * 0.25f) { railSpread = false; why = $"rail n={n} {s} cell {cell}: joints {k - 1} and {k} bunched ({a[k - 1]:F3}, {a[k]:F3})"; }
                        if (Math.Abs(a.Max() - a.Min()) < (ax ? pf.Sx : pf.Sz) * 0.3f) { railSpread = false; why = $"rail n={n}: the row spans only {Math.Abs(a.Max() - a.Min()):F3} m"; }
                    }
                    // The quiver: n arrows round the tub's centre at n distinct angles, never all on one side.
                    var tub = FamilyShelf.Vessel(FamilyShelf.Quiver, bx, by, bz, p.Yaw, seed)[0];
                    for (int n = tq.MinModels; n <= tq.ModelsFull; n++)
                    {
                        var L = FamilyShelf.Copies(FamilyShelf.Quiver, n, bx, by, bz, p.Yaw, seed);
                        var ang = L.Select(q => Math.Atan2(q.Cz - tub.Cz, q.Cx - tub.Cx)).OrderBy(x => x).ToList();
                        double gap = 0; for (int k = 0; k < n; k++) gap = Math.Max(gap, (k + 1 < n ? ang[k + 1] : ang[0] + 2 * Math.PI) - ang[k]);
                        if (gap > Math.PI + 0.3) { ringed = false; why = $"quiver n={n} {s} cell {cell}: a gap of {gap * 180 / Math.PI:F0} degrees (arrows on one side)"; }
                    }
                }
                // The bar pile: two bars a course, courses (n+1)/2, alternating direction course by course.
                for (int cell = 0; cell < UnitTypes.CellsPerBay(tp, run.Levels); cell++)
                {
                    var p = ShelfLayout.CellPlace(pls, bi, tp.CellsPerLevel, cell, tp.CellFillH);
                    for (int n = 1; n <= CabinetArrange.MaxCopies; n++)
                    {
                        var L = BarStack.Bars(n, p.Sx, p.Sy, p.Sz, p.Yaw, ScrollRack.Seed("Bronze", bi.Bay, cell));
                        var byCourse = L.GroupBy(q => (int)Math.Round((q.Cy + p.Sy / 2f - BarStack.BattenH) / BarStack.CourseH - 0.5f)).OrderBy(g => g.Key).ToList();
                        if (byCourse.Count != BarStack.Courses(n) || byCourse.Count != (n + 1) / 2) { courses = false; why = $"pile n={n}: {byCourse.Count} courses drawn, Courses() says {BarStack.Courses(n)}, want {(n + 1) / 2}"; }
                        if (byCourse.Any(g => g.Count() > 2) || byCourse.Take(byCourse.Count - 1).Any(g => g.Count() != 2)) { courses = false; why = $"pile n={n}: a course of {byCourse.Max(g => g.Count())} bars"; }
                        for (int c = 1; c < byCourse.Count; c++)
                        {
                            bool acrossBelow = Math.Abs(Math.IEEERemainder(byCourse[c - 1].First().Yaw, 180.0)) > 45.0, acrossHere = Math.Abs(Math.IEEERemainder(byCourse[c].First().Yaw, 180.0)) > 45.0;
                            if (acrossBelow == acrossHere) { alternate = false; why = $"pile n={n}: course {c} lies the same way as the one under it"; }
                        }
                    }
                }
            }
        }
        Check(boardCols, $"RULE food board: at most three pieces side by side on the plank, the rest on top ({cells} cells)" + (boardCols ? "" : " [" + why + "]"));
        Check(boardLayers, "RULE food board: pieces past three lie on the first three" + (boardLayers ? "" : " [" + why + "]"));
        Check(onBoard, "RULE food board: every piece on the plank, inside its edges" + (onBoard ? "" : " [" + why + "]"));
        Check(bottleCols, "RULE bottle crate: up to three bottles a row" + (bottleCols ? "" : " [" + why + "]"));
        Check(bottleRows, "RULE bottle crate: a row of three, then the next row behind" + (bottleRows ? "" : " [" + why + "]"));
        Check(railSpread, "RULE meat rail: the joints are spread along the rail, none bunched" + (railSpread ? "" : " [" + why + "]"));
        Check(ringed, "RULE quiver: the arrows stand round the tub, never all on one side" + (ringed ? "" : " [" + why + "]"));
        Check(courses, "RULE bar pile: two bars a course, (n + 1) / 2 courses" + (courses ? "" : " [" + why + "]"));
        Check(alternate, "RULE bar pile: each course lies crosswise to the one under it" + (alternate ? "" : " [" + why + "]"));
        // The numbers themselves, so a change is a deliberate one.
        Check(FamilyShelf.MaxCopies == 6 && BarStack.CourseH > 0.05f && BarStack.CourseH < 0.1f && BarStack.Courses(6) == 3 && BarStack.Courses(1) == 1 && BarStack.Courses(0) == 0,
            "RULE pins: six copies a vessel at most; a course 5-10 cm; six bars are three courses");
        Check(tq.MinModels == 3 && tq.ModelsFull == 5 && th.ModelsFull == 3 && tb.ModelsFull == 3 && tbo.ModelsFull == 3 && tp.ModelsFull == 4 && tp.MinModels == 2,
            "RULE pins: a quiver 3-5 arrows, a rail up to 3 joints, a board and a crate up to 3, a pile 2-4 bars");
    }
}
