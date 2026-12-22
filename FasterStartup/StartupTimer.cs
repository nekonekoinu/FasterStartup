using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

using Colossal.IO.AssetDatabase;
using Colossal.PSI.Environment;

using Game;
using Game.SceneFlow;

using UnityEngine;

namespace FasterStartup
{
    /// <summary>Times the phases of the game's start and keeps one line per start in a CSV file.</summary>
    internal static class StartupTimer
    {
        internal struct Mark
        {
            public long Ticks;
            public ulong Reads;
        }

        private sealed class Part
        {
            public long Ticks;
            public long Calls;
            public ulong Reads;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IoCounters
        {
            public ulong ReadOperations, WriteOperations, OtherOperations, ReadBytes, WriteBytes, OtherBytes;
        }

        [DllImport("kernel32.dll")]
        private static extern bool GetProcessIoCounters(IntPtr process, out IoCounters counters);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        private static readonly Dictionary<string, Part> s_Parts = new Dictionary<string, Part>();
        private static readonly DateTime s_ProcessStart = Process.GetCurrentProcess().StartTime;

        private static DateTime s_ModsStart;
        private static DateTime s_ActivationStart;
        private static int s_ModsStartFrame;
        private static int s_ModsStartCollections;
        private static bool s_Written;

        public static bool Detailed;

        /// <summary>The mods of the playset are being loaded for the first time.</summary>
        public static bool Loading { get; private set; }

        public static string Summary { get; private set; } = "-";

        /// <summary>The game was faster than this mod (see TooLate).</summary>
        public static bool IsTooLate { get; private set; }

        /// <summary>
        /// When the connection to Paradox Mods is ready within the first seconds, the game registers the mods of the
        /// playset before it loads any code mod, local ones included. The slow part is over by then; all that is left
        /// to do is to say so. Nothing after that counts as the start any more.
        /// </summary>
        public static void TooLate()
        {
            s_Written = true;
            IsTooLate = !Mod.State.StartsWith("early");
            Mod.Log.Info($"The game registered the mods of the playset before it loaded this one: {(IsTooLate ? "this start could not be sped up" : "only the speed-up put in place before the mods helped")}");
            GameManager.instance.onGameLoadingComplete += OnFirstLoadingComplete;
        }

        private static void OnFirstLoadingComplete(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
        {
            GameManager.instance.onGameLoadingComplete -= OnFirstLoadingComplete;
            if (mode != GameMode.MainMenu)
            {
                return;   // straight into a city: the time would include loading it
            }
            try
            {
                double total = (DateTime.Now - s_ProcessStart).TotalSeconds;
                Summary = Text(total);
                Mod.Log.Info($"Main menu, all mods ready: {total:F1} s after the start of the game");
                Append(string.Format(CultureInfo.InvariantCulture, "{0:yyyy-MM-dd HH:mm:ss},{1},{2},{3},,,,,{4:F1},,,,",
                    s_ProcessStart, Game.Version.current.shortVersion, Mod.Version, IsTooLate ? "too late" : Mod.State + " (mods first)", total));
            }
            catch (Exception exception)
            {
                Mod.Log.Error(exception, "The time of this start was not recorded");
            }
        }

        private static string Text(double seconds)
        {
            return $"{(int)seconds / 60}:{(int)seconds % 60:00}";
        }

        private static string Folder => Path.Combine(EnvPath.kUserDataPath, "ModsData", nameof(FasterStartup));

        private static void Append(string row)
        {
            string file = Path.Combine(Folder, "startup_history.csv");
            Directory.CreateDirectory(Folder);
            string header = File.Exists(file) ? "" : "started,game,mod,speedup,mods,files,before_mods_s,mods_s,total_s,register_files_s,references_s,register_code_mods_s,init_code_mods_s" + Environment.NewLine;
            File.AppendAllText(file, header + row + Environment.NewLine);
        }

        public static Mark Begin()
        {
            return new Mark { Ticks = Stopwatch.GetTimestamp(), Reads = Reads() };
        }

        public static void End(string name, Mark mark)
        {
            long ticks = Stopwatch.GetTimestamp() - mark.Ticks;
            ulong reads = Reads() - mark.Reads;
            lock (s_Parts)
            {
                if (!s_Parts.TryGetValue(name, out Part part))
                {
                    s_Parts.Add(name, part = new Part());
                }
                part.Ticks += ticks;
                part.Reads += reads;
                part.Calls++;
            }
        }

        public static void ModsStarted()
        {
            if (s_Written && Summary == "-")
            {
                // The game had only got as far as adding the database: its files are registered now, in time after all.
                IsTooLate = s_Written = false;
                GameManager.instance.onGameLoadingComplete -= OnFirstLoadingComplete;
            }
            Loading = !s_Written;
            s_ModsStart = DateTime.Now;
            s_ActivationStart = default;
            s_ModsStartFrame = Time.frameCount;
            s_ModsStartCollections = GC.CollectionCount(0);
        }

        /// <summary>The files of every mod are registered; from here on the mods are switched on one by one.</summary>
        public static void ActivationStarted()
        {
            if (s_ModsStart != default && s_ActivationStart == default)
            {
                s_ActivationStart = DateTime.Now;
            }
        }

        public static void ModsFinished()
        {
            Loading = false;
        }

        /// <summary>Runs on the main thread, once every mod of the playset is active.</summary>
        public static void ModsReady(int mods, int files, string speedup)
        {
            if (s_Written)
            {
                return;
            }
            s_Written = true;

            DateTime now = DateTime.Now;
            double total = (now - s_ProcessStart).TotalSeconds;
            double loading = (now - s_ModsStart).TotalSeconds;
            double registering = s_ActivationStart == default ? loading : (s_ActivationStart - s_ModsStart).TotalSeconds;
            Summary = Text(total);
            var report = new StringBuilder();
            report.AppendLine($"All mods ready: {total:F1} s after the start of the game, {loading:F1} s of it for the mods of the playset ({mods} mods, {files} files, {Time.frameCount - s_ModsStartFrame} frames, {GC.CollectionCount(0) - s_ModsStartCollections} garbage collections); registering files took {registering:F1} s");
            lock (s_Parts)
            {
                foreach (KeyValuePair<string, Part> part in s_Parts.OrderByDescending(p => p.Value.Ticks))
                {
                    report.AppendLine($"  {part.Key}: {Seconds(part.Value):F2} s, {part.Value.Calls} calls, {part.Value.Reads} reads");
                }
            }
            Mod.Log.Info(report.ToString());

            Append(string.Format(CultureInfo.InvariantCulture, "{0:yyyy-MM-dd HH:mm:ss},{1},{2},{3},{4},{5},{6:F1},{7:F1},{8:F1},{9:F1},{10:F2},{11:F2},{12:F2}",
                s_ProcessStart, Game.Version.current.shortVersion, Mod.Version, speedup, mods, files,
                total - loading, loading, total, registering, Get("ResolveModAssets"), Get("RegisterMods"), Get("InitializeMods")));
            if (Detailed)
            {
                File.WriteAllText(Path.Combine(Folder, $"startup_{s_ProcessStart:yyyyMMdd_HHmmss}_{speedup}.txt"), report.ToString());
            }
        }

        /// <summary>For comparing a start with the speed-up to one without it.</summary>
        public static void RecordState(ParadoxModsDataSource source)
        {
            StateRecord.Write(Path.Combine(Folder, $"state_{s_ProcessStart:yyyyMMdd_HHmmss}.txt"), source);
        }

        private static double Get(string name)
        {
            lock (s_Parts)
            {
                return s_Parts.TryGetValue(name, out Part part) ? Seconds(part) : 0;
            }
        }

        private static double Seconds(Part part)
        {
            return (double)part.Ticks / Stopwatch.Frequency;
        }

        private static ulong Reads()
        {
            return Detailed && GetProcessIoCounters(GetCurrentProcess(), out IoCounters counters) ? counters.ReadOperations : 0;
        }
    }
}
