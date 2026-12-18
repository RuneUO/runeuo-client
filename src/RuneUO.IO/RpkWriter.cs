// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using K4os.Compression.LZ4;
using ZstdSharp;

namespace RuneUO.IO
{
    public sealed class RpkWriterOptions
    {
        // CODEC_ZSTD packs smallest; CODEC_LZ4 decodes several times faster.
        public ushort Codec = RpkFormat.CODEC_ZSTD;
        public int Level = 19;
        public int DictionarySize = 112 * 1024;

        // An entry is stored raw unless compressing it saves at least this fraction.
        public double MinSaving = 0.05;
    }

    public sealed class RpkWriteResult
    {
        public int Entries;
        public int Unique;
        public long RawBytes;
        public long FileBytes;
        public int DictionaryBytes;
    }

    /// <summary>Builds a pack from entries by id (null = absent).</summary>
    public static class RpkWriter
    {
        public static RpkWriteResult Write(string path, string family, bool sourceWasUop,
                                           IReadOnlyList<(byte[] Data, int Extra)> entries, RpkWriterOptions options = null)
        {
            options ??= new RpkWriterOptions();

            var blobs = new List<byte[]>();
            var blobOf = new int[entries.Count];
            var seen = new Dictionary<string, int>();

            for (int i = 0; i < entries.Count; i++)
            {
                var data = entries[i].Data;

                if (data == null || data.Length == 0)
                {
                    blobOf[i] = -1;
                    continue;
                }

                string key = Convert.ToHexString(SHA256.HashData(data));

                if (!seen.TryGetValue(key, out int b))
                {
                    b = blobs.Count;
                    blobs.Add(data);
                    seen.Add(key, b);
                }

                blobOf[i] = b;
            }

            bool lz4 = options.Codec == RpkFormat.CODEC_LZ4;
            byte[] dictionary = lz4 ? null : Train(blobs, options.DictionarySize);
            var stored = new byte[blobs.Count][];
            var codec = new ushort[blobs.Count];

            using (var compressors = new ThreadLocal<Compressor>(() =>
                   {
                       var c = new Compressor(options.Level);

                       if (dictionary != null)
                       {
                           c.LoadDictionary(dictionary);
                       }

                       return c;
                   }, trackAllValues: true))
            {
                Parallel.For(0, blobs.Count, i =>
                {
                    byte[] raw = blobs[i];
                    byte[] z = lz4 ? Lz4(raw) : compressors.Value.Wrap(raw).ToArray();

                    if (z.Length <= raw.Length * (1 - options.MinSaving))
                    {
                        stored[i] = z;
                        codec[i] = options.Codec;
                    }
                    else
                    {
                        stored[i] = raw;
                        codec[i] = RpkFormat.CODEC_NONE;
                    }
                });

                foreach (var c in compressors.Values)
                {
                    c.Dispose();
                }
            }

            // Unused dictionaries cost a load for nothing.
            if (dictionary != null && !codec.Contains(RpkFormat.CODEC_ZSTD))
            {
                dictionary = null;
            }

            var header = new RpkHeader
            {
                Version = RpkFormat.VERSION,
                Flags = sourceWasUop ? RpkFormat.FLAG_SOURCE_UOP : (ushort)0,
                Count = entries.Count,
                DictionaryLength = dictionary?.Length ?? 0,
                IndexOffset = RpkFormat.HEADER_SIZE,
                Family = family
            };

            header.DictionaryOffset = header.IndexOffset + (long)entries.Count * RpkFormat.ENTRY_SIZE;
            header.DataOffset = header.DictionaryOffset + header.DictionaryLength;

            var blobOffset = new long[blobs.Count];
            long at = header.DataOffset;

            for (int i = 0; i < blobs.Count; i++)
            {
                blobOffset[i] = at;
                at += stored[i].Length;
            }

            string tmp = path + ".tmp";

            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
            {
                var buf = new byte[Math.Max(RpkFormat.HEADER_SIZE, RpkFormat.ENTRY_SIZE)];
                header.Write(buf);
                fs.Write(buf, 0, RpkFormat.HEADER_SIZE);

                for (int i = 0; i < entries.Count; i++)
                {
                    var e = new RpkEntry();
                    int b = blobOf[i];

                    if (b >= 0)
                    {
                        e.Offset = blobOffset[b];
                        e.StoredLength = stored[b].Length;
                        e.Length = blobs[b].Length;
                        e.Codec = codec[b];
                    }

                    e.Extra = entries[i].Extra;
                    e.Write(buf);
                    fs.Write(buf, 0, RpkFormat.ENTRY_SIZE);
                }

                if (dictionary != null)
                {
                    fs.Write(dictionary);
                }

                foreach (var s in stored)
                {
                    fs.Write(s);
                }
            }

            File.Move(tmp, path, true);

            return new RpkWriteResult
            {
                Entries = entries.Count,
                Unique = blobs.Count,
                RawBytes = blobs.Sum(b => (long)b.Length),
                FileBytes = new FileInfo(path).Length,
                DictionaryBytes = header.DictionaryLength
            };
        }

        private static byte[] Lz4(byte[] raw)
        {
            var o = new byte[LZ4Codec.MaximumOutputSize(raw.Length)];
            int n = LZ4Codec.Encode(raw, o, LZ4Level.L12_MAX);

            return o.AsSpan(0, n).ToArray();
        }

        private static byte[] Train(List<byte[]> blobs, int size)
        {
            if (size <= 0 || blobs.Count < 16)
            {
                return null;
            }

            // An even spread of samples, capped so training stays in seconds.
            const long SAMPLE_BUDGET = 64L << 20;
            long total = blobs.Sum(b => (long)b.Length);
            int step = (int)Math.Max(1, total / SAMPLE_BUDGET);
            var samples = new List<byte[]>();

            for (int i = 0; i < blobs.Count; i += step)
            {
                samples.Add(blobs[i]);
            }

            try
            {
                return DictBuilder.TrainFromBuffer(samples, size).ToArray();
            }
            catch (ZstdException)
            {
                // Too few or too alike samples: plain zstd is still fine.
                return null;
            }
        }
    }
}
