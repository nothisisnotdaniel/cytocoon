using System;
using System.Collections.Generic;
using System.Globalization;
using Cytocoon.Core;

namespace Cytocoon.Look
{
    /// <summary>
    /// The look data of toxins (`data/toxins.txt`, job 070), view only. "key = value" lines, '#' starts a comment,
    /// numbers in the invariant culture. Anything wrong (a malformed line, an unknown or repeated key, a missing key, a
    /// value outside its range, a whole-number tunable that is not whole) throws a FormatException naming the line or
    /// the key; the game then logs one warning and uses <see cref="Fallback"/>.
    /// </summary>
    public sealed class ToxinsData
    {
        public const string File = "toxins.txt";

        /// <summary>The most bytes the loader reads of toxins.txt (and the most characters Parse takes); a longer file is refused.</summary>
        public const int MaxBytes = 16384;

        /// <summary>The tunables, with their ranges.</summary>
        public static readonly MitoData.Tunable[] Tunables =
        {
            new MitoData.Tunable("hazeSeconds", 0f, 5f),
            new MitoData.Tunable("hazeAlpha", 0.1f, 0.8f),
            new MitoData.Tunable("toxinsPerShard", 1f, 20f),
            new MitoData.Tunable("shardMax", 4f, 40f),
            new MitoData.Tunable("shardDrift", 0f, 1f),
            new MitoData.Tunable("dimMax", 0f, 0.8f),
            new MitoData.Tunable("steamMax", 0f, 12f),
        };

        /// <summary>The tunables that must be whole numbers.</summary>
        public static readonly string[] WholeTunables = { "toxinsPerShard", "shardMax", "steamMax" };

        readonly Dictionary<string, float> values = new Dictionary<string, float>(StringComparer.Ordinal);

        public float HazeSeconds { get { return values["hazeSeconds"]; } }
        public float HazeAlpha { get { return values["hazeAlpha"]; } }
        public int ToxinsPerShard { get { return (int)values["toxinsPerShard"]; } }
        public int ShardMax { get { return (int)values["shardMax"]; } }
        public float ShardDrift { get { return values["shardDrift"]; } }
        public float DimMax { get { return values["dimMax"]; } }
        public int SteamMax { get { return (int)values["steamMax"]; } }

        /// <summary>The value of a tunable by its name in the file.</summary>
        public float Get(string key) { return values[key]; }

        ToxinsData() { }

        /// <summary>The start values of the spec, used when toxins.txt cannot load.</summary>
        public static ToxinsData Fallback()
        {
            var d = new ToxinsData();
            d.values["hazeSeconds"] = 1.5f;
            d.values["hazeAlpha"] = 0.45f;
            d.values["toxinsPerShard"] = 4f;
            d.values["shardMax"] = 20f;
            d.values["shardDrift"] = 0.15f;
            d.values["dimMax"] = 0.5f;
            d.values["steamMax"] = 6f;
            return d;
        }

        static Exception Bad(int line, string what) { return new FormatException(File + " line " + line + ": " + what); }
        static Exception BadKey(string key, string what) { return new FormatException(File + " key '" + key + "': " + what); }

        /// <summary>Parses and checks the whole file. Throws FormatException naming the line or the key.</summary>
        public static ToxinsData Parse(string text)
        {
            if (text == null) throw new FormatException(File + " is missing");
            if (text.Length > MaxBytes) throw new FormatException(File + " is longer than " + MaxBytes + " bytes");
            var d = new ToxinsData();
            var known = new HashSet<string>(StringComparer.Ordinal);
            foreach (MitoData.Tunable t in Tunables) known.Add(t.Name);
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                int line = i + 1;
                string s = lines[i];
                int hash = s.IndexOf('#');
                if (hash >= 0) s = s.Substring(0, hash);
                s = s.Trim();
                if (s.Length == 0) continue;
                int eq = s.IndexOf('=');
                if (eq <= 0) throw Bad(line, "expected 'key = value', got '" + s + "'");
                string key = s.Substring(0, eq).Trim(), val = s.Substring(eq + 1).Trim();
                if (!known.Contains(key)) throw Bad(line, "unknown key '" + key + "'");
                if (d.values.ContainsKey(key)) throw Bad(line, "'" + key + "' is given twice");
                float v;
                if (!float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out v) || float.IsNaN(v) || float.IsInfinity(v))
                    throw Bad(line, "'" + key + "' has '" + val + "', which is not a number");
                d.values[key] = v;
            }
            foreach (MitoData.Tunable t in Tunables)
            {
                float v;
                if (!d.values.TryGetValue(t.Name, out v)) throw BadKey(t.Name, "is missing");
                if (v < t.Min || v > t.Max)
                    throw BadKey(t.Name, "must be " + t.Min.ToString(CultureInfo.InvariantCulture) + ".." + t.Max.ToString(CultureInfo.InvariantCulture) + ", not " + v.ToString(CultureInfo.InvariantCulture));
            }
            foreach (string k in WholeTunables)
                if (d.values[k] != (float)Math.Floor(d.values[k])) throw BadKey(k, "must be a whole number");
            return d;
        }
    }

    /// <summary>
    /// The maths of the toxin look (job 070), engine-free so the .NET host tests it: how many shards a cell shows, where
    /// each one drifts (from its index, the cell and the fixed-step clock only, never a random source), how far slowed
    /// machines dim, and how thick the haze is. View only: it never changes the game state.
    /// </summary>
    public static class ToxinShards
    {
        /// <summary>The shards drawn for a cell holding whole toxins: min(shardMax, ceil(toxins / toxinsPerShard)).</summary>
        public static int Count(int toxins, int toxinsPerShard, int shardMax)
        {
            if (toxins <= 0 || toxinsPerShard <= 0) return 0;
            return Math.Min(shardMax, (toxins + toxinsPerShard - 1) / toxinsPerShard);
        }

        /// <summary>
        /// Where shard index of a cell is on the cell floor at the clock (seconds of the fixed-step clock): it comes in
        /// at the wall (outer) at its own angle and drifts inward at drift units per second to inner, then starts again
        /// at the wall, swaying a little sideways. The same inputs always give the same spot.
        /// </summary>
        public static Vec3 Spot(int index, int cell, double clock, float drift, float inner, float outer)
        {
            double angle = index * 2.399963 + cell * 0.7853982;
            float band = Math.Max(0.001f, outer - inner);
            // each shard starts at its own point of its path, so they don't move in lockstep
            double start = Frac(index * 0.618034 + cell * 0.381966) * band;
            double travelled = Mod(start + clock * drift, band);
            double r = outer - travelled;
            angle += 0.12 * Math.Sin(clock * 0.5 + index * 1.7);
            return new Vec3((float)(Math.Cos(angle) * r), 0f, (float)(Math.Sin(angle) * r));
        }

        /// <summary>A shard's turn about the vertical axis, in degrees, at the clock: slow, its own speed and start.</summary>
        public static float Spin(int index, double clock)
        {
            return (float)Mod(index * 77.0 + clock * (8.0 + (index % 5) * 3.0), 360.0);
        }

        /// <summary>How far slowed machines dim toward grey: slow / toxinSlowMax × dimMax, 0..dimMax.</summary>
        public static float Dim(int slow, int slowMax, float dimMax)
        {
            if (slow <= 0 || slowMax <= 0) return 0f;
            return Math.Min(1f, (float)slow / slowMax) * dimMax;
        }

        /// <summary>
        /// How thick the haze is, 0..1: it gathers from a third to full over the coming phase (left steps of warn), is
        /// full while seeping, and fades out over fadeSeconds after a spell (sinceEnd seconds since the spell ended,
        /// negative when no spell has ended yet).
        /// </summary>
        public static float Haze(ToxinPhase phase, int left, int warn, double sinceEnd, float fadeSeconds)
        {
            if (phase == ToxinPhase.Seeping) return 1f;
            if (phase == ToxinPhase.Coming)
            {
                float done = warn <= 0 ? 1f : 1f - Math.Max(0, Math.Min(warn, left)) / (float)warn;
                return 1f / 3f + done * 2f / 3f;
            }
            if (sinceEnd < 0 || fadeSeconds <= 0f || sinceEnd >= fadeSeconds) return 0f;
            return 1f - (float)(sinceEnd / fadeSeconds);
        }

        static double Frac(double x) { return x - Math.Floor(x); }
        static double Mod(double x, double m) { double r = x % m; return r < 0 ? r + m : r; }
    }
}
