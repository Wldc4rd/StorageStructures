// Dev-only console commands for the first test run. Always registered (so every client knows the names); each refuses with one
// line unless the server-synced, admin-only [Dev] Console commands is true (Logic/DevGate.cs). Marked as cheats, so the game also
// wants devcommands. They act on the building under the crosshair.
//   sstruct_fill <slots> [seed]  fill that many empty slots with varied real items (full stacks, gear with quality,
//                           durability, crafter, some with custom data); deterministic for a given seed
//   sstruct_stat                 slots, rows, tier, serialized bytes, SHA-256 of the stored bytes, a canonical content hash,
//                           and the time to serialize and to load a copy
//   sstruct_upgrade              raise the tier by one (never shrinks)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using HarmonyLib;
using Jotunn.Entities;
using UnityEngine;

namespace StorageStructures
{
    static class Dev
    {
        // True when the command may run; otherwise the refusal line has been shown and the caller returns.
        public static bool Gate(string command, Terminal context)
        {
            string refusal = Logic.DevGate.Refusal(command, Plugin.DevCommandsOn);
            if (refusal == null) return true;
            Say(context, refusal);
            return false;
        }

        public static Container Hovered()
        {
            var player = Player.m_localPlayer;
            var go = player ? player.GetHoverObject() : null;
            var c = go ? go.GetComponentInParent<Container>() : null;
            return Warehouse.Is(c) ? c : null;
        }

        public static void Say(Terminal context, string text)
        {
            if (context != null) context.AddString(text);
            Plugin.Log.LogInfo(text);
        }

        public static string Hex(byte[] hash) => BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();

        // Container.m_loading (private) stops OnContainerChanged saving after every single AddItem.
        public static readonly AccessTools.FieldRef<Container, bool> Loading = AccessTools.FieldRefAccess<Container, bool>("m_loading");
        public static readonly System.Reflection.MethodInfo ContainerSave = AccessTools.Method(typeof(Container), "Save");
    }

    public sealed class FillCommand : ConsoleCommand
    {
        public override string Name => Logic.Names.CmdFill;
        public override string Help => "sstruct_fill <slots> [seed]: fill empty slots of the hovered warehouse with varied test items; sstruct_fill look: add the look stock (meads, trinkets, bars, food, arrows)";
        public override bool IsCheat => true;

        public override void Run(string[] args) => Run(args, null);

        public override void Run(string[] args, Terminal context)
        {
            if (!Dev.Gate(Name, context)) return;
            var c = Dev.Hovered();
            if (!c) { Dev.Say(context, "sstruct_fill: look at a warehouse first."); return; }
            bool look = args.Length >= 1 && args[0] == Logic.LookStock.Word;
            int want = 0;
            if (!look && (args.Length < 1 || !int.TryParse(args[0], out want) || want < 1)) { Dev.Say(context, Help); return; }
            int seed = args.Length > 1 && int.TryParse(args[1], out int s) ? s : 495;
            var nview = c.GetComponent<ZNetView>();
            if (c.IsInUse()) { Dev.Say(context, "sstruct_fill: close the warehouse first."); return; }
            nview.ClaimOwnership();   // only the owner's changes are saved (Container.OnContainerChanged, game code)

            var inv = c.GetInventory();
            var sw = Stopwatch.StartNew();
            int added;
            Dev.Loading(c) = true;
            var missing = new List<string>();
            try { added = look ? FillLook(inv, missing, new System.Random(seed)) : Fill(inv, want, seed); }
            finally { Dev.Loading(c) = false; }
            if (added < 0) { Dev.Say(context, "sstruct_fill: no items found in ObjectDB."); return; }
            if (missing.Count > 0) Dev.Say(context, "sstruct_fill look: not in this game, skipped: " + string.Join(", ", missing));
            Dev.ContainerSave.Invoke(c, null);   // one save for the whole fill
            sw.Stop();
            Dev.Say(context, $"sstruct_fill: added {added} stacks (seed {seed}) in {sw.ElapsedMilliseconds} ms; now {inv.NrOfItems()} of {inv.GetWidth() * inv.GetHeight()} slots.");
        }

        // Fill up to `want` empty slots, top-left first, with the seeded item sequence. Shared by sstruct_fill and the self-test, so both
        // produce the same contents for the same seed. Returns the stacks added, or -1 when ObjectDB has no items.
        public static int Fill(Inventory inv, int want, int seed)
        {
            var pool = ItemPool();
            if (pool.Count == 0) return -1;
            var rng = new System.Random(seed);
            int added = 0;
            for (int y = 0; y < inv.GetHeight() && added < want; y++)
                for (int x = 0; x < inv.GetWidth() && added < want; x++)
                {
                    if (inv.GetItemAt(x, y) != null) continue;
                    if (AddOne(inv, pool[rng.Next(pool.Count)], new Vector2i(x, y), rng)) added++;
                }
            return added;
        }

        // The look stock (Logic.LookStock): each kind's stacks, full, one empty slot each, top-left first. A kind the game lacks is listed
        // in `missing`. Returns stacks added, or -1 when ObjectDB is not there.
        public static int FillLook(Inventory inv, List<string> missing, System.Random rng)
        {
            if (!ObjectDB.instance) return -1;
            int added = 0, x = 0, y = 0;
            foreach (var (prefab, stacks) in Logic.LookStock.Entries())
            {
                var go = ObjectDB.instance.GetItemPrefab(prefab);
                var drop = go ? go.GetComponent<ItemDrop>() : null;
                if (!drop || drop.m_itemData?.m_shared == null) { missing.Add(prefab); continue; }
                for (int k = 0; k < stacks; k++)
                {
                    while (y < inv.GetHeight() && inv.GetItemAt(x, y) != null) { if (++x >= inv.GetWidth()) { x = 0; y++; } }
                    if (y >= inv.GetHeight()) return added;
                    if (AddOne(inv, drop, new Vector2i(x, y), rng)) added++;
                }
            }
            return added;
        }

        static List<ItemDrop> ItemPool()
        {
            var list = new List<ItemDrop>();
            foreach (var go in ObjectDB.instance.m_items)
            {
                var drop = go ? go.GetComponent<ItemDrop>() : null;
                if (!drop || drop.m_itemData?.m_shared == null) continue;
                var shared = drop.m_itemData.m_shared;
                if (shared.m_questItem || shared.m_icons == null || shared.m_icons.Length == 0) continue;
                list.Add(drop);
            }
            return list.OrderBy(d => d.name, StringComparer.Ordinal).ToList();   // stable order: same seed, same fill
        }

        static bool AddOne(Inventory inv, ItemDrop drop, Vector2i at, System.Random rng)
        {
            var shared = drop.m_itemData.m_shared;
            bool stackable = shared.m_maxStackSize > 1;
            // Full stacks, so no new stack merges into an earlier one and every call takes exactly one slot.
            int stack = stackable ? shared.m_maxStackSize : 1;
            int quality = shared.m_maxQuality > 1 ? rng.Next(1, shared.m_maxQuality + 1) : 1;
            bool crafted = !stackable && rng.Next(2) == 0;
            long crafterId = crafted ? 1_000_000L + rng.Next(1000) : 0L;
            string crafterName = crafted ? "Tester" + rng.Next(100) : "";
            var item = inv.AddItem(drop.name, stack, quality, 0, crafterId, crafterName, at, false, false, false);
            if (item == null) return false;
            if (shared.m_useDurability) item.m_durability = item.GetMaxDurability() * (float)(0.1 + 0.9 * rng.NextDouble());
            if (!stackable && rng.Next(10) == 0) item.m_customData["sstruct_test"] = "note " + rng.Next(10000);
            return true;
        }
    }

    public sealed class StatCommand : ConsoleCommand
    {
        public override string Name => Logic.Names.CmdStat;
        public override string Help => "sstruct_stat: size, serialized bytes, hashes and timings of the hovered warehouse";
        public override bool IsCheat => true;

        public override void Run(string[] args) => Run(args, null);

        public override void Run(string[] args, Terminal context)
        {
            if (!Dev.Gate(Name, context)) return;
            var c = Dev.Hovered();
            if (!c) { Dev.Say(context, "sstruct_stat: look at a warehouse first."); return; }
            var m = Measure.Of(c);
            Dev.Say(context, $"sstruct_stat: zdo {m.Zdo} size {Warehouse.SizeOf(c)} tier {m.Tier} rows {m.Rows} width {m.Width} stacks {m.Stacks} items {m.Items}");
            Dev.Say(context, $"sstruct_stat: stored bytes {m.StoredBytes} sha256 {m.StoredSha}");
            Dev.Say(context, $"sstruct_stat: live bytes {m.LiveBytes} sha256 {m.LiveSha} (equal to stored: {m.StoredSha == m.LiveSha})");
            Dev.Say(context, $"sstruct_stat: canonical {m.Canonical} (scratch copy: {m.ScratchCanonical}, {m.ScratchStacks} stacks)");
            Dev.Say(context, $"sstruct_stat: serialize {m.SerializeMs:F1} ms, load copy {m.LoadCopyMs:F1} ms");
            // 0.9.0 round 2: the shown-contents counts of this building on THIS client (the author's measurement, his 3.4): what the
            // presenter has drawn now, so `sstruct_fill 2400` then `sstruct_stat` gives the real model and renderer numbers.
            var pr = Display.ShelfPresenter.Of(c);
            if (pr == null) Dev.Say(context, "sstruct_stat: shown contents: no presenter on this building (headless, display off at load, or Shown FAILED).");
            else if (pr.Plan == null) Dev.Say(context, "sstruct_stat: shown contents: not drawn yet (too far, Show contents off, or waiting for its first check).");
            // In section mode the building is drawn from its section plan: say that line (units, modular and generic), not the bays'.
            else if (pr.Sections != null) Dev.Say(context, "sstruct_stat: " + pr.SectionStatLine(c.m_name, Display.IndexBinding.For(c).Current(), pr.Sections, 0, 0, 0));
            else Dev.Say(context, "sstruct_stat: " + pr.StatLine(c.m_name, Display.IndexBinding.For(c).Current(), pr.Plan, 0, 0, 0));
        }
        // Order-independent content hash over what a player cares about: prefab, slot, stack, quality, variant, crafter,
        // custom data, world level, and durability in hundredths ROUNDED (the save writes int(d*100) and loads it as int*0.01f; rounding
        // makes a loaded copy hash stably, while an in-memory value can still differ from its own saved copy by one hundredth).
        public static string Canonical(Inventory inv)
        {
            var lines = new List<string>();
            foreach (var i in inv.GetAllItems())
            {
                string prefab = i.m_dropPrefab ? i.m_dropPrefab.name : i.m_shared.m_name;
                string custom = string.Join(",", i.m_customData.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key + "=" + kv.Value));
                lines.Add($"{i.m_gridPos.x},{i.m_gridPos.y}|{prefab}|{i.m_stack}|{i.m_quality}|{i.m_variant}|{i.m_crafterID}|{i.m_crafterName}|"
                    + $"{Mathf.RoundToInt(i.m_durability * 100f)}|{i.m_worldLevel}|{custom}");
            }
            lines.Sort(StringComparer.Ordinal);
            using (var sha = SHA256.Create())
                return Dev.Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(string.Join("\n", lines))));
        }
    }

    // One measurement of a building's stored contents, shared by sstruct_stat and the self-test.
    public sealed class Measure
    {
        public string Zdo, StoredSha, LiveSha, Canonical, ScratchCanonical;
        public int Tier, Rows, Width, Stacks, Items, StoredBytes, LiveBytes, ScratchStacks;
        public double SerializeMs, LoadCopyMs;

        public static Measure Of(Container c)
        {
            var zdo = Warehouse.Zdo(c);
            var inv = c.GetInventory();
            byte[] stored = zdo?.GetByteArray(ZDOVars.s_items);
            // Serialize the live inventory the way Container.Save does (Inventory.Save into a ZPackage).
            var sw = Stopwatch.StartNew();
            var pkg = new ZPackage();
            inv.Save(pkg);
            byte[] live = pkg.GetArray();
            double saveMs = sw.Elapsed.TotalMilliseconds;
            // Load a copy into a scratch inventory of the same size: the per-load cost every watching client pays.
            sw.Restart();
            var scratch = new Inventory("sstruct_scratch", null, inv.GetWidth(), inv.GetHeight());
            scratch.Load(new ZPackage(live));
            double loadMs = sw.Elapsed.TotalMilliseconds;
            var m = new Measure
            {
                Zdo = zdo?.m_uid.ToString(), Tier = Warehouse.Tier(c), Rows = inv.GetHeight(), Width = inv.GetWidth(),
                Stacks = inv.NrOfItems(), Items = inv.NrOfItemsIncludingStacks(), StoredBytes = stored?.Length ?? 0, LiveBytes = live.Length,
                SerializeMs = saveMs, LoadCopyMs = loadMs, Canonical = StatCommand.Canonical(inv), ScratchCanonical = StatCommand.Canonical(scratch),
                ScratchStacks = scratch.NrOfItems(),
            };
            using (var sha = SHA256.Create())
            {
                m.StoredSha = stored == null ? "none" : Dev.Hex(sha.ComputeHash(stored));
                m.LiveSha = Dev.Hex(sha.ComputeHash(live));
            }
            return m;
        }
    }

    public sealed class UpgradeCommand : ConsoleCommand
    {
        public override string Name => Logic.Names.CmdUpgrade;
        public override string Help => "sstruct_upgrade: raise the hovered warehouse one tier (never shrinks)";
        public override bool IsCheat => true;

        public override void Run(string[] args) => Run(args, null);

        public override void Run(string[] args, Terminal context)
        {
            if (!Dev.Gate(Name, context)) return;
            var c = Dev.Hovered();
            if (!c) { Dev.Say(context, "sstruct_upgrade: look at a warehouse first."); return; }
            int tier = Warehouse.Tier(c);
            Dev.Say(context, Warehouse.RequestUpgrade(c)
                ? $"sstruct_upgrade: asked the owner to go from tier {tier} to {tier + 1} ({Plugin.Rows(tier + 1)} rows); free (dev command)."
                : $"sstruct_upgrade: already at the top tier of this size ({tier}).");
        }
    }
}
