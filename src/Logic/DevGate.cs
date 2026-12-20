// . The gate in front of the three dev console commands, pure so tests/ can check it. The commands are ALWAYS registered
// (Plugin.Awake); each refuses at run time with one line unless [Dev] Console commands is on. That setting is server-synced and
// admin-only (Jotunn IsAdminOnly), so the server's value decides on every client and a player's own default of false no longer
// turns the commands into "not a recognized command".
namespace StorageStructures.Logic
{
    public static class DevGate
    {
        public const string Setting = "[Dev] Console commands";
        public static readonly string[] Commands = { "sstruct_fill", "sstruct_stat", "sstruct_upgrade" };

        // null when the command may run; otherwise the one-line refusal to show the player.
        public static string Refusal(string command, bool devCommandsOn)
        {
            if (devCommandsOn) return null;
            return command + ": dev commands are off on this server (" + Setting + " = false, an admin-only server setting).";
        }
    }
}
