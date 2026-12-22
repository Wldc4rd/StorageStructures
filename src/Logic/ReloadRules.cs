// lag-r2. The pure rules around Container.Load on our buildings; tests/ReloadTests.cs.
namespace StorageStructures.Logic
{
    public static class ReloadRules
    {
        // Our prefix and postfix do nothing at all (today's code path exactly) unless one of the two client settings is on.
        public static bool Watch(bool logOn, bool skipOn) => logOn || skipOn;
        // Lag round 4: the same with the third client setting (One change notice per reload).
        public static bool Watch(bool logOn, bool skipOn, bool onceOn) => logOn || skipOn || onceOn;

        // Lag round 4: the per-stack change call is held back during a reload only with the setting on, the hook's private members
        // resolved, no failure of ours earlier in this session, and the two instructions in place in the game's method.
        // Anything else = the game's own behaviour.
        public static bool Once(bool setting, bool ready, bool faulted, bool installed) => setting && ready && !faulted && installed;

        // Skipping needs the setting, the hook's private members resolved, and no failure of ours earlier in this session.
        public static bool SkipOn(bool setting, bool ready, bool faulted) => setting && ready && !faulted;

        // Lag round 4, log only: how many per-stack calls the log says were held back for a load. Only a load that began a hold
        // reports the count (the counter is one for the whole game and belongs to the latest hold).
        public static int HeldBack(bool loadWasHeld, int withheld) => loadWasHeld && withheld > 0 ? withheld : 0;

        // lag-r3: the two timing subscribers (ReloadSplit marks) are added to a building's m_onChanged only when Log reloads is on
        // at the moment its state is made. Off = nothing new on the list: today's code path exactly.
        public static bool Markers(bool logOn) => logOn;

        // Byte-for-byte: same length and every byte equal. Never a hash. Two nulls are NOT the same (there is nothing to compare).
        public static bool SameBytes(byte[] a, byte[] b)
        {
            if (a == null || b == null) return false;
            if (ReferenceEquals(a, b)) return true;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }
    }
}

namespace StorageStructures.Logic
{
    public enum ReloadVerdict
    {
        Idle,       // the game's Load returns at once (revision not moved, or in use here): nothing to do, nothing to time
        Original,   // the game's own load runs
        Check,      // every cheap condition for a skip holds: the exact item-by-item check decides (ReloadCheck.SameAsStored)
    }

    // What one client remembers about one building between two loads.
    // `previous` = the array the last load THE GAME'S OWN CODE completed read (null = none: first load after Awake, a load that
    // threw part-way, a load that read no array, a load another mod replaced).
    // `touches` counts Inventory.m_onChanged; `settled` is its value when that load returned. They differ = something changed
    // this client's list since (its own moves, a batch under m_loading, anything that calls Inventory.Changed).
    public sealed class ReloadTrack
    {
        // A real load at least this often while revisions keep arriving: what a skip keeps from the earlier load and does not
        // compare (the item KIND's facts copied from its prefab, other than name, maximum stack and weight) is never older.
        public const double MaxAge = 300.0;

        byte[] previous;
        long touches, settled = -1;
        double loadedAt;

        public byte[] Previous => previous;
        public bool Touched => touches != settled;
        public long Mark => touches;

        // Subscribed to the inventory's m_onChanged.
        public void Touch() { touches++; }

        public ReloadVerdict Decide(bool skipOn, bool revisionMoved, bool inUse, bool loading, byte[] now, double time)
        {
            if (!revisionMoved || inUse) return ReloadVerdict.Idle;
            if (!skipOn) return ReloadVerdict.Original;
            if (loading) return ReloadVerdict.Original;                       // a batch or an unfinished load holds m_loading
            if (now == null || now.Length == 0) return ReloadVerdict.Original;
            if (Touched) return ReloadVerdict.Original;
            if (!(time - loadedAt < MaxAge)) return ReloadVerdict.Original;     // also a clock that went backwards or is not a number
            if (time < loadedAt) return ReloadVerdict.Original;
            if (!ReloadRules.SameBytes(previous, now)) return ReloadVerdict.Original;   // also "no previous load": null is never the same
            return ReloadVerdict.Check;
        }

        // The game's load is about to run: until it RETURNS there is no "previous load". A load that throws part-way never
        // reaches End (Harmony runs no postfix then), so it leaves none.
        public void Begin() { previous = null; }

        // The game's load returned; `read` = the array it read (null when it read none). Its own change calls are settled.
        public void End(byte[] read, double time) { previous = read; settled = touches; loadedAt = time; }

        // A skip told the subscribers once (`markBefore` = Mark just before that one call). Exactly one touch = ours: settled.
        // More than one = a subscriber changed the list in answer: left touched, so the next revision is a real load.
        public void Skipped(long markBefore) { if (touches == markBefore + 1) settled = touches; }
    }
}
