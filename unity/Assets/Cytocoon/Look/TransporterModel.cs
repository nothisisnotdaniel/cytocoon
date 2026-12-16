using System;
using System.Collections.Generic;

namespace Cytocoon.Look
{
    /// <summary>
    /// The proxy mesh of the painted transporter (job 060), built once from the data and shared by every transporter.
    /// Object space: y up, the axis on x = z = 0, y = 0 at the wall's top (the base), no yaw. One closed lathe around
    /// the y axis with `sides` sides, in one triangle list (one submesh), welded (one vertex per profile point and
    /// side, so the ink outline does not split). Its profile, from the bottom up:
    /// <list type="bullet">
    /// <item>the collar: a flat bottom disc at y = −collarSink (one centre vertex), a straight side at collarRadius
    /// up to y = collarHeight − collarSink, then a flat top ring inward to stalkRadius;</item>
    /// <item>the stalk: a straight side at stalkRadius from there up to where the head's ellipsoid is as wide as
    /// the stalk;</item>
    /// <item>the head: an ellipsoid of revolution (horizontal radius headRadius, height headHeight) whose bottom
    /// lies stalkHeight above the collar's top. Its headRings rings run from the stalk junction (ring 0) up to the
    /// top, closed by one apex vertex.</item>
    /// </list>
    /// Every triangle faces outward, along its vertices' normals (Unity's clockwise front). No randomness, no clock.
    /// </summary>
    public sealed class TransporterModel
    {
        public readonly TransporterData Data;
        public readonly List<Vec3> Vertices = new List<Vec3>();
        public readonly List<Vec3> Normals = new List<Vec3>();
        public readonly List<int> Triangles = new List<int>();

        /// <summary>The lathe's profile from the bottom rim up (radius, height), without the bottom centre and the apex.</summary>
        public readonly List<float> ProfileR = new List<float>(), ProfileY = new List<float>();

        /// <summary>The profile rings of each part: the collar's rim and top (0, 1), the stalk's bottom and top (2, 3), the head's rings (3 ..).</summary>
        public const int CollarBottomRing = 0, CollarTopRing = 1, StalkBottomRing = 2, StalkTopRing = 3, FirstHeadRing = 3;

        /// <summary>The bottom centre vertex (index 0) and the apex vertex (the last).</summary>
        public int BottomCentre { get { return 0; } }
        public int Apex { get { return Vertices.Count - 1; } }

        /// <summary>The height of the collar's top (y = collarHeight − collarSink), of the head's bottom and of its centre.</summary>
        public float CollarTop { get; private set; }
        public float HeadBottom { get; private set; }
        public float HeadCentre { get; private set; }

        /// <summary>The height of the apex above the base.</summary>
        public float Top { get; private set; }

        /// <summary>Where the paint of each proxy point is (built from the whole proxy).</summary>
        public TransporterProjection Projection { get; private set; }

        TransporterModel(TransporterData data) { Data = data; }

        /// <summary>The index of the vertex on profile ring j and side k.</summary>
        public int Index(int j, int k) { int n = Data.Sides; return 1 + j * n + ((k % n) + n) % n; }

        /// <summary>The number of profile rings (collar 2, stalk bottom 1, head headRings).</summary>
        public int RingCount { get { return ProfileR.Count; } }

        /// <summary>Builds the proxy of the data.</summary>
        public static TransporterModel Build(TransporterData data)
        {
            var m = new TransporterModel(data);
            m.BuildProfile();
            m.BuildLathe();
            m.Projection = new TransporterProjection(data, m.Vertices);
            return m;
        }

        void BuildProfile()
        {
            TransporterData d = Data;
            float y0 = d.CollarHeight - d.CollarSink;
            CollarTop = y0;
            HeadBottom = y0 + d.StalkHeight;
            float a = d.HeadRadius, b = d.HeadHeight / 2f;
            HeadCentre = HeadBottom + b;
            Top = HeadBottom + d.HeadHeight;
            ProfileR.Add(d.CollarRadius); ProfileY.Add(-d.CollarSink);
            ProfileR.Add(d.CollarRadius); ProfileY.Add(y0);
            ProfileR.Add(d.StalkRadius); ProfileY.Add(y0);
            // the head, from the junction with the stalk (polar angle tj from the bottom) up to (not including) the apex
            double tj = Math.Asin(d.StalkRadius / a);
            for (int k = 0; k < d.HeadRings; k++)
            {
                double t = tj + (Math.PI - tj) * k / d.HeadRings;
                ProfileR.Add(k == 0 ? d.StalkRadius : a * (float)Math.Sin(t));
                ProfileY.Add(HeadCentre - b * (float)Math.Cos(t));
            }
        }

        /// <summary>The outward unit normal (in the profile plane: r, y) of the profile segment from (r0, y0) to (r1, y1).</summary>
        static void SegmentNormal(float r0, float y0, float r1, float y1, out float nr, out float ny)
        {
            float dr = r1 - r0, dy = y1 - y0;
            float l = MathF.Sqrt(dr * dr + dy * dy);
            nr = dy / l; ny = -dr / l;
        }

        void BuildLathe()
        {
            int n = Data.Sides, rings = RingCount;
            // the profile with the bottom centre in front and the apex behind, for the normals
            var r = new List<float> { 0f };
            var y = new List<float> { -Data.CollarSink };
            r.AddRange(ProfileR); y.AddRange(ProfileY);
            r.Add(0f); y.Add(Top);

            Vertices.Add(new Vec3(0f, -Data.CollarSink, 0f));
            Normals.Add(new Vec3(0f, -1f, 0f));
            for (int j = 0; j < rings; j++)
            {
                int p = j + 1;
                float ar, ay, br, by;
                SegmentNormal(r[p - 1], y[p - 1], r[p], y[p], out ar, out ay);
                SegmentNormal(r[p], y[p], r[p + 1], y[p + 1], out br, out by);
                float nr = ar + br, ny = ay + by;
                for (int k = 0; k < n; k++)
                {
                    double an = k * 2.0 * Math.PI / n;
                    float c = (float)Math.Cos(an), s = (float)Math.Sin(an);
                    Vertices.Add(new Vec3(r[p] * c, y[p], r[p] * s));
                    Normals.Add(new Vec3(nr * c, ny, nr * s).Normalized);
                }
            }
            Vertices.Add(new Vec3(0f, Top, 0f));
            Normals.Add(Vec3.UnitY);
            int apex = Vertices.Count - 1;

            for (int k = 0; k < n; k++) AddFront(0, Index(0, k + 1), Index(0, k));
            for (int j = 0; j + 1 < rings; j++)
                for (int k = 0; k < n; k++)
                {
                    int p0 = Index(j, k), p1 = Index(j, k + 1), q0 = Index(j + 1, k), q1 = Index(j + 1, k + 1);
                    AddFront(p0, q0, q1);
                    AddFront(p0, q1, p1);
                }
            for (int k = 0; k < n; k++) AddFront(Index(rings - 1, k), apex, Index(rings - 1, k + 1));
        }

        /// <summary>Adds a triangle wound so that its front (clockwise, Unity) faces along its vertices' normals.</summary>
        void AddFront(int a, int b, int c)
        {
            Vec3 f = Vec3.Cross(Vertices[b] - Vertices[a], Vertices[c] - Vertices[a]);
            Vec3 nn = Normals[a] + Normals[b] + Normals[c];
            if (Vec3.Dot(f, nn) < 0f) { int t = b; b = c; c = t; }
            Triangles.Add(a); Triangles.Add(b); Triangles.Add(c);
        }

        /// <summary>The vertices of the collar: the bottom centre, its rim and its top's outer ring.</summary>
        public List<int> CollarVertices()
        {
            var v = new List<int> { BottomCentre };
            AddRings(v, CollarBottomRing, CollarTopRing);
            return v;
        }

        /// <summary>The vertices of the stalk: its bottom ring (the collar top's inner edge) and its top ring (the head's junction).</summary>
        public List<int> StalkVertices()
        {
            var v = new List<int>();
            AddRings(v, StalkBottomRing, StalkTopRing);
            return v;
        }

        /// <summary>The vertices of the head: its rings from the junction up, and the apex.</summary>
        public List<int> HeadVertices()
        {
            var v = new List<int>();
            AddRings(v, FirstHeadRing, RingCount - 1);
            v.Add(Apex);
            return v;
        }

        void AddRings(List<int> v, int first, int last)
        {
            for (int j = first; j <= last; j++)
                for (int k = 0; k < Data.Sides; k++) v.Add(Index(j, k));
        }

        /// <summary>The painting box of some vertices' projections.</summary>
        public PaintBox PaintBoxOf(List<int> vertices)
        {
            float l = float.MaxValue, t = float.MaxValue, r = float.MinValue, b = float.MinValue;
            foreach (int i in vertices)
            {
                PaintPoint q = Projection.PaintPx(Vertices[i]);
                l = Math.Min(l, q.X); r = Math.Max(r, q.X); t = Math.Min(t, q.Y); b = Math.Max(b, q.Y);
            }
            return new PaintBox(l, t, r, b);
        }

        /// <summary>Where the collar lands in the painting.</summary>
        public PaintBox CollarPaintBox { get { return PaintBoxOf(CollarVertices()); } }

        /// <summary>Where the head lands in the painting.</summary>
        public PaintBox HeadPaintBox { get { return PaintBoxOf(HeadVertices()); } }

        /// <summary>
        /// Where the stalk between the collar and the head lands in the painting: the stalk's projected box, cut at the
        /// head's lowest projected point, because the head hides the stalk above it.
        /// </summary>
        public PaintBox StalkPaintBox
        {
            get
            {
                PaintBox s = PaintBoxOf(StalkVertices()), h = HeadPaintBox;
                return new PaintBox(s.Left, Math.Max(s.Top, h.Bottom), s.Right, s.Bottom);
            }
        }
    }

    /// <summary>
    /// Where a point of the transporter proxy lands in the painting (job 060), like <see cref="NucleusProjection"/>: a
    /// point is projected onto the fixed camera's right and up axes, the projected box of the whole proxy is mapped
    /// onto the union of the painted collar, stalk and head boxes widened by growPx on every side (x and y
    /// separately), and the result is divided by the painting's size. The proxy has no yaw and the camera is fixed
    /// and orthographic, so the same planes hold for every transporter wherever it stands.
    /// </summary>
    public sealed class TransporterProjection
    {
        readonly TransporterData data;

        /// <summary>The projected box of the whole proxy, in world units.</summary>
        public readonly float MinX, MaxX, MinY, MaxY;

        /// <summary>The painted box the proxy's box maps onto: the union of the three boxes widened by growPx.</summary>
        public readonly PaintBox Box;

        /// <summary>Painting pixels per world unit along the screen's x and y.</summary>
        public readonly float ScaleX, ScaleY;

        public TransporterProjection(TransporterData data, IList<Vec3> proxy)
        {
            this.data = data;
            MinX = MinY = float.MaxValue;
            MaxX = MaxY = float.MinValue;
            foreach (Vec3 v in proxy)
            {
                float x = Vec3.Dot(v, IsoCamera.Right), y = Vec3.Dot(v, IsoCamera.Up);
                MinX = Math.Min(MinX, x); MaxX = Math.Max(MaxX, x);
                MinY = Math.Min(MinY, y); MaxY = Math.Max(MaxY, y);
            }
            PaintBox u = data.Collar.Union(data.Stalk).Union(data.Head);
            float g = data.GrowPx;
            Box = new PaintBox(u.Left - g, u.Top - g, u.Right + g, u.Bottom + g);
            ScaleX = Box.Width / (MaxX - MinX);
            ScaleY = Box.Height / (MaxY - MinY);
        }

        /// <summary>The painting pixel of a point (x to the right, y down).</summary>
        public PaintPoint PaintPx(Vec3 p)
        {
            float x = Vec3.Dot(p, IsoCamera.Right), y = Vec3.Dot(p, IsoCamera.Up);
            return new PaintPoint(Box.Left + (x - MinX) * ScaleX, Box.Bottom - (y - MinY) * ScaleY);
        }

        /// <summary>The texture coordinate (u to the right, v up, 0..1) of a point.</summary>
        public void PaintUv(Vec3 p, out float u, out float v)
        {
            PaintPoint q = PaintPx(p);
            u = q.X / data.PaintW;
            v = 1f - q.Y / data.PaintH;
        }

        /// <summary>
        /// The projection as the shader's two planes, in the form of <see cref="MitoProjection.UvPlanes"/>:
        /// u = dot(p, U.xyz) + U.w and v = dot(p, V.xyz) + V.w (arrays of 4: x, y, z, w).
        /// </summary>
        public void UvPlanes(out float[] uPlane, out float[] vPlane)
        {
            float ku = ScaleX / data.PaintW, kv = ScaleY / data.PaintH;
            Vec3 r = IsoCamera.Right, up = IsoCamera.Up;
            uPlane = new[] { r.X * ku, r.Y * ku, r.Z * ku, (Box.Left - MinX * ScaleX) / data.PaintW };
            vPlane = new[] { up.X * kv, up.Y * kv, up.Z * kv, 1f - (Box.Bottom + MinY * ScaleY) / data.PaintH };
        }
    }

    /// <summary>Where the transporters stand (job 060): today's places on the wall, in the cell's space.</summary>
    public static class TransporterLook
    {
        /// <summary>The angle step and offset of the transporters around the ring (radians, from +x towards +z).</summary>
        public const float AngleStep = 0.9f, AngleOffset = 0.3f;

        /// <summary>The base point of the transporter on ring place ring: angle ring · 0.9 + 0.3 on radius cellRadius, at height baseY.</summary>
        public static Vec3 Place(int ring, float cellRadius, float baseY)
        {
            float a = ring * AngleStep + AngleOffset;
            return new Vec3(MathF.Cos(a) * cellRadius, baseY, MathF.Sin(a) * cellRadius);
        }
    }
}
