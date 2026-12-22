using System;
using System.Collections.Generic;
using System.IO;

using Colossal;
using Colossal.IO.AssetDatabase;
using Colossal.PSI.Environment;

using Game.Modding;
using Game.Settings;
using Game.UI.Localization;

namespace FasterStartup
{
    // Not named "Setting": ApplyAndSave() saves the first setting whose class has that name, which may be another mod's.
    [FileLocation("ModsSettings/FasterStartup/FasterStartup")]
    public class FasterStartupSetting : ModSetting
    {
        public FasterStartupSetting(IMod mod) : base(mod)
        {
        }

        /// <summary>Read once, when the game starts.</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>One frame instead of four after each mod. Off by default: the game initializes the prefabs of a mod within one frame, but other mods may count on the longer wait. Read once, when the game starts.</summary>
        public bool ShortenWaits { get; set; }

        /// <summary>Also time the parts of each phase. Read once, when the game starts.</summary>
        public bool DetailedTiming { get; set; }

        /// <summary>A line of text on the options page: how long this start took.</summary>
        public LocalizedString ThisStart => StartupTimer.IsTooLate
            ? new LocalizedString(TooLateId, null, new Dictionary<string, ILocElement> { { "TIME", LocalizedString.Value(StartupTimer.Summary) } })
            : LocalizedString.Value(StartupTimer.Summary);

        internal const string TooLateId = "FasterStartup.TooLate";

        /// <summary>Takes this mod out of the local Mods folder, also when the installer on Paradox Mods is already gone.</summary>
        [SettingsUIButton]
        [SettingsUIConfirmation]
        [SettingsUIDisableByCondition(typeof(FasterStartupSetting), nameof(IsRemoved))]
        public bool Remove
        {
            set
            {
                try
                {
                    // Without this mod the early part does nothing, but nobody would find it there any more.
                    EarlyInstall early = EarlyInstall.Here;
                    if (early.HasOurs)
                    {
                        early.Remove();
                        Mod.Log.Info("The early part is removed from the game's folder");
                    }
                    IReadOnlyList<string> left = Local.Remove();
                    Mod.Log.Info($"Removed from the local mods{(left.Count > 0 ? "; left alone: " + string.Join(", ", left) : "")}");
                }
                catch (Exception exception)
                {
                    Mod.Log.Error(exception, "Could not be removed");
                }
            }
        }

        /// <summary>For looking at the files, or deleting them by hand, when something is wrong.</summary>
        [SettingsUIButton]
        public bool OpenFolder
        {
            set
            {
                try
                {
                    Local.OpenFolder();
                }
                catch (Exception exception)
                {
                    Mod.Log.Error(exception, "The folder could not be opened");
                }
            }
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

        public bool IsRemoved()
        {
            return !Local.Exists;
        }

        private static LocalInstall Local => new LocalInstall(Path.Combine(EnvPath.kUserDataPath, "Mods"));

        public override void SetDefaults()
        {
            Enabled = true;
            ShortenWaits = false;
            DetailedTiming = false;
        }
    }

    internal abstract class LocaleBase : IDictionarySource
    {
        protected readonly FasterStartupSetting Setting;

        protected LocaleBase(FasterStartupSetting setting)
        {
            Setting = setting;
        }

        protected abstract string[] Texts { get; }

        public IEnumerable<KeyValuePair<string, string>> ReadEntries(IList<IDictionaryEntryError> errors, Dictionary<string, int> indexCounts)
        {
            string[] t = Texts;
            return new Dictionary<string, string>
            {
                { Setting.GetSettingsLocaleID(), "Faster Startup" },
                { Setting.GetOptionLabelLocaleID(nameof(FasterStartupSetting.Enabled)), t[0] },
                { Setting.GetOptionDescLocaleID(nameof(FasterStartupSetting.Enabled)), t[1] },
                { Setting.GetOptionLabelLocaleID(nameof(FasterStartupSetting.DetailedTiming)), t[2] },
                { Setting.GetOptionDescLocaleID(nameof(FasterStartupSetting.DetailedTiming)), t[3] },
                { Setting.GetOptionLabelLocaleID(nameof(FasterStartupSetting.ThisStart)), t[4] },
                { Setting.GetOptionDescLocaleID(nameof(FasterStartupSetting.ThisStart)), t[5] },
                { Setting.GetOptionLabelLocaleID(nameof(FasterStartupSetting.ShortenWaits)), t[6] },
                { Setting.GetOptionDescLocaleID(nameof(FasterStartupSetting.ShortenWaits)), t[7] },
                { Setting.GetOptionLabelLocaleID(nameof(FasterStartupSetting.Remove)), t[8] },
                { Setting.GetOptionDescLocaleID(nameof(FasterStartupSetting.Remove)), t[9] },
                { Setting.GetOptionWarningLocaleID(nameof(FasterStartupSetting.Remove)), t[10] },
                { FasterStartupSetting.TooLateId, t[11] },
                { Setting.GetOptionLabelLocaleID(nameof(FasterStartupSetting.OpenFolder)), t[12] },
                { Setting.GetOptionDescLocaleID(nameof(FasterStartupSetting.OpenFolder)), t[13] },
                { Setting.GetOptionLabelLocaleID(nameof(FasterStartupSetting.ReportProblem)), t[14] },
                { Setting.GetOptionDescLocaleID(nameof(FasterStartupSetting.ReportProblem)), t[15] },
                { Setting.GetOptionLabelLocaleID(nameof(FasterStartupSetting.SendRequest)), t[16] },
                { Setting.GetOptionDescLocaleID(nameof(FasterStartupSetting.SendRequest)), t[17] },
            };
        }

        public void Unload()
        {
        }
    }

    internal sealed class LocaleEN : LocaleBase
    {
        public LocaleEN(FasterStartupSetting setting) : base(setting) { }

        protected override string[] Texts => new[]
        {
            "Speed up loading of mods",
            "Turn off to compare with the game's own speed. Takes effect at the next start of the game.",
            "Detailed timing (troubleshooting)",
            "Does not make anything faster. Also measures the parts of each phase, and records which files, code mods and prefabs were loaded, to compare starts (ModsData/FasterStartup; about 10 MB per start with 1,000 mods). Takes effect at the next start of the game.",
            "This start",
            "Time from the start of the game until every mod was ready. Each start is added to ModsData/FasterStartup/startup_history.csv. When the connection to Paradox Mods is ready very early, the game loads the mods before Faster Startup. Such a start is not sped up and is marked here. Whether it happens differs from start to start. The early part (Options > Faster Startup – Installer) speeds up these starts too.",
            "Shorter waits between mods",
            "The game pauses for four frames after each mod it switches on; this makes it one. Off by default, because some mods might need the longer wait: turn it on only if every mod still loads properly, and check that before you save a city. Takes effect at the next start of the game.",
            "Remove Faster Startup",
            "Deletes the files of this mod from the local Mods folder (Mods/FasterStartup), and the early part from the game's folder if it is installed. It stays active until you quit the game.",
            "Delete Faster Startup from the local Mods folder? From the next start on, the game loads mods at its own speed again.",
            "{TIME}, not sped up: the game loaded the mods first",
            "Open the install folder",
            "Opens Mods/FasterStartup in File Explorer. If something is wrong and the buttons do not help, quit the game and delete the folder FasterStartup: that turns the speed-up off completely.",
            "Report a problem",
            "Makes a zip of the logs for a bug report and opens the report form on GitHub in your browser, with the mod and game versions filled in (a free GitHub account is needed). The zip holds the logs of this mod (this start and the two before it), your start times, the settings of this mod, the game's logs of loading mods and a list of your code mods. Your Windows user name, Steam ID, e-mail addresses and computer name are taken out. Nothing is sent automatically: look at the zip and attach it to the report yourself.",
            "Send a request",
            "Opens the form for ideas, requests and questions on GitHub in your browser (a free GitHub account is needed). Japanese or English is fine.",
        };
    }

    internal sealed class LocaleJA : LocaleBase
    {
        public LocaleJA(FasterStartupSetting setting) : base(setting) { }

        protected override string[] Texts => new[]
        {
            "MODの読み込みを高速化",
            "オフにすると、ゲーム本来の速さと比べられます。次にゲームを起動したときから有効になります。",
            "詳しい計測（不具合の調査用）",
            "起動は速くなりません。各段階の内訳も計測し、読み込まれたファイル・コードMOD・プレハブを記録します。起動どうしの比較に使います（ModsData/FasterStartup。MODが1,000個ほどだと、起動1回につき約10MB）。次にゲームを起動したときから有効になります。",
            "今回の起動時間",
            "ゲームの起動から、すべてのMODの準備が終わるまでの時間です。起動のたびに ModsData/FasterStartup/startup_history.csv へ記録します。Paradox Modsへの接続がとても早く終わると、ゲームがFaster Startupより先にMODを読み込みます。その起動は速くならないので、ここにそう表示します。起こるかどうかは、起動のたびに変わります。オプション > Faster Startup – Installer の「先に読み込む部品」を入れると、この起動も速くできます。",
            "MODごとの待ち時間を短縮",
            "ゲームは、MODを1つ有効にするたびに4フレーム待ちます。これを1フレームにします。長い待ち時間を必要とするMODがあるかもしれないので、既定ではオフです。オンにするときは、都市をセーブする前に、すべてのMODが正しく読み込まれているか確かめてください。次にゲームを起動したときから有効になります。",
            "Faster Startup を削除",
            "ローカルのModsフォルダー（Mods/FasterStartup）から、このMODのファイルを削除します。「先に読み込む部品」が入っていれば、ゲームのフォルダーからそれも削除します。ゲームを終了するまでは、有効なままです。",
            "Faster StartupをローカルのModsフォルダーから削除しますか？次の起動から、MODの読み込みはゲーム本来の速さに戻ります。",
            "{TIME}（ゲームが先にMODを読み込んだため、高速化なし）",
            "インストール先のフォルダーを開く",
            "Mods/FasterStartup をエクスプローラーで開きます。不具合があり、ボタンでも解決しないときは、ゲームを終了してから FasterStartup フォルダーを削除してください。高速化は完全に止まります。",
            "不具合を報告する",
            "不具合の報告用に記録（ログ）をまとめた zip を作り、ブラウザーでGitHubの報告ページを開きます。MODとゲームの版は記入済みになります（GitHubの無料アカウントが必要です）。zip に入るのは、このMODの記録（今回と、その前の2回の起動）、起動時間の記録、このMODの設定、ゲームのMOD読み込みの記録、コードMODの一覧です。Windowsのユーザー名、Steam ID、メールアドレス、パソコンの名前は取り除きます。自動では何も送りません。zip の中身を確かめて、自分で報告に添付してください。",
            "要望を送る",
            "アイデア、要望、質問を書くGitHubのページをブラウザーで開きます（GitHubの無料アカウントが必要です）。日本語でも英語でも大丈夫です。",
        };
    }
}
