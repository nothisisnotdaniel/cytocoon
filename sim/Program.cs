using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Cytocoon.Core;
using Cytocoon.Look;

namespace Cytocoon.Sim
{
    /// <summary>
    /// Headless host: `test`, `replay FILE`, `bots --seed S --runs N --policy P`, `record --seed S --policy P [--script F:HEX,...] --out FILE`,
    /// `look-time [--runs N]` (times the mitochondrion model build, job 054).
    /// Paths are relative to the game folder (the working directory, or --root). The last stdout line is JSON.
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            try
            {
                return Run(new List<string>(args));
            }
            catch (UsageException e)
            {
                Console.Error.WriteLine("cytocoon-sim: " + e.Message);
                return 2;
            }
        }

        sealed class UsageException : Exception { public UsageException(string m) : base(m) { } }

        static string Opt(List<string> a, string name, string fallback)
        {
            int i = a.IndexOf(name);
            if (i < 0) return fallback;
            if (i + 1 >= a.Count) throw new UsageException(name + " needs a value");
            string v = a[i + 1];
            a.RemoveRange(i, 2);
            return v;
        }

        static int Int(string s, string name)
        {
            int v;
            if (!int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v)) throw new UsageException(name + " must be a whole number");
            return v;
        }

        public static string DataDir(string root) { return Path.Combine(root, "unity", "Assets", "StreamingAssets", "data"); }

        public static GameData LoadData(string root) { return new GameData(File.ReadAllText(Path.Combine(DataDir(root), "tuning.txt"))); }

        const string Usage = "usage: test | replay FILE | bots --seed S --runs N --policy P | record --seed S --policy P [--script F:HEX,...] --out FILE | look-time [--runs N]";

        /// <summary>The fewest and most builds `look-time` makes.</summary>
        public const int LookTimeMinRuns = 1, LookTimeMaxRuns = 50;

        /// <summary>How many instances one `look-time` run places to time the per-instance path.</summary>
        public const int LookTimeInstances = 100;

        /// <summary>The sum of the last look-time's per-instance results, kept so that work is never optimised away.</summary>
        public static double LastSink;

        static double ClockMs() { return Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency; }

        /// <summary>The median of a list (the mean of the middle two for an even count; 0 for none).</summary>
        public static double Median(List<double> xs)
        {
            var s = new List<double>(xs);
            s.Sort();
            int n = s.Count;
            if (n == 0) return 0.0;
            return n % 2 == 1 ? s[n / 2] : (s[n / 2 - 1] + s[n / 2]) / 2.0;
        }

        /// <summary>
        /// The per-instance path of a placed mitochondrion (pose, glow, phase, the projection's planes and a painting
        /// pixel through the pose) for `count` ids, as CellView and MitoProjector run it; returns a value so none of it
        /// is optimised away.
        /// </summary>
        public static double PlaceInstances(MitoLook look, int count)
        {
            double sink = 0.0;
            for (int id = 1; id <= count; id++)
            {
                InstancePose pose = MitoLook.Pose(look.Data, id, 0.0, id * 0.1f, 0.02f, -id * 0.1f);
                sink += MitoLook.Glow(look.Data, id * 0.25, id);
                sink += MitoLook.Phase(look.Data, id);
                float[] u, v;
                look.Model.Projection.UvPlanes(out u, out v);
                PaintPoint q = look.Model.Projection.PaintPx(pose.ToWorld(look.Model.Centre), pose);
                sink += u[3] + v[3] + q.X + q.Y;
            }
            return sink;
        }

        /// <summary>
        /// `look-time`: builds the mitochondrion model `runs` times from the real look data with a Stopwatch clock and
        /// times the per-instance path; returns the JSON line. Writes no files. Throws ArgumentOutOfRangeException for
        /// runs outside 1..50 and the IO or FormatException of a missing or bad data file.
        /// </summary>
        public static string LookTime(string root, int runs)
        {
            if (runs < LookTimeMinRuns || runs > LookTimeMaxRuns)
                throw new ArgumentOutOfRangeException(nameof(runs), "--runs must be " + LookTimeMinRuns + ".." + LookTimeMaxRuns);
            MitoData data = MitoData.Parse(File.ReadAllText(Path.Combine(DataDir(root), "mitochondrion.txt")));
            var total = new List<double>();
            var shape = new List<double>();
            var perPass = new List<double>();
            var place = new List<double>();
            int passes = 0;
            int before = MitoModel.Builds;
            double sink = 0.0;
            for (int i = 0; i < runs; i++)
            {
                var look = new MitoLook(data, ClockMs);
                BuildTimes t = look.Model.Times;
                passes = t.Passes;
                total.Add(t.TotalMs);
                shape.Add(t.ShapeMs);
                perPass.Add(t.MsPerPass);
                double s0 = ClockMs();
                sink += PlaceInstances(look, LookTimeInstances);
                double s1 = ClockMs();
                place.Add(Math.Max(0.0, s1 - s0) / LookTimeInstances);
            }
            int builds = MitoModel.Builds - before;
            double max = 0.0;
            foreach (double x in total) max = Math.Max(max, x);
            LastSink = sink;
            var sb = new StringBuilder("{");
            sb.Append("\"passes\": ").Append(passes.ToString(CultureInfo.InvariantCulture));
            sb.Append(", \"runs\": ").Append(runs.ToString(CultureInfo.InvariantCulture));
            sb.Append(", \"buildMsMedian\": ").Append(Json.Num(Median(total)));
            sb.Append(", \"buildMsMax\": ").Append(Json.Num(max));
            sb.Append(", \"shapeMsMedian\": ").Append(Json.Num(Median(shape)));
            sb.Append(", \"msPerPassMedian\": ").Append(Json.Num(Median(perPass)));
            sb.Append(", \"placeMsMedian\": ").Append(Json.Num(Median(place)));
            sb.Append(", \"builds\": ").Append(builds.ToString(CultureInfo.InvariantCulture));
            return sb.Append('}').ToString();
        }

        static int Run(List<string> a)
        {
            string root = Path.GetFullPath(Opt(a, "--root", Directory.GetCurrentDirectory()));
            if (a.Count == 0) throw new UsageException(Usage);
            string cmd = a[0];
            a.RemoveAt(0);
            switch (cmd)
            {
                case "test":
                    return Tests.TestRunner.RunAll(root);
                case "replay":
                {
                    if (a.Count != 1) throw new UsageException("replay needs one file");
                    string path = Path.Combine(root, a[0]);
                    RunResult r;
                    try { r = Runs.Replay(Replay.Parse(File.ReadAllText(path)), LoadData(root)); }
                    catch (Exception e) when (e is IOException || e is FormatException || e is UnauthorizedAccessException || e is OverflowException)
                    {
                        Console.Error.WriteLine("cytocoon-sim: " + a[0] + ": " + e.Message);
                        return 1;
                    }
                    Console.WriteLine(r.ReplayJson());
                    return 0;
                }
                case "bots":
                {
                    int seed = Int(Opt(a, "--seed", "1"), "--seed");
                    int runs = Int(Opt(a, "--runs", "1"), "--runs");
                    string policy = Opt(a, "--policy", "random");
                    int max = Int(Opt(a, "--max-frames", Runs.BotMaxFrames.ToString(CultureInfo.InvariantCulture)), "--max-frames");
                    if (a.Count != 0) throw new UsageException("unknown arguments: " + string.Join(" ", a));
                    if (runs < 0) throw new UsageException("--runs must not be negative");
                    Difficulty unused;
                    try { Policies.Create(policy, 0, out unused); }
                    catch (Exception e) when (e is ArgumentException || e is FormatException) { throw new UsageException(e.Message); }
                    GameData data = LoadData(root);
                    var sb = new StringBuilder("{\"runs\": [");
                    for (int i = 0; i < runs; i++)
                    {
                        long s = (long)seed + i;
                        RunResult r = BotRun(policy, s, data, max);
                        if (i > 0) sb.Append(", ");
                        sb.Append("{\"seed\": ").Append(s.ToString(CultureInfo.InvariantCulture));
                        sb.Append(", \"policy\": ").Append(Json.Str(policy));
                        sb.Append(", \"outcome\": ").Append(Json.Str(Outcomes.Id(r.Outcome)));
                        sb.Append(", \"duration\": ").Append(Json.Num((double)r.Frames / Game.StepsPerSecond));
                        sb.Append(", \"progress\": ").Append(Json.Num(r.Progress));
                        sb.Append(", \"memoryMb\": ").Append(Json.Num(r.PeakMemoryMb));
                        sb.Append(", \"frames\": ").Append(r.Frames.ToString(CultureInfo.InvariantCulture));
                        sb.Append(", \"deaths\": ").Append(r.Deaths.ToString(CultureInfo.InvariantCulture));
                        sb.Append(", \"frameMs\": {\"p50\": ").Append(Json.Num(Runs.Percentile(r.FrameMs, 50)));
                        sb.Append(", \"p95\": ").Append(Json.Num(Runs.Percentile(r.FrameMs, 95)));
                        sb.Append(", \"p99\": ").Append(Json.Num(Runs.Percentile(r.FrameMs, 99))).Append('}');
                        sb.Append(", \"checksum\": ").Append(Json.Str(r.Checksum)).Append('}');
                        Console.Error.WriteLine("bots: seed " + s + " " + policy + ": " + Outcomes.Id(r.Outcome) + " after " + r.Frames + " frames, progress " + Json.Num(r.Progress));
                    }
                    Console.WriteLine(sb.Append("]}").ToString());
                    return 0;
                }
                case "record":
                {
                    int seed = Int(Opt(a, "--seed", "1"), "--seed");
                    string policy = Opt(a, "--policy", "greedy");
                    string output = Opt(a, "--out", null);
                    string scriptText = Opt(a, "--script", null);
                    int max = Int(Opt(a, "--max-frames", Runs.BotMaxFrames.ToString(CultureInfo.InvariantCulture)), "--max-frames");
                    if (output == null) throw new UsageException("record needs --out FILE");
                    if (a.Count != 0) throw new UsageException("unknown arguments: " + string.Join(" ", a));
                    SortedDictionary<int, InputFrame> script = null;
                    if (scriptText != null)
                    {
                        try { script = ScriptedPolicy.Parse(scriptText); }
                        catch (Exception e) when (e is FormatException || e is OverflowException) { throw new UsageException("--script: " + e.Message); }
                    }
                    RunResult r = BotRun(policy, seed, LoadData(root), max, script);
                    File.WriteAllText(Path.Combine(root, output), r.Replay.Write());
                    Console.WriteLine(r.ReplayJson());
                    return 0;
                }
                case "look-time":
                {
                    int runs = Int(Opt(a, "--runs", "5"), "--runs");
                    if (a.Count != 0) throw new UsageException("unknown arguments: " + string.Join(" ", a));
                    if (runs < LookTimeMinRuns || runs > LookTimeMaxRuns)
                        throw new UsageException("look-time [--runs N]: N must be " + LookTimeMinRuns + ".." + LookTimeMaxRuns);
                    string json;
                    try { json = LookTime(root, runs); }
                    catch (Exception e) when (e is IOException || e is FormatException || e is UnauthorizedAccessException)
                    {
                        Console.Error.WriteLine("cytocoon-sim: look-time: " + e.Message);
                        return 1;
                    }
                    Console.WriteLine(json);
                    return 0;
                }
                default:
                    throw new UsageException("unknown command " + cmd);
            }
        }

        static RunResult BotRun(string policy, long seed, GameData data, int max, SortedDictionary<int, InputFrame> script = null)
        {
            GC.Collect();
            Func<double> clock = () => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;
            Func<double> memory = () => Environment.WorkingSet / (1024.0 * 1024.0);
            return Runs.Bot(policy, unchecked((ulong)seed), data, max, clock, memory, script);
        }
    }
}
