using System;
using System.Collections.Generic;

namespace Cytocoon.Core
{
    /// <summary>A bot: reads only the <see cref="Observation"/> (what the player sees) and answers with input.</summary>
    public interface IPolicy
    {
        InputFrame Decide(Observation view);
    }

    public static class Policies
    {
        public static readonly string[] Names = { "random", "greedy", "greedy-easy", "greedy-normal", "greedy-hard", "drift", "drift-easy", "drift-normal", "drift-hard" };

        /// <summary>
        /// "random" and "greedy" play normal; "greedy-easy", "greedy-normal", "greedy-hard" (and "random-easy" and
        /// so on) pick the difficulty. A bot's own choices come from its own Rng, seeded from the run seed, so the
        /// game's random source is untouched and a recorded run replays exactly.
        /// </summary>
        public static IPolicy Create(string name, ulong seed, out Difficulty difficulty)
        {
            string kind = name;
            difficulty = Difficulty.Normal;
            int dash = name.IndexOf('-');
            if (dash > 0)
            {
                kind = name.Substring(0, dash);
                difficulty = Tuning.ParseDifficulty(name.Substring(dash + 1));
            }
            switch (kind)
            {
                case "random": return new RandomPolicy(seed);
                case "greedy": return new GreedyPolicy();
                case "drift": return new GreedyPolicy(true);
                default: throw new ArgumentException("unknown policy '" + name + "' (" + string.Join(", ", Names) + ")");
            }
        }
    }

    /// <summary>
    /// Random input: every half second one of fifteen choices from its own Rng: one of the twelve one-byte codes 0 to 9,
    /// 13 and 14 (nothing, an auto build, grow, a gene pick; job 070), a place of a random kind at a random spot in the square ±400, a track between
    /// two random organelles of the list, or the removal of a random track (nothing when there is none), in one of the
    /// cells there are (job 068).
    /// </summary>
    public sealed class RandomPolicy : IPolicy
    {
        public const int DecideFrames = 30;
        /// <summary>Half the side of the square random places land in, rule units.</summary>
        public const int PlaceRange = 400;
        readonly Rng rng;

        public RandomPolicy(ulong seed) { rng = new Rng(seed ^ 0x5EEDB07UL); }

        public InputFrame Decide(Observation first)
        {
            if (first.Frame % DecideFrames != 0) return InputFrame.None;
            int cell = first.Cells > 1 ? rng.Range(first.Cells) : 0;   // one cell needs no draw
            return Choose(first.Cell(cell)).In(cell);
        }

        InputFrame Choose(Observation view)
        {
            int choice = rng.Range(InputFrame.LastCode + 1);
            if (choice <= InputFrame.MaxCode || choice >= InputFrame.PeroxisomeCode) return InputFrame.Unpack((ulong)choice);
            if (choice == InputFrame.PlaceCode)
            {
                Kind k = Kinds.All[rng.Range(Kinds.Count)];
                int x = rng.Range(2 * PlaceRange + 1) - PlaceRange;
                int y = rng.Range(2 * PlaceRange + 1) - PlaceRange;
                return InputFrame.PlaceAt(k, x, y);
            }
            if (choice == InputFrame.TrackCode)
            {
                var ids = new List<int>();
                foreach (Organelle o in view.OrganelleList()) ids.Add(o.Id);
                int a = ids[rng.Range(ids.Count)], b = ids[rng.Range(ids.Count)];
                return InputFrame.LayTrack(a, b);
            }
            var tracks = new List<Track>(view.TrackList());
            if (tracks.Count == 0) return InputFrame.None;
            Track t = tracks[rng.Range(tracks.Count)];
            return InputFrame.RemoveTrack(t.A, t.B);
        }
    }

    /// <summary>
    /// A policy with a script (the runner's record --script): at the listed frames the scripted input replaces the
    /// inner policy's; the inner policy still decides on every frame, so its own Rng runs as without the script.
    /// </summary>
    public sealed class ScriptedPolicy : IPolicy
    {
        readonly IPolicy inner;
        readonly SortedDictionary<int, InputFrame> script;

        public ScriptedPolicy(IPolicy inner, SortedDictionary<int, InputFrame> script) { this.inner = inner; this.script = script; }

        public InputFrame Decide(Observation view)
        {
            InputFrame own = inner.Decide(view);
            InputFrame f;
            return script.TryGetValue(view.Frame, out f) ? f : own;
        }

        /// <summary>Parses "frame:hex,frame:hex,..." (hex: the 64-bit packed input); throws FormatException.</summary>
        public static SortedDictionary<int, InputFrame> Parse(string text)
        {
            var d = new SortedDictionary<int, InputFrame>();
            foreach (string part in text.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int colon = part.IndexOf(':');
                if (colon < 1) throw new FormatException("script: expected frame:hex, got '" + part + "'");
                int frame = int.Parse(part.Substring(0, colon).Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture);
                ulong p = ulong.Parse(part.Substring(colon + 1).Trim(), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture);
                if (d.ContainsKey(frame)) throw new FormatException("script: frame " + frame + " twice");
                d[frame] = InputFrame.Unpack(p);
            }
            return d;
        }
    }

    /// <summary>
    /// Grows by the simplest rule, every half second. First a gene (jobs 066 and 070), each only while that gene is
    /// locked and the nucleus reads no gene, in this order: the lysosome gene when viruses are in; the peroxisome gene
    /// when a toxin spell is coming or seeping or the cell holds toxins; the lysosome gene when the nucleus is idle
    /// (the DNA copy is full); the peroxisome gene when the nucleus is idle. It never picks the vacuole gene, because
    /// it never builds vacuoles. Else it builds: a lysosome once viruses are in (only while the lysosome is unlocked),
    /// else a peroxisome when the cell has none, it is unlocked, and a spell is coming or seeping or the cell holds at
    /// least toxinSlowFrom toxins (job 070; at the spot nearest a transporter; while such a spell is on and the peroxisome
    /// gene is read or being read, it builds nothing else that would leave less ATP or amino acids than a peroxisome
    /// costs), else fix the first
    /// shortage the info windows show (glucose in below its use by mitochondria and ERs, or amino acids in below
    /// 1.25 times their use, so some are left to build with: a transporter; ATP made below 1.2 times its use: a
    /// mitochondrion), else an ER while the cell waits for lipids and has fewer ERs than ribosomes, else a ribosome
    /// (more proteins). When the room is full it grows the membrane instead, but only while the lipids left would
    /// still pay a division (lipids at least growLipids + divideLipids). It waits until it can afford what it wants.
    /// Where (job 067, rule 19): it places the build at the candidate spot of rule 5 that PlaceCheck allows and that is
    /// nearest its supplier (a mitochondrion: the nearest transporter; a ribosome or an ER: the sum of the distances
    /// to the nearest transporter and the nearest mitochondrion; a transporter: the first free candidate). Whenever
    /// it wants a ribosome or an ER, and whenever it can neither build nor grow, it lays one track per decision: to the first consumer below 100 % supply, from the supplier of its slowest input, when that track
    /// is allowed and amino acids cover it and a ribosome.
    /// The drift variant (job 067) builds at auto spots (input codes 1 to 6 and 13) and never lays a track.
    /// In a colony (job 068) it decides for one cell per half second, in order of number and round again. A cell that
    /// finished dividing gets no more ribosomes: it only keeps what it supplies and its defence going.
    /// It reads only the <see cref="Observation"/>.
    /// </summary>
    public sealed class GreedyPolicy : IPolicy
    {
        public const int DecideFrames = 30;
        /// <summary>True for the drift policy: auto spots only, no tracks.</summary>
        public readonly bool Drift;

        public GreedyPolicy(bool drift = false) { Drift = drift; }

        public InputFrame Decide(Observation first)
        {
            if (first.Frame % DecideFrames != 0) return InputFrame.None;
            int cell = first.Frame / DecideFrames % first.Cells;
            return Choose(first.Cell(cell)).In(cell);
        }

        InputFrame Choose(Observation v)
        {
            Kind gene = Gene(v);
            if (gene != Kind.None) return InputFrame.PickGene(gene);
            Kind want = Want(v);
            if (want != Kind.None && SavesFor(v, want)) want = Kind.None;
            if (want == Kind.None) return Drift ? InputFrame.None : TrackToSlowest(v);
            if (!Drift && (want == Kind.Ribosome || want == Kind.Er))
            {
                InputFrame track = TrackToSlowest(v);
                if (track.IsTrack) return track;
            }
            if (v.Organelles >= v.Space)
            {
                if (v.CanGrow && v.Lipids >= v.GrowCost + v.DivideLipids) return InputFrame.GrowMembrane;
                return Drift ? InputFrame.None : TrackToSlowest(v);
            }
            if (Drift) return v.CanBuild(want) ? new InputFrame(want) : InputFrame.None;
            Spot s;
            if (v.CanBuild(want) && BestSpot(v, want, out s)) return InputFrame.PlaceAt(want, s.X, s.Y);
            return TrackToSlowest(v);   // nothing to build this decision: a track instead, when one is allowed
        }

        /// <summary>The gene greedy picks now (the four rules of the class summary, in order), or None.</summary>
        public static Kind Gene(Observation v)
        {
            if (v.Reading != Kind.None) return Kind.None;
            bool lysosome = !v.Unlocked(Kind.Lysosome), peroxisome = !v.Unlocked(Kind.Peroxisome);
            if (lysosome && v.Viruses > 0) return Kind.Lysosome;
            if (peroxisome && (Toxic(v) || v.MilliToxins > 0)) return Kind.Peroxisome;
            if (lysosome && v.NucleusIdle) return Kind.Lysosome;
            if (peroxisome && v.NucleusIdle) return Kind.Peroxisome;
            return Kind.None;
        }

        /// <summary>
        /// True when building want now would leave too little ATP or amino acids for the peroxisome the cell still
        /// lacks while a spell is coming or seeping and its gene is read or being read (job 070): greedy saves for it.
        /// </summary>
        static bool SavesFor(Observation v, Kind want)
        {
            if (want == Kind.Peroxisome || !Toxic(v) || v.Count(Kind.Peroxisome) > 0) return false;
            if (v.Reading != Kind.Peroxisome && !v.Unlocked(Kind.Peroxisome)) return false;
            return v.Atp - v.CostAtp(want) < v.CostAtp(Kind.Peroxisome) || v.Amino - v.CostAmino(want) < v.CostAmino(Kind.Peroxisome);
        }

        /// <summary>True while a toxin spell is coming or seeping.</summary>
        static bool Toxic(Observation v) { return v.ToxinPhase != ToxinPhase.Clear; }

        public static Kind Want(Observation v)
        {
            if (v.Viruses > 0 && v.Count(Kind.Lysosome) == 0 && v.Unlocked(Kind.Lysosome)) return Kind.Lysosome;
            if (v.Count(Kind.Peroxisome) == 0 && v.Unlocked(Kind.Peroxisome) && (Toxic(v) || v.Toxins >= v.ToxinSlowFrom)) return Kind.Peroxisome;
            if (v.GlucoseIn < v.GlucoseUse || v.AminoIn * 4 < v.AminoUse * 5) return Kind.Transporter;
            if (v.AtpMade * 10 < v.AtpUse * 12) return Kind.Mitochondrion;
            if (v.WaitingForLipids && v.Count(Kind.Er) < v.Count(Kind.Ribosome)) return Kind.Er;
            return v.Finished && !v.CellGluing ? Kind.None : Kind.Ribosome;   // job 076: a gluing cell needs ribosomes
        }

        /// <summary>
        /// The track of rule 19: to the first consumer in list order with supply below 100 % whose track is allowed,
        /// from the supplier on the route of its slowest input (a consumer whose track the rules refuse, for example
        /// across the nucleus, is passed over); None when there is no such consumer or amino acids are short of the
        /// track's cost plus a ribosome's.
        /// </summary>
        public static InputFrame TrackToSlowest(Observation v)
        {
            foreach (Organelle o in v.OrganelleList())
            {
                if (v.Finished && !v.CellGluing && o.Kind == Kind.Ribosome) continue;   // it rests
                if (v.Inputs(o.Kind).Length == 0 || v.Supply(o.Id) >= 100) continue;
                Route slowest = null;
                foreach (Molecule m in v.Inputs(o.Kind))
                {
                    Route r = v.RouteTo(o.Id, m);
                    if (slowest == null || r.Trip > slowest.Trip) slowest = r;
                }
                if (slowest.From == 0) continue;
                int length, cost;
                if (v.TrackCheck(slowest.From, o.Id, out length, out cost) != null) continue;
                if (v.Amino < cost + v.CostAmino(Kind.Ribosome)) return InputFrame.None;
                return InputFrame.LayTrack(slowest.From, o.Id);
            }
            return InputFrame.None;
        }

        /// <summary>Rule 19's spot for a kind: the allowed candidate nearest its suppliers (ties: the earlier candidate).</summary>
        public static bool BestSpot(Observation v, Kind k, out Spot best)
        {
            best = new Spot();
            long bestD = long.MaxValue;
            foreach (Spot c in v.Candidates(k))
            {
                PlaceResult r = v.PlaceCheck(k, c.X, c.Y);
                if (!r.Allowed) continue;
                if (k == Kind.Transporter) { best = new Spot(r.X, r.Y); return true; }
                long d = Nearness(v, k, r.X, r.Y);
                if (d < bestD) { bestD = d; best = new Spot(r.X, r.Y); }
            }
            return bestD != long.MaxValue;
        }

        /// <summary>The distance to the nearest transporter, plus for a ribosome or an ER the distance to the nearest mitochondrion.</summary>
        static long Nearness(Observation v, Kind k, int x, int y)
        {
            long d = Nearest(v, Kind.Transporter, x, y);
            if (k == Kind.Ribosome || k == Kind.Er) d += Nearest(v, Kind.Mitochondrion, x, y);
            return d;
        }

        static long Nearest(Observation v, Kind of, int x, int y)
        {
            long best = 0;
            bool any = false;
            foreach (Organelle o in v.OrganelleList())
            {
                if (o.Kind != of) continue;
                long d = Geometry.Distance(x, y, o.X, o.Y);
                if (!any || d < best) { best = d; any = true; }
            }
            return best;
        }
    }
}
