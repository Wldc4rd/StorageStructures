// real-r10: the layout numbers of round 9 pinned (a hung blade at half the cell's height passed every test), folded garments in cloth
// with a baked tint and fold lines, the bright-copy cap at every glow property and per material, shields leaning in pairs.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class R10Tests
{
    public static void Run(Action<bool, string> Check)
    {
        Pins(Check);
        Cloth(Check);
        Bright(Check);
        Shields(Check);
    }

    // Step 4. Shields lean: why each hung flat (one copy a cell by the plan, a lean of 8 degrees at nearly the cell's height), and
    // now a visible lean with the foot forward, the board showing above, pairs toward their shared border, a lone shield off-centre;
    // every box inside its cell; the pose line.
    static void Shields(Action<bool, string> Check)
    {
        var t = UnitTypes.Get(CabinetFamilies.WeaponRack);
        Check(t.StacksPerCell == 1 && t.ModelsFull == 1 && t.CellsPerLevel == 2, "READ weapon rack: one stack and one copy a cell, two cells a level (so a shield is never two to a cell; a pair is the level's two cells)");
        Check(WeaponPose.ShieldLeanDeg >= 18f && WeaponPose.ShieldLeanDeg <= 32f && WeaponPose.ShieldLeanDeg > WeaponPose.LeanDeg * 2f && WeaponPose.ShieldH <= 0.85f && WeaponPose.ShieldH >= 0.6f,
            $"RULE shields: lean {WeaponPose.ShieldLeanDeg} degrees (18..32, well over a standing weapon's {WeaponPose.LeanDeg}), height at most {WeaponPose.ShieldH} of the cell");
        Check(WeaponPose.PairSide(0f, 0f, 1f, 0f, 0f) == 1 && WeaponPose.PairSide(0f, 0f, -1f, 0f, 0f) == -1 && WeaponPose.PairSide(0f, 0f, 0f, 1f, 90f) == 1 && WeaponPose.PairSide(0f, 0f, 0f, 0f, 0f) == 0,
            "RULE shield pair: the other cell's side along the run, in the cell's own axes");
        bool inside = true, lean = true, foot = true, pair = true, lone = true, same = true, flat = false; string why = null; int poses = 0, pairsDeep = 0; var sides = new HashSet<int>();
        foreach (var (s, w, h, d, _) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d); var infos = ShelfLayout.BayInfos(runs); var pls = ShelfLayout.Places(runs);
            foreach (var bi in infos)
            {
                var run = runs[bi.RackIndex];
                for (int cell = 0; cell < UnitTypes.CellsPerBay(t, run.Levels); cell++)
                {
                    var p = ShelfLayout.CellPlace(pls, bi, t.CellsPerLevel, cell, t.CellFillH);
                    var op = ShelfLayout.CellPlace(pls, bi, t.CellsPerLevel, cell ^ 1, t.CellFillH);
                    float bx = p.Sx * 0.9f, by = p.Sy * 0.9f, bz = p.Sz * 0.9f;
                    bool ax = CabinetArrange.RunAlongX(p.Yaw);
                    double rr = p.Yaw * Math.PI / 180.0; float f = ax ? (float)Math.Round(Math.Cos(rr)) : (float)Math.Round(Math.Sin(rr)); if (f == 0f) f = 1f;
                    float len = ax ? bx : bz, dep = ax ? bz : bx;
                    int side = WeaponPose.PairSide(p.Cx, p.Cz, op.Cx, op.Cz, p.Yaw);
                    if (side == 0) { pair = false; why = $"no side for cell {cell} ({s})"; }
                    uint seed = ScrollRack.Seed("ShieldWood", bi.Bay, cell);
                    foreach (var (ps, second) in new[] { (side, (cell & 1) == 1), (0, false) })
                    {
                        var L = WeaponPose.ShieldLean(1, bx, by, bz, p.Yaw, seed, ps, second); var L2 = WeaponPose.ShieldLean(1, bx, by, bz, p.Yaw, seed, ps, second);
                        if (L.Count != 1) { inside = false; why = "no box"; continue; }
                        var q = L[0]; poses++;
                        float ca = ax ? q.Cx : q.Cz, cc = ax ? q.Cz : q.Cx, sa = ax ? q.Sx : q.Sz, sc = ax ? q.Sz : q.Sx;
                        float reach = q.Sy * (float)Math.Abs(Math.Sin(q.Tilt * Math.PI / 180.0));
                        if (Math.Abs(ca) + sa / 2f > len / 2f + 1e-4f || Math.Abs(q.Cy) + q.Sy / 2f > by / 2f + 1e-4f || Math.Abs(cc) + sc / 2f + reach > dep / 2f + 1e-4f || cc * f > 0f) { inside = false; why = $"shield outside or in the front half ({s} cell {cell}, reach {reach:F3})"; }
                        if (Math.Abs(q.Cy - q.Sy / 2f + by / 2f) > 1e-4f) { foot = false; why = "foot not on the floor"; }
                        // The lean: ShieldLeanDeg +- jit where the depth has room (a cell deeper than 0.3 m), never under 10 degrees even in a shallow cell.
                        float tilt = q.Tilt * f;
                        bool room = dep * WeaponPose.BackUse >= 0.30f;
                        if (room && (tilt < WeaponPose.ShieldLeanDeg - WeaponPose.ShieldLeanJit - 1e-3f || tilt > WeaponPose.ShieldLeanDeg + WeaponPose.ShieldLeanJit + 1e-3f)) { lean = false; why = $"lean {tilt:F1} in a {dep:F2} m deep cell ({s} cell {cell})"; }
                        if (tilt < 10f - 1e-3f) { lean = false; why = $"lean {tilt:F1} under 10 ({s} cell {cell}, depth {dep:F2})"; }
                        if (q.Sy > by * WeaponPose.ShieldH + 1e-4f) { lean = false; why = "taller than ShieldH of the cell"; }
                        if (q.Cx != L2[0].Cx || q.Cz != L2[0].Cz || q.Tilt != L2[0].Tilt) same = false;
                        if (ps != 0)
                        {
                            // Toward the shared border: the box's edge within 3 cm of the cell's edge on the pair's side; the second a hand nearer the room.
                            float edgeGap = len / 2f - (ps * ca + sa / 2f);
                            if (ps * ca <= 0f || edgeGap > WeaponPose.ShieldPairIn + 0.01f) { pair = false; why = $"pair shield {edgeGap:F3} from the border ({s} cell {cell})"; }
                            // The second of a pair leans ShieldPairLean less than it would as the first (the same seed), where the depth has not cut the lean.
                            var first = WeaponPose.ShieldLean(1, bx, by, bz, p.Yaw, seed, ps, false)[0];
                            float use = dep * WeaponPose.BackUse, hFull = Math.Min(by * WeaponPose.ShieldH, sa);
                            bool deep = hFull * (float)Math.Sin((WeaponPose.ShieldLeanDeg + WeaponPose.ShieldLeanJit) * Math.PI / 180.0) + sc + 0.01f <= use;
                            if (second && deep && Math.Abs((first.Tilt - q.Tilt) * f - WeaponPose.ShieldPairLean) > 1e-3f) { pair = false; why = $"second of the pair leans {q.Tilt * f:F1} against the first's {first.Tilt * f:F1} ({s} cell {cell})"; }
                            if (second && !deep && (first.Tilt - q.Tilt) * f < 1f) { pair = false; why = $"second of a pair in a shallow cell leans no less than the first ({s} cell {cell})"; }
                            if (second && deep) pairsDeep++;
                        }
                        else
                        {
                            if (Math.Abs(ca) < 0.02f && len > sa + 0.1f) { lone = false; why = $"lone shield centred ({s} cell {cell})"; }
                            sides.Add(Math.Sign(ca));
                        }
                    }
                    // Round 9's pose at this cell: nearly the cell's height, 8 degrees: the look that read as hung flat (the regression it guards).
                    var old = WeaponPose.Boxes(WeaponKind.Shield, 1, bx, by, bz, p.Yaw, seed)[0];
                    if (old.Sy >= by * 0.85f || Math.Abs(old.Tilt) < 20f) flat = true;
                }
            }
        }
        Check(inside, $"RULE shields: every leaning shield with its reach inside its cell, in the back half ({poses} poses)" + (inside ? "" : " [" + why + "]"));
        Check(foot && lean, $"RULE shields: foot on the cell floor, leaning {WeaponPose.ShieldLeanDeg}+-{WeaponPose.ShieldLeanJit} where the depth has room, never under 10 degrees, never taller than {WeaponPose.ShieldH} of the cell" + (foot && lean ? "" : " [" + why + "]"));
        Check(pair, $"RULE shields: a pair stands toward its shared border, the second leaning {WeaponPose.ShieldPairLean} degrees less ({pairsDeep} pairs with the full lean)" + (pair ? "" : " [" + why + "]"));
        Check(lone && sides.Contains(1) && sides.Contains(-1), "RULE shields: a lone shield stands off-centre on a seeded side (both sides occur)" + (lone ? "" : " [" + why + "]"));
        Check(same, "RULE shields: seeded, the same on every call");
        Check(!flat, "RULE shields: Boxes(Shield) gives the new lean too (no cell keeps the near-full-height 8-degree pose that read as hung flat)");
        // Overlap of several in one cell (not reachable from the plan today, kept): the next covers ShieldOverlap of the one before.
        var two = WeaponPose.ShieldLean(2, 1.2f, 0.5f, 0.6f, 0f, 5u, 0, false);
        float g2 = Math.Abs(two[1].Cx - two[0].Cx), sw2 = two[0].Sx;
        Check(two.Count == 2 && Math.Abs(g2 - sw2 * (1f - WeaponPose.ShieldOverlap)) <= 0.2f * sw2 * (1f - WeaponPose.ShieldOverlap) + 1e-4f, "RULE shields: several in one cell still overlap by ShieldOverlap");
        string line = WeaponPose.PoseLine("ShieldWood", WeaponKind.Shield, 1, new CopyBox { Sx = 0.4f, Sy = 0.37f, Sz = 0.06f, Cx = 0.1f, Cy = -0.05f, Cz = -0.2f, Tilt = 24f, Yaw = 0f });
        Check(line == "Shown weapon pose: 'ShieldWood' class shield, 1 copies, first box 0.40 x 0.37 x 0.06 at 0.10,-0.05,-0.20, tilt 24.0, yaw 0.0, standing.", "RULE pose line: starts 'Shown weapon pose:', names the class, copies, the first box and tilt [" + line + "]");
        Check(WeaponPose.PoseLine("SwordIron", WeaponKind.Blade, 1, new CopyBox()).EndsWith("hung.") && WeaponPose.PoseLine("X", WeaponKind.None, 1, new CopyBox()).EndsWith("flat on the rail."), "RULE pose line: hung, standing or flat on the rail by class");
        // Glue: the presenter finds the level's other cell, asks ShieldLean with the side and the second flag, and writes the pose line once per kind behind the dev switch.
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        Check(pres.Contains("int otherCell = c.Cell ^ 1; int side = 0;") && pres.Contains("side = WeaponPose.PairSide(p.Cx, p.Cz, op.Cx, op.Cz, p.Yaw);") && pres.Contains("ws = WeaponPose.ShieldLean(n, box.x, box.y, box.z, p.Yaw, ScrollRack.Seed(c.Prefab, b, c.Cell), side, side != 0 && (c.Cell & 1) == 1);")
              && pres.Contains("if (Plugin.DevCommandsOn && poseSaid.Add(c.Prefab)) Plugin.Log.LogInfo(WeaponPose.PoseLine(c.Prefab, wk,"),
            "shield glue: the presenter pairs the level's two cells, leans by the pure rule, and names each kind's pose once behind the dev switch");
    }

    // Step 3. The bright piles at their cause: the cap walks every glow-named colour property of the shader and goes on per material
    // index; what it cannot reach (albedo under bloom) has the brightness cap; the detail line names what a bright kind carries.
    static void Bright(Action<bool, string> Check)
    {
        Check(EmissionCap.IsGlowProp("_EmissionColor") && EmissionCap.IsGlowProp("_EmissiveColor") && EmissionCap.IsGlowProp("_EdgeGlow") && EmissionCap.IsGlowProp("_GlowColor") && EmissionCap.IsGlowProp("emissionTint")
              && !EmissionCap.IsGlowProp("_Color") && !EmissionCap.IsGlowProp("_MainTex") && !EmissionCap.IsGlowProp("_SpecColor") && !EmissionCap.IsGlowProp(null),
            "RULE glow props: every colour property named with Emis or Glow (any case), nothing else");
        var walked = EmissionCap.GlowProps(new[] { "_Color", "_EmissionColor", "_SpecColor", "_EdgeGlow", "_EmissiveColor" });
        Check(walked.SequenceEqual(new[] { "_EmissionColor", "_EdgeGlow", "_EmissiveColor" }) && EmissionCap.GlowProps(null).Count == 0, "RULE glow props: walked from the shader's colour properties in its order");
        Check(BrightCap.Default == 0.6f && BrightCap.Factor(-1f) == 0f && BrightCap.Factor(2f) == 1f && !BrightCap.Active(1f) && BrightCap.Active(0.6f), "RULE brightness cap: default 0.6, clamped, 1 = off");
        Check(Math.Abs(BrightCap.Brightness(1f, 1f, 1f, 0.9f) - 0.9f) < 1e-6f && Math.Abs(BrightCap.Brightness(0.5f, 0.2f, 0.1f, null) - 0.5f) < 1e-6f && Math.Abs(BrightCap.Brightness(2f, 0f, 0f, 0.5f) - 1f) < 1e-6f && BrightCap.Brightness(-1f, -1f, -1f, 0.5f) == 0f,
            "RULE brightness: the main colour's strongest channel times the texture average (1 without a texture; HDR counts; never negative)");
        Check(BrightCap.Needs(0.6f, 0.9f) && !BrightCap.Needs(0.6f, 0.6f) && !BrightCap.Needs(0.6f, 0.3f) && !BrightCap.Needs(1f, 2f) && BrightCap.Needs(0f, 0.01f),
            "RULE brightness cap: scaled only when the brightness is over the cap and the cap is under 1");
        Check(Math.Abs(BrightCap.Scale(0.6f, 0.9f) - 0.6f / 0.9f) < 1e-6f && BrightCap.Scale(0.6f, 0.5f) == 1f && BrightCap.Scale(1f, 3f) == 1f && Math.Abs(BrightCap.Scale(0.6f, 0.9f) * 0.9f - 0.6f) < 1e-6f,
            "RULE brightness cap: the main colour is scaled so brightness x scale equals the cap; 1 when nothing is needed");
        Check(BrightCap.MayMeasure(0) && BrightCap.MayMeasure(BrightCap.TexturesMax - 1) && !BrightCap.MayMeasure(BrightCap.TexturesMax) && BrightCap.TexturesMax >= 100 && BrightCap.TexturesMax <= 400,
            $"RULE brightness cap: at most {BrightCap.TexturesMax} texture averages measured a session");
        Check(BrightCap.Suspicious(true, "Standard", 0.5f, 0.5f, 0.5f, false) && BrightCap.Suspicious(false, "Custom/Creature", 0.5f, 0.5f, 0.5f, false) && BrightCap.Suspicious(false, "Standard", 1.2f, 0.5f, 0.5f, false)
              && BrightCap.Suspicious(false, "Standard", 0.5f, 0.5f, 0.5f, true) && !BrightCap.Suspicious(false, "Standard", 1f, 1f, 1f, false) && !BrightCap.Suspicious(false, "Lux Standard", 0.2f, 0.2f, 0.2f, false),
            "RULE bright detail: a line for a non-black glow colour, a shader not named like the standard one, a main channel over 1, or an emission map");
        string line = BrightCap.DetailLine("PT_AlloyRime", "bar", "Custom/StaticRock", 2, new[] { ("_Color", 1f, 1f, 1f, 1f), ("_EmissionColor", 2f, 2f, 2f, 1f), ("_EdgeGlow", 0f, 0f, 0f, 1f) }, new[] { "_EMISSION" }, 0.93f, 0.93f, 0.6f);
        Check(line.StartsWith("Shown bright detail: 'PT_AlloyRime' bar [shader Custom/StaticRock; 2 material(s); colours: _Color=1.00,1.00,1.00,1.00 _EmissionColor=2.00,2.00,2.00,1.00 GLOW _EdgeGlow=0.00,0.00,0.00,1.00; keywords _EMISSION; texture average 0.93; brightness 0.93 (cap 0.60, SCALED)]"),
            "RULE bright detail line: starts 'Shown bright detail:', every colour property with its value, GLOW marked, keywords, texture average, brightness against the cap [" + line + "]");
        string none = BrightCap.DetailLine("X", "p", null, 1, null, null, null, 0.5f, 1f);
        Check(none.Contains("[shader none; 1 material(s); colours: none; keywords none; texture average none; brightness 0.50 (cap 1.00)]"), "RULE bright detail line: empty parts read as none");
        // Glue: the caps go through CapMaterial per material index; the main colour scaled by the pure rule; the detail line once per
        // kind behind the dev switch; the setting read on the pass and in the redraw signature.
        string look = string.Join("\n", System.IO.File.ReadAllLines(R4Tests.Src("Display/ItemLook.cs")).Where(l => !l.TrimStart().StartsWith("//")));
        int c0 = look.IndexOf("void CapMaterial(MeshRenderer mr, Material mt, int index)"), c1 = look.IndexOf("static float? TexAverage(Material mt)");
        string capm = c0 >= 0 && c1 > c0 ? look.Substring(c0, c1 - c0) : "";
        Check(capm.Length > 0 && capm.Contains("if (sh.GetPropertyType(i) != UnityEngine.Rendering.ShaderPropertyType.Color) continue;") && capm.Contains("if (!EmissionCap.IsGlowProp(name)) continue;")
              && capm.Contains("mr.GetPropertyBlock(block, index);") && capm.Contains("float f = BrightCap.Needs(Bright, bright) ? BrightCap.Scale(Bright, bright) : 1f;") && capm.Contains("block.SetColor(\"_Color\", new Color(c.r * f, c.g * f, c.b * f, c.a));")
              && !capm.Contains("EmissionCap.Props"),
            "bright glue: the glow properties walked by type over the shader, the brightness cap on the main colour, one block per material index");
        Check(look.Contains("if (Plugin.DevCommandsOn && p.Mats != null && p.Mats.Length > 0 && brightSaid.Add(Prefab)) BrightDetail(") && look.Contains("BrightCap.DetailLine(Prefab, part, sh.name, mats.Length, colours, mt.shaderKeywords, avg,") && look.Contains("if (!forced && !BrightCap.Suspicious(glow, sh.name, main.r, main.g, main.b, emap)) return;"),
            "bright glue: the detail line once per kind behind the dev switch, by the pure trigger");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs")), bind = System.IO.File.ReadAllText(R4Tests.Src("Display/IndexBinding.cs"));
        Check(pres.Contains("ItemLook.Bright = DisplayConfig.BrightnessCap != null ? BrightCap.Factor(DisplayConfig.BrightnessCap.Value) : 1f;") && pres.Contains("6464 * (int)Math.Round(ItemLook.Bright * 100f)")
              && bind.Contains("config.Bind(\"Display\", \"Brightness cap\", StorageStructures.Logic.BrightCap.Default,") && bind.Contains("new AcceptableValueRange<float>(0f, 1f)"),
            "bright glue: [Display] Brightness cap 0..1, read on the pass, a change redraws");
    }

    // Step 2. Folded garments that read as cloth and carry the garment's colour: the shader source chosen by an explicit check (never a
    // snow renderer's), the tint baked per kind within a bound, a fold line between layers, the stack lower and wider, never brighter
    // than the plank by more than a stated factor.
    static void Cloth(Action<bool, string> Check)
    {
        Func<string, string, string, bool, bool, GarmentFold.MatCandidate> C = (r, p, sh, tex, col) => new GarmentFold.MatCandidate { Renderer = r, Parent = p, Shader = sh, HasMainTex = tex, HasColor = col };
        var snowFirst = new[] { C("snow", "wood_floor", "Valheim/Snow Mesh", true, true), C("floor_mesh", "new", "Custom/Piece", true, true) };
        var snowShaderOnly = new[] { C("cover", "new", "Valheim/Snow Mesh", true, true), C("floor_mesh", "new", "Custom/Piece", true, true) };
        var noColour = new[] { C("a", "new", "Custom/Vegetation", true, false), C("b", "new", "Custom/Piece", true, true) };
        var onlyNoColour = new[] { C("a", "new", "Custom/Vegetation", true, false) };
        var nothing = new[] { C("snow", "new", "Custom/Piece", true, true), C("b", "new", "Custom/Piece", false, true) };
        Check(GarmentFold.PickClothSource(snowFirst) == 1 && GarmentFold.PickClothSource(snowShaderOnly) == 1 && GarmentFold.PickClothSource(noColour) == 1 && GarmentFold.PickClothSource(onlyNoColour) == 0
              && GarmentFold.PickClothSource(nothing) == -1 && GarmentFold.PickClothSource(null) == -1 && GarmentFold.SnowShader("Valheim/Snow Mesh") && !GarmentFold.SnowShader("Custom/Piece"),
            "RULE cloth shader: the first non-snow material (by renderer name, parent name and shader name) with _MainTex and _Color; one with _MainTex only as a second choice; none = pegs");
        // The tint bound: the strongest channel never over MaxBright = PlankAlbedo x OverPlankMax, never under MinBright; black and none = neutral.
        Check(Math.Abs(GarmentFold.MaxBright - GarmentFold.PlankAlbedo * GarmentFold.OverPlankMax) < 1e-4f && GarmentFold.OverPlankMax <= 1.5f && GarmentFold.MaxBright <= 0.75f,
            $"RULE tint: a folded garment is never brighter than the plank by more than {GarmentFold.OverPlankMax:F1} x (MaxBright {GarmentFold.MaxBright:F2})");
        var white = GarmentFold.Tint(1f, 1f, 1f); var snowy = GarmentFold.Tint(0.95f, 0.97f, 1f);
        Check(Math.Max(white.r, Math.Max(white.g, white.b)) <= GarmentFold.MaxBright + 1e-4f && Math.Max(snowy.r, Math.Max(snowy.g, snowy.b)) <= GarmentFold.MaxBright + 1e-4f && snowy.b > snowy.r,
            "RULE tint: white and near-white textures are held to the bound keeping their hue");
        var fc = GarmentFold.FoldColour(); var nb = Math.Max(GarmentFold.ClothR, Math.Max(GarmentFold.ClothG, GarmentFold.ClothB));
        Check(fc.r < GarmentFold.ClothR && fc.g < GarmentFold.ClothG && fc.b < GarmentFold.ClothB && Math.Max(fc.r, Math.Max(fc.g, fc.b)) < nb * 0.6f, "RULE fold line: darker than the cloth (under 0.6 of the neutral)");
        // The baked texture: BakeSize^2 pixels of the one tint; the per-kind bound.
        var px = GarmentFold.Bake(0.4f, 0.3f, 0.2f);
        Check(px.Length == GarmentFold.BakeSize * GarmentFold.BakeSize && px.All(q => q[0] == 0.4f && q[1] == 0.3f && q[2] == 0.2f) && GarmentFold.BakeSize >= 1 && GarmentFold.BakeSize <= 4, "RULE bake: a tiny texture of the one tint");
        Check(GarmentFold.OwnMaterial(0) && GarmentFold.OwnMaterial(GarmentFold.KindMaterialsMax - 1) && !GarmentFold.OwnMaterial(GarmentFold.KindMaterialsMax) && GarmentFold.KindMaterialsMax >= 16 && GarmentFold.KindMaterialsMax <= 64,
            $"RULE bake: at most {GarmentFold.KindMaterialsMax} per-kind materials a session, then the shared neutral cloth");
        string tl = GarmentFold.TintLine("ArmorBronzeChest", 0.41f, 0.33f, 0.2f, "armour texture", 3);
        Check(tl.StartsWith("Shown fold tint:") && tl.Contains("'ArmorBronzeChest' 0.41,0.33,0.20 from armour texture (3 of " + GarmentFold.KindMaterialsMax + " kind materials)."), "RULE tint line: starts 'Shown fold tint:', names the kind, r,g,b, the source and the material count [" + tl + "]");
        // The fold-line arithmetic: one line between each pair of layers, at their junction, thin, a little wider than both, inside the cell and on the plank.
        Check(GarmentFold.Lines(1) == 1 && GarmentFold.Lines(2) == 1 && GarmentFold.Lines(3) == 1 && GarmentFold.Lines(9) == 1, "RULE fold lines: one per stack, under the top layer (the renderer bound)");
        var t = UnitTypes.Get(CabinetFamilies.ArmourRack);
        bool at = true, inside = true, lower = true; string why = null; int lines = 0;
        foreach (var (s, w, h, d, _) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d); var infos = ShelfLayout.BayInfos(runs); var pls = ShelfLayout.Places(runs);
            foreach (var bi in infos)
            {
                var run = runs[bi.RackIndex];
                for (int cell = 0; cell < UnitTypes.CellsPerBay(t, run.Levels); cell++)
                {
                    var p = ShelfLayout.CellPlace(pls, bi, t.CellsPerLevel, cell, t.CellFillH);
                    float bx = p.Sx * 0.9f, by = p.Sy * 0.9f, bz = p.Sz * 0.9f;
                    uint seed = ScrollRack.Seed("ArmorBronzeChest", bi.Bay, cell);
                    var plank = GarmentFold.Plank(bx, by, bz, p.Yaw, seed);
                    for (int n = 2; n <= 3; n++)
                    {
                        var L = GarmentFold.Stack(n, bx, by, bz, p.Yaw, seed);
                        var F = GarmentFold.FoldLines(L);
                        if (F.Count != 1) { at = false; why = $"{F.Count} lines for {n} layers"; }
                        for (int k = 0; k < F.Count; k++)
                        {
                            var q = F[k]; var lo = L[n - 2]; var hi = L[n - 1]; lines++;
                            if (Math.Abs(q.Cy - (lo.Cy + lo.Sy / 2f)) > 1e-5f || q.Sy > GarmentFold.FoldT + 1e-6f || q.Sy > lo.Sy / 2f + 1e-6f) { at = false; why = $"line {k} not at the junction or too thick ({s} cell {cell})"; }
                            if (q.Sx < Math.Max(lo.Sx, hi.Sx) + 2f * GarmentFold.FoldOut - 1e-5f || q.Sz < Math.Max(lo.Sz, hi.Sz) + 2f * GarmentFold.FoldOut - 1e-5f) { at = false; why = $"line {k} not wider than the layers"; }
                            if (Math.Abs(q.Cx) + q.Sx / 2f > bx / 2f + 1e-4f || Math.Abs(q.Cz) + q.Sz / 2f > bz / 2f + 1e-4f || Math.Abs(q.Cy) + q.Sy / 2f > by / 2f + 1e-4f) { inside = false; why = $"line {k} outside the cell ({s} cell {cell})"; }
                            if (Math.Abs(q.Cx - plank.Cx) + q.Sx / 2f > plank.Sx / 2f + 1e-4f || Math.Abs(q.Cz - plank.Cz) + q.Sz / 2f > plank.Sz / 2f + 1e-4f) { inside = false; why = $"line {k} off the plank ({s} cell {cell})"; }
                        }
                        // Lower than a paper ream: the layers (above the plank) under 7 cm high in all.
                        float top = L[L.Count - 1].Cy + L[L.Count - 1].Sy / 2f - (plank.Cy + plank.Sy / 2f);
                        if (top > 0.07f + 1e-4f) { lower = false; why = $"stack {top:F3} m high ({s} cell {cell})"; }
                    }
                }
            }
        }
        Check(at, $"RULE fold lines: one per stack at the junction under the top layer, FoldT thin, wider than both by FoldOut ({lines} lines)" + (at ? "" : " [" + why + "]"));
        Check(inside, "RULE fold lines: inside the cell and on the plank" + (inside ? "" : " [" + why + "]"));
        Check(lower, "RULE folded: the layers under 7 cm high in all (a bundle, not a ream)" + (lower ? "" : " [" + why + "]"));
        // Glue: the presenter picks the shader by the rule, bakes a texture per kind under the bound, draws the fold lines with one shared
        // material and sets no tint through a property block.
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        int f0 = pres.IndexOf("static Material clothMat, foldMat;"), f1 = pres.IndexOf("// The average colour of a kind's armour texture");
        string body = f0 >= 0 && f1 > f0 ? pres.Substring(f0, f1 - f0) : "";
        Check(body.Length > 0 && body.Contains("int pick = GarmentFold.PickClothSource(cands);") && body.Contains("GarmentFold.OwnMaterial(kindMats.Count) ? BakedCloth(clothMat,") && body.Contains("var lines = GarmentFold.FoldLines(slabs);")
              && body.Contains("mr.sharedMaterial = line ? foldMat : mat;") && !body.Contains("SetPropertyBlock") && body.Contains("GarmentFold.Bake(r, g, b)") && body.Contains("Shown fold shader:") && body.Contains("GarmentFold.TintLine("),
            "cloth glue: shader by PickClothSource, tint baked per kind under the bound, fold lines from the pure rule with one shared material, no property-block tint");
    }

    // Step 1. The round 9 numbers that no test pinned, each by what a player would see go wrong: a blade hung at half the cell's
    // height, copies standing in the front half of the cell, a blade as wide as a bow, a folded garment's stack as big as the cell or
    // its slabs as thick as planks.
    static void Pins(Action<bool, string> Check)
    {
        Check(WeaponPose.BladeHang >= 0.85f && WeaponPose.BladeHang <= 0.97f, $"RULE blades: hung with the top near the cell's top, BladeHang {WeaponPose.BladeHang:F2} in 0.85..0.97");
        Check(WeaponPose.BackUse >= 0.35f && WeaponPose.BackUse <= 0.55f, $"RULE weapons: the copies use the back part of the depth, BackUse {WeaponPose.BackUse:F2} in 0.35..0.55");
        Check(WeaponPose.BladeW >= 0.10f && WeaponPose.BladeW <= 0.22f && WeaponPose.BowW >= 0.16f && WeaponPose.BowW <= 0.30f && WeaponPose.BladeW < WeaponPose.BowW,
            $"RULE weapons: a hung blade's box is narrower than a bow's (BladeW {WeaponPose.BladeW:F2} in 0.10..0.22, BowW {WeaponPose.BowW:F2} in 0.16..0.30)");
        Check(GarmentFold.StackMaxA >= 0.20f && GarmentFold.StackMaxA <= 0.40f && GarmentFold.StackMaxC >= 0.15f && GarmentFold.StackMaxC <= 0.30f && GarmentFold.StackMaxC <= GarmentFold.StackMaxA,
            $"RULE folded: a garment's footprint is a folded bundle, not a cell (StackMaxA {GarmentFold.StackMaxA:F2} in 0.20..0.40, StackMaxC {GarmentFold.StackMaxC:F2} in 0.15..0.30)");
        Check(GarmentFold.SlabT >= 0.01f && GarmentFold.SlabT <= 0.04f, $"RULE folded: a slab is cloth-thin, SlabT {GarmentFold.SlabT:F3} in 0.01..0.04");
        // The numbers as used, over every weapon-rack cell of every size: the hung top within 2 cm of floor + sy x BladeHang; a hung
        // blade's box exactly BladeW wide and a bow's BowW where the cell has room; every box and its reach inside BackUse of the depth.
        var t = UnitTypes.Get(CabinetFamilies.WeaponRack);
        bool top = true, wide = true, back = true; string why = null; int poses = 0;
        foreach (var (s, w, h, d, _) in UnitTests.Sizes)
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
                    float len = ax ? bx : bz, dep = ax ? bz : bx;
                    foreach (var k in new[] { WeaponKind.Long, WeaponKind.Blade, WeaponKind.Bow, WeaponKind.Shield })
                        for (int n = 1; n <= 3; n++)
                        {
                            var L = WeaponPose.Boxes(k, n, bx, by, bz, p.Yaw, ScrollRack.Seed("Pin" + k, bi.Bay, cell));
                            foreach (var q in L)
                            {
                                poses++;
                                // The band is stated in the cell's own terms (the top 15 % of its height), not from the constant, so a moved constant fails here too.
                                float qTop = q.Cy + q.Sy / 2f;
                                if (k == WeaponKind.Blade && (qTop < by / 2f - 0.15f * by - 0.02f || qTop > by / 2f + 1e-4f)) { top = false; why = $"blade top {qTop:F3} of {by / 2f:F3} ({s} cell {cell})"; }
                                float sa = ax ? q.Sx : q.Sz, sc = ax ? q.Sz : q.Sx, cc = ax ? q.Cz : q.Cx;
                                if (k == WeaponKind.Blade && len / n * 0.9f >= WeaponPose.BladeW && Math.Abs(sa - WeaponPose.BladeW) > 1e-4f) { wide = false; why = $"blade width {sa:F3} not BladeW"; }
                                if (k == WeaponKind.Bow && len / n * 0.9f >= WeaponPose.BowW && Math.Abs(sa - WeaponPose.BowW) > 1e-4f) { wide = false; why = $"bow width {sa:F3} not BowW"; }
                                // The across extent from the board (the cell's back face) to the box's front face: a standing kind's foot is its
                                // front-most point (its lean takes the top BACK to the board), so the box's front face is the whole reach.
                                float fromBack = dep / 2f - Math.Abs(cc) + sc / 2f;
                                if (fromBack > dep * WeaponPose.BackUse + 1e-3f) { back = false; why = $"{k} copy uses {fromBack:F3} of depth {dep:F3} (BackUse {WeaponPose.BackUse})"; }
                            }
                        }
                }
            }
        }
        Check(top, $"RULE blades: the hung top in the top 15 % of the cell over every size ({poses} poses)" + (top ? "" : " [" + why + "]"));
        Check(wide, "RULE weapons: a hung blade's box is BladeW wide and a bow's BowW where the cell has room" + (wide ? "" : " [" + why + "]"));
        Check(back, "RULE weapons: every copy with its lean inside BackUse of the depth from the board" + (back ? "" : " [" + why + "]"));
        // The folded garment's numbers as used: a wide cell's plank reaches StackMax + 0.04 and no plank exceeds it; a tall cell's slabs are SlabT thick.
        var plank = GarmentFold.Plank(1.2f, 0.5f, 0.6f, 0f, 3u);
        var stack = GarmentFold.Stack(3, 1.2f, 0.5f, 0.6f, 0f, 3u);
        Check(Math.Abs(plank.Sx - (GarmentFold.StackMaxA + 0.04f)) < 1e-4f && Math.Abs(plank.Sz - (GarmentFold.StackMaxC + 0.04f)) < 1e-4f,
            $"RULE folded: in a wide cell the plank is StackMax + 0.04 ({plank.Sx:F3} x {plank.Sz:F3})");
        Check(stack.Count == 3 && stack.All(q => Math.Abs(q.Sy - GarmentFold.SlabT) < 1e-4f), "RULE folded: in a tall cell every slab is SlabT thick");
    }
}
