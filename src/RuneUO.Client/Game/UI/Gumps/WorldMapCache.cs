// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.IO;

namespace RuneUO.Game.UI.Gumps
{
    internal static class WorldMapCache
    {
        public static bool TryWrite(string path, Func<bool> isCurrent, Action<Stream> encode)
        {
            if (!isCurrent())
                return false;

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tempPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = File.Open(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    encode(stream);
                if (!isCurrent())
                    return false;
                File.Move(tempPath, path, true);
                return true;
            }
            finally
            {
                File.Delete(tempPath);
            }
        }
    }
}
