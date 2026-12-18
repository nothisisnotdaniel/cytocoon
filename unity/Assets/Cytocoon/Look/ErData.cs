using System;
using System.Collections.Generic;
using System.Globalization;

namespace Cytocoon.Look
{
    /// <summary>One terrace of the ER proxy: its radius across the screen and the height of its top, world units before erScale.</summary>
    public sealed class ErTerrace
    {
        public string Key;
        public float Radius, Height;
    }

    /// <summary>One chimney measured on the ER painting: the middle of its foot, the middle of its mouth and its half width at the foot (painting px).</summary>
    public sealed class PaintedErChimney
    {
        public string Key;
        public float BaseX, BaseY, TipX, TipY, Radius;
        public PaintPoint Base { get { return new PaintPoint(BaseX, BaseY); } }
        public PaintPoint Tip { get { return new PaintPoint(TipX, TipY); } }
    }

    /// <summary>
    /// The look data of the painted ER (`data/er.txt`, job 065): the tunables, the terraces of the proxy and the fit
    /// data measured on the painting `er-iso-v1.jpg`. Same format as `nucleus.txt`: "key = value" lines, '#' starts a
    /// comment, numbers in the invariant culture. Anything wrong (a malformed line, an unknown or repeated key, a
    /// missing key, a value outside its range, a whole-number tunable that is not whole, a fit pixel outside the
    /// painting, a stack box with left ≥ right or top ≥ bottom, fewer than MinTerraces or more than MaxTerraces
    /// terraces, a terrace that is not narrower and higher than the one below, a footprint (widest terrace × erScale)
    /// above footprintMax, a chimney whose tip is not above its foot, more than MaxChimneys chimneys, or terrace or
    /// chimney numbers with a gap) throws a FormatException naming the line or the key.
    /// </summary>
    public sealed class ErData
    {
        public const string File = "er.txt";
        public const int MinTerraces = 3, MaxTerraces = 8, MaxChimneys = 12;

        /// <summary>The tunables, with their ranges.</summary>
        public static readonly MitoData.Tunable[] Tunables =
        {
            new MitoData.Tunable("erScale", 0.6f, 1.6f),
            new MitoData.Tunable("depthRatio", 0.2f, 1.0f),
            new MitoData.Tunable("terraceSides", 12f, 96f),
            new MitoData.Tunable("chimneySides", 4f, 16f),
            new MitoData.Tunable("chimneyTaper", 0.3f, 1.0f),
            new MitoData.Tunable("growPx", 0f, 8f),
            new MitoData.Tunable("bleedPx", 0f, 32f),
            new MitoData.Tunable("keyTolerance", 0.0f, 0.3f),
            new MitoData.Tunable("footprintMax", 0.6f, 0.9f),
            new MitoData.Tunable("shadeAmount", 0.0f, 1.0f),
            new MitoData.Tunable("outlinePx", 0.0f, 4.0f),
            new MitoData.Tunable("closeUpSize", 0.8f, 3.0f),
        };

        /// <summary>The tunables that must be whole numbers.</summary>
        public static readonly string[] WholeTunables = { "terraceSides", "chimneySides" };

        /// <summary>The fit data, measured on the painting (painting px, y down), besides the chimney lines.</summary>
        public static readonly string[] FitKeys = { "paintW", "paintH", "stackLeft", "stackRight", "stackTop", "stackBottom" };

        readonly Dictionary<string, float> values = new Dictionary<string, float>(StringComparer.Ordinal);

        /// <summary>The terraces from the lowest up, and the painted chimneys, in the order of their numbers.</summary>
        public readonly List<ErTerrace> Terraces = new List<ErTerrace>();
        public readonly List<PaintedErChimney> Chimneys = new List<PaintedErChimney>();

        public float ErScale { get { return values["erScale"]; } }
        public float DepthRatio { get { return values["depthRatio"]; } }
        public int TerraceSides { get { return (int)values["terraceSides"]; } }
        public int ChimneySides { get { return (int)values["chimneySides"]; } }
        public float ChimneyTaper { get { return values["chimneyTaper"]; } }
        public float GrowPx { get { return values["growPx"]; } }
        public float BleedPx { get { return values["bleedPx"]; } }
        public float KeyTolerance { get { return values["keyTolerance"]; } }
        public float FootprintMax { get { return values["footprintMax"]; } }
        public float ShadeAmount { get { return values["shadeAmount"]; } }
        public float OutlinePx { get { return values["outlinePx"]; } }
        public float CloseUpSize { get { return values["closeUpSize"]; } }
        public float PaintW { get { return values["paintW"]; } }
        public float PaintH { get { return values["paintH"]; } }
        public float StackLeft { get { return values["stackLeft"]; } }
        public float StackRight { get { return values["stackRight"]; } }
        public float StackTop { get { return values["stackTop"]; } }
        public float StackBottom { get { return values["stackBottom"]; } }

        /// <summary>The widest terrace's radius in the cell: the room the ER takes on the floor, world units.</summary>
        public float Footprint { get { return Terraces[0].Radius * ErScale; } }

        /// <summary>The height of the highest terrace in the cell, world units.</summary>
        public float Height { get { return Terraces[Terraces.Count - 1].Height * ErScale; } }

        /// <summary>The value of a tunable or fit number by its name in the file.</summary>
        public float Get(string key) { return values[key]; }

        /// <summary>The background colour of the painting, #2A1A1D (ART.md), as 0xRRGGBB.</summary>
        public const int Background = MitoData.Background;

        ErData() { }

        static Exception Bad(int line, string what) { return new FormatException(File + " line " + line + ": " + what); }
        static Exception BadKey(string key, string what) { return new FormatException(File + " key '" + key + "': " + what); }
        static string N(float v) { return v.ToString(CultureInfo.InvariantCulture); }

        /// <summary>"terrace.3" gives 3; a number with a leading zero, a sign or more than four digits is not one.</summary>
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
        public static ErData Parse(string text)
        {
            if (text == null) throw new FormatException(File + " is missing");
            var d = new ErData();
            var lineOf = new Dictionary<string, int>(StringComparer.Ordinal);
            var known = new HashSet<string>(StringComparer.Ordinal);
            foreach (MitoData.Tunable t in Tunables) known.Add(t.Name);
            foreach (string k in FitKeys) known.Add(k);
            var terraceN = new List<int>();
            var chimneyN = new List<int>();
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
                if (IsIndexed(key, "terrace.", out n))
                {
                    float[] v = Numbers(val, 2, line, key);
                    d.Terraces.Add(new ErTerrace { Key = key, Radius = v[0], Height = v[1] });
                    terraceN.Add(n);
                }
                else if (IsIndexed(key, "chimney.", out n))
                {
                    float[] v = Numbers(val, 5, line, key);
                    d.Chimneys.Add(new PaintedErChimney { Key = key, BaseX = v[0], BaseY = v[1], TipX = v[2], TipY = v[3], Radius = v[4] });
                    chimneyN.Add(n);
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
            foreach (string k in new[] { "stackLeft", "stackRight" }) d.CheckX(k, d.values[k], lineOf[k]);
            foreach (string k in new[] { "stackTop", "stackBottom" }) d.CheckY(k, d.values[k], lineOf[k]);
            if (d.StackRight <= d.StackLeft) throw Bad(lineOf["stackRight"], "'stackRight' must be right of 'stackLeft'");
            if (d.StackBottom <= d.StackTop) throw Bad(lineOf["stackBottom"], "'stackBottom' must be below 'stackTop'");

            if (d.Terraces.Count < MinTerraces) throw BadKey("terrace.<n>", "there are " + d.Terraces.Count + " terraces, at least " + MinTerraces + " are needed");
            if (d.Terraces.Count > MaxTerraces) throw BadKey("terrace.<n>", "there are " + d.Terraces.Count + " terraces, at most " + MaxTerraces + " are allowed");
            if (d.Chimneys.Count > MaxChimneys) throw BadKey("chimney.<n>", "there are " + d.Chimneys.Count + " chimneys, at most " + MaxChimneys + " are allowed");
            CheckNumbering("terrace.", terraceN);
            CheckNumbering("chimney.", chimneyN);
            SortByIndex(d.Terraces, terraceN);
            SortByIndex(d.Chimneys, chimneyN);
            for (int i = 0; i < d.Terraces.Count; i++)
            {
                ErTerrace t = d.Terraces[i];
                int line = lineOf[t.Key];
                if (t.Radius <= 0f || t.Radius > 2f) throw Bad(line, "'" + t.Key + "': the radius " + N(t.Radius) + " must be above 0 and at most 2");
                if (t.Height <= 0f || t.Height > 2f) throw Bad(line, "'" + t.Key + "': the height " + N(t.Height) + " must be above 0 and at most 2");
                if (i == 0) continue;
                ErTerrace below = d.Terraces[i - 1];
                if (t.Radius >= below.Radius) throw Bad(line, "'" + t.Key + "': the radius " + N(t.Radius) + " must be below the radius " + N(below.Radius) + " of '" + below.Key + "'");
                if (t.Height <= below.Height) throw Bad(line, "'" + t.Key + "': the height " + N(t.Height) + " must be above the height " + N(below.Height) + " of '" + below.Key + "'");
            }
            if (d.Footprint > d.FootprintMax)
                throw Bad(lineOf[d.Terraces[0].Key], "'" + d.Terraces[0].Key + "': the footprint " + N(d.Footprint) + " (radius × erScale) is above footprintMax " + N(d.FootprintMax));
            foreach (PaintedErChimney c in d.Chimneys)
            {
                int line = lineOf[c.Key];
                d.CheckX(c.Key, c.BaseX, line);
                d.CheckY(c.Key, c.BaseY, line);
                d.CheckX(c.Key, c.TipX, line);
                d.CheckY(c.Key, c.TipY, line);
                if (c.TipY >= c.BaseY) throw Bad(line, "'" + c.Key + "': the tip (y " + N(c.TipY) + ") must be above the foot (y " + N(c.BaseY) + ")");
                if (c.Radius <= 0f || c.Radius > d.PaintW) throw Bad(line, "'" + c.Key + "': the radius " + N(c.Radius) + " must be above 0 and inside the painting");
            }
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
    }
}
