// KIP-DEBUG: -portSeed N makes the game's random decisions repeatable so two measurement runs give the same rooms.
// UnityEngine.Random is one global stream that frame-driven code (wiggles, flickers, particles) also draws from, so a single
// InitState at start would drift with frame timing. Instead every game-logic decision site calls PortSeed.Key("site"), which
// reseeds the stream from (seed, site, how often the site was reached); the draw that follows is then a pure function of the
// game flow. System.Random users take PortSeed.NewRandom(). Without the flag everything stays as it was (random).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace KipPort
{
    public static class PortSeed
    {
        static int s_seed = int.MinValue;
        static readonly Dictionary<string, int> s_hits = new Dictionary<string, int>();
        static int s_rndCount;

        public static bool Active
        {
            get
            {
                if (s_seed == int.MinValue)
                {
                    s_seed = 0;
                    string[] a = Environment.GetCommandLineArgs();
                    for (int i = 0; i < a.Length - 1; i++)
                        if (string.Equals(a[i], "-portSeed", StringComparison.OrdinalIgnoreCase))
                        {
                            int v;
                            if (int.TryParse(a[i + 1], out v) && v != 0) s_seed = v;
                        }
                    if (s_seed != 0) UnityEngine.Random.InitState(s_seed);
                }
                return s_seed != 0;
            }
        }

        static int Hash(string site, int n)
        {
            unchecked
            {
                int h = (int)2166136261 ^ s_seed;
                for (int i = 0; i < site.Length; i++) h = (h ^ site[i]) * 16777619;
                h = (h ^ n) * 16777619;
                return h;
            }
        }

        /// <summary>Reseed UnityEngine.Random for the decision at this site (no-op without -portSeed).</summary>
        public static void Key(string site)
        {
            if (!Active) return;
            int n;
            s_hits.TryGetValue(site, out n);
            s_hits[site] = n + 1;
            UnityEngine.Random.InitState(Hash(site, n));
        }

        static int[] s_themes;

        /// <summary>-portTheme i0,i1,...: ScenarioColours index forced for the n-th trivia question, -1 when none (see ScenarioColouriser).</summary>
        public static int ThemeFor(int n)
        {
            if (s_themes == null)
            {
                var list = new List<int>();
                string[] a = Environment.GetCommandLineArgs();
                for (int i = 0; i < a.Length - 1; i++)
                    if (string.Equals(a[i], "-portTheme", StringComparison.OrdinalIgnoreCase))
                        foreach (string p in a[i + 1].Split(','))
                        {
                            int v;
                            list.Add(int.TryParse(p, out v) ? v : -1);
                        }
                s_themes = list.ToArray();
            }
            return n >= 0 && n < s_themes.Length ? s_themes[n] : -1;
        }

        /// <summary>new System.Random(), seeded and reproducible with -portSeed.</summary>
        public static System.Random NewRandom()
        {
            if (!Active) return new System.Random();
            return new System.Random(Hash("System.Random", s_rndCount++));
        }
    }
}
