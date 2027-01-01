// Round 23: THE LAYOUT A PLAYER LEFT IS THE LAYOUT HE FINDS. A building's presenter goes with the building when it unloads, and its plan with it; a first
// drawing packs from the goods alone, so the same goods stood elsewhere after a walk. The plan a building was last drawn with is therefore remembered here
// and handed to its first drawing after it loads again as the plan before it. IN THIS PROCESS'S MEMORY ONLY: no file, no setting, no ZDO, no RPC; nothing
// is stored, synced or sent. Known limit: a rejoin, a restart and a second player get a first drawing of their own.
// Bound to one session (the game's ZNet object, new for every world joined): asked with another session, or with none, it empties itself first; it is also
// emptied when that object goes (IndexBinding.ForgetOnLeave). At most `Most` buildings, the one drawn longest ago dropped first. Plain C#, no Unity; tests/R23Tests.cs.
using System;
using System.Collections.Generic;
using StorageStructures.Logic;

namespace StorageStructures.Display
{
    // What a building was last drawn with: its plan, what of its goods was sorted then, its re-sort clock, and the settings and goods it was drawn for.
    public sealed class KeptPlan
    {
        public SectionPlan Plan;
        public UnsortedStock Stock;
        public ResortClock Clock;
        public int Key, Map, Revision;
        public ulong Goods;

        // The first drawing after a load. The settings it was drawn for still hold: true, and the building goes on with the stock and the clock it had, as if the
        // player had stood there. The same goods: what waited still waits, what was sorted is sorted (`revision` = the new index's number for them). Other goods
        // (somebody was here): when they came is not known, so their wait is over now, and the usual rule says whether a sort is needed. Settings changed: false,
        // a sort now, as a flip of a setting does; Plan is the plan before it. In every case what is drawn is worked out from the goods that are there.
        public bool TakeOver(int key, int map, ulong goods, int revision, ref UnsortedStock stock, ref ResortClock clock)
        {
            if (key != Key || map != Map) return false;
            stock = Stock; clock = Clock;
            if (goods == Goods) clock.Renumber(Revision, revision); else clock.Overdue();
            Goods = goods; Revision = revision;
            return true;
        }
    }

    public sealed class PlanMemory<TId> where TId : IEquatable<TId>
    {
        public const int Most = 64;
        object session;
        readonly Dictionary<TId, LinkedListNode<(TId id, KeptPlan kept)>> byId = new Dictionary<TId, LinkedListNode<(TId, KeptPlan)>>();
        readonly LinkedList<(TId id, KeptPlan kept)> order = new LinkedList<(TId, KeptPlan)>();   // the last drawn first

        public int Count => byId.Count;
        public void Clear() { byId.Clear(); order.Clear(); session = null; }

        bool In(object now)
        {
            if (!ReferenceEquals(now, session)) { Clear(); session = now; }
            return now != null;
        }

        public KeptPlan Of(object now, TId id) => In(now) && byId.TryGetValue(id, out var n) ? n.Value.kept : null;

        // After a drawing. A building already known is written in place: nothing is allocated.
        public void Keep(object now, TId id, SectionPlan plan, UnsortedStock stock, ResortClock clock, int key, int map, ulong goods, int revision)
        {
            if (!In(now) || plan == null) return;
            if (byId.TryGetValue(id, out var n)) order.Remove(n);
            else
            {
                if (byId.Count >= Most) { byId.Remove(order.Last.Value.id); order.RemoveLast(); }
                byId[id] = n = new LinkedListNode<(TId, KeptPlan)>((id, new KeptPlan()));
            }
            order.AddFirst(n);
            var k = n.Value.kept;
            k.Plan = plan; k.Stock = stock; k.Clock = clock; k.Key = key; k.Map = map; k.Goods = goods; k.Revision = revision;
        }

        public void Forget(TId id) { if (byId.TryGetValue(id, out var n)) { byId.Remove(id); order.Remove(n); } }
    }

    public static class Goods
    {
        // The goods of an index as one number: every kind with its stacks, units and variant, whatever their order. Two stocks with one number by chance
        // lose nothing: the drawing then patches the remembered plan with what is really there.
        public static ulong Of(DisplayIndex idx)
        {
            ulong sum = 0;
            unchecked
            {
                foreach (var se in idx.Sections) foreach (var m in se.Models)
                {
                    ulong h = 14695981039346656037UL;
                    foreach (char c in m.Key) h = (h ^ c) * 1099511628211UL;
                    h = (h ^ (ulong)m.Stacks) * 1099511628211UL; h = (h ^ (ulong)m.Total) * 1099511628211UL; h = (h ^ (ulong)m.ShownVariant) * 1099511628211UL;
                    sum += h ^ (h >> 29);
                }
            }
            return sum;
        }
    }
}
