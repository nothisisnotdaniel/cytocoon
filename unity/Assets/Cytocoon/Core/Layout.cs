using System;

namespace Cytocoon.Core
{
    /// <summary>
    /// A cytoskeleton track (job 067): a straight line between the spots of two organelles. Length is the whole-number
    /// distance between the spots (rule units), Cost the whole amino acids it was laid for.
    /// </summary>
    public struct Track
    {
        public int A, B, Length, Cost;

        public Track(int a, int b, int length, int cost) { A = a; B = b; Length = length; Cost = cost; }

        /// <summary>True when the track joins these two ids, in either order.</summary>
        public bool Joins(int a, int b) { return (A == a && B == b) || (A == b && B == a); }
    }

    /// <summary>
    /// The way molecules take from a supplier to a consumer (job 067): the points it passes (rule units; the first is
    /// the supplier, or the cell's centre when there is none, the last the consumer), whether each hop runs on a
    /// track, and the steps of each hop. A route never changes once made; a shipment keeps the route it left on.
    /// </summary>
    public sealed class Route
    {
        public readonly int[] X, Y;
        /// <summary>Per hop (one fewer than points): true on a track, false for drift.</summary>
        public readonly bool[] OnTrack;
        /// <summary>Per hop: its steps, before the trip is capped at tripMaxFrames.</summary>
        public readonly int[] Steps;
        /// <summary>The supplier's id, or 0 for none (the trip then starts at the centre).</summary>
        public readonly int From;
        /// <summary>The trip of rule 11: min(tripMaxFrames, the way's steps), at least 1.</summary>
        public readonly int Trip;

        public Route(int from, int[] x, int[] y, bool[] onTrack, int[] steps, int trip)
        {
            From = from; X = x; Y = y; OnTrack = onTrack; Steps = steps; Trip = trip;
        }

        /// <summary>True when any hop runs on a track.</summary>
        public bool HasTrack
        {
            get
            {
                foreach (bool t in OnTrack) if (t) return true;
                return false;
            }
        }
    }

    /// <summary>Molecules on their way from a supplier to a consumer's stock (job 067).</summary>
    public struct Shipment
    {
        public int Id;
        /// <summary>The consumer's id.</summary>
        public int To;
        public Molecule Molecule;
        /// <summary>Milli-molecules.</summary>
        public int Amount;
        /// <summary>Steps done of the route's trip.</summary>
        public int Done;
        public Route Route;

        /// <summary>The trip's steps.</summary>
        public int Steps { get { return Route.Trip; } }
    }

    /// <summary>A spot on the cell floor, rule units from the centre.</summary>
    public struct Spot
    {
        public int X, Y;

        public Spot(int x, int y) { X = x; Y = y; }
    }

    /// <summary>The answer of the place check of rule 2: allowed or the reason, and the spot it would use.</summary>
    public struct PlaceResult
    {
        /// <summary>Null when allowed, else the reason id: locked, no-room, short-atp, short-amino, not-wall, nucleus, wall, crowded, no-spot.</summary>
        public string Reason;
        /// <summary>For crowded: the kind of the organelle in the way.</summary>
        public Kind Other;
        /// <summary>The spot it would stand at (a transporter's is moved onto the wall).</summary>
        public int X, Y;

        public bool Allowed { get { return Reason == null; } }

        /// <summary>The detail of a place-blocked event: "&lt;kind id&gt; &lt;reason&gt;", plus the other kind for crowded.</summary>
        public string Detail(Kind k)
        {
            return Kinds.Id(k) + " " + Reason + (Reason == "crowded" ? " " + Kinds.Id(Other) : "");
        }
    }

    /// <summary>Whole-number geometry of the cell floor (job 067): no floats in the rules.</summary>
    public static class Geometry
    {
        /// <summary>cos of 0°, 15°, ... 345°, × 1000, rounded.</summary>
        public static readonly int[] Cos24 = { 1000, 966, 866, 707, 500, 259, 0, -259, -500, -707, -866, -966, -1000, -966, -866, -707, -500, -259, 0, 259, 500, 707, 866, 966 };

        /// <summary>sin of step a (× 15°), × 1000.</summary>
        public static int Sin24(int a) { return Cos24[(a + 18) % 24]; }

        /// <summary>The angle step (× 15°) of candidate n of rule 5: n × 7 mod 24.</summary>
        public static int CandidateAngle(int n) { return n * 7 % 24; }

        /// <summary>The whole-number square root, rounded down.</summary>
        public static long ISqrt(long v)
        {
            if (v <= 0) return 0;
            long r = (long)Math.Sqrt(v);
            while (r * r > v) r--;
            while ((r + 1) * (r + 1) <= v) r++;
            return r;
        }

        /// <summary>The whole-number distance between two points, rounded down.</summary>
        public static int Distance(int ax, int ay, int bx, int by)
        {
            long dx = ax - bx, dy = ay - by;
            return (int)ISqrt(dx * dx + dy * dy);
        }

        /// <summary>True when the segment from a to b passes closer than r to the centre (0, 0).</summary>
        public static bool PassesWithin(int ax, int ay, int bx, int by, int r)
        {
            long dx = bx - ax, dy = by - ay;
            long dd = dx * dx + dy * dy;
            long rr = (long)r * r;
            long t = -(ax * dx + ay * dy);
            if (dd == 0 || t <= 0) return (long)ax * ax + (long)ay * ay < rr;
            if (t >= dd) return (long)bx * bx + (long)by * by < rr;
            long cross = ax * dy - ay * dx;
            return cross * cross < rr * dd;
        }

        /// <summary>ceil(length × framesPerUnit / 100): the steps of a hop.</summary>
        public static int HopSteps(int length, int framesPerUnit) { return (int)(((long)length * framesPerUnit + 99) / 100); }
    }
}
