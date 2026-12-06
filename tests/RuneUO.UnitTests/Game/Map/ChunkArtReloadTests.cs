// SPDX-License-Identifier: BSD-2-Clause

using System.Collections.Generic;
using RuneUO.Assets;
using RuneUO.Game.GameObjects;
using RuneUO.Game.Map;
using Xunit;

namespace RuneUO.UnitTests.Game.Map
{
    public sealed class ChunkArtReloadTests
    {
        [Fact]
        public void OnlyTheChunkUsingChangedStaticArtBecomesDirty()
        {
            var changedArt = new HashSet<int> { ArtLoader.MAX_LAND_DATA_INDEX_COUNT + 42 };
            var affected = ChunkWithStatic(42);
            var unrelated = ChunkWithStatic(17);

            affected.Mesh.InvalidateArt(affected, changedArt);
            unrelated.Mesh.InvalidateArt(unrelated, changedArt);

            Assert.True(affected.Mesh.IsDirty);
            Assert.False(unrelated.Mesh.IsDirty);
        }

        [Fact]
        public void MultiUsesTheStaticArtNamespace()
        {
            var chunk = new Chunk(null);
            chunk.Tiles[0, 3] = new Multi(null) { Graphic = 42 };
            chunk.Mesh.IsDirty = false;

            chunk.Mesh.InvalidateArt(chunk, new HashSet<int> { 42 });
            Assert.False(chunk.Mesh.IsDirty);

            chunk.Mesh.InvalidateArt(chunk, new HashSet<int> { ArtLoader.MAX_LAND_DATA_INDEX_COUNT + 42 });
            Assert.True(chunk.Mesh.IsDirty);
        }

        [Fact]
        public void ChangingTheMissingArtPlaceholderInvalidatesEvenUnrelatedChunks()
        {
            var chunk = ChunkWithStatic(42);

            chunk.Mesh.InvalidateArt(chunk, new HashSet<int> { 0 });

            Assert.True(chunk.Mesh.IsDirty);
        }

        private static Chunk ChunkWithStatic(ushort graphic)
        {
            var chunk = new Chunk(null);
            chunk.Tiles[7, 6] = new Static(null) { Graphic = graphic };
            chunk.Mesh.IsDirty = false;
            return chunk;
        }
    }
}
