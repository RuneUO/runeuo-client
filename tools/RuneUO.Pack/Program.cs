// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.Assets;
using RuneUO.IO;
using RuneUO.Utility;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace RuneUO.Pack
{
    /// <summary>
    /// Packs a UO folder's MUL/UOP files into RuneUO packs (.rpk) and proves they read the same.
    /// </summary>
    internal static class Program
    {
        private const string USAGE = """
            rpk pack   <uo dir> [--out <dir>] [--codec lz4|zstd] [--level <1-22> for zstd] [--only art,gumps,...]
            rpk verify <uo dir> [--packs <dir>]   every entry byte for byte, then through the client's loaders
            rpk bench  <uo dir> [--packs <dir>] [--cold yes]   decode every asset from the originals and from the packs
            rpk stats  <uo dir> [--packs <dir>]
            """;

        private static int Main(string[] args)
        {
            if (args.Length < 2)
            {
                Console.Error.WriteLine(USAGE);

                return 2;
            }

            string dir = Path.GetFullPath(args[1]);
            var opt = Options(args.Skip(2).ToArray());
            string packs = Path.GetFullPath(opt.GetValueOrDefault("out") ?? opt.GetValueOrDefault("packs") ?? dir);
            var only = opt.GetValueOrDefault("only")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet();
            var families = Family.All().Where(f => only == null || only.Contains(f.Name)).ToList();

            if (!Directory.Exists(dir))
            {
                Console.Error.WriteLine($"{dir} does not exist");

                return 2;
            }

            bool uopInstall = Source.Find(dir, "MainMisc.uop") != null;

            switch (args[0])
            {
                case "pack":
                    Directory.CreateDirectory(packs);

                    var options = new RpkWriterOptions
                    {
                        // LZ4 by default: it decodes at least as fast as reading the originals.
                        Codec = opt.GetValueOrDefault("codec") == "zstd" ? RpkFormat.CODEC_ZSTD : RpkFormat.CODEC_LZ4,
                        Level = int.Parse(opt.GetValueOrDefault("level") ?? "19")
                    };

                    return Pack(dir, packs, families, uopInstall, options);

                case "verify":
                    return Verify(dir, packs, families, uopInstall);

                case "bench":
                    return Bench.Run(dir, packs, opt.GetValueOrDefault("cold") == "yes");

                case "stats":
                    return Stats(dir, packs, families, uopInstall);

                default:
                    Console.Error.WriteLine(USAGE);

                    return 2;
            }
        }

        private static Dictionary<string, string> Options(string[] a)
        {
            var o = new Dictionary<string, string>();

            for (int i = 0; i + 1 < a.Length; i += 2)
            {
                o[a[i].TrimStart('-')] = a[i + 1];
            }

            return o;
        }

        private static int Pack(string dir, string outDir, List<Family> families, bool uopInstall, RpkWriterOptions options)
        {
            long before = 0, after = 0;

            foreach (var f in families)
            {
                using var src = Source.Open(dir, f, uopInstall);

                if (src == null)
                {
                    continue;
                }

                var sw = Stopwatch.StartNew();
                var entries = new (byte[], int)[src.Count];

                for (int i = 0; i < entries.Length; i++)
                {
                    entries[i] = src.Read(i);
                }

                string path = Path.Combine(outDir, f.PackName);
                var r = RpkWriter.Write(path, f.Name, src.IsUop, entries, options);
                long size = src.SourceBytes;

                // Not worth a second copy of the data and a second way to read it.
                if (r.FileBytes > size * (1 - options.MinSaving))
                {
                    File.Delete(path);
                    Console.WriteLine($"{f.PackName,-14} {Mb(size),9}: skipped, it would only save {Pct(r.FileBytes, size)}");
                    continue;
                }

                before += size;
                after += r.FileBytes;

                Console.WriteLine($"{f.PackName,-14} {Mb(size),9} -> {Mb(r.FileBytes),9} ({Pct(r.FileBytes, size)})  " +
                                  $"{r.Entries} entries, {r.Unique} unique, dict {r.DictionaryBytes / 1024} KB, {sw.Elapsed.TotalSeconds:F1} s");
            }

            Console.WriteLine($"{"total",-14} {Mb(before),9} -> {Mb(after),9} ({Pct(after, before)})");

            return 0;
        }

        private static int Verify(string dir, string packs, List<Family> families, bool uopInstall)
        {
            int failures = 0;

            foreach (var f in families)
            {
                string path = Source.Find(packs, f.PackName);

                if (path == null)
                {
                    continue;
                }

                using var src = Source.Open(dir, f, uopInstall);

                if (src == null)
                {
                    Console.WriteLine($"{f.PackName}: no original files to compare with");
                    failures++;
                    continue;
                }

                using var pack = new UOFileRpk(path);
                pack.FillEntries();

                int bad = 0, count = src.Count;

                if (pack.Entries.Length != count)
                {
                    Console.WriteLine($"{f.PackName}: {pack.Entries.Length} entries, the originals have {count}");
                    bad++;
                }

                for (int i = 0; i < Math.Min(count, pack.Entries.Length); i++)
                {
                    var (want, extra) = src.Read(i);
                    ref readonly var e = ref pack.Entries[i];

                    if (want == null)
                    {
                        if (e.Length > 0)
                        {
                            bad++;
                        }

                        continue;
                    }

                    var got = new byte[e.Length];

                    if (e.Length != want.Length || UOFileRpk.Extra(in e) != extra || !pack.ReadEntry(in e, got) || !got.AsSpan().SequenceEqual(want))
                    {
                        if (bad++ < 5)
                        {
                            Console.WriteLine($"{f.PackName}: entry {i} differs");
                        }
                    }
                }

                Console.WriteLine($"{f.PackName,-14} {count} entries: {(bad == 0 ? "identical" : $"{bad} differ")}");
                failures += bad;
            }

            failures += LoaderCheck.Run(dir, packs);

            Console.WriteLine(failures == 0 ? "OK: the packs read exactly like the originals" : $"FAILED: {failures} differences");

            return failures == 0 ? 0 : 1;
        }

        private static int Stats(string dir, string packs, List<Family> families, bool uopInstall)
        {
            long before = 0, after = 0;

            foreach (var f in families)
            {
                string path = Source.Find(packs, f.PackName);
                using var src = Source.Open(dir, f, uopInstall);

                if (path == null || src == null)
                {
                    continue;
                }

                long a = src.SourceBytes, b = new FileInfo(path).Length;
                before += a;
                after += b;
                Console.WriteLine($"{f.PackName,-14} {Mb(a),9} -> {Mb(b),9} ({Pct(b, a)})");
            }

            long folder = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Sum(p => new FileInfo(p).Length);
            Console.WriteLine($"{"packed files",-14} {Mb(before),9} -> {Mb(after),9} ({Pct(after, before)})");
            long withPacks = packs == dir ? folder : folder + after;
            Console.WriteLine($"folder {Mb(withPacks)} with packs, {Mb(withPacks - before)} once the packed originals are removed");

            return 0;
        }

        public static string Mb(long b) => $"{b / 1e6:F1} MB";
        public static string Pct(long a, long b) => b == 0 ? "-" : $"{(a - b) * 100.0 / b:+0;-0}%";
    }
}
