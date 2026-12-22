// lag-r2 step 2: when may the re-read be skipped. The decision (ReloadTrack.Decide) as a truth table; the exact check
// (ReloadCheck.SameAsStored) on REAL ItemDrop.ItemData with every stored field flipped once, tied to the game's own record
// writer and reader (ItemData.Save / ItemData.Load from refs/assembly_valheim.dll); and 300 random mixed sequences
// against a model of a building, where an independent oracle (the list written back out in the game's format) must equal the
// stored bytes at every skip.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using StorageStructures;
using StorageStructures.Logic;

static class ReloadSkipTests
{
    internal const int Width = 10;
    const double T0 = 1000.0, T = 1010.0;   // a load at T0, the next look 10 s later
    internal static readonly string[] Names = { "Wood", "Stone", "SwordIron", "ArmorPaddedCuirass", "CarrotSeeds", "TrophyDeer" };
    internal static readonly int[] Max = { 50, 50, 1, 1, 100, 20 };
    static readonly int[] Variants = { 0, 0, 0, 4, 0, 0 };
    internal static readonly ItemDrop.ItemData.SharedData[] Shared = Names.Select((n, i) => new ItemDrop.ItemData.SharedData { m_name = "$item_" + n.ToLowerInvariant(), m_maxStackSize = Max[i], m_variants = Variants[i], m_maxQuality = 4 }).ToArray();

    // Which prefab an item object is (the tests cannot make a Unity GameObject; in the game this is m_dropPrefab).
    internal sealed class World
    {
        public readonly Dictionary<ItemDrop.ItemData, int> Kind = new Dictionary<ItemDrop.ItemData, int>();
        public readonly HashSet<int> Known = new HashSet<int>(Names.Select(ItemBytes.StableHash));
        public ItemDrop.ItemData.SharedData[] Now = Shared;   // the prefabs' shared data as the item table has it now
        public ItemDrop.ItemData.SharedData PrefabIs(ItemDrop.ItemData it, int hash) => Known.Contains(hash) && Kind.TryGetValue(it, out int k) && ItemBytes.StableHash(Names[k]) == hash ? Now[k] : null;
        public ItemDrop.ItemData New(int kind, int x, int y, int stack = 1)
        {
            var it = new ItemDrop.ItemData { m_shared = Shared[kind], m_stack = stack, m_gridPos = new Vector2i(x, y), m_worldLevel = 0, m_durability = 100f, m_crafterName = "" };
            Kind[it] = kind;
            return it;
        }
    }

    // Exactly ItemDrop.ItemData.Save (decomp/ItemDrop.cs:465-519), with the prefab hash supplied.
    static void WriteItem(BinaryWriter w, ItemDrop.ItemData it, int prefabHash)
    {
        int f = (it.m_pickedUp ? 1 : 0) | (it.m_equipped ? 2 : 0) | (it.m_quality != 1 ? 4 : 0) | (it.m_stack != 1 ? 8 : 0) | (it.m_variant != 0 ? 16 : 0)
            | (it.m_crafterID != 0 ? 32 : 0) | (prefabHash != 0 ? 64 : 0) | (it.m_customData.Count != 0 ? 128 : 0);
        w.Write((int)(it.m_durability * 100f)); w.Write((byte)it.m_gridPos.x); w.Write((byte)it.m_gridPos.y); w.Write((byte)it.m_worldLevel); w.Write((byte)f);
        if ((f & 4) != 0) w.Write((ushort)it.m_quality);
        if ((f & 8) != 0) w.Write((ushort)it.m_stack);
        if ((f & 16) != 0) w.Write(it.m_variant);
        if ((f & 32) != 0) { w.Write(it.m_crafterID); w.Write(it.m_crafterName); }
        if ((f & 64) != 0) w.Write(prefabHash);
        int n = it.m_customData.Count;
        if ((f & 128) != 0) { if (n < 128) w.Write((byte)n); else { w.Write((byte)((n >> 8) | 0x80)); w.Write((byte)n); } }
        foreach (var kv in it.m_customData) { w.Write(kv.Key); w.Write(kv.Value); }
        w.Write((byte)(it.m_cheated ? 1 : 0));
    }

    internal static byte[] Bytes(World wd, IList<ItemDrop.ItemData> items, int version = 110, bool noPrefab = false)
    {
        using (var ms = new MemoryStream())
        using (var w = new BinaryWriter(ms, Encoding.UTF8))
        {
            w.Write(version); w.Write((ushort)items.Count);
            foreach (var it in items) WriteItem(w, it, noPrefab ? 0 : ItemBytes.StableHash(Names[wd.Kind[it]]));
            return ms.ToArray();
        }
    }

    // What the game's reader leaves in the list for these bytes (ItemData.Load + Inventory.AddItem by hash + the placing AddItem):
    // unknown prefab, a cell outside the width or an occupied cell drops the record; the stack is clamped to the item's maximum.
    internal static List<ItemDrop.ItemData> GameLoad(World wd, byte[] bytes, Action touch)
    {
        var list = new List<ItemDrop.ItemData>();
        foreach (var r in ItemBytes.Parse(bytes).Items)
        {
            int kind = Array.FindIndex(Names, n => ItemBytes.StableHash(n) == r.PrefabHash);
            if (kind < 0 || !wd.Known.Contains(r.PrefabHash)) continue;
            if (r.X >= Width || list.Any(o => o.m_gridPos.x == r.X && o.m_gridPos.y == r.Y)) continue;
            var it = wd.New(kind, r.X, r.Y, Math.Min(r.Stack, wd.Now[kind].m_maxStackSize));
            it.m_durability = (float)r.DurabilityHundredths * 0.01f; it.m_worldLevel = r.WorldLevel; it.m_quality = r.Quality; it.m_variant = r.Variant;
            if (it.m_variant > 0 && it.m_variant >= wd.Now[kind].m_variants) it.m_variant = 0;
            it.m_crafterID = r.CrafterId; it.m_crafterName = r.CrafterName; it.m_pickedUp = r.PickedUp; it.m_equipped = r.Equipped; it.m_cheated = r.Cheated;
            foreach (var kv in r.Custom) it.m_customData[kv.Key] = kv.Value;
            list.Add(it); touch?.Invoke();
        }
        touch?.Invoke();
        return list;
    }

    internal static List<ItemDrop.ItemData> Box(World wd, int n)
    {
        var l = new List<ItemDrop.ItemData>();
        for (int i = 0; i < n; i++)
        {
            int kind = i % Names.Length;
            var it = wd.New(kind, i % Width, i / Width, 1 + (i * 7) % Max[kind]);
            if (kind == 2) { it.m_quality = 1 + i % 4; it.m_durability = 137.29f + i; it.m_crafterID = 1000 + i; it.m_crafterName = "Smith" + i; it.m_customData["pt.gear"] = "affix:" + i; it.m_customData["pt.roll"] = "héllo ✓"; }
            if (kind == 3) { it.m_variant = i % 4; it.m_pickedUp = true; it.m_worldLevel = 2; }
            l.Add(it);
        }
        return l;
    }

    // A throw inside the check counts as "equal" here, the worst answer, so a test that expects a difference fails loudly.
    static bool Same(World wd, IList<ItemDrop.ItemData> items, byte[] bytes, out string why)
    {
        try { return ReloadCheck.SameAsStored(items, bytes, Width, wd.PrefabIs, out why); }
        catch (Exception e) { why = "THREW " + e.GetType().Name; return true; }
    }
    static bool Same(World wd, IList<ItemDrop.ItemData> items, byte[] bytes) => Same(wd, items, bytes, out _);

    public static void Run(Action<bool, string> Check)
    {
        Table(Check);
        Exact(Check);
        Flow(Check);
        Random300(Check);
    }

    static void Table(Action<bool, string> Check)
    {
        byte[] a = { 110, 0, 0, 0, 1, 0, 9, 9 }, same = (byte[])a.Clone(), other = { 110, 0, 0, 0, 1, 0, 9, 8 };
        ReloadTrack Loaded(byte[] read) { var t = new ReloadTrack(); t.Begin(); t.Touch(); t.Touch(); t.End(read, T0); return t; }

        Check(Loaded(a).Decide(true, true, false, false, same, T) == ReloadVerdict.Check, "RULE skip table: same bytes, a previous load, untouched, not in use -> the exact check may run");
        Check(Loaded(a).Decide(true, true, false, false, other, T) == ReloadVerdict.Original, "RULE skip table: different bytes -> the game's load");
        Check(Loaded(a).Decide(true, true, false, false, a.Take(7).ToArray(), T) == ReloadVerdict.Original, "RULE skip table: shorter bytes -> the game's load");
        Check(new ReloadTrack().Decide(true, true, false, false, same, T) == ReloadVerdict.Original, "RULE skip table: no previous load (first load after Awake) -> the game's load");
        var touched = Loaded(a); touched.Touch();
        Check(touched.Touched && touched.Decide(true, true, false, false, same, T) == ReloadVerdict.Original, "RULE skip table: touched since the last load (same bytes) -> the game's load");
        Check(Loaded(a).Decide(true, true, true, false, same, T) == ReloadVerdict.Idle, "RULE skip table: in use here -> idle, as the game (nothing read, nothing skipped)");
        Check(Loaded(a).Decide(true, false, false, false, same, T) == ReloadVerdict.Idle, "RULE skip table: revision not moved -> idle, as the game");
        Check(Loaded(a).Decide(true, true, false, false, null, T) == ReloadVerdict.Original, "RULE skip table: null array -> the game's load (it keeps the list and returns true; not imitated)");
        Check(Loaded(a).Decide(true, true, false, false, new byte[0], T) == ReloadVerdict.Original && Loaded(new byte[0]).Decide(true, true, false, false, new byte[0], T) == ReloadVerdict.Original, "RULE skip table: empty array -> the game's load, even after an empty one");
        Check(Loaded(null).Decide(true, true, false, false, same, T) == ReloadVerdict.Original, "RULE skip table: the previous load read no array -> the game's load");
        Check(Loaded(a).Decide(true, true, false, true, same, T) == ReloadVerdict.Original, "RULE skip table: m_loading held (a batch in progress) -> the game's load");
        Check(Loaded(a).Decide(false, true, false, false, same, T) == ReloadVerdict.Original, "RULE skip table: setting off -> the game's load (today's path)");
        // Setting off: never Check, over the whole table.
        bool offEver = false;
        foreach (bool moved in new[] { false, true }) foreach (bool inUse in new[] { false, true }) foreach (bool loading in new[] { false, true })
            foreach (var now in new[] { null, new byte[0], same, other }) foreach (int prev in new[] { 0, 1, 2 }) foreach (bool touch in new[] { false, true })
            {
                var t = prev == 0 ? new ReloadTrack() : Loaded(prev == 1 ? a : null); if (touch) t.Touch();
                var off = t.Decide(false, moved, inUse, loading, now, T);
                if (off == ReloadVerdict.Check) offEver = true;
                var on = t.Decide(true, moved, inUse, loading, now, T);
                bool want = moved && !inUse && !loading && prev == 1 && !touch && ReferenceEquals(now, same);
                if ((on == ReloadVerdict.Check) != want) { Check(false, $"skip table full: moved {moved} inUse {inUse} loading {loading} prev {prev} touch {touch}"); return; }
                if ((on == ReloadVerdict.Idle) != (!moved || inUse) || (off == ReloadVerdict.Idle) != (!moved || inUse)) { Check(false, "skip table full: idle rule"); return; }
            }
        Check(!offEver, "RULE skip table: with the setting off NO input reaches the check (192 combinations)");
        Check(true, "RULE skip table: with the setting on, the check is reached in exactly one combination of the 192 (moved, free, not loading, previous load, untouched, same bytes)");

        // Age: a real load at least every MaxAge seconds while revisions keep arriving.
        var age = Loaded(a);
        Check(age.Decide(true, true, false, false, same, T0 + ReloadTrack.MaxAge - 0.01) == ReloadVerdict.Check && age.Decide(true, true, false, false, same, T0 + ReloadTrack.MaxAge) == ReloadVerdict.Original
            && age.Decide(true, true, false, false, same, T0 + 86400) == ReloadVerdict.Original, "RULE skip table: the last real load is 300 s old or more -> the game's load (what a skip keeps is never older than that)");
        Check(age.Decide(true, true, false, false, same, T0 - 1) == ReloadVerdict.Original && age.Decide(true, true, false, false, same, double.NaN) == ReloadVerdict.Original, "RULE skip table: a clock before the last load, or not a number -> the game's load");
        var age2 = Loaded(a); long am = age2.Mark; age2.Touch(); age2.Skipped(am);
        Check(age2.Decide(true, true, false, false, same, T0 + ReloadTrack.MaxAge) == ReloadVerdict.Original, "RULE skip table: a skip does not renew the age; only a real load does");

        // The setting switched off for a while: loads then run unwatched, but each one still raises the list's change calls,
        // which the track hears; so the first revision after switching on again is a real load.
        var off1 = Loaded(a); for (int i = 0; i < 3; i++) off1.Touch();
        Check(off1.Decide(true, true, false, false, same, T) == ReloadVerdict.Original, "RULE skip table: loads that ran while the setting was off left their change calls -> the next is the game's load");

        // A load that threw part-way: Begin without End.
        var th = Loaded(a); th.Begin();
        Check(th.Decide(true, true, false, false, same, T) == ReloadVerdict.Original, "RULE skip table: the last load threw part-way (never returned) -> the game's load");
        // After a skip: one touch (ours) settles; a subscriber that changed the list in answer leaves it touched.
        var sk = Loaded(a); long m = sk.Mark; sk.Touch(); sk.Skipped(m);
        Check(!sk.Touched && sk.Decide(true, true, false, false, same, T) == ReloadVerdict.Check, "RULE after a skip: our one change call is settled; the next identical revision may be checked again");
        var sk2 = Loaded(a); m = sk2.Mark; sk2.Touch(); sk2.Touch(); sk2.Skipped(m);
        Check(sk2.Touched && sk2.Decide(true, true, false, false, same, T) == ReloadVerdict.Original, "RULE after a skip: a subscriber changed the list in answer (a second change call) -> stays touched, next is the game's load");
        var sk3 = Loaded(a); m = sk3.Mark; sk3.Skipped(m);
        Check(sk3.Decide(true, true, false, false, same, T) == ReloadVerdict.Check && !sk3.Touched, "after a skip with no subscriber call at all: still settled as before");
        // The load's own change calls are not a touch; a touch after it is.
        var own = new ReloadTrack(); own.Begin(); for (int i = 0; i < 2401; i++) own.Touch(); own.End(a, T0);
        Check(!own.Touched, "RULE the load's own 2,401 change calls are not a touch");
        own.Touch(); own.Begin(); own.Touch(); own.End(same, T0);
        Check(!own.Touched && ReferenceEquals(own.Previous, same), "RULE a real load clears the touch and remembers the array it read");
    }

    // Our reader and writer against the GAME's own code (refs/assembly_valheim.dll): ItemDrop.ItemData.Save writes the record,
    // ItemDrop.ItemData.Load reads it. (Without Unity an item has no prefab object, so these records carry no prefab hash.)
    static void GameCode(Action<bool, string> Check)
    {
        var wd = new World();
        var box = Box(wd, 120);
        box[2].m_cheated = true; box[8].m_equipped = true; box[14].m_customData.Clear(); for (int i = 0; i < 130; i++) box[20].m_customData["k" + i] = "v" + i;
        var pkg = new ZPackage();
        pkg.Write(110); pkg.Write((ushort)box.Count);
        foreach (var it in box) it.Save(pkg);                                  // the game's writer
        byte[] game = pkg.GetArray();
        Check(game.SequenceEqual(Bytes(wd, box, noPrefab: true)), $"RULE game code: the tests' record writer gives byte for byte what the game's ItemData.Save gives (120 items, {game.Length:N0} B; flags, 130 custom entries, UTF-8)");
        var recs = ItemBytes.Parse(game).Items;
        var rd = new ZPackage(game); rd.ReadInt(); int n = rd.ReadUShort();
        string diff = null;
        for (int i = 0; i < n && diff == null; i++)
        {
            var it = new ItemDrop.ItemData { m_shared = box[i].m_shared };
            int hash = ItemDrop.ItemData.Load(rd, it, global::Version.Item.NewCheats);   // the game's reader
            wd.Kind[it] = wd.Kind[box[i]];
            var r = recs[i];
            if (hash != r.PrefabHash || it.m_gridPos.x != r.X || it.m_gridPos.y != r.Y || it.m_stack != r.Stack || it.m_quality != r.Quality || it.m_variant != r.Variant || it.m_worldLevel != r.WorldLevel
                || it.m_pickedUp != r.PickedUp || it.m_equipped != r.Equipped || it.m_cheated != r.Cheated || it.m_crafterID != r.CrafterId || it.m_crafterName != r.CrafterName
                || it.m_durability != (float)r.DurabilityHundredths * 0.01f || it.m_customData.Count != r.Custom.Count || !it.m_customData.Select(kv => kv.Key + "=" + kv.Value).SequenceEqual(r.Custom.Select(kv => kv.Key + "=" + kv.Value)))
                diff = "item " + i;
            // And through the check itself: the game-read item against its own record, re-written with its prefab hash.
            var single = new List<ItemDrop.ItemData> { it };
            if (diff == null && !Same(wd, single, Bytes(wd, single), out string why) && !(why ?? "").Contains("cell")) diff = "item " + i + " via the check: " + why;
        }
        Check(diff == null && n == 120, "RULE game code: every field the game's ItemData.Load reads from a record equals what our reader says, and the check calls the game-read item equal to its record (120 items) " + diff);
    }

    static void Exact(Action<bool, string> Check)
    {
        GameCode(Check);
        var wd = new World();
        var src = Box(wd, 60);
        byte[] bytes = Bytes(wd, src);
        var held = GameLoad(wd, bytes, null);
        bool eq0 = Same(wd, held, bytes, out string w0);
        Check(held.Count == 60 && eq0, "RULE exact: a list the game's reader made from the bytes equals them (60 stacks, gear with crafter and custom data) " + w0);
        bool eq1 = Same(wd, src, bytes, out string wd0);
        Check(!eq1 && wd0 != null && wd0.Contains("durability"), "RULE exact: the list the bytes were SAVED from differs where the save rounds (durability 137.29 -> 13729 -> 137.28999): not equal [" + wd0 + "]");
        Check(Same(wd, held, (byte[])bytes.Clone()), "exact: a second array with the same bytes compares the same");

        // Every stored field, flipped once on the held side: never equal. (index 2 = a sword with every optional field.)
        var flips = new (string name, Action<ItemDrop.ItemData> flip)[]
        {
            ("stack", it => it.m_stack += 1), ("quality", it => it.m_quality += 1), ("variant", it => it.m_variant += 1),
            ("durability", it => it.m_durability += 1f), ("cell x", it => it.m_gridPos = new Vector2i(it.m_gridPos.x + 1, it.m_gridPos.y)),
            ("cell y", it => it.m_gridPos = new Vector2i(it.m_gridPos.x, it.m_gridPos.y + 1)), ("world level", it => it.m_worldLevel += 1),
            ("picked up", it => it.m_pickedUp = !it.m_pickedUp), ("equipped", it => it.m_equipped = !it.m_equipped), ("cheated", it => it.m_cheated = !it.m_cheated),
            ("crafter id", it => it.m_crafterID += 1), ("crafter name", it => it.m_crafterName += "x"),
            ("custom value", it => it.m_customData["pt.gear"] = it.m_customData["pt.gear"] + "!"), ("custom key added", it => it.m_customData["new"] = "1"),
            ("custom key removed", it => it.m_customData.Remove("pt.roll")), ("custom data null", it => it.m_customData = null),
            ("custom key case", it => { var v = it.m_customData["pt.gear"]; it.m_customData.Remove("pt.gear"); it.m_customData["PT.gear"] = v; }),
            ("shared missing", it => it.m_shared = null),
        };
        int caught = 0; string missed = "";
        foreach (var (name, flip) in flips)
        {
            var h = GameLoad(wd, bytes, null);
            flip(h[2]);
            if (!Same(wd, h, bytes)) caught++; else missed += name + " ";
        }
        Check(caught == flips.Length, $"RULE exact: each stored field changed alone on one held item is a difference ({caught} of {flips.Length}) {missed}");
        // The same on the stored side: one record changed, held list untouched.
        int caughtB = 0;
        foreach (var (name, flip) in flips.Take(15))
        {
            var other = GameLoad(wd, bytes, null); flip(other[2]);
            if (!Same(wd, held, Bytes(wd, other))) caughtB++; else missed += "stored:" + name + " ";
        }
        Check(caughtB == 15, $"RULE exact: each stored field changed alone in the bytes is a difference ({caughtB} of 15) {missed}");
        // Last item, first item: positions at the ends are compared too.
        var e1 = GameLoad(wd, bytes, null); e1[59].m_stack += 1; var e2 = GameLoad(wd, bytes, null); e2[0].m_stack += 1;
        Check(!Same(wd, e1, bytes) && !Same(wd, e2, bytes), "RULE exact: the first and the last stack are compared");

        // Shape of the list.
        var sw = GameLoad(wd, bytes, null); var t = sw[5]; sw[5] = sw[6]; sw[6] = t;
        bool eqs = Same(wd, sw, bytes, out string wsw);
        Check(!eqs, "RULE exact: two held stacks in another order than stored: not equal (record order is list order) [" + wsw + "]");
        var fewer = GameLoad(wd, bytes, null); fewer.RemoveAt(59);
        var more = GameLoad(wd, bytes, null); more.Add(wd.New(0, 9, 30, 1));
        Check(!Same(wd, fewer, bytes) && !Same(wd, more, bytes) && !Same(wd, new List<ItemDrop.ItemData>(), bytes), "RULE exact: one stack fewer, one more, or none held: not equal");
        var hasNull = GameLoad(wd, bytes, null); hasNull[3] = null;
        Check(!Same(wd, hasNull, bytes), "exact: a null in the list: not equal");
        Check(!Same(wd, null, bytes) && !Same(wd, held, null) && !ReloadCheck.SameAsStored(held, bytes, Width, null, out _), "exact: nothing to compare is never equal");

        // Records the game's reader does not keep as they are: the held list can never equal them, so the game always loads.
        wd.Known.Remove(ItemBytes.StableHash("TrophyDeer"));
        var dropped = GameLoad(wd, bytes, null);
        Check(dropped.Count == 50 && !Same(wd, dropped, bytes) && !Same(wd, held, bytes), "RULE exact: a stored item whose prefab the game no longer has (it drops the record): never equal, with either list");
        wd.Known.Add(ItemBytes.StableHash("TrophyDeer"));
        Check(Same(wd, held, bytes), "exact: prefab known again: equal again");
        var big = GameLoad(wd, bytes, null); big[0].m_stack = 51;
        var bigBytes = Bytes(wd, big);
        var clamped = GameLoad(wd, bigBytes, null);
        Check(clamped[0].m_stack == 50 && !Same(wd, clamped, bigBytes) && !Same(wd, big, bigBytes), "RULE exact: a stored stack above the item's maximum (the game clamps it): never equal, even to a list holding the same number");
        var vr = GameLoad(wd, bytes, null); vr[3].m_variant = 4;
        var vrBytes = Bytes(wd, vr);
        Check(GameLoad(wd, vrBytes, null)[3].m_variant == 0 && !Same(wd, vr, vrBytes) && !Same(wd, GameLoad(wd, vrBytes, null), vrBytes), "RULE exact: a stored variant the item does not have (the game resets it): never equal");
        var wide = GameLoad(wd, bytes, null); wide[7].m_gridPos = new Vector2i(Width, 0);
        Check(!Same(wd, wide, Bytes(wd, wide)), "RULE exact: a stored cell outside the width (the game drops the record): never equal");
        var twice = GameLoad(wd, bytes, null); twice[8].m_gridPos = twice[7].m_gridPos;
        bool eqt = Same(wd, twice, Bytes(wd, twice), out string wtw);
        Check(!eqt && wtw != null && wtw.Contains("cell used twice"), "RULE exact: two stored records in one cell (the game merges or drops the second): never equal");
        Check(!Same(wd, held, Bytes(wd, held, noPrefab: true)), "RULE exact: a record with no prefab hash (the game drops it): never equal");
        bool anyPrefab = ReloadCheck.SameAsStored(held, Bytes(wd, held, noPrefab: true), Width, (it, hash) => it.m_shared, out string wnp);
        Check(!anyPrefab && wnp.Contains("no prefab stored"), "RULE exact: a record with no prefab hash is never equal even if the item table answered for hash 0");
        // The item's prefab object is no longer the game's for that hash (the item table was rebuilt): not equal.
        var moved = GameLoad(wd, bytes, null); wd.Kind[moved[4]] = 0;
        bool eqm = Same(wd, moved, bytes, out string wmv);
        Check(!eqm && wmv != null && wmv.Contains("prefab"), "RULE exact: a held item whose prefab is not the one the game gives for the stored hash: not equal");

        // Another mod lowered an item's maximum stack on the prefab since the load: the game would clamp now, so not equal.
        var lw = new World(); var lb = Bytes(lw, Box(lw, 12)); var lh = GameLoad(lw, lb, null);
        bool before = Same(lw, lh, lb);
        lw.Now = Shared.Select((sh, i) => new ItemDrop.ItemData.SharedData { m_name = sh.m_name, m_maxStackSize = i == 0 ? 5 : sh.m_maxStackSize, m_variants = sh.m_variants, m_maxQuality = 4 }).ToArray();
        Check(before && !Same(lw, lh, lb, out string wlw) && wlw.Contains("maximum"), "RULE exact: the item's maximum stack on the game's prefab NOW is what counts (lowered since the load: not equal, the game loads and clamps)");
        lw.Now = Shared.Select((sh, i) => new ItemDrop.ItemData.SharedData { m_name = sh.m_name, m_maxStackSize = sh.m_maxStackSize, m_variants = i == 3 ? 2 : sh.m_variants, m_maxQuality = 4 }).ToArray();
        Check(!Same(lw, lh, lb, out wlw) && wlw.Contains("variant"), "RULE exact: the item's variant count on the game's prefab NOW is what counts");

        lw.Now = Shared.Select((sh, i) => new ItemDrop.ItemData.SharedData { m_name = i == 1 ? "$item_renamed" : sh.m_name, m_maxStackSize = sh.m_maxStackSize, m_variants = sh.m_variants, m_maxQuality = 4 }).ToArray();
        Check(!Same(lw, lh, lb, out wlw) && wlw.Contains("name"), "RULE exact: the kind's name on the game's prefab changed since the load: not equal");
        lw.Now = Shared.Select((sh, i) => new ItemDrop.ItemData.SharedData { m_name = sh.m_name, m_maxStackSize = i == 0 ? 500 : sh.m_maxStackSize, m_variants = sh.m_variants, m_maxQuality = 4 }).ToArray();
        Check(!Same(lw, lh, lb, out wlw) && wlw.Contains("maximum"), "RULE exact: the kind's maximum stack RAISED on the prefab since the load: not equal (the held item still carries the old maximum)");
        lw.Now = Shared.Select((sh, i) => new ItemDrop.ItemData.SharedData { m_name = sh.m_name, m_maxStackSize = sh.m_maxStackSize, m_variants = sh.m_variants, m_maxQuality = 4, m_weight = i == 4 ? 9f : sh.m_weight }).ToArray();
        Check(!Same(lw, lh, lb, out wlw) && wlw.Contains("weight"), "RULE exact: the kind's weight changed on the prefab since the load: not equal");

        // Bytes that are not exactly the format this was read against.
        bool eqv = Same(wd, held, Bytes(wd, held, 109), out string wv);
        Check(!eqv && wv != null && wv.Contains("109"), "RULE exact: item format 109 (older) -> not equal, the game loads");
        Check(!Same(wd, held, Bytes(wd, held, 111)), "RULE exact: item format 111 (a later game) -> not equal, the game loads");
        Check(!Same(wd, held, bytes.Take(bytes.Length - 3).ToArray()) && !Same(wd, held, bytes.Concat(new byte[] { 0 }).ToArray()) && !Same(wd, held, new byte[] { 1, 2 }), "RULE exact: truncated bytes, trailing bytes, garbage -> not equal (no throw)");
        var none = new List<ItemDrop.ItemData>();
        Check(Same(wd, none, Bytes(wd, none)), "exact: an empty list equals a stored empty list (count 0); the decision rule refuses a zero-length array before this");

        // Durability over its whole stored range: what the reader computes is what is compared.
        bool durOk = true; var one = GameLoad(wd, bytes, null).Take(1).ToList();
        for (int d = 0; d <= 200000 && durOk; d += 7)
        {
            one[0].m_durability = d * 0.013f;
            var b = Bytes(wd, one);
            if (!Same(wd, GameLoad(wd, b, null), b)) durOk = false;
        }
        Check(durOk, "RULE exact: for 28,572 durability values a list the reader made always equals its bytes (no false difference that would defeat the skip)");

        // Scale: the live warehouse's size.
        var wl = new World(); var bb = Bytes(wl, Box(wl, 1163)); var bx = GameLoad(wl, bb, null);
        Check(!ReloadCheck.SameAsStored(bx, Bytes(wl, bx), Width, wl.PrefabIs, out _), "RULE exact: the bytes a list would be SAVED as are not the bytes it was read from when a durability rounds down on save (LIMITS.md 8): not equal, so an owner's unsaved list is never taken for the stored one");
        var st = System.Diagnostics.Stopwatch.StartNew(); bool all = true;
        for (int i = 0; i < 50; i++) all &= ReloadCheck.SameAsStored(bx, bb, Width, wl.PrefabIs, out _);
        st.Stop();
        Check(all, "exact: 1,163 stacks compare equal");
        System.Console.WriteLine($"  exact check of 1,163 stacks ({bb.Length:N0} B): {st.Elapsed.TotalMilliseconds / 50:F2} ms (build host, .NET 10; indicative only)");
    }

    // An independent statement of "the same items": every stored field of every item, in order, as text (durability by its bits).
    internal static string Canon(World wd, IList<ItemDrop.ItemData> items)
    {
        var sb = new StringBuilder();
        foreach (var it in items)
        {
            sb.Append(wd.Kind[it]).Append('|').Append(it.m_gridPos.x).Append(',').Append(it.m_gridPos.y).Append('|').Append(it.m_stack).Append('|').Append(it.m_quality).Append('|')
              .Append(it.m_variant).Append('|').Append(BitConverter.SingleToInt32Bits(it.m_durability)).Append('|').Append(it.m_worldLevel).Append('|').Append(it.m_pickedUp).Append(it.m_equipped).Append(it.m_cheated)
              .Append('|').Append(it.m_crafterID).Append('|').Append(it.m_crafterName).Append('|');
            foreach (var kv in it.m_customData) sb.Append(kv.Key).Append('=').Append(kv.Value).Append(';');
            sb.Append('\n');
        }
        return sb.ToString();
    }

    // One client beside one building, as the hook drives it. `stored` is the record's item array; a new revision with the same
    // items stores a NEW array with equal bytes (a received ZDO always does).
    sealed class Model : IReloadHost
    {
        public World W = new World();
        public byte[] Stored; public uint Rev = 1, Last = uint.MaxValue;
        public List<ItemDrop.ItemData> List = new List<ItemDrop.ItemData>();
        public ReloadTrack Track = new ReloadTrack();
        public ReloadMeter Meter = new ReloadMeter();
        public bool Used, Busy; public double Now = 0, LoadedAt = -1;
        // The test's own book-keeping, independent of the track.
        public byte[] LastLoadedBytes; public bool TouchedSince; public bool LastLoadThrew;
        public int Skips, Loads, Refused, ChangedCalls, RowCalls, SavesWhileLoading; public bool ThrowInChanged, ThrowInRows, LoadingSeenInChanged;

        // IReloadHost: the same interface src/Reload.cs puts over the game's Container.
        public uint Revision => Rev;
        public uint LastRevision { get => Last; set => Last = value; }
        public bool InUse => Used;
        public bool Loading { get => Busy; set => Busy = value; }
        public int Reads;
        public byte[] StoredItems() { Reads++; return Stored; }
        public IList<ItemDrop.ItemData> Held => List;
        int IReloadHost.Width => Width;
        public ItemDrop.ItemData.SharedData PrefabOf(ItemDrop.ItemData it, int hash) => W.PrefabIs(it, hash);
        public string NameOf(ItemDrop.ItemData it) => W.Kind.TryGetValue(it, out int k) ? Names[k] : "?";   // lag-r3: the prefab name, for the log
        public void RaiseChanged() { ChangedCalls++; LoadingSeenInChanged = Busy; Track.Touch(); if (ThrowInChanged) throw new InvalidOperationException("subscriber"); }
        public void UpdateRows() { RowCalls++; if (ThrowInRows) throw new InvalidOperationException("rows"); }
        readonly object key = new object(); public object ChangeKey => key;   // lag round 4: stands for the Inventory object (the list object is replaced by a load here)

        public void Touch() { Track.Touch(); TouchedSince = true; }

        // One call of Container.Load as patched. Returns null, or what went wrong.
        public string Tick(bool skipOn, bool logOn, bool throwPartWay)
        {
            uint lastBefore = Last; int changedBefore = ChangedCalls, rowsBefore = RowCalls; bool busyBefore = Busy;
            var step = ReloadFlow.Before(this, Track, Meter, logOn, skipOn, Now, () => 0.0, out byte[] bytes, out bool same, out Exception fault);
            if (fault != null) return "fault: " + fault.Message;
            if (step == ReloadStep.Idle)
                return Last != lastBefore || ChangedCalls != changedBefore || RowCalls != rowsBefore ? "an idle call changed something" : null;
            if (step == ReloadStep.Skipped)
            {
                // Everything asserted here is the brief's rule, from the test's own books.
                if (!skipOn) return "skipped with the setting off";
                if (Used) return "skipped while in use";
                if (busyBefore) return "skipped while m_loading was held";
                if (lastBefore == Rev) return "skipped although the revision had not moved";
                if (Stored == null || Stored.Length == 0) return "skipped on a null or empty array";
                if (LastLoadedBytes == null || LastLoadThrew) return "skipped with no completed previous load";
                if (!LastLoadedBytes.SequenceEqual(Stored)) return "skipped although the bytes differ from the last load's";
                if (TouchedSince) return "skipped although the list was touched since the last load";
                if (Now - LoadedAt >= ReloadTrack.MaxAge) return "skipped although the last real load is " + (Now - LoadedAt) + " s old";
                if (Canon(W, List) != Canon(W, GameLoad(W, Stored, null))) return "skipped although the held list is not what a real load would give";
                // And it did what the game does around the rebuild.
                if (Last != Rev) return "skip did not set m_lastRevision";
                if (ChangedCalls != changedBefore + 1 || !LoadingSeenInChanged) return "skip did not raise exactly one change call inside m_loading";
                if (Busy != busyBefore) return "skip left m_loading changed";
                if (RowCalls != rowsBefore + 1) return "skip did not call UpdateRows once";
                Skips++;
                return null;
            }
            if (ChangedCalls != changedBefore || RowCalls != rowsBefore || Last != lastBefore || Busy != busyBefore) return "a refused or plain load was not left exactly as found";
            // The game's own load (decomp/Container.cs:489-500).
            LastLoadedBytes = null; LastLoadThrew = false;
            Last = Rev;
            if (step == ReloadStep.LoadUntimed) { if (Stored != null) return "untimed load on a real array"; return null; }   // null: the game keeps the list
            if (throwPartWay)
            {
                var part = GameLoad(W, Stored, Track.Touch);
                List = part.Take(part.Count / 2).ToList(); LastLoadThrew = true; TouchedSince = true;
                return null;                                      // Harmony runs no postfix after a throw: After is not called
            }
            List = GameLoad(W, Stored, Track.Touch);
            ReloadFlow.After(Track, Meter, logOn, Now, 1.0, bytes, same, true, List.Count);
            LastLoadedBytes = Stored; TouchedSince = false; Loads++; LoadedAt = Now;
            return null;
        }
    }

    // The flow itself, case by case, on the model (the code the Harmony hook runs).
    static void Flow(Action<bool, string> Check)
    {
        Model Fresh(int n = 30) { var m = new Model(); m.Stored = Bytes(m.W, Box(m.W, n)); m.Now = 100; return m; }
        var a = Fresh();
        Check(a.Tick(true, true, false) == null && a.Loads == 1 && a.Skips == 0, "flow: the first load after Awake is the game's own");
        Check(a.Tick(true, true, false) == null && a.Loads == 1 && a.Skips == 0, "flow: no new revision -> idle, nothing touched");
        a.Stored = (byte[])a.Stored.Clone(); a.Rev++; a.Now += 1;
        var listBefore = a.List; var first = a.List[0];
        string r = a.Tick(true, true, false);
        Check(r == null && a.Skips == 1 && a.Loads == 1 && ReferenceEquals(a.List, listBefore) && ReferenceEquals(a.List[0], first), "RULE flow: a new revision with the same items (a new array, equal bytes) is skipped: the very same list and item objects stay " + r);
        Check(a.Last == a.Rev && a.ChangedCalls == 1 && a.RowCalls == 1 && !a.Busy && a.LoadingSeenInChanged, "RULE flow: a skip sets m_lastRevision, raises ONE change call inside m_loading, restores m_loading, calls UpdateRows once");
        for (int i = 0; i < 20; i++) { a.Stored = (byte[])a.Stored.Clone(); a.Rev++; a.Now += 1; r = r ?? a.Tick(true, true, false); }
        Check(r == null && a.Skips == 21 && a.Loads == 1, "RULE flow: 20 more door swings in 20 s: 20 more skips, no real load " + r);
        var cur = GameLoad(a.W, a.Stored, null); cur[4].m_stack += 1; a.Stored = Bytes(a.W, cur); a.Rev++; a.Now += 1;
        r = a.Tick(true, true, false);
        Check(r == null && a.Loads == 2 && a.Skips == 21 && a.List[4].m_stack == cur[4].m_stack, "RULE flow: one stack changed by another player: the game's load runs at once and the list shows it " + r);
        string line = a.Meter.Due(a.Now + 10, "warehouse 1:2");
        Check(line != null && line.StartsWith("warehouse 1:2: 2 reloads in ") && line.Contains("(0 brought the same items)") && line.Contains("; 21 identical skipped"), "RULE flow: the log line counts the 2 real loads and the 21 skipped [" + line + "]");

        // Setting off: same sequence, never a skip, and the log says they brought the same items.
        var b = Fresh(); b.Tick(false, true, false);
        for (int i = 0; i < 5; i++) { b.Stored = (byte[])b.Stored.Clone(); b.Rev++; b.Now += 1; r = b.Tick(false, true, false); }
        line = b.Meter.Due(b.Now + 10, "w");
        Check(b.Skips == 0 && b.Loads == 6 && b.ChangedCalls == 0 && b.RowCalls == 0 && line.Contains("6 reloads") && line.Contains("(5 brought the same items)") && line.Contains("; 0 identical skipped"),
            "RULE flow: Skip identical reloads off -> every revision is the game's load, nothing of ours is called; the log still says how many brought the same items [" + line + "]");
        // Log off: nothing is recorded.
        var c = Fresh(); c.Tick(true, false, false); c.Stored = (byte[])c.Stored.Clone(); c.Rev++; c.Now += 1; c.Tick(true, false, false);
        Check(c.Skips == 1 && !c.Meter.Open, "RULE flow: Log reloads off -> the meter records nothing (the skip still works)");

        // A subscriber or UpdateRows throws during a skip: put back, the game's load runs, the fault is reported.
        foreach (bool inRows in new[] { false, true })
        {
            var t = Fresh(); t.Tick(true, true, false); t.Stored = (byte[])t.Stored.Clone(); t.Rev++; t.Now += 1;
            t.ThrowInChanged = !inRows; t.ThrowInRows = inRows; uint last = t.Last;
            var step = ReloadFlow.Before(t, t.Track, t.Meter, true, true, t.Now, () => 0.0, out _, out _, out Exception fault);
            Check(step == ReloadStep.Load && fault != null && t.Last == last && !t.Busy && t.Track.Previous == null, "RULE flow: " + (inRows ? "UpdateRows" : "a change subscriber") + " threw during a skip -> m_lastRevision and m_loading put back, the game's load runs, the fault is handed up");
        }
        Check(!ReloadRules.SkipOn(true, true, true) && !ReloadRules.SkipOn(true, false, false) && !ReloadRules.SkipOn(false, true, false) && ReloadRules.SkipOn(true, true, false), "RULE flow: skipping needs the setting, the hook ready, and no failure of ours earlier in the session");

        // Another mod's prefix replaced the game's load (ran = false): nothing is remembered, nothing is logged as a load.
        var o = Fresh(); o.Tick(true, true, false); o.Stored = (byte[])o.Stored.Clone(); o.Rev++; o.Now += 1;
        var ost = ReloadFlow.Before(o, o.Track, new ReloadMeter(), true, false, o.Now, () => 0.0, out byte[] ob, out bool osame, out _);
        var om = new ReloadMeter(); ReloadFlow.After(o.Track, om, true, o.Now, 5, ob, osame, false, 30);
        Check(ost == ReloadStep.Load && o.Track.Previous == null && !om.Open, "RULE flow: a load the game's own code did not run (another mod replaced it, or it returned false) leaves no previous load and is not counted");
        // An idle call reads nothing from the record.
        var idle = Fresh(); idle.Tick(true, true, false); int reads = idle.Reads; idle.Tick(true, true, false); idle.Used = true; idle.Rev++; idle.Tick(true, true, false);
        Check(idle.Reads == reads, "RULE flow: an idle call (no new revision, or in use here) does not read the item bytes at all");

        // In use here, and a batch holding m_loading.
        var u = Fresh(); u.Tick(true, true, false); u.Stored = (byte[])u.Stored.Clone(); u.Rev++; u.Used = true;
        Check(u.Tick(true, true, false) == null && u.Skips == 0 && u.Loads == 1 && u.Last != u.Rev, "RULE flow: in use here -> idle like the game (m_lastRevision not moved, nothing read)");
        u.Used = false; u.Busy = true;
        Check(u.Tick(true, true, false) == null && u.Skips == 0 && u.Loads == 2, "RULE flow: m_loading held -> the game's load");
        // A refused exact check is logged with its reason and the load runs.
        var f = Fresh(); f.Tick(true, true, false); f.List[3].m_stack += 1; f.Stored = (byte[])f.Stored.Clone(); f.Rev++; f.Now += 1;
        r = f.Tick(true, true, false); line = f.Meter.Due(f.Now + 10, "w");
        Check(r == null && f.Skips == 0 && f.Loads == 2 && line.Contains("1 with the same bytes not skipped (stack 3: stack (ArmorPaddedCuirass: held maximum 1, the prefab's now 1; the held item's shared data is the prefab's object); 1 of 30 stacks refuse: 1 stack)"), "RULE flow: a list changed behind the inventory's back (no change call) fails the exact check: real load, reason in the log, lag-r3 with the item named and the count [" + line + "]");
    }

    static void Random300(Action<bool, string> Check)
    {
        int skips = 0, loads = 0, refused = 0, steps = 0; string bad = null;
        for (int seq = 0; seq < 300 && bad == null; seq++)
        {
            var rnd = new Random(5020 + seq);
            var m = new Model();
            m.Stored = Bytes(m.W, GameLoad(m.W, Bytes(m.W, Box(m.W, 5 + rnd.Next(60))), null));
            bool skipOn = seq % 10 != 9;                          // every tenth sequence runs with the setting off
            for (int step = 0; step < 80 && bad == null; step++, steps++)
            {
                int op = rnd.Next(20);
                var cur = GameLoad(m.W, m.Stored == null || m.Stored.Length == 0 ? Bytes(m.W, new List<ItemDrop.ItemData>()) : m.Stored, null);
                if (op < 6) { m.Stored = (byte[])m.Stored?.Clone(); m.Rev++; }                                  // door, in-use flag, health: same items, new array
                else if (op < 9 && cur.Count > 0) { var c = cur[rnd.Next(cur.Count)]; c.m_stack = 1 + (c.m_stack % Max[m.W.Kind[c]]); m.Stored = Bytes(m.W, cur); m.Rev++; }   // another player changed a stack
                else if (op == 9 && cur.Count > 1) { cur.RemoveAt(rnd.Next(cur.Count)); m.Stored = Bytes(m.W, cur); m.Rev++; }       // took a stack out
                else if (op == 10) { cur.Add(m.W.New(rnd.Next(Names.Length), rnd.Next(Width), 100 + step, 1)); m.Stored = Bytes(m.W, cur); m.Rev++; }   // put one in
                else if (op == 11 && cur.Count > 0) { var c = cur[rnd.Next(cur.Count)]; c.m_customData["pt.gear"] = "r" + rnd.Next(99); m.Stored = Bytes(m.W, cur); m.Rev++; }   // custom data only
                else if (op == 12 && m.List.Count > 0) { m.List[rnd.Next(m.List.Count)].m_stack += 1; m.Touch(); }       // a local change through the inventory (not saved)
                else if (op == 13 && m.List.Count > 0) { m.List[rnd.Next(m.List.Count)].m_stack += 1; }                  // a local change BEHIND the inventory (no change call)
                else if (op == 14 && m.List.Count > 0) { m.List.RemoveAt(rnd.Next(m.List.Count)); if (rnd.Next(2) == 0) m.Touch(); }
                else if (op == 15) { m.Used = !m.Used; }
                else if (op == 16) { m.Busy = !m.Busy; }
                else if (op == 17) { m.Touch(); }                                                                        // a change call that changed nothing
                else if (op == 18 && rnd.Next(4) == 0) { int h = ItemBytes.StableHash(Names[rnd.Next(Names.Length)]); if (!m.W.Known.Remove(h)) m.W.Known.Add(h); }   // an item kind unknown / known again
                else if (op == 19 && rnd.Next(6) == 0) { m.Stored = rnd.Next(2) == 0 ? null : new byte[0]; m.Rev++; }
                if (m.Stored != null && m.Stored.Length == 0 && rnd.Next(2) == 0) { m.Stored = Bytes(m.W, new List<ItemDrop.ItemData>()); m.Rev++; }
                if (m.Stored != null && m.Stored.Length == 0) continue;                                                  // the game throws on a zero-length array; not driven
                m.Now += rnd.Next(10) == 0 ? 60 + rnd.Next(200) : 1;                                                     // the game looks once a second; sometimes minutes pass
                bad = m.Tick(skipOn, seq % 2 == 0, rnd.Next(25) == 0);
                if (bad != null) bad = $"sequence {seq} step {step}: {bad}";
            }
            if (!skipOn && (m.Skips > 0 || m.ChangedCalls > 0 || m.RowCalls > 0)) bad = $"sequence {seq}: setting off but {m.Skips} skips, {m.ChangedCalls} change calls, {m.RowCalls} row calls of ours";
            skips += m.Skips; loads += m.Loads; refused += m.Meter.Refused;
        }
        Check(bad == null, "RULE 300 random mixed sequences (same-item revisions, real changes, local changes with and without a change call, in use, batches, loads that throw, unknown item kinds, null and empty arrays, minutes passing): a skip never fires when the bytes differ, the list was touched, there is no completed load, the last real load is 300 s old, or the held list is not what a real load gives" + (bad == null ? "" : " [" + bad + "]"));
        Check(skips > 1000 && loads > 1000, $"random sequences exercised both ways: {skips} skips, {loads} real loads, {steps} steps");
        System.Console.WriteLine($"  lag-r2 random: {skips} skips, {loads} real loads in {steps} steps (the model runs src/ReloadFlow.cs, the code the hook runs)");
    }
}
