using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

using Colossal;
using Colossal.IO.AssetDatabase;

using Game.Modding;

using HarmonyLib;

namespace FasterStartup
{
    using Entries = ConcurrentDictionary<Hash128, FileSystemDataSource.EntryInfo>;

    /// <summary>
    /// 1. FileSystemDataSource.Exists, while ExecutableAsset.ResolveModAssets runs: that asks it once per reference of
    ///    every mod library, and each call compares the paths of all files (4 min 20 s with 973 mods and 220,000 files).
    ///    The same while ModManager.InitializeMods loads the libraries: ExecutableAsset looks for the Burst part of each.
    /// 2. FileSystemDataSource.PopulateFromPackage: the game reads the table of contents of each .cok package a byte or
    ///    two at a time, each a call to Windows (33 million of them); a buffer in between is all it needs.
    /// 3. ParadoxModsDataSource, after the files of a mod are registered: it picks them out of all files registered so
    ///    far with a culture-sensitive StartsWith.
    /// </summary>
    internal static class LookupPatches
    {
        // Fingerprint.Of(FileSystemDataSource.Exists) of the game versions the index was checked against (1.7.0f1).
        private static readonly HashSet<string> s_KnownExists = new HashSet<string> { "c4eb8e91a35da90a" };

        // While libraries are loaded, that many lookups in a row are left to the game before an index is worth building:
        // after the start mods are initialized one at a time, and building costs more than a few scans.
        private const int ScansBeforeIndex = 3;

        private sealed class Cache
        {
            private readonly FileSystemDataSource m_Source;

            public readonly Entries Entries;
            public int Count;
            public int Scans;
            public PathIndex<Hash128> Index;

            // The source reports every entry it deletes, and every one it adds or replaces outside of a population;
            // a population shows in the number of entries. May be set by another thread (file watcher).
            private volatile bool m_Changed;

            public Cache(FileSystemDataSource source)
            {
                m_Source = source;
                Entries = (Entries)s_EntriesField.GetValue(source);
                source.onModified += OnModified;
            }

            private void OnModified(Type type, Identifier id, DataSourceModification modification)
            {
                m_Changed = true;
            }

            public bool IsCurrent => Index != null && !m_Changed && Count == Entries.Count;

            public void Build()
            {
                // In this order: a change during the scan makes the index out of date, not wrong.
                m_Changed = false;
                Count = Entries.Count;
                Index = BuildIndex(Entries);
            }

            public void Release()
            {
                m_Source.onModified -= OnModified;
            }
        }

        // Everything below belongs to the thread that resolves or loads the libraries; others get the game's own code.
        [ThreadStatic]
        private static Dictionary<FileSystemDataSource, Cache> s_Caches;

        private static FieldInfo s_EntriesField;
        private static IPathEscapePolicy s_EscapePolicy;

        /// <summary>Lookups are answered from the index: in ResolveModAssets, or in LoadAssemblyImpl within InitializeMods.</summary>
        [ThreadStatic]
        private static bool s_Active;

        [ThreadStatic]
        private static bool s_Initializing;

        // Something went wrong once: the game's own code for the rest of the session.
        private static volatile bool s_Failed;

        private static bool s_ExistsPatched;

        private static long s_Start;
        private static int s_Queries;
        private static int s_Found;
        private static int s_ReplacedCalls;

        private static int s_Applied;

        /// <summary>What is really in place, for the records: "on", "partly" or "off".</summary>
        public static string State => s_Applied == 4 ? Shared.On : s_Applied == 0 ? Shared.Off : Shared.Partly;

        public static void Apply(Harmony harmony)
        {
            Try("library lookup", () => PatchExists(harmony));
            Try("library loading", () => PatchLoading(harmony));
            Try("file registration", () => PatchRegistration(harmony));
            Try("package reading", () => PatchPackages(harmony));
        }

        private static void Try(string what, Action patch)
        {
            try
            {
                patch();
                s_Applied++;
                Mod.Log.Info($"Speed-up of the {what}: on");
            }
            catch (Exception exception)
            {
                Mod.Log.Warn($"Speed-up of the {what}: off, the game's own code is used ({exception.Message})");
            }
        }

        internal static void PatchExists(Harmony harmony)
        {
            Type source = typeof(FileSystemDataSource);
            string fingerprint = Fingerprint.Of(source.Assembly.Location, source.FullName, nameof(FileSystemDataSource.Exists));
            if (!s_KnownExists.Contains(fingerprint))
            {
                throw new NotSupportedException($"unknown version of FileSystemDataSource.Exists: {fingerprint}");
            }
            s_EntriesField = AccessTools.Field(source, "m_GuidToPhysicalData");
            s_EscapePolicy = AccessTools.Field(source, "kPathEscapePolicy")?.GetValue(null) as IPathEscapePolicy;
            MethodInfo exists = AccessTools.Method(source, nameof(FileSystemDataSource.Exists), new[] { typeof(AssetDataPath), typeof(Type), typeof(Hash128).MakeByRefType() });
            MethodInfo resolve = AccessTools.Method(typeof(ExecutableAsset), nameof(ExecutableAsset.ResolveModAssets));
            if (s_EntriesField?.FieldType != typeof(Entries) || s_EscapePolicy == null || exists == null || resolve == null)
            {
                throw new MissingMemberException("a member of the asset database was not found");
            }
            // Outer first: without it the prefix of Exists does nothing.
            harmony.Patch(resolve, prefix: Method(nameof(ResolvePrefix)), finalizer: Method(nameof(ResolveFinalizer)));
            harmony.Patch(exists, prefix: Method(nameof(ExistsPrefix)));
            s_ExistsPatched = true;
        }

        internal static void PatchLoading(Harmony harmony)
        {
            if (!s_ExistsPatched)
            {
                throw new NotSupportedException("needs the library lookup");
            }
            MethodInfo initialize = AccessTools.Method(typeof(ModManager), "InitializeMods");
            MethodInfo load = AccessTools.Method(typeof(ExecutableAsset), "LoadAssemblyImpl");
            if (initialize == null || load == null)
            {
                throw new MissingMethodException("the loading of the libraries was not found");
            }
            // Inner first: it does nothing outside of InitializeMods.
            harmony.Patch(load, prefix: Method(nameof(LoadPrefix)), finalizer: Method(nameof(LoadFinalizer)));
            harmony.Patch(initialize, prefix: Method(nameof(InitializePrefix)), finalizer: Method(nameof(InitializeFinalizer)));
        }

        private static void ResolvePrefix()
        {
            Reset();
            s_Start = Stopwatch.GetTimestamp();
            s_Active = !s_Failed;
        }

        private static void ResolveFinalizer()
        {
            s_Active = false;
            Mod.Log.Info($"References of the code mods resolved: {s_Queries} lookups, {s_Found} found, {(double)(Stopwatch.GetTimestamp() - s_Start) / Stopwatch.Frequency:F2} s");
            Reset();
        }

        private static void InitializePrefix()
        {
            Reset();
            s_Initializing = !s_Failed;
        }

        private static void InitializeFinalizer()
        {
            s_Active = s_Initializing = false;
            if (s_Queries > 0)
            {
                Mod.Log.Info($"Libraries of the code mods loaded: {s_Queries} lookups, {s_Found} found");
            }
            Reset();
        }

        // A library loads the ones it refers to first, so these are nested.
        private static void LoadPrefix(out bool __state)
        {
            __state = s_Active;
            s_Active = s_Initializing && !s_Failed;
        }

        private static void LoadFinalizer(bool __state)
        {
            s_Active = __state;
        }

        private static void Reset()
        {
            s_Queries = s_Found = 0;
            if (s_Caches != null)
            {
                foreach (Cache cache in s_Caches.Values)
                {
                    cache.Release();
                }
                s_Caches = null;
            }
        }

        private static bool ExistsPrefix(FileSystemDataSource __instance, AssetDataPath path, Type type, ref Hash128 guid, ref bool __result)
        {
            if (!s_Active || s_Failed)
            {
                return true;
            }
            try
            {
                if (s_Caches == null)
                {
                    s_Caches = new Dictionary<FileSystemDataSource, Cache>();
                }
                if (!s_Caches.TryGetValue(__instance, out Cache cache))
                {
                    s_Caches.Add(__instance, cache = new Cache(__instance));
                }
                if (!cache.IsCurrent)
                {
                    cache.Index = null;
                    if (s_Initializing && cache.Scans++ < ScansBeforeIndex)
                    {
                        return true;
                    }
                    cache.Scans = 0;
                    cache.Build();
                }

                // The same names as in the original.
                bool isPackage = type == typeof(PackageAsset);
                string nameInPackage = null;
                string file = path.ToPath(s_EscapePolicy);
                string package = file;
                if (__instance.assetFactory.GetAssetExtensions(type, out IReadOnlyList<string> extensions))
                {
                    if (isPackage)
                    {
                        package += extensions[0];
                    }
                    else
                    {
                        package += ".cok";
                        nameInPackage = path.ToFilename(s_EscapePolicy) + extensions[0];
                    }
                    file += extensions[0];
                }

                bool found = cache.Index.TryFind(file, package, nameInPackage, isPackage, out Hash128 key);
                if (found && !IsStillThere(cache.Entries, key, file, package))
                {
                    cache.Index = null;
                    return true;
                }
                s_Queries++;
                s_Found += found ? 1 : 0;
                guid = found ? key : default;
                __result = found;
                return false;
            }
            catch (Exception exception)
            {
                s_Failed = true;
                Mod.Log.Warn(exception, "Library lookup failed; the game's own code is used");
                return true;
            }
        }

        private static bool IsStillThere(Entries entries, Hash128 key, string file, string package)
        {
            if (!entries.TryGetValue(key, out FileSystemDataSource.EntryInfo entry))
            {
                return false;
            }
            string path = entry.relativePath;
            return path.Equals(package, StringComparison.OrdinalIgnoreCase) || path.Equals(file, StringComparison.OrdinalIgnoreCase);
        }

        private static PathIndex<Hash128> BuildIndex(Entries entries)
        {
            var index = new PathIndex<Hash128>();
            foreach (KeyValuePair<Hash128, FileSystemDataSource.EntryInfo> entry in entries)
            {
                index.Add(entry.Key, entry.Value.relativePath, entry.Value.fileNameWithExtension, entry.Value.isPackaged);
            }
            return index;
        }

        internal static void PatchRegistration(Harmony harmony)
        {
            foreach (string name in new[] { "OnActivePlaysetChanged", "OnModStatusChanged" })
            {
                MethodInfo method = AccessTools.Method(typeof(ParadoxModsDataSource), name);
                Type stateMachine = method?.GetCustomAttribute<AsyncStateMachineAttribute>()?.StateMachineType;
                MethodInfo moveNext = stateMachine == null ? null : AccessTools.Method(stateMachine, "MoveNext");
                if (moveNext == null)
                {
                    throw new MissingMethodException($"{name} was not found");
                }
                s_ReplacedCalls = 0;
                harmony.Patch(moveNext, transpiler: Method(nameof(StartsWithTranspiler)));
                if (s_ReplacedCalls != 1)
                {
                    harmony.Unpatch(moveNext, HarmonyPatchType.Transpiler, harmony.Id);
                    throw new NotSupportedException($"{name} has {s_ReplacedCalls} path comparisons instead of 1");
                }
            }
        }

        private static IEnumerable<CodeInstruction> StartsWithTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo original = AccessTools.Method(typeof(string), nameof(string.StartsWith), new[] { typeof(string) });
            MethodInfo replacement = AccessTools.Method(typeof(PathPrefix), nameof(PathPrefix.StartsWith));
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(original))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = replacement;
                    s_ReplacedCalls++;
                }
                yield return instruction;
            }
        }

        internal static void PatchPackages(Harmony harmony)
        {
            MethodInfo populate = AccessTools.Method(typeof(FileSystemDataSource), "PopulateFromPackage");
            s_ReplacedCalls = 0;
            harmony.Patch(populate, transpiler: Method(nameof(PackageTranspiler)));
            if (s_ReplacedCalls != 1)
            {
                harmony.Unpatch(populate, HarmonyPatchType.Transpiler, harmony.Id);
                throw new NotSupportedException($"PopulateFromPackage opens {s_ReplacedCalls} files instead of 1");
            }
        }

        private static IEnumerable<CodeInstruction> PackageTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo open = AccessTools.Method(typeof(FileSystemDataSource), "GetReadStream", new[] { typeof(FileSystemDataSource.EntryInfo) });
            MethodInfo buffer = AccessTools.Method(typeof(LookupPatches), nameof(Buffered));
            foreach (CodeInstruction instruction in instructions)
            {
                yield return instruction;
                if (open != null && instruction.Calls(open))
                {
                    s_ReplacedCalls++;
                    yield return new CodeInstruction(OpCodes.Call, buffer);
                }
            }
        }

        // Closing the buffer closes the file, as the ZipFile that owns the stream did.
        private static Stream Buffered(Stream stream)
        {
            return new BufferedStream(stream, 4096);
        }

        private static HarmonyMethod Method(string name)
        {
            return new HarmonyMethod(AccessTools.Method(typeof(LookupPatches), name));
        }
    }
}
