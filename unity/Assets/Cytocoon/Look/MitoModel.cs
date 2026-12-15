using System;
using System.Collections.Generic;
using System.Globalization;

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
    /// <item>the hull, the folded bean of prototype 048 (rings along its length, sides around it), shaped to the
    /// painted outline (job 050: one roof and one belly scale factor per ring, about the ring's centre on the bean's
    /// centre line), with the seam and end normals welded so the ink outline does not split;</item>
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
        /// <summary>The largest change of a roof or belly factor between neighbouring rings, as a part of the larger one.</summary>
        public const float MaxRingStep = 0.12f;

        /// <summary>The bounds of a roof or belly factor.</summary>
        public const float MinFactor = 0.1f, MaxFactor = 4f;

        /// <summary>How far along the line through an outline point the shaping looks for the hull's edge (painting px).</summary>
        public const float EdgeSearchPx = 400f;

        /// <summary>How much of the outline's demand a factor takes in one pass (as a power of the asked ratio).</summary>
        public const float ShapeRate = 0.8f;

        /// <summary>How far an end-cap factor moves towards its demand in one pass (a faster rate makes the fit worse).</summary>
        public const float CapRate = 0.05f;

        /// <summary>The sides on either side of a dent in the bean's cross-section that share its roof share.</summary>
        public const int DentPad = 1;

        /// <summary>The most passes Unfold takes to iron out folds.</summary>
        public const int UnfoldPasses = 16;

        /// <summary>How much an outline point's line must face along the length to count for an end cap (cosine).</summary>
        public const float TipFacing = 0.7f;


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
        /// <summary>The scale factor of each ring's upper half (the roof) and lower half (the belly), Rings + 1 each.</summary>
        public float[] Roof { get; private set; }
        public float[] Belly { get; private set; }
        /// <summary>Per ring, the end-cap factor: scales the whole cross-section; exactly 1 outside the end zones.</summary>
        public float[] Cap { get; private set; }

        /// <summary>
        /// The times of this model's build (job 054): every time is 0 when no clock was handed in; Passes always
        /// counts the shaping passes that ran.
        /// </summary>
        public BuildTimes Times { get; private set; }

        static int builds;

        /// <summary>
        /// How many times <see cref="Build"/> has run in this process (view only, never in the rules or the state
        /// hash). BuildBean leaves it alone. It lets the tests show which paths build a model.
        /// </summary>
        public static int Builds { get { return System.Threading.Volatile.Read(ref builds); } }

        MitoModel(MitoData data) { Data = data; }

        /// <summary>Builds the whole proxy mesh: the hull shaped to the painted outline, the pipes fitted to the painting.</summary>
        public static MitoModel Build(MitoData data) { return Build(data, null); }

        /// <summary>
        /// Builds the whole proxy mesh and, when the host hands in a clock (milliseconds), times the whole build and
        /// the shaping alone. The look never reads a clock itself; a null clock records no times.
        /// </summary>
        public static MitoModel Build(MitoData data, Func<double> clockMs)
        {
            System.Threading.Interlocked.Increment(ref builds);
            var m = new MitoModel(data);
            double start = Read(clockMs);
            m.BuildHull();
            double shapeStart = Read(clockMs);
            int passes = m.Shape();
            double shapeEnd = Read(clockMs);
            m.Unfold();
            m.FinishHull();
            foreach (PaintedChimney c in data.Chimneys) m.Chimneys.Add(m.FitChimney(c));
            foreach (PaintedLeg l in data.Legs) m.Legs.Add(m.FitLeg(l));
            m.BuildGlow();
            double end = Read(clockMs);
            m.Times = new BuildTimes(passes, passes == 0 ? 0.0 : Span(shapeStart, shapeEnd), Span(start, end));
            return m;
        }

        static double Read(Func<double> clockMs) { return clockMs == null ? 0.0 : clockMs(); }

        /// <summary>The time from a to b, never below 0 (a clock that goes backwards is clamped).</summary>
        static double Span(double a, double b) { double d = b - a; return d > 0.0 && !double.IsInfinity(d) ? d : 0.0; }

        /// <summary>The unshaped bean of job 049 (every factor 1) with its projection, and no pipes or glow (for fitting).</summary>
        public static MitoModel BuildBean(MitoData data)
        {
            var m = new MitoModel(data);
            m.BuildHull();
            m.FinishHull();
            return m;
        }

        /// <summary>The centre of the hull in object space (for the close-up camera).</summary>
        public Vec3 Centre { get { return new Vec3(0f, Data.HalfWidth * Data.HeightRatio * 0.6f, 0f); } }

        // ------------------------------------------------------------------ hull

        static float Clamp01(float x) { return x < 0f ? 0f : (x > 1f ? 1f : x); }

        // Note (spike 056): MathF.Pow/Exp/Sin/Cos go to the OS libm (Apple, glibc, UCRT), which differ in the last bit; the shaping
        // passes amplify that, so the hull tests compare sums with a tolerance. Changing the maths here would change the hull.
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

        /// <summary>The centre of ring i on the bean's centre line (bent only by bend).</summary>
        public Vec3 RingCentre(int i)
        {
            float s = (float)i / Rings;
            float zBend = Data.Bend * (1f - (2f * s - 1f) * (2f * s - 1f));
            return new Vec3((s - 0.5f) * Data.Length, Data.HalfWidth * Data.HeightRatio * 0.35f + 0.02f, zBend);
        }

        /// <summary>How much of the roof factor (rather than the belly factor) a side takes, from how far its offset
        /// points up on screen (up, the cosine between the offset and the camera's up, -1..1): 1 when it points up
        /// (up ≥ 0.5), 0 when it points down (up ≤ -0.5), a smooth blend around the waist so the hull has no fold.</summary>
        public static float RoofShare(float up)
        {
            float t = Clamp01(up + 0.5f);
            return t * t * (3f - 2f * t);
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

        /// <summary>The bean's vertices as offsets from their ring centres, and the roof share of each side.</summary>
        Vec3[] beanOffset;
        float[] roofShare;

        void BuildHull()
        {
            int n0 = Vertices.Count;
            Tear = new float[(Rings + 1) * (Sides + 1)];
            beanOffset = new Vec3[(Rings + 1) * (Sides + 1)];
            roofShare = new float[(Rings + 1) * (Sides + 1)];
            Roof = new float[Rings + 1];
            Belly = new float[Rings + 1];
            Cap = new float[Rings + 1];
            for (int i = 0; i <= Rings; i++)
            {
                float s = (float)i / Rings;
                Roof[i] = Belly[i] = Cap[i] = 1f;
                Vec3 c = RingCentre(i);
                for (int j = 0; j <= Sides; j++)
                {
                    float a = (float)j / Sides * MathF.PI * 2f;
                    Vec3 v = Bean(s, a);
                    beanOffset[i * (Sides + 1) + j] = v - c;
                    Vertices.Add(v);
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
            PlaceHull();
            // A side's roof share follows where it shows in the painting (up on screen is the roof, down the belly),
            // and a side below its ring centre is belly, so a large roof never pushes the hull through the floor.
            for (int k = 0; k < roofShare.Length; k++)
            {
                float l = beanOffset[k].Length;
                if (l <= 1e-6f) { roofShare[k] = 0.5f; continue; }
                float screen = RoofShare(Vec3.Dot(beanOffset[k], Projection.Up) / l);
                float above = RoofShare(4f * beanOffset[k].Y / l + 0.5f);
                roofShare[k] = Math.Min(screen, above);
            }
            // Where the bean's cross-section turns back on itself (the tear's dent), the sides of the dent share one
            // value on that ring and its DentPad neighbours along the length, so the shaping scales the dent as a
            // whole and never folds it.
            var angle = new float[Sides];
            var dent = new bool[(Rings + 1) * Sides];
            for (int i = 1; i < Rings; i++)
            {
                int k0 = i * (Sides + 1);
                for (int j = 0; j < Sides; j++)
                {
                    float a = MathF.Atan2(beanOffset[k0 + j].Y, beanOffset[k0 + j].Z);
                    if (j > 0)
                    {
                        while (a - angle[j - 1] > MathF.PI) a -= 2f * MathF.PI;
                        while (a - angle[j - 1] < -MathF.PI) a += 2f * MathF.PI;
                    }
                    angle[j] = a;
                }
                for (int j = 1; j < Sides; j++)
                {
                    if (angle[j] >= angle[j - 1]) continue;
                    int e = j;
                    while (e + 1 < Sides && angle[e + 1] < angle[e]) e++;
                    float lowA = angle[e], highA = angle[j - 1];
                    int lo = j - 1, hi = e;
                    while (lo > 0 && angle[lo - 1] >= lowA) lo--;
                    while (hi + 1 < Sides && angle[hi + 1] <= highA) hi++;
                    for (int r = Math.Max(0, i - DentPad); r <= Math.Min(Rings, i + DentPad); r++)
                        for (int q = lo; q <= hi; q++) dent[r * Sides + q] = true;
                    j = hi;
                }
            }
            for (int i = 0; i <= Rings; i++)
            {
                int k0 = i * (Sides + 1);
                for (int j = 0; j < Sides; j++)
                {
                    if (!dent[i * Sides + j]) continue;
                    int hi = j;
                    while (hi + 1 < Sides && dent[i * Sides + hi + 1]) hi++;
                    float sum = 0f;
                    for (int q = j; q <= hi; q++) sum += roofShare[k0 + q];
                    for (int q = j; q <= hi; q++) roofShare[k0 + q] = sum / (hi - j + 1);
                    j = hi;
                }
                roofShare[k0 + Sides] = roofShare[k0];
            }
        }

        /// <summary>Puts every hull vertex at its ring centre plus the bean's offset scaled by the ring's roof and belly factors.</summary>
        void PlaceHull()
        {
            for (int i = 0; i <= Rings; i++)
            {
                Vec3 c = RingCentre(i);
                for (int j = 0; j <= Sides; j++)
                {
                    int k = i * (Sides + 1) + j;
                    float f = Cap[i] * (Belly[i] + (Roof[i] - Belly[i]) * roofShare[k]);
                    Vertices[k] = c + beanOffset[k] * f;
                }
            }
            Projection = new MitoProjection(Data, Vertices.GetRange(0, HullVertexCount));
        }

        /// <summary>
        /// Irons out folds the shaping left: while a hull triangle faces against the summed face normals of its
        /// corners (UnfoldPasses at most), the roof share of its corners becomes the mean of their neighbours on the
        /// ring, and the hull is placed again. In index order, so the same data always gives the same hull.
        /// </summary>
        void Unfold()
        {
            var sum = new Vec3[HullVertexCount];
            var bad = new bool[HullVertexCount];
            for (int pass = 0; pass < UnfoldPasses; pass++)
            {
                Array.Clear(sum, 0, sum.Length);
                Array.Clear(bad, 0, bad.Length);
                for (int t = 0; t < HullTriangleCount * 3; t += 3)
                {
                    int a = BodyTriangles[t], b = BodyTriangles[t + 1], c = BodyTriangles[t + 2];
                    Vec3 f = Vec3.Cross(Vertices[b] - Vertices[a], Vertices[c] - Vertices[a]);
                    sum[a] += f; sum[b] += f; sum[c] += f;
                }
                bool any = false;
                for (int t = 0; t < HullTriangleCount * 3; t += 3)
                {
                    int a = BodyTriangles[t], b = BodyTriangles[t + 1], c = BodyTriangles[t + 2];
                    Vec3 f = Vec3.Cross(Vertices[b] - Vertices[a], Vertices[c] - Vertices[a]);
                    if (f.Length < 1e-9f || Vec3.Dot(f, sum[a].Normalized + sum[b].Normalized + sum[c].Normalized) > 0f) continue;
                    bad[a] = bad[b] = bad[c] = true;
                    any = true;
                }
                if (!any) return;
                var share = (float[])roofShare.Clone();
                for (int k = 0; k < HullVertexCount; k++)
                {
                    if (!bad[k]) continue;
                    int i = k / (Sides + 1), j = k % (Sides + 1) % Sides, k0 = i * (Sides + 1);
                    share[k] = 0.5f * (roofShare[k0 + (j + Sides - 1) % Sides] + roofShare[k0 + (j + 1) % Sides]);
                    if (j == 0) share[k0 + Sides] = share[k];
                }
                for (int i = 0; i <= Rings; i++) share[i * (Sides + 1) + Sides] = share[i * (Sides + 1)];
                roofShare = share;
                PlaceHull();
            }
        }

        /// <summary>Smooth normals of the placed hull, with the seam and the ends welded.</summary>
        void FinishHull()
        {
            int n0 = 0;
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

        // ------------------------------------------------------------------ shaping the hull to the painted outline

        /// <summary>
        /// Fits the roof, belly and end-cap factors to the painted outline in shapePasses passes (the look data) and
        /// returns how many passes ran (0 when the outline has fewer than 3 points). In each pass:
        /// - every inner ring solves the roof and belly factors whose projected reach across the centre line meets
        ///   the outline on the same line (Target, Solve), with its end-cap factor held;
        /// - each ring in the end zones (endCapRings at each end) takes the mean demand of the outline points that
        ///   face along the length towards that end and whose hull edge lies on a ring of the zone (CapDemand) on its
        ///   end-cap factor;
        /// - the factors move a part ShapeRate towards that, are smoothed along the length (hullSmoothRings), scaled
        ///   together so the painting is not stretched (ScaleY = ScaleX), bounded, kept above the floor and from
        ///   stepping (MaxRingStep);
        /// then the hull is placed again and the projection recomputed from it. Arrays only, in index order: the same
        /// data always gives the same hull.
        /// </summary>
        int Shape()
        {
            if (Data.Outline.Count < 3) return 0;
            int passes = Data.ShapePasses;
            var outline = new PaintPoint[Data.Outline.Count];
            for (int k = 0; k < outline.Length; k++) outline[k] = Data.Outline[k].Point;
            var reach = new float[Sides];
            var px = new PaintPoint[HullVertexCount];
            var capLog = new float[Rings + 1];
            var capW = new float[Rings + 1];
            for (int pass = 0; pass < passes; pass++)
            {
                for (int k = 0; k < HullVertexCount; k++) px[k] = Projection.PaintPx(Vertices[k]);
                PaintPoint a0 = Projection.PaintPx(RingCentre(0)), a1 = Projection.PaintPx(RingCentre(Rings));
                float dx = a1.X - a0.X, dy = a1.Y - a0.Y, dl = MathF.Sqrt(dx * dx + dy * dy);
                // the screen direction across the centre line, pointing up in the painting
                float nx = dy / dl, ny = -dx / dl;
                if (ny > 0f) { nx = -nx; ny = -ny; }
                CapDemand(px, capLog, capW);
                for (int i = 1; i < Rings; i++)
                {
                    Vec3 c = RingCentre(i);
                    PaintPoint cp = Projection.PaintPx(c);
                    // each vertex's reach across the line at roof and belly factor 1 (the projection is affine)
                    for (int j = 0; j < Sides; j++)
                    {
                        PaintPoint q = Projection.PaintPx(c + beanOffset[i * (Sides + 1) + j] * Cap[i]);
                        reach[j] = (q.X - cp.X) * nx + (q.Y - cp.Y) * ny;
                    }
                    float r = Roof[i], b = Belly[i];
                    float up = Target(outline, px, i, nx, ny, reach, 1f, r, b);
                    float down = Target(outline, px, i, -nx, -ny, reach, -1f, r, b);
                    for (int it = 0; it < 6; it++)
                    {
                        if (up > 0f) r = Solve(i, reach, 1f, b, up, true);
                        if (down > 0f) b = Solve(i, reach, -1f, r, down, false);
                    }
                    Roof[i] *= MathF.Pow(r / Roof[i], ShapeRate);
                    Belly[i] *= MathF.Pow(b / Belly[i], ShapeRate);
                    if (capW[i] > 0f) Cap[i] *= MathF.Exp(CapRate * capLog[i] / capW[i]);
                }
                Roof[0] = Roof[1]; Roof[Rings] = Roof[Rings - 1];
                Belly[0] = Belly[1]; Belly[Rings] = Belly[Rings - 1];
                Cap[0] = Cap[1]; Cap[Rings] = Cap[Rings - 1];
                Smooth(Roof);
                Smooth(Belly);
                Smooth(Cap);
                // the painting keeps its proportions: all factors together set the hull's projected height
                float kk = MathF.Sqrt(MathF.Sqrt(Projection.ScaleY / Projection.ScaleX));
                for (int i = 0; i <= Rings; i++) { Roof[i] *= kk; Belly[i] *= kk; }
                LimitCap();
                KeepAboveFloor();
                LimitSteps(Roof);
                LimitSteps(Belly);
                PlaceHull();
            }
            return passes;
        }

        /// <summary>
        /// The end-cap demand of this pass: for every outline point that faces along the length towards one end
        /// (TipFacing) and whose hull edge (OutlineEdge, on the line towards the hull box centre) lies on a ring of
        /// that end's zone, the log of the ratio between the point's and the edge's distance from that ring's
        /// projected centre, summed over the zone's rings in the hullSmoothRings window around the edge's ring.
        /// </summary>
        void CapDemand(PaintPoint[] px, float[] capLog, float[] capW)
        {
            Array.Clear(capLog, 0, capLog.Length);
            Array.Clear(capW, 0, capW.Length);
            int zone = Data.EndCapRings, half = Data.HullSmoothRings / 2;
            float cx = 0.5f * (Data.HullLeft + Data.HullRight), cy = 0.5f * (Data.HullTop + Data.HullBottom);
            for (int end = 0; end < 2; end++)
            {
                int tip = end == 0 ? 0 : Rings, inner = end == 0 ? zone : Rings - zone;
                PaintPoint t0 = Projection.PaintPx(RingCentre(tip)), t1 = Projection.PaintPx(RingCentre(inner));
                float ax = t0.X - t1.X, ay = t0.Y - t1.Y, al = MathF.Sqrt(ax * ax + ay * ay);
                if (al < 1e-3f) continue;
                ax /= al; ay /= al;
                foreach (OutlinePoint o in Data.Outline)
                {
                    float ux = cx - o.X, uy = cy - o.Y, ul = MathF.Sqrt(ux * ux + uy * uy);
                    if (ul < 1e-3f) continue;
                    ux /= ul; uy /= ul;
                    if (-(ux * ax + uy * ay) < TipFacing) continue;
                    float t; int vk;
                    if (!OutlineEdge(px, o.X, o.Y, ux, uy, out t, out vk)) continue;
                    int i = vk / (Sides + 1);
                    if (end == 0 ? i >= zone : i <= Rings - zone) continue;
                    PaintPoint c = Projection.PaintPx(RingCentre(i));
                    float ex = o.X + ux * t - c.X, ey = o.Y + uy * t - c.Y, qx = o.X - c.X, qy = o.Y - c.Y;
                    float de = MathF.Sqrt(ex * ex + ey * ey), dp = MathF.Sqrt(qx * qx + qy * qy);
                    if (de < 1f || dp < 1f) continue;
                    float lg = MathF.Log(Math.Max(0.5f, Math.Min(2f, dp / de)));
                    for (int k = Math.Max(0, i - half); k <= Math.Min(Rings, i + half); k++)
                    {
                        if (end == 0 ? k >= zone : k <= Rings - zone) continue;
                        capLog[k] += lg; capW[k] += 1f;
                    }
                }
            }
        }

        /// <summary>The farthest a ring reaches across the line in direction sign (reach at factor 1 per vertex).</summary>
        float Extent(int i, float[] reach, float sign, float r, float b)
        {
            float best = 0f;
            for (int j = 0; j < Sides; j++)
            {
                float d = sign * reach[j] * (b + (r - b) * roofShare[i * (Sides + 1) + j]);
                if (d > best) best = d;
            }
            return best;
        }

        /// <summary>The total roof (or belly) scale at which the ring's extent in direction sign is the target (bisection).</summary>
        float Solve(int i, float[] reach, float sign, float other, float target, bool roof)
        {
            float lo = MinFactor, hi = MaxFactor * MaxFactor;
            for (int it = 0; it < 30; it++)
            {
                float mid = 0.5f * (lo + hi);
                float e = roof ? Extent(i, reach, sign, mid, other) : Extent(i, reach, sign, other, mid);
                if (e < target) lo = mid; else hi = mid;
            }
            return 0.5f * (lo + hi);
        }

        /// <summary>
        /// The outline's reach across the line from the ring's projected centre in direction (nx, ny): the line goes
        /// through the ring's current extreme point on that side and the far crossing with the outline counts. 0 when
        /// the line misses the outline or the outline lies behind the centre.
        /// </summary>
        float Target(PaintPoint[] outline, PaintPoint[] px, int i, float nx, float ny, float[] reach, float sign, float r, float b)
        {
            float best = float.MinValue; int jb = 0;
            for (int j = 0; j < Sides; j++)
            {
                float d = sign * reach[j] * (b + (r - b) * roofShare[i * (Sides + 1) + j]);
                if (d > best) { best = d; jb = j; }
            }
            PaintPoint e = px[i * (Sides + 1) + jb];
            float t;
            if (!FarCrossing(outline, e, nx, ny, out t)) return 0f;
            float target = best + t;
            return target > 0.5f ? target : 0f;
        }

        /// <summary>The largest t at which the line p + t·(nx, ny) crosses the closed outline; false when it does not.</summary>
        static bool FarCrossing(PaintPoint[] outline, PaintPoint p, float nx, float ny, out float t)
        {
            t = float.MinValue;
            for (int k = 0; k < outline.Length; k++)
            {
                PaintPoint a = outline[k], b = outline[(k + 1) % outline.Length];
                float ex = b.X - a.X, ey = b.Y - a.Y;
                float den = nx * ey - ny * ex;
                if (Math.Abs(den) < 1e-9f) continue;
                float wx = a.X - p.X, wy = a.Y - p.Y;
                float tt = (wx * ey - wy * ex) / den;
                float u = (wx * ny - wy * nx) / den;
                if (u < 0f || u > 1f) continue;
                if (tt > t) t = tt;
            }
            return t > float.MinValue;
        }

        /// <summary>
        /// The hull's projected edge on the line from the painting point (x, y) in direction (ux, uy): the smallest t
        /// in -EdgeSearchPx..EdgeSearchPx at which the line enters a projected hull triangle, and the triangle's
        /// vertex nearest that entry. False when the line meets no triangle there.
        /// </summary>
        bool OutlineEdge(PaintPoint[] px, float x, float y, float ux, float uy, out float t, out int vertex)
        {
            t = float.MaxValue; vertex = -1;
            for (int tri = 0; tri < HullTriangleCount * 3; tri += 3)
            {
                int a = BodyTriangles[tri], b = BodyTriangles[tri + 1], c = BodyTriangles[tri + 2];
                float lo = -EdgeSearchPx, hi = EdgeSearchPx;
                if (!Clip(px[a], px[b], px[c], x, y, ux, uy, ref lo, ref hi)) continue;
                if (lo < t)
                {
                    t = lo;
                    float qx = x + ux * lo, qy = y + uy * lo, best = float.MaxValue;
                    foreach (int v in new[] { a, b, c })
                    {
                        float dx = px[v].X - qx, dy = px[v].Y - qy, d = dx * dx + dy * dy;
                        if (d < best) { best = d; vertex = v; }
                    }
                }
            }
            return vertex >= 0;
        }

        /// <summary>Clips the line (x, y) + t·(ux, uy), t in lo..hi, to the 2D triangle a b c; false when nothing is left.</summary>
        static bool Clip(PaintPoint a, PaintPoint b, PaintPoint c, float x, float y, float ux, float uy, ref float lo, ref float hi)
        {
            float area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            if (Math.Abs(area) < 1e-6f) return false;
            float sg = area > 0f ? 1f : -1f;
            return ClipEdge(a, b, x, y, ux, uy, sg, ref lo, ref hi)
                && ClipEdge(b, c, x, y, ux, uy, sg, ref lo, ref hi)
                && ClipEdge(c, a, x, y, ux, uy, sg, ref lo, ref hi);
        }

        static bool ClipEdge(PaintPoint p, PaintPoint q, float x, float y, float ux, float uy, float sg, ref float lo, ref float hi)
        {
            // inside: sg · cross(q - p, point - p) ≥ 0, linear in t: f0 + f1·t
            float ex = q.X - p.X, ey = q.Y - p.Y;
            float f0 = sg * (ex * (y - p.Y) - ey * (x - p.X));
            float f1 = sg * (ex * uy - ey * ux);
            if (Math.Abs(f1) < 1e-9f) return f0 >= 0f;
            float tt = -f0 / f1;
            if (f1 > 0f) lo = Math.Max(lo, tt); else hi = Math.Min(hi, tt);
            return lo <= hi;
        }

        /// <summary>A moving average over hullSmoothRings rings (the window is clamped at the ends).</summary>
        void Smooth(float[] f)
        {
            int half = Data.HullSmoothRings / 2;
            var copy = (float[])f.Clone();
            for (int i = 0; i <= Rings; i++)
            {
                float sum = 0f;
                for (int k = -half; k <= half; k++) sum += copy[Math.Max(0, Math.Min(Rings, i + k))];
                f[i] = sum / (2 * half + 1);
            }
        }

        /// <summary>Lowers factors so neighbouring rings differ by at most MaxRingStep of the larger (a forward and a backward sweep).</summary>
        static void LimitSteps(float[] f)
        {
            float keep = 1f - MaxRingStep;
            for (int i = 1; i < f.Length; i++) f[i] = Math.Min(f[i], f[i - 1] / keep);
            for (int i = f.Length - 2; i >= 0; i--) f[i] = Math.Min(f[i], f[i + 1] / keep);
        }

        /// <summary>
        /// Keeps the end-cap factor exactly 1 outside the endCapRings rings at each end, within MinFactor..MaxFactor
        /// inside them, and within MaxRingStep of its inner neighbour, walking out from the border to the tip.
        /// </summary>
        void LimitCap()
        {
            int zone = Data.EndCapRings;
            float keep = 1f - MaxRingStep;
            for (int i = zone; i <= Rings - zone; i++) Cap[i] = 1f;
            for (int i = zone - 1; i >= 0; i--) Cap[i] = Math.Max(Cap[i + 1] * keep, Math.Min(Cap[i + 1] / keep, Clamp(Cap[i])));
            for (int i = Rings - zone + 1; i <= Rings; i++) Cap[i] = Math.Max(Cap[i - 1] * keep, Math.Min(Cap[i - 1] / keep, Clamp(Cap[i])));
        }

        static float Clamp(float f) { return Math.Max(MinFactor, Math.Min(MaxFactor, f)); }

        /// <summary>Clamps the roof and belly factors to [MinFactor, MaxFactor] and lowers them until no hull vertex lies below the floor (y = 0).</summary>
        void KeepAboveFloor()
        {
            for (int i = 0; i <= Rings; i++)
            {
                Roof[i] = Clamp(Roof[i]);
                Belly[i] = Clamp(Belly[i]);
                float c = RingCentre(i).Y;
                for (int j = 0; j <= Sides; j++)
                {
                    float oy = beanOffset[i * (Sides + 1) + j].Y;
                    if (oy >= 0f) continue;
                    float s = roofShare[i * (Sides + 1) + j], room = 0.995f * c / (-oy * Cap[i]);
                    if (Belly[i] + (Roof[i] - Belly[i]) * s <= room) continue;
                    // lower the belly first, then the roof, until this vertex is on or above the floor
                    if (s < 1f) Belly[i] = Math.Max(MinFactor, (room - Roof[i] * s) / (1f - s));
                    if (Belly[i] + (Roof[i] - Belly[i]) * s > room && s > 0f)
                        Roof[i] = Math.Max(MinFactor, (room - Belly[i] * (1f - s)) / s);
                }
            }
        }

        /// <summary>True when the camera ray through the painting pixel q hits the hull.</summary>
        public bool RayHitsHull(PaintPoint q)
        {
            Vec3 p, n;
            return HitHull(q, out p, out n);
        }

        /// <summary>The front-most hull point under the painting pixel q and its normal; false when the ray misses.</summary>
        public bool RayHitsHull(PaintPoint q, out Vec3 point, out Vec3 normal) { return HitHull(q, out point, out normal); }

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

    /// <summary>
    /// The times of one model build (job 054), measured with the clock the host hands to
    /// <see cref="MitoModel.Build(MitoData, Func{double})"/>: the shaping passes that ran, the time in the shaping,
    /// the whole build (from the bean to the glow fold) and the time per pass. Without a clock every time is 0.
    /// </summary>
    public sealed class BuildTimes
    {
        public readonly int Passes;
        public readonly double ShapeMs, TotalMs;

        public BuildTimes(int passes, double shapeMs, double totalMs)
        {
            Passes = passes;
            ShapeMs = shapeMs > 0.0 ? shapeMs : 0.0;
            TotalMs = totalMs > 0.0 ? totalMs : 0.0;
        }

        /// <summary>ShapeMs / Passes, 0 when no pass ran.</summary>
        public double MsPerPass { get { return Passes > 0 ? ShapeMs / Passes : 0.0; } }

        static string Ms(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }

        /// <summary>The one line the player logs (invariant culture, one decimal).</summary>
        public string Describe()
        {
            return "Cytocoon: mitochondrion model built in " + Ms(TotalMs) + " ms (" + Passes.ToString(CultureInfo.InvariantCulture)
                   + " shaping passes, " + Ms(ShapeMs) + " ms, " + Ms(MsPerPass) + " ms per pass)";
        }
    }
}
