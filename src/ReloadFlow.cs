// lag-r2: what happens around one call of the game's Container.Load on one of our buildings, written against a small
// interface so tests/ReloadSkipTests.cs drives the SAME code the Harmony hook runs (src/Reload.cs only adapts the game's objects).
// Game types only; no Unity call.
using System;
using System.Collections.Generic;
using StorageStructures.Logic;

namespace StorageStructures
{
    // One building as the game holds it on this client. Line numbers: decomp/Container.cs.
    public interface IReloadHost
    {
        uint Revision { get; }                 // the record's DataRevision (:481)
        uint LastRevision { get; set; }        // Container.m_lastRevision (:62, :489)
        bool InUse { get; }                    // Container.m_inUse (:485)
        bool Loading { get; set; }             // Container.m_loading (:496-498); stops OnContainerChanged saving (:464)
        byte[] StoredItems();                  // the record's item bytes (:490)
        IList<ItemDrop.ItemData> Held { get; } // this client's list (Inventory.GetAllItems: the live list)
        int Width { get; }
        ItemDrop.ItemData.SharedData PrefabOf(ItemDrop.ItemData item, int hash);   // see ReloadCheck.SameAsStored
        string NameOf(ItemDrop.ItemData item);  // lag-r3, log only: the item's PREFAB name (m_dropPrefab.name), never a crafter's
        void RaiseChanged();                   // Inventory.Changed(): total weight, then m_onChanged (decomp/Inventory.cs:1107-1127)
        void UpdateRows();                     // Container.UpdateRows (:188-200)
        object ChangeKey { get; }              // lag round 4: the Inventory object itself (what the game's AddItem passes as `this`)
    }

    public enum ReloadStep
    {
        Idle,          // the game's load returns at once; not a load
        Load,          // the game's load runs and is timed
        LoadUntimed,   // the game's load runs on no array (null: it keeps the list; empty: it throws)
        Skipped,       // done here; the game's load must NOT run and the result is true
    }

    public static class ReloadFlow
    {
        // Before the game's load. `fault` = an exception caught while skipping; everything was put back and the game's load runs.
        public static ReloadStep Before(IReloadHost h, ReloadTrack track, ReloadMeter meter, bool logOn, bool skipOn, double now, Func<double> clockMs,
            out byte[] bytes, out bool same, out Exception fault)
            => Before(h, track, meter, logOn, skipOn, false, now, clockMs, out bytes, out same, out fault);

        // Lag round 4: `onceOn` = hold back the per-stack change call during the game's load that follows (Logic/ChangeHold.cs).
        // The hold begins ONLY when the game's load will really run on a non-empty array (ReloadStep.Load): never on an idle call,
        // a skip, a null or empty array, or a call in which a skip of ours just failed. Whoever calls this with onceOn must call Finally when the game's load is over.
        public static ReloadStep Before(IReloadHost h, ReloadTrack track, ReloadMeter meter, bool logOn, bool skipOn, bool onceOn, double now, Func<double> clockMs,
            out byte[] bytes, out bool same, out Exception fault)
        {
            var step = BeforeCore(h, track, meter, logOn, skipOn, now, clockMs, out bytes, out same, out fault);
            if (onceOn && step == ReloadStep.Load && fault == null) ChangeHold.Begin(h.ChangeKey, () => h.Loading);
            return step;
        }

        // After the game's Container.Load, however it ended (returned, threw, replaced by another mod's prefix): no hold is left on
        // this building's inventory. Another building's hold is not touched.
        public static void Finally(object changeKey) => ChangeHold.End(changeKey);

        static ReloadStep BeforeCore(IReloadHost h, ReloadTrack track, ReloadMeter meter, bool logOn, bool skipOn, double now, Func<double> clockMs,
            out byte[] bytes, out bool same, out Exception fault)
        {
            same = false; fault = null;
            bool moved = h.Revision != h.LastRevision, inUse = h.InUse;
            bytes = moved && !inUse ? h.StoredItems() : null;            // the read the game itself makes next
            var verdict = track.Decide(skipOn, moved, inUse, h.Loading, bytes, now);
            if (verdict == ReloadVerdict.Idle) return ReloadStep.Idle;
            if (verdict == ReloadVerdict.Check && TrySkip(h, track, meter, logOn, now, clockMs, bytes, out fault)) return ReloadStep.Skipped;
            same = ReloadRules.SameBytes(track.Previous, bytes);
            track.Begin();
            return bytes == null || bytes.Length == 0 ? ReloadStep.LoadUntimed : ReloadStep.Load;
        }

        // The skip. True = done. False = nothing is different from before the call, and the game's load runs.
        static bool TrySkip(IReloadHost h, ReloadTrack track, ReloadMeter meter, bool logOn, double now, Func<double> clockMs, byte[] bytes, out Exception fault)
        {
            fault = null;
            double t0 = clockMs();
            if (!ReloadCheck.SameAsStored(h.Held, bytes, h.Width, h.PrefabOf, out string why))
            {
                // The log then says why a same-bytes reload still ran in full; lag-r3: with what refused and how many (log only, the
                // verdict above is already given).
                if (logOn) meter.Refuse(now, ReloadCheck.Explain(h.Held, bytes, h.Width, h.PrefabOf, h.NameOf, why));
                return false;
            }
            uint before = h.LastRevision;
            bool was = h.Loading;
            try
            {
                h.LastRevision = h.Revision;                             // :489
                long mark = track.Mark;
                h.Loading = true;                                        // :496
                try { h.RaiseChanged(); }                                // the one Changed() that ends Inventory.Load (Inventory.cs:888)
                finally { h.Loading = was; }                             // :498
                track.Skipped(mark);
                h.UpdateRows();                                          // :499
            }
            catch (Exception e)
            {
                h.LastRevision = before;                                 // as if we had not been here
                fault = e;
                return false;
            }
            if (logOn) meter.Skip(now, clockMs() - t0, bytes.Length, h.Held.Count);
            return true;
        }

        // After the game's load RETURNED (never called when it threw). `ran` = the game's own code ran and returned true.
        public static void After(ReloadTrack track, ReloadMeter meter, bool logOn, double now, double ms, byte[] bytes, bool same, bool ran, int stacks)
            => After(track, meter, logOn, now, ms, bytes, same, ran, stacks, null, 0, 0);

        // lag-r3: `split` = the marks around this load (null when none were taken), `rowsMs`/`stampMs` = our two other Load postfixes'
        // time on the PREVIOUS load of this building (they run after this postfix; see src/Reload.cs). Log only.
        public static void After(ReloadTrack track, ReloadMeter meter, bool logOn, double now, double ms, byte[] bytes, bool same, bool ran, int stacks, ReloadSplit split, double rowsMs, double stampMs)
        {
            track.End(ran ? bytes : null, now);
            if (logOn && ran) meter.Load(now, ms, bytes.Length, stacks, same, split, rowsMs, stampMs);
        }
    }
}
