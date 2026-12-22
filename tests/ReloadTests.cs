// lag-r2: the reload meter (step 1) and the identical-reload skip (step 2). Pure rules, plus the exact compare against
// REAL ItemDrop.ItemData saved by the game's own ItemData.Save (refs/assembly_valheim.dll). The game's Inventory.Load cannot run
// here (it instantiates prefabs), so the hook itself is not exercised: nothing in a game.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Logic;

static class ReloadTests
{
    const double T0 = 1000.0, T = 1010.0;
    public static void Run(Action<bool, string> Check)
    {
        Meter(Check);
        ReloadSkipTests.Run(Check);
    }

    static void Meter(Action<bool, string> Check)
    {
        // Off = today's code path: the hook looks at nothing unless a setting is on.
        Check(!ReloadRules.Watch(false, false), "RULE reload: both settings off -> the hook does nothing (today's path)");
        Check(ReloadRules.Watch(true, false) && ReloadRules.Watch(false, true) && ReloadRules.Watch(true, true), "reload: either setting on -> the hook watches");

        var m = new ReloadMeter();
        Check(m.Due(0, "w") == null && m.Due(100, "w") == null && !m.Open, "RULE meter: no load, no line, however long (a quiet building writes nothing)");
        m.Load(100.0, 412.4, 126797, 1163, false);
        Check(m.Open && m.Due(100.0, "w") == null && m.Due(109.99, "w") == null, "RULE meter: no line before 10 s have passed since the window's first load");
        m.Load(103.0, 80, 126797, 1163, true);
        m.Load(106.0, 90.2, 126797, 1163, true);
        for (int i = 0; i < 5; i++) m.Skip(107.0 + i * 0.1, 1.26 + i, 126797, 1163);
        string line = m.Due(110.0, "warehouse 12345:678");
        Check(line == "warehouse 12345:678: 3 reloads in 10 s (2 brought the same items), slowest 412 ms, 126,797 B, 1,163 stacks; 5 identical skipped (slowest check 5.3 ms)",
            "RULE meter: the line at 10 s: count, same-items count, slowest ms, bytes, stacks, skipped [" + line + "]");
        Check(!m.Open && m.Due(111, "w") == null && m.Due(125, "w") == null, "RULE meter: one line per window; nothing more until another load");
        m.Load(130.0, 7.26, 798, 1, false);
        Check(m.Due(139.9, "shed 1:2") == null, "meter: the next window counts from ITS first load (130 s), not from the last line");
        line = m.Due(141.2, "shed 1:2");
        Check(line == "shed 1:2: 1 reload in 11 s (0 brought the same items), slowest 7.3 ms, 798 B, 1 stack; 0 identical skipped",
            "RULE meter: the new window holds only its own loads; singular words; a late look says the real seconds [" + line + "]");
        var k = new ReloadMeter();
        k.Skip(5, 0.4, 10312, 628); k.Skip(6, 0.2, 10312, 628);
        line = k.Due(15, "storehouse 9:9");
        Check(line == "storehouse 9:9: 0 reloads in 10 s, 10,312 B, 628 stacks; 2 identical skipped (slowest check 0.4 ms)", "RULE meter: a window of skips only still writes its line [" + line + "]");
        var s = new ReloadMeter();
        s.Load(0, 5, 100, 10, false); s.Load(1, 3, 220, 12, false);
        Check(s.Due(10, "x").Contains("slowest 5.0 ms, 220 B, 12 stacks"), "RULE meter: slowest is the maximum; bytes and stacks are the latest load's");
        // Rate: looks every second for 60 s with a load every second -> exactly 6 lines... the 10 s rule, never one per load.
        var r = new ReloadMeter(); int lines = 0, loadsSeen = 0;
        for (int t = 0; t < 60; t++)
        {
            string l = r.Due(t, "b");
            if (l != null) { lines++; loadsSeen += int.Parse(l.Split(' ')[1]); }
            r.Load(t, 1, 1, 1, false);
        }
        Check(lines == 5 && loadsSeen == 50, $"RULE meter: a load every second for 60 s -> one line per 10 s and no load uncounted ({lines} lines, {loadsSeen} loads in them, 10 still in the open window)");

        // A same-bytes reload the exact check refused is said, with the reason, so one look at the log tells why nothing was skipped.
        var rf = new ReloadMeter();
        rf.Refuse(0, "stack 3: durability"); rf.Load(0, 300, 5000, 40, true); rf.Refuse(2, "stack 12: weight changed on the prefab"); rf.Load(2, 310, 5000, 40, true);
        line = rf.Due(10, "shed 1:2");
        Check(line == "shed 1:2: 2 reloads in 10 s (2 brought the same items), slowest 310 ms, 5,000 B, 40 stacks; 0 identical skipped; 2 with the same bytes not skipped (stack 12: weight changed on the prefab)",
            "RULE meter: same-bytes reloads the exact check refused are counted with the latest reason [" + line + "]");
        rf.Load(20, 1, 1, 1, false);
        Check(!rf.Due(30, "x").Contains("not skipped"), "RULE meter: the refusal count and reason do not leak into the next window");

        // The game's item type has exactly the fields this round was read against: a new one (a later game) fails here first.
        var fields = typeof(ItemDrop.ItemData).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).Select(f => f.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        string want = "m_cheated,m_crafterID,m_crafterName,m_customData,m_dropPrefab,m_durability,m_equipped,m_gridPos,m_lastAttackTime,m_lastProjectile,m_pickedUp,m_quality,m_shared,m_stack,m_variant,m_worldLevel";
        Check(string.Join(",", fields) == want, "RULE game code: ItemDrop.ItemData has exactly the 16 fields read for the exact check (12 stored and compared, the prefab, the kind's shared data, 2 never stored) [" + string.Join(",", fields) + "]");

        // SameBytes: exact.
        byte[] a = { 110, 0, 0, 0, 2, 0, 7, 7 }, b = (byte[])a.Clone();
        Check(ReloadRules.SameBytes(a, b) && ReloadRules.SameBytes(a, a), "RULE same bytes: equal contents in two arrays are the same (a received ZDO stores a new array each time)");
        for (int i = 0; i < a.Length; i++) { var c = (byte[])a.Clone(); c[i] ^= 1; if (ReloadRules.SameBytes(a, c)) { Check(false, "same bytes: differs at " + i); return; } }
        Check(true, "RULE same bytes: one bit different at ANY position (first, middle, last) is different");
        Check(!ReloadRules.SameBytes(a, a.Take(7).ToArray()) && !ReloadRules.SameBytes(a.Take(7).ToArray(), a) && !ReloadRules.SameBytes(a, a.Concat(new byte[] { 0 }).ToArray()), "RULE same bytes: a prefix or an extension is different");
        Check(!ReloadRules.SameBytes(null, a) && !ReloadRules.SameBytes(a, null) && !ReloadRules.SameBytes(null, null), "RULE same bytes: null is never the same as anything, null included");
        Check(ReloadRules.SameBytes(new byte[0], new byte[0]), "same bytes: two empty arrays compare equal (the skip rule refuses empty separately)");

        // The track, as step 1 uses it: idle calls are not loads; a completed load is remembered; a load that threw is forgotten.
        var t1 = new ReloadTrack();
        Check(t1.Decide(false, false, false, false, a, T) == ReloadVerdict.Idle && t1.Decide(false, true, true, false, a, T) == ReloadVerdict.Idle, "RULE track: revision not moved, or in use here -> idle (the game returns at once; not timed, not counted)");
        Check(t1.Decide(false, true, false, false, a, T) == ReloadVerdict.Original && t1.Previous == null, "track: first load after Awake has no previous load");
        t1.Begin(); t1.End(a, T0);
        Check(ReferenceEquals(t1.Previous, a), "track: a completed load remembers the array it read");
        t1.Decide(false, true, false, false, b, T); t1.Begin();
        Check(t1.Previous == null, "RULE track: while the game's load runs there is no previous load");
        t1.Decide(false, false, false, false, b, T);
        Check(t1.Previous == null, "RULE track: a load that never returned (threw part-way) leaves no previous load");
        t1.Begin(); t1.End(null, T0);
        Check(t1.Previous == null, "track: a load that read no array leaves no previous load");
    }
}
