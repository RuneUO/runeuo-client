// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.IO;
using System.Buffers.Binary;
using RuneUO.Assets;
using RuneUO.Game.UI.Gumps;
using RuneUO.IO;
using RuneUO.Utility;
using Xunit;

namespace RuneUO.UnitTests.Game.UI
{
    public class WorldMapPreparationTests : IDisposable
    {
        private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("runeuo-map-");
        public void Dispose() => _dir.Delete(true);

        [Fact]
        public void UsesTheSelectedBlockSourceAndKeepsDifferentFacetsSeparate()
        {
            string firstPath = WriteMap("map0.mul", 1);
            string patchedPath = WriteMap("patch.mul", 2);
            string staticsPath = Path.Combine(_dir.FullName, "statics0.mul");
            string cache = Path.Combine(_dir.FullName, "cache");
            File.WriteAllBytes(staticsPath, new byte[7]);
            File.WriteAllBytes(Path.Combine(_dir.FullName, "hues.mul"), new byte[4]);
            using (var radar = new BinaryWriter(File.Create(Path.Combine(_dir.FullName, "radarcol.mul"))))
            {
                radar.Write((ushort)0);
                radar.Write((ushort)0x7C00);
                radar.Write((ushort)0x03E0);
            }

            using var files = new UOFileManager(ClientVersion.CV_7090, _dir.FullName);
            files.Hues.Load();
            using var first = new UOFile(firstPath);
            using var patched = new UOFile(patchedPath);

            string Prepare(int facet, FileReader file) => WorldMapGump.PrepareMap(
                facet, cache, new[] { new IndexMap { MapFile = file } },
                8, 8, 1, 1, firstPath, staticsPath, files.Hues, new bool[65536], () => true);

            string firstCache = Prepare(0, first);
            string patchedCache = Prepare(0, patched);
            string secondFacetCache = Prepare(1, first);

            Assert.NotEqual(firstCache, patchedCache);
            Assert.NotEqual(firstCache, secondFacetCache);
            Assert.Equal(firstCache, Prepare(0, first));
            byte[] original = File.ReadAllBytes(firstCache);
            byte[] replacement = File.ReadAllBytes(patchedCache);
            byte[] fallback = File.ReadAllBytes(secondFacetCache);
            Assert.Equal(10, BinaryPrimitives.ReadInt32BigEndian(original.AsSpan(16, 4)));
            Assert.Equal(10, BinaryPrimitives.ReadInt32BigEndian(original.AsSpan(20, 4)));
            Assert.NotEqual(original, replacement);
            Assert.Equal(original, fallback);
        }

        private string WriteMap(string name, ushort tile)
        {
            string path = Path.Combine(_dir.FullName, name);
            using var writer = new BinaryWriter(File.Create(path));
            writer.Write(0);
            for (int i = 0; i < 64; i++)
            {
                writer.Write(tile);
                writer.Write((byte)0);
            }
            return path;
        }
    }
}
