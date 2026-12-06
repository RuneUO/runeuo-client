// SPDX-License-Identifier: BSD-2-Clause

using System.Text.Json;
using RuneUO.Configuration;
using Xunit;

namespace RuneUO.UnitTests.Configuration
{
    public class WorldSmoothingProfileTests
    {
        [Fact]
        public void ExistingProfilesKeepTexturesUnfilteredByDefault()
        {
            Profile profile = JsonSerializer.Deserialize(
                """{"animated_water_effect":true}""",
                ProfileJsonContext.DefaultToUse.Profile
            );

            Assert.True(profile.AnimatedWaterEffect);
            Assert.False(profile.SmoothWorldTextures);
        }

        [Fact]
        public void TextureSmoothingPersistsIndependentlyOfWaterAnimation()
        {
            var initial = new Profile { SmoothWorldTextures = true };
            string json = JsonSerializer.Serialize(initial, ProfileJsonContext.DefaultToUse.Profile);
            Profile profile = JsonSerializer.Deserialize(json, ProfileJsonContext.DefaultToUse.Profile);

            Assert.Contains("\"smooth_world_textures\": true", json);
            Assert.True(profile.SmoothWorldTextures);
            Assert.False(profile.AnimatedWaterEffect);
        }
    }
}
