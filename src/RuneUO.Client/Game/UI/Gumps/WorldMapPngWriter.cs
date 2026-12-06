// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;

namespace RuneUO.Game.UI.Gumps
{
    // The map cache only needs to encode its own RGBA rows, not process external image formats.
    internal static class WorldMapPngWriter
    {
        private static readonly uint[] CrcTable = BuildCrcTable();

        public static void Write(Stream output, int width, int height, ReadOnlySpan<uint> pixels)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
            if ((long)width * height != pixels.Length)
            {
                throw new ArgumentException("Pixel count does not match the image dimensions.", nameof(pixels));
            }

            var row = new byte[checked(width * sizeof(uint) + 1)];
            output.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });

            Span<byte> header = stackalloc byte[13];
            header.Clear();
            BinaryPrimitives.WriteInt32BigEndian(header, width);
            BinaryPrimitives.WriteInt32BigEndian(header[4..], height);
            header[8] = 8; // Eight bits per channel.
            header[9] = 6; // RGBA.
            WriteChunk(output, "IHDR"u8, header);

            // One zlib stream, split across bounded IDAT chunks. The output need not be seekable.
            using (var chunks = new IdatStream(output))
            {
                using (var zlib = new ZLibStream(chunks, CompressionLevel.Fastest, leaveOpen: true))
                {
                    for (int y = 0; y < height; y++)
                    {
                        ReadOnlySpan<uint> source = pixels.Slice(y * width, width);
                        for (int x = 0; x < source.Length; x++)
                        {
                            BinaryPrimitives.WriteUInt32LittleEndian(row.AsSpan(1 + x * 4), source[x]);
                        }

                        zlib.Write(row); // The first byte is zero (no PNG row filter).
                    }
                }

                chunks.Flush();
            }

            WriteChunk(output, "IEND"u8, ReadOnlySpan<byte>.Empty);
        }

        private static void WriteChunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
        {
            Span<byte> word = stackalloc byte[sizeof(uint)];
            BinaryPrimitives.WriteInt32BigEndian(word, data.Length);
            output.Write(word);
            output.Write(type);
            output.Write(data);

            uint crc = uint.MaxValue;
            foreach (byte value in type)
                crc = CrcTable[(byte)(crc ^ value)] ^ (crc >> 8);
            foreach (byte value in data)
                crc = CrcTable[(byte)(crc ^ value)] ^ (crc >> 8);
            BinaryPrimitives.WriteUInt32BigEndian(word, ~crc);
            output.Write(word);
        }

        private static uint[] BuildCrcTable()
        {
            var table = new uint[256];
            for (int i = 0; i < table.Length; i++)
            {
                uint crc = (uint)i;
                for (int bit = 0; bit < 8; bit++)
                    crc = (crc >> 1) ^ ((crc & 1) == 1 ? 0xEDB88320u : 0u);
                table[i] = crc;
            }

            return table;
        }

        private sealed class IdatStream(Stream output) : Stream
        {
            private readonly byte[] _buffer = new byte[64 * 1024];
            private int _count;

            public override bool CanRead => false;
            public override bool CanSeek => false;
            public override bool CanWrite => true;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

            public override void Write(ReadOnlySpan<byte> buffer)
            {
                while (!buffer.IsEmpty)
                {
                    int take = Math.Min(_buffer.Length - _count, buffer.Length);
                    buffer[..take].CopyTo(_buffer.AsSpan(_count));
                    _count += take;
                    buffer = buffer[take..];
                    if (_count == _buffer.Length)
                        Flush();
                }
            }

            public override void Flush()
            {
                if (_count == 0)
                    return;
                WriteChunk(output, "IDAT"u8, _buffer.AsSpan(0, _count));
                _count = 0;
            }
        }
    }
}
