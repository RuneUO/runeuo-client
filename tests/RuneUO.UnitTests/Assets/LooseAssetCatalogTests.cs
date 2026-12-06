// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Collections.Generic;
using System.IO;
using RuneUO.Assets;
using Xunit;

namespace RuneUO.UnitTests.Assets
{
    public sealed class LooseAssetCatalogTests : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("runeuo-loose-assets-");
        private readonly LooseAssetCatalog _catalog = new();

        private string AssetPath(int id) => Path.Combine(_root.FullName, $"{id}.art");

        private HashSet<int> Scan() => _catalog.Scan(_root.FullName, ".", ".art", 65536);

        [Fact]
        public void SameBytesDoNotInvalidateEvenWhenReplaced()
        {
            string path = AssetPath(9);
            File.WriteAllBytes(path, new byte[] { 1, 2 });
            Scan();
            Assert.True(_catalog.TryRead(9, true, out _, out _));

            File.WriteAllBytes(path, new byte[] { 1, 2 });
            File.SetLastWriteTimeUtc(path, DateTime.UnixEpoch.AddDays(1));

            Assert.Empty(Scan());
        }

        [Fact]
        public void DetectsContentEditsWithIdenticalSizeAndTimestamp()
        {
            string path = AssetPath(9);
            File.WriteAllBytes(path, new byte[] { 1, 2 });
            DateTime stamp = File.GetLastWriteTimeUtc(path);
            Scan();
            Assert.True(_catalog.TryRead(9, true, out _, out _));

            File.WriteAllBytes(path, new byte[] { 2, 1 });
            File.SetLastWriteTimeUtc(path, stamp);

            Assert.Equal(new[] { 9 }, Scan());
            Assert.True(_catalog.TryRead(9, true, out _, out var bytes));
            Assert.Equal(new byte[] { 2, 1 }, bytes);
            Assert.Empty(Scan());
        }

        [Fact]
        public void DetectsAdditionsAndRemovalsAndKeepsTheNewIndex()
        {
            File.WriteAllBytes(AssetPath(9), new byte[] { 1 });
            Assert.Equal(new[] { 9 }, Scan());

            File.Delete(AssetPath(9));
            File.WriteAllBytes(AssetPath(10), new byte[] { 2 });

            Assert.True(Scan().SetEquals(new[] { 9, 10 }));
            Assert.False(_catalog.TryRead(9, true, out _, out _));
            Assert.True(_catalog.TryRead(10, true, out _, out var bytes));
            Assert.Equal(new byte[] { 2 }, bytes);
            Assert.Empty(Scan());
        }

        [Fact]
        public void UsesBytesReadForTheCachedSpriteRatherThanBytesSeenAtStartup()
        {
            var path = AssetPath(9);
            File.WriteAllBytes(path, new byte[] { 1 });
            Scan();

            File.WriteAllBytes(path, new byte[] { 2 });
            Assert.True(_catalog.TryRead(9, true, out _, out _));
            File.WriteAllBytes(path, new byte[] { 1 });

            // A direct decode such as mouse-cursor creation must not overwrite
            // the fingerprint captured by the atlas.
            Assert.True(_catalog.TryRead(9, false, out _, out _));
            Assert.Equal(new[] { 9 }, Scan());
        }

        public void Dispose() => _root.Delete(recursive: true);
    }
}
