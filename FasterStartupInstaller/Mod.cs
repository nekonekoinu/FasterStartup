using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Colossal.IO.AssetDatabase;
using Colossal.Logging;
using Colossal.PSI.Common;
using Colossal.PSI.Environment;

using FasterStartup;

using Game;
using Game.Modding;
using Game.PSI;
using Game.SceneFlow;
using Game.UI;
using Game.UI.Localization;

using Version = System.Version;

namespace FasterStartupInstaller
{
    /// <summary>
    /// The mod on Paradox Mods. The game loads such mods only after the slow part of its start, too late to speed it up;
    /// local mods are loaded before it. So this mod carries the speed-up and copies it to the local Mods folder, but
    /// only when the player asks for it: nothing is installed, updated or removed on its own.
    /// </summary>
    public class Mod : IMod
    {
        /// <summary>Not just "Faster Startup": that is the name of the mod this one installs.</summary>
        public const string Title = "Faster Startup – Installer";

        private const string NoticeId = "FasterStartupInstaller";

        public static readonly ILog Log = LogManager.GetLogger(nameof(FasterStartupInstaller)).SetShowsErrorsInUI(false);

        public static FasterStartupInstallerSetting Setting { get; private set; }

        private static LocalInstall s_Local;
        private static string s_Source;
        private static DateTime s_Stamp;
        private static Version s_Installed;
        private static Version s_Running;
        private static int s_Asked;

        /// <summary>The version this mod carries; null if its own files are incomplete.</summary>
        public static Version Bundled { get; private set; }

        /// <summary>The version the game loaded at this start; null if none. It may be loaded after this mod, so it is
        /// looked up until it is found, but not every frame.</summary>
        public static Version Running
        {
            get
            {
                int now = Environment.TickCount;
                if (s_Running == null && (s_Asked == 0 || now - s_Asked > 1000))
                {
                    s_Asked = now;
                    s_Running = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName())
                        .FirstOrDefault(n => n.Name == nameof(FasterStartup))?.Version;
                }
                return s_Running;
            }
        }

        /// <summary>The version in the local Mods folder now; null if none.</summary>
        public static Version Installed
        {
            get
            {
                if (s_Local == null)
                {
                    return null;
                }
                DateTime stamp = s_Local.Stamp;
                if (stamp != s_Stamp)
                {
                    s_Stamp = stamp;
                    s_Installed = s_Local.InstalledVersion;
                }
                return s_Installed;
            }
        }

        public static bool CanInstall => Bundled != null && (Installed == null || Installed < Bundled);

        public void OnLoad(UpdateSystem updateSystem)
        {
            try
            {
                s_Local = new LocalInstall(Path.Combine(EnvPath.kUserDataPath, "Mods"));
                if (GameManager.instance.modManager.TryGetExecutableAsset(this, out ExecutableAsset asset))
                {
                    s_Source = Path.Combine(Path.GetDirectoryName(asset.path), ".local");
                    Bundled = LocalInstall.VersionOf(Path.Combine(s_Source, LocalInstall.MainFile));
                }

                BugReport.Use(Text(typeof(Mod).Assembly.GetName().Version), m => Log.Info(m), m => Log.Warn(m));
                Setting = new FasterStartupInstallerSetting(this);
                Setting.RegisterInOptionsUI();
                GameManager.instance.localizationManager.AddSource("en-US", new LocaleEN(Setting));
                GameManager.instance.localizationManager.AddSource("ja-JP", new LocaleJA(Setting));
                AssetDatabase.global.LoadSettings(nameof(FasterStartupInstaller), Setting, new FasterStartupInstallerSetting(this));
                Log.Info($"OnLoad, carries {Text(Bundled)}, installed {Text(Installed)}");
                ShowNotice();
            }
            catch (Exception exception)
            {
                Log.Error(exception, "Failed to start");
            }
        }

        public void OnDispose()
        {
            Setting?.UnregisterInOptionsUI();
            Setting = null;
        }

        public static string Text(Version version)
        {
            return version == null ? "-" : version.Build < 0 ? version.ToString() : version.ToString(3);
        }

        public static void Install()
        {
            Run("Install", () =>
            {
                s_Local.Install(s_Source);
                Log.Info($"Installed {Text(Bundled)}");
                Show(Message("Installed"));
            });
        }

        public static void Remove()
        {
            Run("Remove", () =>
            {
                IReadOnlyList<string> left = s_Local.Remove();
                Log.Info($"Removed{(left.Count > 0 ? "; left alone: " + string.Join(", ", left) : "")}");
                Show(Message("Removed"));
            });
        }

        public static void OpenFolder()
        {
            try
            {
                s_Local.OpenFolder();
            }
            catch (Exception exception)
            {
                Log.Error(exception, "The folder could not be opened");
                Show(Message("Failed", exception.Message));
            }
        }

        private static void Run(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                Log.Error(exception, $"{what} failed");
                Show(Message("Failed", exception.Message));
            }
            s_Stamp = default;   // read the folder again
            NotificationSystem.Pop(NoticeId);
        }

        /// <summary>Tells the player that the button still has to be pressed. Clicking it asks first.</summary>
        private static void ShowNotice()
        {
            if (!Setting.ShowNotice || !CanInstall)
            {
                return;
            }
            NotificationSystem.Push(NoticeId, LocalizedString.Value(Title),
                Message(Installed == null ? "NoticeInstall" : "NoticeUpdate"),
                progressState: ProgressState.Warning, onClicked: () =>
                {
                    var dialog = new ConfirmationDialog(LocalizedString.Value(Title), Message("AskInstall"),
                        LocalizedString.Id("Common.DIALOG_ACTION[Yes]"), LocalizedString.Id("Common.DIALOG_ACTION[No]"));
                    GameManager.instance.userInterface.appBindings.ShowConfirmationDialog(dialog, answer =>
                    {
                        if (answer == 0)
                        {
                            Install();
                        }
                    });
                });
        }

        private static void Show(LocalizedString message)
        {
            var dialog = new MessageDialog(LocalizedString.Value(Title), message, LocalizedString.Id("Common.OK"));
            GameManager.instance.userInterface.appBindings.ShowMessageDialog(dialog, _ => { });
        }

        public static LocalizedString Message(string key, string detail = "")
        {
            return new LocalizedString(LocaleBase.MessageId(key), null, new Dictionary<string, ILocElement>
            {
                { "INSTALLED", LocalizedString.Value(Text(Installed)) },
                { "BUNDLED", LocalizedString.Value(Text(Bundled)) },
                { "RUNNING", LocalizedString.Value(Text(Running)) },
                { "DETAIL", LocalizedString.Value(detail) },
            });
        }
    }
}
