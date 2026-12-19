using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Cytocoon.Core
{
    /// <summary>The data files a run needs, read by the host (the .NET runner or Unity).</summary>
    public sealed class GameData
    {
        public readonly string TuningText;

        public GameData(string tuningText) { TuningText = tuningText; }

        public Game NewGame(Difficulty difficulty, ulong seed) { return new Game(Tuning.Parse(TuningText, difficulty), seed); }
    }

    public sealed class RunResult
    {
        public Outcome Outcome;
        public int Frames;
        public List<GameEvent> Events = new List<GameEvent>();
        public string Checksum;
        public double Progress;
        public int Deaths;
        public Replay Replay;
        public double[] FrameMs = new double[0];
        public double PeakMemoryMb;

        public string ReplayJson()
        {
            var sb = new StringBuilder();
            sb.Append("{\"outcome\": ").Append(Json.Str(Outcomes.Id(Outcome)));
            sb.Append(", \"frames\": ").Append(Frames.ToString(CultureInfo.InvariantCulture));
            sb.Append(", \"events\": [");
            for (int i = 0; i < Events.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append("{\"frame\": ").Append(Events[i].Frame.ToString(CultureInfo.InvariantCulture));
                sb.Append(", \"type\": ").Append(Json.Str(Events[i].Type));
                if (Events[i].Detail != null) sb.Append(", \"detail\": ").Append(Json.Str(Events[i].Detail));
                sb.Append('}');
            }
            sb.Append("], \"checksum\": ").Append(Json.Str(Checksum)).Append('}');
            return sb.ToString();
        }
    }

    /// <summary>Headless runs shared by every host: replays and bot sessions.</summary>
    public static class Runs
    {
        /// <summary>Bot runs stop after 30 minutes of game time (one sitting).</summary>
        public const int BotMaxFrames = 30 * 60 * Game.StepsPerSecond;

        /// <summary>
        /// Plays a replay from its start state. It ends when the game ends; if the input runs out first the
        /// outcome is timeout (the replay's own frame limit).
        /// </summary>
        public static RunResult Replay(Replay replay, GameData data)
        {
            Session s;
            try
            {
                s = new Session(data.NewGame(replay.Difficulty, replay.Seed), replay.Frames);
                var player = new ReplayPlayer(replay);
                while (!s.Done)
                {
                    InputFrame f;
                    try { f = player.Next(); }
                    catch (Exception e) { s.Crash(e); break; }
                    s.Tick(f);
                }
            }
            catch (Exception e)
            {
                return CrashResult(e);
            }
            return Result(s, null, 0);
        }

        /// <summary>
        /// One bot session. clock (optional) is a host timer in milliseconds used only to measure frame times,
        /// never fed to the rules; memoryMb (optional) samples the host's memory; script (optional, job 067) replaces
        /// the bot's input at its frames (<see cref="ScriptedPolicy"/>).
        /// </summary>
        public static RunResult Bot(string policyName, ulong seed, GameData data, int maxFrames,
                                    Func<double> clock, Func<double> memoryMb, SortedDictionary<int, InputFrame> script = null)
        {
            Session s = null;
            var times = new List<double>();
            double peak = 0;
            try
            {
                Difficulty d;
                IPolicy policy = Policies.Create(policyName, seed, out d);
                if (script != null) policy = new ScriptedPolicy(policy, script);
                s = new Session(data.NewGame(d, seed), maxFrames);
                while (!s.Done)
                {
                    InputFrame f;
                    try { f = policy.Decide(s.View); }
                    catch (Exception e) { s.Crash(e); break; }
                    double t0 = clock != null ? clock() : 0;
                    s.Tick(f);
                    if (clock != null) times.Add(clock() - t0);
                    if (memoryMb != null && s.Game.Frame % 600 == 0) peak = Math.Max(peak, memoryMb());
                }
            }
            catch (Exception e)
            {
                if (s == null) return CrashResult(e);
                s.Crash(e);
            }
            if (memoryMb != null) peak = Math.Max(peak, memoryMb());
            return Result(s, times, peak);
        }

        static RunResult Result(Session s, List<double> times, double peak)
        {
            var r = new RunResult
            {
                Outcome = s.Outcome,
                Frames = s.Game.Frame,
                Checksum = s.Game.Checksum(),
                Progress = Math.Max(0, Math.Min(1, s.Game.Progress)),
                Deaths = s.Game.Deaths,
                Replay = s.Recorder.Replay,
                PeakMemoryMb = peak
            };
            r.Events.AddRange(s.Game.Events);
            if (times != null) r.FrameMs = times.ToArray();
            return r;
        }

        static RunResult CrashResult(Exception e)
        {
            var r = new RunResult { Outcome = Outcome.Crash, Checksum = "crash" };
            r.Events.Add(new GameEvent(0, "crash", e.GetType().Name + ": " + e.Message));
            return r;
        }

        /// <summary>The p-th percentile (0..100) by nearest rank; 0 for no samples.</summary>
        public static double Percentile(double[] values, double p)
        {
            if (values.Length == 0) return 0;
            var sorted = (double[])values.Clone();
            Array.Sort(sorted);
            int rank = (int)Math.Ceiling(p / 100.0 * sorted.Length) - 1;
            return sorted[Math.Max(0, Math.Min(sorted.Length - 1, rank))];
        }
    }

    public static class Json
    {
        public static string Str(string s)
        {
            if (s == null) return "null";
            var sb = new StringBuilder("\"");
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        public static string Num(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) v = 0;
            return Math.Round(v, 3).ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}
