// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Globalization;

namespace RuneUO.Game.UI
{
    /// <summary>
    /// A line of the shard's Tooltips.txt: "number[-number] section [color=] [label=] [compare=]".
    /// </summary>
    internal readonly record struct TooltipRule(int First, int Last, PropertyStyle Style)
    {
        private const int MAX_RANGE = 10000;

        /// <param name="error">Null when the line is only blank or a comment.</param>
        public static bool TryParse(string line, out TooltipRule rule, out string error)
        {
            rule = default;
            error = null;

            string[] words = line.Split((char[]) null, StringSplitOptions.RemoveEmptyEntries);
            int comment = Array.FindIndex(words, word => word.StartsWith('#'));

            if (comment >= 0)
            {
                words = words[..comment];
            }

            if (words.Length == 0)
            {
                return false;
            }

            if (!TryParseRange(words[0], out int first, out int last))
            {
                error = $"'{words[0]}' is not a cliloc number or range";

                return false;
            }

            if (words.Length < 2 || !TryParseSection(words[1], out PropertyStyle style))
            {
                error = "expected header, rarity, stats, attributes, details, set, set-bonuses, requirements or footer after the number";

                return false;
            }

            foreach (string option in words.AsSpan(2))
            {
                if (!TryApplyOption(option, ref style))
                {
                    error = $"unknown option '{option}'";

                    return false;
                }
            }

            rule = new TooltipRule(first, last, style);

            return true;
        }

        private static bool TryParseRange(string text, out int first, out int last)
        {
            string[] limits = text.Split('-');
            last = 0;

            return int.TryParse(limits[0], NumberStyles.None, CultureInfo.InvariantCulture, out first)
                && int.TryParse(limits[^1], NumberStyles.None, CultureInfo.InvariantCulture, out last)
                && limits.Length <= 2
                && first > 0
                && last >= first
                && last - first < MAX_RANGE;
        }

        private static bool TryParseSection(string name, out PropertyStyle style)
        {
            style = name.ToLowerInvariant() switch
            {
                "header" => new PropertyStyle(TooltipSection.Header, TooltipColors.Common, TooltipColors.Text),
                "rarity" => new PropertyStyle(TooltipSection.Header, TooltipColors.Epic, TooltipColors.Text, PropertyRole.Rarity),
                "stats" => new PropertyStyle(TooltipSection.Stats, TooltipColors.Common, TooltipColors.Text),
                "attributes" => new PropertyStyle(TooltipSection.Attributes, TooltipColors.Positive, TooltipColors.Text),
                "details" => new PropertyStyle(TooltipSection.Details, TooltipColors.Text, TooltipColors.Text),
                "set" => new PropertyStyle(TooltipSection.Set, TooltipColors.Gold, TooltipColors.Text),
                "set-bonuses" => new PropertyStyle(TooltipSection.Set, TooltipColors.Gold, TooltipColors.Text, PropertyRole.SetBonuses),
                "requirements" => new PropertyStyle(TooltipSection.Requirements, TooltipColors.Common, TooltipColors.Text),
                "footer" => new PropertyStyle(TooltipSection.Footer, TooltipColors.Muted, TooltipColors.Muted),
                _ => default
            };

            return style != default;
        }

        private static bool TryApplyOption(string option, ref PropertyStyle style)
        {
            int separator = option.IndexOf('=');

            if (separator < 0)
            {
                return false;
            }

            string value = option[(separator + 1)..].ToLowerInvariant();

            switch (option[..separator].ToLowerInvariant())
            {
                case "color" when TooltipColors.TryParse(value, out uint color):
                    style = style with { Color = color };

                    return true;

                case "label" when TooltipColors.TryParse(value, out uint labelColor):
                    style = style with { LabelColor = labelColor };

                    return true;

                case "compare" when TryParseComparison(value, out PropertyComparison comparison):
                    style = style with { Comparison = comparison };

                    return true;

                default: return false;
            }
        }

        private static bool TryParseComparison(string value, out PropertyComparison comparison)
        {
            (bool isKnown, comparison) = value switch
            {
                "higher" => (true, PropertyComparison.Higher),
                "lower" => (true, PropertyComparison.Lower),
                "neutral" => (true, PropertyComparison.Neutral),
                "none" => (true, PropertyComparison.None),
                _ => (false, default)
            };

            return isKnown;
        }
    }
}
