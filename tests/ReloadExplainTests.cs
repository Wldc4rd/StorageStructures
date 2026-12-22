// lag-r3 Q2: when the exact check refuses and Log reloads is on, the log says WHAT refused: the item's prefab name (never a
// crafter name or id), the held maximum stack against the prefab's now, whether the held item carries the prefab's shared data
// object or its own copy, and how many stacks refuse for which reasons. The verdict (SameAsStored, first mismatch) is untouched.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures;
using StorageStructures.Logic;

static class ReloadExplainTests
{
    static readonly string[] Names = { "Wood", "Stone", "SwordIron" };
    static readonly int[] Max = { 50, 50, 1 };

    sealed class World
    {
        public readonly ItemDrop.ItemData.SharedData[] Shared = Names.Select((n, i) => new ItemDrop.ItemData.SharedData { m_name = "$item_" + n.ToLowerInvariant(), m_maxStackSize = Max[i], m_maxQuality = 4 }).ToArray();
        public ItemDrop.ItemData.SharedData[] Now;
        public readonly Dictionary<ItemDrop.ItemData, int> Kind = new Dictionary<ItemDrop.ItemData, int>();
        public World() { Now = Shared; }
        public ItemDrop.ItemData.SharedData PrefabIs(ItemDrop.ItemData it, int hash) => Kind.TryGetValue(it, out int k) && ItemBytes.StableHash(Names[k]) == hash ? Now[k] : null;
        public string NameOf(ItemDrop.ItemData it) => Kind.TryGetValue(it, out int k) ? Names[k] : "?";
        public ItemDrop.ItemData New(int kind, int x, int y, int stack)
        {
            var it = new ItemDrop.ItemData { m_shared = Shared[kind], m_stack = stack, m_gridPos = new Vector2i(x, y), m_worldLevel = 0, m_durability = 100f, m_crafterName = "" };
            Kind[it] = kind;
            return it;
        }
    }

    static byte[] Bytes(World w, IList<ItemDrop.ItemData> items)
    {
        using (var ms = new System.IO.MemoryStream())
        using (var bw = new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8))
        {
            bw.Write(110); bw.Write((ushort)items.Count);
            foreach (var it in items) WriteItem(bw, it, ItemBytes.StableHash(Names[w.Kind[it]]));
            return ms.ToArray();
        }
    }

    // ItemDrop.ItemData.Save with the prefab hash supplied (the item has no GameObject here); as tests/ReloadSkipTests.cs writes it.
    static void WriteItem(System.IO.BinaryWriter w, ItemDrop.ItemData it, int prefabHash)
    {
        int f = (it.m_pickedUp ? 1 : 0) | (it.m_equipped ? 2 : 0) | (it.m_quality != 1 ? 4 : 0) | (it.m_stack != 1 ? 8 : 0) | (it.m_variant != 0 ? 16 : 0)
            | (it.m_crafterID != 0 ? 32 : 0) | (prefabHash != 0 ? 64 : 0) | (it.m_customData.Count != 0 ? 128 : 0);
        w.Write((int)(it.m_durability * 100f)); w.Write((byte)it.m_gridPos.x); w.Write((byte)it.m_gridPos.y); w.Write((byte)it.m_worldLevel); w.Write((byte)f);
        if ((f & 4) != 0) w.Write((ushort)it.m_quality);
        if ((f & 8) != 0) w.Write((ushort)it.m_stack);
        if ((f & 16) != 0) w.Write(it.m_variant);
        if ((f & 32) != 0) { w.Write(it.m_crafterID); w.Write(it.m_crafterName); }
        if ((f & 64) != 0) w.Write(prefabHash);
        if ((f & 128) != 0) w.Write((byte)it.m_customData.Count);
        foreach (var kv in it.m_customData) { w.Write(kv.Key); w.Write(kv.Value); }
        w.Write((byte)(it.m_cheated ? 1 : 0));
    }

    public static void Run(Action<bool, string> Check)
    {
        var w = new World();
        var held = new List<ItemDrop.ItemData>();
        for (int i = 0; i < 30; i++) held.Add(w.New(i % 3, i % 10, i / 10, i % 3 == 2 ? 1 : 10 + i));
        held[5].m_crafterID = 12345678901234567L; held[5].m_crafterName = "SomePlayerName";
        var bytes = Bytes(w, held);
        Check(ReloadCheck.SameAsStored(held, bytes, 10, w.PrefabIs, out _), "explain: the list equals its bytes to start with");
        Check(ReloadCheck.Explain(held, bytes, 10, w.PrefabIs, w.NameOf, "x") == "x", "RULE explain: when nothing refuses the given reason is returned as it is (the full scan found nothing to add)");

        // Another mod raised Wood's maximum stack on the PREFAB (a new SharedData object for Wood; the held items keep the old one).
        w.Now = w.Shared.Select((s, i) => i == 0 ? new ItemDrop.ItemData.SharedData { m_name = s.m_name, m_maxStackSize = 200, m_maxQuality = 4 } : s).ToArray();
        bool same = ReloadCheck.SameAsStored(held, bytes, 10, w.PrefabIs, out string why);
        Check(!same && why == "stack 0: maximum stack changed on the prefab", "explain: the verdict is still the first mismatch, unchanged [" + why + "]");
        string text = ReloadCheck.Explain(held, bytes, 10, w.PrefabIs, w.NameOf, why);
        Check(text.StartsWith("stack 0: maximum stack changed on the prefab (Wood: held maximum 50, the prefab's now 200; the held item carries its own copy of the shared data, not the prefab's object)"),
            "RULE explain: the refusing stack's PREFAB name, held maximum vs the prefab's now, and whether the held item's shared data IS the prefab's object [" + text + "]");
        Check(text.EndsWith("; 10 of 30 stacks refuse: 10 maximum stack changed on the prefab"), "RULE explain: the scan is finished for the log: how many refuse in all and per reason [" + text + "]");
        Check(!text.Contains("SomePlayerName") && !text.Contains("76561198"), "RULE explain: never a crafter name or id");

        // The held item carries its OWN copy of the shared data with the SAME maximum as the prefab's: the reference test must say
        // "own copy" from identity, not from the numbers (that is the fact the next in-game run needs).
        w.Now = w.Shared;
        var copy = new ItemDrop.ItemData.SharedData { m_name = w.Shared[2].m_name, m_maxStackSize = 1, m_maxQuality = 4 };
        var was = held[2].m_shared; held[2].m_shared = copy; held[2].m_stack = 2;
        string copyText = ReloadCheck.Explain(held, bytes, 10, w.PrefabIs, w.NameOf, "stack 2: stack");
        held[2].m_shared = was; held[2].m_stack = 1;
        Check(copyText.StartsWith("stack 2: stack (SwordIron: held maximum 1, the prefab's now 1; the held item carries its own copy of the shared data, not the prefab's object)"), "RULE explain: 'own copy' is decided by object identity, not by equal numbers [" + copyText + "]");

        // The held items point at the prefab's object (as a real load leaves them): the reference test reads "the prefab's object".
        var ownBytes = Bytes(w, held);
        held[7].m_stack += 1;    // a difference the check sees
        text = ReloadCheck.Explain(held, ownBytes, 10, w.PrefabIs, w.NameOf, "stack 7: stack");
        Check(text.StartsWith("stack 7: stack (Stone: held maximum 50, the prefab's now 50; the held item's shared data is the prefab's object)") && text.EndsWith("; 1 of 30 stacks refuse: 1 stack"),
            "RULE explain: any reason gets the item's name and the shared-data reference test; a count of one [" + text + "]");
        held[7].m_stack -= 1;

        // Several reasons at once, counted each.
        w.Now = w.Shared.Select((s, i) => i == 0 ? new ItemDrop.ItemData.SharedData { m_name = s.m_name, m_maxStackSize = 200, m_maxQuality = 4 } : s).ToArray();
        held[1].m_quality = 2; held[4].m_quality = 3;
        text = ReloadCheck.Explain(held, ownBytes, 10, w.PrefabIs, w.NameOf, "stack 0: maximum stack changed on the prefab");
        Check(text.EndsWith("; 12 of 30 stacks refuse: 10 maximum stack changed on the prefab, 2 quality"), "RULE explain: reasons are counted separately, most frequent first [" + text + "]");
        held[1].m_quality = 1; held[4].m_quality = 1; w.Now = w.Shared;

        // The crafter-name reason names no name.
        held[5].m_crafterName = "AnotherName";
        text = ReloadCheck.Explain(held, ownBytes, 10, w.PrefabIs, w.NameOf, "stack 5: crafter name");
        Check(text.StartsWith("stack 5: crafter name (SwordIron: ") && !text.Contains("AnotherName") && !text.Contains("SomePlayerName"), "RULE explain: a crafter-name mismatch is reported by field only [" + text + "]");
        held[5].m_crafterName = "SomePlayerName";

        // A count mismatch or unreadable bytes: nothing per stack to add; the reason stands.
        Check(ReloadCheck.Explain(held, new byte[] { 1, 2, 3 }, 10, w.PrefabIs, w.NameOf, "stored item data not readable here (EndOfStreamException)") == "stored item data not readable here (EndOfStreamException)", "RULE explain: unreadable bytes add nothing");
        Check(ReloadCheck.Explain(held.Take(29).ToList(), ownBytes, 10, w.PrefabIs, w.NameOf, "stored 30 stacks, held 29") == "stored 30 stacks, held 29", "RULE explain: a count mismatch adds nothing (no stack pairs to compare)");
        // A null name function or a throwing one never breaks the log: the reason stands.
        held[0].m_stack += 1;
        Check(ReloadCheck.Explain(held, ownBytes, 10, w.PrefabIs, null, "stack 0: stack") == "stack 0: stack", "RULE explain: no name function -> the reason as given, even with a real difference to describe");
        held[0].m_stack -= 1;
        Check(ReloadCheck.Explain(held, ownBytes, 10, w.PrefabIs, it => throw new InvalidOperationException("boom"), "stack 0: stack") == "stack 0: stack", "RULE explain: a throw while explaining -> the reason as given (the log never costs the load)");
    }
}
