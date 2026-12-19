using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Cytocoon.Core
{
    /// <summary>
    /// A replay: the start state (difficulty, seed) and the input of every fixed step. Text format:
    /// <code>
    /// cytocoon-replay 2
    /// difficulty normal
    /// seed 1
    /// frames 812
    /// input 30*0 1*3 1*1580017f0a 28*0 ...
    /// </code>
    /// Input is run-length coded "count*hex" tokens of the 64-bit <see cref="InputFrame.Pack"/> values (job 067);
    /// there may be many input lines. Lines starting with ';' are comments. Version 1 files still parse: their
    /// tokens are one byte each, codes 0 to 9. The version line must come before the first input line.
    /// </summary>
    public sealed class Replay
    {
        public Difficulty Difficulty = Difficulty.Normal;
        public ulong Seed;
        public readonly List<ulong> Inputs = new List<ulong>();

        public int Frames { get { return Inputs.Count; } }

        public InputFrame At(int frame) { return InputFrame.Unpack(Inputs[frame]); }

        public string Write()
        {
            var sb = new StringBuilder();
            sb.Append("cytocoon-replay 2\n");
            sb.Append("difficulty ").Append(Tuning.Name(Difficulty)).Append('\n');
            sb.Append("seed ").Append(Seed.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("frames ").Append(Frames.ToString(CultureInfo.InvariantCulture)).Append('\n');
            int tokens = 0;
            for (int i = 0; i < Inputs.Count;)
            {
                int j = i;
                while (j < Inputs.Count && Inputs[j] == Inputs[i]) j++;
                if (tokens % 16 == 0) sb.Append(tokens == 0 ? "input" : "\ninput");
                sb.Append(' ').Append((j - i).ToString(CultureInfo.InvariantCulture)).Append('*').Append(Inputs[i].ToString("x", CultureInfo.InvariantCulture));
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
            int version = 0;
            foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(";", StringComparison.Ordinal)) continue;
                string[] parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts[0] != "input" && parts.Length != 2) throw new FormatException("replay: bad line '" + line + "'");
                switch (parts[0])
                {
                    case "cytocoon-replay":
                        if (parts[1] != "1" && parts[1] != "2") throw new FormatException("replay: unknown version");
                        version = parts[1] == "1" ? 1 : 2;
                        break;
                    case "difficulty": r.Difficulty = Tuning.ParseDifficulty(parts[1]); break;
                    case "seed": r.Seed = ulong.Parse(parts[1], CultureInfo.InvariantCulture); break;
                    case "frames": frames = int.Parse(parts[1], CultureInfo.InvariantCulture); break;
                    case "input":
                        if (version == 0) throw new FormatException("replay: input before the 'cytocoon-replay' line");
                        for (int k = 1; k < parts.Length; k++)
                        {
                            int star = parts[k].IndexOf('*');
                            if (star < 1) throw new FormatException("replay: bad input token " + parts[k]);
                            int count = int.Parse(parts[k].Substring(0, star), CultureInfo.InvariantCulture);
                            string hex = parts[k].Substring(star + 1);
                            ulong b = version == 1 ? byte.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture)
                                                   : ulong.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                            InputFrame f = InputFrame.Unpack(b);
                            if (version == 1 && b > InputFrame.MaxCode) throw new FormatException("replay: version 1 has codes 0 to 9 only");
                            b = f.Pack();
                            if (count < 1 || r.Inputs.Count + count > 100000000) throw new FormatException("replay: bad count in " + parts[k]);
                            for (int c = 0; c < count; c++) r.Inputs.Add(b);
                        }
                        break;
                    default: throw new FormatException("replay: unknown line '" + parts[0] + "'");
                }
            }
            if (version == 0) throw new FormatException("replay: no 'cytocoon-replay' header");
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
