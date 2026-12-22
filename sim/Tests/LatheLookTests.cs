using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Cytocoon.Core;
using Cytocoon.Look;

namespace Cytocoon.Sim.Tests
{
    /// <summary>The painted ribosome, vacuole and lysosome (job 071): their look data, lathe proxies, projections and wiring.</summary>
    public static class LatheFixtures
    {
        public static string Text(string file) { return File.ReadAllText(Path.Combine(Program.DataDir(TestRunner.Root), file)); }
        public static LatheData Data(string file) { return LatheData.Parse(Text(file), file); }
        public static string Source(string folder, string file) { return File.ReadAllText(Path.Combine(TestRunner.Root, "unity", "Assets", "Cytocoon", folder, file)).Replace("\r\n", "\n"); }

        /// <summary>The real data with the line of key replaced by the given line (or removed when null).</summary>
        public static string Replace(string file, string key, string line)
        {
            var lines = new List<string>(Text(file).Replace("\r\n", "\n").Split('\n'));
            var rx = new Regex("^\\s*" + Regex.Escape(key) + "\\s*=");
            bool found = false;
            for (int i = lines.Count - 1; i >= 0; i--)
                if (rx.IsMatch(lines[i]))
                {
                    found = true;
                    if (line == null) lines.RemoveAt(i); else lines[i] = line;
                }
            if (!found) throw new AssertFailed(key + " is in " + file);
            return string.Join("\n", lines);
        }

        public static string N(float v) { return v.ToString(CultureInfo.InvariantCulture); }

        /// <summary>The text between the first `from` and the next `to` after it.</summary>
        public static string Between(string s, string from, string to)
        {
            int a = s.IndexOf(from, StringComparison.Ordinal);
            if (a < 0) throw new AssertFailed("'" + from + "' is in the source");
            int b = s.IndexOf(to, a + from.Length, StringComparison.Ordinal);
            if (b < 0) throw new AssertFailed("'" + to + "' follows '" + from + "'");
            return s.Substring(a, b - a);
        }
    }

    public static class LatheDataTests
    {
        /// <summary>AC-2: the three real files parse, every tunable is inside its range, the rings follow rule 1, the box lies in the painting.</summary>
        [Test]
        public static void RealLatheDataIsValid()
        {
            foreach (string file in LatheData.Files)
            {
                LatheData d = LatheFixtures.Data(file);
                foreach (MitoData.Tunable t in LatheData.TunablesFor(file))
                {
                    float v = d.Get(t.Name);
                    Assert.True(v >= t.Min && v <= t.Max, file + ": " + t.Name + " = " + v + " is inside " + t.Min + ".." + t.Max);
                }
                Assert.True(d.Rings.Count >= LatheData.MinRings && d.Rings.Count <= LatheData.MaxRings, file + ": 2..24 rings");
                Assert.True(d.Rings[0].Height == 0f, file + ": ring.1 is on the floor");
                for (int i = 0; i < d.Rings.Count; i++)
                {
                    Assert.True(d.Rings[i].Key == "ring." + (i + 1), file + ": the rings are in order");
                    if (i > 0) Assert.True(d.Rings[i].Height > d.Rings[i - 1].Height, file + ": ring heights strictly increase");
                    Assert.True(d.Rings[i].Radius > 0f || i == d.Rings.Count - 1 && d.Rings[i].Radius == 0f, file + ": only the last ring may be an apex");
                }
                Assert.True(d.Rings[d.Rings.Count - 1].Height <= d.HeightMax, file + ": the top is at most heightMax");
                Assert.True(d.WidestRadius * (1f + d.Pulse) <= d.FootprintMax + LatheData.Epsilon, file + ": the widest ring × (1 + pulse) is at most footprintMax");
                Assert.True(d.BoxLeft >= 0f && d.BoxRight <= d.PaintW && d.BoxLeft < d.BoxRight, file + ": the box is inside the painting across");
                Assert.True(d.BoxTop >= 0f && d.BoxBottom <= d.PaintH && d.BoxTop < d.BoxBottom, file + ": the box is inside the painting down");
            }
            Assert.True(LatheFixtures.Data(LatheData.Vacuole).Pulse == 0f, "the vacuole stands still");
            Assert.True(LatheFixtures.Data(LatheData.Lysosome).Pulse == 0f, "the lysosome stands still");
            Assert.True(LatheFixtures.Data(LatheData.Ribosome).Pulse > 0f, "the ribosome swells");
        }

        /// <summary>AC-3: each bad file throws a FormatException naming the file and the line or the key.</summary>
        [Test]
        public static void BadLatheDataIsRefused()
        {
            foreach (string file in LatheData.Files)
            {
                LatheData real = LatheFixtures.Data(file);
                LatheRing r1 = real.Rings[0], r2 = real.Rings[1];
                int last = real.Rings.Count;
                // every bad value is made from the real data, so a refit keeps each case bad
                var bad = new List<string>
                {
                    LatheFixtures.Text(file) + "\nno equals sign\n",                                    // a malformed line
                    LatheFixtures.Text(file) + "\nwobble = 1\n",                                        // an unknown key
                    LatheFixtures.Text(file) + "\nsides = 24\n",                                        // a key set twice
                    LatheFixtures.Replace(file, "box", null),                                           // a missing box
                    OnlyRingOne(file, real),                                                            // one ring only
                    LatheFixtures.Replace(file, "ring.2", null),                                        // ring.3 without ring.2 (or too few rings)
                    LatheFixtures.Replace(file, "ring.1", "ring.1 = " + LatheFixtures.N(r1.Radius) + " 0.05"),   // ring.1 above the floor
                    LatheFixtures.Replace(file, "ring.2", "ring.2 = " + LatheFixtures.N(r2.Radius) + " 0"),      // two rings at the same height
                    LatheFixtures.Replace(file, "ring.2", "ring.2 = 0 " + LatheFixtures.N(r2.Height)),           // a middle ring with radius 0
                    LatheFixtures.Replace(file, "sides", "sides = 24.5"),                               // not whole
                    LatheFixtures.Replace(file, "depthRatio", "depthRatio = 1.2"),                      // outside its range
                    LatheFixtures.Replace(file, "box", "box = " + LatheFixtures.N(real.BoxRight) + " " + LatheFixtures.N(real.BoxTop) + " " + LatheFixtures.N(real.BoxLeft) + " " + LatheFixtures.N(real.BoxBottom)),   // left ≥ right
                    LatheFixtures.Replace(file, "box", "box = " + LatheFixtures.N(real.BoxLeft) + " " + LatheFixtures.N(real.BoxTop) + " " + LatheFixtures.N(real.BoxRight) + " " + LatheFixtures.N(real.PaintH + 1f)),   // a corner outside
                    LatheFixtures.Replace(file, "heightMax", "heightMax = " + LatheFixtures.N(Math.Max(0.1f, real.Rings[last - 1].Height - 0.01f))),   // the last ring above heightMax
                    LatheFixtures.Replace(file, "footprintMax", "footprintMax = " + LatheFixtures.N(Math.Max(0.1f, real.WidestRadius * (1f + real.Pulse) - 0.01f))),   // too wide
                    LatheFixtures.Replace(file, "keyTolerance", "keyTolerance = 8"),                    // the 0..255 scale is not the file's
                    LatheFixtures.Replace(file, "paintW", null),                                        // missing fit data
                    LatheFixtures.Replace(file, "ring.1", "ring.1 = " + LatheFixtures.N(r1.Radius)),    // one number short
                };
                for (int i = 0; i < bad.Count; i++)
                {
                    string message = null;
                    try { LatheData.Parse(bad[i], file); }
                    catch (FormatException e) { message = e.Message; }
                    Assert.True(message != null, file + " case " + i + " throws FormatException");
                    Assert.True(message.StartsWith(file, StringComparison.Ordinal) && (message.Contains(" line ") || message.Contains(" key ")),
                                file + " case " + i + " names the line or the key: " + message);
                }
                // ring.3 without ring.2 where there are three rings or more: a gap in the numbers
                if (real.Rings.Count >= 3)
                {
                    string gap = LatheFixtures.Replace(file, "ring.2", null);
                    string message = null;
                    try { LatheData.Parse(gap, file); }
                    catch (FormatException e) { message = e.Message; }
                    Assert.True(message != null && message.Contains("ring.2"), file + ": the gap names ring.2: " + message);
                }
                Assert.Throws<FormatException>(() => LatheData.Parse(null, file), file + ": no text");
            }
        }

        static string OnlyRingOne(string file, LatheData real)
        {
            string text = LatheFixtures.Text(file);
            for (int i = 2; i <= real.Rings.Count; i++) text = ReplaceIn(text, "ring." + i);
            return text;
        }

        static string ReplaceIn(string text, string key)
        {
            var lines = new List<string>(text.Replace("\r\n", "\n").Split('\n'));
            var rx = new Regex("^\\s*" + Regex.Escape(key) + "\\s*=");
            lines.RemoveAll(l => rx.IsMatch(l));
            return string.Join("\n", lines);
        }

        /// <summary>AC-8: keyTolerance and bleedPx of each file pass through LatheData unchanged.</summary>
        [Test]
        public static void KeyAndBleedPassThrough()
        {
            foreach (string file in LatheData.Files)
            {
                string text = LatheFixtures.Text(file);
                LatheData d = LatheData.Parse(text, file);
                Assert.True(d.KeyTolerance == Value(text, "keyTolerance"), file + ": keyTolerance as written");
                Assert.True(d.BleedPx == Value(text, "bleedPx"), file + ": bleedPx as written");
                string other = LatheFixtures.Replace(file, "keyTolerance", "keyTolerance = 0.123");
                other = other.Replace("\nbleedPx", "\n#bleedPx") + "\nbleedPx = 17\n";
                LatheData e = LatheData.Parse(other, file);
                Assert.True(e.KeyTolerance == 0.123f && e.BleedPx == 17f, file + ": changed values pass through");
            }
        }

        static float Value(string text, string key)
        {
            Match m = Regex.Match(text, "^\\s*" + Regex.Escape(key) + "\\s*=\\s*([0-9.]+)", RegexOptions.Multiline);
            Assert.True(m.Success, key + " is in the file");
            return float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }
    }

    public static class LatheModelTests
    {
        /// <summary>AC-4: each proxy is the closed, outward lathe of rule 3, inside heightMax and footprintMax.</summary>
        [Test]
        public static void ProxyIsTheLatheOfTheRings()
        {
            foreach (string file in LatheData.Files)
            {
                LatheData d = LatheFixtures.Data(file);
                LatheModel m = LatheModel.Build(d);
                Assert.Equal(m.Vertices.Count, m.Normals.Count, file + ": one normal per vertex");
                Assert.Equal(m.Vertices.Count, m.RingOf.Count, file + ": one ring per vertex");
                Assert.True(m.Vertices.Count < 65535, file + ": fits 16-bit indices");
                // every vertex on its ring's oval (the disc centres are exempt: they lie on the axis)
                float lowest = float.MaxValue, highest = float.MinValue;
                for (int i = 0; i < m.Vertices.Count; i++)
                {
                    Vec3 v = m.Vertices[i];
                    lowest = Math.Min(lowest, v.Y); highest = Math.Max(highest, v.Y);
                    int ring = m.RingOf[i];
                    if (ring < 0)
                    {
                        Assert.True(Math.Abs(v.X) < 1e-6f && Math.Abs(v.Z) < 1e-6f, file + ": a disc centre is on the axis");
                        continue;
                    }
                    LatheRing g = d.Rings[ring];
                    float across = Vec3.Dot(v, LatheModel.Across), into = Vec3.Dot(v, LatheModel.Into);
                    Assert.True(Math.Abs(v.Y - g.Height) < 1e-4f, file + ": vertex " + i + " is at its ring's height");
                    if (g.Radius == 0f) { Assert.True(Math.Abs(across) < 1e-3f && Math.Abs(into) < 1e-3f, file + ": the apex is on the axis"); continue; }
                    float a = across / g.Radius, b = into / (g.Radius * d.DepthRatio);
                    Assert.True(Math.Abs(MathF.Sqrt(a * a + b * b) - 1f) * g.Radius < 1e-3f, file + ": vertex " + i + " lies on the oval of " + g.Key);
                }
                Assert.True(Math.Abs(lowest) < 1e-4f, file + ": the lowest vertex is on the floor");
                Assert.True(Math.Abs(highest - d.Rings[d.Rings.Count - 1].Height) < 1e-4f && highest <= d.HeightMax + 1e-4f, file + ": the highest is the last ring, inside heightMax");
                Assert.True(Math.Abs(m.Top - highest) < 1e-6f, file + ": Top is the highest vertex");

                // closed: every edge shared by exactly two triangles
                var edges = new Dictionary<long, int>();
                for (int t = 0; t < m.Triangles.Count; t += 3)
                    for (int k = 0; k < 3; k++)
                    {
                        int a = m.Triangles[t + k], b = m.Triangles[t + (k + 1) % 3];
                        long key = (long)Math.Min(a, b) * 1000000L + Math.Max(a, b);
                        int c;
                        edges.TryGetValue(key, out c);
                        edges[key] = c + 1;
                    }
                foreach (KeyValuePair<long, int> e in edges)
                    Assert.Equal(2, e.Value, file + ": edge " + e.Key / 1000000L + "-" + e.Key % 1000000L + " is shared by two triangles");

                // the check of LookMeshTests.MeshFacesOutward: every triangle faces along its vertices' normals
                int wrong = 0, checkedTris = 0;
                for (int t = 0; t < m.Triangles.Count; t += 3)
                {
                    int a = m.Triangles[t], b = m.Triangles[t + 1], c = m.Triangles[t + 2];
                    Vec3 f = Vec3.Cross(m.Vertices[b] - m.Vertices[a], m.Vertices[c] - m.Vertices[a]);
                    if (f.Length < 1e-9f) continue;
                    checkedTris++;
                    if (Vec3.Dot(f, m.Normals[a] + m.Normals[b] + m.Normals[c]) <= 0f) wrong++;
                    // and away from the axis (walls) or down (the bottom disc) or up (the top disc)
                    Vec3 centroid = (m.Vertices[a] + m.Vertices[b] + m.Vertices[c]) / 3f;
                    bool flat = Math.Abs(f.Normalized.Y) > 0.9999f;
                    if (flat) Assert.True(f.Y > 0f == centroid.Y > 0.001f, file + ": flat triangle " + t / 3 + " faces down at the floor and up at the top");
                    else Assert.True(Vec3.Dot(f, new Vec3(centroid.X, 0f, centroid.Z)) > 0f, file + ": wall triangle " + t / 3 + " faces away from the axis");
                }
                Assert.True(checkedTris == m.Triangles.Count / 3 && wrong == 0, file + ": " + wrong + " of " + checkedTris + " triangles face against their normals");

                Assert.True(m.Reach * (1f + d.Pulse) <= d.FootprintMax + LatheData.Epsilon, file + ": Reach × (1 + pulse) is at most footprintMax");
            }
        }

        /// <summary>AC-7: two builds from each real file give the same vertices, normals and triangles in the same order.</summary>
        [Test]
        public static void LatheModelIsTheSameOnEveryBuild()
        {
            foreach (string file in LatheData.Files)
            {
                LatheModel a = LatheModel.Build(LatheFixtures.Data(file)), b = LatheModel.Build(LatheFixtures.Data(file));
                Assert.True(a.Vertices.Count > 0 && a.Triangles.Count > 0 && a.Triangles.Count % 3 == 0, file + ": the model has triangles");
                Assert.Equal(a.Vertices.Count, b.Vertices.Count, file + ": vertices");
                Assert.Equal(a.Triangles.Count, b.Triangles.Count, file + ": triangles");
                for (int i = 0; i < a.Vertices.Count; i++)
                {
                    Assert.True(a.Vertices[i].X == b.Vertices[i].X && a.Vertices[i].Y == b.Vertices[i].Y && a.Vertices[i].Z == b.Vertices[i].Z, file + ": vertex " + i);
                    Assert.True(a.Normals[i].X == b.Normals[i].X && a.Normals[i].Y == b.Normals[i].Y && a.Normals[i].Z == b.Normals[i].Z, file + ": normal " + i);
                }
                for (int i = 0; i < a.Triangles.Count; i++) Assert.Equal(a.Triangles[i], b.Triangles[i], file + ": triangle index " + i);
            }
        }

        /// <summary>
        /// AC-5: the proxy's projected box maps onto the box widened by growPx within 1 px; the x and y scales agree
        /// within scaleTolerance; drawn at one scale the fit gap is within fitTolerancePx; the shader planes match the
        /// projection for 12 fixed vertices.
        /// </summary>
        [Test]
        public static void ProxyFitsItsPainting()
        {
            foreach (string file in LatheData.Files)
            {
                LatheData d = LatheFixtures.Data(file);
                LatheModel m = LatheModel.Build(d);
                LatheProjection p = m.Projection;
                float left = float.MaxValue, right = float.MinValue, top = float.MaxValue, bottom = float.MinValue;
                foreach (Vec3 v in m.Vertices)
                {
                    PaintPoint q = p.PaintPx(v);
                    left = Math.Min(left, q.X); right = Math.Max(right, q.X);
                    top = Math.Min(top, q.Y); bottom = Math.Max(bottom, q.Y);
                }
                Assert.True(Math.Abs(left - (d.BoxLeft - d.GrowPx)) <= 1f && Math.Abs(right - (d.BoxRight + d.GrowPx)) <= 1f, file + ": across, the proxy maps onto the grown box (" + left + ".." + right + ")");
                Assert.True(Math.Abs(top - (d.BoxTop - d.GrowPx)) <= 1f && Math.Abs(bottom - (d.BoxBottom + d.GrowPx)) <= 1f, file + ": down, the proxy maps onto the grown box (" + top + ".." + bottom + ")");
                Assert.True(p.ScaleDifference <= d.ScaleTolerance, file + ": the scales " + p.ScaleX + " and " + p.ScaleY + " agree within scaleTolerance");
                Assert.True(p.Misfit() == null, file + ": no misfit");
                Assert.True(p.FitGapPx <= d.FitTolerancePx, file + ": the fit gap " + p.FitGapPx + " px is within fitTolerancePx");

                float[] pu, pv;
                p.UvPlanes(out pu, out pv);
                for (int k = 0; k < 12; k++)
                {
                    int i = k * (m.Vertices.Count - 1) / 11;
                    Vec3 v = m.Vertices[i];
                    PaintPoint q = p.PaintPx(v);
                    float u = v.X * pu[0] + v.Y * pu[1] + v.Z * pu[2] + pu[3], w = v.X * pv[0] + v.Y * pv[1] + v.Z * pv[2] + pv[3];
                    Assert.True(Math.Abs(u - q.X / d.PaintW) < 1e-4f && Math.Abs(w - (1f - q.Y / d.PaintH)) < 1e-4f, file + ": uv of vertex " + i + " at " + q);
                }
            }
        }

        /// <summary>The scale check refuses a profile far off its painting (rule 4): the reason names the file.</summary>
        [Test]
        public static void MisfitIsRefused()
        {
            string file = LatheData.Lysosome;
            LatheData d = LatheData.Parse(LatheFixtures.Replace(file, "box", "box = 100 100 2400 300"), file);
            string why = LatheModel.Build(d).Projection.Misfit();
            Assert.True(why != null && why.StartsWith(file, StringComparison.Ordinal), "a flat box does not fit the sac: " + why);
        }
    }

    public static class LatheLookTests
    {
        /// <summary>AC-11: Pulse is 1 + pulse · sin(2 · clock + index), exactly 1 for pulse 0, and never above 1 + pulse.</summary>
        [Test]
        public static void PulseIsTheSlowSwell()
        {
            float[] pulses = { 0.1f, 0.15f, 0.05f, 0.1f, 0.01f, 0.12f, 0.1f, 0.08f, 0.15f, 0.1f };
            double[] clocks = { 0.0, 0.5, 1.25, 3.0, 7.75, 10.0, 60.0, 123.4, 0.016666, 1800.0 };
            int[] indices = { 0, 1, 2, 5, 9, 0, 3, 17, 4, 40 };
            for (int k = 0; k < 10; k++)
            {
                double want = 1.0 + pulses[k] * Math.Sin(2.0 * clocks[k] + indices[k]);
                Assert.True(Math.Abs(LatheLook.Pulse(pulses[k], clocks[k], indices[k]) - want) <= 1e-6, "triple " + k);
            }
            for (int i = 0; i < 5; i++) Assert.True(LatheLook.Pulse(0f, 3.7 * i, i) == 1f, "exactly 1 for pulse 0");
            float pulse = LatheFixtures.Data(LatheData.Ribosome).Pulse, most = 0f;
            for (int s = 0; s <= 600; s++)
                for (int i = 0; i < 8; i++) most = Math.Max(most, LatheLook.Pulse(pulse, s / 60.0, i));
            Assert.True(most <= 1f + pulse, "at most 1 + pulse over 0..10 s");
        }

        /// <summary>AC-11: a painted ribosome's scale comes from LatheLook.Pulse; the fallback keeps today's pulse.</summary>
        [Test]
        public static void DrawPulsesThePaintedRibosome()
        {
            string draw = LatheFixtures.Source("Game", "CellView.cs");
            draw = draw.Substring(draw.IndexOf("public void Draw(", StringComparison.Ordinal));
            Assert.True(draw.Contains("LatheLook.Pulse(ribosome.Data.Pulse, clock, i)"), "the painted ribosome swells by LatheLook.Pulse");
            Assert.True(draw.Contains("0.4f + 0.04f * Mathf.Sin(t * 2f + i)"), "the fallback keeps 0.4 + 0.04 sin(2t + i)");
        }

        /// <summary>AC-9: CellView.Draw never builds a lathe or loads a look; the constructor loads all three kinds.</summary>
        [Test]
        public static void LathesAreBuiltOnceNeverInDraw()
        {
            string view = LatheFixtures.Source("Game", "CellView.cs");
            int ctor = view.IndexOf("public CellView(", StringComparison.Ordinal);
            int draw = view.IndexOf("public void Draw(", StringComparison.Ordinal);
            Assert.True(ctor > 0 && draw > ctor, "CellView has a constructor and a Draw");
            int end = view.IndexOf("\n        }\n", ctor, StringComparison.Ordinal);
            string body = view.Substring(ctor, end - ctor);
            foreach (string k in new[] { "Kind.Ribosome", "Kind.Vacuole", "Kind.Lysosome" })
                Assert.True(body.Contains("PaintedLathe.Load(" + k + ")"), "the constructor calls PaintedLathe.Load(" + k + ")");
            string drawBody = view.Substring(draw);
            Assert.True(!drawBody.Contains("LatheModel.Build") && !drawBody.Contains("PaintedLathe.Load"), "CellView.Draw never builds or loads a lathe");
            string loader = LatheFixtures.Source("Game", "PaintedLathe.cs");
            string create = loader.Substring(loader.IndexOf("public static GameObject Create(", StringComparison.Ordinal));
            Assert.True(!create.Contains("LatheModel.Build") && !create.Contains("Bleed(") && !create.Contains("new Material("), "PaintedLathe.Create builds no mesh, painting or material");
            Assert.True(create.Contains("Quaternion.identity") && create.Contains("Vector3.one"), "no rotation and scale 1");
        }

        /// <summary>AC-10: each kind has its painted case and its own fallback sphere; default stays the plum sphere.</summary>
        [Test]
        public static void EachKindHasItsPaintedCaseAndFallback()
        {
            string view = LatheFixtures.Source("Game", "CellView.cs");
            string make = LatheFixtures.Between(view, "GameObject MakeShape(", "if (asGhost)");
            string ribosome = LatheFixtures.Between(make, "case Kind.Ribosome:", "break;");
            string vacuole = LatheFixtures.Between(make, "case Kind.Vacuole:", "break;");
            string lysosome = LatheFixtures.Between(make, "case Kind.Lysosome:", "break;");
            string fallback = LatheFixtures.Between(make, "default:", "break;");
            Assert.True(ribosome.Contains("if (ribosome != null) go = PaintedLathe.Create(Kind.Ribosome,"), "the ribosome case draws the painted dome when its look is on");
            Assert.True(vacuole.Contains("if (vacuole != null) go = PaintedLathe.Create(Kind.Vacuole,"), "the vacuole case draws the painted crater when its look is on");
            Assert.True(lysosome.Contains("if (lysosome != null) go = PaintedLathe.Create(Kind.Lysosome,"), "the lysosome case draws the painted sac when its look is on");
            Assert.True(ribosome.Contains("else go = Shape(PrimitiveType.Sphere, Rose, new Vector3(p.X, 0.35f, p.Z), Vector3.one * 0.4f);"), "the ribosome's fallback is today's rose sphere");
            Assert.True(vacuole.Contains("else go = Shape(PrimitiveType.Sphere, Water, new Vector3(p.X, 0.35f, p.Z), Vector3.one * 0.95f);"), "the vacuole's fallback is today's blue sphere");
            Assert.True(lysosome.Contains("else go = Shape(PrimitiveType.Sphere, Plum, new Vector3(p.X, 0.35f, p.Z), Vector3.one * 0.6f);"), "the lysosome's fallback is today's plum sphere");
            Assert.True(fallback.Contains("Shape(PrimitiveType.Sphere, Plum, new Vector3(p.X, 0.35f, p.Z), Vector3.one * 0.6f)"), "default still draws the plum sphere");
        }

        /// <summary>AC-8: PaintedLathe sets every material property PaintedEr sets, with _Glow and _GlowPass 0, and loads as rule 2 says.</summary>
        [Test]
        public static void PaintedLatheSetsTheErMaterial()
        {
            string er = LatheFixtures.Source("Game", "PaintedEr.cs"), lathe = LatheFixtures.Source("Game", "PaintedLathe.cs");
            var props = new SortedSet<string>(StringComparer.Ordinal);
            foreach (Match m in Regex.Matches(er, "\\bm\\.Set(?:Texture|Color|Float|Vector)\\((MitoShader\\.[A-Za-z]+)")) props.Add(m.Groups[1].Value);
            foreach (Match m in Regex.Matches(er, "\\bb\\.Set(?:Float|Vector)\\(Shader\\.PropertyToID\\((MitoShader\\.[A-Za-z]+)\\)")) props.Add("block " + m.Groups[1].Value);
            Assert.True(props.Count >= 15, "PaintedEr sets its material: " + string.Join(", ", props));
            foreach (string p in props)
            {
                string pattern = p.StartsWith("block ", StringComparison.Ordinal)
                    ? "\\bb\\.Set(?:Float|Vector)\\(Shader\\.PropertyToID\\(" + Regex.Escape(p.Substring(6)) + "\\)"
                    : "\\bm\\.Set(?:Texture|Color|Float|Vector)\\(" + Regex.Escape(p) + "\\b";
                Assert.True(Regex.IsMatch(lathe, pattern), "PaintedLathe sets " + p);
            }
            Assert.True(lathe.Contains("m.SetFloat(MitoShader.Glow, 0f);") && lathe.Contains("m.SetFloat(MitoShader.GlowPass, 0f);"), "_Glow and _GlowPass are 0");
            Assert.True(lathe.Contains("PaintedMito.Bleed("), "the painting gets the bleed of job 049");
            Assert.True(lathe.Contains("\"Cytocoon: the painted \" + Name(kind) + \" is off, drawing the sphere instead: \""), "the fallback warning of rule 2");
            Assert.True(lathe.Contains("Name(k) + \"-iso-v1\"") && lathe.Contains("\"ribosome\"") && lathe.Contains("\"vacuole\"") && lathe.Contains("\"lysosome\""), "the paintings are Resources/<kind>-iso-v1");
            Assert.True(lathe.Contains("MitoShader.All") && lathe.Contains("isSupported"), "the shader is probed");
        }

        /// <summary>AC-13: no file under Core names the lathe look.</summary>
        [Test]
        public static void CoreNeverNamesTheLathe()
        {
            string core = Path.Combine(TestRunner.Root, "unity", "Assets", "Cytocoon", "Core");
            var files = new List<string>(Directory.GetFiles(core, "*", SearchOption.AllDirectories));
            files.Sort(string.CompareOrdinal);
            foreach (string f in files)
            {
                string s = File.ReadAllText(f);
                foreach (string name in new[] { "LatheData", "LatheModel", "LatheProjection", "LatheLook" })
                    Assert.True(!s.Contains(name), Path.GetFileName(f) + " does not name " + name);
            }
        }

        /// <summary>AC-14: the organelles scene has exactly its four moments, config.json lists them and CLAUDE.md names them.</summary>
        [Test]
        public static void OrganelleShotsAreWired()
        {
            string commands = LatheFixtures.Source("Editor", "Commands.cs");
            Assert.True(commands.Contains("case \"organelles\": moments = new[] { \"whole\", \"ribosome\", \"vacuole\", \"lysosome\" }; break;"), "the scene organelles has its four moments");
            string config = File.ReadAllText(Path.Combine(TestRunner.Root, "playtest", "config.json"));
            foreach (string m in new[] { "whole", "ribosome", "vacuole", "lysosome" })
                Assert.True(config.Contains("{\"scene\": \"organelles\", \"moment\": \"" + m + "\"}"), "config.json shots list organelles " + m);
            string claude = File.ReadAllText(Path.Combine(TestRunner.Root, "CLAUDE.md")).Replace("\r\n", "\n");
            string shotLine = LatheFixtures.Between(claude, "- `shot` renders", "\n- `run`");
            Assert.True(shotLine.Contains("Scene `organelles`") && shotLine.Contains("`whole`, `ribosome`, `vacuole` and\n  `lysosome`") || shotLine.Contains("Scene `organelles`") && shotLine.Contains("`whole`, `ribosome`, `vacuole` and `lysosome`"),
                        "the shot line of CLAUDE.md names the scene and its four moments");
        }

        /// <summary>The scripted run of the organelles shots reaches its step (spec-review nit 3): cell 1 builds all three kinds within 30 minutes.</summary>
        [Test]
        public static void OrganelleShotRunGetsThere()
        {
            var s = new Session(Fixtures.Data.NewGame(Difficulty.Normal, OrganelleShot.Seed), 0);
            int step = -1;
            for (int i = 0; i < OrganelleShot.MaxSteps && !s.Done; i++)
            {
                if (OrganelleShot.Reached(s.View)) { step = i; break; }
                s.Tick(OrganelleShot.Next(s.View));
            }
            Assert.True(step >= 0, "the scripted seed-1 run has a built ribosome, vacuole and lysosome in cell 1 within " + OrganelleShot.MaxSteps + " steps");
            Console.WriteLine("  organelles shot step: " + step);
        }

        /// <summary>AC-12: prompts.md has T7-T9; ASSETS.md has one row per copy with the Gemini source; each copy has its original's bytes.</summary>
        [Test]
        public static void LathePaintingsFollowTheGeminiRule()
        {
            string root = TestRunner.Root;
            string prompts = File.ReadAllText(Path.Combine(root, "mock", "gemini", "prompts.md")).Replace("\r\n", "\n");
            string ledger = File.ReadAllText(Path.Combine(root, "ASSETS.md")).Replace("\r\n", "\n");
            string[][] kinds = { new[] { "T7", "Ribosome", "ribosome-iso-v1.jpg" }, new[] { "T8", "Vacuole", "vacuole-iso-v1.jpg" }, new[] { "T9", "Lysosome", "lysosome-iso-v1.jpg" } };
            foreach (string[] k in kinds)
            {
                Assert.True(Regex.IsMatch(prompts, "^\\| `" + Regex.Escape(k[2]) + "` \\| " + k[0] + ",", RegexOptions.Multiline), "prompts.md has the table row of " + k[2]);
                Assert.True(Regex.IsMatch(prompts, "^## " + k[0] + "\\.", RegexOptions.Multiline), "prompts.md has the section ## " + k[0] + ".");
                string copy = "unity/Assets/Art/" + k[1] + "/Resources/" + k[2];
                int rows = 0;
                foreach (string line in ledger.Split('\n'))
                {
                    if (!line.StartsWith("| " + copy + " |", StringComparison.Ordinal)) continue;
                    rows++;
                    Assert.True(line.Contains("| copy of mock/gemini/" + k[2] + " (Gemini, prompt " + k[0] + ") |"), copy + ": the Gemini source");
                }
                Assert.Equal(1, rows, copy + ": ledger rows");
                string original = Path.Combine(root, "mock", "gemini", k[2]), path = Path.Combine(root, copy);
                Assert.True(File.Exists(path), copy + " exists");
                byte[] a = File.ReadAllBytes(original), b = File.ReadAllBytes(path);
                Assert.True(a.Length == b.Length && a.AsSpan().SequenceEqual(b), copy + " has the bytes of mock/gemini/" + k[2]);
            }
        }
    }
}
