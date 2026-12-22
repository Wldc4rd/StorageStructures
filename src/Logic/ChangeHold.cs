// Lag round 4 (0.9.4 test file): one change notice per reload of one of our buildings.
// While a local player exists the game raises Inventory.Changed() after EVERY stack it places during a load
// (decomp/Inventory.cs:76-79), and each call recounts the whole list's weight and runs every mod's work on a change: n+1 calls
// for n stacks, quadratic. With no local player (a dedicated server; a client before its player exists) the same load raises ONE,
// at its end (Inventory.cs:888). This class decides, for the game's own test at that line, whether the per-stack call is raised:
// the game's flag for every inventory except the ONE whose reload of ours is running, and for that one "no" while its building's
// m_loading is true. The call that ends the game's Inventory.Load is not asked about here: it is always raised, inside m_loading,
// so the total weight is recounted over the finished list and every subscriber hears once, and nothing saves.
// Pure (no game type, no Unity call); tests/ReloadOnceTests.cs drives this very class. The game calls Raise through two
// instructions added to Inventory.AddItem(item, amount, x, y, skip) (src/ReloadOnce.cs).
using System;

namespace StorageStructures.Logic
{
    public static class ChangeHold
    {
        static object held;            // the inventory being reloaded by one of our buildings right now; null at every other time
        static Func<bool> loading;     // that building's Container.m_loading
        static int withheld;           // per-stack calls not raised since the last Begin (for the log)

        // The two instructions are in the game's method (set by the transpiler; false = the place was not found: nothing is held).
        public static bool Installed;

        public static bool Active => held != null;
        public static int Withheld => withheld;

        // Our building's reload is about to run the game's load. A second Begin replaces the first (a nested load: the inner one
        // is held, the outer one finishes with the game's own per-stack calls).
        public static void Begin(object inventory, Func<bool> isLoading)
        {
            if (inventory == null || isLoading == null) return;
            held = inventory; loading = isLoading; withheld = 0;
        }

        // Asked by the game in place of reading Player.m_localPlayerExists alone: raise the per-stack change call?
        // Every inventory but the held one: one field compare, then the game's own answer.
        public static bool Raise(bool playerExists, object inventory)
        {
            if (!ReferenceEquals(inventory, held)) return playerExists;
            return Held(playerExists);
        }

        static bool Held(bool playerExists)
        {
            if (held == null) return playerExists;        // a null inventory asked: the game's answer
            if (!playerExists) return false;              // the game's own answer already
            bool busy;
            try { busy = loading(); } catch (Exception) { busy = false; }
            // Not inside m_loading: this is no load of ours (the hold outlived it by some path). Dropped here, and the call is raised:
            // a change that would save is never held back.
            if (!busy) { Clear(); return true; }
            withheld++;
            return false;
        }

        // A change call WAS raised for this inventory (our subscriber on its m_onChanged): the load has told its listeners, the hold
        // is over. In a load of ours that is the game's last call (Inventory.cs:888).
        public static void Notice(object inventory)
        {
            if (held != null && ReferenceEquals(inventory, held)) Clear();
        }

        // The game's Container.Load is over for this inventory, however it ended (returned, threw, was replaced by another mod).
        // Another inventory's end leaves a hold alone.
        public static void End(object inventory)
        {
            if (held != null && ReferenceEquals(inventory, held)) Clear();
        }

        // Unconditional: after a failure of ours nothing may stay held.
        public static void Drop() { Clear(); }

        static void Clear() { held = null; loading = null; }

        // How many times a method body loads one static field: `ldsfld <token>` (0x7E and the token, little-endian). Counted over
        // the raw bytes, so a chance match inside another operand can only make the count too high, which refuses the patch.
        public static int FlagLoads(byte[] il, int fieldToken)
        {
            if (il == null) return 0;
            int n = 0;
            for (int i = 0; i + 4 < il.Length; i++)
                if (il[i] == 0x7E && il[i + 1] == (byte)fieldToken && il[i + 2] == (byte)(fieldToken >> 8) && il[i + 3] == (byte)(fieldToken >> 16) && il[i + 4] == (byte)(fieldToken >> 24)) n++;
            return n;
        }

        // Where the two instructions go: after the ONE load of the game's flag in the method. -1 = not exactly one such load
        // (the game's code is not the code this was read against): nothing is inserted and nothing is ever held.
        public static int Place(int count, Func<int, bool> loadsFlag)
        {
            if (loadsFlag == null) return -1;
            int at = -1;
            for (int i = 0; i < count; i++)
            {
                if (!loadsFlag(i)) continue;
                if (at >= 0) return -1;
                at = i;
            }
            return at;
        }
    }
}
