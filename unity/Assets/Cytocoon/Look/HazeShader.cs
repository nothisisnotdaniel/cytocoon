namespace Cytocoon.Look
{
    /// <summary>
    /// The contract between the toxin haze code and its shader (job 070,
    /// unity/Assets/Art/Toxins/Resources/Haze.shader). The Game layer sets these properties and nothing else; a unit
    /// test checks that the shader declares every one of them once it is there. The haze is a flat ring round each
    /// cell's wall: uv.x runs around the ring, uv.y from the wall (0) to the ring's outer edge (1).
    /// </summary>
    public static class HazeShader
    {
        /// <summary>The shader's name and its Resources path.</summary>
        public const string Name = "Cytocoon/Haze", Resource = "Haze";

        /// <summary>The haze colour (#6F7A5E at start).</summary>
        public const string Color = "_Color";

        /// <summary>The haze's opacity now: hazeAlpha × how thick the haze is (0..1, <see cref="ToxinShards.Haze"/>).</summary>
        public const string Alpha = "_Alpha";

        /// <summary>The fixed-step clock in seconds of game time, (Frame + alpha) / 60, never wall time: it scrolls the noise.</summary>
        public const string Clock = "_Clock";

        /// <summary>Every property the Game layer sets.</summary>
        public static readonly string[] All = { Color, Alpha, Clock };
    }
}
