namespace Cytocoon.Core
{
    /// <summary>
    /// The one seeded random source of a run (SplitMix64). Game logic takes every random number from
    /// <see cref="Game.Random"/>; System.Random and UnityEngine.Random are banned in the rules.
    /// Integer-only, so it gives the same numbers on every runtime and machine.
    /// </summary>
    public sealed class Rng
    {
        ulong state;

        public Rng(ulong seed) { state = seed; }

        /// <summary>The whole state; part of the game checksum.</summary>
        public ulong State { get { return state; } set { state = value; } }

        public ulong NextULong()
        {
            unchecked
            {
                state += 0x9E3779B97F4A7C15UL;
                ulong z = state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        /// <summary>A whole number in [0, n).</summary>
        public int Range(int n)
        {
            if (n <= 0) throw new System.ArgumentOutOfRangeException(nameof(n));
            return (int)(NextULong() % (ulong)n);
        }

        /// <summary>True with probability percent / 100.</summary>
        public bool Chance(int percent) { return Range(100) < percent; }
    }
}
