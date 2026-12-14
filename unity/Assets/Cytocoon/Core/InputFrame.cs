namespace Cytocoon.Core
{
    /// <summary>What the player can build. The numbers are the input codes of <see cref="InputFrame"/>.</summary>
    public enum Kind
    {
        None = 0,
        /// <summary>A membrane transporter: brings glucose and amino acids in from outside.</summary>
        Transporter = 1,
        /// <summary>Burns glucose with oxygen into ATP.</summary>
        Mitochondrion = 2,
        /// <summary>Builds proteins (growth) from amino acids, paid in ATP.</summary>
        Ribosome = 3,
        /// <summary>Stores more of every molecule.</summary>
        Vacuole = 4,
        /// <summary>Digests viruses that got in.</summary>
        Lysosome = 5
    }

    public static class Kinds
    {
        public const int Count = 5;
        public static readonly Kind[] All = { Kind.Transporter, Kind.Mitochondrion, Kind.Ribosome, Kind.Vacuole, Kind.Lysosome };

        public static string Id(Kind k)
        {
            switch (k)
            {
                case Kind.Transporter: return "transporter";
                case Kind.Mitochondrion: return "mitochondrion";
                case Kind.Ribosome: return "ribosome";
                case Kind.Vacuole: return "vacuole";
                case Kind.Lysosome: return "lysosome";
                default: return "none";
            }
        }
    }

    /// <summary>
    /// Everything a player can do in one fixed-update step: nothing, or build one organelle. Every source of play
    /// (mouse, keyboard, touch, a replay, a bot) produces these and nothing else reaches the rules. Pause and game
    /// speed are not input: they only decide how many steps the host runs per rendered frame.
    /// Packs into one byte for replays: the <see cref="Kind"/> code.
    /// </summary>
    public struct InputFrame
    {
        public Kind Build;

        public static readonly InputFrame None = new InputFrame();

        public InputFrame(Kind build) { Build = build; }

        public byte Pack() { return (byte)Build; }

        public static InputFrame Unpack(byte b)
        {
            if (b > Kinds.Count) throw new System.FormatException("bad input byte " + b);
            return new InputFrame((Kind)b);
        }
    }
}
