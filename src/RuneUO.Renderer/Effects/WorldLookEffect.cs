// SPDX-License-Identifier: BSD-2-Clause

using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace RuneUO.Renderer.Effects
{
    internal sealed class WorldLookEffect : Effect
    {
        private const int GLOW_SLOT = 4;
        private const int LIGHT_SLOT = 5;

        private readonly EffectParameter _matrixTransform;
        private readonly EffectParameter _sourceTexel;
        private readonly EffectParameter _grainOffset;
        private readonly EffectParameter _ambientLight;

        public WorldLookEffect(GraphicsDevice device)
            : base(device, Resources.GetWorldLookShader().ToArray())
        {
            _matrixTransform = Parameters["MatrixTransform"];
            _sourceTexel = Parameters["SourceTexel"];
            _grainOffset = Parameters["GrainOffset"];
            _ambientLight = Parameters["AmbientLight"];
        }

        // Leaves a blurred copy of the source in glow, using scratch as working space.
        public void RenderGlow(UltimaBatcher2D batcher, Texture2D source, RenderTarget2D glow, RenderTarget2D scratch)
        {
            DrawTo(batcher, "Downsample", source, glow);

            for (int i = 0; i < 2; i++)
            {
                DrawTo(batcher, "BlurHorizontal", glow, scratch);
                DrawTo(batcher, "BlurVertical", scratch, glow);
            }
        }

        public void Draw(
            UltimaBatcher2D batcher,
            WorldLook look,
            Texture2D source,
            Texture2D glow,
            Texture2D lights,
            float ambientLight,
            Rectangle destination,
            SamplerState sampler
        )
        {
            _grainOffset.SetValue(new Vector2(Random.Shared.Next(512), Random.Shared.Next(512)));
            _ambientLight.SetValue(ambientLight);

            GraphicsDevice.Textures[GLOW_SLOT] = glow;
            GraphicsDevice.Textures[LIGHT_SLOT] = lights;
            GraphicsDevice.SamplerStates[GLOW_SLOT] = SamplerState.LinearClamp;
            GraphicsDevice.SamplerStates[LIGHT_SLOT] = SamplerState.LinearClamp;

            DrawPass(batcher, TechniqueName(look), source, destination, sampler);

            // Both are render targets again next frame.
            GraphicsDevice.Textures[GLOW_SLOT] = null;
            GraphicsDevice.Textures[LIGHT_SLOT] = null;
        }

        private static string TechniqueName(WorldLook look) => look switch
        {
            WorldLook.Cinematic => "Cinematic",
            WorldLook.DarkFantasy => "DarkFantasy",
            WorldLook.CrispHD => "CrispHD",
            _ => throw new ArgumentOutOfRangeException(nameof(look))
        };

        private void DrawTo(UltimaBatcher2D batcher, string technique, Texture2D source, RenderTarget2D target)
        {
            GraphicsDevice.SetRenderTarget(target);
            DrawPass(batcher, technique, source, target.Bounds, SamplerState.LinearClamp);
        }

        private void DrawPass(UltimaBatcher2D batcher, string technique, Texture2D source, Rectangle destination, SamplerState sampler)
        {
            Viewport viewport = GraphicsDevice.Viewport;

            CurrentTechnique = Techniques[technique];
            _matrixTransform.SetValue(
                Matrix.CreateOrthographicOffCenter(0f, viewport.Width, viewport.Height, 0f, short.MinValue, short.MaxValue)
            );
            _sourceTexel.SetValue(new Vector2(1f / source.Width, 1f / source.Height));

            batcher.Begin(this);
            batcher.SetSampler(sampler);
            batcher.Draw(source, destination, Vector3.UnitZ, 0f);
            batcher.End();
        }
    }
}

namespace RuneUO.Renderer
{
    public partial class Resources
    {
        [FileEmbed.FileEmbed("shaders/WorldLook.fxc")]
        public static partial System.ReadOnlySpan<byte> GetWorldLookShader();
    }
}
