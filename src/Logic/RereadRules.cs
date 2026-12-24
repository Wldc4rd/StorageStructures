// r2, part B: the stored contents changed under an open window (WriteVerdict.Stale / EmptyOverFull on the owner). The game
// skips Container.Load while a container is in use, so without help every later change is refused for as long as the window is open.
// The rule: read the stored contents again, once, into the building; never retry the refused move; never write. WriteGuard's verdicts
// are not touched: the next click is judged by the same Decide on what was just read. Game side: src/Reread.cs.
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public enum RereadAct { None, Later, Load, TellOnly }

    // What a refusal under the open window gets this frame: nothing yet, the comparison, or the answer of the comparison just made.
    public enum RereadLook { Wait, Compare, Repeat }

    public struct RereadFacts
    {
        public WriteVerdict Verdict;   // the guard's answer now
        public bool Owner, WindowOpen; // this game owns the building; our window is on screen for it
        public bool MidChange;         // Container.m_loading: somebody is in the middle of a batch or a load
        public bool Readable;          // the stored bytes parse to their end (null, empty or cut-off bytes do not)
        public bool Unsaved;           // memory holds a change that was never stored (HasUnsaved)
        public double SinceLast;       // seconds since the last re-read of this building
    }

    public static class RereadRules
    {
        public const double EverySeconds = 1;

        public static bool Due(double sinceLast) => sinceLast >= EverySeconds;

        // r3: the comparison parses the stored and the held list, so it runs at most once a second per building. A refusal within
        // a second of a re-read waits (as before); one within a second of a comparison that ended without a re-read is told the same
        // sentence at once, without comparing again.
        public static RereadLook Look(double sinceReread, double sinceCompared)
            => !Due(sinceReread) ? RereadLook.Wait : !Due(sinceCompared) ? RereadLook.Repeat : RereadLook.Compare;

        // The Info line "were not read again": at most one per building per NoteEverySeconds, however often the player clicks.
        public const double NoteEverySeconds = 30;
        public static bool ShouldNote(WriteGuardState s, double now)
        {
            if (now - s.LastNote < NoteEverySeconds) return false;
            s.LastNote = now;
            return true;
        }

        // Only these two mean "the world moved on"; every other refusal has a cause a re-read does not remove.
        public static bool Recovers(WriteVerdict v) => v == WriteVerdict.Stale || v == WriteVerdict.EmptyOverFull;

        // At the refusal itself nothing is read: the caller may be half-way through the building's item list. The window does it in its
        // own next frame and says the sentence then. False = nobody will: say the sentence at once.
        public static bool Deferred(WriteVerdict v, bool owner, bool windowOpen) => Recovers(v) && owner && windowOpen;

        public static RereadAct Decide(RereadFacts f)
        {
            if (!Recovers(f.Verdict)) return RereadAct.None;
            if (!Due(f.SinceLast)) return RereadAct.Later;
            if (!f.Owner || !f.WindowOpen || f.MidChange || !f.Readable || f.Unsaved) return RereadAct.TellOnly;
            return RereadAct.Load;
        }

        // r3, after the load: what the player is told. A load that rebuilt fewer stacks than are stored (WriteGuardState.Partial:
        // this game lacks some of the items) shows only a part, and the guard refuses every change from now on: its own PartialLoad
        // sentence. "Shown again" only when the load brought the stored contents, and all of them.
        public static WriteVerdict VerdictAfterLoad(WriteVerdict cause, bool partial) => partial ? WriteVerdict.PartialLoad : cause;
        public static bool ShownAgain(bool broughtStored, bool partial) => broughtStored && !partial;

        // A game that does not own the building must not keep it marked in use: Container.SetInUse does nothing for a non-owner, and
        // while the mark stays Container.Load is skipped on this game, also after the window was closed.
        public static bool DropUse(bool owner, bool inUse) => !owner && inUse;

        public static bool Readable(byte[] items)
        {
            try { ItemBytes.Parse(items); return true; }
            catch (System.Exception) { return false; }
        }

        // Is something in memory at stake? The list as the game would write it holds neither the items of the bytes last loaded or saved
        // nor those stored now. More in memory: a deposit that was never stored, a re-read would lose it. Fewer: a take that was never
        // stored, a re-read would show the item again although the player has it. Then nothing is read.
        public static bool HasUnsaved(byte[] known, byte[] stored, byte[] memory) => !SameItems(known, memory) && !SameItems(stored, memory);

        // The same units of every item kind, quality, variant and maker. Places, durability and custom data are left out: other mods and
        // the game's own rounding change those without an item being at stake.
        public static bool SameItems(byte[] a, byte[] b)
        {
            var left = new Dictionary<(int, int, int, long), long>();
            Count(a, 1, left); Count(b, -1, left);
            foreach (var n in left.Values) if (n != 0) return false;
            return true;
        }

        static void Count(byte[] items, int sign, Dictionary<(int, int, int, long), long> into)
        {
            if (WriteGuard.StacksOf(items) == 0) return;
            foreach (var r in ItemBytes.Parse(items).Items)
            {
                var k = (r.PrefabHash, r.Quality, r.Variant, r.CrafterId);
                into.TryGetValue(k, out long n);
                into[k] = n + sign * r.Stack;
            }
        }
    }
}
