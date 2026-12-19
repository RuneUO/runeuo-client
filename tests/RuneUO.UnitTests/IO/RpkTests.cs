// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using RuneUO.Assets;
using RuneUO.IO;
using RuneUO.Utility;
using Xunit;

namespace RuneUO.UnitTests.IO
{
    public sealed class RpkTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "rpk-" + Guid.NewGuid().ToString("N"));

        public RpkTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            try
            {
                Directory.Delete(_dir, true);
            }
            catch (IOException)
            {
            }
        }

        private static byte[] Compressible(int length, int seed) =>
            Enumerable.Range(0, length).Select(i => (byte)((i / 7 + seed) % 5)).ToArray();

        private static byte[] Noise(int length, int seed)
        {
            var b = new byte[length];
            new Random(seed).NextBytes(b);

            return b;
        }

        private List<(byte[] Data, int Extra)> Sample() => new()
        {
            (Compressible(4000, 1), 0),
            (null, 0),
            (Compressible(4000, 1), 7),          // same bytes, own extra
            (Noise(3000, 2), (40 << 16) | 30),   // incompressible: stored raw
            (Compressible(10, 3), 0),
            (Array.Empty<byte>(), 0)
        };

        [Theory]
        [InlineData(RpkFormat.CODEC_LZ4)]
        [InlineData(RpkFormat.CODEC_ZSTD)]
        public void Entries_Read_Back_Exactly(ushort codec)
        {
            var entries = Sample();
            string path = Path.Combine(_dir, "test.rpk");

            var result = RpkWriter.Write(path, "test", true, entries, new RpkWriterOptions { Codec = codec, Level = 3 });

            result.Entries.Should().Be(entries.Count);
            result.Unique.Should().Be(3);

            using var pack = new UOFileRpk(path);
            pack.FillEntries();

            pack.SourceWasUop.Should().BeTrue();
            pack.Header.Family.Should().Be("test");
            pack.Entries.Should().HaveCount(entries.Count);

            for (int i = 0; i < entries.Count; i++)
            {
                ref var e = ref pack.GetValidRefEntry(i);
                var want = entries[i].Data;

                if (want == null || want.Length == 0)
                {
                    e.Length.Should().Be(0);
                    continue;
                }

                var got = new byte[e.Length];
                pack.ReadEntry(in e, got).Should().BeTrue();
                got.Should().Equal(want);
                UOFileRpk.Extra(in e).Should().Be(entries[i].Extra);
            }

            pack.Entries[0].CompressionFlag.Should().Be(codec == RpkFormat.CODEC_LZ4 ? CompressionType.Lz4 : CompressionType.Zstd);
            pack.Entries[0].Offset.Should().Be(pack.Entries[2].Offset);
            pack.Entries[3].CompressionFlag.Should().Be(CompressionType.None);
            pack.Entries[3].Width.Should().Be(40);
            pack.Entries[3].Height.Should().Be(30);
        }

        [Fact]
        public void Not_A_Pack_Is_Refused()
        {
            string path = Path.Combine(_dir, "bad.rpk");
            File.WriteAllBytes(path, Noise(256, 5));

            using var file = new UOFileRpk(path);
            var act = () => file.FillEntries();

            act.Should().Throw<InvalidDataException>();
        }

        // One land tile at 0 and one 2x1 static at 0x4000, as art.mul stores them.
        private (byte[] Data, int Extra)[] WriteArtMul()
        {
            var entries = new (byte[] Data, int Extra)[0x4001];
            // Real MUL land records can have 24 padding bytes after their 2024 pixel bytes.
            var land = new byte[2048];
            Array.Fill(land, (byte)0x5A, 0, 2024);
            Array.Fill(land, (byte)0xA5, 2024, 24);
            entries[0] = (land, -1);

            var statik = new List<byte>();
            statik.AddRange(BitConverter.GetBytes(0u));
            statik.AddRange(BitConverter.GetBytes((short)2));
            statik.AddRange(BitConverter.GetBytes((short)1));

            foreach (ushort w in new ushort[] { 0, 0, 2, 0x7C00, 0x03E0, 0, 0 })
            {
                statik.AddRange(BitConverter.GetBytes(w));
            }

            entries[0x4000] = (statik.ToArray(), -1);

            using var mul = File.Create(Path.Combine(_dir, "art.mul"));
            using var idx = new BinaryWriter(File.Create(Path.Combine(_dir, "artidx.mul")));

            foreach (var (data, extra) in entries)
            {
                if (data == null)
                {
                    idx.Write(-1);
                    idx.Write(-1);
                    idx.Write(-1);
                    continue;
                }

                idx.Write((int)mul.Position);
                idx.Write(data.Length);
                idx.Write(extra);
                mul.Write(data);
            }

            return entries;
        }

        private UOFileManager Manager(bool usePacks) => new(ClientVersion.CV_7010400, _dir) { UsePacks = usePacks };

        [Theory]
        [InlineData(RpkFormat.CODEC_LZ4)]
        [InlineData(RpkFormat.CODEC_ZSTD)]
        public void Art_Loads_The_Same_From_A_Pack(ushort codec)
        {
            var entries = WriteArtMul();
            var packed = entries.Select(e => (e.Data, 0)).ToList();
            RpkWriter.Write(Path.Combine(_dir, RpkFormat.ART), "art", false, packed, new RpkWriterOptions { Codec = codec, Level = 3 });

            using var mul = Manager(false);
            using var rpk = Manager(true);
            mul.Arts.Load();
            rpk.Arts.Load();

            rpk.Arts.File.Should().BeOfType<UOFileRpk>();
            mul.Arts.File.Should().BeOfType<UOFileMul>();

            foreach (uint id in new uint[] { 0, 1, 0x4000 })
            {
                var a = mul.Arts.GetArt(id);
                var b = rpk.Arts.GetArt(id);

                b.Width.Should().Be(a.Width);
                b.Height.Should().Be(a.Height);
                b.Pixels.ToArray().Should().Equal(a.Pixels.ToArray());
            }

            var pack = (UOFileRpk)rpk.Arts.File;
            pack.Entries[0].CompressionFlag.Should().Be(codec == RpkFormat.CODEC_LZ4 ? CompressionType.Lz4 : CompressionType.Zstd);
            rpk.Arts.GetArt(0).Width.Should().Be(44);
            rpk.Arts.GetArt(0x4000).Width.Should().Be(2);
        }

        [Fact]
        public void A_Truncated_Pack_Falls_Back_To_The_Originals()
        {
            var entries = WriteArtMul().Select(e => (e.Data, 0)).ToList();
            var path = Path.Combine(_dir, RpkFormat.ART);
            RpkWriter.Write(path, "art", false, entries, new RpkWriterOptions { Codec = RpkFormat.CODEC_LZ4 });

            using (var stream = File.OpenWrite(path))
            {
                stream.SetLength(stream.Length - 1);
            }

            using var manager = Manager(true);
            manager.Arts.Load();

            manager.Arts.File.Should().BeOfType<UOFileMul>();
            manager.Arts.GetArt(0x4000).Width.Should().Be(2);
        }

        [Fact]
        public void A_Broken_Pack_Falls_Back_To_The_Originals()
        {
            WriteArtMul();
            File.WriteAllBytes(Path.Combine(_dir, RpkFormat.ART), Noise(512, 3));

            using var m = Manager(true);
            m.Arts.Load();

            m.Arts.File.Should().BeOfType<UOFileMul>();
            m.Arts.GetArt(0x4000).Width.Should().Be(2);
        }
    }
}
