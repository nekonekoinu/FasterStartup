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

        /// <summary>The early part, see EarlyInstall.</summary>
        public LocalizedString EarlyStatus => Mod.Message(Mod.EarlyStatus);

        [SettingsUIButton]
        [SettingsUIConfirmation]
        [SettingsUIDisableByCondition(typeof(FasterStartupInstallerSetting), nameof(CannotInstallEarly))]
        public bool InstallEarly
        {
            set => Mod.InstallEarly();
        }

        [SettingsUIButton]
        [SettingsUIConfirmation]
        [SettingsUIDisableByCondition(typeof(FasterStartupInstallerSetting), nameof(CannotRemoveEarly))]
        public bool RemoveEarly
        {
            set => Mod.RemoveEarly();
        }

        [SettingsUIButton]
        public bool OpenGameFolder
        {
            set => Mod.OpenGameFolder();
        }

        public bool CannotInstallEarly()
        {
            return !Mod.CanInstallEarly;
        }

        public bool CannotRemoveEarly()
        {
            return !Mod.CanRemoveEarly;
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

        protected abstract string InstallEarlyWarning { get; }

        protected abstract string RemoveEarlyWarning { get; }

        protected abstract Dictionary<string, string> Messages { get; }

        public IEnumerable<KeyValuePair<string, string>> ReadEntries(IList<IDictionaryEntryError> errors, Dictionary<string, int> indexCounts)
        {
            var entries = new Dictionary<string, string>
            {
                { m_Setting.GetSettingsLocaleID(), Mod.Title },
                { m_Setting.GetOptionWarningLocaleID(nameof(FasterStartupInstallerSetting.Install)), InstallWarning },
                { m_Setting.GetOptionWarningLocaleID(nameof(FasterStartupInstallerSetting.Remove)), RemoveWarning },
                { m_Setting.GetOptionWarningLocaleID(nameof(FasterStartupInstallerSetting.InstallEarly)), InstallEarlyWarning },
                { m_Setting.GetOptionWarningLocaleID(nameof(FasterStartupInstallerSetting.RemoveEarly)), RemoveEarlyWarning },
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
            { nameof(FasterStartupInstallerSetting.Remove), ("Remove", "Deletes those two files. Also removes the early part, if it is installed. Press this before you unsubscribe: unsubscribing alone does not delete the files.") },
            { nameof(FasterStartupInstallerSetting.OpenFolder), ("Open the install folder", "Opens Mods/FasterStartup in File Explorer, or the Mods folder if Faster Startup is not installed. If something is wrong and the buttons do not help, quit the game and delete the folder FasterStartup: that turns the speed-up off completely.") },
            { nameof(FasterStartupInstallerSetting.EarlyStatus), ("Early part (optional)", "The game sometimes loads the mods before it loads Faster Startup, and that start is not sped up. The early part is started before the game itself, so that every start is sped up. It consists of files next to Cities2.exe, not in the Mods folder: winhttp.dll (UnityDoorstop, also used by BepInEx), doorstop_config.ini and the folder FasterStartup. Faster Startup works without it.") },
            { nameof(FasterStartupInstallerSetting.InstallEarly), ("Install the early part", "Adds the files to the folder of Cities2.exe. None of the game's own files is changed. It is not installed if another program, such as BepInEx, already uses files of the same name. Install Faster Startup first.") },
            { nameof(FasterStartupInstallerSetting.RemoveEarly), ("Remove the early part", "Deletes those files again. Faster Startup itself stays installed.") },
            { nameof(FasterStartupInstallerSetting.OpenGameFolder), ("Open the game's folder", "Opens the folder of Cities2.exe in File Explorer. If the game does not start any more, delete winhttp.dll there: that alone turns the early part off.") },
            { nameof(FasterStartupInstallerSetting.ShowNotice), ("Notify when not installed or out of date", "Shows a notification in the main menu while Faster Startup is not installed, or is older than the one in this mod.") },
            { nameof(FasterStartupInstallerSetting.ReportProblem), ("Report a problem", "Makes a zip of the logs for a bug report and opens the report form on GitHub in your browser, with the mod and game versions filled in (a free GitHub account is needed). The zip holds the logs of this mod (this start and the two before it), your start times, the settings of this mod, the game's logs of loading mods and a list of your code mods. Your Windows user name, Steam ID, e-mail addresses and computer name are taken out. Nothing is sent automatically: look at the zip and attach it to the report yourself.") },
            { nameof(FasterStartupInstallerSetting.SendRequest), ("Send a request", "Opens the form for ideas, requests and questions on GitHub in your browser (a free GitHub account is needed). Japanese or English is fine.") },
        };

        protected override string InstallWarning => "Copy Faster Startup to the local Mods folder (Mods/FasterStartup)? It takes effect at the next start of the game. It stays there when you unsubscribe from this mod, until you press Remove.";

        protected override string InstallEarlyWarning => "Add the early part to the game's own folder?\n\nIt adds winhttp.dll, doorstop_config.ini and the folder FasterStartup next to Cities2.exe and changes none of the game's files. Some antivirus programs may be suspicious of a winhttp.dll there. If the game does not start any more, delete winhttp.dll in that folder.\n\nThe files stay there when you unsubscribe, until you press Remove.";

        protected override string RemoveEarlyWarning => "Delete the early part from the game's folder? Faster Startup itself stays installed.";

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
            { "EarlyNone", "Not installed" },
            { "EarlyActive", "Installed and active" },
            { "EarlyNextStart", "Installed. Active from the next start" },
            { "EarlyOld", "An older version is installed. It can be updated" },
            { "EarlyIncomplete", "Files are missing or damaged. Install it again or remove it" },
            { "EarlyRemoved", "Removed. Active until you quit the game" },
            { "EarlyForeign", "Not possible: another program (such as BepInEx) uses the same files" },
            { "EarlyWine", "Not available on Linux and Steam Deck" },
            { "EarlyInstalled", "The early part is installed. It takes effect at the next start of the game.\n\nPlease remember: if the game does not start any more, delete winhttp.dll in the folder of Cities2.exe. That alone turns it off." },
            { "EarlyRemovedNow", "The early part is removed. Faster Startup itself is still installed." },
        };
    }

    internal sealed class LocaleJA : LocaleBase
    {
        public LocaleJA(FasterStartupInstallerSetting setting) : base(setting) { }

        protected override Dictionary<string, (string label, string description)> Options => new Dictionary<string, (string, string)>
        {
            { nameof(FasterStartupInstallerSetting.Status), ("状態", "起動を速くする本体が、ローカルのModsフォルダーに入っているかどうかです。Paradox ModsのMODは、起動の遅い部分が終わってから読み込まれるので、本体はローカルのMODにする必要があります。有効になると、オプション > Faster Startup に高速化の設定が出ます。") },
            { nameof(FasterStartupInstallerSetting.Install), ("インストール・更新", "ゲームのユーザーデータのフォルダーにある Mods/FasterStartup へ、2つのファイル（FasterStartup.dll と 0Harmony.dll）をコピーします。次にゲームを起動したときから有効になります。更新も自動では行わないので、もう一度このボタンを押してください。") },
            { nameof(FasterStartupInstallerSetting.Remove), ("削除", "上の2つのファイルを削除します。「先に読み込む部品」が入っていれば、それも削除します。このMODのサブスクライブを解除する前に押してください。解除しただけでは、ファイルは残ります。") },
            { nameof(FasterStartupInstallerSetting.OpenFolder), ("インストール先のフォルダーを開く", "Mods/FasterStartup をエクスプローラーで開きます。未インストールのときは、Modsフォルダーを開きます。不具合があり、ボタンでも解決しないときは、ゲームを終了してから FasterStartup フォルダーを削除してください。高速化は完全に止まります。") },
            { nameof(FasterStartupInstallerSetting.EarlyStatus), ("先に読み込む部品（任意）", "ゲームがFaster Startupより先にMODを読み込むことがあり、その起動は速くなりません。この部品はゲーム本体より先に動くので、どの起動でも速くできます。置き場所はModsフォルダーではなく、Cities2.exe と同じフォルダーです。winhttp.dll（UnityDoorstop。BepInExも使っている部品）、doorstop_config.ini、FasterStartup フォルダーを追加します。なくても Faster Startup は動きます。") },
            { nameof(FasterStartupInstallerSetting.InstallEarly), ("先に読み込む部品をインストール", "Cities2.exe のあるフォルダーにファイルを追加します。ゲームの元のファイルは変更しません。BepInExなど、ほかのプログラムが同じ名前のファイルを使っているときは、インストールしません。先に Faster Startup をインストールしてください。") },
            { nameof(FasterStartupInstallerSetting.RemoveEarly), ("先に読み込む部品を削除", "追加したファイルを削除します。Faster Startup 本体は残ります。") },
            { nameof(FasterStartupInstallerSetting.OpenGameFolder), ("ゲームのフォルダーを開く", "Cities2.exe のあるフォルダーをエクスプローラーで開きます。ゲームが起動しなくなったときは、ここにある winhttp.dll を削除してください。それだけで、この部品は動かなくなります。") },
            { nameof(FasterStartupInstallerSetting.ShowNotice), ("未インストール・更新を通知する", "本体が入っていないときと、このMODに入っているものより古いときに、メインメニューで通知します。") },
            { nameof(FasterStartupInstallerSetting.ReportProblem), ("不具合を報告する", "不具合の報告用に記録（ログ）をまとめた zip を作り、ブラウザーでGitHubの報告ページを開きます。MODとゲームの版は記入済みになります（GitHubの無料アカウントが必要です）。zip に入るのは、このMODの記録（今回と、その前の2回の起動）、起動時間の記録、このMODの設定、ゲームのMOD読み込みの記録、コードMODの一覧です。Windowsのユーザー名、Steam ID、メールアドレス、パソコンの名前は取り除きます。自動では何も送りません。zip の中身を確かめて、自分で報告に添付してください。") },
            { nameof(FasterStartupInstallerSetting.SendRequest), ("要望を送る", "アイデア、要望、質問を書くGitHubのページをブラウザーで開きます（GitHubの無料アカウントが必要です）。日本語でも英語でも大丈夫です。") },
        };

        protected override string InstallWarning => "Faster StartupをローカルのModsフォルダー（Mods/FasterStartup）へコピーしますか？次にゲームを起動したときから有効になります。このMODのサブスクライブを解除しても、「削除」を押すまでは残ります。";

        protected override string InstallEarlyWarning => "先に読み込む部品を、ゲームのフォルダーに追加しますか？\n\nCities2.exe と同じフォルダーに winhttp.dll、doorstop_config.ini、FasterStartup フォルダーを追加します。ゲームの元のファイルは変更しません。ウイルス対策ソフトによっては、winhttp.dll を疑うことがあります。ゲームが起動しなくなったときは、そのフォルダーの winhttp.dll を削除してください。\n\nサブスクライブを解除しても、「削除」を押すまでは残ります。";

        protected override string RemoveEarlyWarning => "先に読み込む部品を、ゲームのフォルダーから削除しますか？Faster Startup 本体は残ります。";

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
            { "EarlyNone", "未インストール" },
            { "EarlyActive", "インストール済み（有効）" },
            { "EarlyNextStart", "インストール済み（次の起動から有効）" },
            { "EarlyOld", "古い版をインストール済み（更新できます）" },
            { "EarlyIncomplete", "ファイルが足りないか、壊れています。もう一度インストールするか、削除してください" },
            { "EarlyRemoved", "削除済み（ゲームを終了するまでは有効）" },
            { "EarlyForeign", "使えません。ほかのプログラム（BepInExなど）が同じファイルを使っています" },
            { "EarlyWine", "LinuxとSteam Deckでは使えません" },
            { "EarlyInstalled", "先に読み込む部品をインストールしました。次にゲームを起動したときから有効になります。\n\n覚えておいてください: もしゲームが起動しなくなったら、Cities2.exe と同じフォルダーにある winhttp.dll を削除してください。それだけで、この部品は動かなくなります。" },
            { "EarlyRemovedNow", "先に読み込む部品を削除しました。Faster Startup 本体は入ったままです。" },
        };
    }
}
