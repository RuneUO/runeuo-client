// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.Utility.Logging;
using System;
using System.Collections.Generic;
using System.IO;

namespace RuneUO.Game.UI
{
    /// <summary>Effect of a property on the rest of the tooltip.</summary>
    internal enum PropertyRole
    {
        None,
        Rarity,     // its color becomes the color of the name and the frame
        SetBonuses, // the stats and attributes after it come from the set
        SetBonus    // comes from the set wherever it is
    }

    /// <summary>Which of two values is better when comparing items.</summary>
    internal enum PropertyComparison
    {
        Higher,
        Lower,
        Neutral, // the difference is shown, but it is neither good nor bad
        None     // the difference is not shown
    }

    /// <summary>Order only matters in the sections with a fixed layout: header, stats and footer.</summary>
    internal readonly record struct PropertyStyle
    (
        TooltipSection Section,
        uint Color,
        uint LabelColor,
        PropertyRole Role = PropertyRole.None,
        PropertyComparison Comparison = PropertyComparison.Higher,
        int Order = 0
    );

    /// <summary>Where each known object property goes in a tooltip. Unknown ones stay in Details, as sent.</summary>
    internal static class PropertyCatalog
    {
        public const string FILE_NAME = "Tooltips.txt";

        private static readonly PropertyStyle _default = new(TooltipSection.Details, TooltipColors.Text, TooltipColors.Text);
        private static readonly Dictionary<int, PropertyStyle> _styles = new();
        private static int _nextOrder;

        static PropertyCatalog() => LoadDefaults();

        /// <summary>Reads the shard's own rules on top of the built-in ones.</summary>
        public static void LoadFile(string path)
        {
            if (!File.Exists(path))
            {
                Load([]);

                return;
            }

            try
            {
                int count = Load(File.ReadAllLines(path));
                Log.Trace($"{count} tooltip rule(s) of our own from {FILE_NAME}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Warn($"could not read {path}: {e.Message}");
            }
        }

        /// <returns>The number of rules applied.</returns>
        public static int Load(IReadOnlyList<string> lines)
        {
            LoadDefaults();

            int count = 0;

            for (int i = 0; i < lines.Count; i++)
            {
                if (!TooltipRule.TryParse(lines[i], out TooltipRule rule, out string error))
                {
                    if (error != null)
                    {
                        Log.Warn($"{FILE_NAME}, line {i + 1}: {error}");
                    }

                    continue;
                }

                SetRange(rule.Style, rule.First, rule.Last);
                count++;
            }

            return count;
        }

        public static PropertyStyle Get(int cliloc) => _styles.TryGetValue(cliloc, out PropertyStyle style) ? style : _default;

        private static void LoadDefaults()
        {
            _styles.Clear();
            _nextOrder = 0;

            SetRarity(TooltipColors.Uncommon, 1151488, 1151489, 1152281, 1152282);                       // minor and lesser magic item, also reforged
            SetRarity(TooltipColors.Rare, 1151490, 1151491, 1152283, 1152284);                           // greater and major magic item, also reforged
            SetRarity(TooltipColors.Epic, 1151492, 1151493, 1061078);                                    // lesser and greater artifact, artifact rarity
            SetRarity(TooltipColors.Legendary, 1151494, 1151495, 1152285);                               // major and legendary artifact, also reforged

            Set(TooltipSection.Header, TooltipColors.Muted, 1061171, 1061824);                           // two-handed, one-handed
            Set(TooltipSection.Header, TooltipColors.Gold, 1060636, 1062613);                            // exceptional, engraving
            Set(TooltipSection.Header, TooltipColors.Info, 1038021, 1061682, 1080418, 1072351);          // blessed, insured, imbued, quest item
            Set(TooltipSection.Header, TooltipColors.Epic, 1159561);
            Set(TooltipSection.Header, TooltipColors.Negative, 1049643, 1116209, 1152714, 1154909, 1154910, 1076253, 1076255); // cursed, brittle, antique, unwieldy, prized, no-drop, no-trade

            Set(TooltipSection.Stats, TooltipColors.Common, 1061168);                                    // weapon damage
            // Old shards send speed as a rating and newer ones as seconds, so neither direction is always better.
            Set(new PropertyStyle(TooltipSection.Stats, TooltipColors.Common, TooltipColors.Text, Comparison: PropertyComparison.Neutral), 1061167);
            Set(TooltipSection.Stats, TooltipColors.Common, 1061169);                                    // range
            SetElement(TooltipColors.Physical, 1060403, 1060448);
            SetElement(TooltipColors.Fire, 1060405, 1060447);
            SetElement(TooltipColors.Cold, 1060404, 1060445);
            SetElement(TooltipColors.Poison, 1060406, 1060449);
            SetElement(TooltipColors.Energy, 1060407, 1060446);
            SetDamageType(TooltipColors.Common, TooltipColors.Text, 1072846);                            // chaos damage
            SetDamageType(TooltipColors.Common, TooltipColors.Text, 1079978);                            // direct damage

            var attribute = new PropertyStyle(TooltipSection.Attributes, TooltipColors.Positive, TooltipColors.Text);
            SetRange(attribute, 1060400, 1060402);
            SetRange(attribute, 1060408, 1060444);
            SetRange(attribute, 1060450, 1060455);
            SetRange(attribute, 1060482, 1060486);
            SetRange(attribute, 1113593, 1113598);               // damage eaters
            SetRange(attribute, 1113630, 1113635);               // soul charge
            SetRange(attribute, 1113691, 1113696);               // resonances, casting focus
            Set
            (
                TooltipSection.Attributes, TooltipColors.Positive,
                1072792, 1152206, 1154671, 1113710, 1113591, 1157318, 1112857, 1113712, 1113700, 1113699,
                1157325, 1157326, 1075208, 1112364, 1151391, 1151541, 1080129
            );
            // mage weapon penalty, karma loss
            Set(new PropertyStyle(TooltipSection.Attributes, TooltipColors.Negative, TooltipColors.Text), 1060438);
            Set(new PropertyStyle(TooltipSection.Attributes, TooltipColors.Negative, TooltipColors.Text, Comparison: PropertyComparison.Lower), 1075210);

            Set(TooltipSection.Set, TooltipColors.Gold, 1072376, 1073491, 1080240);                      // set pieces
            Set(TooltipSection.Set, TooltipColors.Gold, 1072377, 1073492, 1080241);                      // full set present
            Set(new PropertyStyle(TooltipSection.Set, TooltipColors.Gold, TooltipColors.Gold, PropertyRole.SetBonuses), 1072378); // only when full set is present

            PropertyStyle setBonus = attribute with { Role = PropertyRole.SetBonus };
            SetRange(setBonus, 1072380, 1072386);                                                        // spell damage, intelligence, resists
            Set(setBonus, 1072502, 1072503, 1072513, 1072514, 1073488, 1073489, 1073490, 1073493, 1074323);
            SetRange(setBonus, 1080242, 1080250);                                                        // casting, regeneration, luck
            SetRange(setBonus, 1080360, 1080365);                                                        // hit points, total resists
            Set(setBonus, 1080358, 1080439, 1080440, 1080441, 1080447, 1080448, 1151216);
            SetRange(setBonus, 1154365, 1154370);                                                        // regeneration, hit chance, damage, swing speed

            Set(TooltipSection.Requirements, TooltipColors.Common, 1061170);                             // strength requirement
            Set(TooltipSection.Requirements, TooltipColors.Text, 1061172, 1061173, 1061174, 1061175, 1112075); // required skill
            Set(TooltipSection.Requirements, TooltipColors.Text, 1111709, 1154649, 1154650, 1154651);    // race limits

            SetFooter(1060639, 1072788, 1072789, 1050043);                                               // durability, weight, crafted by
        }

        private static void SetRarity(uint color, params int[] clilocs)
        {
            Set(new PropertyStyle(TooltipSection.Header, color, color, PropertyRole.Rarity), clilocs);
        }

        private static void SetElement(uint color, int damage, int resist)
        {
            SetDamageType(color, color, damage);
            Set(new PropertyStyle(TooltipSection.Stats, color, color), resist);
        }

        // How the damage is split between elements says nothing about which weapon is better.
        private static void SetDamageType(uint color, uint labelColor, int cliloc)
        {
            Set(new PropertyStyle(TooltipSection.Stats, color, labelColor, Comparison: PropertyComparison.None), cliloc);
        }

        private static void SetFooter(params int[] clilocs)
        {
            Set(new PropertyStyle(TooltipSection.Footer, TooltipColors.Muted, TooltipColors.Muted), clilocs);
        }

        private static void Set(TooltipSection section, uint color, params int[] clilocs)
        {
            Set(new PropertyStyle(section, color, TooltipColors.Text), clilocs);
        }

        private static void Set(PropertyStyle style, params int[] clilocs)
        {
            foreach (int cliloc in clilocs)
            {
                _styles[cliloc] = style with { Order = ++_nextOrder };
            }
        }

        private static void SetRange(PropertyStyle style, int first, int last)
        {
            for (int cliloc = first; cliloc <= last; cliloc++)
            {
                Set(style, cliloc);
            }
        }
    }
}
