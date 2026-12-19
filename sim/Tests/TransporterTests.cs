using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Cytocoon.Look;

namespace Cytocoon.Sim.Tests
{
    /// <summary>The painted transporter's look data and proxy (job 060) and its placement (job 062).</summary>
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

        /// <summary>AC-11 (jobs 060 and 062): no file under Core names the transporter's look types.</summary>
        [Test]
        public static void CoreNeverNamesTheTransporterLook()
        {
            string core = Path.Combine(TestRunner.Root, "unity", "Assets", "Cytocoon", "Core");
            var files = new List<string>(Directory.GetFiles(core, "*.cs", SearchOption.AllDirectories));
            files.Sort(string.CompareOrdinal);
            foreach (string f in files)
            {
                string s = File.ReadAllText(f);
                foreach (string type in new[] { "TransporterData", "TransporterModel", "TransporterProjection", "TransporterLook", "TransporterRing" })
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

    /// <summary>Where the transporters stand (job 062): on the floor on one ring beside the membrane's inner face.</summary>
    public static class TransporterPlaceTests
    {
        const float PaintedWallInner = 3.875f, BeadWallInner = 3.725f, PaintedMachine = 0.347f, CylinderMachine = 0.225f;

        /// <summary>The ring of the painted look on the painted membrane (radius 3.448, y 0).</summary>
        static TransporterRing PaintedRing(TransporterData d) { return TransporterLook.Ring(PaintedWallInner, 0f, PaintedMachine, d); }

        /// <summary>The ring of the cylinder fallback inside the bead fallback (radius 3.42, y 0.05).</summary>
        static TransporterRing FallbackRing(TransporterData d) { return TransporterLook.Ring(BeadWallInner, 0.05f, CylinderMachine, d); }

        static double Deg(Vec3 p)
        {
            double a = Math.Atan2(p.Z, p.X) * 180.0 / Math.PI;
            return a < 0 ? a + 360.0 : a;
        }

        static float Apart(Vec3 a, Vec3 b) { return TransporterFixtures.Horizontal(a - b); }

        /// <summary>Every pair of places 0 .. count − 1 is at least min apart in the floor plane.</summary>
        static void PairsApart(TransporterRing ring, int count, float min, string what)
        {
            for (int i = 0; i < count; i++)
                for (int j = i + 1; j < count; j++)
                {
                    float d = Apart(TransporterLook.Place(i, ring), TransporterLook.Place(j, ring));
                    Assert.True(d >= min, what + ": places " + i + " and " + j + " are " + TransporterFixtures.F(d) + " apart, at least " + TransporterFixtures.F(min));
                }
        }

        /// <summary>Places 0 .. count − 1 keep wallGap of free floor between their widest part and the wall's inner face.</summary>
        static void ClearOfWall(TransporterRing ring, float wallInner, float wallGap, int count, string what)
        {
            for (int k = 0; k < count; k++)
            {
                float free = wallInner - TransporterFixtures.Horizontal(TransporterLook.Place(k, ring)) - ring.MachineRadius;
                Assert.True(free >= wallGap - 1e-4f, what + ": place " + k + " keeps " + TransporterFixtures.F(free) + " to the wall, at least wallGap " + TransporterFixtures.F(wallGap));
            }
        }

        /// <summary>AC-1 (job 062): the first 28 places lie on the ring radius, on the floor's top, for both looks.</summary>
        [Test]
        public static void TransportersStandOnTheFloorOnTheRing()
        {
            TransporterData d = TransporterFixtures.Data;
            Assert.True(Math.Abs(d.MachineRadius - PaintedMachine) <= 1e-6f, "the painted machine's widest radius is the larger of collarRadius and headRadius (0.347)");
            TransporterRing painted = PaintedRing(d), fallback = FallbackRing(d);
            Assert.True(Math.Abs(painted.Radius - 3.448f) <= 1e-4f, "the painted ring's radius is 3.875 - 0.08 - 0.347 = 3.448, got " + TransporterFixtures.F(painted.Radius));
            Assert.True(Math.Abs(fallback.Radius - 3.42f) <= 1e-4f, "the fallback ring's radius is 3.725 - 0.08 - 0.225 = 3.42, got " + TransporterFixtures.F(fallback.Radius));
            for (int k = 0; k <= 27; k++)
            {
                Vec3 p = TransporterLook.Place(k, painted), q = TransporterLook.Place(k, fallback);
                Assert.True(Math.Abs(TransporterFixtures.Horizontal(p) - 3.448f) <= 1e-4f, "place " + k + " on radius 3.448 (painted)");
                Assert.Equal(0f, p.Y, "place " + k + " on the painted floor (y)");
                Assert.True(Math.Abs(TransporterFixtures.Horizontal(q) - 3.42f) <= 1e-4f, "place " + k + " on radius 3.42 (fallback)");
                Assert.Equal(0.05f, q.Y, "place " + k + " on the fallback floor's top (y)");
            }
        }

        /// <summary>AC-2 (job 062): the angles follow the stride and the lap shifts, and place 56 repeats place 0.</summary>
        [Test]
        public static void TransporterAnglesFollowTheStride()
        {
            TransporterRing ring = PaintedRing(TransporterFixtures.Data);
            int[] places = { 0, 1, 2, 3, 14 };
            double[] want = { 17.0, 145.571, 274.143, 42.714, 29.857 };
            for (int n = 0; n < places.Length; n++)
            {
                double got = Deg(TransporterLook.Place(places[n], ring));
                Assert.True(Math.Abs(got - want[n]) <= 0.01, "place " + places[n] + " at " + want[n].ToString("0.###", CultureInfo.InvariantCulture) + " degrees, got "
                            + got.ToString("0.###", CultureInfo.InvariantCulture));
            }
            Vec3 a = TransporterLook.Place(0, ring), b = TransporterLook.Place(56, ring);
            Assert.True(a.X == b.X && a.Y == b.Y && a.Z == b.Z, "place 56 equals place 0");
            // one lap visits every place once, and the laps 0 to 3 are shifted by 0, 1/2, 1/4 and 3/4 of a step
            double step = 360.0 / 14;
            var seen = new HashSet<int>();
            for (int k = 0; k < 14; k++) seen.Add((int)Math.Round((Deg(TransporterLook.Place(k, ring)) - 17.0 + 360.0) % 360.0 / step) % 14);
            Assert.Equal(14, seen.Count, "the first lap visits every place once");
            double[] shift = { 0.0, 0.5, 0.25, 0.75 };
            for (int lap = 0; lap < 4; lap++)
            {
                double got = (Deg(TransporterLook.Place(lap * 14, ring)) - 17.0) / step;
                Assert.True(Math.Abs(got - shift[lap]) <= 1e-3, "lap " + lap + " is shifted by " + shift[lap].ToString(CultureInfo.InvariantCulture) + " of a step");
            }
        }

        /// <summary>AC-3 (job 062): the first 28 transporters never touch each other, on both rings.</summary>
        [Test]
        public static void First28TransportersNeverOverlap()
        {
            TransporterData d = TransporterFixtures.Data;
            PairsApart(PaintedRing(d), 28, 2f * 0.347f + 0.02f, "the painted ring");
            PairsApart(FallbackRing(d), 28, 2f * 0.347f + 0.02f, "the fallback ring");
        }

        /// <summary>AC-4 (job 062): every pair of the 56 places is at least 0.3 apart.</summary>
        [Test]
        public static void LaterTransportersStayApart()
        {
            TransporterData d = TransporterFixtures.Data;
            PairsApart(PaintedRing(d), 56, 0.3f, "the painted ring");
            PairsApart(FallbackRing(d), 56, 0.3f, "the fallback ring");
        }

        /// <summary>AC-5 (job 062): the widest part of every transporter keeps wallGap to the wall's inner face.</summary>
        [Test]
        public static void TransportersAreClearOfTheWall()
        {
            TransporterData d = TransporterFixtures.Data;
            ClearOfWall(PaintedRing(d), PaintedWallInner, d.WallGap, 56, "the painted ring");
            ClearOfWall(FallbackRing(d), BeadWallInner, d.WallGap, 56, "the fallback ring");
            // the painted membrane's inner face is the 3.875 used here
            Assert.True(Math.Abs(MembraneFixtures.Model.InnerRadius - PaintedWallInner) <= 1e-5f, "MembraneModel.InnerRadius is 3.875");
        }

        /// <summary>AC-6 (job 062): the other organelles' slots and the viruses stay inside the ring, and only move inwards.</summary>
        [Test]
        public static void OtherOrganellesAreClearOfTheTransporters()
        {
            TransporterRing ring = PaintedRing(TransporterFixtures.Data);
            const float limit = 3.448f - 0.347f - 0.05f;
            bool capped = false, kept = false;
            foreach (float footprint in new[] { 0.22f, 0.3f, 0.475f, 0.7f, 0.75f })
                for (int i = 0; i <= 95; i++)
                {
                    float slot = 1.6f + 1.9f * MathF.Sqrt((i % 24 + 0.5f) / 24f);   // CellView.Slot's radius before the cap
                    float r = TransporterLook.SlotRadius(slot, footprint, ring);
                    string what = "slot " + i + " with footprint " + TransporterFixtures.F(footprint);
                    Assert.True(r + footprint <= limit + 1e-4f, what + " reaches " + TransporterFixtures.F(r + footprint) + ", at most " + TransporterFixtures.F(limit));
                    Assert.True(r >= 1.6f, what + " is never below radius 1.6");
                    Assert.True(r <= slot, what + " never moves outwards");
                    if (slot + footprint <= limit) { Assert.Equal(slot, r, what + " is already inside the cap and does not move"); kept = true; }
                    else capped = true;
                }
            Assert.True(capped && kept, "some slots are capped and some stay");
            float virus = TransporterLook.SlotRadius(3.1f, 0.35f, ring);
            Assert.True(virus + 0.35f <= limit + 1e-4f, "a virus reaches " + TransporterFixtures.F(virus + 0.35f) + ", at most " + TransporterFixtures.F(limit));
            Assert.True(virus >= 1.6f && virus <= 3.1f, "a virus only moves inwards");
            Assert.Equal(2f, TransporterLook.SlotRadius(2f, 0.3f, ring), "a slot radius inside the cap comes back unchanged");
            Assert.Equal(1.6f, TransporterLook.SlotRadius(1.7f, 5f, ring), "the result is never below 1.6");
        }

        /// <summary>AC-7 (job 062): the placement tunables are data, and bad ones are refused naming the line or key.</summary>
        [Test]
        public static void PlacementTunablesAreData()
        {
            TransporterData d = TransporterFixtures.Data;
            Assert.Equal(0.08f, d.WallGap, "wallGap");
            Assert.Equal(0.05f, d.OrganelleGap, "organelleGap");
            Assert.Equal(14, d.RingPlaces, "ringPlaces");
            Assert.Equal(5, d.RingStride, "ringStride");
            Assert.Equal(17f, d.RingStartDeg, "ringStartDeg");
            // the values reach the ring
            TransporterData e = TransporterData.Parse(TransporterFixtures.Replace("wallGap", "wallGap = 0.2").Replace("ringStartDeg = 17", "ringStartDeg = 90")
                                                                           .Replace("ringPlaces = 14", "ringPlaces = 12").Replace("organelleGap = 0.05", "organelleGap = 0.3"));
            TransporterRing ring = PaintedRing(e);
            Assert.True(Math.Abs(ring.Radius - (3.875f - 0.2f - 0.347f)) <= 1e-5f, "a changed wallGap moves the ring");
            Assert.Equal(12, ring.Places, "a changed ringPlaces reaches the ring");
            Assert.Equal(5, ring.Stride, "ringStride reaches the ring");
            Assert.Equal(90f, ring.StartDeg, "a changed ringStartDeg reaches the ring");
            Assert.Equal(0.3f, ring.OrganelleGap, "a changed organelleGap reaches the ring");
            Assert.True(Math.Abs(Deg(TransporterLook.Place(0, ring)) - 90.0) <= 0.01, "the first transporter stands at ringStartDeg");

            string[] keys = { "wallGap", "organelleGap", "ringPlaces", "ringStride", "ringStartDeg" };
            foreach (string k in keys) Refused(TransporterFixtures.Replace(k, null), k, "a missing " + k);
            string[] outside = { "wallGap = 0.01", "wallGap = 0.6", "organelleGap = -0.1", "organelleGap = 0.6", "ringPlaces = 5", "ringPlaces = 17",
                                 "ringStride = 0", "ringStride = 16", "ringStartDeg = -1", "ringStartDeg = 361" };
            foreach (string line in outside)
            {
                string k = line.Substring(0, line.IndexOf(' '));
                Refused(TransporterFixtures.Replace(k, line), k, line);
            }
            Refused(TransporterFixtures.Replace("ringPlaces", "ringPlaces = 13.5"), "ringPlaces", "ringPlaces = 13.5");
            Refused(TransporterFixtures.Replace("ringStride", "ringStride = 4.5"), "ringStride", "ringStride = 4.5");
            Refused(TransporterFixtures.Replace("ringStride", "ringStride = 15"), "ringStride", "ringStride 15 with ringPlaces 14");
            Refused(TransporterFixtures.Replace("ringStride", "ringStride = 14"), "ringStride", "ringStride 14 with ringPlaces 14");
            Refused(TransporterFixtures.Replace("ringStride", "ringStride = 7"), "ringStride", "ringStride 7 shares a factor with ringPlaces 14");
            Refused(TransporterFixtures.Replace("ringStride", "ringStride = 4"), "ringStride", "ringStride 4 shares a factor with ringPlaces 14");
        }

        static void Refused(string text, string mustName, string what)
        {
            try
            {
                TransporterData.Parse(text);
            }
            catch (FormatException e)
            {
                Assert.True(e.Message.Contains(mustName) || e.Message.Contains("line " + TransporterFixtures.LineOf(mustName)),
                            what + ": the message '" + e.Message + "' names '" + mustName + "' or its line");
                return;
            }
            throw new AssertFailed(what + ": no FormatException");
        }

        /// <summary>AC-8 (job 062): without the data the ring uses the built-in values, which are valid and keep the places apart and off the wall.</summary>
        [Test]
        public static void FallbackRingWorksWithoutTheData()
        {
            TransporterRing painted = PaintedRing(null), fallback = FallbackRing(null);
            Assert.True(Math.Abs(painted.Radius - (3.875f - 0.08f - 0.347f)) <= 1e-5f, "the fallback wallGap is 0.08");
            Assert.Equal(0.05f, painted.OrganelleGap, "the fallback organelleGap");
            Assert.Equal(14, painted.Places, "the fallback ringPlaces");
            Assert.Equal(5, painted.Stride, "the fallback ringStride");
            Assert.Equal(17f, painted.StartDeg, "the fallback ringStartDeg");
            Assert.Equal(0.347f, painted.MachineRadius, "the machine radius handed in");
            Assert.Equal(0.05f, fallback.BaseY, "the floor height handed in");
            var values = new Dictionary<string, float>
            {
                { "wallGap", TransporterLook.FallbackWallGap }, { "organelleGap", TransporterLook.FallbackOrganelleGap }, { "ringPlaces", TransporterLook.FallbackPlaces },
                { "ringStride", TransporterLook.FallbackStride }, { "ringStartDeg", TransporterLook.FallbackStartDeg },
            };
            int found = 0;
            foreach (MitoData.Tunable t in TransporterData.Tunables)
            {
                float v;
                if (!values.TryGetValue(t.Name, out v)) continue;
                found++;
                Assert.True(v >= t.Min && v <= t.Max, "the fallback " + t.Name + " = " + TransporterFixtures.F(v) + " is inside its range");
            }
            Assert.Equal(5, found, "the five placement tunables have a range");
            Assert.True(TransporterLook.FallbackStride < TransporterLook.FallbackPlaces
                        && TransporterData.CommonFactor(TransporterLook.FallbackPlaces, TransporterLook.FallbackStride) == 1, "the fallback stride shares no factor with the places");
            PairsApart(painted, 28, 2f * 0.347f + 0.02f, "the painted ring without data");
            PairsApart(fallback, 28, 2f * 0.347f + 0.02f, "the fallback ring without data");
            ClearOfWall(painted, PaintedWallInner, TransporterLook.FallbackWallGap, 56, "the painted ring without data");
            ClearOfWall(fallback, BeadWallInner, TransporterLook.FallbackWallGap, 56, "the fallback ring without data");
        }

        /// <summary>The body of a member of CellView from its declaration to the next blank line.</summary>
        static string Member(string view, string declaration)
        {
            int a = view.IndexOf(declaration, StringComparison.Ordinal);
            Assert.True(a >= 0, "CellView has '" + declaration + "'");
            int b = view.IndexOf("\n\n", a, StringComparison.Ordinal);
            return b < 0 ? view.Substring(a) : view.Substring(a, b - a);
        }

        /// <summary>
        /// AC-9 (job 062), changed on purpose by job 067: every organelle, both transporter looks included, stands at
        /// its rule spot (RuleSpace.World), no longer on a ring place or a floor slot; the viruses still keep inside
        /// the ring through SlotRadius; the close-up point is the first transporter's rule spot.
        /// </summary>
        [Test]
        public static void CellViewPlacesBothLooksThroughPlace()
        {
            string view = TransporterFixtures.Game("CellView.cs").Replace("\r\n", "\n");
            string make = Member(view, "GameObject MakeShape(Kind k, int id, float x, float y, bool asGhost)");
            Assert.True(make.Contains("Vec3 p = RuleSpace.World(x, y, FloorTop);"), "a shape's point is its rule spot on the floor");
            string c = TransporterFixtures.TransporterCase(make);
            Assert.True(c.Contains("PaintedTransporter.Create(Root.transform, p)"), "the painted transporter stands at the rule spot");
            Assert.True(c.Contains("PrimitiveType.Cylinder, Plum, new Vector3(p.X, p.Y + TransporterHeight / 2f, p.Z)"), "the cylinder fallback stands on the rule spot, its centre half its height up");
            Assert.True(view.Contains("const float TransporterHeight = 1f;"), "the cylinder is 1 high, so its centre is 0.5 above the point");
            Assert.True(!c.Contains("Mathf.Cos") && !c.Contains("Mathf.Sin") && !c.Contains("TransporterLook.Place"), "the transporter case computes no angle and uses no ring place");
            Assert.True(!view.Contains("Vector3 Slot(int i, float footprint)"), "the floor slots are gone");
            int virus = view.IndexOf("foreach (Virus x in vs)", StringComparison.Ordinal);
            Assert.True(virus > 0, "CellView.Draw places the viruses");
            string virusBody = view.Substring(virus, view.IndexOf("viruses.Add(", virus, StringComparison.Ordinal) - virus);
            Assert.True(virusBody.Contains("TransporterLook.SlotRadius(") && !virusBody.Contains("* 3.1f"), "the virus placement caps its radius with TransporterLook.SlotRadius");
            Assert.True(Member(view, "public Vector3 TransporterCloseUpPoint").Contains("Vec3 b = firstTransporter;"), "the close-up point is the first transporter's rule spot");
            Assert.True(view.Contains("firstTransporter = RuleSpace.World(o.X, o.Y, FloorTop);"), "the first transporter's rule spot is kept when drawn");
            int ctor = view.IndexOf("public CellView(", StringComparison.Ordinal);
            string body = view.Substring(ctor, view.IndexOf("\n        }\n", ctor, StringComparison.Ordinal) - ctor);
            Assert.True(body.Contains("ring = TransporterLook.Ring(") && body.Contains("membrane.InnerRadius") && body.Contains("PaintedTransporter.Data"),
                        "the constructor builds the ring from MembraneModel.InnerRadius and the look data");
            Assert.Equal(1, Regex.Matches(view, "TransporterLook\\.Ring\\(").Count, "the ring is built once");
            foreach (string value in new[] { "RibosomeFootprint = Footprints.Ribosome", "VacuoleFootprint = Footprints.Vacuole", "SphereFootprint = Footprints.Sphere",
                                             "CapsuleFootprint = Footprints.Capsule", "VirusFootprint = Footprints.Virus", "CylinderRadius = Footprints.Cylinder",
                                             "BeadSize = 0.55f", "FallbackFloorTop = 0.05f" })
                Assert.True(view.Contains(value), "CellView has " + value);
            Assert.True(Footprints.Ribosome == 0.22f && Footprints.Vacuole == 0.475f && Footprints.Sphere == 0.3f && Footprints.Capsule == 0.7f
                        && Footprints.Virus == 0.35f && Footprints.Cylinder == 0.225f, "the footprints keep their job 062 values");
            Assert.True(TransporterFixtures.Game("PaintedTransporter.cs").Contains("parsed = data;"), "the parsed data is kept when the painting or the shader fails");
        }

        /// <summary>AC-10 (job 062): the close shot holds the whole first machine and the wall's rim behind it.</summary>
        [Test]
        public static void CloseShotFramesTheMachineAndTheWall()
        {
            TransporterModel m = TransporterFixtures.Model;
            TransporterData d = m.Data;
            MembraneModel wall = MembraneFixtures.Model;
            TransporterRing ring = TransporterLook.Ring(wall.InnerRadius, 0f, d.MachineRadius, d);
            Vec3 b = TransporterLook.Place(0, ring);
            Vec3 centre = new Vec3(b.X, b.Y + m.Top / 2f, b.Z);   // CellView.TransporterCloseUpPoint
            Vec3 outward = new Vec3(b.X, 0f, b.Z).Normalized;
            float halfH = d.CloseUpSize, halfW = d.CloseUpSize * 16f / 9f;
            var points = new[]
            {
                new KeyValuePair<string, Vec3>("the transporter's lowest point", new Vec3(b.X, b.Y - d.CollarSink, b.Z)),
                new KeyValuePair<string, Vec3>("the transporter's apex", new Vec3(b.X, b.Y + m.Top, b.Z)),
                new KeyValuePair<string, Vec3>("the wall's rim behind it", new Vec3(outward.X * MembraneFixtures.CellRadius, wall.Data.WallHeight, outward.Z * MembraneFixtures.CellRadius)),
            };
            foreach (KeyValuePair<string, Vec3> p in points)
            {
                float x = Vec3.Dot(p.Value - centre, IsoCamera.Right), y = Vec3.Dot(p.Value - centre, IsoCamera.Up);
                Assert.True(Math.Abs(x) < halfW && Math.Abs(y) < halfH, p.Key + " is at (" + TransporterFixtures.F(x) + ", " + TransporterFixtures.F(y) + ") from the shot's middle, inside "
                            + TransporterFixtures.F(halfW) + " x " + TransporterFixtures.F(halfH));
            }
            Assert.True(Vec3.Dot(outward, IsoCamera.Forward) > 0f, "place 0 is on the far side of the cell from the camera");
        }

        /// <summary>AC-11 (job 062): the placement is the same every time, and uses no random source and no clock.</summary>
        [Test]
        public static void PlacementIsDeterministicAndViewOnly()
        {
            foreach (bool withData in new[] { true, false })
            {
                TransporterRing a = PaintedRing(withData ? TransporterFixtures.Data : null), b = PaintedRing(withData ? TransporterFixtures.Data : null);
                for (int k = 0; k <= 55; k++)
                {
                    Vec3 p = TransporterLook.Place(k, a), q = TransporterLook.Place(k, b);
                    Assert.True(BitConverter.SingleToInt32Bits(p.X) == BitConverter.SingleToInt32Bits(q.X) && BitConverter.SingleToInt32Bits(p.Y) == BitConverter.SingleToInt32Bits(q.Y)
                                && BitConverter.SingleToInt32Bits(p.Z) == BitConverter.SingleToInt32Bits(q.Z), "place " + k + " is bit-equal on a second call");
                }
            }
            string model = File.ReadAllText(Path.Combine(TestRunner.Root, "unity", "Assets", "Cytocoon", "Look", "TransporterModel.cs"));
            foreach (string banned in new[] { "Random", "DateTime", "Stopwatch", "Time." })
                Assert.True(!model.Contains(banned), "TransporterModel.cs does not name " + banned);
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
