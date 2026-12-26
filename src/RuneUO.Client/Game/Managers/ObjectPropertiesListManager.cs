// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Collections.Generic;
using RuneUO.Network;

namespace RuneUO.Game.Managers
{
    internal sealed class ObjectPropertiesListManager
    {
        private readonly Dictionary<uint, ItemProperty> _itemsProperties = new Dictionary<uint, ItemProperty>();


        public void Add(uint serial, uint revision, int nameCliloc, ObjectProperty[] properties)
        {
            if (!_itemsProperties.TryGetValue(serial, out ItemProperty prop))
            {
                prop = new ItemProperty();
                _itemsProperties[serial] = prop;
            }

            prop.Revision = revision;
            prop.NameCliloc = nameCliloc;
            prop.Properties = properties;
        }


        public bool Contains(uint serial)
        {
            if (_itemsProperties.TryGetValue(serial, out ItemProperty p))
            {
                return true; //p.Revision != 0;  <-- revision == 0 can contain the name.
            }

            // if we don't have the OPL of this item, let's request it to the server.
            // Original client seems asking for OPL when character is not running.
            // We'll ask OPL when mouse is over an object.
            PacketHandlers.AddMegaClilocRequest(serial);

            return false;
        }

        public bool IsRevisionEquals(uint serial, uint revision)
        {
            if (_itemsProperties.TryGetValue(serial, out ItemProperty prop))
            {
                return (revision & ~0x40000000) == prop.Revision || // remove the mask
                       revision == prop.Revision;                   // if mask removing didn't work, try a simple compare.
            }

            return false;
        }

        public bool TryGetRevision(uint serial, out uint revision)
        {
            if (_itemsProperties.TryGetValue(serial, out ItemProperty p))
            {
                revision = p.Revision;

                return true;
            }

            revision = 0;

            return false;
        }

        public bool TryGetName(uint serial, out string name)
        {
            if (_itemsProperties.TryGetValue(serial, out ItemProperty p))
            {
                name = p.Name;

                return true;
            }

            name = null;

            return false;
        }

        public ObjectProperty[] GetProperties(uint serial)
        {
            return _itemsProperties.TryGetValue(serial, out ItemProperty p) ? p.Properties : Array.Empty<ObjectProperty>();
        }

        public int GetNameCliloc(uint serial)
        {
            if (_itemsProperties.TryGetValue(serial, out ItemProperty p))
            {
                return p.NameCliloc;
            }

            return 0;
        }

        public int[] GetClilocs(uint serial)
        {
            return Array.ConvertAll(GetProperties(serial), property => property.Cliloc);
        }

        public void Remove(uint serial)
        {
            _itemsProperties.Remove(serial);
        }

        public void Clear()
        {
            _itemsProperties.Clear();
        }
    }

    /// <summary>One line of an object's property list, with the text already translated.</summary>
    internal readonly record struct ObjectProperty(int Cliloc, string Argument, string Text);

    internal class ItemProperty
    {
        public string Name => Properties.Length != 0 ? Properties[0].Text : string.Empty;
        public uint Revision;
        public int NameCliloc;
        public ObjectProperty[] Properties = Array.Empty<ObjectProperty>();
    }
}
