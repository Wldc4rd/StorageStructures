// step 2a. The section table: which section of the warehouse an item model belongs to. It is DATA: every section's match
// rule is a plain string the admin can re-map in the config (Plugin.BindDisplayConfig), and the first section whose rule matches
// wins, in table order. No Unity types here.
//
// Rule syntax: terms separated by commas; a section takes an item when ANY term matches and no "except" term matches.
//   type:Trophy           ItemType name (ItemDrop.ItemData.ItemType), e.g. Shield, OneHandedWeapon, Material
//   skill:Spears          Skills.SkillType name
//   ammo:$ammo_arrows     m_shared.m_ammoType
//   tag:smelt_in          a derived fact (ItemFacts.Tags): smelt_in smelt_out smelt_fuel cook_in cook_out brew_in brew_out crop made food noicon
//   token:$item_coins     m_shared.m_name
//   Wood  / *Seeds / Bomb*   a drop-prefab name, * as wildcard (a bare term is a prefab name)
//   all                   anything (the catch-all)
//   !term                 an "except" term, e.g. "type:Consumable,!tag:food"
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageStructures.Display
{
    public sealed class Section
    {
        public string Id;        // stable key, used in config and the hover; never rename one that has shipped
        public string Title;     // shown name
        public string Look;      // the fixture it is drawn with (our own model, named after the Storehouse store it borrows from)
        public string Rule;      // the match rule (syntax above); the admin may replace it
        internal Term[] Any = new Term[0];
        internal Term[] Except = new Term[0];
    }

    internal readonly struct Term
    {
        public readonly string Kind, Value;
        public Term(string kind, string value) { Kind = kind; Value = value; }

        public bool Matches(ItemFacts f)
        {
            switch (Kind)
            {
                case "all": return true;
                case "type": return string.Equals(f.Type, Value, StringComparison.Ordinal);
                case "skill": return string.Equals(f.Skill, Value, StringComparison.Ordinal);
                case "ammo": return string.Equals(f.Ammo, Value, StringComparison.Ordinal);
                case "tag": return f.Tags.Contains(Value);
                case "token": return string.Equals(f.Token, Value, StringComparison.Ordinal);
                case "prefab": return f.Prefab != null && Wild.Match(Value, f.Prefab);
                default: return false;
            }
        }
    }

    internal static class Wild
    {
        // Case-insensitive match with * standing for any run of characters (prefab names from other mods vary in case: VAarrow_*).
        public static bool Match(string pattern, string text)
        {
            if (pattern.IndexOf('*') < 0) return string.Equals(pattern, text, StringComparison.OrdinalIgnoreCase);
            var parts = pattern.Split('*');
            int at = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                var p = parts[i];
                if (p.Length == 0) continue;
                if (i == 0)
                {
                    if (!text.StartsWith(p, StringComparison.OrdinalIgnoreCase)) return false;
                    at = p.Length;
                    continue;
                }
                if (i == parts.Length - 1)
                    return text.Length - p.Length >= at && text.EndsWith(p, StringComparison.OrdinalIgnoreCase);
                int k = text.IndexOf(p, at, StringComparison.OrdinalIgnoreCase);
                if (k < 0) return false;
                at = k + p.Length;
            }
            return true;
        }
    }

    public sealed class SectionTable
    {
        public const string OtherId = "other";
        readonly List<Section> sections = new List<Section>();
        public IReadOnlyList<Section> Sections => sections;
        public int Version { get; private set; }

        public static SectionTable Default()
        {
            var t = new SectionTable();
            foreach (var row in DefaultSections.Rows) t.Add(row[0], row[1], row[2], row[3]);
            return t;
        }

        public void Add(string id, string title, string look, string rule)
        {
            var s = new Section { Id = id, Title = title, Look = look };
            sections.Add(s);
            SetRule(s, rule);
        }

        // Replace one section's rule (the admin's config value). Returns false when the id is unknown.
        public bool SetRule(string id, string rule)
        {
            var s = sections.FirstOrDefault(x => x.Id == id);
            if (s == null) return false;
            SetRule(s, rule);
            return true;
        }

        void SetRule(Section s, string rule)
        {
            s.Rule = rule ?? "";
            var any = new List<Term>();
            var except = new List<Term>();
            foreach (var raw in s.Rule.Split(','))
            {
                var term = raw.Trim();
                if (term.Length == 0) continue;
                bool not = term[0] == '!';
                if (not) term = term.Substring(1).Trim();
                Term parsed;
                if (term == "all") parsed = new Term("all", "");
                else
                {
                    int colon = term.IndexOf(':');
                    string kind = colon > 0 ? term.Substring(0, colon).Trim().ToLowerInvariant() : "prefab";
                    string value = colon > 0 ? term.Substring(colon + 1).Trim() : term;
                    parsed = new Term(kind, value);
                }
                (not ? except : any).Add(parsed);
            }
            s.Any = any.ToArray();
            s.Except = except.ToArray();
            Version++;
        }

        // The section an item belongs to: the first whose rule takes it. An item no rule takes goes to "other" (it is always
        // stored and always counted; the table only decides where it is shown).
        public Section Classify(ItemFacts f)
        {
            Section other = null;
            foreach (var s in sections)
            {
                if (s.Id == OtherId) { other = s; continue; }
                if (Takes(s, f)) return s;
            }
            return other ?? (other = AddOther());
        }

        Section AddOther()
        {
            Add(OtherId, "Other", "shelf", "all");
            return sections[sections.Count - 1];
        }

        static bool Takes(Section s, ItemFacts f)
        {
            bool any = false;
            foreach (var t in s.Any) if (t.Matches(f)) { any = true; break; }
            if (!any) return false;
            foreach (var t in s.Except) if (t.Matches(f)) return false;
            return true;
        }
    }
}
