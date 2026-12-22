using System;
using System.IO;
using System.Text.RegularExpressions;

using Colossal.Logging;
using Colossal.PSI.Environment;

using Game;
using Game.SceneFlow;

using HarmonyLib;

namespace FasterStartup
{
    /// <summary>What the shared files know as the mod.</summary>
    internal static class Mod
    {
        public static readonly ILog Log = LogManager.GetLogger("FasterStartup.Early").SetShowsErrorsInUI(false);
    }

    /// <summary>
    /// The lookups of the local mod Faster Startup, in place before the game registers the first mod. The local mod
    /// asks for the state under this name and leaves out its own.
    /// </summary>
    internal static class Early
    {
        public const string StateName = "FasterStartup.Early";

        public static void Apply()
        {
            string local = Path.Combine(EnvPath.kUserDataPath, "Mods", "FasterStartup", "FasterStartup.dll");
            string settings = Path.Combine(EnvPath.kUserDataPath, "ModsSettings", "FasterStartup", "FasterStartup.coc");
            string version = typeof(Early).Assembly.GetName().Version.ToString(3);
            if (!File.Exists(local))
            {
                Mod.Log.Info($"v{version}: Faster Startup is not installed, nothing to do");
                return;
            }
            if (File.Exists(settings) && IsOff(File.ReadAllText(settings)))
            {
                Mod.Log.Info($"v{version}: turned off in the options of Faster Startup");
                return;
            }
            if (!CountStart())
            {
                Mod.Log.Warn($"v{version}: the last {MaxUnfinished} starts did not reach the main menu, so this one goes without; the next one tries again");
                return;
            }
            Mod.Log.Info($"v{version}: before the mods");
            LookupPatches.Apply(new Harmony("nekonekoinu.FasterStartup.Early"));
            AppDomain.CurrentDomain.SetData(StateName, (Func<string>)(() => LookupPatches.State));
        }

        private const int MaxUnfinished = 2;

        private static string s_CountFile;

        /// <summary>
        /// Counts the starts that never got to the main menu. After two in a row (crashed, or closed by the player) one
        /// start goes without the speed-up, so a problem with it cannot keep the player out of the game.
        /// </summary>
        private static bool CountStart()
        {
            GameManager game = GameManager.instance;
            if (game == null)
            {
                return true;   // no way to tell when the start is over
            }
            string file = Path.Combine(EnvPath.kUserDataPath, "ModsData", "FasterStartup", "early_unfinished_starts.txt");
            int unfinished = ReadCount(file);
            if (unfinished >= MaxUnfinished)
            {
                File.Delete(file);
                return false;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, (unfinished + 1).ToString());
            s_CountFile = file;
            game.onGameLoadingComplete += OnLoadingComplete;
            return true;
        }

        internal static int ReadCount(string file)
        {
            return File.Exists(file) && int.TryParse(File.ReadAllText(file), out int count) ? count : 0;
        }

        private static void OnLoadingComplete(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
        {
            try
            {
                GameManager.instance.onGameLoadingComplete -= OnLoadingComplete;
                File.Delete(s_CountFile);
            }
            catch (Exception exception)
            {
                Mod.Log.Warn(exception, "The start could not be marked as finished");
            }
        }

        // The game writes only what differs from the default, which is on.
        internal static bool IsOff(string settings)
        {
            return Regex.IsMatch(settings, "\"Enabled\"\\s*:\\s*false", RegexOptions.IgnoreCase);
        }
    }
}
