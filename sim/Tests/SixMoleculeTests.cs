using System;
using System.Text.RegularExpressions;
using Cytocoon.Core;

namespace Cytocoon.Sim.Tests
{
    /// <summary>Six molecules, the ER and growing the membrane (job 065).</summary>
    public static class SixMoleculeTests
    {
        /// <summary>A quiet outside: no viruses, food and oxygen always 100 %.</summary>
        const string Quiet = "virusChance = 0\nfoodMin = 100\nfoodMax = 100\noxygenMin = 100\noxygenMax = 100\n";
        /// <summary>
        /// The starter transporter brings in nothing but nucleotides: a cell must have one since job 066
        /// (startTransporters below 1 is refused), so these tests switch its glucose and amino acids off instead.
        /// </summary>
        const string NoImport = "importGlucose = 0\nimportAmino = 0\n";
        /// <summary>
        /// Only the starter ER works: nothing comes in, no mitochondrion, no upkeep, and the starter ribosome (at least one
        /// since job 076) needs more than any store holds, so nothing is shipped to it and it never runs.
        /// </summary>
        const string OnlyEr = Quiet + NoImport + "startMitochondria = 0\nriboAmino = 1000000\nriboAtp = 1000000\nupkeepAtp = 0\n";
        /// <summary>Only the starter ribosome works: the ER has no glucose.</summary>
        const string OnlyRibosome = Quiet + NoImport + "startMitochondria = 0\nupkeepAtp = 0\nstartGlucose = 0\nstartLipids = 0\n";
        /// <summary>The DNA copy is full on the first step (job 066), for tests of what else a division takes.</summary>
        const string DnaReady = "divideNucleotides = 1\nnucleusRate = 1000\nstartNucleotides = 1000\n";

        static Tuning T { get { return Fixtures.Data.NewGame(Difficulty.Normal, 1).Tuning; } }
        static int GrowCost { get { return T.GrowLipids * Game.Milli; } }
        static int DivideCost { get { return T.DivideLipids * Game.Milli; } }

        /// <summary>A game whose starters are stocked (job 067), so their machines run each step as they ran from the store.</summary>
        static Game New(string lines, Difficulty d = Difficulty.Normal) { return Fixtures.Stocked(Fixtures.With(lines).NewGame(d, 1)); }

        /// <summary>The first organelle of a kind (job 067: machines run from its own stock).</summary>
        static Organelle First(Game g, Kind k)
        {
            foreach (Organelle o in g.Cells[0].Organelles) if (o.Kind == k) return o;
            throw new InvalidOperationException("no " + Kinds.Id(k));
        }

        /// <summary>Sets one input stock of every organelle of a kind.</summary>
        static void SetStock(Game g, Kind k, Molecule m, int value)
        {
            for (int i = 0; i < g.Cells[0].Organelles.Count; i++)
            {
                Organelle o = g.Cells[0].Organelles[i];
                if (o.Kind != k) continue;
                o.SetStock(m, value);
                g.Cells[0].Organelles[i] = o;
            }
        }

        static int Events(Game g, string type)
        {
            int n = 0;
            foreach (GameEvent e in g.Events) if (e.Type == type) n++;
            return n;
        }

        static string Detail(Game g, string type)
        {
            foreach (GameEvent e in g.Events) if (e.Type == type) return e.Text;
            return null;
        }

        /// <summary>AC-1: six molecules, no biomass, one starter ER; the old keys are gone from tuning.txt.</summary>
        [Test]
        public static void StartStateHoldsSixMolecules()
        {
            Game g = Fixtures.Data.NewGame(Difficulty.Normal, 1);
            Assert.Equal(g.Tuning.StartLipids, g.Cells[0].Lipids, "lipids = startLipids");
            Assert.Equal(g.Tuning.StartNucleotides, g.Cells[0].Nucleotides, "nucleotides = startNucleotides");
            Assert.Equal(0, g.Cells[0].Proteins, "proteins");
            Assert.Equal(1, g.Cells[0].Count(Kind.Er), "one starter ER");
            bool starter = false;
            foreach (Organelle o in g.Cells[0].Organelles) if (o.Kind == Kind.Er) starter = o.Starter;
            Assert.True(starter, "the ER is a starter");
            Assert.Equal(g.Tuning.SpaceBase, g.Cells[0].Space, "room = spaceBase");
            Assert.Equal(6, Molecules.Count, "six molecules");
            Assert.True(typeof(Cell).GetProperty("Biomass") == null, "a cell has no Biomass");
            foreach (string gone in new[] { "divideAt", "riboBiomass", "spacePerDivision" })
                Assert.True(!Regex.IsMatch(Fixtures.TuningText, "(?m)^\\s*([a-z]+\\.)?" + gone + "\\s*="), "tuning.txt has no key " + gone);
            foreach (string key in new[] { "startLipids", "startNucleotides", "startErs", "spaceMax", "growLipids", "divideProteins", "divideLipids",
                                           "riboProtein", "erUseGlucose", "erUseAtp", "erMakeLipid", "importNucleotide", "erAtp", "erAmino" })
                Assert.True(Regex.IsMatch(Fixtures.TuningText, "(?m)^" + key + "\\s*="), "tuning.txt has the key " + key);
        }

        /// <summary>AC-2: an ER turns glucose and ATP into lipids, or does nothing at all (job 067: from its own stock).</summary>
        [Test]
        public static void ErStep()
        {
            Game g = New(OnlyEr);
            Tuning t = g.Tuning;
            Organelle er = First(g, Kind.Er);
            int lip = g.Cells[0].Lipids;
            g.Step(InputFrame.None);
            Assert.Equal(er.StockGlucose - t.ErUseGlucose, First(g, Kind.Er).StockGlucose, "glucose used");
            Assert.Equal(er.StockAtp - t.ErUseAtp, First(g, Kind.Er).StockAtp, "ATP used");
            Assert.Equal(lip + t.ErMakeLipid, g.Cells[0].Lipids, "lipids made");

            foreach (string shortOf in new[] { "glucose", "atp", "startLipids = 100000" })
            {
                Game h = New(OnlyEr + (shortOf.StartsWith("start", StringComparison.Ordinal) ? shortOf : ""));
                if (shortOf == "glucose") SetStock(h, Kind.Er, Molecule.Glucose, t.ErUseGlucose - 1);
                if (shortOf == "atp") SetStock(h, Kind.Er, Molecule.Atp, t.ErUseAtp - 1);
                er = First(h, Kind.Er);
                lip = h.Cells[0].Lipids;
                h.Step(InputFrame.None);
                Assert.Equal(er.StockGlucose, First(h, Kind.Er).StockGlucose, shortOf + ": glucose unchanged");
                Assert.Equal(er.StockAtp, First(h, Kind.Er).StockAtp, shortOf + ": ATP unchanged");
                Assert.Equal(lip, h.Cells[0].Lipids, shortOf + ": lipids unchanged");
            }
            Game two = New(OnlyEr + "startErs = 2");
            lip = two.Cells[0].Lipids;
            two.Step(InputFrame.None);
            Assert.Equal(lip + 2 * t.ErMakeLipid, two.Cells[0].Lipids, "two ERs make twice the lipids");
        }

        /// <summary>
        /// AC-3: transporters bring nucleotides in, up to storage. Since job 066 the nucleus takes them for its DNA
        /// copy, so what came in is the store plus the copy; with the copy full they fill the store.
        /// </summary>
        [Test]
        public static void NucleotideImport()
        {
            Game g = New(Quiet + "foodMin = 70\nfoodMax = 70");
            for (int i = 0; i < 3; i++)
            {
                int before = g.Cells[0].Nucleotides + g.Cells[0].DnaCopied;
                g.Step(InputFrame.None);
                Assert.Equal(before + g.Cells[0].Count(Kind.Transporter) * g.Tuning.ImportNucleotide * 70 / 100, g.Cells[0].Nucleotides + g.Cells[0].DnaCopied, "import x food / 100");
            }
            Game two = New(Quiet + "startTransporters = 2");
            two.Step(InputFrame.None);
            Assert.Equal(2 * two.Tuning.ImportNucleotide, two.Cells[0].Nucleotides + two.Cells[0].DnaCopied - two.Tuning.StartNucleotides, "per transporter");

            // no proteins, so no division empties the copy: once it is full nothing lowers the store
            Game full = New("importNucleotide = 40\nstartAmino = 0\nimportAmino = 0");
            int last = full.Cells[0].Nucleotides;
            for (int i = 0; i < 6000; i++)
            {
                bool idle = full.Cells[0].NucleusIdle;
                full.Step(i % 97 == 0 ? new InputFrame(Kinds.All[(i / 97) % Kinds.Count]) : InputFrame.None);
                if (idle) Assert.True(full.Cells[0].Nucleotides >= last, "nothing lowers nucleotides while the nucleus is idle (step " + i + ")");
                Assert.True(full.Cells[0].Nucleotides <= full.Cells[0].Storage, "nucleotides never pass storage (step " + i + ")");
                last = full.Cells[0].Nucleotides;
            }
            Assert.True(full.Cells[0].NucleusIdle, "the DNA copy is full");
            Assert.Equal(full.Cells[0].Storage, full.Cells[0].Nucleotides, "they fill up to storage");
        }

        /// <summary>AC-4: a ribosome stops at divideProteins and a mitochondrion stops when ATP is at storage.</summary>
        [Test]
        public static void MachinesPauseWhenTheirProductIsFull()
        {
            Game g = New(OnlyRibosome + "divideProteins = 50");
            Tuning t = g.Tuning;
            Organelle ribo = First(g, Kind.Ribosome);
            g.Step(InputFrame.None);
            Assert.Equal(t.RiboProtein, g.Cells[0].Proteins, "proteins after one step");
            Assert.Equal(ribo.StockAmino - t.RiboAmino, First(g, Kind.Ribosome).StockAmino, "amino used");
            Assert.Equal(ribo.StockAtp - t.RiboAtp, First(g, Kind.Ribosome).StockAtp, "ATP used");
            g.Step(InputFrame.None);
            g.Step(InputFrame.None);
            Assert.Equal(50, g.Cells[0].Proteins, "proteins stop at divideProteins (clamped)");
            ribo = First(g, Kind.Ribosome);
            for (int i = 0; i < 100; i++) g.Step(InputFrame.None);
            Assert.Equal(50, g.Cells[0].Proteins, "proteins stay at divideProteins");
            Assert.Equal(ribo.StockAmino, First(g, Kind.Ribosome).StockAmino, "a stopped ribosome uses no amino acids");
            Assert.Equal(ribo.StockAtp, First(g, Kind.Ribosome).StockAtp, "a stopped ribosome uses no ATP");
            Assert.Equal(0, g.Divisions, "no lipids, no division");

            const string onlyMito = Quiet + NoImport + "riboAmino = 1000000\nriboAtp = 1000000\nupkeepAtp = 0\noxygenInflow = 0\nstartLipids = 100000\n";
            Game full = New(onlyMito + "startAtp = 100000");
            int glu = First(full, Kind.Mitochondrion).StockGlucose, oxy = full.Cells[0].Oxygen;
            full.Step(InputFrame.None);
            Assert.Equal(glu, First(full, Kind.Mitochondrion).StockGlucose, "ATP at storage: no glucose used");
            Assert.Equal(oxy, full.Cells[0].Oxygen, "ATP at storage: no oxygen used");
            Assert.Equal(full.Cells[0].Storage, full.Cells[0].Atp, "ATP stays at storage");
            Game room = New(onlyMito + "startAtp = 50000");
            room.Step(InputFrame.None);
            Assert.Equal(glu - room.Tuning.MitoGlucose, First(room, Kind.Mitochondrion).StockGlucose, "below storage: glucose burnt");
            Assert.Equal(oxy - room.Tuning.MitoOxygen, room.Cells[0].Oxygen, "below storage: oxygen used");
            Assert.Equal(50000 + room.Tuning.MitoAtp, room.Cells[0].Atp, "below storage: ATP made");
        }

        /// <summary>AC-5: a division takes proteins and lipids; the wait for lipids is announced once.</summary>
        [Test]
        public static void DivisionNeedsProteinsAndLipids()
        {
            Game g = New(Quiet + DnaReady + "divideProteins = 40\nstartLipids = 0");
            int need = g.Tuning.DivideLipids * Game.Milli;
            g.Step(InputFrame.None);
            Assert.Equal(0, Events(g, "lipids-short"), "not waiting before the proteins are ready");
            g.Step(InputFrame.None);
            Assert.Equal(40, g.Cells[0].Proteins, "proteins ready");
            Assert.True(g.Cells[0].WaitingForLipids, "waiting for lipids");
            Assert.Equal(1, Events(g, "lipids-short"), "lipids-short on the step the wait begins");
            int before = g.Cells[0].Lipids, steps = 0;
            while (g.Divisions == 0 && steps < 20000)
            {
                Assert.True(before < need, "no division while lipids are below divideLipids");
                Assert.Equal(40, g.Cells[0].Proteins, "proteins wait at divideProteins");
                before = g.Cells[0].Lipids;
                g.Step(InputFrame.None);
                steps++;
            }
            Assert.Equal(1, g.Divisions, "divided once the lipids were there");
            Assert.Equal(1, Events(g, "lipids-short"), "lipids-short exactly once");
            Assert.Equal(1, Events(g, "divide"), "divide event");
            Assert.Equal(0, g.Cells[0].Proteins, "proteins become 0");
            Assert.Equal(before + g.Tuning.ErMakeLipid - need, g.Cells[0].Lipids, "lipids drop by divideLipids");
            Assert.True(!g.Cells[0].WaitingForLipids, "the wait is over");

            Game rich = New(Quiet + DnaReady + "divideProteins = 40\nstartLipids = 90000\ngoalCells = 2");
            rich.Step(InputFrame.None);
            rich.Step(InputFrame.None);
            Assert.Equal(1, rich.Divisions, "with lipids it divides at once");
            Assert.Equal(0, Events(rich, "lipids-short"), "and never waits");
            Assert.True(Fixtures.HasEvent(rich, "goal"), "goal event at goalCells");
            Fixtures.GlueAll(rich);
            rich.Step(InputFrame.None);
            Assert.Equal(Outcome.Complete, rich.End, "complete once its seam is glued");
        }

        /// <summary>AC-6: growing spends lipids on one more room, or changes nothing.</summary>
        [Test]
        public static void GrowBuysRoom()
        {
            Assert.Equal(7, (int)InputFrame.GrowMembrane.Pack(), "grow is input code 7");
            Game g = New(Quiet), twin = New(Quiet);
            int room = g.Cells[0].Space;
            g.Step(InputFrame.Unpack(7));
            twin.Step(InputFrame.None);
            Assert.Equal(twin.Cells[0].Lipids - g.Tuning.GrowLipids * Game.Milli, g.Cells[0].Lipids, "lipids drop by growLipids");
            Assert.Equal(room + 1, g.Cells[0].Space, "one more room");
            Assert.Equal(1, Events(g, "grow"), "grow event");
            Assert.Equal("room " + (room + 1), Detail(g, "grow"), "grow detail");
            Assert.Equal(room, twin.Cells[0].Space, "no input, no room");

            foreach (string refused in new[] { "startLipids = " + (GrowCost - 1), "spaceMax = 8\nspaceBase = 8" })
            {
                Game a = New(Quiet + refused), b = New(Quiet + refused);
                Assert.True(!a.Cells[0].CanGrow, refused + ": cannot grow");
                a.Step(InputFrame.GrowMembrane);
                b.Step(InputFrame.None);
                Assert.Equal(b.StateHash(false).Hex, a.StateHash(false).Hex, refused + ": same state as a step with no input");
                Assert.Equal(0, Events(a, "grow"), refused + ": no grow event");
            }
            Game over = New(Quiet + DnaReady + "divideProteins = 20\nstartLipids = 90000\ngoalCells = 2");
            over.Step(InputFrame.None);
            Fixtures.GlueAll(over);
            over.Step(InputFrame.None);
            Assert.Equal(Outcome.Complete, over.End, "the run is over");
            string hash = over.StateHash(false).Hex;
            int lipids = over.Cells[0].Lipids, space = over.Cells[0].Space;
            over.Step(InputFrame.GrowMembrane);
            Assert.Equal(hash, over.StateHash(false).Hex, "after the end: no state change");
            Assert.Equal(lipids, over.Cells[0].Lipids, "after the end: lipids kept");
            Assert.Equal(space, over.Cells[0].Space, "after the end: room kept");

            Game most = New(Quiet + "spaceBase = 8\nspaceMax = 9\nstartLipids = 90000");
            most.Step(InputFrame.GrowMembrane);
            most.Step(InputFrame.GrowMembrane);
            Assert.Equal(9, most.Cells[0].Space, "room never passes spaceMax");
        }

        /// <summary>AC-7: building an ER, its refusals, no room from a division, and the starter ER survives setbacks.</summary>
        [Test]
        public static void BuildingAnEr()
        {
            // Job 067: with buildFrames 0 the new ER is built on its step. Its stock is empty, so the store sends it a
            // parcel of glucose and one of ATP and it makes nothing yet, but it pays upkeep.
            Game g = New(Quiet + Fixtures.Instant), twin = New(Quiet + Fixtures.Instant);
            Tuning t = g.Tuning;
            g.Step(InputFrame.Unpack(6));
            twin.Step(InputFrame.None);
            Assert.Equal(2, g.Cells[0].Count(Kind.Er), "a second ER");
            Assert.Equal(2, g.Cells[0].Built(Kind.Er), "built at once");
            Assert.Equal("er", Detail(g, "build"), "build event with detail er");
            Assert.Equal(twin.Cells[0].Atp - t.CostAtp[(int)Kind.Er] * Game.Milli - g.Cells[0].Parcel(Kind.Er, Molecule.Atp) - t.UpkeepAtp, g.Cells[0].Atp, "erAtp paid, a parcel of ATP sent, and the new ER pays upkeep");
            Assert.Equal(twin.Cells[0].Amino - t.CostAmino[(int)Kind.Er] * Game.Milli, g.Cells[0].Amino, "erAmino paid");
            Assert.Equal(twin.Cells[0].Glucose - g.Cells[0].Parcel(Kind.Er, Molecule.Glucose), g.Cells[0].Glucose, "a parcel of glucose sent");
            Assert.Equal(twin.Cells[0].Lipids, g.Cells[0].Lipids, "the new ER has no stock yet");
            Assert.Equal(2, g.Cells[0].Shipments.Count, "two shipments on their way");

            // with the shipped construction time the ER pays its cost but no upkeep until it is built
            Game slow = New(Quiet), slowTwin = New(Quiet);
            slow.Step(InputFrame.Unpack(6));
            slowTwin.Step(InputFrame.None);
            Assert.Equal(1, slow.Cells[0].Built(Kind.Er), "under construction");
            Assert.Equal(slowTwin.Cells[0].Atp - t.CostAtp[(int)Kind.Er] * Game.Milli, slow.Cells[0].Atp, "cost paid, no upkeep yet");

            Game full = New(Quiet + "spaceBase = 4\nspaceMax = 4");
            full.Step(new InputFrame(Kind.Er));
            Assert.Equal(1, full.Cells[0].Count(Kind.Er), "no room: refused");
            Game poor = New(Quiet + "startAtp = 0");
            poor.Step(new InputFrame(Kind.Er));
            Assert.Equal(1, poor.Cells[0].Count(Kind.Er), "no ATP: refused");
            Game noAmino = New(Quiet + "startAmino = 0");
            noAmino.Step(new InputFrame(Kind.Er));
            Assert.Equal(1, noAmino.Cells[0].Count(Kind.Er), "no amino acids: refused");

            Game div = New(Quiet + DnaReady + "divideProteins = 20\nstartLipids = 90000");
            int room = div.Cells[0].Space;
            div.Step(InputFrame.None);
            Assert.Equal(1, div.Divisions, "divided");
            Assert.Equal(room, div.Cells[0].Space, "a division adds no room");

            Game hurt = Fixtures.With("startAtp = 100000\nimportGlucose = 0\nstartGlucose = 0\nvirusChance = 0").NewGame(Difficulty.Normal, 1);   // not stocked: it starves
            hurt.Step(new InputFrame(Kind.Er));
            hurt.Step(InputFrame.GrowMembrane);
            Assert.Equal(2, hurt.Cells[0].Count(Kind.Er), "built an ER");
            int grown = hurt.Cells[0].Space;
            for (int i = 0; i < 8000; i++) hurt.Step(InputFrame.None);
            Assert.True(hurt.Setbacks >= 2, "several setbacks");
            Assert.Equal(1, hurt.Cells[0].Count(Kind.Er), "the built ER broke down, the starter ER never does");
            Assert.Equal(grown, hurt.Cells[0].Space, "a setback leaves the room alone");
        }

        /// <summary>AC-8: input codes 0 to 7 (8 and 9 are the gene picks of job 066), and a replay with the two codes of job 065.</summary>
        [Test]
        public static void InputCodesAndReplay()
        {
            for (int b = 0; b <= 7; b++) Assert.Equal((byte)b, InputFrame.Unpack((byte)b).Pack(), "pack/unpack of " + b);
            Assert.Equal(Kind.Er, InputFrame.Unpack(6).Build, "6 builds an ER");
            Assert.True(InputFrame.Unpack(7).Grow && InputFrame.Unpack(7).Build == Kind.None, "7 grows");
            Assert.Throws<FormatException>(() => InputFrame.Unpack(10), "byte 10");
            Assert.Throws<FormatException>(() => InputFrame.Unpack(255), "byte 255");
            Assert.Throws<FormatException>(() => Replay.Parse("cytocoon-replay 1\nseed 1\nframes 1\ninput 1*0a\n"), "replay with byte 10");

            var rec = new Recorder(Difficulty.Normal, 5);
            Game g = Fixtures.Data.NewGame(Difficulty.Normal, 5);
            for (int i = 0; i < 2000; i++)
            {
                InputFrame f = i == 10 ? InputFrame.Unpack(6) : i == 20 ? InputFrame.Unpack(7) : InputFrame.None;
                rec.Add(f);
                g.Step(f);
            }
            Assert.Equal(2, g.Cells[0].Count(Kind.Er), "the run built an ER");
            Assert.Equal(g.Tuning.SpaceBase + 1, g.Cells[0].Space, "the run grew once");
            string text = rec.Replay.Write();
            Replay parsed = Replay.Parse(text);
            Assert.Equal(text, parsed.Write(), "write/parse/write is stable");
            Assert.Equal((byte)6, parsed.Inputs[10], "byte 6 survives");
            Assert.Equal((byte)7, parsed.Inputs[20], "byte 7 survives");
            RunResult play = Runs.Replay(parsed, Fixtures.Data);
            Assert.Equal(g.Checksum(), play.Checksum, "the replay gives the same checksum");
            Assert.True(Fixtures.HasEvent(play, "grow") && Fixtures.HasEvent(play, "build"), "grow and build events in the replay");
        }

        /// <summary>AC-9: tuning that could softlock, or lacks a key, is refused.</summary>
        [Test]
        public static void TuningRefusals()
        {
            foreach (string bad in new[] { "divideLipids = 101", "growLipids = 101", "spaceMax = 7", "startErs = 0", "divideProteins = 0" })
                Assert.Throws<FormatException>(() => Tuning.Parse(Fixtures.TuningText + "\n" + bad + "\n", Difficulty.Normal), bad);
            string without = Regex.Replace(Fixtures.TuningText, "(?m)^erUseGlucose\\s*=.*$", "");
            Assert.True(without != Fixtures.TuningText, "erUseGlucose is in tuning.txt");
            Assert.Throws<FormatException>(() => Tuning.Parse(without, Difficulty.Normal), "missing erUseGlucose");
            Tuning ok = Tuning.Parse(Fixtures.TuningText + "\ndivideLipids = 100\ngrowLipids = 100\nspaceBase = 8\nspaceMax = 8\n", Difficulty.Normal);
            Assert.Equal(100, ok.DivideLipids, "divideLipids = storageBase is allowed");
        }

        /// <summary>AC-10: the new state is in the checksum.</summary>
        [Test]
        public static void NewStateIsInTheChecksum()
        {
            string basic = Fixtures.Data.NewGame(Difficulty.Normal, 1).Checksum();
            Assert.True(New("startLipids = 20001").Checksum() != basic, "lipids are in the checksum");
            Assert.True(New("startNucleotides = 1").Checksum() != basic, "nucleotides are in the checksum");
            Assert.True(New("startLipids = 20001").StateHash(false).Hex != Fixtures.Data.NewGame(Difficulty.Normal, 1).StateHash(false).Hex, "and in the softlock hash");

            Game a = New(Quiet), b = New(Quiet + "riboProtein = 21");
            a.Step(InputFrame.None);
            b.Step(InputFrame.None);
            Assert.Equal(a.Cells[0].Proteins + 1, b.Cells[0].Proteins, "the games differ in proteins");
            Assert.True(a.Checksum() != b.Checksum(), "proteins are in the checksum");
            Assert.True(a.StateHash(false).Hex != b.StateHash(false).Hex, "proteins are in the softlock hash");

            Game grew = New(Quiet + "spaceBase = 8\nstartLipids = " + (20000 + GrowCost)), wide = New(Quiet + "spaceBase = 9\nstartLipids = 20000");
            grew.Step(InputFrame.GrowMembrane);
            wide.Step(InputFrame.None);
            Assert.Equal(wide.Cells[0].Lipids, grew.Cells[0].Lipids, "same lipids");
            Assert.Equal(wide.Cells[0].Space, grew.Cells[0].Space, "same room");
            Assert.True(grew.Checksum() != wide.Checksum(), "grown rooms are in the checksum");
            Assert.True(grew.StateHash(false).Hex != wide.StateHash(false).Hex, "grown rooms are in the softlock hash");

            string[] sums = new string[2];
            for (int run = 0; run < 2; run++)
            {
                Game g = Fixtures.Data.NewGame(Difficulty.Normal, 7);
                for (int i = 0; i < 4000; i++) g.Step(i % 211 == 0 ? InputFrame.GrowMembrane : Fixtures.Scripted(i));
                sums[run] = g.Checksum();
            }
            Assert.Equal(sums[0], sums[1], "the same scripted run twice");
        }

        /// <summary>AC-11: a player who does nothing never softlocks, and finishes on easy and normal.</summary>
        [Test]
        public static void NoInputNeverSoftlocks()
        {
            foreach (Difficulty d in new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard })
                for (ulong seed = 1; seed <= 3; seed++)
                {
                    var empty = new Replay { Difficulty = d, Seed = seed };
                    for (int i = 0; i < Runs.BotMaxFrames; i++) empty.Inputs.Add(0);
                    RunResult r = Runs.Replay(empty, Fixtures.Data);
                    Assert.True(r.Outcome != Outcome.Softlock && r.Outcome != Outcome.Crash, d + " seed " + seed + ": no softlock, got " + r.Outcome);
                    if (d != Difficulty.Hard) Assert.Equal(Outcome.Complete, r.Outcome, d + " seed " + seed + ": outcome");
                }
        }

        /// <summary>AC-20: one line of explanation for every molecule, every organelle kind and Grow.</summary>
        [Test]
        public static void ExplanationsAreOneLine()
        {
            var all = new System.Collections.Generic.List<string>();
            foreach (Molecule m in Molecules.All) all.Add(Explain.Of(m));
            foreach (Kind k in Kinds.All) all.Add(Explain.Of(k));
            all.Add(Explain.Grow);
            Assert.Equal(14, all.Count, "6 molecules, 7 kinds (job 070: the peroxisome) and Grow");
            foreach (string s in all)
            {
                Assert.True(!string.IsNullOrWhiteSpace(s), "an explanation is not empty");
                Assert.True(s.IndexOf('\n') < 0 && s.IndexOf('\r') < 0, "one line: " + s);
                Assert.True(s.Length <= 90, "at most 90 characters: " + s);
            }
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++) Assert.True(all[i] != all[j], "every explanation is its own text");
            string er = Explain.Of(Kind.Er);
            Assert.True(er.Contains("glucose") && er.Contains("ATP") && er.Contains("lipids"), "the ER's names glucose, ATP and lipids");
            Assert.Equal("Membrane material from the ER. They buy room and are needed to divide.", Explain.Of(Molecule.Lipids), "lipids text");
            Assert.Equal("Spend lipids on more membrane: room for one more organelle.", Explain.Grow, "grow text");
            Assert.Equal("Lipids", Molecules.Name(Molecule.Lipids), "name");
        }

        /// <summary>AC-22: the greedy bot keeps the lipids a division takes, and wants an ER while it waits for lipids.</summary>
        [Test]
        public static void GreedyGrowsAndBuildsErs()
        {
            var greedy = new GreedyPolicy();
            const string fullRoom = Quiet + "spaceBase = 4\nspaceMax = 20\n";
            Game rich = New(fullRoom + "startLipids = " + (GrowCost + DivideCost));
            Assert.True(greedy.Decide(new Observation(rich)).Grow, "room full and lipids = growLipids + divideLipids: grow");
            Game thin = New(fullRoom + "startLipids = " + (GrowCost + DivideCost - 1000));
            Assert.True(new Observation(thin).CanGrow, "it could grow");
            InputFrame waits = greedy.Decide(new Observation(thin));
            Assert.True(!waits.Grow && waits.Place == Kind.None && waits.Build == Kind.None, "but lipids below growLipids + divideLipids: no grow, no build (job 067: a track at most)");
            Game open = New(Quiet + "startLipids = 90000");
            Assert.True(!greedy.Decide(new Observation(open)).Grow, "room left: it does not grow");
            Game atMost = New(Quiet + "spaceBase = 4\nspaceMax = 4\nstartLipids = 90000");
            InputFrame most = greedy.Decide(new Observation(atMost));
            Assert.True(!most.Grow && most.Place == Kind.None && most.Build == Kind.None, "room at the most: no grow, no build (job 067: a track at most)");

            const string balanced = Quiet + "startTransporters = 3\nstartMitochondria = 2\nstartRibosomes = 2\nspaceBase = 12\nspaceMax = 20\nstartLipids = 0\n";
            Game waiting = New(balanced + "divideProteins = 40");
            waiting.Step(InputFrame.None);
            var view = new Observation(waiting);
            Assert.True(view.WaitingForLipids, "waiting for lipids");
            Assert.Equal(Kind.Er, GreedyPolicy.Want(view), "waiting with fewer ERs than ribosomes: an ER");
            while (waiting.Frame % GreedyPolicy.DecideFrames != 0) waiting.Step(InputFrame.None);
            InputFrame builds = greedy.Decide(view);
            Assert.True(builds.Place == Kind.Er || builds.IsTrack, "and it places one, or first lays a track to a machine short of supply (job 067)");
            Game even = New(balanced + "divideProteins = 40\nstartErs = 2");
            even.Step(InputFrame.None);
            Assert.True(even.Cells[0].WaitingForLipids, "waiting for lipids");
            Assert.Equal(Kind.Ribosome, GreedyPolicy.Want(new Observation(even)), "as many ERs as ribosomes: a ribosome");
            Game busy = New(balanced);
            busy.Step(InputFrame.None);
            Assert.Equal(Kind.Ribosome, GreedyPolicy.Want(new Observation(busy)), "not waiting: a ribosome");

            Game start = New(Quiet);
            var o = new Observation(start);
            Tuning t = start.Tuning;
            Assert.Equal(t.StartLipids / Game.Milli, o.Lipids, "lipids in the observation");
            Assert.Equal(o.Lipids, o.Amount(Molecule.Lipids), "lipids by molecule");
            Assert.Equal(0, o.ProteinPercent, "proteins percent");
            Assert.Equal(t.DivideLipids, o.DivideLipids, "lipids to divide");
            Assert.Equal(t.GrowLipids, o.GrowCost, "grow cost");
            Assert.Equal(t.SpaceMax, o.SpaceMax, "most room");
            Assert.Equal(o.Count(Kind.Mitochondrion) * t.MitoGlucose + o.Count(Kind.Er) * t.ErUseGlucose, o.GlucoseUse, "glucose use counts the ERs");
            Assert.Equal(t.ErMakeLipid, o.LipidsMade, "lipids made");
            Assert.Equal(t.ImportNucleotide, o.NucleotidesIn, "nucleotides in");
        }
    }
}
