// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RuneUO.Game.UI
{
    /// <summary>Differences between the stats and attributes of two items.</summary>
    internal static class TooltipComparison
    {
        // Old shards send speed as a rating and newer ones as seconds, so neither direction is always better.
        private const int WEAPON_SPEED = 1061167;

        private static readonly TooltipSection[] _sections = { TooltipSection.Stats, TooltipSection.Attributes };

        public static List<TooltipRow> Compare(TooltipContent item, TooltipContent equipped)
        {
            List<TooltipRow> itemRows = GetRows(item);
            List<TooltipRow> equippedRows = GetRows(equipped);
            var changes = new List<TooltipRow>();

            foreach (TooltipRow row in itemRows)
            {
                TooltipRow other = equippedRows.FirstOrDefault(candidate => candidate.Label == row.Label);
                AddChange(changes, row, Parse(row), other.Label == null ? 0 : Parse(other));
            }

            foreach (TooltipRow row in equippedRows.Where(row => itemRows.All(other => other.Label != row.Label)))
            {
                AddChange(changes, row, 0, Parse(row));
            }

            return changes;
        }

        private static List<TooltipRow> GetRows(TooltipContent content)
        {
            return _sections
                .Where(content.Sections.ContainsKey)
                .SelectMany(section => content.Sections[section])
                .Where(row => PropertyCatalog.IsComparable(row.Cliloc))
                .ToList();
        }

        private static void AddChange(List<TooltipRow> changes, TooltipRow row, decimal value, decimal equipped)
        {
            decimal change = value - equipped;

            if (change == 0)
            {
                return;
            }

            // A property without a number, such as night sight, is only gained or lost.
            string amount = row.Value == null
                ? change > 0 ? "+" : "-"
                : change.ToString("+0.##;-0.##", CultureInfo.InvariantCulture) + GetUnit(row.Value);

            changes.Add(new TooltipRow(row.Label, amount, TooltipColors.Text, GetColor(row, change), row.Cliloc));
        }

        private static uint GetColor(TooltipRow row, decimal change)
        {
            if (row.Cliloc == WEAPON_SPEED)
            {
                return TooltipColors.Common;
            }

            bool isPenalty = row.ValueColor == TooltipColors.Negative;

            return change > 0 != isPenalty ? TooltipColors.Positive : TooltipColors.Negative;
        }

        /// <summary>Number in a value; the average for a range such as "11 - 13".</summary>
        private static decimal Parse(TooltipRow row)
        {
            if (row.Value == null)
            {
                return 1;
            }

            ReadOnlySpan<char> value = row.Value;
            decimal sum = 0;
            int count = 0;

            for (int i = 0; i < value.Length;)
            {
                int length = 0;

                while (i + length < value.Length && (char.IsAsciiDigit(value[i + length]) || length > 0 && value[i + length] == '.'))
                {
                    length++;
                }

                if (length > 0 && decimal.TryParse(value.Slice(i, length), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal number))
                {
                    sum += number;
                    count++;
                }

                i += Math.Max(1, length);
            }

            decimal average = count == 0 ? 0 : sum / count;

            return value.StartsWith("-") ? -average : average;
        }

        private static string GetUnit(string value) => value[^1] is '%' or 's' ? value[^1].ToString() : string.Empty;
    }
}
