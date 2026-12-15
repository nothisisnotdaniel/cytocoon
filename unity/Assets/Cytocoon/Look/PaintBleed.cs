using System;

namespace Cytocoon.Look
{
    /// <summary>
    /// The bleed: extends the painting into its plain background so that proxy fragments just outside a painted
    /// silhouette sample paint, not background or the ink line behind them. A pixel is background when every
    /// channel is within keyTolerance (0..1) of the background colour; every other pixel is painted. Each
    /// background pixel whose nearest painted pixel lies within radius px (Euclidean, inclusive) takes that pixel's
    /// colour; pixels further out stay as they are, and painted pixels never change. The nearest painted pixel is
    /// found exactly with a two-pass Euclidean distance transform (Felzenszwalb and Huttenlocher), linear in the
    /// number of pixels, so it runs once at load even on the full painting. It uses no randomness and breaks ties
    /// by a fixed rule, so the result is the same on every machine.
    /// </summary>
    public static class PaintBleed
    {
        /// <summary>True when the colour (0xRRGGBB) is within tolerance of the key in every channel.</summary>
        public static bool IsBackground(int rgb, int key, float tolerance)
        {
            int t = (int)Math.Floor(tolerance * 255f + 1e-4f);
            for (int shift = 0; shift <= 16; shift += 8)
            {
                int a = (rgb >> shift) & 0xFF, b = (key >> shift) & 0xFF;
                if (Math.Abs(a - b) > t) return false;
            }
            return true;
        }

        /// <summary>
        /// Returns a bled copy of an image of width × height pixels (0xRRGGBB each, rows in any order). The input is
        /// not changed.
        /// </summary>
        public static int[] Apply(int[] rgb, int width, int height, int key, float tolerance, float radius)
        {
            if (rgb == null) throw new ArgumentNullException(nameof(rgb));
            if (width <= 0 || height <= 0 || rgb.Length != width * height) throw new ArgumentException("the image is not width × height pixels");
            var result = (int[])rgb.Clone();
            if (radius <= 0f) return result;
            int n = width * height;
            var painted = new bool[n];
            bool any = false;
            for (int i = 0; i < n; i++)
            {
                painted[i] = !IsBackground(rgb[i], key, tolerance);
                any |= painted[i];
            }
            if (!any) return result;

            // Pass 1, per column: the nearest painted row (-1 when the column has none).
            var nearRow = new int[n];
            for (int x = 0; x < width; x++)
            {
                int last = -1;
                for (int y = 0; y < height; y++)
                {
                    if (painted[y * width + x]) last = y;
                    nearRow[y * width + x] = last;
                }
                int next = -1;
                for (int y = height - 1; y >= 0; y--)
                {
                    int i = y * width + x;
                    if (painted[i]) next = y;
                    int up = nearRow[i];
                    if (next >= 0 && (up < 0 || next - y < y - up)) nearRow[i] = next;
                }
            }

            // Pass 2, per row: the lower envelope of the parabolas (x - q)² + dy(q)².
            float r2 = radius * radius;
            var f = new double[width];
            var v = new int[width];
            var z = new double[width + 1];
            for (int y = 0; y < height; y++)
            {
                int row = y * width;
                int k = -1;
                for (int q = 0; q < width; q++)
                {
                    int ny = nearRow[row + q];
                    if (ny < 0) continue;
                    double dy = ny - y;
                    f[q] = dy * dy;
                    while (k >= 0)
                    {
                        int p = v[k];
                        double s = ((f[q] + (double)q * q) - (f[p] + (double)p * p)) / (2.0 * (q - p));
                        if (s <= z[k]) k--;
                        else
                        {
                            k++;
                            v[k] = q;
                            z[k] = s;
                            z[k + 1] = double.PositiveInfinity;
                            break;
                        }
                    }
                    if (k < 0)
                    {
                        k = 0;
                        v[0] = q;
                        z[0] = double.NegativeInfinity;
                        z[1] = double.PositiveInfinity;
                    }
                }
                if (k < 0) continue;
                int j = 0;
                for (int x = 0; x < width; x++)
                {
                    if (painted[row + x]) continue;
                    while (z[j + 1] < x) j++;
                    int qx = v[j];
                    double d2 = (double)(x - qx) * (x - qx) + f[qx];
                    if (d2 <= r2) result[row + x] = rgb[nearRow[row + qx] * width + qx];
                }
            }
            return result;
        }
    }
}
