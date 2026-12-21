using System;
using Cytocoon.Core;

namespace Cytocoon.Look
{
    /// <summary>What the colony strip says about a cell (job 068), the first that applies in this order.</summary>
    public enum CellState { None, LowHealth, Virus, Starving, NeedsLipids, NeedsDna, Growing, Supplier }

    /// <summary>
    /// The status of a cell in the colony strip (job 068): one state with its words. The first three are trouble; a cell
    /// in trouble also gets a sac above it. Engine-free, so the .NET host tests it.
    /// </summary>
    public readonly struct CellStatus
    {
        public readonly CellState State;
        public readonly string Text;

        public CellStatus(CellState state, string text) { State = state; Text = text; }

        public bool Trouble { get { return IsTrouble(State); } }

        public static bool IsTrouble(CellState s) { return s == CellState.LowHealth || s == CellState.Virus || s == CellState.Starving; }

        /// <summary>The status of a cell: the first row of the strip's table that applies.</summary>
        public static CellStatus Of(Observation v, int troubleHealthPercent)
        {
            if (v.Health < troubleHealthPercent * 10) return new CellStatus(CellState.LowHealth, "Low health " + v.Health / 10 + " %");
            if (v.Viruses > 0) return new CellStatus(CellState.Virus, "Virus inside");
            if (v.Starving) return new CellStatus(CellState.Starving, "Starving");
            // the rules' wait for lipids lasts until the division; once they are there only the DNA copy is missing
            if (v.WaitingForLipids && v.Lipids < v.DivideLipids) return new CellStatus(CellState.NeedsLipids, "Needs lipids");
            if (v.WaitingForDna) return new CellStatus(CellState.NeedsDna, "Needs DNA copy");
            if (!v.Finished) return new CellStatus(CellState.Growing, "Growing " + Math.Min(100, v.ProteinPercent) + " %");
            return new CellStatus(CellState.Supplier, "Supplier");
        }
    }

    /// <summary>Keeps a cell's trouble sac on for at least a second, so it can't flicker (job 068). Real time, view only.</summary>
    public sealed class TroubleHold
    {
        public const double Seconds = 1.0;

        double since;
        CellStatus shown;

        /// <summary>The trouble to show for the status now, or one with <see cref="CellState.None"/>.</summary>
        public CellStatus Update(CellStatus now, double time)
        {
            if (now.Trouble)
            {
                if (!shown.Trouble) since = time;
                shown = now;
            }
            else if (shown.Trouble && time - since >= Seconds) shown = default(CellStatus);
            return shown;
        }
    }

    /// <summary>
    /// The shapes of the status icons (job 068), Size × Size masks like <see cref="MoleculeIcons"/>: a broken heart, a
    /// spiky virus, an empty hexagon, the lipid and nucleotide icons, an arrow up and two hands-out arrows. Every state
    /// has its own shape, so no signal rests on colour.
    /// </summary>
    public static class StatusIcons
    {
        public const int Size = MoleculeIcons.Size;

        /// <summary>The mask of a state, row by row from the top.</summary>
        public static bool[] Mask(CellState s)
        {
            if (s == CellState.NeedsLipids) return MoleculeIcons.Mask(Molecule.Lipids);
            if (s == CellState.NeedsDna) return MoleculeIcons.Mask(Molecule.Nucleotides);
            var mask = new bool[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    mask[y * Size + x] = Inside(s, x + 0.5f - Size / 2f, y + 0.5f - Size / 2f);
            return mask;
        }

        /// <summary>Whether a point (from the icon's middle, y down) lies in the shape of a state.</summary>
        static bool Inside(CellState s, float x, float y)
        {
            float r = MathF.Sqrt(x * x + y * y);
            switch (s)
            {
                case CellState.LowHealth:
                {
                    // a heart: two discs over a wedge, split by a crooked crack
                    float ax = Math.Abs(x);
                    bool heart = (ax - 6.5f) * (ax - 6.5f) + (y + 5f) * (y + 5f) <= 49f || y >= -4f && y <= 13f && ax <= (13f - y) * 0.78f;
                    float crack = y < -2f ? (y + 2f) * -0.5f : y < 4f ? (y + 2f) * 0.6f : 3.6f - (y - 4f) * 0.7f;
                    return heart && Math.Abs(x - crack) > 1.4f;
                }
                case CellState.Virus:
                {
                    if (r <= 8f) return true;
                    if (r > 14.5f) return false;
                    double step = Math.PI / 4, a = Math.Atan2(y, x), off = Math.Abs(a - Math.Round(a / step) * step) * r;
                    return off <= (r > 12f ? 2.6 : 1.3);   // eight spikes with knobs
                }
                case CellState.Starving:
                {
                    // an empty glucose hexagon
                    float hex = Math.Max(Math.Abs(y), Math.Abs(y) * 0.5f + Math.Abs(x) * 0.866f);
                    return hex <= 13f && hex >= 9f;
                }
                case CellState.Growing:
                    return y >= -13f && y <= 0f && Math.Abs(x) <= (y + 13f) * 0.85f || y > 0f && y <= 13f && Math.Abs(x) <= 4f;
                case CellState.Supplier:
                {
                    // two arrows away from the middle
                    float ax = Math.Abs(x);
                    return ax >= 7f && ax <= 15f && Math.Abs(y) <= (15f - ax) * 1.1f || ax < 7f && ax >= 1.5f && Math.Abs(y) <= 3f;
                }
                default: return false;
            }
        }
    }
}
