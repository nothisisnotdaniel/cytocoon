namespace Cytocoon.Core
{
    /// <summary>The six molecules of the cell (GAME.md), in the order the HUD lists them.</summary>
    public enum Molecule { Glucose = 0, Oxygen = 1, Amino = 2, Atp = 3, Lipids = 4, Nucleotides = 5 }

    public static class Molecules
    {
        public const int Count = 6;
        public static readonly Molecule[] All =
        {
            Molecule.Glucose, Molecule.Oxygen, Molecule.Amino, Molecule.Atp, Molecule.Lipids, Molecule.Nucleotides
        };

        /// <summary>The name the HUD shows.</summary>
        public static string Name(Molecule m)
        {
            switch (m)
            {
                case Molecule.Glucose: return "Glucose";
                case Molecule.Oxygen: return "Oxygen";
                case Molecule.Amino: return "Amino acids";
                case Molecule.Atp: return "ATP";
                case Molecule.Lipids: return "Lipids";
                default: return "Nucleotides";
            }
        }
    }

    /// <summary>
    /// The one-line explanations of GAME.md's audience rule (job 065): one for every molecule, every organelle kind,
    /// the Grow action, the nucleus, its DNA copy and its genes (job 066), the Track button and drift (job 067), toxins and the haze (job 070), adhesion proteins (job 076). They live with the rules so every view shows the same text and a test can check them.
    /// </summary>
    public static class Explain
    {
        public const string Grow = "Spend lipids on more membrane: room for one more organelle.";
        public const string Nucleus = "Nucleus. Reads genes to unlock organelles and copies its DNA before a division.";
        public const string DnaCopy = "DNA copy. The cell divides only with a full copy; reading a gene pauses it.";
        /// <summary>The Track button (job 067).</summary>
        public const string Track = "Cytoskeleton track. Motor proteins carry molecules along it, fast, between two organelles.";
        /// <summary>Drift (job 067): how molecules move without a track.</summary>
        public const string Drift = "Drift. Without a track molecules wander slowly; far machines get less and work slower.";
        /// <summary>Toxins in a cell (job 070).</summary>
        public const string Toxins = "Toxins. Seep in from outside; they slow machines and, in large amounts, harm the cell.";
        /// <summary>The toxin haze outside (job 070).</summary>
        public const string Haze = "Toxin haze. Toxins seep in through the membrane while it lasts.";
        /// <summary>Adhesion proteins along a seam (job 076).</summary>
        public const string Adhesion = "Adhesion proteins \u2013 ribosomes make them from amino acids and ATP; they glue touching walls together.";

        /// <summary>The explanation of the gene of a kind; empty for a kind without a gene.</summary>
        public static string OfGene(Kind k)
        {
            switch (k)
            {
                case Kind.Vacuole: return "Vacuole gene. The nucleus reads it from nucleotides; then you can build vacuoles.";
                case Kind.Lysosome: return "Lysosome gene. The nucleus reads it from nucleotides; then you can build lysosomes.";
                case Kind.Peroxisome: return "Peroxisome gene. The nucleus reads it from nucleotides; then you can build peroxisomes.";
                default: return "";
            }
        }

        public static string Of(Molecule m)
        {
            switch (m)
            {
                case Molecule.Glucose: return "Sugar from outside. Mitochondria burn it; the ER builds lipids from it.";
                case Molecule.Oxygen: return "Seeps in through the membrane. Mitochondria need it to burn glucose.";
                case Molecule.Amino: return "Building blocks from outside. Ribosomes chain them into proteins.";
                case Molecule.Atp: return "The cell's energy. Every machine and every organelle runs on it.";
                case Molecule.Lipids: return "Membrane material from the ER. They buy room and are needed to divide.";
                default: return "The letters of DNA, from outside. The nucleus copies DNA and reads genes from them.";
            }
        }

        public static string Of(Kind k)
        {
            switch (k)
            {
                case Kind.Transporter: return "Membrane transporter. Brings glucose, amino acids and nucleotides in.";
                case Kind.Mitochondrion: return "Mitochondrion. Burns glucose with oxygen into ATP.";
                case Kind.Ribosome: return "Ribosome. Chains amino acids into proteins, paid in ATP.";
                case Kind.Vacuole: return "Vacuole. Stores more of every molecule.";
                case Kind.Lysosome: return "Lysosome. Digests viruses that got in.";
                case Kind.Er: return "Endoplasmic reticulum. Turns glucose and ATP into lipids.";
                case Kind.Peroxisome: return "Peroxisome. Breaks down toxins, using oxygen.";
                default: return "";
            }
        }
    }
}
