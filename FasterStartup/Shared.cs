using System;
using System.IO;

namespace FasterStartup
{
    /// <summary>
    /// What the mod on Paradox Mods and the speed-up in the game's folder agree on. Compiled into both. They can be of
    /// different versions (the mod updates itself, the speed-up only by the button), so nothing here may change its meaning.
    /// </summary>
    internal static class Shared
    {
        /// <summary>AppDomain data: Func&lt;string&gt; with the state of the speed-up, one of the values below.</summary>
        public const string StateData = "FasterStartup.Early";

        /// <summary>AppDomain data: Func&lt;string&gt; with the time this start took ("6:07"), "-" while it is not known.</summary>
        public const string TimeData = "FasterStartup.Early.Time";

        public const string On = "on";
        public const string Partly = "partly";
        /// <summary>The game's code is not what the speed-up expects.</summary>
        public const string Off = "off";
        /// <summary>Turned off in the options.</summary>
        public const string Disabled = "disabled";
        /// <summary>Left out as a precaution, after starts that did not reach the main menu.</summary>
        public const string Paused = "paused";
        /// <summary>Left out because the mod itself was gone at the last starts.</summary>
        public const string Orphaned = "orphaned";

        public static string DataFolder(string userData)
        {
            return Path.Combine(userData, "ModsData", "FasterStartup");
        }

        public static string SettingsFile(string userData)
        {
            return Path.Combine(userData, "ModsSettings", "FasterStartup", "FasterStartup.coc");
        }

        /// <summary>
        /// The number of starts since the mod was last loaded. The speed-up counts up, the mod deletes the file; so the
        /// speed-up notices when the player has unsubscribed without removing it, and stops.
        /// </summary>
        public static string StartsWithoutModFile(string userData)
        {
            return Path.Combine(DataFolder(userData), "starts_without_mod.txt");
        }

        public static string Ask(string data)
        {
            return (AppDomain.CurrentDomain.GetData(data) as Func<string>)?.Invoke();
        }
    }
}
