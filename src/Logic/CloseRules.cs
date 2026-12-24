// r2, part A: when may our window let go of the building it serves? Plain C#; the facts are read in UI/WindowHooks.cs.
namespace StorageStructures.Logic
{
    public static class CloseRules
    {
        // After a call of InventoryGui.Hide: let go only when the screen really closed. Another mod may refuse the close (Harmony still
        // runs our postfixes then); the bag stays up, so the building stays held and our window stays as it was.
        public static bool LetGo(bool screenStillUp) => !screenStillUp;

        // The window serves a building whose game object is gone (left the loaded area, or destroyed): close, nothing is behind the panel.
        public static bool BuildingGone(bool serves, bool alive) => serves && !alive;

        // Too far away while holding the building: the screen is asked to close, and again only after this many seconds when another
        // mod refused (asking every frame would put that mod's question straight back on the screen).
        public const double AskAgainSeconds = 5;
        public static bool AskClose(bool tooFar, double sinceAsked) => tooFar && sinceAsked >= AskAgainSeconds;
    }
}
