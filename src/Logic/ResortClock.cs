// THE RE-SORT TIMER, as pure logic (no Unity; tests/R14Tests.cs). The units of a building are re-arranged into their families at most once an interval,
// and only when that is of use: something waits outside its sorted place, or the plan has become scattered (UnitFamilies), or the middle racks are in use and the contents moved. The interval is cut out of the
// WORLD's time, the same number on every player's game: slot = time / interval. The clock remembers when it FIRST saw contents it has not sorted; they are
// sorted at the end of that slot, never in the second they came in. So players who were in one building when the goods came in see them sorted at the same
// moment; one who walks in later sees them sorted from his first look (he has no earlier plan). Between two re-sorts a deposit moves no unit (RestructureRule.Patch).
// Checked in the presenter's existing once-a-second pass: Look compares two whole numbers; the scatter measure is taken at most once a slot, after a change.
using System;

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

        // The decision of one pass over the plan as patched for the present contents: true = pack afresh over it now. A slot start without a need is used up too.
        public bool Sort(double now, int minutes, int contents, SectionPlan patched)
        {
            if (!Look(now, minutes, contents)) return false;
            bool need = Needed(patched != null && patched.Waiting, Scattered(patched)) || (patched != null && patched.Middle != MiddleUse.Any && patched.SectionsUsed(true) > 0);   // the middle racks stand: perhaps they need not any more
            Done(now, contents);
            return need;
        }

        // The units were sorted now, or this slot was looked at and nothing needed it.
        public void Done(double now, int contents) { first = double.NaN; revision = contents; }
    }
}
