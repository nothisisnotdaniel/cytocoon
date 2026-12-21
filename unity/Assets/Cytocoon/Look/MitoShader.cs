namespace Cytocoon.Look
{
    /// <summary>
    /// The one contract between the painted-mitochondrion code and its shader
    /// (unity/Assets/Art/Mitochondrion/Resources/MitoPainted.shader). The Game layer sets these properties and
    /// nothing else; a unit test checks that the shader declares every one of them, and the loader refuses a
    /// shader that lacks one (the look then falls back to the capsule with one warning).
    /// </summary>
    public static class MitoShader
    {
        /// <summary>The shader's name and its Resources path.</summary>
        public const string Name = "Cytocoon/MitoPainted", Resource = "MitoPainted";

        /// <summary>The bled painting.</summary>
        public const string MainTex = "_MainTex";

        /// <summary>
        /// Per renderer (MitoProjector): the projection planes. The painting coordinate of an object-space position p
        /// is (dot(p, _PaintU.xyz) + _PaintU.w, dot(p, _PaintV.xyz) + _PaintV.w), see MitoProjection.UvPlanes.
        /// </summary>
        public const string PaintU = "_PaintU", PaintV = "_PaintV";

        /// <summary>Per renderer: the glow brightness (MitoLook.Glow).</summary>
        public const string Glow = "_Glow";

        /// <summary>The background key: samples within _KeyTolerance (0..1) of _KeyColor in every channel are discarded.</summary>
        public const string KeyColor = "_KeyColor", KeyTolerance = "_KeyTolerance";

        /// <summary>Cel tones: their strength and the light (world space, towards the light).</summary>
        public const string Shade = "_Shade", LightDir = "_LightDir";

        /// <summary>The inverted-hull ink outline (screen pixels) and the ink colour (also the chimney mouths).</summary>
        public const string OutlinePx = "_OutlinePx", InkColor = "_InkColor";

        /// <summary>The glow material: _GlowPass 1 draws _GlowColor · _Glow and nothing else.</summary>
        public const string GlowColor = "_GlowColor", GlowPass = "_GlowPass";

        /// <summary>Render state per material: blend factors and depth writes.</summary>
        public const string SrcBlend = "_SrcBlend", DstBlend = "_DstBlend", ZWrite = "_ZWrite";

        /// <summary>
        /// 1: the painting point is the mesh's first uv channel (x, y, z) instead of the vertex position, so a mesh whose
        /// vertices move keeps its paint (a cell's wall during a birth, job 068). 0 everywhere else.
        /// </summary>
        public const string PaintFromUv = "_PaintFromUv";

        /// <summary>Every property above, in a fixed order.</summary>
        public static readonly string[] All =
        {
            MainTex, PaintU, PaintV, Glow, KeyColor, KeyTolerance, Shade, LightDir, OutlinePx, InkColor, GlowColor, GlowPass,
            SrcBlend, DstBlend, ZWrite, PaintFromUv,
        };

        /// <summary>The ink (#12070B) and the glow (#FFAA3C) of ART.md, as 0xRRGGBB.</summary>
        public const int Ink = 0x12070B, Amber = 0xFFAA3C;
    }
}
