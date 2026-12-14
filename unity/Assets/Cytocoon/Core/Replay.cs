using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Cytocoon.Core
{
    /// <summary>
    /// A replay: the start state (difficulty, seed) and the input of every fixed step. Text format:
    /// <code>
    /// cytocoon-replay 1
    /// difficulty normal
    /// seed 1
    /// frames 812
    /// input 30*00 1*03 29*00 ...
    /// </code>
    /// Input is run-length coded "count*hex" tokens of <see cref="InputFrame.Pack"/> bytes; there may be many
    /// input lines. Lines starting with ';' are comments.
    /// </summary>
    public sealed class Replay
    {
        public Difficulty Difficulty = Difficulty.Normal;
        public ulong Seed;
        public readonly List<byte> Inputs = new List<byte>();

        public int Frames { get { return Inputs.Count; } }

        public InputFrame At(int frame) { return InputFrame.Unpack(Inputs[frame]); }

        public string Write()
        {
            var sb = new StringBuilder();
            sb.Append("cytocoon-replay 1\n");
            sb.Append("difficulty ").Append(Tuning.Name(Difficulty)).Append('\n');
            sb.Append("seed ").Append(Seed.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("frames ").Append(Frames.ToString(CultureInfo.InvariantCulture)).Append('\n');
            int tokens = 0;
            for (int i = 0; i < Inputs.Count;)
            {
                int j = i;
                while (j < Inputs.Count && Inputs[j] == Inputs[i]) j++;
                if (tokens % 16 == 0) sb.Append(tokens == 0 ? "input" : "\ninput");
                sb.Append(' ').Append((j - i).ToString(CultureInfo.InvariantCulture)).Append('*').Append(Inputs[i].ToString("x2", CultureInfo.InvariantCulture));
                tokens++;
                i = j;
            }
            if (tokens > 0) sb.Append('\n');
            return sb.ToString();
        }

        public static Replay Parse(string text)
        {
            var r = new Replay();
            int frames = -1;
            bool header = false;
            foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(";", StringComparison.Ordinal)) continue;
                string[] parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts[0] != "input" && parts.Length != 2) throw new FormatException("replay: bad line '" + line + "'");
                switch (parts[0])
                {
                    case "cytocoon-replay":
                        if (parts[1] != "1") throw new FormatException("replay: unknown version");
                        header = true;
                        break;
                    case "difficulty": r.Difficulty = Tuning.ParseDifficulty(parts[1]); break;
                    case "seed": r.Seed = ulong.Parse(parts[1], CultureInfo.InvariantCulture); break;
                    case "frames": frames = int.Parse(parts[1], CultureInfo.InvariantCulture); break;
                    case "input":
                        for (int k = 1; k < parts.Length; k++)
                        {
                            int star = parts[k].IndexOf('*');
                            if (star < 1) throw new FormatException("replay: bad input token " + parts[k]);
                            int count = int.Parse(parts[k].Substring(0, star), CultureInfo.InvariantCulture);
                            byte b = byte.Parse(parts[k].Substring(star + 1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                            InputFrame.Unpack(b);
                            if (count < 1 || r.Inputs.Count + count > 100000000) throw new FormatException("replay: bad count in " + parts[k]);
                            for (int c = 0; c < count; c++) r.Inputs.Add(b);
                        }
                        break;
                    default: throw new FormatException("replay: unknown line '" + parts[0] + "'");
                }
            }
            if (!header) throw new FormatException("replay: no 'cytocoon-replay 1' header");
            if (frames != r.Inputs.Count) throw new FormatException("replay: frames says " + frames + " but the input has " + r.Inputs.Count);
            return r;
        }
    }

    /// <summary>The recorder: keeps the input of every step that reaches the rules.</summary>
    public sealed class Recorder
    {
        readonly Replay replay = new Replay();

        public Recorder(Difficulty difficulty, ulong seed)
        {
            replay.Difficulty = difficulty;
            replay.Seed = seed;
        }

        public void Add(InputFrame input) { replay.Inputs.Add(input.Pack()); }
        public Replay Replay { get { return replay; } }
    }

    /// <summary>The player: feeds a replay's input frame by frame; after the last frame it gives no input.</summary>
    public sealed class ReplayPlayer
    {
        readonly Replay replay;
        int next;

        public ReplayPlayer(Replay replay) { this.replay = replay; }

        public bool Finished { get { return next >= replay.Frames; } }

        public InputFrame Next() { return Finished ? InputFrame.None : replay.At(next++); }
    }
}
