using System;
using System.IO;
using System.Text.Json;
using Cytocoon.Core;

namespace Cytocoon.Sim.Tests
{
    public static class Fixtures
    {
        public static string TuningText { get { return File.ReadAllText(Path.Combine(Program.DataDir(TestRunner.Root), "tuning.txt")); } }
        public static GameData Data { get { return Program.LoadData(TestRunner.Root); } }

        /// <summary>The real tuning with some keys overridden (appended lines win).</summary>
        public static GameData With(string extraLines) { return new GameData(TuningText + "\n" + extraLines + "\n"); }

        /// <summary>Glues every seam of a full colony (job 076): its next step completes the run.</summary>
        public static void GlueAll(Game g)
        {
            for (int pair = 0; pair < Places.PairCount; pair++) if (g.IsSeam(pair)) g.SetGlue(pair, g.SeamNeed);
        }

        /// <summary>Builds finish on the step they are placed (job 067), for tests of what a new organelle does at once.</summary>
        public const string Instant = "buildFrames = 0\n";

        /// <summary>
        /// A stock no test step empties: 100 000 molecules, far above any parcel, so no shipment is ever sent to a
        /// stocked organelle (job 067, rule 12).
        /// </summary>
        public const int Plenty = 100000 * Game.Milli;

        /// <summary>
        /// Fills every input stock of every organelle now in the cell (job 067), so its machine runs from its stock
        /// each step as it ran from the store before: tests of the machines need no shipments. Returns the game.
        /// </summary>
        public static Game Stocked(Game g, int amount = Plenty)
        {
            for (int i = 0; i < g.Cells[0].Organelles.Count; i++)
            {
                Organelle o = g.Cells[0].Organelles[i];
                foreach (Molecule m in Cell.Inputs(o.Kind)) o.SetStock(m, amount);
                g.Cells[0].Organelles[i] = o;
            }
            return g;
        }

        public static bool HasEvent(Game g, string type)
        {
            foreach (GameEvent e in g.Events) if (e.Type == type) return true;
            return false;
        }

        public static bool HasEvent(RunResult r, string type)
        {
            foreach (GameEvent e in r.Events) if (e.Type == type) return true;
            return false;
        }

        /// <summary>
        /// Tuning lines that make both genes one-step reads (job 066), for tests of what a vacuole or lysosome does:
        /// <see cref="Unlock"/> then reads both genes in two steps.
        /// </summary>
        public const string QuickGenes = "vacuoleGene = 1\nlysosomeGene = 1\nnucleusRate = 1000\nstartNucleotides = 2000\n";

        /// <summary>Reads both genes of a game made with <see cref="QuickGenes"/>: two steps.</summary>
        public static void Unlock(Game g)
        {
            g.Step(InputFrame.PickGene(Kind.Vacuole));
            g.Step(InputFrame.PickGene(Kind.Lysosome));
            Assert.True(g.Cells[0].Unlocked(Kind.Vacuole) && g.Cells[0].Unlocked(Kind.Lysosome), "both genes are read");
        }

        /// <summary>
        /// A scripted input: build kind k every 97th frame, cycling through the kinds, and pick the vacuole gene at
        /// frame 48 and the lysosome gene at frame 2000 (job 066), so the run also reads genes.
        /// </summary>
        public static InputFrame Scripted(int frame)
        {
            if (frame == 48) return InputFrame.PickGene(Kind.Vacuole);
            if (frame == 2000) return InputFrame.PickGene(Kind.Lysosome);
            return frame % 97 == 0 ? new InputFrame(Kinds.All[(frame / 97) % Kinds.Count]) : InputFrame.None;
        }
    }

    public static class RngTests
    {
        [Test]
        public static void FixedSeedGivesKnownNumbers()
        {
            var r = new Rng(1);
            Assert.Equal(0x910a2dec89025cc1UL, r.NextULong(), "1st number of seed 1");
            Assert.Equal(0xbeeb8da1658eec67UL, r.NextULong(), "2nd number of seed 1");
            Assert.Equal(0xf893a2eefb32555eUL, r.NextULong(), "3rd number of seed 1");
            var s = new Rng(12345);
            int[] want = { GoldenRange0, GoldenRange1, GoldenRange2 };
            for (int i = 0; i < want.Length; i++) Assert.Equal(want[i], s.Range(1000), "Range(1000) #" + i + " of seed 12345");
        }

        public const int GoldenRange0 = 944, GoldenRange1 = 597, GoldenRange2 = 405; // checked against an independent Python SplitMix64

        [Test]
        public static void SameSeedSameSequenceAndStateResumes()
        {
            var a = new Rng(42);
            var b = new Rng(42);
            for (int i = 0; i < 1000; i++) Assert.Equal(a.Range(1000), b.Range(1000), "draw " + i);
            var c = new Rng(0) { State = a.State };
            Assert.Equal(a.NextULong(), c.NextULong(), "restored state continues the sequence");
            Assert.True(new Rng(1).NextULong() != new Rng(2).NextULong(), "different seeds differ");
        }

        [Test]
        public static void RangeStaysInBounds()
        {
            var r = new Rng(7);
            var seen = new bool[6];
            for (int i = 0; i < 600; i++)
            {
                int v = r.Range(6);
                Assert.True(v >= 0 && v < 6, "in [0,6)");
                seen[v] = true;
            }
            foreach (bool s in seen) Assert.True(s, "every value comes up");
            Assert.Throws<ArgumentOutOfRangeException>(() => r.Range(0), "Range(0)");
        }
    }

    public static class InputTests
    {
        [Test]
        public static void PackUnpackRoundTrip()
        {
            for (int b = 0; b <= InputFrame.MaxCode; b++) Assert.Equal(b, (int)InputFrame.Unpack((byte)b).Pack(), "round trip " + b);
            Assert.Throws<FormatException>(() => InputFrame.Unpack(InputFrame.MaxCode + 1), "unknown code");
            Assert.Throws<FormatException>(() => InputFrame.Unpack(255), "byte 255");
        }
    }

    public static class ChecksumTests
    {
        [Test]
        public static void SameRunSameChecksum()
        {
            var a = Runs.Bot("greedy-normal", 5, Fixtures.Data, 6000, null, null);
            var b = Runs.Bot("greedy-normal", 5, Fixtures.Data, 6000, null, null);
            Assert.Equal(a.Checksum, b.Checksum, "checksum of two equal runs");
            Assert.Equal(a.Frames, b.Frames, "frames");
            Assert.Equal(16, a.Checksum.Length, "checksum is 16 hex digits");
        }

        [Test]
        public static void ChecksumSeesState()
        {
            var g1 = Fixtures.Data.NewGame(Difficulty.Normal, 1);
            var g2 = Fixtures.Data.NewGame(Difficulty.Normal, 1);
            Assert.Equal(g1.Checksum(), g2.Checksum(), "fresh games");
            g1.Step(new InputFrame(Kind.Ribosome));
            g2.Step(new InputFrame(Kind.Transporter));
            Assert.True(g1.Checksum() != g2.Checksum(), "different builds give different checksums");
            var g3 = Fixtures.Data.NewGame(Difficulty.Normal, 1);
            g3.Step(InputFrame.None);
            var g4 = Fixtures.Data.NewGame(Difficulty.Normal, 1);
            g4.Step(InputFrame.None);
            Assert.Equal(g3.Checksum(), g4.Checksum(), "the same step twice");
            Assert.True(Fixtures.Data.NewGame(Difficulty.Normal, 2).Checksum() != Fixtures.Data.NewGame(Difficulty.Normal, 1).Checksum(), "the seed is in the checksum");
            Assert.True(Fixtures.Data.NewGame(Difficulty.Hard, 1).Checksum() != Fixtures.Data.NewGame(Difficulty.Easy, 1).Checksum(), "the difficulty is in the checksum");
        }

        /// <summary>A golden value: if the rules change on purpose, update it; if it changes on another machine, determinism broke.</summary>
        [Test]
        public static void GoldenChecksum()
        {
            var g = Fixtures.Data.NewGame(Difficulty.Hard, 9);
            for (int i = 0; i < 6000 && g.End == Outcome.None; i++) g.Step(Fixtures.Scripted(i));
            Assert.Equal(GoldenValue, g.Checksum(), "checksum after 6000 scripted frames on hard, seed 9");
        }

        public const string GoldenValue = "08cba85cfce0a07a";   // job 076: the finale (gluing replaces the settling) changes the rules on purpose
    }

    public static class ReplayTests
    {
        [Test]
        public static void RecordThenPlayGivesTheSameRun()
        {
            foreach (string policy in new[] { "random", "greedy-easy", "greedy-hard" })
            {
                RunResult rec = Runs.Bot(policy, 3, Fixtures.Data, 20000, null, null);
                Replay parsed = Replay.Parse(rec.Replay.Write());
                Assert.Equal(rec.Replay.Frames, parsed.Frames, policy + ": frames survive the text format");
                Assert.Equal(rec.Replay.Write(), parsed.Write(), policy + ": write/parse/write is stable");
                RunResult play = Runs.Replay(parsed, Fixtures.Data);
                Assert.Equal(rec.Checksum, play.Checksum, policy + ": checksum of the replay");
                Assert.Equal(rec.Frames, play.Frames, policy + ": frames of the replay");
                Assert.Equal(rec.Events.Count, play.Events.Count, policy + ": events of the replay");
            }
        }

        [Test]
        public static void PlayerFeedsFrameByFrameThenNothing()
        {
            var r = new Replay();
            r.Inputs.Add(0);
            r.Inputs.Add(3);
            var p = new ReplayPlayer(r);
            Assert.Equal(Kind.None, p.Next().Build, "frame 0");
            Assert.Equal(Kind.Ribosome, p.Next().Build, "frame 1");
            Assert.True(p.Finished, "finished");
            Assert.Equal(Kind.None, p.Next().Build, "after the end");
        }

        [Test]
        public static void BadReplaysAreRejected()
        {
            Assert.Throws<FormatException>(() => Replay.Parse("difficulty easy\nseed 1\nframes 0\n"), "no header");
            Assert.Throws<FormatException>(() => Replay.Parse("cytocoon-replay 1\nseed 1\nframes 3\ninput 2*00\n"), "frame count mismatch");
            Assert.Throws<FormatException>(() => Replay.Parse("cytocoon-replay 1\nseed 1\nframes 1\ninput 1*0a\n"), "bad input byte");
            Assert.Throws<FormatException>(() => Replay.Parse("cytocoon-replay 2\n"), "unknown version");
            Assert.Throws<FormatException>(() => Replay.Parse("cytocoon-replay 1\nseed 1\nframes 0\nfoo 3\n"), "unknown line");
        }

        [Test]
        public static void InputRunningOutIsATimeout()
        {
            var r = new Replay { Seed = 1 };
            for (int i = 0; i < 120; i++) r.Inputs.Add(0);
            RunResult res = Runs.Replay(r, Fixtures.Data);
            Assert.Equal(Outcome.Timeout, res.Outcome, "outcome");
            Assert.Equal(120, res.Frames, "frames");
        }

        [Test]
        public static void SmokeReplayMatchesItsExpectFile()
        {
            string dir = Path.Combine(TestRunner.Root, "playtest", "replays");
            RunResult r = Runs.Replay(Replay.Parse(File.ReadAllText(Path.Combine(dir, "001-smoke.replay"))), Fixtures.Data);
            using (JsonDocument expect = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "001-smoke.expect.json"))))
            {
                Assert.Equal(expect.RootElement.GetProperty("outcome").GetString(), Outcomes.Id(r.Outcome), "outcome");
                foreach (JsonElement e in expect.RootElement.GetProperty("events").EnumerateArray())
                    Assert.True(Fixtures.HasEvent(r, e.GetString()), "event " + e.GetString());
            }
        }
    }

    public static class RuleTests
    {
        [Test]
        public static void BuildingCostsAndNeedsSpace()
        {
            var g = Fixtures.With(Fixtures.QuickGenes).NewGame(Difficulty.Normal, 1);
            Fixtures.Unlock(g);   // a vacuole needs its gene read first (job 066)
            int before = g.Cells[0].Organelles.Count, atp = g.Cells[0].Atp;
            g.Step(new InputFrame(Kind.Vacuole));
            Assert.Equal(before + 1, g.Cells[0].Organelles.Count, "one more organelle");
            Assert.Equal(1, g.Cells[0].Count(Kind.Vacuole), "a vacuole");
            Assert.True(g.Cells[0].Atp < atp - g.Tuning.CostAtp[(int)Kind.Vacuole] * Game.Milli + 2000, "ATP paid");
            Assert.True(Fixtures.HasEvent(g, "build"), "build event");
            var full = Fixtures.With(Fixtures.QuickGenes + "spaceBase = 4\nspaceMax = 4").NewGame(Difficulty.Normal, 1);
            Fixtures.Unlock(full);
            full.Step(new InputFrame(Kind.Vacuole));
            Assert.Equal(4, full.Cells[0].Organelles.Count, "no room: nothing built");
            var poor = Fixtures.With(Fixtures.QuickGenes + "startAtp = 0").NewGame(Difficulty.Normal, 1);
            Fixtures.Unlock(poor);
            poor.Step(new InputFrame(Kind.Lysosome));
            Assert.Equal(0, poor.Cells[0].Count(Kind.Lysosome), "too poor: nothing built");
        }

        [Test]
        public static void GreedyCompletesOnEasy()
        {
            RunResult r = Runs.Bot("greedy-easy", 1, Fixtures.Data, Runs.BotMaxFrames, null, null);
            Assert.Equal(Outcome.Complete, r.Outcome, "outcome");
            Assert.True(Fixtures.HasEvent(r, "divide") && Fixtures.HasEvent(r, "goal"), "divide and goal events");
            Assert.Equal(1.0, r.Progress, "progress");
        }

        [Test]
        public static void StarvingOnHardKillsTheCell()
        {
            var g = Fixtures.With("startAtp = 0\nimportGlucose = 0\nstartGlucose = 0\nvirusChance = 0").NewGame(Difficulty.Hard, 1);
            for (int i = 0; i < 5000 && g.End == Outcome.None; i++) g.Step(InputFrame.None);
            Assert.Equal(Outcome.Fail, g.End, "outcome");
            Assert.Equal(1, g.Deaths, "deaths");
            Assert.True(Fixtures.HasEvent(g, "death"), "death event");
        }

        [Test]
        public static void StarvingOnNormalIsASetback()
        {
            var g = Fixtures.With(Fixtures.QuickGenes + "startAtp = 200000\nimportGlucose = 0\nstartGlucose = 0\nvirusChance = 0").NewGame(Difficulty.Normal, 1);
            Fixtures.Unlock(g);
            g.Step(new InputFrame(Kind.Vacuole));
            Assert.Equal(1, g.Cells[0].Count(Kind.Vacuole), "a vacuole was built");
            for (int i = 0; i < 5000; i++) g.Step(InputFrame.None);
            Assert.Equal(Outcome.None, g.End, "still alive");
            Assert.Equal(0, g.Deaths, "no deaths");
            Assert.True(Fixtures.HasEvent(g, "setback"), "setback event");
            Assert.Equal(0, g.Cells[0].Count(Kind.Vacuole), "the newest organelle broke down");
        }

        [Test]
        public static void VirusesComeAndLysosomesClearThem()
        {
            var g = Fixtures.With(Fixtures.QuickGenes + "virusChance = 100\nstartAtp = 100000\nstartAmino = 100000").NewGame(Difficulty.Normal, 4);
            Fixtures.Unlock(g);
            g.Step(new InputFrame(Kind.Lysosome));
            Assert.Equal(1, g.Cells[0].Count(Kind.Lysosome), "a lysosome was built");
            for (int i = 0; i < 1200; i++) g.Step(InputFrame.None);
            Assert.True(Fixtures.HasEvent(g, "virus"), "virus event");
            Assert.True(Fixtures.HasEvent(g, "virus-cleared"), "virus-cleared event");
        }
    }

    public static class WatchdogTests
    {
        [Test]
        public static void NoChangeIsASoftlock()
        {
            // Nucleotides cannot be switched off any more (job 066: importNucleotide below 1 is refused), so the cell
            // starts with a full store and a one-step DNA copy: after about 25 steps the store is full again and
            // nothing changes any more. Job 067: no ATP either, so the store sends no shipment that would still be
            // moving.
            var data = Fixtures.With("importNucleotide = 40\nstartNucleotides = 100000\ndivideNucleotides = 1\nnucleusRate = 1000\nimportGlucose = 0\nimportAmino = 0\noxygenInflow = 0\nstartGlucose = 0\nstartAmino = 0\nstartAtp = 0\nupkeepAtp = 0\nvirusChance = 0\nfoodMin = 100\nfoodMax = 100\noxygenMin = 100\noxygenMax = 100");
            var s = new Session(data.NewGame(Difficulty.Normal, 1), 0);
            for (int i = 0; i < 5000 && !s.Done; i++) s.Tick(InputFrame.None);
            Assert.Equal(Outcome.Softlock, s.Outcome, "outcome");
            Assert.True(s.Game.Cells[0].NucleusIdle && s.Game.Cells[0].Nucleotides == s.Game.Cells[0].Storage, "the nucleus is idle and the store is full");
            Assert.True(s.Game.Frame <= Session.DefaultSoftlockFrames + 30, "after about " + Session.DefaultSoftlockFrames + " frames, not " + s.Game.Frame);
        }

        [Test]
        public static void FrameLimitIsATimeout()
        {
            var s = new Session(Fixtures.Data.NewGame(Difficulty.Normal, 1), 100);
            for (int i = 0; i < 1000 && !s.Done; i++) s.Tick(InputFrame.None);
            Assert.Equal(Outcome.Timeout, s.Outcome, "outcome");
            Assert.Equal(100, s.Game.Frame, "frames");
        }

        sealed class Broken : IPolicy { public InputFrame Decide(Observation v) { throw new InvalidOperationException("boom"); } }

        [Test]
        public static void ErrorsAreACrash()
        {
            var s = new Session(Fixtures.Data.NewGame(Difficulty.Normal, 1), 0);
            s.Tick(new InputFrame((Kind)9));
            Assert.Equal(Outcome.Crash, s.Outcome, "bad input crashes the run");
            var r = new Replay();
            r.Inputs.Add(200);
            Assert.Equal(Outcome.Crash, Runs.Replay(r, Fixtures.Data).Outcome, "bad replay byte crashes the replay");
            Assert.Equal(Outcome.Crash, Runs.Bot("nonsense", 1, Fixtures.Data, 100, null, null).Outcome, "unknown policy");
        }

        [Test]
        public static void BotsNeverSoftlockOrCrash()
        {
            foreach (string p in Policies.Names)
                for (ulong seed = 1; seed <= 3; seed++)
                {
                    RunResult r = Runs.Bot(p, seed, Fixtures.Data, Runs.BotMaxFrames, null, null);
                    Assert.True(r.Outcome != Outcome.Crash && r.Outcome != Outcome.Softlock, p + " seed " + seed + ": " + Outcomes.Id(r.Outcome));
                }
        }
    }

    public static class TuningTests
    {
        [Test]
        public static void DifficultyOverrides()
        {
            Assert.True(Tuning.Parse(Fixtures.TuningText, Difficulty.Hard).CanDie, "hard can die");
            Assert.True(!Tuning.Parse(Fixtures.TuningText, Difficulty.Normal).CanDie, "normal cannot");
            Assert.True(Tuning.Parse(Fixtures.TuningText, Difficulty.Hard).VirusChance > Tuning.Parse(Fixtures.TuningText, Difficulty.Easy).VirusChance, "more viruses on hard");
            Assert.Throws<FormatException>(() => Tuning.Parse("goalCells = 1", Difficulty.Normal), "missing keys");
            Assert.Throws<FormatException>(() => Tuning.Parse("goalCells = x", Difficulty.Normal), "not a number");
        }
    }
}
