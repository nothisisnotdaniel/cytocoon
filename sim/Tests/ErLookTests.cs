using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Cytocoon.Core;
using Cytocoon.Look;

namespace Cytocoon.Sim.Tests
{
    /// <summary>The painted ER's look data and proxy, the molecule icons and the HUD layout (job 065).</summary>
    public static class ErFixtures
    {
        public static string Text { get { return File.ReadAllText(Path.Combine(Program.DataDir(TestRunner.Root), ErData.File)); } }
        public static ErData Data { get { return ErData.Parse(Text); } }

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
            if (!found) throw new AssertFailed(key + " is in " + ErData.File);
            return string.Join("\n", lines);
        }

        public static float Horizontal(Vec3 v) { return MathF.Sqrt(v.X * v.X + v.Z * v.Z); }
    }

    public static class ErLookTests
    {
        /// <summary>AC-21: two builds of the ER model from er.txt give the same vertices, normals and triangles.</summary>
        [Test]
        public static void ErModelIsTheSameOnEveryBuild()
        {
            ErModel a = ErModel.Build(ErFixtures.Data), b = ErModel.Build(ErFixtures.Data);
            Assert.True(a.Vertices.Count > 0 && a.Triangles.Count > 0 && a.Triangles.Count % 3 == 0, "the model has triangles");
            Assert.Equal(a.Vertices.Count, b.Vertices.Count, "vertices");
            Assert.Equal(a.Normals.Count, a.Vertices.Count, "normals");
            Assert.Equal(a.Triangles.Count, b.Triangles.Count, "triangles");
            for (int i = 0; i < a.Vertices.Count; i++)
            {
                Assert.True(a.Vertices[i].X == b.Vertices[i].X && a.Vertices[i].Y == b.Vertices[i].Y && a.Vertices[i].Z == b.Vertices[i].Z, "vertex " + i + " is equal in both builds");
                Assert.True(a.Normals[i].X == b.Normals[i].X && a.Normals[i].Y == b.Normals[i].Y && a.Normals[i].Z == b.Normals[i].Z, "normal " + i + " is equal in both builds");
            }
            for (int i = 0; i < a.Triangles.Count; i++)
            {
                Assert.Equal(a.Triangles[i], b.Triangles[i], "triangle index " + i);
                Assert.True(a.Triangles[i] >= 0 && a.Triangles[i] < a.Vertices.Count, "triangle index " + i + " is a vertex");
            }
        }

        /// <summary>AC-21: at least 3 terraces, each higher one narrower, and the footprint × erScale is at most 0.9 world units.</summary>
        [Test]
        public static void ErTerracesNarrowUpwardsInsideTheFootprint()
        {
            ErData d = ErFixtures.Data;
            ErModel m = ErModel.Build(d);
            Assert.True(d.Terraces.Count >= 3, "at least 3 terraces, got " + d.Terraces.Count);
            // measured on the mesh, not only on the data: the widest and the highest vertex of each terrace
            int perTerrace = m.TerraceVertexCount / d.Terraces.Count;
            float widthBelow = float.MaxValue, topBelow = 0f;
            for (int t = 0; t < d.Terraces.Count; t++)
            {
                float width = 0f, top = 0f;
                for (int i = t * perTerrace; i < (t + 1) * perTerrace; i++)
                {
                    width = Math.Max(width, ErFixtures.Horizontal(m.Vertices[i]));
                    top = Math.Max(top, m.Vertices[i].Y);
                }
                Assert.True(width < widthBelow, "terrace " + (t + 1) + " (" + width + ") is narrower than the one below (" + widthBelow + ")");
                Assert.True(top > topBelow, "terrace " + (t + 1) + " (" + top + ") is higher than the one below (" + topBelow + ")");
                Assert.True(Math.Abs(width - d.Terraces[t].Radius) < 1e-4f, "terrace " + (t + 1) + " is as wide as its radius in er.txt");
                widthBelow = width;
                topBelow = top;
            }
            Assert.True(d.Footprint <= 0.9f, "footprint " + d.Footprint + " is at most 0.9");
            Assert.True(m.Reach * d.ErScale <= 0.9f + 1e-4f, "no vertex (chimneys too) is further than 0.9 from the axis, got " + m.Reach * d.ErScale);
            Assert.Equal(d.Chimneys.Count, m.Chimneys.Count, "chimneys");
            foreach (ErChimney c in m.Chimneys)
            {
                Assert.True(c.Tip.Y > c.Foot.Y, c.Key + " stands upright");
                Assert.True(c.Foot.Y >= d.Terraces[0].Height - 1e-4f, c.Key + " stands on a terrace's height");
                // the proxy's chimney lies under its painted pixels
                PaintPoint foot = m.Projection.PaintPx(c.Foot), tip = m.Projection.PaintPx(c.Tip);
                PaintedErChimney p = d.Chimneys[m.Chimneys.IndexOf(c)];
                Assert.True(foot.DistanceTo(p.Base) < 0.5f && tip.DistanceTo(p.Tip) < 0.5f, c.Key + " projects onto its painted foot and tip, got " + foot + " and " + tip);
            }
        }

        /// <summary>AC-21: a bad er.txt throws FormatException naming the line or the key.</summary>
        [Test]
        public static void BadErDataIsRefused()
        {
            ErData real = ErFixtures.Data;
            Assert.True(real.ErScale >= 0.6f && real.CloseUpSize >= 0.8f, "the real er.txt parses");
            // every bad value is made from the real data, so a new painting or new terraces keep each case bad
            ErTerrace t1 = real.Terraces[0], t2 = real.Terraces[1], t3 = real.Terraces[2];
            PaintedErChimney c1 = real.Chimneys[0];
            string[] bad =
            {
                ErFixtures.Replace("erScale", "erScale = 1.7"),                 // outside its range
                ErFixtures.Replace("erScale", "erScale = big"),                 // not a number
                ErFixtures.Replace("closeUpSize", null),                        // a missing tunable
                ErFixtures.Replace("keyTolerance", "keyTolerance = 8"),         // the 0..255 scale is not the file's scale
                ErFixtures.Replace("terraceSides", "terraceSides = 32.5"),      // not whole
                ErFixtures.Replace("terrace.3", null),                          // fewer than 3 terraces
                ErFixtures.Replace("terrace.2", null),                          // a gap in the numbers
                ErFixtures.Replace("terrace.2", "terrace.2 = " + N(t1.Radius) + " " + N(t2.Height)),   // not narrower than the one below
                ErFixtures.Replace("terrace.3", "terrace.3 = " + N(t3.Radius) + " " + N(t2.Height)),   // not higher than the one below
                ErFixtures.Replace("terrace.1", "terrace.1 = " + N(0.95f / real.ErScale) + " " + N(t1.Height)),   // footprint above 0.9
                ErFixtures.Replace("erScale", "erScale = " + N(Math.Min(1.6f, 0.95f / t1.Radius))),   // footprint above 0.9 through the scale
                ErFixtures.Replace("terrace.1", "terrace.1 = " + N(t1.Radius)),   // one number short
                ErFixtures.Replace("stackRight", "stackRight = " + N(real.StackLeft)),   // not right of stackLeft
                ErFixtures.Replace("stackBottom", "stackBottom = " + N(real.PaintH + 1f)),   // outside the painting
                ErFixtures.Replace("stackLeft", "stackLeft = -1"),              // outside the painting
                ErFixtures.Replace("stackTop", "stackTop = " + N(real.StackBottom)),   // not above stackBottom
                ErFixtures.Replace("paintW", null),                             // missing fit data
                ErFixtures.Replace("chimney.1", "chimney.1 = " + N(c1.BaseX) + " " + N(c1.BaseY) + " " + N(c1.TipX) + " " + N(c1.BaseY + 1f) + " " + N(c1.Radius)),   // tip below the foot
                ErFixtures.Replace("chimney.1", "chimney.1 = " + N(real.PaintW + 1f) + " " + N(c1.BaseY) + " " + N(c1.TipX) + " " + N(c1.TipY) + " " + N(c1.Radius)),   // foot outside the painting
                ErFixtures.Text + "\nerScale = 1.0\n",                          // set twice
                ErFixtures.Text + "\nwobble = 1\n",                             // unknown key
                ErFixtures.Text + "\nno equals sign\n",                         // malformed
            };
            for (int i = 0; i < bad.Length; i++)
            {
                string text = bad[i];
                string message = null;
                try { ErData.Parse(text); }
                catch (FormatException e) { message = e.Message; }
                Assert.True(message != null, "case " + i + " throws FormatException");
                Assert.True(message.StartsWith(ErData.File, StringComparison.Ordinal) && (message.Contains(" line ") || message.Contains(" key ")),
                            "case " + i + " names the line or the key: " + message);
            }
            Assert.Throws<FormatException>(() => ErData.Parse(null), "no text");
        }

        static string N(float v) { return v.ToString(System.Globalization.CultureInfo.InvariantCulture); }

        /// <summary>The planes the shader gets give the same painting pixel as PaintPx, for every vertex.</summary>
        [Test]
        public static void ErUvPlanesMatchTheProjection()
        {
            ErData d = ErFixtures.Data;
            ErModel m = ErModel.Build(d);
            float[] pu, pv;
            m.Projection.UvPlanes(out pu, out pv);
            foreach (Vec3 p in m.Vertices)
            {
                PaintPoint q = m.Projection.PaintPx(p);
                float u = p.X * pu[0] + p.Y * pu[1] + p.Z * pu[2] + pu[3], v = p.X * pv[0] + p.Y * pv[1] + p.Z * pv[2] + pv[3];
                Assert.True(Math.Abs(u - q.X / d.PaintW) < 1e-4f && Math.Abs(v - (1f - q.Y / d.PaintH)) < 1e-4f, "uv of " + q);
                Assert.True(u > -0.01f && u < 1.01f && v > -0.01f && v < 1.01f, "the vertex at " + q + " lies inside the painting");
            }
        }
    }

    public static class MoleculeIconTests
    {
        /// <summary>AC-18: each 32×32 mask has 15 % to 85 % of its pixels set and any two differ in at least 15 % of all pixels.</summary>
        [Test]
        public static void IconsAreToldApartByShape()
        {
            int all = MoleculeIcons.Size * MoleculeIcons.Size;
            Assert.Equal(1024, all, "pixels");
            var masks = new bool[Molecules.Count][];
            for (int i = 0; i < Molecules.Count; i++)
            {
                masks[i] = MoleculeIcons.Mask(Molecules.All[i]);
                Assert.Equal(all, masks[i].Length, "mask size");
                int set = 0;
                foreach (bool b in masks[i]) if (b) set++;
                Assert.True(set * 100 >= all * 15 && set * 100 <= all * 85, Molecules.Name(Molecules.All[i]) + " has " + set + " of " + all + " pixels set");
                // the rim is part of the shape and leaves an inside to colour
                bool[] rim = MoleculeIcons.Rim(masks[i]);
                int rimCount = 0;
                for (int p = 0; p < all; p++)
                {
                    if (rim[p]) { rimCount++; Assert.True(masks[i][p], "a rim pixel is a shape pixel"); }
                }
                Assert.True(rimCount > 0 && rimCount < set, Molecules.Name(Molecules.All[i]) + " has a rim (" + rimCount + ") and an inside");
            }
            for (int i = 0; i < Molecules.Count; i++)
                for (int j = i + 1; j < Molecules.Count; j++)
                {
                    int differ = 0;
                    for (int p = 0; p < all; p++) if (masks[i][p] != masks[j][p]) differ++;
                    Assert.True(differ * 100 >= all * 15, Molecules.Name(Molecules.All[i]) + " and " + Molecules.Name(Molecules.All[j]) + " differ in " + differ + " of " + all + " pixels");
                }
        }

        /// <summary>The same mask on every call, and six different colours of the palette.</summary>
        [Test]
        public static void IconsAreDeterministic()
        {
            var colours = new HashSet<int>();
            foreach (Molecule m in Molecules.All)
            {
                bool[] a = MoleculeIcons.Mask(m), b = MoleculeIcons.Mask(m);
                for (int p = 0; p < a.Length; p++) Assert.True(a[p] == b[p], "pixel " + p);
                colours.Add(MoleculeIcons.Colour(m));
            }
            Assert.Equal(Molecules.Count, colours.Count, "colours");
            Assert.Equal(0x70589A, MoleculeIcons.Colour(Molecule.Nucleotides), "nucleotides are plum");
        }
    }

    public static class HudLayoutTests
    {
        static List<KeyValuePair<string, HudRect>> Parts(HudLayout l)
        {
            var parts = new List<KeyValuePair<string, HudRect>>();
            parts.Add(new KeyValuePair<string, HudRect>("status box", l.Status));
            parts.Add(new KeyValuePair<string, HudRect>("grow button", l.Grow));
            parts.Add(new KeyValuePair<string, HudRect>("pause button", l.Pause));
            parts.Add(new KeyValuePair<string, HudRect>("speed button", l.Speed));
            for (int i = 0; i < l.Build.Length; i++) parts.Add(new KeyValuePair<string, HudRect>("build button " + (i + 1), l.Build[i]));
            parts.Add(new KeyValuePair<string, HudRect>("track button", l.Track));   // job 067: the 7th button of the build row
            parts.Add(new KeyValuePair<string, HudRect>("message box", l.Message));
            return parts;
        }

        static void InsideAndApart(HudLayout l)
        {
            var parts = Parts(l);
            for (int i = 0; i < parts.Count; i++)
            {
                Assert.True(parts[i].Value.W > 0f && parts[i].Value.H > 0f, parts[i].Key + " has a size");
                Assert.True(parts[i].Value.Inside(l.Width, l.Height), parts[i].Key + " lies inside the " + l.Width + "x" + l.Height + " window");
                for (int j = i + 1; j < parts.Count; j++)
                    Assert.True(!parts[i].Value.Overlaps(parts[j].Value), parts[i].Key + " and " + parts[j].Key + " do not overlap");
            }
        }

        /// <summary>
        /// AC-19: at 1280×720 the build buttons, the Grow button and the status box are inside the window and none
        /// overlaps another. Job 067 changed this on purpose: the build row has seven buttons (the six kinds and Track),
        /// each at least 150 px wide (job 067 AC-24), not 170; job 070 made it eight (the peroxisome).
        /// </summary>
        [Test]
        public static void LayoutFitsAt1280x720()
        {
            var l = new HudLayout(1280f, 720f);
            Assert.Equal(7, l.Build.Length, "build buttons");
            Assert.Equal(8, HudLayout.BuildRow, "the build row holds the seven kinds and Track (job 070)");
            InsideAndApart(l);
            foreach (HudRect b in l.Build) Assert.True(b.W >= 150f, "a build button is " + b.W + " px wide");
            Assert.True(l.Track.W >= 150f, "the Track button is " + l.Track.W + " px wide");
            Assert.True(l.FontPx >= 18, "the HUD and tooltip text is at least 18 px, got " + l.FontPx);
            // six molecule rows with their icons, inside the status box, one under the other
            Assert.Equal(6, l.MoleculeRow.Length, "molecule rows");
            for (int i = 0; i < l.MoleculeRow.Length; i++)
            {
                HudRect r = l.MoleculeRow[i], icon = l.MoleculeIcon[i];
                Assert.True(r.X >= l.Status.X && r.Right <= l.Status.Right && r.Y >= l.Status.Y && r.Bottom <= l.Status.Bottom, "molecule row " + i + " is in the status box");
                Assert.True(icon.X >= r.X && icon.Right <= r.Right && icon.Y >= r.Y && icon.Bottom <= r.Bottom, "icon " + i + " is in its row");
                Assert.True(icon.W >= 20f, "icon " + i + " is at least 20 px");
                if (i > 0) Assert.True(!r.Overlaps(l.MoleculeRow[i - 1]), "rows " + (i - 1) + " and " + i + " do not overlap");
                Assert.True(!r.Overlaps(l.Text), "row " + i + " is above the text lines");
            }
            Assert.True(l.Text.Bottom <= l.Status.Bottom, "the text lines are in the status box");
        }

        /// <summary>The layout also holds in the other window sizes a desktop player uses.</summary>
        [Test]
        public static void LayoutFitsOtherWindows()
        {
            foreach (float[] size in new[] { new[] { 1920f, 1080f }, new[] { 2560f, 1440f }, new[] { 1024f, 768f }, new[] { 1280f, 800f }, new[] { 3440f, 1440f } })
                InsideAndApart(new HudLayout(size[0], size[1]));
        }

        /// <summary>A tooltip stays inside the window wherever the pointer is.</summary>
        [Test]
        public static void TooltipStaysInTheWindow()
        {
            var l = new HudLayout(1280f, 720f);
            foreach (float[] at in new[] { new[] { 5f, 5f }, new[] { 1275f, 5f }, new[] { 1275f, 715f }, new[] { 5f, 715f }, new[] { 640f, 690f } })
            {
                HudRect t = l.Tooltip(at[0], at[1], 700f, 34f);
                Assert.True(t.Inside(1280f, 720f), "the tooltip at " + at[0] + ", " + at[1] + " is inside the window");
                Assert.True(!t.Contains(at[0], at[1]), "the tooltip does not cover the pointer at " + at[0] + ", " + at[1]);
            }
        }
    }
}
