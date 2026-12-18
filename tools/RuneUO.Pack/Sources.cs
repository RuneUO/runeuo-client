// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.IO;
using RuneUO.Utility;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RuneUO.Pack
{
    /// <summary>One family of client data and the files it comes from, as the client picks them.</summary>
    public sealed class Family
    {
        public string Name;
        public string PackName;
        public string Uop;
        public string UopPattern;
        public bool UopHasExtra;
        public string Mul;
        public string Idx;

        // UOP indexes are sparse and long; a pack keeps at least this many entries.
        public int MinEntries;

        public static IEnumerable<Family> All()
        {
            yield return new Family
            {
                Name = "art", PackName = RpkFormat.ART, Uop = "artLegacyMUL.uop", UopPattern = "build/artlegacymul/{0:D8}.tga",
                Mul = "art.mul", Idx = "artidx.mul", MinEntries = 0x14000
            };
            yield return new Family
            {
                Name = "gumps", PackName = RpkFormat.GUMPS, Uop = "gumpartLegacyMUL.uop", UopPattern = "build/gumpartlegacymul/{0:D8}.tga",
                UopHasExtra = true, Mul = "gumpart.mul", Idx = "gumpidx.mul"
            };
            yield return new Family { Name = "texmaps", PackName = RpkFormat.TEXMAPS, Mul = "texmaps.mul", Idx = "texidx.mul" };
            yield return new Family { Name = "light", PackName = RpkFormat.LIGHTS, Mul = "light.mul", Idx = "lightidx.mul" };
            yield return new Family
            {
                Name = "sound", PackName = RpkFormat.SOUNDS, Uop = "soundLegacyMUL.uop", UopPattern = "build/soundlegacymul/{0:D8}.dat",
                Mul = "sound.mul", Idx = "soundidx.mul"
            };

            for (int i = 0; i < 10; i++)
            {
                string n = i == 0 ? "anim" : $"anim{i + 1}";
                yield return new Family { Name = n, PackName = RpkFormat.Anim(i), Mul = n + ".mul", Idx = n + ".idx" };
            }
        }

        public bool IsGumps => Name == "gumps";
    }

    public sealed class Source : IDisposable
    {
        public Family Family;
        public UOFile File;
        public bool IsUop;
        public List<string> Paths = new();

        public long SourceBytes => Paths.Sum(p => new FileInfo(p).Length);

        public static string Find(string dir, string name)
        {
            if (name == null)
            {
                return null;
            }

            string exact = Path.Combine(dir, name);

            if (System.IO.File.Exists(exact))
            {
                return exact;
            }

            return Directory.EnumerateFiles(dir).FirstOrDefault(f => string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>The family's files as the client would choose them, or null if there are none.</summary>
        public static Source Open(string dir, Family f, bool uopInstall)
        {
            string uop = uopInstall ? Find(dir, f.Uop) : null;

            if (uop != null)
            {
                var file = new UOFileUop(uop, f.UopPattern, f.UopHasExtra);
                file.FillEntries();

                return new Source { Family = f, File = file, IsUop = true, Paths = { uop } };
            }

            string mul = Find(dir, f.Mul);
            string idx = Find(dir, f.Idx);

            if (mul == null || idx == null)
            {
                return null;
            }

            var m = new UOFileMul(mul, idx);
            m.FillEntries();

            return new Source { Family = f, File = m, Paths = { mul, idx } };
        }

        public int Count
        {
            get
            {
                if (!IsUop)
                {
                    return File.Entries.Length;
                }

                int last = -1;

                for (int i = 0; i < File.Entries.Length; i++)
                {
                    if (File.Entries[i].Length > 0)
                    {
                        last = i;
                    }
                }

                return Math.Min(File.Entries.Length, Math.Max(last + 1, Family.MinEntries));
            }
        }

        /// <summary>
        /// Entry i exactly as the client's loader ends up reading it: uncompressed, and for UOP
        /// gumps without the size the data carries in front, which goes to the extra word.
        /// </summary>
        public (byte[] Data, int Extra) Read(int i)
        {
            ref var e = ref File.GetValidRefEntry(i);

            if (e.Length <= 0 || e.Offset + e.Length > File.Length)
            {
                return (null, 0);
            }

            var e2 = e;
            int width = e2.Width;
            int height = e2.Height;
            var data = new byte[e2.Length];

            if (!File.ReadEntry(in e2, data))
            {
                return (null, 0);
            }

            if (e2.CompressionFlag is not (CompressionType.None or CompressionType.Zstd))
            {
                var d = new byte[e2.DecompressedLength];

                if (ZLib.Decompress(data, d) != ZLib.ZLibError.Ok)
                {
                    return (null, 0);
                }

                if (e2.CompressionFlag == CompressionType.ZlibBwt)
                {
                    d = BwtDecompress.Decompress(d);
                }

                data = d;

                if (Family.IsGumps)
                {
                    if (data.Length < 8)
                    {
                        return (null, 0);
                    }

                    if (width <= 0)
                        width = BitConverter.ToInt32(data, 0);
                    if (height <= 0)
                        height = BitConverter.ToInt32(data, 4);

                    data = data.AsSpan(8).ToArray();
                }
            }

            return (data, (width << 16) | (height & 0xFFFF));
        }

        public void Dispose()
        {
            File?.Dispose();
        }
    }
}
