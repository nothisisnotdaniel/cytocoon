using System;
using System.Collections.Generic;

namespace Cytocoon.Look
{
    /// <summary>
    /// The proxy mesh of the painted membrane (job 058): one ring wall and one floor disc, centred on the cell's
    /// origin with no yaw, built once from the data and the cell radius. The wall is a closed ring of wallSegments
    /// segments around the y axis: an inner face at radius R − t/2 and an outer face at R + t/2 from y = 0 up to
    /// wallHeight − t/2, joined by a rounded top (a half round of rimSegments steps whose highest point is at
    /// wallHeight). The ring has no seam vertex: the last segment closes onto the first, so normals and the ink
    /// outline never split. The floor is a flat disc at y = 0 of radius R − t/2 with normals up. Every triangle
    /// is in one list (one submesh) and faces outward, Unity's clockwise front. No randomness, no clock.
    /// </summary>
    public sealed class MembraneModel
    {
        public readonly MembraneData Data;
        public readonly float CellRadius;
        public readonly List<Vec3> Vertices = new List<Vec3>();
        public readonly List<Vec3> Normals = new List<Vec3>();
        public readonly List<int> Triangles = new List<int>();

        /// <summary>The wall's vertices are 0..WallVertexCount−1; the floor's follow (its centre first).</summary>
        public int WallVertexCount { get; private set; }

        /// <summary>Vertices per ring step of the wall profile (inner foot, the rounded top, outer foot).</summary>
        public int ProfileCount { get; private set; }

        /// <summary>The index of profile point j of ring step k of the wall.</summary>
        public int WallIndex(int k, int j) { return ((k % Data.WallSegments + Data.WallSegments) % Data.WallSegments) * ProfileCount + j; }

        /// <summary>Where the paint of each proxy point is (built from the wall).</summary>
        public MembraneProjection Projection { get; private set; }

        public float InnerRadius { get { return CellRadius - Data.WallThickness / 2f; } }
        public float OuterRadius { get { return CellRadius + Data.WallThickness / 2f; } }

        /// <summary>The height of the inner and outer faces' top edges, where the rounded top starts.</summary>
        public float FaceTop { get { return Data.WallHeight - Data.WallThickness / 2f; } }

        MembraneModel(MembraneData data, float cellRadius) { Data = data; CellRadius = cellRadius; }

        /// <summary>The direction (x, z) of ring step k (angle k · 360° / wallSegments from +x towards +z).</summary>
        public Vec3 Direction(int k)
        {
            double a = k * 2.0 * Math.PI / Data.WallSegments;
            return new Vec3((float)Math.Cos(a), 0f, (float)Math.Sin(a));
        }

        /// <summary>Builds the proxy of the data around a cell of the given radius.</summary>
        public static MembraneModel Build(MembraneData data, float cellRadius)
        {
            var m = new MembraneModel(data, cellRadius);
            int n = data.WallSegments, rim = data.RimSegments;
            float half = data.WallThickness / 2f, top = data.WallHeight - half;
            // The profile (radius, height, normal r, normal y), from the inner foot over the top to the outer foot.
            var pr = new List<float>(); var py = new List<float>(); var nr = new List<float>(); var ny = new List<float>();
            pr.Add(cellRadius - half); py.Add(0f); nr.Add(-1f); ny.Add(0f);
            for (int s = 0; s <= rim; s++)
            {
                double th = Math.PI * (1.0 - (double)s / rim);   // 180° (inner) .. 0° (outer)
                float c = (float)Math.Cos(th), sn = (float)Math.Sin(th);
                if (s == 0) { c = -1f; sn = 0f; }
                if (s == rim) { c = 1f; sn = 0f; }
                if (2 * s == rim) { c = 0f; sn = 1f; }   // the highest point exactly at wallHeight
                pr.Add(cellRadius + half * c); py.Add(top + half * sn); nr.Add(c); ny.Add(sn);
            }
            pr.Add(cellRadius + half); py.Add(0f); nr.Add(1f); ny.Add(0f);
            m.ProfileCount = pr.Count;
            for (int k = 0; k < n; k++)
            {
                Vec3 d = m.Direction(k);
                for (int j = 0; j < pr.Count; j++)
                {
                    m.Vertices.Add(new Vec3(d.X * pr[j], py[j], d.Z * pr[j]));
                    m.Normals.Add(new Vec3(d.X * nr[j], ny[j], d.Z * nr[j]));
                }
            }
            m.WallVertexCount = m.Vertices.Count;
            for (int k = 0; k < n; k++)
                for (int j = 0; j + 1 < pr.Count; j++)
                {
                    int a = m.WallIndex(k, j), b = m.WallIndex(k + 1, j), c = m.WallIndex(k, j + 1), e = m.WallIndex(k + 1, j + 1);
                    m.Triangles.Add(a); m.Triangles.Add(b); m.Triangles.Add(c);
                    m.Triangles.Add(b); m.Triangles.Add(e); m.Triangles.Add(c);
                }
            // The floor: its centre, then one point per ring step at the inner radius.
            int centre = m.Vertices.Count;
            m.Vertices.Add(Vec3.Zero); m.Normals.Add(Vec3.UnitY);
            for (int k = 0; k < n; k++)
            {
                Vec3 d = m.Direction(k);
                m.Vertices.Add(new Vec3(d.X * (cellRadius - half), 0f, d.Z * (cellRadius - half)));
                m.Normals.Add(Vec3.UnitY);
            }
            for (int k = 0; k < n; k++)
            {
                m.Triangles.Add(centre); m.Triangles.Add(centre + 1 + (k + 1) % n); m.Triangles.Add(centre + 1 + k);
            }
            var wall = new List<Vec3>(m.WallVertexCount);
            for (int i = 0; i < m.WallVertexCount; i++) wall.Add(m.Vertices[i]);
            m.Projection = new MembraneProjection(data, wall);
            return m;
        }
    }

    /// <summary>
    /// Where a point of the membrane proxy lands in the painting (job 058), like <see cref="MitoProjection"/>: a
    /// point is projected onto the fixed camera's right and up axes, the projected box of the wall is mapped onto
    /// the painted outer box widened by wallGrowPx on every side (x and y separately), and the result is divided by
    /// the painting's size. The membrane has no yaw, so object space is the cell's space.
    /// </summary>
    public sealed class MembraneProjection
    {
        readonly MembraneData data;

        /// <summary>The projected box of the wall, in world units.</summary>
        public readonly float MinX, MaxX, MinY, MaxY;

        /// <summary>The painted box the wall's box maps onto: the measured outer box widened by wallGrowPx.</summary>
        public readonly float BoxLeft, BoxRight, BoxTop, BoxBottom;

        /// <summary>Painting pixels per world unit along the screen's x and y.</summary>
        public readonly float ScaleX, ScaleY;

        public MembraneProjection(MembraneData data, IList<Vec3> wall)
        {
            this.data = data;
            MinX = MinY = float.MaxValue;
            MaxX = MaxY = float.MinValue;
            foreach (Vec3 v in wall)
            {
                float x = Vec3.Dot(v, IsoCamera.Right), y = Vec3.Dot(v, IsoCamera.Up);
                MinX = Math.Min(MinX, x); MaxX = Math.Max(MaxX, x);
                MinY = Math.Min(MinY, y); MaxY = Math.Max(MaxY, y);
            }
            float g = data.WallGrowPx;
            BoxLeft = data.OuterLeft - g; BoxRight = data.OuterRight + g;
            BoxTop = data.OuterTop - g; BoxBottom = data.OuterBottom + g;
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
    }
}
