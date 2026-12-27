// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.Renderer;
using Microsoft.Xna.Framework;

namespace RuneUO.Game.UI
{
    /// <summary>One way of drawing the current tooltip.</summary>
    internal interface ITooltipView
    {
        bool Draw(UltimaBatcher2D batcher, Point cursor);

        void Destroy();
    }
}
