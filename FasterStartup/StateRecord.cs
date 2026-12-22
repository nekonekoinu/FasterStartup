using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

using Colossal;
using Colossal.IO.AssetDatabase;

using Game.Modding;
using Game.Prefabs;
using Game.SceneFlow;

using HarmonyLib;

using Unity.Entities;

using Hash128 = Colossal.Hash128;

namespace FasterStartup
{
    /// <summary>
    /// What the game ended up with after its start: the files of each mod, how each code mod loaded, every prefab. Two
    /// starts with the same mods, one with the speed-up and one without, must give the same text. Only reads.
    /// </summary>
    internal static class StateRecord
    {
        public static void Write(string file, ParadoxModsDataSource source)
        {
            var text = new StringBuilder();
            Files(text, (IEnumerable<KeyValuePair<Hash128, FileSystemDataSource.EntryInfo>>)AccessTools.Field(typeof(FileSystemDataSource), "m_GuidToPhysicalData").GetValue(source));

            text.AppendLine("== code mods");
            foreach (string line in GameManager.instance.modManager
                .Select(m => $"{m.name} | {m.state} | {m.asset.path} | {string.Join(", ", m.asset.references.Where(r => r.Value == null).Select(r => r.Key).OrderBy(r => r, StringComparer.Ordinal))}")
                .OrderBy(l => l, StringComparer.Ordinal))
            {
                text.AppendLine(line);
            }

            text.AppendLine("== prefabs, in the order they were added");
            var system = World.DefaultGameObjectInjectionWorld.GetExistingSystemManaged<PrefabSystem>();
            foreach (PrefabBase prefab in (IEnumerable)AccessTools.Field(typeof(PrefabSystem), "m_Prefabs").GetValue(system))
            {
                text.AppendLine(prefab == null ? "(removed)" : prefab.GetPrefabID().ToString());
            }
            File.WriteAllText(file, text.ToString());
        }

        /// <summary>One line per mod folder: number of files and a checksum over their ids, places and sizes.</summary>
        internal static void Files(StringBuilder text, IEnumerable<KeyValuePair<Hash128, FileSystemDataSource.EntryInfo>> entries)
        {
            var folders = new SortedDictionary<string, (int count, ulong sum)>(StringComparer.Ordinal);
            using (MD5 md5 = MD5.Create())
            {
                foreach (KeyValuePair<Hash128, FileSystemDataSource.EntryInfo> entry in entries)
                {
                    FileSystemDataSource.EntryInfo info = entry.Value;
                    string path = info.path;
                    int start = path.IndexOf("/pdx_mods/", StringComparison.Ordinal);
                    start = start < 0 ? 0 : start + "/pdx_mods/".Length;
                    int end = path.IndexOf('/', start);
                    string folder = end < 0 ? path : path.Substring(start, end - start);
                    string line = $"{entry.Key}|{path}|{info.fileNameWithExtension}|{info.offset}|{(info.isPackaged ? info.size : 0)}|{info.type}|{info.package}";
                    ulong hash = BitConverter.ToUInt64(md5.ComputeHash(Encoding.UTF8.GetBytes(line)), 0);
                    folders.TryGetValue(folder, out (int count, ulong sum) old);
                    folders[folder] = (old.count + 1, unchecked(old.sum + hash));
                }
            }
            text.AppendLine($"== files of {folders.Count} mods");
            foreach (KeyValuePair<string, (int count, ulong sum)> folder in folders)
            {
                text.AppendLine($"{folder.Key} {folder.Value.count} {folder.Value.sum:x16}");
            }
        }
    }
}
