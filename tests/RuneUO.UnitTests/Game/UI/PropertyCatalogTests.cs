// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.Game.Managers;
using RuneUO.Game.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace RuneUO.UnitTests.Game.UI
{
    [Collection(nameof(PropertyCatalog))]
    public sealed class PropertyCatalogTests : IDisposable
    {
        private const int CUSTOM = 3100001;

        public void Dispose() => PropertyCatalog.Load([]);

        [Theory]
        [InlineData("3100001 attributes", nameof(TooltipSection.Attributes))]
        [InlineData("  3100001\tSTATS  # comment", nameof(TooltipSection.Stats))]
        [InlineData("3100001 header", nameof(TooltipSection.Header))]
        [InlineData("3100001 details", nameof(TooltipSection.Details))]
        [InlineData("3100001 set", nameof(TooltipSection.Set))]
        [InlineData("3100001 requirements", nameof(TooltipSection.Requirements))]
        [InlineData("3100000-3100005 footer", nameof(TooltipSection.Footer))]
        public void PlacesCustomClilocs(string line, string section)
        {
            Assert.Equal(1, PropertyCatalog.Load([line]));
            Assert.Equal(section, PropertyCatalog.Get(CUSTOM).Section.ToString());
        }

        [Fact]
        public void ReadsOptions()
        {
            PropertyCatalog.Load(["3100001 stats color=#FF2060 label=fire compare=lower # Heat"]);
            PropertyStyle style = PropertyCatalog.Get(CUSTOM);

            Assert.Equal(0xFF2060FF, style.Color);
            Assert.Equal(TooltipColors.Fire, style.LabelColor);
            Assert.Equal(PropertyComparison.Lower, style.Comparison);
        }

        [Theory]
        [InlineData("")]
        [InlineData("# 3100001 stats")]
        [InlineData("stats 3100001")]
        [InlineData("3100001")]
        [InlineData("3100001 nowhere")]
        [InlineData("3100001 stats color=pinkish")]
        [InlineData("3100001 stats color")]
        [InlineData("3100001 stats compare=5")]
        [InlineData("3100005-3100001 stats")]
        [InlineData("1-2147483647 stats")]
        [InlineData("3100001-3100002-3100003 stats")]
        [InlineData("-3100001 stats")]
        public void SkipsInvalidLinesOnly(string line)
        {
            Assert.Equal(1, PropertyCatalog.Load([line, "3100009 footer"]));
            Assert.Equal(TooltipSection.Details, PropertyCatalog.Get(CUSTOM).Section);
            Assert.Equal(TooltipSection.Footer, PropertyCatalog.Get(3100009).Section);
        }

        [Fact]
        public void ReloadingDropsOldRules()
        {
            PropertyCatalog.Load(["3100001 stats", "1060401 footer"]);
            PropertyCatalog.Load([]);

            Assert.Equal(TooltipSection.Details, PropertyCatalog.Get(CUSTOM).Section);
            Assert.Equal(TooltipSection.Attributes, PropertyCatalog.Get(1060401).Section);
        }

        [Fact]
        public void CustomPropertiesBehaveLikeBuiltInOnes()
        {
            PropertyCatalog.Load(["3100001 attributes", "3100002 rarity color=#FF2060", "3100004 stats", "3100003 stats", "3100005 attributes compare=none"]);

            TooltipContent item = Build(("Critical Strike 12%", 3100001), ("Mythic", 3100002), ("Holy Damage 5", 3100003), ("Reach 3", 3100004), ("Seed 9", 3100005));
            TooltipContent equipped = Build(("Critical Strike 20%", 3100001), ("Holy Damage 5", 3100003), ("Reach 3", 3100004));

            Assert.Equal(0xFF2060FF, item.Accent);
            Assert.Equal(new TooltipRow("Critical Strike", "12%", TooltipColors.Text, TooltipColors.Positive, 3100001), item.Sections[TooltipSection.Attributes][0]);
            Assert.Equal(["Reach", "Holy Damage"], item.Sections[TooltipSection.Stats].Select(row => row.Label));
            Assert.Equal("-8%", Assert.Single(TooltipComparison.Compare(item, equipped)).Value);
        }

        private static TooltipContent Build(params (string Text, int Cliloc)[] lines)
        {
            var templates = new Dictionary<int, string>
            {
                [3100001] = "critical strike ~1_val~%",
                [3100002] = "mythic",
                [3100003] = "holy damage ~1_val~",
                [3100004] = "reach ~1_val~",
                [3100005] = "seed ~1_val~"
            };

            IEnumerable<ObjectProperty> properties = lines.Select(line => new ObjectProperty(line.Cliloc, "", line.Text));

            return TooltipContent.FromProperties(properties.Prepend(new ObjectProperty(1, "", "Blade")).ToArray(), cliloc => templates[cliloc], 100);
        }
    }
}
