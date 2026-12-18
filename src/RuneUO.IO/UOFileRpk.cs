// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.Utility.Logging;
using System;
using System.IO;
using System.Threading;
using K4os.Compression.LZ4;
using ZstdSharp;

namespace RuneUO.IO
{
    /// <summary>
    /// A RuneUO pack, mapped like any other UO file. Entries look like a MUL's to the loaders:
    /// Length is the uncompressed size, and a Zstd entry is read through ReadEntry.
    /// </summary>
    public sealed class UOFileRpk : UOFile
    {
        private RpkHeader _header;
        private byte[] _dictionary;
        private ThreadLocal<Decompressor> _decompressor;

        public UOFileRpk(string path) : base(path)
        {
        }

        public RpkHeader Header => _header;
        public bool SourceWasUop => _header.SourceWasUop;

        /// <summary>The idx "extra" word of an entry, as the source stored it.</summary>
        public static int Extra(ref readonly UOFileIndex entry) => (entry.Width << 16) | (entry.Height & 0xFFFF);

        public override unsafe void FillEntries()
        {
            long length = Length;
            var all = new ReadOnlySpan<byte>(BasePointer, (int)Math.Min(length, int.MaxValue));

            if (!RpkHeader.TryRead(all, out _header))
            {
                throw new InvalidDataException($"{FilePath} is not a RuneUO pack");
            }

            if (_header.Version != RpkFormat.VERSION)
            {
                throw new InvalidDataException($"{FilePath} is pack version {_header.Version}, expected {RpkFormat.VERSION}");
            }

            if (_header.Count < 0 || _header.IndexOffset < RpkFormat.HEADER_SIZE ||
                _header.IndexOffset + (long)_header.Count * RpkFormat.ENTRY_SIZE > length ||
                _header.DictionaryLength < 0 || _header.DictionaryOffset + _header.DictionaryLength > length)
            {
                throw new InvalidDataException($"{FilePath} has a broken header");
            }

            if (_header.DictionaryLength > 0)
            {
                _dictionary = new ReadOnlySpan<byte>(BasePointer + _header.DictionaryOffset, _header.DictionaryLength).ToArray();
            }

            _decompressor = new ThreadLocal<Decompressor>(CreateDecompressor, trackAllValues: true);

            Entries = new UOFileIndex[_header.Count];
            var index = new ReadOnlySpan<byte>(BasePointer + _header.IndexOffset, _header.Count * RpkFormat.ENTRY_SIZE);
            int broken = 0;

            for (int i = 0; i < Entries.Length; i++)
            {
                var r = RpkEntry.Read(index.Slice(i * RpkFormat.ENTRY_SIZE));

                if (r.Length <= 0 || r.StoredLength <= 0)
                {
                    continue;
                }

                bool known = r.Codec switch
                {
                    RpkFormat.CODEC_NONE => r.StoredLength == r.Length,
                    RpkFormat.CODEC_ZSTD or RpkFormat.CODEC_LZ4 => true,
                    _ => false
                };

                if (!known || r.Offset < RpkFormat.HEADER_SIZE || r.Offset + r.StoredLength > length)
                {
                    broken++;
                    continue;
                }

                ref var e = ref Entries[i];
                e.File = this;
                e.Offset = r.Offset;
                e.Length = r.Length;
                e.DecompressedLength = r.Length;
                e.StoredLength = r.StoredLength;
                e.CompressionFlag = r.Codec switch
                {
                    RpkFormat.CODEC_ZSTD => CompressionType.Zstd,
                    RpkFormat.CODEC_LZ4 => CompressionType.Lz4,
                    _ => CompressionType.None
                };

                if (r.Extra > 0)
                {
                    e.Width = (short)(r.Extra >> 16);
                    e.Height = (short)(r.Extra & 0xFFFF);
                }
            }

            if (broken > 0)
            {
                Log.Warn($"{FilePath}: {broken} broken entries skipped");
            }
        }

        private Decompressor CreateDecompressor()
        {
            var d = new Decompressor();

            if (_dictionary != null)
            {
                d.LoadDictionary(_dictionary);
            }

            return d;
        }

        public override unsafe bool ReadEntry(ref readonly UOFileIndex entry, Span<byte> dest)
        {
            if (!entry.CompressionFlag.IsPacked())
            {
                return base.ReadEntry(in entry, dest);
            }

            var src = new ReadOnlySpan<byte>(BasePointer + entry.Offset, entry.StoredLength);

            if (entry.CompressionFlag == CompressionType.Lz4)
            {
                return LZ4Codec.Decode(src, dest) == dest.Length;
            }

            try
            {
                return _decompressor.Value.Unwrap(src, dest) == dest.Length;
            }
            catch (ZstdException ex)
            {
                Log.Error($"{FilePath}: bad entry at {entry.Offset}: {ex.Message}");

                return false;
            }
        }

        public override void Dispose()
        {
            if (_decompressor != null)
            {
                foreach (var d in _decompressor.Values)
                {
                    d.Dispose();
                }

                _decompressor.Dispose();
                _decompressor = null;
            }

            base.Dispose();
        }
    }
}
