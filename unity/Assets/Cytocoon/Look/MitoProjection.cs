using System;
using System.Collections.Generic;

namespace Cytocoon.Look
{
    /// <summary>The fixed isometric game camera (ART.md: it never turns): rotation (35.264°, 45°, 0) as in CellView.Fit.</summary>
    public static class IsoCamera
    {
        public const float PitchDeg = 35.264f, YawDeg = 45f;

        /// <summary>The camera's right, up and forward axes in world space (Unity's Quaternion.Euler(pitch, yaw, 0)).</summary>
        public static readonly Vec3 Right, Up, Forward;

        /// <summary>The light of the painting: from the top left of the screen, in world space.</summary>
        public static readonly Vec3 Light;

        static IsoCamera()
        {
            double p = PitchDeg * Math.PI / 180.0;
            float sp = (float)Math.Sin(p), cp = (float)Math.Cos(p);
            // Euler(pitch, 0, 0) first, then the yaw about y.
            Right = Vec3.RotateY(new Vec3(1f, 0f, 0f), YawDeg);
            Up = Vec3.RotateY(new Vec3(0f, cp, sp), YawDeg);
            Forward = Vec3.RotateY(new Vec3(0f, -sp, cp), YawDeg);
            Light = (Right * -0.6f + Up * 0.8f + Forward * -0.55f).Normalized;
        }
    }

    /// <summary>
    /// Where a point of the proxy mesh lands in the painting. The painting was made from the game camera, so a
    /// point is projected onto the camera's right and up axes and the projected box of the hull is mapped onto the
    /// painted hull box (x and y separately). Everything is computed from object-space positions (the mesh as built,
    /// before the instance's yaw, scale and origin), so every instance, wherever it stands and however large it is,
    /// gets the same paint on the same part of the mesh.
    /// </summary>
    public sealed class MitoProjection
    {
        readonly MitoData data;

        /// <summary>The camera's right and up and forward axes in object space (the painting's yaw undone).</summary>
        public readonly Vec3 Right, Up, Forward;

        /// <summary>The projected box of the hull, in object units.</summary>
        public readonly float MinX, MaxX, MinY, MaxY;

        /// <summary>Painting pixels per object unit along the screen's x and y.</summary>
        public readonly float ScaleX, ScaleY;

        public MitoProjection(MitoData data, IList<Vec3> hull)
        {
            this.data = data;
            Right = Vec3.RotateY(IsoCamera.Right, -data.Yaw);
            Up = Vec3.RotateY(IsoCamera.Up, -data.Yaw);
            Forward = Vec3.RotateY(IsoCamera.Forward, -data.Yaw);
            MinX = MinY = float.MaxValue;
            MaxX = MaxY = float.MinValue;
            foreach (Vec3 v in hull)
            {
                float x = Vec3.Dot(v, Right), y = Vec3.Dot(v, Up);
                MinX = Math.Min(MinX, x); MaxX = Math.Max(MaxX, x);
                MinY = Math.Min(MinY, y); MaxY = Math.Max(MaxY, y);
            }
            ScaleX = (data.HullRight - data.HullLeft) / (MaxX - MinX);
            ScaleY = (data.HullBottom - data.HullTop) / (MaxY - MinY);
        }

        /// <summary>The painting pixel of an object-space point (x to the right, y down).</summary>
        public PaintPoint PaintPx(Vec3 p)
        {
            float x = Vec3.Dot(p, Right), y = Vec3.Dot(p, Up);
            return new PaintPoint(data.HullLeft + (x - MinX) * ScaleX, data.HullBottom - (y - MinY) * ScaleY);
        }

        /// <summary>
        /// The painting pixel of a world point of one instance: its origin, uniform scale and yaw (the same
        /// projection a MitoProjector hands to the shader for that instance).
        /// </summary>
        public PaintPoint PaintPx(Vec3 world, InstancePose pose)
        {
            return PaintPx(Vec3.RotateY((world - pose.Origin) / pose.Scale, -pose.YawDeg));
        }

        /// <summary>The texture coordinate (u to the right, v up, 0..1) of an object-space point.</summary>
        public void PaintUv(Vec3 p, out float u, out float v)
        {
            PaintPoint q = PaintPx(p);
            u = q.X / data.PaintW;
            v = 1f - q.Y / data.PaintH;
        }

        /// <summary>
        /// The projection as two planes for the shader: u = dot(objectPos, U.xyz) + U.w and v = dot(objectPos, V.xyz)
        /// + V.w give the texture coordinate of an object-space position (arrays of 4: x, y, z, w).
        /// </summary>
        public void UvPlanes(out float[] uPlane, out float[] vPlane)
        {
            float ku = ScaleX / data.PaintW, kv = ScaleY / data.PaintH;
            uPlane = new[] { Right.X * ku, Right.Y * ku, Right.Z * ku, (data.HullLeft - MinX * ScaleX) / data.PaintW };
            vPlane = new[] { Up.X * kv, Up.Y * kv, Up.Z * kv, 1f - (data.HullBottom + MinY * ScaleY) / data.PaintH };
        }

        /// <summary>The object-space point at height y whose projection is the painting pixel q.</summary>
        public Vec3 AtHeight(PaintPoint q, float y)
        {
            float sx = (q.X - data.HullLeft) / ScaleX + MinX;
            float sy = (data.HullBottom - q.Y) / ScaleY + MinY;
            // p = sx * Right + sy * Up + t * Forward with p.y = y (Right.y is 0 for a camera without roll).
            float t = (y - sx * Right.Y - sy * Up.Y) / Forward.Y;
            return Right * sx + Up * sy + Forward * t;
        }

        /// <summary>The point on the camera ray through the painting pixel q, at depth t along the camera's forward axis.</summary>
        public Vec3 OnRay(PaintPoint q, float t)
        {
            float sx = (q.X - data.HullLeft) / ScaleX + MinX;
            float sy = (data.HullBottom - q.Y) / ScaleY + MinY;
            return Right * sx + Up * sy + Forward * t;
        }

        /// <summary>
        /// Painting pixels per object unit across a tube whose axis runs from a to b: the half width on screen of a
        /// tube of radius 1 (orthographic, then stretched by ScaleX and ScaleY).
        /// </summary>
        public float AcrossScale(Vec3 a, Vec3 b)
        {
            Vec3 d = b - a;
            float ax = Vec3.Dot(d, Right), ay = Vec3.Dot(d, Up);
            float l = MathF.Sqrt(ax * ax + ay * ay);
            if (l < 1e-6f) return Math.Min(ScaleX, ScaleY);
            ax /= l; ay /= l;
            return ScaleX * ScaleY / MathF.Sqrt(ScaleX * ScaleX * ax * ax + ScaleY * ScaleY * ay * ay);
        }
    }

    /// <summary>Where one mitochondrion stands: its origin (on the floor), its uniform scale and its yaw.</summary>
    public readonly struct InstancePose
    {
        public readonly Vec3 Origin;
        public readonly float Scale, YawDeg;
        public InstancePose(Vec3 origin, float scale, float yawDeg) { Origin = origin; Scale = scale; YawDeg = yawDeg; }

        /// <summary>The world position of an object-space point of this instance.</summary>
        public Vec3 ToWorld(Vec3 p) { return Origin + Vec3.RotateY(p, YawDeg) * Scale; }
    }
}
