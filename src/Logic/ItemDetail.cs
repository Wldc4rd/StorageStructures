// item detail r1. Pure rules behind the window's detail columns, the rarity column and the hover text: no Unity, no game
// types, so tests/DetailTests.cs reaches every line. UI/RowDetail.cs fills these from ItemDrop.ItemData; UI/RowHover.cs shows the text.
// Everything here is DISPLAY: nothing reads or writes a slot, and a garbled or missing value is a blank cell, never an exception.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace StorageStructures.Logic
{
    public enum StatKind { None, Damage, Armor, Block, Food }

    // What a known affix mod says about one item. Rank sorts (0 = no mark); Name is the shown word; Affixes = filled effects
    // (-1 = the mod marks affixes but the count is not readable); Source names the mod ("foe", "pov").
    public sealed class RarityInfo
    {
        public static readonly RarityInfo None = new RarityInfo();
        public int Rank;
        public string Name = "";
        public int Affixes;
        public string Source = "";
        public bool Any => Rank > 0;
        public string Text => !Any ? "" : Affixes > 0 ? $"{Name} \u2726{Affixes}" : Affixes < 0 ? Name + " \u2726" : Name;
    }

    public static class RarityRules
    {
        // Forge of Enchantment 1.1.1 (M2Valheim), read in ForgeOfEnchantment.dll: ItemSockets.Key (decompile :15499) and
        // SocketCodec.Encode/TryDecode (:16047-16170): "<open>|<prefab>:<rarity>:<effect>:<roll>:<scars>,..." ; effect "-" = none,
        // "?a=0.5/b=0.7" = pending choice. Rarity 1..6 (RarityStyle.Clamp :7148); names from its embedded english json.
        public const string FoeKey = "ForgeOfEnchantment.Sockets";
        public static readonly string[] FoeNames = { "", "Normal", "Uncommon", "Rare", "Epic", "Legendary", "Mythic" };
        // Path of Valheiman 7.5.7 (treextr), read in SeneaL-UI.dll Pov.RarityId (ui.cs :33594): m_customData["pt.rarity"] holds the
        // rarity id; the ids and their order come from the PoV strings table (common, magic, rare, unique, legendary). Affix data sits
        // under "PathOfValheiman.ItemAffixes.v1" (PoV strings :16745); its format was not read, so only its presence is shown.
        public const string PovKey = "pt.rarity", PovAffixKey = "PathOfValheiman.ItemAffixes.v1";
        public static readonly string[] PovIds = { "common", "magic", "rare", "unique", "legendary" };

        // The one entry point: whichever mod marks the item highest wins the cell. foeTrophy: Forge of Enchantment is loaded and this
        // is a Trophy, whose rarity IS its quality (ItemTooltip.Title :3873: IsTrophy ? m_quality : HighestRarity).
        public static RarityInfo Parse(IDictionary<string, string> custom, bool foeTrophy, int quality)
        {
            var best = RarityInfo.None;
            if (custom != null)
            {
                if (custom.TryGetValue(FoeKey, out var foe)) best = Max(best, ParseFoe(foe));
                custom.TryGetValue(PovAffixKey, out var povAffix);
                if (custom.TryGetValue(PovKey, out var pov)) best = Max(best, ParsePov(pov, povAffix));
            }
            if (foeTrophy && quality >= 1) best = Max(best, new RarityInfo { Rank = Math.Min(quality, 6), Name = FoeNames[Math.Min(quality, 6)], Source = "foe" });
            return best;
        }

        static RarityInfo Max(RarityInfo a, RarityInfo b) => b.Rank > a.Rank ? b : a;

        public static RarityInfo ParseFoe(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return RarityInfo.None;
            var halves = raw.Split('|');
            if (halves.Length != 2 || !int.TryParse(halves[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int open) || open < 0) return RarityInfo.None;
            if (halves[1].Length == 0) return RarityInfo.None;   // sockets open, none filled: the mod shows no rarity either
            int rank = 0, effects = 0;
            foreach (var entry in halves[1].Split(','))
            {
                var f = entry.Split(':');
                if (f.Length != 5 || f[0].Length == 0 || f[2].Length == 0) return RarityInfo.None;
                if (!int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int r) || r < 1) return RarityInfo.None;
                rank = Math.Max(rank, Math.Min(r, 6));
                if (f[2] != "-" && f[2][0] != '?') effects++;
            }
            return rank == 0 ? RarityInfo.None : new RarityInfo { Rank = rank, Name = FoeNames[rank], Affixes = effects, Source = "foe" };
        }

        public static RarityInfo ParsePov(string id, string affixRaw)
        {
            if (string.IsNullOrWhiteSpace(id)) return RarityInfo.None;
            id = id.Trim();
            int i = Array.IndexOf(PovIds, id.ToLowerInvariant());
            string name = i >= 0 ? char.ToUpperInvariant(id[0]) + id.Substring(1).ToLowerInvariant() : id;
            return new RarityInfo { Rank = i >= 0 ? i + 1 : 1, Name = name, Affixes = string.IsNullOrEmpty(affixRaw) ? 0 : -1, Source = "pov" };
        }
    }

    public static class Columns
    {
        // Quality: blank for things that cannot level (max quality 1) unless a mod levelled them anyway (Reforged Potential).
        public static string Quality(int q, int maxQ) => maxQ <= 1 && q <= 1 ? "" : "q" + q;
        public static string QualityRange(int min, int max, int maxQ) => min == max ? Quality(min, maxQ) : $"q{min}-{max}";
        public static string Durability(int pct) => pct < 0 ? "" : pct + "%";
        public static string DurabilityRange(int min, int max) => min < 0 ? "" : min == max ? Durability(min) : $"{min}-{max}%";
        public static string Weight(float w) => w <= 0f ? "" : w >= 100f ? Math.Round(w).ToString("0", CultureInfo.InvariantCulture) : w.ToString("0.#", CultureInfo.InvariantCulture);

        public static StatKind KindOf(string itemType)
        {
            switch (itemType)
            {
                case "OneHandedWeapon": case "TwoHandedWeapon": case "TwoHandedWeaponLeft": case "Bow": case "Torch": case "Ammo": case "Attach_Atgeir": return StatKind.Damage;
                case "Helmet": case "Chest": case "Legs": case "Shoulder": return StatKind.Armor;
                case "Shield": return StatKind.Block;
                case "Consumable": return StatKind.Food;
                default: return StatKind.None;
            }
        }

        public static string Unit(StatKind k) => k == StatKind.Damage ? "dmg" : k == StatKind.Armor ? "arm" : k == StatKind.Block ? "blk" : "";

        // One cell: weapons total damage, armour its armor, shields block power, food health/stamina(/eitr). a/b/c are those numbers.
        public static string Stat(StatKind k, float a, float b = 0f, float c = 0f)
        {
            switch (k)
            {
                case StatKind.Damage: case StatKind.Armor: case StatKind.Block: return a <= 0f ? "" : N(a) + " " + Unit(k);
                case StatKind.Food: return a <= 0f && b <= 0f && c <= 0f ? "" : c > 0f ? $"{N(a)}/{N(b)}/{N(c)}" : $"{N(a)}/{N(b)}";
                default: return "";
            }
        }

        // A group whose stacks differ shows the span of the sort value, never one stack's number as if it were everyone's.
        public static string Range(StatKind k, float min, float max, string sameText)
        {
            if (k == StatKind.None) return "";
            if (min == max) return sameText ?? "";
            string u = Unit(k);
            return $"{N(min)}-{N(max)}" + (u.Length > 0 ? " " + u : "");
        }

        static string N(float v) => Math.Round(v).ToString("0", CultureInfo.InvariantCulture);

        // The first stack's details plus how many the group holds (hover on a group row).
        public static string HoverText(string gameTooltip, int stacks) =>
            (gameTooltip ?? "") + (stacks > 1 ? $"\n\n<color=orange>{stacks} stacks of this kind are stored; the details above are the first one's.</color>" : "");

        public static string HoverTopic(string name, string rarityText) => string.IsNullOrEmpty(rarityText) ? name ?? "" : $"{name} \u00b7 {rarityText}";

        // The sort the Sort button steps to: every sort in order, Rarity only when some stored item carries one.
        public static SortBy NextSort(SortBy now, bool anyRarity)
        {
            var next = (SortBy)(((int)now + 1) % 8);
            return next == SortBy.Rarity && !anyRarity ? SortBy.Type : next;
        }

        // A header click: the same column again flips the direction; another column starts in its default direction.
        public static (SortBy by, bool desc) HeaderClick(SortBy now, bool nowDesc, SortBy clicked) =>
            clicked == now ? (now, !nowDesc) : (clicked, StoreView.DefaultDescending(clicked));
    }

    public enum HoverPath { Vanilla, SeneaL, StatusLine }

    public static class HoverRules
    {
        // Which hover the window uses: SeneaL UI's only when it is loaded, the setting is on AND its entry points were bound by
        // reflection without error; the game's own UITooltip otherwise; the status line when even that has no prefab to show.
        public static HoverPath Choose(bool seneaLoaded, bool settingOn, bool seneaBound, bool vanillaPrefab)
        {
            if (seneaLoaded && settingOn && seneaBound) return HoverPath.SeneaL;
            return vanillaPrefab ? HoverPath.Vanilla : HoverPath.StatusLine;
        }

        // After ONE failure in the SeneaL path the session stays on the vanilla tooltip (one warning, no retry).
        public static HoverPath AfterFailure(bool vanillaPrefab) => vanillaPrefab ? HoverPath.Vanilla : HoverPath.StatusLine;

        public static string FailMessage(string what, string error) =>
            $"SeneaL compatibility: item hover ({what}) failed ({error}); the game's own tooltip is used for the rest of the session.";
        // perf-r1 (hover behind the window). The order a canvas actually draws at: its own when it is a root or overrides sorting,
        // else its root's (Unity Canvas rules).
        public static int DrawOrder(bool isRoot, bool overrideSorting, int own, int rootOrder) => isRoot || overrideSorting ? own : rootOrder;

        // The order the hover card is given: one above the window's canvas.
        public static int CardOrder(int windowOrder) => windowOrder + 1;

        // A canvas inside the card (its own, or one in the game's tooltip prefab) needs lifting when it does not override sorting
        // (it would draw with whatever canvas it sits under) or overrides at or below the window's order.
        public static bool NeedsLift(bool overrideSorting, int order, int windowOrder) => !overrideSorting || order <= windowOrder;

        // The card must be moved under the window's canvas when the game reused a tooltip made under another canvas (the
        // tooltip object is one static object shared by every UITooltip; UITooltip.OnHoverStart only parents it when it creates it).
        public static bool NeedsMove(bool underWindowCanvas) => !underWindowCanvas;
    }
}
