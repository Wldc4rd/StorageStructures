// THE RE-SORT TIMER, as pure logic (no Unity; tests/R14Tests.cs). The units of a building are re-arranged into their families at most once an interval,
// and only when that is of use: something waits outside its sorted place, or the plan has become scattered (UnitFamilies), or goods left and racks stand that are not needed any more (Spare), or the middle racks are in use and the contents moved. The interval is cut out of the
// WORLD's time, the same number on every player's game: slot = time / interval. The clock remembers when it FIRST saw contents it has not sorted; they are
// sorted at the end of that slot, never in the second they came in. So players who were in one building when the goods came in see them sorted at the same
// moment; one who walks in later sees them sorted from his first look (he has no earlier plan). Between two re-sorts a deposit moves no unit (RestructureRule.Patch).
// Checked in the presenter's existing once-a-second pass: Look compares two whole numbers; the scatter measure and the count of racks are taken at most once a slot, after a change.
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageStructures.Logic
{
    public sealed class ResortClock
    {
        public const int DefaultMinutes = 5, MaxMinutes = 240;

        double first = double.NaN;   // the world time at which contents not yet sorted were first seen; NaN = none seen
        int revision = -1;           // the contents at the last sort, or at the last slot start at which there was no need

        public static double Slot(double worldSeconds, int minutes) => minutes <= 0 ? 0.0 : Math.Floor(worldSeconds / (60.0 * minutes));

        // Whether this pass has to ask Needed: the slot in which unsorted contents were first seen is over. Minutes 0 = never. The first look at moved
        // contents starts their wait (asking again changes nothing); a world clock set back starts it again.
        public bool Look(double now, int minutes, int contents)
        {
            if (contents == revision) return false;
            if (!(now >= first)) first = now;
            return minutes > 0 && Slot(now, minutes) > Slot(first, minutes);
        }

        public static bool Needed(bool waiting, bool scattered) => waiting || scattered;
        public static bool Scattered(SectionPlan plan)
        {
            if (plan == null) return false;
            var runs = UnitFamilies.Runs(plan); int n = 0; foreach (var r in runs.Values) n += r;
            return n > runs.Count + SectionPacker.RegroupOver;
        }

        // GOODS THAT LEFT. Racks that stand for more than what is left needs: taken out, goods leave their racks standing empty (Patch moves no unit), and an empty rack is neither a thing that
        // waits nor a free place, so nothing asked for a sort: 20 weapons out of a building, 13 racks empty, and the cabinets outside stayed there. Counted as the packer counts its need, for the
        // kinds and stacks the racks of a sort still show; plain shelves are not racks. True also when half of every rack is empty and fewer would do.
        public static bool Spare(SectionPlan plan)
        {
            if (plan == null) return false;
            foreach (var g in plan.Units.Where(u => !u.Strip && u.SpecId != SectionCatalogue.Generic).GroupBy(u => u.SpecId))
            {
                var kinds = new HashSet<string>(StringComparer.Ordinal); int stacks = 0, units = 0;
                foreach (var u in g) { units++; foreach (var c in u.Cells) { kinds.Add(c.Key); stacks += c.Stacks; } }
                if (units > SectionPacker.Units(SectionCatalogue.Get(g.Key), kinds.Count, stacks, Math.Max(1, plan.Density))) return true;
            }
            return false;
        }

        // The decision of one pass over the plan as patched for the present contents: true = pack afresh over it now. A slot start without a need is used up too.
        public bool Sort(double now, int minutes, int contents, SectionPlan patched)
        {
            if (!Look(now, minutes, contents)) return false;
            bool need = Needed(patched != null && patched.Waiting, Scattered(patched)) || Spare(patched) || SectionPacker.OutNeedless(patched) || (patched != null && patched.Middle != MiddleUse.Any && patched.SectionsUsed(true) > 0);   // the middle racks stand: perhaps they need not any more
            Done(now, contents);
            return need;
        }

        // The same contents under another number (the building loaded again, its index counts from the start): sorted stays sorted, waiting goes on waiting.
        public void Renumber(int was, int now) { revision = revision == was ? now : -1; }

        // Contents that came in at an unknown time: their slot is over (with minutes 0 still never).
        public void Overdue() { first = double.NegativeInfinity; revision = -1; }

        // The units were sorted now, or this slot was looked at and nothing needed it.
        public void Done(double now, int contents) { first = double.NaN; revision = contents; }
    }
}
