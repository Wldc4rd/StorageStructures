// step 2b. The storage window's view model as plain C# (no Unity, no game types), so search, sort, grouping and the
// virtualised row list are checked outside the game (tests/). The window (UI/WarehouseWindow.cs) feeds it one StackInfo per stored
// stack and draws only the rows in view. Sorting here is a VIEW: nothing in it moves a slot of the container.
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageStructures.Logic
{
    // Item detail r1: Quality, Durability, Stat (the main stat), Weight and Rarity join the three 0.9.0 sorts; each has a direction.
    public enum SortBy { Type, Amount, Name, Quality, Durability, Stat, Weight, Rarity }

    // The text of one row's detail columns, computed once per rebuild (StoreView.Group), never per frame.
    public struct Cells
    {
        public string Quality, Durability, Stat, Weight, Rarity;
    }

    public sealed class StackInfo
    {
        public string Key;        // grouping key: the drop-prefab name (same as the display index, ItemFacts.ModelKey)
        public string Name;       // localised display name
        public string Prefab;     // prefab name, searched too (modded items with untranslated names)
        public string Type;       // item type as text, e.g. "Material"
        public int TypeOrder;     // item type as number: the type sort uses it, then the name
        public int Stack = 1;
        public int Quality = 1;
        public object Ref;        // the game's ItemData; never read here
        // Item detail r1 (UI/RowDetail.cs fills these from the game item; plain numbers so the rules are testable).
        public int MaxQuality = 1;        // m_shared.m_maxQuality
        public int DurabilityPct = -1;    // -1 = the item has no durability
        public StatKind Kind;             // what the main stat is
        public float Stat;                // its number (total damage, armor, block power, food health); 0 = none
        public float StatB, StatC;        // food: stamina, eitr
        public float Weight;              // the whole stack's weight
        public RarityInfo Rarity = RarityInfo.None;
        public Cells Cells;               // set by StoreView.Group
    }

    public sealed class GroupInfo
    {
        public string Key, Name, Prefab, Type;
        public int TypeOrder;
        public long Total;
        public readonly List<StackInfo> Stacks = new List<StackInfo>();
        public bool Pinned;
        // Item detail r1: the group's sort values (best quality, best durability, best stat, total weight, highest rarity), its cells
        // (a range where the stacks differ) and the words the search also matches (every rarity name in the group).
        public int MaxQuality = 1, TopQuality, TopDurability = -1;
        public float TopStat, Weight;
        public int TopRarity;
        public Cells Cells;
        public string RarityWords = "";
    }

    public struct ViewRow
    {
        public GroupInfo Group;
        public StackInfo Stack;   // null for a group's own row
        public bool IsGroup => Stack == null;
    }

    public static class StoreView
    {
        // Every word of the query must occur (case-insensitive) in the name, the prefab name or the type. Empty query matches all.
        public static bool Matches(string query, string name, string prefab, string type) => Matches(query, name, prefab, type, null);

        // Item detail r1: the rarity / affix words of the group ("Epic", "Rare") are searched too.
        public static bool Matches(string query, string name, string prefab, string type, string rarity)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            foreach (var w in query.Split((char[])null, StringSplitOptions.RemoveEmptyEntries))
            {
                if (Has(name, w) || Has(prefab, w) || Has(type, w) || Has(rarity, w)) continue;
                return false;
            }
            return true;
        }

        static bool Has(string s, string w) => s != null && s.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0;

        // Stacks -> one group per key with its total. Group order is the sort; pinned groups come first whatever the sort.
        public static List<GroupInfo> Group(IEnumerable<StackInfo> stacks, ISet<string> pins)
        {
            var by = new Dictionary<string, GroupInfo>(StringComparer.Ordinal);
            foreach (var s in stacks)
            {
                if (s == null) continue;
                if (!by.TryGetValue(s.Key ?? "", out var g))
                {
                    by[s.Key ?? ""] = g = new GroupInfo { Key = s.Key ?? "", Name = s.Name, Prefab = s.Prefab, Type = s.Type, TypeOrder = s.TypeOrder };
                    g.Pinned = pins != null && pins.Contains(g.Key);
                }
                g.Total += Math.Max(1, s.Stack);
                g.Stacks.Add(s);
            }
            foreach (var g in by.Values)
            {
                // inside a group: best quality first, then the fullest stack (the take order, StoreView.TakePlan, relies on this)
                g.Stacks.Sort((a, b) => a.Quality != b.Quality ? b.Quality.CompareTo(a.Quality) : b.Stack.CompareTo(a.Stack));
                Summarise(g);
            }
            return by.Values.ToList();
        }

        // Item detail r1: the group's sort values and cells from its stacks. A value the stacks disagree on shows as a range
        // ("q1-4", "40-100%", "12-35 dmg"), never one stack's number alone. Weight is the group's total.
        public static void Summarise(GroupInfo g)
        {
            int qMin = int.MaxValue, qMax = 0, dMin = int.MaxValue, dMax = -1, maxQ = 1, rank = 0;
            float sMin = float.MaxValue, sMax = float.MinValue, weight = 0f;
            var kind = StatKind.None;
            string statSame = null; bool statDiffer = false;
            var words = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            RarityInfo top = RarityInfo.None, low = null;
            foreach (var s in g.Stacks)
            {
                s.Cells = CellsOf(s);
                qMin = Math.Min(qMin, s.Quality); qMax = Math.Max(qMax, s.Quality); maxQ = Math.Max(maxQ, s.MaxQuality);
                if (s.DurabilityPct >= 0) { dMin = Math.Min(dMin, s.DurabilityPct); dMax = Math.Max(dMax, s.DurabilityPct); }
                if (s.Kind != StatKind.None) { kind = s.Kind; sMin = Math.Min(sMin, s.Stat); sMax = Math.Max(sMax, s.Stat); }
                if (statSame == null) statSame = s.Cells.Stat; else if (statSame != s.Cells.Stat) statDiffer = true;
                weight += s.Weight;
                if (s.Rarity != null && s.Rarity.Any) { words.Add(s.Rarity.Name); if (s.Rarity.Rank > rank) { rank = s.Rarity.Rank; top = s.Rarity; } if (low == null || s.Rarity.Rank < low.Rank) low = s.Rarity; }
            }
            if (g.Stacks.Count == 0) { qMin = qMax = 1; }
            g.MaxQuality = maxQ; g.TopQuality = qMax; g.TopDurability = dMax; g.TopStat = kind == StatKind.None ? 0f : sMax; g.Weight = weight; g.TopRarity = rank;
            g.RarityWords = string.Join(" ", words);
            int marked = 0; foreach (var s in g.Stacks) if (s.Rarity != null && s.Rarity.Any) marked++;
            g.Cells = new Cells
            {
                Quality = Columns.QualityRange(qMin, qMax, maxQ),
                Durability = Columns.DurabilityRange(dMax < 0 ? -1 : dMin, dMax),
                Stat = kind == StatKind.None ? "" : statDiffer && sMin != sMax ? Columns.Range(kind, sMin, sMax, statSame) : statDiffer ? "" : statSame ?? "",
                Weight = Columns.Weight(weight),
                Rarity = rank == 0 ? "" : marked == g.Stacks.Count && words.Count == 1 ? top.Text : marked == g.Stacks.Count ? $"{low.Name}-{top.Name}" : $"{marked} {top.Name}",
            };
        }

        public static Cells CellsOf(StackInfo s) => new Cells
        {
            Quality = Columns.Quality(s.Quality, s.MaxQuality),
            Durability = Columns.Durability(s.DurabilityPct),
            Stat = Columns.Stat(s.Kind, s.Stat, s.StatB, s.StatC),
            Weight = Columns.Weight(s.Weight),
            Rarity = s.Rarity == null ? "" : s.Rarity.Text,
        };

        // Item detail r1: the default direction of each sort (the one the first click on its header gives).
        public static bool DefaultDescending(SortBy by) => by != SortBy.Type && by != SortBy.Name;

        public static string Label(SortBy by, bool desc) => by + (desc ? " \u25bc" : " \u25b2");

        public static void Sort(List<GroupInfo> groups, SortBy by) => Sort(groups, by, DefaultDescending(by));

        // Pinned groups first whatever the sort; then the chosen value in the chosen direction; ties by name, then key (stable).
        // Item detail r1: the stacks inside each group follow the same sort (a stack-level value where there is one; the group
        // sorts Amount by total, a stack by its count). Nothing here moves a slot: the inventory is read, never written.
        public static void Sort(List<GroupInfo> groups, SortBy by, bool descending)
        {
            int dir = descending ? -1 : 1;
            Comparison<GroupInfo> byName = (a, b) =>
            {
                int c = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                return c != 0 ? c : string.CompareOrdinal(a.Key, b.Key);
            };
            Comparison<GroupInfo> cmp;
            switch (by)
            {
                case SortBy.Amount: cmp = (a, b) => a.Total != b.Total ? dir * a.Total.CompareTo(b.Total) : byName(a, b); break;
                case SortBy.Type: cmp = (a, b) => a.TypeOrder != b.TypeOrder ? dir * a.TypeOrder.CompareTo(b.TypeOrder) : byName(a, b); break;
                case SortBy.Quality: cmp = (a, b) => a.TopQuality != b.TopQuality ? dir * a.TopQuality.CompareTo(b.TopQuality) : byName(a, b); break;
                case SortBy.Durability: cmp = (a, b) => a.TopDurability != b.TopDurability ? dir * a.TopDurability.CompareTo(b.TopDurability) : byName(a, b); break;
                case SortBy.Stat: cmp = (a, b) => a.TopStat != b.TopStat ? dir * a.TopStat.CompareTo(b.TopStat) : byName(a, b); break;
                case SortBy.Weight: cmp = (a, b) => a.Weight != b.Weight ? dir * a.Weight.CompareTo(b.Weight) : byName(a, b); break;
                case SortBy.Rarity: cmp = (a, b) => a.TopRarity != b.TopRarity ? dir * a.TopRarity.CompareTo(b.TopRarity) : byName(a, b); break;
                default: cmp = (a, b) => dir * byName(a, b); break;
            }
            groups.Sort((a, b) => a.Pinned != b.Pinned ? (a.Pinned ? -1 : 1) : cmp(a, b));
            foreach (var g in groups) SortStacks(g.Stacks, by, descending);
        }

        // Inside a group: the sort's value where a single stack has one, else the 0.9.0 order (best quality, then fullest).
        public static void SortStacks(List<StackInfo> stacks, SortBy by, bool descending)
        {
            int dir = descending ? -1 : 1;
            Comparison<StackInfo> fallback = (a, b) => a.Quality != b.Quality ? b.Quality.CompareTo(a.Quality) : b.Stack.CompareTo(a.Stack);
            Comparison<StackInfo> cmp;
            switch (by)
            {
                case SortBy.Amount: cmp = (a, b) => a.Stack != b.Stack ? dir * a.Stack.CompareTo(b.Stack) : fallback(a, b); break;
                case SortBy.Quality: cmp = (a, b) => a.Quality != b.Quality ? dir * a.Quality.CompareTo(b.Quality) : fallback(a, b); break;
                case SortBy.Durability: cmp = (a, b) => a.DurabilityPct != b.DurabilityPct ? dir * a.DurabilityPct.CompareTo(b.DurabilityPct) : fallback(a, b); break;
                case SortBy.Stat: cmp = (a, b) => a.Stat != b.Stat ? dir * a.Stat.CompareTo(b.Stat) : fallback(a, b); break;
                case SortBy.Weight: cmp = (a, b) => a.Weight != b.Weight ? dir * a.Weight.CompareTo(b.Weight) : fallback(a, b); break;
                case SortBy.Rarity: cmp = (a, b) => (a.Rarity?.Rank ?? 0) != (b.Rarity?.Rank ?? 0) ? dir * (a.Rarity?.Rank ?? 0).CompareTo(b.Rarity?.Rank ?? 0) : fallback(a, b); break;
                default: cmp = fallback; break;
            }
            stacks.Sort(cmp);
        }

        // Item detail r1: the Rarity sort is offered only when some stored stack carries a rarity mark.
        public static bool AnyRarity(List<GroupInfo> groups)
        {
            foreach (var g in groups) if (g.TopRarity > 0) return true;
            return false;
        }

        // The flat list the window scrolls: a row per matching group, plus a row per stack under each expanded group. O(stacks);
        // rebuilt only after the inventory, the query, the sort, the pins or an expand changes, never per frame.
        public static List<ViewRow> Rows(List<GroupInfo> sortedGroups, string query, ISet<string> expanded)
        {
            var rows = new List<ViewRow>(sortedGroups.Count);
            foreach (var g in sortedGroups)
            {
                if (!Matches(query, g.Name, g.Prefab, g.Type, g.RarityWords)) continue;
                rows.Add(new ViewRow { Group = g });
                if (expanded != null && expanded.Contains(g.Key))
                    foreach (var s in g.Stacks) rows.Add(new ViewRow { Group = g, Stack = s });
            }
            return rows;
        }

        // Virtualisation: which slice of rows the window builds. first row from the scroll fraction, at most `visible` rows.
        public static (int first, int count) Window(int total, int visible, float scroll01)
        {
            if (total <= 0 || visible <= 0) return (0, 0);
            int maxFirst = Math.Max(0, total - visible);
            float s = scroll01 < 0 ? 0 : scroll01 > 1 ? 1 : scroll01;
            int first = (int)Math.Round(s * maxFirst);
            return (first, Math.Min(visible, total - first));
        }

        // Take X across a group's stacks: how much from each, best quality first, then the fullest stack. Never more than is stored.
        // Item detail r1: the view may now list a group's stacks in another order (the chosen sort); the take order is unchanged.
        public static List<(StackInfo stack, int amount)> TakePlan(GroupInfo g, long want)
        {
            var plan = new List<(StackInfo, int)>();
            var order = new List<StackInfo>(g.Stacks);
            order.Sort((a, b) => a.Quality != b.Quality ? b.Quality.CompareTo(a.Quality) : b.Stack.CompareTo(a.Stack));
            foreach (var s in order)
            {
                if (want <= 0) break;
                int n = (int)Math.Min(want, s.Stack);
                if (n > 0) { plan.Add((s, n)); want -= n; }
            }
            return plan;
        }
    }
}
