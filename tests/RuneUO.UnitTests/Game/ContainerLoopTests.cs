// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.Game;
using RuneUO.Game.GameObjects;
using Xunit;

namespace RuneUO.UnitTests.Game
{
    public class ContainerLoopTests
    {
        private const uint FIRST = 0x4000_0001;

        private readonly World _world = new();

        [Theory]
        [InlineData(FIRST)]
        [InlineData(0u)]
        [InlineData(0xFFFF_FFFF)]
        public void ItemCannotContainItself(uint serial)
        {
            Assert.False(_world.AvoidContainerLoop(serial, serial));
        }

        [Fact]
        public void ItemWithoutValidSerialIsRejected()
        {
            Assert.False(_world.AvoidContainerLoop(0xFFFF_FFFF, FIRST));
        }

        [Theory]
        [InlineData(2)]
        [InlineData(5)]
        public void ContainerInsideTheItemIsTakenOut(uint length)
        {
            for (uint i = 1; i < length; i++)
            {
                Put(FIRST + i, FIRST + i - 1);
            }

            Put(FIRST, FIRST + length - 1);

            Assert.Null(_world.Items.Get(FIRST).Items);
            Assert.True(_world.Items.Get(FIRST + 1).OnGround);
            Assert.Equal(FIRST + 1, _world.Items.Get(FIRST).RootContainer);
        }

        [Fact]
        public void UnrelatedContainersAreKept()
        {
            Put(FIRST + 1, FIRST);
            Put(FIRST + 2, FIRST);
            Put(FIRST + 2, FIRST + 1);

            Assert.Equal(FIRST, _world.Items.Get(FIRST + 1).Container);
            Assert.Equal(FIRST + 1, _world.Items.Get(FIRST + 2).Container);
        }

        [Fact]
        public void DeepSearchFindsNestedItem()
        {
            Put(FIRST + 1, FIRST);
            Put(FIRST + 2, FIRST);
            Put(FIRST + 3, FIRST + 2);
            _world.Items.Get(FIRST + 3).Graphic = 0x0EED;

            Assert.Equal(FIRST + 3, _world.Items.Get(FIRST).GetItemByGraphic(0x0EED, true)?.Serial);
            Assert.Null(_world.Items.Get(FIRST).GetItemByGraphic(0x0EED));
        }

        private void Put(uint serial, uint containerSerial)
        {
            Assert.True(_world.AvoidContainerLoop(serial, containerSerial));

            Item container = _world.GetOrCreateItem(containerSerial);
            Item item = _world.GetOrCreateItem(serial);
            _world.RemoveItemFromContainer(item);
            item.Container = containerSerial;
            container.PushToBack(item);
        }
    }
}
