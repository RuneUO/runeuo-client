using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using RuneUO.Renderer.Effects;
using System;


namespace RuneUO.Renderer
{
    public class RenderTargets : IDisposable
    {
        private RenderTarget2D _uiRenderTarget;
        private RenderTarget2D _lightRenderTarget;
        private RenderTarget2D _worldRenderTarget;
        private RenderTarget2D _litWorldRenderTarget;
        private RenderTarget2D _glowRenderTarget;
        private RenderTarget2D _glowScratchRenderTarget;

        private Rectangle _gameWindowOnScreen;
        private Rectangle _gameWindowAfterDPI;
        private Rectangle _gameWorldSceneOnScreen;
        private Rectangle _gameWorldSceneAfterDPI;

        private Func<Vector3> _lightsHue;
        private Func<BlendState> _lightsBlendState;

        private Texture2D _background;
        private SamplerState _defaultSamplerState;
        private WorldSmoothingEffect _worldSmoothingEffect;
        private WorldLookEffect _worldLookEffect;

        public RenderTarget2D UiRenderTarget { get => _uiRenderTarget; }
        public RenderTarget2D LightRenderTarget { get => _lightRenderTarget; }
        public RenderTarget2D WorldRenderTarget { get => _worldRenderTarget; }
        public float AmbientLight { get; set; }

        public void SetLightsConfiguration(Func<BlendState> lightsBlendState, Func<Vector3> lightsHue)
        {
            _lightsBlendState = lightsBlendState;
            _lightsHue = lightsHue;
        }

        public void EnsureSizes(GraphicsDevice graphicsDevice, Rectangle gameWindowOnScreen, Rectangle gameWorldSceneAfterDPI, float dpiScale)
        {
            _gameWindowOnScreen = gameWindowOnScreen;
            _gameWindowAfterDPI = ScaleRectangle(gameWindowOnScreen, dpiScale);
            _gameWorldSceneOnScreen = ScaleRectangle(gameWorldSceneAfterDPI, 1/dpiScale);
            _gameWorldSceneAfterDPI = gameWorldSceneAfterDPI;

            EnsureSize(graphicsDevice, ref _uiRenderTarget, _gameWindowAfterDPI.Width, _gameWindowAfterDPI.Height);
            EnsureSize(graphicsDevice, ref _lightRenderTarget, _gameWorldSceneAfterDPI.Width, _gameWorldSceneAfterDPI.Height);
            EnsureSize(graphicsDevice, ref _worldRenderTarget, _gameWorldSceneAfterDPI.Width, _gameWorldSceneAfterDPI.Height);

            if (dpiScale == Math.Floor(dpiScale))
            {
                // Use PointClamp for integer DPI scaling to avoid blurriness
                _defaultSamplerState = SamplerState.PointClamp;
            }
            else
            {
                // Use LinearClamp for non-integer DPI scaling for smoother results
                _defaultSamplerState = SamplerState.LinearClamp;
            }
        }

        private static Rectangle ScaleRectangle(Rectangle gameWindowOnScreen, float dpiScale) => new(
                (int)(gameWindowOnScreen.X / dpiScale),
                (int)(gameWindowOnScreen.Y / dpiScale),
                (int)(gameWindowOnScreen.Width / dpiScale),
                (int)(gameWindowOnScreen.Height / dpiScale)
            );

        private static void EnsureSize(GraphicsDevice graphicsDevice, ref RenderTarget2D renderTarget, int width, int height)
        {
            if (width <= 0 || height <= 0)
                return;

            if (renderTarget == null || renderTarget.IsDisposed || renderTarget.Width != width || renderTarget.Height != height)
            {
                renderTarget?.Dispose();

                PresentationParameters pp = graphicsDevice.PresentationParameters;

                renderTarget = new RenderTarget2D(
                    graphicsDevice,
                    width,
                    height,
                    false,
                    pp.BackBufferFormat,
                    pp.DepthStencilFormat,
                    pp.MultiSampleCount,
                    pp.RenderTargetUsage
                    );
            }
        }

        public void InitializeBackground(Texture2D background)
        {
            _background = background ?? throw new ArgumentNullException(nameof(background));
        }

        public void Draw(UltimaBatcher2D batcher, bool smoothWorldTextures = false, WorldLook look = WorldLook.None)
        {
            if (look != WorldLook.None)
            {
                RenderLitWorld(batcher, smoothWorldTextures);
            }

            batcher.Begin();
            batcher.GraphicsDevice.Clear(ClearOptions.Target, Color.Black, 0f, 0);

            var rect = new Rectangle(
                0,
                0,
                _gameWindowOnScreen.Width,
                _gameWindowOnScreen.Height
            );
            batcher.DrawTiled(
                _background,
                rect,
                _background.Bounds,
                new Vector3(0, 0, 0.1f),
                0f
            );
            batcher.End();

            if (look != WorldLook.None)
            {
                _worldLookEffect.Draw(
                    batcher,
                    look,
                    _litWorldRenderTarget,
                    _glowRenderTarget,
                    LightRenderTarget,
                    AmbientLight,
                    _gameWorldSceneOnScreen,
                    _defaultSamplerState
                );
            }
            else
            {
                DrawLitWorld(batcher, _gameWorldSceneOnScreen, _defaultSamplerState, smoothWorldTextures);
            }

            batcher.Begin();
            batcher.SetSampler(_defaultSamplerState);

            // Draw UI at original window size (render target is DPI-scaled but destination is not)
            batcher.Draw(
                UiRenderTarget,
                _gameWindowOnScreen,
                Vector3.UnitZ,
                0f
            );
            
            // Reset sampler to default
            batcher.SetSampler(null);
            batcher.End();
        }

        private void DrawLitWorld(UltimaBatcher2D batcher, Rectangle destination, SamplerState sampler, bool smoothWorldTextures)
        {
            if (smoothWorldTextures)
            {
                _worldSmoothingEffect ??= new WorldSmoothingEffect(batcher.GraphicsDevice);
                _worldSmoothingEffect.Prepare(batcher.GraphicsDevice.Viewport, WorldRenderTarget);
            }

            batcher.Begin(smoothWorldTextures ? _worldSmoothingEffect : null);
            batcher.SetSampler(sampler);

            batcher.Draw(
                WorldRenderTarget,
                destination,
                Vector3.UnitZ,
                0f
            );

            batcher.End();

            // draw lights
            batcher.Begin();
            batcher.SetBlendState(_lightsBlendState?.Invoke());

            batcher.Draw(
                LightRenderTarget,
                destination,
                _lightsHue?.Invoke() ?? Vector3.Up,
                0f
            );

            batcher.SetBlendState(null);
            batcher.End();
        }

        private void RenderLitWorld(UltimaBatcher2D batcher, bool smoothWorldTextures)
        {
            GraphicsDevice device = batcher.GraphicsDevice;
            int width = WorldRenderTarget.Width;
            int height = WorldRenderTarget.Height;
            int glowWidth = Math.Max(1, width / 4);
            int glowHeight = Math.Max(1, height / 4);

            EnsureSize(device, ref _litWorldRenderTarget, width, height);
            EnsureSize(device, ref _glowRenderTarget, glowWidth, glowHeight);
            EnsureSize(device, ref _glowScratchRenderTarget, glowWidth, glowHeight);

            device.SetRenderTarget(_litWorldRenderTarget);
            device.Clear(ClearOptions.Target, Color.Black, 0f, 0);
            DrawLitWorld(batcher, _litWorldRenderTarget.Bounds, SamplerState.PointClamp, smoothWorldTextures);

            _worldLookEffect ??= new WorldLookEffect(device);
            _worldLookEffect.RenderGlow(batcher, _litWorldRenderTarget, _glowRenderTarget, _glowScratchRenderTarget);

            device.SetRenderTarget(null);
        }

        public void Dispose()
        {
            _worldSmoothingEffect?.Dispose();
            _worldLookEffect?.Dispose();
            _litWorldRenderTarget?.Dispose();
            _glowRenderTarget?.Dispose();
            _glowScratchRenderTarget?.Dispose();
            _worldRenderTarget?.Dispose();
            _lightRenderTarget?.Dispose();
            _uiRenderTarget?.Dispose();
            _background?.Dispose();
        }
    }
}
