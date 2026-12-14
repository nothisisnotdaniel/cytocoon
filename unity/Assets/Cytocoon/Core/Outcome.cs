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

    /// <summary>Something replays check: {frame, type}. Detail is free text, not part of the checksum.</summary>
    public struct GameEvent
    {
        public int Frame;
        public string Type;
        public string Detail;

        public GameEvent(int frame, string type, string detail) { Frame = frame; Type = type; Detail = detail; }
    }
}
