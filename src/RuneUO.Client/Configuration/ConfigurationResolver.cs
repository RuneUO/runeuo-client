// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Text.RegularExpressions;
using RuneUO.Utility.Logging;

namespace RuneUO.Configuration
{
    internal static class ConfigurationResolver
    {
        public static T Load<T>(string file, JsonTypeInfo<T> ctx) where T : class
        {
            if (!File.Exists(file))
            {
                Log.Warn(file + " not found.");

                return null;
            }

            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Log.Error($"could not read {file}: {e.Message}");

                return null;
            }

            try
            {
                return JsonSerializer.Deserialize(text, ctx);
            }
            catch (JsonException e)
            {
                // Older hand-written settings can contain unescaped Windows paths.
                // Repair those only as a fallback; valid escapes must reach the JSON parser intact.
                string legacyText = Regex.Replace(text, @"(?<!\\)\\(?!\\)", @"\\");

                if (!string.Equals(text, legacyText, StringComparison.Ordinal))
                {
                    try
                    {
                        T result = JsonSerializer.Deserialize(legacyText, ctx);
                        Log.Warn($"Loaded {file} using legacy backslash compatibility.");

                        return result;
                    }
                    catch (JsonException)
                    {
                        // Neither the original nor the legacy format could be loaded.
                    }
                }

                // Keep the broken file for the player instead of overwriting it with defaults.
                string backup = file + ".corrupt";

                Log.Error($"{file} is not valid json, moved to {backup}: {e.Message}");

                try
                {
                    File.Move(file, backup, true);
                }
                catch (Exception moveError) when (moveError is IOException || moveError is UnauthorizedAccessException)
                {
                    Log.Error($"could not move {file}: {moveError.Message}");
                }

                return null;
            }
        }

        public static void Save<T>(T obj, string file, JsonTypeInfo<T> ctx) where T : class
        {
            // this try catch is necessary when multiple client instances point to this file.
            try
            {
                var fileInfo = new FileInfo(file);

                if (fileInfo.Directory != null && !fileInfo.Directory.Exists)
                {
                    fileInfo.Directory.Create();
                }

                var json = JsonSerializer.Serialize(obj, ctx);

                // Write next to the target and swap, so a crash mid-write never truncates the file.
                var temp = file + ".tmp";
                File.WriteAllText(temp, json);
                File.Move(temp, file, true);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Log.Error(e.ToString());
            }
        }
    }
}
