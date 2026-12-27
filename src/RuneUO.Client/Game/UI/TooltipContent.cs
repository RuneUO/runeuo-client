// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.Game.Managers;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RuneUO.Game.UI
{
    /// <summary>Blocks of a tooltip, in the order they are drawn.</summary>
    internal enum TooltipSection
    {
        Header,
        Stats,
        Attributes,
        Details,
        Set,
        Requirements,
        Footer
    }

    /// <summary>A tooltip line. With a value, the label sits on the left and the value on the right.</summary>
    internal readonly record struct TooltipRow(string Label, string Value, uint LabelColor, uint ValueColor, int Cliloc = 0);

    /// <summary>What a tooltip says, independent of how it is drawn. Colors are RGBA.</summary>
    internal sealed class TooltipContent
    {
        private const int GENERIC_PAIR_FIRST = 1060658;
        private const int GENERIC_PAIR_LAST = 1060663;
        private const int STRENGTH_REQUIREMENT = 1061170;

        private readonly SortedDictionary<TooltipSection, List<TooltipRow>> _sections = new();

        private TooltipContent(string title, uint accent)
        {
            Title = title;
            Accent = accent;
        }

        public string Title { get; }
        public uint Accent { get; }
        public IReadOnlyDictionary<TooltipSection, List<TooltipRow>> Sections => _sections;

        public static TooltipContent FromText(string text)
        {
            var content = new TooltipContent(null, TooltipColors.Neutral);
            content.Add(TooltipSection.Details, new TooltipRow(text, null, TooltipColors.Text, TooltipColors.Text));

            return content;
        }

        /// <summary>What the player would gain and lose by swapping the equipped item; null when nothing changes.</summary>
        public static TooltipContent FromComparison(string title, TooltipContent item, TooltipContent equipped)
        {
            List<TooltipRow> changes = TooltipComparison.Compare(item, equipped);

            if (changes.Count == 0)
            {
                return null;
            }

            var content = new TooltipContent(title, TooltipColors.Common);
            content._sections[TooltipSection.Attributes] = changes;

            return content;
        }

        /// <param name="properties">Object properties as sent by the server; the first one is the name.</param>
        /// <param name="getTemplate">Returns the raw cliloc text, placeholders included.</param>
        /// <param name="strength">Player strength, to flag an unmet requirement.</param>
        /// <param name="accent">Name and frame color; null derives it from the item's rarity.</param>
        public static TooltipContent FromProperties
        (
            ObjectProperty[] properties,
            Func<int, string> getTemplate,
            int strength,
            uint? accent = null
        )
        {
            if (properties.Length == 0 || string.IsNullOrEmpty(properties[0].Text))
            {
                return null;
            }

            var rows = new List<(TooltipSection Section, int Order, TooltipRow Row)>();
            bool inSet = false;

            foreach (ObjectProperty property in properties.AsSpan(1))
            {
                if (string.IsNullOrWhiteSpace(property.Text))
                {
                    continue;
                }

                PropertyStyle style = PropertyCatalog.Get(property.Cliloc);
                inSet |= style.Role == PropertyRole.SetBonuses;

                bool isBonus = style.Section is TooltipSection.Stats or TooltipSection.Attributes;
                bool isFromSet = isBonus && (inSet || style.Role == PropertyRole.SetBonus);
                TooltipSection section = isFromSet ? TooltipSection.Set : style.Section;

                // Attributes, set bonuses and free text keep the order the server chose.
                bool hasFixedOrder = section is TooltipSection.Header or TooltipSection.Stats or TooltipSection.Footer;

                rows.Add((section, hasFixedOrder ? style.Order : 0, CreateRow(property, style, getTemplate, strength)));
            }

            var content = new TooltipContent(properties[0].Text, accent ?? GetRarityColor(properties));

            foreach ((TooltipSection section, _, TooltipRow row) in rows.OrderBy(entry => entry.Order))
            {
                content.Add(section, row);
            }

            return content;
        }

        public void AddHeading(string text)
        {
            if (!_sections.TryGetValue(TooltipSection.Header, out List<TooltipRow> rows))
            {
                _sections[TooltipSection.Header] = rows = new List<TooltipRow>();
            }

            rows.Insert(0, new TooltipRow(text, null, TooltipColors.Muted, TooltipColors.Muted));
        }

        private static TooltipRow CreateRow
        (
            ObjectProperty property,
            PropertyStyle style,
            Func<int, string> getTemplate,
            int strength
        )
        {
            uint color = style.Color;

            if (property.Cliloc == STRENGTH_REQUIREMENT && int.TryParse(property.Argument, out int required) && strength < required)
            {
                color = TooltipColors.Negative;
            }

            bool isHeading = style.Section is TooltipSection.Header or TooltipSection.Set;

            if (!isHeading && TrySplit(property, getTemplate, out string label, out string value))
            {
                return new TooltipRow(label, value, style.LabelColor, color, property.Cliloc);
            }

            return new TooltipRow(property.Text, null, color, color, property.Cliloc);
        }

        /// <summary>Splits "damage increase 35%" into label and value, using the cliloc placeholders.</summary>
        internal static bool TrySplit(ObjectProperty property, Func<int, string> getTemplate, out string label, out string value)
        {
            label = value = null;
            string text = property.Text;

            if (text.Contains('<') || text.Contains('\n') || text.StartsWith('['))
            {
                return false;
            }

            string template = getTemplate(property.Cliloc);
            int split = template.IndexOf('~');

            if (split == 0)
            {
                split = FindSecondPlaceholder(template, text);
            }
            else if (split > 0 && template[split - 1] is '+' or '-')
            {
                split--;
            }

            // Free text only becomes a pair when the shard wrote it as "label: value".
            bool isPair = PropertyCatalog.Get(property.Cliloc).Section != TooltipSection.Details
                || property.Cliloc is >= GENERIC_PAIR_FIRST and <= GENERIC_PAIR_LAST
                || split > 0 && split <= text.Length && text.AsSpan(0, split).TrimEnd().EndsWith(":");

            if (split <= 0 || split >= text.Length || !isPair)
            {
                return false;
            }

            label = text[..split].TrimEnd(' ', ':');
            value = text[split..].TrimStart(' ', ':');

            return value.Length != 0 && HasLetter(label);
        }

        private static bool HasLetter(string text)
        {
            foreach (char c in text)
            {
                if (char.IsLetter(c))
                {
                    return true;
                }
            }

            return false;
        }

        // For "~1_skill~ +~2_val~" the value starts at the text between both placeholders.
        private static int FindSecondPlaceholder(string template, string text)
        {
            int firstEnd = template.IndexOf('~', 1);
            int second = firstEnd < 0 ? -1 : template.IndexOf('~', firstEnd + 1);

            if (second <= firstEnd + 1)
            {
                return -1;
            }

            return text.IndexOf(template[(firstEnd + 1)..second], StringComparison.OrdinalIgnoreCase);
        }

        private static uint GetRarityColor(ObjectProperty[] properties)
        {
            uint color = TooltipColors.Common;

            foreach (ObjectProperty property in properties.AsSpan(1))
            {
                PropertyStyle style = PropertyCatalog.Get(property.Cliloc);

                if (style.Role == PropertyRole.Rarity)
                {
                    return style.Color;
                }

                if (style.Section == TooltipSection.Attributes)
                {
                    color = TooltipColors.Uncommon;
                }
            }

            return color;
        }

        private void Add(TooltipSection section, TooltipRow row)
        {
            if (!_sections.TryGetValue(section, out List<TooltipRow> rows))
            {
                _sections[section] = rows = new List<TooltipRow>();
            }

            rows.Add(row);
        }
    }

    internal static class TooltipColors
    {
        public const uint Text = 0xFFFFFFFF; // follows the tooltip hue chosen in the options
        public const uint Label = 0xCFC9BBFF;
        public const uint Neutral = 0x8A8375FF;
        public const uint Muted = 0x9D978AFF;
        public const uint Positive = 0x5FD35FFF;
        public const uint Negative = 0xFF5A4DFF;
        public const uint Gold = 0xFFCC33FF;
        public const uint Info = 0x40A4FEFF;

        public const uint Common = 0xF2EEE3FF;
        public const uint Uncommon = 0x4FD65AFF;
        public const uint Rare = 0x4C9DFFFF;
        public const uint Epic = 0xB66DFFFF;
        public const uint Legendary = 0xFF9A2EFF;

        public const uint Physical = 0xD6CDB8FF;
        public const uint Fire = 0xFF8A4CFF;
        public const uint Cold = 0x6FB8FFFF;
        public const uint Poison = 0x6FD35FFF;
        public const uint Energy = 0xC98BFFFF;

        /// <summary>Reads "#RRGGBB" or the lowercase name of one of these colors.</summary>
        public static bool TryParse(string text, out uint color)
        {
            if (text.Length == 7 && text[0] == '#' && uint.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint rgb))
            {
                color = rgb << 8 | 0xFF;

                return true;
            }

            color = text switch
            {
                "text" => Text,
                "muted" => Muted,
                "positive" => Positive,
                "negative" => Negative,
                "gold" => Gold,
                "info" => Info,
                "common" => Common,
                "uncommon" => Uncommon,
                "rare" => Rare,
                "epic" => Epic,
                "legendary" => Legendary,
                "physical" => Physical,
                "fire" => Fire,
                "cold" => Cold,
                "poison" => Poison,
                "energy" => Energy,
                _ => 0
            };

            return color != 0;
        }
    }
}
