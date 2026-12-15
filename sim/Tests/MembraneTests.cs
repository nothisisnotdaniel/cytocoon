using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Cytocoon.Look;

namespace Cytocoon.Sim.Tests
{
    /// <summary>The painted membrane's look data and proxy (job 058).</summary>
    public static class MembraneFixtures
    {
        public const float CellRadius = 4f;   // CellView.CellRadius
        public static string Path_ { get { return Path.Combine(Program.DataDir(TestRunner.Root), MembraneData.File); } }
        public static string Text { get { return File.ReadAllText(Path_); } }
        public static MembraneData Data { get { return MembraneData.Parse(Text); } }
        public static MembraneModel Model { get { return MembraneModel.Build(Data, CellRadius); } }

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
            if (!found) throw new AssertFailed(key + " is in " + MembraneData.File);
            return string.Join("\n", lines);
        }

        public static int LineOf(string key)
        {
            string[] lines = Text.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++) if (Regex.IsMatch(lines[i], "^\\s*" + Regex.Escape(key) + "\\s*=")) return i + 1;
            return -1;
        }

        public static string F(float v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        /// <summary>The horizontal direction from the cell's centre towards the camera.</summary>
        public static Vec3 TowardsCamera { get { return new Vec3(-IsoCamera.Forward.X, 0f, -IsoCamera.Forward.Z).Normalized; } }
    }

    public static class MembraneDataTests
    {
        /// <summary>AC-2: the real membrane data parses, and every value is inside its range and the painting.</summary>
        [Test]
        public static void RealMembraneDataIsValid()
        {
            MembraneData d = MembraneFixtures.Data;
            foreach (MitoData.Tunable t in MembraneData.Tunables)
                Assert.True(d.Get(t.Name) >= t.Min && d.Get(t.Name) <= t.Max, t.Name + " = " + MembraneFixtures.F(d.Get(t.Name)) + " inside its range");
            foreach (string k in new[] { "outerLeft", "outerRight", "innerLeft", "innerRight" })
                Assert.True(d.Get(k) >= 0f && d.Get(k) <= d.PaintW, k + " inside 0..paintW");
            foreach (string k in new[] { "outerTop", "outerBottom", "innerTop", "innerBottom", "floorBackY" })
                Assert.True(d.Get(k) >= 0f && d.Get(k) <= d.PaintH, k + " inside 0..paintH");
            Assert.True(d.InnerLeft > d.OuterLeft && d.InnerRight < d.OuterRight && d.InnerTop > d.OuterTop && d.InnerBottom < d.OuterBottom,
                        "the inner box lies strictly inside the outer box");
            Assert.True(d.FloorBackY > d.OuterTop && d.FloorBackY < d.InnerBottom, "floorBackY lies between outerTop and innerBottom");
            Assert.Equal(2576f, d.PaintW, "paintW is the painting's width");
            Assert.Equal(1449f, d.PaintH, "paintH is the painting's height");
        }

        static void Refused(string text, string mustName, string what)
        {
            try
            {
                MembraneData.Parse(text);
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
        public static void BadMembraneDataIsRefused()
        {
            Refused(MembraneFixtures.Replace("rimSegments", "rimSegments 6"), "line " + MembraneFixtures.LineOf("rimSegments"), "a malformed line");
            Refused(MembraneFixtures.Text + "\nsheen = 0.4\n", "sheen", "an unknown key");
            Refused(MembraneFixtures.Replace("outerLeft", null), "outerLeft", "a missing outerLeft");
            Refused(MembraneFixtures.Replace("wallHeight", "wallHeight = 2.0"), "wallHeight", "wallHeight = 2.0");
            Refused(MembraneFixtures.Replace("wallSegments", "wallSegments = 12.5"), "wallSegments", "wallSegments = 12.5");
            Refused(MembraneFixtures.Replace("wallSegments", "wallSegments = 100.5"), "wallSegments", "a fractional wallSegments inside its range");
            Refused(MembraneFixtures.Replace("innerLeft", "innerLeft = 200"), "innerLeft", "an innerLeft left of outerLeft");
            Refused(MembraneFixtures.Replace("innerBottom", "innerBottom = 1400"), "innerBottom", "an innerBottom below outerBottom");
            Refused(MembraneFixtures.Replace("outerRight", "outerRight = 3000"), "outerRight", "a fit pixel outside the painting");
            Refused(MembraneFixtures.Replace("floorBackY", "floorBackY = 1200"), "floorBackY", "floorBackY below innerBottom");
            Refused(MembraneFixtures.Replace("bleedPx", "bleedPx = wide"), "bleedPx", "a value that is not a number");
            Refused(MembraneFixtures.Text + "\nrimSegments = 4\n", "rimSegments", "a key set twice");
            Refused(MembraneFixtures.Replace("wallThickness", "wallThickness = 0.9").Replace("wallHeight = 0.85", "wallHeight = 0.4"),
                    "wallHeight", "a rounded top that reaches below the floor");
            Assert.Throws<FormatException>(() => MembraneData.Parse(null), "a missing file");
            Assert.Throws<FormatException>(() => MembraneData.Parse(""), "an empty file");
        }

        /// <summary>AC-7: the membrane's keyTolerance and bleedPx reach the look unchanged.</summary>
        [Test]
        public static void KeyAndBleedPassThrough()
        {
            MembraneData d = MembraneFixtures.Data;
            Assert.Equal(0.08f, d.KeyTolerance, "the real keyTolerance");
            Assert.Equal(6f, d.BleedPx, "the real bleedPx");
            MembraneData e = MembraneData.Parse(MembraneFixtures.Replace("keyTolerance", "keyTolerance = 0.137").Replace("bleedPx = 6", "bleedPx = 11.5"));
            Assert.Equal(0.137f, e.KeyTolerance, "a changed keyTolerance is passed through");
            Assert.Equal(11.5f, e.BleedPx, "a changed bleedPx is passed through");
            Assert.Equal(MitoData.Background, MembraneData.Background, "the same background key as the mitochondrion (#2A1A1D)");
        }

        /// <summary>AC-9: no file under Core names the membrane's look types.</summary>
        [Test]
        public static void CoreNeverNamesTheMembraneLook()
        {
            string core = Path.Combine(TestRunner.Root, "unity", "Assets", "Cytocoon", "Core");
            var files = new List<string>(Directory.GetFiles(core, "*.cs", SearchOption.AllDirectories));
            files.Sort(string.CompareOrdinal);
            foreach (string f in files)
            {
                string s = File.ReadAllText(f);
                foreach (string type in new[] { "MembraneData", "MembraneModel", "MembraneProjection", "Cytocoon.Look" })
                    Assert.True(!s.Contains(type), Path.GetFileName(f) + " does not name " + type);
            }
        }

        /// <summary>The loader sets shader properties only through the MitoShader contract.</summary>
        [Test]
        public static void MembraneUsesTheShaderContract()
        {
            string cs = File.ReadAllText(Path.Combine(TestRunner.Root, "unity", "Assets", "Cytocoon", "Game", "PaintedMembrane.cs"));
            foreach (Match m in Regex.Matches(cs, "\"(_[A-Za-z]+)\""))
                Assert.True(false, "PaintedMembrane.cs names " + m.Groups[1].Value + " only through MitoShader");
            Assert.True(cs.Contains("MitoShader.Name") && cs.Contains("MitoShader.All"), "PaintedMembrane loads Cytocoon/MitoPainted and checks every property");
            Assert.True(cs.Contains("the painted membrane is off, drawing beads instead: "), "the fallback warning of rule 2");
        }
    }

    public static class MembraneModelTests
    {
        /// <summary>AC-4: the proxy is the ring wall and floor disc of rule 3, facing outward.</summary>
        [Test]
        public static void ProxyIsRingWallAndFloor()
        {
            MembraneModel m = MembraneFixtures.Model;
            MembraneData d = m.Data;
            float half = d.WallThickness / 2f, eps = 1e-4f;
            float highest = float.MinValue;
            for (int i = 0; i < m.WallVertexCount; i++)
            {
                Vec3 v = m.Vertices[i];
                float r = MathF.Sqrt(v.X * v.X + v.Z * v.Z);
                Assert.True(r >= 4f - half - eps && r <= 4f + half + eps, "wall vertex " + i + " at radius " + MembraneFixtures.F(r));
                Assert.True(v.Y >= -eps && v.Y <= d.WallHeight + eps, "wall vertex " + i + " at height " + MembraneFixtures.F(v.Y));
                highest = Math.Max(highest, v.Y);
            }
            Assert.True(Math.Abs(highest - d.WallHeight) <= eps, "the highest wall vertex is at wallHeight (" + MembraneFixtures.F(highest) + ")");
            for (int i = m.WallVertexCount; i < m.Vertices.Count; i++)
            {
                Vec3 v = m.Vertices[i];
                float r = MathF.Sqrt(v.X * v.X + v.Z * v.Z);
                Assert.True(Math.Abs(v.Y) <= eps && r <= 4f - half + eps, "floor vertex " + i + " at height " + MembraneFixtures.F(v.Y) + ", radius " + MembraneFixtures.F(r));
            }
            Assert.Equal(d.WallSegments * m.ProfileCount, m.WallVertexCount, "wallSegments ring steps of one profile each (no seam vertex)");
            Assert.Equal(1 + d.WallSegments, m.Vertices.Count - m.WallVertexCount, "the floor: a centre and wallSegments rim points");
            Assert.Equal(d.WallSegments * (m.ProfileCount - 1) * 2 * 3 + d.WallSegments * 3, m.Triangles.Count, "wallSegments segments of wall and floor");
            // the seam is welded: the last segment ends on the first ring step's vertices
            var usedByLast = new HashSet<int>();
            int lastWall = (d.WallSegments - 1) * (m.ProfileCount - 1) * 6;
            for (int t = lastWall; t < lastWall + (m.ProfileCount - 1) * 6; t++) usedByLast.Add(m.Triangles[t]);
            Assert.True(usedByLast.Contains(m.WallIndex(0, 0)) && usedByLast.Contains(m.WallIndex(0, m.ProfileCount - 1)), "the ring closes onto its first step");

            int checkedTris = 0, wrong = 0, away = 0;
            for (int t = 0; t < m.Triangles.Count; t += 3)
            {
                int a = m.Triangles[t], b = m.Triangles[t + 1], c = m.Triangles[t + 2];
                Vec3 f = Vec3.Cross(m.Vertices[b] - m.Vertices[a], m.Vertices[c] - m.Vertices[a]);
                if (f.Length < 1e-9f) continue;
                checkedTris++;
                if (Vec3.Dot(f, m.Normals[a] + m.Normals[b] + m.Normals[c]) <= 0f) wrong++;
                Vec3 centroid = (m.Vertices[a] + m.Vertices[b] + m.Vertices[c]) / 3f;
                if (a < m.WallVertexCount)
                {
                    // away from the wall's centre line: the circle of radius 4 at the height of the rounded top's centre (clamped)
                    Vec3 dir = new Vec3(centroid.X, 0f, centroid.Z).Normalized;
                    Vec3 axis = dir * 4f + Vec3.UnitY * Math.Min(Math.Max(centroid.Y, 0f), m.FaceTop);
                    if (Vec3.Dot(f, centroid - axis) <= 0f) away++;
                }
                else if (f.Y <= 0f) away++;
            }
            Assert.True(checkedTris == m.Triangles.Count / 3 && wrong == 0, wrong + " of " + checkedTris + " triangles face against their normals");
            Assert.Equal(0, away, "triangles facing towards the wall's centre line or down");
            for (int i = 0; i < m.WallVertexCount; i++)
            {
                Vec3 v = m.Vertices[i];
                Vec3 dir = new Vec3(v.X, 0f, v.Z).Normalized;
                Vec3 axis = dir * 4f + Vec3.UnitY * Math.Min(Math.Max(v.Y, 0f), m.FaceTop);
                Assert.True(Vec3.Dot(v - axis, m.Normals[i]) > 0f, "wall normal " + i + " points away from the centre line");
            }
            Assert.True(m.Vertices.Count < 65535, "fits 16-bit indices");
        }

        /// <summary>The proxy is the same every time it is built.</summary>
        [Test]
        public static void ProxyIsDeterministic()
        {
            MembraneModel a = MembraneFixtures.Model, b = MembraneFixtures.Model;
            Assert.Equal(a.Vertices.Count, b.Vertices.Count, "vertex count");
            for (int i = 0; i < a.Vertices.Count; i++)
                Assert.True(a.Vertices[i].X == b.Vertices[i].X && a.Vertices[i].Y == b.Vertices[i].Y && a.Vertices[i].Z == b.Vertices[i].Z, "vertex " + i);
            for (int i = 0; i < a.Triangles.Count; i++) Assert.Equal(a.Triangles[i], b.Triangles[i], "index " + i);
        }
    }

    public static class MembraneFitTests
    {
        /// <summary>AC-5: the proxy's projection lands on the painted wall, inner rim and back floor line.</summary>
        [Test]
        public static void ProxyFitsThePainting()
        {
            MembraneModel m = MembraneFixtures.Model;
            MembraneData d = m.Data;
            MembraneProjection p = m.Projection;
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < m.WallVertexCount; i++)
            {
                PaintPoint q = p.PaintPx(m.Vertices[i]);
                minX = Math.Min(minX, q.X); maxX = Math.Max(maxX, q.X); minY = Math.Min(minY, q.Y); maxY = Math.Max(maxY, q.Y);
            }
            float g = d.WallGrowPx;
            Assert.True(Math.Abs(minX - (d.OuterLeft - g)) <= 1f && Math.Abs(maxX - (d.OuterRight + g)) <= 1f
                        && Math.Abs(minY - (d.OuterTop - g)) <= 1f && Math.Abs(maxY - (d.OuterBottom + g)) <= 1f,
                        "the wall's projected box " + MembraneFixtures.F(minX) + ".." + MembraneFixtures.F(maxX) + " x " + MembraneFixtures.F(minY) + ".."
                        + MembraneFixtures.F(maxY) + " is the painted outer box widened by wallGrowPx");

            // the inner top edge: the top of the inner face (profile point 1) all around the ring
            float iL = float.MaxValue, iR = float.MinValue, iT = float.MaxValue, iB = float.MinValue;
            for (int k = 0; k < d.WallSegments; k++)
            {
                PaintPoint q = p.PaintPx(m.Vertices[m.WallIndex(k, 1)]);
                iL = Math.Min(iL, q.X); iR = Math.Max(iR, q.X); iT = Math.Min(iT, q.Y); iB = Math.Max(iB, q.Y);
            }
            float tol = d.FitTolerancePx;
            Assert.True(Math.Abs(iL - d.InnerLeft) <= tol, "innerLeft: proxy " + MembraneFixtures.F(iL) + ", painted " + MembraneFixtures.F(d.InnerLeft));
            Assert.True(Math.Abs(iR - d.InnerRight) <= tol, "innerRight: proxy " + MembraneFixtures.F(iR) + ", painted " + MembraneFixtures.F(d.InnerRight));
            Assert.True(Math.Abs(iT - d.InnerTop) <= tol, "innerTop: proxy " + MembraneFixtures.F(iT) + ", painted " + MembraneFixtures.F(d.InnerTop));
            Assert.True(Math.Abs(iB - d.InnerBottom) <= tol, "innerBottom: proxy " + MembraneFixtures.F(iB) + ", painted " + MembraneFixtures.F(d.InnerBottom));

            // the back floor line: the foot of the back wall's inner face, away from the camera
            Vec3 back = MembraneFixtures.TowardsCamera * -m.InnerRadius;
            PaintPoint f = p.PaintPx(back);
            Assert.True(Math.Abs(f.Y - d.FloorBackY) <= tol, "floorBackY: proxy " + MembraneFixtures.F(f.Y) + ", painted " + MembraneFixtures.F(d.FloorBackY));
            Assert.True(Math.Abs(f.X - d.PaintW / 2f) <= tol, "the back floor point lies on the painting's vertical centre line (x " + MembraneFixtures.F(f.X) + ")");

            // the shader planes give the same painting coordinate as the projection for 20 fixed wall and floor vertices
            float[] up, vp;
            p.UvPlanes(out up, out vp);
            int checkedVertices = 0;
            for (int n = 0; n < 20; n++)
            {
                int i = n < 14 ? n * (m.WallVertexCount / 14) + n % m.ProfileCount : m.WallVertexCount + (n - 14) * ((m.Vertices.Count - m.WallVertexCount) / 6);
                Vec3 v = m.Vertices[i];
                float u, vv;
                p.PaintUv(v, out u, out vv);
                float su = v.X * up[0] + v.Y * up[1] + v.Z * up[2] + up[3];
                float sv = v.X * vp[0] + v.Y * vp[1] + v.Z * vp[2] + vp[3];
                Assert.True(Math.Abs(su - u) < 1e-4f && Math.Abs(sv - vv) < 1e-4f, "vertex " + i + ": planes give (" + su + ", " + sv + "), projection (" + u + ", " + vv + ")");
                checkedVertices++;
            }
            Assert.Equal(20, checkedVertices, "vertices checked against the planes");
        }

        /// <summary>AC-6: a virus on CellView's virus ring towards the camera shows above the front wall's inner top edge.</summary>
        [Test]
        public static void FrontWallHidesNoVirus()
        {
            MembraneModel m = MembraneFixtures.Model;
            Vec3 c = MembraneFixtures.TowardsCamera;
            Vec3 virus = c * 3.1f + Vec3.UnitY * 0.5f;
            Vec3 edge = c * m.InnerRadius + Vec3.UnitY * m.Data.WallHeight;
            float vy = Vec3.Dot(virus, IsoCamera.Up), ey = Vec3.Dot(edge, IsoCamera.Up);
            Assert.True(vy > ey, "the virus centre (" + MembraneFixtures.F(vy) + ") lies above the front wall's inner top edge (" + MembraneFixtures.F(ey) + ") on screen");
        }
    }

    public static class MembraneLedgerTests
    {
        /// <summary>AC-8: prompt T3 is listed, and the painting's copy has one Gemini ledger row and the original's bytes.</summary>
        [Test]
        public static void MembranePaintingFollowsTheGeminiRule()
        {
            string root = TestRunner.Root;
            string prompts = File.ReadAllText(Path.Combine(root, "mock", "gemini", "prompts.md")).Replace("\r\n", "\n");
            Assert.True(Regex.IsMatch(prompts, "^\\| `membrane-iso-v1\\.jpg` \\| T3,", RegexOptions.Multiline), "prompts.md has a row for membrane-iso-v1.jpg with prompt T3");
            Assert.True(Regex.IsMatch(prompts, "^## T3\\. ", RegexOptions.Multiline), "prompts.md has a section headed '## T3.'");
            const string copy = "unity/Assets/Art/Membrane/Resources/membrane-iso-v1.jpg";
            int rows = 0;
            foreach (string line in File.ReadAllText(Path.Combine(root, "ASSETS.md")).Replace("\r\n", "\n").Split('\n'))
            {
                string[] cells = line.Trim().Trim('|').Split('|');
                if (cells.Length < 5 || cells[0].Trim() != copy) continue;
                rows++;
                Assert.Equal("copy of mock/gemini/membrane-iso-v1.jpg (Gemini, prompt T3)", cells[1].Trim(), copy + ": source");
            }
            Assert.Equal(1, rows, "ASSETS.md rows for " + copy);
            byte[] a = File.ReadAllBytes(Path.Combine(root, "mock", "gemini", "membrane-iso-v1.jpg"));
            byte[] b = File.ReadAllBytes(Path.Combine(root, copy));
            Assert.True(a.Length == b.Length && ((ReadOnlySpan<byte>)a).SequenceEqual(b), copy + " has the same bytes as mock/gemini/membrane-iso-v1.jpg");
        }
    }
}
