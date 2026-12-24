// The owner-side write guard of a building's contents, as plain C# (tests/WriteGuardTests.cs). The game side (src/WriteGuardHooks.cs)
// keeps one WriteGuardState per building instance and asks Decide before Container.Save writes the `items` bytes and before any add
// or remove on the building's inventory. A refusal keeps the bytes in the world as they are and changes nothing in memory, so a
// caller that moves only what the inventory accepted leaves the items where they were.
// Facts the rule needs, all read on the owner: has a Container.Load completed on this instance; the `items` bytes now in the
// world and the ones this instance last loaded or saved (the game puts a new array in the world on every write and every received
// revision, so a different array with different content means someone wrote since this instance read it); how many stacks each
// holds; the inventory's width and height against the building's width and its granted rows.
namespace StorageStructures.Logic
{
    public enum WriteVerdict { Ok, NotLoaded, EmptyOverFull, Stale, WrongWidth, TooFewRows, PartialLoad, ItemCheckPending, ItemSetMismatch }

    public sealed class WriteGuardState
    {
        public bool Loaded;          // a Container.Load ran to its end on this instance
        public bool InLoad;          // Container.Load is filling the inventory right now (its own adds are allowed)
        public byte[] Known;         // the `items` bytes this instance last loaded or saved (null = none in the world then); meaningful
                                     // only while Loaded: Loaded is set by a completed load, which also sets Known, and nothing sets
                                     // Loaded without it (tests walk every sequence of transitions), so no separate "known" flag exists
        public double LastWarn = double.MinValue, LastMessage = double.MinValue;   // throttles, in seconds of game time
        public WriteVerdict LastWarned = WriteVerdict.Ok;
        public bool MapRepaired;     // the inventory -> building map was found wrong for this instance and repaired (logged once)
        public bool Partial;         // the last completed load rebuilt FEWER stacks than the stored header counts (this game lacks items)
        public int StoredStacks, LoadedStacks;   // the counts of that load, for the messages
        public WriteVerdict RereadFor = WriteVerdict.Ok;   // r2: a refusal the open window still has to answer with a re-read (Ok = none)
        public double LastReread = double.MinValue;        // seconds of real time
        public double LastCompared = double.MinValue, LastNote = double.MinValue;   // r3: the last costly comparison, the last "were not read again" log line; no verdict reads them
    }

    public sealed class WriteFacts
    {
        public byte[] Stored;        // the `items` bytes in the world now (null = none)
        public int MemoryStacks;     // stacks in the inventory about to be written (or changed)
        public int Width, Height;    // the inventory's size
        public int ExpectedWidth;    // the building's width (fixed)
        public int MinRows;          // rows granted by the stored tier and rows keys
        public ItemSetStatus ItemSet = ItemSetStatus.NotChecked;   // safe-r3: this machine's standing in the join-time item-type check
        public int ItemSetMissing;   // item types the server has and this machine lacks (from the last answer)
    }

    public static class WriteGuard
    {
        public const string PlayerMessage = "Nothing was stored or taken: this building has not finished loading. Step back, then open it again.";
        public const double WarnEverySeconds = 30, MessageEverySeconds = 5;

        // Stacks in an `items` array without parsing it (int32 version, uint16 count: Inventory.Save, game code).
        public static int StacksOf(byte[] items) => items != null && items.Length >= 6 ? items[4] | (items[5] << 8) : 0;

        public static bool SameBytes(byte[] a, byte[] b) => ReferenceEquals(a, b) || Journal.Same(a, b);

        // The world holds a new array with the content this instance knows (a re-sent revision): remember that array, so later
        // checks compare by reference instead of byte by byte.
        public static void Refresh(WriteGuardState s, byte[] stored)
        {
            if (s != null && s.Loaded && !ReferenceEquals(s.Known, stored) && Journal.Same(s.Known, stored)) s.Known = stored;
        }

        // Checked in this order; the first that applies is the answer.
        public static WriteVerdict Decide(WriteGuardState s, WriteFacts f)
        {
            if (s == null || !s.Loaded) return WriteVerdict.NotLoaded;
            var j = ItemSetVerdictOf(f.ItemSet);
            if (j != WriteVerdict.Ok) return j;
            if (s.Partial) return WriteVerdict.PartialLoad;
            bool known = SameBytes(f.Stored, s.Known);
            if (!known && f.MemoryStacks == 0 && StacksOf(f.Stored) > 0) return WriteVerdict.EmptyOverFull;
            if (!known) return WriteVerdict.Stale;
            if (f.Width != f.ExpectedWidth) return WriteVerdict.WrongWidth;
            if (f.Height < f.MinRows) return WriteVerdict.TooFewRows;
            return WriteVerdict.Ok;
        }

        // An add or remove on the inventory: the game's own Load filling it is always allowed. On a machine that is not the owner
        // nothing is saved and the world moves under it all the time, so only "never loaded" is refused there; the owner's own
        // guard decides any write that a routed request causes.
        public static WriteVerdict DecideChange(WriteGuardState s, WriteFacts f, bool owner)
        {
            if (s != null && s.InLoad) return WriteVerdict.Ok;
            if (!owner) return s == null || !s.Loaded ? WriteVerdict.NotLoaded : ItemSetVerdictOf(f.ItemSet) != WriteVerdict.Ok ? ItemSetVerdictOf(f.ItemSet) : s.Partial ? WriteVerdict.PartialLoad : WriteVerdict.Ok;
            return Decide(s, f);
        }

        // safe-r3: this machine's standing in the join-time item-type check (Logic/ItemSet.cs) gates every write and change of every
        // building, right after NotLoaded: Unknown = the server has not answered yet (fail closed, bounded by ItemCheck.GiveUpSeconds);
        // Mismatch = this game lacks item types the server has (a save would drop their stacks). Clean and NotChecked gate nothing;
        // guard E (per-building partial load) stays as the second line.
        public static WriteVerdict ItemSetVerdictOf(ItemSetStatus status)
            => status == ItemSetStatus.Unknown ? WriteVerdict.ItemCheckPending : status == ItemSetStatus.Mismatch ? WriteVerdict.ItemSetMismatch : WriteVerdict.Ok;

        // Container.Load: before it runs (returns the state to restore if it turns out to load nothing), after it returned.
        public static bool LoadStarting(WriteGuardState s) { bool was = s.Loaded; s.InLoad = true; return was; }
        // memoryStacks: what the inventory holds when the load returned. Fewer than the header of the bytes counts = stacks the game
        // dropped (an item prefab this machine lacks, ItemDrop.ItemData.Load / Inventory.Load game code): PARTIAL, every write and
        // change refused until a later load brings them all.
        public static void LoadEnded(WriteGuardState s, bool loaded, bool wasLoaded, byte[] storedNow, int memoryStacks)
        {
            s.InLoad = false;
            if (loaded)
            {
                s.Loaded = true; s.Known = storedNow;
                s.StoredStacks = StacksOf(storedNow); s.LoadedStacks = memoryStacks;
                s.Partial = memoryStacks < s.StoredStacks;
            }
            else s.Loaded = wasLoaded;
        }
        // Container.Load threw: what is in memory is not what is stored.
        public static void LoadFailed(WriteGuardState s) { s.InLoad = false; s.Loaded = false; s.Partial = false; }
        // Container.Save ended. Only a save that RAN makes memory and world agree; after a refused one the world's bytes stay
        // unknown to this instance, so the next attempt is refused for the same reason (the guard never opens itself).
        public static void SaveEnded(WriteGuardState s, bool wrote, byte[] storedNow) { if (wrote) s.Known = storedNow; }

        public static string Reason(WriteVerdict v, WriteFacts f) => Reason(v, f, null);
        public static string Reason(WriteVerdict v, WriteFacts f, WriteGuardState s)
        {
            switch (v)
            {
                case WriteVerdict.ItemCheckPending: return "the server has not answered this game's item-type check yet (writes wait for a clean answer)";
                case WriteVerdict.ItemSetMismatch: return $"this game is missing {f?.ItemSetMissing ?? 0} item type(s) the server has (a mod or item set differs; see the item-type check warning)";
                case WriteVerdict.PartialLoad: return $"this game loaded only {s?.LoadedStacks ?? 0} of the {s?.StoredStacks ?? 0} stored stacks: this game is missing items other players' games have (mod set differs)";
                case WriteVerdict.NotLoaded: return "its contents were never loaded on this machine";
                case WriteVerdict.EmptyOverFull: return $"it would replace {StacksOf(f.Stored)} stored stacks with none (not loaded since they were written)";
                case WriteVerdict.Stale: return $"the stored contents ({StacksOf(f.Stored)} stacks) changed since this machine loaded them ({f.MemoryStacks} in memory)";
                case WriteVerdict.WrongWidth: return $"its inventory is {f.Width} wide, the building is {f.ExpectedWidth}";
                case WriteVerdict.TooFewRows: return $"its inventory has {f.Height} rows, the building's level grants {f.MinRows}";
                default: return "ok";
            }
        }

        // One Warning per building per reason per WarnEverySeconds.
        public static bool ShouldWarn(WriteGuardState s, WriteVerdict v, double now)
        {
            if (v == WriteVerdict.Ok) return false;
            if (v == s.LastWarned && now - s.LastWarn < WarnEverySeconds) return false;
            s.LastWarned = v; s.LastWarn = now;
            return true;
        }

        public const string PartialMessage = "Nothing was stored or taken: your game is missing some items kept in this building (a mod or item set differs), so it is read-only for you.";
        // r2: the stored contents changed since they were loaded (Stale, EmptyOverFull); with and without a re-read.
        public const string ChangedShownMessage = "Nothing was stored or taken: this building's contents changed. They are shown again now.";
        public const string ChangedReopenMessage = "Nothing was stored or taken: this building's contents changed. Close it and open it again.";
        // r3: the load did finish, but the inventory's width or rows are not the building's (WrongWidth, TooFewRows).
        public const string SizeMessage = "Nothing was stored or taken: this building's size does not match its level in your game. Step back, then open it again.";
        public static string MessageFor(WriteVerdict v, bool shownAgain = false) => RereadRules.Recovers(v) ? (shownAgain ? ChangedShownMessage : ChangedReopenMessage) : v == WriteVerdict.PartialLoad ? PartialMessage : v == WriteVerdict.ItemSetMismatch ? ItemCheck.ClientCentre : v == WriteVerdict.ItemCheckPending ? ItemCheck.PendingCentre : v == WriteVerdict.WrongWidth || v == WriteVerdict.TooFewRows ? SizeMessage : PlayerMessage;

        public static bool ShouldTell(WriteGuardState s, double now)
        {
            if (now - s.LastMessage < MessageEverySeconds) return false;
            s.LastMessage = now;
            return true;
        }

        // A building whose contents are not loaded may hold items: removal and damage rules treat it as holding.
        public static bool MayHold(WriteGuardState s, int memoryStacks) => memoryStacks > 0 || s == null || !s.Loaded || s.Partial;
        // safe-r3: while the item check is pending or mismatched, the building holds (OnDestroyed would drop only the stacks this game knows).
        public static bool MayHold(WriteGuardState s, int memoryStacks, ItemSetStatus itemSet) => MayHold(s, memoryStacks) || ItemSetVerdictOf(itemSet) != WriteVerdict.Ok;
    }
}
