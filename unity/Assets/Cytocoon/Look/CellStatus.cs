using System;
using Cytocoon.Core;

namespace Cytocoon.Look
{
    /// <summary>What the colony strip says about a cell (job 068), the first that applies in this order (job 070: Toxins and Slowed; job 076: Gluing and Glued).</summary>
    public enum CellState { None, LowHealth, Virus, Toxins, Starving, Slowed, NeedsLipids, NeedsDna, Growing, Supplier, Gluing, Glued }

    /// <summary>
    /// The status of a cell in the colony strip (job 068): one state with its words. The first four are trouble (job 070:
    /// "Toxins harm it" after "Virus inside"); a cell in trouble also gets a sac above it. "Slowed n %" (job 070) is not
    /// trouble, nor are "Gluing n %" and "Glued" (job 076). Engine-free, so the .NET host tests it.
    /// </summary>
    public readonly struct CellStatus
    {
        public readonly CellState State;
        public readonly string Text;

        public CellStatus(CellState state, string text) { State = state; Text = text; }

        public bool Trouble { get { return IsTrouble(State); } }

        public static bool IsTrouble(CellState s) { return s == CellState.LowHealth || s == CellState.Virus || s == CellState.Toxins || s == CellState.Starving; }

        /// <summary>The status of a cell: the first row of the strip's table that applies.</summary>
        public static CellStatus Of(Observation v, int troubleHealthPercent)
        {
            if (v.Health < troubleHealthPercent * 10) return new CellStatus(CellState.LowHealth, "Low health " + v.Health / 10 + " %");
            if (v.Viruses > 0) return new CellStatus(CellState.Virus, "Virus inside");
            if (v.Poisoned) return new CellStatus(CellState.Toxins, "Toxins harm it");
            if (v.Starving) return new CellStatus(CellState.Starving, "Starving");
            if (v.Slow > 0) return new CellStatus(CellState.Slowed, "Slowed " + v.Slow + " %");
            if (v.CellGluing) return new CellStatus(CellState.Gluing, "Gluing " + v.CellSeamPercent + " %");
            if (v.CellGlued) return new CellStatus(CellState.Glued, "Glued");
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
    /// spiky virus, a jagged shard (toxins, job 070), an empty hexagon, an hourglass (slowed, job 070), the lipid and
    /// nucleotide icons, an arrow up, two hands-out arrows, a zipper half open (gluing, job 076) and a closed zipper (glued). Every state has its own shape, so no signal rests on colour.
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
                case CellState.Toxins:
                {
                    // a jagged crystal shard: a tall leaning diamond with a notch bitten from each side
                    float u = x * 0.94f + y * 0.34f, w = -x * 0.34f + y * 0.94f;   // turned about 20 degrees
                    bool diamond = Math.Abs(u) / 7.5f + Math.Abs(w) / 14.5f <= 1f;
                    bool notch = (u - 4f) * (u - 4f) + (w + 3f) * (w + 3f) < 6f || (u + 4.5f) * (u + 4.5f) + (w - 4f) * (w - 4f) < 5f;
                    return diamond && !notch;
                }
                case CellState.Slowed:
                {
                    // an hourglass: two bars and two triangles that meet in the middle
                    float ay = Math.Abs(y);
                    if (ay >= 11f && ay <= 14f) return Math.Abs(x) <= 11f;
                    return ay < 11f && Math.Abs(x) <= 1.2f + ay * 0.85f;
                }
                case CellState.Growing:
                    return y >= -13f && y <= 0f && Math.Abs(x) <= (y + 13f) * 0.85f || y > 0f && y <= 13f && Math.Abs(x) <= 4f;
                case CellState.Supplier:
                {
                    // two arrows away from the middle
                    float ax = Math.Abs(x);
                    return ax >= 7f && ax <= 15f && Math.Abs(y) <= (15f - ax) * 1.1f || ax < 7f && ax >= 1.5f && Math.Abs(y) <= 3f;
                }
                case CellState.Gluing:
                {
                    // a zipper half open: two rails that close towards the top, teeth only where they have met
                    float rail = y < 0f ? 3f : 3f + y * 0.7f;
                    float ax = Math.Abs(x), ay = Math.Abs(y);
                    if (ay > 14f) return false;
                    if (ax >= rail && ax <= rail + 3f) return true;
                    return y < 0f && ax < rail && ((int)Math.Floor((y + 14f) / 3.5f) % 2 == 0) == (x < 0f);
                }
                case CellState.Glued:
                {
                    // a closed zipper: two straight rails with teeth all along, clasped across the middle
                    float ax = Math.Abs(x), ay = Math.Abs(y);
                    if (ay > 14f) return false;
                    if (ax >= 6f && ax <= 9f) return true;
                    return ax < 6f && ((int)Math.Floor((y + 14f) / 3.5f) % 2 == 0) == (x < 0f) || ax < 1.5f;
                }
                default: return false;
            }
        }
    }
}
