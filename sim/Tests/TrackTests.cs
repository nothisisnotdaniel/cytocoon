using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Cytocoon.Core;
using Cytocoon.Look;

namespace Cytocoon.Sim.Tests
{
    /// <summary>Helpers of the job 067 tests: click placement, construction, cytoskeleton tracks and shipments.</summary>
    public static class TrackFixtures
    {
        /// <summary>Plenty of ATP and amino acids for several builds and tracks (storage raised so the store holds them).</summary>
        public const string Rich = "storageBase = 2000\nstartAtp = 1500000\nstartAmino = 1500000\n";

        /// <summary>A fresh normal game, seed 1, with extra tuning lines.</summary>
        public static Game Game(string extra = "") { return Fixtures.With(extra).NewGame(Difficulty.Normal, 1); }

        public static Organelle ById(Game g, int id) { return g.Cells[0].Organelles[g.Cells[0].IndexOf(id)]; }

        public static int Last(Game g) { return g.Cells[0].Organelles[g.Cells[0].Organelles.Count - 1].Id; }

        /// <summary>The events of the last step (those of its frame).</summary>
        public static List<GameEvent> StepEvents(Game g, InputFrame f)
        {
            int before = g.Events.Count;
            g.Step(f);
            return g.Events.GetRange(before, g.Events.Count - before);
        }

        public static GameEvent? Find(List<GameEvent> events, string type)
        {
            foreach (GameEvent e in events) if (e.Type == type) return e;
            return null;
        }

        public static int CountOf(List<GameEvent> events, string type)
        {
            int n = 0;
            foreach (GameEvent e in events) if (e.Type == type) n++;
            return n;
        }

        /// <summary>
        /// Steps game a with input f and twin b (made the same way) with no input, and checks the input changed no
        /// state: StateHash(false) is equal afterwards. Returns a's events of the step.
        /// </summary>
        public static List<GameEvent> NoChange(Game a, Game b, InputFrame f, string what)
        {
            Assert.Equal(b.StateHash(false).Hex, a.StateHash(false).Hex, what + ": the twins start equal");
            List<GameEvent> ev = StepEvents(a, f);
            b.Step(InputFrame.None);
            Assert.Equal(b.StateHash(false).Hex, a.StateHash(false).Hex, what + ": the refused input changed no state");
            return ev;
        }
    }

    /// <summary>AC-1: the 64-bit input and replay version 2.</summary>
    public static class PackedInputTests
    {
        [Test]
        public static void EveryInputKindSurvivesPackAndUnpack()
        {
            foreach (Kind k in Kinds.All)
                foreach (int x in new[] { -32767, 0, 32767 })
                    foreach (int y in new[] { -32767, 0, 32767 })
                    {
                        InputFrame f = InputFrame.Unpack(InputFrame.PlaceAt(k, x, y).Pack());
                        Assert.True(f.Place == k && f.X == x && f.Y == y && f.Actions == 1, "place " + Kinds.Id(k) + " at " + x + ", " + y);
                    }
            InputFrame t = InputFrame.Unpack(InputFrame.LayTrack(1, 65535).Pack());
            Assert.True(t.IsTrack && !t.Remove && t.TrackA == 1 && t.TrackB == 65535, "track 1-65535");
            InputFrame r = InputFrame.Unpack(InputFrame.RemoveTrack(65535, 1).Pack());
            Assert.True(r.IsTrack && r.Remove && r.TrackA == 65535 && r.TrackB == 1, "remove-track 65535-1");
            Assert.Equal(10UL | 3UL << 8 | 32768UL << 16 | 32768UL << 32, InputFrame.PlaceAt(Kind.Ribosome, 0, 0).Pack(), "the place layout of rule 17");
            Assert.Equal(11UL | 2UL << 16 | 7UL << 32, InputFrame.LayTrack(2, 7).Pack(), "the track layout of rule 17");
            Assert.Equal(12UL | 2UL << 16 | 7UL << 32, InputFrame.RemoveTrack(2, 7).Pack(), "the remove-track layout of rule 17");
        }

        [Test]
        public static void OldCodesPackAsToday()
        {
            Assert.Equal(0UL, InputFrame.None.Pack(), "nothing");
            foreach (Kind k in Kinds.All)
                Assert.Equal(k == Kind.Peroxisome ? 13UL : (ulong)(int)k, new InputFrame(k).Pack(), "auto build " + Kinds.Id(k) + " (job 070: the peroxisome is code 13, 7 stays grow)");
            Assert.Equal(7UL, InputFrame.GrowMembrane.Pack(), "grow");
            Assert.Equal(8UL, InputFrame.PickGene(Kind.Vacuole).Pack(), "vacuole gene");
            Assert.Equal(9UL, InputFrame.PickGene(Kind.Lysosome).Pack(), "lysosome gene");
            for (ulong c = 0; c <= InputFrame.MaxCode; c++) Assert.Equal(c, InputFrame.Unpack(c).Pack(), "code " + c);
        }

        [Test]
        public static void MalformedInputsAreRefused()
        {
            ulong centre = 32768UL << 16 | 32768UL << 32;
            Assert.Throws<FormatException>(() => InputFrame.Unpack(15), "code 15 (job 070: 13 and 14 are the peroxisome's)");
            Assert.Throws<FormatException>(() => InputFrame.Unpack(10UL | centre), "a place with kind 0");
            Assert.Throws<FormatException>(() => InputFrame.Unpack(10UL | 8UL << 8 | centre), "a place with kind 8 (job 070: 7 is the peroxisome)");
            Assert.Throws<FormatException>(() => InputFrame.Unpack(11UL | 0UL << 16 | 5UL << 32), "a track with id 0");
            Assert.Throws<FormatException>(() => InputFrame.Unpack(12UL | 5UL << 16 | 0UL << 32), "a remove-track with id 0");
            Assert.Throws<FormatException>(() => InputFrame.Unpack(4UL << 48), "cell 5");
            Assert.Throws<FormatException>(() => InputFrame.Unpack(11UL | 1UL << 16 | 2UL << 32 | 1UL << 56), "a track with bit 56");
            Assert.Throws<FormatException>(() => InputFrame.Unpack(3UL | 1UL << 8), "an old code with other bits");
        }

        [Test]
        public static void VersionOneStillParses()
        {
            Replay r = Replay.Parse("cytocoon-replay 1\ndifficulty easy\nseed 3\nframes 5\ninput 1*01 2*00 1*07 1*09\n");
            Assert.Equal(5, r.Frames, "frames");
            Assert.Equal(Difficulty.Easy, r.Difficulty, "difficulty");
            Assert.True(r.At(0).Build == Kind.Transporter && r.At(3).Grow && r.At(4).Gene == Kind.Lysosome, "the one-byte codes");
            Assert.Throws<FormatException>(() => Replay.Parse("cytocoon-replay 1\ndifficulty easy\nseed 3\nframes 1\ninput 1*0a\n"), "version 1 has codes 0 to 9 only");
            Assert.True(Replay.Parse(r.Write()).Write().StartsWith("cytocoon-replay 2\n", StringComparison.Ordinal), "replays are written as version 2");
        }

        [Test]
        public static void VersionTwoWithEveryKindReplaysToTheSameChecksum()
        {
            var rec = new Recorder(Difficulty.Normal, 1);
            Game g = Fixtures.Data.NewGame(Difficulty.Normal, 1);
            var script = new[]
            {
                InputFrame.PlaceAt(Kind.Mitochondrion, -200, 0), new InputFrame(Kind.Ribosome), InputFrame.LayTrack(1, 2),
                InputFrame.RemoveTrack(2, 1), InputFrame.GrowMembrane, InputFrame.PickGene(Kind.Vacuole), InputFrame.PlaceAt(Kind.Transporter, -300, -300),
                InputFrame.LayTrack(1, 3)
            };
            for (int i = 0; i < 600; i++)
            {
                InputFrame f = i % 40 == 0 && i / 40 < script.Length ? script[i / 40] : InputFrame.None;
                rec.Add(f);
                g.Step(f);
            }
            string text = rec.Replay.Write();
            Replay back = Replay.Parse(text);
            Assert.Equal(text, back.Write(), "write, parse, write gives the same text");
            RunResult run = Runs.Replay(back, Fixtures.Data);
            Assert.Equal(g.Checksum(), run.Checksum, "the replay gives the recorded run's checksum");
            Assert.True(Fixtures.HasEvent(run, "track") && Fixtures.HasEvent(run, "track-removed") && Fixtures.HasEvent(run, "place-blocked"), "the replay has the new paths");
        }
    }

    /// <summary>AC-2 to AC-6: placement, construction, refusals, PlaceCheck and the auto spots.</summary>
    public static class PlacementTests
    {
        /// <summary>AC-2: a valid place pays, stands under construction for buildFrames steps and does nothing until built.</summary>
        [Test]
        public static void PlaceBuildsUnderConstruction()
        {
            const string extra = TrackFixtures.Rich + "virusChance = 0\n";
            Game a = TrackFixtures.Game(extra), b = TrackFixtures.Game(extra);
            List<GameEvent> ev = TrackFixtures.StepEvents(a, InputFrame.PlaceAt(Kind.Mitochondrion, -200, 0));
            b.Step(InputFrame.None);
            Assert.Equal("mitochondrion", TrackFixtures.Find(ev, "build")?.Text, "build event with the kind id");
            Organelle m = a.Cells[0].Organelles[a.Cells[0].Organelles.Count - 1];
            Assert.True(m.Kind == Kind.Mitochondrion && m.X == -200 && m.Y == 0 && !m.Built, "the mitochondrion stands at (-200, 0), under construction");
            Assert.Equal(a.Tuning.BuildFrames, m.BuildLeft, "its timer starts on the next step");
            int costAtp = a.Tuning.CostAtp[(int)Kind.Mitochondrion] * Game.Milli, costAmino = a.Tuning.CostAmino[(int)Kind.Mitochondrion] * Game.Milli;
            int built = -1;
            for (int s = 1; s <= a.Tuning.BuildFrames + 5; s++)
            {
                if (built < 0)
                {
                    Assert.Equal(b.Cells[0].Atp - costAtp, a.Cells[0].Atp, "step " + s + ": ATP differs by the cost only (no upkeep, no work under construction)");
                    Assert.Equal(b.Cells[0].Amino - costAmino, a.Cells[0].Amino, "step " + s + ": amino acids differ by the cost only");
                    Assert.Equal(2, a.Cells[0].Count(Kind.Mitochondrion), "Count includes it");
                    Assert.Equal(1, a.Cells[0].Built(Kind.Mitochondrion), "Built excludes it");
                    foreach (Shipment x in a.Cells[0].Shipments) Assert.True(x.To != m.Id, "no shipment to it under construction");
                }
                List<GameEvent> e = TrackFixtures.StepEvents(a, InputFrame.None);
                b.Step(InputFrame.None);
                int n = TrackFixtures.CountOf(e, "built");
                if (n > 0)
                {
                    Assert.Equal(-1, built, "built is emitted once");
                    Assert.Equal(1, n, "one built event");
                    Assert.Equal("mitochondrion", TrackFixtures.Find(e, "built")?.Text, "built event with the kind id");
                    built = s;
                }
            }
            Assert.Equal(a.Tuning.BuildFrames, built, "built after exactly buildFrames steps");
            Assert.Equal(2, a.Cells[0].Built(Kind.Mitochondrion), "built now");
        }

        [Test]
        public static void AVacuoleAddsStorageOnlyOnceBuilt()
        {
            Game g = TrackFixtures.Game(Fixtures.QuickGenes + TrackFixtures.Rich + "buildFrames = 30\n");
            Fixtures.Unlock(g);
            int storage = g.Cells[0].Storage;
            g.Step(InputFrame.PlaceAt(Kind.Vacuole, -200, 0));
            Assert.Equal(1, g.Cells[0].Count(Kind.Vacuole), "the vacuole is placed");
            for (int i = 0; i < 29; i++)
            {
                Assert.Equal(storage, g.Cells[0].Storage, "no storage under construction (step " + i + ")");
                g.Step(InputFrame.None);
            }
            Assert.Equal(storage, g.Cells[0].Storage, "no storage on the last step under construction");
            g.Step(InputFrame.None);
            Assert.Equal(storage + g.Tuning.StoragePerVacuole * Game.Milli, g.Cells[0].Storage, "storage once built");
        }

        [Test]
        public static void BuildFramesZeroBuildsAtOnce()
        {
            Game g = TrackFixtures.Game(Fixtures.Instant + TrackFixtures.Rich);
            List<GameEvent> ev = TrackFixtures.StepEvents(g, InputFrame.PlaceAt(Kind.Mitochondrion, -200, 0));
            Assert.True(TrackFixtures.Find(ev, "build") != null && TrackFixtures.Find(ev, "built") != null, "build and built in the same step");
            Assert.Equal(2, g.Cells[0].Built(Kind.Mitochondrion), "built");
        }

        /// <summary>AC-3: a transporter moves onto the wall along its angle; one near the centre is refused.</summary>
        [Test]
        public static void ATransporterSnapsToTheWall()
        {
            Game g = TrackFixtures.Game(TrackFixtures.Rich);
            int d = Geometry.Distance(0, 0, 300, 300);
            int wx = 300 * g.Tuning.WallRadius / d;
            g.Step(InputFrame.PlaceAt(Kind.Transporter, 300, 300));
            Organelle t = g.Cells[0].Organelles[g.Cells[0].Organelles.Count - 1];
            Assert.True(t.Kind == Kind.Transporter && t.X == wx && t.Y == wx, "on the wall at (" + wx + ", " + wx + "), not (" + t.X + ", " + t.Y + ")");
            Assert.Equal(243, wx, "300 × 344 / 424, whole-number division");
            Game h = TrackFixtures.Game(TrackFixtures.Rich), twin = TrackFixtures.Game(TrackFixtures.Rich);
            List<GameEvent> ev = TrackFixtures.NoChange(h, twin, InputFrame.PlaceAt(Kind.Transporter, 100, 0), "(100, 0)");
            Assert.Equal("transporter not-wall", TrackFixtures.Find(ev, "place-blocked")?.Text, "not-wall");
        }

        static void Refused(string extra, bool unlock, InputFrame f, string detail)
        {
            Game a = TrackFixtures.Game(extra), b = TrackFixtures.Game(extra);
            if (unlock) { Fixtures.Unlock(a); Fixtures.Unlock(b); }
            List<GameEvent> ev = TrackFixtures.NoChange(a, b, f, detail);
            Assert.Equal(detail, TrackFixtures.Find(ev, "place-blocked")?.Text, "the place-blocked detail");
            Assert.True(TrackFixtures.Find(ev, "build") == null, detail + ": nothing built");
        }

        /// <summary>AC-4: every refusal reason of rule 2, with no state change; a place after the end emits nothing.</summary>
        [Test]
        public static void EachRefusalReasonChangesNothing()
        {
            Refused(TrackFixtures.Rich, false, InputFrame.PlaceAt(Kind.Vacuole, -200, 0), "vacuole locked");
            Refused(TrackFixtures.Rich + "spaceBase = 6\nstartRibosomes = 2\nstartMitochondria = 2\n", false, InputFrame.PlaceAt(Kind.Mitochondrion, -200, 0), "mitochondrion no-room");
            Refused("startAtp = 0\n", false, InputFrame.PlaceAt(Kind.Mitochondrion, -200, 0), "mitochondrion short-atp");
            Refused("startAmino = 0\n", false, InputFrame.PlaceAt(Kind.Mitochondrion, -200, 0), "mitochondrion short-amino");
            Refused(TrackFixtures.Rich, false, InputFrame.PlaceAt(Kind.Transporter, 100, 0), "transporter not-wall");
            Refused(TrackFixtures.Rich, false, InputFrame.PlaceAt(Kind.Mitochondrion, 0, 0), "mitochondrion nucleus");
            Refused(TrackFixtures.Rich, false, InputFrame.PlaceAt(Kind.Mitochondrion, 0, -300), "mitochondrion wall");
            Refused(TrackFixtures.Rich, false, InputFrame.PlaceAt(Kind.Mitochondrion, 180, -130), "mitochondrion crowded ribosome");
            Refused(TrackFixtures.Rich, false, InputFrame.PlaceAt(Kind.Ribosome, 242, 0), "ribosome crowded mitochondrion");
        }

        [Test]
        public static void APlaceAfterTheEndEmitsNothing()
        {
            Game g = Fixtures.With("startAtp = 0\nimportGlucose = 0\nstartGlucose = 0\nvirusChance = 0").NewGame(Difficulty.Hard, 1);
            for (int i = 0; i < 5000 && g.End == Outcome.None; i++) g.Step(InputFrame.None);
            Assert.Equal(Outcome.Fail, g.End, "the game is over");
            string hash = g.Checksum();
            int events = g.Events.Count;
            g.Step(InputFrame.PlaceAt(Kind.Mitochondrion, -200, 0));
            g.Step(InputFrame.LayTrack(1, 2));
            Assert.Equal(events, g.Events.Count, "no event after the end");
            Assert.Equal(hash, g.Checksum(), "no change after the end");
        }

        /// <summary>AC-5: PlaceCheck agrees with the rules on a grid, for every kind, and changes no state.</summary>
        [Test]
        public static void PlaceCheckAgreesWithTheRules()
        {
            Tuning t = Tuning.Parse(Fixtures.TuningText + "\n" + Fixtures.QuickGenes + TrackFixtures.Rich, Difficulty.Normal);
            Game probe = new Game(t, 1);
            Fixtures.Unlock(probe);
            var v = new Observation(probe);
            string hash = probe.Checksum();
            var reasons = new HashSet<string>();
            foreach (Kind k in Kinds.All)
                for (int x = -400; x <= 400; x += 20)
                    for (int y = -400; y <= 400; y += 20)
                    {
                        PlaceResult r = v.PlaceCheck(k, x, y);
                        reasons.Add(r.Reason ?? "allowed");
                        Game g = new Game(t, 1);
                        Fixtures.Unlock(g);
                        List<GameEvent> ev = TrackFixtures.StepEvents(g, InputFrame.PlaceAt(k, x, y));
                        string where = Kinds.Id(k) + " at " + x + ", " + y;
                        if (r.Allowed)
                        {
                            Organelle o = g.Cells[0].Organelles[g.Cells[0].Organelles.Count - 1];
                            Assert.True(g.Cells[0].Organelles.Count == 5 && o.Kind == k && o.X == r.X && o.Y == r.Y, where + ": placed at the checked spot (" + r.X + ", " + r.Y + ")");
                        }
                        else
                        {
                            Assert.Equal(r.Detail(k), TrackFixtures.Find(ev, "place-blocked")?.Text, where + ": the same refusal");
                            Assert.Equal(4, g.Cells[0].Organelles.Count, where + ": nothing placed");
                        }
                    }
            Assert.Equal(hash, probe.Checksum(), "PlaceCheck changed no state");
            foreach (string reason in new[] { "allowed", "not-wall", "nucleus", "wall", "crowded" })
                Assert.True(reasons.Contains(reason), "the grid meets " + reason);
        }

        /// <summary>The free candidate nearest a point among those allowed by the spots placed so far, as rule 5 says.</summary>
        static Spot AutoSpot(Tuning t, Kind k, List<Organelle> placed)
        {
            var g = new Game(t, 1);
            List<Spot> candidates = g.Cells[0].Candidates(k);
            Spot first = new Spot(0, 0);
            foreach (Organelle o in placed) if (o.Kind == Kind.Transporter) { first = new Spot(o.X, o.Y); break; }
            Spot best = new Spot(int.MinValue, int.MinValue);
            long bestD = long.MaxValue;
            foreach (Spot c in candidates)
            {
                int d = Geometry.Distance(0, 0, c.X, c.Y);
                if (k != Kind.Transporter && (d < t.NearestRadius(k) || d > t.FarthestRadius(k))) continue;
                bool free = true;
                foreach (Organelle o in placed)
                    if (Geometry.Distance(c.X, c.Y, o.X, o.Y) < t.Size[(int)k] + t.Size[(int)o.Kind] + t.PlaceGap) free = false;
                if (!free) continue;
                if (k == Kind.Transporter) return c;
                long dx = c.X - first.X, dy = c.Y - first.Y;
                if (dx * dx + dy * dy < bestD) { bestD = dx * dx + dy * dy; best = c; }
            }
            return best;
        }

        /// <summary>AC-6: auto spots, the starters, and a full grown cell of auto builds with no overlap.</summary>
        [Test]
        public static void AutoSpotsPlaceEveryOrganelle()
        {
            Tuning t = Tuning.Parse(Fixtures.TuningText + "\n" + Fixtures.Instant + TrackFixtures.Rich + "startLipids = 1000000\nvirusChance = 0\n", Difficulty.Normal);
            var g = new Game(t, 1);
            Kind[] starters = { Kind.Transporter, Kind.Mitochondrion, Kind.Ribosome, Kind.Er };
            var placed = new List<Organelle>();
            for (int i = 0; i < 4; i++)
            {
                Organelle o = g.Cells[0].Organelles[i];
                Assert.True(o.Id == i + 1 && o.Kind == starters[i] && o.Starter && o.Built, "starter " + (i + 1) + " is a built " + Kinds.Id(starters[i]));
                Spot s = AutoSpot(t, o.Kind, placed);
                Assert.True(o.X == s.X && o.Y == s.Y, "starter " + o.Id + " stands at its auto spot (" + s.X + ", " + s.Y + "), not (" + o.X + ", " + o.Y + ")");
                placed.Add(o);
            }
            while (g.Cells[0].Space < t.SpaceMax) g.Step(InputFrame.GrowMembrane);
            Kind[] turn = { Kind.Transporter, Kind.Mitochondrion, Kind.Ribosome, Kind.Er };
            for (int n = 0; g.Cells[0].Organelles.Count < t.SpaceMax; n++)
            {
                Kind k = turn[n % 4];
                PlaceResult expect = g.Cells[0].CheckSpotAuto(k);
                Assert.True(expect.Allowed, "a free auto spot for " + Kinds.Id(k) + " number " + (g.Cells[0].Organelles.Count + 1));
                g.Step(new InputFrame(k));
                Organelle o = g.Cells[0].Organelles[g.Cells[0].Organelles.Count - 1];
                Assert.True(o.Kind == k && o.X == expect.X && o.Y == expect.Y, "code " + (int)k + " places at the auto spot");
            }
            for (int i = 0; i < g.Cells[0].Organelles.Count; i++)
                for (int j = i + 1; j < g.Cells[0].Organelles.Count; j++)
                {
                    Organelle a = g.Cells[0].Organelles[i], b = g.Cells[0].Organelles[j];
                    Assert.True(Geometry.Distance(a.X, a.Y, b.X, b.Y) >= t.Size[(int)a.Kind] + t.Size[(int)b.Kind] + t.PlaceGap,
                                "the footprints of " + a.Id + " and " + b.Id + " do not overlap");
                }
            Assert.Equal(t.SpaceMax, g.Cells[0].Organelles.Count, "the cell is full");
        }

        [Test]
        public static void NoFreeAutoSpotIsNoSpot()
        {
            Game g = TrackFixtures.Game(Fixtures.Instant + TrackFixtures.Rich + "startLipids = 1000000\nvirusChance = 0\n");
            while (g.Cells[0].Space < g.Tuning.SpaceMax) g.Step(InputFrame.GrowMembrane);
            string last = null;
            for (int i = 0; i < 40 && last == null; i++)
            {
                List<GameEvent> ev = TrackFixtures.StepEvents(g, new InputFrame(Kind.Mitochondrion));
                GameEvent? b = TrackFixtures.Find(ev, "place-blocked");
                if (b != null) last = b.Value.Text;
            }
            Assert.True(last == "mitochondrion no-spot" || last == "mitochondrion no-room", "auto builds end with no-spot or no-room, got " + last);
        }
    }

    /// <summary>AC-7 and AC-8: laying and removing tracks.</summary>
    public static class TrackRuleTests
    {
        [Test]
        public static void ATrackCostsItsLength()
        {
            Game a = TrackFixtures.Game(), b = TrackFixtures.Game();
            Organelle t = TrackFixtures.ById(a, 1), m = TrackFixtures.ById(a, 2);
            int length = Geometry.Distance(t.X, t.Y, m.X, m.Y);
            int cost = Math.Max(1, (int)Math.Ceiling(length * a.Tuning.TrackAminoPerUnit / 100.0));
            List<GameEvent> ev = TrackFixtures.StepEvents(a, InputFrame.LayTrack(1, 2));
            b.Step(InputFrame.None);
            Assert.Equal("transporter-mitochondrion " + cost, TrackFixtures.Find(ev, "track")?.Text, "track event with the kinds and the cost");
            Assert.Equal(1, a.Cells[0].Tracks.Count, "one track");
            Assert.True(a.Cells[0].Tracks[0].A == 1 && a.Cells[0].Tracks[0].B == 2 && a.Cells[0].Tracks[0].Length == length && a.Cells[0].Tracks[0].Cost == cost, "the track's ids, length and cost");
            Assert.Equal(b.Cells[0].Amino - cost * Game.Milli, a.Cells[0].Amino, "it paid its cost");
            Assert.Equal(1, a.Cells[0].TrackCost(1), "a short track still costs 1");
            Assert.Equal(Math.Max(1, (250 * a.Tuning.TrackAminoPerUnit + 99) / 100), a.Cells[0].TrackCost(250), "the cost rounds up");
        }

        static void Blocked(Game a, Game b, InputFrame f, string reason)
        {
            List<GameEvent> ev = TrackFixtures.NoChange(a, b, f, reason);
            Assert.Equal(reason, TrackFixtures.Find(ev, "track-blocked")?.Text, "track-blocked " + reason);
        }

        static Game Laid(string extra, params int[] pairs)
        {
            Game g = TrackFixtures.Game(extra);
            for (int i = 0; i < pairs.Length; i += 2) g.Step(InputFrame.LayTrack(pairs[i], pairs[i + 1]));
            return g;
        }

        [Test]
        public static void EachTrackRefusalChangesNothing()
        {
            Blocked(TrackFixtures.Game(), TrackFixtures.Game(), InputFrame.LayTrack(1, 1), "same");
            Blocked(TrackFixtures.Game(), TrackFixtures.Game(), InputFrame.LayTrack(1, 99), "missing");
            Blocked(Laid("", 1, 2), Laid("", 1, 2), InputFrame.LayTrack(2, 1), "joined");
            const string across = Fixtures.Instant + TrackFixtures.Rich;
            Game a = TrackFixtures.Game(across), b = TrackFixtures.Game(across);
            a.Step(InputFrame.PlaceAt(Kind.Mitochondrion, -200, 0));
            b.Step(InputFrame.PlaceAt(Kind.Mitochondrion, -200, 0));
            Blocked(a, b, InputFrame.LayTrack(1, 5), "nucleus");
            Blocked(TrackFixtures.Game("startAmino = 0\n"), TrackFixtures.Game("startAmino = 0\n"), InputFrame.LayTrack(1, 2), "short-amino");
        }

        [Test]
        public static void TooManyTracksAreRefused()
        {
            const string extra = Fixtures.Instant + TrackFixtures.Rich + "trackMax = 8\nvirusChance = 0\n";
            Func<Game> make = () =>
            {
                Game g = TrackFixtures.Game(extra);
                g.Step(InputFrame.PlaceAt(Kind.Ribosome, 0, -250));
                g.Step(InputFrame.PlaceAt(Kind.Ribosome, -200, -100));
                for (int a = 1; a <= g.Cells[0].Organelles.Count && g.Cells[0].Tracks.Count < 8; a++)
                    for (int c = a + 1; c <= g.Cells[0].Organelles.Count && g.Cells[0].Tracks.Count < 8; c++)
                    {
                        int len, cost;
                        if (g.Cells[0].CheckTrack(a, c, out len, out cost) == null) g.Step(InputFrame.LayTrack(a, c));
                    }
                return g;
            };
            Game x = make(), y = make();
            Assert.Equal(8, x.Cells[0].Tracks.Count, "trackMax tracks laid");
            int fa = 0, fb = 0;
            for (int a = 1; a <= x.Cells[0].Organelles.Count && fa == 0; a++)
                for (int c = a + 1; c <= x.Cells[0].Organelles.Count && fa == 0; c++)
                {
                    bool joined = x.Cells[0].Tracks.Exists(t => t.Joins(a, c));
                    Organelle oa = TrackFixtures.ById(x, a), oc = TrackFixtures.ById(x, c);
                    if (!joined && !Geometry.PassesWithin(oa.X, oa.Y, oc.X, oc.Y, x.Tuning.NucleusRadius)) { fa = a; fb = c; }
                }
            Assert.True(fa > 0, "a free pair is left");
            Blocked(x, y, InputFrame.LayTrack(fa, fb), "too-many");
        }

        [Test]
        public static void EitherEndMayBeUnderConstruction()
        {
            Game g = TrackFixtures.Game(TrackFixtures.Rich);
            g.Step(InputFrame.PlaceAt(Kind.Ribosome, 0, -250));
            Assert.True(!TrackFixtures.ById(g, 5).Built, "the ribosome is under construction");
            List<GameEvent> ev = TrackFixtures.StepEvents(g, InputFrame.LayTrack(5, 1));
            Assert.True(TrackFixtures.Find(ev, "track") != null, "the track is laid");
        }

        /// <summary>AC-8: removing a track refunds part of its cost, capped at storage; a missing track changes nothing.</summary>
        [Test]
        public static void RemovingATrackRefunds()
        {
            Game a = Laid("", 1, 2), b = Laid("", 1, 2);
            int cost = a.Cells[0].Tracks[0].Cost, refund = cost * a.Tuning.TrackRefundPercent / 100;
            List<GameEvent> ev = TrackFixtures.StepEvents(a, InputFrame.RemoveTrack(2, 1));
            b.Step(InputFrame.None);
            Assert.Equal(refund.ToString(CultureInfo.InvariantCulture), TrackFixtures.Find(ev, "track-removed")?.Text, "track-removed with the refund");
            Assert.Equal(0, a.Cells[0].Tracks.Count, "the track is gone");
            Assert.Equal(b.Cells[0].Amino + refund * Game.Milli, a.Cells[0].Amino, "the refund went into the store");
            Assert.Equal(2, a.Cells[0].TrackRefund(5), "floor(5 × 50 / 100)");

            Game full = Laid("startAmino = 1000000\nimportAmino = 100000\n", 1, 2);
            full.Step(InputFrame.None);
            Assert.Equal(full.Cells[0].Storage, full.Cells[0].Amino, "the store is full");
            full.Step(InputFrame.RemoveTrack(1, 2));
            Assert.Equal(full.Cells[0].Storage, full.Cells[0].Amino, "the refund is capped at storage");

            Game c = TrackFixtures.Game(), d = TrackFixtures.Game();
            List<GameEvent> missing = TrackFixtures.NoChange(c, d, InputFrame.RemoveTrack(1, 2), "not-found");
            Assert.Equal("not-found", TrackFixtures.Find(missing, "track-blocked")?.Text, "track-blocked not-found");
        }
    }

    /// <summary>AC-9 to AC-12: logistics, its payoff, setbacks and the checksum.</summary>
    public static class LogisticsTests
    {
        static int Supply(Game g, Organelle o)
        {
            int s = 100;
            foreach (Molecule m in Cell.Inputs(o.Kind)) s = Math.Min(s, Math.Min(100, g.Tuning.ParcelSteps * 100 / g.Cells[0].RouteTo(g.Cells[0].IndexOf(o.Id), m).Trip));
            return s;
        }

        /// <summary>AC-9: a transporter and a ribosome 250 apart: the drift trip, the supply, one shipment at a time, then the track trip.</summary>
        [Test]
        public static void TripsAndSupplyFollowRulesElevenAndTwelve()
        {
            Game g = TrackFixtures.Game(Fixtures.Instant + TrackFixtures.Rich + "virusChance = 0\n");
            g.Step(InputFrame.PlaceAt(Kind.Ribosome, 144, -150));
            Organelle r = TrackFixtures.ById(g, 5), t = TrackFixtures.ById(g, 1);
            Assert.Equal(250, Geometry.Distance(t.X, t.Y, r.X, r.Y), "250 rule units apart");
            Route amino = g.Cells[0].RouteTo(g.Cells[0].IndexOf(5), Molecule.Amino);
            int drift = Math.Min(g.Tuning.TripMaxFrames, (250 * g.Tuning.DiffuseFrames + 99) / 100);
            Assert.Equal(drift, amino.Trip, "the drift trip");
            Assert.True(amino.From == 1 && !amino.HasTrack, "from the transporter, no track");
            Assert.Equal(Math.Min(100, g.Tuning.ParcelSteps * 100 / drift), Math.Min(100, g.Tuning.ParcelSteps * 100 / amino.Trip), "the amino acids' supply");
            Assert.Equal(Supply(g, r), g.Cells[0].Supply(g.Cells[0].IndexOf(5)), "the supply is the lowest over the inputs");
            Assert.True(g.Cells[0].Supply(g.Cells[0].IndexOf(5)) < 100, "below 100 % by drift");
            for (int s = 0; s < 1500; s++)
            {
                g.Step(InputFrame.None);
                var seen = new HashSet<string>();
                foreach (Shipment x in g.Cells[0].Shipments)
                    Assert.True(seen.Add(x.To + "/" + x.Molecule), "step " + s + ": one shipment per consumer and input");
                foreach (Organelle o in g.Cells[0].Organelles)
                    foreach (Molecule m in Cell.Inputs(o.Kind))
                        Assert.True(o.Stock(m) <= 2 * g.Cells[0].Parcel(o.Kind, m), "step " + s + ": the stock of " + o.Id + " is at most two parcels");
            }
            g.Step(InputFrame.LayTrack(1, 5));
            g.Step(InputFrame.LayTrack(TrackFixtures.ById(g, 2).Id, 5));
            amino = g.Cells[0].RouteTo(g.Cells[0].IndexOf(5), Molecule.Amino);
            Assert.Equal((250 * g.Tuning.TrackFrames + 99) / 100, amino.Trip, "the track trip");
            Assert.True(amino.HasTrack, "the route has a track");
            Assert.Equal(100, g.Cells[0].Supply(g.Cells[0].IndexOf(5)), "full supply on tracks");
        }

        [Test]
        public static void NoSupplierMeansTheLongestTrip()
        {
            Game g = TrackFixtures.Game();
            var o = g.Cells[0].Organelles[0];
            o.BuildLeft = 5;   // the only transporter is not built: no supplier of glucose or amino acids
            g.Cells[0].Organelles[0] = o;
            g.Cells[0].Organelles[1] = g.Cells[0].Organelles[1];
            g.Step(InputFrame.LayTrack(1, 3));   // a layout change, so the routes are worked out again
            Assert.Equal(g.Tuning.TripMaxFrames, g.Cells[0].RouteTo(g.Cells[0].IndexOf(3), Molecule.Amino).Trip, "the trip is tripMaxFrames");
            Assert.Equal(0, g.Cells[0].RouteTo(g.Cells[0].IndexOf(3), Molecule.Amino).From, "from the centre");
            Assert.True(g.Cells[0].Supply(g.Cells[0].IndexOf(3)) >= 25, "never below 25 %");
        }

        static int Proteins(bool tracks)
        {
            Game g = TrackFixtures.Game(Fixtures.Instant + TrackFixtures.Rich + "virusChance = 0\n");
            g.Step(InputFrame.PlaceAt(Kind.Ribosome, 0, -250));
            if (tracks)
            {
                g.Step(InputFrame.LayTrack(1, 5));
                g.Step(InputFrame.LayTrack(2, 5));
                Assert.Equal(2, g.Cells[0].Tracks.Count, "both tracks laid");
            }
            else { g.Step(InputFrame.None); g.Step(InputFrame.None); }
            long made = 0;
            int before = g.Cells[0].Proteins;
            for (int s = 0; s < 3600; s++)
            {
                int divisions = g.Divisions;
                g.Step(InputFrame.None);
                if (g.Divisions > divisions) { made += g.Tuning.DivideProteins - before; before = 0; }
            }
            return (int)(made + g.Cells[0].Proteins - before);
        }

        /// <summary>AC-10: tracks to the ribosome's suppliers pay: at least 1.3 × the proteins in 3600 steps.</summary>
        [Test]
        public static void TracksPayOff()
        {
            int with = Proteins(true), without = Proteins(false);
            Assert.True(without > 0, "the layout without tracks still makes proteins");
            Assert.True(with * 10L >= without * 13L, "with tracks " + with + ", without " + without + ": at least 1.3 ×");
        }

        /// <summary>
        /// Brings a setback on the next step: health down to one step of starve damage and no ATP left, while no
        /// glucose comes in, so the cell cannot pay its upkeep (test only; the private setters are reached by reflection).
        /// </summary>
        static void Starve(Game g)
        {
            g.Cells[0].Health = g.Tuning.StarveDamage;
            g.Cells[0].Atp = 0;
        }

        /// <summary>AC-11: setbacks break an organelle under construction, then a built one, with their tracks, stocks and shipments; starters stay.</summary>
        [Test]
        public static void SetbacksTakeTracksStocksAndShipments()
        {
            const string extra = "storageBase = 200\nstartAtp = 200000\nstartAmino = 100000\nimportGlucose = 0\nstartGlucose = 0\nvirusChance = 0\nbuildFrames = 30\n";
            Game a = TrackFixtures.Game(extra), b = TrackFixtures.Game(extra);
            Action<InputFrame> both = f => { a.Step(f); b.Step(f); };
            both(InputFrame.PlaceAt(Kind.Ribosome, 0, -250));
            for (int i = 0; i < 30; i++) both(InputFrame.None);
            Assert.True(TrackFixtures.ById(a, 5).Built, "the ribosome is built");
            both(InputFrame.LayTrack(1, 5));
            both(InputFrame.LayTrack(3, 5));
            both(InputFrame.PlaceAt(Kind.Mitochondrion, -150, 180));
            Assert.Equal(6, TrackFixtures.Last(a), "the mitochondrion is placed");
            both(InputFrame.LayTrack(4, 6));
            Assert.Equal(3, a.Cells[0].Tracks.Count, "three tracks");
            Assert.True(!TrackFixtures.ById(a, 6).Built, "the mitochondrion is under construction");
            Assert.Equal(a.Checksum(), b.Checksum(), "the twins are equal");

            Starve(a);
            Starve(b);
            List<GameEvent> ev = TrackFixtures.StepEvents(a, InputFrame.None);
            b.Step(InputFrame.None);
            Assert.Equal("mitochondrion broke down", TrackFixtures.Find(ev, "setback")?.Text, "the first setback breaks the one under construction");
            Assert.Equal(-1, a.Cells[0].IndexOf(6), "the mitochondrion is gone");
            Assert.True(!a.Cells[0].Tracks.Exists(t => t.A == 6 || t.B == 6) && a.Cells[0].Tracks.Count == 2, "its track went with it, the others stay");

            // The second setback: in game a only, the built ribosome holds 7 more amino acids and a shipment of 3 more is
            // on its way to it; the store must get both back.
            Starve(a);
            Starve(b);
            int i5 = a.Cells[0].IndexOf(5);
            Organelle r = a.Cells[0].Organelles[i5];
            int extraStock = 7 * Game.Milli, extraShipped = 3 * Game.Milli;
            r.SetStock(Molecule.Amino, r.Stock(Molecule.Amino) + extraStock);
            a.Cells[0].Organelles[i5] = r;
            a.Cells[0].Shipments.Add(new Shipment { Id = 999999, To = 5, Molecule = Molecule.Amino, Amount = extraShipped, Route = a.Cells[0].RouteTo(i5, Molecule.Amino) });
            b.Cells[0].Shipments.Add(new Shipment { Id = 999999, To = 5, Molecule = Molecule.Amino, Amount = 0, Route = b.Cells[0].RouteTo(i5, Molecule.Amino) });
            ev = TrackFixtures.StepEvents(a, InputFrame.None);
            b.Step(InputFrame.None);
            Assert.Equal("ribosome broke down", TrackFixtures.Find(ev, "setback")?.Text, "the second setback breaks the built ribosome");
            Assert.Equal(-1, a.Cells[0].IndexOf(5), "the ribosome is gone");
            Assert.Equal(0, a.Cells[0].Tracks.Count, "its tracks went with it");
            foreach (Shipment x in a.Cells[0].Shipments) Assert.True(x.To != 5, "no shipment heads to it any more");
            Assert.Equal(b.Cells[0].Amino + extraStock + extraShipped, a.Cells[0].Amino, "its stock and the shipment heading to it went back into the store");

            // Capped: a stock far above storage comes back only up to storage.
            a.Cells[0].Atp = 100 * Game.Milli;
            a.Step(InputFrame.PlaceAt(Kind.Ribosome, 0, -250));
            for (int i = 0; i < 30; i++) a.Step(InputFrame.None);
            int i7 = a.Cells[0].IndexOf(TrackFixtures.Last(a));
            Organelle big = a.Cells[0].Organelles[i7];
            big.SetStock(Molecule.Amino, 10 * a.Cells[0].Storage);
            a.Cells[0].Organelles[i7] = big;
            Starve(a);
            ev = TrackFixtures.StepEvents(a, InputFrame.None);
            Assert.True(TrackFixtures.Find(ev, "setback") != null, "a third setback");
            Assert.Equal(a.Cells[0].Storage, a.Cells[0].Amino, "the store is capped at storage");

            Starve(a);
            ev = TrackFixtures.StepEvents(a, InputFrame.None);
            Assert.Equal("the cell recovers", TrackFixtures.Find(ev, "setback")?.Text, "with only starters left, nothing breaks");
            for (int id = 1; id <= 4; id++) Assert.True(a.Cells[0].IndexOf(id) >= 0, "starter " + id + " is never broken down");
        }

        /// <summary>AC-12: the checksum sees spots, timers, tracks, stocks and shipments.</summary>
        [Test]
        public static void TheChecksumSeesTheNewState()
        {
            Func<Game> make = () =>
            {
                Game g = TrackFixtures.Game(TrackFixtures.Rich + "virusChance = 0\n");
                g.Step(InputFrame.PlaceAt(Kind.Ribosome, 0, -250));
                g.Step(InputFrame.LayTrack(1, 5));
                for (int i = 0; i < 30; i++) g.Step(InputFrame.None);
                return g;
            };
            string baseHash = make().Checksum();
            Assert.Equal(baseHash, make().Checksum(), "the same scripted run twice");
            var changes = new Dictionary<string, Action<Game>>
            {
                { "a spot", g => { var o = g.Cells[0].Organelles[4]; o.X += 1; g.Cells[0].Organelles[4] = o; } },
                { "a construction timer", g => { var o = g.Cells[0].Organelles[4]; o.BuildLeft += 1; g.Cells[0].Organelles[4] = o; } },
                { "a track", g => g.Cells[0].Tracks.Add(new Track(2, 5, 100, 4)) },
                { "a stock", g => { var o = g.Cells[0].Organelles[2]; o.SetStock(Molecule.Atp, o.Stock(Molecule.Atp) + 1); g.Cells[0].Organelles[2] = o; } },
                { "a shipment", g => g.Cells[0].Shipments.Add(new Shipment { Id = 777, To = 3, Molecule = Molecule.Atp, Amount = 1, Route = g.Cells[0].RouteTo(2, Molecule.Atp) }) },
            };
            foreach (KeyValuePair<string, Action<Game>> c in changes)
            {
                Game g = make();
                Assert.True(g.Cells[0].Shipments.Count > 0, "shipments are on their way");
                c.Value(g);
                Assert.True(g.Checksum() != baseHash, "the checksum sees " + c.Key);
                Assert.True(g.StateHash(false).Hex != make().StateHash(false).Hex, "the play hash sees " + c.Key);
            }
            Game moved = make();
            var first = moved.Cells[0].Shipments[0];
            first.Done += 1;   // a shipment's steps done are a timer, like a virus's age: the clock checksum sees them
            moved.Cells[0].Shipments[0] = first;
            Assert.True(moved.Checksum() != baseHash, "the checksum sees a shipment's steps");
        }
    }

    /// <summary>AC-13: the new tuning keys and their load checks.</summary>
    public static class TrackTuningTests
    {
        static readonly string[][] Ranges =
        {
            new[] { "wallRadius", "300", "380" }, new[] { "wallBand", "200", "344" }, new[] { "nucleusRadius", "80", "140" },
            new[] { "placeGap", "0", "30" }, new[] { "transporterSize", "25", "50" }, new[] { "mitochondrionSize", "40", "100" },
            new[] { "ribosomeSize", "15", "50" }, new[] { "vacuoleSize", "30", "80" }, new[] { "lysosomeSize", "20", "60" },
            new[] { "erSize", "40", "95" }, new[] { "buildFrames", "0", "1800" }, new[] { "parcelSteps", "30", "600" },
            new[] { "diffuseFrames", "40", "400" }, new[] { "trackFrames", "2", "60" }, new[] { "tripMaxFrames", "120", "480" },
            new[] { "trackAminoPerUnit", "1", "20" }, new[] { "trackRefundPercent", "0", "100" }, new[] { "trackMax", "8", "80" }
        };

        static void Throws(string lines, string what)
        {
            foreach (Difficulty d in new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard })
                Assert.Throws<FormatException>(() => Tuning.Parse(Fixtures.TuningText + "\n" + lines + "\n", d), what + " on " + Tuning.Name(d));
        }

        [Test]
        public static void EveryKeyIsCheckedOnLoad()
        {
            foreach (string[] r in Ranges)
            {
                int lo = int.Parse(r[1], CultureInfo.InvariantCulture), hi = int.Parse(r[2], CultureInfo.InvariantCulture);
                Throws(r[0] + " = " + (lo - 1), r[0] + " below " + lo);
                Throws(r[0] + " = " + (hi + 1), r[0] + " above " + hi);
            }
            Throws("trackFrames = 50\ndiffuseFrames = 50", "trackFrames not below diffuseFrames");
            Throws("parcelSteps = 30\ntripMaxFrames = 121", "tripMaxFrames above 4 × parcelSteps");
            Throws("erSize = 95", "an erSize that leaves no band");
            Throws("wallRadius = 300\nwallBand = 301", "wallBand above wallRadius");
            foreach (Difficulty d in new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard })
            {
                Tuning t = Tuning.Parse(Fixtures.TuningText, d);
                Assert.True(t.TrackFrames < t.DiffuseFrames && t.TripMaxFrames <= 4 * t.ParcelSteps, "the shipped tuning parses on " + Tuning.Name(d));
            }
        }
    }

    /// <summary>AC-15 and AC-16: the greedy and drift bots.</summary>
    public static class TrackBotTests
    {
        static void Play(string policy, ulong seed, int frames, Action<Observation, InputFrame> check)
        {
            Difficulty d;
            IPolicy p = Policies.Create(policy, seed, out d);
            Game g = Fixtures.Data.NewGame(d, seed);
            var v = new Observation(g);
            for (int i = 0; i < frames && g.End == Outcome.None; i++)
            {
                InputFrame f = p.Decide(v);
                check(v, f);
                g.Step(f);
            }
        }

        /// <summary>AC-15: greedy never sends an input the rules refuse; drift never a track or a place with a spot.</summary>
        [Test]
        public static void GreedySendsOnlyAllowedInputs()
        {
            int places = 0, tracks = 0;
            foreach (ulong seed in new ulong[] { 1, 2, 3 })
                Play("greedy-normal", seed, 30000, (v, f) =>
                {
                    v = v.Cell(f.Cell);
                    if (f.Place != Kind.None)
                    {
                        places++;
                        PlaceResult r = v.PlaceCheck(f.Place, f.X, f.Y);
                        Assert.True(r.Allowed, "greedy placed " + Kinds.Id(f.Place) + " at " + f.X + ", " + f.Y + ": " + r.Reason);
                    }
                    if (f.IsTrack)
                    {
                        tracks++;
                        int len, cost;
                        Assert.True(!f.Remove, "greedy removes no track");
                        Assert.Equal(null, v.TrackCheck(f.TrackA, f.TrackB, out len, out cost), "greedy's track " + f.TrackA + "-" + f.TrackB + " is allowed");
                        Assert.True(v.Amino >= cost + v.CostAmino(Kind.Ribosome), "greedy keeps the ribosome's amino acids");
                    }
                    Assert.True(f.Build == Kind.None, "greedy places at spots, not auto spots");
                });
            Assert.True(places > 0 && tracks > 0, "greedy placed " + places + " and laid " + tracks);
        }

        [Test]
        public static void DriftSendsNoTrackAndNoSpot()
        {
            int builds = 0;
            Play("drift-normal", 1, 30000, (v, f) =>
            {
                Assert.True(!f.IsTrack, "drift lays no track");
                Assert.True(f.Place == Kind.None, "drift places at auto spots only");
                if (f.Build != Kind.None) builds++;
            });
            Assert.True(builds > 0, "drift builds");
        }

        /// <summary>AC-15: on a built observation greedy places at the allowed candidate nearest its suppliers.</summary>
        [Test]
        public static void GreedyPlacesNearItsSuppliers()
        {
            Game g = TrackFixtures.Game(TrackFixtures.Rich + "virusChance = 0\n");
            var v = new Observation(g);
            foreach (Kind k in new[] { Kind.Transporter, Kind.Mitochondrion, Kind.Ribosome, Kind.Er })
            {
                Spot best;
                Assert.True(GreedyPolicy.BestSpot(v, k, out best), "a spot for " + Kinds.Id(k));
                long bestD = long.MaxValue;
                Spot expect = new Spot();
                foreach (Spot c in v.Candidates(k))
                {
                    PlaceResult r = v.PlaceCheck(k, c.X, c.Y);
                    if (!r.Allowed) continue;
                    if (k == Kind.Transporter) { expect = new Spot(r.X, r.Y); break; }
                    long d = Near(v, Kind.Transporter, r.X, r.Y);
                    if (k == Kind.Ribosome || k == Kind.Er) d += Near(v, Kind.Mitochondrion, r.X, r.Y);
                    if (d < bestD) { bestD = d; expect = new Spot(r.X, r.Y); }
                }
                Assert.True(best.X == expect.X && best.Y == expect.Y, Kinds.Id(k) + " at (" + expect.X + ", " + expect.Y + "), not (" + best.X + ", " + best.Y + ")");
            }
        }

        static long Near(Observation v, Kind of, int x, int y)
        {
            long best = long.MaxValue;
            foreach (Organelle o in v.OrganelleList())
                if (o.Kind == of) best = Math.Min(best, Geometry.Distance(x, y, o.X, o.Y));
            return best;
        }

        /// <summary>AC-15: greedy lays a track to the first consumer below 100 % supply, only when it can also pay a ribosome.</summary>
        [Test]
        public static void GreedyLaysATrackToTheSlowestConsumer()
        {
            Game g = TrackFixtures.Game(Fixtures.Instant + TrackFixtures.Rich + "virusChance = 0\n");
            g.Step(InputFrame.PlaceAt(Kind.Ribosome, 0, -250));
            var v = new Observation(g);
            int first = 0;
            Route slow = null;
            foreach (Organelle o in g.Cells[0].Organelles)
            {
                if (Cell.Inputs(o.Kind).Length == 0 || g.Cells[0].Supply(g.Cells[0].IndexOf(o.Id)) >= 100) continue;
                Route worst = null;
                foreach (Molecule m in Cell.Inputs(o.Kind))
                {
                    Route r = g.Cells[0].RouteTo(g.Cells[0].IndexOf(o.Id), m);
                    if (worst == null || r.Trip > worst.Trip) worst = r;
                }
                int l, c;
                if (worst.From == 0 || g.Cells[0].CheckTrack(worst.From, o.Id, out l, out c) != null) continue;
                first = o.Id;
                slow = worst;
                break;
            }
            Assert.True(first > 0, "a consumer below 100 % supply");
            InputFrame f = GreedyPolicy.TrackToSlowest(v);
            Assert.True(f.IsTrack && !f.Remove && f.TrackA == slow.From && f.TrackB == first, "a track from " + slow.From + " to " + first + ", not " + f.TrackA + "-" + f.TrackB);

            Game poor = TrackFixtures.Game(Fixtures.Instant + TrackFixtures.Rich + "virusChance = 0\n");
            poor.Step(InputFrame.PlaceAt(Kind.Ribosome, 0, -250));
            int len, cost;
            poor.Cells[0].CheckTrack(slow.From, first, out len, out cost);
            int keep = cost + poor.Tuning.CostAmino[(int)Kind.Ribosome] - 1;
            poor.Cells[0].Amino = keep * Game.Milli;
            Assert.True(!GreedyPolicy.TrackToSlowest(new Observation(poor)).IsTrack, "no track when amino acids are short of the track plus a ribosome");
            poor.Cells[0].Amino = (keep + 1) * Game.Milli;
            Assert.True(GreedyPolicy.TrackToSlowest(new Observation(poor)).IsTrack, "a track when they just cover both");
        }

        static double Median(List<int> xs)
        {
            xs.Sort();
            return xs.Count % 2 == 1 ? xs[xs.Count / 2] : (xs[xs.Count / 2 - 1] + xs[xs.Count / 2]) / 2.0;
        }

        /// <summary>AC-16: over seeds 1 to 10 on normal, tracks pay and drift alone does not punish.</summary>
        [Test]
        public static void TracksPayAndDriftDoesNotPunish()
        {
            var greedy = new List<int>();
            var drift = new List<int>();
            int driftDone = 0;
            // job 070: without toxin spells, so the comparison measures the tracks only (toxins add noise per seed)
            GameData data = Fixtures.With("toxinChance = 0");
            for (ulong seed = 1; seed <= 10; seed++)
            {
                RunResult g = Runs.Bot("greedy-normal", seed, data, Runs.BotMaxFrames, null, null);
                Assert.Equal(Outcome.Complete, g.Outcome, "greedy seed " + seed);
                greedy.Add(g.Frames);
                int tracks = 0;
                foreach (GameEvent e in g.Events) if (e.Type == "track") tracks++;
                Assert.True(tracks >= 2 && tracks <= 20, "greedy seed " + seed + " laid " + tracks + " tracks");
                RunResult d = Runs.Bot("drift-normal", seed, data, Runs.BotMaxFrames, null, null);
                if (d.Outcome == Outcome.Complete) { driftDone++; drift.Add(d.Frames); }
                foreach (GameEvent e in d.Events) Assert.True(e.Type != "track", "drift lays no track");
            }
            Assert.True(driftDone >= 9, "drift completed " + driftDone + " of 10");
            double gm = Median(greedy), dm = Median(drift);
            Assert.True(gm <= 0.85 * dm, "greedy's median " + gm + " is at most 0.85 × drift's " + dm);
            Assert.True(dm <= 1.6 * gm, "drift's median " + dm + " is at most 1.6 × greedy's " + gm);
        }
    }

    /// <summary>AC-23 to AC-28: the plain C# of the view: texts, layout, sizes, helpers and the input queue.</summary>
    public static class TrackViewTests
    {
        /// <summary>AC-23: Explain has the Track and drift lines; every line is short and on one line.</summary>
        [Test]
        public static void ExplainHasTrackAndDrift()
        {
            Assert.True(Explain.Track.Contains("track") || Explain.Track.Contains("Track"), "the Track line names it");
            Assert.True(Explain.Drift.StartsWith("Drift", StringComparison.Ordinal), "the drift line");
            var all = new List<string> { Explain.Track, Explain.Drift, Explain.Grow, Explain.Nucleus };
            foreach (Molecule m in Molecules.All) all.Add(Explain.Of(m));
            foreach (Kind k in Kinds.All)
            {
                all.Add(Explain.Of(k));
                if (Kinds.HasGene(k)) all.Add(Explain.OfGene(k));
            }
            foreach (string s in all)
            {
                Assert.True(!string.IsNullOrEmpty(s), "a line is empty");
                Assert.True(s.IndexOf('\n') < 0 && s.IndexOf('\r') < 0, "no line break in '" + s + "'");
                Assert.True(s.Length <= 90, "'" + s + "' is " + s.Length + " characters");
            }
            var v = new Observation(TrackFixtures.Game());
            Assert.Equal("T  Track\n" + v.TrackAminoPerUnit + " amino acids per length", HudText.TrackButton(v), "the Track button");
            Assert.True(HudText.BuildButton(v, Kind.Mitochondrion, "2").Length > 0, "the build buttons keep their texts");
        }

        /// <summary>AC-24: eight buttons since job 070 (seven before), the message box and the sacs fit 1280×720.</summary>
        [Test]
        public static void TheBuildRowAndSacsFit()
        {
            var l = new HudLayout(1280f, 720f);
            var row = new List<HudRect>(l.Build) { l.Track };
            Assert.Equal(8, row.Count, "eight buttons");
            for (int i = 0; i < row.Count; i++)
            {
                Assert.True(row[i].W >= 150f && row[i].Inside(1280f, 720f), "button " + i + " is at least 150 px and inside");
                Assert.True(!row[i].Overlaps(l.Status) && !row[i].Overlaps(l.Grow), "button " + i + " clears the status box and Grow");
                for (int j = i + 1; j < row.Count; j++) Assert.True(!row[i].Overlaps(row[j]), "buttons " + i + " and " + j + " do not overlap");
                Assert.True(!l.Message.Overlaps(row[i]), "the message box clears button " + i);
                Assert.True(l.Message.Bottom <= row[i].Y, "the message box is above the build row");
            }
            Assert.True(l.Message.Inside(1280f, 720f) && !l.Message.Overlaps(l.Grow) && !l.Message.Overlaps(l.Pause) && !l.Message.Overlaps(l.Speed), "the message box is inside and clear of the other buttons");
            foreach (float[] p in new[] { new[] { 0f, 0f }, new[] { 640f, 360f }, new[] { 1279f, 719f } })
            {
                Assert.True(l.Sac(p[0], p[1], 420f, 34f).Inside(1280f, 720f), "the preview sac at " + p[0] + ", " + p[1] + " is inside");
                Assert.True(l.Tooltip(p[0], p[1], 700f, 34f).Inside(1280f, 720f), "the tooltip at " + p[0] + ", " + p[1] + " is inside");
            }
        }

        /// <summary>AC-25: the rules' sizes cover the view's footprints; the wall matches the ring; the rule-to-world mapping.</summary>
        [Test]
        public static void RulesAndViewAgreeOnSizes()
        {
            Tuning t = Tuning.Parse(Fixtures.TuningText, Difficulty.Normal);
            float S(Kind k) { return t.Size[(int)k] / 100f; }
            TransporterData td = TransporterFixtures.Data;
            MitoData md = LookFixtures.Data;
            ErData ed = ErFixtures.Data;
            Assert.True(S(Kind.Transporter) >= td.MachineRadius && S(Kind.Transporter) >= Footprints.Cylinder, "transporterSize covers the machine " + td.MachineRadius);
            float mito = md.Length / 2f * md.MitoScale;
            Assert.True(S(Kind.Mitochondrion) >= mito && S(Kind.Mitochondrion) >= Footprints.Capsule / 2f + 0f, "mitochondrionSize covers the painted mitochondrion " + mito);
            Assert.True(S(Kind.Ribosome) >= Footprints.Ribosome, "ribosomeSize covers " + Footprints.Ribosome);
            Assert.True(S(Kind.Vacuole) >= Footprints.Vacuole, "vacuoleSize covers " + Footprints.Vacuole);
            Assert.True(S(Kind.Lysosome) >= Footprints.Sphere, "lysosomeSize covers " + Footprints.Sphere);
            Assert.True(S(Kind.Peroxisome) >= Footprints.Peroxisome, "peroxisomeSize covers the drawn sac " + Footprints.Peroxisome + " (job 070)");
            Assert.True(S(Kind.Er) >= ed.Footprint && S(Kind.Er) >= Footprints.ErFallback, "erSize covers the ER " + ed.Footprint);
            // job 071: the painted ribosome, vacuole and lysosome stay inside their rule sizes (footprintMax of the real files)
            Assert.True(LatheFixtures.Data(LatheData.Ribosome).FootprintMax <= S(Kind.Ribosome), "ribosomeSize covers the painted ribosome's footprintMax");
            Assert.True(LatheFixtures.Data(LatheData.Vacuole).FootprintMax <= S(Kind.Vacuole), "vacuoleSize covers the painted vacuole's footprintMax");
            Assert.True(LatheFixtures.Data(LatheData.Lysosome).FootprintMax <= S(Kind.Lysosome), "lysosomeSize covers the painted lysosome's footprintMax");
            TransporterRing ring = TransporterLook.Ring(MembraneFixtures.Model.InnerRadius, 0f, td.MachineRadius, td);
            Assert.True(Math.Abs(t.WallRadius / 100f - ring.Radius) <= 0.05f, "wallRadius " + t.WallRadius + " is within 0.05 of the ring " + ring.Radius);
            Vec3 a = RuleSpace.World(100, 0, 0.05f), b = RuleSpace.World(0, 100, 0.05f);
            Assert.True(a.X == 1f && a.Y == 0.05f && a.Z == 0f, "rule (100, 0) is world (1, floor, 0)");
            Assert.True(b.X == 0f && b.Y == 0.05f && b.Z == 1f, "rule (0, 100) is world (0, floor, 1)");
            Spot back = RuleSpace.Rule(1.234f, -0.5f);
            Assert.True(back.X == 123 && back.Y == -50, "world to rule rounds");
        }

        [Test]
        public static void TracksDataParsesAndChecks()
        {
            TracksData d = TracksData.Parse(File.ReadAllText(Path.Combine(Program.DataDir(TestRunner.Root), TracksData.File)));
            foreach (MitoData.Tunable k in TracksData.Tunables)
            {
                float v = d.Get(k.Name);
                Assert.True(v >= k.Min && v <= k.Max, k.Name + " " + v + " is inside its range");
            }
            Assert.True(d.Strands >= 2 && d.Strands <= 4, "whole strands");
            Assert.Throws<FormatException>(() => TracksData.Parse("tubeRadius = 0.5\n"), "out of range");
            Assert.Throws<FormatException>(() => TracksData.Parse("strands = 2.5\n"), "strands is whole");
            Assert.Throws<FormatException>(() => TracksData.Parse("nonsense = 1\n"), "unknown key");
            Assert.True(TracksData.Fallback().TubeRadius > 0f, "the fallback has values");
        }

        /// <summary>AC-26: the texts of the Feedback section.</summary>
        [Test]
        public static void FeedbackTexts()
        {
            Game g = TrackFixtures.Game(TrackFixtures.Rich + "virusChance = 0\n");
            var v = new Observation(g);
            Assert.Equal("Mitochondrion \u2013 60 ATP, 15 amino acids", HudText.PlaceSac(v, Kind.Mitochondrion, v.PlaceCheck(Kind.Mitochondrion, -200, 0)), "valid");
            Assert.Equal("Mitochondrion: too close to the ribosome", HudText.PlaceSac(v, Kind.Mitochondrion, v.PlaceCheck(Kind.Mitochondrion, 180, -130)), "crowded");
            Assert.Equal("Transporter: only at the wall", HudText.PlaceSac(v, Kind.Transporter, v.PlaceCheck(Kind.Transporter, 100, 0)), "not-wall");
            Assert.Equal("Mitochondrion: too close to the nucleus", HudText.PlaceSac(v, Kind.Mitochondrion, new PlaceResult { Reason = "nucleus" }), "nucleus");
            Assert.Equal("Mitochondrion: too close to the wall", HudText.PlaceSac(v, Kind.Mitochondrion, new PlaceResult { Reason = "wall" }), "wall");
            Assert.Equal("No room: grow the membrane (G)", HudText.PlaceSac(v, Kind.Ribosome, new PlaceResult { Reason = "no-room" }), "no-room");
            Assert.Equal("Needs 15 amino acids", HudText.PlaceSac(v, Kind.Mitochondrion, new PlaceResult { Reason = "short-amino" }), "short-amino");
            Assert.Equal("Needs 60 ATP", HudText.PlaceSac(v, Kind.Mitochondrion, new PlaceResult { Reason = "short-atp" }), "short-atp");
            Assert.Equal("Vacuole: locked, read gene V in the nucleus", HudText.PlaceSac(v, Kind.Vacuole, v.PlaceCheck(Kind.Vacuole, -200, 0)), "locked");
            Assert.Equal("Mitochondrion: too close to the ribosome", HudText.PlaceBlocked(v, "mitochondrion crowded ribosome"), "a refused queued place");
            Assert.Equal("Track \u2013 12 amino acids", HudText.TrackSac(null, 12, 40), "track cost");
            Assert.Equal("Track: the nucleus is in the way", HudText.TrackSac("nucleus", 12, 40), "track nucleus");
            Assert.Equal("Track: already joined", HudText.TrackSac("joined", 12, 40), "track joined");
            Assert.Equal("Track: needs 12 amino acids", HudText.TrackSac("short-amino", 12, 40), "track short");
            Assert.Equal("Track: the cell has its most tracks (40)", HudText.TrackSac("too-many", 12, 40), "track too many");
            Assert.Equal("Track \u2013 3.1 long \u00b7 right click to remove (refund 6 amino acids)", HudText.TrackTip(v, new Track(1, 2, 310, 13)), "track tooltip");
            Assert.Equal("62%", HudText.Construction(62), "construction");
            g.Step(InputFrame.PlaceAt(Kind.Ribosome, 0, -250));
            Organelle r = TrackFixtures.ById(g, 5);
            Assert.True(HudText.OrganelleTip(v, r).StartsWith("Ribosome \u2013 being built, ", StringComparison.Ordinal), "under construction: " + HudText.OrganelleTip(v, r));
            for (int i = 0; i < g.Tuning.BuildFrames; i++) g.Step(InputFrame.None);
            r = TrackFixtures.ById(g, 5);
            string drift = HudText.OrganelleTip(v, r);
            Assert.Equal("Ribosome \u2013 supply " + v.Supply(5) + " %: amino acids drift, ATP drift", drift, "all drift");
            g.Step(InputFrame.LayTrack(1, 5));
            Assert.True(g.Cells[0].RouteTo(g.Cells[0].IndexOf(5), Molecule.Amino).HasTrack, "amino acids come on the track");
            string atp = g.Cells[0].RouteTo(g.Cells[0].IndexOf(5), Molecule.Atp).HasTrack ? "on a track" : "drift";
            Assert.Equal("Ribosome \u2013 supply " + v.Supply(5) + " %: amino acids on a track, ATP " + atp, HudText.OrganelleTip(v, TrackFixtures.ById(g, 5)), "amino acids on a track");
        }

        /// <summary>AC-27: picking organelles and tracks, and where shipments are drawn.</summary>
        [Test]
        public static void PickAndShipmentPath()
        {
            Game g = TrackFixtures.Game();
            var v = new Observation(g);
            Organelle t = TrackFixtures.ById(g, 1), m = TrackFixtures.ById(g, 2);
            int ts = g.Tuning.Size[(int)Kind.Transporter];
            Assert.Equal(1, Pick.Organelle(v, t.X, t.Y), "on the transporter");
            Assert.Equal(1, Pick.Organelle(v, t.X, t.Y + ts + 15), "at its size + 15");
            Assert.Equal(0, Pick.Organelle(v, t.X, t.Y + ts + 16), "beyond its size + 15");
            Assert.Equal(0, Pick.Organelle(v, -300, -300), "on the empty floor");
            Assert.Equal(2, Pick.Organelle(v, m.X + 10, m.Y), "the nearest");
            g.Step(InputFrame.LayTrack(1, 2));
            Track found;
            float mx = (t.X + m.X) / 2f, my = (t.Y + m.Y) / 2f;
            Assert.True(Pick.Track(v, mx, my + 12, out found) && found.Joins(1, 2), "within 12 of the track's line");
            Assert.True(!Pick.Track(v, mx, my + 13, out found), "not beyond 12");

            var route = new Route(1, new[] { 0, 300, 300 }, new[] { 0, 0, 400 }, new[] { true, false }, new[] { 45, 260 }, 305);
            foreach (double share in new[] { 0.0, 0.5, 1.0 })
                foreach (double clock in new[] { 0.0, 1.3, 7.7 })
                {
                    double x, y;
                    bool onTrack;
                    ShipmentPath.Position(route, share, 3, clock, 0.12f, out x, out y, out onTrack);
                    double within;
                    int hop = ShipmentPath.Hop(route, share, out within);
                    double d = Pick.ToSegment(x, y, route.X[hop], route.Y[hop], route.X[hop + 1], route.Y[hop + 1]);
                    if (route.OnTrack[hop]) Assert.True(d < 1e-6 && onTrack, "share " + share + ": on the track line");
                    else Assert.True(d <= 0.12 * RuleSpace.UnitsPerWorld + 1e-6 && !onTrack, "share " + share + ": within driftWobble of the drift line, off " + d);
                }
            double ex, ey;
            bool et;
            ShipmentPath.Position(route, 0.0, 3, 2.0, 0.12f, out ex, out ey, out et);
            Assert.True(ex == 0 && ey == 0, "it starts at the supplier");
            ShipmentPath.Position(route, 1.0, 3, 2.0, 0.12f, out ex, out ey, out et);
            Assert.True(Math.Abs(ex - 300) < 1e-6 && Math.Abs(ey - 400) < 1e-6, "it ends at the consumer");
            double w;
            Assert.Equal(1, ShipmentPath.Hop(route, 0.5, out w), "at half the steps it is on the drift hop (45 of 305 steps are the track)");
        }

        /// <summary>AC-28: the input queue is first in, first out, one per step, at most 32.</summary>
        [Test]
        public static void InputQueueIsFifo()
        {
            var q = new InputQueue();
            Assert.Equal(null, q.Add(InputFrame.GrowMembrane), "grow");
            Assert.Equal(null, q.Add(InputFrame.PickGene(Kind.Vacuole)), "gene");
            Assert.Equal(null, q.Add(InputFrame.PlaceAt(Kind.Mitochondrion, -200, 0)), "place 1");
            Assert.Equal(null, q.Add(InputFrame.PlaceAt(Kind.Ribosome, 0, -250)), "place 2");
            Game g = TrackFixtures.Game(Fixtures.QuickGenes + TrackFixtures.Rich + "virusChance = 0\n");
            var order = new List<string>();
            for (int i = 0; i < 4; i++)
            {
                Assert.Equal(4 - i, q.Count, "one taken per step");
                List<GameEvent> ev = TrackFixtures.StepEvents(g, q.Take());
                foreach (GameEvent e in ev)
                    if (e.Type == "grow" || e.Type == "gene-start" || e.Type == "build") order.Add(e.Type + (e.Type == "build" ? " " + e.Text : ""));
            }
            Assert.Equal("grow, gene-start, build mitochondrion, build ribosome", string.Join(", ", order), "they reach the rules in order on four steps");
            Assert.Equal(0, q.Count, "empty");
            Assert.True(q.Take().Actions == 0, "an empty queue gives nothing");
            for (int i = 0; i < InputQueue.Capacity; i++) Assert.Equal(null, q.Add(InputFrame.LayTrack(1, 2)), "action " + (i + 1));
            Assert.Equal(InputQueue.FullMessage, q.Add(InputFrame.LayTrack(1, 2)), "the 33rd is refused with a message");
            Assert.Equal(32, q.Count, "it holds 32");
            Assert.Equal(32, InputQueue.Capacity, "the capacity is 32");
            Assert.Equal(null, q.Add(InputFrame.None), "nothing is not queued");
            Assert.Equal(32, q.Count, "still 32");
            q.Clear();
            Assert.Equal(0, q.Count, "cleared");
        }
    }
}
