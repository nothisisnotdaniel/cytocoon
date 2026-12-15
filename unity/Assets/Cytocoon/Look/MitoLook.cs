using System;

namespace Cytocoon.Look
{
    /// <summary>
    /// The mitochondrion's look as plain C#: the data, the proxy mesh with its projection, the pose of an
    /// instance and the breathing of its glow fold. View only: nothing here reaches the rules or Game.StateHash,
    /// and nothing here is random or reads a clock; time comes in as the cosmetic clock (Frame + alpha) / 60.
    /// </summary>
    public sealed class MitoLook
    {
        public readonly MitoData Data;
        public readonly MitoModel Model;

        public MitoLook(MitoData data) : this(data, null) { }

        /// <summary>Builds the mesh and times it with the host's clock (milliseconds; null records no times).</summary>
        public MitoLook(MitoData data, Func<double> clockMs)
        {
            Data = data;
            Model = MitoModel.Build(data, clockMs);
        }

        /// <summary>Parses the text of mitochondrion.txt and builds the mesh. Throws FormatException on bad data.</summary>
        public static MitoLook Parse(string text) { return new MitoLook(MitoData.Parse(text)); }

        /// <summary>Like <see cref="Parse(string)"/>, and times the build with the host's clock (milliseconds).</summary>
        public static MitoLook Parse(string text, Func<double> clockMs) { return new MitoLook(MitoData.Parse(text), clockMs); }

        /// <summary>
        /// The yaw of an instance (degrees) at cosmetic time t: always the painting's yaw. The painting is valid for
        /// one view and the camera never turns, so a mitochondrion never turns either (a turn would slide the paint).
        /// </summary>
        public static float Yaw(MitoData data, int id, double t) { return data.Yaw; }

        /// <summary>The pose of an instance standing at (x, y, z) (y is the floor).</summary>
        public static InstancePose Pose(MitoData data, int id, double t, float x, float y, float z)
        {
            return new InstancePose(new Vec3(x, y, z), data.MitoScale, Yaw(data, id, t));
        }

        /// <summary>The breath phase of an organelle (seconds): (id · breathPhaseStepS) mod breathPeriodS.</summary>
        public static double Phase(MitoData data, int id)
        {
            double period = data.BreathPeriodS;
            double p = ((double)id * data.BreathPhaseStepS) % period;
            return p < 0 ? p + period : p;
        }

        /// <summary>
        /// The brightness of the glow fold at cosmetic time t (seconds of game time) for organelle id:
        /// glowBase + breathDepth · ½(1 + sin(2π (t + phase) / breathPeriodS)). A pure function: the same t and id
        /// always give the same value, and it repeats every breathPeriodS (≥ 1 s, so never faster than 1 Hz).
        /// </summary>
        public static float Glow(MitoData data, double t, int id)
        {
            double period = data.BreathPeriodS;
            double x = (t + Phase(data, id)) % period;
            if (x < 0) x += period;
            return (float)(data.GlowBase + data.BreathDepth * 0.5 * (1.0 + Math.Sin(2.0 * Math.PI * x / period)));
        }
    }
}
