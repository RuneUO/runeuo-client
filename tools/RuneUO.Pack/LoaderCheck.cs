// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.Assets;
using RuneUO.IO;
using RuneUO.Utility;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RuneUO.Pack
{
    /// <summary>The client's own loaders, once over the originals and once over the packs.</summary>
    internal static class LoaderCheck
    {
        public static UOFileManager Manager(string dir, string packs, bool usePacks)
        {
            var map = new UOFilesOverrideMap();

            if (usePacks)
            {
                foreach (string p in Directory.EnumerateFiles(packs, "*" + RpkFormat.EXTENSION))
                {
                    map[Path.GetFileName(p).ToLowerInvariant()] = p;
                }
            }

            return new UOFileManager(ClientVersion.CV_7010400, dir, map) { UsePacks = usePacks };
        }

        public static bool Has(string packs, string name) => Source.Find(packs, name) != null;

        /// <summary>Every asset of a family, decoded, as one flat sequence of numbers.</summary>
        public static IEnumerable<(int Id, uint[] Value)> Decode(UOFileManager m, string family)
        {
            switch (family)
            {
                case "art":
                    for (uint i = 0; i < m.Arts.File.Entries.Length; i++)
                    {
                        var a = m.Arts.GetArt(i);
                        yield return ((int)i, Shape(a.Width, a.Height, a.Pixels));
                    }

                    break;

                case "gumps":
                    for (uint i = 0; i < GumpsLoader.MAX_GUMP_DATA_INDEX_COUNT; i++)
                    {
                        var g = m.Gumps.GetGump(i);
                        yield return ((int)i, Shape(g.Width, g.Height, g.Pixels));
                    }

                    break;

                case "texmaps":
                    for (uint i = 0; i < m.Texmaps.File.Entries.Length; i++)
                    {
                        var t = m.Texmaps.GetTexmap(i);
                        yield return ((int)i, Shape(t.Width, t.Height, t.Pixels));
                    }

                    break;

                case "light":
                    for (uint i = 0; i < m.Lights.File.Entries.Length; i++)
                    {
                        var l = m.Lights.GetLight(i);
                        yield return ((int)i, Shape(l.Width, l.Height, l.Pixels));
                    }

                    break;

                case "sound":
                    for (int i = 0; i < SoundsLoader.MAX_SOUND_DATA_INDEX_COUNT; i++)
                    {
                        if (!m.Sounds.TryGetSound(i, out byte[] data, out string name))
                        {
                            continue;
                        }

                        var v = new uint[data.Length + name.Length + 1];
                        v[0] = (uint)name.Length;

                        for (int j = 0; j < name.Length; j++)
                            v[1 + j] = name[j];
                        for (int j = 0; j < data.Length; j++)
                            v[1 + name.Length + j] = data[j];

                        yield return (i, v);
                    }

                    break;

                case "anim":
                    for (ushort body = 0; body < 0x1000; body++)
                    {
                        ushort hue = 0;
                        AnimationFlags flags = 0;
                        var dirs = m.Animations.GetIndices(m.Version, body, ref hue, ref flags, out int fileIndex, out _).ToArray();

                        if ((flags & AnimationFlags.UseUopAnimation) != 0)
                        {
                            continue;
                        }

                        for (int d = 0; d < dirs.Length; d++)
                        {
                            if (dirs[d].Position == 0xFFFF_FFFF)
                            {
                                continue;
                            }

                            var frames = m.Animations.ReadMULAnimationFrames(fileIndex, dirs[d], dirs[d].IsVerdata);
                            var v = new List<uint>();

                            foreach (var fr in frames)
                            {
                                v.Add((uint)fr.CenterX);
                                v.Add((uint)fr.CenterY);
                                v.AddRange(Shape(fr.Width, fr.Height, fr.Pixels.AsSpan(0, Math.Max(0, fr.Width * fr.Height))));
                            }

                            yield return (body * 1000 + d, v.ToArray());
                        }
                    }

                    break;
            }
        }

        private static uint[] Shape(int w, int h, Span<uint> pixels)
        {
            var v = new uint[2 + pixels.Length];
            v[0] = (uint)w;
            v[1] = (uint)h;
            pixels.CopyTo(v.AsSpan(2));

            return v;
        }

        public static void Load(UOFileManager m, string family)
        {
            switch (family)
            {
                case "art": m.Arts.Load(); break;
                case "gumps":
                    TryLoad(m.Hues);
                    m.Gumps.Load();
                    break;
                case "texmaps": m.Texmaps.Load(); break;
                case "light": m.Lights.Load(); break;
                case "sound": m.Sounds.Load(); break;
                case "anim":
                    TryLoad(m.Verdata);
                    m.Animations.Load();
                    break;
            }
        }

        private static void TryLoad(UOFileLoader l)
        {
            try
            {
                l.Load();
            }
            catch (Exception ex) when (ex is IOException or FileNotFoundException)
            {
            }
        }

        public static IEnumerable<string> Families(string packs)
        {
            if (Has(packs, RpkFormat.ART)) yield return "art";
            if (Has(packs, RpkFormat.GUMPS)) yield return "gumps";
            if (Has(packs, RpkFormat.TEXMAPS)) yield return "texmaps";
            if (Has(packs, RpkFormat.LIGHTS)) yield return "light";
            if (Has(packs, RpkFormat.SOUNDS)) yield return "sound";
            if (Enumerable.Range(0, 10).Any(i => Has(packs, RpkFormat.Anim(i)))) yield return "anim";
        }

        public static int Run(string dir, string packs)
        {
            int failures = 0;

            foreach (string family in Families(packs))
            {
                using var a = Manager(dir, packs, false);
                using var b = Manager(dir, packs, true);
                Load(a, family);
                Load(b, family);

                int n = 0, bad = 0;
                using var ea = Decode(a, family).GetEnumerator();
                using var eb = Decode(b, family).GetEnumerator();

                while (true)
                {
                    bool ma = ea.MoveNext(), mb = eb.MoveNext();

                    if (!ma && !mb)
                    {
                        break;
                    }

                    if (ma != mb || ea.Current.Id != eb.Current.Id || !ea.Current.Value.AsSpan().SequenceEqual(eb.Current.Value))
                    {
                        if (bad++ < 5)
                        {
                            Console.WriteLine($"loader {family}: {(ma ? ea.Current.Id : eb.Current.Id)} differs");
                        }

                        if (ma != mb)
                        {
                            break;
                        }
                    }

                    n++;
                }

                Console.WriteLine($"loader {family,-9} {n} assets decoded: {(bad == 0 ? "identical" : $"{bad} differ")}");
                failures += bad;
            }

            return failures;
        }
    }
}
