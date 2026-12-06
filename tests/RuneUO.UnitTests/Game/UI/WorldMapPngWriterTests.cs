// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using RuneUO.Game.UI.Gumps;
using Xunit;

namespace RuneUO.UnitTests.Game.UI
{
    public sealed class WorldMapPngWriterTests
    {
        [Fact]
        public void WritesACompleteRgbaPngAcrossMultipleChunks()
        {
            const int width = 193, height = 201;
            uint[] pixels = new uint[width * height];
            var random = new Random(1989);
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = (uint)random.NextInt64(0, 1L << 32);
            pixels[0] = 0;
            pixels[1] = 0xFFA06020;

            using var png = new MemoryStream();
            WorldMapPngWriter.Write(png, width, height, pixels);
            var file = png.ToArray();
            Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, file.AsSpan(0, 8).ToArray());

            int offset = 8, idatChunks = 0;
            using var compressed = new MemoryStream();
            while (offset < file.Length)
            {
                int length = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(offset));
                var kind = file.AsSpan(offset + 4, 4);
                var body = file.AsSpan(offset + 8, length);
                var crc = BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(offset + 8 + length));
                Assert.Equal(CalculateCrc(file.AsSpan(offset + 4, length + 4)), crc);
                if (offset == 8)
                {
                    Assert.True(kind.SequenceEqual("IHDR"u8));
                    Assert.Equal(width, BinaryPrimitives.ReadInt32BigEndian(body));
                    Assert.Equal(height, BinaryPrimitives.ReadInt32BigEndian(body[4..]));
                    Assert.Equal(new byte[] { 8, 6, 0, 0, 0 }, body[8..].ToArray());
                }
                else if (kind.SequenceEqual("IDAT"u8))
                {
                    Assert.InRange(length, 1, 64 * 1024);
                    compressed.Write(body);
                    idatChunks++;
                }
                else
                {
                    Assert.True(kind.SequenceEqual("IEND"u8));
                    Assert.Equal(0, length);
                    Assert.Equal(file.Length, offset + 12);
                }

                offset += length + 12;
            }

            Assert.True(idatChunks >= 2);
            compressed.Position = 0;
            using var decoded = new ZLibStream(compressed, CompressionMode.Decompress);
            byte[] scanline = new byte[width * sizeof(uint) + 1];
            for (int y = 0; y < height; y++)
            {
                decoded.ReadExactly(scanline);
                Assert.Equal(0, scanline[0]);
                for (int x = 0; x < width; x++)
                    Assert.Equal(pixels[y * width + x], BinaryPrimitives.ReadUInt32LittleEndian(scanline.AsSpan(1 + x * 4)));
            }
            Assert.Equal(-1, decoded.ReadByte());
        }

        [Fact]
        public void RejectsMismatchedDimensionsWithoutWriting()
        {
            using var png = new MemoryStream();
            Assert.Throws<ArgumentException>(() => WorldMapPngWriter.Write(png, 2, 2, new uint[3]));
            Assert.Equal(0, png.Length);
        }

        private static uint CalculateCrc(ReadOnlySpan<byte> bytes)
        {
            uint crc = ~0u;
            foreach (byte value in bytes)
            {
                crc ^= value;
                for (int i = 0; i < 8; i++)
                    crc = (crc & 1) == 1 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }

            return ~crc;
        }
    }
}
