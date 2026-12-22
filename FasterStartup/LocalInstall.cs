using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;

namespace FasterStartup
{
    /// <summary>
    /// Puts the speed-up into the game's local Mods folder and takes it out again. Shared by the installer (the mod on
    /// Paradox Mods) and the speed-up itself (its own Remove button). Only ever called from a button the player pressed.
    /// The game loads libraries from memory, so the files can be replaced or deleted while it runs; it takes effect at
    /// the next start.
    /// </summary>
    internal sealed class LocalInstall
    {
        public const string FolderName = "FasterStartup";
        public const string MainFile = "FasterStartup.dll";

        // The main file last: without it the game finds no mod in the folder, so a half-done copy does nothing.
        private static readonly string[] s_Files = { "0Harmony.dll", MainFile };

        private const string Pending = ".new";

        private readonly string m_Target;

        /// <param name="modsFolder">The game's folder of local mods.</param>
        public LocalInstall(string modsFolder)
        {
            m_Target = Path.Combine(modsFolder, FolderName);
        }

        /// <summary>Version of the installed copy, null if there is none.</summary>
        public Version InstalledVersion => VersionOf(Path.Combine(m_Target, MainFile));

        /// <summary>Changes whenever the installed copy does; cheap enough to ask every frame.</summary>
        public DateTime Stamp => File.GetLastWriteTimeUtc(Path.Combine(m_Target, MainFile));

        public bool Exists => File.Exists(Path.Combine(m_Target, MainFile));

        /// <summary>Shows the folder in File Explorer; the closest one above it while nothing is installed.</summary>
        public void OpenFolder()
        {
            string folder = Path.GetFullPath(m_Target);
            while (!Directory.Exists(folder))
            {
                folder = Path.GetDirectoryName(folder) ?? throw new DirectoryNotFoundException(m_Target);
            }
            Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = $"\"{folder}\"", UseShellExecute = true })?.Dispose();
        }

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

        public void Install(string source)
        {
            foreach (string file in s_Files)
            {
                if (!File.Exists(Path.Combine(source, file)))
                {
                    throw new FileNotFoundException($"{file} is missing from the mod's own folder");
                }
            }
            Directory.CreateDirectory(m_Target);
            try
            {
                foreach (string file in s_Files)
                {
                    byte[] content = File.ReadAllBytes(Path.Combine(source, file));
                    string pending = Path.Combine(m_Target, file + Pending);
                    File.WriteAllBytes(pending, content);
                    if (!File.ReadAllBytes(pending).SequenceEqual(content))
                    {
                        throw new IOException($"{file} was not written correctly");
                    }
                }
                foreach (string file in s_Files)
                {
                    string target = Path.Combine(m_Target, file);
                    string pending = Path.Combine(m_Target, file + Pending);
                    if (File.Exists(target))
                    {
                        File.Replace(pending, target, null);   // in one step: never a missing or half-written file
                    }
                    else
                    {
                        File.Move(pending, target);
                    }
                }
            }
            finally
            {
                foreach (string file in s_Files)
                {
                    File.Delete(Path.Combine(m_Target, file + Pending));
                }
            }
        }

        /// <summary>Deletes the files Install writes, and the folder if nothing else is in it. Returns what was left alone.</summary>
        public IReadOnlyList<string> Remove()
        {
            if (!Directory.Exists(m_Target))
            {
                return Array.Empty<string>();
            }
            foreach (string file in Enumerable.Reverse(s_Files))
            {
                File.Delete(Path.Combine(m_Target, file));
            }
            string[] left = Directory.GetFileSystemEntries(m_Target).Select(Path.GetFileName).ToArray();
            if (left.Length == 0)
            {
                Directory.Delete(m_Target);
            }
            return left;
        }
    }
}
