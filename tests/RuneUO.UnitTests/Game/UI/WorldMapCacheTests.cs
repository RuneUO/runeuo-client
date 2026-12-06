// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.IO;
using RuneUO.Game.UI.Gumps;
using Xunit;

namespace RuneUO.UnitTests.Game.UI
{
    public class WorldMapCacheTests : IDisposable
    {
        private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("runeuo-map-");
        public void Dispose() => _dir.Delete(true);

        [Fact]
        public void SuccessfulEncodeReplacesCacheOnlyAfterCompletion()
        {
            string path = Path.Combine(_dir.FullName, "map.png");
            File.WriteAllBytes(path, new byte[] { 1 });

            Assert.True(WorldMapCache.TryWrite(path, () => true, stream =>
            {
                stream.WriteByte(2);
                Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(path));
            }));

            Assert.Equal(new byte[] { 2 }, File.ReadAllBytes(path));
            Assert.Single(_dir.GetFiles());
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void CancelledOrFailedEncodeLeavesOldCacheUntouched(bool cancel)
        {
            string path = Path.Combine(_dir.FullName, "map.png");
            File.WriteAllBytes(path, new byte[] { 1 });
            bool current = true;
            void Encode(Stream stream)
            {
                stream.WriteByte(2);
                if (cancel)
                    current = false;
                else
                    throw new IOException("Encode failed");
            }

            if (cancel)
                Assert.False(WorldMapCache.TryWrite(path, () => current, Encode));
            else
                Assert.Throws<IOException>(() => WorldMapCache.TryWrite(path, () => current, Encode));

            Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(path));
            Assert.Single(_dir.GetFiles());
        }
    }
}
