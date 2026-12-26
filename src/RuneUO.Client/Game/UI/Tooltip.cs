// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.Configuration;
using RuneUO.Game.Data;
using RuneUO.Game.GameObjects;
using RuneUO.Game.Managers;
using RuneUO.Renderer;
using Microsoft.Xna.Framework;
using System;

namespace RuneUO.Game.UI
{
    internal class Tooltip
    {
        private const int CURSOR_OFFSET = 24;
        private const int DEFAULT_DELAY = 250;

        private static readonly Color _background = new Color(12, 13, 17);

        private readonly World _world;
        private TooltipContent _content;
        private TooltipLayout _layout;
        private uint _revision;
        private uint _showTime;
        private int _maxWidth;

        public Tooltip(World world) => _world = world;

        /// <summary>Plain text shown, null when the tooltip describes a game object.</summary>
        public string Text { get; private set; }

        public bool IsEmpty => _content == null;

        public uint Serial { get; private set; }

        public void SetGameObject(uint serial)
        {
            if (serial == Serial)
            {
                return;
            }

            Clear();
            Serial = serial;
            ReadProperties();
            StartDelay();
        }

        public void SetText(string text, int maxWidth = 0)
        {
            if (ProfileManager.CurrentProfile != null && !ProfileManager.CurrentProfile.UseTooltip)
            {
                return;
            }

            Clear();
            Text = text;
            _maxWidth = maxWidth;
            _content = string.IsNullOrEmpty(text) ? null : TooltipContent.FromText(text);
            StartDelay();
        }

        public void Clear()
        {
            Serial = 0;
            Text = null;
            _revision = 0;
            _maxWidth = 0;
            SetContent(null);
        }

        public bool Draw(UltimaBatcher2D batcher, Point cursor)
        {
            if (SerialHelper.IsValid(Serial) && _world.OPL.TryGetRevision(Serial, out uint revision) && revision != _revision)
            {
                ReadProperties();
            }

            if (_content == null || _showTime > Time.Ticks)
            {
                return false;
            }

            Profile profile = ProfileManager.CurrentProfile;
            byte font = profile?.TooltipFont ?? 1;
            ushort hue = profile?.TooltipTextHue ?? 0xFFFF;
            float alpha = (profile?.TooltipBackgroundOpacity ?? 70) / 100f;
            float zoom = (profile?.TooltipDisplayZoom ?? 100) / 100f;

            Item icon = GetIconItem();

            if (_layout == null || _layout.IsStale(font, hue))
            {
                _layout?.Destroy();
                _layout = new TooltipLayout(_content, font, hue, icon != null, _maxWidth);
            }

            Rectangle bounds = GetBounds(cursor, (int) (_layout.Width * zoom), (int) (_layout.Height * zoom));

            DrawPanel(batcher, bounds, zoom, alpha);

            if (icon != null)
            {
                DrawIcon(batcher, icon, bounds, zoom);
            }

            _layout.DrawTexts(batcher, bounds.X, bounds.Y, zoom);

            return true;
        }

        private void DrawPanel(UltimaBatcher2D batcher, Rectangle bounds, float zoom, float alpha)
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

        private void DrawIcon(UltimaBatcher2D batcher, Item item, Rectangle bounds, float zoom)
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

            ushort graphic = item.DisplayedGraphic;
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
                ShaderHueTranslator.GetHueVector(item.Hue, item.ItemData.IsPartialHue, 1f),
                0f
            );
        }

        private Item GetIconItem()
        {
            Item item = SerialHelper.IsItem(Serial) ? _world.Items.Get(Serial) : null;

            return item == null || item.IsMulti || item.IsCorpse ? null : item;
        }

        // Opens above the cursor when it does not fit below.
        private static Rectangle GetBounds(Point cursor, int width, int height)
        {
            Rectangle screen = Client.Game.ClientBounds;
            int y = cursor.Y + CURSOR_OFFSET;

            if (y + height >= screen.Height && cursor.Y - height > 0)
            {
                y = cursor.Y - height - 4;
            }

            return new Rectangle
            (
                Math.Max(0, Math.Min(cursor.X, screen.Width - width - 1)),
                Math.Max(0, Math.Min(y, screen.Height - height - 1)),
                width,
                height
            );
        }

        private void ReadProperties()
        {
            _world.OPL.TryGetRevision(Serial, out _revision);

            uint? accent = null;

            if (SerialHelper.IsMobile(Serial))
            {
                NotorietyFlag notoriety = _world.Mobiles.Get(Serial)?.NotorietyFlag ?? NotorietyFlag.Unknown;
                accent = Notoriety.GetTooltipColor(notoriety);
            }

            SetContent
            (
                TooltipContent.FromProperties
                (
                    _world.OPL.GetProperties(Serial),
                    cliloc => Client.Game.UO.FileManager.Clilocs.GetString(cliloc),
                    _world.Player?.Strength ?? 0,
                    accent
                )
            );
        }

        private void SetContent(TooltipContent content)
        {
            _content = content;
            _layout?.Destroy();
            _layout = null;
        }

        private void StartDelay()
        {
            _showTime = (uint) (Time.Ticks + (ProfileManager.CurrentProfile?.TooltipDelayBeforeDisplay ?? DEFAULT_DELAY));
        }

        private static Vector3 Hue(float alpha) => ShaderHueTranslator.GetHueVector(0, false, alpha);

        private static Color ToColor(uint rgba) => new Color((byte) (rgba >> 24), (byte) (rgba >> 16), (byte) (rgba >> 8));
    }
}
