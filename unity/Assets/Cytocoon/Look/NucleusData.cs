using System;
using System.Collections.Generic;
using System.Globalization;

namespace Cytocoon.Look
{
    /// <summary>One spire measured on the nucleus painting: where it leaves the dome, its tip and its half width at the base (painting px).</summary>
    public sealed class PaintedSpire
    {
        public string Key;
        public float BaseX, BaseY, TipX, TipY, Radius;
        public PaintPoint Base { get { return new PaintPoint(BaseX, BaseY); } }
        public PaintPoint Tip { get { return new PaintPoint(TipX, TipY); } }
    }

    /// <summary>One root measured on the nucleus painting: where it leaves the dome, the centre of its foot and its half width (painting px).</summary>
    public sealed class PaintedRoot
    {
        public string Key;
        public float DomeX, DomeY, FootX, FootY, Radius;
        public PaintPoint DomeEnd { get { return new PaintPoint(DomeX, DomeY); } }
        public PaintPoint Foot { get { return new PaintPoint(FootX, FootY); } }
    }

    /// <summary>
    /// The look data of the painted nucleus (`data/nucleus.txt`, job 059): the tunables and the fit data measured on
    /// the painting `nucleus-iso-v1.jpg`. Same format as `mitochondrion.txt` and `membrane.txt`: "key = value" lines,
    /// '#' starts a comment, numbers in the invariant culture. Anything wrong (a malformed line, an unknown or
    /// repeated key, a missing key, a value outside its range, a whole-number tunable that is not whole, a fit pixel
    /// outside the painting, a dome box with left ≥ right or top ≥ bottom, a spire whose tip is not above its base, a
    /// root whose foot is not below its dome point, fewer than 1 or more than MaxSpires spires, more than MaxRoots
    /// roots, or spire or root numbers with a gap) throws a FormatException naming the line or the key.
    /// </summary>
    public sealed class NucleusData
    {
        public const string File = "nucleus.txt";
        public const int MaxSpires = 16, MaxRoots = 24;

        /// <summary>The tunables of the spec's table, with their ranges.</summary>
        public static readonly MitoData.Tunable[] Tunables =
        {
            new MitoData.Tunable("domeRadius", 0.4f, 1.0f),
            new MitoData.Tunable("domeHeight", 0.4f, 1.4f),
            new MitoData.Tunable("domeRings", 6f, 32f),
            new MitoData.Tunable("domeSides", 16f, 96f),
            new MitoData.Tunable("spireSides", 4f, 16f),
            new MitoData.Tunable("spireTaper", 0.0f, 0.6f),
            new MitoData.Tunable("rootSides", 4f, 16f),
            new MitoData.Tunable("growPx", 0f, 8f),
            new MitoData.Tunable("bleedPx", 0f, 24f),
            new MitoData.Tunable("keyTolerance", 0.0f, 0.3f),
            new MitoData.Tunable("fitTolerancePx", 1f, 16f),
            new MitoData.Tunable("scaleTolerance", 0.0f, 0.3f),
            new MitoData.Tunable("footprintMax", 0.6f, 1.1f),
            new MitoData.Tunable("shadeAmount", 0.0f, 1.0f),
            new MitoData.Tunable("outlinePx", 0.0f, 4.0f),
            new MitoData.Tunable("closeUpSize", 0.4f, 3.0f),
        };

        /// <summary>The tunables that must be whole numbers.</summary>
        public static readonly string[] WholeTunables = { "domeRings", "domeSides", "spireSides", "rootSides" };

        /// <summary>The fit data, measured on the painting (painting px, y down), besides the spire and root lines.</summary>
        public static readonly string[] FitKeys = { "paintW", "paintH", "domeLeft", "domeRight", "domeTop", "domeBottom" };

        readonly Dictionary<string, float> values = new Dictionary<string, float>(StringComparer.Ordinal);

        /// <summary>The painted spires and roots, in the order of their numbers.</summary>
        public readonly List<PaintedSpire> Spires = new List<PaintedSpire>();
        public readonly List<PaintedRoot> Roots = new List<PaintedRoot>();

        public float DomeRadius { get { return values["domeRadius"]; } }
        public float DomeHeight { get { return values["domeHeight"]; } }
        public int DomeRings { get { return (int)values["domeRings"]; } }
        public int DomeSides { get { return (int)values["domeSides"]; } }
        public int SpireSides { get { return (int)values["spireSides"]; } }
        public float SpireTaper { get { return values["spireTaper"]; } }
        public int RootSides { get { return (int)values["rootSides"]; } }
        public float GrowPx { get { return values["growPx"]; } }
        public float BleedPx { get { return values["bleedPx"]; } }
        public float KeyTolerance { get { return values["keyTolerance"]; } }
        public float FitTolerancePx { get { return values["fitTolerancePx"]; } }
        public float ScaleTolerance { get { return values["scaleTolerance"]; } }
        public float FootprintMax { get { return values["footprintMax"]; } }
        public float ShadeAmount { get { return values["shadeAmount"]; } }
        public float OutlinePx { get { return values["outlinePx"]; } }
        public float CloseUpSize { get { return values["closeUpSize"]; } }
        public float PaintW { get { return values["paintW"]; } }
        public float PaintH { get { return values["paintH"]; } }
        public float DomeLeft { get { return values["domeLeft"]; } }
        public float DomeRight { get { return values["domeRight"]; } }
        public float DomeTop { get { return values["domeTop"]; } }
        public float DomeBottom { get { return values["domeBottom"]; } }

        /// <summary>The value of a tunable or fit number by its name in the file.</summary>
        public float Get(string key) { return values[key]; }

        /// <summary>The background colour of the painting, #2A1A1D (ART.md), as 0xRRGGBB.</summary>
        public const int Background = MitoData.Background;

        NucleusData() { }

        static Exception Bad(int line, string what) { return new FormatException(File + " line " + line + ": " + what); }
        static Exception BadKey(string key, string what) { return new FormatException(File + " key '" + key + "': " + what); }
        static string N(float v) { return v.ToString(CultureInfo.InvariantCulture); }

        /// <summary>"spire.3" gives 3; a number with a leading zero, a sign or more than four digits is not one.</summary>
        static bool IsIndexed(string key, string prefix, out int n)
        {
            n = 0;
            if (!key.StartsWith(prefix, StringComparison.Ordinal)) return false;
            string rest = key.Substring(prefix.Length);
            if (rest.Length == 0 || rest.Length > 4 || rest[0] == '0') return false;
            return int.TryParse(rest, NumberStyles.None, CultureInfo.InvariantCulture, out n);
        }

        static float[] Numbers(string val, int count, int line, string key)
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

        /// <summary>Parses and checks the whole file. Throws FormatException naming the line or the key.</summary>
        public static NucleusData Parse(string text)
        {
            if (text == null) throw new FormatException(File + " is missing");
            var d = new NucleusData();
            var lineOf = new Dictionary<string, int>(StringComparer.Ordinal);
            var known = new HashSet<string>(StringComparer.Ordinal);
            foreach (MitoData.Tunable t in Tunables) known.Add(t.Name);
            foreach (string k in FitKeys) known.Add(k);
            var spireN = new List<int>();
            var rootN = new List<int>();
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
                if (IsIndexed(key, "spire.", out n))
                {
                    float[] v = Numbers(val, 5, line, key);
                    d.Spires.Add(new PaintedSpire { Key = key, BaseX = v[0], BaseY = v[1], TipX = v[2], TipY = v[3], Radius = v[4] });
                    spireN.Add(n);
                }
                else if (IsIndexed(key, "root.", out n))
                {
                    float[] v = Numbers(val, 5, line, key);
                    d.Roots.Add(new PaintedRoot { Key = key, DomeX = v[0], DomeY = v[1], FootX = v[2], FootY = v[3], Radius = v[4] });
                    rootN.Add(n);
                }
                else if (known.Contains(key))
                {
                    d.values[key] = Numbers(val, 1, line, key)[0];
                }
                else throw Bad(line, "unknown key '" + key + "'");
                lineOf[key] = line;
            }
            foreach (MitoData.Tunable t in Tunables)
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
            foreach (string k in new[] { "domeLeft", "domeRight" }) d.CheckX(k, d.values[k], lineOf[k]);
            foreach (string k in new[] { "domeTop", "domeBottom" }) d.CheckY(k, d.values[k], lineOf[k]);
            if (d.DomeRight <= d.DomeLeft) throw Bad(lineOf["domeRight"], "'domeRight' must be right of 'domeLeft'");
            if (d.DomeBottom <= d.DomeTop) throw Bad(lineOf["domeBottom"], "'domeBottom' must be below 'domeTop'");

            if (d.Spires.Count < 1) throw BadKey("spire.<n>", "there must be at least one spire");
            if (d.Spires.Count > MaxSpires) throw BadKey("spire.<n>", "there are " + d.Spires.Count + " spires, at most " + MaxSpires + " are allowed");
            if (d.Roots.Count > MaxRoots) throw BadKey("root.<n>", "there are " + d.Roots.Count + " roots, at most " + MaxRoots + " are allowed");
            CheckNumbering("spire.", spireN);
            CheckNumbering("root.", rootN);
            foreach (PaintedSpire s in d.Spires)
            {
                int line = lineOf[s.Key];
                d.CheckX(s.Key, s.BaseX, line);
                d.CheckY(s.Key, s.BaseY, line);
                d.CheckX(s.Key, s.TipX, line);
                d.CheckY(s.Key, s.TipY, line);
                if (s.TipY >= s.BaseY) throw Bad(line, "'" + s.Key + "': the tip (y " + N(s.TipY) + ") must be above the base (y " + N(s.BaseY) + ")");
                d.CheckRadius(s.Key, s.Radius, line);
            }
            foreach (PaintedRoot r in d.Roots)
            {
                int line = lineOf[r.Key];
                d.CheckX(r.Key, r.DomeX, line);
                d.CheckY(r.Key, r.DomeY, line);
                d.CheckX(r.Key, r.FootX, line);
                d.CheckY(r.Key, r.FootY, line);
                if (r.FootY <= r.DomeY) throw Bad(line, "'" + r.Key + "': the foot (y " + N(r.FootY) + ") must be below the dome point (y " + N(r.DomeY) + ")");
                d.CheckRadius(r.Key, r.Radius, line);
            }
            SortByIndex(d.Spires, spireN);
            SortByIndex(d.Roots, rootN);
            return d;
        }

        /// <summary>The numbers of prefix's lines must be 1..count, each once (no gap).</summary>
        static void CheckNumbering(string prefix, List<int> numbers)
        {
            var seen = new bool[numbers.Count + 1];
            foreach (int n in numbers)
                if (n >= 1 && n <= numbers.Count) seen[n] = true;
            for (int n = 1; n <= numbers.Count; n++)
                if (!seen[n]) throw BadKey(prefix + n, "missing: the " + prefix + "<n> lines must be numbered 1.." + numbers.Count + " with no gap");
        }

        static void SortByIndex<T>(List<T> items, List<int> index)
        {
            var order = new List<int>();
            for (int i = 0; i < items.Count; i++) order.Add(i);
            order.Sort((a, b) => index[a].CompareTo(index[b]));
            var copy = new List<T>(items);
            for (int i = 0; i < order.Count; i++) items[i] = copy[order[i]];
        }

        void CheckX(string key, float v, int line)
        {
            if (v < 0f || v > PaintW) throw Bad(line, "'" + key + "': x = " + N(v) + " is outside the painting (0.." + N(PaintW) + ")");
        }

        void CheckY(string key, float v, int line)
        {
            if (v < 0f || v > PaintH) throw Bad(line, "'" + key + "': y = " + N(v) + " is outside the painting (0.." + N(PaintH) + ")");
        }

        void CheckRadius(string key, float v, int line)
        {
            if (v <= 0f || v > PaintW) throw Bad(line, "'" + key + "': the radius " + N(v) + " must be above 0 and inside the painting");
        }
    }
}
