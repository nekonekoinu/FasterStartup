using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace FasterStartup
{
    /// <summary>
    /// Puts the speed-up next to Cities2.exe and takes it out again: UnityDoorstop (winhttp.dll and its settings) and
    /// FasterStartup.Early.dll, which it starts before the game. Only new files are added; none of the game's own is
    /// touched, and neither is anything another mod framework put there. Only ever called from a button the player pressed.
    /// </summary>
    internal sealed class EarlyInstall
    {
        public enum State
        {
            /// <summary>Nothing of ours is there.</summary>
            None,
            /// <summary>All files are there and work.</summary>
            Complete,
            /// <summary>Some of our files are missing or damaged; can be installed over or removed.</summary>
            Incomplete,
            /// <summary>Something else uses the same files (BepInEx, for one). Hands off.</summary>
            Foreign,
        }

        public const string MainFile = "FasterStartup.Early.dll";
        public const string ProxyFile = "winhttp.dll";
        public const string ConfigFile = "doorstop_config.ini";

        private const string FolderName = "FasterStartup";
        private const string LicenseFile = "LICENSES.txt";
        private const string Pending = ".new";
        private const string Old = "winhttp.dll.fasterstartup-old";

        // SHA-256 of the winhttp.dll of the UnityDoorstop versions this mod has shipped (4.5.0). Others are not ours.
        private static readonly HashSet<string> s_KnownProxies = new HashSet<string>
        {
            "8c6cdbc38836dee87e3368f5de1994d7c0ccebf29e4ce7aba3c0981f9375412c",
        };

        // The proxy last: without it nothing is started, so a half-done copy does nothing.
        private static readonly string[] s_Files = { MainFile, LicenseFile, ConfigFile, ProxyFile };

        private readonly string m_Game;

        /// <param name="gameFolder">The folder of Cities2.exe.</param>
        public EarlyInstall(string gameFolder)
        {
            m_Game = gameFolder;
        }

        private string Target(string file)
        {
            return file == ProxyFile || file == ConfigFile ? Path.Combine(m_Game, file) : Path.Combine(m_Game, FolderName, file);
        }

        private bool Has(string file)
        {
            return File.Exists(Target(file));
        }

        /// <summary>For this game.</summary>
        public static EarlyInstall Here => new EarlyInstall(Path.GetDirectoryName(UnityEngine.Application.dataPath));

        /// <summary>Whether there is something for Remove to do.</summary>
        public bool HasOurs => Has(MainFile) || Current == State.Complete || Current == State.Incomplete;

        public Version InstalledVersion => VersionOf(Target(MainFile));

        public static Version VersionOf(string file)
        {
            try
            {
                return File.Exists(file) ? AssemblyName.GetAssemblyName(file).Version : null;
            }
            catch (Exception)
            {
                return new Version(0, 0);   // there, but unreadable: can be installed over
            }
        }

        public State Current
        {
            get
            {
                bool config = Has(ConfigFile);
                bool proxy = Has(ProxyFile);
                if ((config && !IsOurConfig()) || (proxy && !IsKnownProxy()))
                {
                    return State.Foreign;
                }
                if (config && proxy && Has(MainFile))
                {
                    return InstalledVersion == new Version(0, 0) ? State.Incomplete : State.Complete;
                }
                return config || proxy || Has(MainFile) ? State.Incomplete : State.None;
            }
        }

        private bool IsOurConfig()
        {
            return File.ReadLines(Target(ConfigFile)).Any(line =>
                line.TrimStart(' ', '\t').StartsWith("target_assembly", StringComparison.OrdinalIgnoreCase) &&
                line.IndexOf(MainFile, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private bool IsKnownProxy()
        {
            using (SHA256 sha = SHA256.Create())
            using (var stream = new FileStream(Target(ProxyFile), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                return s_KnownProxies.Contains(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant());
            }
        }

        public void Install(string source)
        {
            foreach (string file in s_Files)
            {
                if (!File.Exists(Path.Combine(source, file)))
                {
                    throw new FileNotFoundException($"{file} is missing from the mod's own folder");
                }
            }
            if (Current == State.Foreign)
            {
                throw new InvalidOperationException($"another program uses {ProxyFile} or {ConfigFile}");
            }
            CleanUp();
            var added = new List<string>();
            bool folder = !Directory.Exists(Path.Combine(m_Game, FolderName));
            bool done = false;
            try
            {
                Directory.CreateDirectory(Path.Combine(m_Game, FolderName));
                foreach (string file in s_Files)
                {
                    byte[] content = File.ReadAllBytes(Path.Combine(source, file));
                    string pending = Target(file) + Pending;
                    File.WriteAllBytes(pending, content);
                    if (!File.ReadAllBytes(pending).SequenceEqual(content))
                    {
                        throw new IOException($"{file} was not written correctly");
                    }
                }
                foreach (string file in s_Files)
                {
                    string target = Target(file);
                    if (!File.Exists(target))
                    {
                        File.Move(target + Pending, target);
                        added.Add(target);
                    }
                    else if (file != ProxyFile)
                    {
                        File.Replace(target + Pending, target, null);
                    }
                    else if (!File.ReadAllBytes(target).SequenceEqual(File.ReadAllBytes(target + Pending)))
                    {
                        // In use by this very game: it can be renamed, not overwritten.
                        SetAside(target);
                        File.Move(target + Pending, target);
                    }
                }
                done = true;
            }
            finally
            {
                foreach (string file in s_Files)
                {
                    TryDelete(Target(file) + Pending);
                }
                if (!done)
                {
                    // Back to what was there before.
                    added.Reverse();
                    added.ForEach(TryDelete);
                    if (folder)
                    {
                        TryDeleteFolder();
                    }
                }
            }
        }

        /// <summary>Takes out what Install wrote, also while the game runs. Files that are not ours stay.</summary>
        public void Remove()
        {
            // The settings first: without them UnityDoorstop does nothing, whatever happens to the rest.
            if (Has(ConfigFile) && IsOurConfig())
            {
                File.Delete(Target(ConfigFile));
            }
            foreach (string file in new[] { MainFile, LicenseFile })
            {
                if (Has(file))   // File.Delete minds a missing folder
                {
                    File.Delete(Target(file));
                }
            }
            TryDeleteFolder();
            // With settings still there they are someone else's, and then so is the proxy.
            if (Has(ProxyFile) && !Has(ConfigFile) && IsKnownProxy())
            {
                SetAside(Target(ProxyFile));
            }
            CleanUp();
        }

        /// <summary>Windows does not delete a library in use, but lets it be moved within the drive.</summary>
        private void SetAside(string proxy)
        {
            try
            {
                File.Delete(proxy);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
            }
            if (!File.Exists(proxy))
            {
                return;
            }
            string temp = Path.GetTempPath();
            if (string.Equals(Path.GetPathRoot(Path.GetFullPath(temp)), Path.GetPathRoot(Path.GetFullPath(proxy)), StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    File.Move(proxy, Path.Combine(temp, $"FasterStartup-{Guid.NewGuid():N}.old"));
                    return;
                }
                catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
                {
                }
            }
            File.Move(proxy, Path.Combine(m_Game, Old));   // deleted at the next start, see CleanUp
        }

        /// <summary>Deletes the library SetAside could only rename, once it is no longer in use.</summary>
        public void CleanUp()
        {
            TryDelete(Path.Combine(m_Game, Old));
        }

        private void TryDeleteFolder()
        {
            try
            {
                string folder = Path.Combine(m_Game, FolderName);
                if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
                {
                    Directory.Delete(folder);
                }
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
            }
        }

        private static void TryDelete(string file)
        {
            try
            {
                File.Delete(file);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
            }
        }

        /// <summary>Shows the folder of Cities2.exe in File Explorer, with our winhttp.dll selected if it is there.</summary>
        public void OpenFolder()
        {
            string game = Path.GetFullPath(m_Game);
            string arguments = Has(ProxyFile) ? $"/select,\"{Path.Combine(game, ProxyFile)}\"" : $"\"{game}\"";
            Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = arguments, UseShellExecute = true })?.Dispose();
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandleW(string name);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
        private static extern IntPtr GetProcAddress(IntPtr module, string name);

        /// <summary>Wine and Proton (Linux, Steam Deck) use a winhttp.dll of their own, so ours would never be started.</summary>
        public static bool IsWine()
        {
            try
            {
                return GetProcAddress(GetModuleHandleW("ntdll.dll"), "wine_get_version") != IntPtr.Zero;
            }
            catch (Exception)
            {
                return true;   // not Windows
            }
        }
    }
}
