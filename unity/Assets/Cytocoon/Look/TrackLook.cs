using System;
using System.Collections.Generic;
using System.Globalization;
using Cytocoon.Core;

namespace Cytocoon.Look
{
    /// <summary>
    /// The look data of tracks, motor proteins and molecules on the move (`data/tracks.txt`, job 067), view only.
    /// "key = value" lines, '#' starts a comment, numbers in the invariant culture. Anything wrong (a malformed line,
    /// an unknown or repeated key, a missing key, a value outside its range, a whole-number tunable that is not whole)
    /// throws a FormatException naming the line or the key; the game then logs one warning and draws plain lines and
    /// dots (<see cref="Fallback"/>).
    /// </summary>
    public sealed class TracksData
    {
        public const string File = "tracks.txt";

        /// <summary>The tunables, with their ranges.</summary>
        public static readonly MitoData.Tunable[] Tunables =
        {
            new MitoData.Tunable("tubeRadius", 0.03f, 0.15f),
            new MitoData.Tunable("strands", 2f, 4f),
            new MitoData.Tunable("twistPerUnit", 0.5f, 6f),
            new MitoData.Tunable("footSpacing", 0.3f, 1.5f),
            new MitoData.Tunable("driftWobble", 0f, 0.4f),
            new MitoData.Tunable("ghostAlpha", 0.15f, 0.6f),
            new MitoData.Tunable("glow", 0.5f, 3f),
        };

        /// <summary>The tunables that must be whole numbers.</summary>
        public static readonly string[] WholeTunables = { "strands" };

        readonly Dictionary<string, float> values = new Dictionary<string, float>(StringComparer.Ordinal);

        public float TubeRadius { get { return values["tubeRadius"]; } }
        public int Strands { get { return (int)values["strands"]; } }
        public float TwistPerUnit { get { return values["twistPerUnit"]; } }
        public float FootSpacing { get { return values["footSpacing"]; } }
        public float DriftWobble { get { return values["driftWobble"]; } }
        public float GhostAlpha { get { return values["ghostAlpha"]; } }
        public float Glow { get { return values["glow"]; } }

        /// <summary>The value of a tunable by its name in the file.</summary>
        public float Get(string key) { return values[key]; }

        TracksData() { }

        /// <summary>The start values of the spec, used when tracks.txt cannot load (the view then draws plain lines and dots).</summary>
        public static TracksData Fallback()
        {
            var d = new TracksData();
            d.values["tubeRadius"] = 0.06f;
            d.values["strands"] = 3f;
            d.values["twistPerUnit"] = 2f;
            d.values["footSpacing"] = 0.6f;
            d.values["driftWobble"] = 0.12f;
            d.values["ghostAlpha"] = 0.35f;
            d.values["glow"] = 1.5f;
            return d;
        }

        static Exception Bad(int line, string what) { return new FormatException(File + " line " + line + ": " + what); }
        static Exception BadKey(string key, string what) { return new FormatException(File + " key '" + key + "': " + what); }

        /// <summary>Parses and checks the whole file. Throws FormatException naming the line or the key.</summary>
        public static TracksData Parse(string text)
        {
            if (text == null) throw new FormatException(File + " is missing");
            var d = new TracksData();
            var known = new Dictionary<string, MitoData.Tunable>(StringComparer.Ordinal);
            foreach (MitoData.Tunable t in Tunables) known[t.Name] = t;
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
                if (!known.ContainsKey(key)) throw Bad(line, "unknown key '" + key + "'");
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
    /// Rule units and world units (job 067): the rules place organelles on a whole-number floor whose 100 units are
    /// one world unit; rule (x, y) is world (x / 100, floor, y / 100). Engine-free, so the .NET host tests it.
    /// </summary>
    public static class RuleSpace
    {
        public const float UnitsPerWorld = 100f;

        /// <summary>The world point of rule spot (x, y) on a floor whose top is at height floor.</summary>
        public static Vec3 World(float x, float y, float floor) { return new Vec3(x / UnitsPerWorld, floor, y / UnitsPerWorld); }

        /// <summary>The rule spot of a world point on the floor, rounded to whole rule units (the only thing an input carries).</summary>
        public static Spot Rule(float worldX, float worldZ)
        {
            return new Spot((int)Math.Round(worldX * UnitsPerWorld, MidpointRounding.AwayFromZero), (int)Math.Round(worldZ * UnitsPerWorld, MidpointRounding.AwayFromZero));
        }

        /// <summary>
        /// Where a ray (origin o, direction d) meets the floor plane at height floor; false when it runs parallel to
        /// the floor or meets it behind its origin.
        /// </summary>
        public static bool OnFloor(Vec3 o, Vec3 d, float floor, out Vec3 hit)
        {
            hit = Vec3.Zero;
            if (Math.Abs(d.Y) < 1e-6f) return false;
            float t = (floor - o.Y) / d.Y;
            if (t < 0f) return false;
            hit = o + d * t;
            return true;
        }
    }

    /// <summary>What lies under the pointer, in rule units (job 067): engine-free, tested in the .NET host.</summary>
    public static class Pick
    {
        /// <summary>The pointer counts as over an organelle within its size plus this many rule units.</summary>
        public const int OrganelleSlack = 15;

        /// <summary>The pointer counts as over a track within this many rule units of its line.</summary>
        public const int TrackSlack = 12;

        /// <summary>The id of the organelle under rule point (x, y): the nearest whose size + 15 contains it; 0 for none.</summary>
        public static int Organelle(Observation v, float x, float y)
        {
            int best = 0;
            double bestD = double.MaxValue;
            foreach (Core.Organelle o in v.OrganelleList())
            {
                double d = Math.Sqrt((o.X - x) * (double)(o.X - x) + (o.Y - y) * (double)(o.Y - y));
                if (d <= v.Size(o.Kind) + OrganelleSlack && d < bestD) { best = o.Id; bestD = d; }
            }
            return best;
        }

        /// <summary>
        /// The place preview of a kind at rule point (x, y): the rules' answer (<see cref="Observation.PlaceCheck"/>)
        /// at the spot rule 2 would use (moved onto the wall for a transporter), where placements still waiting in the
        /// queue count as taken (crowded, with their kind). Only the ones for this view's cell count (job 068).
        /// </summary>
        public static PlaceResult Preview(Observation v, Kind k, int x, int y, IEnumerable<InputFrame> waiting)
        {
            PlaceResult spot = v.SpotCheck(k, x, y), r = v.PlaceCheck(k, x, y);
            r.X = spot.X;
            r.Y = spot.Y;
            if (!r.Allowed || waiting == null) return r;
            foreach (InputFrame w in waiting)
            {
                if (w.Place == Kind.None || w.Cell != v.Number - 1) continue;
                PlaceResult at = v.SpotCheck(w.Place, w.X, w.Y);
                if (Geometry.Distance(r.X, r.Y, at.X, at.Y) < v.Size(k) + v.Size(w.Place) + v.PlaceGap)
                {
                    r.Reason = "crowded";
                    r.Other = w.Place;
                    return r;
                }
            }
            return r;
        }

        /// <summary>The distance from point (px, py) to the segment (ax, ay)-(bx, by).</summary>
        public static double ToSegment(double px, double py, double ax, double ay, double bx, double by)
        {
            double dx = bx - ax, dy = by - ay, len2 = dx * dx + dy * dy;
            double t = len2 <= 0 ? 0 : Math.Max(0, Math.Min(1, ((px - ax) * dx + (py - ay) * dy) / len2));
            double cx = ax + t * dx - px, cy = ay + t * dy - py;
            return Math.Sqrt(cx * cx + cy * cy);
        }

        /// <summary>The track under rule point (x, y): the nearest within 12 of its line. False when there is none.</summary>
        public static bool Track(Observation v, float x, float y, out Track found)
        {
            found = default(Track);
            bool any = false;
            double bestD = double.MaxValue;
            foreach (Track t in v.TrackList())
            {
                Core.Organelle a, b;
                if (!v.Find(t.A, out a) || !v.Find(t.B, out b)) continue;
                double d = ToSegment(x, y, a.X, a.Y, b.X, b.Y);
                if (d <= TrackSlack && d < bestD) { found = t; bestD = d; any = true; }
            }
            return any;
        }
    }

    /// <summary>Where a shipment is drawn (job 067): along its route's hops, in proportion to the steps done.</summary>
    public static class ShipmentPath
    {
        /// <summary>
        /// The hop a share (0..1) of the trip falls on, and the share of that hop done. The hops take their part of
        /// the trip by their steps.
        /// </summary>
        public static int Hop(Route r, double share, out double within)
        {
            int hops = r.OnTrack.Length;
            long total = 0;
            foreach (int s in r.Steps) total += Math.Max(1, s);
            double at = Math.Max(0.0, Math.Min(1.0, share)) * total;
            for (int i = 0; i < hops; i++)
            {
                int s = Math.Max(1, r.Steps[i]);
                if (at <= s || i == hops - 1)
                {
                    within = Math.Max(0.0, Math.Min(1.0, at / s));
                    return i;
                }
                at -= s;
            }
            within = 1.0;
            return hops - 1;
        }

        /// <summary>
        /// The drawn rule point (x, y) of a shipment that has done share (0..1) of its trip. On a track hop it lies on
        /// the hop's line; on a drift hop it wobbles sideways by at most wobble world units, from the shipment's id
        /// and the fixed-step clock only, and the wobble fades out at both ends of the hop.
        /// </summary>
        public static void Position(Route r, double share, int id, double clock, float wobble, out double x, out double y, out bool onTrack)
        {
            double within;
            int i = Hop(r, share, out within);
            double ax = r.X[i], ay = r.Y[i], bx = r.X[i + 1], by = r.Y[i + 1];
            x = ax + (bx - ax) * within;
            y = ay + (by - ay) * within;
            onTrack = r.OnTrack[i];
            if (onTrack) return;
            double dx = bx - ax, dy = by - ay, len = Math.Sqrt(dx * dx + dy * dy);
            if (len <= 0) return;
            double side = Math.Sin(within * Math.PI) * Math.Sin(clock * 1.7 + id * 2.3 + within * 9.0);
            double off = side * wobble * RuleSpace.UnitsPerWorld;
            x += -dy / len * off;
            y += dx / len * off;
        }
    }
}

namespace Cytocoon.Look
{
    /// <summary>
    /// The floor radius of the view's placeholder shapes, world units (job 062's constants, moved here in job 067 so the
    /// .NET host can check them against the rules' sizes): the ribosome at the top of its pulse, the vacuole, the
    /// lysosome (and any other sphere placeholder), the capsule fallback of the mitochondrion, the cylinder fallback of
    /// the transporter, the plum-stack fallback of the ER, the virus cube and the peroxisome's sac (job 070).
    /// </summary>
    public static class Footprints
    {
        public const float Ribosome = 0.22f, Vacuole = 0.475f, Sphere = 0.3f, Capsule = 0.7f, Cylinder = 0.225f, ErFallback = 0.5f, Virus = 0.35f, Peroxisome = 0.3f;
    }
}
