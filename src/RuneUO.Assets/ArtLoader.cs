// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.IO;
using RuneUO.Utility;
using RuneUO.Utility.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace RuneUO.Assets
{
    public sealed class ArtLoader : UOFileLoader
    {
        private UOFile _file;
        public const int MAX_LAND_DATA_INDEX_COUNT = 0x4000;
        public const int MAX_STATIC_DATA_INDEX_COUNT = 0x14000;

        /// <summary>
        /// Art of the shard's own, as loose files, by the number the server asks for.
        ///
        /// Two dictionaries because they are two formats sharing one archive, and nothing but the
        /// colour is common to them: a static is run-length with its size in front, a land tile is
        /// 1,012 raw pixels of a diamond and nothing else at all.
        ///
        /// The archive uses 39,516 of the 81,920 static numbers and its highest is 62,763, so
        /// there is room for close to twenty thousand of ours above it. Land is the other way
        /// round: all 16,384 numbers exist and its highest is the last of them, so a land file
        /// here can only ever replace ground the client already draws, never add new ground.
        /// </summary>
        private readonly LooseAssetCatalog _ourStatics = new();

        private readonly LooseAssetCatalog _ourLand = new();

        public ArtLoader(UOFileManager fileManager) : base(fileManager)
        {
        }


        public UOFile File => _file;
        public IEnumerable<int> OurStaticIds => _ourStatics.Ids;
        public IEnumerable<int> OurLandIds => _ourLand.Ids;

        /// <summary>True if the static has art, either of the shard's own or in the archive.</summary>
        public bool HasStatic(ushort graphic) =>
            _ourStatics.Contains(graphic) || _file?.GetValidRefEntry(MAX_LAND_DATA_INDEX_COUNT + graphic).Length > 0;

        public override void Load()
        {
            string filePath = FileManager.GetUOFilePath("artLegacyMUL.uop");

            if (FileManager.TryOpenPack(RpkFormat.ART, out var pack))
            {
                _file = pack;
            }
            else if (FileManager.IsUOPInstallation && System.IO.File.Exists(filePath))
            {
                _file = new UOFileUop(filePath, "build/artlegacymul/{0:D8}.tga");
            }
            else
            {
                filePath = FileManager.GetUOFilePath("art.mul");
                string idxPath = FileManager.GetUOFilePath("artidx.mul");

                if (System.IO.File.Exists(filePath) && System.IO.File.Exists(idxPath))
                {
                    _file = new UOFileMul(filePath, idxPath);
                }
            }

            if (_file is not UOFileRpk)
            {
                _file.FillEntries();
            }

            LoadOurs();
        }

        /// <summary>
        /// Find the shard's own art once, at load, rather than asking the disk every time
        /// something is drawn.
        ///
        /// A File.Exists per tile would be a disk hit for every square of ground on the screen,
        /// which is several hundred of them, sixty times a second.
        /// </summary>
        public void LoadOurs() => ReloadOurs();

        public HashSet<int> ReloadOurs()
        {
            var staticChanges = _ourStatics.Scan(FileManager.BasePath, "Art/Statics", ".art",
                MAX_STATIC_DATA_INDEX_COUNT - MAX_LAND_DATA_INDEX_COUNT);
            var changes = _ourLand.Scan(FileManager.BasePath, "Art/Land", ".art", MAX_LAND_DATA_INDEX_COUNT);

            foreach (int id in staticChanges)
                changes.Add(id + MAX_LAND_DATA_INDEX_COUNT);

            if (_ourStatics.Count > 0 || _ourLand.Count > 0)
                Log.Trace($"{_ourStatics.Count} static(s) and {_ourLand.Count} land tile(s) of our own");

            return changes;
        }

        /// <summary>
        /// One static of ours off the disk: the same bytes the archive would have held.
        ///
        /// The file carries its own size, which is not a format of our own - it is exactly what
        /// the archive stores, header and all, so the reader below is the archive's reader.
        /// </summary>
        private static uint[] OurArt(string path, byte[] raw, out short width, out short height)
        {
            width = 0;
            height = 0;

            if (raw == null || raw.Length < 8)
            {
                Log.Warn($"{Path.GetFileName(path)} is too short to be static art");

                return null;
            }

            width = (short)(raw[4] | (raw[5] << 8));
            height = (short)(raw[6] | (raw[7] << 8));

            // Believed, a bad size asks for a picture of some billions of pixels and takes the
            // client down with it, from inside the drawing code and a long way from this file.
            if (width <= 0 || height <= 0 || width > 1024 || height > 1024)
            {
                Log.Warn($"{Path.GetFileName(path)} claims to be {width}x{height}");

                return null;
            }

            if (raw.Length < 8 + height * 2)
            {
                Log.Warn($"{Path.GetFileName(path)} has no room for {height} rows");

                return null;
            }

            var buf = new byte[raw.Length - 8];
            Array.Copy(raw, 8, buf, 0, buf.Length);

            var pixels = Runs(buf, width, height);

            if (pixels == null)
            {
                Log.Warn($"{Path.GetFileName(path)} has broken rows");
            }

            return pixels;
        }

        /// <summary>One land tile of ours: 1,012 pixels of diamond and nothing else.</summary>
        private static uint[] OurLand(string path, byte[] raw)
        {
            if (raw == null)
            {
                return null;
            }

            // 44 x 44 is 1,936, and a land tile is not that. The four corners are outside the
            // diamond and are not stored, so it is 1,012 pixels - 2,024 bytes, always.
            if (raw.Length < 2024)
            {
                Log.Warn($"{Path.GetFileName(path)} is {raw.Length} bytes; a land tile is 2024");

                return null;
            }

            return Diamond(raw);
        }

        private static uint[] LoadLand(UOFile file, ref readonly UOFileIndex entry, out short width, out short height)
        {
            if (entry.Length == 0)
            {
                width = 0;
                height = 0;

                return Array.Empty<uint>();
            }

            width = 44;
            height = 44;

            if (entry.File != null)
                file = entry.File;

            const int LandPixelBytes = 2024;

            if (entry.CompressionFlag.IsPacked())
            {
                // Stored land records can include padding (for example 2048-byte MUL entries).
                // Decode the entire record; Diamond only reads the pixel bytes.
                var packedRaw = new byte[entry.Length];

                if (packedRaw.Length < LandPixelBytes || !file.ReadEntry(in entry, packedRaw))
                {
                    width = 0;
                    height = 0;

                    return Array.Empty<uint>();
                }

                return Diamond(packedRaw);
            }

            var raw = new byte[LandPixelBytes];
            file.Seek(entry.Offset, SeekOrigin.Begin);
            file.Read(raw);

            return Diamond(raw);
        }

        /// <summary>
        /// The 1,012 pixels of a land tile, laid into a 44 by 44 square.
        ///
        /// Two triangles meeting in the middle: the top half widens by two pixels a row and the
        /// bottom half narrows by two. The corners of the square are never written and stay
        /// transparent, because they are not part of the tile.
        ///
        /// There is no transparency inside the diamond and no colour reserved for it, so a colour
        /// of zero here is simply black - which is the one thing that differs from every other
        /// picture format in the client, and the thing that quietly breaks an encoder that
        /// assumes otherwise.
        /// </summary>
        private static uint[] Diamond(byte[] raw)
        {
            var data = new uint[44 * 44];
            var at = 0;

            for (int i = 0; i < 22; ++i)
            {
                int start = 22 - (i + 1);
                int pos = i * 44 + start;
                int end = start + ((i + 1) << 1);

                for (int j = start; j < end; ++j, at += 2)
                {
                    data[pos++] = HuesHelper.Color16To32((ushort)(raw[at] | (raw[at + 1] << 8)))
                                  | 0xFF_00_00_00;
                }
            }

            for (int i = 0; i < 22; ++i)
            {
                int pos = (i + 22) * 44 + i;
                int end = i + ((22 - i) << 1);

                for (int j = i; j < end; ++j, at += 2)
                {
                    data[pos++] = HuesHelper.Color16To32((ushort)(raw[at] | (raw[at + 1] << 8)))
                                  | 0xFF_00_00_00;
                }
            }

            return data;
        }

        private static unsafe uint[] LoadArt(UOFile file, ref readonly UOFileIndex entry, out short width, out short height)
        {
            if (entry.Length == 0)
            {
                width = 0;
                height = 0;

                return Array.Empty<uint>();
            }

            if (entry.File != null)
                file = entry.File;

            uint[] pixels;

            if (entry.CompressionFlag.IsPacked())
            {
                var all = new byte[entry.Length];

                if (all.Length < 8 || !file.ReadEntry(in entry, all))
                {
                    width = 0;
                    height = 0;

                    return Array.Empty<uint>();
                }

                width = (short)(all[4] | (all[5] << 8));
                height = (short)(all[6] | (all[7] << 8));
                pixels = Runs(all.AsSpan(8), width, height);
            }
            else
            {
                file.Seek(entry.Offset, SeekOrigin.Begin);

                var flags = file.ReadUInt32();
                width = file.ReadInt16();
                height = file.ReadInt16();

                var buf = new byte[entry.Length];
                file.Read(buf);

                pixels = Runs(buf, width, height);
            }

            if (pixels == null)
            {
                width = 0;
                height = 0;

                return Array.Empty<uint>();
            }

            return pixels;
        }

        /// <summary>
        /// The rows of a static, from wherever they came from.
        ///
        /// A lookup of one 16-bit word per row saying where that row's runs begin, counted in
        /// pairs of bytes from the end of the lookup itself; then, for each row, a gap and a run
        /// length followed by that many colours, until a gap and run of zero end the row.
        ///
        /// The gap is a skip rather than a position, and transparency is those gaps - a static
        /// stores no transparent pixel at all, which is why a tree costs so much less than the
        /// box it stands in.
        /// </summary>
        internal static uint[] Runs(ReadOnlySpan<byte> buf, short width, short height)
        {
            if (width <= 0 || height <= 0)
            {
                return null;
            }

            var words = MemoryMarshal.Cast<byte, ushort>(buf);

            if (words.Length < height)
            {
                return null;
            }

            var data = new uint[width * height];
            int x = 0;
            int y = 0;
            int at = height + words[0];

            while (y < height)
            {
                if (at + 2 > words.Length)
                {
                    return null;
                }

                int xoffs = words[at++];
                int run = words[at++];

                if (xoffs + run >= 2048)
                {
                    break;
                }

                if (xoffs + run != 0)
                {
                    x += xoffs;

                    int pos = y * width + x;

                    if (at + run > words.Length || pos + run > data.Length)
                    {
                        return null;
                    }

                    for (int j = 0; j < run; ++j, ++pos)
                    {
                        ushort val = words[at++];

                        if (val != 0)
                        {
                            data[pos] = HuesHelper.Color16To32(val) | 0xFF_00_00_00;
                        }
                    }

                    x += run;
                }
                else
                {
                    x = 0;

                    if (++y < height)
                    {
                        at = height + words[y];
                    }
                }
            }

            return data;
        }

        public ArtInfo GetArt(uint idx) => GetArt(idx, observeLooseFile: false);

        public ArtInfo GetArt(uint idx, bool observeLooseFile)
        {
            var loadLand = idx < MAX_LAND_DATA_INDEX_COUNT;

            // Ours first, so a file corrects art the archive already has rather than only filling
            // a number it lacks. For land that is the only thing a file can do - every one of the
            // sixteen thousand land numbers is already taken.
            //
            // A broken file falls through to the archive rather than leaving a hole, so a bad
            // import shows the old art and a warning instead of a gap in the ground.
            if (loadLand)
            {
                if (_ourLand.TryRead((int)idx, observeLooseFile, out string land, out byte[] bytes))
                {
                    var mine = OurLand(land, bytes);

                    if (mine != null)
                    {
                        return new ArtInfo { Pixels = mine, Width = 44, Height = 44 };
                    }
                }
            }
            else if (_ourStatics.TryRead((int)(idx - MAX_LAND_DATA_INDEX_COUNT), observeLooseFile,
                                         out string statik, out byte[] bytes))
            {
                var mine = OurArt(statik, bytes, out var mw, out var mh);

                if (mine != null)
                {
                    return new ArtInfo { Pixels = mine, Width = mw, Height = mh };
                }
            }

            ref var entry = ref _file.GetValidRefEntry((int)idx);
            var pixels = loadLand ?
                LoadLand(_file, in entry, out var width, out var height)
                :
                LoadArt(_file, in entry, out width, out height);

            return new ArtInfo()
            {
                Pixels = pixels,
                Width = width,
                Height = height
            };
        }
    }

    public ref struct ArtInfo
    {
        public Span<uint> Pixels;
        public int Width;
        public int Height;
    }
}
