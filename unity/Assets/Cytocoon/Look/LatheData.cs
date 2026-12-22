using System;
using System.Collections.Generic;
using System.Globalization;

namespace Cytocoon.Look
{
    /// <summary>One ring of a lathe proxy: its radius across the screen and its height above the floor, world units.</summary>
    public sealed class LatheRing
    {
        public string Key;
        public float Radius, Height;
    }

    /// <summary>
    /// The look data of one painted lathe organelle (job 071): the ribosome (`data/ribosome.txt`), the vacuole
    /// (`data/vacuole.txt`) or the lysosome (`data/lysosome.txt`). Same format as `transporter.txt` and `er.txt`:
    /// "key = value" lines, '#' starts a comment, numbers in the invariant culture. It holds the tunables, the proxy
    /// profile (`ring.&lt;n&gt; = radius height`, 2..24 rings from n = 1 up) and the fit data measured on the painting
    /// (`paintW`, `paintH`, `box = left top right bottom`, painting px, y down). Anything wrong (a malformed line, an
    /// unknown or repeated key, a missing key, fewer than 2 or more than 24 rings, a gap in the ring numbers, a value
    /// outside its range, a whole-number tunable that is not whole, `ring.1` not at height 0, ring heights that do not
    /// strictly increase, a ring radius ≤ 0 except an apex on the last ring, a box with left ≥ right or top ≥ bottom or
    /// a corner outside the painting, a last ring above heightMax, or a widest ring × (1 + pulse) above footprintMax)
    /// throws a FormatException naming the file and the line or the key.
    /// </summary>
    public sealed class LatheData
    {
        public const string Ribosome = "ribosome.txt", Vacuole = "vacuole.txt", Lysosome = "lysosome.txt";

        /// <summary>The three files, in the order ribosome, vacuole, lysosome.</summary>
        public static readonly string[] Files = { Ribosome, Vacuole, Lysosome };

        public const int MinRings = 2, MaxRings = 24;

        /// <summary>Float slack of the footprint check: 0.20 × (1 + 0.1) is a hair above 0.22 in floats.</summary>
        public const float Epsilon = 1e-5f;

        /// <summary>
        /// The Max of footprintMax per file: the kind's rule size in `tuning.txt` / 100 today (ribosomeSize 22,
        /// vacuoleSize 48, lysosomeSize 30). Any other file name gets the largest of them.
        /// </summary>
        public static float FootprintLimit(string file)
        {
            switch (file)
            {
                case Ribosome: return 0.22f;
                case Lysosome: return 0.30f;
                default: return 0.48f;
            }
        }

        /// <summary>The tunables, with their ranges (footprintMax's Max is <see cref="FootprintLimit"/> of the file).</summary>
        public static MitoData.Tunable[] TunablesFor(string file)
        {
            return new[]
            {
                new MitoData.Tunable("depthRatio", 0.4f, 1.0f),
                new MitoData.Tunable("sides", 8f, 64f),
                new MitoData.Tunable("lift", 0.0f, 0.05f),
                new MitoData.Tunable("pulse", 0.0f, 0.15f),
                new MitoData.Tunable("footprintMax", 0.1f, FootprintLimit(file)),
                new MitoData.Tunable("heightMax", 0.1f, 0.6f),
                new MitoData.Tunable("growPx", 0f, 12f),
                new MitoData.Tunable("bleedPx", 0f, 32f),
                new MitoData.Tunable("keyTolerance", 0.0f, 0.3f),
                new MitoData.Tunable("fitTolerancePx", 1f, 24f),
                new MitoData.Tunable("scaleTolerance", 0.0f, 0.3f),
                new MitoData.Tunable("shadeAmount", 0.0f, 1.0f),
                new MitoData.Tunable("outlinePx", 0.0f, 4.0f),
                new MitoData.Tunable("closeUpSize", 0.3f, 3.0f),
            };
        }

        /// <summary>The tunables that must be whole numbers.</summary>
        public static readonly string[] WholeTunables = { "sides" };

        /// <summary>The single-number fit keys, besides `box`.</summary>
        public static readonly string[] FitKeys = { "paintW", "paintH" };

        readonly Dictionary<string, float> values = new Dictionary<string, float>(StringComparer.Ordinal);

        /// <summary>The file this data came from (its name names it in every error).</summary>
        public readonly string File;

        /// <summary>The rings from the floor up.</summary>
        public readonly List<LatheRing> Rings = new List<LatheRing>();

        /// <summary>The box of the whole painted organelle, painting px (y down).</summary>
        public float BoxLeft { get; private set; }
        public float BoxTop { get; private set; }
        public float BoxRight { get; private set; }
        public float BoxBottom { get; private set; }

        public float DepthRatio { get { return values["depthRatio"]; } }
        public int Sides { get { return (int)values["sides"]; } }
        public float Lift { get { return values["lift"]; } }
        public float Pulse { get { return values["pulse"]; } }
        public float FootprintMax { get { return values["footprintMax"]; } }
        public float HeightMax { get { return values["heightMax"]; } }
        public float GrowPx { get { return values["growPx"]; } }
        public float BleedPx { get { return values["bleedPx"]; } }
        public float KeyTolerance { get { return values["keyTolerance"]; } }
        public float FitTolerancePx { get { return values["fitTolerancePx"]; } }
        public float ScaleTolerance { get { return values["scaleTolerance"]; } }
        public float ShadeAmount { get { return values["shadeAmount"]; } }
        public float OutlinePx { get { return values["outlinePx"]; } }
        public float CloseUpSize { get { return values["closeUpSize"]; } }
        public float PaintW { get { return values["paintW"]; } }
        public float PaintH { get { return values["paintH"]; } }

        /// <summary>The widest ring's radius: the proxy's reach across the screen (into it is depthRatio of that).</summary>
        public float WidestRadius
        {
            get
            {
                float r = 0f;
                foreach (LatheRing g in Rings) r = Math.Max(r, g.Radius);
                return r;
            }
        }

        /// <summary>The value of a tunable or fit number by its name in the file.</summary>
        public float Get(string key) { return values[key]; }

        /// <summary>The background colour of the painting, #2A1A1D (ART.md), as 0xRRGGBB.</summary>
        public const int Background = MitoData.Background;

        LatheData(string file) { File = file; }

        static string N(float v) { return v.ToString(CultureInfo.InvariantCulture); }

        /// <summary>"ring.3" gives 3; a number with a leading zero, a sign or more than four digits is not one.</summary>
        static bool IsRing(string key, out int n)
        {
            n = 0;
            const string prefix = "ring.";
            if (!key.StartsWith(prefix, StringComparison.Ordinal)) return false;
            string rest = key.Substring(prefix.Length);
            if (rest.Length == 0 || rest.Length > 4 || rest[0] == '0') return false;
            return int.TryParse(rest, NumberStyles.None, CultureInfo.InvariantCulture, out n);
        }

        /// <summary>Parses and checks the whole file. Throws FormatException naming the file and the line or the key.</summary>
        public static LatheData Parse(string text, string file)
        {
            if (string.IsNullOrEmpty(file)) file = "lathe look data";
            Exception Bad(int line, string what) { return new FormatException(file + " line " + line + ": " + what); }
            Exception BadKey(string key, string what) { return new FormatException(file + " key '" + key + "': " + what); }
            float[] Numbers(string val, int count, int line, string key)
            {
                string[] parts = val.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length != count)
                    throw Bad(line, "'" + key + "' needs " + count + (count == 1 ? " number" : " numbers") + ", got '" + val + "'");
                var v = new float[count];
                for (int i = 0; i < count; i++)
                    if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]) || float.IsNaN(v[i]) || float.IsInfinity(v[i]))
                        throw Bad(line, "'" + key + "' has '" + parts[i] + "', which is not a number");
                return v;
            }

            if (text == null) throw new FormatException(file + " is missing");
            var d = new LatheData(file);
            MitoData.Tunable[] tunables = TunablesFor(file);
            var lineOf = new Dictionary<string, int>(StringComparer.Ordinal);
            var known = new HashSet<string>(StringComparer.Ordinal);
            foreach (MitoData.Tunable t in tunables) known.Add(t.Name);
            foreach (string k in FitKeys) known.Add(k);
            var ringN = new List<int>();
            float[] box = null;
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
                string key = s.Substring(0, eq).Trim();
                string val = s.Substring(eq + 1).Trim();
                if (key.Length == 0 || key.IndexOf(' ') >= 0 || key.IndexOf('\t') >= 0) throw Bad(line, "expected 'key = value', got '" + s + "'");
                if (lineOf.ContainsKey(key)) throw Bad(line, "'" + key + "' is set twice (first on line " + lineOf[key] + ")");
                int n;
                if (IsRing(key, out n))
                {
                    float[] v = Numbers(val, 2, line, key);
                    d.Rings.Add(new LatheRing { Key = key, Radius = v[0], Height = v[1] });
                    ringN.Add(n);
                }
                else if (key == "box") box = Numbers(val, 4, line, key);
                else if (known.Contains(key)) d.values[key] = Numbers(val, 1, line, key)[0];
                else throw Bad(line, "unknown key '" + key + "'");
                lineOf[key] = line;
            }
            foreach (MitoData.Tunable t in tunables)
            {
                float v;
                if (!d.values.TryGetValue(t.Name, out v)) throw BadKey(t.Name, "missing");
                if (v < t.Min || v > t.Max)
                    throw Bad(lineOf[t.Name], "'" + t.Name + "' = " + N(v) + " is outside " + N(t.Min) + ".." + N(t.Max));
            }
            foreach (string k in WholeTunables)
                if (d.values[k] != MathF.Floor(d.values[k]))
                    throw Bad(lineOf[k], "'" + k + "' = " + N(d.values[k]) + " must be a whole number");
            foreach (string k in FitKeys) if (!d.values.ContainsKey(k)) throw BadKey(k, "missing");
            if (d.PaintW < 1f || d.PaintW > 16384f) throw Bad(lineOf["paintW"], "'paintW' must be 1..16384");
            if (d.PaintH < 1f || d.PaintH > 16384f) throw Bad(lineOf["paintH"], "'paintH' must be 1..16384");
            if (box == null) throw BadKey("box", "missing");
            int boxLine = lineOf["box"];
            if (box[0] < 0f || box[0] > d.PaintW || box[2] < 0f || box[2] > d.PaintW)
                throw Bad(boxLine, "'box': x " + N(box[0]) + " or " + N(box[2]) + " is outside the painting (0.." + N(d.PaintW) + ")");
            if (box[1] < 0f || box[1] > d.PaintH || box[3] < 0f || box[3] > d.PaintH)
                throw Bad(boxLine, "'box': y " + N(box[1]) + " or " + N(box[3]) + " is outside the painting (0.." + N(d.PaintH) + ")");
            if (box[0] >= box[2]) throw Bad(boxLine, "'box': left " + N(box[0]) + " must be left of right " + N(box[2]));
            if (box[1] >= box[3]) throw Bad(boxLine, "'box': top " + N(box[1]) + " must be above bottom " + N(box[3]));
            d.BoxLeft = box[0]; d.BoxTop = box[1]; d.BoxRight = box[2]; d.BoxBottom = box[3];

            if (d.Rings.Count < MinRings) throw BadKey("ring.<n>", "there are " + d.Rings.Count + " rings, at least " + MinRings + " are needed");
            if (d.Rings.Count > MaxRings) throw BadKey("ring.<n>", "there are " + d.Rings.Count + " rings, at most " + MaxRings + " are allowed");
            var seen = new bool[ringN.Count + 1];
            foreach (int n in ringN) if (n >= 1 && n <= ringN.Count) seen[n] = true;
            for (int n = 1; n <= ringN.Count; n++)
                if (!seen[n]) throw BadKey("ring." + n, "missing: the ring.<n> lines must be numbered 1.." + ringN.Count + " with no gap");
            var order = new List<int>();
            for (int i = 0; i < d.Rings.Count; i++) order.Add(i);
            order.Sort((a, b) => ringN[a].CompareTo(ringN[b]));
            var copy = new List<LatheRing>(d.Rings);
            for (int i = 0; i < order.Count; i++) d.Rings[i] = copy[order[i]];

            for (int i = 0; i < d.Rings.Count; i++)
            {
                LatheRing g = d.Rings[i];
                int line = lineOf[g.Key];
                bool last = i == d.Rings.Count - 1;
                if (g.Radius < 0f || (g.Radius == 0f && !last))
                    throw Bad(line, "'" + g.Key + "': the radius " + N(g.Radius) + " must be above 0 (only the last ring may be 0, an apex)");
                if (i == 0 && g.Height != 0f) throw Bad(line, "'" + g.Key + "': the first ring must be at height 0 (the floor), got " + N(g.Height));
                if (i > 0 && g.Height <= d.Rings[i - 1].Height)
                    throw Bad(line, "'" + g.Key + "': the height " + N(g.Height) + " must be above the height " + N(d.Rings[i - 1].Height) + " of '" + d.Rings[i - 1].Key + "'");
            }
            LatheRing top = d.Rings[d.Rings.Count - 1];
            if (top.Height > d.HeightMax)
                throw Bad(lineOf[top.Key], "'" + top.Key + "': the height " + N(top.Height) + " is above heightMax " + N(d.HeightMax) + " (the proxy is too tall)");
            float reach = d.WidestRadius * (1f + d.Pulse);
            if (reach > d.FootprintMax + Epsilon)
            {
                LatheRing widest = d.Rings[0];
                foreach (LatheRing g in d.Rings) if (g.Radius > widest.Radius) widest = g;
                throw Bad(lineOf[widest.Key], "'" + widest.Key + "': the widest radius × (1 + pulse) = " + N(reach) + " is above footprintMax " + N(d.FootprintMax) + " (the proxy is too wide)");
            }
            return d;
        }
    }
}
