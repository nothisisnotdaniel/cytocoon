using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Cytocoon.Look;

namespace Cytocoon.Sim.Tests
{
    /// <summary>The painted nucleus's look data and proxy (job 059).</summary>
    public static class NucleusFixtures
    {
        public static string Path_ { get { return Path.Combine(Program.DataDir(TestRunner.Root), NucleusData.File); } }
        public static string Text { get { return File.ReadAllText(Path_); } }
        public static NucleusData Data { get { return NucleusData.Parse(Text); } }
        public static NucleusModel Model { get { return NucleusModel.Build(Data); } }

        /// <summary>The real data with the line of key replaced by the given line (or removed when null).</summary>
        public static string Replace(string key, string line)
        {
            var lines = new List<string>(Text.Replace("\r\n", "\n").Split('\n'));
            var rx = new Regex("^\\s*" + Regex.Escape(key) + "\\s*=");
            bool found = false;
            for (int i = lines.Count - 1; i >= 0; i--)
                if (rx.IsMatch(lines[i]))
                {
                    found = true;
                    if (line == null) lines.RemoveAt(i); else lines[i] = line;
                }
            if (!found) throw new AssertFailed(key + " is in " + NucleusData.File);
            return string.Join("\n", lines);
        }

        /// <summary>The real data without any line whose key starts with prefix.</summary>
        public static string Without(string prefix)
        {
            var kept = new List<string>();
            foreach (string l in Text.Replace("\r\n", "\n").Split('\n'))
                if (!l.TrimStart().StartsWith(prefix, StringComparison.Ordinal)) kept.Add(l);
            return string.Join("\n", kept);
        }

        public static int LineOf(string key)
        {
            string[] lines = Text.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++) if (Regex.IsMatch(lines[i], "^\\s*" + Regex.Escape(key) + "\\s*=")) return i + 1;
            return -1;
        }

        public static string F(float v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        public static float Horizontal(Vec3 v) { return MathF.Sqrt(v.X * v.X + v.Z * v.Z); }
    }

    public static class NucleusDataTests
    {
        /// <summary>AC-2: the real nucleus data parses, and every value is inside its range and the painting.</summary>
        [Test]
        public static void RealNucleusDataIsValid()
        {
            NucleusData d = NucleusFixtures.Data;
            foreach (MitoData.Tunable t in NucleusData.Tunables)
                Assert.True(d.Get(t.Name) >= t.Min && d.Get(t.Name) <= t.Max, t.Name + " = " + NucleusFixtures.F(d.Get(t.Name)) + " inside its range");
            Assert.Equal(2688f, d.PaintW, "paintW is the painting's width");
            Assert.Equal(1512f, d.PaintH, "paintH is the painting's height");
            var xs = new List<float> { d.DomeLeft, d.DomeRight };
            var ys = new List<float> { d.DomeTop, d.DomeBottom };
            Assert.True(d.DomeLeft < d.DomeRight && d.DomeTop < d.DomeBottom, "the dome box is not empty");
            Assert.True(d.Spires.Count >= 1 && d.Spires.Count <= 16, d.Spires.Count + " spires (1..16)");
            Assert.True(d.Roots.Count <= 24, d.Roots.Count + " roots (at most 24)");
            foreach (PaintedSpire s in d.Spires)
            {
                xs.Add(s.BaseX); xs.Add(s.TipX); ys.Add(s.BaseY); ys.Add(s.TipY);
                Assert.True(s.TipY < s.BaseY, s.Key + ": the tip lies above the base");
            }
            foreach (PaintedRoot r in d.Roots)
            {
                xs.Add(r.DomeX); xs.Add(r.FootX); ys.Add(r.DomeY); ys.Add(r.FootY);
                Assert.True(r.FootY > r.DomeY, r.Key + ": the foot lies below the dome point");
            }
            foreach (float x in xs) Assert.True(x >= 0f && x <= d.PaintW, "x " + NucleusFixtures.F(x) + " inside 0..paintW");
            foreach (float y in ys) Assert.True(y >= 0f && y <= d.PaintH, "y " + NucleusFixtures.F(y) + " inside 0..paintH");
        }

        static void Refused(string text, string mustName, string what)
        {
            try
            {
                NucleusData.Parse(text);
            }
            catch (FormatException e)
            {
                Assert.True(e.Message.Contains(mustName), what + ": the message '" + e.Message + "' names '" + mustName + "'");
                return;
            }
            throw new AssertFailed(what + ": no FormatException");
        }

        /// <summary>AC-3: bad data throws a FormatException whose message names the line or the key.</summary>
        [Test]
        public static void BadNucleusDataIsRefused()
        {
            Refused(NucleusFixtures.Replace("domeRings", "domeRings 12"), "line " + NucleusFixtures.LineOf("domeRings"), "a malformed line");
            Refused(NucleusFixtures.Text + "\nporeGlow = 0.4\n", "poreGlow", "an unknown key");
            Refused(NucleusFixtures.Replace("domeLeft", null), "domeLeft", "a missing domeLeft");
            Refused(NucleusFixtures.Replace("domeRadius", "domeRadius = 2.0"), "domeRadius", "domeRadius = 2.0");
            Refused(NucleusFixtures.Replace("domeSides", "domeSides = 32.5"), "domeSides", "domeSides = 32.5");
            Refused(NucleusFixtures.Replace("spire.2", "spire.2 = 1006 475 1025 500 35"), "spire.2", "a spire whose tipY is below its baseY");
            Refused(NucleusFixtures.Replace("root.3", "root.3 = 943 1079 686 1600 21"), "root.3", "a root foot outside the painting");
            Refused(NucleusFixtures.Without("spire."), "spire", "no spire line");
            // the other refusals of rule 1
            Refused(NucleusFixtures.Text + "\ngrowPx = 3\n", "growPx", "a key set twice");
            Refused(NucleusFixtures.Replace("shadeAmount", null), "shadeAmount", "a missing tunable");
            Refused(NucleusFixtures.Replace("domeRight", "domeRight = 700"), "domeRight", "a dome box with left >= right");
            Refused(NucleusFixtures.Replace("domeBottom", "domeBottom = 300"), "domeBottom", "a dome box with top >= bottom");
            Refused(NucleusFixtures.Replace("root.2", "root.2 = 814 964 486 900 21"), "root.2", "a root foot above its dome point");
            Refused(NucleusFixtures.Replace("spire.3", "spire.9 = 1162 394 1162 331 16"), "spire.3", "spire numbering with a gap");
            Refused(NucleusFixtures.Replace("spire.1", "spire.1 = 840 660 835 460"), "spire.1", "a spire with four numbers");
            Refused(NucleusFixtures.Replace("bleedPx", "bleedPx = wide"), "bleedPx", "a value that is not a number");
            var many = new System.Text.StringBuilder(NucleusFixtures.Text);
            for (int n = 8; n <= 17; n++) many.Append("\nspire." + n + " = 1162 394 1162 331 16");
            Refused(many.ToString(), "spire", "17 spires");
            var roots = new System.Text.StringBuilder(NucleusFixtures.Text);
            for (int n = 9; n <= 25; n++) roots.Append("\nroot." + n + " = 943 1079 686 1236 21");
            Refused(roots.ToString(), "root", "25 roots");
            Assert.Throws<FormatException>(() => NucleusData.Parse(null), "a missing file");
            Assert.Throws<FormatException>(() => NucleusData.Parse(""), "an empty file");
        }

        /// <summary>AC-8: the nucleus's keyTolerance and bleedPx reach the look unchanged.</summary>
        [Test]
        public static void NucleusKeyAndBleedPassThrough()
        {
            NucleusData d = NucleusFixtures.Data;
            Assert.Equal(0.08f, d.KeyTolerance, "the real keyTolerance");
            Assert.Equal(6f, d.BleedPx, "the real bleedPx");
            NucleusData e = NucleusData.Parse(NucleusFixtures.Replace("keyTolerance", "keyTolerance = 0.137").Replace("bleedPx = 6", "bleedPx = 11.5"));
            Assert.Equal(0.137f, e.KeyTolerance, "a changed keyTolerance is passed through");
            Assert.Equal(11.5f, e.BleedPx, "a changed bleedPx is passed through");
            Assert.Equal(MitoData.Background, NucleusData.Background, "the same background key as the mitochondrion (#2A1A1D)");
        }

        /// <summary>AC-10: no file under Core names the nucleus's look types.</summary>
        [Test]
        public static void CoreNeverNamesTheNucleusLook()
        {
            string core = Path.Combine(TestRunner.Root, "unity", "Assets", "Cytocoon", "Core");
            var files = new List<string>(Directory.GetFiles(core, "*.cs", SearchOption.AllDirectories));
            files.Sort(string.CompareOrdinal);
            foreach (string f in files)
            {
                string s = File.ReadAllText(f);
                foreach (string type in new[] { "NucleusData", "NucleusModel", "NucleusProjection" })
                    Assert.True(!s.Contains(type), Path.GetFileName(f) + " does not name " + type);
            }
        }

        /// <summary>Rules 2, 6 and 7: the loader uses the MitoShader contract, warns once with the fallback text, and CellView makes the nucleus once.</summary>
        [Test]
        public static void NucleusUsesTheShaderContract()
        {
            string game = Path.Combine(TestRunner.Root, "unity", "Assets", "Cytocoon", "Game");
            string cs = File.ReadAllText(Path.Combine(game, "PaintedNucleus.cs"));
            foreach (Match m in Regex.Matches(cs, "\"(_[A-Za-z]+)\""))
                Assert.True(false, "PaintedNucleus.cs names " + m.Groups[1].Value + " only through MitoShader");
            Assert.True(cs.Contains("MitoShader.Name") && cs.Contains("MitoShader.All"), "PaintedNucleus loads Cytocoon/MitoPainted and checks every property");
            Assert.True(cs.Contains("Cytocoon: the painted nucleus is off, drawing the sphere instead: "), "the fallback warning of rule 2");
            Assert.True(cs.Contains("new GameObject(\"Nucleus\")"), "the one object is named Nucleus");
            string view = File.ReadAllText(Path.Combine(game, "CellView.cs"));
            int draw = view.IndexOf("public void Draw(", StringComparison.Ordinal);
            Assert.True(draw > 0 && view.IndexOf("PaintedNucleus", draw, StringComparison.Ordinal) < 0, "CellView.Draw never rebuilds the nucleus");
            Assert.True(view.IndexOf("PaintedNucleus.Create", StringComparison.Ordinal) > 0, "CellView makes the painted nucleus");
        }
    }

    public static class NucleusModelTests
    {
        /// <summary>AC-4: the proxy is the dome, the spires and the roots of rule 3, facing outward.</summary>
        [Test]
        public static void ProxyIsDomeSpiresAndRoots()
        {
            NucleusModel m = NucleusFixtures.Model;
            NucleusData d = m.Data;
            float highest = float.MinValue;
            for (int i = 0; i < m.DomeVertexCount; i++)
            {
                Vec3 v = m.Vertices[i];
                float r = NucleusFixtures.Horizontal(v);
                float e = (r / d.DomeRadius) * (r / d.DomeRadius) + (v.Y / d.DomeHeight) * (v.Y / d.DomeHeight);
                Assert.True(Math.Abs(e - 1f) <= 1e-3f, "dome vertex " + i + " lies on the ellipsoid (" + NucleusFixtures.F(e) + ")");
                Assert.True(v.Y >= 0f && v.Y <= d.DomeHeight + 1e-4f, "dome vertex " + i + " at height " + NucleusFixtures.F(v.Y));
                highest = Math.Max(highest, v.Y);
            }
            Assert.True(Math.Abs(highest - d.DomeHeight) <= 1e-4f, "the highest dome vertex is at domeHeight (" + NucleusFixtures.F(highest) + ")");
            Assert.Equal(d.DomeRings * d.DomeSides + 1, m.DomeVertexCount, "domeRings rings of domeSides sides and one apex");
            Assert.Equal(d.Spires.Count, m.Spires.Count, "one spire per spire.<n> line");
            Assert.Equal(d.Roots.Count, m.Roots.Count, "one root per root.<n> line");
            for (int i = 0; i < m.Spires.Count; i++) Assert.Equal(d.Spires[i].Key, m.Spires[i].Key, "spire " + i + " in the order of its number");
            foreach (FittedRoot r in m.Roots)
            {
                Assert.Equal(d.RootSides, r.FootVertexCount, r.Key + ": one foot vertex per side");
                for (int i = r.FootFirstVertex; i < r.FootFirstVertex + r.FootVertexCount; i++)
                    Assert.True(Math.Abs(m.Vertices[i].Y) <= 1e-4f, r.Key + ": foot vertex " + i + " on the floor (y " + NucleusFixtures.F(m.Vertices[i].Y) + ")");
                Assert.True(Math.Abs(r.Foot.Y) <= 1e-4f, r.Key + ": the foot centre on the floor");
            }

            // the check of LookMeshTests.MeshFacesOutward: every triangle faces along its vertices' normals
            int checkedTris = 0, wrong = 0;
            for (int t = 0; t < m.Triangles.Count; t += 3)
            {
                int a = m.Triangles[t], b = m.Triangles[t + 1], c = m.Triangles[t + 2];
                Vec3 f = Vec3.Cross(m.Vertices[b] - m.Vertices[a], m.Vertices[c] - m.Vertices[a]);
                if (f.Length < 1e-9f) continue;
                checkedTris++;
                if (Vec3.Dot(f, m.Normals[a] + m.Normals[b] + m.Normals[c]) <= 0f) wrong++;
            }
            Assert.True(checkedTris > m.Triangles.Count / 3 / 2 && wrong == 0, wrong + " of " + checkedTris + " triangles face against their normals");
            // dome triangles face away from the dome's centre
            for (int t = 0; t < m.Triangles.Count; t += 3)
            {
                int a = m.Triangles[t], b = m.Triangles[t + 1], c = m.Triangles[t + 2];
                if (a >= m.DomeVertexCount) continue;
                Vec3 f = Vec3.Cross(m.Vertices[b] - m.Vertices[a], m.Vertices[c] - m.Vertices[a]);
                Vec3 centroid = (m.Vertices[a] + m.Vertices[b] + m.Vertices[c]) / 3f;
                Assert.True(Vec3.Dot(f, centroid) > 0f, "dome triangle " + t / 3 + " faces outward");
            }
            Assert.Equal(m.Vertices.Count, m.Normals.Count, "one normal per vertex");
            Assert.True(m.Vertices.Count < 65535, "fits 16-bit indices");
        }

        /// <summary>AC-7: the proxy is the same every time it is built from the same text.</summary>
        [Test]
        public static void NucleusProxyIsDeterministic()
        {
            string text = NucleusFixtures.Text;
            NucleusModel a = NucleusModel.Build(NucleusData.Parse(text)), b = NucleusModel.Build(NucleusData.Parse(text));
            Assert.Equal(a.Vertices.Count, b.Vertices.Count, "vertex count");
            for (int i = 0; i < a.Vertices.Count; i++)
            {
                Assert.True(a.Vertices[i].X == b.Vertices[i].X && a.Vertices[i].Y == b.Vertices[i].Y && a.Vertices[i].Z == b.Vertices[i].Z, "vertex " + i);
                Assert.True(a.Normals[i].X == b.Normals[i].X && a.Normals[i].Y == b.Normals[i].Y && a.Normals[i].Z == b.Normals[i].Z, "normal " + i);
            }
            Assert.Equal(a.Triangles.Count, b.Triangles.Count, "index count");
            for (int i = 0; i < a.Triangles.Count; i++) Assert.Equal(a.Triangles[i], b.Triangles[i], "index " + i);
        }

        /// <summary>AC-6: every vertex lies within footprintMax of the centre and above the floor, clear of organelle slot 0.</summary>
        [Test]
        public static void NucleusStaysClearOfTheOrganelles()
        {
            NucleusModel m = NucleusFixtures.Model;
            NucleusData d = m.Data;
            float widest = 0f, lowest = float.MaxValue;
            for (int i = 0; i < m.Vertices.Count; i++)
            {
                Vec3 v = m.Vertices[i];
                float r = NucleusFixtures.Horizontal(v);
                widest = Math.Max(widest, r);
                lowest = Math.Min(lowest, v.Y);
                Assert.True(r <= d.FootprintMax, "vertex " + i + " at horizontal distance " + NucleusFixtures.F(r) + " (footprintMax " + NucleusFixtures.F(d.FootprintMax) + ")");
                Assert.True(v.Y >= -1e-4f, "vertex " + i + " at height " + NucleusFixtures.F(v.Y) + " is not below the floor");
            }
            Assert.True(d.FootprintMax <= 1.1f, "footprintMax is at most 1.1");
            MitoData mito = LookFixtures.Data;
            double slot0 = 1.6 + 1.9 * Math.Sqrt(0.5 / 24.0);   // CellView.Slot(0)
            double clear = slot0 - mito.Length / 2.0 * mito.MitoScale;
            Assert.True(d.FootprintMax < clear, "footprintMax " + NucleusFixtures.F(d.FootprintMax) + " is less than slot 0 minus the mitochondrion's half length ("
                        + clear.ToString("0.###", CultureInfo.InvariantCulture) + "); widest vertex " + NucleusFixtures.F(widest) + ", lowest " + NucleusFixtures.F(lowest));
        }
    }

    public static class NucleusFitTests
    {
        /// <summary>AC-5: the proxy's projection lands on the painted dome box, spires and roots, and the shader planes agree.</summary>
        [Test]
        public static void NucleusProxyFitsThePainting()
        {
            NucleusModel m = NucleusFixtures.Model;
            NucleusData d = m.Data;
            NucleusProjection p = m.Projection;
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < m.DomeVertexCount; i++)
            {
                PaintPoint q = p.PaintPx(m.Vertices[i]);
                minX = Math.Min(minX, q.X); maxX = Math.Max(maxX, q.X); minY = Math.Min(minY, q.Y); maxY = Math.Max(maxY, q.Y);
            }
            float g = d.GrowPx;
            Assert.True(Math.Abs(minX - (d.DomeLeft - g)) <= 1f && Math.Abs(maxX - (d.DomeRight + g)) <= 1f
                        && Math.Abs(minY - (d.DomeTop - g)) <= 1f && Math.Abs(maxY - (d.DomeBottom + g)) <= 1f,
                        "the dome's projected box " + NucleusFixtures.F(minX) + ".." + NucleusFixtures.F(maxX) + " x " + NucleusFixtures.F(minY) + ".."
                        + NucleusFixtures.F(maxY) + " is the painted dome box widened by growPx");
            float big = Math.Max(p.ScaleX, p.ScaleY);
            Assert.True(Math.Abs(p.ScaleX - p.ScaleY) <= d.ScaleTolerance * big,
                        "the painting's x scale " + NucleusFixtures.F(p.ScaleX) + " and y scale " + NucleusFixtures.F(p.ScaleY) + " px per unit agree within scaleTolerance");

            float tol = d.FitTolerancePx;
            for (int i = 0; i < m.Spires.Count; i++)
            {
                FittedSpire s = m.Spires[i];
                PaintedSpire ps = d.Spires[i];
                float gb = p.PaintPx(s.Base).DistanceTo(ps.Base), gt = p.PaintPx(s.Tip).DistanceTo(ps.Tip);
                Assert.True(gb <= tol, s.Key + ": the base lands " + NucleusFixtures.F(gb) + " px from the painted base");
                Assert.True(gt <= tol, s.Key + ": the tip lands " + NucleusFixtures.F(gt) + " px from the painted tip");
            }
            for (int i = 0; i < m.Roots.Count; i++)
            {
                FittedRoot r = m.Roots[i];
                PaintedRoot pr = d.Roots[i];
                float ge = p.PaintPx(r.DomeEnd).DistanceTo(pr.DomeEnd), gf = p.PaintPx(r.Foot).DistanceTo(pr.Foot);
                Assert.True(ge <= tol, r.Key + ": the dome end lands " + NucleusFixtures.F(ge) + " px from the painted dome point");
                Assert.True(gf <= tol, r.Key + ": the foot lands " + NucleusFixtures.F(gf) + " px from the painted foot");
            }

            // the shader planes give the same painting coordinate as the projection for 20 fixed dome, spire and root vertices
            float[] up, vp;
            p.UvPlanes(out up, out vp);
            var picks = new List<int>();
            for (int n = 0; n < 8; n++) picks.Add(n * (m.DomeVertexCount - 1) / 7);
            for (int n = 0; n < 6; n++) { FittedSpire s = m.Spires[n % m.Spires.Count]; picks.Add(s.FirstVertex + n * 3 % s.VertexCount); }
            for (int n = 0; n < 6; n++)
            {
                FittedRoot r = m.Roots.Count > 0 ? m.Roots[n % m.Roots.Count] : null;
                picks.Add(r != null ? r.FirstVertex + n * 5 % r.VertexCount : m.Vertices.Count - 1 - n);
            }
            Assert.Equal(20, picks.Count, "vertices checked against the planes");
            foreach (int i in picks)
            {
                Vec3 v = m.Vertices[i];
                float u, vv;
                p.PaintUv(v, out u, out vv);
                float su = v.X * up[0] + v.Y * up[1] + v.Z * up[2] + up[3];
                float sv = v.X * vp[0] + v.Y * vp[1] + v.Z * vp[2] + vp[3];
                Assert.True(Math.Abs(su - u) < 1e-4f && Math.Abs(sv - vv) < 1e-4f, "vertex " + i + ": planes give (" + su + ", " + sv + "), projection (" + u + ", " + vv + ")");
            }
        }
    }

    public static class NucleusLedgerTests
    {
        /// <summary>AC-9: prompt T4 is listed, and the painting's copy has one Gemini ledger row and the original's bytes.</summary>
        [Test]
        public static void NucleusPaintingFollowsTheGeminiRule()
        {
            string root = TestRunner.Root;
            string prompts = File.ReadAllText(Path.Combine(root, "mock", "gemini", "prompts.md")).Replace("\r\n", "\n");
            Assert.True(Regex.IsMatch(prompts, "^\\| `nucleus-iso-v1\\.jpg` \\| T4,", RegexOptions.Multiline), "prompts.md has a row for nucleus-iso-v1.jpg with prompt T4");
            Assert.True(Regex.IsMatch(prompts, "^## T4\\. ", RegexOptions.Multiline), "prompts.md has a section headed '## T4.'");
            const string copy = "unity/Assets/Art/Nucleus/Resources/nucleus-iso-v1.jpg";
            int rows = 0;
            foreach (string line in File.ReadAllText(Path.Combine(root, "ASSETS.md")).Replace("\r\n", "\n").Split('\n'))
            {
                string[] cells = line.Trim().Trim('|').Split('|');
                if (cells.Length < 5 || cells[0].Trim() != copy) continue;
                rows++;
                Assert.Equal("copy of mock/gemini/nucleus-iso-v1.jpg (Gemini, prompt T4)", cells[1].Trim(), copy + ": source");
            }
            Assert.Equal(1, rows, "ASSETS.md rows for " + copy);
            byte[] a = File.ReadAllBytes(Path.Combine(root, "mock", "gemini", "nucleus-iso-v1.jpg"));
            byte[] b = File.ReadAllBytes(Path.Combine(root, copy));
            Assert.True(a.Length == b.Length && ((ReadOnlySpan<byte>)a).SequenceEqual(b), copy + " has the same bytes as mock/gemini/nucleus-iso-v1.jpg");
        }
    }
}
