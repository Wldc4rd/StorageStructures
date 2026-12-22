// Lag round 4: one change notice per reload. The hold itself (Logic/ChangeHold.cs), the flow that begins and ends it
// (ReloadFlow.Before / Finally: the code the Harmony hook runs), a model of the game's Container.Load + Inventory.Load that asks
// ChangeHold.Raise exactly where the game's AddItem now asks it (decomp/Inventory.cs:76), the REAL Inventory.Changed from
// refs/assembly_valheim.dll for the total weight, and a pin on the game's IL the two inserted instructions rely on.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using StorageStructures;
using StorageStructures.Logic;

static class ReloadOnceTests
{
    const int W = ReloadSkipTests.Width;

    // One building as the game holds it. Changed() is the game's Inventory.Changed (weight over the whole list, then the
    // subscribers: the game's OnContainerChanged, our touch counter, our "a notice was raised" mark).
    sealed class Building : IReloadHost
    {
        public readonly ReloadSkipTests.World Wd = new ReloadSkipTests.World();
        public readonly object Key = new object();
        public byte[] Stored; public uint Rev = 1, Last = uint.MaxValue;
        public List<ItemDrop.ItemData> List = new List<ItemDrop.ItemData>();
        public readonly ReloadTrack Track = new ReloadTrack();
        public readonly ReloadMeter Meter = new ReloadMeter();
        public bool Used, Busy, Owner = true, PlayerExists = true;
        public double Now = 100;
        public int Notices, NoticesOutsideLoading, Saves, RowCalls, Loads, Skips;
        public long Weight; public int ListAtLastNotice = -1;
        public Action<int> AfterStack;   // a hook for the nested-load case

        public uint Revision => Rev;
        public uint LastRevision { get => Last; set => Last = value; }
        public bool InUse => Used;
        public bool Loading { get => Busy; set => Busy = value; }
        public byte[] StoredItems() => Stored;
        public IList<ItemDrop.ItemData> Held => List;
        public int Width => W;
        public ItemDrop.ItemData.SharedData PrefabOf(ItemDrop.ItemData it, int hash) => Wd.PrefabIs(it, hash);
        public string NameOf(ItemDrop.ItemData it) => "?";
        public void RaiseChanged() => Changed();
        public void UpdateRows() { RowCalls++; }
        public object ChangeKey => Key;

        public void Changed()
        {
            Weight = 0; foreach (var it in List) Weight += it.m_stack;        // UpdateTotalWeight: the whole list, every call
            Notices++; ListAtLastNotice = List.Count;
            if (!Busy) NoticesOutsideLoading++;
            if (!Busy && Owner) Saves++;                                       // Container.OnContainerChanged (:462-468)
            Track.Touch();
            ChangeHold.Notice(Key);
        }

        // One call of Container.Load as patched: our prefix, the game's body, our postfix, our finalizer.
        // throwAt = the stack index at which the game's load throws; replaced = another mod's prefix skipped the game's load.
        public ReloadStep Tick(bool skipOn, bool onceOn, int throwAt = -1, bool replaced = false)
        {
            var step = ReloadFlow.Before(this, Track, Meter, false, skipOn, onceOn, Now, () => 0.0, out byte[] bytes, out bool same, out Exception fault);
            try
            {
                if (fault != null) throw new InvalidOperationException("fault: " + fault.Message);
                if (step == ReloadStep.Skipped) { Skips++; return step; }
                if (step == ReloadStep.Idle || replaced) return step;
                Last = Rev;                                                    // :489
                if (Stored == null) return step;                               // :491-494
                Busy = true;                                                   // :496 (the game has no finally here: a throw leaves it true)
                List.Clear();                                                  // Inventory.cs:870
                int i = 0;
                foreach (var r in ItemBytes.Parse(Stored).Items)
                {
                    if (i == throwAt) throw new FormatException("part-way");
                    int kind = Array.FindIndex(ReloadSkipTests.Names, n => ItemBytes.StableHash(n) == r.PrefabHash);
                    if (kind < 0) { i++; continue; }
                    if (r.X >= W || List.Any(o => o.m_gridPos.x == r.X && o.m_gridPos.y == r.Y)) { i++; continue; }
                    var it = Wd.New(kind, r.X, r.Y, Math.Min(r.Stack, Wd.Now[kind].m_maxStackSize));
                    it.m_durability = (float)r.DurabilityHundredths * 0.01f; it.m_worldLevel = r.WorldLevel; it.m_quality = r.Quality; it.m_variant = r.Variant;
                    if (it.m_variant > 0 && it.m_variant >= Wd.Now[kind].m_variants) it.m_variant = 0;
                    it.m_crafterID = r.CrafterId; it.m_crafterName = r.CrafterName; it.m_pickedUp = r.PickedUp; it.m_equipped = r.Equipped; it.m_cheated = r.Cheated;
                    foreach (var kv in r.Custom) it.m_customData[kv.Key] = kv.Value;
                    List.Add(it);
                    if (ChangeHold.Raise(PlayerExists, Key)) Changed();        // Inventory.cs:76-79, as rewritten
                    AfterStack?.Invoke(i);
                    i++;
                }
                Changed();                                                     // Inventory.cs:888: never asked about, always raised
                Busy = false;                                                  // :498
                RowCalls++;                                                    // :499
                ReloadFlow.After(Track, Meter, false, Now, 1.0, bytes, same, true, List.Count);
                Loads++;
                return step;
            }
            finally { ReloadFlow.Finally(Key); }                               // the Harmony finalizer: runs however the load ended
        }

        public string Canon() => ReloadSkipTests.Canon(Wd, List);
        public string Reference() { var w = Wd; return ReloadSkipTests.Canon(w, ReloadSkipTests.GameLoad(w, Stored, null)); }
        public long Sum() { long n = 0; foreach (var it in ReloadSkipTests.GameLoad(Wd, Stored, null)) n += it.m_stack; return n; }
    }

    static Building Fresh(int n)
    {
        var b = new Building();
        b.Stored = ReloadSkipTests.Bytes(b.Wd, ReloadSkipTests.Box(b.Wd, n));
        return b;
    }

    public static void Run(Action<bool, string> Check)
    {
        ChangeHold.Drop();
        Rules(Check);
        Hold(Check);
        Flow(Check);
        NeverStuck(Check);
        Random300(Check);
        RealInventory(Check);
        GameIl(Check);
        Source(Check);
        Line(Check);
        ChangeHold.Drop();
    }

    static void Rules(Action<bool, string> Check)
    {
        bool only = true;
        foreach (bool s in new[] { false, true }) foreach (bool r in new[] { false, true }) foreach (bool f in new[] { false, true }) foreach (bool i in new[] { false, true })
            if (ReloadRules.Once(s, r, f, i) != (s && r && !f && i)) only = false;
        Check(only && ReloadRules.Once(true, true, false, true), "RULE once: the per-stack call is held back only with the setting on, the hook ready, no failure this session, and the two instructions in place (all 16 cases)");
        Check(!ReloadRules.Once(false, true, false, true), "RULE once: setting off -> never held (the game's own behaviour)");
        Check(!ReloadRules.Watch(false, false, false) && ReloadRules.Watch(false, false, true) && ReloadRules.Watch(true, false, false) && ReloadRules.Watch(false, true, false),
            "RULE once: all three settings off -> the hook does nothing; any one on -> it watches");
        Check(ChangeHold.Place(5, i => i == 3) == 3 && ChangeHold.Place(5, i => false) == -1 && ChangeHold.Place(5, i => i == 1 || i == 4) == -1 && ChangeHold.Place(5, null) == -1 && ChangeHold.Place(0, i => true) == -1,
            "RULE once place: the two instructions go after the ONE load of the game's flag; none or more than one -> nothing is inserted");
    }

    static void Hold(Action<bool, string> Check)
    {
        object a = new object(), b = new object(), c = new object();
        bool loading = true;
        ChangeHold.Drop();
        Check(!ChangeHold.Active && ChangeHold.Raise(true, a) && !ChangeHold.Raise(false, a) && ChangeHold.Raise(true, null) && !ChangeHold.Raise(false, null), "RULE hold: nothing held -> the game's own answer for every inventory (also a null one)");
        ChangeHold.Begin(a, () => loading);
        int before = ChangeHold.Withheld;
        Check(ChangeHold.Active && ChangeHold.Raise(true, b) && !ChangeHold.Raise(false, b) && ChangeHold.Raise(true, c) && ChangeHold.Raise(true, null) && ChangeHold.Withheld == before && ChangeHold.Active,
            "RULE hold: with one inventory held, every OTHER inventory gets the game's own answer and nothing is counted");
        Check(!ChangeHold.Raise(true, a) && !ChangeHold.Raise(true, a) && ChangeHold.Withheld == 2 && ChangeHold.Active, "RULE hold: the held inventory's per-stack call is not raised while its building is loading, and is counted");
        Check(!ChangeHold.Raise(false, a) && ChangeHold.Withheld == 2, "hold: no local player -> the game's own 'no', not counted as held back");
        ChangeHold.Notice(b); ChangeHold.End(c);
        Check(ChangeHold.Active, "RULE hold: a notice on, or the end of a load of, ANOTHER inventory leaves the hold alone");
        ChangeHold.Notice(a);
        Check(!ChangeHold.Active && ChangeHold.Raise(true, a), "RULE hold: the first change call actually raised for the held inventory ends the hold");
        ChangeHold.Begin(a, () => loading); ChangeHold.End(a);
        Check(!ChangeHold.Active && ChangeHold.Raise(true, a), "RULE hold: the end of its load ends the hold");
        ChangeHold.Begin(a, () => loading); loading = false;
        bool raised = ChangeHold.Raise(true, a);
        Check(raised && !ChangeHold.Active, "RULE hold: a hold met OUTSIDE m_loading is dropped and that call IS raised (a change that would save is never held back)");
        loading = true;
        ChangeHold.Begin(a, () => throw new InvalidOperationException("gone")); raised = ChangeHold.Raise(true, a);
        Check(raised && !ChangeHold.Active, "RULE hold: the loading test itself throws -> the call is raised and the hold dropped");
        ChangeHold.Begin(null, () => true); bool n1 = ChangeHold.Active; ChangeHold.Begin(a, null);
        Check(!n1 && !ChangeHold.Active, "hold: no inventory or no loading test -> nothing is held");
        ChangeHold.Begin(a, () => true); ChangeHold.Raise(true, a); ChangeHold.Begin(b, () => true);
        Check(ChangeHold.Raise(true, a) && !ChangeHold.Raise(true, b) && ChangeHold.Withheld == 1, "RULE hold nested: a second begin replaces the first (the inner is held, the outer gets the game's own calls) and the count starts again");
        ChangeHold.End(a);
        Check(ChangeHold.Active, "RULE hold nested: the outer load's end does not clear the inner hold");
        ChangeHold.End(b);
        Check(!ChangeHold.Active, "hold nested: the inner load's end clears it");
        ChangeHold.Begin(a, () => true); ChangeHold.Drop();
        Check(!ChangeHold.Active && ChangeHold.Raise(true, a), "RULE hold: Drop clears whatever is held");
    }

    static void Flow(Action<bool, string> Check)
    {
        var a = Fresh(40);
        var step = a.Tick(false, true);
        Check(step == ReloadStep.Load && a.Loads == 1 && a.Notices == 1 && ChangeHold.Withheld == 40, "RULE once flow: 40 stacks, a local player, setting on -> ONE change call for the load, 40 per-stack calls held back (was 41) [" + a.Notices + "/" + ChangeHold.Withheld + "]");
        Check(a.Canon() == a.Reference() && a.List.Count == 40, "RULE once flow: the list is exactly what the game's load leaves (same items, order, stacks, cells)");
        Check(a.Weight == a.Sum() && a.ListAtLastNotice == a.List.Count, "RULE once flow: the one call let through ran over the FINISHED list: the total weight is the whole list's");
        Check(a.NoticesOutsideLoading == 0 && a.Saves == 0 && !a.Busy, "RULE once flow: the one call ran inside m_loading: nothing was saved; m_loading is false again after");
        Check(!ChangeHold.Active, "RULE once flow: nothing is held after the load");
        a.Changed();
        Check(a.Saves == 1 && a.Notices == 2, "RULE once flow: a real change after the load raises its call and saves as always");

        var off = Fresh(40); off.Tick(false, false);
        Check(off.Notices == 41 && off.Canon() == a.Reference() && off.Weight == a.Sum() && off.Saves == 0, "RULE once flow: setting off -> the game's own 41 change calls, the same list and weight");

        var np = Fresh(40); np.PlayerExists = false; np.Tick(false, true);
        Check(np.Notices == 1 && ChangeHold.Withheld == 0 && np.Canon() == np.Reference(), "once flow: no local player -> the game raises one call by itself; nothing is counted as held back");

        // The hold begins only when the game's load will run on a non-empty array.
        var idle = Fresh(5); idle.Tick(false, true);
        var s2 = ReloadFlow.Before(idle, idle.Track, idle.Meter, false, false, true, idle.Now, () => 0.0, out _, out _, out _);
        bool idleHeld = ChangeHold.Active; ReloadFlow.Finally(idle.Key);
        idle.Rev++; idle.Used = true;
        var s3 = ReloadFlow.Before(idle, idle.Track, idle.Meter, false, false, true, idle.Now, () => 0.0, out _, out _, out _);
        bool usedHeld = ChangeHold.Active; ReloadFlow.Finally(idle.Key);
        idle.Used = false; idle.Stored = null;
        var s4 = ReloadFlow.Before(idle, idle.Track, idle.Meter, false, false, true, idle.Now, () => 0.0, out _, out _, out _);
        bool nullHeld = ChangeHold.Active; ReloadFlow.Finally(idle.Key);
        idle.Stored = new byte[0];
        var s5 = ReloadFlow.Before(idle, idle.Track, idle.Meter, false, false, true, idle.Now, () => 0.0, out _, out _, out _);
        bool emptyHeld = ChangeHold.Active; ReloadFlow.Finally(idle.Key);
        Check(s2 == ReloadStep.Idle && !idleHeld && s3 == ReloadStep.Idle && !usedHeld && s4 == ReloadStep.LoadUntimed && !nullHeld && s5 == ReloadStep.LoadUntimed && !emptyHeld,
            "RULE once flow: no hold on an idle call, while in use here, or on a null or empty array");
        var on = Fresh(5);
        var s6 = ReloadFlow.Before(on, on.Track, on.Meter, false, false, false, on.Now, () => 0.0, out _, out _, out _);
        bool offHeld = ChangeHold.Active;
        var s7 = ReloadFlow.Before(on, on.Track, on.Meter, false, false, true, on.Now, () => 0.0, out _, out _, out _);
        bool onHeld = ChangeHold.Active;
        ReloadFlow.Finally(new object()); bool stillHeld = ChangeHold.Active;
        ReloadFlow.Finally(on.Key);
        Check(s6 == ReloadStep.Load && !offHeld && s7 == ReloadStep.Load && onHeld && stillHeld && !ChangeHold.Active,
            "RULE once flow: setting off -> Before holds nothing; on -> it holds this building's inventory until Finally for THAT inventory (another's Finally leaves it)");

        // With the skip: a skipped reload holds nothing and raises its one call as before.
        var sk = Fresh(20); sk.Tick(true, true);
        sk.Stored = (byte[])sk.Stored.Clone(); sk.Rev++; sk.Now += 1;
        int n0 = sk.Notices;
        var s8 = sk.Tick(true, true);
        Check(s8 == ReloadStep.Skipped && sk.Notices == n0 + 1 && sk.Loads == 1 && !ChangeHold.Active && sk.Saves == 0, "RULE once flow: a skipped identical reload is unchanged by this round (one call, no hold, no save)");

        // A skip of ours that failed in this very call: the game's load runs with the game's own calls.
        var ft = Fresh(10); ft.Tick(true, true);
        ft.Stored = (byte[])ft.Stored.Clone(); ft.Rev++; ft.Now += 1;
        var thrower = new Thrower(ft);
        var s9 = ReloadFlow.Before(thrower, ft.Track, ft.Meter, false, true, true, ft.Now, () => 0.0, out _, out _, out Exception fault);
        Check(s9 == ReloadStep.Load && fault != null && !ChangeHold.Active, "RULE once flow: a skip of ours failed in this call -> the game's load runs and nothing is held");
        ReloadFlow.Finally(ft.Key);
    }

    // A building whose UpdateRows throws (a skip then fails after its change call).
    sealed class Thrower : IReloadHost
    {
        readonly Building b; public Thrower(Building b) { this.b = b; }
        public uint Revision => b.Revision;
        public uint LastRevision { get => b.LastRevision; set => b.LastRevision = value; }
        public bool InUse => b.InUse;
        public bool Loading { get => b.Loading; set => b.Loading = value; }
        public byte[] StoredItems() => b.StoredItems();
        public IList<ItemDrop.ItemData> Held => b.Held;
        public int Width => b.Width;
        public ItemDrop.ItemData.SharedData PrefabOf(ItemDrop.ItemData it, int hash) => b.PrefabOf(it, hash);
        public string NameOf(ItemDrop.ItemData it) => "?";
        public void RaiseChanged() => b.RaiseChanged();
        public void UpdateRows() => throw new InvalidOperationException("rows");
        public object ChangeKey => b.ChangeKey;
    }

    static void NeverStuck(Action<bool, string> Check)
    {
        // The game's load throws part-way.
        var t = Fresh(30); bool threw = false;
        try { t.Tick(false, true, throwAt: 12); } catch (FormatException) { threw = true; }
        Check(threw && !ChangeHold.Active && t.Notices == 0 && t.List.Count == 12, "RULE once stuck: the game's load threw at stack 12 -> the exception goes on as it was and NOTHING stays held");
        var other = new object();
        Check(ChangeHold.Raise(true, t.Key) && ChangeHold.Raise(true, other), "RULE once stuck: after that throw every inventory, this one included, gets the game's own per-stack call again");
        t.Busy = false; t.Rev++;
        t.Tick(false, true);
        Check(t.Notices == 1 && t.Canon() == t.Reference() && t.Weight == t.Sum() && !ChangeHold.Active, "once stuck: the next load of that building is held and whole again");

        // Another mod's prefix replaced the game's load: our prefix began a hold, the finalizer ends it.
        var r = Fresh(10);
        r.Tick(false, true, replaced: true);
        Check(!ChangeHold.Active && r.Notices == 0, "RULE once stuck: another mod replaced the game's load -> the hold is ended by the finalizer");

        // A nested load: building B loads in the middle of A's load.
        var a = Fresh(20); var b = Fresh(15);
        a.AfterStack = i => { if (i == 3) b.Tick(false, true); };
        a.Tick(false, true);
        Check(b.Notices == 1 && b.Canon() == b.Reference() && b.Weight == b.Sum() && b.Saves == 0, "RULE once nested: the inner load is held: one call, the right list and weight");
        Check(a.Notices == 20 - 4 + 1 && a.Canon() == a.Reference() && a.Weight == a.Sum() && a.Saves == 0 && a.NoticesOutsideLoading == 0, "RULE once nested: the outer load finishes with the game's own per-stack calls (slower, never wrong): 4 held, 16 raised, 1 last [" + a.Notices + "]");
        Check(!ChangeHold.Active, "RULE once nested: nothing is held after both");

        // A hold that outlived its load by a path nobody thought of: the first per-stack test outside m_loading drops it.
        var z = Fresh(8);
        ReloadFlow.Before(z, z.Track, z.Meter, false, false, true, z.Now, () => 0.0, out _, out _, out _);
        bool held = ChangeHold.Active;
        bool raised = ChangeHold.Raise(true, z.Key);     // an add by a player's move: m_loading is false
        Check(held && raised && !ChangeHold.Active, "RULE once stuck: a forgotten hold cannot swallow a real change: outside m_loading the call is raised and the hold dropped");
    }

    static void Random300(Action<bool, string> Check)
    {
        int bad = 0, loadsHeld = 0, callsHeld = 0, callsPlain = 0; string first = null;
        for (int seed = 0; seed < 300 && bad == 0; seed++)
        {
            var rnd = new Random(7000 + seed);
            var on = Fresh(1); var off = Fresh(1);
            for (int stepNo = 0; stepNo < 40 && bad == 0; stepNo++)
            {
                int op = rnd.Next(10), n = rnd.Next(0, 60), bump = rnd.Next(1, 9), at = rnd.Next(0, 60);
                bool skip = rnd.Next(2) == 0;
                foreach (var m in new[] { on, off })
                {
                    m.Now += 1;
                    if (op <= 3) { var box = ReloadSkipTests.Box(m.Wd, n); if (box.Count > 0) box[at % box.Count].m_stack = 1 + (box[at % box.Count].m_stack + bump) % ReloadSkipTests.Max[at % box.Count % ReloadSkipTests.Names.Length]; m.Stored = ReloadSkipTests.Bytes(m.Wd, box); m.Rev++; }
                    else if (op <= 6) { m.Stored = m.Stored == null ? null : (byte[])m.Stored.Clone(); m.Rev++; }
                    else if (op == 7) m.Used = !m.Used;
                    else if (op == 8) m.PlayerExists = !m.PlayerExists;
                    else { m.Busy = false; }
                }
                int throwAt = op == 3 && n > 4 ? at % n : -1;
                int n0 = on.Notices, p0 = off.Notices, l0 = on.Loads;
                string e1 = null, e2 = null;
                try { on.Tick(skip, true, throwAt); } catch (FormatException e) { e1 = e.Message; }
                try { off.Tick(skip, false, throwAt); } catch (FormatException e) { e2 = e.Message; }
                string why = null;
                if (ChangeHold.Active) why = "a hold was left";
                else if (e1 != e2) why = "one threw and the other did not";
                else if (on.Canon() != off.Canon()) why = "the lists differ";
                else if (on.Saves != 0 || off.Saves != 0) why = "something saved";
                else if (on.NoticesOutsideLoading != 0) why = "a change call ran outside m_loading";
                else if (on.Loads != off.Loads || on.Skips != off.Skips || on.Last != off.Last || on.RowCalls != off.RowCalls) why = "the two took different paths";
                else if (on.Loads > l0 && on.Weight != on.List.Sum(i => (long)i.m_stack)) why = "the weight is not the list's";
                else if (on.Loads > l0 && on.Weight != off.Weight) why = "the weights differ";
                else if (on.Loads > l0 && on.Notices != n0 + 1) why = "a held load raised " + (on.Notices - n0) + " calls";
                else if (on.Loads > l0 && off.PlayerExists && off.Notices != p0 + off.List.Count + 1) why = "the plain load raised " + (off.Notices - p0) + " calls for " + off.List.Count;
                if (on.Loads > l0) { loadsHeld++; callsHeld += on.Notices - n0; callsPlain += off.Notices - p0; }
                if (why != null) { bad++; first = "seed " + seed + " step " + stepNo + " op " + op + ": " + why; }
                if (e1 != null) { on.Busy = false; off.Busy = false; on.Rev++; off.Rev++; }
            }
        }
        Check(bad == 0 && loadsHeld > 1000, "RULE once random: 300 random sequences (content changes, same-bytes revisions, in use, player or none, throws part-way, skip on and off), setting on beside setting off: same lists, same weights, same path, never a save, never a hold left; " + loadsHeld + " loads raised " + callsHeld + " calls held and " + callsPlain + " plain" + (first != null ? " [" + first + "]" : ""));
        Check(callsHeld == loadsHeld && callsPlain > callsHeld * 5, "RULE once random: every held load raised exactly ONE call; the same loads unheld raised " + callsPlain);
    }

    // The REAL Inventory from refs/assembly_valheim.dll: stacks in the list with no change call yet (what a held load looks like
    // just before the game's last call), then the game's own Changed(): the weight is the whole list's and the subscribers hear once.
    static void RealInventory(Action<bool, string> Check)
    {
        const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var inv = new Inventory("x", null, 8, 40);
        int calls = 0; inv.m_onChanged += () => calls++;
        var list = (List<ItemDrop.ItemData>)typeof(Inventory).GetField("m_inventory", all).GetValue(inv);
        var changed = typeof(Inventory).GetMethod("Changed", all, null, new[] { typeof(bool), typeof(bool) }, null);
        var wood = new ItemDrop.ItemData.SharedData { m_name = "$item_wood", m_maxStackSize = 50, m_weight = 2f };
        var iron = new ItemDrop.ItemData.SharedData { m_name = "$item_iron", m_maxStackSize = 30, m_weight = 12f };
        float want = 0;
        for (int i = 0; i < 200; i++)
        {
            var sh = i % 3 == 0 ? iron : wood; int stack = 1 + i % sh.m_maxStackSize;
            list.Add(new ItemDrop.ItemData { m_shared = sh, m_stack = stack, m_gridPos = new Vector2i(i % 8, i / 8) });
            want += sh.m_weight * stack;
        }
        Check(inv.NrOfItems() == 200 && inv.GetTotalWeight() == 0f && calls == 0, "once real: 200 stacks placed with no change call: the game's total weight is still 0 (it is only ever set inside Changed)");
        changed.Invoke(inv, new object[] { false, false });
        Check(calls == 1 && inv.GetTotalWeight() == want && want > 0, "RULE once real: the game's own Changed(), once, after the last stack: total weight = the whole list's (" + want + "), m_onChanged raised once");

        // The game's placing AddItem itself, as far as it runs outside the game: the stack must be IN the list before the flag is
        // read (outside the game the read of Player's static flag fails, which stops the method exactly there).
        var add = typeof(Inventory).GetMethod("AddItem", all, null, new[] { typeof(ItemDrop.ItemData), typeof(int), typeof(int), typeof(int), typeof(bool) }, null);
        var inv2 = new Inventory("y", null, 8, 4);
        int calls2 = 0; inv2.m_onChanged += () => calls2++;
        bool stopped = false;
        try { add.Invoke(inv2, new object[] { new ItemDrop.ItemData { m_shared = wood, m_stack = 7, m_gridPos = new Vector2i(2, 1) }, 7, 2, 1, false }); }
        catch (TargetInvocationException) { stopped = true; }
        var placed = inv2.GetItemAt(2, 1);
        Check(add != null && inv2.NrOfItems() == 1 && placed != null && placed.m_stack == 7 && (stopped ? calls2 == 0 && inv2.GetTotalWeight() == 0f : true),
            "RULE once real: the game's AddItem(item, amount, x, y) has the stack in the list, at its cell, BEFORE it reads the flag (stopped at the flag read here: " + stopped + ")");
    }

    // The game's IL that the two inserted instructions rely on, read from refs/assembly_valheim.dll.
    static void GameIl(Action<bool, string> Check)
    {
        string refs = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../refs"));
        if (!System.IO.File.Exists(refs + "/assembly_valheim.dll")) { System.Console.WriteLine("  (skip: refs/assembly_valheim.dll not found)"); return; }
        var paths = System.IO.Directory.GetFiles(refs, "*.dll").Concat(System.IO.Directory.GetFiles(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory(), "*.dll"))
            .GroupBy(System.IO.Path.GetFileName).Select(g => g.First());
        using (var ctx = new MetadataLoadContext(new PathAssemblyResolver(paths)))
        {
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var asm = ctx.LoadFromAssemblyPath(refs + "/assembly_valheim.dll");
            var invT = asm.GetType("Inventory");
            byte[] flag = BitConverter.GetBytes(asm.GetType("Player").GetField("m_localPlayerExists", all).MetadataToken);
            byte[] chg = BitConverter.GetBytes(invT.GetMethod("Changed", all).MetadataToken);
            byte[] upd = BitConverter.GetBytes(invT.GetMethod("UpdateTotalWeight", all).MetadataToken);
            byte[] onc = BitConverter.GetBytes(invT.GetField("m_onChanged", all).MetadataToken);
            Func<byte[], int, byte, byte[], bool> at = (il, i, op, tok) => i >= 0 && i + 4 < il.Length && il[i] == op && il[i + 1] == tok[0] && il[i + 2] == tok[1] && il[i + 3] == tok[2] && il[i + 4] == tok[3];
            Func<byte[], byte, byte[], List<int>> find = (il, op, tok) => { var l = new List<int>(); for (int i = 0; i + 4 < il.Length; i++) if (at(il, i, op, tok)) l.Add(i); return l; };

            var readers = new List<string>();
            foreach (var t in asm.GetTypes()) foreach (MethodBase m in t.GetMethods(all).Cast<MethodBase>().Concat(t.GetConstructors(all)))
            {
                byte[] il = null; try { il = m.GetMethodBody()?.GetILAsByteArray(); } catch (Exception) { }
                if (il != null && find(il, 0x7E, flag).Count > 0 && t.FullName == "Inventory") readers.Add(m.Name + "/" + m.GetParameters().Length);
            }
            Check(readers.Count == 1 && readers[0] == "AddItem/5", "RULE once IL: in the game's Inventory the flag Player.m_localPlayerExists is read by exactly one method, AddItem(item, amount, x, y, skip) [" + string.Join(",", readers) + "]");

            var add = invT.GetMethods(all).Single(m => m.Name == "AddItem" && m.GetParameters().Length == 5 && m.GetParameters()[0].ParameterType.Name == "ItemData" && m.GetParameters()[1].ParameterType.Name == "Int32");
            byte[] a = add.GetMethodBody().GetILAsByteArray();
            var loads = find(a, 0x7E, flag); var calls = find(a, 0x28, chg);
            int flagToken = BitConverter.ToInt32(flag, 0);
            Check(ChangeHold.FlagLoads(a, flagToken) == 1 && ChangeHold.FlagLoads(null, flagToken) == 0 && ChangeHold.FlagLoads(a, flagToken + 1) == 0 && ChangeHold.FlagLoads(a.Concat(a).ToArray(), flagToken) == 2,
                "RULE once IL: the start-up check (ChangeHold.FlagLoads) counts exactly one load of the flag in the game's method; another field 0; a doubled body 2 (which would refuse the patch)");
            byte[] store = { 0x00, 0x80, flag[0], flag[1], flag[2], flag[3], 0x2A };   // stsfld <flag>; ret: a WRITE of the flag, not a load
            byte[] loadIt = { 0x7E, flag[0], flag[1], flag[2], flag[3], 0x2A };        // ldsfld <flag>; ret
            Check(ChangeHold.FlagLoads(store, flagToken) == 0 && ChangeHold.FlagLoads(loadIt, flagToken) == 1 && ChangeHold.FlagLoads(new byte[] { 0x7E, flag[0], flag[1], flag[2] }, flagToken) == 0,
                "RULE once IL: only a LOAD of the flag counts (ldsfld); a store of it, or a cut-off operand, does not");
            int f = loads.Count == 1 ? loads[0] : -1;
            // ldsfld flag; brfalse.s +8; ldarg.0; ldc.i4.1; ldloc.1; call Changed; ldloc.0; ret  = the method's last 17 bytes
            bool shape = f >= 0 && f + 17 == a.Length && a[f + 5] == 0x2C && a[f + 6] == 8 && a[f + 7] == 0x02 && a[f + 8] == 0x17 && a[f + 9] == 0x07 && at(a, f + 10, 0x28, chg) && a[f + 15] == 0x06 && a[f + 16] == 0x2A;
            Check(loads.Count == 1 && calls.Count == 1 && shape, "RULE once IL: that method reads the flag ONCE, as its last act: `if (flag) Changed(true, cheated); return result;` and nothing else follows, so answering 'no' there skips exactly the per-stack change call");

            var load = invT.GetMethods(all).Single(m => m.Name == "Load" && m.GetParameters().Length == 1);
            byte[] l = load.GetMethodBody().GetILAsByteArray();
            var lc = find(l, 0x28, chg);
            // ldarg.0; ldc.i4.0; ldc.i4.0; call Changed; ret = the last 9 bytes
            Check(lc.Count == 1 && lc[0] == l.Length - 6 && l[l.Length - 1] == 0x2A && l[l.Length - 9] == 0x02 && l[l.Length - 8] == 0x16 && l[l.Length - 7] == 0x16 && find(l, 0x7E, flag).Count == 0,
                "RULE once IL: the game's Inventory.Load(ZPackage) ends with one unconditional Changed(false, false): the call that is let through");

            byte[] c = invT.GetMethod("Changed", all).GetMethodBody().GetILAsByteArray();
            var cu = find(c, 0x28, upd); var co = find(c, 0x7B, onc);
            Check(cu.Count == 1 && co.Count == 2 && cu[0] < co[0], "RULE once IL: the game's Changed() recounts the total weight (UpdateTotalWeight) before it raises m_onChanged");
        }
    }

    // The glue's source: where the hold begins, what the off switch leaves, what the new files may not contain.
    static void Source(Action<bool, string> Check)
    {
        string hook = Src("src/Reload.cs"), flow = Src("src/ReloadFlow.cs"), hold = Src("src/Logic/ChangeHold.cs"), glue = Src("src/ReloadOnce.cs"), plugin = Src("src/Plugin.cs");
        if (hook == null || flow == null || hold == null || glue == null || plugin == null) { System.Console.WriteLine("  (skip: sources not found)"); return; }
        Func<string, string> code = t => System.Text.RegularExpressions.Regex.Replace(t, @"//[^\n]*", "");
        Func<string, string, int> count = (t, what) => System.Text.RegularExpressions.Regex.Matches(t, System.Text.RegularExpressions.Regex.Escape(what)).Count;
        string all = code(hook) + code(flow) + code(glue) + code(plugin);
        Check(count(all, "ChangeHold.Begin(") == 1 && code(flow).Contains("if (onceOn && step == ReloadStep.Load && fault == null) ChangeHold.Begin(h.ChangeKey, () => h.Loading);"),
            "RULE once source: the hold begins in ONE place, under the setting, only when the game's load will run, and never after a failed skip");
        Check(hook.Contains("static bool OnceOn => ReloadRules.Once(OneNotice != null && OneNotice.Value, ready, faulted, ChangeHold.Installed);"),
            "RULE once source: the hook asks ReloadRules.Once with the setting, ready, faulted and installed");
        int gate = hook.IndexOf("if (!ReloadRules.Watch(log, skip, once) || !Warehouse.Is(__instance)) return true;"), before = hook.IndexOf("ReloadFlow.Before(st, st.Track, st.Meter, log, skip, once,");
        Check(gate > 0 && before > gate && hook.IndexOf("bool log = LogOn, skip = SkipOn, once = OnceOn;") < gate && count(code(hook), "ReloadFlow.Before(") == 1,
            "RULE once source: all three settings off, or a building that is not ours -> the prefix returns before anything is read or held (the lag-r2 line with the third setting)");
        Check(hook.Contains("static void Finalizer(Container __instance)") && hook.Contains("if (!ChangeHold.Active) return;\n                try { ReloadFlow.Finally(__instance ? __instance.GetInventory() : null); }\n                catch (Exception) { ChangeHold.Drop(); }"),
            "RULE once source: a finalizer on Container.Load ends the hold however the load ended; it returns nothing (an exception goes on as it was) and costs one static test when nothing is held");
        Check(hook.Contains("faulted = true;   // read by SkipOn and OnceOn\n            ChangeHold.Drop();"), "RULE once source: after a failure of ours nothing stays held and nothing is held again this session");
        Check(hook.Contains("public void Heard() { Track.Touch(); ChangeHold.Notice(Inv); }") && hook.Contains("inv.m_onChanged += st.Heard;") && hook.Contains("public object ChangeKey => Inv;"),
            "RULE once source: our subscriber ends the hold at the first change call raised; the key is the Inventory object itself");
        int raise = hold.IndexOf("public static bool Raise(bool playerExists, object inventory)");
        Check(raise > 0 && hold.Substring(raise).Replace("\r", "").StartsWith("public static bool Raise(bool playerExists, object inventory)\n        {\n            if (!ReferenceEquals(inventory, held)) return playerExists;\n"),
            "RULE once source: for every other inventory the first line of Raise is one compare and the game's own answer");
        string fresh = code(hold) + code(glue);
        bool clean = true; string found = null;
        foreach (var bad in new[] { ".Set(", "Save(", "InvokeRPC", "ZDO", "ZRoutedRpc", "Register", "m_crafter", "typeof(Container)", "\"Changed\"", "UpdateTotalWeight", "GetWeight" })
            if (fresh.Contains(bad)) { clean = false; found = bad; }
        Check(clean, "RULE once source: the two new files store nothing, send nothing, and patch neither Inventory.Changed nor the weight" + (found != null ? " [" + found + "]" : ""));
        Check(count(code(glue), "harmony.Patch(") == 1 && count(code(glue), "[HarmonyPatch") == 0 && glue.Contains("typeof(Inventory).GetMethod(\"AddItem\", all, null, new[] { typeof(ItemDrop.ItemData), typeof(int), typeof(int), typeof(int), typeof(bool) }, null)")
            && glue.Contains("harmony.Patch(target, transpiler: new HarmonyMethod(typeof(ReloadOnce), nameof(Rewrite)));"),
            "RULE once source: ONE game method is patched by the new file, the placing Inventory.AddItem, with a transpiler only");
        Check(glue.Contains("                    code.Add(given[i]);\n                    if (i != at) continue;\n                    code.Add(new CodeInstruction(OpCodes.Ldarg_0));        // this (the Inventory)\n                    code.Add(new CodeInstruction(OpCodes.Call, raise));    // bool ChangeHold.Raise(bool, object)\n")
            && glue.Contains("raise = typeof(ChangeHold).GetMethod(nameof(ChangeHold.Raise), new[] { typeof(bool), typeof(object) })") && count(code(glue), "code.Add(") == 3,
            "RULE once source: the two instructions are `ldarg.0` (the Inventory itself, the key the hold was begun with) and `call ChangeHold.Raise(bool, object)`, directly after the flag's load, and nothing else is added");
        Check(glue.Contains("if (ChangeHold.FlagLoads(target.GetMethodBody()?.GetILAsByteArray(), flag.MetadataToken) != 1)") && glue.Contains("if (at < 0) { ChangeHold.Installed = false; ChangeHold.Drop(); return given; }") && glue.Contains("catch (Exception)\n            {\n                ChangeHold.Installed = false; ChangeHold.Drop();"),
            "RULE once source: start-up refuses a game method that does not read the flag exactly once; the rewrite never throws and, not finding its place, changes nothing and marks the hold not installed");
        Check(plugin.Contains("if (Guard.Run(Part.Reload, Reload.Prepare) && Guard.PatchNested(harmony, Part.Reload, typeof(Reload), \"LoadWatch\"))\n                Guard.Run(Part.Reload, () => ReloadOnce.Install(harmony));"),
            "RULE once source: the new patch is installed under the Reload load part, after the hook (a failure is one ERROR line for part Reload)");
        Check(hook.Contains("OneNotice = config.Bind(\"Performance\", \"One change notice per reload\", true,") && !code(hook).Contains("IsAdminOnly"),
            "RULE once source: the setting is [Performance] One change notice per reload, default true, client only (not synced)");
    }

    static string Src(string rel)
    {
        string p = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../", rel));
        return System.IO.File.Exists(p) ? System.IO.File.ReadAllText(p).Replace("\r\n", "\n") : null;
    }

    // The "Log reloads" line shows the effect: 1 change call where it showed n+1, and how many were held back.
    static void Line(Action<bool, string> Check)
    {
        Func<bool, string> run = hold =>
        {
            var b = Fresh(40);
            var split = new ReloadSplit(); double clock = 0;
            b.AfterStack = i => clock += 2;
            // the hook's own order: the prepended mark, the building's subscribers, the appended mark
            var step = ReloadFlow.Before(b, b.Track, b.Meter, true, false, hold, b.Now, () => 0.0, out byte[] bytes, out bool same, out _);
            bool held = hold && ChangeHold.Active;
            split.Begin(clock);
            int stacks = 0;
            b.Busy = true;                                                   // Container.cs:496
            foreach (var r in ItemBytes.Parse(b.Stored).Items)
            {
                stacks++; clock += 2;
                if (ChangeHold.Raise(true, b.Key)) { split.ChainStart(clock); ChangeHold.Notice(b.Key); split.ChainEnd(clock); }
            }
            split.ChainStart(clock); ChangeHold.Notice(b.Key); split.ChainEnd(clock);
            b.Busy = false;                                                  // :498
            split.End(clock);
            split.HeldBack = ReloadRules.HeldBack(held, ChangeHold.Withheld);
            ReloadFlow.Finally(b.Key);
            ReloadFlow.After(b.Track, b.Meter, true, b.Now, clock, bytes, same, true, stacks, split.Snapshot(), 0, 0);
            return b.Meter.Due(b.Now + 10, "warehouse 1:2");
        };
        string on = run(true), off = run(false);
        Check(on != null && on.Contains("; slowest reload: 1 change call (40 per-stack calls held back); game rebuild 80 ms before the first call, ") && !on.Contains("between calls"),
            "RULE once line: with the setting on the Log reloads line says `1 change call (40 per-stack calls held back)` and the whole rebuild is before that call [" + on + "]");
        Check(off != null && off.Contains("; slowest reload: 41 change calls; game rebuild 2 ms before the first call, ") && off.Contains("between calls") && !off.Contains("held back"),
            "RULE once line: with the setting off the line is the lag-r3 one: `41 change calls`, nothing about holding back [" + off + "]");
        Check(ReloadRules.HeldBack(true, 7) == 7 && ReloadRules.HeldBack(false, 7) == 0 && ReloadRules.HeldBack(true, 0) == 0, "RULE once line: only a load that began a hold reports a held-back count (another building's count is never borrowed)");
        var one = new ReloadSplit(); one.Begin(0); one.ChainStart(1); one.ChainEnd(1); one.End(1); one.HeldBack = 1;
        var again = new ReloadSplit(); again.Begin(0); again.HeldBack = 5; again.Begin(0); again.ChainStart(1); again.ChainEnd(1); again.End(1);
        Check(one.Text().StartsWith("1 change call (1 per-stack call held back); ") && !again.Text().Contains("held back"), "once line: singular wording; the count does not carry over into the next load's split");
        string hook = Src("src/Reload.cs");
        if (hook != null) Check(hook.Contains("__state.Held = once && ChangeHold.Active;") && hook.Contains("st.Split.HeldBack = ReloadRules.HeldBack(__state.Held, ChangeHold.Withheld);"),
            "RULE once line source: the hook reports the held-back count only for a load that began a hold");
    }
}
