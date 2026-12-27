// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.Assets;
using RuneUO.Configuration;
using RuneUO.Game.Data;
using RuneUO.Game.GameObjects;
using RuneUO.Game.Managers;
using RuneUO.Renderer;
using RuneUO.Utility;
using Microsoft.Xna.Framework;
using System;
using System.Linq;

namespace RuneUO.Game.UI
{
    /// <summary>The original tooltip: every line centered in a black box.</summary>
    internal sealed class ClassicTooltip : ITooltipView
    {
        private const int CURSOR_OFFSET = 24;
        private const int MAX_WIDTH = 600;

        private readonly string _html;
        private readonly int _maxWidth;
        private readonly string _text;
        private RenderedText _renderedText;

        public ClassicTooltip(string text, int maxWidth) : this(text, text, maxWidth) { }

        private ClassicTooltip(string text, string html, int maxWidth)
        {
            _text = text;
            _html = html;
            _maxWidth = maxWidth;
        }

        public static ClassicTooltip FromObject(World world, uint serial, ObjectProperty[] properties)
        {
            string name = properties[0].Text;
            string color = null;

            if (SerialHelper.IsItem(serial))
            {
                color = "<basefont color=\"yellow\">";
            }
            else if (world.Mobiles.Get(serial) is Mobile mobile)
            {
                color = Notoriety.GetHTMLHue(mobile.NotorietyFlag);
            }

            int strength = world.Player?.Strength ?? 0;
            string data = string.Concat(properties.Skip(1).Select(property => '\n' + Colorize(property, strength)));
            string html = color == null ? name : $"{color}{name}<basefont color=\"#FFFFFFFF\">";

            return new ClassicTooltip(name + data, html + data, 0);
        }

        public bool Draw(UltimaBatcher2D batcher, Point cursor)
        {
            Profile profile = ProfileManager.CurrentProfile;
            byte font = profile?.TooltipFont ?? 1;
            ushort hue = profile?.TooltipTextHue ?? 0xFFFF;
            float alpha = (profile?.TooltipBackgroundOpacity ?? 70) / 100f;
            float zoom = (profile?.TooltipDisplayZoom ?? 100) / 100f;

            if (_renderedText == null || _renderedText.Font != font || _renderedText.Hue != hue)
            {
                _renderedText?.Destroy();
                _renderedText = CreateText(font, hue);
            }

            if (!_renderedText.HasContent)
            {
                return false;
            }

            int width = _renderedText.Width + 8;
            int height = _renderedText.Height + 8;
            Rectangle screen = Client.Game.ClientBounds;
            int x = Math.Max(0, Math.Min(cursor.X, screen.Width - width));
            int y = Math.Max(0, Math.Min(cursor.Y + CURSOR_OFFSET, screen.Height - height));

            Rectangle box = new Rectangle(x - 4, y - 2, (int) (width * zoom), (int) (height * zoom));
            Vector3 hueVector = ShaderHueTranslator.GetHueVector(0, false, alpha);

            batcher.Draw(SolidColorTextureCache.GetTexture(Color.Black), box, hueVector, 0f);
            batcher.DrawRectangle(SolidColorTextureCache.GetTexture(Color.Gray), box.X, box.Y, box.Width, box.Height, hueVector, 0f);

            _renderedText.Draw(batcher, x + 3, y + 3, 0f, 1f, 0, zoom);

            return true;
        }

        public void Destroy()
        {
            _renderedText?.Destroy();
            _renderedText = null;
        }

        private RenderedText CreateText(byte font, ushort hue)
        {
            return RenderedText.Create
            (
                _html,
                hue,
                font,
                style: FontStyle.BlackBorder,
                align: TEXT_ALIGN_TYPE.TS_CENTER,
                maxWidth: _maxWidth > 0 ? _maxWidth : MeasureWidth(font),
                cell: 5,
                isHTML: true,
                recalculateWidthByInfo: true
            );
        }

        private int MeasureWidth(byte font)
        {
            FontsLoader fonts = Client.Game.UO.FileManager.Fonts;

            fonts.SetUseHTML(true);
            fonts.RecalculateWidthByInfo = true;

            int width = Math.Min(MAX_WIDTH, fonts.GetWidthUnicode(font, _text));
            width = fonts.GetWidthExUnicode(font, _text, width, TEXT_ALIGN_TYPE.TS_CENTER, (ushort) FontStyle.BlackBorder);

            fonts.RecalculateWidthByInfo = false;
            fonts.SetUseHTML(false);

            return Math.Min(MAX_WIDTH, width);
        }

        private static string Colorize(ObjectProperty property, int strength)
        {
            string color = property.Cliloc switch
            {
                1080418 when Client.Game.UO.Version >= ClientVersion.CV_60143 => "#40a4fe",
                1061170 when int.TryParse(property.Argument, out int required) && strength < required => "#FF0000",
                1062613 => "#FFCC33",
                1159561 => "#b66dff",
                _ => null
            };

            return color == null ? property.Text : $"<basefont color={color}>{property.Text}</basefont>";
        }
    }
}
