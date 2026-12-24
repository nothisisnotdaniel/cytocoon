using Cytocoon.Core;

namespace Cytocoon.Look
{
    /// <summary>
    /// The scripted run of the `organelles` shots (job 071), engine-free so the .NET host can check that it gets there:
    /// a normal game, seed 1, that in cell 1 reads the vacuole and lysosome genes and builds one of each at its auto
    /// spot. It reads only the observation and gives only inputs, as a bot does.
    /// </summary>
    public static class OrganelleShot
    {
        /// <summary>The seed of the run, and the most steps it may take (30 minutes of game time).</summary>
        public const ulong Seed = 1;
        public const int MaxSteps = 108000;

        /// <summary>
        /// The input of a step: the first of these whose condition holds in cell 1, else none. 1. the vacuole gene
        /// (code 8) when the vacuole is locked and the nucleus reads no gene; 2. the lysosome gene (code 9) on the same
        /// condition; 3. build a vacuole (code 4) when it is unlocked, the cell has none (built or building) and
        /// CanBuild holds; 4. build a lysosome (code 5) on the same conditions.
        /// </summary>
        public static InputFrame Next(Observation v)
        {
            if (!v.Unlocked(Kind.Vacuole) && v.Reading == Kind.None) return InputFrame.PickGene(Kind.Vacuole);
            if (!v.Unlocked(Kind.Lysosome) && v.Reading == Kind.None) return InputFrame.PickGene(Kind.Lysosome);
            if (v.Unlocked(Kind.Vacuole) && v.Count(Kind.Vacuole) == 0 && v.CanBuild(Kind.Vacuole)) return new InputFrame(Kind.Vacuole);
            if (v.Unlocked(Kind.Lysosome) && v.Count(Kind.Lysosome) == 0 && v.CanBuild(Kind.Lysosome)) return new InputFrame(Kind.Lysosome);
            return InputFrame.None;
        }

        /// <summary>The step of the shots: cell 1 has a built ribosome, a built vacuole and a built lysosome.</summary>
        public static bool Reached(Observation v)
        {
            return v.Built(Kind.Ribosome) > 0 && v.Built(Kind.Vacuole) > 0 && v.Built(Kind.Lysosome) > 0;
        }
    }
}
