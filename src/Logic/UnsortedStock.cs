// WHAT CAME IN SINCE THE LAST RE-SORT, as pure logic (no Unity; tests/R14Tests.cs). Display only: the stored items are read, never touched. The stock at the
// last re-sort is remembered per kind (stacks and units); what is there above it is unsorted. A kind taken out lowers its remembered stock, so what is put
// back later is new again. Nothing of this is saved: a building seen for the first time is sorted as it stands.
using System;
using System.Collections.Generic;

namespace StorageStructures.Display
{
    public sealed class UnsortedStock
    {
        readonly Dictionary<string, (int stacks, long units)> sorted = new Dictionary<string, (int, long)>(StringComparer.Ordinal);

        // Nothing was there at the last sort (an empty building, or contents not read yet): whatever comes is sorted at once, never held.
        public bool None => sorted.Count == 0;

        public void Sorted(DisplayIndex idx)
        {
            sorted.Clear();
            foreach (var se in idx.Sections) foreach (var m in se.Models) sorted[m.Key] = (m.Stacks, m.Total);
        }

        // Taken out since: the remembered stock never stays above what is there.
        public void Lower(DisplayIndex idx)
        {
            var now = new Dictionary<string, (int stacks, long units)>(StringComparer.Ordinal);
            foreach (var se in idx.Sections) foreach (var m in se.Models) now[m.Key] = (m.Stacks, m.Total);
            foreach (var k in new List<string>(sorted.Keys))
            {
                if (!now.TryGetValue(k, out var n)) { sorted.Remove(k); continue; }
                var s = sorted[k]; sorted[k] = (Math.Min(s.stacks, n.stacks), Math.Min(s.units, n.units));
            }
        }

        // The unsorted part of a kind: stacks (at least one while there are units) and units; nothing = (0, 0).
        public (int stacks, long units) Of(ModelEntry m)
        {
            sorted.TryGetValue(m.Key, out var s); long units = m.Total - s.units;
            return units <= 0 ? (0, 0L) : (Math.Max(1, m.Stacks - s.stacks), units);
        }

        // The index of the SORTED part: every kind less its unsorted stock, for those kinds `apart` says are shown in the holding place.
        public DisplayIndex SortedPart(DisplayIndex idx, Func<ModelEntry, bool> apart)
            => idx.Less(m =>
            {
                var u = Of(m); if (u.units <= 0 || !apart(m)) return (0, 0L);
                sorted.TryGetValue(m.Key, out var s);
                return (m.Stacks - Math.Min(s.stacks, m.Stacks), u.units);
            });
    }
}
