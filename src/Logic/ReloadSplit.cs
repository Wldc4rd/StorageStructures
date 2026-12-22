// lag-r3 (0.9.4 test file). LOG ONLY: how the time of ONE game Container.Load on one of our buildings splits, from the
// marks our own code can take without patching anything of the game's or another mod's:
//   Begin      = the end of our prefix (T0 of the existing stopwatch, src/Reload.cs)
//   ChainStart = our FIRST subscriber on Inventory.m_onChanged ran (prepended with Delegate.Combine, the game's idiom at
//                decomp/Container.cs:71): the start of the subscriber chain for one Inventory.Changed()
//   ChainEnd   = our LAST subscriber ran (appended): the end of that chain, as far as subscribers present when ours were added go
//   End        = our Priority.First postfix
// So: BeforeFirst = the game's rebuild until the first Changed() (with ONE call at the end, that is the whole rebuild);
// Subscribers = the sum over all chains (the game's OnContainerChanged, every mod's patch on it, every other subscriber between our
// two marks, our own flag-setters); Between = from each chain's end to the next chain's start (the per-stack rebuild, Instantiate +
// ItemDrop.Awake and its patches, AddItem and its patches, PLUS Changed()'s own work before m_onChanged: UpdateTotalWeight and any
// patch on Inventory.Changed; the two cannot be told apart without patching the game's Inventory.Load or Inventory.Changed, which
// this file does not do); AfterLast = after the last chain (UpdateRows, the return). Pure; tests/ReloadSplitTests.cs.
using System.Globalization;

namespace StorageStructures.Logic
{
    public sealed class ReloadSplit
    {
        double t0, lastEnd, firstStart = -1, lastStart = -1;
        bool open, inChain;
        public int Changed, Odd;
        public int HeldBack;   // lag round 4: per-stack change calls NOT raised during this load (0 = none were held back)
        public double BeforeFirstMs, SubscribersMs, BetweenMs, AfterLastMs, TotalMs;
        public bool Open => open;

        public void Begin(double nowMs)
        {
            t0 = nowMs; lastEnd = nowMs; firstStart = lastStart = -1;
            open = true; inChain = false;
            Changed = Odd = 0; HeldBack = 0;
            BeforeFirstMs = SubscribersMs = BetweenMs = AfterLastMs = TotalMs = 0;
        }

        public void ChainStart(double nowMs)
        {
            if (!open) return;
            if (inChain) Odd++;                          // a start with no end before it
            inChain = true;
            lastStart = nowMs;
            if (firstStart < 0) { firstStart = nowMs; BeforeFirstMs = nowMs - t0; }
            else BetweenMs += nowMs - lastEnd;
        }

        public void ChainEnd(double nowMs)
        {
            if (!open) return;
            Changed++;
            if (!inChain) { Odd++; lastEnd = nowMs; return; }   // an end with no start: counted, not timed
            inChain = false;
            SubscribersMs += nowMs - lastStart;
            lastEnd = nowMs;
        }

        public void End(double nowMs)
        {
            if (!open) return;
            open = false;
            if (inChain) { Odd++; inChain = false; lastEnd = nowMs; }
            TotalMs = nowMs - t0;
            if (firstStart < 0) BeforeFirstMs = TotalMs;         // no change call at all
            else AfterLastMs = nowMs - lastEnd;
        }

        // A frozen copy for the meter (the live object is reused for the next load).
        public ReloadSplit Snapshot() => (ReloadSplit)MemberwiseClone();

        static string N(double ms) => ms.ToString("N0", CultureInfo.InvariantCulture);   // whole milliseconds: these are the big numbers
        static string C(int n) => n.ToString("N0", CultureInfo.InvariantCulture);

        public string Text()
        {
            string s = C(Changed) + (Changed == 1 ? " change call" : " change calls")
                     + (HeldBack > 0 ? " (" + C(HeldBack) + (HeldBack == 1 ? " per-stack call held back)" : " per-stack calls held back)") : "")
                     + "; game rebuild " + N(BeforeFirstMs) + " ms before the first call, "
                     + N(SubscribersMs) + " ms in subscribers, ";
            if (Changed > 1) s += N(BetweenMs) + " ms between calls (per-stack rebuild + Changed's own work, not separable without patching the game), ";
            s += N(AfterLastMs) + " ms after the last";
            if (Odd > 0) s += "; " + C(Odd) + (Odd == 1 ? " unpaired mark" : " unpaired marks");
            return s;
        }
    }
}
