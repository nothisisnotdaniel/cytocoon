namespace Cytocoon.Core
{
    /// <summary>FNV-1a, 64 bit: the state checksum. Fed only whole numbers, in a fixed order.</summary>
    public struct Hash
    {
        ulong h;

        public static Hash Start() { Hash x; x.h = 14695981039346656037UL; return x; }

        public void Add(ulong v)
        {
            unchecked
            {
                for (int i = 0; i < 8; i++)
                {
                    h ^= (byte)(v >> (8 * i));
                    h *= 1099511628211UL;
                }
            }
        }

        public void Add(int v) { Add(unchecked((ulong)(long)v)); }
        public void Add(bool v) { Add(v ? 1 : 0); }

        public ulong Value { get { return h; } }
        public string Hex { get { return h.ToString("x16", System.Globalization.CultureInfo.InvariantCulture); } }
    }
}
