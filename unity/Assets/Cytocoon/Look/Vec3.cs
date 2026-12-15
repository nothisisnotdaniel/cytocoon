using System;

namespace Cytocoon.Look
{
    /// <summary>A plain 3D vector in Unity's axes (y up, left-handed), so the look's math needs no engine.</summary>
    public readonly struct Vec3
    {
        public readonly float X, Y, Z;

        public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }

        public static readonly Vec3 Zero = new Vec3(0f, 0f, 0f);
        public static readonly Vec3 UnitX = new Vec3(1f, 0f, 0f);
        public static readonly Vec3 UnitY = new Vec3(0f, 1f, 0f);

        public static Vec3 operator +(Vec3 a, Vec3 b) { return new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static Vec3 operator -(Vec3 a, Vec3 b) { return new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static Vec3 operator -(Vec3 a) { return new Vec3(-a.X, -a.Y, -a.Z); }
        public static Vec3 operator *(Vec3 a, float k) { return new Vec3(a.X * k, a.Y * k, a.Z * k); }
        public static Vec3 operator *(float k, Vec3 a) { return a * k; }
        public static Vec3 operator /(Vec3 a, float k) { return new Vec3(a.X / k, a.Y / k, a.Z / k); }

        public static float Dot(Vec3 a, Vec3 b) { return a.X * b.X + a.Y * b.Y + a.Z * b.Z; }

        public static Vec3 Cross(Vec3 a, Vec3 b)
        {
            return new Vec3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        }

        public float Length { get { return MathF.Sqrt(X * X + Y * Y + Z * Z); } }

        public Vec3 Normalized
        {
            get
            {
                float l = Length;
                return l > 1e-12f ? this / l : Zero;
            }
        }

        /// <summary>Turns v about the y axis by deg degrees, as Unity's Quaternion.Euler(0, deg, 0) does.</summary>
        public static Vec3 RotateY(Vec3 v, float deg)
        {
            double a = deg * Math.PI / 180.0;
            float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
            return new Vec3(v.X * c + v.Z * s, v.Y, -v.X * s + v.Z * c);
        }

        public override string ToString()
        {
            return "(" + X.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + ", "
                   + Y.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + ", "
                   + Z.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + ")";
        }
    }

    /// <summary>A point in the painting, in painting pixels (x to the right, y down).</summary>
    public readonly struct PaintPoint
    {
        public readonly float X, Y;
        public PaintPoint(float x, float y) { X = x; Y = y; }
        public float DistanceTo(PaintPoint o) { float dx = X - o.X, dy = Y - o.Y; return MathF.Sqrt(dx * dx + dy * dy); }
        public override string ToString()
        {
            return "(" + X.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + ", " + Y.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + ")";
        }
    }
}
