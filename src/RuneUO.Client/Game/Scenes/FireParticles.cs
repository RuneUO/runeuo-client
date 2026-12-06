// SPDX-License-Identifier: BSD-2-Clause

using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using RuneUO.Renderer;

namespace RuneUO.Game.Scenes
{
    // Cosmetic sprites, deliberately drawn into the world before the normal light/UI passes.
    internal sealed class FireParticles : IDisposable
    {
        private const int MaxSources = 64;
        private const int SmokeSize = 9;
        private const uint Loop = 6000;
        private static readonly Rectangle Smoke = new(0, 0, SmokeSize, SmokeSize);
        private static readonly Rectangle HotSpark = new(10, 0, 1, 1);
        private static readonly Rectangle Ember = new(12, 0, 1, 1);
        private Texture2D _atlas;
        private readonly Emitter[] _emitters = new Emitter[MaxSources];
        private int _sources;

        private readonly record struct Emitter(int X, int Y, uint Seed, float Alpha, float Depth, bool Torch)
            : IComparable<Emitter>
        {
            public int CompareTo(Emitter other) => Depth.CompareTo(other.Depth);
        }
        public bool Enabled { get; set; }

        public void BeginFrame() => _sources = 0;

        public static bool GetSource(ushort id, out Point anchor, out bool torch)
        {
            torch = true;
            if (id is >= 0x0A07 and <= 0x0A09)
                anchor = new Point(29, 13);
            else if (id is >= 0x0A0C and <= 0x0A0E)
                anchor = new Point(16, 13);
            else if (IsHeldTorch(id))
                anchor = new Point(22, 14);
            else
            {
                torch = false;
                if (id is >= 0x0DE3 and <= 0x0DE8)
                    anchor = new Point(23, 12);
                else if (id is >= 0x19AB and <= 0x19B6)
                    anchor = new Point(23, 10);
                else
                {
                    anchor = default;
                    return false;
                }
            }

            return true;
        }

        public void Queue(ushort id, int x, int y, uint seed, float alpha, float depth)
        {
            if (!Enabled || alpha <= 0f || _sources >= MaxSources || !GetSource(id, out var anchor, out var torch))
                return;

            _emitters[_sources++] = new Emitter(x + anchor.X, y + anchor.Y, seed, alpha, depth, torch);
        }

        public static bool IsHeldTorch(ushort id) => id is >= 0x0A12 and <= 0x0A14;

        public void QueueHeldTorch(ushort id, int x, int y, uint seed, float alpha, float depth)
        {
            if (Enabled && alpha > 0f && _sources < MaxSources && IsHeldTorch(id))
                _emitters[_sources++] = new Emitter(x, y, seed, alpha, depth, true);
        }

        public void Draw(UltimaBatcher2D batch, uint time)
        {
            if (_sources == 0)
                return;

            _atlas ??= CreateAtlas(batch.GraphicsDevice);
            Array.Sort(_emitters, 0, _sources);
            time %= Loop;

            // Respect the already-drawn world depth, without translucent smoke writing to it.
            batch.SetStencil(DepthStencilState.DepthRead);
            for (int i = 0; i < _sources; ++i)
                DrawEmitter(batch, _emitters[i], time);
            batch.SetStencil(DepthStencilState.Default);
        }

        private void DrawEmitter(UltimaBatcher2D batch, Emitter emitter, uint time)
        {
            var (x, y, seed, alpha, depth, torch) = emitter;
            int smokeCount = torch ? 4 : 7;
            int sparkCount = torch ? 4 : 8;

            for (int i = 0; i < smokeCount; ++i)
            {
                uint hash = Mix(seed + (uint)i * 3793U);
                float t = Phase(time, hash, 3000);
                float opacity = MathF.Min(t * 9f, 1f) * (1f - t) * 0.51f * alpha;
                float drift = (Unit(hash >> 8) - 0.36f) * (torch ? 14f : 20f);
                int size = 5 + (int)(t * (torch ? 9f : 13f));
                int sx = x + (int)((2.5f + drift * t) * t + (Unit(hash >> 16) - 0.5f) * (torch ? 4f : 10f));
                int sy = y - 2 - (int)(t * (torch ? 32f : 44f));
                batch.Draw(_atlas, new Rectangle(sx - size / 2, sy - size / 2, size, size), Smoke,
                    new Vector3(0, 0, opacity), 0, Vector2.Zero, SpriteEffects.None, depth);
            }

            for (int i = 0; i < sparkCount; ++i)
            {
                uint hash = Mix(seed + (uint)i * 6197U + 0x2BADU);
                float t = Phase(time, hash, i % 2 == 0 ? 1200U : 1500U);
                if (t > 0.68f)
                    continue;

                float opacity = MathF.Min(t * 18f, 1f) * (1f - t) * alpha;
                float v = Unit(hash >> 11);
                float drift = (v - 0.4f) * (torch ? 23f : 33f);
                int sx = x + (int)(t * drift + (Unit(hash >> 19) - 0.5f) * (torch ? 5f : 12f));
                int sy = y - (int)((torch ? 31f : 43f) * t + v * 3f);
                var color = t < 0.29f ? HotSpark : Ember;
                int height = i % 3 == 0 && t < 0.45f ? 2 : 1;
                batch.Draw(_atlas, new Rectangle(sx, sy, 1, height), color,
                    new Vector3(0, 0, opacity), 0, Vector2.Zero, SpriteEffects.None, depth);
            }
        }

        private static uint Mix(uint x)
        {
            x ^= x >> 16;
            x = unchecked(x * 0x7FEB352DU);
            x ^= x >> 15;
            x = unchecked(x * 0x846CA68BU);
            return x ^ (x >> 16);
        }

        private static float Unit(uint bits) => (bits & 255) / 255f;
        private static float Phase(uint time, uint seed, uint period) => ((time + seed % period) % period) / (float)period;

        private static Texture2D CreateAtlas(GraphicsDevice device)
        {
            const int width = 13;
            var pixels = new Color[width * SmokeSize];

            // A stepped plume, not a bright bloom or a softened copy of the flame.
            for (int y = 0; y < SmokeSize; ++y)
            for (int x = 0; x < SmokeSize; ++x)
            {
                float dx = (x - 4f) * 1.03f, dy = y - 4f;
                float distance = MathF.Sqrt(dx * dx + dy * dy);
                float a = distance < 1.7f ? 0.90f : distance < 2.8f ? 0.62f : distance < 3.8f ? 0.28f : 0f;
                if ((x + 2 * y) % 5 == 0)
                    a *= 0.75f;
                pixels[y * width + x] = Color.FromNonPremultiplied(150, 143, 133, (int)(a * 255));
            }

            pixels[HotSpark.X] = new Color(255, 213, 122);
            pixels[Ember.X] = new Color(239, 110, 37);

            var atlas = new Texture2D(device, width, SmokeSize);
            atlas.SetData(pixels);
            return atlas;
        }

        public void Dispose() => _atlas?.Dispose();
    }
}
