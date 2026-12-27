// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.Configuration;
using RuneUO.Game.Managers;
using RuneUO.Renderer;
using Microsoft.Xna.Framework;
using System;

namespace RuneUO.Game.UI
{
    /// <summary>What the cursor is describing, and when. The view decides how it looks.</summary>
    internal class Tooltip
    {
        private const int DEFAULT_DELAY = 250;

        private readonly World _world;
        private bool _isModern;
        private int _maxWidth;
        private ObjectProperty[] _properties = Array.Empty<ObjectProperty>();
        private uint _revision;
        private uint _showTime;
        private ITooltipView _view;

        public Tooltip(World world) => _world = world;

        /// <summary>Plain text shown, null when the tooltip describes a game object.</summary>
        public string Text { get; private set; }

        public bool IsEmpty => string.IsNullOrEmpty(Text) && (_properties.Length == 0 || string.IsNullOrEmpty(_properties[0].Text));

        public uint Serial { get; private set; }

        public void SetGameObject(uint serial)
        {
            if (serial == Serial)
            {
                return;
            }

            Clear();
            Serial = serial;
            ReadProperties();
            StartDelay();
        }

        public void SetText(string text, int maxWidth = 0)
        {
            if (ProfileManager.CurrentProfile != null && !ProfileManager.CurrentProfile.UseTooltip)
            {
                return;
            }

            Clear();
            Text = text;
            _maxWidth = maxWidth;
            StartDelay();
        }

        public void Clear()
        {
            Serial = 0;
            Text = null;
            _properties = Array.Empty<ObjectProperty>();
            _revision = 0;
            _maxWidth = 0;
            DestroyView();
        }

        public bool Draw(UltimaBatcher2D batcher, Point cursor)
        {
            if (SerialHelper.IsValid(Serial) && _world.OPL.TryGetRevision(Serial, out uint revision) && revision != _revision)
            {
                ReadProperties();
            }

            if (IsEmpty || _showTime > Time.Ticks)
            {
                return false;
            }

            bool isModern = ProfileManager.CurrentProfile?.ModernTooltips ?? false;

            if (_view == null || isModern != _isModern)
            {
                DestroyView();
                _isModern = isModern;
                _view = isModern ? CreateModernView() : CreateClassicView();
            }

            return _view.Draw(batcher, cursor);
        }

        private ITooltipView CreateModernView()
        {
            return Text != null ? new ModernTooltip(_world, Text, _maxWidth) : new ModernTooltip(_world, Serial, _properties);
        }

        private ITooltipView CreateClassicView()
        {
            return Text != null ? new ClassicTooltip(Text, _maxWidth) : ClassicTooltip.FromObject(_world, Serial, _properties);
        }

        private void ReadProperties()
        {
            _world.OPL.TryGetRevision(Serial, out _revision);
            _properties = _world.OPL.GetProperties(Serial);
            DestroyView();
        }

        private void DestroyView()
        {
            _view?.Destroy();
            _view = null;
        }

        private void StartDelay()
        {
            _showTime = (uint) (Time.Ticks + (ProfileManager.CurrentProfile?.TooltipDelayBeforeDisplay ?? DEFAULT_DELAY));
        }
    }
}
