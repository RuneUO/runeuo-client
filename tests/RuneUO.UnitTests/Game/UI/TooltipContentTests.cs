// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.Game.Managers;
using RuneUO.Game.UI;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace RuneUO.UnitTests.Game.UI
{
    [Collection(nameof(PropertyCatalog))]
    public class TooltipContentTests
    {
        private static readonly Dictionary<int, string> _clilocs = new()
        {
            [1042971] = "~1_NOTHING~",
            [1050039] = "~1_NUMBER~ ~2_ITEMNAME~",
            [1054132] = "[charges: ~1_charges~]",
            [1060401] = "damage increase ~1_val~%",
            [1060441] = "night sight",
            [1060403] = "physical damage ~1_val~%",
            [1060438] = "mage weapon -~1_val~ skill",
            [1060448] = "physical resist ~1_val~%",
            [1060451] = "~1_skillname~ +~2_val~",
            [1060658] = "~1_val~: ~2_val~",
            [1061167] = "weapon speed ~1_val~s",
            [1061168] = "weapon damage ~1_val~ - ~2_val~",
            [1061170] = "strength requirement ~1_val~",
            [1060422] = "hit life leech ~1_val~%",
            [1072382] = "physical resist +~1_val~%",
            [1072241] = "Contents: ~1_COUNT~/~2_MAXCOUNT~ items",
            [1080129] = "+~1_HIT_SPELL_EFFECT~% Hit Spell Effect"
        };

        private static readonly ObjectProperty _name = new(1042971, "Katana", "Katana");

        private static TooltipContent Build(params ObjectProperty[] properties) => BuildFor(100, null, properties);

        private static TooltipContent BuildFor(int strength, uint? accent, params ObjectProperty[] properties) =>
            TooltipContent.FromProperties(properties.Prepend(_name).ToArray(), GetTemplate, strength, accent);

        private static string GetTemplate(int cliloc) => _clilocs.GetValueOrDefault(cliloc, string.Empty);

        [Theory]
        [InlineData(1060401, "Damage Increase 35%", "Damage Increase", "35%")]
        [InlineData(1061168, "Weapon Damage 11 - 13", "Weapon Damage", "11 - 13")]
        [InlineData(1060451, "Swordsmanship +10", "Swordsmanship", "+10")]
        [InlineData(1060658, "Level: 5", "Level", "5")]
        [InlineData(1072241, "Contents: 3/125 Items", "Contents", "3/125 Items")]
        public void SplitsLabelAndValue(int cliloc, string text, string label, string value)
        {
            Assert.True(TooltipContent.TrySplit(new ObjectProperty(cliloc, "", text), GetTemplate, out string actualLabel, out string actualValue));
            Assert.Equal(label, actualLabel);
            Assert.Equal(value, actualValue);
        }

        [Theory]
        [InlineData(1060441, "Night Sight")]
        [InlineData(1042971, "A line written by the shard")]
        [InlineData(1050039, "20 Arrows")]
        [InlineData(1054132, "[charges: 5]")]
        [InlineData(1080129, "+20% Hit Spell Effect")]
        [InlineData(1060401, "<basefont color=red>damage increase 35%")]
        public void KeepsProseWhole(int cliloc, string text)
        {
            Assert.False(TooltipContent.TrySplit(new ObjectProperty(cliloc, "", text), GetTemplate, out _, out _));
        }

        [Fact]
        public void GroupsPropertiesInSectionOrder()
        {
            TooltipContent content = Build
            (
                new(1061170, "10", "Strength Requirement 10"),
                new(1042971, "Custom", "Custom"),
                new(1060401, "35", "Damage Increase 35%"),
                new(1061168, "11\t13", "Weapon Damage 11 - 13")
            );

            Assert.Equal("Katana", content.Title);
            Assert.Equal
            (
                [TooltipSection.Stats, TooltipSection.Attributes, TooltipSection.Details, TooltipSection.Requirements],
                content.Sections.Keys
            );
        }

        [Fact]
        public void UnknownPropertiesKeepServerOrder()
        {
            TooltipContent content = Build(new(1042971, "b", "b"), new(1042971, "a", "a"));

            Assert.Equal(["b", "a"], content.Sections[TooltipSection.Details].Select(row => row.Label));
        }

        [Fact]
        public void StatsStartWithWeaponDamage()
        {
            TooltipContent content = Build
            (
                new(1060448, "10", "Physical Resist 10%"),
                new(1061168, "11\t13", "Weapon Damage 11 - 13")
            );

            Assert.Equal(["Weapon Damage", "Physical Resist"], content.Sections[TooltipSection.Stats].Select(row => row.Label));
        }

        [Fact]
        public void SetBonusesStayWithTheSet()
        {
            TooltipContent content = Build
            (
                new(1060401, "35", "Damage Increase 35%"),
                new(1060448, "15", "Physical Resist 15%"),
                new(1072378, "", "Only When Full Set Is Present:"),
                new(1060448, "10", "Physical Resist 10%")
            );

            Assert.Single(content.Sections[TooltipSection.Attributes]);
            Assert.Equal(2, content.Sections[TooltipSection.Set].Count);
            Assert.Equal("15%", Assert.Single(content.Sections[TooltipSection.Stats]).Value);
        }

        [Fact]
        public void CompleteSetKeepsTheBonusesOfTheItemApart()
        {
            TooltipContent content = Build
            (
                new(1072377, "", "Full Armor Set Present"),
                new(1072382, "10", "Physical Resist +10%"),
                new(1060401, "35", "Damage Increase 35%")
            );

            Assert.Equal(["Full Armor Set Present", "Physical Resist"], content.Sections[TooltipSection.Set].Select(row => row.Label));
            Assert.Equal("+10%", content.Sections[TooltipSection.Set][1].Value);
            Assert.Equal("Damage Increase", Assert.Single(content.Sections[TooltipSection.Attributes]).Label);
        }

        [Theory]
        [InlineData(50, TooltipColors.Negative)]
        [InlineData(100, TooltipColors.Common)]
        public void FlagsUnmetStrength(int strength, uint color)
        {
            TooltipContent content = BuildFor(strength, null, new ObjectProperty(1061170, "95", "Strength Requirement 95"));

            Assert.Equal(color, content.Sections[TooltipSection.Requirements][0].ValueColor);
        }

        [Fact]
        public void AccentFollowsRarity()
        {
            var bonus = new ObjectProperty(1060401, "35", "Damage Increase 35%");

            Assert.Equal(TooltipColors.Common, Build().Accent);
            Assert.Equal(TooltipColors.Uncommon, Build(bonus).Accent);
            Assert.Equal(TooltipColors.Legendary, Build(bonus, new(1151495, "", "Legendary Artifact")).Accent);
            Assert.Equal(TooltipColors.Fire, BuildFor(100, TooltipColors.Fire, bonus).Accent);
        }

        [Theory]
        [InlineData(1060401, "Damage Increase 35%", "Damage Increase 50%", "-15%", TooltipColors.Negative)]
        [InlineData(1060451, "Swordsmanship +10", "Swordsmanship +5", "+5", TooltipColors.Positive)]
        [InlineData(1061168, "Weapon Damage 11 - 14", "Weapon Damage 9 - 11", "+2.5", TooltipColors.Positive)]
        [InlineData(1061167, "Weapon Speed 2.5s", "Weapon Speed 3.25s", "-0.75s", TooltipColors.Common)]
        [InlineData(1060438, "Mage Weapon -20 Skill", "Mage Weapon -25 Skill", "+5", TooltipColors.Positive)]
        public void ComparesSharedProperties(int cliloc, string text, string equippedText, string change, uint color)
        {
            TooltipRow row = Assert.Single(TooltipComparison.Compare(Build(new ObjectProperty(cliloc, "", text)), Build(new ObjectProperty(cliloc, "", equippedText))));

            Assert.Equal(change, row.Value);
            Assert.Equal(color, row.ValueColor);
        }

        [Fact]
        public void ComparesGainedAndLostProperties()
        {
            TooltipContent item = Build(new(1060441, "", "Night Sight"), new(1060403, "100", "Physical Damage 100%"));
            TooltipContent equipped = Build(new ObjectProperty(1060401, "35", "Damage Increase 35%"));

            List<TooltipRow> changes = TooltipComparison.Compare(item, equipped);

            Assert.Equal([("Night Sight", "+"), ("Damage Increase", "-35%")], changes.Select(row => (row.Label, row.Value)));
        }

        [Fact]
        public void ComparesRepeatedPropertiesInOrder()
        {
            TooltipContent item = Build(new(1060422, "50", "Hit Life Leech 50%"), new(1060422, "30", "Hit Life Leech 30%"));
            TooltipContent equipped = Build(new ObjectProperty(1060422, "24", "Hit Life Leech 24%"), new(1060422, "30", "Hit Life Leech 30%"));

            Assert.Equal("+26%", Assert.Single(TooltipComparison.Compare(item, equipped)).Value);
        }

        [Fact]
        public void EqualItemsHaveNoComparison()
        {
            TooltipContent content = Build(new ObjectProperty(1060401, "35", "Damage Increase 35%"));

            Assert.Null(TooltipContent.FromComparison("title", content, content));
        }

        [Fact]
        public void NothingToShowWithoutName()
        {
            Assert.Null(TooltipContent.FromProperties([], GetTemplate, 100));
        }
    }
}
