// step 2a. The grouping index: from a container's stacks to sections -> distinct item models -> totals. Plain C#, no
// Unity types, so it compiles and is checked outside the game (tests/). The game side (IndexBinding.cs) feeds it ItemFacts and
// rebuilds it only after the inventory reports a change; the renderer (a later step) reads Sections and Revision.
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageStructures.Display
{
    public sealed class ModelEntry
    {
        public string Key;              // ItemFacts.ModelKey: the drop-prefab name, or "?token" without one
        public string Prefab;           // null when there is no drop prefab (shown as a sign only)
        public string Token;
        public string Type;             // the game's item type of the kind (ItemFacts.Type)
        public string Skill;            // and its skill (ItemFacts.Skill): tells a crossbow from a bow
        public int Stacks;              // how many stacks share this model
        public long Total;              // items across those stacks
        public int TopQuality = 1;      // the highest quality present (a fish's size, a weapon's level)
        public int ShownVariant;        // the variant of the stack with most items: the one copy that is drawn wears it
        public bool HasModel;
        public float FullnessSum;       // 0.9.0 round 2: sum over stacks of count / max stack size (display only; UnitPlan models per slot)
        public float Fullness => Stacks > 0 ? FullnessSum / Stacks : 0f;   // the kind's mean stack fullness, 0..1
        internal readonly Dictionary<int, long> byVariant = new Dictionary<int, long>();
        public IReadOnlyDictionary<int, long> ByVariant => byVariant;
    }

    public sealed class SectionEntry
    {
        public Section Section;
        public readonly List<ModelEntry> Models = new List<ModelEntry>();   // most plentiful first, then by key
        public int Stacks;
        public long Total;
        // Filled by Allot(): how many models get a place, and how many do not (never silent: the sign shows this number).
        public int Places;
        public int Shown => Math.Min(Places, Models.Count);
        public int NotShown => Models.Count - Shown;
    }

    public sealed class DisplayIndex
    {
        readonly SectionTable table;
        readonly Dictionary<string, SectionEntry> bySection = new Dictionary<string, SectionEntry>(StringComparer.Ordinal);
        public readonly List<SectionEntry> Sections = new List<SectionEntry>();   // table order, only sections with contents
        readonly Dictionary<string, Section> classified = new Dictionary<string, Section>(StringComparer.Ordinal);
        int classifiedAt = -1;
        public int Revision { get; private set; }   // +1 per rebuild; the renderer redraws a section only when its signature moved
        public int Stacks { get; private set; }
        public int Models { get; private set; }

        public DisplayIndex(SectionTable table) { this.table = table ?? SectionTable.Default(); }

        public SectionTable Table => table;

        public void Rebuild(IEnumerable<ItemFacts> stacks)
        {
            bySection.Clear();
            Sections.Clear();
            var models = new Dictionary<string, (ModelEntry entry, Section section)>(StringComparer.Ordinal);
            if (classifiedAt != table.Version) { classified.Clear(); classifiedAt = table.Version; }
            int stackCount = 0;
            foreach (var f in stacks)
            {
                if (f == null) continue;
                stackCount++;
                string key = f.ModelKey;
                if (!models.TryGetValue(key, out var m))
                {
                    // A model's section is classified once per table version; facts that decide it are the prefab's, not the stack's.
                    if (!classified.TryGetValue(key, out var s)) classified[key] = s = table.Classify(f);
                    m = (new ModelEntry { Key = key, Prefab = string.IsNullOrEmpty(f.Prefab) ? null : f.Prefab, Token = f.Token, Type = f.Type, Skill = f.Skill, HasModel = f.HasModel }, s);
                    models[key] = m;
                }
                var e = m.entry;
                int n = Math.Max(1, f.Stack);
                e.Stacks++;
                e.Total += n;
                e.FullnessSum += Math.Min(1f, n / (float)Math.Max(1, f.MaxStack));
                if (f.Quality > e.TopQuality) e.TopQuality = f.Quality;
                e.byVariant.TryGetValue(f.Variant, out long v);
                e.byVariant[f.Variant] = v + n;
            }
            foreach (var (entry, s) in models.Values)
            {
                entry.ShownVariant = entry.byVariant.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).First().Key;
                if (!bySection.TryGetValue(s.Id, out var se)) bySection[s.Id] = se = new SectionEntry { Section = s };
                se.Models.Add(entry);
                se.Stacks += entry.Stacks;
                se.Total += entry.Total;
            }
            foreach (var s in table.Sections)
                if (bySection.TryGetValue(s.Id, out var se))
                {
                    // Most plentiful first, so with fewer places than models the common goods show and the rare ones are counted.
                    se.Models.Sort((a, b) => b.Total != a.Total ? b.Total.CompareTo(a.Total) : string.CompareOrdinal(a.Key, b.Key));
                    Sections.Add(se);
                }
            Stacks = stackCount;
            Models = models.Count;
            Revision++;
        }

        // The same stock less a part of each kind (stacks, units), as an index of its own with this one's revision; kinds with nothing left are out.
        public DisplayIndex Less(Func<ModelEntry, (int stacks, long units)> part)
        {
            var o = new DisplayIndex(table) { Revision = Revision };
            foreach (var se in Sections)
            {
                var n = new SectionEntry { Section = se.Section };
                foreach (var m in se.Models)
                {
                    var (st, un) = part(m); int stacks = m.Stacks - st; long units = m.Total - un;
                    if (stacks <= 0 || units <= 0) continue;
                    var e = st == 0 && un == 0 ? m : new ModelEntry { Key = m.Key, Prefab = m.Prefab, Token = m.Token, Type = m.Type, Skill = m.Skill, HasModel = m.HasModel, TopQuality = m.TopQuality, ShownVariant = m.ShownVariant, Stacks = stacks, Total = units, FullnessSum = m.Fullness * stacks };
                    n.Models.Add(e); n.Stacks += stacks; n.Total += units;
                }
                if (n.Models.Count == 0) continue;
                n.Models.Sort((a, b) => b.Total != a.Total ? b.Total.CompareTo(a.Total) : string.CompareOrdinal(a.Key, b.Key));
                o.Sections.Add(n); o.bySection[se.Section.Id] = n; o.Stacks += n.Stacks; o.Models += n.Models.Count;
            }
            return o;
        }

        public SectionEntry Get(string sectionId) => bySection.TryGetValue(sectionId, out var se) ? se : null;

        // A section's content signature: the renderer compares it with the one it drew and rebuilds only the sections that moved.
        // Counts are bucketed (fill steps), so taking one arrow out does not redraw the arrow section.
        public static int Signature(SectionEntry se, int fillSteps = 4)
        {
            unchecked
            {
                int h = 17;
                foreach (var m in se.Models.Take(se.Shown))
                {
                    h = h * 31 + StableHash(m.Key);
                    h = h * 31 + m.ShownVariant;
                    h = h * 31 + FillStep(m.Total, fillSteps);
                }
                return h * 31 + se.NotShown;
            }
        }

        // 0..steps: how full a model's place looks. One step per doubling of its count, so 1, 2-3, 4-7 ... read as "more".
        public static int FillStep(long total, int steps)
        {
            if (total <= 0 || steps <= 0) return 0;
            int bits = 0;
            while (total > 1 && bits < 62) { total >>= 1; bits++; }
            return Math.Min(steps, 1 + bits / 2);
        }

        static int StableHash(string s)
        {
            unchecked
            {
                int h = 5381;
                foreach (char c in s) h = h * 33 ^ c;
                return h;
            }
        }

        // Give each section its places. `capacity` is how many models each section's fixture can show at this building size (the
        // layout's slot count per section id; a missing id is 0). What does not fit is counted (SectionEntry.NotShown) and the
        // fixture's sign says "+N more kinds", never left out silently. When a building has fewer fixtures than sections with
        // contents (a small shed), the shared shelf takes the overflow sections in order of total items (AllotShared).
        public void Allot(IReadOnlyDictionary<string, int> capacity)
        {
            foreach (var se in Sections)
                se.Places = capacity != null && capacity.TryGetValue(se.Section.Id, out int c) ? Math.Max(0, c) : 0;
        }

        // A small building: `fixtures` places for whole sections, each showing up to `perFixture` models; the sections with the most
        // items get a fixture, the rest get none and are listed on the building's sign with their kind counts.
        public List<SectionEntry> AllotShared(int fixtures, int perFixture)
        {
            var ranked = Sections.OrderByDescending(s => s.Total).ThenBy(s => s.Section.Id, StringComparer.Ordinal).ToList();
            for (int i = 0; i < ranked.Count; i++) ranked[i].Places = i < fixtures ? Math.Max(0, perFixture) : 0;
            return ranked.Skip(Math.Max(0, fixtures)).ToList();
        }
    }
}
