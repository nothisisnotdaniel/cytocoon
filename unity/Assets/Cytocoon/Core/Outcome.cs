namespace Cytocoon.Core
{
    /// <summary>How a run ended (docs/adapter.md section 3). None while it runs.</summary>
    public enum Outcome { None, Complete, Fail, Timeout, Softlock, Crash }

    public static class Outcomes
    {
        public static string Id(Outcome o)
        {
            switch (o)
            {
                case Outcome.Complete: return "complete";
                case Outcome.Fail: return "fail";
                case Outcome.Timeout: return "timeout";
                case Outcome.Softlock: return "softlock";
                case Outcome.Crash: return "crash";
                default: return "none";
            }
        }
    }

    /// <summary>
    /// Something replays check: {frame, type}. Text is free text and Cell the number of the cell it is about (0 for the
    /// whole colony, job 068); neither is part of the checksum.
    /// </summary>
    public struct GameEvent
    {
        public int Frame;
        public string Type;
        public string Text;
        public int Cell;

        public GameEvent(int frame, string type, string text, int cell = 0) { Frame = frame; Type = type; Text = text; Cell = cell; }

        /// <summary>The text with the cell at its end: "er, cell 2", or "cell 2" for an event without a text.</summary>
        public string Detail
        {
            get
            {
                if (Cell == 0) return Text;
                string cell = "cell " + Cell.ToString(System.Globalization.CultureInfo.InvariantCulture);
                return Text == null ? cell : Text + ", " + cell;
            }
        }
    }
}
