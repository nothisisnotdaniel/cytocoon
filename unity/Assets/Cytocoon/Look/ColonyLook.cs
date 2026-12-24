using System;
using System.Collections.Generic;
using System.Globalization;
using Cytocoon.Core;

namespace Cytocoon.Look
{
    /// <summary>
    /// The look data of the colony (`data/colony.txt`, job 068), view only. "key = value" lines, '#' starts a comment,
    /// numbers in the invariant culture. Anything wrong (a malformed line, an unknown or repeated key, a missing key, a
    /// value outside its range, a whole-number tunable that is not whole) throws a FormatException naming the line or
    /// the key; the game then logs one warning and uses <see cref="Fallback"/>.
    /// </summary>
    public sealed class ColonyData
    {
        public const string File = "colony.txt";

        /// <summary>The tunables, with their ranges.</summary>
        public static readonly MitoData.Tunable[] Tunables =
        {
            new MitoData.Tunable("troubleHealthPercent", 10f, 90f),
            new MitoData.Tunable("cameraSize", 6.5f, 12f),
            new MitoData.Tunable("cameraSeconds", 0f, 2f),
            new MitoData.Tunable("divideSeconds", 0f, 5f),
            new MitoData.Tunable("crossingMax", 1f, 24f),
            new MitoData.Tunable("seamTeeth", 4f, 32f),
            new MitoData.Tunable("seamPress", 0f, 0.6f),
            new MitoData.Tunable("endCameraSize", 8f, 16f),
            new MitoData.Tunable("endCameraSeconds", 0f, 5f),
            new MitoData.Tunable("endWindowDelaySeconds", 0f, 5f),
            new MitoData.Tunable("endWindowFadeSeconds", 0f, 3f),
        };

        /// <summary>The tunables that must be whole numbers.</summary>
        public static readonly string[] WholeTunables = { "troubleHealthPercent", "crossingMax", "seamTeeth" };

        readonly Dictionary<string, float> values = new Dictionary<string, float>(StringComparer.Ordinal);

        public int TroubleHealthPercent { get { return (int)values["troubleHealthPercent"]; } }
        public float CameraSize { get { return values["cameraSize"]; } }
        public float CameraSeconds { get { return values["cameraSeconds"]; } }
        public float DivideSeconds { get { return values["divideSeconds"]; } }
        public int CrossingMax { get { return (int)values["crossingMax"]; } }
        // The finale (job 076).
        public int SeamTeeth { get { return (int)values["seamTeeth"]; } }
        public float SeamPress { get { return values["seamPress"]; } }
        public float EndCameraSize { get { return values["endCameraSize"]; } }
        public float EndCameraSeconds { get { return values["endCameraSeconds"]; } }
        public float EndWindowDelaySeconds { get { return values["endWindowDelaySeconds"]; } }
        public float EndWindowFadeSeconds { get { return values["endWindowFadeSeconds"]; } }

        /// <summary>The value of a tunable by its name in the file.</summary>
        public float Get(string key) { return values[key]; }

        ColonyData() { }

        /// <summary>The start values of the spec, used when colony.txt cannot load.</summary>
        public static ColonyData Fallback()
        {
            var d = new ColonyData();
            d.values["troubleHealthPercent"] = 50f;
            d.values["cameraSize"] = 8f;
            d.values["cameraSeconds"] = 0.4f;
            d.values["divideSeconds"] = 2f;
            d.values["crossingMax"] = 8f;
            d.values["seamTeeth"] = 12f;
            d.values["seamPress"] = 0.25f;
            d.values["endCameraSize"] = 11f;
            d.values["endCameraSeconds"] = 2f;
            d.values["endWindowDelaySeconds"] = 1.5f;
            d.values["endWindowFadeSeconds"] = 0.8f;
            return d;
        }

        static Exception Bad(int line, string what) { return new FormatException(File + " line " + line + ": " + what); }
        static Exception BadKey(string key, string what) { return new FormatException(File + " key '" + key + "': " + what); }

        /// <summary>Parses and checks the whole file. Throws FormatException naming the line or the key.</summary>
        public static ColonyData Parse(string text)
        {
            if (text == null) throw new FormatException(File + " is missing");
            var d = new ColonyData();
            var known = new HashSet<string>(StringComparer.Ordinal);
            foreach (MitoData.Tunable t in Tunables) known.Add(t.Name);
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                int line = i + 1;
                string s = lines[i];
                int hash = s.IndexOf('#');
                if (hash >= 0) s = s.Substring(0, hash);
                s = s.Trim();
                if (s.Length == 0) continue;
                int eq = s.IndexOf('=');
                if (eq <= 0) throw Bad(line, "expected 'key = value', got '" + s + "'");
                string key = s.Substring(0, eq).Trim(), val = s.Substring(eq + 1).Trim();
                if (!known.Contains(key)) throw Bad(line, "unknown key '" + key + "'");
                if (d.values.ContainsKey(key)) throw Bad(line, "'" + key + "' is given twice");
                float v;
                if (!float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out v) || float.IsNaN(v) || float.IsInfinity(v))
                    throw Bad(line, "'" + key + "' has '" + val + "', which is not a number");
                d.values[key] = v;
            }
            foreach (MitoData.Tunable t in Tunables)
            {
                float v;
                if (!d.values.TryGetValue(t.Name, out v)) throw BadKey(t.Name, "is missing");
                if (v < t.Min || v > t.Max)
                    throw BadKey(t.Name, "must be " + t.Min.ToString(CultureInfo.InvariantCulture) + ".." + t.Max.ToString(CultureInfo.InvariantCulture) + ", not " + v.ToString(CultureInfo.InvariantCulture));
            }
            foreach (string k in WholeTunables)
                if (d.values[k] != (float)Math.Floor(d.values[k])) throw BadKey(k, "must be a whole number");
            return d;
        }
    }

    /// <summary>
    /// Where the four places of the colony lie in the world (job 068): place A at the origin, B one spacing along +x,
    /// C one along +z, D along both. The spacing is twice the wall's outer radius, so side by side walls touch in one
    /// point, without a gap or an overlap.
    /// </summary>
    public sealed class ColonyPlaces
    {
        /// <summary>The outer radius of a cell's wall, and the distance between the centres of touching cells.</summary>
        public readonly float Outer, Spacing;

        public ColonyPlaces(float outer)
        {
            Outer = outer;
            Spacing = 2f * outer;
        }

        /// <summary>The centre of a place on the floor.</summary>
        public Vec3 Centre(int place) { return new Vec3((place & 1) * Spacing, 0f, (place >> 1) * Spacing); }

        /// <summary>The floor point where the walls of a touching pair meet.</summary>
        public Vec3 Touch(int pair) { return (Centre(Places.PairFirst(pair)) + Centre(Places.PairSecond(pair))) / 2f; }

        /// <summary>The place of the mother of the cell at a place (rule 5: A's daughters go to B and C, B's to D); -1 for A.</summary>
        public static int MotherOf(int place) { return place == 0 ? -1 : place == 3 ? 1 : 0; }

        /// <summary>The index of the cell whose wall goes round a floor point, or -1.</summary>
        public int CellAt(Observation v, float x, float z)
        {
            for (int i = 0; i < v.Cells; i++)
            {
                Vec3 c = Centre(v.Cell(i).Place);
                float dx = x - c.X, dz = z - c.Z;
                if (dx * dx + dz * dz <= Outer * Outer) return i;
            }
            return -1;
        }
    }

    /// <summary>
    /// The camera of the colony (job 068): it looks at the selected cell and glides there in cameraSeconds; with more
    /// than one cell it is far enough out that the centre of every cell stays in the picture. View only, real time.
    /// </summary>
    public sealed class CameraGlide
    {
        /// <summary>The orthographic size (half the picture's height) with one cell.</summary>
        public const float OneCell = 6.5f;
        /// <summary>The free share kept between the outermost centre and the edge of the picture.</summary>
        public const float Margin = 1.08f;

        public float X { get; private set; }
        public float Z { get; private set; }
        public float Size { get; private set; }
        float fromX, fromZ, fromSize, toX, toZ, toSize, time;
        bool placed;

        /// <summary>How far right and up of the picture's middle a floor point lies, for a camera that looks at (cx, cz).</summary>
        public static void OnScreen(float x, float z, float cx, float cz, out float right, out float up)
        {
            var d = new Vec3(x - cx, 0f, z - cz);
            right = Vec3.Dot(d, IsoCamera.Right);
            up = Vec3.Dot(d, IsoCamera.Up);
        }

        /// <summary>The size that shows the centres of all cells from the selected one: cameraSize, or more when the picture needs it.</summary>
        public static float SizeFor(ColonyPlaces places, Observation v, int selected, float aspect, float cameraSize)
        {
            if (v.Cells < 2) return OneCell;
            float need = cameraSize;
            Vec3 c = places.Centre(v.Cell(selected).Place);
            for (int i = 0; i < v.Cells; i++)
            {
                Vec3 p = places.Centre(v.Cell(i).Place);
                float right, up;
                OnScreen(p.X, p.Z, c.X, c.Z, out right, out up);
                need = Math.Max(need, Math.Max(Math.Abs(up), Math.Abs(right) / Math.Max(0.1f, aspect)) * Margin);
            }
            return need;
        }

        /// <summary>Aims at a point and size: a new aim starts a glide from where the camera is; the first aim jumps.</summary>
        public void Aim(float x, float z, float size)
        {
            if (placed && x == toX && z == toZ && size == toSize) return;
            toX = x; toZ = z; toSize = size;
            time = 0f;
            if (!placed) { X = x; Z = z; Size = size; }
            placed = true;
            fromX = X; fromZ = Z; fromSize = Size;
        }

        /// <summary>Moves on by dt seconds of a glide that takes the given seconds; 0 seconds jumps.</summary>
        public void Advance(float dt, float seconds)
        {
            time += Math.Max(0f, dt);
            float t = seconds <= 0f ? 1f : Math.Min(1f, time / seconds);
            float s = t * t * (3f - 2f * t);
            X = fromX + (toX - fromX) * s;
            Z = fromZ + (toZ - fromZ) * s;
            Size = fromSize + (toSize - fromSize) * s;
        }
    }

    /// <summary>
    /// The look of a seam (job 076), view only: rose adhesion teeth that clasp across two touching walls like a zipper,
    /// appearing from both ends of the seam towards its middle, while the two cells press together and the touching
    /// walls flatten into a straight seam. Lengths in world units.
    /// </summary>
    public static class SeamLook
    {
        /// <summary>The share of the wall's outer radius a seam's teeth run along at the least (no press).</summary>
        public const float LeastLength = 0.3f;

        static double Clamp(double f) { return f < 0 ? 0 : f > 1 ? 1 : f; }

        /// <summary>The teeth drawn at a glue fraction: floor(fraction × seamTeeth).</summary>
        public static int Teeth(double fraction, int seamTeeth) { return (int)Math.Floor(Clamp(fraction) * seamTeeth + 1e-9); }

        /// <summary>The slot (0 at one end, seamTeeth − 1 at the other) of the k-th tooth: from both ends towards the middle.</summary>
        public static int Slot(int k, int seamTeeth) { return k % 2 == 0 ? k / 2 : seamTeeth - 1 - k / 2; }

        /// <summary>A slot's offset from the seam's middle along the seam, for a seam of the given length.</summary>
        public static float Offset(int slot, int seamTeeth, float length) { return ((slot + 0.5f) / seamTeeth - 0.5f) * length; }

        /// <summary>How far the two cells of a seam have pressed together: fraction × seamPress.</summary>
        public static float Press(double fraction, float seamPress) { return (float)Clamp(fraction) * seamPress; }

        /// <summary>The distance from a cell's centre to the flat face of a seam pressed by press (each cell gives half).</summary>
        public static float Plane(float outer, float press) { return outer - press / 2f; }

        /// <summary>The length the teeth run along: the flat stretch of a fully pressed seam, or a least length.</summary>
        public static float Length(float outer, float seamPress)
        {
            float plane = Plane(outer, seamPress);
            float chord = 2f * MathF.Sqrt(Math.Max(0f, outer * outer - plane * plane));
            return Math.Max(chord, LeastLength * outer);
        }
    }

    /// <summary>The ending camera (job 076): it frames the whole organism, from the centre of the occupied places.</summary>
    public static class EndCamera
    {
        /// <summary>The centre of the places that hold a cell.</summary>
        public static Vec3 Target(ColonyPlaces places, Observation v)
        {
            if (v.Cells == 0) return places.Centre(0);
            Vec3 sum = new Vec3(0f, 0f, 0f);
            for (int i = 0; i < v.Cells; i++) sum = sum + places.Centre(v.Cell(i).Place);
            return sum / v.Cells;
        }
    }

    /// <summary>
    /// The picture of a birth (job 068): two circles of the wall's size slide apart from the mother's place, joined by a
    /// neck with rounded shoulders that narrows to nothing, a figure eight that parts into two touching cells. Each cell
    /// draws its own half, up to the plane in the middle. View only: the daughter already runs. Lengths in world units.
    /// </summary>
    public static class BirthShape
    {
        /// <summary>The radius of the neck's shoulders at the start of a birth.</summary>
        public const float Shoulder = 1.2f;

        /// <summary>How much of the birth is done (0..1) at an age in fixed steps; 1 when it is over.</summary>
        public static float Done(double age, float divideSeconds)
        {
            double steps = divideSeconds * Core.Game.StepsPerSecond;
            return steps <= 0 || age >= steps ? 1f : (float)Math.Max(0.0, age / steps);
        }

        /// <summary>The distance between the two centres: quick at first, slow where the neck closes.</summary>
        public static float Separation(float done, float spacing)
        {
            return done >= 1f ? spacing : spacing * (1f - MathF.Pow(1f - done, 2.2f));
        }

        /// <summary>The radius of the neck's shoulders.</summary>
        public static float ShoulderAt(float done) { return Shoulder * (1f - done); }

        /// <summary>
        /// Moves a point of a cell's wall or floor edge. The point lies on the circle of radius r (outer is the wall's
        /// outer radius) at an angle from the direction to the other cell, -pi..pi. Beside the neck it stays; the rest
        /// follows the shoulder to the middle plane, where the point at angle 0 ends in the middle of the neck. (along,
        /// across) is the new point from the cell's centre, (outAlong, outAcross) the outward direction there.
        /// </summary>
        public static void Map(float r, float outer, float angle, float separation, float shoulder,
                               out float along, out float across, out float outAlong, out float outAcross)
        {
            float half = separation / 2f, reach = outer + shoulder, cos = MathF.Cos(angle), sin = MathF.Sin(angle);
            along = r * cos;
            across = r * sin;
            outAlong = cos;
            outAcross = sin;
            if (half >= reach) return;
            float edge = MathF.Acos(half / reach), a = Math.Abs(angle);
            if (a >= edge) return;
            float side = angle < 0f ? -1f : 1f;
            if (a < 1e-5f)
            {
                along = half;
                across = 0f;
                outAlong = 1f;
                outAcross = 0f;
                return;
            }
            // the shoulder: a circle that touches this cell from outside, its centre on the middle plane
            float centre = reach * MathF.Sin(edge), radius = reach - r;
            // from the touching point (seen from the shoulder's centre: back along the edge angle) down to the middle plane
            float turn = (MathF.PI / 2f - edge) * (1f - a / edge);
            float dirAlong = -MathF.Cos(edge) * MathF.Cos(turn) + MathF.Sin(edge) * MathF.Sin(turn);
            float dirAcross = -MathF.Sin(edge) * MathF.Cos(turn) - MathF.Cos(edge) * MathF.Sin(turn);
            along = half + dirAlong * radius;
            across = side * (centre + dirAcross * radius);
            outAlong = -dirAlong;
            outAcross = -dirAcross * side;
        }

        /// <summary>Half the width of the opening between the two halves, at the wall's outer face.</summary>
        public static float Neck(float outer, float separation, float shoulder)
        {
            float half = separation / 2f, reach = outer + shoulder;
            return half >= reach ? 0f : Math.Max(0f, MathF.Sqrt(reach * reach - half * half) - shoulder);
        }

        /// <summary>The size of the daughter's organelles: they grow in over the second half of the birth.</summary>
        public static float Inside(float done)
        {
            float t = Math.Max(0f, Math.Min(1f, done * 2f - 1f));
            return t * t * (3f - 2f * t);
        }
    }

    /// <summary>
    /// What passes between touching cells, for the eye (job 068): the rules share a little in many small steps, so a
    /// molecule counts as passing for a short while after it last did. View only.
    /// </summary>
    public sealed class CrossingFlow
    {
        /// <summary>Steps a molecule still counts as passing after it last passed.</summary>
        public const int HoldFrames = 20;
        /// <summary>Molecules drawn per kind that passes, while the most per pair allows it.</summary>
        public const int PerKind = 2;
        /// <summary>Crossings per second.</summary>
        public const double Speed = 0.7;

        /// <summary>One molecule on its way: its kind, its direction, and how far it is (0..1).</summary>
        public struct Dot
        {
            public Molecule Molecule;
            /// <summary>True from the pair's first place to its second.</summary>
            public bool Forward;
            public float Share;
        }

        readonly int[] last = new int[Places.PairCount * Sharing.Molecules];
        readonly bool[] forward = new bool[Places.PairCount * Sharing.Molecules];
        readonly Molecule[] kinds = new Molecule[Sharing.Molecules];
        int frame;

        public CrossingFlow() { for (int i = 0; i < last.Length; i++) last[i] = int.MinValue; }

        /// <summary>Looks at what passed in the last step.</summary>
        public void Sample(Observation v)
        {
            frame = v.Frame;
            for (int p = 0; p < Places.PairCount; p++)
                foreach (Molecule m in Molecules.All)
                {
                    int amount = v.Passed(p, m), i = p * Sharing.Molecules + (int)m;
                    if (amount == 0) continue;
                    last[i] = frame;
                    forward[i] = amount > 0;
                }
        }

        /// <summary>True while a molecule passes between a pair; then with its direction.</summary>
        public bool Passing(int pair, Molecule m, out bool towardsSecond)
        {
            int i = pair * Sharing.Molecules + (int)m;
            towardsSecond = forward[i];
            return last[i] != int.MinValue && frame - last[i] <= HoldFrames;
        }

        /// <summary>
        /// The molecules to draw for a pair at a time in seconds: none when nothing passes, never more than max. When
        /// more kinds pass than max, they take turns.
        /// </summary>
        public int Dots(int pair, double clock, int max, Dot[] into)
        {
            int passing = 0;
            foreach (Molecule m in Molecules.All)
            {
                bool to;
                if (Passing(pair, m, out to)) kinds[passing++] = m;
            }
            int n = Math.Min(Math.Min(max, passing * PerKind), into.Length);
            for (int i = 0; i < n; i++)
            {
                double at = clock * Speed + (double)i / n;
                long trip = (long)Math.Floor(at);
                Molecule m = kinds[(int)(n < passing ? (i + trip * n) % passing : i % passing)];
                into[i].Molecule = m;
                into[i].Forward = forward[pair * Sharing.Molecules + (int)m];
                into[i].Share = (float)(at - trip);
            }
            return n;
        }
    }
}
