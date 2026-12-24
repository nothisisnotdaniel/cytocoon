namespace Cytocoon.Core
{
    /// <summary>What the player can build. The numbers are the input codes of <see cref="InputFrame"/>.</summary>
    public enum Kind
    {
        None = 0,
        /// <summary>A membrane transporter: brings glucose, amino acids and nucleotides in from outside.</summary>
        Transporter = 1,
        /// <summary>Burns glucose with oxygen into ATP.</summary>
        Mitochondrion = 2,
        /// <summary>Builds proteins from amino acids, paid in ATP.</summary>
        Ribosome = 3,
        /// <summary>Stores more of every molecule.</summary>
        Vacuole = 4,
        /// <summary>Digests viruses that got in.</summary>
        Lysosome = 5,
        /// <summary>The endoplasmic reticulum: turns glucose and ATP into lipids (job 065).</summary>
        Er = 6,
        /// <summary>Breaks toxins down, using oxygen (job 070). Its auto-spot build is input code 13, not 7 (7 is grow).</summary>
        Peroxisome = 7
    }

    public static class Kinds
    {
        public const int Count = 7;
        public static readonly Kind[] All = { Kind.Transporter, Kind.Mitochondrion, Kind.Ribosome, Kind.Vacuole, Kind.Lysosome, Kind.Er, Kind.Peroxisome };

        public static string Id(Kind k)
        {
            switch (k)
            {
                case Kind.Transporter: return "transporter";
                case Kind.Mitochondrion: return "mitochondrion";
                case Kind.Ribosome: return "ribosome";
                case Kind.Vacuole: return "vacuole";
                case Kind.Lysosome: return "lysosome";
                case Kind.Er: return "er";
                case Kind.Peroxisome: return "peroxisome";
                default: return "none";
            }
        }

        /// <summary>The name the HUD shows on a build button: the id, but "ER" in capitals.</summary>
        public static string Label(Kind k) { return k == Kind.Er ? "ER" : Id(k); }

        /// <summary>
        /// True for the kinds the nucleus has to read a gene for before they can be built (job 066): the vacuole and
        /// the lysosome, and the peroxisome (job 070). Which kinds have a gene is a rule; what a gene costs is data
        /// ("&lt;kind id&gt;Gene").
        /// </summary>
        public static bool HasGene(Kind k) { return k == Kind.Vacuole || k == Kind.Lysosome || k == Kind.Peroxisome; }

        /// <summary>The input code that picks the gene of a kind: 8 the vacuole's, 9 the lysosome's, 14 the peroxisome's; 0 for a kind without a gene.</summary>
        public static byte GeneCode(Kind k)
        {
            return k == Kind.Vacuole ? (byte)8 : k == Kind.Lysosome ? (byte)9 : k == Kind.Peroxisome ? InputFrame.PeroxisomeGeneCode : (byte)0;
        }

        /// <summary>The input code that builds a kind at its auto spot: the kind's number, but 13 for the peroxisome (job 070).</summary>
        public static byte BuildCode(Kind k) { return k == Kind.Peroxisome ? InputFrame.PeroxisomeCode : (byte)(int)k; }
    }

    /// <summary>
    /// Everything a player can do in one fixed-update step: nothing, build one organelle at its auto spot, grow the
    /// membrane by one room (job 065), pick a gene for the nucleus to read (job 066), place an organelle at a spot,
    /// lay a track between two organelles or remove one (job 067). Every source of play (mouse, keyboard, touch, a
    /// replay, a bot) produces these and nothing else reaches the rules. Pause and game speed are not input: they
    /// only decide how many steps the host runs per rendered frame.
    /// Packs into 64 bits for replays. Bits 0 to 7 hold the code: 0 nothing, 1 to 6 the <see cref="Kind"/> to build
    /// at its auto spot, 7 grow, 8 the vacuole gene, 9 the lysosome gene, 10 place, 11 track, 12 remove-track, 13 build
    /// a peroxisome at its auto spot, 14 the peroxisome gene (job 070). A place
    /// holds its kind in bits 8 to 15 and x + 32768, y + 32768 (rule units) in bits 16 to 31 and 32 to 47; a track or
    /// a remove-track holds its two organelle ids (1 to 65535) there. Bits 48 to 55 hold the cell the action is for
    /// (job 068): 0 is cell 1, 3 is cell 4, so older replays are actions for cell 1. All other bits are 0.
    /// </summary>
    public struct InputFrame
    {
        /// <summary>The input code of "grow the membrane", the lysosome gene (the last of the one-byte codes), and the job 067 codes.</summary>
        public const byte GrowCode = 7, MaxCode = 9, PlaceCode = 10, TrackCode = 11, RemoveTrackCode = 12;
        /// <summary>The job 070 one-byte codes: build a peroxisome at its auto spot, pick the peroxisome gene; the last code.</summary>
        public const byte PeroxisomeCode = 13, PeroxisomeGeneCode = 14, LastCode = 14;
        /// <summary>The offset of a packed spot: x and y in -32768..32767 pack as x + 32768.</summary>
        public const int SpotOffset = 32768;
        /// <summary>Where the cell starts in the packed input.</summary>
        public const int CellShift = 48;

        /// <summary>The cell the action is for, counted from 0: its number minus 1.</summary>
        public int Cell;

        /// <summary>The kind to build at its auto spot (codes 1 to 6, and 13 for the peroxisome), or None.</summary>
        public Kind Build;
        /// <summary>Grow the membrane by one room.</summary>
        public bool Grow;
        /// <summary>The kind whose gene the nucleus shall read, or None. A frame carries at most one action.</summary>
        public Kind Gene;
        /// <summary>The kind to place at (X, Y), or None.</summary>
        public Kind Place;
        /// <summary>The spot of a place, rule units from the cell's centre.</summary>
        public int X, Y;
        /// <summary>The two organelle ids of a track or a remove-track; both 0 for neither.</summary>
        public int TrackA, TrackB;
        /// <summary>With TrackA and TrackB set: remove that track instead of laying it.</summary>
        public bool Remove;

        public static readonly InputFrame None = new InputFrame();
        public static readonly InputFrame GrowMembrane = new InputFrame { Grow = true };

        public InputFrame(Kind build) { this = default(InputFrame); Build = build; }

        /// <summary>The input that picks the gene of a kind (<see cref="Kinds.HasGene"/>).</summary>
        public static InputFrame PickGene(Kind k) { return new InputFrame { Gene = k }; }

        /// <summary>The input that places a kind at a spot (rule units).</summary>
        public static InputFrame PlaceAt(Kind k, int x, int y) { return new InputFrame { Place = k, X = x, Y = y }; }

        /// <summary>The input that lays a track between two organelles.</summary>
        public static InputFrame LayTrack(int a, int b) { return new InputFrame { TrackA = a, TrackB = b }; }

        /// <summary>The input that removes the track between two organelles.</summary>
        public static InputFrame RemoveTrack(int a, int b) { return new InputFrame { TrackA = a, TrackB = b, Remove = true }; }

        /// <summary>The same input for another cell, counted from 0.</summary>
        public InputFrame In(int cell)
        {
            InputFrame f = this;
            f.Cell = cell;
            return f;
        }

        /// <summary>True when the frame lays or removes a track.</summary>
        public bool IsTrack { get { return TrackA != 0 || TrackB != 0; } }

        /// <summary>How many actions the frame carries; the rules refuse more than one.</summary>
        public int Actions
        {
            get { return (Build != Kind.None ? 1 : 0) + (Grow ? 1 : 0) + (Gene != Kind.None ? 1 : 0) + (Place != Kind.None ? 1 : 0) + (IsTrack ? 1 : 0); }
        }

        /// <summary>The 64-bit packing of the class summary; throws FormatException for a frame that has none.</summary>
        public ulong Pack()
        {
            if (Cell < 0 || Cell >= Places.Count) throw new System.FormatException("bad cell " + Cell);
            return PackAction() | (ulong)Cell << CellShift;
        }

        ulong PackAction()
        {
            if (Actions > 1) throw new System.FormatException("an input frame carries one action, not " + Actions);
            if (Place != Kind.None)
            {
                if ((int)Place < 1 || (int)Place > Kinds.Count) throw new System.FormatException("bad place kind " + (int)Place);
                return PlaceCode | (ulong)(int)Place << 8 | (ulong)Coordinate(X) << 16 | (ulong)Coordinate(Y) << 32;
            }
            if (IsTrack)
            {
                if (TrackA < 1 || TrackA > 65535 || TrackB < 1 || TrackB > 65535) throw new System.FormatException("bad track ids " + TrackA + ", " + TrackB);
                return (Remove ? RemoveTrackCode : TrackCode) | (ulong)TrackA << 16 | (ulong)TrackB << 32;
            }
            if (Grow) return GrowCode;
            if (Gene != Kind.None) return Kinds.GeneCode(Gene);
            if ((int)Build < 0 || (int)Build > Kinds.Count) throw new System.FormatException("bad build kind " + (int)Build);
            return Kinds.BuildCode(Build);
        }

        static int Coordinate(int v)
        {
            if (v < -SpotOffset || v > SpotOffset - 1) throw new System.FormatException("a spot coordinate must be -32768..32767, not " + v);
            return v + SpotOffset;
        }

        public static InputFrame Unpack(ulong p)
        {
            ulong cell = p >> CellShift;
            if (cell >= Places.Count)
                throw new System.FormatException("bad input " + p.ToString("x", System.Globalization.CultureInfo.InvariantCulture) + ": bits 48 to 55 hold a cell from 0 to 3, bits 56 to 63 must be 0");
            return UnpackAction(p & (1UL << CellShift) - 1).In((int)cell);
        }

        static InputFrame UnpackAction(ulong p)
        {
            int code = (int)(p & 0xFF);
            int kind = (int)(p >> 8 & 0xFF);
            int lo = (int)(p >> 16 & 0xFFFF), hi = (int)(p >> 32 & 0xFFFF);
            if (code <= MaxCode)
            {
                if (p >> 8 != 0) throw new System.FormatException("bad input " + p.ToString("x", System.Globalization.CultureInfo.InvariantCulture) + ": codes 0 to 9 have no other bits");
                if (code == GrowCode) return GrowMembrane;
                foreach (Kind k in Kinds.All)
                    if (Kinds.HasGene(k) && Kinds.GeneCode(k) == code) return PickGene(k);
                return new InputFrame((Kind)code);
            }
            if (code == PeroxisomeCode || code == PeroxisomeGeneCode)
            {
                if (p >> 8 != 0) throw new System.FormatException("bad input " + p.ToString("x", System.Globalization.CultureInfo.InvariantCulture) + ": codes 13 and 14 have no other bits");
                return code == PeroxisomeCode ? new InputFrame(Kind.Peroxisome) : PickGene(Kind.Peroxisome);
            }
            if (code == PlaceCode)
            {
                if (kind < 1 || kind > Kinds.Count) throw new System.FormatException("bad place kind " + kind);
                return PlaceAt((Kind)kind, lo - SpotOffset, hi - SpotOffset);
            }
            if (code == TrackCode || code == RemoveTrackCode)
            {
                if (kind != 0) throw new System.FormatException("a track input has no kind bits");
                if (lo == 0 || hi == 0) throw new System.FormatException("a track input names two ids from 1 to 65535");
                return code == TrackCode ? LayTrack(lo, hi) : RemoveTrack(lo, hi);
            }
            throw new System.FormatException("bad input code " + code);
        }
    }
}
