// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.Game;
using RuneUO.Game.UI.Gumps;
using Xunit;

namespace RuneUO.UnitTests.Game.UI
{
    public class GumpTests
    {
        private readonly World _world = new();

        [Theory]
        [InlineData(1, 10, true)]
        [InlineData(2, 10, true)]
        [InlineData(1, 11, false)]
        public void ServerGumpIsRecognizedByItsId(uint local, uint server, bool expected)
        {
            Assert.Equal(expected, Create(local, server, true).Replaces(CreateClosed(1, 10, true)));
        }

        [Theory]
        [InlineData(1, true)]
        [InlineData(2, false)]
        public void ClientGumpIsRecognizedByItsObject(uint local, bool expected)
        {
            Assert.Equal(expected, Create(local, 0, false).Replaces(CreateClosed(1, 0, false)));
        }

        [Fact]
        public void OpenGumpIsNotReplaced()
        {
            Assert.False(Create(1, 10, true).Replaces(Create(1, 10, true)));
        }

        private Gump Create(uint local, uint server, bool isFromServer) => new(_world, local, server) { IsFromServer = isFromServer };

        private Gump CreateClosed(uint local, uint server, bool isFromServer)
        {
            Gump gump = Create(local, server, isFromServer);
            gump.Dispose();

            return gump;
        }
    }
}
