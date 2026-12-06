// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.IO;
using RuneUO.Configuration;
using FluentAssertions;
using Xunit;

namespace RuneUO.UnitTests.Configuration
{
    public class ConfigurationResolverTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "runeuo-tests-" + Guid.NewGuid().ToString("N"));

        public ConfigurationResolverTests()
        {
            Directory.CreateDirectory(_dir);
        }

        public void Dispose()
        {
            Directory.Delete(_dir, true);
        }

        [Fact]
        public void Corrupt_File_Returns_Null_And_Is_Kept_Aside()
        {
            string file = Path.Combine(_dir, "settings.json");
            File.WriteAllText(file, "{ \"username\": ");

            var result = ConfigurationResolver.Load(file, SettingsJsonContext.RealDefault.Settings);

            result.Should().BeNull();
            File.Exists(file).Should().BeFalse();
            File.Exists(file + ".corrupt").Should().BeTrue();
        }

        [Theory]
        [InlineData("Felucca \"Classic\"")]
        [InlineData("Felucca\nEvents")]
        [InlineData(@"C:\Games\Ultima Online")]
        public void Saved_Json_Round_Trips_Without_Rewriting_Escapes(string value)
        {
            string file = Path.Combine(_dir, "settings.json");
            ConfigurationResolver.Save(new Settings { LastServerName = value }, file, SettingsJsonContext.RealDefault.Settings);
            string saved = File.ReadAllText(file);

            var result = ConfigurationResolver.Load(file, SettingsJsonContext.RealDefault.Settings);

            result.Should().NotBeNull();
            result.LastServerName.Should().Be(value);
            File.ReadAllText(file).Should().Be(saved);
            File.Exists(file + ".corrupt").Should().BeFalse();
        }

        [Fact]
        public void Valid_Unicode_Escape_Is_Decoded()
        {
            string file = Path.Combine(_dir, "settings.json");
            File.WriteAllText(file, """{"username":"play\u0065r"}""");

            var result = ConfigurationResolver.Load(file, SettingsJsonContext.RealDefault.Settings);

            result.Should().NotBeNull();
            result.Username.Should().Be("player");
        }

        [Fact]
        public void Legacy_Unescaped_Windows_Path_Is_Recovered()
        {
            string file = Path.Combine(_dir, "settings.json");
            const string legacy = """{"ultimaonlinedirectory":"C:\Games\Ultima Online"}""";
            File.WriteAllText(file, legacy);

            var result = ConfigurationResolver.Load(file, SettingsJsonContext.RealDefault.Settings);

            result.Should().NotBeNull();
            result.UltimaOnlineDirectory.Should().Be(@"C:\Games\Ultima Online");
            File.ReadAllText(file).Should().Be(legacy);
            File.Exists(file + ".corrupt").Should().BeFalse();
        }

        [Fact]
        public void Save_Then_Load_Round_Trips_And_Leaves_No_Temp_File()
        {
            string file = Path.Combine(_dir, "settings.json");

            ConfigurationResolver.Save(new Settings { Username = "player" }, file, SettingsJsonContext.RealDefault.Settings);

            var result = ConfigurationResolver.Load(file, SettingsJsonContext.RealDefault.Settings);

            result.Username.Should().Be("player");
            File.Exists(file + ".tmp").Should().BeFalse();
        }
    }
}
