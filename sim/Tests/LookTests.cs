using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Cytocoon.Look;

namespace Cytocoon.Sim.Tests
{
    /// <summary>The mitochondrion's look data and the helpers that load it (job 049).</summary>
    public static class LookFixtures
    {
        public static string Path_ { get { return Path.Combine(Program.DataDir(TestRunner.Root), "mitochondrion.txt"); } }
        public static string Text { get { return File.ReadAllText(Path_); } }
        public static MitoData Data { get { return MitoData.Parse(Text); } }

        static MitoLook look;
        public static MitoLook Look { get { return look ?? (look = MitoLook.Parse(Text)); } }

        /// <summary>The real data with every line starting with "key =" replaced by the given line (or removed when null).</summary>
        public static string Replace(string key, string line)
        {
            var lines = new List<string>(Text.Replace("\r\n", "\n").Split('\n'));
            var rx = new Regex("^\\s*" + Regex.Escape(key) + "\\s*=");
            for (int i = lines.Count - 1; i >= 0; i--)
                if (rx.IsMatch(lines[i]))
                {
                    if (line == null) lines.RemoveAt(i); else lines[i] = line;
                }
            return string.Join("\n", lines);
        }

        public static string WithoutLegs() { return WithoutLines("leg."); }

        /// <summary>The real data without the lines that start with the prefix.</summary>
        public static string WithoutLines(string prefix)
        {
            var lines = new List<string>(Text.Replace("\r\n", "\n").Split('\n'));
            lines.RemoveAll(l => l.TrimStart().StartsWith(prefix, StringComparison.Ordinal));
            return string.Join("\n", lines);
        }

        public static string F(float v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        /// <summary>The largest distance (painting px) of a tube's side vertices from its projected axis.</summary>
        public static float ProjectedRadius(MitoModel m, FittedPipe p)
        {
            PaintPoint a = m.Projection.PaintPx(p.Start), b = m.Projection.PaintPx(p.End);
            float dx = b.X - a.X, dy = b.Y - a.Y, l = MathF.Sqrt(dx * dx + dy * dy);
            float best = 0f;
            for (int i = p.FirstSideVertex; i < p.FirstSideVertex + p.SideVertexCount; i++)
            {
                PaintPoint q = m.Projection.PaintPx(m.Vertices[i]);
                float d = Math.Abs((q.X - a.X) * dy - (q.Y - a.Y) * dx) / l;
                best = Math.Max(best, d);
            }
            return best;
        }
    }

    public static class LookDataTests
    {
        /// <summary>AC-2: the real look data parses, every tunable is in range, and the fit data lie on the painting.</summary>
        [Test]
        public static void RealDataIsValid()
        {
            MitoData d = LookFixtures.Data;
            foreach (MitoData.Tunable t in MitoData.Tunables)
            {
                float v = d.Get(t.Name);
                Assert.True(v >= t.Min && v <= t.Max, t.Name + " = " + LookFixtures.F(v) + " inside " + LookFixtures.F(t.Min) + ".." + LookFixtures.F(t.Max));
            }
            Assert.Equal(22, MitoData.Tunables.Length, "the spec tables of jobs 049, 050 and 054 have 22 tunables");
            Assert.True(d.Chimneys.Count >= 1, "at least one chimney");
            Assert.True(d.Legs.Count >= 1, "at least one leg");
            Assert.True(d.HullLeft >= 0 && d.HullRight <= d.PaintW && d.HullTop >= 0 && d.HullBottom <= d.PaintH, "hull box on the painting");
            foreach (PaintedChimney c in d.Chimneys)
                Assert.True(c.BaseX >= 0 && c.BaseX <= d.PaintW && c.BaseY >= 0 && c.BaseY <= d.PaintH && c.TopY >= 0 && c.TopY <= d.PaintH
                            && c.Radius > 0 && c.Radius <= d.PaintW, c.Key + " on the painting");
            foreach (PaintedLeg l in d.Legs)
                Assert.True(l.HullX >= 0 && l.HullX <= d.PaintW && l.FootX >= 0 && l.FootX <= d.PaintW && l.HullY >= 0 && l.HullY <= d.PaintH
                            && l.FootY >= 0 && l.FootY <= d.PaintH && l.Radius > 0, l.Key + " on the painting");
            Assert.Equal(2576f, d.PaintW, "paintW is the painting's width");
            Assert.Equal(1449f, d.PaintH, "paintH is the painting's height");
        }

        /// <summary>AC-2 (job 050): the re-fitted yaw, the corrected hull box and the painted outline.</summary>
        [Test]
        public static void OutlineDataIsValid()
        {
            MitoData d = LookFixtures.Data;
            Assert.Equal(-122.0f, d.Yaw, "yaw is the whole-circle search result of job 050");
            Assert.True(d.Yaw >= -180f && d.Yaw <= 180f, "yaw inside -180..180");
            Assert.True(Math.Abs(d.HullLeft - 583f) <= 3f && Math.Abs(d.HullRight - 1959f) <= 3f
                        && Math.Abs(d.HullTop - 298f) <= 3f && Math.Abs(d.HullBottom - 1209f) <= 3f,
                        "hull box " + d.HullLeft + " " + d.HullRight + " " + d.HullTop + " " + d.HullBottom + " within 3 px of 583 1959 298 1209");
            Assert.True(d.Outline.Count >= MitoData.MinOutlinePoints && MitoData.MinOutlinePoints == 24, d.Outline.Count + " outline points, at least 24");
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (OutlinePoint o in d.Outline)
            {
                Assert.True(o.X >= 0 && o.X <= d.PaintW && o.Y >= 0 && o.Y <= d.PaintH, o.Key + " on the painting");
                minX = Math.Min(minX, o.X); maxX = Math.Max(maxX, o.X); minY = Math.Min(minY, o.Y); maxY = Math.Max(maxY, o.Y);
            }
            Assert.True(Math.Abs(minX - d.HullLeft) <= 2f && Math.Abs(maxX - d.HullRight) <= 2f
                        && Math.Abs(minY - d.HullTop) <= 2f && Math.Abs(maxY - d.HullBottom) <= 2f,
                        "the outline's extremes " + minX + " " + maxX + " " + minY + " " + maxY + " lie on the hull box within 2 px");
            Assert.True(d.HullSmoothRings % 2 == 1, "hullSmoothRings is odd");
            foreach (string k in new[] { "outlineTolerancePx", "hullSmoothRings", "endCapRings" })
            {
                MitoData.Tunable t = Array.Find(MitoData.Tunables, x => x.Name == k);
                Assert.True(t != null && d.Get(k) >= t.Min && d.Get(k) <= t.Max, k + " inside its range");
            }
        }

        static void Refused(string text, string mustName, string what)
        {
            try
            {
                MitoData.Parse(text);
            }
            catch (FormatException e)
            {
                Assert.True(e.Message.Contains(mustName), what + ": the message '" + e.Message + "' names '" + mustName + "'");
                return;
            }
            throw new AssertFailed(what + ": no FormatException");
        }

        static int LineOf(string text, string key)
        {
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++) if (lines[i].TrimStart().StartsWith(key + " ", StringComparison.Ordinal)) return i + 1;
            return -1;
        }

        /// <summary>AC-3: bad data throws a FormatException that names the line or the key.</summary>
        [Test]
        public static void BadDataIsRefused()
        {
            string malformed = LookFixtures.Replace("bend", "bend 0.14");
            Refused(malformed, "line " + LineOf(LookFixtures.Text, "bend"), "a malformed line");
            Refused(LookFixtures.Replace("bend", "bend = soft"), "bend", "a value that is not a number");
            Refused(LookFixtures.Text + "\nsparkle = 3\n", "sparkle", "an unknown key");
            Refused(LookFixtures.Replace("mitoScale", "mitoScale = 2.5"), "mitoScale", "a value outside its range");
            Refused(LookFixtures.Replace("breathPeriodS", "breathPeriodS = 0.5"), "breathPeriodS", "a breath faster than 1 Hz");
            Refused(LookFixtures.WithoutLegs(), "leg.<n>", "no leg");
            Refused(LookFixtures.WithoutLines("chimney."), "chimney.<n>", "no chimney");
            Refused(LookFixtures.Replace("glowLift", null), "glowLift", "a missing tunable");
            Refused(LookFixtures.Text + "\nyaw = 10\n", "yaw", "a key set twice");
            Refused(LookFixtures.Replace("leg.1", "leg.1 = 620 720 525 1500 22"), "leg.1", "a foot below the painting");
            Refused(LookFixtures.Replace("chimney.1", "chimney.1 = 902 352 212"), "chimney.1", "a chimney with three numbers");
            Assert.Throws<FormatException>(() => MitoData.Parse(null), "a missing file");
            Assert.Throws<FormatException>(() => MitoData.Parse(""), "an empty file");
        }

        /// <summary>The real data without the outline points whose index is above last.</summary>
        static string OutlineUpTo(int last)
        {
            var lines = new List<string>(LookFixtures.Text.Replace("\r\n", "\n").Split('\n'));
            lines.RemoveAll(l =>
            {
                Match m = Regex.Match(l, "^\\s*outline\\.(\\d+)\\s*=");
                return m.Success && int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) > last;
            });
            return string.Join("\n", lines);
        }

        /// <summary>AC-3 (job 050): bad outline and shaping tunables throw a FormatException naming the line or key.</summary>
        [Test]
        public static void BadOutlineDataIsRefused()
        {
            Refused(LookFixtures.Replace("outline.5", "outline.5 = 610"), "outline.5", "a malformed outline line");
            Refused(LookFixtures.Replace("outline.5", "outline.4 = 610 474"), "outline.4", "a repeated outline index");
            Refused(LookFixtures.Replace("outline.5", "outline.5 = 610 1500"), "outline.5", "an outline point outside the painting");
            Refused(OutlineUpTo(23), "outline.<n>", "a file with 23 outline points");
            Refused(LookFixtures.Replace("hullSmoothRings", "hullSmoothRings = 4"), "hullSmoothRings", "an even hullSmoothRings");
            Refused(LookFixtures.Replace("hullSmoothRings", "hullSmoothRings = 17"), "hullSmoothRings", "hullSmoothRings above 15");
            Refused(LookFixtures.Replace("endCapRings", "endCapRings = 1"), "endCapRings", "endCapRings below 2");
            Refused(LookFixtures.Replace("endCapRings", "endCapRings = 25"), "endCapRings", "endCapRings above 24");
            Assert.True(MitoData.Parse(OutlineUpTo(24)).Outline.Count == 24, "24 outline points are enough");
        }

        /// <summary>AC-3 (job 054): shapePasses is read from the data and checked like endCapRings.</summary>
        [Test]
        public static void ShapePassesIsReadAndChecked()
        {
            Assert.Equal(48, LookFixtures.Data.ShapePasses, "the real data's shapePasses");
            MitoData d24 = MitoData.Parse(LookFixtures.Replace("shapePasses", "shapePasses = 24"));
            Assert.Equal(24, d24.ShapePasses, "shapePasses = 24 is read");
            Assert.Equal(24, MitoModel.Build(d24).Times.Passes, "a model of data with 24 passes runs 24");
            Refused(LookFixtures.Replace("shapePasses", null), "shapePasses", "a missing shapePasses");
            Refused(LookFixtures.Replace("shapePasses", "shapePasses = 7"), "shapePasses", "shapePasses below 8");
            Refused(LookFixtures.Replace("shapePasses", "shapePasses = 97"), "shapePasses", "shapePasses above 96");
            Refused(LookFixtures.Replace("shapePasses", "shapePasses = 12.5"), "shapePasses", "a fractional shapePasses");
        }

        /// <summary>The look data never reaches the rules: Core never names the look helper.</summary>
        [Test]
        public static void CoreNeverReferencesLook()
        {
            string core = Path.Combine(TestRunner.Root, "unity", "Assets", "Cytocoon", "Core");
            var files = new List<string>(Directory.GetFiles(core, "*", SearchOption.AllDirectories));
            files.Sort(string.CompareOrdinal);
            foreach (string f in files)
            {
                if (f.EndsWith(".meta", StringComparison.Ordinal)) continue;
                Assert.True(!File.ReadAllText(f).Contains("Cytocoon.Look"), Path.GetFileName(f) + " does not reference Cytocoon.Look");
            }
            string look = Path.Combine(TestRunner.Root, "unity", "Assets", "Cytocoon", "Look");
            foreach (string f in Directory.GetFiles(look, "*.cs"))
            {
                string s = File.ReadAllText(f);
                Assert.True(!s.Contains("UnityEngine") && !s.Contains("UnityEditor") && !s.Contains("Random"), Path.GetFileName(f) + " is plain C# with no randomness");
            }
            Assert.True(File.ReadAllText(Path.Combine(look, "Cytocoon.Look.asmdef")).Contains("\"noEngineReferences\": true"), "the asmdef has noEngineReferences");
        }
    }

    public static class LookProjectionTests
    {
        /// <summary>AC-4: the painting coordinate of a hull point does not depend on the instance's origin or scale.</summary>
        [Test]
        public static void ProjectionBelongsToTheInstance()
        {
            MitoModel m = LookFixtures.Look.Model;
            MitoData d = m.Data;
            var poses = new[]
            {
                new InstancePose(new Vec3(1.2f, 0.02f, -0.7f), d.MitoScale, d.Yaw),
                new InstancePose(new Vec3(-2.9f, 0.02f, 2.4f), d.MitoScale, d.Yaw),
                new InstancePose(new Vec3(0.4f, 0.02f, 3.1f), 0.5f, d.Yaw),
                new InstancePose(new Vec3(-1.5f, 0.02f, -2.2f), 2.0f, d.Yaw),
            };
            for (int i = 0; i < m.HullVertexCount; i += 37)
            {
                Vec3 p = m.Vertices[i];
                PaintPoint want = m.Projection.PaintPx(p);
                float wu, wv;
                m.Projection.PaintUv(p, out wu, out wv);
                foreach (InstancePose pose in poses)
                {
                    PaintPoint got = m.Projection.PaintPx(pose.ToWorld(p), pose);
                    Assert.True(Math.Abs(got.X / d.PaintW - wu) < 1e-4f && Math.Abs((1f - got.Y / d.PaintH) - wv) < 1e-4f,
                                "hull vertex " + i + " at " + pose.Origin + " scale " + LookFixtures.F(pose.Scale) + ": " + got + " vs " + want);
                }
            }
            // the hull's projected box maps onto the painted hull box
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < m.HullVertexCount; i++)
            {
                PaintPoint q = m.Projection.PaintPx(m.Vertices[i]);
                minX = Math.Min(minX, q.X); maxX = Math.Max(maxX, q.X); minY = Math.Min(minY, q.Y); maxY = Math.Max(maxY, q.Y);
            }
            Assert.True(Math.Abs(minX - d.HullLeft) <= 1f && Math.Abs(maxX - d.HullRight) <= 1f && Math.Abs(minY - d.HullTop) <= 1f && Math.Abs(maxY - d.HullBottom) <= 1f,
                        "hull box " + LookFixtures.F(minX) + ".." + LookFixtures.F(maxX) + " x " + LookFixtures.F(minY) + ".." + LookFixtures.F(maxY));
        }

        /// <summary>The planes the shader gets give the same texture coordinate as the projection (within 1e-4).</summary>
        [Test]
        public static void ShaderPlanesMatchTheProjection()
        {
            MitoModel m = LookFixtures.Look.Model;
            float[] up, vp;
            m.Projection.UvPlanes(out up, out vp);
            for (int i = 0; i < m.Vertices.Count; i += 23)
            {
                Vec3 p = m.Vertices[i];
                float u, v;
                m.Projection.PaintUv(p, out u, out v);
                float su = p.X * up[0] + p.Y * up[1] + p.Z * up[2] + up[3];
                float sv = p.X * vp[0] + p.Y * vp[1] + p.Z * vp[2] + vp[3];
                Assert.True(Math.Abs(su - u) < 1e-4f && Math.Abs(sv - v) < 1e-4f, "vertex " + i + ": planes give (" + su + ", " + sv + "), projection (" + u + ", " + v + ")");
            }
        }
    }

    public static class LookFitTests
    {
        /// <summary>AC-5: every proxy chimney's projected base and top lie on the painted ones, and its width fits.</summary>
        [Test]
        public static void ChimneysFitThePainting()
        {
            MitoModel m = LookFixtures.Look.Model;
            MitoData d = m.Data;
            Assert.Equal(d.Chimneys.Count, m.Chimneys.Count, "one proxy chimney per painted one");
            for (int i = 0; i < d.Chimneys.Count; i++)
            {
                PaintedChimney c = d.Chimneys[i];
                FittedPipe p = m.Chimneys[i];
                PaintPoint b = m.Projection.PaintPx(p.Start), t = m.Projection.PaintPx(p.End);
                Assert.True(b.DistanceTo(c.Base) <= d.FitTolerancePx, c.Key + ": base at " + b + ", painted " + c.Base);
                Assert.True(t.DistanceTo(c.Top) <= d.FitTolerancePx, c.Key + ": top at " + t + ", painted " + c.Top);
                Assert.True(p.End.Y > p.Start.Y, c.Key + " stands up");
                float r = LookFixtures.ProjectedRadius(m, p);
                Assert.True(r >= c.Radius && r <= c.Radius + d.ChimneyGrowPx + 1f, c.Key + ": radius " + LookFixtures.F(r) + " px, painted " + LookFixtures.F(c.Radius));
            }
        }

        /// <summary>AC-6: every proxy leg runs from the painted hull end to a foot on the floor under the painted foot.</summary>
        [Test]
        public static void LegsFitThePainting()
        {
            MitoModel m = LookFixtures.Look.Model;
            MitoData d = m.Data;
            Assert.Equal(d.Legs.Count, m.Legs.Count, "one proxy leg per painted one");
            for (int i = 0; i < d.Legs.Count; i++)
            {
                PaintedLeg l = d.Legs[i];
                FittedPipe p = m.Legs[i];
                PaintPoint h = m.Projection.PaintPx(p.Start), f = m.Projection.PaintPx(p.End);
                Assert.True(h.DistanceTo(l.HullEnd) <= d.FitTolerancePx, l.Key + ": hull end at " + h + ", painted " + l.HullEnd);
                Assert.True(f.DistanceTo(l.Foot) <= d.FitTolerancePx, l.Key + ": foot at " + f + ", painted " + l.Foot);
                Assert.True(Math.Abs(p.End.Y) <= 0.001f, l.Key + ": the foot is on the floor (mesh y = 0), y = " + p.End.Y);
                float r = LookFixtures.ProjectedRadius(m, p);
                Assert.True(r >= l.Radius && r <= l.Radius + d.ChimneyGrowPx + 1f, l.Key + ": radius " + LookFixtures.F(r) + " px, painted " + LookFixtures.F(l.Radius));
            }
        }
    }

    public static class LookBleedTests
    {
        const int Bg = 0x2A1A1D, Ochre = 0xD6A24C, Ink = 0x12070B;

        /// <summary>AC-7: the bleed fills the background within bleedPx of the paint and nothing else.</summary>
        [Test]
        public static void BleedRemovesTheFringe()
        {
            const int w = 64, h = 64;
            const float bleed = 6f, tol = 0.08f;
            var img = new int[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = x - 31.5f, dy = y - 31.5f, r = MathF.Sqrt(dx * dx + dy * dy);
                    img[y * w + x] = r <= 14f ? Ochre : (r <= 15f ? Ink : Bg);
                }
            var before = (int[])img.Clone();
            int[] o = PaintBleed.Apply(img, w, h, Bg, tol, bleed);
            for (int i = 0; i < img.Length; i++) Assert.Equal(before[i], img[i], "the input is not changed");
            int ringPixels = 0, bled = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (before[i] != Bg)
                    {
                        Assert.Equal(before[i], o[i], "painted pixel (" + x + ", " + y + ") is unchanged");
                        if (before[i] == Ink) ringPixels++;
                        continue;
                    }
                    // Euclidean distance to the nearest painted pixel (the ring is the outermost paint)
                    float best = float.MaxValue;
                    for (int q = 0; q < img.Length; q++)
                        if (before[q] != Bg)
                        {
                            float dx = q % w - x, dy = q / w - y;
                            best = Math.Min(best, dx * dx + dy * dy);
                        }
                    if (best <= bleed * bleed)
                    {
                        Assert.True(!PaintBleed.IsBackground(o[i], Bg, tol), "(" + x + ", " + y + ") within 6 px of the ring is paint now");
                        Assert.Equal(Ink, o[i], "(" + x + ", " + y + ") takes the ring's colour");
                        bled++;
                    }
                    else Assert.Equal(Bg, o[i], "(" + x + ", " + y + ") further than 6 px stays background");
                }
            Assert.True(ringPixels > 50 && bled > 500, "the image has a ring (" + ringPixels + ") and a bled band (" + bled + ")");
            int[] none = PaintBleed.Apply(img, w, h, Bg, tol, 0f);
            for (int i = 0; i < img.Length; i++) Assert.Equal(img[i], none[i], "bleedPx 0 changes nothing");
        }

        [Test]
        public static void BackgroundKeyUsesTheTolerancePerChannel()
        {
            Assert.True(PaintBleed.IsBackground(0x29181C, Bg, 0.08f), "JPEG noise around the background is background");
            Assert.True(PaintBleed.IsBackground(Bg + 0x140000, Bg, 0.08f), "20 of 255 in one channel is inside 0.08");
            Assert.True(!PaintBleed.IsBackground(Bg + 0x150000, Bg, 0.08f), "21 of 255 is outside 0.08");
            Assert.True(!PaintBleed.IsBackground(Ink, Bg, 0.08f), "the ink is paint");
            Assert.True(PaintBleed.IsBackground(Bg, Bg, 0f), "the exact colour at tolerance 0");
        }
    }

    public static class LookGlowTests
    {
        /// <summary>AC-8: the glow is a pure function of (t, Id), within its range, periodic, out of step between Ids.</summary>
        [Test]
        public static void GlowBreathesDeterministicallyAndSlowly()
        {
            MitoData d = LookFixtures.Data;
            double period = d.BreathPeriodS;
            double[] times = { 0, 0.1, 0.7, 1.3, 2.49, 7.77, 60, 3599.9, 3600 };
            for (int id = 1; id <= 50; id++)
                foreach (double t in times)
                {
                    float g = MitoLook.Glow(d, t, id);
                    Assert.Equal(g, MitoLook.Glow(d, t, id), "same t and Id, same value");
                    Assert.True(g >= d.GlowBase - 1e-6f && g <= d.GlowBase + d.BreathDepth + 1e-6f, "Id " + id + " t " + t + ": " + g + " in range");
                    Assert.True(Math.Abs(MitoLook.Glow(d, t + period, id) - g) < 1e-5f, "Id " + id + " t " + t + ": repeats after breathPeriodS");
                }
            Assert.True(d.BreathPhaseStepS > 0f, "the real data steps the phase");
            Assert.True(MitoLook.Glow(d, 0, 1) != MitoLook.Glow(d, 0, 2), "Ids 1 and 2 breathe out of step");
            Assert.True(d.BreathPeriodS >= 1f, "a breath takes at least 1 s (under 3 Hz)");
            // it really breathes: over one period it reaches near both ends
            float lo = float.MaxValue, hi = float.MinValue;
            for (int k = 0; k < 600; k++)
            {
                float g = MitoLook.Glow(d, k * period / 600.0, 7);
                lo = Math.Min(lo, g); hi = Math.Max(hi, g);
            }
            Assert.True(lo < d.GlowBase + 0.01f && hi > d.GlowBase + d.BreathDepth - 0.01f, "it spans glowBase..glowBase + breathDepth");
        }
    }

    public static class LookPoseTests
    {
        /// <summary>AC-9: every instance keeps the painting's yaw at every time.</summary>
        [Test]
        public static void MitochondrionDoesNotTurn()
        {
            MitoData d = LookFixtures.Data;
            foreach (double t in new[] { 0, 1.3, 60, 3600 })
                for (int id = 1; id <= 50; id++)
                {
                    Assert.Equal(d.Yaw, MitoLook.Yaw(d, id, t), "yaw of Id " + id + " at t " + t);
                    Assert.Equal(d.Yaw, MitoLook.Pose(d, id, t, 1f, 0.02f, -1f).YawDeg, "pose yaw of Id " + id + " at t " + t);
                }
            Assert.Equal(-122.0f, d.Yaw, "the real data's yaw is the re-fitted -122.0 of job 050");
        }
    }

    public static class LookMeshTests
    {
        static string Key(int a, int b, int c) { return a + "," + b + "," + c; }

        /// <summary>AC-10: the glow fold is a lifted copy of the tear's hull triangles, and the hull keeps all of its own.</summary>
        [Test]
        public static void GlowFoldIsASeparatePiece()
        {
            MitoModel m = LookFixtures.Look.Model;
            float lift = m.Data.GlowLift;
            Assert.True(m.GlowTriangles.Count > 0, "the glow fold is not empty");
            Assert.Equal(MitoModel.Rings * MitoModel.Sides * 2, m.HullTriangleCount, "the hull holds all its triangles");
            var hull = new HashSet<string>();
            for (int t = 0; t < m.HullTriangleCount * 3; t += 3) hull.Add(Key(m.BodyTriangles[t], m.BodyTriangles[t + 1], m.BodyTriangles[t + 2]));
            for (int t = 0; t < m.GlowTriangles.Count; t += 3)
            {
                var src = new int[3];
                for (int k = 0; k < 3; k++)
                {
                    int g = m.GlowTriangles[t + k];
                    Assert.True(g >= m.GlowFirstVertex && m.Parts[g] == MitoPart.Glow, "glow vertex " + g + " is its own vertex");
                    int h = m.GlowSource[g - m.GlowFirstVertex];
                    src[k] = h;
                    Assert.True(h < m.HullVertexCount, "glow vertex " + g + " copies a hull vertex");
                    Vec3 want = m.Vertices[h] + m.Normals[h] * lift;
                    Assert.True((m.Vertices[g] - want).Length <= 1e-4f, "glow vertex " + g + " is lifted by glowLift along the normal");
                }
                Assert.True(hull.Contains(Key(src[0], src[1], src[2])), "glow triangle " + t / 3 + " copies a hull triangle");
                int inTear = 0;
                for (int k = 0; k < 3; k++) if (m.Tear[src[k]] > MitoModel.TearThreshold) inTear++;
                Assert.True(inTear >= 2, "glow triangle " + t / 3 + " lies in the tear");
            }
        }

        /// <summary>The mesh faces outward (Unity's clockwise front), so the shading and the inverted-hull ink work.</summary>
        [Test]
        public static void MeshFacesOutward()
        {
            MitoModel m = LookFixtures.Look.Model;
            int checkedTris = 0, wrong = 0;
            for (int t = 0; t < m.BodyTriangles.Count; t += 3)
            {
                int a = m.BodyTriangles[t], b = m.BodyTriangles[t + 1], c = m.BodyTriangles[t + 2];
                Vec3 f = Vec3.Cross(m.Vertices[b] - m.Vertices[a], m.Vertices[c] - m.Vertices[a]);
                if (f.Length < 1e-9f) continue;
                checkedTris++;
                if (Vec3.Dot(f, m.Normals[a] + m.Normals[b] + m.Normals[c]) <= 0f) wrong++;
            }
            Assert.True(checkedTris > 5000 && wrong == 0, wrong + " of " + checkedTris + " triangles face against their normals");
            // hull normals point away from the bean's centre line
            int inward = 0;
            for (int i = 0; i < m.HullVertexCount; i++)
            {
                Vec3 v = m.Vertices[i];
                Vec3 axis = new Vec3(v.X, m.Data.HalfWidth * m.Data.HeightRatio * 0.35f + 0.02f, 0f);
                if (Vec3.Dot(v - axis, m.Normals[i]) < -1e-4f) inward++;
            }
            Assert.True(inward < m.HullVertexCount / 20, inward + " hull normals point inward");
            Assert.Equal(m.Vertices.Count, m.Normals.Count, "one normal per vertex");
            Assert.Equal(m.Vertices.Count, m.Parts.Count, "one part id per vertex");
            Assert.True(m.Vertices.Count < 65535, "fits 16-bit indices");
        }
    }

    public static class LookHullTests
    {
        /// <summary>The hull normal under the painting pixel q (the camera ray's hit); fails when the ray misses.</summary>
        static Vec3 HullNormalAt(MitoModel m, PaintPoint q, string what)
        {
            Vec3 p, n;
            Assert.True(m.RayHitsHull(q, out p, out n), what + ": the ray through " + q + " hits the hull");
            return n;
        }

        /// <summary>AC-5 (job 050): every chimney stands on the roof.</summary>
        [Test]
        public static void ChimneysStandOnTheRoof()
        {
            MitoModel m = LookFixtures.Look.Model;
            for (int i = 0; i < m.Chimneys.Count; i++)
            {
                FittedPipe p = m.Chimneys[i];
                Assert.True(p.OnSurface, p.Key + " starts on the hull");
                Vec3 n = HullNormalAt(m, m.Data.Chimneys[i].Base, p.Key);
                Assert.True(n.Y >= 0.3f, p.Key + ": hull normal y " + LookFixtures.F(n.Y) + " at its base is at least 0.3");
            }
        }

        /// <summary>
        /// AC-4 (job 050): the hull follows the painted outline, ends included. The camera ray through every outline
        /// point moved outlineTolerancePx towards the hull box centre hits the hull; moved as far away, it misses.
        /// </summary>
        [Test]
        public static void HullFollowsTheOutline()
        {
            MitoModel m = LookFixtures.Look.Model;
            MitoData d = m.Data;
            float cx = 0.5f * (d.HullLeft + d.HullRight), cy = 0.5f * (d.HullTop + d.HullBottom), tol = d.OutlineTolerancePx;
            Assert.Equal(32f, tol, "outlineTolerancePx is the 32 px the owner accepted");
            foreach (OutlinePoint o in d.Outline)
            {
                float ux = cx - o.X, uy = cy - o.Y, l = MathF.Sqrt(ux * ux + uy * uy);
                ux /= l; uy /= l;
                Assert.True(m.RayHitsHull(new PaintPoint(o.X + ux * tol, o.Y + uy * tol)), o.Key + ": the ray " + LookFixtures.F(tol) + " px inside hits the hull");
                Assert.True(!m.RayHitsHull(new PaintPoint(o.X - ux * tol, o.Y - uy * tol)), o.Key + ": the ray " + LookFixtures.F(tol) + " px outside misses the hull");
            }
        }

        /// <summary>AC-6 (job 050): every leg, 1 to 12, leaves the side of the hull.</summary>
        [Test]
        public static void LegsLeaveTheSide()
        {
            MitoModel m = LookFixtures.Look.Model;
            Assert.Equal(12, m.Legs.Count, "twelve legs");
            for (int i = 0; i < m.Legs.Count; i++)
            {
                FittedPipe p = m.Legs[i];
                Assert.True(p.OnSurface, p.Key + " starts on the hull");
                Vec3 n = HullNormalAt(m, m.Data.Legs[i].HullEnd, p.Key);
                Assert.True(n.Y < 0.3f, p.Key + ": hull normal y " + LookFixtures.F(n.Y) + " at its start is below 0.3");
            }
        }

        /// <summary>AC-7 (job 050): one smooth, closed body above the floor on a straight centre line.</summary>
        [Test]
        public static void HullIsSmoothClosedAndAboveTheFloor()
        {
            MitoModel m = LookFixtures.Look.Model;
            MitoModel bean = MitoModel.BuildBean(m.Data);
            int R = MitoModel.Rings, zone = m.Data.EndCapRings;
            Assert.Equal((R + 1) * (MitoModel.Sides + 1), m.HullVertexCount, "(Rings + 1) x (Sides + 1) hull vertices");
            for (int i = 0; i < m.HullVertexCount; i++) Assert.True(m.Vertices[i].Y >= 0f, "hull vertex " + i + " y " + m.Vertices[i].Y + " is above the floor");
            foreach (var f in new[] { Tuple.Create("roof", m.Roof), Tuple.Create("belly", m.Belly), Tuple.Create("end cap", m.Cap) })
            {
                Assert.Equal(R + 1, f.Item2.Length, f.Item1 + ": one factor per ring");
                for (int i = 0; i < R; i++)
                {
                    float a = f.Item2[i], b = f.Item2[i + 1];
                    Assert.True(Math.Abs(a - b) <= 0.15f * Math.Max(a, b) + 1e-5f, f.Item1 + " factor steps from " + a + " to " + b + " at ring " + i);
                }
                for (int i = 0; i <= R; i++)
                    Assert.True(f.Item2[i] >= MitoModel.MinFactor - 1e-6f && f.Item2[i] <= MitoModel.MaxFactor + 1e-6f, f.Item1 + " factor " + f.Item2[i] + " at ring " + i + " inside its bounds");
            }
            for (int i = zone; i <= R - zone; i++) Assert.Equal(1f, m.Cap[i], "end-cap factor of ring " + i + " outside the end zones");
            for (int i = 0; i <= R; i++)
                Assert.True((m.RingCentre(i) - bean.RingCentre(i)).Length <= 0.001f, "ring " + i + "'s centre on the unshaped centre line");
        }

        /// <summary>AC-8 (job 050): the painting is not stretched.</summary>
        [Test]
        public static void PaintingIsNotStretched()
        {
            MitoProjection p = LookFixtures.Look.Model.Projection;
            float ratio = p.ScaleY / p.ScaleX;
            Assert.True(ratio >= 0.85f && ratio <= 1.15f, "ScaleY / ScaleX = " + LookFixtures.F(ratio) + " inside 0.85..1.15");
        }

        /// <summary>
        /// Index-weighted sums of every vertex and normal coordinate (and the vertex count). Sums of doubles move by
        /// about 1e-6 between CPUs and runtimes, where a bit hash flips on the last bit of one float, so the test
        /// compares them within a tolerance instead.
        /// </summary>
        public static double[] HullSignature(MitoModel m)
        {
            var s = new double[7];
            s[0] = m.Vertices.Count;
            for (int i = 0; i < m.Vertices.Count; i++)
            {
                Vec3 p = m.Vertices[i], n = m.Normals[i];
                double w = 1.0 + (i % 97) / 97.0;
                s[1] += p.X * w; s[2] += p.Y * w; s[3] += p.Z * w;
                s[4] += n.X * w; s[5] += n.Y * w; s[6] += n.Z * w;
            }
            return s;
        }

        /// <summary>The signature of the real data's model measured on the base commit 7692637 of job 054 (48 passes as a constant).</summary>
        public static readonly double[] HullSignatureAt48 = new double[] { 3972, 204.2229798832205, 1248.953905821877, 328.46640498007565, -36.3295782453293, -434.73666006258003, 343.1691069234464 };

        /// <summary>Tolerance on each signature sum. MitoModel calls MathF.Pow/Exp/Sin/Cos, which .NET hands to the OS's libm
        /// (Apple libm, glibc, UCRT); they differ in the last bit and 48 chained shaping passes amplify that (spike 056):
        /// one ulp moves a sum by up to about 1.0, vertices by at most 0.00015 units. A different pass count moves a sum by 0.36 or more,
        /// which the pass-count check below catches without depending on libm.</summary>
        public const double HullSignatureTolerance = 1.5;

        /// <summary>The hull's extent on each axis (max minus min of the vertices): a measure with a wide margin to libm noise.</summary>
        public static double[] HullExtent(MitoModel m)
        {
            double[] lo = { double.MaxValue, double.MaxValue, double.MaxValue }, hi = { double.MinValue, double.MinValue, double.MinValue };
            foreach (Vec3 p in m.Vertices)
            {
                double[] v = { p.X, p.Y, p.Z };
                for (int k = 0; k < 3; k++) { lo[k] = Math.Min(lo[k], v[k]); hi[k] = Math.Max(hi[k], v[k]); }
            }
            return new[] { hi[0] - lo[0], hi[1] - lo[1], hi[2] - lo[2] };
        }

        static MitoModel BuildAtPasses(int passes)
        {
            return MitoModel.Build(MitoData.Parse(LookFixtures.Replace("shapePasses", "shapePasses = " + passes)));
        }

        /// <summary>AC-2 (job 054): at shapePasses = 48 the hull is the hull before job 054: the exact vertex count, and each sum
        /// within the libm tolerance (job 057).</summary>
        [Test]
        public static void HullUnchangedAt48Passes()
        {
            double[] got = HullSignature(MitoModel.Build(LookFixtures.Data));
            Assert.Equal((int)HullSignatureAt48[0], (int)got[0], "vertex count at 48 passes");
            for (int k = 1; k < got.Length; k++)
            {
                Assert.True(Math.Abs(got[k] - HullSignatureAt48[k]) <= HullSignatureTolerance,
                            "signature " + k + " at 48 passes: expected " + HullSignatureAt48[k].ToString("R", System.Globalization.CultureInfo.InvariantCulture)
                            + ", got " + got[k].ToString("R", System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        /// <summary>The hull's extent at 48 passes, measured on the reference profile (macOS arm64).</summary>
        public static readonly double[] HullExtentAt48 = new double[] { 1.7755746841430664, 0.7467876244336367, 1.3410810828208923 };

        /// <summary>Job 057: a check that does not depend on libm. One pass more or fewer moves the Y extent by about 0.0018 and the Z extent
        /// by about 0.0021, libm noise at most 0.00015, so a tolerance of 0.0008 catches a different pass count (it fails at 47 and 49).</summary>
        [Test]
        public static void HullExtentSaysFortyEightPasses()
        {
            const double tol = 0.0008;
            double[] e48 = HullExtent(BuildAtPasses(48));
            for (int k = 0; k < 3; k++)
                Assert.True(Math.Abs(e48[k] - HullExtentAt48[k]) <= tol, "extent " + k + " at 48 passes: " + e48[k].ToString("R", System.Globalization.CultureInfo.InvariantCulture));
            foreach (int n in new[] { 47, 49 })
            {
                double[] e = HullExtent(BuildAtPasses(n));
                Assert.True(Math.Abs(e[1] - HullExtentAt48[1]) > tol || Math.Abs(e[2] - HullExtentAt48[2]) > tol, n + " passes is told apart from 48");
            }
        }

        /// <summary>AC-9 (job 050): the same data gives the same shape, bit for bit.</summary>
        [Test]
        public static void ShapeIsDeterministic()
        {
            MitoData d = LookFixtures.Data;
            MitoModel a = MitoModel.Build(d), b = MitoModel.Build(LookFixtures.Data);
            Assert.Equal(a.Vertices.Count, b.Vertices.Count, "same vertex count");
            for (int i = 0; i < a.Vertices.Count; i++)
            {
                Vec3 p = a.Vertices[i], q = b.Vertices[i], n = a.Normals[i], o = b.Normals[i];
                Assert.True(BitConverter.SingleToInt32Bits(p.X) == BitConverter.SingleToInt32Bits(q.X)
                            && BitConverter.SingleToInt32Bits(p.Y) == BitConverter.SingleToInt32Bits(q.Y)
                            && BitConverter.SingleToInt32Bits(p.Z) == BitConverter.SingleToInt32Bits(q.Z)
                            && BitConverter.SingleToInt32Bits(n.X) == BitConverter.SingleToInt32Bits(o.X)
                            && BitConverter.SingleToInt32Bits(n.Y) == BitConverter.SingleToInt32Bits(o.Y)
                            && BitConverter.SingleToInt32Bits(n.Z) == BitConverter.SingleToInt32Bits(o.Z), "vertex " + i + " bit-identical");
            }
        }
    }

    public static class LookShaderTests
    {
        /// <summary>The code and the shader share one contract: the shader declares and reads every property the code sets.</summary>
        [Test]
        public static void ShaderHasEveryPropertyTheCodeSets()
        {
            string path = Path.Combine(TestRunner.Root, "unity", "Assets", "Art", "Mitochondrion", "Resources", MitoShader.Resource + ".shader");
            Assert.True(File.Exists(path), path + " exists");
            string shader = File.ReadAllText(path);
            Assert.True(shader.Contains("Shader \"" + MitoShader.Name + "\""), "the shader is named " + MitoShader.Name);
            int props = shader.IndexOf("Properties", StringComparison.Ordinal), cg = shader.IndexOf("CGINCLUDE", StringComparison.Ordinal);
            Assert.True(props > 0 && cg > props, "the shader has a Properties block before its code");
            string block = shader.Substring(props, cg - props), code = shader.Substring(cg);
            foreach (string name in MitoShader.All)
            {
                Assert.True(Regex.IsMatch(block, "(^|[\\s\\]])" + Regex.Escape(name) + " \\(", RegexOptions.Multiline), name + " is declared in Properties");
                bool state = name == MitoShader.SrcBlend || name == MitoShader.DstBlend || name == MitoShader.ZWrite;
                string use = state ? "[" + name + "]" : name;
                Assert.True(code.Contains(use), name + " is used by the shader" + (state ? " as render state" : ""));
            }
            Assert.True(shader.Contains("\"DisableBatching\" = \"True\""), "batching is off (object-space projection)");
            // the projection is the helper's planes: two dot products of the object-space position
            Assert.True(shader.Contains("dot(objectPos, _PaintU.xyz) + _PaintU.w") && shader.Contains("dot(objectPos, _PaintV.xyz) + _PaintV.w"),
                        "the shader computes uv from the object-space planes of MitoProjection.UvPlanes");
            foreach (string f in new[] { "PaintedMito.cs", "MitoProjector.cs" })
            {
                string cs = File.ReadAllText(Path.Combine(TestRunner.Root, "unity", "Assets", "Cytocoon", "Game", f));
                foreach (Match m in Regex.Matches(cs, "\"(_[A-Za-z]+)\""))
                    Assert.True(Array.IndexOf(MitoShader.All, m.Groups[1].Value) >= 0, f + " names " + m.Groups[1].Value + " only through MitoShader");
            }
        }
    }

    public static class LedgerTests
    {
        static string Section(string md, string heading)
        {
            int i = md.IndexOf("\n" + heading + "\n", StringComparison.Ordinal);
            if (i < 0) return "";
            int j = md.IndexOf("\n## ", i + heading.Length + 1, StringComparison.Ordinal);
            return j < 0 ? md.Substring(i) : md.Substring(i, j - i);
        }

        /// <summary>
        /// AC-11: every file under unity/Assets/Art has exactly one ASSETS.md row with its size and an allowed
        /// licence, and every Gemini row names a listed prompt and a mock/gemini original with the same bytes.
        /// </summary>
        [Test]
        public static void LedgerFollowsTheGeminiRule()
        {
            string root = TestRunner.Root;
            string game = File.ReadAllText(Path.Combine(root, "GAME.md")).Replace("\r\n", "\n");
            var licences = new HashSet<string>();
            foreach (string line in Section(game, "## Allowed asset licences").Split('\n'))
            {
                Match lm = Regex.Match(line, "^- (\\S+)");
                if (lm.Success) licences.Add(lm.Groups[1].Value);
            }
            Assert.True(licences.Contains("own"), "GAME.md lists the licence own");
            string prompts = File.ReadAllText(Path.Combine(root, "mock", "gemini", "prompts.md"));
            var promptIds = new HashSet<string>();
            foreach (Match pm in Regex.Matches(prompts, "^\\| `[^`]+` \\| ([A-Z0-9]+),", RegexOptions.Multiline)) promptIds.Add(pm.Groups[1].Value);
            Assert.True(promptIds.Contains("T2"), "prompts.md lists prompt T2");

            var rows = new Dictionary<string, string[]>();
            var count = new Dictionary<string, int>();
            foreach (string line in File.ReadAllText(Path.Combine(root, "ASSETS.md")).Replace("\r\n", "\n").Split('\n'))
            {
                if (!line.StartsWith("| unity/", StringComparison.Ordinal)) continue;
                string[] cells = line.Trim().Trim('|').Split('|');
                Assert.Equal(5, cells.Length, "ledger row '" + line + "' has five cells");
                for (int k = 0; k < cells.Length; k++) cells[k] = cells[k].Trim();
                rows[cells[0]] = cells;
                count[cells[0]] = (count.ContainsKey(cells[0]) ? count[cells[0]] : 0) + 1;
            }
            string art = Path.Combine(root, "unity", "Assets", "Art");
            var files = new List<string>();
            if (Directory.Exists(art))
                foreach (string f in Directory.GetFiles(art, "*", SearchOption.AllDirectories))
                    if (!f.EndsWith(".meta", StringComparison.Ordinal) && !Path.GetFileName(f).StartsWith(".", StringComparison.Ordinal))
                        files.Add(Path.GetRelativePath(root, f).Replace('\\', '/'));
            files.Sort(string.CompareOrdinal);
            foreach (string f in files)
            {
                Assert.True(count.ContainsKey(f), f + " has a ledger row");
                Assert.Equal(1, count[f], f + ": rows");
                string[] r = rows[f];
                Assert.Equal(new FileInfo(Path.Combine(root, f)).Length.ToString(CultureInfo.InvariantCulture), r[4], f + ": bytes");
                Assert.True(licences.Contains(r[2]), f + ": licence '" + r[2] + "' is allowed");
            }
            foreach (KeyValuePair<string, string[]> kv in rows)
            {
                Assert.True(File.Exists(Path.Combine(root, kv.Key)), kv.Key + " (a ledger row) exists");
                string source = kv.Value[1];
                if (source.IndexOf("Gemini", StringComparison.Ordinal) < 0) continue;
                Match g = Regex.Match(source, "^copy of mock/gemini/([^ ()]+) \\(Gemini, prompt ([A-Z0-9]+)\\)");
                Assert.True(g.Success, kv.Key + ": the source '" + source + "' reads 'copy of mock/gemini/<file> (Gemini, prompt <id>)'");
                Assert.True(promptIds.Contains(g.Groups[2].Value), kv.Key + ": prompt " + g.Groups[2].Value + " is listed in prompts.md");
                string original = Path.Combine(root, "mock", "gemini", g.Groups[1].Value);
                Assert.True(File.Exists(original), kv.Key + ": the original mock/gemini/" + g.Groups[1].Value + " exists");
                byte[] a = File.ReadAllBytes(original), b = File.ReadAllBytes(Path.Combine(root, kv.Key));
                Assert.True(a.Length == b.Length && ((ReadOnlySpan<byte>)a).SequenceEqual(b), kv.Key + " has the same bytes as its original");
                Assert.Equal("own", kv.Value[2], kv.Key + ": a Gemini painting's licence");
                Assert.Equal("owner (Gemini)", kv.Value[3], kv.Key + ": a Gemini painting's author");
            }
        }
    }
}
