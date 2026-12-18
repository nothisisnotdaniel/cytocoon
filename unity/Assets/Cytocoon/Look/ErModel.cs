using System;
using System.Collections.Generic;

namespace Cytocoon.Look
{
    /// <summary>One chimney of the proxy: a tapered tube standing on a terrace, placed under its painted pixels.</summary>
    public sealed class ErChimney
    {
        public string Key;
        public Vec3 Foot, Tip;
        public float Radius, TipRadius;
        /// <summary>The terrace it stands on (0 the lowest); -1 when its foot is over no terrace and it stands at the lowest terrace's height.</summary>
        public int Terrace;
        public int FirstVertex, VertexCount;
    }

    /// <summary>
    /// The proxy mesh of the painted ER (job 065), built from <see cref="ErData"/> alone, so every build gives the
    /// same lists: stacked terraces (each an elliptic slab, as wide as its radius across the screen and depthRatio of
    /// that into it, because the painted stack is a long ridge seen from the fixed camera) and one tapered tube per
    /// painted chimney. The painting is projected onto it from the game camera (<see cref="ErProjection"/>), like the
    /// nucleus. Object space: the floor is y = 0 and the stack's axis is the y axis; the cell view scales it by erScale.
    /// </summary>
    public sealed class ErModel
    {
        public readonly ErData Data;
        public readonly List<Vec3> Vertices = new List<Vec3>();
        public readonly List<Vec3> Normals = new List<Vec3>();
        public readonly List<int> Triangles = new List<int>();
        public readonly List<ErChimney> Chimneys = new List<ErChimney>();
        public ErProjection Projection { get; private set; }

        /// <summary>The vertices of the terraces come first: this many.</summary>
        public int TerraceVertexCount { get; private set; }

        /// <summary>The largest horizontal distance of a vertex from the axis, object space (before erScale).</summary>
        public float Reach { get; private set; }

        /// <summary>The highest vertex, object space (before erScale).</summary>
        public float Top { get; private set; }

        /// <summary>The horizontal axes of the terraces: across the screen and into it.</summary>
        static readonly Vec3 Across = IsoCamera.Right;
        static readonly Vec3 Into = new Vec3(IsoCamera.Forward.X, 0f, IsoCamera.Forward.Z).Normalized;

        ErModel(ErData data) { Data = data; }

        public static ErModel Build(ErData data)
        {
            var m = new ErModel(data);
            m.AddTerraces();
            m.TerraceVertexCount = m.Vertices.Count;
            m.Projection = new ErProjection(data, m.Vertices);
            foreach (PaintedErChimney c in data.Chimneys) m.Chimneys.Add(m.FitChimney(c));
            foreach (Vec3 v in m.Vertices)
            {
                m.Reach = Math.Max(m.Reach, MathF.Sqrt(v.X * v.X + v.Z * v.Z));
                m.Top = Math.Max(m.Top, v.Y);
            }
            return m;
        }

        Vec3 OnTerrace(float radius, float angle, float y)
        {
            return Across * (radius * MathF.Cos(angle)) + Into * (radius * Data.DepthRatio * MathF.Sin(angle)) + Vec3.UnitY * y;
        }

        /// <summary>Each terrace: a wall from the top of the one below (the floor for the first) up to its own top, and a flat top.</summary>
        void AddTerraces()
        {
            int n = Data.TerraceSides;
            float floor = 0f;
            foreach (ErTerrace t in Data.Terraces)
            {
                int wall = Vertices.Count;
                for (int ring = 0; ring < 2; ring++)
                    for (int k = 0; k < n; k++)
                    {
                        float a = k * MathF.PI * 2f / n;
                        Vertices.Add(OnTerrace(t.Radius, a, ring == 0 ? floor : t.Height));
                        // the outward normal of the ellipse
                        Normals.Add((Across * (MathF.Cos(a) * Data.DepthRatio) + Into * MathF.Sin(a)).Normalized);
                    }
                for (int k = 0; k < n; k++)
                {
                    int p0 = wall + k, p1 = wall + (k + 1) % n, q0 = p0 + n, q1 = p1 + n;
                    AddFront(p0, q0, q1);
                    AddFront(p0, q1, p1);
                }
                int c = Vertices.Count;
                Vertices.Add(Vec3.UnitY * t.Height); Normals.Add(Vec3.UnitY);
                for (int k = 0; k < n; k++)
                {
                    Vertices.Add(OnTerrace(t.Radius, k * MathF.PI * 2f / n, t.Height));
                    Normals.Add(Vec3.UnitY);
                }
                for (int k = 0; k < n; k++) AddFront(c, c + 1 + k, c + 1 + (k + 1) % n);
                floor = t.Height;
            }
        }

        /// <summary>True when the point (at any height) is over the terrace's top.</summary>
        bool Over(ErTerrace t, Vec3 p)
        {
            float x = Vec3.Dot(p, Across) / t.Radius, z = Vec3.Dot(p, Into) / (t.Radius * Data.DepthRatio);
            return x * x + z * z <= 1f;
        }

        /// <summary>
        /// A chimney stands where the camera ray through its painted foot meets the top of the highest terrace under
        /// it. A foot over no terrace stands at the lowest terrace's height: the camera never turns, so only the
        /// place on the screen matters for the paint.
        /// </summary>
        ErChimney FitChimney(PaintedErChimney c)
        {
            int on = -1;
            Vec3 foot = Projection.AtHeight(c.Base, Data.Terraces[0].Height);
            for (int i = Data.Terraces.Count - 1; i >= 0; i--)
            {
                Vec3 p = Projection.AtHeight(c.Base, Data.Terraces[i].Height);
                if (!Over(Data.Terraces[i], p)) continue;
                foot = p;
                on = i;
                break;
            }
            // a vertical length l shows as l × Up.y on the screen
            float length = (c.BaseY - c.TipY) / Projection.ScaleY / IsoCamera.Up.Y;
            Vec3 tip = Projection.AtHeight(c.Tip, foot.Y + length);
            float radius = (c.Radius + Data.GrowPx) / Projection.ScaleX;
            var f = new ErChimney { Key = c.Key, Foot = foot, Tip = tip, Radius = radius, TipRadius = radius * Data.ChimneyTaper, Terrace = on, FirstVertex = Vertices.Count };
            int n = Data.ChimneySides;
            Vec3 axis = (tip - foot).Normalized;
            Vec3 side = Vec3.Cross(axis, Vec3.UnitX).Normalized, side2 = Vec3.Cross(axis, side).Normalized;
            for (int ring = 0; ring < 2; ring++)
                for (int k = 0; k < n; k++)
                {
                    float a = k * MathF.PI * 2f / n;
                    Vec3 o = side * MathF.Cos(a) + side2 * MathF.Sin(a);
                    Vertices.Add((ring == 0 ? foot : tip) + o * (ring == 0 ? f.Radius : f.TipRadius));
                    Normals.Add(o);
                }
            for (int k = 0; k < n; k++)
            {
                int p0 = f.FirstVertex + k, p1 = f.FirstVertex + (k + 1) % n, q0 = p0 + n, q1 = p1 + n;
                AddFront(p0, q0, q1);
                AddFront(p0, q1, p1);
            }
            int cap = Vertices.Count;
            Vertices.Add(tip); Normals.Add(axis);
            for (int k = 0; k < n; k++)
            {
                float a = k * MathF.PI * 2f / n;
                Vertices.Add(tip + (side * MathF.Cos(a) + side2 * MathF.Sin(a)) * f.TipRadius);
                Normals.Add(axis);
            }
            for (int k = 0; k < n; k++) AddFront(cap, cap + 1 + k, cap + 1 + (k + 1) % n);
            f.VertexCount = Vertices.Count - f.FirstVertex;
            return f;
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
    /// Where a point of the ER proxy lands in the painting (job 065), like <see cref="NucleusProjection"/>: a point is
    /// projected onto the fixed camera's right and up axes and the projected box of the terraces (not the chimneys) is
    /// mapped onto the painted stack box widened by growPx on every side (x and y separately). Object space, so every
    /// ER, wherever it stands and whatever erScale is, gets the same paint on the same part of the mesh.
    /// </summary>
    public sealed class ErProjection
    {
        readonly ErData data;

        /// <summary>The projected box of the terraces, in object units.</summary>
        public readonly float MinX, MaxX, MinY, MaxY;

        /// <summary>The painted box the terraces' box maps onto: the measured stack box widened by growPx.</summary>
        public readonly float BoxLeft, BoxRight, BoxTop, BoxBottom;

        /// <summary>Painting pixels per object unit along the screen's x and y.</summary>
        public readonly float ScaleX, ScaleY;

        public ErProjection(ErData data, IList<Vec3> terraces)
        {
            this.data = data;
            MinX = MinY = float.MaxValue;
            MaxX = MaxY = float.MinValue;
            foreach (Vec3 v in terraces)
            {
                float x = Vec3.Dot(v, IsoCamera.Right), y = Vec3.Dot(v, IsoCamera.Up);
                MinX = Math.Min(MinX, x); MaxX = Math.Max(MaxX, x);
                MinY = Math.Min(MinY, y); MaxY = Math.Max(MaxY, y);
            }
            float g = data.GrowPx;
            BoxLeft = data.StackLeft - g; BoxRight = data.StackRight + g;
            BoxTop = data.StackTop - g; BoxBottom = data.StackBottom + g;
            ScaleX = (BoxRight - BoxLeft) / (MaxX - MinX);
            ScaleY = (BoxBottom - BoxTop) / (MaxY - MinY);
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

        /// <summary>The point at height y whose projection is the painting pixel q.</summary>
        public Vec3 AtHeight(PaintPoint q, float y)
        {
            float sx = (q.X - BoxLeft) / ScaleX + MinX;
            float sy = (BoxBottom - q.Y) / ScaleY + MinY;
            Vec3 s = IsoCamera.Right * sx + IsoCamera.Up * sy;
            return s + IsoCamera.Forward * ((y - s.Y) / IsoCamera.Forward.Y);
        }
    }
}
