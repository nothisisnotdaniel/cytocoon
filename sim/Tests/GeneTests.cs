using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cytocoon.Core;
using Cytocoon.Look;

namespace Cytocoon.Sim.Tests
{
    /// <summary>The nucleus reads genes and copies its DNA (job 066).</summary>
    public static class GeneTests
    {
        /// <summary>A quiet outside: no viruses, food and oxygen always 100 %, so a transporter brings in exactly importNucleotide per step.</summary>
        const string Quiet = "virusChance = 0\nfoodMin = 100\nfoodMax = 100\noxygenMin = 100\noxygenMax = 100\n";
        /// <summary>No proteins are made, so no division empties the DNA copy.</summary>
        const string NoProteins = "startAmino = 0\nimportAmino = 0\n";
        /// <summary>Plenty to build with.</summary>
        const string Rich = "startAtp = 100000\nstartAmino = 100000\n";
        /// <summary>The DNA copy is full on the first step.</summary>
        const string DnaReady = "divideNucleotides = 1\nnucleusRate = 1000\nstartNucleotides = 1000\n";

        static readonly InputFrame PickVacuole = InputFrame.Unpack(8), PickLysosome = InputFrame.Unpack(9);

        /// <summary>A game whose starters are stocked (job 067), so their machines run each step as they ran from the store.</summary>
        static Game New(string lines, Difficulty d = Difficulty.Normal, ulong seed = 1) { return Fixtures.Stocked(Fixtures.With(lines).NewGame(d, seed)); }

        static int Events(Game g, string type, int cell = 0)
        {
            int n = 0;
            foreach (GameEvent e in g.Events) if (e.Type == type && (cell == 0 || e.Cell == cell)) n++;
            return n;
        }

        static int Events(RunResult r, string type)
        {
            int n = 0;
            foreach (GameEvent e in r.Events) if (e.Type == type) n++;
            return n;
        }

        static List<string> Details(Game g, string type, int cell = 0)
        {
            var d = new List<string>();
            foreach (GameEvent e in g.Events) if (e.Type == type && (cell == 0 || e.Cell == cell)) d.Add(e.Text);
            return d;
        }

        /// <summary>
        /// One step whose nucleus work is checked against rule 5: the nucleus takes min(nucleusRate, store, rest) for
        /// the gene being read, else for the DNA copy, else nothing, and nothing else touches the store, the gene or
        /// the copy. Needs a constant food of 100 % (<see cref="Quiet"/>) and no vacuole built in this step.
        /// Returns what the nucleus took.
        /// </summary>
        static int StepChecked(Game g, InputFrame f, string what)
        {
            Tuning t = g.Tuning;
            Kind reading = g.Cells[0].Reading;
            int read = g.Cells[0].GeneRead, dna = g.Cells[0].DnaCopied, divisions = g.Divisions, cap = g.Cells[0].Storage;
            if (f.Gene != Kind.None && g.Cells[0].CanPickGene(f.Gene)) { reading = f.Gene; read = 0; }
            int store = g.Cells[0].Nucleotides + g.Cells[0].Count(Kind.Transporter) * t.ImportNucleotide * g.Food / 100;
            int take = 0;
            g.Step(f);
            if (reading != Kind.None)
            {
                int cost = t.GeneCost[(int)reading] * Game.Milli;
                take = Math.Min(t.NucleusRate, Math.Min(store, cost - read));
                if (read + take >= cost)
                {
                    Assert.True(g.Cells[0].Unlocked(reading), what + ": the gene is read, the kind is unlocked");
                    Assert.Equal(Kind.None, g.Cells[0].Reading, what + ": the nucleus reads no gene any more");
                    Assert.Equal(0, g.Cells[0].GeneRead, what + ": nothing is read of no gene");
                }
                else
                {
                    Assert.Equal(reading, g.Cells[0].Reading, what + ": still reading");
                    Assert.Equal(read + take, g.Cells[0].GeneRead, what + ": the gene got min(nucleusRate, store, rest)");
                    Assert.True(!g.Cells[0].Unlocked(reading), what + ": still locked");
                }
                Assert.Equal(g.Divisions > divisions ? 0 : dna, g.Cells[0].DnaCopied, what + ": the DNA copy waits while a gene is read");
            }
            else
            {
                take = Math.Min(t.NucleusRate, Math.Min(store, g.Cells[0].DnaNeeded - dna));
                Assert.True(take >= 0, what + ": the copy never passes divideNucleotides");
                Assert.Equal(g.Divisions > divisions ? 0 : dna + take, g.Cells[0].DnaCopied, what + ": the copy got min(nucleusRate, store, rest)");
                Assert.Equal(Kind.None, g.Cells[0].Reading, what + ": no gene is read");
                Assert.Equal(0, g.Cells[0].GeneRead, what + ": nothing is read");
            }
            Assert.Equal(Math.Min(cap, store - take), g.Cells[0].Nucleotides, what + ": the store lost exactly what the nucleus took");
            Assert.True(g.Cells[0].DnaCopied <= g.Cells[0].DnaNeeded, what + ": the copy never passes divideNucleotides x 1000");
            return take;
        }

        /// <summary>AC-1: both gene kinds start locked, and building a locked kind changes nothing.</summary>
        [Test]
        public static void StartStateAndLockedBuild()
        {
            Game g = Fixtures.Data.NewGame(Difficulty.Normal, 1);
            Assert.True(!g.Cells[0].Unlocked(Kind.Vacuole) && !g.Cells[0].Unlocked(Kind.Lysosome), "the vacuole and the lysosome start locked");
            foreach (Kind k in new[] { Kind.Transporter, Kind.Mitochondrion, Kind.Ribosome, Kind.Er })
            {
                Assert.True(g.Cells[0].Unlocked(k), Kinds.Id(k) + " is unlocked");
                Assert.True(!Kinds.HasGene(k), Kinds.Id(k) + " has no gene");
            }
            Assert.True(Kinds.HasGene(Kind.Vacuole) && Kinds.HasGene(Kind.Lysosome), "the vacuole and the lysosome have a gene");
            Assert.Equal(0, g.Cells[0].DnaCopied, "DNA copied");
            Assert.Equal(Kind.None, g.Cells[0].Reading, "no gene being read");
            Assert.Equal(0, g.Cells[0].GeneRead, "nothing read");
            Assert.True(!g.Cells[0].WaitingForDna, "not waiting for the DNA copy");

            foreach (byte code in new byte[] { 4, 5 })
            {
                Game a = New(Rich), b = New(Rich);
                Kind k = (Kind)code;
                Assert.True(a.Cells[0].Atp >= a.Tuning.CostAtp[code] * Game.Milli && a.Cells[0].Amino >= a.Tuning.CostAmino[code] * Game.Milli && a.Cells[0].Organelles.Count < a.Cells[0].Space, "it could pay and has room");
                Assert.True(!a.Cells[0].CanBuild(k), Kinds.Id(k) + " cannot be built while locked");
                a.Step(InputFrame.Unpack(code));
                b.Step(InputFrame.None);
                Assert.Equal(b.StateHash(false).Hex, a.StateHash(false).Hex, "build code " + code + " while locked: same state as a step with no input");
                Assert.Equal(b.Checksum(), a.Checksum(), "build code " + code + " while locked: same checksum");
                Assert.Equal(0, Events(a, "build"), "no build event");
                Assert.Equal(0, a.Cells[0].Count(k), "nothing built");
            }
            Game other = New(Rich);
            other.Step(new InputFrame(Kind.Er));
            Assert.Equal(2, other.Cells[0].Count(Kind.Er), "a kind without a gene is built as ever");
        }

        /// <summary>AC-2: the gene pick starts a read, or changes nothing.</summary>
        [Test]
        public static void GenePick()
        {
            Assert.Equal(Kind.Vacuole, PickVacuole.Gene, "code 8 is the vacuole gene");
            Assert.Equal(Kind.Lysosome, PickLysosome.Gene, "code 9 is the lysosome gene");
            foreach (Kind k in new[] { Kind.Vacuole, Kind.Lysosome })
            {
                Game g = New(Quiet);
                Assert.Equal(0, g.Cells[0].Nucleotides, "an empty store is enough to start");
                Assert.True(g.Cells[0].CanPickGene(k), "the gene can be picked");
                g.Step(InputFrame.Unpack(Kinds.GeneCode(k)));
                Assert.Equal(k, g.Cells[0].Reading, "the nucleus reads the " + Kinds.Id(k) + " gene");
                Assert.Equal(1, Events(g, "gene-start"), "gene-start once");
                Assert.Equal(Kinds.Id(k), Details(g, "gene-start")[0], "gene-start detail");
                Assert.Equal(g.Tuning.ImportNucleotide, g.Cells[0].GeneRead, "it started at 0 and read what came in this step");
                Assert.True(!g.Cells[0].Unlocked(k), "still locked");
                Assert.True(!g.Cells[0].CanPickGene(Kind.Vacuole) && !g.Cells[0].CanPickGene(Kind.Lysosome), "no pick while a gene is read");
            }

            // a pick while a gene is being read
            Game busy = New(Quiet), twin = New(Quiet);
            busy.Step(PickVacuole);
            twin.Step(PickVacuole);
            busy.Step(PickLysosome);
            twin.Step(InputFrame.None);
            Assert.Equal(twin.Checksum(), busy.Checksum(), "a pick while a gene is read changes no state");
            Assert.Equal(twin.StateHash(false).Hex, busy.StateHash(false).Hex, "nor the softlock hash");
            Assert.Equal(Kind.Vacuole, busy.Cells[0].Reading, "the first gene is read to the end");
            Assert.Equal(1, Events(busy, "gene-start"), "no second gene-start");
            busy.Step(PickVacuole);
            twin.Step(InputFrame.None);
            Assert.Equal(twin.Checksum(), busy.Checksum(), "picking the gene being read again changes no state");

            // a pick of an unlocked kind
            Game open = New(Quiet + Fixtures.QuickGenes), openTwin = New(Quiet + Fixtures.QuickGenes);
            Fixtures.Unlock(open);
            Fixtures.Unlock(openTwin);
            open.Step(PickVacuole);
            openTwin.Step(InputFrame.None);
            Assert.Equal(openTwin.Checksum(), open.Checksum(), "a pick of an unlocked kind changes no state");
            Assert.Equal(2, Events(open, "gene-start"), "no gene-start for an unlocked kind");
            Assert.True(!open.Cells[0].CanPickGene(Kind.Vacuole), "an unlocked kind cannot be picked");

            // a pick after the end
            Game over = New(Quiet + DnaReady + "divideProteins = 20\nstartLipids = 90000\ngoalCells = 2");
            over.Step(InputFrame.None);
            Fixtures.GlueAll(over);
            over.Step(InputFrame.None);
            Assert.Equal(Outcome.Complete, over.End, "the run is over");
            string sum = over.Checksum();
            over.Step(PickLysosome);
            Assert.Equal(sum, over.Checksum(), "a pick after the end changes no state");
            Assert.Equal(Kind.None, over.Cells[0].Reading, "and starts no read");
            Assert.Equal(0, Events(over, "gene-start"), "and emits nothing");
        }

        /// <summary>AC-3: a gene is read step by step from the store, the DNA copy waits, and the read gene unlocks its kind.</summary>
        [Test]
        public static void ReadingAGene()
        {
            foreach (string store in new[] { "startNucleotides = 100000\n", "startNucleotides = 0\n", "startNucleotides = 100000\nvacuoleGene = 1\n", "startNucleotides = 7\nnucleusRate = 40\n" })
            {
                // a ribosome that needs more than any store (so nothing is shipped to it) and no amino acids coming in, so only a build takes amino acids
                Game g = New(Quiet + Rich + "importAmino = 0\nriboAmino = 1000000\nriboAtp = 1000000\n" + store);
                Tuning t = g.Tuning;
                string what = store.Trim().Replace('\n', ' ');
                for (int i = 0; i < 5; i++) StepChecked(g, InputFrame.None, what + ", before the pick");
                int copied = g.Cells[0].DnaCopied;
                Assert.True(store.StartsWith("startNucleotides = 0", StringComparison.Ordinal) || copied > 0, what + ": the copy had begun");
                int steps = 0, took = 0;
                took += StepChecked(g, PickVacuole, what + ", the pick");
                while (g.Cells[0].Reading != Kind.None && steps < 20000)
                {
                    Assert.True(!g.Cells[0].CanBuild(Kind.Vacuole), what + ": locked until the gene is read");
                    Assert.Equal(0, Events(g, "gene"), what + ": no gene event before the gene is read");
                    took += StepChecked(g, InputFrame.None, what + ", reading step " + steps);
                    Assert.Equal(copied, g.Cells[0].DnaCopied, what + ": the DNA copy does not change while the gene is read");
                    steps++;
                }
                Assert.Equal(t.GeneCost[(int)Kind.Vacuole] * Game.Milli, took, what + ": the gene took exactly vacuoleGene x 1000");
                Assert.Equal(1, Events(g, "gene"), what + ": gene emitted once");
                Assert.Equal("vacuole unlocked", Details(g, "gene")[0], what + ": gene detail");
                Assert.True(g.Cells[0].Unlocked(Kind.Vacuole) && !g.Cells[0].Unlocked(Kind.Lysosome), what + ": only the vacuole is unlocked");
                for (int i = 0; i < 5; i++) StepChecked(g, InputFrame.None, what + ", after the gene");
                Assert.Equal(1, Events(g, "gene"), what + ": gene never emitted again");

                // from then on the build input works at its normal cost
                Assert.True(g.Cells[0].CanBuild(Kind.Vacuole), what + ": the vacuole can be built");
                int amino = g.Cells[0].Amino;
                g.Step(new InputFrame(Kind.Vacuole));
                Assert.Equal(1, g.Cells[0].Count(Kind.Vacuole), what + ": a vacuole is built");
                Assert.Equal(amino - t.CostAmino[(int)Kind.Vacuole] * Game.Milli, g.Cells[0].Amino, what + ": at its normal amino acid cost");
                Assert.True(!g.Cells[0].CanBuild(Kind.Lysosome), what + ": the lysosome is still locked");
            }
            // an empty store: the gene only gets what comes in
            Game slow = New(Quiet + NoProteins);
            slow.Step(PickLysosome);
            for (int i = 0; i < 100; i++)
            {
                Assert.Equal(slow.Tuning.ImportNucleotide, StepChecked(slow, InputFrame.None, "empty store"), "with an empty store the nucleus takes what the transporter brought");
                Assert.Equal(0, slow.Cells[0].Nucleotides, "and the store stays empty");
            }
        }

        /// <summary>AC-4: with no gene the nucleus copies its DNA up to divideNucleotides, then takes nothing.</summary>
        [Test]
        public static void DnaCopy()
        {
            foreach (string store in new[] { "startNucleotides = 100000\n", "startNucleotides = 0\n", "startNucleotides = 100000\nnucleusRate = 37\n" })
            {
                Game g = New(Quiet + NoProteins + store);
                Tuning t = g.Tuning;
                string what = store.Trim().Replace('\n', ' ');
                int steps = 0, took = 0, rate = Math.Min(t.NucleusRate, store.Contains("= 0") ? t.ImportNucleotide : t.NucleusRate);
                while (!g.Cells[0].DnaFull && steps < 20000)
                {
                    Assert.Equal(0, Events(g, "dna-copied"), what + ": no dna-copied before the copy is full");
                    int take = StepChecked(g, InputFrame.None, what + ", copy step " + steps);
                    if (!g.Cells[0].DnaFull) Assert.Equal(rate, take, what + ": a full step of the copy");
                    took += take;
                    steps++;
                }
                Assert.Equal(t.DivideNucleotides * Game.Milli, g.Cells[0].DnaCopied, what + ": the copy is exactly divideNucleotides x 1000");
                Assert.Equal(g.Cells[0].DnaCopied, took, what + ": all of it came from the store");
                Assert.Equal(1, Events(g, "dna-copied"), what + ": dna-copied once");
                Assert.Equal("copy 1", Details(g, "dna-copied")[0], what + ": dna-copied detail");
                Assert.True(g.Cells[0].NucleusIdle, what + ": the nucleus is idle");
                Assert.Equal(0, g.Cells[0].NucleusTake, what + ": an idle nucleus takes nothing");
                for (int i = 0; i < 400; i++)
                {
                    int before = g.Cells[0].Nucleotides;
                    Assert.Equal(0, StepChecked(g, InputFrame.None, what + ", idle step " + i), what + ": the idle nucleus takes nothing");
                    Assert.Equal(Math.Min(g.Cells[0].Storage, before + t.ImportNucleotide), g.Cells[0].Nucleotides, what + ": nucleotides fill the store as before");
                }
                Assert.Equal(1, Events(g, "dna-copied"), what + ": dna-copied never again without a division");
                Assert.Equal(0, g.Divisions, what + ": no division without proteins");
            }
        }

        /// <summary>
        /// AC-5: with proteins and lipids ready the division waits for the DNA copy, says so once, and happens on the
        /// first step with a full copy, which empties the copy. dna-short comes at most once per division because
        /// proteins never fall below divideProteins before the division and a copy never shrinks before it.
        /// </summary>
        [Test]
        public static void DivisionNeedsTheDnaCopy()
        {
            Game g = New(Quiet + "divideProteins = 40\nstartLipids = 90000");
            g.Step(InputFrame.None);
            Assert.True(!g.Cells[0].WaitingForDna, "not waiting before the proteins are ready");
            Assert.Equal(0, Events(g, "dna-short", 1), "no dna-short before the proteins are ready");
            g.Step(InputFrame.None);
            Assert.Equal(40, g.Cells[0].Proteins, "proteins ready");
            Assert.True(g.Cells[0].Lipids >= g.Tuning.DivideLipids * Game.Milli, "lipids ready");
            Assert.True(g.Cells[0].WaitingForDna, "waiting for the DNA copy");
            Assert.Equal(1, Events(g, "dna-short", 1), "dna-short on the step the wait begins");
            Assert.Equal("needs the DNA copy to divide", Details(g, "dna-short", 1)[0], "dna-short detail");
            for (int division = 1; division <= 2; division++)
            {
                int steps = 0;
                while (g.Cells[0].Divisions < division && steps < 20000)
                {
                    int proteins = g.Cells[0].Proteins;
                    StepChecked(g, InputFrame.None, "division " + division + ", step " + steps);
                    Assert.True(g.Cells[0].Proteins >= proteins || g.Cells[0].Divisions == division, "proteins never fall before the division");
                    if (g.Cells[0].Divisions < division && g.Cells[0].Proteins >= g.Tuning.DivideProteins)
                    {
                        Assert.True(!g.Cells[0].DnaFull, "no division, so the copy is not full");
                        Assert.True(g.Cells[0].WaitingForDna, "and the cell waits for it");
                    }
                    steps++;
                }
                Assert.Equal(division, g.Cells[0].Divisions, "divided on the first step with the copy full");
                Assert.Equal(0, g.Cells[0].DnaCopied, "the copy is 0 again");
                Assert.True(!g.Cells[0].WaitingForDna, "the wait is over");
                Assert.Equal(division, Events(g, "dna-short", 1), "dna-short exactly once per division");
                Assert.Equal(division, Events(g, "dna-copied", 1), "dna-copied once per division");
                Assert.Equal("copy " + division, Details(g, "dna-copied", 1)[division - 1], "dna-copied detail");
                if (division == 1) Assert.Equal(0, Events(g, "lipids-short", 1), "lipids were not short for the first division");
                GameEvent copied = default(GameEvent), divide = default(GameEvent);
                foreach (GameEvent e in g.Events)
                {
                    if (e.Cell == 1 && e.Type == "dna-copied") copied = e;
                    if (e.Cell == 1 && e.Type == "divide") divide = e;
                }
                Assert.Equal(copied.Frame, divide.Frame, "the division is on the step the copy became full");
            }
        }

        /// <summary>AC-6: the lipid wait is as before and independent of the DNA wait.</summary>
        [Test]
        public static void LipidWaitAndDnaWait()
        {
            // the copy is full, lipids are short
            Game lipids = New(Quiet + DnaReady + "divideProteins = 40\nstartLipids = 0");
            lipids.Step(InputFrame.None);
            lipids.Step(InputFrame.None);
            Assert.True(lipids.Cells[0].DnaFull && lipids.Cells[0].WaitingForLipids && !lipids.Cells[0].WaitingForDna, "waits for lipids only");
            int steps = 0;
            while (lipids.Divisions == 0 && steps++ < 20000) lipids.Step(InputFrame.None);
            Assert.Equal(1, lipids.Divisions, "divided once the lipids were there");
            Assert.Equal(1, Events(lipids, "lipids-short"), "lipids-short once");
            Assert.Equal(0, Events(lipids, "dna-short"), "no dna-short");

            // both short; with slow ERs the lipids come last, with fast ERs the DNA copy does
            foreach (string er in new[] { "erMakeLipid = 10\n", "erMakeLipid = 60\n" })
            {
                Game g = New(Quiet + er + "divideProteins = 40\nstartLipids = 0");
                int need = g.Tuning.DivideLipids * Game.Milli;
                g.Step(InputFrame.None);
                g.Step(InputFrame.None);
                Assert.True(g.Cells[0].WaitingForLipids && g.Cells[0].WaitingForDna, er.Trim() + ": both waits are on");
                Assert.Equal(1, Events(g, "lipids-short"), er.Trim() + ": lipids-short");
                Assert.Equal(1, Events(g, "dna-short"), er.Trim() + ": dna-short");
                bool lipidsLast = false, dnaLast = false;
                steps = 0;
                while (g.Divisions == 0 && steps++ < 20000)
                {
                    g.Step(InputFrame.None);
                    if (g.Divisions > 0) break;
                    Assert.True(g.Cells[0].Lipids < need || !g.Cells[0].DnaFull, er.Trim() + ": no division, so one of the two is short");
                    if (g.Cells[0].DnaFull) lipidsLast = true;
                    if (g.Cells[0].Lipids >= need) dnaLast = true;
                }
                Assert.Equal(1, g.Divisions, er.Trim() + ": divided when both were met");
                Assert.True(lipidsLast != dnaLast, er.Trim() + ": one of the two was met first");
                Assert.Equal(er.StartsWith("erMakeLipid = 10", StringComparison.Ordinal), lipidsLast, er.Trim() + ": which one came last");
                Assert.Equal(1, Events(g, "lipids-short"), er.Trim() + ": lipids-short exactly once");
                Assert.Equal(1, Events(g, "dna-short"), er.Trim() + ": dna-short exactly once");
                Assert.True(!g.Cells[0].WaitingForLipids && !g.Cells[0].WaitingForDna, er.Trim() + ": both waits are over");
            }
        }

        /// <summary>AC-7: a setback breaks a lysosome down but never locks it again and never undoes the read or the copy.</summary>
        [Test]
        public static void SetbackKeepsGenesAndProgress()
        {
            // Viruses that take all ATP for 30 of every 60 steps, and a cell that has a setback on its first starving
            // step: the newest organelle breaks down while the nucleus is at work.
            Game g = New("foodMin = 100\nfoodMax = 100\noxygenMin = 100\noxygenMax = 100\nvirusChance = 100\nvirusCheckFrames = 60\nvirusLifeFrames = 30\n"
                         + "virusDrainAtp = 1000000\nstarveDamage = 1000\nlysosomeGene = 1\nlysosomeAtp = 1\nlysosomeAmino = 1\nstartNucleotides = 1000\n" + "importAmino = 0\nriboAmino = 1000000\nriboAtp = 1000000\nstartAmino = 5000\n");
            int steps = 0;
            StepChecked(g, PickLysosome, "pick");
            while (!g.Cells[0].Unlocked(Kind.Lysosome) && steps++ < 2000) StepChecked(g, InputFrame.None, "reading the lysosome gene");
            Assert.True(g.Cells[0].Unlocked(Kind.Lysosome), "the lysosome gene is read");
            while (g.Cells[0].DnaCopied < 2000 && steps++ < 4000) StepChecked(g, InputFrame.None, "copying");
            while (!g.Cells[0].CanBuild(Kind.Lysosome) && steps++ < 6000) StepChecked(g, InputFrame.None, "waiting for ATP");
            StepChecked(g, new InputFrame(Kind.Lysosome), "build");
            Assert.Equal(1, g.Cells[0].Count(Kind.Lysosome), "a lysosome is built");
            StepChecked(g, PickVacuole, "pick the vacuole gene");
            Assert.Equal(Kind.Vacuole, g.Cells[0].Reading, "the vacuole gene is being read");
            int copied = g.Cells[0].DnaCopied;
            Assert.True(copied >= 2000, "the copy has progress");

            bool broke = false;
            while (!broke && steps++ < 8000)
            {
                int read = g.Cells[0].GeneRead, setbacks = g.Setbacks;
                int take = StepChecked(g, InputFrame.None, "towards the setback");   // exact read and copy progress, setback or not
                if (g.Setbacks > setbacks && g.Cells[0].Count(Kind.Lysosome) == 0)
                {
                    broke = true;
                    Assert.Equal(read + take, g.Cells[0].GeneRead, "the setback did not undo the read");
                    Assert.Equal(copied, g.Cells[0].DnaCopied, "the setback did not undo the copy");
                }
            }
            Assert.True(broke, "a setback broke the lysosome down");
            Assert.True(Details(g, "setback").Contains("lysosome broke down"), "setback event of the lysosome");
            Assert.True(g.Cells[0].GeneRead > 0 && g.Cells[0].Reading == Kind.Vacuole, "the vacuole gene is still being read");
            Assert.True(g.Cells[0].Unlocked(Kind.Lysosome), "the lysosome is still unlocked");
            Assert.True(!g.Cells[0].CanPickGene(Kind.Lysosome), "its gene cannot be picked again");
            while (!g.Cells[0].CanBuild(Kind.Lysosome) && steps++ < 10000) StepChecked(g, InputFrame.None, "waiting for ATP again");
            StepChecked(g, new InputFrame(Kind.Lysosome), "build again");
            Assert.Equal(1, g.Cells[0].Count(Kind.Lysosome), "the lysosome is built again (steps " + steps + ", end " + g.End + ", atp " + g.Cells[0].Atp + ", amino " + g.Cells[0].Amino + ", setbacks " + g.Setbacks + ")");
            Assert.Equal(2, Events(g, "build"), "two build events");
        }

        /// <summary>AC-8: input bytes 0 to 9, one action per step, and a replay with the two gene picks.</summary>
        [Test]
        public static void InputCodesAndReplay()
        {
            Assert.Equal((byte)9, InputFrame.MaxCode, "the highest input code");
            for (int b = 0; b <= 9; b++) Assert.Equal((byte)b, InputFrame.Unpack((byte)b).Pack(), "pack/unpack of " + b);
            Assert.Equal((byte)8, InputFrame.PickGene(Kind.Vacuole).Pack(), "the vacuole gene is code 8");
            Assert.Equal((byte)9, InputFrame.PickGene(Kind.Lysosome).Pack(), "the lysosome gene is code 9");
            Assert.True(PickVacuole.Build == Kind.None && !PickVacuole.Grow, "a gene pick carries nothing else");
            Assert.Throws<FormatException>(() => InputFrame.Unpack(10), "byte 10");
            Assert.Throws<FormatException>(() => InputFrame.Unpack(255), "byte 255");
            Assert.Throws<FormatException>(() => Replay.Parse("cytocoon-replay 1\nseed 1\nframes 1\ninput 1*0a\n"), "replay with byte 10");

            var two = new[]
            {
                new InputFrame { Build = Kind.Ribosome, Grow = true },
                new InputFrame { Build = Kind.Ribosome, Gene = Kind.Vacuole },
                new InputFrame { Grow = true, Gene = Kind.Lysosome },
                new InputFrame { Build = Kind.Er, Grow = true, Gene = Kind.Lysosome }
            };
            foreach (InputFrame f in two)
            {
                Game g = Fixtures.Data.NewGame(Difficulty.Normal, 1);
                Assert.Throws<ArgumentException>(() => g.Step(f), "a step with " + f.Actions + " actions");
                var s = new Session(Fixtures.Data.NewGame(Difficulty.Normal, 1), 0);
                s.Tick(f);
                Assert.Equal(Outcome.Crash, s.Outcome, "two actions crash the run");
            }
            Game none = Fixtures.Data.NewGame(Difficulty.Normal, 1);
            Assert.Throws<ArgumentException>(() => none.Step(InputFrame.PickGene(Kind.Ribosome)), "a gene pick of a kind without a gene");

            var rec = new Recorder(Difficulty.Normal, 5);
            Game run = Fixtures.Data.NewGame(Difficulty.Normal, 5);
            for (int i = 0; i < 12000; i++)
            {
                InputFrame f = i == 10 ? PickVacuole : i == 6000 ? PickLysosome : InputFrame.None;
                rec.Add(f);
                run.Step(f);
            }
            Assert.True(run.Cells[0].Unlocked(Kind.Vacuole) && run.Cells[0].Unlocked(Kind.Lysosome), "the run read both genes");
            string text = rec.Replay.Write();
            Replay parsed = Replay.Parse(text);
            Assert.Equal(text, parsed.Write(), "write/parse/write is stable");
            Assert.Equal((byte)8, parsed.Inputs[10], "byte 8 survives");
            Assert.Equal((byte)9, parsed.Inputs[6000], "byte 9 survives");
            RunResult play = Runs.Replay(parsed, Fixtures.Data);
            Assert.Equal(run.Checksum(), play.Checksum, "the replay gives the same checksum");
            Assert.Equal(play.Checksum, Runs.Replay(Replay.Parse(text), Fixtures.Data).Checksum, "and the same again");
            Assert.Equal(2, Events(play, "gene-start"), "two gene-start events in the replay");
            Assert.Equal(2, Events(play, "gene"), "two gene events in the replay");
        }

        static int Shipped(string key)
        {
            Match m = Regex.Match(Fixtures.TuningText, "(?m)^" + key + "\\s*=\\s*(-?\\d+)");
            Assert.True(m.Success, "tuning.txt has the key " + key);
            Assert.True(!Regex.IsMatch(Fixtures.TuningText, "(?m)^\\s*[a-z]+\\." + key + "\\s*="), key + " has no difficulty override");
            return int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>AC-9: tuning that could stop the DNA copy for good is refused; the shipped file is inside its ranges.</summary>
        [Test]
        public static void TuningRefusals()
        {
            foreach (string bad in new[] { "nucleusRate = 0", "divideNucleotides = 0", "vacuoleGene = 0", "lysosomeGene = 0", "startTransporters = 0", "nucleusRate = -1", "importNucleotide = 0" })
                foreach (Difficulty d in new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard })
                    Assert.Throws<FormatException>(() => Tuning.Parse(Fixtures.TuningText + "\n" + bad + "\n", d), bad + " on " + d);
            foreach (string key in new[] { "lysosomeGene", "vacuoleGene", "nucleusRate", "divideNucleotides" })
            {
                string without = Regex.Replace(Fixtures.TuningText, "(?m)^" + key + "\\s*=.*$", "");
                Assert.True(without != Fixtures.TuningText, key + " is in tuning.txt");
                Assert.Throws<FormatException>(() => Tuning.Parse(without, Difficulty.Normal), "missing " + key);
            }
            // importNucleotide 2: on hard the starter transporter brings in 2 x 35 / 100 = 0 at the lowest food
            Assert.Equal(35, Tuning.Parse(Fixtures.TuningText, Difficulty.Hard).FoodMin, "hard.foodMin");
            Assert.Throws<FormatException>(() => Tuning.Parse(Fixtures.TuningText + "\nimportNucleotide = 2\n", Difficulty.Hard), "importNucleotide = 2 on hard");
            Assert.Equal(2, Tuning.Parse(Fixtures.TuningText + "\nimportNucleotide = 2\n", Difficulty.Normal).ImportNucleotide, "importNucleotide = 2 on normal (2 x 50 / 100 = 1) is allowed");
            Assert.Equal(3, Tuning.Parse(Fixtures.TuningText + "\nimportNucleotide = 3\n", Difficulty.Hard).ImportNucleotide, "importNucleotide = 3, the new minimum, parses on hard");
            Tuning big = Tuning.Parse(Fixtures.TuningText + "\nvacuoleGene = 5000\ndivideNucleotides = 5000\n", Difficulty.Normal);
            Assert.True(big.GeneCost[(int)Kind.Vacuole] > big.StorageBase && big.DivideNucleotides > big.StorageBase, "gene costs and divideNucleotides may be above storage");

            foreach (Difficulty d in new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard })
            {
                Tuning t = Tuning.Parse(Fixtures.TuningText, d);
                Assert.Equal(Shipped("nucleusRate"), t.NucleusRate, "nucleusRate on " + d);
                Assert.Equal(Shipped("divideNucleotides"), t.DivideNucleotides, "divideNucleotides on " + d);
                Assert.Equal(Shipped("vacuoleGene"), t.GeneCost[(int)Kind.Vacuole], "vacuoleGene on " + d);
                Assert.Equal(Shipped("lysosomeGene"), t.GeneCost[(int)Kind.Lysosome], "lysosomeGene on " + d);
                Assert.Equal(0, t.GeneCost[(int)Kind.Ribosome], "a kind without a gene has no gene cost");
                Assert.True(t.StartTransporters * t.ImportNucleotide * t.FoodMin / 100 >= 1, "the starter transporter always brings nucleotides in on " + d);
            }
            var ranges = new[]
            {
                new KeyValuePair<string, int[]>("nucleusRate", new[] { 4, 40 }), new KeyValuePair<string, int[]>("divideNucleotides", new[] { 5, 100 }),
                new KeyValuePair<string, int[]>("vacuoleGene", new[] { 5, 80 }), new KeyValuePair<string, int[]>("lysosomeGene", new[] { 5, 80 }),
                new KeyValuePair<string, int[]>("importNucleotide", new[] { 3, 40 }), new KeyValuePair<string, int[]>("startNucleotides", new[] { 0, 100000 })
            };
            foreach (KeyValuePair<string, int[]> r in ranges)
            {
                int v = Shipped(r.Key);
                Assert.True(v >= r.Value[0] && v <= r.Value[1], r.Key + " = " + v + " is inside " + r.Value[0] + ".." + r.Value[1]);
            }
        }

        static void Differ(Game a, Game b, string what)
        {
            Assert.True(a.Checksum() != b.Checksum(), what + ": different checksums with the clock");
            Assert.True(a.StateHash(false).Hex != b.StateHash(false).Hex, what + ": different checksums without the clock");
        }

        /// <summary>The molecules, proteins, room, health and organelles of two games are the same: they differ in nothing but the nucleus.</summary>
        static void SameCell(Game a, Game b, string what)
        {
            Assert.True(a.Frame == b.Frame && a.Cells[0].Glucose == b.Cells[0].Glucose && a.Cells[0].Oxygen == b.Cells[0].Oxygen && a.Cells[0].Atp == b.Cells[0].Atp && a.Cells[0].Amino == b.Cells[0].Amino && a.Cells[0].Lipids == b.Cells[0].Lipids
                        && a.Cells[0].Nucleotides == b.Cells[0].Nucleotides && a.Cells[0].Proteins == b.Cells[0].Proteins && a.Divisions == b.Divisions && a.Cells[0].Health == b.Cells[0].Health
                        && a.Cells[0].Organelles.Count == b.Cells[0].Organelles.Count && a.Cells[0].Viruses.Count == b.Cells[0].Viruses.Count && a.Cells[0].Space == b.Cells[0].Space, what + ": the same cell otherwise");
        }

        /// <summary>AC-10: the DNA copy, the unlocked genes, the gene being read and its progress are in the checksum.</summary>
        [Test]
        public static void NucleusStateIsInTheChecksum()
        {
            const string still = Quiet + NoProteins;

            // only the DNA copied: two copies of different sizes, both full, the store full again
            Game dnaA = New(still + "importNucleotide = 40\ndivideNucleotides = 20"), dnaB = New(still + "importNucleotide = 40\ndivideNucleotides = 21");
            for (int i = 0; i < 6000; i++) { dnaA.Step(InputFrame.None); dnaB.Step(InputFrame.None); }
            SameCell(dnaA, dnaB, "DNA copied");
            Assert.True(dnaA.Cells[0].DnaCopied != dnaB.Cells[0].DnaCopied && dnaA.Cells[0].NucleusIdle && dnaB.Cells[0].NucleusIdle, "they differ in the DNA copied");
            Differ(dnaA, dnaB, "only the DNA copied differs");

            // only one unlocked gene: one game read the vacuole gene, both have a full copy and a full store
            Game gene = New(still + "importNucleotide = 40"), none = New(still + "importNucleotide = 40");
            for (int i = 0; i < 6000; i++) { gene.Step(i == 0 ? PickVacuole : InputFrame.None); none.Step(InputFrame.None); }
            SameCell(gene, none, "unlocked gene");
            Assert.True(gene.Cells[0].DnaCopied == none.Cells[0].DnaCopied && gene.Cells[0].Reading == none.Cells[0].Reading && gene.Cells[0].GeneRead == none.Cells[0].GeneRead, "the same nucleus work");
            Assert.True(gene.Cells[0].Unlocked(Kind.Vacuole) && !none.Cells[0].Unlocked(Kind.Vacuole), "they differ in the vacuole gene");
            Differ(gene, none, "only one unlocked gene differs");
            Game other = New(still + "importNucleotide = 40\nlysosomeGene = 15");
            for (int i = 0; i < 6000; i++) other.Step(i == 0 ? PickLysosome : InputFrame.None);
            SameCell(gene, other, "which gene");
            Differ(gene, other, "which gene is unlocked differs");

            // only the kind being read: two genes of the same cost
            Game readV = New(still + "lysosomeGene = 15"), readL = New(still + "lysosomeGene = 15");
            for (int i = 0; i < 50; i++) { readV.Step(i == 0 ? PickVacuole : InputFrame.None); readL.Step(i == 0 ? PickLysosome : InputFrame.None); }
            SameCell(readV, readL, "kind being read");
            Assert.True(readV.Cells[0].GeneRead == readL.Cells[0].GeneRead && readV.Cells[0].GeneRead > 0 && readV.Cells[0].DnaCopied == readL.Cells[0].DnaCopied, "the same read progress");
            Assert.True(readV.Cells[0].Reading == Kind.Vacuole && readL.Cells[0].Reading == Kind.Lysosome, "they differ in the kind being read");
            Differ(readV, readL, "only the kind being read differs");

            // only how much is read: a head start that the nucleus has taken in by the second step
            Game less = New(still + "nucleusRate = 40"), more = New(still + "nucleusRate = 40\nstartNucleotides = 30");
            for (int i = 0; i < 3; i++) { less.Step(i == 0 ? PickVacuole : InputFrame.None); more.Step(i == 0 ? PickVacuole : InputFrame.None); }
            SameCell(less, more, "read progress");
            Assert.Equal(less.Cells[0].GeneRead + 30, more.Cells[0].GeneRead, "they differ in how much is read");
            Assert.True(less.Cells[0].Reading == more.Cells[0].Reading && less.Cells[0].DnaCopied == more.Cells[0].DnaCopied, "and in nothing else of the nucleus");
            Differ(less, more, "only the read progress differs");

            // WaitingForDna follows from proteins and the copy, and is in the checksum with them
            Game wait = New(Quiet + "divideProteins = 40\nstartLipids = 90000");
            wait.Step(InputFrame.None);
            wait.Step(InputFrame.None);
            Assert.True(wait.Cells[0].WaitingForDna, "waiting for the DNA copy");

            string[] sums = new string[2];
            for (int run = 0; run < 2; run++)
            {
                Game g = Fixtures.Data.NewGame(Difficulty.Normal, 7);
                for (int i = 0; i < 9000; i++) g.Step(i % 211 == 0 ? InputFrame.GrowMembrane : i == 5000 ? PickLysosome : Fixtures.Scripted(i));
                Assert.True(g.Cells[0].Unlocked(Kind.Vacuole), "the scripted run read a gene (Fixtures.Scripted picks the vacuole gene at frame 48)");
                Assert.True(g.Cells[0].Reading == Kind.Lysosome || g.Cells[0].Unlocked(Kind.Lysosome), "and picked the second one");
                sums[run] = g.Checksum();
            }
            Assert.Equal(sums[0], sums[1], "the same scripted run twice");
        }

        static RunResult Play(Difficulty d, ulong seed, Func<int, byte> input)
        {
            var r = new Replay { Difficulty = d, Seed = seed };
            for (int i = 0; i < Runs.BotMaxFrames; i++) r.Inputs.Add(input(i));
            return Runs.Replay(r, Fixtures.Data);
        }

        /// <summary>AC-11: a player who does nothing for 30 minutes never softlocks; on easy and normal the cell copies its DNA, divides and completes.</summary>
        [Test]
        public static void NoInputStillCopiesAndCompletes()
        {
            foreach (Difficulty d in new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard })
                for (ulong seed = 1; seed <= 5; seed++)
                {
                    RunResult r = Play(d, seed, i => 0);
                    Assert.True(r.Outcome != Outcome.Softlock && r.Outcome != Outcome.Crash, d + " seed " + seed + ": no softlock, got " + r.Outcome);
                    if (d == Difficulty.Hard) continue;
                    Assert.Equal(Outcome.Complete, r.Outcome, d + " seed " + seed + ": outcome");
                    Assert.True(Events(r, "dna-copied") >= Fixtures.Data.NewGame(d, seed).Tuning.GoalCells - 1, d + " seed " + seed + ": a DNA copy for every division");
                    Assert.Equal(0, Events(r, "gene-start"), d + " seed " + seed + ": no gene was read");
                }
        }

        /// <summary>AC-12: both genes picked at the start are read one after the other, and the run still completes.</summary>
        [Test]
        public static void BothGenesThenComplete()
        {
            for (ulong seed = 1; seed <= 3; seed++)
            {
                RunResult r = Play(Difficulty.Normal, seed, i => i == 0 ? (byte)8 : i == 1 || i % 600 == 0 ? (byte)9 : (byte)0);
                var genes = new List<string>();
                var starts = new List<string>();
                foreach (GameEvent e in r.Events)
                {
                    if (e.Type == "gene") genes.Add(e.Text);
                    if (e.Type == "gene-start") starts.Add(e.Text);
                }
                Assert.Equal("vacuole unlocked, lysosome unlocked", string.Join(", ", genes), "seed " + seed + ": two gene events, the vacuole first");
                Assert.Equal("vacuole, lysosome", string.Join(", ", starts), "seed " + seed + ": each gene started once");
                Assert.Equal(Outcome.Complete, r.Outcome, "seed " + seed + ": outcome");
            }
        }

        /// <summary>AC-16: the greedy bot picks the lysosome gene by the rule of the spec, never the vacuole gene.</summary>
        [Test]
        public static void GreedyPicksTheLysosomeGene()
        {
            var greedy = new GreedyPolicy();
            Assert.Equal(typeof(Observation), typeof(GreedyPolicy).GetMethod("Decide").GetParameters()[0].ParameterType, "the bot is given the Observation only");
            foreach (System.Reflection.FieldInfo f in typeof(GreedyPolicy).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
                Assert.True(f.FieldType != typeof(Game), "the bot keeps no Game");

            // locked, no gene read, viruses in
            Game sick = New("virusChance = 100\nvirusCheckFrames = 60");
            for (int i = 0; i < 60; i++) sick.Step(InputFrame.None);
            var view = new Observation(sick);
            Assert.True(view.Viruses > 0 && !view.Unlocked(Kind.Lysosome) && view.Reading == Kind.None && !view.NucleusIdle, "viruses in, lysosome locked, the copy not full");
            Assert.Equal((byte)9, greedy.Decide(view).Pack(), "viruses in and the lysosome locked: the lysosome gene");
            Assert.True(GreedyPolicy.Want(view) != Kind.Lysosome, "it asks for no lysosome while the lysosome is locked");

            // locked, no viruses, the nucleus idle
            Game idle = New(Quiet + DnaReady + NoProteins);
            for (int i = 0; i < 30; i++) idle.Step(InputFrame.None);
            view = new Observation(idle);
            Assert.True(view.NucleusIdle && view.Viruses == 0, "the nucleus is idle, no viruses");
            Assert.Equal((byte)9, greedy.Decide(view).Pack(), "the nucleus idle and the lysosome locked: the lysosome gene");

            // locked, no viruses, the copy still running: it plays as before
            Game busy = New(Quiet);
            for (int i = 0; i < 30; i++) busy.Step(InputFrame.None);
            view = new Observation(busy);
            Assert.True(!view.NucleusIdle && view.Reading == Kind.None, "the copy is running");
            InputFrame plays = greedy.Decide(view);
            Assert.Equal(Kind.None, plays.Gene, "no viruses and the copy running: no gene pick");
            Assert.Equal(GreedyPolicy.Want(view), plays.Place, "it places what it wants instead (job 067: at a spot)");

            // a gene is being read: no pick, with viruses or with the copy full
            foreach (byte code in new byte[] { 8, 9 })
            {
                Game reading = New("virusChance = 100\nvirusCheckFrames = 60\n" + DnaReady.Replace("startNucleotides = 1000", "startNucleotides = 1000\nvacuoleGene = 80\nlysosomeGene = 80"));
                for (int i = 0; i < 60; i++) reading.Step(i == 1 ? InputFrame.Unpack(code) : InputFrame.None);
                view = new Observation(reading);
                Assert.True(view.Reading != Kind.None && view.Viruses > 0 && view.DnaFull && !view.Unlocked(Kind.Lysosome), "a gene is read, viruses are in, the copy is full");
                Assert.Equal(Kind.None, greedy.Decide(view).Gene, "no gene pick while gene " + code + " is read");
                Assert.True(GreedyPolicy.Want(view) != Kind.Lysosome, "and no lysosome while it is locked");
            }

            // unlocked: no pick; with viruses in and no lysosome it wants one
            Game open = New(Fixtures.QuickGenes + "virusChance = 100\nvirusCheckFrames = 60\n" + DnaReady.Replace("startNucleotides = 1000\n", ""));
            for (int i = 0; i < 60; i++) open.Step(i == 0 ? PickLysosome : InputFrame.None);
            view = new Observation(open);
            Assert.True(view.Unlocked(Kind.Lysosome) && view.Viruses > 0 && view.NucleusIdle, "unlocked, viruses in, the nucleus idle");
            Assert.True(greedy.Decide(view).Gene != Kind.Lysosome, "no lysosome gene pick once the lysosome is unlocked (job 070: the idle nucleus now reads the peroxisome gene)");
            Assert.Equal(Kind.Lysosome, GreedyPolicy.Want(view), "now it wants a lysosome");

            // off its half-second beat it sends nothing; and over whole runs it never sends code 8 and code 9 at most once
            sick.Step(InputFrame.None);
            Assert.Equal((byte)0, greedy.Decide(new Observation(sick)).Pack(), "nothing between decisions");
            foreach (string policy in new[] { "greedy-easy", "greedy-normal", "greedy-hard" })
                for (ulong seed = 1; seed <= 3; seed++)
                {
                    RunResult r = Runs.Bot(policy, seed, Fixtures.Data, Runs.BotMaxFrames, null, null);
                    Assert.True(!r.Replay.Inputs.Contains(8), policy + " seed " + seed + ": never the vacuole gene");
                    Assert.True(r.Events.Count(e => e.Type == "gene-start" && e.Text == "lysosome") <= 1, policy + " seed " + seed + ": the lysosome gene at most once");
                    foreach (int cell in r.Events.Select(e => e.Cell).Distinct())
                        Assert.True(r.Events.Count(e => e.Type == "gene-start" && e.Text == "peroxisome" && e.Cell == cell) <= 1, policy + " seed " + seed + ": the peroxisome gene at most once per cell (job 070)");
                    bool locked = true;
                    foreach (GameEvent e in r.Events)
                    {
                        if (e.Type == "gene") locked = false;
                        Assert.True(!(locked && e.Type == "build" && e.Text == "lysosome"), policy + " seed " + seed + ": no lysosome before its gene");
                    }
                }
        }

        /// <summary>AC-16 for the other bot: random uses all input codes (job 067: thirteen, with place, track and remove-track; job 070: fifteen).</summary>
        [Test]
        public static void RandomUsesTenCodes()
        {
            RunResult r = Runs.Bot("random", 1, Fixtures.Data, 30000, null, null);
            var seen = new bool[InputFrame.LastCode + 1];
            foreach (ulong input in r.Replay.Inputs) seen[(int)(input & 0xFF)] = true;
            for (int b = 0; b < seen.Length; b++) Assert.True(seen[b], "the random bot sends code " + b);
        }

        /// <summary>AC-20: the five texts of the nucleus, and a line for every molecule, kind and Grow.</summary>
        [Test]
        public static void ExplanationsOfTheNucleus()
        {
            Assert.Equal("The letters of DNA, from outside. The nucleus copies DNA and reads genes from them.", Explain.Of(Molecule.Nucleotides), "nucleotides");
            Assert.Equal("Nucleus. Reads genes to unlock organelles and copies its DNA before a division.", Explain.Nucleus, "nucleus");
            Assert.Equal("DNA copy. The cell divides only with a full copy; reading a gene pauses it.", Explain.DnaCopy, "DNA copy");
            Assert.Equal("Vacuole gene. The nucleus reads it from nucleotides; then you can build vacuoles.", Explain.OfGene(Kind.Vacuole), "vacuole gene");
            Assert.Equal("Lysosome gene. The nucleus reads it from nucleotides; then you can build lysosomes.", Explain.OfGene(Kind.Lysosome), "lysosome gene");
            var all = new List<string> { Explain.Nucleus, Explain.DnaCopy, Explain.Grow };
            foreach (Molecule m in Molecules.All) all.Add(Explain.Of(m));
            foreach (Kind k in Kinds.All)
            {
                all.Add(Explain.Of(k));
                if (Kinds.HasGene(k)) all.Add(Explain.OfGene(k));
                else Assert.Equal("", Explain.OfGene(k), "no gene text for " + Kinds.Id(k));
            }
            Assert.Equal(19, all.Count, "6 molecules, 7 kinds, Grow, the nucleus, the DNA copy and 3 genes (job 070)");
            foreach (string s in all)
            {
                Assert.True(!string.IsNullOrWhiteSpace(s), "an explanation is not empty");
                Assert.True(s.IndexOf('\n') < 0 && s.IndexOf('\r') < 0, "one line: " + s);
                Assert.True(s.Length <= 90, "at most 90 characters (" + s.Length + "): " + s);
            }
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++) Assert.True(all[i] != all[j], "every explanation is its own text");
        }

        /// <summary>AC-21: the nucleus tag and panel lie inside the window and clear of the rest of the HUD.</summary>
        [Test]
        public static void NucleusLayout()
        {
            var l = new HudLayout(1280f, 720f);
            NucleusLayout n = l.Nucleus(640f, 360f);
            var rest = new List<KeyValuePair<string, HudRect>>
            {
                new KeyValuePair<string, HudRect>("the status box", l.Status), new KeyValuePair<string, HudRect>("the Grow button", l.Grow),
                new KeyValuePair<string, HudRect>("pause", l.Pause), new KeyValuePair<string, HudRect>("speed", l.Speed)
            };
            for (int i = 0; i < l.Build.Length; i++) rest.Add(new KeyValuePair<string, HudRect>("build button " + (i + 1), l.Build[i]));
            rest.Add(new KeyValuePair<string, HudRect>("the Track button", l.Track));   // job 067
            Assert.True(n.Tag.Inside(1280f, 720f), "the tag lies inside the window");
            Assert.True(n.Panel.Inside(1280f, 720f), "the panel lies inside the window");
            Assert.True(!n.Tag.Overlaps(n.Panel), "the panel is beside the tag");
            Assert.True(n.Tag.X <= 640f && n.Tag.Right >= 640f && n.Tag.Y >= 360f && n.Tag.Y <= 360f + 80f, "the tag is at the nucleus, just under its point");
            foreach (KeyValuePair<string, HudRect> p in rest)
            {
                Assert.True(!n.Tag.Overlaps(p.Value), "the tag does not overlap " + p.Key);
                Assert.True(!n.Panel.Overlaps(p.Value), "the panel does not overlap " + p.Key);
            }
            Assert.Equal(3, n.Gene.Length, "one button per gene (job 070: three)");
            Assert.Equal("Vacuole, Lysosome, Peroxisome", string.Join(", ", HudLayout.GeneKinds), "in Kinds.All order");
            var inside = new List<HudRect> { n.Title, n.CopyLine, n.Bar, n.Note };
            inside.AddRange(n.Gene);
            for (int i = 0; i < inside.Count; i++)
            {
                HudRect r = inside[i];
                Assert.True(r.W > 0f && r.H > 0f, "panel part " + i + " has a size");
                Assert.True(r.X >= n.Panel.X && r.Right <= n.Panel.Right && r.Y >= n.Panel.Y && r.Bottom <= n.Panel.Bottom, "panel part " + i + " is in the panel");
                for (int j = i + 1; j < inside.Count; j++) Assert.True(!r.Overlaps(inside[j]), "panel parts " + i + " and " + j + " do not overlap");
            }
            foreach (HudRect g in n.Gene) Assert.True(g.W >= 300f, "a gene button is " + g.W + " px wide");
            Assert.True(n.Title.H >= l.FontPx && n.CopyLine.H >= l.FontPx && n.Note.H >= l.FontPx && l.FontPx >= 18, "the panel's text lines hold 18 px text");
            Assert.Equal(0f, n.BarFill(0).W, "an empty bar");
            Assert.Equal(n.Bar.W, n.BarFill(100).W, "a full bar");
            Assert.True(n.BarFill(45).X == n.Bar.X && n.BarFill(45).W > n.BarFill(30).W && n.BarFill(45).W < n.Bar.W, "the bar fills from left to right");

            foreach (float[] size in new[] { new[] { 1280f, 720f }, new[] { 1920f, 1080f }, new[] { 1024f, 768f }, new[] { 2560f, 1440f } })
            {
                var w = new HudLayout(size[0], size[1]);
                foreach (float[] at in new[] { new[] { -500f, -500f }, new[] { 0f, 0f }, new[] { 1279f, 719f }, new[] { 3000f, 3000f }, new[] { size[0] / 2f, size[1] / 2f }, new[] { 0f, 719f }, new[] { 1279f, 0f } })
                {
                    NucleusLayout m = w.Nucleus(at[0], at[1]);
                    string where = "nucleus at " + at[0] + ", " + at[1] + " in " + size[0] + "x" + size[1];
                    Assert.True(m.Tag.Inside(size[0], size[1]), where + ": the tag lies inside the window");
                    Assert.True(m.Panel.Inside(size[0], size[1]), where + ": the panel lies inside the window");
                    Assert.True(!m.Tag.Overlaps(m.Panel), where + ": the panel does not cover the tag");
                    foreach (HudRect g in m.Gene) Assert.True(g.Inside(size[0], size[1]), where + ": a gene button lies inside the window");
                }
            }

            // the status box with its seven text lines (job 070: the toxin line)
            Assert.Equal(7, HudLayout.TextLines, "seven text lines");
            Assert.True(l.Text.H >= 7 * l.FontPx, "the seven lines fit their rectangle");
            Assert.True(l.Text.Bottom <= l.Status.Bottom && l.Status.Inside(1280f, 720f), "the text lines are in the status box");
            Assert.True(!l.Status.Overlaps(l.Grow), "the status box does not overlap the Grow button");
            foreach (HudRect b in l.Build)
            {
                Assert.True(!l.Status.Overlaps(b), "the status box does not overlap a build button");
                Assert.True(!l.Grow.Overlaps(b), "the Grow button does not overlap a build button");
            }
        }

        /// <summary>AC-22: the words of the nucleus's HUD, from the Observation.</summary>
        [Test]
        public static void NucleusTexts()
        {
            const string still = Quiet + NoProteins + "startNucleotides = 100000\n";
            Game g = New(still);
            var v = new Observation(g);
            Assert.Equal("N  Nucleus · DNA copy 0 %", HudText.Tag(v), "tag of a new game");
            Assert.Equal("DNA copy 0 %  (0 / 20 nucleotides)", HudText.CopyLine(v), "copy line of a new game");
            Assert.Equal("", HudText.CopyNote(v), "no note");
            Assert.Equal("V  Vacuole gene / 15 nucleotides", HudText.GeneButton(v, Kind.Vacuole), "vacuole gene button");
            Assert.Equal("L  Lysosome gene / 20 nucleotides", HudText.GeneButton(v, Kind.Lysosome), "lysosome gene button");
            Assert.True(v.CanPickGene(Kind.Vacuole) && v.CanPickGene(Kind.Lysosome), "both can be picked");
            Assert.Equal("4  vacuole\nlocked: gene V in the nucleus", HudText.BuildButton(v, Kind.Vacuole, "4"), "locked vacuole build button");
            Assert.Equal("5  lysosome\nlocked: gene L in the nucleus", HudText.BuildButton(v, Kind.Lysosome, "5"), "locked lysosome build button");
            Assert.Equal("6  ER\n50 ATP, 20 amino", HudText.BuildButton(v, Kind.Er, "6"), "a build button without a gene");
            Assert.Equal("DNA copy 0 %", HudText.Dna(v), "status line of a new game");
            Assert.Equal("Proteins 0 %  ·  Lipids 20 / 60 to divide", HudText.Growth(v), "growth line of a new game");

            for (int i = 0; i < 750; i++) g.Step(InputFrame.None);   // 750 x 12 = 9 of 20 nucleotides
            Assert.Equal("N  Nucleus · DNA copy 45 %", HudText.Tag(v), "tag at 45 %");
            Assert.Equal("DNA copy 45 %  (9 / 20 nucleotides)", HudText.CopyLine(v), "copy line at 45 %");
            Assert.Equal("DNA copy 45 %", HudText.Dna(v), "status line at 45 %");
            Assert.Equal(45, v.DnaPercent, "DNA percent");
            Assert.Equal(9, v.DnaCopied, "DNA copied, whole nucleotides");
            Assert.Equal(20, v.DivideNucleotides, "divideNucleotides");
            Assert.Equal(12, v.NucleusTake, "what the nucleus takes per step");

            g.Step(PickLysosome);
            Assert.Equal("N  Nucleus · lysosome gene 0 %", HudText.Tag(v), "the tag on the frame after the pick");
            Assert.Equal("Lysosome gene: reading 0 %", HudText.GeneButton(v, Kind.Lysosome), "the gene button on the frame after the pick");
            for (int i = 1; i < 500; i++) g.Step(InputFrame.None);   // 500 x 12 = 6 of 20 nucleotides
            Assert.Equal(Kind.Lysosome, v.Reading, "reading the lysosome gene");
            Assert.Equal(30, v.ReadPercent, "read percent");
            Assert.Equal("N  Nucleus · lysosome gene 30 %", HudText.Tag(v), "tag while a gene is read");
            Assert.Equal("Lysosome gene: reading 30 %", HudText.GeneButton(v, Kind.Lysosome), "the gene being read");
            Assert.Equal("Vacuole gene: the nucleus is busy", HudText.GeneButton(v, Kind.Vacuole), "the other gene");
            Assert.True(!v.CanPickGene(Kind.Vacuole) && !v.CanPickGene(Kind.Lysosome), "no gene can be picked");
            Assert.Equal("DNA copy 45 %  (9 / 20 nucleotides)", HudText.CopyLine(v), "the copy stands still");
            Assert.Equal("DNA copy waits: reading a gene", HudText.CopyNote(v), "and says why");
            Assert.Equal("DNA copy 45 %, waits for the lysosome gene", HudText.Dna(v), "status line while a gene is read");
            Assert.Equal("5  lysosome\nlocked: gene L in the nucleus", HudText.BuildButton(v, Kind.Lysosome, "5"), "still locked");

            while (g.Cells[0].Reading != Kind.None) g.Step(InputFrame.None);
            Assert.Equal("Lysosome gene: unlocked", HudText.GeneButton(v, Kind.Lysosome), "an unlocked gene");
            Assert.Equal("V  Vacuole gene / 15 nucleotides", HudText.GeneButton(v, Kind.Vacuole), "the other gene can be picked again");
            Assert.Equal("5  lysosome\n50 ATP, 20 amino", HudText.BuildButton(v, Kind.Lysosome, "5"), "the normal cost line returns");
            Assert.Equal("N  Nucleus · DNA copy 45 %", HudText.Tag(v), "the tag goes back to the DNA copy");
            Assert.Equal("", HudText.CopyNote(v), "no note any more");
            Assert.True(v.Unlocked(Kind.Lysosome) && v.HasGene(Kind.Lysosome) && !v.HasGene(Kind.Er) && v.GeneCost(Kind.Lysosome) == 20 && v.GeneCost(Kind.Er) == 0, "the observation's gene facts");

            g.Step(PickVacuole);
            for (int i = 1; i < 375; i++) g.Step(InputFrame.None);   // 375 x 12 = 4.5 of 15 nucleotides
            Assert.Equal("Vacuole gene: reading 30 %", HudText.GeneButton(v, Kind.Vacuole), "the vacuole gene at 30 %");
            Assert.Equal("N  Nucleus · vacuole gene 30 %", HudText.Tag(v), "tag for the vacuole gene");
            while (g.Cells[0].Reading != Kind.None) g.Step(InputFrame.None);
            Assert.Equal("Vacuole gene: unlocked", HudText.GeneButton(v, Kind.Vacuole), "the vacuole gene unlocked");
            Assert.Equal("4  vacuole\n30 ATP, 10 amino", HudText.BuildButton(v, Kind.Vacuole, "4"), "the vacuole's normal cost line");

            while (!g.Cells[0].DnaFull) g.Step(InputFrame.None);
            Assert.Equal("N  Nucleus · DNA copied", HudText.Tag(v), "tag with a full copy");
            Assert.Equal("DNA copied, ready to divide", HudText.CopyLine(v), "copy line with a full copy");
            Assert.Equal("DNA copied", HudText.Dna(v), "status line with a full copy");
            Assert.True(v.NucleusIdle && v.NucleusTake == 0 && v.DnaPercent == 100, "the nucleus is idle");

            // the growth line while the division waits
            Game dna = New(Quiet + "divideProteins = 40\nstartLipids = 90000");
            dna.Step(InputFrame.None);
            dna.Step(InputFrame.None);
            var w = new Observation(dna);
            Assert.True(w.WaitingForDna && !w.WaitingForLipids, "waits for the DNA copy");
            Assert.Equal("Proteins ready, needs the DNA copy: 0 %", HudText.Growth(w), "growth line, DNA wait");
            Game both = New(Quiet + "divideProteins = 40\nstartLipids = 34000\nerMakeLipid = 5\nstartNucleotides = 9000\nnucleusRate = 40");
            for (int i = 0; i < 225; i++) both.Step(InputFrame.None);
            w = new Observation(both);
            Assert.True(w.WaitingForDna && w.WaitingForLipids, "waits for both");
            Assert.Equal("Proteins ready, needs the DNA copy: 45 % and lipids: " + w.Lipids + " / 60", HudText.Growth(w), "growth line, both waits");
            Assert.Equal(45, w.DnaPercent, "45 % copied");
            Game lip = New(Quiet + DnaReady + "divideProteins = 40\nstartLipids = 0");
            lip.Step(InputFrame.None);
            lip.Step(InputFrame.None);
            Assert.Equal("Proteins ready, needs lipids: 0 / 60", HudText.Growth(new Observation(lip)), "growth line, lipid wait");
        }

        /// <summary>Every replay with an expect file gives its outcome and events (AC-13, AC-14, AC-15), the same twice.</summary>
        [Test]
        public static void ReplaysMatchTheirExpectFiles()
        {
            string dir = Path.Combine(TestRunner.Root, "playtest", "replays");
            var names = new List<string>();
            foreach (string f in Directory.GetFiles(dir, "*.replay")) names.Add(Path.GetFileNameWithoutExtension(f));
            names.Sort(string.CompareOrdinal);
            foreach (string need in new[] { "001-smoke", "025-ac12", "025-ac13", "026-ac13", "026-ac14" }) Assert.True(names.Contains(need), "replay " + need + " is there");
            foreach (string name in names)
            {
                Replay replay = Replay.Parse(File.ReadAllText(Path.Combine(dir, name + ".replay")));
                RunResult r = Runs.Replay(replay, Fixtures.Data);
                Assert.Equal(r.Checksum, Runs.Replay(replay, Fixtures.Data).Checksum, name + ": the same checksum twice");
                using (JsonDocument expect = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, name + ".expect.json"))))
                {
                    Assert.Equal(expect.RootElement.GetProperty("outcome").GetString(), Outcomes.Id(r.Outcome), name + ": outcome");
                    foreach (JsonElement e in expect.RootElement.GetProperty("events").EnumerateArray())
                        Assert.True(Fixtures.HasEvent(r, e.GetString()), name + ": event " + e.GetString());
                }
            }
            // 025-ac13 keeps its input rule: a ribosome (code 3) every 600 frames and nothing else
            Replay ac13 = Replay.Parse(File.ReadAllText(Path.Combine(dir, "025-ac13.replay")));
            for (int i = 0; i < ac13.Frames; i++) Assert.Equal(i % 600 == 0 ? (byte)3 : (byte)0, ac13.Inputs[i], "025-ac13 input at frame " + i);
        }
    }
}
