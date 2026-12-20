// Weapon racks round 1: the weapon-rack cabinet unit (vanilla parts), its arrangement, its routing and the never-worse rule.
// Ids are written as literals ("weaponrack", "rack") so the file also compiles against the code before the rack existed.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class RackTests
{
    const string Id = "weaponrack", Arr = "rack";

    public static void Run(Action<bool, string> Check)
    {
        Unit(Check);
        Arrangement(Check);
        Routing(Check);
        NeverWorse(Check);
    }

    // A weapon-heavy store: `weapons` one-stack weapon kinds spread over one-handed, two-handed, spears and bows (a few shields
    // and tools among them), beside `mats` one-stack material kinds and `bars` bar kinds of 3 stacks (a cabinet of another family).
    static List<ItemFacts> WeaponHeavy(int weapons, int mats, int bars, int seed)
    {
        var rng = new Random(seed);
        string[] types = { "OneHandedWeapon", "TwoHandedWeapon", "Bow", "OneHandedWeapon", "TwoHandedWeaponLeft", "Shield", "Tool", "OneHandedWeapon" };
        var L = new List<ItemFacts>();
        for (int i = 0; i < weapons; i++) L.Add(F("Wpn" + i.ToString("D4"), types[(i + seed) % types.Length], 1, 1));
        for (int i = 0; i < mats; i++) L.Add(F("Mat" + i.ToString("D4"), "Material", 1 + rng.Next(50), 50));
        for (int i = 0; i < bars; i++) for (int k = 0; k < 3; k++) L.Add(F("Bar" + i, "Material", 50, 50, "bar"));
        return L;
    }

    // ---- Step 4: never worse. With racks on, never more kinds not shown in total than with cabinets off, on weapon-heavy shapes in
    // every size, both routes, models per slot 1 and 3; no count lost. A route that gives ONLY the rack shows exactly as many kinds
    // as the plain plan (the rack has the shelf's capacity), and then every shown weapon of a rack section is on a rack.
    static void NeverWorse(Action<bool, string> Check)
    {
        var map = ListMap();
        Func<ModelEntry, string, string> rackOnly = (m, sid) => CabinetFamilies.For(m.Prefab, sid, null, false, true) == Id ? Id : null;
        int cases = 0, worse = 0, lost = 0, notEqual = 0, offRack = 0, declined = 0; string firstWorse = null, firstLost = null, firstEq = null, firstOff = null;
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d);
            foreach (double share in new[] { 0.05, 0.2, 0.5, 0.9, 1.0, 1.5 })
                foreach (int bars in new[] { 0, 4 })
                    foreach (int mps in new[] { 1, 3 })
                    {
                        int weapons = Math.Max(1, (int)(top * share)), mats = Math.Max(0, top - weapons - 3 * bars);
                        var idx = Index(WeaponHeavy(weapons, mats, bars, cases));
                        int cap = ShownRules.Cap(top, mps);
                        var plain = UnitPlanner.Plan(idx, runs, top, mps, cap);
                        foreach (var (rname, route) in new[] { ("sections", Route(null, true)), ("lists", Route(map, true)), ("rack only", rackOnly) })
                        {
                            cases++;
                            var p = UnitPlanner.Plan(idx, runs, top, mps, cap, route);
                            string tag = $"{s} {weapons} weapons {mats} mats {bars} bars mps{mps} {rname}";
                            if (p.NotShownKinds > plain.NotShownKinds) { worse++; firstWorse ??= $"{tag}: {plain.NotShownKinds}->{p.NotShownKinds}"; }
                            if (p.Sections.Sum(g => g.Shown) + p.NotShownKinds != idx.Models || p.Sections.Sum(g => g.Kinds) != idx.Models) { lost++; firstLost ??= tag; }
                            if (rname != "rack only") continue;
                            if (p.NotShownKinds != plain.NotShownKinds) { notEqual++; firstEq ??= $"{tag}: {plain.NotShownKinds} vs {p.NotShownKinds}"; }
                            if (CabinetPlanTests.Digest(p) == CabinetPlanTests.Digest(plain)) { declined++; continue; }
                            var rackKeys = new HashSet<string>(idx.Sections.Where(se => Array.IndexOf(RackSections, se.Section.Id) >= 0).SelectMany(se => se.Models).Select(m => m.Key));
                            foreach (var b in p.Bays) foreach (var c in b.Cells)
                                    if (rackKeys.Contains(c.Key) != (b.Type == Id)) { offRack++; firstOff ??= $"{tag}: {c.Key} in {b.Type}"; }
                        }
                    }
        }
        Check(worse == 0, $"RULE racks never worse ({cases} weapon-heavy cases, 3 sizes, both routes and rack only): never more kinds not shown in total than without cabinets (worse {worse}{(firstWorse == null ? "" : ", first " + firstWorse)})");
        Check(lost == 0, $"RULE racks never worse: no count lost or hidden (shown + not shown = kinds, every kind in one group) ({lost}{(firstLost == null ? "" : ", first " + firstLost)})");
        Check(notEqual == 0, $"RULE rack only: exactly as many kinds not shown as the plain plan (the shelf's capacity) ({notEqual} differ{(firstEq == null ? "" : ", first " + firstEq)})");
        Check(offRack == 0, $"RULE rack only: every drawn weapon of a rack section is on a rack and nothing else is ({offRack}{(firstOff == null ? "" : ", first " + firstOff)}; {declined} cases the plain plan)");
        System.Console.WriteLine($"  racks never worse: {cases} cases, worse {worse}, rack-only plans equal to the plain plan {declined}");
    }

    static ItemFacts F(string prefab, string type, int stack = 1, int max = 1, params string[] tags)
    {
        var f = new ItemFacts { Prefab = prefab, Token = "$item_" + (prefab ?? "x").ToLowerInvariant(), Type = type, Stack = stack, MaxStack = max };
        foreach (var t in tags) f.Tags.Add(t);
        return f;
    }

    static DisplayIndex Index(IEnumerable<ItemFacts> items) { var i = new DisplayIndex(SectionTable.Default()); i.Rebuild(items); return i; }
    static KeyValuePair<string, string> A(string store, string accepts) => new KeyValuePair<string, string>(store, accepts);
    static readonly string[] WeaponTypes = { "OneHandedWeapon", "TwoHandedWeapon", "TwoHandedWeaponLeft", "Bow" };
    static bool IsWeapon(ItemFacts f) => Array.IndexOf(WeaponTypes, f.Type) >= 0;
    static readonly string[] RackSections = { "onehanded", "long", "bows" };

    // A map like the other mod's: some stores with lists, and a weapon store with an EMPTY list (it takes weapons by a code rule).
    static CabinetMap ListMap() => CabinetMap.Build(new[] { A("Metal Rack (tall)", "Bronze,Iron"), A("Smiths Drawers", "BronzeNails"), A("Ore Bin", "CopperOre"),
        A("Timber Crib", "Wood"), A("Mead Rack", "MeadHealthMinor"), A("Weapon Rack A", ""), A("Arsenal Spine", "") }, CabinetFamilies.Preference);
    static Func<ModelEntry, string, string> Route(CabinetMap map, bool sectionRoute)
        => (m, sid) => CabinetFamilies.For(m.Prefab, sid, map == null ? (Func<string, string>)null : map.For, map != null && map.Stores > 0, sectionRoute);
    // The route as it was before weapon racks: the same, except that a kind of a rack section is never given a cabinet by our sections.
    static Func<ModelEntry, string, string> OldRoute(CabinetMap map)
    {
        var r = Route(map, true);
        bool lists = map != null && map.Stores > 0;
        return (m, sid) => !lists && Array.IndexOf(RackSections, sid) >= 0 ? null : (lists && Array.IndexOf(RackSections, sid) >= 0 && map.For(m.Prefab) == null ? null : r(m, sid));
    }

    // The 24 fixtures of the cabinet tests (every size at top tier: mixed, variety, one kind, mixed-small; models per slot 1 and 3)
    // with every weapon stack taken out.
    static IEnumerable<(string name, DisplayIndex idx, List<Rack> runs, int top, int mps)> NoWeaponFixtures()
    {
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d);
            foreach (int mps in new[] { 1, 3 })
            {
                yield return ($"{s} mixed mps{mps}", Index(UnitTests.Mixed(top).Where(f => !IsWeapon(f))), runs, top, mps);
                yield return ($"{s} variety mps{mps}", Index(UnitTests.Variety(top).Where(f => !IsWeapon(f))), runs, top, mps);
                yield return ($"{s} wood mps{mps}", Index(UnitTests.OneKind(top, "Wood")), runs, top, mps);
                yield return ($"{s} mixed-small mps{mps}", Index(UnitTests.Mixed(top / 8).Where(f => !IsWeapon(f))), runs, top, mps);
            }
        }
    }

    static string Sha(string text)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text))).Replace("-", "").Substring(0, 16);
    }

    // Recorded on the code before weapon racks (3974736) by this same test: the 24 weapon-free fixtures' plans under our section route
    // and under the lists route, and the 240-case crowded probe (1-12 bar kinds x 1-20 stacks, about a thousand materials).
    const string PinSections = "CDD5910B9595C7CA", PinLists = "7247BBC0A5C14F39", PinCrowded = "A1D5BED29E120D73";

    // ---- Step 2: routing. Our section route: onehanded, long and bows -> the weapon rack; shields, tools, armour -> none. With the
    // other mod's lists: a kind no store takes, in a rack section, takes the rack (its weapon stores have empty lists); every other
    // kind with no store keeps no cabinet, and a kind whose store we do not draw keeps none, exactly as before.
    static void Routing(Action<bool, string> Check)
    {
        Check(RackSections.All(sid => CabinetFamilies.ForSection(sid) == Id), "RULE rack route: onehanded, long and bows -> the weapon rack (our sections)");
        Check(new[] { "shields", "tools", "armour", "utility", "ammo", "trophies" }.All(sid => CabinetFamilies.ForSection(sid) == null), "RULE rack route: shields, tools, armour, utility, ammo, trophies -> no cabinet (they stay on the shelf)");
        var map = ListMap();
        Check(map.Stores == 5, $"rack route: the list map has 5 stores with a list (the two weapon stores' lists are empty; got {map.Stores})");
        Check(CabinetFamilies.For("SwordIron", "onehanded", map.For, true, true) == Id && CabinetFamilies.For("AtgeirBronze", "long", map.For, true, true) == Id && CabinetFamilies.For("BowFineWood", "bows", map.For, true, true) == Id,
            "RULE rack route with lists: a weapon no store takes falls to our section route (the rack)");
        Check(CabinetFamilies.For("SwordIron", "onehanded", map.For, true, false) == null, "RULE rack route with lists: the section route off -> no rack for a weapon with no store");
        Check(CabinetFamilies.For("MeadStaminaMinor", "meads", map.For, true, true) == null && CabinetFamilies.For("DeerHide", "hides", map.For, true, true) == null && CabinetFamilies.For("Kind7", "shields", map.For, true, true) == null,
            "RULE rack route with lists: a NON-weapon kind no store takes -> no cabinet, as before (meads, hides, shields)");
        var named = CabinetMap.Build(new[] { A("Weapon Rack A", "SwordIron"), A("Ore Bin", "CopperOre") }, CabinetFamilies.Preference);
        Check(CabinetFamilies.For("SwordIron", "onehanded", named.For, true, true) == null, "RULE rack route with lists: a weapon whose store we do not draw keeps no cabinet, as before");
        Check(CabinetFamilies.For("Bronze", "onehanded", map.For, true, true) == CabinetFamilies.MetalRack, "rack route with lists: a store that names the kind still decides");
        Check(CabinetFamilies.For("SwordIron", "onehanded", _ => throw new InvalidOperationException(), true, true) == Id, "rack route: a throwing lookup is no store (no throw)");
        Check(CabinetFamilies.For(null, "onehanded", map.For, true, true) == Id && CabinetFamilies.For("SwordIron", null, map.For, true, true) == null, "rack route: no prefab -> no store; no section -> no cabinet (no throw)");

        // No non-weapon kind's unit changes: the 24 weapon-free fixtures and the 240-case probe give the plans recorded before racks.
        var sb1 = new System.Text.StringBuilder(); var sb2 = new System.Text.StringBuilder();
        foreach (var f in NoWeaponFixtures())
        {
            int cap = ShownRules.Cap(f.top, f.mps);
            sb1.Append(f.name).Append(' ').Append(CabinetPlanTests.Digest(UnitPlanner.Plan(f.idx, f.runs, f.top, f.mps, cap, Route(null, true)))).Append('\n');
            sb2.Append(f.name).Append(' ').Append(CabinetPlanTests.Digest(UnitPlanner.Plan(f.idx, f.runs, f.top, f.mps, cap, Route(map, true)))).Append('\n');
        }
        var sb3 = new System.Text.StringBuilder();
        for (int bars = 1; bars <= 12; bars++)
            for (int st = 1; st <= 20; st++)
            {
                var (p0, p1) = CabinetPlanTests.Crowded(bars, st, 900 + 25 * ((bars * 5 + st) % 9), bars * 100 + st);
                sb3.Append(CabinetPlanTests.Digest(p0)).Append(CabinetPlanTests.Digest(p1)).Append('\n');
            }
        string h1 = Sha(sb1.ToString()), h2 = Sha(sb2.ToString()), h3 = Sha(sb3.ToString());
        System.Console.WriteLine($"  rack pins: sections {h1}, lists {h2}, crowded {h3}");
        Check(h1 == PinSections, $"RULE rack route: 24 weapon-free fixtures, our section route: the plans before racks ({h1} vs {PinSections})");
        Check(h2 == PinLists, $"RULE rack route: 24 weapon-free fixtures, the lists route: the plans before racks ({h2} vs {PinLists})");
        Check(h3 == PinCrowded, $"RULE rack route: the 240-case crowded probe: the plans before racks ({h3} vs {PinCrowded})");

        // With weapons: every NON-weapon kind is drawn in the same unit type as by the route before racks; the weapons are on racks.
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d);
            var items = UnitTests.Mixed(top);
            items.Add(F("AtgeirBronze", "TwoHandedWeapon")); items.Add(F("BowFineWood", "Bow")); items.Add(F("ShieldWood", "Shield")); items.Add(F("Hammer", "Tool"));
            var idx = Index(items);
            foreach (var (rname, mp) in new[] { ("sections", (CabinetMap)null), ("lists", map) })
            {
                var pn = UnitPlanner.Plan(idx, runs, top, 1, top, Route(mp, true));
                var po = UnitPlanner.Plan(idx, runs, top, 1, top, OldRoute(mp));
                Dictionary<string, string> TypeByKey(UnitPlan p) => p.Bays.SelectMany(b => b.Cells.Select(c => (c.Key, b.Type))).GroupBy(x => x.Key).ToDictionary(g => g.Key, g => g.First().Type);
                var tn = TypeByKey(pn); var to = TypeByKey(po);
                var weaponKeys = new HashSet<string>(idx.Sections.Where(se => Array.IndexOf(RackSections, se.Section.Id) >= 0).SelectMany(se => se.Models).Select(m => m.Key));
                var moved = to.Keys.Where(k => !weaponKeys.Contains(k) && tn.TryGetValue(k, out var t1) && t1 != to[k]).ToList();
                Check(moved.Count == 0, $"RULE rack route {s} {rname}: no non-weapon kind changes its unit type ({moved.Count} moved{(moved.Count > 0 ? ", first " + moved[0] : "")})");
                var shownWeapons = weaponKeys.Where(tn.ContainsKey).ToList();
                // The planner's guard may decline the cabinets (crowded: they would hide more kinds); then the plan is the plain plan.
                bool declined = CabinetPlanTests.Digest(pn) == CabinetPlanTests.Digest(UnitPlanner.Plan(idx, runs, top, 1, top));
                Check(shownWeapons.Count > 0 && (declined || shownWeapons.All(k => tn[k] == Id)), $"RULE rack route {s} {rname}: every shown weapon is on a weapon rack, unless the guard chose the plain plan ({shownWeapons.Count(k => tn[k] == Id)} of {shownWeapons.Count}{(declined ? ", guard chose the plain plan" : "")})");
                Check(tn.TryGetValue("ShieldWood", out var sw) && sw == UnitTypes.Shelf && tn.TryGetValue("Hammer", out var hm) && hm == UnitTypes.Shelf, $"RULE rack route {s} {rname}: a shield and a tool stay on the shelf");
            }
        }
    }

    static bool Inside(CopyBox b, float sx, float sy, float sz)
    {
        const float e = 1e-4f;
        return b.Sx > 0 && b.Sy > 0 && b.Sz > 0
            && Math.Abs(b.Cx) + b.Sx / 2f <= sx / 2f + e && Math.Abs(b.Cy) + b.Sy / 2f <= sy / 2f + e && Math.Abs(b.Cz) + b.Sz / 2f <= sz / 2f + e;
    }

    static bool Overlap(float ax, float ay, float az, float asx, float asy, float asz, float bx, float by, float bz, float bsx, float bsy, float bsz)
    {
        const float e = 1e-4f;
        return Math.Abs(ax - bx) < (asx + bsx) / 2f - e && Math.Abs(ay - by) < (asy + bsy) / 2f - e && Math.Abs(az - bz) < (asz + bsz) / 2f - e;
    }

    // ---- Step 3: the arrangement. n copies hang one above another from the cell's floor, each the cell's full length along the run
    // and the middle half of its depth (clear of the back board and rails), 1/n of its height. In the building: every copy's box
    // inside its cell, under the level above, clear of every furniture part of its bay (back board, rails, posts), on every bay of
    // every size, both run directions. A long model (sword, spear, a model standing tall in its prefab) is scaled by the existing fit
    // (ShownOrient) to its box: there is no pitch rule.
    static void Arrangement(Action<bool, string> Check)
    {
        var cells = new[] { (0.45f, 0.4455f, 0.45f, true), (0.45f, 0.4455f, 0.45f, false), (0.45f, 0.4455f, 0.486f, true), (0.486f, 0.4455f, 0.45f, false) };
        bool counts = true, allIn = true, apart = true, full = true, mid = true, tiers = true; string why = null;
        foreach (var (sx, sy, sz, ax) in cells)
            for (int n = 1; n <= CabinetArrange.MaxCopies; n++)
            {
                var B = CabinetArrange.Boxes(Arr, n, sx, sy, sz, ax);
                if (B.Count != n) { counts = false; continue; }
                if (!B.All(b => Inside(b, sx, sy, sz))) allIn = false;
                for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++)
                    if (Overlap(B[i].Cx, B[i].Cy, B[i].Cz, B[i].Sx, B[i].Sy, B[i].Sz, B[j].Cx, B[j].Cy, B[j].Cz, B[j].Sx, B[j].Sy, B[j].Sz)) apart = false;
                float len = ax ? sx : sz, dep = ax ? sz : sx;
                foreach (var b in B)
                {
                    float bl = ax ? b.Sx : b.Sz, bd = ax ? b.Sz : b.Sx, ca = ax ? b.Cx : b.Cz, cd = ax ? b.Cz : b.Cx;
                    if (Math.Abs(bl - len) > 1e-4f || Math.Abs(ca) > 1e-4f) { full = false; why = $"n {n} len {bl} of {len}"; }
                    if (Math.Abs(bd - dep / 2f) > 1e-4f || Math.Abs(cd) > 1e-4f) { mid = false; why = $"n {n} depth {bd} of {dep} at {cd}"; }
                    if (Math.Abs(b.Sy - sy / n) > 1e-4f) { tiers = false; why = $"n {n} tier {b.Sy}"; }
                }
                var ys = B.Select(b => b.Cy).ToList();
                if (Math.Abs(ys[0] - b0(B[0], sy)) > 1e-4f || ys.Zip(ys.Skip(1), (a, c) => c > a).Any(x => !x)) { tiers = false; why = $"n {n} not from the floor up"; }
            }
        Check(counts, $"RULE rack arrange: n copies (1..8) -> n boxes");
        Check(allIn, "RULE rack arrange: every copy's box inside its cell, both run directions");
        Check(apart, "RULE rack arrange: no two copies share space");
        Check(full, "RULE rack arrange: each copy the cell's full length along the run, centred (a weapon lies along the rails)" + (full ? "" : " [" + why + "]"));
        Check(mid, "RULE rack arrange: each copy in the middle half of the cell's depth (clear of the back board and rails)" + (mid ? "" : " [" + why + "]"));
        Check(tiers, "RULE rack arrange: tiers of 1/n of the height, the first on the cell's floor, then upward" + (tiers ? "" : " [" + why + "]"));
        Check(CabinetArrange.Boxes(Arr, 99, 0.45f, 0.45f, 0.45f, true).Count == CabinetArrange.MaxCopies && CabinetArrange.Boxes(Arr, 0, 0.45f, 0.45f, 0.45f, true).Count == 1, "rack arrange: n clamped to 1..8");

        // In the building, as the presenter places it: cell = CellPlace (two cells a level) x 0.9, copies by Boxes, every copy clear of
        // the bay's furniture and under the level above.
        var t = UnitTypes.Get(Id);
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d);
            var infos = ShelfLayout.BayInfos(runs);
            var places = ShelfLayout.Places(runs);
            var st = Layout.StyleOf(s);
            bool clear = true, under = true, inside = true, fits = true; string wc = null, wu = null, wf = null;
            foreach (var bi in infos)
            {
                var run = runs[bi.RackIndex];
                int bay = bi.Bay - infos.First(x => x.RackIndex == bi.RackIndex).Bay;
                var parts = UnitTypes.BayParts(t, run, bay, st);
                for (int cell = 0; cell < UnitTypes.CellsPerBay(t, run.Levels); cell++)
                {
                    int lv = cell / Math.Max(1, t.CellsPerLevel);
                    var p = ShelfLayout.CellPlace(places, bi, t.CellsPerLevel, cell, t.CellFillH);
                    float bx = p.Sx * 0.9f, by = p.Sy * 0.9f, bz = p.Sz * 0.9f;
                    float ceiling = ShelfLayout.LevelY(run, lv) + ShelfLayout.SlotH;
                    foreach (int n in new[] { 1, 2, 4, 8 })
                    {
                        var qs = CabinetArrange.Boxes(Arr, n, bx, by, bz, CabinetArrange.RunAlongX(p.Yaw));
                        if (qs.Count != n) { inside = under = clear = fits = false; wc = wu = wf = $"{s}: {qs.Count} boxes for {n} copies"; }
                        foreach (var q in qs)
                        {
                            float cx = p.Cx + q.Cx, cy = p.Cy + q.Cy, cz = p.Cz + q.Cz;
                            if (Math.Abs(q.Cx) + q.Sx / 2f > bx / 2f + 1e-4f || Math.Abs(q.Cy) + q.Sy / 2f > by / 2f + 1e-4f || Math.Abs(q.Cz) + q.Sz / 2f > bz / 2f + 1e-4f) inside = false;
                            if (cy + q.Sy / 2f > ceiling + 1e-4f || cy - q.Sy / 2f < ShelfLayout.LevelY(run, lv) - 1e-4f) { under = false; wu = $"{s} bay {bi.Bay} cell {cell}"; }
                            foreach (var part in parts)
                                if (Overlap(cx, cy, cz, q.Sx, q.Sy, q.Sz, part.Cx, part.Cy, part.Cz, part.Sx, part.Sy, part.Sz)) { clear = false; wc = $"{s} bay {bi.Bay} cell {cell} n {n}: {part}"; }
                            // Long models by the existing fit: a sword lying (0.12 x 0.08 x 1.1 m), a spear standing tall in its prefab
                            // (0.1 x 2.2 x 0.1 m), a bow (0.9 x 0.1 x 0.25 m): the turned, scaled bounds stay in the copy's box.
                            foreach (var (mx, my, mz) in new[] { (0.12f, 0.08f, 1.1f), (0.1f, 2.2f, 0.1f), (0.9f, 0.1f, 0.25f) })
                            {
                                var pose = ShownOrient.Fit(mx, my, mz, q.Sx, q.Sy, q.Sz, p.Yaw, 1f);
                                if (pose.FootX * pose.Scale > q.Sx + 1e-4f || my * pose.Scale > q.Sy + 1e-4f || pose.FootZ * pose.Scale > q.Sz + 1e-4f) { fits = false; wf = $"{s} {mx}x{my}x{mz} n {n}"; }
                            }
                        }
                    }
                }
            }
            Check(inside, $"RULE rack {s}: n boxes for n copies, every copy inside its cell (n 1, 2, 4, 8; every bay)" + (inside ? "" : " [" + wc + "]"));
            Check(under, $"RULE rack {s}: every copy above its level's base and under the level above (nothing pokes through)" + (under ? "" : " [" + wu + "]"));
            Check(clear, $"RULE rack {s}: every copy clear of its bay's back board, rails and posts (nothing in the wall)" + (clear ? "" : " [" + wc + "]"));
            Check(fits, $"RULE rack {s}: a long model (sword, tall spear, bow) is scaled into its copy's box by the existing fit (no pitch rule)" + (fits ? "" : " [" + wf + "]"));
        }
    }

    static float b0(CopyBox first, float sy) => -sy / 2f + first.Sy / 2f;

    // ---- Step 1: the unit. A cabinet with the shelf's capacity (two cells a level, one stack a cell, Models per slot copies), its
    // copies hung (not standing on a board); furniture = 2 posts + per level a back board and two rails, vanilla names only.
    static void Unit(Action<bool, string> Check)
    {
        var t = UnitTypes.Get(Id);
        var shelf = UnitTypes.Get(UnitTypes.Shelf);
        Check(t.Id == Id && UnitTypes.IsCabinet(Id) && t.Arrange == Arr, $"RULE rack unit: '{Id}' is a cabinet unit type with the '{Arr}' arrangement (got {t.Id}, {t.Arrange})");
        Check(t.CellsPerLevel == shelf.CellsPerLevel && t.StacksPerCell == shelf.StacksPerCell && t.ModelsFull == shelf.ModelsFull && t.PreferOutside == shelf.PreferOutside,
            "RULE rack unit: the shelf's capacity (cells a level, stacks a cell, copies, inside first), so it never needs more bays than the shelf");
        Check(!t.Upright && t.CellFillH > 0f && t.CellFillH <= 0.9f + 1e-6f, "rack unit: copies hang (not upright on a board), cell at most 0.9 of the slot");
        Check(UnitTypes.All.Count(x => x.Id == Id) == 1, "rack unit: one entry in the catalogue");
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d);
            var infos = ShelfLayout.BayInfos(runs);
            var st = Layout.StyleOf(s);
            var inParts = new List<PartBox>(); var outParts = new List<PartBox>();
            bool exact = true, inBay = true, backBoards = true, posts = true, rails = true, railsFront = true; string wE = null, wB = null, wK = null, wP = null, wR = null, wF = null;
            foreach (var bi in infos)
            {
                var run = runs[bi.RackIndex];
                int bay = bi.Bay - infos.First(x => x.RackIndex == bi.RackIndex).Bay;
                var parts = UnitTypes.BayParts(t, run, bay, st);
                (bi.Outside ? outParts : inParts).AddRange(parts);
                if (parts.Count != 2 + 3 * run.Levels) { exact = false; wE = $"{parts.Count} != {2 + 3 * run.Levels}"; }
                float used = ShelfLayout.ColsPerBay * ShelfLayout.SlotW;
                float a0 = run.AlongZ ? run.Z1 - (bay + 1) * used : run.X0 + bay * used, a1 = a0 + used;
                float top0 = ShelfLayout.LevelY(run, run.Levels - 1) + ShelfLayout.SlotH;
                foreach (var q in parts)
                {
                    float c = run.AlongZ ? q.Cz : q.Cx, half = (run.AlongZ ? q.Sz : q.Sx) / 2f;
                    if (c - half < a0 - 1e-3f || c + half > a1 + 1e-3f || q.Cy + q.Sy / 2f > top0 + 1e-3f || q.Cy - q.Sy / 2f < run.BaseY - 1e-3f) { inBay = false; wB = q.ToString(); }
                }
                // One upright back board per level, the level's full slot height, against the wall side; no shelf board.
                var panels = parts.Where(q => q.Fit == Fit.Panel).ToList();
                if (panels.Count != run.Levels || panels.Any(q => Math.Abs(q.Sy - ShelfLayout.SlotH) > 1e-3f)) { backBoards = false; wK = $"panels {panels.Count}"; }
                // The rails (beams) sit on the wall side, against the back board: behind the copies, which hang in the middle half.
                float backC = run.AlongZ ? (run.FaceX > 0 ? run.X0 : run.X1) : (run.FaceZ > 0 ? run.Z0 : run.Z1);
                foreach (var q in parts.Where(q => q.Fit == Fit.Beam))
                {
                    float c = run.AlongZ ? q.Cx : q.Cz;
                    if (Math.Abs(c - backC) > ShelfLayout.BoardT + ShelfLayout.BeamT + 1e-3f) { rails = false; wR = $"rail at {Math.Abs(c - backC):F3} m from the back"; }
                    // wow-r1 step 1 (ticket T5): a rail stands IN FRONT of the back board, not inside it: its near face is at or past the
                    // board's front face (BoardT from the wall side), and no rail box overlaps a panel box of its level.
                    float railNear = Math.Abs(c - backC) - (run.AlongZ ? q.Sx : q.Sz) / 2f;
                    if (railNear < ShelfLayout.BoardT - 1e-3f) { railsFront = false; wF = $"rail's near face {railNear:F3} m from the wall side, inside the {ShelfLayout.BoardT} m board"; }
                    foreach (var pnl in panels)
                        if (Overlap(q.Cx, q.Cy, q.Cz, q.Sx, q.Sy, q.Sz, pnl.Cx, pnl.Cy, pnl.Cz, pnl.Sx, pnl.Sy, pnl.Sz)) { railsFront = false; wF = $"rail {q} overlaps back board {pnl}"; }
                }
                // The posts reach the top level's top (the top back board hangs on them).
                float postTop = parts.Where(q => q.Fit == Fit.Post).Select(q => q.Cy + q.Sy / 2f).DefaultIfEmpty(0f).Min();
                if (postTop < top0 - 1e-3f) { posts = false; wP = $"post top {postTop:F2} < {top0:F2}"; }
            }
            var errs = Layout.Check(inParts, w, h, d).Concat(ShelfLayout.CheckOutside(outParts, w, h, d)).Where(e => !e.StartsWith("duplicate") && !e.Contains("parts > budget")).ToList();
            Check(errs.Count == 0, $"RULE rack {s}: vanilla part names only, inside the footprint / lean-to" + (errs.Count > 0 ? " [" + errs[0] + "]" : ""));
            Check(exact, $"RULE rack {s}: 2 posts + 3 parts a level (back board, two rails)" + (exact ? "" : " [" + wE + "]"));
            Check(inBay, $"RULE rack {s}: every part within its own bay, from the run's base to the top slot's top" + (inBay ? "" : " [" + wB + "]"));
            Check(backBoards, $"RULE rack {s}: one upright back board per level, slot height, no shelf board" + (backBoards ? "" : " [" + wK + "]"));
            Check(posts, $"RULE rack {s}: the posts reach the top level's top" + (posts ? "" : " [" + wP + "]"));
            Check(rails, $"RULE rack {s}: the two rails sit against the back board on the wall side (behind the hung copies)" + (rails ? "" : " [" + wR + "]"));
            Check(railsFront, $"RULE rack {s}: the rails stand in front of the back board (never inside it; no rail overlaps a board)" + (railsFront ? "" : " [" + wF + "]"));
        }
    }
}
