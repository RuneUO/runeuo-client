// SPDX-License-Identifier: BSD-2-Clause

using Microsoft.Xna.Framework;
using RuneUO.Renderer;
using Xunit;

namespace RuneUO.UnitTests;

public sealed class WaterVertexTests
{
    [Fact]
    public void WaterMaskChangesOnlyTheThirdTextureCoordinateAndCanBeCleared()
    {
        var quad = new UltimaBatcher2D.PositionNormalTextureColor4
        {
            TextureCoordinate0 = new Vector3(0.25f, 0.50f, 0),
            TextureCoordinate1 = new Vector3(0.50f, 0.50f, 0),
            TextureCoordinate2 = new Vector3(0.25f, 0.75f, 0),
            TextureCoordinate3 = new Vector3(0.50f, 0.75f, 0),
            Hue0 = new Vector3(22, ShaderHueTranslator.SHADER_HUED, 1),
            Position0 = new Vector3(5, 6, 7)
        };

        quad.SetWaterMask(true);
        Assert.Equal(new Vector3(0.25f, 0.50f, 1), quad.TextureCoordinate0);
        Assert.Equal(new Vector3(0.50f, 0.50f, 1), quad.TextureCoordinate1);
        Assert.Equal(new Vector3(0.25f, 0.75f, 1), quad.TextureCoordinate2);
        Assert.Equal(new Vector3(0.50f, 0.75f, 1), quad.TextureCoordinate3);
        Assert.Equal(new Vector3(22, ShaderHueTranslator.SHADER_HUED, 1), quad.Hue0);
        Assert.Equal(new Vector3(5, 6, 7), quad.Position0);

        quad.SetWaterMask(false);
        Assert.Equal(new Vector3(0.25f, 0.50f, 0), quad.TextureCoordinate0);
        Assert.Equal(new Vector3(0.50f, 0.50f, 0), quad.TextureCoordinate1);
        Assert.Equal(new Vector3(0.25f, 0.75f, 0), quad.TextureCoordinate2);
        Assert.Equal(new Vector3(0.50f, 0.75f, 0), quad.TextureCoordinate3);
    }
}
