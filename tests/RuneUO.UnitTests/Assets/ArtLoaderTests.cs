// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.IO;
using RuneUO.Assets;
using RuneUO.Utility;
using Xunit;

namespace RuneUO.UnitTests.Assets
{
    public sealed class ArtLoaderTests : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("runeuo-art-loader-");

        [Fact]
        public void LooseStaticCountsAsAvailableArt()
        {
            string statics = Path.Combine(_root.FullName, "Art", "Statics");
            Directory.CreateDirectory(statics);
            File.WriteAllBytes(Path.Combine(statics, $"{0xA681}.art"), new byte[16]);

            using var files = new UOFileManager(ClientVersion.CV_7090, _root.FullName);
            files.Arts.ReloadOurs();

            Assert.True(files.Arts.HasStatic(0xA681));
            Assert.False(files.Arts.HasStatic(0xA67F));
        }

        public void Dispose() => _root.Delete(true);
    }
}
