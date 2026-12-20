// 0.7.0: an operable door in the doorway of every building (the author, from a game client, 2026-12-17: "Is it possible to use
// standard Valheim doors in their models? If so, they would need to be operable.").
// How the game's own Door works (decompiled CLIENT/SERVER assembly_valheim 1.0.32, tools/ilspycmd -t Door -> /tmp/h495-door/Door.cs):
// it is a Hoverable + Interactable on a piece with ITS OWN ZNetView; Awake (33-45) takes GetComponent<ZNetView>() on its own object,
// registers the routed RPC "UseDoor" and polls UpdateState every 0.2 s (47-59): when the ZDO's DataRevision moved it reads the int
// ZDOVars.s_state and drives an Animator ("state": 0 closed, 1 / -1 open either way, 61-79). Interact (124-163) sends InvokeRPC
// ("UseDoor", forward) to the ZDO's OWNER; RPC_UseDoor (204-226) on the owner writes s_state (ZDO.Set -> IncreaseDataRevision,
// decomp/ZDO.cs 402-408, 587-595, which the ZDOMan sync carries to every peer, ZDOPeer.ShouldSend 45-56). So a vanilla door needs
// a ZDO of its own and an Animator; neither can be borrowed by a child of our building, and a separately placed vanilla door piece
// could be removed on its own (not wanted). Hence this component, which does the same thing with the BUILDING's ZDO:
// - a child "sstruct_hinge" at the doorway's -x jamb (Layout.Hinge) carrying BuildingDoor (Hoverable + Interactable) and, under it,
//   "sstruct_leaf": one BoxCollider (layer piece, Layout.LeafLocal, identical on a headless server and a client) and, on a client
//   only, copies of the size's door part meshes scaled to that box (Models.PlaceOn);
// - state = int under Names.ZdoDoor in the building's ZDO (DoorRules: 0 closed, 1 open inward, -1 open outward); ABSENT (every
//   0.5.0-0.6.2 building) reads 0 = closed. Read on the same 0.2 s DataRevision poll as the game's door; applied as the hinge's yaw
//   (DoorRules.Yaw), so the collider turns with the leaf: closed it fills the doorway, open it stands along the jamb.
// - Interact sends Names.RpcDoor(state wanted) to the owner (ZNetView.InvokeRPC -> ZRoutedRpc to m_zdo.GetOwner(), ZNetView.cs
//   343-346); the owner validates (DoorRules.Valid) and writes the key; every peer, late joiners included, sees the key with the ZDO.
//   If the ZDO has no owner yet (nobody near has been given it) the user claims it first (ZNetView.ClaimOwnership, 256-262), as the
//   game does for other unowned pieces; the RPC then runs locally.
// Hover: Player.FindHoverObject hits the leaf collider and Hud takes GetComponentInParent<Hoverable>() from it, which is this
// component (on the hinge, below the root's Container), so looking at the door says open/close door and looking at any wall still
// opens the storage window (/tmp/h495-door/Player.cs 4274-4312, Hud.cs 860-864). Player.Interact takes GetComponentInParent<Interactable>
// the same way (4315-4330). No swing animation: the leaf turns 90 degrees in one step (nothing seen in a client; TESTPLAN F).
using StorageStructures.Logic;
using UnityEngine;

namespace StorageStructures
{
    public sealed class BuildingDoor : MonoBehaviour, Hoverable, Interactable
    {
        public static readonly int DoorKey = Names.ZdoDoor.GetStableHashCode();
        public const string HingeName = "sstruct_hinge", LeafName = "sstruct_leaf";

        ZNetView nview;
        float leafPlaneZ;        // Layout.LeafPlane(d), in the building's frame
        uint lastRevision = uint.MaxValue;
        bool registered;
        int shown = DoorRules.Closed;

        // Build the hinge + leaf under `root` for size `d`; `doorPrefab` null (headless or missing part) = collider only.
        public static BuildingDoor Attach(SizeDef d, GameObject root, GameObject doorPrefab)
        {
            var hg = Layout.Hinge(d.Size, d.W, d.H, d.D);
            var hinge = new GameObject(HingeName);
            hinge.transform.SetParent(root.transform, false);
            hinge.transform.localPosition = new Vector3(hg.x, hg.y, hg.z);
            var door = hinge.AddComponent<BuildingDoor>();
            door.leafPlaneZ = Layout.LeafPlane(d.D);
            var box = Layout.LeafLocal(d.Size, d.W, d.H, d.D);
            var leaf = new GameObject(LeafName);
            int layer = LayerMask.NameToLayer("piece");
            leaf.layer = layer >= 0 ? layer : root.layer;
            leaf.transform.SetParent(hinge.transform, false);
            leaf.transform.localPosition = new Vector3(box.Cx, box.Cy, box.Cz);
            leaf.AddComponent<BoxCollider>().size = new Vector3(box.Sx, box.Sy, box.Sz);
            if (doorPrefab) Models.PlaceOn(hinge.transform, 0, box, doorPrefab);
            return door;
        }

        void Awake()
        {
            nview = GetComponentInParent<ZNetView>();
            InvokeRepeating(nameof(Poll), 0f, 0.2f);
        }

        bool Live => nview && nview.IsValid();

        void Poll()
        {
            if (!Live) return;                      // placement ghost (its ZNetView is destroyed) or not yet in the world
            if (!registered) { nview.Register<int>(Names.RpcDoor, RPC_Door); registered = true; }
            uint rev = nview.GetZDO().DataRevision;
            if (rev == lastRevision) return;
            lastRevision = rev;
            Show(nview.GetZDO().GetInt(DoorKey, DoorRules.Closed));
        }

        void Show(int state)
        {
            shown = DoorRules.Valid(state) ? state : DoorRules.Closed;
            transform.localRotation = Quaternion.Euler(0f, DoorRules.Yaw(shown), 0f);
        }

        public int State => Live ? nview.GetZDO().GetInt(DoorKey, DoorRules.Closed) : DoorRules.Closed;

        public string GetHoverName() => DoorRules.NameToken;
        public float GetHoverOffset() => 0f;

        public string GetHoverText()
        {
            if (!Live) return "";
            if (!PrivateArea.CheckAccess(transform.position, 0f, false)) return Localization.instance.Localize(DoorRules.NameToken + "\n$piece_noaccess");
            return Localization.instance.Localize(DoorRules.HoverText(DoorRules.NameToken, State));
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || !Live) return false;
            if (!PrivateArea.CheckAccess(transform.position)) return true;
            var root = nview.transform;
            float dz = root.InverseTransformPoint(user.transform.position).z - leafPlaneZ;
            int next = DoorRules.Next(State, DoorRules.UserOutside(dz));
            if (!nview.HasOwner()) nview.ClaimOwnership();
            nview.InvokeRPC(Names.RpcDoor, next);
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;

        // Owner only (the routed RPC is addressed to the owner; a stale copy on another peer ignores it). Bad values are ignored.
        void RPC_Door(long sender, int state)
        {
            if (!Live || !nview.IsOwner() || !DoorRules.Valid(state)) return;
            nview.GetZDO().Set(DoorKey, state);
            Poll();
        }
    }
}
