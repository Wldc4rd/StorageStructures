// 0.7.0. The building door's state rules, pure (no Unity), checked in tests/DoorTests.cs. The game's own Door (decompiled,
// /tmp/h495-door/Door.cs: Awake 33-45, RPC_UseDoor 204-226) keeps an int "state" in ITS OWN ZDO: 0 closed, 1 open one way, -1 the
// other, chosen from the user's side; any open state closes. Ours keeps the same three values in the BUILDING's ZDO under
// Names.ZdoDoor (src/Door.cs), so the building stays one ZDO and an old building (key absent, GetInt -> 0) loads closed.
namespace StorageStructures.Logic
{
    public static class DoorRules
    {
        public const int Closed = 0, OpenIn = 1, OpenOut = -1;
        public const string NameToken = "$sstruct_door";

        public static bool Valid(int state) => state == Closed || state == OpenIn || state == OpenOut;
        public static bool IsOpen(int state) => state == OpenIn || state == OpenOut;

        // The user is outside when on the +z (front) side of the leaf's plane, in the building's own frame.
        public static bool UserOutside(float dzFromLeafPlane) => dzFromLeafPlane > 0f;

        // A closed door opens AWAY from its user (inward from outside, outward from inside), like the game's door; an open one closes.
        public static int Next(int state, bool userOutside) => IsOpen(state) ? Closed : (userOutside ? OpenIn : OpenOut);

        // Yaw of the hinge about the vertical: the leaf hangs along the hinge's +x when closed (Layout.LeafLocal); +90 turns it onto -z
        // (into the building), -90 onto +z (outside). Unknown values show closed.
        public static float Yaw(int state) => state == OpenIn ? 90f : state == OpenOut ? -90f : 0f;

        // Hover text with the game's own door tokens ($piece_door_open / $piece_door_close, Door.GetHoverText 108-115).
        public static string HoverText(string name, int state)
            => name + "\n[<color=yellow><b>$KEY_Use</b></color>] " + (IsOpen(state) ? "$piece_door_close" : "$piece_door_open");
    }
}
