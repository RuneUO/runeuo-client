namespace RuneUO.Renderer.Animations
{
    public struct AnimationDirection
    {
        public uint Address;
        public uint Size;
        public byte FrameCount;
        public SpriteInfo[] SpriteInfos;
        public bool IsVerdata;

        // Set for a RuneUO pack entry: Size is then uncompressed and StoredSize what is on disk.
        public RuneUO.IO.CompressionType CompressionType;
        public uint StoredSize;
    }
}
