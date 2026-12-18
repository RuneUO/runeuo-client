// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Buffers.Binary;
using System.Text;

namespace RuneUO.IO
{
    /// <summary>
    /// RuneUO pack (.rpk): one family of client data (art, gumps, sounds...) indexed by id like a
    /// MUL, each entry stored once and compressed on its own with a dictionary shared by the pack.
    /// Spec in docs/RPK.md.
    /// </summary>
    public static class RpkFormat
    {
        public const uint MAGIC = 0x314B5052; // "RPK1"
        public const ushort VERSION = 1;
        public const int HEADER_SIZE = 64;
        public const int ENTRY_SIZE = 24;
        public const int FAMILY_SIZE = 16;

        public const ushort FLAG_SOURCE_UOP = 1;

        public const ushort CODEC_NONE = 0;
        public const ushort CODEC_ZSTD = 1;
        public const ushort CODEC_LZ4 = 2;

        public const string EXTENSION = ".rpk";

        // Pack file names, next to the files they replace.
        public const string ART = "art.rpk";
        public const string GUMPS = "gumpart.rpk";
        public const string TEXMAPS = "texmaps.rpk";
        public const string LIGHTS = "light.rpk";
        public const string SOUNDS = "sound.rpk";

        public static string Anim(int fileIndex) => fileIndex == 0 ? "anim.rpk" : $"anim{fileIndex + 1}.rpk";
    }

    public struct RpkHeader
    {
        public ushort Version;
        public ushort Flags;
        public int Count;
        public int DictionaryLength;
        public long IndexOffset;
        public long DictionaryOffset;
        public long DataOffset;
        public string Family;

        public readonly bool SourceWasUop => (Flags & RpkFormat.FLAG_SOURCE_UOP) != 0;

        public static bool TryRead(ReadOnlySpan<byte> b, out RpkHeader h)
        {
            h = default;

            if (b.Length < RpkFormat.HEADER_SIZE || BinaryPrimitives.ReadUInt32LittleEndian(b) != RpkFormat.MAGIC)
            {
                return false;
            }

            h.Version = BinaryPrimitives.ReadUInt16LittleEndian(b[4..]);
            h.Flags = BinaryPrimitives.ReadUInt16LittleEndian(b[6..]);
            h.Count = BinaryPrimitives.ReadInt32LittleEndian(b[8..]);
            h.DictionaryLength = BinaryPrimitives.ReadInt32LittleEndian(b[12..]);
            h.IndexOffset = BinaryPrimitives.ReadInt64LittleEndian(b[16..]);
            h.DictionaryOffset = BinaryPrimitives.ReadInt64LittleEndian(b[24..]);
            h.DataOffset = BinaryPrimitives.ReadInt64LittleEndian(b[32..]);
            h.Family = Encoding.ASCII.GetString(b.Slice(40, RpkFormat.FAMILY_SIZE)).TrimEnd('\0');

            return true;
        }

        public readonly void Write(Span<byte> b)
        {
            b[..RpkFormat.HEADER_SIZE].Clear();
            BinaryPrimitives.WriteUInt32LittleEndian(b, RpkFormat.MAGIC);
            BinaryPrimitives.WriteUInt16LittleEndian(b[4..], Version);
            BinaryPrimitives.WriteUInt16LittleEndian(b[6..], Flags);
            BinaryPrimitives.WriteInt32LittleEndian(b[8..], Count);
            BinaryPrimitives.WriteInt32LittleEndian(b[12..], DictionaryLength);
            BinaryPrimitives.WriteInt64LittleEndian(b[16..], IndexOffset);
            BinaryPrimitives.WriteInt64LittleEndian(b[24..], DictionaryOffset);
            BinaryPrimitives.WriteInt64LittleEndian(b[32..], DataOffset);
            Encoding.ASCII.GetBytes(Family ?? string.Empty, b.Slice(40, RpkFormat.FAMILY_SIZE));
        }
    }

    public struct RpkEntry
    {
        public long Offset;
        public int StoredLength;
        public int Length;
        public int Extra;
        public ushort Codec;

        public static RpkEntry Read(ReadOnlySpan<byte> b) => new RpkEntry
        {
            Offset = BinaryPrimitives.ReadInt64LittleEndian(b),
            StoredLength = BinaryPrimitives.ReadInt32LittleEndian(b[8..]),
            Length = BinaryPrimitives.ReadInt32LittleEndian(b[12..]),
            Extra = BinaryPrimitives.ReadInt32LittleEndian(b[16..]),
            Codec = BinaryPrimitives.ReadUInt16LittleEndian(b[20..])
        };

        public readonly void Write(Span<byte> b)
        {
            BinaryPrimitives.WriteInt64LittleEndian(b, Offset);
            BinaryPrimitives.WriteInt32LittleEndian(b[8..], StoredLength);
            BinaryPrimitives.WriteInt32LittleEndian(b[12..], Length);
            BinaryPrimitives.WriteInt32LittleEndian(b[16..], Extra);
            BinaryPrimitives.WriteUInt16LittleEndian(b[20..], Codec);
            BinaryPrimitives.WriteUInt16LittleEndian(b[22..], 0);
        }
    }
}
