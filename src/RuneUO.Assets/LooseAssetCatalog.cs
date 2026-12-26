// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using RuneUO.Utility.Logging;

namespace RuneUO.Assets
{
    /// <summary>
    /// Index loose files without loading their contents at startup. Remember the bytes actually
    /// seen by the sprite cache so an explicit reload can invalidate only affected entries.
    /// </summary>
    internal sealed class LooseAssetCatalog
    {
        private Dictionary<int, string> _paths = new();
        private readonly Dictionary<int, byte[]> _observed = new();

        public int Count => _paths.Count;
        public IEnumerable<int> Ids => _paths.Keys;
        public bool Contains(int id) => _paths.ContainsKey(id);

        public HashSet<int> Scan(string basePath, string folder, string extension, int limit)
        {
            var next = new Dictionary<int, string>();
            LooseFiles.Gather(basePath, folder, extension, limit, next);
            var changed = new HashSet<int>();

            foreach (var (id, path) in next)
            {
                if (!_paths.ContainsKey(id))
                {
                    changed.Add(id);
                }
                else if (_observed.TryGetValue(id, out byte[] previous)
                         && !SameFingerprint(previous, Fingerprint(path)))
                {
                    changed.Add(id);
                }
            }

            foreach (int id in _paths.Keys)
            {
                if (!next.ContainsKey(id))
                    changed.Add(id);
            }

            foreach (int id in changed)
                _observed.Remove(id);

            _paths = next;
            return changed;
        }

        public bool TryRead(int id, bool observe, out string path, out byte[] bytes)
        {
            bytes = null;
            if (!_paths.TryGetValue(id, out path))
                return false;

            bytes = LooseFiles.Read(path);
            if (observe)
                _observed[id] = bytes == null ? null : SHA256.HashData(bytes);

            return true;
        }

        private static bool SameFingerprint(byte[] first, byte[] second) =>
            first == null ? second == null : second != null && first.AsSpan().SequenceEqual(second);

        private static byte[] Fingerprint(string path)
        {
            try
            {
                using var stream = File.OpenRead(path);
                return SHA256.HashData(stream);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Log.Warn($"could not read {path}: {e.Message}");
                return null;
            }
        }
    }
}
