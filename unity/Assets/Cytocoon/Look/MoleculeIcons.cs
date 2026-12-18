using System;
using Cytocoon.Core;

namespace Cytocoon.Look
{
    /// <summary>
    /// The six molecule icons of the HUD (job 065), as 32×32 masks made in code: each molecule has its own shape, so
    /// they are told apart without colour (GAME.md, accessibility). Glucose a hexagon, oxygen two joined circles,
    /// amino acids a diamond, ATP a large bead with a tail of three small beads, lipids a round head with two tails,
    /// nucleotides a pentagon with a square tab. The HUD paints a mask in the molecule's colour with a cream rim.
    /// </summary>
    public static class MoleculeIcons
    {
        public const int Size = 32;

        /// <summary>The cream of the rim and the HUD text, #F1E4D6.</summary>
        public const int Cream = 0xF1E4D6;

        /// <summary>The palette colour of a molecule, 0xRRGGBB (ART.md).</summary>
        public static int Colour(Molecule m)
        {
            switch (m)
            {
                case Molecule.Glucose: return 0xD6A24C;
                case Molecule.Oxygen: return 0x6E8FB0;
                case Molecule.Amino: return 0xD682A0;
                case Molecule.Atp: return 0xFFAA3C;
                case Molecule.Lipids: return 0xD9805F;
                default: return 0x70589A;
            }
        }

        /// <summary>The mask of a molecule: Size × Size, row by row from the top, true where the shape is.</summary>
        public static bool[] Mask(Molecule m)
        {
            var mask = new bool[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    mask[y * Size + x] = Inside(m, x + 0.5f, y + 0.5f);
            return mask;
        }

        /// <summary>The rim of a mask: its pixels that touch (also diagonally) a pixel outside the shape or the icon's edge.</summary>
        public static bool[] Rim(bool[] mask)
        {
            var rim = new bool[mask.Length];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    if (!mask[y * Size + x]) continue;
                    for (int dy = -1; dy <= 1 && !rim[y * Size + x]; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx < 0 || ny < 0 || nx >= Size || ny >= Size || !mask[ny * Size + nx]) { rim[y * Size + x] = true; break; }
                        }
                }
            return rim;
        }

        static bool Inside(Molecule m, float x, float y)
        {
            switch (m)
            {
                case Molecule.Glucose: return Polygon(x, y, 16f, 16f, 15f, 6, 0f);
                case Molecule.Oxygen: return Circle(x, y, 9.5f, 16f, 8.5f) || Circle(x, y, 22.5f, 16f, 8.5f);
                case Molecule.Amino: return Math.Abs(x - 16f) / 10f + Math.Abs(y - 16f) / 15.5f <= 1f;
                case Molecule.Atp:
                    return Circle(x, y, 10f, 11f, 9f) || Circle(x, y, 19.5f, 20f, 3.6f) || Circle(x, y, 24f, 24.5f, 3.6f) || Circle(x, y, 28f, 28.5f, 3.2f);
                case Molecule.Lipids:
                    return Circle(x, y, 16f, 9f, 8f) || (y >= 14f && y <= 31f && ((x >= 10f && x <= 14f) || (x >= 18f && x <= 22f)));
                default:
                    return Polygon(x, y, 13f, 18f, 12.5f, 5, -90f) || (x >= 22f && x <= 31f && y >= 2f && y <= 11f);
            }
        }

        static bool Circle(float x, float y, float cx, float cy, float r)
        {
            return (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r;
        }

        /// <summary>A regular polygon with its first corner at startDeg (0 = to the right, -90 = up).</summary>
        static bool Polygon(float x, float y, float cx, float cy, float r, int corners, float startDeg)
        {
            for (int i = 0; i < corners; i++)
            {
                double a = (startDeg + i * 360.0 / corners) * Math.PI / 180.0, b = (startDeg + (i + 1) * 360.0 / corners) * Math.PI / 180.0;
                float ax = cx + r * (float)Math.Cos(a), ay = cy + r * (float)Math.Sin(a);
                float bx = cx + r * (float)Math.Cos(b), by = cy + r * (float)Math.Sin(b);
                // the centre and the point must be on the same side of every edge
                float side = (bx - ax) * (y - ay) - (by - ay) * (x - ax), centre = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
                if (side * centre < 0f) return false;
            }
            return true;
        }
    }
}
