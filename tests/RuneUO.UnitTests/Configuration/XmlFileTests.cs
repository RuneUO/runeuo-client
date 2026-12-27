// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.Configuration;
using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace RuneUO.UnitTests.Configuration
{
    public sealed class XmlFileTests : IDisposable
    {
        private readonly string _folder = Directory.CreateTempSubdirectory().FullName;
        private readonly string _path;

        public XmlFileTests() => _path = Path.Combine(_folder, "test.xml");

        public void Dispose() => Directory.Delete(_folder, true);

        [Theory]
        [InlineData("plain")]
        [InlineData("<\"&'>")]
        [InlineData("control \u0001 character")]
        public void ReadsWhatItSaved(string text)
        {
            Save(text);

            Assert.Equal(text, XmlFile.Load(_path, "root")["entry"].GetAttribute("value"));
            Assert.Single(Directory.GetFiles(_folder));
        }

        [Fact]
        public void FailedSaveKeepsThePreviousFile()
        {
            Save("before");
            XmlFile.Save(_path, "root", _ => throw new InvalidOperationException());

            Assert.Equal("before", XmlFile.Load(_path, "root")["entry"].GetAttribute("value"));
        }

        [Fact]
        public void BrokenFileIsKeptAside()
        {
            File.WriteAllText(_path, "<root><entry");

            Assert.Null(XmlFile.Load(_path, "root"));
            Assert.Equal("<root><entry", File.ReadAllText(_path + ".bad"));
        }

        [Fact]
        public void InvalidEntryIsSkipped()
        {
            File.WriteAllText(_path, "<root><entry value=\"1\"/><entry value=\"x\"/><entry value=\"3\"/></root>");
            var values = new List<int>();

            XmlFile.ForEach(XmlFile.Load(_path, "root"), "entry", xml => values.Add(int.Parse(xml.GetAttribute("value"))));

            Assert.Equal([1, 3], values);
        }

        private void Save(string text) => XmlFile.Save
        (
            _path,
            "root",
            xml =>
            {
                xml.WriteStartElement("entry");
                xml.WriteAttributeString("value", text);
                xml.WriteEndElement();
            }
        );
    }
}
