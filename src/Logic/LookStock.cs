// The dev LOOK STOCK, pure (no Unity; tests/R8Tests.cs): a fixed list of kinds and stack counts that `sstruct_fill look` adds to a
// warehouse so the family containers can be seen in a test world: meads and potions (bottle crates), trinkets, rings and belts
// (trinket trays), bars in five stacks a kind (a bar pile with more than one course), a few foods (boards, the meat rail, a pantry tub)
// and arrows (quiver tubs). Prefab names first from the live stock where it has the family (bars, trinkets), the rest vanilla names;
// a name the game does not have is skipped by the command and listed. Dev only: the command is behind the dev switch (DevGate).
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public static class LookStock
    {
        public const string Word = "look";   // sstruct_fill look [seed]

        public static readonly string[] Meads = { "MeadHealthMinor", "MeadStaminaMinor", "MeadPoisonResist", "MeadFrostResist", "MeadEitrMinor", "MeadTasty" };
        public const int MeadStacks = 2;
        public static readonly string[] Trinkets = { "TrinketBronzeHealth", "TrinketBronzeStamina", "PT_Unique_RingFirstSwarm", "TrinketSilverResist", "TrinketCarapaceEitr", "TrinketFlametalStaminaHealth", "TrinketIronHealth", "BeltStrength" };
        // Bars: the live stock's alloys (the bar pile takes *Bar, *Ingot, *Alloy names; the vanilla Bronze, Iron and Silver match none and
        // are drawn on the metal rack, so they would not show a pile).
        public static readonly string[] Bars = { "PT_AlloyBogBronze", "PT_AlloyRimeSteel", "PT_AlloyThunderCopper" };
        public const int BarStacks = 5;
        public static readonly string[] Foods = { "CookedMeat", "SerpentStew", "RawMeat", "Sausages", "FishCooked", "BarleyFlour" };
        public static readonly string[] Arrows = { "ArrowWood", "ArrowFlint", "ArrowBronze", "ArrowIron" };

        // (prefab, stacks) in fill order. Trinkets alternate 1 and 2 stacks (uneven trays).
        public static List<(string prefab, int stacks)> Entries()
        {
            var L = new List<(string, int)>();
            foreach (var m in Meads) L.Add((m, MeadStacks));
            for (int i = 0; i < Trinkets.Length; i++) L.Add((Trinkets[i], 1 + i % 2));
            foreach (var b in Bars) L.Add((b, BarStacks));
            for (int i = 0; i < Foods.Length; i++) L.Add((Foods[i], 1 + i % 2));
            for (int i = 0; i < Arrows.Length; i++) L.Add((Arrows[i], 1 + i % 2));
            return L;
        }

        public static int Slots() { int n = 0; foreach (var e in Entries()) n += e.stacks; return n; }
    }
}
