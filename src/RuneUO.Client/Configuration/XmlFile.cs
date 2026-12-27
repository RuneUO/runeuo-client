// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.Utility.Logging;
using System;
using System.IO;
using System.Text;
using System.Xml;

namespace RuneUO.Configuration
{
    /// <summary>XML files of a profile. A broken file or entry is logged, it never stops the client.</summary>
    internal static class XmlFile
    {
        /// <returns>The root element, null when the file cannot be read.</returns>
        public static XmlElement Load(string path, string root)
        {
            var document = new XmlDocument();

            try
            {
                // Names and texts may hold characters the writer accepts but a strict reader does not.
                using XmlReader reader = XmlReader.Create(path, new XmlReaderSettings { CheckCharacters = false });
                document.Load(reader);

                return document[root];
            }
            catch (Exception ex)
            {
                Log.Error($"Cannot read {path}, a copy is kept as .bad: {ex}");
                KeepCopy(path);

                return null;
            }
        }

        public static void ForEach(XmlElement root, string name, Action<XmlElement> read)
        {
            foreach (XmlElement element in root.GetElementsByTagName(name))
            {
                try
                {
                    read(element);
                }
                catch (Exception ex)
                {
                    Log.Error($"Skipped an invalid <{name}>: {ex}");
                }
            }
        }

        public static void Save(string path, string root, Action<XmlTextWriter> write)
        {
            // Write next to the target and swap, so a failure never truncates the file.
            string temp = path + ".tmp";

            try
            {
                using
                (
                    var xml = new XmlTextWriter(temp, Encoding.UTF8)
                    {
                        Formatting = Formatting.Indented,
                        IndentChar = '\t',
                        Indentation = 1
                    }
                )
                {
                    xml.WriteStartDocument(true);
                    xml.WriteStartElement(root);
                    write(xml);
                    xml.WriteEndElement();
                    xml.WriteEndDocument();
                }

                File.Move(temp, path, true);
            }
            catch (Exception ex)
            {
                Log.Error($"Cannot save {path}: {ex}");
            }
        }

        private static void KeepCopy(string path)
        {
            try
            {
                File.Copy(path, path + ".bad", true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Error(ex.ToString());
            }
        }
    }
}
