using System.Collections.Generic;

using Colossal;
using Colossal.IO.AssetDatabase;

using Game.Modding;
using Game.Settings;
using Game.UI.Localization;

namespace FasterStartup
{
    // Not named "Setting": ApplyAndSave() saves the first setting whose class has that name, which may be another mod's.
    // The speed-up reads the saved file itself, before the game does: Early.Is knows the names and defaults of
    // Enabled, ShortenWaits and DetailedTiming.
    [FileLocation("ModsSettings/FasterStartup/FasterStartup")]
    public class FasterStartupSetting : ModSetting
    {
        public FasterStartupSetting(IMod mod) : base(mod)
        {
        }

        public LocalizedString Status => Mod.Message(Mod.Status);

        /// <summary>A line of text on the options page: how long this start took.</summary>
        public LocalizedString ThisStart => LocalizedString.Value(Shared.Ask(Shared.TimeData) ?? "-");

        [SettingsUIButton]
        [SettingsUIConfirmation]
        [SettingsUIDisableByCondition(typeof(FasterStartupSetting), nameof(CannotInstall))]
        public bool Install
        {
            set => Mod.Install();
        }

        [SettingsUIButton]
        [SettingsUIConfirmation]
        [SettingsUIDisableByCondition(typeof(FasterStartupSetting), nameof(CannotRemove))]
        public bool Remove
        {
            set => Mod.Remove();
        }

        /// <summary>For looking at the files, or deleting them by hand, when something is wrong.</summary>
        [SettingsUIButton]
        public bool OpenGameFolder
        {
            set => Mod.OpenGameFolder();
        }

        /// <summary>Read once, when the game starts.</summary>
        [SettingsUIDisableByCondition(typeof(FasterStartupSetting), nameof(IsNotInstalled))]
        public bool Enabled { get; set; } = true;

        /// <summary>One frame instead of four after each mod. Off by default: the game initializes the prefabs of a mod within one frame, but other mods may count on the longer wait. Read once, when the game starts.</summary>
        [SettingsUIDisableByCondition(typeof(FasterStartupSetting), nameof(IsNotSpedUp))]
        public bool ShortenWaits { get; set; }

        /// <summary>Also time the parts of each phase. Read once, when the game starts.</summary>
        [SettingsUIDisableByCondition(typeof(FasterStartupSetting), nameof(IsNotInstalled))]
        public bool DetailedTiming { get; set; }

        /// <summary>Whether to show a notification while the speed-up is missing or out of date.</summary>
        public bool ShowNotice { get; set; } = true;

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

        public bool CannotInstall()
        {
            return !Mod.CanInstall;
        }

        public bool CannotRemove()
        {
            return !Mod.CanRemove;
        }

        public bool IsNotInstalled()
        {
            return !Mod.IsInstalled;
        }

        public bool IsNotSpedUp()
        {
            return !Mod.IsInstalled || !Enabled;
        }

        public override void SetDefaults()
        {
            Enabled = true;
            ShortenWaits = false;
            DetailedTiming = false;
            ShowNotice = true;
        }
    }

    internal abstract class LocaleBase : IDictionarySource
    {
        private readonly FasterStartupSetting m_Setting;

        protected LocaleBase(FasterStartupSetting setting)
        {
            m_Setting = setting;
        }

        public static string MessageId(string key)
        {
            return "FasterStartup." + key;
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
                { m_Setting.GetOptionWarningLocaleID(nameof(FasterStartupSetting.Install)), InstallWarning },
                { m_Setting.GetOptionWarningLocaleID(nameof(FasterStartupSetting.Remove)), RemoveWarning },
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
        public LocaleEN(FasterStartupSetting setting) : base(setting) { }

        protected override Dictionary<string, (string label, string description)> Options => new Dictionary<string, (string, string)>
        {
            { nameof(FasterStartupSetting.Status), ("Status", "Whether the part that speeds up the start is installed. It has to be running before the game looks at the first mod, so it goes into the game's own folder and is started before the game. Without it this mod does nothing.") },
            { nameof(FasterStartupSetting.ThisStart), ("This start", "Time from the start of the game until every mod was ready. Each start is added to ModsData/FasterStartup/startup_history.csv.") },
            { nameof(FasterStartupSetting.Install), ("Install or update", "Adds these files next to Cities2.exe: winhttp.dll (UnityDoorstop, also used by BepInEx), doorstop_config.ini and the folder FasterStartup. None of the game's own files is changed. Not possible if another program, such as BepInEx, already uses files of the same name. Takes effect at the next start of the game. Updates are never installed on their own: press this button again.") },
            { nameof(FasterStartupSetting.Remove), ("Remove", "Deletes those files again. Press this before you unsubscribe: unsubscribing alone does not delete them.") },
            { nameof(FasterStartupSetting.OpenGameFolder), ("Open the game's folder", "Opens the folder of Cities2.exe in File Explorer. If the game does not start any more, delete winhttp.dll there: that alone turns the speed-up off.") },
            { nameof(FasterStartupSetting.Enabled), ("Speed up loading of mods", "Turn off to compare with the game's own speed. Takes effect at the next start of the game.") },
            { nameof(FasterStartupSetting.ShortenWaits), ("Shorter waits between mods", "The game pauses for four frames after each mod it switches on; this makes it one. Off by default, because some mods might need the longer wait: turn it on only if every mod still loads properly, and check that before you save a city. Takes effect at the next start of the game.") },
            { nameof(FasterStartupSetting.DetailedTiming), ("Detailed timing (troubleshooting)", "Does not make anything faster. Also measures the parts of each phase, and records which files, code mods and prefabs were loaded, to compare starts (ModsData/FasterStartup; about 10 MB per start with 1,000 mods). Takes effect at the next start of the game.") },
            { nameof(FasterStartupSetting.ShowNotice), ("Notify when not installed or out of date", "Shows a notification in the main menu while the speed-up is not installed, is older than the one in this mod, or cannot be used on this PC.") },
            { nameof(FasterStartupSetting.ReportProblem), ("Report a problem", "Makes a zip of the logs for a bug report and opens the report form on GitHub in your browser, with the mod and game versions filled in (a free GitHub account is needed). The zip holds the logs of this mod (this start and the two before it), your start times, the settings of this mod, the game's logs of loading mods and a list of your code mods. Your Windows user name, Steam ID, e-mail addresses and computer name are taken out. Nothing is sent automatically: look at the zip and attach it to the report yourself.") },
            { nameof(FasterStartupSetting.SendRequest), ("Send a request", "Opens the form for ideas, requests and questions on GitHub in your browser (a free GitHub account is needed). Japanese or English is fine.") },
        };

        protected override string InstallWarning => "Add files to the game's own folder?\n\nFaster Startup only works from there. It adds winhttp.dll, doorstop_config.ini and the folder FasterStartup next to Cities2.exe and changes none of the game's files. Some antivirus programs may be suspicious of a winhttp.dll there.\n\nIf the game does not start any more, delete winhttp.dll in that folder.\n\nThe files stay there when you unsubscribe, until you press Remove. They take effect at the next start of the game.";

        protected override string RemoveWarning => "Delete the files of Faster Startup from the game's folder? From the next start on, the game loads mods at its own speed again.";

        protected override Dictionary<string, string> Messages => new Dictionary<string, string>
        {
            { "None", "Not installed" },
            { "Active", "{INSTALLED} installed and active" },
            { "NextStart", "{INSTALLED} installed. Active from the next start" },
            { "Old", "{INSTALLED} installed, {BUNDLED} available" },
            { "Removed", "Removed. Active until you quit the game" },
            { "Incomplete", "Files are missing or damaged. Install it again or remove it" },
            { "Disabled", "{INSTALLED} installed, turned off at this start" },
            { "Paused", "{INSTALLED} installed. Left out of this start as a precaution, active again from the next one" },
            { "Partly", "{INSTALLED} installed. Part of the speed-up does not fit this version of the game and is off" },
            { "GameChanged", "{INSTALLED} installed, but it does not fit this version of the game and is off" },
            { "Failed", "{INSTALLED} installed, but it did not work at this start. Please report the problem" },
            { "Foreign", "Not possible: another program (such as BepInEx) uses files of the same name in the game's folder" },
            { "Wine", "Not available on Linux and Steam Deck" },
            { "Broken", "The files of this mod are incomplete. Restart the game to download it again" },
            { "NoticeInstall", "Not installed yet. Click to see what it does and install it" },
            { "NoticeUpdate", "Version {BUNDLED} can be installed. Click to install" },
            { "NoticeImpossible", "Cannot be used on this PC. Click to see why" },
            { "Installed", "Faster Startup {BUNDLED} is installed. It takes effect at the next start of the game.\n\nPlease remember: if the game does not start any more, delete winhttp.dll in the folder of Cities2.exe. That alone turns it off." },
            { "RemovedNow", "Faster Startup is removed from the game's folder. You can now unsubscribe from this mod." },
            { "ActionFailed", "That did not work: {DETAIL}" },
        };
    }

    internal sealed class LocaleJA : LocaleBase
    {
        public LocaleJA(FasterStartupSetting setting) : base(setting) { }

        protected override Dictionary<string, (string label, string description)> Options => new Dictionary<string, (string, string)>
        {
            { nameof(FasterStartupSetting.Status), ("状態", "起動を速くする部品が入っているかどうかです。ゲームが最初のMODを調べるより先に動く必要があるので、ゲームのフォルダーに置き、ゲーム本体より先に起動します。部品がなければ、このMODは何もしません。") },
            { nameof(FasterStartupSetting.ThisStart), ("今回の起動時間", "ゲームの起動から、すべてのMODの準備が終わるまでの時間です。起動のたびに ModsData/FasterStartup/startup_history.csv へ記録します。") },
            { nameof(FasterStartupSetting.Install), ("インストール・更新", "Cities2.exe と同じフォルダーに、winhttp.dll（UnityDoorstop。BepInExも使っている部品）、doorstop_config.ini、FasterStartup フォルダーを追加します。ゲームの元のファイルは変更しません。BepInExなど、ほかのプログラムが同じ名前のファイルを使っているときは、インストールできません。次にゲームを起動したときから有効になります。更新も自動では行わないので、もう一度このボタンを押してください。") },
            { nameof(FasterStartupSetting.Remove), ("削除", "追加したファイルを削除します。このMODのサブスクライブを解除する前に押してください。解除しただけでは、ファイルは残ります。") },
            { nameof(FasterStartupSetting.OpenGameFolder), ("ゲームのフォルダーを開く", "Cities2.exe のあるフォルダーをエクスプローラーで開きます。ゲームが起動しなくなったときは、ここにある winhttp.dll を削除してください。それだけで、高速化は止まります。") },
            { nameof(FasterStartupSetting.Enabled), ("MODの読み込みを高速化", "オフにすると、ゲーム本来の速さと比べられます。次にゲームを起動したときから有効になります。") },
            { nameof(FasterStartupSetting.ShortenWaits), ("MODごとの待ち時間を短縮", "ゲームは、MODを1つ有効にするたびに4フレーム待ちます。これを1フレームにします。長い待ち時間を必要とするMODがあるかもしれないので、既定ではオフです。オンにするときは、都市をセーブする前に、すべてのMODが正しく読み込まれているか確かめてください。次にゲームを起動したときから有効になります。") },
            { nameof(FasterStartupSetting.DetailedTiming), ("詳しい計測（不具合の調査用）", "起動は速くなりません。各段階の内訳も計測し、読み込まれたファイル・コードMOD・プレハブを記録します。起動どうしの比較に使います（ModsData/FasterStartup。MODが1,000個ほどだと、起動1回につき約10MB）。次にゲームを起動したときから有効になります。") },
            { nameof(FasterStartupSetting.ShowNotice), ("未インストール・更新を通知する", "高速化の部品が入っていないとき、このMODに入っているものより古いとき、このパソコンでは使えないときに、メインメニューで通知します。") },
            { nameof(FasterStartupSetting.ReportProblem), ("不具合を報告する", "不具合の報告用に記録（ログ）をまとめた zip を作り、ブラウザーでGitHubの報告ページを開きます。MODとゲームの版は記入済みになります（GitHubの無料アカウントが必要です）。zip に入るのは、このMODの記録（今回と、その前の2回の起動）、起動時間の記録、このMODの設定、ゲームのMOD読み込みの記録、コードMODの一覧です。Windowsのユーザー名、Steam ID、メールアドレス、パソコンの名前は取り除きます。自動では何も送りません。zip の中身を確かめて、自分で報告に添付してください。") },
            { nameof(FasterStartupSetting.SendRequest), ("要望を送る", "アイデア、要望、質問を書くGitHubのページをブラウザーで開きます（GitHubの無料アカウントが必要です）。日本語でも英語でも大丈夫です。") },
        };

        protected override string InstallWarning => "ゲームのフォルダーにファイルを追加しますか？\n\nFaster Startup は、ゲームのフォルダーに置かないと動きません。Cities2.exe と同じフォルダーに winhttp.dll、doorstop_config.ini、FasterStartup フォルダーを追加します。ゲームの元のファイルは変更しません。ウイルス対策ソフトによっては、winhttp.dll を疑うことがあります。\n\nもしゲームが起動しなくなったら、そのフォルダーの winhttp.dll を削除してください。\n\nサブスクライブを解除しても、「削除」を押すまではファイルが残ります。次にゲームを起動したときから有効になります。";

        protected override string RemoveWarning => "Faster Startup のファイルを、ゲームのフォルダーから削除しますか？次の起動から、MODの読み込みはゲーム本来の速さに戻ります。";

        protected override Dictionary<string, string> Messages => new Dictionary<string, string>
        {
            { "None", "未インストール" },
            { "Active", "{INSTALLED} をインストール済み（有効）" },
            { "NextStart", "{INSTALLED} をインストール済み（次の起動から有効）" },
            { "Old", "{INSTALLED} をインストール済み（{BUNDLED} に更新できます）" },
            { "Removed", "削除済み（ゲームを終了するまでは有効）" },
            { "Incomplete", "ファイルが足りないか、壊れています。もう一度インストールするか、削除してください" },
            { "Disabled", "{INSTALLED} をインストール済み（今回の起動ではオフ）" },
            { "Paused", "{INSTALLED} をインストール済み（今回は念のため休止。次の起動から有効）" },
            { "Partly", "{INSTALLED} をインストール済み（一部は、このゲームの版に合わないためオフ）" },
            { "GameChanged", "{INSTALLED} をインストール済み（このゲームの版に合わないため、高速化はオフ）" },
            { "Failed", "{INSTALLED} をインストール済みですが、今回の起動では動きませんでした。不具合として報告してください" },
            { "Foreign", "使えません。ほかのプログラム（BepInExなど）が、ゲームのフォルダーで同じ名前のファイルを使っています" },
            { "Wine", "LinuxとSteam Deckでは使えません" },
            { "Broken", "このMODのファイルが足りません。ゲームを再起動して、ダウンロードし直してください" },
            { "NoticeInstall", "まだインストールされていません。クリックすると、内容を確認してインストールできます" },
            { "NoticeUpdate", "{BUNDLED} をインストールできます。クリックするとインストールできます" },
            { "NoticeImpossible", "このパソコンでは使えません。クリックすると理由を表示します" },
            { "Installed", "Faster Startup {BUNDLED} をインストールしました。次にゲームを起動したときから有効になります。\n\n覚えておいてください: もしゲームが起動しなくなったら、Cities2.exe と同じフォルダーにある winhttp.dll を削除してください。それだけで、高速化は止まります。" },
            { "RemovedNow", "Faster Startup をゲームのフォルダーから削除しました。このMODのサブスクライブを解除しても大丈夫です。" },
            { "ActionFailed", "処理できませんでした: {DETAIL}" },
        };
    }
}
