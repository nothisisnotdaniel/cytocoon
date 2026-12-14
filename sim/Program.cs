using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Cytocoon.Core;

namespace Cytocoon.Sim
{
    /// <summary>
    /// Headless host: `test`, `replay FILE`, `bots --seed S --runs N --policy P`, `record --seed S --policy P --out FILE`.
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

        static int Run(List<string> a)
        {
            string root = Path.GetFullPath(Opt(a, "--root", Directory.GetCurrentDirectory()));
            if (a.Count == 0) throw new UsageException("usage: test | replay FILE | bots --seed S --runs N --policy P | record --seed S --policy P --out FILE");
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
                    int max = Int(Opt(a, "--max-frames", Runs.BotMaxFrames.ToString(CultureInfo.InvariantCulture)), "--max-frames");
                    if (output == null) throw new UsageException("record needs --out FILE");
                    if (a.Count != 0) throw new UsageException("unknown arguments: " + string.Join(" ", a));
                    RunResult r = BotRun(policy, seed, LoadData(root), max);
                    File.WriteAllText(Path.Combine(root, output), r.Replay.Write());
                    Console.WriteLine(r.ReplayJson());
                    return 0;
                }
                default:
                    throw new UsageException("unknown command " + cmd);
            }
        }

        static RunResult BotRun(string policy, long seed, GameData data, int max)
        {
            GC.Collect();
            Func<double> clock = () => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;
            Func<double> memory = () => Environment.WorkingSet / (1024.0 * 1024.0);
            return Runs.Bot(policy, unchecked((ulong)seed), data, max, clock, memory);
        }
    }
}
