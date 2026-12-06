using Microsoft.Xna.Framework;
using RuneUO.Game.Scenes;
using RuneUO.Renderer.Animations;
using Xunit;

namespace RuneUO.UnitTests;

public sealed class FireParticlesTests
{
    [Fact]
    public void EquippedFlameAnchorUsesBrightWarmPixelsInTheUpperHalf()
    {
        uint[] pixels = {
            0x0038C8FF, 0xFF202020, 0xFF38C8FF,
            0xFF244972, 0xFF38C8FF, 0xFF244972,
            0xFF38C8FF, 0xFF38C8FF, 0xFF38C8FF,
            0xFF244972, 0xFF244972, 0xFF244972
        };

        Assert.Equal(new Point(1, 0), Animations.FindFireAnchor(pixels, 3, 4));
    }

    [Fact]
    public void EquippedFlameAnchorIsAbsentWithoutVisibleFlamePixels()
    {
        uint[] pixels = { 0x0038C8FF, 0xFF244972, 0xFFA0A0A0, 0xFF38C8FF };
        Assert.Null(Animations.FindFireAnchor(pixels, 2, 2));
    }

    [Theory]
    [InlineData(0x0A12, true)]
    [InlineData(0x0A13, true)]
    [InlineData(0x0A14, true)]
    [InlineData(0x0A22, false)]
    [InlineData(0x0A25, false)]
    [InlineData(0xA769, false)]
    [InlineData(0x0F64, false)]
    [InlineData(0x0A07, false)]
    public void HeldParticlesOnlyForLitTorches(ushort id, bool expected)
        => Assert.Equal(expected, FireParticles.IsHeldTorch(id));

    [Theory]
    [InlineData(0x0A07, true)]
    [InlineData(0x0A0C, true)]
    [InlineData(0x0A12, true)]
    [InlineData(0x0A14, true)]
    [InlineData(0x0DE3, false)]
    [InlineData(0x0DE8, false)]
    [InlineData(0x19AB, false)]
    [InlineData(0x19B6, false)]
    public void UsesAnchorsForLitArt(ushort id, bool expectedTorch)
    {
        Assert.True(FireParticles.GetSource(id, out var anchor, out bool torch));
        Assert.Equal(expectedTorch, torch);
        Assert.InRange(anchor.X, 0, 43);
        Assert.InRange(anchor.Y, 0, 23);
    }

    [Theory]
    [InlineData(0x0A05)]
    [InlineData(0x0A06)]
    [InlineData(0x0A0A)]
    [InlineData(0x0A0F)]
    [InlineData(0x0A11)]
    [InlineData(0x0DE1)]
    [InlineData(0x19AA)]
    [InlineData(0x19B7)]
    public void IgnoresUnlitAndNearbyUnrelatedArt(ushort id)
        => Assert.False(FireParticles.GetSource(id, out _, out _));
}
