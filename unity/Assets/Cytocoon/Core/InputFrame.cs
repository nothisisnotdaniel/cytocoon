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
        Er = 6
    }

    public static class Kinds
    {
        public const int Count = 6;
        public static readonly Kind[] All = { Kind.Transporter, Kind.Mitochondrion, Kind.Ribosome, Kind.Vacuole, Kind.Lysosome, Kind.Er };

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
                default: return "none";
            }
        }

        /// <summary>The name the HUD shows on a build button: the id, but "ER" in capitals.</summary>
        public static string Label(Kind k) { return k == Kind.Er ? "ER" : Id(k); }

        /// <summary>
        /// True for the kinds the nucleus has to read a gene for before they can be built (job 066): the vacuole and
        /// the lysosome. Which kinds have a gene is a rule; what a gene costs is data ("&lt;kind id&gt;Gene").
        /// </summary>
        public static bool HasGene(Kind k) { return k == Kind.Vacuole || k == Kind.Lysosome; }

        /// <summary>The input code that picks the gene of a kind: 8 the vacuole's, 9 the lysosome's; 0 for a kind without a gene.</summary>
        public static byte GeneCode(Kind k) { return k == Kind.Vacuole ? (byte)8 : k == Kind.Lysosome ? (byte)9 : (byte)0; }
    }

    /// <summary>
    /// Everything a player can do in one fixed-update step: nothing, build one organelle, grow the membrane by one
    /// room (job 065), or pick a gene for the nucleus to read (job 066). Every source of play (mouse, keyboard,
    /// touch, a replay, a bot) produces these and nothing else reaches the rules. Pause and game speed are not
    /// input: they only decide how many steps the host runs per rendered frame. Packs into one byte for replays:
    /// 0 nothing, 1 to 6 the <see cref="Kind"/> to build, 7 grow, 8 the vacuole gene, 9 the lysosome gene.
    /// </summary>
    public struct InputFrame
    {
        /// <summary>The input code of "grow the membrane", and the highest code there is (the lysosome gene).</summary>
        public const byte GrowCode = 7, MaxCode = 9;

        public Kind Build;
        /// <summary>Grow the membrane by one room.</summary>
        public bool Grow;
        /// <summary>The kind whose gene the nucleus shall read, or None. A frame carries at most one action.</summary>
        public Kind Gene;

        public static readonly InputFrame None = new InputFrame();
        public static readonly InputFrame GrowMembrane = new InputFrame { Grow = true };

        public InputFrame(Kind build) { Build = build; Grow = false; Gene = Kind.None; }

        /// <summary>The input that picks the gene of a kind (<see cref="Kinds.HasGene"/>).</summary>
        public static InputFrame PickGene(Kind k) { return new InputFrame { Gene = k }; }

        /// <summary>How many actions the frame carries; the rules refuse more than one.</summary>
        public int Actions { get { return (Build != Kind.None ? 1 : 0) + (Grow ? 1 : 0) + (Gene != Kind.None ? 1 : 0); } }

        public byte Pack() { return Grow ? GrowCode : Gene != Kind.None ? Kinds.GeneCode(Gene) : (byte)Build; }

        public static InputFrame Unpack(byte b)
        {
            if (b > MaxCode) throw new System.FormatException("bad input byte " + b);
            if (b == GrowCode) return GrowMembrane;
            foreach (Kind k in Kinds.All)
                if (Kinds.HasGene(k) && Kinds.GeneCode(k) == b) return PickGene(k);
            return new InputFrame((Kind)b);
        }
    }
}
