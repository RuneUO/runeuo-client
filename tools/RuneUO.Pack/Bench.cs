// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.Assets;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace RuneUO.Pack
{
    /// <summary>Decodes every asset through the loaders, from the originals and from the packs.</summary>
    internal static class Bench
    {
        private const int ROUNDS = 5;

        private static double Median(IEnumerable<double> v)
        {
            var s = v.OrderBy(x => x).ToArray();

            return s[s.Length / 2];
        }

        public static int Run(string dir, string packs, bool cold)
        {
            if (cold && !DropCaches())
            {
                Console.Error.WriteLine("--cold needs Linux and root (it writes /proc/sys/vm/drop_caches)");

                return 2;
            }

            Console.WriteLine(cold ? $"cold: median of {ROUNDS} alternating passes, the page cache dropped before each" : $"warm: median of {ROUNDS} alternating passes");
            Console.WriteLine($"{"family",-9} {"assets",8} {"load",16} {"originals",12} {"packs",12} {"per asset",22}");

            foreach (string family in LoaderCheck.Families(packs))
            {
                // A warm-up of both first, so neither pays for the JIT in the timed passes.
                Pass(dir, packs, false, family, false, out _, out int n);
                Pass(dir, packs, true, family, false, out _, out _);

                // Alternating rounds and the median of each, because a shared machine is noisy.
                var a = new List<(double Decode, double Load)>();
                var b = new List<(double Decode, double Load)>();

                for (int r = 0; r < ROUNDS; r++)
                {
                    a.Add((Pass(dir, packs, false, family, cold, out double l, out _), l));
                    b.Add((Pass(dir, packs, true, family, cold, out l, out _), l));
                }

                double ta = Median(a.Select(x => x.Decode)), la = Median(a.Select(x => x.Load));
                double tb = Median(b.Select(x => x.Decode)), lb = Median(b.Select(x => x.Load));

                Console.WriteLine($"{family,-9} {n,8} {la,6:F0} -> {lb,4:F0} ms {ta,9:F0} ms {tb,9:F0} ms   " +
                                  $"{ta * 1000 / n,6:F1} us -> {tb * 1000 / n,6:F1} us ({(tb - ta) * 100 / ta:+0;-0}%)");
            }

            return 0;
        }

        private static double Pass(string dir, string packs, bool usePacks, string family, bool cold, out double loadMs, out int n)
        {
            if (cold)
            {
                DropCaches();
            }

            using var m = LoaderCheck.Manager(dir, packs, usePacks);
            var sw = Stopwatch.StartNew();
            LoaderCheck.Load(m, family);
            loadMs = sw.Elapsed.TotalMilliseconds;

            n = 0;
            sw.Restart();

            foreach (var _ in LoaderCheck.Decode(m, family))
            {
                n++;
            }

            return sw.Elapsed.TotalMilliseconds;
        }

        private static bool DropCaches()
        {
            try
            {
                Process.Start("sync")?.WaitForExit();
                File.WriteAllText("/proc/sys/vm/drop_caches", "3");

                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
