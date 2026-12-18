using System;

namespace Cytocoon.Core
{
    /// <summary>A bot: reads only the <see cref="Observation"/> (what the player sees) and answers with input.</summary>
    public interface IPolicy
    {
        InputFrame Decide(Observation view);
    }

    public static class Policies
    {
        public static readonly string[] Names = { "random", "greedy", "greedy-easy", "greedy-normal", "greedy-hard" };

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
                default: throw new ArgumentException("unknown policy '" + name + "' (" + string.Join(", ", Names) + ")");
            }
        }
    }

    /// <summary>Random valid input: every half second, one of the eight input codes (nothing, a build, or grow).</summary>
    public sealed class RandomPolicy : IPolicy
    {
        public const int DecideFrames = 30;
        readonly Rng rng;

        public RandomPolicy(ulong seed) { rng = new Rng(seed ^ 0x5EEDB07UL); }

        public InputFrame Decide(Observation view)
        {
            if (view.Frame % DecideFrames != 0) return InputFrame.None;
            return InputFrame.Unpack((byte)rng.Range(InputFrame.MaxCode + 1));
        }
    }

    /// <summary>
    /// Grows by the simplest rule, every half second: a lysosome once viruses are in, else fix the first
    /// shortage the info windows show (glucose in below its use by mitochondria and ERs, or amino acids in below
    /// 1.25 times their use, so some are left to build with: a transporter; ATP made below 1.2 times its use: a
    /// mitochondrion), else an ER while the cell waits for lipids and has fewer ERs than ribosomes, else a ribosome
    /// (more proteins). When the room is full it grows the membrane instead, but only while the lipids left would
    /// still pay a division (lipids at least growLipids + divideLipids). It waits until it can afford what it wants.
    /// It reads only the <see cref="Observation"/>.
    /// </summary>
    public sealed class GreedyPolicy : IPolicy
    {
        public const int DecideFrames = 30;

        public InputFrame Decide(Observation v)
        {
            if (v.Frame % DecideFrames != 0) return InputFrame.None;
            Kind want = Want(v);
            if (v.Organelles >= v.Space)
                return v.CanGrow && v.Lipids >= v.GrowCost + v.DivideLipids ? InputFrame.GrowMembrane : InputFrame.None;
            return v.CanBuild(want) ? new InputFrame(want) : InputFrame.None;
        }

        public static Kind Want(Observation v)
        {
            if (v.Viruses > 0 && v.Count(Kind.Lysosome) == 0) return Kind.Lysosome;
            if (v.GlucoseIn < v.GlucoseUse || v.AminoIn * 4 < v.AminoUse * 5) return Kind.Transporter;
            if (v.AtpMade * 10 < v.AtpUse * 12) return Kind.Mitochondrion;
            if (v.WaitingForLipids && v.Count(Kind.Er) < v.Count(Kind.Ribosome)) return Kind.Er;
            return Kind.Ribosome;
        }
    }
}
