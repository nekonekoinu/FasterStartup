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
    /// <summary>What the other files know as the mod.</summary>
    internal static class Mod
    {
        public static readonly ModLog Log = new ModLog(LogManager.GetLogger("FasterStartup.Early").SetShowsErrorsInUI(false));

        public static readonly string Version = typeof(Mod).Assembly.GetName().Version.ToString(3);

        /// <summary>What is really in place, see Shared.</summary>
        public static string State { get; internal set; } = Shared.Off;
    }

    /// <summary>
    /// Shortens the start of the game with many mods. The game goes through every file of every mod again and again:
    /// once per mod while it registers the files, and once per referenced library while it works out what the code
    /// mods depend on. This gives the same answers from an index (LookupPatches).
    ///
    /// It has to be in place before the game looks at the first mod, which a mod cannot be for certain: when the
    /// connection to Paradox Mods is ready early, the game registers the mods before it loads any code mod. So this is
    /// started before the game (Entrypoint). The mod on Paradox Mods installs it and has its options.
    /// </summary>
    internal static class Early
    {
        private const int MaxUnfinished = 2;
        private const int MaxWithoutMod = 3;

        private static string s_CountFile;

        public static void Apply()
        {
            AppDomain.CurrentDomain.SetData(Shared.StateData, (Func<string>)(() => Mod.State));
            AppDomain.CurrentDomain.SetData(Shared.TimeData, (Func<string>)(() => StartupTimer.Summary));

            string userData = EnvPath.kUserDataPath;
            if (!CountStartWithoutMod(Shared.StartsWithoutModFile(userData)))
            {
                Mod.State = Shared.Orphaned;
                Mod.Log.Info($"v{Mod.Version}: the mod Faster Startup was not loaded at the last {MaxWithoutMod} starts, nothing to do");
                return;
            }
            if (!CountStart(Path.Combine(Shared.DataFolder(userData), "early_unfinished_starts.txt")))
            {
                Mod.State = Shared.Paused;
                Mod.Log.Warn($"v{Mod.Version}: the last {MaxUnfinished} starts did not reach the main menu, so this one goes without; the next one tries again");
                return;
            }

            string file = Shared.SettingsFile(userData);
            string settings = File.Exists(file) ? File.ReadAllText(file) : "";
            bool enabled = !Is(settings, "Enabled", false);
            bool waits = enabled && Is(settings, "ShortenWaits", true);
            bool detailed = Is(settings, "DetailedTiming", true);
            Mod.Log.Info($"v{Mod.Version}, before the mods: speed-up {(enabled ? "on" : "turned off in the options")}, shorter waits {(waits ? "on" : "off")}, detailed timing {(detailed ? "on" : "off")}");

            var harmony = new Harmony("nekonekoinu.FasterStartup");
            if (enabled)
            {
                LookupPatches.Apply(harmony);
            }
            Mod.State = enabled ? LookupPatches.State : Shared.Disabled;
            if (waits)
            {
                WaitPatches.Apply(harmony);
            }
            TimingPatches.Apply(harmony, detailed);
        }

        /// <summary>See Shared.StartsWithoutModFile. Without the mod there is no button to remove this, so it stops by itself.</summary>
        internal static bool CountStartWithoutMod(string file)
        {
            int count = ReadCount(file);
            if (count >= MaxWithoutMod)
            {
                return false;
            }
            WriteCount(file, count + 1);
            return true;
        }

        /// <summary>
        /// Counts the starts that never got to the main menu. After two in a row (crashed, or closed by the player) one
        /// start goes without the speed-up, so a problem with it cannot keep the player out of the game.
        /// </summary>
        private static bool CountStart(string file)
        {
            GameManager game = GameManager.instance;
            if (game == null)
            {
                return true;   // no way to tell when the start is over
            }
            int unfinished = ReadCount(file);
            if (unfinished >= MaxUnfinished)
            {
                File.Delete(file);
                return false;
            }
            WriteCount(file, unfinished + 1);
            s_CountFile = file;
            game.onGameLoadingComplete += OnLoadingComplete;
            return true;
        }

        internal static int ReadCount(string file)
        {
            return File.Exists(file) && int.TryParse(File.ReadAllText(file), out int count) ? count : 0;
        }

        private static void WriteCount(string file, int count)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, count.ToString());
        }

        private static void OnLoadingComplete(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
        {
            GameManager.instance.onGameLoadingComplete -= OnLoadingComplete;
            try
            {
                File.Delete(s_CountFile);
            }
            catch (Exception exception)
            {
                Mod.Log.Warn(exception, "The start could not be marked as finished");
            }
            StartupTimer.FirstLoadingComplete(mode);
        }

        /// <summary>The game writes only the settings that differ from their default.</summary>
        internal static bool Is(string settings, string name, bool value)
        {
            return Regex.IsMatch(settings, $"\"{name}\"\\s*:\\s*{(value ? "true" : "false")}\\b", RegexOptions.IgnoreCase);
        }
    }
}
