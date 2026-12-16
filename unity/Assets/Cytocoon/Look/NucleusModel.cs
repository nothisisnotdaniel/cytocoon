using System;
using System.Collections.Generic;

namespace Cytocoon.Look
{
    /// <summary>A spire of the nucleus proxy, fitted to the painting (object space = the cell's space).</summary>
    public sealed class FittedSpire
    {
        public string Key;
        /// <summary>Where the spire leaves the dome (on the camera ray through the painted base) and its tip.</summary>
        public Vec3 Base, Tip;
        public float BaseRadius, TipRadius;
        /// <summary>False when the camera ray through the painted base missed the dome (the cone then reaches back into it).</summary>
        public bool OnDome;
        public int FirstVertex, VertexCount;
    }

    /// <summary>A root of the nucleus proxy, fitted to the painting (object space = the cell's space).</summary>
    public sealed class FittedRoot
    {
        public string Key;
        /// <summary>Where the root leaves the dome (on the camera ray through the painted dome point) and its foot centre on the floor.</summary>
        public Vec3 DomeEnd, Foot;
        public float Radius;
        /// <summary>False when the camera ray through the painted dome point missed the dome (the tube then reaches back into it).</summary>
        public bool OnDome;
        public int FirstVertex, VertexCount;
        /// <summary>The ring of vertices on the floor (y = 0).</summary>
        public int FootFirstVertex, FootVertexCount;
    }

    /// <summary>
    /// The proxy mesh of the painted nucleus (job 059), built once from the data, centred on the cell's origin with
    /// y up, the floor at y = 0 and no yaw. Three parts, all in one triangle list (one submesh):
    /// <list type="bullet">
    /// <item>the dome: the upper half of an ellipsoid (radius domeRadius at y = 0, highest point at domeHeight),
    /// domeRings rings from the foot up and domeSides sides, closed by one apex vertex, with welded normals and no
    /// bottom;</item>
    /// <item>one cone per painted spire (spireSides sides, closed at the tip), standing where the camera ray
    /// through the painted base meets the dome, its tip on the ray through the painted tip at the base's depth;</item>
    /// <item>one tube per painted root (rootSides sides), from where the ray through the painted dome point meets
    /// the dome to the point on the floor under the painted foot, cut flat on the floor.</item>
    /// </list>
    /// A ray that misses the dome puts the end on that ray at the depth of the nearest dome vertex, and the part
    /// then reaches back into the dome (the rule of the mitochondrion's chimneys, job 049). Every triangle faces
    /// along its vertices' normals (Unity's clockwise front). No randomness, no clock.
    /// </summary>
    public sealed class NucleusModel
    {
        /// <summary>How far a spire or root reaches into the dome past its end on the dome, so no gap shows.</summary>
        public const float PipeSink = 0.03f;

        public readonly NucleusData Data;
        public readonly List<Vec3> Vertices = new List<Vec3>();
        public readonly List<Vec3> Normals = new List<Vec3>();
        public readonly List<int> Triangles = new List<int>();
        public readonly List<FittedSpire> Spires = new List<FittedSpire>();
        public readonly List<FittedRoot> Roots = new List<FittedRoot>();

        /// <summary>The dome's vertices are 0..DomeVertexCount−1 (ring by ring from the foot, then the apex).</summary>
        public int DomeVertexCount { get; private set; }

        /// <summary>Where the paint of each proxy point is (built from the dome).</summary>
        public NucleusProjection Projection { get; private set; }

        NucleusModel(NucleusData data) { Data = data; }

        /// <summary>The index of the dome vertex on ring j (0 = foot) and side k.</summary>
        public int DomeIndex(int j, int k) { int n = Data.DomeSides; return j * n + ((k % n) + n) % n; }

        /// <summary>Builds the proxy of the data.</summary>
        public static NucleusModel Build(NucleusData data)
        {
            var m = new NucleusModel(data);
            m.BuildDome();
            var dome = new List<Vec3>(m.DomeVertexCount);
            for (int i = 0; i < m.DomeVertexCount; i++) dome.Add(m.Vertices[i]);
            m.Projection = new NucleusProjection(data, dome);
            foreach (PaintedSpire s in data.Spires) m.Spires.Add(m.FitSpire(s));
            foreach (PaintedRoot r in data.Roots) m.Roots.Add(m.FitRoot(r));
            return m;
        }

        // ------------------------------------------------------------------ dome

        void BuildDome()
        {
            float a = Data.DomeRadius, h = Data.DomeHeight;
            int rings = Data.DomeRings, sides = Data.DomeSides;
            for (int j = 0; j < rings; j++)
            {
                double th = j * (Math.PI / 2.0) / rings;
                float r = j == 0 ? a : a * (float)Math.Cos(th);
                float y = j == 0 ? 0f : h * (float)Math.Sin(th);
                for (int k = 0; k < sides; k++)
                {
                    double an = k * 2.0 * Math.PI / sides;
                    var v = new Vec3(r * (float)Math.Cos(an), y, r * (float)Math.Sin(an));
                    Vertices.Add(v);
                    Normals.Add(DomeNormal(v));
                }
            }
            int apex = Vertices.Count;
            Vertices.Add(new Vec3(0f, h, 0f));
            Normals.Add(Vec3.UnitY);
            DomeVertexCount = Vertices.Count;
            for (int j = 0; j + 1 < rings; j++)
                for (int k = 0; k < sides; k++)
                {
                    int p0 = DomeIndex(j, k), p1 = DomeIndex(j, k + 1), q0 = DomeIndex(j + 1, k), q1 = DomeIndex(j + 1, k + 1);
                    AddFront(p0, q0, q1);
                    AddFront(p0, q1, p1);
                }
            for (int k = 0; k < sides; k++) AddFront(DomeIndex(rings - 1, k), apex, DomeIndex(rings - 1, k + 1));
        }

        /// <summary>The outward normal of the ellipsoid at a point on it.</summary>
        Vec3 DomeNormal(Vec3 v)
        {
            float a2 = Data.DomeRadius * Data.DomeRadius, h2 = Data.DomeHeight * Data.DomeHeight;
            return new Vec3(v.X / a2, v.Y / h2, v.Z / a2).Normalized;
        }

        /// <summary>
        /// Where the camera ray through the painting pixel q first meets the upper half of the dome's ellipsoid; false
        /// when it misses it (or first meets it below the floor).
        /// </summary>
        public bool RayHitsDome(PaintPoint q, out Vec3 hit)
        {
            Vec3 s = Projection.OnRay(q, 0f), f = Projection.Forward;
            float k = Data.DomeRadius / Data.DomeHeight;   // squash y so the ellipsoid becomes a sphere of radius domeRadius
            Vec3 s2 = new Vec3(s.X, s.Y * k, s.Z), f2 = new Vec3(f.X, f.Y * k, f.Z);
            float qa = Vec3.Dot(f2, f2), qb = 2f * Vec3.Dot(s2, f2), qc = Vec3.Dot(s2, s2) - Data.DomeRadius * Data.DomeRadius;
            float disc = qb * qb - 4f * qa * qc;
            hit = Vec3.Zero;
            if (disc < 0f) return false;
            float t = (-qb - MathF.Sqrt(disc)) / (2f * qa);
            hit = s + f * t;
            return hit.Y >= 0f;
        }

        /// <summary>The dome vertex whose projection lies nearest the painting pixel q (the first on a tie).</summary>
        int NearestDomeVertex(PaintPoint q)
        {
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < DomeVertexCount; i++)
            {
                float d = Projection.PaintPx(Vertices[i]).DistanceTo(q);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// <summary>
        /// The point where a part leaves the dome under the painting pixel q: the ray's hit, or (on a miss) the point on
        /// the ray at the depth of the nearest dome vertex, with reach the distance back to that vertex.
        /// </summary>
        Vec3 OnDome(PaintPoint q, out bool hit, out float reach)
        {
            Vec3 p;
            hit = RayHitsDome(q, out p);
            reach = 0f;
            if (hit) return p;
            Vec3 near = Vertices[NearestDomeVertex(q)];
            p = Projection.OnRay(q, Vec3.Dot(near, Projection.Forward));
            reach = (p - near).Length;
            return p;
        }

        // ------------------------------------------------------------------ spires and roots

        FittedSpire FitSpire(PaintedSpire s)
        {
            bool hit;
            float reach;
            Vec3 basePoint = OnDome(s.Base, out hit, out reach);
            Vec3 tip = Projection.OnRay(s.Tip, Vec3.Dot(basePoint, Projection.Forward));
            float rb = (s.Radius + Data.GrowPx) / Projection.AcrossScale(basePoint, tip);
            var f = new FittedSpire { Key = s.Key, Base = basePoint, Tip = tip, BaseRadius = rb, TipRadius = Data.SpireTaper * rb, OnDome = hit };
            Vec3 axis = (tip - basePoint).Normalized;
            Vec3 start = basePoint - axis * (PipeSink + reach);
            f.FirstVertex = Vertices.Count;
            Vec3 side, side2;
            Frame(axis, out side, out side2);
            int n = Data.SpireSides;
            float len = (tip - start).Length;
            for (int e = 0; e < 2; e++)
                for (int k = 0; k < n; k++)
                {
                    float an = k * MathF.PI * 2f / n;
                    Vec3 radial = side * MathF.Cos(an) + side2 * MathF.Sin(an);
                    Vertices.Add((e == 0 ? start : tip) + radial * (e == 0 ? rb : f.TipRadius));
                    Normals.Add((radial * len + axis * (rb - f.TipRadius)).Normalized);
                }
            for (int k = 0; k < n; k++)
            {
                int p0 = f.FirstVertex + k, p1 = f.FirstVertex + (k + 1) % n, q0 = p0 + n, q1 = p1 + n;
                AddFront(p0, q0, q1);
                AddFront(p0, q1, p1);
            }
            // the tip's cap: a centre and its own ring, facing along the axis
            int c = Vertices.Count;
            Vertices.Add(tip); Normals.Add(axis);
            for (int k = 0; k < n; k++)
            {
                float an = k * MathF.PI * 2f / n;
                Vertices.Add(tip + (side * MathF.Cos(an) + side2 * MathF.Sin(an)) * f.TipRadius);
                Normals.Add(axis);
            }
            for (int k = 0; k < n; k++) AddFront(c, c + 1 + k, c + 1 + (k + 1) % n);
            f.VertexCount = Vertices.Count - f.FirstVertex;
            return f;
        }

        FittedRoot FitRoot(PaintedRoot r)
        {
            bool hit;
            float reach;
            Vec3 domeEnd = OnDome(r.DomeEnd, out hit, out reach);
            Vec3 foot = Projection.AtHeight(r.Foot, 0f);
            float radius = (r.Radius + Data.GrowPx) / Projection.AcrossScale(domeEnd, foot);
            var f = new FittedRoot { Key = r.Key, DomeEnd = domeEnd, Foot = foot, Radius = radius, OnDome = hit };
            Vec3 axis = (foot - domeEnd).Normalized;
            if (axis.Y > -0.05f)
                throw new FormatException(NucleusData.File + " key '" + r.Key + "': the root does not run down to the floor (its dome point lies on the floor)");
            Vec3 start = domeEnd - axis * (PipeSink + reach);
            Vec3 side, side2;
            Frame(axis, out side, out side2);
            int n = Data.RootSides;
            f.FirstVertex = Vertices.Count;
            for (int k = 0; k < n; k++)
            {
                float an = k * MathF.PI * 2f / n;
                Vec3 radial = side * MathF.Cos(an) + side2 * MathF.Sin(an);
                Vertices.Add(start + radial * radius);
                Normals.Add(radial);
            }
            f.FootFirstVertex = Vertices.Count;
            for (int k = 0; k < n; k++)
            {
                float an = k * MathF.PI * 2f / n;
                Vec3 radial = side * MathF.Cos(an) + side2 * MathF.Sin(an);
                // on the tube's side line through this radial, where it meets the floor (y = 0)
                Vec3 p = foot + radial * radius;
                p = p - axis * (p.Y / axis.Y);
                Vertices.Add(new Vec3(p.X, 0f, p.Z));
                Normals.Add(radial);
            }
            f.FootVertexCount = n;
            for (int k = 0; k < n; k++)
            {
                int p0 = f.FirstVertex + k, p1 = f.FirstVertex + (k + 1) % n, q0 = p0 + n, q1 = p1 + n;
                AddFront(p0, q0, q1);
                AddFront(p0, q1, p1);
            }
            f.VertexCount = Vertices.Count - f.FirstVertex;
            return f;
        }

        /// <summary>Two unit vectors at right angles to the axis and to each other.</summary>
        static void Frame(Vec3 axis, out Vec3 side, out Vec3 side2)
        {
            side = Vec3.Cross(axis, Math.Abs(axis.Y) > 0.9f ? Vec3.UnitX : Vec3.UnitY).Normalized;
            side2 = Vec3.Cross(axis, side);
        }

        /// <summary>Adds a triangle wound so that its front (clockwise, Unity) faces along its vertices' normals.</summary>
        void AddFront(int a, int b, int c)
        {
            Vec3 f = Vec3.Cross(Vertices[b] - Vertices[a], Vertices[c] - Vertices[a]);
            Vec3 n = Normals[a] + Normals[b] + Normals[c];
            if (Vec3.Dot(f, n) < 0f) { int t = b; b = c; c = t; }
            Triangles.Add(a); Triangles.Add(b); Triangles.Add(c);
        }
    }

    /// <summary>
    /// Where a point of the nucleus proxy lands in the painting (job 059), like <see cref="MembraneProjection"/>: a
    /// point is projected onto the fixed camera's right and up axes, the projected box of the dome (not the spires or
    /// roots) is mapped onto the painted dome box widened by growPx on every side (x and y separately), and the
    /// result is divided by the painting's size. The nucleus has no yaw, so object space is the cell's space.
    /// </summary>
    public sealed class NucleusProjection
    {
        readonly NucleusData data;

        /// <summary>The camera's axes (the nucleus has no yaw).</summary>
        public Vec3 Right { get { return IsoCamera.Right; } }
        public Vec3 Up { get { return IsoCamera.Up; } }
        public Vec3 Forward { get { return IsoCamera.Forward; } }

        /// <summary>The projected box of the dome, in world units.</summary>
        public readonly float MinX, MaxX, MinY, MaxY;

        /// <summary>The painted box the dome's box maps onto: the measured dome box widened by growPx.</summary>
        public readonly float BoxLeft, BoxRight, BoxTop, BoxBottom;

        /// <summary>Painting pixels per world unit along the screen's x and y.</summary>
        public readonly float ScaleX, ScaleY;

        public NucleusProjection(NucleusData data, IList<Vec3> dome)
        {
            this.data = data;
            MinX = MinY = float.MaxValue;
            MaxX = MaxY = float.MinValue;
            foreach (Vec3 v in dome)
            {
                float x = Vec3.Dot(v, IsoCamera.Right), y = Vec3.Dot(v, IsoCamera.Up);
                MinX = Math.Min(MinX, x); MaxX = Math.Max(MaxX, x);
                MinY = Math.Min(MinY, y); MaxY = Math.Max(MaxY, y);
            }
            float g = data.GrowPx;
            BoxLeft = data.DomeLeft - g; BoxRight = data.DomeRight + g;
            BoxTop = data.DomeTop - g; BoxBottom = data.DomeBottom + g;
            ScaleX = (BoxRight - BoxLeft) / (MaxX - MinX);
            ScaleY = (BoxBottom - BoxTop) / (MaxY - MinY);
        }

        /// <summary>The painting pixel of a point (x to the right, y down).</summary>
        public PaintPoint PaintPx(Vec3 p)
        {
            float x = Vec3.Dot(p, IsoCamera.Right), y = Vec3.Dot(p, IsoCamera.Up);
            return new PaintPoint(BoxLeft + (x - MinX) * ScaleX, BoxBottom - (y - MinY) * ScaleY);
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
            uPlane = new[] { r.X * ku, r.Y * ku, r.Z * ku, (BoxLeft - MinX * ScaleX) / data.PaintW };
            vPlane = new[] { up.X * kv, up.Y * kv, up.Z * kv, 1f - (BoxBottom + MinY * ScaleY) / data.PaintH };
        }

        /// <summary>The point on the camera ray through the painting pixel q, at depth t along the camera's forward axis.</summary>
        public Vec3 OnRay(PaintPoint q, float t)
        {
            float sx = (q.X - BoxLeft) / ScaleX + MinX;
            float sy = (BoxBottom - q.Y) / ScaleY + MinY;
            return IsoCamera.Right * sx + IsoCamera.Up * sy + IsoCamera.Forward * t;
        }

        /// <summary>The point at height y whose projection is the painting pixel q.</summary>
        public Vec3 AtHeight(PaintPoint q, float y)
        {
            Vec3 s = OnRay(q, 0f);
            return s + IsoCamera.Forward * ((y - s.Y) / IsoCamera.Forward.Y);
        }

        /// <summary>
        /// Painting pixels per world unit across a part whose axis runs from a to b: the half width on screen of a
        /// tube of radius 1 (orthographic, then stretched by ScaleX and ScaleY), as <see cref="MitoProjection.AcrossScale"/>.
        /// </summary>
        public float AcrossScale(Vec3 a, Vec3 b)
        {
            Vec3 d = b - a;
            float ax = Vec3.Dot(d, IsoCamera.Right), ay = Vec3.Dot(d, IsoCamera.Up);
            float l = MathF.Sqrt(ax * ax + ay * ay);
            if (l < 1e-6f) return Math.Min(ScaleX, ScaleY);
            ax /= l; ay /= l;
            return ScaleX * ScaleY / MathF.Sqrt(ScaleX * ScaleX * ax * ax + ScaleY * ScaleY * ay * ay);
        }
    }
}
