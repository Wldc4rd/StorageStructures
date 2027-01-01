// Round 18: a served dish is one portion by every way a thing is drawn; the table cannot drift from the shelves; the late Ctrl-click; the delete box.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class R18Tests
{
    static string Read(string f) => System.IO.File.ReadAllText(R4Tests.Src(f));
    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    static readonly Dictionary<string, (float x, float y, float z)> Food = DishSizes.Served.Concat(DishSizes.Raw).Select(r => r.Split('|')).ToDictionary(p => p[0], p => (F(p[1]), F(p[2]), F(p[3])));
    static (float x, float y, float z)? SizeOf(string p) => Food.TryGetValue(p, out var v) ? v : GroundSizes.Of(p);
    static float Longest((float x, float y, float z) b) => Math.Max(b.x, Math.Max(b.y, b.z));

    public static void Run(Action<bool, string> Check)
    {
        Rule(Check);
        Paths(Check);
        DeleteBox(Check);
    }

    // SeneaL UI's "Delete the item?" box: our window steps aside for it, and a Ctrl-click, late or not, does nothing until it is answered.
    static void DeleteBox(Action<bool, string> Check)
    {
        Check(CompatRules.StepAside(false, true) && CompatRules.StepAside(true, false) && CompatRules.StepAside(true, true) && !CompatRules.StepAside(false, false), "RULE delete box: our window steps aside while the split box or the delete box is up, and is back when neither is");
        int ours = 0, bad = 0;
        for (int i = 0; i < 1 << 15; i++)
        {
            bool B(int n) => (i >> n & 1) != 0;
            var f = new CtrlFacts { Move = true, PlayerGrid = true, SlotHolds = B(0) || B(1), SlotOurs = B(1), DetachedHeld = B(2), WindowShowing = B(3), OpenRecent = B(4), OpenPending = B(5), DragShown = B(6), DragRemembered = B(7), HasItem = B(8), Owner = B(9), Equipped = B(10), Quest = B(11), InBag = B(12), Select = B(13), Refused = B(14) };
            var was = CompatRules.DecideCtrlClick(f); f.DeleteBox = true; var v = CompatRules.DecideCtrlClick(f);
            if (f.SlotOurs || !f.SlotHolds && (f.DetachedHeld || f.WindowShowing || f.OpenRecent)) { ours++; if (v.Act != CtrlAct.Nothing || v.Why != CtrlKeep.DeleteAsked) bad++; }
            else if (v.Act != was.Act || v.Why != was.Why) bad++;
        }
        Check(bad == 0 && ours > 1000, $"RULE delete box: while it is up a Ctrl-click with a building of ours about does nothing, whatever else holds; with none about it is the game's as before ({ours} cases, {bad} wrong)");
        Check(CompatRules.KeepMessage(CtrlKeep.DeleteAsked) == "Not stored: answer the delete box first." && CompatRules.KeepReason(CtrlKeep.DeleteAsked) == "the delete box is open", "RULE delete box: the player and the log are told why");
        string s = Read("Compat/SeneaL.cs"), w = Read("UI/WindowLogic.cs"); int a = s.IndexOf("public static bool DeleteBoxUp"), b = s.IndexOf("// The E press that really asks"); string body = a > 0 && b > a ? s.Substring(a, b - a) : "";
        Check(CompatRules.DeleteBoxPath == "SeneaLUI_Dialogs/trash" && body.Contains("if (!UiLoaded || !InventoryGui.instance) return false;") && body.Contains("return deleteBox && deleteBox.gameObject.activeInHierarchy;") && !body.Contains("SetActive") && s.Contains("DeleteBox = SeneaL.DeleteBoxUp,") && w.Contains("if (up && Typing) { search.DeactivateInputField(); amount.DeactivateInputField(); }"), "glue: the box is only looked at, asked by the window and by the click; a text box of ours lets go of the keyboard");
    }

    // Every food kind a size log holds, as the game would hand it over: eaten and made (tag "meal"), or a material not yet cooked.
    static List<ItemFacts> Kitchen()
    {
        var L = new List<ItemFacts>();
        foreach (var r in DishSizes.Served)
        {
            string p = r.Split('|')[0]; bool mat = p.EndsWith("_Mat") || p.EndsWith("_Material") || StoreUnits.Words(p).Any(w => w.StartsWith("Un") || w == "Uncooked");
            var f = new ItemFacts { Prefab = p, Token = "$" + p, Type = mat ? "Material" : "Consumable", Skill = "None", Ammo = "", Stack = 10, MaxStack = 10, Quality = 1 };
            if (!mat) f.Tags.Add("meal"); if (!mat && p.Contains("Cooked")) f.Tags.Add("meat"); L.Add(f);
        }
        foreach (var r in DishSizes.Raw)
        {
            string p = r.Split('|')[0]; bool meat = p.Contains("Meat") || p == "NeckTail"; var f = new ItemFacts { Prefab = p, Token = "$" + p, Type = meat || p.Contains("Flour") || p.Contains("Dough") ? "Material" : "Consumable", Skill = "None", Ammo = "", Stack = 10, MaxStack = 10, Quality = 1 };
            f.Tags.Add(meat ? "meat" : "produce"); L.Add(f);
        }
        return L;
    }
    static IEnumerable<(string name, List<ItemFacts> items)> Stocks() { yield return ("real stock", LiveStock.Items()); yield return ("Loose", R7Tests.Loose()); yield return ("Storehouse stock", R12Tests.StorehouseStock()); yield return ("kitchen", Kitchen()); }

    // The other mod's lists: none, and its defaults.
    static IEnumerable<(string name, CabinetMap map)> Lists() { yield return ("no lists", null); yield return ("Storehouse lists", R12Tests.Lists()); if (LiveLists() is CabinetMap m) yield return ("a server's lists", m); }
    // The file named by SSTRUCT_LISTS (a copy of the other mod's config), for a run by hand; none in the plain suite.
    static CabinetMap LiveLists()
    {
        string f = Environment.GetEnvironmentVariable("SSTRUCT_LISTS"); if (string.IsNullOrEmpty(f) || !System.IO.File.Exists(f)) return null; string sec = null; var L = new List<(string, string, string)>();
        foreach (var l in System.IO.File.ReadAllLines(f)) if (l.StartsWith("[")) sec = l.Trim('[', ']'); else if (l.StartsWith("Accepts = ")) L.Add((sec, "Accepts", l.Substring(10)));
        return CabinetMap.Build(StorehouseAccepts.Rows(L), CabinetFamilies.Preference);
    }

    static void Rule(Action<bool, string> Check)
    {
        string bad = null; int n = 0; var places = SizeCap.Rules.Select(r => r.Place).Concat(SizeCap.Exempt.Select(e => e[0])).Append(null).ToList();
        foreach (var f in Kitchen().Take(DishSizes.Served.Length)) foreach (var at in places)
        {
            var b = SizeOf(f.Prefab).Value; float s = Longest(b) * RealSize.Scale(f.Prefab, f.Type, at, b.x, b.y, b.z, f.Tags.Contains("meal")); n++;
            if (s > RealSize.DishLong + 1e-4f) bad ??= $"{f.Prefab} {s:F2} at {at}"; if (Math.Abs(s - Math.Min(Longest(b), RealSize.DishLong)) > 1e-4f) bad ??= $"{f.Prefab} {s:F2} at {at}, not its cap";
        }
        Check(RealSize.DishLong == 0.20f && bad == null && n > 5000, $"RULE dishes: every served dish of the size logs is 20 cm at most at every place a thing is drawn, and no smaller by this rule ({n} cases; {bad ?? "ok"})");
        Check(new[] { "SomeMod_BeefStew", "XY_FishSoup", "ApplePie", "CookedWhale", "TurnipBroth" }.All(p => RealSize.IsDish(p, "Consumable", false) && RealSize.IsDish(p, "Material", false)) && RealSize.IsDish("VC_Rommegrot", "Consumable", true) && !RealSize.IsDish("VC_Rommegrot", "Consumable", false), "RULE dishes: a whole word of the name, or the game's own word that it is eaten and made");
        Check(!new[] { "AtgeirGoldUncooked", "ShieldRoundGoldUncooked", "SpearGoldUncooked", "StaffOrbofAhriUncooked", "Magpie", "BoneMeal", "VC_BoneMeal", "FishingBait", "BreadDough", "TrophyCookedThing", "RawMeat", "Turnip", "Wood" }.Any(p => RealSize.IsDish(p, "Material", false)), "RULE dishes: no weapon blank, no word inside a word, no flour, bait, dough, trophy or raw food");
        Check(!RealSize.IsDish("SoupLadleSword", "OneHandedWeapon", false) && !RealSize.IsDish("SoupHat", "Helmet", true) && !RealSize.IsDish("MeadSoup", "Consumable", true) && !RealSize.IsDish(null, "Consumable", true), "RULE dishes: nothing worn or wielded, no drink");
        string gf = Read("Display/GameFacts.cs"), il = Read("Display/ItemLook.cs"), pr = Read("Display/ShelfPresenter.cs");
        Check(gf.Contains("return made.Contains(s.m_name ?? \"\") && !brew.Contains(s.m_name ?? \"\");") && il.Contains("l.Meal = GameFacts.IsMeal(shared);") && il.Contains("Life ? RealSize.Scale(Prefab, ItemType, place, B.size.x, B.size.y, B.size.z, Meal) : RealSize.DishScale(Prefab, ItemType, Meal,") && il.Contains("pose.Scale = Mathf.Min(pose.Scale, MostScale(place));") && pr.Contains("worn, ItemLook.Cap, look.Meal);"), "glue: shelf, tray, board, sample and table ask the one question, with the game's own word for a dish");
    }

    // The size a copy has in the place the presenter gives it: the arrangement's own box, cut and turned as ItemLook.PoseIn does it.
    static float Drawn((float x, float y, float z) b, float sx, float sy, float sz, float yaw, string place, bool hang, float own)
    {
        var c = SizeCap.Apply(sx, sy, sz, place, true); var p = hang ? ShownOrient.FitHung(b.x, b.y, b.z, c.x, c.y, c.z, yaw) : ShownOrient.AtPlace(b.x, b.y, b.z, sx, sy, sz, yaw, place, true);
        return Longest(b) * Math.Min(p.Scale, own);
    }
    // Every copy of one cell as ShelfPresenter.DrawBay arranges it; empty for what is drawn as rolls, cloth or bars of its own rule.
    static List<float> InCell(UnitType t, SlotPlace p, string prefab, int models, uint seed, (float x, float y, float z) b, float own, bool boxed)
    {
        var L = new List<float>(); string at = t.Id + " cell"; float fx = p.Sx * ShelfLayout.FillBox, fy = p.Sy * ShelfLayout.FillBox, fz = p.Sz * ShelfLayout.FillBox; int n = Math.Max(1, Math.Min(UnitTypes.MostCopies(t, prefab), models));
        void Each(List<CopyBox> boxes, bool hang) { foreach (var q in boxes) L.Add(Drawn(b, q.Sx, q.Sy, q.Sz, p.Yaw + q.Yaw, at, hang, own)); }
        if (FamilyShelf.IsFamily(t.Arrange)) { bool full = FamilyShelf.FullCell(t.Arrange); Each(FamilyShelf.Copies(t.Arrange, n, full ? p.Sx : fx, full ? p.Sy : fy, full ? p.Sz : fz, p.Yaw, seed), FamilyShelf.Hung(t.Arrange)); }
        else if (StoreUnits.IsArrange(t.Arrange))
        {
            if (StoreUnits.PileIn(t.Id, p.Sx, p.Sy, p.Sz, p.Yaw, seed, out var pr, n)) L.Add(Drawn(b, pr.Piece, pr.Piece, pr.Piece, 0f, at, false, own));
            else Each(StoreUnits.Copies(t.Id, prefab, n, p.Sx, p.Sy, p.Sz, p.Yaw, seed), StoreUnits.Hangs(t.Id, prefab));
        }
        else if (t.Arrange == null && boxed) { var q = SizeCap.SampleBox(fx, fy, fz); L.Add(Drawn(b, q.Sx, q.Sy, q.Sz, p.Yaw, SizeCap.SamplePlace, false, own)); }
        else if (t.Arrange == null) L.Add(Drawn(b, fx, fy, fz, p.Yaw, at, false, own));
        else if (t.Arrange != CabinetArrange.Scroll && t.Arrange != SectionArrange.Rolled && t.Arrange != SectionArrange.Stand && t.Arrange != WornUnits.AWorn && t.Id != CabinetFamilies.BarPile) Each(CabinetArrange.Boxes(t.Arrange, n, fx, fy, fz, CabinetArrange.RunAlongX(p.Yaw)), t.Hang);
        return L;
    }

    // EVERY WAY A KIND IS DRAWN, for every measured kind of the stocks, with and without the other mod's lists: in the units the packer gives it, waiting on a
    // plain shelf, as a crate's sample, hung in a bunch, and lying on the table. The table asks for the place the packer would give it; the largest and the
    // smallest are held together, so one way cannot drift from the others.
    const float Apart = 0.20f / SizeCap.SampleCap;   // a fixed figure: another dish size does not move it
    // Ways that are farther apart than that today, each with its ratio: the units draw small what stands in a jar, a tub, a crock or a row on a board, and full
    // length what lies in the crib. Written down so that none grows and no new one comes in unseen; not a statement that each looks right.
    // Round 20: a jar's or a crock's size is seeded by its place, and the places moved: up to 9 % more on eight lines; no size rule was changed.
    static readonly Dictionary<string, float> Known = new Dictionary<string, float>
    {
        ["dish sample over pantry"] = 1.83f, ["dish shelf over foodboard"] = 2.45f, ["dish shelf over pantry"] = 3.04f, ["dish table (pantry) over pantry"] = 2.14f,
        ["kind apothecary over sample"] = 2.35f, ["kind brewer over sample"] = 2.25f, ["kind bunker over sample"] = 2.02f, ["kind clothrack over sample"] = 2.93f,
        ["kind foodhooks over sample"] = 2.52f, ["kind hiderack over sample"] = 2.94f, ["kind idolcab over sample"] = 2.02f, ["kind larder over sample"] = 2.73f,
        ["kind orebin over sample"] = 2.94f, ["kind ossuary over sample"] = 2.02f, ["kind pallet over sample"] = 2.94f, ["kind sample over apothecary"] = 4.05f,
        ["kind sample over pantry"] = 2.46f, ["kind sample over tubshelf"] = 1.94f, ["kind shelf over apothecary"] = 7.62f, ["kind shelf over bombcrate"] = 1.90f,
        ["kind shelf over brewer"] = 1.75f, ["kind shelf over clothrack"] = 1.90f, ["kind shelf over cooper"] = 2.93f, ["kind shelf over ember"] = 2.34f,
        ["kind shelf over foodhooks"] = 2.15f, ["kind shelf over hoard"] = 2.81f, ["kind shelf over idolcab"] = 2.55f, ["kind shelf over pantry"] = 4.66f,
        ["kind shelf over sample"] = 2.35f, ["kind shelf over smithdrawers"] = 2.81f, ["kind shelf over table (bombcrate)"] = 1.90f, ["kind shelf over table (cooper)"] = 1.76f,
        ["kind shelf over table (ember)"] = 2.34f, ["kind shelf over table (foodhooks)"] = 2.00f, ["kind shelf over table (hoard)"] = 2.81f,
        ["kind shelf over table (pantry)"] = 2.01f, ["kind shelf over table (smithdrawers)"] = 2.81f, ["kind shelf over table (tubshelf)"] = 2.34f,
        ["kind shelf over tubshelf"] = 4.21f, ["kind table (apothecary) over apothecary"] = 6.16f, ["kind table (apothecary) over sample"] = 2.34f,
        ["kind table (barpile) over sample"] = 2.34f, ["kind table (brewer) over sample"] = 1.90f, ["kind table (bunker) over sample"] = 2.02f,
        ["kind table (clothrack) over clothrack"] = 1.90f, ["kind table (clothrack) over sample"] = 2.34f, ["dish table (foodboard) over foodboard"] = 1.72f, ["kind table (cooper) over cooper"] = 2.00f,
        ["kind table (dresser) over sample"] = 2.35f, ["kind table (foodhooks) over sample"] = 2.34f, ["kind table (hiderack) over sample"] = 2.34f,
        ["kind table (idolcab) over idolcab"] = 1.77f, ["kind table (idolcab) over sample"] = 1.90f, ["kind table (larder) over sample"] = 2.34f,
        ["kind table (orebin) over sample"] = 2.35f, ["kind table (ossuary) over sample"] = 2.02f, ["kind table (pallet) over sample"] = 2.34f,
        ["kind table (pantry) over pantry"] = 2.87f, ["kind table (shelf) over sample"] = 2.34f, ["kind table (timbercrib) over sample"] = 25.31f,
        ["kind table (timbercrib) over shelf"] = 10.90f, ["kind table (trophyboard) over sample"] = 2.35f, ["kind table (tubshelf) over tubshelf"] = 1.94f,
        ["kind timbercrib over sample"] = 7.52f, ["kind timbercrib over shelf"] = 3.25f,
    };
    static void Paths(Action<bool, string> Check)
    {
        var bad = new List<string>(); var apart = new SortedDictionary<string, (float by, string what)>(); int kinds = 0, walked = 0; var seenPlaces = new SortedSet<string>(); var food = new SortedDictionary<string, SortedDictionary<string, float>>(StringComparer.Ordinal); var foodWas = new Dictionary<string, SortedDictionary<string, float>>();
        foreach (var (stock, items) in Stocks()) foreach (var (lists, map) in Lists())
        {
            var idx = R13Tests.Index(items); var look = ShownRules.CabinetLookup(true, map, true, true, true, true, R11Tests.AllOn); Func<string, string> storeOf = map == null ? null : map.For;
            var worn = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, map, 1, out var g), idx, R13Tests.SizeOf, true); var plan = SectionPlanBuild.Guarded(g, worn, null, null, 1, UnitTests.Sizes[2].top, null);
            var got = new Dictionary<string, SortedDictionary<string, (float now, float was)>>();
            var types = idx.Sections.SelectMany(s => s.Models.Select(m => (m, s.Section.Id))).ToDictionary(x => x.m.Key, x => x); var meal = new HashSet<string>(items.Where(i => i.Tags.Contains("meal")).Select(i => i.Prefab));
            void Put(string key, string at, float now, float was) { if (!got.TryGetValue(key, out var d)) got[key] = d = new SortedDictionary<string, (float, float)>(); if (!d.TryGetValue(at, out var v) || now > v.now) d[at] = (now, was); seenPlaces.Add(at); walked++; }
            foreach (var u in plan.Units)
            {
                var t = UnitTypes.Get(SectionCatalogue.Get(u.SpecId).Draw); var run = u.UnitRun(plan.Grid); var one = new List<Rack> { run }; var places = ShelfLayout.Places(one); var infos = ShelfLayout.BayInfos(one); int per = run.Levels * t.CellsPerLevel;
                foreach (var c in u.Cells)
                {
                    if (!types.TryGetValue(c.Key, out var k) || SizeOf(k.m.Prefab) is not (float, float, float) b || WornUnits.ClassOf(k.m.Type, k.Id, k.m.Prefab) != WornClass.None || CombinedKinds.IsScroll(k.Id, k.m.Prefab)) continue;
                    int bi = Math.Min(infos.Count - 1, c.Cell / per); var p = ShelfLayout.CellPlaceIn(run, places, infos[bi], t, c.Cell % per); uint seed = ScrollRack.Seed(k.m.Prefab, PickTableBuild.UnitSeed(u, bi), c.Cell % per);
                    float now = RealSize.Scale(k.m.Prefab, k.m.Type, t.Id + " cell", b.x, b.y, b.z, meal.Contains(k.m.Prefab)), was = RealSize.IsDish(k.m.Prefab, k.m.Type, meal.Contains(k.m.Prefab)) ? 1f : now;
                    var a = InCell(t, p, k.m.Prefab, c.Models, seed, b, now, false); if (a.Count == 0) continue; Put(c.Key, t.Id, a.Max(), InCell(t, p, k.m.Prefab, c.Models, seed, b, was, false).Max());
                }
            }
            foreach (var x in types.Values)
            {
                var m = x.m; if (SizeOf(m.Prefab) is not (float, float, float) b || WornUnits.ClassOf(m.Type, x.Id, m.Prefab) != WornClass.None || CombinedKinds.IsScroll(x.Id, m.Prefab)) continue;
                kinds++; bool ml = meal.Contains(m.Prefab), dish = RealSize.IsDish(m.Prefab, m.Type, ml); string place = SectionPlanBuild.PlaceOf(m, x.Id, look, true, storeOf);
                float Own(string at) => RealSize.Scale(m.Prefab, m.Type, at, b.Item1, b.Item2, b.Item3, ml); float Was(string at) => dish ? 1f : Own(at);
                float w = RealSize.ShelfW, h = RealSize.ShelfH, d = RealSize.ShelfD;
                Put(m.Key, "shelf", Drawn(b, w, h, d, 0f, "shelf cell", false, Own("shelf cell")), Drawn(b, w, h, d, 0f, "shelf cell", false, Was("shelf cell")));   // waiting for the next sort, or no room elsewhere
                var q = SizeCap.SampleBox(w, h, d); Put(m.Key, "sample", Drawn(b, q.Sx, q.Sy, q.Sz, 0f, SizeCap.SamplePlace, false, Own(SizeCap.SamplePlace)), Drawn(b, q.Sx, q.Sy, q.Sz, 0f, SizeCap.SamplePlace, false, Was(SizeCap.SamplePlace)));
                float table = Longest(b) * RealSize.LooseScale(m.Prefab, m.Type, x.Id, place, b.Item1, b.Item2, b.Item3, 0f, true, ml), tableWas = dish ? Longest(b) * RealSize.LooseScale(m.Prefab, "Unknown", x.Id, place, b.Item1, b.Item2, b.Item3, 0f, true) : table;
                Put(m.Key, "table (" + place.Replace(" cell", "") + ")", table, tableWas);
                var all = got[m.Key]; float max = all.Values.Max(v => v.now), shelf = all["shelf"].now;
                // THE CRATE-SAMPLE RULE: the sample is SampleCap where the thing itself is DishLong; no two ways may lie farther apart than that (Apart).
                if (dish && max > RealSize.DishLong + 1e-4f) bad.Add($"{m.Prefab} {max * 100:F1} cm ({stock}, {lists})");
                if (place != "timbercrib cell" && table > shelf + 1e-3f) bad.Add($"{m.Prefab} table {table * 100:F1}, shelf {shelf * 100:F1} ({stock}, {lists})");
                // Every two ways of every kind.
                foreach (var p in all) foreach (var o in all) if (p.Value.now > o.Value.now + 1e-3f)
                {
                    string pair = $"{(dish ? "dish" : "kind")} {p.Key} over {o.Key}"; float by = p.Value.now / Math.Max(1e-4f, o.Value.now);
                    if (!apart.TryGetValue(pair, out var v) || by > v.by) apart[pair] = (by, $"{m.Prefab} {p.Value.now * 100:F1} / {o.Value.now * 100:F1}");
                }
                if (Food.ContainsKey(m.Prefab) || dish || x.Id == "meals" || x.Id == "meat" || x.Id == "pantry" || x.Id == "produce")
                {
                    if (!food.TryGetValue(m.Prefab, out var fd)) { food[m.Prefab] = fd = new SortedDictionary<string, float>(); foodWas[m.Prefab] = new SortedDictionary<string, float>(); }
                    foreach (var kv in all) { fd[kv.Key] = Math.Max(kv.Value.now, fd.TryGetValue(kv.Key, out var o) ? o : 0f); foodWas[m.Prefab][kv.Key] = Math.Max(kv.Value.was, foodWas[m.Prefab].TryGetValue(kv.Key, out var o2) ? o2 : 0f); }
                }
            }
        }
        foreach (var kv in food) { var b = SizeOf(kv.Key).Value; System.Console.WriteLine($"  DISH {(RealSize.IsDish(kv.Key, "Consumable", DishSizes.Served.Any(r => r.StartsWith(kv.Key + "|"))) ? "dish" : "food")} {kv.Key}, model {b.x * 100:F0} x {b.y * 100:F0} x {b.z * 100:F0}: {string.Join(", ", kv.Value.Select(v => $"{v.Key} {foodWas[kv.Key][v.Key] * 100:F1}>{v.Value * 100:F1}"))}"); }
        foreach (var (stock, items) in Stocks()) foreach (var se in R13Tests.Index(items).Sections.Where(s => new[] { "meals", "meat", "fish", "pantry", "produce" }.Contains(s.Section.Id))) foreach (var m in se.Models.Where(m => SizeOf(m.Prefab) == null)) System.Console.WriteLine($"  DISH size never measured ({stock}, {se.Section.Id}): {m.Prefab}{(RealSize.IsDish(m.Prefab, m.Type, false) ? ", a dish: 20 cm at most" : "")}");
        System.Console.WriteLine($"  PATHS {kinds} kinds, {walked} drawings, places: {string.Join(" ", seenPlaces)}");
        foreach (var x in apart.OrderByDescending(v => v.Value.by)) System.Console.WriteLine($"  PATHS apart {x.Value.by:F2} {x.Key}: {x.Value.what}");
        var drift = apart.Where(v => v.Value.by > (Known.TryGetValue(v.Key, out var most) ? most : Apart + 0.01f)).Select(v => $"{v.Key} {v.Value.by:F2}: {v.Value.what}").ToList();
        Check(drift.Count == 0, $"RULE no drift: two ways of drawing one kind are no farther apart than a crate's sample is from the thing ({Apart:F2} times), or than the list of known ones says ({drift.Count} over; {drift.FirstOrDefault() ?? "ok"})");
        foreach (var x in bad.Distinct().Take(40)) System.Console.WriteLine("  PATHS bad: " + x);
        Check(bad.Count == 0 && kinds > 600, $"RULE one size: by every way a kind is drawn a dish is 20 cm at most, and nothing lies on the table larger than on a shelf ({kinds} kinds; {bad.Count} wrong; {bad.FirstOrDefault() ?? "ok"})");
    }
}
