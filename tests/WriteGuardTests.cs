// The owner-side write guard (src/Logic/WriteGuard.cs) against a model of the game's Container and Inventory as read in decomp/:
// Container.Awake makes an EMPTY inventory; Container.Load (1 s poll) fills it from the world's `items` bytes; every
// Inventory.Changed on the owner runs Container.Save, which writes the list as it is, also after an AddItem that FAILED
// (Inventory.cs 141/157 then 160). The adder is modelled on a third-party auto-store's MoveStack: it moves what "fits" by
// width*height - count and takes from the player exactly what AddItem accepted.
using System;
using System.Collections.Generic;
using StorageStructures.Logic;

static class WriteGuardTests
{
    // A building instance on one machine: the world's bytes (shared), the instance's list (stack sizes), its size.
    sealed class Model
    {
        public byte[] World;                    // ZDO `items` (shared by every instance of the building)
        public List<int> List = new List<int>(); // in-memory stacks
        public int Width = 10, Height, MinRows;
        public bool Owner = true, Guarded;
        public WriteGuardState S = new WriteGuardState();
        public int FailedAdds, RefusedSaves, Saves;
        public int Missing;                      // stacks whose item this machine lacks: Inventory.Load drops them (game code)
        public ItemSetStatus ItemSet = ItemSetStatus.Clean;   // safe-r3: the join-time item-type check's standing on this machine (Clean = answered clean)
        public int ItemSetMissing;

        public WriteFacts Facts() => new WriteFacts { Stored = World, MemoryStacks = List.Count, Width = Width, Height = Height, ExpectedWidth = 10, MinRows = MinRows, ItemSet = ItemSet, ItemSetMissing = ItemSetMissing };

        // Container.Load: only when the bytes are there (byteArray null: returns true, loads nothing).
        public void Load()
        {
            bool was = WriteGuard.LoadStarting(S);
            List.Clear();
            int n = WriteGuard.StacksOf(World);
            for (int i = 0; i < n - Missing; i++) List.Add(20);
            WriteGuard.LoadEnded(S, true, was, World, List.Count);
        }

        // Container.Save, with the guard as the Harmony prefix when Guarded.
        public void Save()
        {
            if (Guarded && WriteGuard.Decide(S, Facts()) != WriteVerdict.Ok) { RefusedSaves++; return; }
            World = Bytes(List.Count);
            Saves++;
            if (Guarded) WriteGuard.SaveEnded(S, true, World);
        }

        void Changed() { if (Owner) Save(); }

        // Inventory.AddItem(ItemData) of a non-stackable: FindEmptySlot, else the "-1, -1" warning; Changed either way.
        public bool AddItem()
        {
            if (Guarded && WriteGuard.DecideChange(S, Facts(), Owner) != WriteVerdict.Ok) return false;   // refused: nothing changes, no Changed
            bool ok = List.Count < Width * Height;
            if (ok) List.Add(1); else FailedAdds++;
            Changed();
            return ok;
        }

        public bool RemoveOne()
        {
            if (Guarded && WriteGuard.DecideChange(S, Facts(), Owner) != WriteVerdict.Ok) return false;
            if (List.Count == 0) return false;
            List.RemoveAt(List.Count - 1);
            Changed();
            return true;
        }
    }

    // `items` bytes of n stacks: int32 110, uint16 n, then one marker byte per stack (content differs by count).
    public static byte[] Bytes(int n)
    {
        var b = new byte[6 + n];
        BitConverter.GetBytes(110).CopyTo(b, 0);
        b[4] = (byte)(n & 0xff); b[5] = (byte)(n >> 8);
        for (int i = 0; i < n; i++) b[6 + i] = (byte)i;
        return b;
    }

    // The auto-store's deposit: tries `tries` single items; the player keeps what AddItem did not take.
    static int Deposit(Model m, ref int playerItems, int tries)
    {
        int moved = 0;
        for (int i = 0; i < tries && playerItems > 0; i++)
        {
            if (m.AddItem()) { playerItems--; moved++; }
        }
        return moved;
    }

    public static void Run(Action<bool, string> Check)
    {
        // --- reproduction of the loss in the model (no guard: the game's behaviour) ---
        var full = Bytes(1336);
        var m = new Model { World = full, Height = 0, MinRows = 240 };   // an instance whose rows were not set: no free cell
        int player = 5;
        Deposit(m, ref player, 5);
        Check(m.FailedAdds == 5 && WriteGuard.StacksOf(m.World) == 0 && player == 5,
            "MODEL loss: 5 failed adds into an unloaded instance with no free cell write 0 stacks over 1336 (the game's rule, no guard)");
        m = new Model { World = full, Height = 240, MinRows = 240 };
        player = 5;
        Deposit(m, ref player, 5);
        Check(WriteGuard.StacksOf(m.World) == 5 && player == 0, "MODEL loss: 5 successful adds into an unloaded empty instance write 5 stacks over 1336");

        // --- the guard: exactly the incident, N failed adds, the world unchanged ---
        foreach (int height in new[] { 0, 240 })
        {
            m = new Model { World = full, Height = height, MinRows = 240, Guarded = true };
            player = 5;
            Deposit(m, ref player, 5);
            Check(Journal.Same(m.World, full) && ReferenceEquals(m.World, full), $"RULE unloaded instance (height {height}): 5 deposits leave the stored bytes unchanged");
            Check(player == 5 && m.List.Count == 0, $"RULE unloaded instance (height {height}): the player keeps all 5 items, nothing in memory (no loss, no duplicate)");
        }
        m = new Model { World = full, Height = 240, MinRows = 240, Guarded = true };
        m.Save();
        Check(m.RefusedSaves == 1 && ReferenceEquals(m.World, full), "RULE a bare Save on an unloaded instance is refused (any writer: game, ours, another mod)");

        // --- after a load the building works ---
        m.Load();
        player = 3;
        Deposit(m, ref player, 3);
        Check(WriteGuard.StacksOf(m.World) == 1339 && player == 0, "loaded: 3 deposits are stored (1336 -> 1339), the player gives exactly 3");
        Check(m.RemoveOne() && WriteGuard.StacksOf(m.World) == 1338, "loaded: a take is saved");

        // --- stale: another machine wrote after this one loaded ---
        var other = Bytes(1340);
        m.World = other;
        int before = m.List.Count;
        Check(!m.AddItem() && ReferenceEquals(m.World, other) && m.List.Count == before, "RULE stale: the world changed since this instance loaded -> the add is refused, the newer bytes stay");
        m.Load();
        Check(m.AddItem() && WriteGuard.StacksOf(m.World) == 1341, "stale cleared by the next load");

        // --- the bytes were not there at the first load (arrive later), memory empty ---
        m = new Model { World = null, Height = 240, MinRows = 240, Guarded = true };
        m.Load();                                   // Container.Load with s_items null: returns true, nothing loaded
        m.World = full;                             // the 139 KB arrive
        Check(WriteGuard.Decide(m.S, m.Facts()) == WriteVerdict.EmptyOverFull, "RULE empty memory over stored stacks that were not loaded -> EmptyOverFull");
        player = 2; Deposit(m, ref player, 2);
        Check(ReferenceEquals(m.World, full) && player == 2, "RULE bytes arrived after a null first load: deposits refused, world and player unchanged");

        // --- a brand-new building (no bytes ever) still takes its first deposit ---
        m = new Model { World = null, Height = 12, MinRows = 12, Guarded = true };
        m.Load();
        player = 1; Deposit(m, ref player, 1);
        Check(WriteGuard.StacksOf(m.World) == 1 && player == 0, "new building with no stored bytes: first deposit stored");

        // --- not the owner: only "never loaded" is refused ---
        m = new Model { World = full, Height = 240, MinRows = 240, Guarded = true, Owner = false };
        Check(!m.AddItem() && m.List.Count == 0, "RULE not owner and never loaded: an add is refused");
        m.Load(); m.World = Bytes(1337);
        Check(m.AddItem() && ReferenceEquals(m.World, m.World) && m.Saves == 0, "not owner, loaded, world moved on: the add runs in memory only (no save from a non-owner)");

        // --- size ---
        var st = new WriteGuardState(); WriteGuard.LoadEnded(st, true, false, full, 1336);
        var f = new WriteFacts { Stored = full, MemoryStacks = 1336, Width = 10, Height = 239, ExpectedWidth = 10, MinRows = 240 };
        Check(WriteGuard.Decide(st, f) == WriteVerdict.TooFewRows, "RULE fewer rows than the level grants -> refused");
        f.Height = 240; Check(WriteGuard.Decide(st, f) == WriteVerdict.Ok, "rows equal to the level -> ok");
        f.Height = 241; Check(WriteGuard.Decide(st, f) == WriteVerdict.Ok, "more rows than the level (items below) -> ok");
        f.Width = 9; Check(WriteGuard.Decide(st, f) == WriteVerdict.WrongWidth, "RULE width other than the building's -> refused");

        // --- emptying a loaded building is allowed (a real take-all) ---
        st = new WriteGuardState(); WriteGuard.LoadEnded(st, true, false, full, 1336);
        f = new WriteFacts { Stored = full, MemoryStacks = 0, Width = 10, Height = 240, ExpectedWidth = 10, MinRows = 240 };
        Check(WriteGuard.Decide(st, f) == WriteVerdict.Ok, "a loaded building emptied by its owner saves (equal bytes count as known)");
        f.Stored = (byte[])full.Clone();
        Check(WriteGuard.Decide(st, f) == WriteVerdict.Ok, "known by content, not only by the same array");

        var copy = (byte[])full.Clone();
        WriteGuard.Refresh(st, copy);
        Check(ReferenceEquals(st.Known, copy), "a re-sent array with known content becomes the known array (cheap later checks)");
        var otherBytes = Bytes(5); WriteGuard.Refresh(st, otherBytes);
        Check(ReferenceEquals(st.Known, copy), "RULE different content never becomes known by Refresh");

        // --- load lifecycle ---
        st = new WriteGuardState();
        bool was = WriteGuard.LoadStarting(st);
        Check(WriteGuard.DecideChange(st, new WriteFacts { Stored = full, Width = 10, Height = 240, ExpectedWidth = 10, MinRows = 240 }, true) == WriteVerdict.Ok, "the game's own Load may fill the inventory");
        WriteGuard.LoadEnded(st, false, was, full, 0);
        Check(!st.Loaded && !st.InLoad, "a Load that loaded nothing (revision unchanged, in use) does not count as loaded");
        WriteGuard.LoadEnded(st, true, false, full, 1336);
        WriteGuard.LoadFailed(st);
        Check(!st.Loaded && WriteGuard.Decide(st, new WriteFacts { Stored = full, MemoryStacks = 3, Width = 10, Height = 240, ExpectedWidth = 10, MinRows = 240 }) == WriteVerdict.NotLoaded,
            "RULE a Load that threw midway: refused until a full load");

        // --- safe-r2 S7: a refused save records nothing; the second attempt is refused too ---
        st = new WriteGuardState();
        f = new WriteFacts { Stored = full, MemoryStacks = 0, Width = 10, Height = 240, ExpectedWidth = 10, MinRows = 240 };
        Check(WriteGuard.Decide(st, f) == WriteVerdict.NotLoaded, "S7 setup: an unloaded instance's save is refused");
        WriteGuard.SaveEnded(st, false, full);
        Check(WriteGuard.Decide(st, f) == WriteVerdict.NotLoaded && st.Known == null, "RULE S7: after a REFUSED save the world's bytes are still unknown and a second save is still refused");
        WriteGuard.LoadEnded(st, true, false, full, 1336);
        var written = Bytes(1337);
        WriteGuard.SaveEnded(st, true, written);
        Check(ReferenceEquals(st.Known, written) && WriteGuard.Decide(st, new WriteFacts { Stored = written, MemoryStacks = 1337, Width = 10, Height = 240, ExpectedWidth = 10, MinRows = 240 }) == WriteVerdict.Ok,
            "a save that ran makes the written bytes known");
        var moved = Bytes(1340);
        Check(WriteGuard.Decide(st, new WriteFacts { Stored = moved, MemoryStacks = 1337, Width = 10, Height = 240, ExpectedWidth = 10, MinRows = 240 }) == WriteVerdict.Stale, "S7 setup: another writer moved the world -> stale");
        WriteGuard.SaveEnded(st, false, moved);
        Check(WriteGuard.Decide(st, new WriteFacts { Stored = moved, MemoryStacks = 1337, Width = 10, Height = 240, ExpectedWidth = 10, MinRows = 240 }) == WriteVerdict.Stale && ReferenceEquals(st.Known, written),
            "RULE S7: a refused stale save does not adopt the newer bytes; still stale until a load");

        // --- safe-r2 S14: "loaded" always means "the bytes it loaded or saved are remembered". Every sequence of the state's
        // transitions (as the hooks call them: LoadStarting -> LoadEnded with the flag LoadStarting returned, or the finalizer's
        // LoadFailed; SaveEnded with wrote = the save verdict was Ok; Refresh) up to depth 6 is walked: whenever Loaded is true the
        // last transition that set Known was a completed load or a save, and Decide says NotLoaded exactly when Loaded is false.
        {
            int states = 0, bad = 0;
            var w1 = Bytes(3); var w2 = Bytes(4);
            void Walk(WriteGuardState q, bool knownByLoadOrSave, byte[] expectKnown, bool expectPartial, int depth)
            {
                states++;
                var fq = new WriteFacts { Stored = q.Known, MemoryStacks = WriteGuard.StacksOf(q.Known), Width = 10, Height = 240, ExpectedWidth = 10, MinRows = 240 };
                if (q.Loaded && !knownByLoadOrSave) bad++;
                if (q.Loaded && !Journal.Same(q.Known, expectKnown)) bad++;   // Known is exactly what the last completed load or run save gave
                if (q.Partial != expectPartial) bad++;                        // Partial is exactly "the last completed load was short"
                if (q.Partial && !q.Loaded) bad++;
                if (!q.InLoad && (WriteGuard.Decide(q, fq) == WriteVerdict.NotLoaded) != !q.Loaded) bad++;
                if (depth == 0) return;
                for (int t = 0; t < 7; t++)
                {
                    var c = new WriteGuardState { Loaded = q.Loaded, InLoad = q.InLoad, Known = q.Known, Partial = q.Partial, StoredStacks = q.StoredStacks, LoadedStacks = q.LoadedStacks };
                    bool k = knownByLoadOrSave; byte[] e = expectKnown; bool pa = expectPartial;
                    switch (t)
                    {
                        case 0: { bool was = WriteGuard.LoadStarting(c); WriteGuard.LoadEnded(c, true, was, w1, 3); k = true; e = w1; pa = false; break; }
                        case 6: { bool was = WriteGuard.LoadStarting(c); WriteGuard.LoadEnded(c, true, was, w1, 2); k = true; e = w1; pa = true; break; }
                        case 1: { bool was = WriteGuard.LoadStarting(c); WriteGuard.LoadEnded(c, false, was, w2, 0); break; }
                        case 2: { WriteGuard.LoadStarting(c); WriteGuard.LoadFailed(c); pa = false; break; }
                        case 3: { bool ok = WriteGuard.Decide(c, new WriteFacts { Stored = c.Known, MemoryStacks = WriteGuard.StacksOf(c.Known), Width = 10, Height = 240, ExpectedWidth = 10, MinRows = 240 }) == WriteVerdict.Ok; WriteGuard.SaveEnded(c, ok, w2); if (ok) { k = true; e = w2; } break; }
                        case 4: { WriteGuard.SaveEnded(c, false, w2); break; }
                        case 5: { WriteGuard.Refresh(c, (byte[])w1.Clone()); break; }
                    }
                    Walk(c, k, e, pa, depth - 1);
                }
            }
            Walk(new WriteGuardState(), false, null, false, 6);
            Check(bad == 0 && states > 50000, $"RULE S14: in every reachable state ({states} walked) Loaded means the bytes were set by a load or save, and NotLoaded is exactly !Loaded (bad {bad})");
        }

        // --- safe-r2 guard E: a load that dropped stacks (item prefab missing on this machine) makes the instance read-only ---
        {
            // the game, no guard: the owner that lacks 26 items saves 1291 over 1317 and they are gone for everyone
            var stored = Bytes(1317);
            m = new Model { World = stored, Height = 240, MinRows = 240, Missing = 26 };
            m.Load(); player = 1; Deposit(m, ref player, 1);
            Check(WriteGuard.StacksOf(m.World) == 1292, "MODEL loss E: without the guard a partial load + one deposit writes 1292 stacks over 1317 (26 gone for everyone)");

            m = new Model { World = stored, Height = 240, MinRows = 240, Missing = 26, Guarded = true };
            m.Load();
            Check(m.S.Partial && m.S.StoredStacks == 1317 && m.S.LoadedStacks == 1291, "RULE E: a load holding 1291 of 1317 stored stacks marks the instance partial (counts kept)");
            Check(WriteGuard.Decide(m.S, m.Facts()) == WriteVerdict.PartialLoad, "RULE E: a write on a partial instance is refused with its own verdict");
            player = 2; Deposit(m, ref player, 2);
            Check(ReferenceEquals(m.World, stored) && player == 2 && m.List.Count == 1291, "RULE E: deposits refused; the player keeps the items; the stored bytes untouched");
            Check(!m.RemoveOne() && m.List.Count == 1291, "RULE E: a take is refused too (it would save the 1291 list)");
            m.Save();
            Check(m.RefusedSaves == 1 && ReferenceEquals(m.World, stored), "RULE E: a bare save (any writer) is refused");
            Check(WriteGuard.DecideChange(m.S, m.Facts(), false) == WriteVerdict.PartialLoad, "RULE E: a change on a non-owner partial instance is refused as well");
            Check(WriteGuard.MayHold(m.S, 0), "RULE E: a partial instance counts as holding (no dismantling, no lethal damage: OnDestroyed would drop only the known stacks)");
            m.Missing = 0; m.Load();
            Check(!m.S.Partial && WriteGuard.Decide(m.S, m.Facts()) == WriteVerdict.Ok, "RULE E: a later complete load clears partial");
            m.Missing = 1; m.Load();
            Check(m.S.Partial, "RULE E: one dropped stack is enough (one record per stack in the header)");
            var sp = new WriteGuardState(); bool w = WriteGuard.LoadStarting(sp); WriteGuard.LoadEnded(sp, false, w, stored, 0);
            Check(!sp.Partial, "a load that loaded nothing (in use, same revision) does not judge partial");
            sp = new WriteGuardState(); w = WriteGuard.LoadStarting(sp); WriteGuard.LoadEnded(sp, true, w, null, 0);
            Check(!sp.Partial && sp.Loaded, "a new building with no bytes is complete");
            sp = new WriteGuardState(); w = WriteGuard.LoadStarting(sp); WriteGuard.LoadEnded(sp, true, w, Bytes(5), 7);
            Check(!sp.Partial, "more stacks in memory than the header (cannot happen from Load; not partial)");
            Check(WriteGuard.Reason(WriteVerdict.PartialLoad, m.Facts(), m.S).Contains("1317") && WriteGuard.Reason(WriteVerdict.PartialLoad, m.Facts(), m.S).Contains("1316")
                && WriteGuard.Reason(WriteVerdict.PartialLoad, m.Facts(), m.S).Contains("missing items other players' games have"), "E warning names stored and loaded counts and says what it means");
            Check(WriteGuard.MessageFor(WriteVerdict.PartialLoad) != WriteGuard.PlayerMessage && WriteGuard.MessageFor(WriteVerdict.PartialLoad).Contains("missing") && WriteGuard.MessageFor(WriteVerdict.NotLoaded) == WriteGuard.PlayerMessage,
                "E has its own centre message in plain words; the other refusals keep theirs");
        }

        // --- the AzuAutoStore deposit hotkey as read in its decompiled 3.1.7 (third-party code, modelled, not copied): TryStore skips a
        // container that does not already hold the item kind when "Must Have Existing Item To Pull" is on; owner path MoveStack:
        // HowMuchFits = width*height - count (no loaded check), AddItem(clone), the player loses exactly what AddItem took; routed
        // (not owner) path: inventory2.AddItem(item, n, -1, -1, false) -> our GuardAddAt prefix -> the same decision. Both end in the
        // owner's Container.Save. Binding requirement: a deposit into a LOADED, in-sync building must keep working.
        {
            int Hotkey(Model b, ref int bag, bool mustHaveExisting, bool holdsKind)
            {
                if (mustHaveExisting && !holdsKind) return 0;                        // Azu's own skip
                int fits = Math.Max(0, b.Width * b.Height - b.List.Count);           // HowMuchFits
                if (fits <= 0) return 0;
                int took = 0;
                for (int i = 0; i < Math.Min(fits, bag); i++) if (b.AddItem()) took++;   // AddItem per stack; refused = nothing taken
                bag -= took;                                                       // MoveStack: sourceItem.m_stack -= what AddItem took
                return took;
            }
            foreach (bool owner in new[] { true, false })
            {
                string who = owner ? "owner" : "routed";
                // loaded, in sync
                var b = new Model { World = Bytes(1336), Height = 240, MinRows = 240, Guarded = true, Owner = owner };
                b.Load(); int bag = 3;
                int mv = Hotkey(b, ref bag, true, true);
                Check(mv == 3 && bag == 0 && (!owner || WriteGuard.StacksOf(b.World) == 1339), $"HOTKEY {who}: into a LOADED building the deposit WORKS (3 moved, bag 0{(owner ? ", stored 1339" : "")})");
                // unloaded (the incident's state), Azu's skip off so it tries
                var fullU = Bytes(1336);
                b = new Model { World = fullU, Height = 240, MinRows = 240, Guarded = true, Owner = owner }; bag = 3;
                mv = Hotkey(b, ref bag, false, false);
                Check(mv == 0 && bag == 3 && ReferenceEquals(b.World, fullU) && b.List.Count == 0, $"HOTKEY {who}: into an UNLOADED building nothing moves, the bag keeps 3, the stored bytes untouched");
                b = new Model { World = fullU, Height = 240, MinRows = 240, Guarded = true, Owner = owner }; bag = 3;
                Check(Hotkey(b, ref bag, true, false) == 0 && bag == 3, $"HOTKEY {who}: unloaded with Azu's 'must have existing item' on: Azu itself skips (memory empty)");
                // partial: this game lacks 26 of the 1317 items
                var fullP = Bytes(1317);
                b = new Model { World = fullP, Height = 240, MinRows = 240, Guarded = true, Owner = owner, Missing = 26 }; b.Load(); bag = 3;
                mv = Hotkey(b, ref bag, true, true);
                Check(mv == 0 && bag == 3 && ReferenceEquals(b.World, fullP) && b.List.Count == 1291, $"HOTKEY {who}: into a PARTIAL building nothing moves, the bag keeps 3, the stored bytes (1317) untouched");
                // stale: another machine wrote since this one loaded
                b = new Model { World = Bytes(1336), Height = 240, MinRows = 240, Guarded = true, Owner = owner }; b.Load(); var newer = Bytes(1340); b.World = newer; bag = 2;
                mv = Hotkey(b, ref bag, true, true);
                if (owner) Check(mv == 0 && bag == 2 && ReferenceEquals(b.World, newer), "HOTKEY owner: into a STALE building nothing moves until the next load; the newer bytes stay");
                else Check(mv == 2 && bag == 0 && ReferenceEquals(b.World, newer), "HOTKEY routed: a non-owner's memory may run ahead (the owner's own guard decides the write)");
            }
        }

        // --- safe-r3: the join-time item-type check's standing gates every write and change, before guard E ---
        {
            var stored = Bytes(1336);
            // before the server's answer (Unknown): refused, fail closed; the player keeps the items; nothing is written
            m = new Model { World = stored, Height = 240, MinRows = 240, Guarded = true, ItemSet = ItemSetStatus.Unknown };
            m.Load(); player = 2; Deposit(m, ref player, 2);
            Check(WriteGuard.Decide(m.S, m.Facts()) == WriteVerdict.ItemCheckPending && ReferenceEquals(m.World, stored) && player == 2 && m.List.Count == 1336,
                "RULE J: before the server's answer every write is refused (ItemCheckPending); items stay with the player; bytes untouched");
            Check(WriteGuard.DecideChange(m.S, m.Facts(), false) == WriteVerdict.ItemCheckPending, "RULE J: on a non-owner too (the routed hotkey path)");
            Check(!m.RemoveOne() && m.List.Count == 1336, "RULE J: a take is refused while pending");
            Check(WriteGuard.MayHold(m.S, 0, ItemSetStatus.Unknown), "RULE J: pending counts as holding (no dismantling)");
            // the answer says this game lacks types the server has (Mismatch): refused with its own verdict and words
            m.ItemSet = ItemSetStatus.Mismatch; m.ItemSetMissing = 3;
            Check(WriteGuard.Decide(m.S, m.Facts()) == WriteVerdict.ItemSetMismatch && WriteGuard.DecideChange(m.S, m.Facts(), false) == WriteVerdict.ItemSetMismatch,
                "RULE J: Mismatch -> ItemSetMismatch on owner and non-owner");
            player = 2; Deposit(m, ref player, 2); m.Save();
            Check(ReferenceEquals(m.World, stored) && player == 2 && m.RefusedSaves == 1, "RULE J: deposits and a bare save refused on a mismatched client");
            Check(WriteGuard.MayHold(m.S, 0, ItemSetStatus.Mismatch) && !WriteGuard.MayHold(m.S, 0, ItemSetStatus.Clean), "RULE J: mismatch counts as holding; clean and loaded with no stacks does not");
            Check(WriteGuard.Reason(WriteVerdict.ItemSetMismatch, m.Facts(), m.S).Contains("3") && WriteGuard.Reason(WriteVerdict.ItemSetMismatch, m.Facts(), m.S).Contains("item type")
                && WriteGuard.Reason(WriteVerdict.ItemCheckPending, m.Facts(), m.S).Contains("not answered"), "RULE J: the reasons name the missing count / the pending check");
            Check(WriteGuard.MessageFor(WriteVerdict.ItemSetMismatch) == ItemCheck.ClientCentre && WriteGuard.MessageFor(WriteVerdict.ItemCheckPending).Contains("checked") && WriteGuard.MessageFor(WriteVerdict.ItemCheckPending) != WriteGuard.PlayerMessage,
                "RULE J: own centre messages for mismatch and pending");
            // the restriction lifts only when a later comparison is clean
            m.ItemSet = ItemSetStatus.Clean; m.ItemSetMissing = 0;
            player = 1; Deposit(m, ref player, 1);
            Check(player == 0 && WriteGuard.StacksOf(m.World) == 1337, "RULE J: a later clean answer lifts it: the deposit works");
            // NotChecked (older server, or the check off on the server): writes allowed, guard E and the others still apply
            m = new Model { World = Bytes(1317), Height = 240, MinRows = 240, Guarded = true, ItemSet = ItemSetStatus.NotChecked, Missing = 26 }; m.Load();
            Check(WriteGuard.Decide(m.S, m.Facts()) == WriteVerdict.PartialLoad, "RULE J: NotChecked does not refuse by itself; guard E stays the second line");
            m = new Model { World = Bytes(1317), Height = 240, MinRows = 240, Guarded = true, ItemSet = ItemSetStatus.NotChecked }; m.Load();
            Check(WriteGuard.Decide(m.S, m.Facts()) == WriteVerdict.Ok, "RULE J: NotChecked and a complete load -> Ok (writable as before)");
            // order: NotLoaded first (never loaded is never written), then the item check, then E
            m = new Model { World = Bytes(1317), Height = 240, MinRows = 240, Guarded = true, ItemSet = ItemSetStatus.Mismatch };
            Check(WriteGuard.Decide(m.S, m.Facts()) == WriteVerdict.NotLoaded, "RULE J: NotLoaded is still first");
            m.Missing = 26; m.Load();
            Check(WriteGuard.Decide(m.S, m.Facts()) == WriteVerdict.ItemSetMismatch, "RULE J: a mismatched client with a partial load is told the whole-set reason (E is the second line)");
            Check(WriteGuard.ShouldWarn(new WriteGuardState(), WriteVerdict.ItemSetMismatch, 0), "RULE J: the new verdicts warn like the others");
            // the hotkey bench: a clean client deposits (3 of 3); a pending or mismatched one moves nothing and loses nothing
            int Hot(Model b, ref int bag) { int fits = Math.Max(0, b.Width * b.Height - b.List.Count); int took = 0; for (int i = 0; i < Math.Min(fits, bag); i++) if (b.AddItem()) took++; bag -= took; return took; }
            foreach (bool owner in new[] { true, false })
            {
                var b = new Model { World = Bytes(1336), Height = 240, MinRows = 240, Guarded = true, Owner = owner, ItemSet = ItemSetStatus.Clean }; b.Load(); int bag = 3;
                Check(Hot(b, ref bag) == 3 && bag == 0, $"HOTKEY J {(owner ? "owner" : "routed")}: a CLEAN client's deposit into a loaded building works (3 of 3)");
                foreach (var status in new[] { ItemSetStatus.Unknown, ItemSetStatus.Mismatch })
                {
                    var w0 = Bytes(1336);
                    b = new Model { World = w0, Height = 240, MinRows = 240, Guarded = true, Owner = owner, ItemSet = status }; b.Load(); bag = 3;
                    Check(Hot(b, ref bag) == 0 && bag == 3 && ReferenceEquals(b.World, w0) && b.List.Count == 1336, $"HOTKEY J {(owner ? "owner" : "routed")}: {status}: nothing moves, the bag keeps 3, the bytes untouched");
                }
            }
        }

        // --- removal / damage treat an unloaded building as holding ---
        Check(WriteGuard.MayHold(new WriteGuardState(), 0) && WriteGuard.MayHold(null, 0), "RULE unloaded building counts as holding (no removal, no spill)");
        st = new WriteGuardState(); WriteGuard.LoadEnded(st, true, false, null, 0);
        Check(!WriteGuard.MayHold(st, 0) && WriteGuard.MayHold(st, 1), "loaded: holding = has stacks");

        // --- messages and throttles ---
        st = new WriteGuardState();
        Check(WriteGuard.ShouldWarn(st, WriteVerdict.NotLoaded, 100) && !WriteGuard.ShouldWarn(st, WriteVerdict.NotLoaded, 110) && WriteGuard.ShouldWarn(st, WriteVerdict.Stale, 111)
            && WriteGuard.ShouldWarn(st, WriteVerdict.Stale, 142), "one warning per reason per 30 s; a new reason warns at once");
        Check(WriteGuard.ShouldTell(st, 0) && !WriteGuard.ShouldTell(st, 4) && WriteGuard.ShouldTell(st, 6), "centre message at most every 5 s");
        Check(WriteGuard.PlayerMessage.Contains("Nothing was stored") && WriteGuard.PlayerMessage.Contains("open it again"), "plain words for the player");
        Check(WriteGuard.Reason(WriteVerdict.EmptyOverFull, new WriteFacts { Stored = full }).Contains("1336"), "the reason names the stored stack count");
        Check(WriteGuard.StacksOf(Bytes(1336)) == 1336 && WriteGuard.StacksOf(null) == 0 && WriteGuard.StacksOf(new byte[] { 1, 2 }) == 0, "stack count from the header");
    }
}
