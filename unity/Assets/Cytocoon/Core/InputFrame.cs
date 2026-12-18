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
    }

    /// <summary>
    /// Everything a player can do in one fixed-update step: nothing, build one organelle, or grow the membrane by
    /// one room (job 065). Every source of play (mouse, keyboard, touch, a replay, a bot) produces these and nothing
    /// else reaches the rules. Pause and game speed are not input: they only decide how many steps the host runs per
    /// rendered frame. Packs into one byte for replays: 0 nothing, 1 to 6 the <see cref="Kind"/> to build, 7 grow.
    /// </summary>
    public struct InputFrame
    {
        /// <summary>The input code of "grow the membrane", and the highest code there is.</summary>
        public const byte GrowCode = 7, MaxCode = 7;

        public Kind Build;
        /// <summary>Grow the membrane by one room. A frame never carries a build and a grow.</summary>
        public bool Grow;

        public static readonly InputFrame None = new InputFrame();
        public static readonly InputFrame GrowMembrane = new InputFrame { Grow = true };

        public InputFrame(Kind build) { Build = build; Grow = false; }

        public byte Pack() { return Grow ? GrowCode : (byte)Build; }

        public static InputFrame Unpack(byte b)
        {
            if (b > MaxCode) throw new System.FormatException("bad input byte " + b);
            return b == GrowCode ? GrowMembrane : new InputFrame((Kind)b);
        }
    }
}
