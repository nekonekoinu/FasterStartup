using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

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

        /// <summary>Set by the first use of this class, before the mods.</summary>
        private static readonly int s_MainThread = Thread.CurrentThread.ManagedThreadId;

        private static DateTime s_ModsStart;
        private static DateTime s_ActivationStart;
        private static int s_ModsStartFrame;
        private static int s_ModsStartCollections;
        private static bool s_Written;
        private static Action<double> s_AtMenu;

        public static bool Detailed;

        /// <summary>The mods of the playset are being loaded for the first time.</summary>
        public static bool Loading { get; private set; }

        public static string Summary { get; private set; } = "-";

        /// <summary>
        /// When the connection to Paradox Mods is ready within the first seconds, the game registers the mods of the
        /// playset before it loads any code mod, and switches them on on its way to the main menu. Then the menu is
        /// where the start ends. Otherwise the mods come later, and the start ends when the last one is ready.
        /// </summary>
        public static void FirstLoadingComplete(GameMode mode)
        {
            Action<double> atMenu = s_AtMenu;
            s_AtMenu = null;
            if (atMenu == null || mode != GameMode.MainMenu)
            {
                return;   // straight into a city: the time would include loading it
            }
            try
            {
                atMenu((DateTime.Now - s_ProcessStart).TotalSeconds);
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

        private static string Folder => Shared.DataFolder(EnvPath.kUserDataPath);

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
            Loading = !s_Written;
            s_ModsStart = DateTime.Now;
            s_ActivationStart = default;
            s_ModsStartFrame = Frame();
            s_ModsStartCollections = GC.CollectionCount(0);
        }

        /// <summary>-1 on another thread, where the game registers the mods if it does so before anything else.</summary>
        private static int Frame()
        {
            return Thread.CurrentThread.ManagedThreadId == s_MainThread ? Time.frameCount : -1;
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

        /// <summary>The game is done with the mods of the playset.</summary>
        public static void ModsReady(ParadoxModsDataSource source, string speedup)
        {
            if (s_Written)
            {
                return;
            }
            s_Written = true;

            DateTime now = DateTime.Now;
            double before = (s_ModsStart - s_ProcessStart).TotalSeconds;
            double registering = ((s_ActivationStart == default ? now : s_ActivationStart) - s_ModsStart).TotalSeconds;
            string frames = s_ModsStartFrame < 0 ? "" : $", {Frame() - s_ModsStartFrame} frames";
            if (Calls("InitializeMods") > 0)
            {
                Write(source, speedup, before, registering, (now - s_ProcessStart).TotalSeconds, frames);
                return;
            }
            Mod.Log.Info($"The game registered the mods of the playset before it loaded any: {registering:F1} s, {before:F1} s after the start of the game");
            s_AtMenu = total => Write(source, speedup + " (mods first)", before, registering, total, "");
        }

        private static void Write(ParadoxModsDataSource source, string speedup, double before, double registering, double total, string frames)
        {
            int mods = source.GetActiveMods().Count;
            int files = source.count;
            Summary = Text(total);
            var report = new StringBuilder();
            report.AppendLine($"All mods ready: {total:F1} s after the start of the game, {total - before:F1} s of it since it began with the mods of the playset ({mods} mods, {files} files{frames}, {GC.CollectionCount(0) - s_ModsStartCollections} garbage collections); registering files took {registering:F1} s");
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
                before, total - before, total, registering, Get("ResolveModAssets"), Get("RegisterMods"), Get("InitializeMods")));
            if (Detailed)
            {
                File.WriteAllText(Path.Combine(Folder, $"startup_{s_ProcessStart:yyyyMMdd_HHmmss}_{speedup}.txt"), report.ToString());
                try
                {
                    StateRecord.Write(Path.Combine(Folder, $"state_{s_ProcessStart:yyyyMMdd_HHmmss}.txt"), source);
                }
                catch (Exception exception)
                {
                    Mod.Log.Warn(exception, "What was loaded could not be recorded");
                }
            }
        }

        private static long Calls(string name)
        {
            lock (s_Parts)
            {
                return s_Parts.TryGetValue(name, out Part part) ? part.Calls : 0;
            }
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
