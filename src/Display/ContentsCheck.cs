// perf-r1. Whether a building's stacks differ from the ones the display index was last built from. Plain C#, checked in tests/.
// Every reload of a building on a client (Container.Load after ANY write to its ZDO: an item move, the door, the in-use flag, a health
// change) fires Inventory.m_onChanged and marks the index dirty; most of those reloads bring back the very same stacks. Comparing
// first lets the index keep its revision, so the shown-contents presenter does no index rebuild, no plan, no recount and no log line.
// EXACT compare, field by field, in order: no hash, so a real change can never be taken for "the same" (no lost update).
using System;
using System.Collections.Generic;

namespace StorageStructures.Display
{
    public struct StackFacts : IEquatable<StackFacts>
    {
        public string Prefab;   // drop-prefab name, null without one
        public string Token;    // m_shared.m_name
        public int Stack, Quality, Variant, MaxStack;

        public bool Equals(StackFacts o) => Stack == o.Stack && Quality == o.Quality && Variant == o.Variant && MaxStack == o.MaxStack
            && string.Equals(Prefab, o.Prefab, StringComparison.Ordinal) && string.Equals(Token, o.Token, StringComparison.Ordinal);
    }

    public sealed class ContentsCheck
    {
        StackFacts[] last;
        int lastCount = -1;

        // True when `now` (count entries) differs from what was last Accepted, or nothing was accepted yet. Order matters: the
        // inventory list order only changes when the contents change (Inventory.Load and every add/remove rebuild it).
        public bool Differs(StackFacts[] now, int count)
        {
            if (last == null || count != lastCount) return true;
            for (int i = 0; i < count; i++) if (!last[i].Equals(now[i])) return true;
            return false;
        }

        // Remember `now` as what the index was built from (a copy: the caller reuses its buffer).
        public void Accept(StackFacts[] now, int count)
        {
            if (last == null || last.Length < count) last = new StackFacts[Math.Max(count, 16)];
            Array.Copy(now, last, count);
            lastCount = count;
        }

        // Forget (e.g. the section table changed): the next check differs.
        public void Reset() { lastCount = -1; }
    }

    // The index refresh rule, generic over the stack type so tests drive it with plain objects and the game with ItemDrop.ItemData.
    // Rebuild when the section table moved or the stacks differ; otherwise keep the index (and its Revision) as it is.
    public sealed class IndexRefresh
    {
        public readonly DisplayIndex Index;
        readonly ContentsCheck check = new ContentsCheck();
        StackFacts[] buf = new StackFacts[16];
        int tableVersion = -1;
        public int Skipped { get; private set; }   // reads that found the same stacks (for the stat line)

        public IndexRefresh(DisplayIndex index) { Index = index; }

        public bool TableMoved => tableVersion != Index.Table.Version;

        // Returns true when the index was rebuilt.
        public bool Refresh<T>(IList<T> stacks, Func<T, StackFacts> facts, Func<T, ItemFacts> full)
        {
            int n = stacks.Count;
            if (buf.Length < n) buf = new StackFacts[Math.Max(n, buf.Length * 2)];
            for (int i = 0; i < n; i++) buf[i] = facts(stacks[i]);
            if (!TableMoved && !check.Differs(buf, n)) { Skipped++; return false; }
            var list = new List<ItemFacts>(n);
            for (int i = 0; i < n; i++) { var f = full(stacks[i]); if (f != null) list.Add(f); }
            Index.Rebuild(list);
            check.Accept(buf, n);
            tableVersion = Index.Table.Version;
            return true;
        }
    }
}
