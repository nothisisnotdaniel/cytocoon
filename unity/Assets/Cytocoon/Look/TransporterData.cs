using System;
using System.Collections.Generic;
using System.Globalization;

namespace Cytocoon.Look
{
    /// <summary>A box measured on a painting (painting px, y down).</summary>
    public readonly struct PaintBox
    {
        public readonly float Left, Top, Right, Bottom;
        public PaintBox(float left, float top, float right, float bottom) { Left = left; Top = top; Right = right; Bottom = bottom; }
        public float Width { get { return Right - Left; } }
        public float Height { get { return Bottom - Top; } }

        /// <summary>The smallest box that holds both.</summary>
        public PaintBox Union(PaintBox o)
        {
            return new PaintBox(Math.Min(Left, o.Left), Math.Min(Top, o.Top), Math.Max(Right, o.Right), Math.Max(Bottom, o.Bottom));
        }

        /// <summary>The largest gap between the sides of the two boxes.</summary>
        public float GapTo(PaintBox o)
        {
            return Math.Max(Math.Max(Math.Abs(Left - o.Left), Math.Abs(Right - o.Right)), Math.Max(Math.Abs(Top - o.Top), Math.Abs(Bottom - o.Bottom)));
        }

        public override string ToString()
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            return Left.ToString("0.#", c) + " " + Top.ToString("0.#", c) + " " + Right.ToString("0.#", c) + " " + Bottom.ToString("0.#", c);
        }
    }

    /// <summary>
    /// The look data of the painted transporter (`data/transporter.txt`, jobs 060 and 062): the tunables and the fit data
    /// measured on the painting `transporter-iso-v1.jpg`. Same format as `membrane.txt` and `nucleus.txt`: "key = value"
    /// lines, '#' starts a comment, numbers in the invariant culture. Anything wrong throws a FormatException naming
    /// the line or the key: a malformed line, an unknown or repeated key, a missing key, a value outside its range, a
    /// whole-number tunable that is not whole, a box with left ≥ right or top ≥ bottom or a corner outside the
    /// painting, parts out of order (the head's top y not smaller than the stalk's top y, or the stalk's top y not
    /// smaller than the collar's top y), a stalk box not narrower than both the collar and the head box, stalkRadius
    /// not smaller than both collarRadius and headRadius, a machine taller than heightMax
    /// (collarHeight − collarSink + stalkHeight + headHeight), or (job 062, the placement) a ringStride that is not
    /// smaller than ringPlaces or shares a factor with it.
    /// </summary>
    public sealed class TransporterData
    {
        public const string File = "transporter.txt";

        /// <summary>The tunables of the spec's table, with their ranges.</summary>
        public static readonly MitoData.Tunable[] Tunables =
        {
            new MitoData.Tunable("collarRadius", 0.15f, 0.45f),
            new MitoData.Tunable("collarHeight", 0.04f, 0.3f),
            new MitoData.Tunable("collarSink", 0.0f, 0.2f),
            new MitoData.Tunable("stalkRadius", 0.03f, 0.2f),
            new MitoData.Tunable("stalkHeight", 0.1f, 0.7f),
            new MitoData.Tunable("headRadius", 0.12f, 0.45f),
            new MitoData.Tunable("headHeight", 0.1f, 0.6f),
            new MitoData.Tunable("sides", 8f, 64f),
            new MitoData.Tunable("headRings", 3f, 24f),
            new MitoData.Tunable("heightMax", 0.6f, 1.0f),
            new MitoData.Tunable("growPx", 0f, 8f),
            new MitoData.Tunable("bleedPx", 0f, 24f),
            new MitoData.Tunable("keyTolerance", 0.0f, 0.3f),
            new MitoData.Tunable("fitTolerancePx", 1f, 16f),
            new MitoData.Tunable("scaleTolerance", 0.0f, 0.3f),
            new MitoData.Tunable("shadeAmount", 0.0f, 1.0f),
            new MitoData.Tunable("outlinePx", 0.0f, 4.0f),
            new MitoData.Tunable("closeUpSize", 0.3f, 3.0f),
            // placement (job 062)
            new MitoData.Tunable("wallGap", 0.02f, 0.5f),
            new MitoData.Tunable("organelleGap", 0.0f, 0.5f),
            new MitoData.Tunable("ringPlaces", 6f, 16f),
            new MitoData.Tunable("ringStride", 1f, 15f),
            new MitoData.Tunable("ringStartDeg", 0f, 360f),
        };

        /// <summary>The tunables that must be whole numbers.</summary>
        public static readonly string[] WholeTunables = { "sides", "headRings", "ringPlaces", "ringStride" };

        /// <summary>The painting's size (painting px).</summary>
        public static readonly string[] SizeKeys = { "paintW", "paintH" };

        /// <summary>The boxes measured on the painting: left top right bottom (painting px, y down).</summary>
        public static readonly string[] BoxKeys = { "collar", "stalk", "head" };

        readonly Dictionary<string, float> values = new Dictionary<string, float>(StringComparer.Ordinal);
        readonly Dictionary<string, PaintBox> boxes = new Dictionary<string, PaintBox>(StringComparer.Ordinal);

        public float CollarRadius { get { return values["collarRadius"]; } }
        public float CollarHeight { get { return values["collarHeight"]; } }
        public float CollarSink { get { return values["collarSink"]; } }
        public float StalkRadius { get { return values["stalkRadius"]; } }
        public float StalkHeight { get { return values["stalkHeight"]; } }
        public float HeadRadius { get { return values["headRadius"]; } }
        public float HeadHeight { get { return values["headHeight"]; } }
        public int Sides { get { return (int)values["sides"]; } }
        public int HeadRings { get { return (int)values["headRings"]; } }
        public float HeightMax { get { return values["heightMax"]; } }
        public float GrowPx { get { return values["growPx"]; } }
        public float BleedPx { get { return values["bleedPx"]; } }
        public float KeyTolerance { get { return values["keyTolerance"]; } }
        public float FitTolerancePx { get { return values["fitTolerancePx"]; } }
        public float ScaleTolerance { get { return values["scaleTolerance"]; } }
        public float ShadeAmount { get { return values["shadeAmount"]; } }
        public float OutlinePx { get { return values["outlinePx"]; } }
        public float CloseUpSize { get { return values["closeUpSize"]; } }
        public float WallGap { get { return values["wallGap"]; } }
        public float OrganelleGap { get { return values["organelleGap"]; } }
        public int RingPlaces { get { return (int)values["ringPlaces"]; } }
        public int RingStride { get { return (int)values["ringStride"]; } }
        public float RingStartDeg { get { return values["ringStartDeg"]; } }
        public float PaintW { get { return values["paintW"]; } }
        public float PaintH { get { return values["paintH"]; } }
        public PaintBox Collar { get { return boxes["collar"]; } }
        public PaintBox Stalk { get { return boxes["stalk"]; } }
        public PaintBox Head { get { return boxes["head"]; } }

        /// <summary>The height of the proxy's highest point (the apex) above its base.</summary>
        public float Height { get { return CollarHeight - CollarSink + StalkHeight + HeadHeight; } }

        /// <summary>The widest horizontal radius of the painted machine: the larger of collarRadius and headRadius.</summary>
        public float MachineRadius { get { return Math.Max(CollarRadius, HeadRadius); } }

        /// <summary>The largest whole number that divides both (a, b ≥ 1).</summary>
        public static int CommonFactor(int a, int b)
        {
            while (b != 0) { int t = a % b; a = b; b = t; }
            return a;
        }

        /// <summary>The value of a tunable or size by its name in the file.</summary>
        public float Get(string key) { return values[key]; }

        /// <summary>The background colour of the painting, #2A1A1D (ART.md), as 0xRRGGBB.</summary>
        public const int Background = MitoData.Background;

        TransporterData() { }

        static Exception Bad(int line, string what) { return new FormatException(File + " line " + line + ": " + what); }
        static Exception BadKey(string key, string what) { return new FormatException(File + " key '" + key + "': " + what); }
        static string N(float v) { return v.ToString(CultureInfo.InvariantCulture); }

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
        public static TransporterData Parse(string text)
        {
            if (text == null) throw new FormatException(File + " is missing");
            var d = new TransporterData();
            var lineOf = new Dictionary<string, int>(StringComparer.Ordinal);
            var known = new HashSet<string>(StringComparer.Ordinal);
            foreach (MitoData.Tunable t in Tunables) known.Add(t.Name);
            foreach (string k in SizeKeys) known.Add(k);
            var boxKeys = new HashSet<string>(BoxKeys, StringComparer.Ordinal);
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
                if (boxKeys.Contains(key))
                {
                    float[] v = Numbers(val, 4, line, key);
                    d.boxes[key] = new PaintBox(v[0], v[1], v[2], v[3]);
                }
                else if (known.Contains(key)) d.values[key] = Numbers(val, 1, line, key)[0];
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
            if (d.RingStride >= d.RingPlaces)
                throw Bad(lineOf["ringStride"], "'ringStride' = " + N(d.RingStride) + " must be smaller than 'ringPlaces' (" + N(d.RingPlaces) + ")");
            if (CommonFactor(d.RingPlaces, d.RingStride) != 1)
                throw Bad(lineOf["ringStride"], "'ringStride' = " + N(d.RingStride) + " shares the factor " + CommonFactor(d.RingPlaces, d.RingStride)
                          + " with 'ringPlaces' (" + N(d.RingPlaces) + "), so a lap would not visit every place");
            foreach (string k in SizeKeys) if (!d.values.ContainsKey(k)) throw BadKey(k, "missing");
            foreach (string k in BoxKeys) if (!d.boxes.ContainsKey(k)) throw BadKey(k, "missing");
            if (d.PaintW < 1f || d.PaintW > 16384f) throw Bad(lineOf["paintW"], "'paintW' must be 1..16384");
            if (d.PaintH < 1f || d.PaintH > 16384f) throw Bad(lineOf["paintH"], "'paintH' must be 1..16384");
            foreach (string k in BoxKeys)
            {
                PaintBox b = d.boxes[k];
                int line = lineOf[k];
                if (b.Left >= b.Right) throw Bad(line, "'" + k + "': left " + N(b.Left) + " must be smaller than right " + N(b.Right));
                if (b.Top >= b.Bottom) throw Bad(line, "'" + k + "': top " + N(b.Top) + " must be smaller than bottom " + N(b.Bottom));
                if (b.Left < 0f || b.Right > d.PaintW) throw Bad(line, "'" + k + "': x " + N(b.Left) + ".." + N(b.Right) + " is outside the painting (0.." + N(d.PaintW) + ")");
                if (b.Top < 0f || b.Bottom > d.PaintH) throw Bad(line, "'" + k + "': y " + N(b.Top) + ".." + N(b.Bottom) + " is outside the painting (0.." + N(d.PaintH) + ")");
            }
            if (d.Head.Top >= d.Stalk.Top)
                throw Bad(lineOf["head"], "'head': its top y " + N(d.Head.Top) + " must be smaller than the stalk's top y " + N(d.Stalk.Top) + " (the head sits above the stalk)");
            if (d.Stalk.Top >= d.Collar.Top)
                throw Bad(lineOf["stalk"], "'stalk': its top y " + N(d.Stalk.Top) + " must be smaller than the collar's top y " + N(d.Collar.Top) + " (the stalk rises above the collar)");
            if (d.Stalk.Width >= d.Collar.Width || d.Stalk.Width >= d.Head.Width)
                throw Bad(lineOf["stalk"], "'stalk': its box (" + N(d.Stalk.Width) + " px wide) must be narrower than the collar box (" + N(d.Collar.Width)
                          + ") and the head box (" + N(d.Head.Width) + ")");
            if (d.StalkRadius >= d.CollarRadius || d.StalkRadius >= d.HeadRadius)
                throw Bad(lineOf["stalkRadius"], "'stalkRadius' = " + N(d.StalkRadius) + " must be smaller than 'collarRadius' (" + N(d.CollarRadius)
                          + ") and 'headRadius' (" + N(d.HeadRadius) + ")");
            if (d.Height > d.HeightMax)
                throw Bad(lineOf["heightMax"], "the machine is " + N(d.Height) + " high (collarHeight - collarSink + stalkHeight + headHeight), more than 'heightMax' = " + N(d.HeightMax));
            return d;
        }
    }
}
