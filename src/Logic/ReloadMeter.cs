// lag-r2 step 1 (P5 of the perf-r1 diagnosis): what one client can measure alone. Pure; tests/ReloadTests.cs.
// One meter per loaded building. Every real Container.Load of ours is recorded with its time, the size of the item data it read
// and the stacks it left; every load skipped by step 2 is counted with the time its check took. A window opens at the first
// event; ONE line is due at the first look made Period seconds or more after the window opened, and only when the window holds
// an event, so a building nobody touches writes nothing. The look is made by the game itself once a second per loaded building
// (Container.CheckForChanges -> Load, decomp/Container.cs:98, 154-156), so there is no timer of ours.
using System.Globalization;

namespace StorageStructures.Logic
{
    public sealed class ReloadMeter
    {
        public const double Period = 10.0;

        public int Loads, Same, Skipped, Stacks, Refused;
        public string Why;   // why the latest same-bytes reload was NOT skipped by the exact check (step 2), in plain words
        public double SlowestMs, SlowestCheckMs;
        public long Bytes;
        double opened = -1;
        // lag-r3, log only: how the SLOWEST load of the window split (null = no split taken), our two other Load postfixes' time on
        // that load, and the slowest after-load display pass seen in the window (the index refresh and the shelf pass, client only).
        public ReloadSplit SlowestSplit;
        public double SlowestRowsMs, SlowestStampMs, SlowestIndexMs, SlowestShelvesMs;
        bool lastWasSlowest;   // the latest load is the window's slowest: our other postfixes' marks, which come after, belong to it

        public bool Open => opened >= 0;

        void Start(double now) { if (opened < 0) opened = now; }

        // A real load (the game's own code ran): `same` = the item bytes equalled the ones the previous load read.
        public void Load(double now, double ms, long bytes, int stacks, bool same) => Load(now, ms, bytes, stacks, same, null, 0, 0);

        // lag-r3: `split` = the marks taken around this load (frozen), `rowsMs`/`stampMs` = our two other Load postfixes on it.
        public void Load(double now, double ms, long bytes, int stacks, bool same, ReloadSplit split, double rowsMs, double stampMs)
        {
            Start(now);
            Loads++;
            if (same) Same++;
            lastWasSlowest = ms > SlowestMs || Loads == 1;
            if (lastWasSlowest) { SlowestMs = ms; SlowestSplit = split; SlowestRowsMs = rowsMs; SlowestStampMs = stampMs; }
            Bytes = bytes; Stacks = stacks;
        }

        // lag-r3: our two other Container.Load postfixes (Warehouse.ApplyRows, Resilience LoadStamp) run AFTER the hook's postfix, so
        // they report their time here, and it is kept when the load they followed is the window's slowest.
        public void PostfixRows(double ms) { if (lastWasSlowest) SlowestRowsMs = ms; }
        public void PostfixStamp(double ms) { if (lastWasSlowest) SlowestStampMs = ms; }

        // lag-r3: one after-load display pass on this client (ShelfPresenter.Check: the index read, then the shelf plan and rebuild).
        // Kept only while a window is open (a load or skip in the last 10 s): "after a load"; a pass at any other time is not this
        // meter's business and writes nothing.
        public void Display(double now, double indexMs, double shelvesMs)
        {
            if (opened < 0) return;
            if (indexMs > SlowestIndexMs) SlowestIndexMs = indexMs;
            if (shelvesMs > SlowestShelvesMs) SlowestShelvesMs = shelvesMs;
        }

        // A load skipped by step 2; `checkMs` = what deciding it cost.
        public void Skip(double now, double checkMs, long bytes, int stacks)
        {
            Start(now);
            Skipped++;
            if (checkMs > SlowestCheckMs) SlowestCheckMs = checkMs;
            Bytes = bytes; Stacks = stacks;
        }

        // The exact check refused a reload whose bytes were the same (it then ran as a real load, counted by Load as usual).
        public void Refuse(double now, string why)
        {
            Start(now);
            Refused++;
            Why = why;
        }

        // Null when no line is due; otherwise the line, and the window is closed and emptied.
        public string Due(double now, string building)
        {
            if (opened < 0 || now - opened < Period) return null;
            if (Loads == 0 && Skipped == 0) { opened = -1; return null; }
            string line = Line(building, now - opened);
            Loads = Same = Skipped = Stacks = Refused = 0; SlowestMs = SlowestCheckMs = 0; Bytes = 0; opened = -1;   // Why is only read while Refused > 0, and Refuse always sets it
            SlowestSplit = null; SlowestRowsMs = SlowestStampMs = SlowestIndexMs = SlowestShelvesMs = 0; lastWasSlowest = false;
            return line;
        }

        static string N(long n) => n.ToString("N0", CultureInfo.InvariantCulture);

        string Line(string building, double seconds)
        {
            var c = CultureInfo.InvariantCulture;
            string s = building + ": " + N(Loads) + (Loads == 1 ? " reload" : " reloads") + " in " + System.Math.Round(seconds).ToString("0", c) + " s";
            if (Loads > 0) s += " (" + N(Same) + " brought the same items), slowest " + SlowestMs.ToString(SlowestMs < 10 ? "0.0" : "0", c) + " ms";
            s += ", " + N(Bytes) + " B, " + N(Stacks) + (Stacks == 1 ? " stack" : " stacks") + "; " + N(Skipped) + " identical skipped";
            if (Skipped > 0) s += " (slowest check " + SlowestCheckMs.ToString("0.0", c) + " ms)";
            if (Refused > 0) s += "; " + N(Refused) + " with the same bytes not skipped (" + (Why ?? "no reason given") + ")";
            // lag-r3 (only when the hook took marks, i.e. Log reloads was on when the building's state was made)
            if (SlowestSplit != null) s += "; slowest reload: " + SlowestSplit.Text() + "; our other postfixes " + SlowestRowsMs.ToString("0.0", c) + "+" + SlowestStampMs.ToString("0.0", c) + " ms";
            if (SlowestIndexMs > 0 || SlowestShelvesMs > 0) s += "; after a load, slowest display pass: index " + SlowestIndexMs.ToString("0.0", c) + " ms, shelves " + SlowestShelvesMs.ToString("0.0", c) + " ms";
            return s;
        }
    }
}
