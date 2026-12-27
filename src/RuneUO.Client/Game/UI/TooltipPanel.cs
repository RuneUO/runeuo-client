// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.Game.GameObjects;
using RuneUO.Renderer;
using Microsoft.Xna.Framework;
using System;

namespace RuneUO.Game.UI
{
    /// <summary>A framed box with the content of one tooltip.</summary>
    internal sealed class TooltipPanel
    {
        private static readonly Color _background = new Color(12, 13, 17);

        private readonly TooltipContent _content;
        private readonly Item _icon;
        private readonly TooltipLayout _layout;

        /// <param name="item">Item whose art is shown in the header, if any.</param>
        public TooltipPanel(TooltipContent content, Item item, byte font, ushort hue, int maxWidth = 0)
        {
            _content = content;
            _icon = item == null || item.IsMulti || item.IsCorpse ? null : item;
            _layout = new TooltipLayout(content, font, hue, _icon != null, maxWidth);
        }

        public int Width => _layout.Width;
        public int Height => _layout.Height;

        public void Destroy() => _layout.Destroy();

        public void Draw(UltimaBatcher2D batcher, int x, int y, float zoom, float alpha)
        {
            Rectangle bounds = new Rectangle(x, y, (int) (Width * zoom), (int) (Height * zoom));

            DrawFrame(batcher, bounds, zoom, alpha);

            if (_icon != null)
            {
                DrawIcon(batcher, bounds, zoom);
            }

            _layout.DrawTexts(batcher, x, y, zoom);
        }

        private void DrawFrame(UltimaBatcher2D batcher, Rectangle bounds, float zoom, float alpha)
        {
            Color accent = ToColor(_content.Accent);

            batcher.Draw(SolidColorTextureCache.GetTexture(_background), bounds, Hue(alpha), 0f);

            if (_layout.HeaderHeight > 0)
            {
                Rectangle header = new Rectangle(bounds.X, bounds.Y, bounds.Width, (int) (_layout.HeaderHeight * zoom));
                batcher.Draw(SolidColorTextureCache.GetTexture(accent), header, Hue(0.16f * alpha), 0f);
            }

            _layout.DrawSeparators(batcher, bounds.X, bounds.Y, zoom, Hue(0.16f));

            batcher.DrawRectangle(SolidColorTextureCache.GetTexture(accent), bounds.X, bounds.Y, bounds.Width, bounds.Height, Hue(0.75f), 0f);
        }

        private void DrawIcon(UltimaBatcher2D batcher, Rectangle bounds, float zoom)
        {
            int size = (int) (TooltipLayout.ICON_SIZE * zoom);
            int offset = (int) (TooltipLayout.PADDING * zoom);
            Rectangle slot = new Rectangle(bounds.X + offset, bounds.Y + offset, size, size);

            batcher.Draw(SolidColorTextureCache.GetTexture(Color.Black), slot, Hue(0.45f), 0f);

            batcher.DrawRectangle
            (
                SolidColorTextureCache.GetTexture(ToColor(_content.Accent)),
                slot.X, slot.Y, slot.Width, slot.Height,
                Hue(0.5f), 0f
            );

            ushort graphic = _icon.DisplayedGraphic;
            ref readonly SpriteInfo sprite = ref Client.Game.UO.Arts.GetArt(graphic);

            if (sprite.Texture == null)
            {
                return;
            }

            Rectangle art = Client.Game.UO.Arts.GetRealArtBounds(graphic);
            int available = size - 6;
            float scale = Math.Min(zoom, (float) available / Math.Max(1, Math.Max(art.Width, art.Height)));
            int width = (int) (art.Width * scale);
            int height = (int) (art.Height * scale);

            batcher.Draw
            (
                sprite.Texture,
                new Rectangle(slot.X + (size - width) / 2, slot.Y + (size - height) / 2, width, height),
                new Rectangle(sprite.UV.X + art.X, sprite.UV.Y + art.Y, art.Width, art.Height),
                ShaderHueTranslator.GetHueVector(_icon.Hue, _icon.ItemData.IsPartialHue, 1f),
                0f
            );
        }

        private static Vector3 Hue(float alpha) => ShaderHueTranslator.GetHueVector(0, false, alpha);

        private static Color ToColor(uint rgba) => new Color((byte) (rgba >> 24), (byte) (rgba >> 16), (byte) (rgba >> 8));
    }
}
