using System;
using System.Collections.Generic;
using System.Globalization;

namespace Cytocoon.Look
{
    /// <summary>
    /// The look data of the painted membrane (`data/membrane.txt`, job 058): the tunables and the fit data measured
    /// on the painting `membrane-iso-v1.jpg`. Same format as `mitochondrion.txt`: "key = value" lines, '#' starts a
    /// comment, numbers in the invariant culture. Anything wrong (a malformed line, an unknown or repeated key, a
    /// missing key, a value outside its range, wallSegments or rimSegments not whole, a fit pixel outside the
    /// painting, an inner box not strictly inside the outer box, floorBackY not between outerTop and innerBottom, a
    /// rounded top that would reach below the floor) throws a FormatException naming the line or the key.
    /// </summary>
    public sealed class MembraneData
    {
        public const string File = "membrane.txt";

        /// <summary>The tunables of the spec's table, with their ranges.</summary>
        public static readonly MitoData.Tunable[] Tunables =
        {
            new MitoData.Tunable("wallHeight", 0.3f, 1.2f),
            new MitoData.Tunable("wallThickness", 0.2f, 0.9f),
            new MitoData.Tunable("wallSegments", 48f, 256f),
            new MitoData.Tunable("rimSegments", 2f, 12f),
            new MitoData.Tunable("wallGrowPx", 0f, 24f),
            new MitoData.Tunable("bleedPx", 0f, 24f),
            new MitoData.Tunable("keyTolerance", 0.0f, 0.3f),
            new MitoData.Tunable("fitTolerancePx", 1f, 48f),
            new MitoData.Tunable("shadeAmount", 0.0f, 1.0f),
            new MitoData.Tunable("outlinePx", 0.0f, 4.0f),
            new MitoData.Tunable("closeUpSize", 0.5f, 6.5f),
        };

        /// <summary>The fit data, measured on the painting (painting px, y down).</summary>
        public static readonly string[] FitKeys =
        {
            "paintW", "paintH", "outerLeft", "outerRight", "outerTop", "outerBottom",
            "innerLeft", "innerRight", "innerTop", "innerBottom", "floorBackY",
        };

        readonly Dictionary<string, float> values = new Dictionary<string, float>(StringComparer.Ordinal);

        public float WallHeight { get { return values["wallHeight"]; } }
        public float WallThickness { get { return values["wallThickness"]; } }
        public int WallSegments { get { return (int)values["wallSegments"]; } }
        public int RimSegments { get { return (int)values["rimSegments"]; } }
        public float WallGrowPx { get { return values["wallGrowPx"]; } }
        public float BleedPx { get { return values["bleedPx"]; } }
        public float KeyTolerance { get { return values["keyTolerance"]; } }
        public float FitTolerancePx { get { return values["fitTolerancePx"]; } }
        public float ShadeAmount { get { return values["shadeAmount"]; } }
        public float OutlinePx { get { return values["outlinePx"]; } }
        public float CloseUpSize { get { return values["closeUpSize"]; } }
        public float PaintW { get { return values["paintW"]; } }
        public float PaintH { get { return values["paintH"]; } }
        public float OuterLeft { get { return values["outerLeft"]; } }
        public float OuterRight { get { return values["outerRight"]; } }
        public float OuterTop { get { return values["outerTop"]; } }
        public float OuterBottom { get { return values["outerBottom"]; } }
        public float InnerLeft { get { return values["innerLeft"]; } }
        public float InnerRight { get { return values["innerRight"]; } }
        public float InnerTop { get { return values["innerTop"]; } }
        public float InnerBottom { get { return values["innerBottom"]; } }
        public float FloorBackY { get { return values["floorBackY"]; } }

        /// <summary>The value of a tunable or fit number by its name in the file.</summary>
        public float Get(string key) { return values[key]; }

        /// <summary>The background colour of the painting, #2A1A1D (ART.md), as 0xRRGGBB.</summary>
        public const int Background = MitoData.Background;

        MembraneData() { }

        static Exception Bad(int line, string what) { return new FormatException(File + " line " + line + ": " + what); }
        static Exception BadKey(string key, string what) { return new FormatException(File + " key '" + key + "': " + what); }
        static string N(float v) { return v.ToString(CultureInfo.InvariantCulture); }

        /// <summary>Parses and checks the whole file. Throws FormatException naming the line or the key.</summary>
        public static MembraneData Parse(string text)
        {
            if (text == null) throw new FormatException(File + " is missing");
            var d = new MembraneData();
            var lineOf = new Dictionary<string, int>(StringComparer.Ordinal);
            var known = new HashSet<string>(StringComparer.Ordinal);
            foreach (MitoData.Tunable t in Tunables) known.Add(t.Name);
            foreach (string k in FitKeys) known.Add(k);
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
                if (!known.Contains(key)) throw Bad(line, "unknown key '" + key + "'");
                if (lineOf.ContainsKey(key)) throw Bad(line, "'" + key + "' is set twice (first on line " + lineOf[key] + ")");
                lineOf[key] = line;
                float v;
                if (val.IndexOf(' ') >= 0 || val.IndexOf('\t') >= 0
                    || !float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out v) || float.IsNaN(v) || float.IsInfinity(v))
                    throw Bad(line, "'" + key + "' has '" + val + "', which is not one number");
                d.values[key] = v;
            }
            foreach (MitoData.Tunable t in Tunables)
            {
                float v;
                if (!d.values.TryGetValue(t.Name, out v)) throw BadKey(t.Name, "missing");
                if (v < t.Min || v > t.Max)
                    throw Bad(lineOf[t.Name], "'" + t.Name + "' = " + N(v) + " is outside " + N(t.Min) + ".." + N(t.Max));
            }
            foreach (string k in new[] { "wallSegments", "rimSegments" })
                if (d.values[k] != MathF.Floor(d.values[k]))
                    throw Bad(lineOf[k], "'" + k + "' = " + N(d.values[k]) + " must be a whole number");
            if (d.WallHeight < d.WallThickness / 2f)
                throw Bad(lineOf["wallHeight"], "'wallHeight' = " + N(d.WallHeight) + " must be at least half of 'wallThickness' ("
                          + N(d.WallThickness) + "), or the rounded top reaches below the floor");
            foreach (string k in FitKeys) if (!d.values.ContainsKey(k)) throw BadKey(k, "missing");
            if (d.PaintW < 1f || d.PaintW > 16384f) throw Bad(lineOf["paintW"], "'paintW' must be 1..16384");
            if (d.PaintH < 1f || d.PaintH > 16384f) throw Bad(lineOf["paintH"], "'paintH' must be 1..16384");
            foreach (string k in new[] { "outerLeft", "outerRight", "innerLeft", "innerRight" })
                if (d.values[k] < 0f || d.values[k] > d.PaintW)
                    throw Bad(lineOf[k], "'" + k + "': x = " + N(d.values[k]) + " is outside the painting (0.." + N(d.PaintW) + ")");
            foreach (string k in new[] { "outerTop", "outerBottom", "innerTop", "innerBottom", "floorBackY" })
                if (d.values[k] < 0f || d.values[k] > d.PaintH)
                    throw Bad(lineOf[k], "'" + k + "': y = " + N(d.values[k]) + " is outside the painting (0.." + N(d.PaintH) + ")");
            if (d.OuterRight <= d.OuterLeft) throw Bad(lineOf["outerRight"], "'outerRight' must be right of 'outerLeft'");
            if (d.OuterBottom <= d.OuterTop) throw Bad(lineOf["outerBottom"], "'outerBottom' must be below 'outerTop'");
            if (d.InnerLeft <= d.OuterLeft) throw Bad(lineOf["innerLeft"], "'innerLeft' must be right of 'outerLeft' (inside the outer box)");
            if (d.InnerRight >= d.OuterRight) throw Bad(lineOf["innerRight"], "'innerRight' must be left of 'outerRight' (inside the outer box)");
            if (d.InnerTop <= d.OuterTop) throw Bad(lineOf["innerTop"], "'innerTop' must be below 'outerTop' (inside the outer box)");
            if (d.InnerBottom >= d.OuterBottom) throw Bad(lineOf["innerBottom"], "'innerBottom' must be above 'outerBottom' (inside the outer box)");
            if (d.InnerRight <= d.InnerLeft) throw Bad(lineOf["innerRight"], "'innerRight' must be right of 'innerLeft'");
            if (d.InnerBottom <= d.InnerTop) throw Bad(lineOf["innerBottom"], "'innerBottom' must be below 'innerTop'");
            if (d.FloorBackY <= d.OuterTop || d.FloorBackY >= d.InnerBottom)
                throw Bad(lineOf["floorBackY"], "'floorBackY' must lie between 'outerTop' and 'innerBottom'");
            return d;
        }
    }
}
