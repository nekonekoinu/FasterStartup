using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Colossal.IO.AssetDatabase;
using Colossal.Logging;
using Colossal.PSI.Common;
using Colossal.PSI.Environment;

using Game;
using Game.Modding;
using Game.PSI;
using Game.SceneFlow;
using Game.UI;
using Game.UI.Localization;

using Version = System.Version;

namespace FasterStartup
{
    /// <summary>
    /// The mod on Paradox Mods: the options, and the button that installs the speed-up. The game loads mods only after
    /// the slow part of its start, so the speed-up itself (../FasterStartupEarly) has to be started before the game, from
    /// the folder of Cities2.exe. It gets there only when the player has read what that means and agrees: nothing is
    /// installed, updated or removed on its own, and without it this mod does nothing.
    /// </summary>
    public class Mod : IMod
    {
        public const string Title = "Faster Startup";

        private const string NoticeId = "FasterStartup";

        public static readonly ILog Log = LogManager.GetLogger(nameof(FasterStartup)).SetShowsErrorsInUI(false);

        public static FasterStartupSetting Setting { get; private set; }

        private static EarlyInstall s_Install;
        private static string s_Source;
        private static Version s_Bundled;
        private static Version s_Installed;
        private static Version s_Running;
        private static EarlyInstall.State s_Files;
        private static bool s_Ours;
        private static bool s_Wine;
        private static int s_Asked;

        /// <summary>The key of the text that says how things stand.</summary>
        public static string Status
        {
            get
            {
                Look();
                if (s_Wine)
                {
                    return "Wine";
                }
                if (s_Install == null || s_Bundled == null)
                {
                    return "Broken";
                }
                switch (s_Files)
                {
                    case EarlyInstall.State.Foreign:
                        return "Foreign";
                    case EarlyInstall.State.Incomplete:
                        return "Incomplete";
                    case EarlyInstall.State.None:
                        return s_Running == null ? "None" : "Removed";
                }
                if (IsOld)
                {
                    return "Old";
                }
                if (s_Installed != s_Running)
                {
                    return "NextStart";
                }
                switch (Shared.Ask(Shared.StateData))
                {
                    case Shared.On:
                        return "Active";
                    case Shared.Disabled:
                        return "Disabled";
                    case Shared.Paused:
                    case Shared.Orphaned:
                        return "Paused";
                    case Shared.Partly:
                        return "Partly";
                    case Shared.Off:
                        return "GameChanged";
                    default:
                        return "Failed";
                }
            }
        }

        public static bool CanInstall
        {
            get
            {
                Look();
                return !s_Wine && s_Install != null && s_Bundled != null &&
                    (s_Files == EarlyInstall.State.None || s_Files == EarlyInstall.State.Incomplete || IsOld);
            }
        }

        public static bool CanRemove
        {
            get
            {
                Look();
                return s_Ours;
            }
        }

        /// <summary>The other options are of no use without the speed-up.</summary>
        public static bool IsInstalled
        {
            get
            {
                Look();
                return s_Files == EarlyInstall.State.Complete;
            }
        }

        private static bool IsOld => s_Files == EarlyInstall.State.Complete && s_Installed < s_Bundled;

        // The options page asks every frame; the files are looked at once a second.
        private static void Look()
        {
            int now = Environment.TickCount;
            if (s_Install == null || (s_Asked != 0 && now - s_Asked <= 1000))
            {
                return;
            }
            s_Asked = now;
            try
            {
                s_Files = s_Install.Current;
                s_Installed = s_Install.InstalledVersion;
                s_Ours = s_Install.HasOurs;
            }
            catch (Exception exception)
            {
                Log.Warn(exception, "The game's folder could not be read");
                s_Install = null;
                s_Files = EarlyInstall.State.None;
                s_Ours = false;
            }
        }

        public void OnLoad(UpdateSystem updateSystem)
        {
            try
            {
                Start();
                Setting = new FasterStartupSetting(this);
                Setting.RegisterInOptionsUI();
                GameManager.instance.localizationManager.AddSource("en-US", new LocaleEN(Setting));
                GameManager.instance.localizationManager.AddSource("ja-JP", new LocaleJA(Setting));
                AssetDatabase.global.LoadSettings(nameof(FasterStartup), Setting, new FasterStartupSetting(this));
                Log.Info($"OnLoad v{Text(typeof(Mod).Assembly.GetName().Version)}: {Status}, carries {Text(s_Bundled)}, installed {Text(s_Installed)}, running {Text(s_Running)} ({Shared.Ask(Shared.StateData) ?? "-"})");
                ShowNotice();
            }
            catch (Exception exception)
            {
                Log.Error(exception, "Failed to start");
            }
        }

        private void Start()
        {
            try
            {
                File.Delete(Shared.StartsWithoutModFile(EnvPath.kUserDataPath));   // the mod is still there
            }
            catch (DirectoryNotFoundException)
            {
            }
            catch (Exception exception)
            {
                Log.Warn(exception, "The speed-up may stop itself after a few starts");
            }
            if (GameManager.instance.modManager.TryGetExecutableAsset(this, out ExecutableAsset asset))
            {
                s_Source = Path.Combine(Path.GetDirectoryName(asset.path), ".early");
                s_Bundled = EarlyInstall.VersionOf(Path.Combine(s_Source, EarlyInstall.MainFile));
            }
            try
            {
                s_Running = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName())
                    .FirstOrDefault(n => n.Name + ".dll" == EarlyInstall.MainFile)?.Version;
                s_Wine = EarlyInstall.IsWine();
                s_Install = EarlyInstall.Here;
                s_Install.CleanUp();
            }
            catch (Exception exception)
            {
                Log.Warn(exception, "The speed-up cannot be installed here");
                s_Install = null;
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
                s_Install.Install(s_Source);
                Note($"Installed {Text(s_Bundled)} in the game's folder");
                Show(Message("Installed"));
            });
        }

        public static void Remove()
        {
            Run("Remove", () =>
            {
                s_Install.Remove();
                Note("Removed from the game's folder");
                Show(Message("RemovedNow"));
            });
        }

        public static void OpenGameFolder()
        {
            try
            {
                EarlyInstall.Here.OpenFolder();
            }
            catch (Exception exception)
            {
                Log.Error(exception, "The game's folder could not be opened");
                Show(Message("ActionFailed", exception.Message));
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
                Note($"{what} failed: {exception.GetType().Name}: {exception.Message}");
                Show(Message("ActionFailed", exception.Message));
            }
            s_Asked = 0;   // read the folder again
            NotificationSystem.Pop(NoticeId);
        }

        /// <summary>The game clears its logs at every start; what was done to its folder is kept.</summary>
        private static void Note(string what)
        {
            Log.Info(what);
            try
            {
                string file = BugReport.InstallLog(EnvPath.kUserDataPath);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.AppendAllText(file, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {what}{Environment.NewLine}");
            }
            catch (Exception exception)
            {
                Log.Warn(exception, "The installation log could not be written");
            }
        }

        /// <summary>Tells the player that the button still has to be pressed. Clicking it asks first.</summary>
        private static void ShowNotice()
        {
            string status = Status;
            bool impossible = status == "Foreign" || status == "Wine";
            if (!Setting.ShowNotice || (!CanInstall && !impossible))
            {
                return;
            }
            NotificationSystem.Push(NoticeId, LocalizedString.Value(Title),
                Message(impossible ? "NoticeImpossible" : s_Files == EarlyInstall.State.None ? "NoticeInstall" : "NoticeUpdate"),
                progressState: ProgressState.Warning, onClicked: () =>
                {
                    if (impossible)
                    {
                        NotificationSystem.Pop(NoticeId);
                        Show(Message(status));
                        return;
                    }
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
                { "INSTALLED", LocalizedString.Value(Text(s_Installed)) },
                { "BUNDLED", LocalizedString.Value(Text(s_Bundled)) },
                { "DETAIL", LocalizedString.Value(detail) },
            });
        }
    }
}
