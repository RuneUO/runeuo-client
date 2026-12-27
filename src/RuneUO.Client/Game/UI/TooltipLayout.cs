// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.Assets;
using RuneUO.Renderer;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;

namespace RuneUO.Game.UI
{
    /// <summary>Texts, separators and icon of a tooltip, already placed. Coordinates are unscaled.</summary>
    internal sealed class TooltipLayout
    {
        public const int ICON_SIZE = 44;
        public const int PADDING = 9;

        private const int MIN_WIDTH = 150;
        private const int MAX_WIDTH = 300;
        private const int MAX_MEASURE = 4096;
        private const int COLUMN_GAP = 18;
        private const int SECTION_GAP = 9;
        private const int TEXT_MARGIN = 4; // empty space RenderedText adds around each text

        private readonly List<(RenderedText Text, Point Position)> _texts = new();
        private readonly List<int> _separators = new();
        private readonly Dictionary<string, int> _widths = new();
        private readonly byte _font;
        private readonly ushort _hue;

        public TooltipLayout(TooltipContent content, byte font, ushort hue, bool hasIcon, int maxWidth)
        {
            _font = font;
            _hue = hue;

            int width = MeasureWidth(content, hasIcon, maxWidth > 0 ? maxWidth : MAX_WIDTH);
            int y = PADDING;

            if (content.Title != null)
            {
                y = PlaceHeader(content, hasIcon, width, y);
                HeaderHeight = y;
            }

            bool isFirst = true;

            foreach ((TooltipSection section, List<TooltipRow> rows) in content.Sections)
            {
                if (section == TooltipSection.Header)
                {
                    continue;
                }

                if (!isFirst)
                {
                    _separators.Add(y + SECTION_GAP / 2);
                }

                if (!isFirst || content.Title != null)
                {
                    y += SECTION_GAP;
                }

                isFirst = false;

                foreach (TooltipRow row in rows)
                {
                    y += PlaceRow(row, PADDING, y, width);
                }
            }

            Width = width + PADDING * 2;
            Height = isFirst ? y : y + PADDING - TEXT_MARGIN;
        }

        public int Width { get; }
        public int Height { get; }
        public int HeaderHeight { get; }

        public void DrawTexts(UltimaBatcher2D batcher, int x, int y, float zoom)
        {
            foreach ((RenderedText text, Point position) in _texts)
            {
                text.Draw(batcher, x + (int) (position.X * zoom), y + (int) (position.Y * zoom), 0f, 1f, 0, zoom);
            }
        }

        public void DrawSeparators(UltimaBatcher2D batcher, int x, int y, float zoom, Vector3 hue)
        {
            foreach (int separator in _separators)
            {
                Rectangle line = new Rectangle
                (
                    x + (int) (PADDING * zoom),
                    y + (int) (separator * zoom),
                    (int) ((Width - PADDING * 2) * zoom),
                    1
                );

                batcher.Draw(SolidColorTextureCache.GetTexture(Color.White), line, hue, 0f);
            }
        }

        public void Destroy()
        {
            foreach ((RenderedText text, _) in _texts)
            {
                text.Destroy();
            }

            _texts.Clear();
        }

        private int MeasureWidth(TooltipContent content, bool hasIcon, int maxWidth)
        {
            int indent = hasIcon ? ICON_SIZE + PADDING : 0;
            int width = content.Title == null ? 0 : Math.Max(MIN_WIDTH, indent + MeasureText(content.Title, FontStyle.Solid));

            foreach ((TooltipSection section, List<TooltipRow> rows) in content.Sections)
            {
                foreach (TooltipRow row in rows)
                {
                    int rowWidth = Measure(row.Label);

                    if (row.Value != null)
                    {
                        rowWidth += COLUMN_GAP + Measure(row.Value);
                    }

                    width = Math.Max(width, section == TooltipSection.Header ? indent + rowWidth : rowWidth);
                }
            }

            return Math.Min(width, maxWidth);
        }

        private int PlaceHeader(TooltipContent content, bool hasIcon, int width, int y)
        {
            int x = PADDING;
            int bottom = y;

            if (hasIcon)
            {
                x += ICON_SIZE + PADDING;
                width -= ICON_SIZE + PADDING;
                bottom += ICON_SIZE;
            }

            y += Place(Create(content.Title, content.Accent, width, FontStyle.Solid), x, y);

            if (content.Sections.TryGetValue(TooltipSection.Header, out List<TooltipRow> rows))
            {
                foreach (TooltipRow row in rows)
                {
                    y += PlaceRow(row, x, y, width);
                }
            }

            return Math.Max(y, bottom) + PADDING - TEXT_MARGIN;
        }

        private int PlaceRow(TooltipRow row, int x, int y, int width)
        {
            if (row.Value == null)
            {
                return Place(Create(row.Label, row.LabelColor, width), x, y);
            }

            int valueWidth = Measure(row.Value);
            int labelWidth = width - valueWidth - COLUMN_GAP;

            if (labelWidth < Measure(row.Label))
            {
                return Place(Create($"{row.Label}: {row.Value}", row.LabelColor, width), x, y);
            }

            Place(Create(row.Value, row.ValueColor, valueWidth), x + width - valueWidth + TEXT_MARGIN, y);

            return Place(Create(row.Label, row.LabelColor, labelWidth), x, y);
        }

        private int Place(RenderedText text, int x, int y)
        {
            _texts.Add((text, new Point(x, y)));

            return Math.Max(0, text.Height - TEXT_MARGIN);
        }

        private int Measure(string text)
        {
            if (!_widths.TryGetValue(text, out int width))
            {
                _widths[text] = width = MeasureText(text, FontStyle.None);
            }

            return width;
        }

        private int MeasureText(string text, FontStyle style)
        {
            FontsLoader fonts = Client.Game.UO.FileManager.Fonts;

            fonts.SetUseHTML(true);
            int width = fonts.GetWidthExUnicode(_font, text, MAX_MEASURE, TEXT_ALIGN_TYPE.TS_LEFT, (ushort) (FontStyle.BlackBorder | style));
            fonts.SetUseHTML(false);

            return width;
        }

        private RenderedText Create(string text, uint color, int maxWidth, FontStyle style = FontStyle.None)
        {
            // Labels step back behind the values unless the player picked a hue for them.
            if (color == TooltipColors.Text && _hue == 0xFFFF)
            {
                color = TooltipColors.Label;
            }

            RenderedText rendered = RenderedText.Create
            (
                null,
                _hue,
                _font,
                style: FontStyle.BlackBorder | style,
                maxWidth: maxWidth,
                cell: 5,
                isHTML: true
            );

            rendered.HTMLColor = ToHtmlColor(color);
            rendered.Text = text;

            return rendered;
        }

        // The HTML renderer keeps its colors as BGRA.
        private static uint ToHtmlColor(uint rgba) =>
            (rgba & 0x00FF00FF) | ((rgba & 0xFF000000) >> 16) | ((rgba & 0x0000FF00) << 16);
    }
}
