using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace RuneUO.Renderer
{
    public struct SpriteInfo
    {
        public Texture2D Texture;
        public Rectangle UV;
        public Point Center;
        public Point? FlameAnchor;

        public static readonly SpriteInfo Empty = new SpriteInfo { Texture = null };
    }
}
