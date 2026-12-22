using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using Colossal.IO.AssetDatabase;

using Game.Modding;
using Game.Prefabs;

using HarmonyLib;

namespace FasterStartup
{
    /// <summary>Only measures; changes nothing the game does.</summary>
    internal static class TimingPatches
    {
        private static int s_MainThread;

        public static void Apply(Harmony harmony, bool detailed)
        {
            StartupTimer.Detailed = detailed;
            s_MainThread = Thread.CurrentThread.ManagedThreadId;

            foreach (Target target in Targets(detailed))
            {
                try
                {
                    Patch(harmony, target);
                }
                catch (Exception exception)
                {
                    Mod.Log.Warn($"Not timed: {target.Name} ({exception.Message})");
                }
            }
        }

        internal sealed class Target
        {
            public string Name;
            public Func<MethodInfo> Find;
            public string Prefix = nameof(TimePrefix);
            public string Postfix;
            public string Finalizer = nameof(TimeFinalizer);
        }

        /// <summary>The methods are looked up one by one when they are patched, so one that cannot be found costs only its own time.</summary>
        internal static List<Target> Targets(bool detailed)
        {
            Type mods = typeof(ParadoxModsDataSource);
            Type files = typeof(FileSystemDataSource);
            var targets = new List<Target>
            {
                new Target { Name = "Populate", Find = () => Only(mods, "Populate"), Prefix = nameof(PopulatePrefix), Postfix = nameof(PopulatePostfix), Finalizer = null },
                new Target { Name = "Activate", Find = () => Only(mods, "InvokeOnEntryIsInActivePlaysetChanged"), Prefix = nameof(ActivatePrefix), Finalizer = null },
                new Target { Name = "RegisterMods", Find = () => Only(typeof(ModManager), "RegisterMods") },
                new Target { Name = "InitializeMods", Find = () => Only(typeof(ModManager), "InitializeMods") },
                new Target { Name = "ResolveModAssets", Find = () => Only(typeof(ExecutableAsset), "ResolveModAssets") },
            };
            if (detailed)
            {
                targets.Add(new Target { Name = "GetModAssets", Find = () => Only(typeof(ExecutableAsset), "GetModAssets") });
                targets.Add(new Target { Name = "Resolve", Find = () => Only(typeof(ExecutableAsset.ExecutableResolver), "Resolve") });
                targets.Add(new Target { Name = "Exists", Find = () => Only(files, "Exists"), Finalizer = nameof(ExistsFinalizer) });
                targets.Add(new Target { Name = "PopulateFromDirectory", Find = () => Only(files, "PopulateFromDirectory") });
                targets.Add(new Target { Name = "PopulateFromPackage", Find = () => Only(files, "PopulateFromPackage") });
                targets.Add(new Target { Name = "Load", Find = () => Only(typeof(PrefabAsset), "Load", 1) });
                targets.Add(new Target { Name = "AddPrefab", Find = () => Only(typeof(PrefabSystem), "AddPrefab") });
                targets.Add(new Target { Name = "UpdateAvailable", Find = () => Only(typeof(PrefabSystem), "UpdateAvailable") });
                targets.Add(new Target { Name = "UpdateEntry", Find = () => Only(typeof(AssetDatabase<ParadoxMods>), "UpdateEntry"), Finalizer = nameof(UpdateEntryFinalizer) });
            }
            return targets;
        }

        /// <summary>The method of that name the type itself declares; generic ones do not count.</summary>
        private static MethodInfo Only(Type type, string name, int parameters = -1)
        {
            return type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                .Single(m => m.Name == name && !m.IsGenericMethodDefinition && (parameters < 0 || m.GetParameters().Length == parameters));
        }

        internal static void Patch(Harmony harmony, Target target)
        {
            // Timed from the outside: a prefix of LookupPatches may skip the original, not this one.
            HarmonyMethod first = Method(target.Prefix);
            first.priority = Priority.First;
            harmony.Patch(target.Find(), first, Method(target.Postfix), null, Method(target.Finalizer));
        }

        private static HarmonyMethod Method(string name)
        {
            return name == null ? null : new HarmonyMethod(AccessTools.Method(typeof(TimingPatches), name));
        }

        private static void TimePrefix(out StartupTimer.Mark __state)
        {
            __state = StartupTimer.Begin();
        }

        private static void TimeFinalizer(MethodBase __originalMethod, StartupTimer.Mark __state)
        {
            StartupTimer.End(__originalMethod.Name, __state);
        }

        private static void UpdateEntryFinalizer(Type type, StartupTimer.Mark __state)
        {
            StartupTimer.End(type.Name, __state);
        }

        // By data source and thread, to see which searches are left.
        private static void ExistsFinalizer(FileSystemDataSource __instance, StartupTimer.Mark __state)
        {
            string thread = Thread.CurrentThread.ManagedThreadId == s_MainThread ? "main thread" : "other threads";
            StartupTimer.End($"Exists ({__instance.GetType().Name}, {thread})", __state);
        }

        private static void PopulatePrefix()
        {
            try
            {
                StartupTimer.ModsStarted();
            }
            catch (Exception exception)
            {
                // The game may call this from another thread. Whatever happens here, its own work has to go on.
                Mod.Log.Warn(exception, "This start is not timed");
            }
        }

        private static void ActivatePrefix(bool isActive)
        {
            if (isActive)
            {
                StartupTimer.ActivationStarted();
            }
        }

        private static void PopulatePostfix(ParadoxModsDataSource __instance, Task __result)
        {
            TaskScheduler scheduler = SynchronizationContext.Current != null ? TaskScheduler.FromCurrentSynchronizationContext() : TaskScheduler.Default;
            __result.ContinueWith(task =>
            {
                StartupTimer.ModsFinished();
                try
                {
                    if (task.Status == TaskStatus.RanToCompletion)
                    {
                        StartupTimer.ModsReady(__instance.GetActiveMods().Count, __instance.count, LookupPatches.State + (WaitPatches.Applied ? "+waits" : ""));
                        if (StartupTimer.Detailed)
                        {
                            StartupTimer.RecordState(__instance);
                        }
                    }
                }
                catch (Exception exception)
                {
                    Mod.Log.Warn(exception, "The times of this start could not be saved");
                }
            }, scheduler);
        }
    }
}
