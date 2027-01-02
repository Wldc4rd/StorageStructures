// The three buildings as hammer pieces. 0.4.0: each is the vanilla wood chest cloned for its components (Container, ZNetView, Piece, WearNTear) with its look replaced by a composed shell (Models.cs); FALLBACK when too many vanilla parts are missing: the chest
// cloned and scaled at run time to the size's footprint, so its own collider scales with it and the whole body is the interaction
// surface. The build cost is a synced admin setting, re-read when it changes or arrives from the server.
using System.Collections.Generic;
using StorageStructures.Logic;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace StorageStructures
{
    public static class Pieces
    {
        static readonly Dictionary<Size, GameObject> prefabs = new Dictionary<Size, GameObject>();

        public static GameObject Prefab(Size s) => prefabs.TryGetValue(s, out var go) ? go : null;

        public static void Register()
        {
            foreach (var d in Settings.Sizes) Add(d);
            Icons.Report();   // 0.8.4: one warning line if any picture was not rendered
            AddLocalizations();
            foreach (var d in Settings.Sizes)
            {
                var def = d;
                def.BuildCost.SettingChanged += (_, __) => ApplyCost(def);
            }
            foreach (var d in Settings.Sizes) d.Health.SettingChanged += (_, __) => Tough.ReapplyAll();
            SynchronizationManager.OnConfigurationSynchronized += (_, __) => { foreach (var d in Settings.Sizes) ApplyCost(d); Tough.ReapplyAll(); };
            ItemManager.OnItemsRegistered += () => { foreach (var d in Settings.Sizes) ApplyCost(d); };
        }

        static void Add(SizeDef d)
        {
            if (PrefabManager.Instance.GetPrefab(d.Prefab)) return;
            var cfg = new PieceConfig
            {
                Name = d.Token,
                Description = d.Token + "_desc",
                PieceTable = PieceTables.Hammer,
                Category = PieceCategories.Furniture,
                CraftingStation = CraftingStations.Workbench,
            };
            // Registration needs a valid cost; the configured one replaces it as soon as ObjectDB is ready (ApplyCost).
            var parsed = Cost.Parse(d.BuildCost.Value, out _) ?? Cost.Parse(d.DefaultBuildCost, out _);
            foreach (var l in parsed) cfg.AddRequirement(new RequirementConfig(l.Prefab, l.Amount, 0, true));
            var piece = new CustomPiece(d.Prefab, Plugin.BaseChest, cfg);
            if (piece.PiecePrefab == null) { Plugin.Log.LogError($"Could not clone {Plugin.BaseChest}; {d.Prefab} is not added."); return; }
            var container = piece.PiecePrefab.GetComponentInChildren<Container>(true);
            if (!container) { Plugin.Log.LogError($"{Plugin.BaseChest} has no Container; {d.Prefab} is not added."); return; }
            container.m_name = d.Token;
            container.m_width = Plugin.Width;
            container.m_height = Plugin.Rows(Tiers.Min(d.Size));
            container.m_privacy = Container.PrivacySetting.Public;
            container.m_autoDestroyEmpty = false;
            // 0.4.0: a composed building shell (Models.cs); the scaled chest only when too many vanilla parts are missing.
            bool composed = Models.Compose(d, piece.PiecePrefab);
            Vector3 scale = composed ? Vector3.one : ScaleTo(piece.PiecePrefab, d);
            Tough.ApplyToPrefab(d, piece.PiecePrefab);
            // 0.8.4: the building's own hammer-menu picture, from the composed shell (client only; src/Icons.cs). The scaled-chest
            // fallback keeps the chest's own icon, which is then the right picture.
            if (composed) Icons.Render(d, piece.PiecePrefab);
            PieceManager.Instance.AddPiece(piece);
            prefabs[d.Size] = piece.PiecePrefab;
            Plugin.Log.LogInfo($"{d.Title} piece added as {d.Prefab}: tiers {Tiers.Min(d.Size)}-{Tiers.Max(d.Size)}, "
                + (composed ? $"composed shell {d.W} x {d.H} x {d.D} m." : $"FALLBACK look = {Plugin.BaseChest} scaled {scale.x:F2} x {scale.y:F2} x {scale.z:F2}."));
        }

        // Scale the chest so its mesh bounds match the footprint W x H x D (metres). Bounds from the meshes in the root's space.
        static Vector3 ScaleTo(GameObject root, SizeDef d)
        {
            var b = LocalBounds(root);
            if (b.size.x < 0.01f || b.size.y < 0.01f || b.size.z < 0.01f) { Plugin.Log.LogWarning($"{d.Prefab}: chest bounds unreadable; not scaled."); return Vector3.one; }
            var s = new Vector3(d.W / b.size.x, d.H / b.size.y, d.D / b.size.z);
            root.transform.localScale = Vector3.Scale(root.transform.localScale, s);
            return s;
        }

        static Bounds LocalBounds(GameObject root)
        {
            bool any = false;
            var bounds = new Bounds();
            var toRoot = root.transform.worldToLocalMatrix;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh) continue;
                var mb = mf.sharedMesh.bounds;
                var m = toRoot * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = m.MultiplyPoint3x4(corner);
                    if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; } else bounds.Encapsulate(p);
                }
            }
            return bounds;
        }

        // Re-read the build cost into the registered piece. A malformed value keeps the previous cost and logs why.
        public static void ApplyCost(SizeDef d)
        {
            var go = Prefab(d.Size);
            var piece = go ? go.GetComponent<Piece>() : null;
            if (!piece || !ObjectDB.instance) return;
            var lines = Cost.Parse(d.BuildCost.Value, out string err);
            if (lines == null) { Plugin.Log.LogWarning($"{d.Title} build cost '{d.BuildCost.Value}' ignored: {err}."); return; }
            var reqs = new List<Piece.Requirement>();
            foreach (var l in lines)
            {
                var item = ObjectDB.instance.GetItemPrefab(l.Prefab);
                var drop = item ? item.GetComponent<ItemDrop>() : null;
                if (!drop) { Plugin.Log.LogWarning($"{d.Title} build cost names unknown item '{l.Prefab}'; previous cost kept."); return; }
                reqs.Add(new Piece.Requirement { m_resItem = drop, m_amount = l.Amount, m_recover = true });
            }
            piece.m_resources = reqs.ToArray();
        }

        static void AddLocalizations()
        {
            var loc = LocalizationManager.Instance.GetLocalization();
            var t = new Dictionary<string, string>
            {
                { "sstruct_msg_notempty", "Empty the building before taking it down" },
                { "sstruct_door", "Door" },   // 0.7.0: hover name of the building door (src/Door.cs)
                { "sstruct_kinds_notshown", "kinds inside are not on display" },   // after the number (SmallRules.NotShownLine)
                { "sstruct_kind_notshown", "kind inside is not on display" },
            };
            foreach (var d in Settings.Sizes)
            {
                t[d.Token.Substring(1)] = d.Title;
                t[d.Token.Substring(1) + "_desc"] = d.Desc + " It cannot be taken down while it holds anything.";
            }
            loc.AddTranslation("English", t);
        }
    }
}
