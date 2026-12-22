using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

using Colossal.IO.AssetDatabase;

using Game.Modding;
using Game.SceneFlow;
using Game.UI;
using Game.UI.Localization;

namespace FasterStartup
{
    /// <summary>
    /// The options' "Report a problem" and "Send a request" buttons, the same in both mods: a zip of the logs is made on
    /// the player's PC and shown in File Explorer, and the GitHub form opens in the browser with the versions filled in.
    /// Nothing is sent by the mod; the player checks the zip and attaches it.
    /// </summary>
    internal static class BugReport
    {
        public const string IssuesUrl = "https://github.com/nekonekoinu/FasterStartup/issues";

        /// <summary>Longer logs are cut in the middle: how the start began matters here as much as how it ended.</summary>
        private const int MaxBytes = 6 * 1024 * 1024;

        /// <summary>Older zips in the Reports folder are removed.</summary>
        private const int KeepReports = 10;

        private const string ShownFolder = "ModsData/FasterStartup/Reports/";

        private static string s_Version;
        private static Action<string> s_Info;
        private static Action<string> s_Warn;

        private static string Root => UnityEngine.Application.persistentDataPath;

        private static string ReportFolder => Path.Combine(Root, "ModsData", "FasterStartup", "Reports");

        /// <summary>Which of the two mods asks, and where it logs.</summary>
        public static void Use(string version, Action<string> info, Action<string> warn)
        {
            s_Version = version;
            s_Info = info;
            s_Warn = warn;
        }

        /// <summary>"Report a problem": the zip, File Explorer, the bug report form, and a message saying what happened.</summary>
        public static void ReportProblem()
        {
            string zipPath;
            try
            {
                zipPath = MakeZip();
            }
            catch (Exception e)
            {
                s_Warn($"Problem report: the zip could not be made ({e.GetType().Name}: {e.Message}).");
                OpenForm("bug_report.yml");
                ShowMessage(Ja()
                    ? $"報告用の zip を作れませんでした（{e.Message}）。\n\nブラウザーで GitHub の報告ページを開きました。代わりに、Logs フォルダーの FasterStartup.log と FasterStartupInstaller.log を添付してください（AppData/LocalLow/Colossal Order/Cities Skylines II の中）。"
                    : $"The zip for the report could not be made ({e.Message}).\n\nThe report form opened in your browser. Please attach Logs/FasterStartup.log and Logs/FasterStartupInstaller.log instead (in AppData/LocalLow/Colossal Order/Cities Skylines II).");
                return;
            }
            s_Info($"Problem report: {Path.GetFileName(zipPath)} made in {ShownFolder}; opening the report form.");
            ShowInExplorer(zipPath);
            OpenForm("bug_report.yml");
            string shown = ShownFolder + Path.GetFileName(zipPath);
            ShowMessage(Ja()
                ? $"報告用の zip を保存しました。\n{shown}\n（AppData/LocalLow/Colossal Order/Cities Skylines II の中。エクスプローラーで表示しています）\n\nブラウザーで GitHub の報告ページを開きました。何が起きたかを書き、この zip を添付してください。自動では何も送っていません。"
                : $"The zip for the report was saved:\n{shown}\n(in AppData/LocalLow/Colossal Order/Cities Skylines II; File Explorer shows it)\n\nThe report form opened in your browser. Describe what happened and attach the zip. Nothing has been sent.");
        }

        /// <summary>"Send a request": the request form.</summary>
        public static void SendRequest()
        {
            s_Info("Request: opening the request form.");
            OpenForm("feature_request.yml");
        }

        /// <summary>The GitHub issue form, with the versions filled in (issue forms take a field's id as a query parameter).</summary>
        private static void OpenForm(string template)
        {
            string url = $"{IssuesUrl}/new?template={template}"
                + "&mod-version=" + Uri.EscapeDataString(s_Version)
                + "&game-version=" + Uri.EscapeDataString(GameVersionText());
            try
            {
                UnityEngine.Application.OpenURL(url);
            }
            catch (Exception e)
            {
                s_Warn($"The form could not be opened in the browser ({e.Message}): {url}");
            }
        }

        private static string MakeZip()
        {
            Directory.CreateDirectory(ReportFolder);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string zipPath = Path.Combine(ReportFolder, $"FasterStartup-report-{stamp}.zip");
            WriteZip(zipPath, Root, Summary);
            RemoveOldReports();
            return zipPath;
        }

        internal static void WriteZip(string zipPath, string root, Func<List<string>, string> summary)
        {
            string logs = Path.Combine(root, "Logs");
            string data = Path.Combine(root, "ModsData", "FasterStartup");
            string settings = Path.Combine(root, "ModsSettings");
            var notes = new List<string>();
            var cleaner = new Cleaner();
            using (var file = new FileStream(zipPath, FileMode.Create, FileAccess.Write))
            using (var zip = new ZipArchive(file, ZipArchiveMode.Create))
            {
                AddLog(zip, cleaner, Path.Combine(logs, "FasterStartup.log"), "FasterStartup.log", notes);
                AddLog(zip, cleaner, Path.Combine(data, "Logs", "session-1.log"), "FasterStartup-previous-start.log", notes);
                AddLog(zip, cleaner, Path.Combine(data, "Logs", "session-2.log"), "FasterStartup-start-before.log", notes);
                AddLog(zip, cleaner, Path.Combine(logs, "FasterStartup.Early.log"), "FasterStartup.Early.log", notes);
                AddLog(zip, cleaner, Path.Combine(Path.GetTempPath(), "FasterStartup.Early.error.txt"), "FasterStartup.Early.error.txt", notes);
                AddLog(zip, cleaner, Path.Combine(logs, "FasterStartupInstaller.log"), "FasterStartupInstaller.log", notes);
                AddLog(zip, cleaner, Path.Combine(data, "startup_history.csv"), "startup_history.csv", notes);
                AddLog(zip, cleaner, Path.Combine(settings, "FasterStartup", "FasterStartup.coc"), "settings-FasterStartup.txt", notes);
                AddLog(zip, cleaner, Path.Combine(settings, "FasterStartupInstaller", "FasterStartupInstaller.coc"), "settings-FasterStartupInstaller.txt", notes);
                AddLog(zip, cleaner, Path.Combine(logs, "SceneFlow.log"), "game-SceneFlow.log", notes);
                AddLog(zip, cleaner, Path.Combine(logs, "Modding.log"), "game-Modding.log", notes);
                AddLog(zip, cleaner, Path.Combine(root, "Player.log"), "game-Player.log", notes);
                AddLog(zip, cleaner, Path.Combine(root, "Player-prev.log"), "game-Player-prev.log", notes);
                AddText(zip, "report.txt", cleaner.Clean(summary(notes)));
            }
        }

        /// <summary>The versions, the PC and the code mods, and what each file of the zip is.</summary>
        private static string Summary(List<string> notes)
        {
            var text = new StringBuilder();
            text.AppendLine("Faster Startup: problem report");
            text.AppendLine($"Made: {DateTime.Now:yyyy-MM-dd HH:mm:ss} (local time)");
            text.AppendLine($"Mod version: {s_Version}");
            text.AppendLine($"Game version: {GameVersionText()}");
            Try(text, () => $"System: {UnityEngine.SystemInfo.operatingSystem}; {UnityEngine.SystemInfo.processorType}; {UnityEngine.SystemInfo.systemMemorySize} MB; {UnityEngine.SystemInfo.graphicsDeviceName}");
            Try(text, () => $"Language: {GameManager.instance?.localizationManager?.activeLocaleId}");
            text.AppendLine();
            text.AppendLine("Code mods (libraries shipped with them left out):");
            Try(text, ModsText);
            text.AppendLine();
            text.AppendLine("Files (a settings file is missing while every setting has its default):");
            foreach (string note in notes)
            {
                text.AppendLine("  " + note);
            }
            text.AppendLine();
            text.AppendLine("Your Windows user name, Steam ID, e-mail addresses and computer name were replaced with <user>, <steam-id>, <e-mail> and <computer> in every file.");
            return text.ToString();
        }

        private static string ModsText()
        {
            var text = new StringBuilder();
            ModManager mods = GameManager.instance?.modManager;
            if (mods == null)
            {
                return "  (no list)";
            }
            foreach (ModManager.ModInfo info in mods)
            {
                string line;
                try
                {
                    ExecutableAsset asset = info.asset;
                    if (!asset.isMod)
                    {
                        continue;   // libraries shipped with mods (0Harmony and the like)
                    }
                    string where = asset.isLocal ? "local" : "Paradox Mods";
                    string title = null;
                    string id = null;
                    try
                    {
                        var meta = asset.GetMeta();
                        title = meta.displayName;
                        id = meta.platformID;
                    }
                    catch
                    {
                    }
                    line = $"  {asset.name} {asset.version}"
                        + (string.IsNullOrEmpty(title) || title == asset.name ? "" : $" \"{title}\"")
                        + (string.IsNullOrEmpty(id) ? $" ({where})" : $" ({where} {id})")
                        + $" {info.state}";
                }
                catch (Exception e)
                {
                    line = "  (" + e.GetType().Name + ")";
                }
                text.AppendLine(line);
            }
            return text.ToString().TrimEnd();
        }

        private static void Try(StringBuilder text, Func<string> line)
        {
            try
            {
                text.AppendLine(line());
            }
            catch (Exception e)
            {
                text.AppendLine("  (" + e.GetType().Name + ": " + e.Message + ")");
            }
        }

        public static string GameVersionText()
        {
            try
            {
                return Game.Version.current.shortVersion;
            }
            catch
            {
                return UnityEngine.Application.version;
            }
        }

        /// <summary>A log into the zip, cleaned of personal details.</summary>
        private static void AddLog(ZipArchive zip, Cleaner cleaner, string path, string name, List<string> notes)
        {
            if (!File.Exists(path))
            {
                notes.Add($"{name}: (no file)");
                return;
            }
            var info = new FileInfo(path);
            string text = Read(path, out bool cut);
            AddText(zip, name, cleaner.Clean(text));
            notes.Add($"{name}: written {info.LastWriteTime:yyyy-MM-dd HH:mm:ss}, {info.Length / 1024} KB" + (cut ? " (the middle was left out)" : ""));
        }

        /// <summary>Reads a file the game may still be writing.</summary>
        private static string Read(string path, out bool cut)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                cut = stream.Length > MaxBytes;
                if (!cut)
                {
                    using (var reader = new StreamReader(stream, Encoding.UTF8, true))
                    {
                        return reader.ReadToEnd();
                    }
                }
                string head = Part(stream);
                stream.Seek(-MaxBytes / 2, SeekOrigin.End);
                string end = Part(stream);
                return head.Substring(0, head.LastIndexOf('\n') + 1) + "[...]\n" + end.Substring(end.IndexOf('\n') + 1);
            }
        }

        private static string Part(Stream stream)
        {
            var bytes = new byte[MaxBytes / 2];
            int count = 0;
            int read;
            while (count < bytes.Length && (read = stream.Read(bytes, count, bytes.Length - count)) > 0)
            {
                count += read;
            }
            return Encoding.UTF8.GetString(bytes, 0, count);
        }

        private static void AddText(ZipArchive zip, string name, string text)
        {
            ZipArchiveEntry entry = zip.CreateEntry(name, CompressionLevel.Optimal);
            using (var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false)))
            {
                writer.Write(text);
            }
        }

        private static void RemoveOldReports()
        {
            try
            {
                var zips = new List<FileInfo>(new DirectoryInfo(ReportFolder).GetFiles("FasterStartup-report-*.zip"));
                zips.Sort((a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
                for (int i = KeepReports; i < zips.Count; i++)
                {
                    zips[i].Delete();
                }
            }
            catch
            {
            }
        }

        private static void ShowInExplorer(string path)
        {
            try
            {
                System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + path.Replace('/', '\\') + "\"");
            }
            catch (Exception e)
            {
                s_Warn($"File Explorer could not be opened ({e.Message}).");
                try
                {
                    UnityEngine.Application.OpenURL("file:///" + ReportFolder.Replace('\\', '/'));
                }
                catch
                {
                }
            }
        }

        private static void ShowMessage(string message)
        {
            try
            {
                var dialog = new MessageDialog(LocalizedString.Value("Faster Startup"), LocalizedString.Value(message), LocalizedString.Id("Common.OK"));
                GameManager.instance.userInterface.appBindings.ShowMessageDialog(dialog, _ => { });
            }
            catch (Exception e)
            {
                s_Warn($"The message could not be shown ({e.Message}).");
            }
        }

        private static bool Ja()
        {
            string locale = GameManager.instance?.localizationManager?.activeLocaleId;
            return locale != null && locale.StartsWith("ja");
        }

        /// <summary>Takes the Windows user name, Steam ID, e-mail addresses and computer name out of a text.</summary>
        private sealed class Cleaner
        {
            private static readonly Regex s_SteamId = new Regex(@"7656119\d{10}", RegexOptions.Compiled);
            private static readonly Regex s_Email = new Regex(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)*\.[A-Za-z]{2,}", RegexOptions.Compiled);

            private readonly List<KeyValuePair<Regex, string>> m_Rules = new List<KeyValuePair<Regex, string>>();

            public Cleaner()
            {
                string user = Environment.UserName;
                if (!string.IsNullOrEmpty(user))
                {
                    // The user name as a folder: C:\Users\name\..., C:/Users/name/..., and its URL-escaped form in asset paths.
                    foreach (string form in new[] { user, Uri.EscapeDataString(user) })
                    {
                        m_Rules.Add(new KeyValuePair<Regex, string>(
                            new Regex(@"(?<=[\\/])" + Regex.Escape(form) + @"(?=[\\/]|$)", RegexOptions.IgnoreCase | RegexOptions.Multiline), "<user>"));
                    }
                    // ...and anywhere else as a whole word, when it is long enough not to be an ordinary word.
                    if (user.Length >= 5)
                    {
                        m_Rules.Add(new KeyValuePair<Regex, string>(new Regex(@"\b" + Regex.Escape(user) + @"\b", RegexOptions.IgnoreCase), "<user>"));
                    }
                }
                string computer = Environment.MachineName;
                if (!string.IsNullOrEmpty(computer) && computer.Length >= 3)
                {
                    m_Rules.Add(new KeyValuePair<Regex, string>(new Regex(@"\b" + Regex.Escape(computer) + @"\b", RegexOptions.IgnoreCase), "<computer>"));
                }
            }

            public string Clean(string text)
            {
                if (string.IsNullOrEmpty(text))
                {
                    return text;
                }
                foreach (KeyValuePair<Regex, string> rule in m_Rules)
                {
                    text = rule.Key.Replace(text, rule.Value);
                }
                text = s_SteamId.Replace(text, "<steam-id>");
                return s_Email.Replace(text, "<e-mail>");
            }
        }
    }
}
