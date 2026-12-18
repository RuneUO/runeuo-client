// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.IO;
using RuneUO.Utility;
using System;
using System.IO;

namespace RuneUO.Assets
{
    public sealed class TexmapsLoader : UOFileLoader
    {
        private UOFile _file;

        public TexmapsLoader(UOFileManager fileManager) : base(fileManager) { }

        public UOFile File => _file;

        public override void Load()
        {
            if (FileManager.TryOpenPack(RpkFormat.TEXMAPS, out var pack))
            {
                _file = pack;
            }
            else
            {
                string path = FileManager.GetUOFilePath("texmaps.mul");
                string pathidx = FileManager.GetUOFilePath("texidx.mul");

                FileSystemHelper.EnsureFileExists(path);
                FileSystemHelper.EnsureFileExists(pathidx);

                _file = new UOFileMul(path, pathidx);
                _file.FillEntries();
            }

            string pathdef = FileManager.GetUOFilePath("TexTerr.def");

            if (System.IO.File.Exists(pathdef))
            {
                using (DefReader defReader = new DefReader(pathdef))
                {
                    while (defReader.Next())
                    {
                        int index = defReader.ReadInt();

                        if (index < 0 || index >= _file.Entries.Length)
                        {
                            continue;
                        }

                        int[] group = defReader.ReadGroup();

                        if (group == null)
                        {
                            continue;
                        }

                        for (int i = 0; i < group.Length; i++)
                        {
                            int checkindex = group[i];

                            if (checkindex < 0 || checkindex >= _file.Entries.Length)
                            {
                                continue;
                            }

                            _file.Entries[index] = _file.Entries[checkindex];
                        }
                    }
                }
            }
        }

        public TexmapInfo GetTexmap(uint idx)
        {
            ref UOFileIndex entry = ref _file.GetValidRefEntry((int)idx);

            if (entry.Length <= 0)
            {
                return default;
            }

            var size = entry.Length == 0x2000 ? 64 : 128;
            var data = new uint[size * size];

            if (entry.CompressionFlag.IsPacked())
            {
                var raw = new byte[entry.Length];

                if (raw.Length < data.Length * 2 || !_file.ReadEntry(in entry, raw))
                {
                    return default;
                }

                for (int i = 0, at = 0; i < data.Length; ++i, at += 2)
                {
                    data[i] = HuesHelper.Color16To32((ushort)(raw[at] | (raw[at + 1] << 8))) | 0xFF_00_00_00;
                }

                return new TexmapInfo()
                {
                    Pixels = data,
                    Width = size,
                    Height = size
                };
            }

            _file.Seek(entry.Offset, SeekOrigin.Begin);

            for (int i = 0; i < size; ++i)
            {
                int pos = i * size;

                for (int j = 0; j < size; ++j)
                {
                    data[pos + j] = HuesHelper.Color16To32(_file.ReadUInt16()) | 0xFF_00_00_00;
                }
            }

            return new TexmapInfo()
            {
                Pixels = data,
                Width = size,
                Height = size
            };
        }
    }

    public ref struct TexmapInfo
    {
        public Span<uint> Pixels;
        public int Width;
        public int Height;
    }
}
