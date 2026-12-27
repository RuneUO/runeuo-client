// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.Configuration;
using RuneUO.Game.Data;
using RuneUO.Game.GameObjects;
using RuneUO.Game.Managers;
using RuneUO.Input;
using RuneUO.Renderer;
using RuneUO.Resources;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;

namespace RuneUO.Game.UI
{
    /// <summary>Tooltip in sections; holding Shift adds the equipped item and what would change.</summary>
    internal sealed class ModernTooltip : ITooltipView
    {
        private const int CURSOR_OFFSET = 24;
        private const int PANEL_GAP = 6;

        private readonly Item _item;
        private readonly int _maxWidth;
        private readonly List<TooltipPanel> _panels = new();
        private readonly ObjectProperty[] _properties;
        private readonly uint _serial;
        private readonly string _text;
        private readonly World _world;
        private (byte Font, ushort Hue, uint Equipped, uint EquippedRevision) _state;

        public ModernTooltip(World world, string text, int maxWidth)
        {
            _world = world;
            _text = text;
            _maxWidth = maxWidth;
        }

        public ModernTooltip(World world, uint serial, ObjectProperty[] properties)
        {
            _world = world;
            _serial = serial;
            _properties = properties;
            _item = SerialHelper.IsItem(serial) ? world.Items.Get(serial) : null;
        }

        public bool Draw(UltimaBatcher2D batcher, Point cursor)
        {
            Profile profile = ProfileManager.CurrentProfile;
            float alpha = (profile?.TooltipBackgroundOpacity ?? 70) / 100f;
            float zoom = (profile?.TooltipDisplayZoom ?? 100) / 100f;

            Item equipped = Keyboard.Shift ? FindEquipped() : null;
            uint revision = 0;

            if (equipped != null)
            {
                _world.OPL.TryGetRevision(equipped.Serial, out revision);
            }

            var state = (profile?.TooltipFont ?? 1, profile?.TooltipTextHue ?? 0xFFFF, equipped?.Serial ?? 0, revision);

            if (_panels.Count == 0 || state != _state)
            {
                _state = state;
                BuildPanels(equipped);
            }

            int width = PANEL_GAP * (_panels.Count - 1);
            int height = 0;

            foreach (TooltipPanel panel in _panels)
            {
                width += (int) (panel.Width * zoom);
                height = Math.Max(height, (int) (panel.Height * zoom));
            }

            Point position = GetPosition(cursor, width, height);

            foreach (TooltipPanel panel in _panels)
            {
                panel.Draw(batcher, position.X, position.Y, zoom, alpha);
                position.X += (int) (panel.Width * zoom) + PANEL_GAP;
            }

            return true;
        }

        public void Destroy()
        {
            foreach (TooltipPanel panel in _panels)
            {
                panel.Destroy();
            }

            _panels.Clear();
        }

        private void BuildPanels(Item equipped)
        {
            Destroy();

            TooltipContent content = _properties == null ? TooltipContent.FromText(_text) : Read(_properties, GetAccent());

            AddPanel(content, _item);

            if (equipped == null)
            {
                return;
            }

            TooltipContent equippedContent = Read(_world.OPL.GetProperties(equipped.Serial), null);
            TooltipContent changes = TooltipContent.FromComparison(ResGumps.TooltipIfEquipped, content, equippedContent);

            equippedContent.AddHeading(ResGumps.TooltipEquipped);
            AddPanel(equippedContent, equipped);

            if (changes != null)
            {
                AddPanel(changes, null);
            }
        }

        private void AddPanel(TooltipContent content, Item item)
        {
            _panels.Add(new TooltipPanel(content, item, _state.Font, _state.Hue, _maxWidth));
        }

        private TooltipContent Read(ObjectProperty[] properties, uint? accent)
        {
            return TooltipContent.FromProperties
            (
                properties,
                cliloc => Client.Game.UO.FileManager.Clilocs.GetString(cliloc),
                _world.Player?.Strength ?? 0,
                accent
            );
        }

        private uint? GetAccent()
        {
            return SerialHelper.IsMobile(_serial)
                ? Notoriety.GetTooltipColor(_world.Mobiles.Get(_serial)?.NotorietyFlag ?? NotorietyFlag.Unknown)
                : null;
        }

        /// <summary>The item the player wears in the same slot, once its properties are known.</summary>
        private Item FindEquipped()
        {
            if (_item == null || _world.Player == null || !_item.ItemData.IsWearable && !_item.ItemData.IsWeapon)
            {
                return null;
            }

            Layer layer = (Layer) _item.ItemData.Layer;
            Item equipped = FindEquipped(layer);

            // Changing between one and two-handed weapons still replaces the weapon in hand.
            if (equipped == null && _item.ItemData.IsWeapon)
            {
                equipped = FindEquipped(layer == Layer.OneHanded ? Layer.TwoHanded : Layer.OneHanded);
            }

            if (equipped == null || equipped == _item || !_world.OPL.Contains(equipped.Serial))
            {
                return null;
            }

            return _world.OPL.TryGetName(equipped.Serial, out string name) && !string.IsNullOrEmpty(name) ? equipped : null;
        }

        // Shields and two-handed weapons share a layer, but they are not comparable.
        private Item FindEquipped(Layer layer)
        {
            Item equipped = _world.Player.FindItemByLayer(layer);

            return equipped != null && equipped.ItemData.IsWeapon == _item.ItemData.IsWeapon ? equipped : null;
        }

        // Opens above the cursor when it does not fit below.
        private static Point GetPosition(Point cursor, int width, int height)
        {
            Rectangle screen = Client.Game.ClientBounds;
            int y = cursor.Y + CURSOR_OFFSET;

            if (y + height >= screen.Height && cursor.Y - height > 0)
            {
                y = cursor.Y - height - 4;
            }

            return new Point
            (
                Math.Max(0, Math.Min(cursor.X, screen.Width - width - 1)),
                Math.Max(0, Math.Min(y, screen.Height - height - 1))
            );
        }
    }
}
