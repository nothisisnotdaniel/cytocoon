using System;
using System.Collections.Generic;

namespace Cytocoon.Look
{
    /// <summary>
    /// The proxy mesh of a painted lathe organelle (job 071: the ribosome dome, the vacuole crater, the lysosome sac),
    /// built from <see cref="LatheData"/> alone, so every build gives the same lists. One closed, welded lathe through
    /// the rings in order with `sides` sides: a ring of radius r at height h has its points at
    /// Across · r·cos a + Into · r·depthRatio·sin a + (0, h, 0) (the ER's axes, so depthRatio below 1 is an oval long
    /// across the screen). A flat disc at y = 0 closes the bottom; the apex (a last radius of 0) or a flat disc at the
    /// last ring's height closes the top (the vacuole's water). Object space: y up, the axis at x = z = 0, the floor at
    /// y = 0, no yaw. Normals are the area-weighted mean of the faces around a vertex, so the ink outline is one piece.
    /// </summary>
    public sealed class LatheModel
    {
        public readonly LatheData Data;
        public readonly List<Vec3> Vertices = new List<Vec3>();
        public readonly List<Vec3> Normals = new List<Vec3>();
        public readonly List<int> Triangles = new List<int>();

        /// <summary>The ring of each vertex (an index into Data.Rings), or -1 for the centre of a flat disc.</summary>
        public readonly List<int> RingOf = new List<int>();

        public LatheProjection Projection { get; private set; }

        /// <summary>The largest horizontal distance of a vertex from the axis.</summary>
        public float Reach { get; private set; }

        /// <summary>The highest vertex.</summary>
        public float Top { get; private set; }

        /// <summary>The horizontal axes of the rings: across the screen and into it (as the ER's).</summary>
        public static readonly Vec3 Across = IsoCamera.Right;
        public static readonly Vec3 Into = new Vec3(IsoCamera.Forward.X, 0f, IsoCamera.Forward.Z).Normalized;

        LatheModel(LatheData data) { Data = data; }

        public static LatheModel Build(LatheData data)
        {
            var m = new LatheModel(data);
            m.Shape();
            m.Projection = new LatheProjection(data, m.Vertices);
            foreach (Vec3 v in m.Vertices)
            {
                m.Reach = Math.Max(m.Reach, MathF.Sqrt(v.X * v.X + v.Z * v.Z));
                m.Top = Math.Max(m.Top, v.Y);
            }
            return m;
        }

        /// <summary>The point at angle a on a ring of radius r at height h.</summary>
        public Vec3 OnRing(float r, float a, float h)
        {
            return Across * (r * MathF.Cos(a)) + Into * (r * Data.DepthRatio * MathF.Sin(a)) + Vec3.UnitY * h;
        }

        void Shape()
        {
            int n = Data.Sides, rings = Data.Rings.Count;
            bool apex = Data.Rings[rings - 1].Radius == 0f;
            var start = new int[rings];
            for (int i = 0; i < rings; i++)
            {
                LatheRing g = Data.Rings[i];
                start[i] = Vertices.Count;
                if (g.Radius == 0f)
                {
                    Vertices.Add(Vec3.UnitY * g.Height);
                    RingOf.Add(i);
                    continue;
                }
                for (int k = 0; k < n; k++)
                {
                    Vertices.Add(OnRing(g.Radius, k * MathF.PI * 2f / n, g.Height));
                    RingOf.Add(i);
                }
            }
            int bottom = Vertices.Count;
            Vertices.Add(Vec3.Zero); RingOf.Add(-1);
            int lid = -1;
            if (!apex)
            {
                lid = Vertices.Count;
                Vertices.Add(Vec3.UnitY * Data.Rings[rings - 1].Height); RingOf.Add(-1);
            }

            // the walls between rings: their outward side is away from the axis (heights strictly increase, so no wall is flat)
            for (int i = 0; i + 1 < rings; i++)
            {
                bool tip = Data.Rings[i + 1].Radius == 0f;
                for (int k = 0; k < n; k++)
                {
                    int p0 = start[i] + k, p1 = start[i] + (k + 1) % n;
                    if (tip) { AddOutward(p0, p1, start[i + 1], Wall); continue; }
                    int q0 = start[i + 1] + k, q1 = start[i + 1] + (k + 1) % n;
                    AddOutward(p0, q0, q1, Wall);
                    AddOutward(p0, q1, p1, Wall);
                }
            }
            // the bottom disc faces down, the top disc (the water) up
            for (int k = 0; k < n; k++) AddOutward(bottom, start[0] + k, start[0] + (k + 1) % n, Down);
            if (lid >= 0)
                for (int k = 0; k < n; k++) AddOutward(lid, start[rings - 1] + k, start[rings - 1] + (k + 1) % n, Up);

            // smooth normals: the area-weighted mean of the faces around each vertex
            var sum = new Vec3[Vertices.Count];
            for (int t = 0; t < Triangles.Count; t += 3)
            {
                int a = Triangles[t], b = Triangles[t + 1], c = Triangles[t + 2];
                Vec3 f = Vec3.Cross(Vertices[b] - Vertices[a], Vertices[c] - Vertices[a]);
                sum[a] = sum[a] + f; sum[b] = sum[b] + f; sum[c] = sum[c] + f;
            }
            for (int i = 0; i < sum.Length; i++) Normals.Add(sum[i].Normalized);
        }

        const int Wall = 0, Down = 1, Up = 2;

        /// <summary>Adds a triangle wound so that Cross(b - a, c - a) points out of the lathe (Unity's front, as ErModel).</summary>
        void AddOutward(int a, int b, int c, int side)
        {
            Vec3 f = Vec3.Cross(Vertices[b] - Vertices[a], Vertices[c] - Vertices[a]);
            Vec3 centre = (Vertices[a] + Vertices[b] + Vertices[c]) / 3f;
            Vec3 outward = side == Down ? Vec3.UnitY * -1f : side == Up ? Vec3.UnitY : new Vec3(centre.X, 0f, centre.Z);
            if (Vec3.Dot(f, outward) < 0f) { int t = b; b = c; c = t; }
            Triangles.Add(a); Triangles.Add(b); Triangles.Add(c);
        }
    }

    /// <summary>
    /// Where a point of a lathe proxy lands in its painting (job 071), like <see cref="TransporterProjection"/>: a
    /// point is projected onto the fixed camera's right and up axes, the projected box of the whole proxy is mapped
    /// onto the painted `box` widened by growPx on each side (x and y separately), and divided by paintW and paintH.
    /// Object space and no yaw, so every instance of a kind, wherever it stands and however its pulse scales it, gets
    /// the same paint on the same part of the mesh.
    /// </summary>
    public sealed class LatheProjection
    {
        readonly LatheData data;

        /// <summary>The projected box of the proxy, in object units.</summary>
        public readonly float MinX, MaxX, MinY, MaxY;

        /// <summary>The painted box the proxy's box maps onto: `box` widened by growPx.</summary>
        public readonly float BoxLeft, BoxRight, BoxTop, BoxBottom;

        /// <summary>Painting pixels per object unit along the screen's x and y.</summary>
        public readonly float ScaleX, ScaleY;

        public LatheProjection(LatheData data, IList<Vec3> proxy)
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
            float g = data.GrowPx;
            BoxLeft = data.BoxLeft - g; BoxRight = data.BoxRight + g;
            BoxTop = data.BoxTop - g; BoxBottom = data.BoxBottom + g;
            ScaleX = (BoxRight - BoxLeft) / (MaxX - MinX);
            ScaleY = (BoxBottom - BoxTop) / (MaxY - MinY);
        }

        /// <summary>How far the x and y scales differ, as a part of the larger (rule 4: at most scaleTolerance).</summary>
        public float ScaleDifference { get { return Math.Abs(ScaleX - ScaleY) / Math.Max(ScaleX, ScaleY); } }

        /// <summary>
        /// The fit gap (painting px): drawn at one uniform scale (the x scale), the proxy's projected box (before
        /// growPx) would miss the painted box by this much at its top and at its bottom. The builder's fit keeps it
        /// within fitTolerancePx.
        /// </summary>
        public float FitGapPx
        {
            get
            {
                float painted = data.BoxBottom - data.BoxTop + 2f * data.GrowPx;
                return Math.Abs(painted - (MaxY - MinY) * ScaleX) / 2f;
            }
        }

        /// <summary>Why the painting cannot be used on this proxy, or null when its scales agree within scaleTolerance.</summary>
        public string Misfit()
        {
            if (ScaleDifference > data.ScaleTolerance)
                return data.File + ": the painting's x and y scales (" + ScaleX.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " and " +
                       ScaleY.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " px per unit) differ by more than scaleTolerance";
            return null;
        }

        /// <summary>The painting pixel of a point (x to the right, y down).</summary>
        public PaintPoint PaintPx(Vec3 p)
        {
            float x = Vec3.Dot(p, IsoCamera.Right), y = Vec3.Dot(p, IsoCamera.Up);
            return new PaintPoint(BoxLeft + (x - MinX) * ScaleX, BoxBottom - (y - MinY) * ScaleY);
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
    }

    /// <summary>The motion of the painted lathe organelles (job 071): only the ribosome's slow swell.</summary>
    public static class LatheLook
    {
        /// <summary>
        /// The uniform scale of a painted ribosome: 1 + pulse · sin(2 · clock + index), clock in seconds of the
        /// fixed-step clock and index its place in the organelle list (as the old sphere's pulse). 2 rad/s is about
        /// 0.32 Hz. Exactly 1 for pulse 0.
        /// </summary>
        public static float Pulse(float pulse, double clock, int index)
        {
            if (pulse == 0f) return 1f;
            return (float)(1.0 + pulse * Math.Sin(2.0 * clock + index));
        }
    }
}
