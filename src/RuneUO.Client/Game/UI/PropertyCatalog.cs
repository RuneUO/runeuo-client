// SPDX-License-Identifier: BSD-2-Clause

using System.Collections.Generic;

namespace RuneUO.Game.UI
{
    /// <summary>Order only matters in the sections with a fixed layout: header, stats and footer.</summary>
    internal readonly record struct PropertyStyle(TooltipSection Section, uint Color, uint LabelColor, int Order);

    /// <summary>Where each known object property goes in a tooltip. Unknown ones stay in Details, as sent.</summary>
    internal static class PropertyCatalog
    {
        private static readonly PropertyStyle _default = new(TooltipSection.Details, TooltipColors.Text, TooltipColors.Text, 0);
        private static readonly Dictionary<int, PropertyStyle> _styles = new();

        private static readonly Dictionary<int, uint> _rarities = new()
        {
            [1151488] = TooltipColors.Uncommon,  // minor magic item
            [1151489] = TooltipColors.Uncommon,  // lesser magic item
            [1151490] = TooltipColors.Rare,      // greater magic item
            [1151491] = TooltipColors.Rare,      // major magic item
            [1151492] = TooltipColors.Epic,      // lesser artifact
            [1151493] = TooltipColors.Epic,      // greater artifact
            [1151494] = TooltipColors.Legendary, // major artifact
            [1151495] = TooltipColors.Legendary, // legendary artifact
            [1061078] = TooltipColors.Epic       // artifact rarity ~1_val~
        };

        static PropertyCatalog()
        {
            foreach (int cliloc in _rarities.Keys)
            {
                Set(TooltipSection.Header, TooltipColors.Epic, cliloc);
            }

            Set(TooltipSection.Header, TooltipColors.Muted, 1061171, 1061824);                           // two-handed, one-handed
            Set(TooltipSection.Header, TooltipColors.Gold, 1060636, 1062613);                            // exceptional, engraving
            Set(TooltipSection.Header, TooltipColors.Info, 1038021, 1061682, 1080418, 1072351);          // blessed, insured, imbued, quest item
            Set(TooltipSection.Header, TooltipColors.Epic, 1159561);
            Set(TooltipSection.Header, TooltipColors.Negative, 1049643, 1116209, 1152714, 1154909, 1154910, 1076253, 1076255); // cursed, brittle, antique, unwieldy, prized, no-drop, no-trade

            Set(TooltipSection.Stats, TooltipColors.Common, 1061168, 1061167, 1061169);                  // weapon damage, speed, range
            SetElement(TooltipColors.Physical, 1060403, 1060448);
            SetElement(TooltipColors.Fire, 1060405, 1060447);
            SetElement(TooltipColors.Cold, 1060404, 1060445);
            SetElement(TooltipColors.Poison, 1060406, 1060449);
            SetElement(TooltipColors.Energy, 1060407, 1060446);
            Set(TooltipSection.Stats, TooltipColors.Common, 1072846, 1079978);                           // chaos damage, direct damage

            SetRange(TooltipSection.Attributes, TooltipColors.Positive, 1060400, 1060402);
            SetRange(TooltipSection.Attributes, TooltipColors.Positive, 1060408, 1060444);
            SetRange(TooltipSection.Attributes, TooltipColors.Positive, 1060450, 1060455);
            SetRange(TooltipSection.Attributes, TooltipColors.Positive, 1060482, 1060486);
            SetRange(TooltipSection.Attributes, TooltipColors.Positive, 1113593, 1113597);               // damage eaters
            SetRange(TooltipSection.Attributes, TooltipColors.Positive, 1113630, 1113635);               // soul charge
            Set
            (
                TooltipSection.Attributes, TooltipColors.Positive,
                1072792, 1152206, 1154671, 1113710, 1113591, 1157318, 1112857, 1113712, 1113700, 1113699,
                1157325, 1157326, 1075208, 1112364, 1151391, 1151541, 1080129
            );
            Set(TooltipSection.Attributes, TooltipColors.Negative, 1060438, 1075210);                    // mage weapon penalty, karma loss

            Set(TooltipSection.Set, TooltipColors.Gold, 1072376, 1072377, 1072378);                      // set pieces, full set present, only when full set

            Set(TooltipSection.Requirements, TooltipColors.Common, 1061170);                             // strength requirement
            Set(TooltipSection.Requirements, TooltipColors.Text, 1061172, 1061173, 1061174, 1061175, 1112075); // required skill
            Set(TooltipSection.Requirements, TooltipColors.Text, 1111709, 1154649, 1154650, 1154651);    // race limits

            SetFooter(1060639, 1072788, 1072789, 1050043);                                               // durability, weight, crafted by
        }

        public static PropertyStyle Get(int cliloc) => _styles.TryGetValue(cliloc, out PropertyStyle style) ? style : _default;

        /// <summary>How the damage is split between elements says nothing about which weapon is better.</summary>
        public static bool IsComparable(int cliloc) => cliloc is not (>= 1060403 and <= 1060407 or 1072846 or 1079978);

        public static bool TryGetRarity(int cliloc, out uint color) => _rarities.TryGetValue(cliloc, out color);

        public static bool IsRarity(int cliloc) => _rarities.ContainsKey(cliloc);

        public static bool StartsSet(int cliloc) => cliloc is 1072377 or 1072378;

        private static void Set(TooltipSection section, uint color, params int[] clilocs) => Set(section, color, TooltipColors.Text, clilocs);

        private static void SetElement(uint color, params int[] clilocs) => Set(TooltipSection.Stats, color, color, clilocs);

        private static void SetFooter(params int[] clilocs) => Set(TooltipSection.Footer, TooltipColors.Muted, TooltipColors.Muted, clilocs);

        private static void SetRange(TooltipSection section, uint color, int first, int last)
        {
            for (int cliloc = first; cliloc <= last; cliloc++)
            {
                Set(section, color, cliloc);
            }
        }

        private static void Set(TooltipSection section, uint color, uint labelColor, int[] clilocs)
        {
            foreach (int cliloc in clilocs)
            {
                _styles[cliloc] = new PropertyStyle(section, color, labelColor, _styles.Count);
            }
        }
    }
}
