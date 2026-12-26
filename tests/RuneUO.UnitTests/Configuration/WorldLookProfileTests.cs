// SPDX-License-Identifier: BSD-2-Clause

using System.Text.Json;
using RuneUO.Configuration;
using RuneUO.Renderer;
using Xunit;

namespace RuneUO.UnitTests.Configuration
{
    public class WorldLookProfileTests
    {
        [Theory]
        [InlineData("{}", WorldLook.None)]
        [InlineData("""{"world_look":2}""", WorldLook.DarkFantasy)]
        [InlineData("""{"world_look":99}""", WorldLook.None)]
        [InlineData("""{"world_look":-1}""", WorldLook.None)]
        public void LoadsOnlyKnownLooks(string json, WorldLook expected)
        {
            Assert.Equal(expected, Deserialize(json).WorldLook);
        }

        [Fact]
        public void SelectedLookPersists()
        {
            string json = JsonSerializer.Serialize(
                new Profile { WorldLook = WorldLook.CrispHD },
                ProfileJsonContext.DefaultToUse.Profile
            );

            Assert.Equal(WorldLook.CrispHD, Deserialize(json).WorldLook);
        }

        private static Profile Deserialize(string json) =>
            JsonSerializer.Deserialize(json, ProfileJsonContext.DefaultToUse.Profile);
    }
}
