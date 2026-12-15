using System;
using System.Collections.Generic;

namespace Cytocoon.Look
{
    /// <summary>Which part of the proxy mesh a vertex belongs to (also handed to the shader as a vertex colour).</summary>
    public enum MitoPart : byte { Hull = 0, Pipe = 1, Mouth = 2, Glow = 3 }

    /// <summary>A chimney or a leg of the proxy mesh, fitted to the painting.</summary>
    public sealed class FittedPipe
    {
        public string Key;
        /// <summary>Chimney: the base on the hull. Leg: the end on the hull. Object space.</summary>
        public Vec3 Start;
        /// <summary>Chimney: the top (the mouth). Leg: the foot on the floor (y = 0). Object space.</summary>
        public Vec3 End;
        /// <summary>The tube's radius in object units.</summary>
        public float Radius;
        /// <summary>The tube's side vertices: the ring at the start, then the ring at the end, Sides + 1 each.</summary>
        public int FirstSideVertex, SideVertexCount;
        /// <summary>True when the camera ray through the painted point hit the hull (false: it missed, so the pipe starts on that ray at the depth of the nearest hull vertex and reaches into the hull).</summary>
        public bool OnSurface;
    }

    /// <summary>
    /// The proxy mesh of the mitochondrion as plain arrays, built once per run from the look data:
    /// <list type="bullet">
    /// <item>the hull, the folded bean of prototype 048 (rings along its length, sides around it), with the seam and
    /// end normals welded so the ink outline does not split;</item>
    /// <item>the pipes: one open tube per painted chimney (with a dark mouth disc) and one per painted leg;</item>
    /// <item>the glow fold: the hull triangles of the tear, copied and lifted by glowLift along their normals.</item>
    /// </list>
    /// Body triangles (hull, then pipes) are submesh 0 and the glow fold submesh 1. Object space: x along the bean,
    /// y up, the floor at y = 0; the instance turns it by the painting's yaw.
    /// <para>The tear is the sunken slot along the top of the back half: a hull vertex is in the tear when its
    /// <see cref="Tear"/> weight is above <see cref="TearThreshold"/>; the weight is
    /// clamp01(min((s - 0.42) / 0.08, (0.93 - s) / 0.08)) · clamp01((sin a - 0.55) / 0.2) for length s (0..1) and
    /// angle a around the hull. A hull quad belongs to the glow fold when both corners of its diagonal are in it.</para>
    /// </summary>
    public sealed class MitoModel
    {
        public const int Rings = 64, Sides = 40, TubeSides = 16;
        public const float TearThreshold = 0.3f;
        /// <summary>How far a chimney or a leg reaches into the hull past its end on the hull, so no gap shows (object units).</summary>
        public const float ChimneySink = 0.03f;

        public readonly MitoData Data;
        public readonly List<Vec3> Vertices = new List<Vec3>();
        public readonly List<Vec3> Normals = new List<Vec3>();
        public readonly List<MitoPart> Parts = new List<MitoPart>();
        /// <summary>Hull triangles first (HullTriangleCount of them), then the pipes.</summary>
        public readonly List<int> BodyTriangles = new List<int>();
        public readonly List<int> GlowTriangles = new List<int>();
        /// <summary>For every vertex of the glow fold (from GlowFirstVertex on): the hull vertex it copies.</summary>
        public readonly List<int> GlowSource = new List<int>();
        public readonly List<FittedPipe> Chimneys = new List<FittedPipe>();
        public readonly List<FittedPipe> Legs = new List<FittedPipe>();
        public int HullVertexCount { get; private set; }
        public int HullTriangleCount { get; private set; }
        public int GlowFirstVertex { get; private set; }
        /// <summary>The tear weight of every hull vertex (0..1).</summary>
        public float[] Tear { get; private set; }
        public MitoProjection Projection { get; private set; }

        MitoModel(MitoData data) { Data = data; }

        /// <summary>Builds the whole proxy mesh and fits the pipes to the painting.</summary>
        public static MitoModel Build(MitoData data)
        {
            var m = new MitoModel(data);
            m.BuildHull();
            m.Projection = new MitoProjection(data, m.Vertices.GetRange(0, m.HullVertexCount));
            foreach (PaintedChimney c in data.Chimneys) m.Chimneys.Add(m.FitChimney(c));
            foreach (PaintedLeg l in data.Legs) m.Legs.Add(m.FitLeg(l));
            m.BuildGlow();
            return m;
        }

        /// <summary>The centre of the hull in object space (for the close-up camera).</summary>
        public Vec3 Centre { get { return new Vec3(0f, Data.HalfWidth * Data.HeightRatio * 0.6f, 0f); } }

        // ------------------------------------------------------------------ hull

        static float Clamp01(float x) { return x < 0f ? 0f : (x > 1f ? 1f : x); }

        float Profile(float s)
        {
            float x = Math.Abs(2f * s - 1f);
            return MathF.Pow(Math.Max(0f, 1f - MathF.Pow(x, 2.4f)), 0.45f);
        }

        /// <summary>The tear weight at length s and angle a.</summary>
        public static float TearWeight(float s, float a)
        {
            float along = Clamp01(Math.Min((s - 0.42f) / 0.08f, (0.93f - s) / 0.08f));
            float across = Clamp01((MathF.Sin(a) - 0.55f) / 0.2f);
            return along * across;
        }

        /// <summary>The bean surface point at length s (0..1) and angle a (prototype 048's shape).</summary>
        Vec3 Bean(float s, float a)
        {
            float len = Data.Length, hw = Data.HalfWidth, hr = Data.HeightRatio;
            float x = (s - 0.5f) * len;
            float zBend = Data.Bend * (1f - (2f * s - 1f) * (2f * s - 1f));
            float rib = MathF.Pow(Math.Max(0f, MathF.Cos(s * MathF.PI * 2f * 5.5f)), 6f) * 0.05f;
            float w = hw * Profile(s) * (1f + rib * (s < 0.45f ? 1f : 0f));
            float h = w * hr;
            float sin = MathF.Sin(a), cos = MathF.Cos(a);
            float y = sin >= 0 ? h * sin : h * 0.35f * sin;
            y -= TearWeight(s, a) * h * 0.55f;
            return new Vec3(x, y + hw * hr * 0.35f + 0.02f, w * cos + zBend);
        }

        void BuildHull()
        {
            int n0 = Vertices.Count;
            Tear = new float[(Rings + 1) * (Sides + 1)];
            for (int i = 0; i <= Rings; i++)
            {
                float s = (float)i / Rings;
                for (int j = 0; j <= Sides; j++)
                {
                    float a = (float)j / Sides * MathF.PI * 2f;
                    Vertices.Add(Bean(s, a));
                    Parts.Add(MitoPart.Hull);
                    Tear[i * (Sides + 1) + j] = TearWeight(s, a);
                }
            }
            for (int i = 0; i < Rings; i++)
                for (int j = 0; j < Sides; j++)
                {
                    int q = n0 + i * (Sides + 1) + j;
                    BodyTriangles.Add(q); BodyTriangles.Add(q + Sides + 1); BodyTriangles.Add(q + Sides + 2);
                    BodyTriangles.Add(q); BodyTriangles.Add(q + Sides + 2); BodyTriangles.Add(q + 1);
                }
            HullVertexCount = Vertices.Count - n0;
            HullTriangleCount = BodyTriangles.Count / 3;
            // Smooth normals: the area-weighted face normals of each vertex (Unity: clockwise is the front, so the
            // front normal is cross(b - a, c - a)).
            var sum = new Vec3[HullVertexCount];
            for (int t = 0; t < BodyTriangles.Count; t += 3)
            {
                int a = BodyTriangles[t], b = BodyTriangles[t + 1], c = BodyTriangles[t + 2];
                Vec3 f = Vec3.Cross(Vertices[b] - Vertices[a], Vertices[c] - Vertices[a]);
                sum[a - n0] += f; sum[b - n0] += f; sum[c - n0] += f;
            }
            // Weld the seam (j = 0 and j = Sides are the same points) and point the two ends along the bean.
            for (int i = 0; i <= Rings; i++)
            {
                int a = i * (Sides + 1), b = a + Sides;
                Vec3 avg = sum[a] + sum[b];
                sum[a] = avg; sum[b] = avg;
            }
            for (int j = 0; j <= Sides; j++)
            {
                sum[j] = new Vec3(-1f, 0f, 0f);
                sum[Rings * (Sides + 1) + j] = new Vec3(1f, 0f, 0f);
            }
            for (int k = 0; k < HullVertexCount; k++) Normals.Add(sum[k].Normalized);
        }

        // ------------------------------------------------------------------ fitting the pipes

        /// <summary>
        /// The front-most hull point under the painting pixel q: the hit of the camera ray through q with the hull
        /// triangles, with its interpolated normal. False when the ray misses the hull.
        /// </summary>
        bool HitHull(PaintPoint q, out Vec3 point, out Vec3 normal)
        {
            Vec3 dir = Projection.Forward;
            Vec3 origin = Projection.OnRay(q, -100f);
            float best = float.MaxValue;
            point = normal = Vec3.Zero;
            for (int t = 0; t < HullTriangleCount * 3; t += 3)
            {
                int ia = BodyTriangles[t], ib = BodyTriangles[t + 1], ic = BodyTriangles[t + 2];
                Vec3 a = Vertices[ia], e1 = Vertices[ib] - a, e2 = Vertices[ic] - a;
                Vec3 p = Vec3.Cross(dir, e2);
                float det = Vec3.Dot(e1, p);
                if (Math.Abs(det) < 1e-12f) continue;
                float inv = 1f / det;
                Vec3 s = origin - a;
                float u = Vec3.Dot(s, p) * inv;
                if (u < 0f || u > 1f) continue;
                Vec3 qv = Vec3.Cross(s, e1);
                float v = Vec3.Dot(dir, qv) * inv;
                if (v < 0f || u + v > 1f) continue;
                float dist = Vec3.Dot(e2, qv) * inv;
                if (dist <= 0f || dist >= best) continue;
                best = dist;
                point = origin + dir * dist;
                normal = (Normals[ia] * (1f - u - v) + Normals[ib] * u + Normals[ic] * v).Normalized;
            }
            return best < float.MaxValue;
        }

        /// <summary>The hull vertex whose projection lies closest to q among those the filter accepts.</summary>
        int NearestVertex(PaintPoint q, Func<Vec3, bool> accept)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < HullVertexCount; i++)
            {
                if (!accept(Normals[i])) continue;
                float d = Projection.PaintPx(Vertices[i]).DistanceTo(q);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        static bool FacesUp(Vec3 n) { return n.Y >= 0.3f; }
        static bool FacesSide(Vec3 n) { return n.Y < 0.3f; }

        /// <summary>
        /// Stands a chimney on the roof where the painting has it: on the upward-facing hull point under the
        /// painted base (if the camera ray misses, on that ray at the depth of the nearest upward-facing hull vertex, reaching down to it), as tall as painted and as
        /// wide as painted plus chimneyGrowPx.
        /// </summary>
        FittedPipe FitChimney(PaintedChimney c)
        {
            Vec3 basePoint, n;
            bool hit = HitHull(c.Base, out basePoint, out n) && FacesUp(n);
            float reach = 0f;
            if (!hit)
            {
                // The painted roof lies outside the proxy's silhouette here: stand the chimney on the camera ray
                // through the painted base, as deep as the nearest upward-facing hull vertex, and reach down to it.
                Vec3 near = Vertices[NearestVertex(c.Base, FacesUp)];
                basePoint = Projection.OnRay(c.Base, Vec3.Dot(near, Projection.Forward));
                reach = Math.Max(0f, basePoint.Y - near.Y);
            }
            // A vertical object unit spans Up.Y on screen, so the painted height in pixels becomes:
            float height = (c.BaseY - c.TopY) / Projection.ScaleY / Projection.Up.Y;
            Vec3 top = basePoint + Vec3.UnitY * height;
            float radius = (c.Radius + Data.ChimneyGrowPx) / Projection.AcrossScale(basePoint, top);
            var pipe = new FittedPipe { Key = c.Key, Start = basePoint, End = top, Radius = radius, OnSurface = hit };
            Tube(pipe, basePoint - Vec3.UnitY * (ChimneySink + reach), top, MitoPart.Mouth);
            return pipe;
        }

        /// <summary>
        /// Runs a leg from the side of the hull under the painted hull end (if the camera ray misses, from that ray
        /// at the depth of the nearest side-facing hull vertex, its hidden end running back into the hull) to the
        /// point on the floor (y = 0) under the painted foot, as wide as painted plus chimneyGrowPx.
        /// </summary>
        FittedPipe FitLeg(PaintedLeg l)
        {
            Vec3 start, n;
            bool hit = HitHull(l.HullEnd, out start, out n) && FacesSide(n);
            float reach = 0f;
            if (!hit)
            {
                // The painted hull end lies outside the proxy's silhouette: start the leg on the camera ray through
                // it, as deep as the nearest side-facing hull vertex, and run its hidden end back into the hull.
                Vec3 near = Vertices[NearestVertex(l.HullEnd, FacesSide)];
                start = Projection.OnRay(l.HullEnd, Vec3.Dot(near, Projection.Forward));
                reach = (start - near).Length;
            }
            Vec3 foot = Projection.AtHeight(l.Foot, 0f);
            float radius = (l.Radius + Data.ChimneyGrowPx) / Projection.AcrossScale(start, foot);
            var pipe = new FittedPipe { Key = l.Key, Start = start, End = foot, Radius = radius, OnSurface = hit };
            // the tube starts a little inside the hull, so its open end never shows
            Tube(pipe, start - (foot - start).Normalized * (ChimneySink + reach), foot, MitoPart.Pipe);
            return pipe;
        }

        /// <summary>An open tube from a to b with a disc at b (a dark mouth for chimneys, a painted sole for legs).</summary>
        void Tube(FittedPipe pipe, Vec3 a, Vec3 b, MitoPart endPart)
        {
            float r = pipe.Radius;
            Vec3 axis = (b - a).Normalized;
            Vec3 side = Vec3.Cross(axis, Math.Abs(axis.Y) > 0.9f ? Vec3.UnitX : Vec3.UnitY).Normalized;
            Vec3 side2 = Vec3.Cross(axis, side);
            int i0 = Vertices.Count;
            pipe.FirstSideVertex = i0;
            for (int e = 0; e < 2; e++)
                for (int k = 0; k <= TubeSides; k++)
                {
                    float an = k * MathF.PI * 2f / TubeSides;
                    Vec3 n = side * MathF.Cos(an) + side2 * MathF.Sin(an);
                    Vertices.Add((e == 0 ? a : b) + n * r);
                    Normals.Add(n);
                    Parts.Add(MitoPart.Pipe);
                }
            pipe.SideVertexCount = 2 * (TubeSides + 1);
            int ring = TubeSides + 1;
            for (int k = 0; k < TubeSides; k++)
            {
                int p0 = i0 + k, p1 = i0 + k + 1, q0 = i0 + ring + k, q1 = i0 + ring + k + 1;
                AddFront(BodyTriangles, p0, q0, q1);
                AddFront(BodyTriangles, p0, q1, p1);
            }
            int c = Vertices.Count;
            Vec3 lid = b + axis * 0.001f;
            Vertices.Add(lid); Normals.Add(axis); Parts.Add(endPart);
            float discR = endPart == MitoPart.Mouth ? r * 0.8f : r;
            for (int k = 0; k <= TubeSides; k++)
            {
                float an = k * MathF.PI * 2f / TubeSides;
                Vertices.Add(lid + (side * MathF.Cos(an) + side2 * MathF.Sin(an)) * discR);
                Normals.Add(axis); Parts.Add(endPart);
            }
            for (int k = 0; k < TubeSides; k++) AddFront(BodyTriangles, c, c + 1 + k, c + 2 + k);
        }

        /// <summary>Adds a triangle wound so that its front (clockwise, Unity) faces along its vertices' normals.</summary>
        void AddFront(List<int> tris, int a, int b, int c)
        {
            Vec3 f = Vec3.Cross(Vertices[b] - Vertices[a], Vertices[c] - Vertices[a]);
            Vec3 n = Normals[a] + Normals[b] + Normals[c];
            if (Vec3.Dot(f, n) < 0f) { int t = b; b = c; c = t; }
            tris.Add(a); tris.Add(b); tris.Add(c);
        }

        // ------------------------------------------------------------------ glow fold

        void BuildGlow()
        {
            GlowFirstVertex = Vertices.Count;
            var copyOf = new Dictionary<int, int>();
            for (int t = 0; t < HullTriangleCount * 3; t += 6)
            {
                // each hull quad is two triangles; its diagonal runs from its first to its third corner
                int q = BodyTriangles[t], diag = BodyTriangles[t + 2];
                if (Tear[q] <= TearThreshold || Tear[diag] <= TearThreshold) continue;
                for (int k = 0; k < 6; k++)
                {
                    int src = BodyTriangles[t + k];
                    int dst;
                    if (!copyOf.TryGetValue(src, out dst))
                    {
                        dst = Vertices.Count;
                        copyOf[src] = dst;
                        Vertices.Add(Vertices[src] + Normals[src] * Data.GlowLift);
                        Normals.Add(Normals[src]);
                        Parts.Add(MitoPart.Glow);
                        GlowSource.Add(src);
                    }
                    GlowTriangles.Add(dst);
                }
            }
        }
    }
}
