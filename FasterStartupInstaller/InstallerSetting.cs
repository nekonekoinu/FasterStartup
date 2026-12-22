using System.Collections.Generic;

using Colossal;
using Colossal.IO.AssetDatabase;

using Game.Modding;
using Game.Settings;
using Game.UI.Localization;

using FasterStartup;

namespace FasterStartupInstaller
{
    // Not named "Setting": ApplyAndSave() saves the first setting whose class has that name, which may be another mod's.
    [FileLocation("ModsSettings/FasterStartupInstaller/FasterStartupInstaller")]
    public class FasterStartupInstallerSetting : ModSetting
    {
        public FasterStartupInstallerSetting(IMod mod) : base(mod)
        {
        }

        public LocalizedString Status
        {
            get
            {
                string key;
                if (Mod.Bundled == null)
                {
                    key = "StatusBroken";
                }
                else if (Mod.Installed == null)
                {
                    key = Mod.Running == null ? "StatusNone" : "StatusRemoved";
                }
                else if (Mod.Installed < Mod.Bundled)
                {
                    key = "StatusOld";
                }
                else
                {
                    key = Mod.Installed == Mod.Running ? "StatusActive" : "StatusNextStart";
                }
                return Mod.Message(key);
            }
        }

        [SettingsUIButton]
        [SettingsUIConfirmation]
        [SettingsUIDisableByCondition(typeof(FasterStartupInstallerSetting), nameof(CannotInstall))]
        public bool Install
        {
            set => Mod.Install();
        }

        [SettingsUIButton]
        [SettingsUIConfirmation]
        [SettingsUIDisableByCondition(typeof(FasterStartupInstallerSetting), nameof(CannotRemove))]
        public bool Remove
        {
            set => Mod.Remove();
        }

        [SettingsUIButton]
        public bool OpenFolder
        {
            set => Mod.OpenFolder();
        }

        /// <summary>A zip of the logs, and the form on GitHub (BugReport).</summary>
        [SettingsUIButton]
        public bool ReportProblem
        {
            set => BugReport.ReportProblem();
        }

        [SettingsUIButton]
        public bool SendRequest
        {
            set => BugReport.SendRequest();
        }

        /// <summary>Whether to show a notification while the speed-up is missing or out of date.</summary>
        public bool ShowNotice { get; set; } = true;

        public bool CannotInstall()
        {
            return !Mod.CanInstall;
        }

        public bool CannotRemove()
        {
            return Mod.Installed == null;
        }

        public override void SetDefaults()
        {
            ShowNotice = true;
        }
    }

    internal abstract class LocaleBase : IDictionarySource
    {
        private readonly FasterStartupInstallerSetting m_Setting;

        protected LocaleBase(FasterStartupInstallerSetting setting)
        {
            m_Setting = setting;
        }

        public static string MessageId(string key)
        {
            return "FasterStartupInstaller." + key;
        }

        /// <summary>Label and description of each option.</summary>
        protected abstract Dictionary<string, (string label, string description)> Options { get; }

        protected abstract string InstallWarning { get; }

        protected abstract string RemoveWarning { get; }

        protected abstract Dictionary<string, string> Messages { get; }

        public IEnumerable<KeyValuePair<string, string>> ReadEntries(IList<IDictionaryEntryError> errors, Dictionary<string, int> indexCounts)
        {
            var entries = new Dictionary<string, string>
            {
                { m_Setting.GetSettingsLocaleID(), Mod.Title },
                { m_Setting.GetOptionWarningLocaleID(nameof(FasterStartupInstallerSetting.Install)), InstallWarning },
                { m_Setting.GetOptionWarningLocaleID(nameof(FasterStartupInstallerSetting.Remove)), RemoveWarning },
                { MessageId("AskInstall"), InstallWarning },
            };
            foreach (var option in Options)
            {
                entries.Add(m_Setting.GetOptionLabelLocaleID(option.Key), option.Value.label);
                entries.Add(m_Setting.GetOptionDescLocaleID(option.Key), option.Value.description);
            }
            foreach (var message in Messages)
            {
                entries.Add(MessageId(message.Key), message.Value);
            }
            return entries;
        }

        public void Unload()
        {
        }
    }

    internal sealed class LocaleEN : LocaleBase
    {
        public LocaleEN(FasterStartupInstallerSetting setting) : base(setting) { }

        protected override Dictionary<string, (string label, string description)> Options => new Dictionary<string, (string, string)>
        {
            { nameof(FasterStartupInstallerSetting.Status), ("Status", "Whether the part that speeds up the start is in the local Mods folder. The game loads mods from Paradox Mods only after the slow part of its start, so this part has to be a local mod. Once it is active, its settings are under Options > Faster Startup.") },
            { nameof(FasterStartupInstallerSetting.Install), ("Install or update", "Copies two files (FasterStartup.dll and 0Harmony.dll) to Mods/FasterStartup in the game's user data folder. Takes effect at the next start of the game. Updates are never installed on their own either: press this button again.") },
            { nameof(FasterStartupInstallerSetting.Remove), ("Remove", "Deletes those two files. Press this before you unsubscribe: unsubscribing alone does not delete them.") },
            { nameof(FasterStartupInstallerSetting.OpenFolder), ("Open the install folder", "Opens Mods/FasterStartup in File Explorer, or the Mods folder if Faster Startup is not installed. If something is wrong and the buttons do not help, quit the game and delete the folder FasterStartup: that removes the speed-up completely.") },
            { nameof(FasterStartupInstallerSetting.ShowNotice), ("Notify when not installed or out of date", "Shows a notification in the main menu while Faster Startup is not installed, or is older than the one in this mod.") },
            { nameof(FasterStartupInstallerSetting.ReportProblem), ("Report a problem", "Makes a zip of the logs for a bug report and opens the report form on GitHub in your browser, with the mod and game versions filled in (a free GitHub account is needed). The zip holds the logs of this mod (this start and the two before it), your start times, the settings of this mod, the game's logs of loading mods and a list of your code mods. Your Windows user name, Steam ID, e-mail addresses and computer name are taken out. Nothing is sent automatically: look at the zip and attach it to the report yourself.") },
            { nameof(FasterStartupInstallerSetting.SendRequest), ("Send a request", "Opens the form for ideas, requests and questions on GitHub in your browser (a free GitHub account is needed). Japanese or English is fine.") },
        };

        protected override string InstallWarning => "Copy Faster Startup to the local Mods folder (Mods/FasterStartup)? It takes effect at the next start of the game. It stays there when you unsubscribe from this mod, until you press Remove.";

        protected override string RemoveWarning => "Delete Faster Startup from the local Mods folder? From the next start on, the game loads mods at its own speed again.";

        protected override Dictionary<string, string> Messages => new Dictionary<string, string>
        {
            { "StatusNone", "Not installed" },
            { "StatusRemoved", "Removed. Active until you quit the game" },
            { "StatusOld", "{INSTALLED} installed, {BUNDLED} available" },
            { "StatusActive", "{INSTALLED} installed and active" },
            { "StatusNextStart", "{INSTALLED} installed. Active from the next start" },
            { "StatusBroken", "The files of this mod are incomplete. Restart the game to download it again" },
            { "NoticeInstall", "Not installed yet. Click to install" },
            { "NoticeUpdate", "Update available: {BUNDLED}. Click to install" },
            { "Installed", "Faster Startup {BUNDLED} is installed. It takes effect at the next start of the game." },
            { "Removed", "Faster Startup is removed from the local Mods folder. You can now unsubscribe from this mod." },
            { "Failed", "That did not work: {DETAIL}" },
        };
    }

    internal sealed class LocaleJA : LocaleBase
    {
        public LocaleJA(FasterStartupInstallerSetting setting) : base(setting) { }

        protected override Dictionary<string, (string label, string description)> Options => new Dictionary<string, (string, string)>
        {
            { nameof(FasterStartupInstallerSetting.Status), ("状態", "起動を速くする本体が、ローカルのModsフォルダーに入っているかどうかです。Paradox ModsのMODは、起動の遅い部分が終わってから読み込まれるので、本体はローカルのMODにする必要があります。有効になると、オプション > Faster Startup に高速化の設定が出ます。") },
            { nameof(FasterStartupInstallerSetting.Install), ("インストール・更新", "ゲームのユーザーデータのフォルダーにある Mods/FasterStartup へ、2つのファイル（FasterStartup.dll と 0Harmony.dll）をコピーします。次にゲームを起動したときから有効になります。更新も自動では行わないので、もう一度このボタンを押してください。") },
            { nameof(FasterStartupInstallerSetting.Remove), ("削除", "上の2つのファイルを削除します。このMODのサブスクライブを解除する前に押してください。解除しただけでは、ファイルは残ります。") },
            { nameof(FasterStartupInstallerSetting.OpenFolder), ("インストール先のフォルダーを開く", "Mods/FasterStartup をエクスプローラーで開きます。未インストールのときは、Modsフォルダーを開きます。不具合があり、ボタンでも解決しないときは、ゲームを終了してから FasterStartup フォルダーを削除してください。高速化を完全に取り除けます。") },
            { nameof(FasterStartupInstallerSetting.ShowNotice), ("未インストール・更新を通知する", "本体が入っていないときと、このMODに入っているものより古いときに、メインメニューで通知します。") },
            { nameof(FasterStartupInstallerSetting.ReportProblem), ("不具合を報告する", "不具合の報告用に記録（ログ）をまとめた zip を作り、ブラウザーでGitHubの報告ページを開きます。MODとゲームの版は記入済みになります（GitHubの無料アカウントが必要です）。zip に入るのは、このMODの記録（今回と、その前の2回の起動）、起動時間の記録、このMODの設定、ゲームのMOD読み込みの記録、コードMODの一覧です。Windowsのユーザー名、Steam ID、メールアドレス、パソコンの名前は取り除きます。自動では何も送りません。zip の中身を確かめて、自分で報告に添付してください。") },
            { nameof(FasterStartupInstallerSetting.SendRequest), ("要望を送る", "アイデア、要望、質問を書くGitHubのページをブラウザーで開きます（GitHubの無料アカウントが必要です）。日本語でも英語でも大丈夫です。") },
        };

        protected override string InstallWarning => "Faster StartupをローカルのModsフォルダー（Mods/FasterStartup）へコピーしますか？次にゲームを起動したときから有効になります。このMODのサブスクライブを解除しても、「削除」を押すまでは残ります。";

        protected override string RemoveWarning => "Faster StartupをローカルのModsフォルダーから削除しますか？次の起動から、MODの読み込みはゲーム本来の速さに戻ります。";

        protected override Dictionary<string, string> Messages => new Dictionary<string, string>
        {
            { "StatusNone", "未インストール" },
            { "StatusRemoved", "削除済み（ゲームを終了するまでは有効）" },
            { "StatusOld", "{INSTALLED} をインストール済み（{BUNDLED} に更新できます）" },
            { "StatusActive", "{INSTALLED} をインストール済み（有効）" },
            { "StatusNextStart", "{INSTALLED} をインストール済み（次の起動から有効）" },
            { "StatusBroken", "このMODのファイルが足りません。ゲームを再起動して、ダウンロードし直してください" },
            { "NoticeInstall", "まだインストールされていません。クリックするとインストールできます" },
            { "NoticeUpdate", "{BUNDLED} に更新できます。クリックするとインストールできます" },
            { "Installed", "Faster Startup {BUNDLED} をインストールしました。次にゲームを起動したときから有効になります。" },
            { "Removed", "Faster StartupをローカルのModsフォルダーから削除しました。このMODのサブスクライブを解除しても大丈夫です。" },
            { "Failed", "処理できませんでした: {DETAIL}" },
        };
    }
}
