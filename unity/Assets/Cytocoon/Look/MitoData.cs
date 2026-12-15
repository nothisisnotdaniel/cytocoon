using System;
using System.Collections.Generic;
using System.Globalization;

namespace Cytocoon.Look
{
    /// <summary>One chimney measured on the painting: where its base and top are and how wide it is (painting px).</summary>
    public sealed class PaintedChimney
    {
        public string Key;
        public float BaseX, BaseY, TopY, Radius;
        public PaintPoint Base { get { return new PaintPoint(BaseX, BaseY); } }
        public PaintPoint Top { get { return new PaintPoint(BaseX, TopY); } }
    }

    /// <summary>One pipe leg measured on the painting: where it leaves the hull, where its foot stands (painting px).</summary>
    public sealed class PaintedLeg
    {
        public string Key;
        public float HullX, HullY, FootX, FootY, Radius;
        public PaintPoint HullEnd { get { return new PaintPoint(HullX, HullY); } }
        public PaintPoint Foot { get { return new PaintPoint(FootX, FootY); } }
    }

    /// <summary>One point of the painted outline of the hull (painting px, y down), in the order around the body.</summary>
    public sealed class OutlinePoint
    {
        public string Key;
        public float X, Y;
        public PaintPoint Point { get { return new PaintPoint(X, Y); } }
    }

    /// <summary>
    /// The look data of the mitochondrion (`data/mitochondrion.txt`): the tunables and the fit data measured on
    /// the painting. "key = value" lines, '#' starts a comment, numbers in the invariant culture. Anything wrong
    /// (a malformed line, an unknown or repeated key, a missing key, a value outside its range, a fit pixel outside
    /// the painting, no chimney or no leg, fewer than MinOutlinePoints outline points, an even hullSmoothRings,
    /// an endCapRings or shapePasses that is not whole) throws a FormatException naming the line or the key.
    /// </summary>
    public sealed class MitoData
    {
        /// <summary>A tunable of the spec's table: its name, its range and where it goes.</summary>
        public sealed class Tunable
        {
            public readonly string Name;
            public readonly float Min, Max;
            public Tunable(string name, float min, float max) { Name = name; Min = min; Max = max; }
        }

        public static readonly Tunable[] Tunables =
        {
            new Tunable("mitoScale", 0.5f, 2.0f),
            new Tunable("length", 0.8f, 2.5f),
            new Tunable("halfWidth", 0.2f, 0.7f),
            new Tunable("heightRatio", 0.4f, 1.0f),
            new Tunable("bend", 0.0f, 0.4f),
            new Tunable("yaw", -180f, 180f),
            new Tunable("chimneyGrowPx", 0f, 8f),
            new Tunable("bleedPx", 0f, 24f),
            new Tunable("keyTolerance", 0.0f, 0.3f),
            new Tunable("fitTolerancePx", 1f, 16f),
            new Tunable("glowBase", 0.0f, 1.0f),
            new Tunable("breathDepth", 0.0f, 1.0f),
            new Tunable("breathPeriodS", 1.0f, 8.0f),
            new Tunable("breathPhaseStepS", 0.0f, 8.0f),
            new Tunable("glowLift", 0.001f, 0.02f),
            new Tunable("shadeAmount", 0.0f, 1.0f),
            new Tunable("outlinePx", 0.0f, 4.0f),
            new Tunable("closeUpSize", 0.4f, 3.0f),
            new Tunable("outlineTolerancePx", 1f, 48f),
            new Tunable("hullSmoothRings", 1f, 15f),
            new Tunable("endCapRings", 2f, 24f),
            new Tunable("shapePasses", 8f, 96f),
        };

        /// <summary>The fewest outline points the file must give.</summary>
        public const int MinOutlinePoints = 24;

        /// <summary>The fit data that are single numbers (the painting size and the painted hull box).</summary>
        public static readonly string[] FitKeys = { "paintW", "paintH", "hullLeft", "hullRight", "hullTop", "hullBottom" };

        readonly Dictionary<string, float> values = new Dictionary<string, float>(StringComparer.Ordinal);
        public readonly List<PaintedChimney> Chimneys = new List<PaintedChimney>();
        public readonly List<PaintedLeg> Legs = new List<PaintedLeg>();
        /// <summary>The painted outline of the hull, clockwise from the front-left end, in index order.</summary>
        public readonly List<OutlinePoint> Outline = new List<OutlinePoint>();

        public float MitoScale { get { return values["mitoScale"]; } }
        public float Length { get { return values["length"]; } }
        public float HalfWidth { get { return values["halfWidth"]; } }
        public float HeightRatio { get { return values["heightRatio"]; } }
        public float Bend { get { return values["bend"]; } }
        public float Yaw { get { return values["yaw"]; } }
        public float ChimneyGrowPx { get { return values["chimneyGrowPx"]; } }
        public float BleedPx { get { return values["bleedPx"]; } }
        public float KeyTolerance { get { return values["keyTolerance"]; } }
        public float FitTolerancePx { get { return values["fitTolerancePx"]; } }
        public float GlowBase { get { return values["glowBase"]; } }
        public float BreathDepth { get { return values["breathDepth"]; } }
        public float BreathPeriodS { get { return values["breathPeriodS"]; } }
        public float BreathPhaseStepS { get { return values["breathPhaseStepS"]; } }
        public float GlowLift { get { return values["glowLift"]; } }
        public float ShadeAmount { get { return values["shadeAmount"]; } }
        public float OutlinePx { get { return values["outlinePx"]; } }
        public float CloseUpSize { get { return values["closeUpSize"]; } }
        public float OutlineTolerancePx { get { return values["outlineTolerancePx"]; } }
        /// <summary>The width, in rings, of the smoothing window of the roof and belly factors (odd).</summary>
        public int HullSmoothRings { get { return (int)values["hullSmoothRings"]; } }
        /// <summary>How many rings at each end of the hull the end-cap factor may grow or shrink (whole).</summary>
        public int EndCapRings { get { return (int)values["endCapRings"]; } }
        /// <summary>How many shaping passes fit the hull to the painted outline when the model is built (whole, job 054).</summary>
        public int ShapePasses { get { return (int)values["shapePasses"]; } }
        public float PaintW { get { return values["paintW"]; } }
        public float PaintH { get { return values["paintH"]; } }
        public float HullLeft { get { return values["hullLeft"]; } }
        public float HullRight { get { return values["hullRight"]; } }
        public float HullTop { get { return values["hullTop"]; } }
        public float HullBottom { get { return values["hullBottom"]; } }

        /// <summary>The value of a tunable or single fit number by its name in the file.</summary>
        public float Get(string key) { return values[key]; }

        /// <summary>The background colour of the painting, #2A1A1D (ART.md), as 0xRRGGBB.</summary>
        public const int Background = 0x2A1A1D;

        MitoData() { }

        static Exception Bad(int line, string what) { return new FormatException("mitochondrion.txt line " + line + ": " + what); }
        static Exception BadKey(string key, string what) { return new FormatException("mitochondrion.txt key '" + key + "': " + what); }

        static float[] Numbers(string text, int count, int line, string key)
        {
            string[] parts = text.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != count) throw Bad(line, "'" + key + "' needs " + count + " number" + (count == 1 ? "" : "s") + ", got '" + text + "'");
            var r = new float[count];
            for (int i = 0; i < count; i++)
            {
                float v;
                if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v) || float.IsNaN(v) || float.IsInfinity(v))
                    throw Bad(line, "'" + key + "' has '" + parts[i] + "', which is not a number");
                r[i] = v;
            }
            return r;
        }

        static bool IsIndexed(string key, string prefix, out int n)
        {
            n = 0;
            if (!key.StartsWith(prefix, StringComparison.Ordinal)) return false;
            string rest = key.Substring(prefix.Length);
            return rest.Length > 0 && rest.Length <= 4 && int.TryParse(rest, NumberStyles.None, CultureInfo.InvariantCulture, out n);
        }

        /// <summary>Parses and checks the whole file. Throws FormatException naming the line or the key.</summary>
        public static MitoData Parse(string text)
        {
            if (text == null) throw new FormatException("mitochondrion.txt is missing");
            var d = new MitoData();
            var lineOf = new Dictionary<string, int>(StringComparer.Ordinal);
            var known = new HashSet<string>(StringComparer.Ordinal);
            foreach (Tunable t in Tunables) known.Add(t.Name);
            foreach (string k in FitKeys) known.Add(k);
            var chimneyN = new List<int>();
            var legN = new List<int>();
            var outlineN = new List<int>();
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
                if (key.Length == 0 || key.IndexOf(' ') >= 0) throw Bad(line, "expected 'key = value', got '" + s + "'");
                if (lineOf.ContainsKey(key)) throw Bad(line, "'" + key + "' is set twice (first on line " + lineOf[key] + ")");
                lineOf[key] = line;
                int n;
                if (IsIndexed(key, "chimney.", out n))
                {
                    float[] v = Numbers(val, 4, line, key);
                    d.Chimneys.Add(new PaintedChimney { Key = key, BaseX = v[0], BaseY = v[1], TopY = v[2], Radius = v[3] });
                    chimneyN.Add(n);
                }
                else if (IsIndexed(key, "leg.", out n))
                {
                    float[] v = Numbers(val, 5, line, key);
                    d.Legs.Add(new PaintedLeg { Key = key, HullX = v[0], HullY = v[1], FootX = v[2], FootY = v[3], Radius = v[4] });
                    legN.Add(n);
                }
                else if (IsIndexed(key, "outline.", out n))
                {
                    int first = outlineN.IndexOf(n);
                    if (first >= 0) throw Bad(line, "'" + key + "' repeats the outline index " + n + " of '" + d.Outline[first].Key + "'");
                    float[] v = Numbers(val, 2, line, key);
                    d.Outline.Add(new OutlinePoint { Key = key, X = v[0], Y = v[1] });
                    outlineN.Add(n);
                }
                else if (known.Contains(key))
                {
                    d.values[key] = Numbers(val, 1, line, key)[0];
                }
                else throw Bad(line, "unknown key '" + key + "'");
            }
            foreach (Tunable t in Tunables)
            {
                float v;
                if (!d.values.TryGetValue(t.Name, out v)) throw BadKey(t.Name, "missing");
                if (v < t.Min || v > t.Max)
                    throw Bad(lineOf[t.Name], "'" + t.Name + "' = " + v.ToString(CultureInfo.InvariantCulture) + " is outside "
                              + t.Min.ToString(CultureInfo.InvariantCulture) + ".." + t.Max.ToString(CultureInfo.InvariantCulture));
            }
            float smooth = d.values["hullSmoothRings"];
            if (smooth != MathF.Floor(smooth) || ((int)smooth) % 2 == 0)
                throw Bad(lineOf["hullSmoothRings"], "'hullSmoothRings' = " + smooth.ToString(CultureInfo.InvariantCulture) + " must be an odd whole number");
            float caps = d.values["endCapRings"];
            if (caps != MathF.Floor(caps))
                throw Bad(lineOf["endCapRings"], "'endCapRings' = " + caps.ToString(CultureInfo.InvariantCulture) + " must be a whole number");
            float passes = d.values["shapePasses"];
            if (passes != MathF.Floor(passes))
                throw Bad(lineOf["shapePasses"], "'shapePasses' = " + passes.ToString(CultureInfo.InvariantCulture) + " must be a whole number");
            foreach (string k in FitKeys) if (!d.values.ContainsKey(k)) throw BadKey(k, "missing");
            if (d.PaintW < 1f || d.PaintW > 16384f) throw Bad(lineOf["paintW"], "'paintW' must be 1..16384");
            if (d.PaintH < 1f || d.PaintH > 16384f) throw Bad(lineOf["paintH"], "'paintH' must be 1..16384");
            d.CheckX("hullLeft", d.HullLeft, lineOf);
            d.CheckX("hullRight", d.HullRight, lineOf);
            d.CheckY("hullTop", d.HullTop, lineOf);
            d.CheckY("hullBottom", d.HullBottom, lineOf);
            if (d.HullRight <= d.HullLeft) throw Bad(lineOf["hullRight"], "'hullRight' must be right of 'hullLeft'");
            if (d.HullBottom <= d.HullTop) throw Bad(lineOf["hullBottom"], "'hullBottom' must be below 'hullTop'");
            if (d.Chimneys.Count == 0) throw BadKey("chimney.<n>", "there must be at least one chimney");
            if (d.Legs.Count == 0) throw BadKey("leg.<n>", "there must be at least one leg");
            foreach (PaintedChimney c in d.Chimneys)
            {
                int line = lineOf[c.Key];
                d.CheckX(c.Key, c.BaseX, line);
                d.CheckY(c.Key, c.BaseY, line);
                d.CheckY(c.Key, c.TopY, line);
                if (c.TopY >= c.BaseY) throw Bad(line, "'" + c.Key + "': the top must be above the base");
                d.CheckRadius(c.Key, c.Radius, line);
            }
            foreach (PaintedLeg l in d.Legs)
            {
                int line = lineOf[l.Key];
                d.CheckX(l.Key, l.HullX, line);
                d.CheckY(l.Key, l.HullY, line);
                d.CheckX(l.Key, l.FootX, line);
                d.CheckY(l.Key, l.FootY, line);
                d.CheckRadius(l.Key, l.Radius, line);
            }
            if (d.Outline.Count < MinOutlinePoints)
                throw BadKey("outline.<n>", "there must be at least " + MinOutlinePoints + " outline points, got " + d.Outline.Count);
            foreach (OutlinePoint o in d.Outline)
            {
                int line = lineOf[o.Key];
                d.CheckX(o.Key, o.X, line);
                d.CheckY(o.Key, o.Y, line);
            }
            SortByIndex(d.Chimneys, chimneyN);
            SortByIndex(d.Outline, outlineN);
            SortByIndex(d.Legs, legN);
            return d;
        }

        static void SortByIndex<T>(List<T> items, List<int> index)
        {
            var order = new List<int>();
            for (int i = 0; i < items.Count; i++) order.Add(i);
            order.Sort((a, b) => index[a] != index[b] ? index[a].CompareTo(index[b]) : a.CompareTo(b));
            var copy = new List<T>(items);
            for (int i = 0; i < order.Count; i++) items[i] = copy[order[i]];
        }

        void CheckX(string key, float v, Dictionary<string, int> lineOf) { CheckX(key, v, lineOf[key]); }
        void CheckY(string key, float v, Dictionary<string, int> lineOf) { CheckY(key, v, lineOf[key]); }

        void CheckX(string key, float v, int line)
        {
            if (v < 0f || v > PaintW) throw Bad(line, "'" + key + "': x = " + v.ToString(CultureInfo.InvariantCulture) + " is outside the painting (0.." + PaintW.ToString(CultureInfo.InvariantCulture) + ")");
        }

        void CheckY(string key, float v, int line)
        {
            if (v < 0f || v > PaintH) throw Bad(line, "'" + key + "': y = " + v.ToString(CultureInfo.InvariantCulture) + " is outside the painting (0.." + PaintH.ToString(CultureInfo.InvariantCulture) + ")");
        }

        void CheckRadius(string key, float v, int line)
        {
            if (v <= 0f || v > PaintW) throw Bad(line, "'" + key + "': the radius " + v.ToString(CultureInfo.InvariantCulture) + " must be above 0 and inside the painting");
        }
    }
}
