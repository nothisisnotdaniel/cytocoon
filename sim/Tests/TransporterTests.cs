using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Cytocoon.Look;

namespace Cytocoon.Sim.Tests
{
    /// <summary>The painted transporter's look data, proxy and placement (job 060).</summary>
    public static class TransporterFixtures
    {
        public static string Path_ { get { return Path.Combine(Program.DataDir(TestRunner.Root), TransporterData.File); } }
        public static string Text { get { return File.ReadAllText(Path_); } }
        public static TransporterData Data { get { return TransporterData.Parse(Text); } }
        public static TransporterModel Model { get { return TransporterModel.Build(Data); } }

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
            if (!found) throw new AssertFailed(key + " is in " + TransporterData.File);
            return string.Join("\n", lines);
        }

        public static int LineOf(string key)
        {
            string[] lines = Text.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++) if (Regex.IsMatch(lines[i], "^\\s*" + Regex.Escape(key) + "\\s*=")) return i + 1;
            return -1;
        }

        public static string F(float v) { return v.ToString("0.####", CultureInfo.InvariantCulture); }

        public static float Horizontal(Vec3 v) { return MathF.Sqrt(v.X * v.X + v.Z * v.Z); }

        public static string Game(string file) { return File.ReadAllText(Path.Combine(TestRunner.Root, "unity", "Assets", "Cytocoon", "Game", file)); }

        /// <summary>The body of CellView's transporter case (from "case Kind.Transporter:" to its break).</summary>
        public static string TransporterCase(string view)
        {
            int a = view.IndexOf("case Kind.Transporter:", StringComparison.Ordinal);
            if (a < 0) throw new AssertFailed("CellView.Draw has a transporter case");
            int b = view.IndexOf("break;", a, StringComparison.Ordinal);
            return view.Substring(a, b - a);
        }
    }

    public static class TransporterDataTests
    {
        /// <summary>AC-2: the real transporter data parses; every value is inside its range and the painting; the parts are in order and not too tall.</summary>
        [Test]
        public static void RealTransporterDataIsValid()
        {
            TransporterData d = TransporterFixtures.Data;
            foreach (MitoData.Tunable t in TransporterData.Tunables)
                Assert.True(d.Get(t.Name) >= t.Min && d.Get(t.Name) <= t.Max, t.Name + " = " + TransporterFixtures.F(d.Get(t.Name)) + " inside its range");
            Assert.Equal(2304f, d.PaintW, "paintW is the painting's width");
            Assert.Equal(1728f, d.PaintH, "paintH is the painting's height");
            foreach (PaintBox b in new[] { d.Collar, d.Stalk, d.Head })
            {
                Assert.True(b.Left < b.Right && b.Top < b.Bottom, b + " is not empty");
                Assert.True(b.Left >= 0f && b.Right <= d.PaintW && b.Top >= 0f && b.Bottom <= d.PaintH, b + " lies inside the painting");
            }
            Assert.True(d.Head.Top < d.Stalk.Top, "the head's top lies above the stalk's top");
            Assert.True(d.Stalk.Top < d.Collar.Top, "the stalk's top lies above the collar's top");
            Assert.True(d.Stalk.Width < d.Collar.Width && d.Stalk.Width < d.Head.Width, "the stalk box is narrower than the collar and the head boxes");
            Assert.True(d.StalkRadius < d.CollarRadius && d.StalkRadius < d.HeadRadius, "stalkRadius is smaller than collarRadius and headRadius");
            float h = d.CollarHeight - d.CollarSink + d.StalkHeight + d.HeadHeight;
            Assert.True(h <= d.HeightMax, "the machine is " + TransporterFixtures.F(h) + " high, at most heightMax " + TransporterFixtures.F(d.HeightMax));
            Assert.True(d.HeightMax <= 1f, "heightMax is at most today's cylinder (1.0)");
        }

        static void Refused(string text, string mustName, string what)
        {
            try
            {
                TransporterData.Parse(text);
            }
            catch (FormatException e)
            {
                Assert.True(e.Message.Contains(mustName), what + ": the message '" + e.Message + "' names '" + mustName + "'");
                return;
            }
            throw new AssertFailed(what + ": no FormatException");
        }

        static string Line(string key) { return "line " + TransporterFixtures.LineOf(key); }

        /// <summary>AC-3: bad data throws a FormatException whose message names the line or the key.</summary>
        [Test]
        public static void BadTransporterDataIsRefused()
        {
            Refused(TransporterFixtures.Replace("sides", "sides 24"), Line("sides"), "a malformed line");
            Refused(TransporterFixtures.Text + "\nlobeCount = 6\n", "lobeCount", "an unknown key");
            Refused(TransporterFixtures.Text + "\ngrowPx = 3\n", "growPx", "a key set twice");
            Refused(TransporterFixtures.Replace("head", null), "head", "a missing head box");
            Refused(TransporterFixtures.Replace("collarRadius", "collarRadius = 0.6"), "collarRadius", "collarRadius = 0.6");
            Refused(TransporterFixtures.Replace("sides", "sides = 24.5"), "sides", "sides = 24.5");
            Refused(TransporterFixtures.Replace("stalk", "stalk = 1377 883 906 1374"), Line("stalk"), "a stalk box with left >= right");
            Refused(TransporterFixtures.Replace("head", "head = 620 900 1681 1000"), Line("head"), "a head box whose top lies below the stalk's top");
            Refused(TransporterFixtures.Replace("collar", "collar = 682 1051 2400 1584"), Line("collar"), "a collar box corner outside the painting");
            Refused(TransporterFixtures.Replace("stalkRadius", "stalkRadius = 0.2").Replace("headRadius = 0.347", "headRadius = 0.18"), "stalkRadius", "stalkRadius not smaller than headRadius");
            Refused(TransporterFixtures.Replace("stalkHeight", "stalkHeight = 0.6"), "heightMax", "part heights whose sum exceeds heightMax");
            // the other refusals of rule 1
            Refused(TransporterFixtures.Replace("shadeAmount", null), "shadeAmount", "a missing tunable");
            Refused(TransporterFixtures.Replace("paintW", null), "paintW", "a missing paintW");
            Refused(TransporterFixtures.Replace("collar", "collar = 682 1584 1620 1051"), Line("collar"), "a collar box with top >= bottom");
            Refused(TransporterFixtures.Replace("stalk", "stalk = 906 1100 1377 1374"), Line("stalk"), "a stalk whose top lies below the collar's top");
            Refused(TransporterFixtures.Replace("stalk", "stalk = 600 883 1677 1374"), Line("stalk"), "a stalk box wider than the collar box");
            Refused(TransporterFixtures.Replace("head", "head = 620 157 1681"), Line("head"), "a box with three numbers");
            Refused(TransporterFixtures.Replace("bleedPx", "bleedPx = wide"), "bleedPx", "a value that is not a number");
            Assert.Throws<FormatException>(() => TransporterData.Parse(null), "a missing file");
            Assert.Throws<FormatException>(() => TransporterData.Parse(""), "an empty file");
        }

        /// <summary>AC-8: the transporter's keyTolerance and bleedPx reach the look unchanged.</summary>
        [Test]
        public static void TransporterKeyAndBleedPassThrough()
        {
            TransporterData d = TransporterFixtures.Data;
            Assert.Equal(0.08f, d.KeyTolerance, "the real keyTolerance");
            Assert.Equal(6f, d.BleedPx, "the real bleedPx");
            TransporterData e = TransporterData.Parse(TransporterFixtures.Replace("keyTolerance", "keyTolerance = 0.137").Replace("bleedPx = 6", "bleedPx = 11.5"));
            Assert.Equal(0.137f, e.KeyTolerance, "a changed keyTolerance is passed through");
            Assert.Equal(11.5f, e.BleedPx, "a changed bleedPx is passed through");
            Assert.Equal(MitoData.Background, TransporterData.Background, "the same background key as the mitochondrion (#2A1A1D)");
        }

        /// <summary>AC-11: no file under Core names the transporter's look types.</summary>
        [Test]
        public static void CoreNeverNamesTheTransporterLook()
        {
            string core = Path.Combine(TestRunner.Root, "unity", "Assets", "Cytocoon", "Core");
            var files = new List<string>(Directory.GetFiles(core, "*.cs", SearchOption.AllDirectories));
            files.Sort(string.CompareOrdinal);
            foreach (string f in files)
            {
                string s = File.ReadAllText(f);
                foreach (string type in new[] { "TransporterData", "TransporterModel", "TransporterProjection", "TransporterLook" })
                    Assert.True(!s.Contains(type), Path.GetFileName(f) + " does not name " + type);
            }
        }

        /// <summary>Rules 2, 6 and 8: the loader uses the MitoShader contract, warns once with the fallback text, and makes no new shader.</summary>
        [Test]
        public static void TransporterUsesTheShaderContract()
        {
            string cs = TransporterFixtures.Game("PaintedTransporter.cs");
            foreach (Match m in Regex.Matches(cs, "\"(_[A-Za-z]+)\""))
                Assert.True(false, "PaintedTransporter.cs names " + m.Groups[1].Value + " only through MitoShader");
            Assert.True(cs.Contains("MitoShader.Name") && cs.Contains("MitoShader.All"), "PaintedTransporter loads Cytocoon/MitoPainted and checks every property");
            Assert.True(cs.Contains("Cytocoon: the painted transporter is off, drawing the cylinder instead: "), "the fallback warning of rule 2");
            Assert.True(cs.Contains("PaintedMito.Bleed("), "the painting gets the bleed of job 049");
            Assert.True(cs.Contains("\"transporter-iso-v1\""), "the painting is Resources/transporter-iso-v1");
            Assert.True(cs.Contains("Quaternion.identity") && cs.Contains("Vector3.one"), "a transporter has no rotation and scale 1");
        }

        /// <summary>AC-9: CellView.Draw never builds the mesh or loads the look; the constructor loads it once.</summary>
        [Test]
        public static void TransporterIsBuiltOnceNeverInDraw()
        {
            string view = TransporterFixtures.Game("CellView.cs");
            int ctor = view.IndexOf("public CellView(", StringComparison.Ordinal);
            int draw = view.IndexOf("public void Draw(", StringComparison.Ordinal);
            Assert.True(ctor > 0 && draw > ctor, "CellView has a constructor and a Draw");
            int end = view.IndexOf("\n        }\n", ctor, StringComparison.Ordinal);
            Assert.True(end > ctor, "the constructor's end");
            string body = view.Substring(ctor, end - ctor);
            Assert.True(body.Contains("PaintedTransporter.Load()"), "the CellView constructor calls PaintedTransporter.Load");
            string drawBody = view.Substring(draw);
            Assert.True(!drawBody.Contains("TransporterModel.Build"), "CellView.Draw never names TransporterModel.Build");
            Assert.True(!drawBody.Contains("PaintedTransporter.Load"), "CellView.Draw never names PaintedTransporter.Load");
            string loader = TransporterFixtures.Game("PaintedTransporter.cs");
            int create = loader.IndexOf("public static GameObject Create(", StringComparison.Ordinal);
            Assert.True(create > 0, "PaintedTransporter.Create exists");
            string createBody = loader.Substring(create);
            Assert.True(!createBody.Contains("TransporterModel.Build") && !createBody.Contains("Bleed(") && !createBody.Contains("new Material("),
                        "PaintedTransporter.Create builds no mesh, painting or material");
        }
    }

    public static class TransporterModelTests
    {
        /// <summary>The radius (or radii) of the profile of rule 3 at height y: true when r is one of them within tol.</summary>
        static bool OnProfile(TransporterData d, float y, float r, float tol)
        {
            float bottom = -d.CollarSink, collarTop = d.CollarHeight - d.CollarSink;
            float headBottom = collarTop + d.StalkHeight, b = d.HeadHeight / 2f, c = headBottom + b;
            float t = (y - c) / b;
            float ellipse = d.HeadRadius * MathF.Sqrt(Math.Max(0f, 1f - t * t));
            float yJunction = c - b * MathF.Sqrt(1f - (d.StalkRadius / d.HeadRadius) * (d.StalkRadius / d.HeadRadius));
            var radii = new List<float>();
            if (Math.Abs(y - bottom) <= 1e-4f) { radii.Add(0f); radii.Add(d.CollarRadius); }                    // the bottom disc
            if (y >= bottom - 1e-4f && y <= collarTop + 1e-4f) radii.Add(d.CollarRadius);                         // the collar's side
            if (Math.Abs(y - collarTop) <= 1e-4f) radii.Add(d.StalkRadius);                                         // the collar's top ring
            if (y >= collarTop - 1e-4f && y <= yJunction + 1e-4f) radii.Add(d.StalkRadius);                       // the stalk
            if (y >= yJunction - 1e-4f && y <= c + b + 1e-4f) radii.Add(ellipse);                                  // the head
            foreach (float e in radii) if (Math.Abs(r - e) <= tol) return true;
            return false;
        }

        /// <summary>AC-4: the proxy is the closed lathe of rule 3 (collar, stalk, head), facing outward.</summary>
        [Test]
        public static void ProxyIsCollarStalkAndHead()
        {
            TransporterModel m = TransporterFixtures.Model;
            TransporterData d = m.Data;
            float lowest = float.MaxValue, highest = float.MinValue;
            for (int i = 0; i < m.Vertices.Count; i++)
            {
                Vec3 v = m.Vertices[i];
                float r = TransporterFixtures.Horizontal(v);
                Assert.True(OnProfile(d, v.Y, r, 1e-3f), "vertex " + i + " at height " + TransporterFixtures.F(v.Y) + " and radius " + TransporterFixtures.F(r) + " lies on the profile");
                lowest = Math.Min(lowest, v.Y);
                highest = Math.Max(highest, v.Y);
            }
            float top = d.CollarHeight - d.CollarSink + d.StalkHeight + d.HeadHeight;
            Assert.True(Math.Abs(lowest + d.CollarSink) <= 1e-4f, "the lowest vertex is at -collarSink (" + TransporterFixtures.F(lowest) + ")");
            Assert.True(Math.Abs(highest - top) <= 1e-4f, "the apex is at " + TransporterFixtures.F(top) + " (" + TransporterFixtures.F(highest) + ")");
            Assert.True(highest <= d.HeightMax + 1e-4f, "the apex is at most heightMax above the base");
            Vec3 apex = m.Vertices[m.Apex];
            Assert.True(Math.Abs(apex.X) <= 1e-6f && Math.Abs(apex.Z) <= 1e-6f && Math.Abs(apex.Y - top) <= 1e-4f, "the one apex vertex is on the axis at the top");
            Assert.Equal((3 + d.HeadRings) * d.Sides + 2, m.Vertices.Count, "collar 2 rings, stalk 1 ring, headRings head rings of sides sides, a bottom centre and an apex");

            // closed: every edge is shared by exactly two triangles (one each way)
            var edges = new Dictionary<long, int>();
            for (int t = 0; t < m.Triangles.Count; t += 3)
                for (int k = 0; k < 3; k++)
                {
                    int a = m.Triangles[t + k], b = m.Triangles[t + (k + 1) % 3];
                    long key = (long)Math.Min(a, b) * 1000000L + Math.Max(a, b);
                    int n;
                    edges.TryGetValue(key, out n);
                    edges[key] = n + 1;
                }
            foreach (KeyValuePair<long, int> e in edges)
                Assert.Equal(2, e.Value, "edge " + e.Key / 1000000L + "-" + e.Key % 1000000L + " is shared by two triangles");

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
            Assert.True(checkedTris == m.Triangles.Count / 3 && wrong == 0, wrong + " of " + checkedTris + " triangles face against their normals");
            // and away from the axis (side faces) or down / up (the bottom disc and the top)
            for (int t = 0; t < m.Triangles.Count; t += 3)
            {
                int a = m.Triangles[t], b = m.Triangles[t + 1], c = m.Triangles[t + 2];
                Vec3 f = Vec3.Cross(m.Vertices[b] - m.Vertices[a], m.Vertices[c] - m.Vertices[a]);
                Vec3 centroid = (m.Vertices[a] + m.Vertices[b] + m.Vertices[c]) / 3f;
                Vec3 outward = new Vec3(centroid.X, 0f, centroid.Z);
                if (a == m.BottomCentre || b == m.BottomCentre || c == m.BottomCentre) outward = new Vec3(0f, -1f, 0f);
                Assert.True(Vec3.Dot(f, outward) > 0f || Math.Abs(Vec3.Dot(f.Normalized, Vec3.UnitY)) > 0.999f && f.Y > 0f == centroid.Y > 0f,
                            "triangle " + t / 3 + " faces outward");
            }
            Assert.Equal(m.Vertices.Count, m.Normals.Count, "one normal per vertex");
            Assert.True(m.Vertices.Count < 65535, "fits 16-bit indices");
        }

        /// <summary>AC-7: the proxy is the same every time it is built from the same text.</summary>
        [Test]
        public static void TransporterProxyIsDeterministic()
        {
            string text = TransporterFixtures.Text;
            TransporterModel a = TransporterModel.Build(TransporterData.Parse(text)), b = TransporterModel.Build(TransporterData.Parse(text));
            Assert.Equal(a.Vertices.Count, b.Vertices.Count, "vertex count");
            for (int i = 0; i < a.Vertices.Count; i++)
            {
                Assert.True(a.Vertices[i].X == b.Vertices[i].X && a.Vertices[i].Y == b.Vertices[i].Y && a.Vertices[i].Z == b.Vertices[i].Z, "vertex " + i);
                Assert.True(a.Normals[i].X == b.Normals[i].X && a.Normals[i].Y == b.Normals[i].Y && a.Normals[i].Z == b.Normals[i].Z, "normal " + i);
            }
            Assert.Equal(a.Triangles.Count, b.Triangles.Count, "index count");
            for (int i = 0; i < a.Triangles.Count; i++) Assert.Equal(a.Triangles[i], b.Triangles[i], "index " + i);
        }
    }

    public static class TransporterFitTests
    {
        static string Box(PaintBox b) { return b.ToString(); }

        static void Near(PaintBox got, PaintBox want, float tol, string what)
        {
            float gap = Math.Max(Math.Max(Math.Abs(got.Left - want.Left), Math.Abs(got.Right - want.Right)),
                                 Math.Max(Math.Abs(got.Top - want.Top), Math.Abs(got.Bottom - want.Bottom)));
            Assert.True(gap <= tol, what + ": the projected box " + Box(got) + " lies " + TransporterFixtures.F(gap) + " px from " + Box(want) + " (at most " + TransporterFixtures.F(tol) + ")");
        }

        /// <summary>AC-5: the proxy's projection lands on the painted collar, stalk and head boxes, and the shader planes agree.</summary>
        [Test]
        public static void TransporterProxyFitsThePainting()
        {
            TransporterModel m = TransporterFixtures.Model;
            TransporterData d = m.Data;
            TransporterProjection p = m.Projection;
            var all = new List<int>();
            for (int i = 0; i < m.Vertices.Count; i++) all.Add(i);
            PaintBox union = d.Collar.Union(d.Stalk).Union(d.Head);
            float g = d.GrowPx;
            Near(m.PaintBoxOf(all), new PaintBox(union.Left - g, union.Top - g, union.Right + g, union.Bottom + g), 1f, "the whole proxy");
            float big = Math.Max(p.ScaleX, p.ScaleY);
            Assert.True(Math.Abs(p.ScaleX - p.ScaleY) <= d.ScaleTolerance * big,
                        "the painting's x scale " + TransporterFixtures.F(p.ScaleX) + " and y scale " + TransporterFixtures.F(p.ScaleY) + " px per unit agree within scaleTolerance");
            Near(m.CollarPaintBox, d.Collar, d.FitTolerancePx, "the collar");
            Near(m.StalkPaintBox, d.Stalk, d.FitTolerancePx, "the stalk between the collar and the head");
            Near(m.HeadPaintBox, d.Head, d.FitTolerancePx, "the head");

            // the shader planes give the same painting coordinate as the projection for 20 fixed collar, stalk and head vertices
            float[] up, vp;
            p.UvPlanes(out up, out vp);
            var picks = new List<int>();
            List<int> collar = m.CollarVertices(), stalk = m.StalkVertices(), head = m.HeadVertices();
            for (int n = 0; n < 7; n++) picks.Add(collar[n * (collar.Count - 1) / 6]);
            for (int n = 0; n < 6; n++) picks.Add(stalk[n * (stalk.Count - 1) / 5]);
            for (int n = 0; n < 7; n++) picks.Add(head[n * (head.Count - 1) / 6]);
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

    public static class TransporterPlaceTests
    {
        /// <summary>AC-6: the transporters stand at today's angle and radius, at the given base height.</summary>
        [Test]
        public static void TransportersStandWhereTheyStandToday()
        {
            foreach (float baseY in new[] { 0.85f, 0.7f })
                for (int ring = 0; ring <= 9; ring++)
                {
                    Vec3 p = TransporterLook.Place(ring, 4f, baseY);
                    double a = ring * 0.9 + 0.3;
                    Assert.True(Math.Abs(p.X - Math.Cos(a) * 4.0) <= 1e-4 && Math.Abs(p.Z - Math.Sin(a) * 4.0) <= 1e-4,
                                "ring " + ring + " at angle " + a.ToString("0.###", CultureInfo.InvariantCulture) + " on radius 4");
                    Assert.True(Math.Abs(TransporterFixtures.Horizontal(p) - 4f) <= 1e-4f, "ring " + ring + " on radius 4");
                    Assert.Equal(baseY, p.Y, "ring " + ring + " at baseY");
                }
        }

        /// <summary>AC-6: CellView places both the painted transporter and the cylinder fallback with TransporterLook.Place, on wallHeight or 0.7.</summary>
        [Test]
        public static void CellViewPlacesBothLooksThroughPlace()
        {
            string view = TransporterFixtures.Game("CellView.cs");
            string c = TransporterFixtures.TransporterCase(view);
            Match place = Regex.Match(c, "Vec3 (\\w+) = TransporterLook\\.Place\\(ring\\+\\+, CellRadius, TransporterBaseY\\);");
            Assert.True(place.Success, "the transporter case takes its base point from TransporterLook.Place(ring++, CellRadius, TransporterBaseY)");
            string at = place.Groups[1].Value;
            Assert.True(Regex.IsMatch(c, "PaintedTransporter\\.Create\\(Root\\.transform, " + at + "\\)"), "the painted transporter stands at that point");
            Assert.True(Regex.IsMatch(c, "PrimitiveType\\.Cylinder, Plum, new Vector3\\(" + at + "\\.X, " + at + "\\.Y \\+ TransporterHeight / 2f, " + at + "\\.Z\\)"),
                        "the cylinder fallback stands on that point, its centre half its height up");
            Assert.True(!c.Contains("Mathf.Cos") && !c.Contains("Mathf.Sin"), "the transporter case computes no angle of its own");
            Assert.True(view.Contains("float TransporterBaseY { get { return membrane != null ? membrane.Data.WallHeight : 0.7f; } }"),
                        "the base height is wallHeight when the painted membrane is on, else 0.7");
        }
    }

    public static class TransporterLedgerTests
    {
        /// <summary>AC-10: prompt T5 is listed, and the painting's copy has one Gemini ledger row and the original's bytes.</summary>
        [Test]
        public static void TransporterPaintingFollowsTheGeminiRule()
        {
            string root = TestRunner.Root;
            string prompts = File.ReadAllText(Path.Combine(root, "mock", "gemini", "prompts.md")).Replace("\r\n", "\n");
            Assert.True(Regex.IsMatch(prompts, "^\\| `transporter-iso-v1\\.jpg` \\| T5,", RegexOptions.Multiline), "prompts.md has a row for transporter-iso-v1.jpg with prompt T5");
            Assert.True(Regex.IsMatch(prompts, "^## T5\\. ", RegexOptions.Multiline), "prompts.md has a section headed '## T5.'");
            const string copy = "unity/Assets/Art/Transporter/Resources/transporter-iso-v1.jpg";
            int rows = 0;
            foreach (string line in File.ReadAllText(Path.Combine(root, "ASSETS.md")).Replace("\r\n", "\n").Split('\n'))
            {
                string[] cells = line.Trim().Trim('|').Split('|');
                if (cells.Length < 5 || cells[0].Trim() != copy) continue;
                rows++;
                Assert.Equal("copy of mock/gemini/transporter-iso-v1.jpg (Gemini, prompt T5)", cells[1].Trim(), copy + ": source");
            }
            Assert.Equal(1, rows, "ASSETS.md rows for " + copy);
            byte[] a = File.ReadAllBytes(Path.Combine(root, "mock", "gemini", "transporter-iso-v1.jpg"));
            string copyPath = Path.Combine(root, copy);
            Assert.True(File.Exists(copyPath), copy + " exists");
            byte[] b = File.ReadAllBytes(copyPath);
            Assert.True(a.Length == b.Length && ((ReadOnlySpan<byte>)a).SequenceEqual(b), copy + " has the same bytes as mock/gemini/transporter-iso-v1.jpg");
        }
    }
}
