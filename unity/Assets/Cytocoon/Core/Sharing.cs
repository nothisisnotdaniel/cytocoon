using System;

namespace Cytocoon.Core
{
    /// <summary>
    /// The four places of the colony's 2×2 square (job 068): A (0) and B (1) in one row, C (2) and D (3) in the other.
    /// Cell 1 is in A. Cells side by side touch; A–D and B–C are diagonal and don't.
    /// </summary>
    public static class Places
    {
        public const int First = 0;
        public const int Count = 4;
        public const int PairCount = 4;

        static readonly int[] first = { 0, 0, 1, 2 };
        static readonly int[] second = { 1, 2, 3, 3 };

        /// <summary>The touching pairs in their fixed order: A–B, A–C, B–D, C–D.</summary>
        public static int PairFirst(int pair) { return first[pair]; }

        public static int PairSecond(int pair) { return second[pair]; }

        /// <summary>How often the cell at a place can divide in all: cell 1 twice, its first daughter once, the others never.</summary>
        public static int Divisions(int place) { return place == 0 ? 2 : place == 1 ? 1 : 0; }

        /// <summary>Where the daughter of the cell at a place goes, after that cell divided "done" times before: A to B, then to C; B to D.</summary>
        public static int Daughter(int place, int done)
        {
            if (done < 0 || done >= Divisions(place)) throw new ArgumentException("the cell at place " + place + " has no division left");
            return place == 1 ? 3 : done == 0 ? 1 : 2;
        }
    }

    /// <summary>What passes through a touching wall in one step (job 068, rules 13 to 16).</summary>
    public static class Sharing
    {
        /// <summary>All six molecules are shared, in the order of the HUD.</summary>
        public const int Molecules = 6;

        /// <summary>True when a of storage sa is a larger share than b of storage sb.</summary>
        public static bool Fuller(int a, int sa, int b, int sb) { return (long)a * sb > (long)b * sa; }

        /// <summary>
        /// The amount the fuller cell gives, in milli-molecules: the smallest of the rate, its surplus above the keep
        /// level (and above floor), the receiver's free storage, and what makes both equally full, rounded down.
        /// </summary>
        public static int Amount(int giver, int giverStorage, int receiver, int receiverStorage, int rate, int keepPercent, int floor)
        {
            if (!Fuller(giver, giverStorage, receiver, receiverStorage)) return 0;
            long keep = Math.Max((long)giverStorage * keepPercent / 100, floor);
            long equal = ((long)giver * receiverStorage - (long)receiver * giverStorage) / ((long)giverStorage + receiverStorage);
            long amount = Math.Min(Math.Min(rate, giver - keep), Math.Min((long)receiverStorage - receiver, equal));
            return (int)Math.Max(0, amount);
        }
    }
}
