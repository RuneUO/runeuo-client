// SPDX-License-Identifier: BSD-2-Clause

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace RuneUO.Renderer.Effects
{
    internal sealed class WorldSmoothingEffect : Effect
    {
        private readonly EffectParameter _matrixTransform;
        private readonly EffectParameter _viewport;
        private readonly EffectParameter _sourceTexel;

        public WorldSmoothingEffect(GraphicsDevice device)
            : base(device, Resources.GetSmoothWorldShader().ToArray())
        {
            _matrixTransform = Parameters["MatrixTransform"];
            _viewport = Parameters["Viewport"];
            _sourceTexel = Parameters["SourceTexel"];
        }

        public void Prepare(Viewport viewport, Texture2D source)
        {
            _matrixTransform.SetValue(
                Matrix.CreateOrthographicOffCenter(0f, viewport.Width, viewport.Height, 0f, short.MinValue, short.MaxValue)
            );
            _viewport.SetValue(new Vector2(viewport.Width, viewport.Height));
            _sourceTexel.SetValue(new Vector2(1f / source.Width, 1f / source.Height));
        }
    }
}

namespace RuneUO.Renderer
{
    public partial class Resources
    {
        [FileEmbed.FileEmbed("shaders/SmoothWorld.fxc")]
        public static partial System.ReadOnlySpan<byte> GetSmoothWorldShader();
    }
}
