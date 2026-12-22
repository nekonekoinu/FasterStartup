using System;
using System.Collections.Generic;

namespace FasterStartup
{
    /// <summary>
    /// Answers the question FileSystemDataSource.Exists asks ("which entry has this relative path?") from a
    /// dictionary instead of a scan over every entry. The answer is the entry the scan would have met first,
    /// so entries must be added in the order the scan visits them.
    /// </summary>
    internal sealed class PathIndex<TKey>
    {
        private struct Item
        {
            public int Order;
            public TKey Key;
            public string FileName;
            public bool Packaged;
        }

        private readonly Dictionary<string, List<Item>> m_ByPath = new Dictionary<string, List<Item>>(StringComparer.OrdinalIgnoreCase);

        private int m_Count;

        public void Add(TKey key, string relativePath, string fileName, bool packaged)
        {
            if (!m_ByPath.TryGetValue(relativePath, out List<Item> items))
            {
                items = new List<Item>(1);
                m_ByPath.Add(relativePath, items);
            }
            items.Add(new Item { Order = m_Count++, Key = key, FileName = fileName, Packaged = packaged });
        }

        /// <param name="path">Relative path of the file itself.</param>
        /// <param name="packagePath">Relative path of the package that may hold it (the same as path when a package is looked for).</param>
        /// <param name="nameInPackage">Its name inside that package.</param>
        /// <param name="isPackage">A package is looked for.</param>
        public bool TryFind(string path, string packagePath, string nameInPackage, bool isPackage, out TKey key)
        {
            int best = int.MaxValue;
            key = default;

            if (m_ByPath.TryGetValue(packagePath, out List<Item> items))
            {
                foreach (Item item in items)
                {
                    if ((isPackage && !item.Packaged) || item.FileName.Equals(nameInPackage, StringComparison.OrdinalIgnoreCase))
                    {
                        best = item.Order;
                        key = item.Key;
                        break;
                    }
                }
            }

            // In the scan an entry whose path is the package path is never compared with the plain path.
            if (!packagePath.Equals(path, StringComparison.OrdinalIgnoreCase) &&
                m_ByPath.TryGetValue(path, out items) && items[0].Order < best)
            {
                best = items[0].Order;
                key = items[0].Key;
            }
            return best != int.MaxValue;
        }
    }

    internal static class PathPrefix
    {
        /// <summary>
        /// Same answer as path.StartsWith(prefix) for file paths, without the culture rules. Compares from the end of
        /// the prefix: mod folders share a long beginning and differ in the last few characters.
        /// </summary>
        public static bool StartsWith(string path, string prefix)
        {
            int length = prefix.Length;
            if (path.Length < length)
            {
                return false;
            }
            for (int i = length - 1; i >= 0; i--)
            {
                if (path[i] != prefix[i])
                {
                    return false;
                }
            }
            return true;
        }
    }
}
