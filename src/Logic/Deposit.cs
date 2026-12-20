// step 2b. Which of the player's stacks a deposit button may move, as plain C# (checked in tests/).
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public sealed class PlayerStack
    {
        public string Key;          // drop-prefab name, as StackInfo.Key
        public int Row;             // grid y in the player's inventory; row 0 is the hotbar (Player.UseHotbarItem reads y = 0, game code)
        public bool Equipped;       // Humanoid.IsItemEquiped
        public bool Quest;          // m_shared.m_questItem: vanilla never moves these into a container
        public bool Reserved;       // 0.8.5: sits in a slot the player's inventory mod keeps out of chest transfers (DepositRules.Reserved)
        public object Ref;
    }

    public enum DepositMode { AllOfStoredKinds, EverythingElse }

    public static class DepositRules
    {
        public const int HotbarRow = 0;
        public const int VanillaRows = 4;   // the game's own player inventory is 8 x 4 (Player.m_inventory, game code)

        // 0.8.5 (the author on PoV, 12/18: "Deposit all" also emptied the tool, food and ring slots). Inventory mods add equipment,
        // quick-food, quiver and trinket slots as extra cells of the player's inventory; an item there is not "equipped" to the game.
        // `modKeeps` = the inventory mod's own answer for this stack when it could be asked (SeneaL UI: its Put all rule), else null.
        // No answer: every row past the game's own four is kept when `keepExtraRows` (setting [Compatibility]); never a guess the
        // other way. Applies to BOTH buttons and to the row's "+1".
        public static bool Reserved(int row, bool? modKeeps, bool keepExtraRows)
        {
            if (modKeeps.HasValue) return modKeeps.Value;
            return keepExtraRows && row >= VanillaRows;
        }

        // AllOfStoredKinds: only kinds the warehouse already holds (like the vanilla "place stacks"), still never equipped or quest items.
        // EverythingElse: every stack except the hotbar row, equipped items, quest items and the player's pinned kinds.
        public static bool Allowed(PlayerStack s, DepositMode mode, ISet<string> storedKinds, ISet<string> pins)
        {
            if (s == null || s.Equipped || s.Quest || s.Reserved) return false;
            if (mode == DepositMode.AllOfStoredKinds) return storedKinds != null && storedKinds.Contains(s.Key);
            if (s.Row == HotbarRow) return false;
            if (pins != null && pins.Contains(s.Key)) return false;
            return true;
        }

        public static List<PlayerStack> Select(IEnumerable<PlayerStack> stacks, DepositMode mode, ISet<string> storedKinds, ISet<string> pins)
        {
            var list = new List<PlayerStack>();
            foreach (var s in stacks) if (Allowed(s, mode, storedKinds, pins)) list.Add(s);
            return list;
        }

        // Pins are kept per player as one string in the player's own custom data: kinds joined by '|'.
        public static HashSet<string> ParsePins(string s)
        {
            var set = new HashSet<string>(System.StringComparer.Ordinal);
            if (!string.IsNullOrEmpty(s)) foreach (var p in s.Split('|')) if (p.Length > 0) set.Add(p);
            return set;
        }

        public static string FormatPins(IEnumerable<string> pins)
        {
            var l = new List<string>(pins); l.Sort(System.StringComparer.Ordinal);
            return string.Join("|", l);
        }
    }
}
