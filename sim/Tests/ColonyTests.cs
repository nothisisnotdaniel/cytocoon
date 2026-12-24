using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Cytocoon.Core;

namespace Cytocoon.Sim.Tests
{
    /// <summary>The rules of a colony of cells (job 068): divisions, sharing, actions per cell, the goal and the checksum.</summary>
    public static class ColonyTests
    {
        /// <summary>No viruses, and a constant outside of 100 %.</summary>
        const string Quiet = "virusChance = 0\nfoodMin = 100\nfoodMax = 100\noxygenMin = 100\noxygenMax = 100\n";
        const string NoSharing = "shareRate = 0\n";
        /// <summary>A division every few steps: one run of a ribosome, one lipid and one nucleotide.</summary>
        const string QuickDivisions = "divideProteins = 20\ndivideLipids = 1\ndivideNucleotides = 1\nnucleusRate = 1000\nstartNucleotides = 5000\n";
        const int A = 0, B = 1, C = 2, D = 3;

        static Game New(string lines, Difficulty d = Difficulty.Normal, ulong seed = 1) { return Fixtures.With(lines).NewGame(d, seed); }

        /// <summary>A colony with cells at these places beside cell 1, each a step old, as if born in this order.</summary>
        static Game Colony(string lines, int[] places, Difficulty d = Difficulty.Normal, ulong seed = 1)
        {
            Game g = New(lines, d, seed);
            foreach (int p in places)
            {
                Cell mother = p == D ? g.At(B) : g.Cells[0];
                mother.Divisions++;
                g.Cells.Add(new Cell(g, g.Cells.Count + 1, p, mother));
            }
            g.Step(InputFrame.None);
            return g;
        }

        static List<GameEvent> Events(Game g, string type) { return g.Events.Where(e => e.Type == type).ToList(); }

        /// <summary>The checksum of everything in one cell.</summary>
        static ulong State(Cell c)
        {
            Hash h = Hash.Start();
            c.AddTo(ref h, true);
            return h.Value;
        }

        /// <summary>Everything a cell needs to divide on the next step.</summary>
        static void Ready(Cell c)
        {
            c.Proteins = c.Colony.Tuning.DivideProteins;
            c.Lipids = c.Storage;
            c.DnaCopied = c.DnaNeeded;
        }

        // ---- Division (AC-2, AC-3) ----

        /// <summary>AC-2: 1 → B, 1 → C, 2 → D, with either mother first in the second round; 3 and 4 never.</summary>
        [Test]
        public static void DivisionOrderAndPlaces()
        {
            foreach (bool cellTwoFirst in new[] { false, true })
            {
                string where = cellTwoFirst ? "cell 2 first" : "cell 1 first";
                Game g = New(Quiet);
                Assert.Equal(A, g.Cells[0].Place, "cell 1 is in A");
                Ready(g.Cells[0]);
                g.Step(InputFrame.None);
                Assert.Equal(2, g.Cells.Count, "two cells after the first round");
                Assert.Equal(B, g.Cells[1].Place, "cell 2 is in B");
                Assert.Equal(1, g.Cells[0].DivisionsLeft, "cell 1 has one division left");
                Assert.Equal(1, g.Cells[1].DivisionsLeft, "cell 2 has one division");
                Ready(g.Cells[cellTwoFirst ? 1 : 0]);
                g.Step(InputFrame.None);
                Assert.Equal(cellTwoFirst ? D : C, g.Cells[2].Place, where + ": cell 3's place follows from its mother");
                Assert.Equal(3, g.Cells[2].Number, where + ": and its number from its birth");
                Assert.True(g.Cells[2].Finished && g.Cells[cellTwoFirst ? 1 : 0].Finished, where + ": cell 3 and its mother have no division left");
                Ready(g.Cells[2]);
                Ready(g.Cells[cellTwoFirst ? 1 : 0]);
                g.Step(InputFrame.None);
                Assert.Equal(3, g.Cells.Count, where + ": a finished cell never divides");
                Ready(g.Cells[cellTwoFirst ? 0 : 1]);
                g.Step(InputFrame.None);
                Assert.Equal(cellTwoFirst ? C : D, g.Cells[3].Place, where + ": cell 4's place");
                Assert.Equal("cell 2 born|cell 3 born|cell 4 born", string.Join("|", Events(g, "divide").Select(e => e.Text)), where + ": the births");
                Assert.Equal(cellTwoFirst ? "1 2 1" : "1 1 2", string.Join(" ", Events(g, "divide").Select(e => e.Cell)), where + ": the mothers");
                for (int i = 0; i < 100; i++)
                {
                    foreach (Cell c in g.Cells) Ready(c);
                    g.Step(InputFrame.None);
                    Assert.Equal(4, g.Cells.Count, where + ": never more than goalCells cells");
                }
            }
        }

        [Test]
        public static void TwoReadyCellsDivideTheLowerNumberFirst()
        {
            Game g = Colony(Quiet, new[] { B });
            Ready(g.Cells[1]);
            Ready(g.Cells[0]);
            g.Step(InputFrame.None);
            Assert.Equal(4, g.Cells.Count, "both divide on the same step");
            Assert.Equal(C, g.Cells[2].Place, "cell 1's daughter is cell 3");
            Assert.Equal(D, g.Cells[3].Place, "cell 2's daughter is cell 4");

            Game three = Colony(Quiet + "goalCells = 3\n", new[] { B });
            Ready(three.Cells[0]);
            Ready(three.Cells[1]);
            three.Step(InputFrame.None);
            Assert.Equal(3, three.Cells.Count, "room for one more cell only");
            Assert.Equal(C, three.Cells[2].Place, "the lower number got it");
            Assert.Equal(three.Tuning.DivideProteins, three.Cells[1].Proteins, "the other cell paid nothing");
        }

        /// <summary>AC-3: rule 7's daughter and the mother beside her, on the step after the division.</summary>
        [Test]
        public static void DaughterAndMotherAfterADivision()
        {
            Game g = New(Quiet + "buildFrames = 0\nvacuoleGene = 1\nnucleusRate = 1000\nstartNucleotides = 2000\nstartAtp = 100000\nstartAmino = 100000\n");
            Cell m = g.Cells[0];
            g.Step(InputFrame.PickGene(Kind.Vacuole));
            Assert.True(m.Unlocked(Kind.Vacuole), "one gene is read");
            g.Step(InputFrame.PickGene(Kind.Lysosome));
            g.Step(new InputFrame(Kind.Mitochondrion));
            g.Step(InputFrame.LayTrack(m.Organelles[0].Id, m.Organelles[1].Id));
            m.Health = 700;
            m.Viruses.Add(new Virus(999));
            m.Grown = 3;
            Ready(m);
            // The same colony, one step ahead without a division: what the mother would have been.
            int organelles = m.Organelles.Count, tracks = m.Tracks.Count, shipments = m.Shipments.Count, atp = m.Atp;
            g.Step(InputFrame.None);
            Assert.Equal(2, g.Cells.Count, "a daughter was born");
            Assert.Equal(organelles, m.Organelles.Count, "the mother keeps her organelles");
            Assert.Equal(tracks, m.Tracks.Count, "her tracks");
            Assert.Equal(1, m.Viruses.Count, "her virus");
            Assert.Equal(3, m.Grown, "her room");
            Assert.True(m.Unlocked(Kind.Vacuole), "her read gene");
            Assert.Equal(Kind.Lysosome, m.Reading, "and the gene she reads");
            Assert.True(m.Health >= 700, "her health");
            Assert.True(m.Atp > atp / 2 && m.Shipments.Count >= shipments - 2, "her stores and shipments");
            Assert.Equal((m.Storage / Game.Milli - g.Tuning.DivideLipids) * Game.Milli, m.Lipids / Game.Milli * Game.Milli, "the division cost her divideLipids");
            Assert.Equal(0, m.Proteins, "her proteins");
            Assert.Equal(0, m.DnaCopied, "and her DNA copy");

            Cell d = g.Cells[1];
            Tuning t = g.Tuning;
            Assert.Equal("Transporter Mitochondrion Ribosome Er", string.Join(" ", d.Organelles.Select(o => o.Kind)), "the four starters");
            Cell fresh = New(Quiet).Cells[0];
            for (int i = 0; i < 4; i++)
            {
                Organelle o = d.Organelles[i];
                Assert.True(o.Starter && o.Built && o.X == fresh.Organelles[i].X && o.Y == fresh.Organelles[i].Y, "starter " + o.Kind + " stands built at its automatic spot");
                Assert.True(m.Organelles.All(x => x.Id != o.Id), "with an id of its own");
            }
            Assert.Equal(string.Join(" ", new[] { t.StartGlucose, t.StartOxygen, t.StartAmino, t.StartAtp, t.StartLipids, t.StartNucleotides }),
                string.Join(" ", Molecules.All.Select(d.Store)), "the start stores");
            Assert.Equal(t.SpaceBase, d.Space, "the base room");
            Assert.Equal(Game.FullHealth, d.Health, "full health");
            Assert.Equal(0, d.Tracks.Count + d.Viruses.Count + d.Shipments.Count + d.Proteins + d.DnaCopied, "no track, virus, shipment, protein or DNA copy");
            Assert.True(d.Unlocked(Kind.Vacuole), "the gene her mother has read");
            Assert.True(!d.Unlocked(Kind.Lysosome) && d.Reading == Kind.None && d.GeneRead == 0, "but not the one being read");

            g.Step(new InputFrame(Kind.Vacuole).In(1));
            Assert.Equal(5, d.Organelles.Count, "she takes actions from the next step");
        }

        // ---- Running (AC-4, AC-9) ----

        [Test]
        public static void EveryCellRunsWithoutInput()
        {
            Game g = Colony(Quiet + "shareRate = 0\n", new[] { B });
            var before = g.Cells.Select(c => c.Proteins).ToArray();
            var glucose = new int[2];
            var atp = new int[2];
            for (int i = 0; i < 3600 && g.Cells.Count == 2; i++)
            {
                var g0 = g.Cells.Select(c => c.Glucose).ToArray();
                var a0 = g.Cells.Select(c => c.Atp).ToArray();
                g.Step(InputFrame.None);
                for (int c = 0; c < 2; c++)
                {
                    if (g.Cells[c].Glucose > g0[c]) glucose[c]++;
                    if (g.Cells[c].Atp > a0[c]) atp[c]++;
                }
            }
            for (int c = 0; c < 2; c++)
            {
                Assert.True(glucose[c] > 0, "cell " + (c + 1) + " imports");
                Assert.True(atp[c] > 0, "cell " + (c + 1) + " makes ATP");
                Assert.True(g.Cells[c].Proteins > before[c], "cell " + (c + 1) + " gains proteins");
            }
        }

        /// <summary>AC-9: a finished cell's ribosomes rest: nothing is sent to them, nothing taken from their stock.</summary>
        [Test]
        public static void FinishedCellMakesNoProteinsAndNoCopy()
        {
            Game g = Colony(Quiet + NoSharing, new[] { B, C });
            Cell c = g.Cells[0];
            Assert.True(c.Finished && !g.Cells[1].Finished && g.Cells[2].Finished, "cells 1 and 3 are finished, cell 2 is not");
            Fixtures.Stocked(g, 50000);
            int ribosome = c.Organelles.FindIndex(o => o.Kind == Kind.Ribosome);
            int id = c.Organelles[ribosome].Id, proteins = c.Proteins, dna = c.DnaCopied;
            c.Shipments.Clear();
            int lipids = c.Lipids;
            c.Amino = 0;
            int amino = 0;
            for (int i = 0; i < 3600; i++)
            {
                int before = c.Amino;
                g.Step(InputFrame.None);
                Assert.Equal(proteins, c.Proteins, "no proteins");
                Assert.Equal(dna, c.DnaCopied, "no DNA copy");
                Assert.True(c.Shipments.All(s => s.To != id), "nothing is sent to its ribosome");
                Assert.True(c.Amino >= before, "its amino acids are never used");
                amino = c.Amino;
            }
            Assert.Equal(50000, c.Organelles[ribosome].StockAmino, "the ribosome's amino acids are untouched");
            Assert.Equal(50000, c.Organelles[ribosome].StockAtp, "and its ATP");
            Assert.True(amino > 0 && c.Lipids > lipids, "imports and lipids go on");
            Assert.True(c.NucleusIdle && !c.WaitingForDna && !c.WaitingForLipids, "the nucleus rests and the cell waits for nothing");
            g.Step(InputFrame.PickGene(Kind.Vacuole));
            Assert.Equal(Kind.Vacuole, c.Reading, "but it still reads genes");
            c.Nucleotides = 50000;
            g.Step(InputFrame.None);
            Assert.True(c.GeneRead > 0, "from its nucleotides");
        }

        // ---- The goal (AC-10) and trouble (AC-11) ----

        [Test]
        public static void GoalSettlesThenCompletes()
        {
            foreach (int cells in new[] { 2, 3, 4 })
                foreach (int settle in new[] { 0, 50 })
                {
                    string where = cells + " cells, settleFrames " + settle;
                    Game g = New(Quiet + QuickDivisions + "goalCells = " + cells + "\nsettleFrames = " + settle + "\n");
                    int steps = 0;
                    while (g.Cells.Count < cells && steps++ < 5000)
                    {
                        Assert.True(g.End == Outcome.None && g.Progress < 1, where + ": open before the goal");
                        g.Step(InputFrame.None);
                    }
                    Assert.Equal((cells == 2 ? "two" : cells == 3 ? "three" : "four") + " cells", string.Join("|", Events(g, "goal").Select(e => e.Detail)), where + ": goal fires on the last birth");
                    for (int i = 0; i < settle; i++)
                    {
                        Assert.True(g.End == Outcome.None && g.Settling, where + ": open at settle step " + i);
                        Assert.True(g.Progress < 1, where + ": progress below 1 while settling");
                        g.Step(i == 5 ? new InputFrame(Kind.Ribosome).In(cells - 1) : InputFrame.None);
                    }
                    Assert.Equal(Outcome.Complete, g.End, where + ": complete");
                    Assert.Equal(1.0, g.Progress, where + ": progress 1");
                    Assert.Equal(1, Events(g, "goal").Count, where + ": goal once");
                    Assert.Equal(cells, g.Cells.Count, where + ": cells");
                }
        }

        [Test]
        public static void ASettlingColonyIsNoSoftlock()
        {
            var s = new Session(New(Quiet + QuickDivisions + "goalCells = 2\nsettleFrames = 3000\nimportGlucose = 20\n"), 0);
            for (int i = 0; i < 20000 && !s.Done; i++) s.Tick(InputFrame.None);
            Assert.Equal(Outcome.Complete, s.Outcome, "the countdown is progress");
        }

        /// <summary>AC-11: zero health in cell 2 stays in cell 2 on normal and ends the run on hard, also while settling.</summary>
        [Test]
        public static void ZeroHealthInCellTwo()
        {
            Game g = Colony(Quiet + NoSharing + "buildFrames = 0\n", new[] { B });
            foreach (Cell c in g.Cells) { c.Atp = c.Storage; c.Amino = c.Storage; }
            g.Step(new InputFrame(Kind.Vacuole));
            g.Step(new InputFrame(Kind.Mitochondrion).In(1));
            g.Step(new InputFrame(Kind.Mitochondrion));
            Assert.Equal(5, g.Cells[1].Organelles.Count, "cell 2 has one more than the starters");
            int first = g.Cells[0].Organelles.Count;
            Starve(g.Cells[1]);
            g.Step(InputFrame.None);
            Assert.Equal(Outcome.None, g.End, "the run goes on");
            Assert.Equal(4, g.Cells[1].Organelles.Count, "cell 2 lost its newest organelle");
            Assert.Equal(first, g.Cells[0].Organelles.Count, "cell 1 lost nothing");
            GameEvent e = Events(g, "setback").Single();
            Assert.Equal("mitochondrion broke down, cell 2", e.Detail, "the event names the cell");
            Assert.True(g.Cells[1].Setbacks == 1 && g.Cells[0].Setbacks == 0 && g.Setbacks == 1, "one setback, cell 2's");

            foreach (int[] places in new[] { new[] { B }, new[] { B, C, D } })
            {
                Game hard = Colony(Quiet + NoSharing, places, Difficulty.Hard);
                Assert.Equal(places.Length == 3, hard.Settling, "four cells settle");
                Starve(hard.Cells[1]);
                hard.Step(InputFrame.None);
                Assert.Equal(Outcome.Fail, hard.End, "a death ends the run on hard");
                Assert.Equal(1, hard.Deaths, "one death");
                Assert.Equal("cell 2", Events(hard, "death").Single().Detail, "the event names the cell");
                Assert.True(hard.Progress < 1, "not complete");
            }
        }

        static void Starve(Cell c)
        {
            c.Atp = 0;
            c.Health = c.Colony.Tuning.StarveDamage;
            for (int i = 0; i < c.Organelles.Count; i++)
            {
                Organelle o = c.Organelles[i];
                if (o.Kind == Kind.Mitochondrion) o.StockGlucose = 0;
                c.Organelles[i] = o;
            }
        }

        // ---- Sharing (AC-6, AC-7, AC-8) ----

        /// <summary>AC-6: every pair of places, every molecule, both directions, equal and different storage.</summary>
        [Test]
        public static void SharingAcrossTouchingWalls()
        {
            bool[,] touching = new bool[4, 4];
            touching[A, B] = touching[A, C] = touching[B, D] = touching[C, D] = true;
            touching[B, A] = touching[C, A] = touching[D, B] = touching[D, C] = true;
            for (int from = 0; from < 4; from++)
                for (int to = 0; to < 4; to++)
                {
                    if (from == to) continue;
                    foreach (Molecule m in Molecules.All)
                        foreach (int vacuoles in new[] { 0, 1 })
                        {
                            string where = "place " + from + " to " + to + ", " + m + ", " + vacuoles + " vacuoles in the giver";
                            Game g = Colony(Quiet, new[] { B, C, D });
                            foreach (Cell c in g.Cells) foreach (Molecule x in Molecules.All) c.SetStore(x, 0);
                            Cell giver = g.At(from);
                            if (vacuoles > 0)
                            {
                                giver.Atp = giver.Amino = giver.Storage;
                                AddBuilt(giver, Kind.Vacuole);
                                giver.Atp = giver.Amino = 0;
                            }
                            // The receiver is empty; the other two are so far below their keep level that they pass nothing on.
                            int below = g.Tuning.ShareKeepPercent / 2;
                            foreach (Cell c in g.Cells) c.SetStore(m, c == giver ? giver.Storage : c.Place == to ? 0 : c.Storage);
                            foreach (Cell c in g.Cells) if (c != giver && c.Place != to) c.SetStore(m, (int)((long)c.Storage * below / 100));
                            int gave = giver.Store(m), total = g.Cells.Sum(c => c.Store(m));
                            g.StepSharing();
                            Assert.Equal(total, g.Cells.Sum(c => c.Store(m)), where + ": nothing is lost or made");
                            foreach (Cell c in g.Cells) Assert.True(c.Store(m) <= c.Storage && c.Store(m) >= 0, where + ": inside storage");
                            int given = 0;
                            for (int p = 0; p < Places.PairCount; p++)
                                if (Places.PairFirst(p) == Math.Min(from, to) && Places.PairSecond(p) == Math.Max(from, to))
                                    given = Math.Abs(g.Passed[p * Sharing.Molecules + (int)m]);
                            Assert.Equal(touching[from, to] ? g.Tuning.ShareRate : 0, given, where + ": what passed");
                            Assert.Equal(given, g.At(to).Store(m), where + ": what the receiver got; nothing on a diagonal");
                            Assert.True(gave - giver.Store(m) >= given, where + ": the giver paid it");
                        }
                }
        }

        static void AddBuilt(Cell c, Kind k)
        {
            Game g = c.Colony;
            int before = c.Built(k);
            int f = g.Cells.IndexOf(c);
            int guard = 0;
            if (!c.Unlocked(k))
            {
                c.Nucleotides = c.Storage;
                c.Act(InputFrame.PickGene(k).In(f));
                while (!c.Unlocked(k) && guard++ < 5000) c.Run(-1);
                c.Atp = c.Amino = c.Storage;
            }
            c.Act(new InputFrame(k).In(f));
            while (c.Built(k) == before && guard++ < 5000) c.Run(-1);
            Assert.Equal(before + 1, c.Built(k), "built a " + k + " in cell " + c.Number);
        }

        [Test]
        public static void SharingLimits()
        {
            const int S = 100000;
            Assert.Equal(300, Sharing.Amount(100000, S, 0, S, 300, 60, 0), "the rate");
            Assert.Equal(0, Sharing.Amount(60000, S, 0, S, 300, 60, 0), "nothing at the keep level");
            Assert.Equal(1, Sharing.Amount(60001, S, 0, S, 300, 60, 0), "only the surplus above it");
            Assert.Equal(0, Sharing.Amount(80000, S, 80000, S, 300, 60, 0), "equally full");
            Assert.Equal(0, Sharing.Amount(70000, S, 80000, S, 300, 60, 0), "the emptier cell never gives");
            Assert.Equal(0, Sharing.Amount(120000, 2 * S, 60000, S, 300, 0, 0), "equal shares of different storages");
            Assert.Equal(50, Sharing.Amount(80100, S, 80000, S, 300, 60, 0), "half the difference makes both equal");
            Assert.Equal(0, Sharing.Amount(80001, S, 80000, S, 300, 60, 0), "rounded down");
            Assert.Equal(3, Sharing.Amount(200000, 2 * S, S - 5, S, 300, 60, 0), "a nearly full receiver");
            Assert.Equal(0, Sharing.Amount(S, S, 0, S, 0, 60, 0), "rate 0");
            Assert.Equal(0, Sharing.Amount(70000, S, 0, S, 300, 60, 70000), "the floor");
            Assert.Equal(10, Sharing.Amount(70010, S, 0, S, 300, 60, 70000), "above the floor");
            // Never past equally full: a cross-multiplication, so without rounding.
            var r = new Rng(4);
            for (int i = 0; i < 20000; i++)
            {
                int sa = (1 + r.Range(20)) * S, sb = (1 + r.Range(20)) * S, a = r.Range(sa + 1), b = r.Range(sb + 1);
                int n = Sharing.Amount(a, sa, b, sb, 1 + r.Range(2000), r.Range(101), 0);
                Assert.True((long)(a - n) * sb >= (long)(b + n) * sa || n == 0, a + "/" + sa + " gives " + n + " to " + b + "/" + sb + ": still at least as full");
                Assert.True(b + n <= sb && n >= 0, "inside the storage");
            }
        }

        /// <summary>AC-6: a cell with a division left keeps divideLipids; a finished one only the keep level.</summary>
        [Test]
        public static void ADividingCellKeepsItsLipids()
        {
            Game g = Colony(Quiet + "shareKeepPercent = 0\nshareRate = 2000\n", new[] { B, C });
            Cell dividing = g.Cells[1], finished = g.Cells[0];
            int floor = g.Tuning.DivideLipids * Game.Milli;
            dividing.Lipids = floor + 100;
            finished.Lipids = 0;
            g.Cells[2].Lipids = 0;
            for (int i = 0; i < 100; i++) g.StepSharing();
            Assert.Equal(floor, dividing.Lipids, "cell 2 keeps divideLipids");
            Assert.Equal(100, finished.Lipids + g.Cells[2].Lipids, "and gave the rest");
            dividing.Lipids = 0;
            finished.Lipids = floor;
            g.StepSharing();
            Assert.Equal(2000, dividing.Lipids, "a finished cell gives from below divideLipids too");
        }

        [Test]
        public static void ShareEventsOncePerPairDirectionAndMolecule()
        {
            Game g = Colony(Quiet, new[] { B });
            Cell a = g.Cells[0], b = g.Cells[1];
            foreach (Cell c in g.Cells) foreach (Molecule m in Molecules.All) c.SetStore(m, 0);
            g.Events.Clear();
            for (int round = 0; round < 3; round++)
            {
                a.Atp = a.Storage; b.Atp = 0;
                g.StepSharing();
                g.StepSharing();
                a.Atp = 0; b.Atp = b.Storage;
                g.StepSharing();
            }
            Assert.Equal("cell 1 to cell 2: ATP|cell 2 to cell 1: ATP", string.Join("|", Events(g, "share").Select(e => e.Detail)), "one event per direction");
            // 48 at most: every pair, direction and molecule.
            Game four = Colony(Quiet, new[] { B, C, D });
            foreach (Cell c in four.Cells) foreach (Molecule m in Molecules.All) c.SetStore(m, 0);
            four.Events.Clear();
            for (int round = 0; round < 50; round++)
                foreach (Cell full in four.Cells)
                {
                    foreach (Cell c in four.Cells) foreach (Molecule m in Molecules.All) c.SetStore(m, c == full ? c.Storage : 0);
                    four.StepSharing();
                }
            Assert.Equal(48, Events(four, "share").Count, "48 events with every crossing");
            Assert.Equal(48, Events(four, "share").Select(e => e.Detail).Distinct().Count(), "all different");
        }

        /// <summary>AC-7: with nothing else going on, no molecule changes direction across a pair.</summary>
        [Test]
        public static void SharingSettles()
        {
            foreach (int extra in new[] { 0, 2 })
            {
                Game g = Colony(Quiet + "spaceBase = 12\n", new[] { B });
                for (int i = 0; i < extra; i++)
                {
                    g.Cells[1].Atp = g.Cells[1].Amino = g.Cells[1].Storage;
                    AddBuilt(g.Cells[1], Kind.Vacuole);
                }
                var r = new Rng(9);
                foreach (Cell c in g.Cells) foreach (Molecule m in Molecules.All) c.SetStore(m, r.Range(c.Storage + 1));
                g.Cells[0].Glucose = g.Cells[0].Storage;
                g.Cells[1].Glucose = 0;
                var direction = new int[Sharing.Molecules];
                bool any = false;
                for (int step = 0; step < 3600; step++)
                {
                    Array.Clear(g.Passed, 0, g.Passed.Length);
                    g.StepSharing();
                    for (int m = 0; m < Sharing.Molecules; m++)
                    {
                        int s = Math.Sign(g.Passed[m]);
                        if (s == 0) continue;
                        any = true;
                        Assert.True(direction[m] == 0 || direction[m] == s, Molecules.All[m] + " turned round at step " + step + ", storage " + g.Cells[1].Storage);
                        direction[m] = s;
                    }
                }
                Assert.True(any, "something passed");
                Assert.True(g.Passed.All(x => x == 0), "and it came to rest");
            }
        }

        /// <summary>
        /// AC-8: proteins cell 2 (a division left) makes in 7200 steps beside cell 1 (finished), with the shipped tuning.
        /// Both layouts hold 20 organelles: 6 transporters, 6 mitochondria, 6 ribosomes and 2 ERs.
        /// </summary>
        static long ProteinsOfTheDividingCell(bool different, string lines, ulong seed)
        {
            Game g = Colony(lines, new[] { B, C }, Difficulty.Normal, seed);
            Cell supplier = g.Cells[0], maker = g.Cells[1];
            // Cell 3 is only there because cell 1 divided twice; it stands apart and neither gives nor takes.
            g.Cells.RemoveAt(2);
            if (different)
            {
                Fill(supplier, 4, 4, 1);
                Fill(maker, 2, 2, 5);
            }
            else
            {
                Fill(supplier, 3, 3, 3);
                Fill(maker, 3, 3, 3);
            }
            foreach (Cell c in g.Cells)
            {
                c.Shipments.Clear();
                foreach (Molecule m in Molecules.All) c.SetStore(m, c.Storage / 2);
            }
            long made = 0;
            for (int i = 0; i < 7200; i++)
            {
                // The proteins are taken out on every step, so the stock is never full and the cell never divides.
                maker.Proteins = 0;
                g.Step(InputFrame.None);
                made += maker.Proteins;
            }
            Assert.Equal(2, g.Cells.Count, "no division meanwhile");
            return made;
        }

        /// <summary>Builds up to these numbers of organelles beside the starter ER.</summary>
        static void Fill(Cell c, int transporters, int mitochondria, int ribosomes)
        {
            foreach (KeyValuePair<Kind, int> want in new[]
            {
                new KeyValuePair<Kind, int>(Kind.Transporter, transporters), new KeyValuePair<Kind, int>(Kind.Mitochondrion, mitochondria),
                new KeyValuePair<Kind, int>(Kind.Ribosome, ribosomes)
            })
                while (c.Built(want.Key) < want.Value)
                {
                    foreach (Molecule m in Molecules.All) c.SetStore(m, c.Storage);
                    AddBuilt(c, want.Key);
                }
        }

        [Test]
        public static void MakingCellsDifferPays()
        {
            foreach (ulong seed in new ulong[] { 1, 2, 3 })
            {
                long alike = ProteinsOfTheDividingCell(false, "", seed), different = ProteinsOfTheDividingCell(true, "", seed),
                     alone = ProteinsOfTheDividingCell(true, NoSharing, seed);
                Assert.True(different * 100 >= alike * 115, "seed " + seed + ": different " + different + " is at least 15 % above alike " + alike);
                Assert.True(different * 100 >= alone * 115, "seed " + seed + ": different " + different + " is at least 15 % above no sharing " + alone);
            }
        }

        // ---- Actions of a cell (AC-5, AC-12, AC-13, AC-15) ----

        /// <summary>One input of each action kind that a rich cell allows, for a cell of this colony.</summary>
        static List<KeyValuePair<string, InputFrame>> EveryAction(Cell c)
        {
            int a = c.Organelles[0].Id, b = c.Organelles[1].Id, r = c.Organelles[2].Id;
            Spot s = c.Candidates(Kind.Mitochondrion).First(x => c.CheckPlace(Kind.Mitochondrion, x.X, x.Y).Allowed);
            var list = new Dictionary<string, InputFrame>
            {
                { "build", new InputFrame(Kind.Ribosome) },
                { "place", InputFrame.PlaceAt(Kind.Mitochondrion, s.X, s.Y) },
                { "track", InputFrame.LayTrack(a, r) },
                { "remove track", InputFrame.RemoveTrack(a, b) },
                { "grow", InputFrame.GrowMembrane },
                { "gene", InputFrame.PickGene(Kind.Vacuole) }
            };
            return list.ToList();
        }

        /// <summary>A two-cell colony in which both cells can afford everything and have a track between their first two organelles.</summary>
        static Game Rich()
        {
            Game g = Colony(Quiet + NoSharing, new[] { B });
            foreach (Cell c in g.Cells)
            {
                foreach (Molecule m in Molecules.All) c.SetStore(m, c.Storage);
                c.Act(InputFrame.LayTrack(c.Organelles[0].Id, c.Organelles[1].Id));
                Assert.Equal(1, c.Tracks.Count, "a track in cell " + c.Number);
                c.Amino = c.Storage;
            }
            return g;
        }

        /// <summary>AC-5: with sharing off, an action for cell 2 changes cell 2 and leaves cell 1 as without it.</summary>
        [Test]
        public static void ActionsChangeOnlyTheirCell()
        {
            foreach (KeyValuePair<string, InputFrame> action in EveryAction(Rich().Cells[1]))
            {
                Game idle = Rich(), g = Rich();
                Assert.Equal(idle.Checksum(), g.Checksum(), "the same start");
                idle.Step(InputFrame.None);
                g.Step(action.Value.In(1));
                Assert.Equal(State(idle.Cells[0]), State(g.Cells[0]), action.Key + ": cell 1 is as without the action");
                Assert.True(State(idle.Cells[1]) != State(g.Cells[1]), action.Key + ": cell 2 changed");
                Assert.True(!g.Events.Any(e => e.Type.EndsWith("blocked", StringComparison.Ordinal)), action.Key + ": not refused");
                Assert.True(g.Events.Skip(idle.Events.Count).All(e => e.Cell == 2), action.Key + ": its event names cell 2");
            }
        }

        /// <summary>AC-13: nothing changes for an action for a missing cell, or one that names another cell's organelles.</summary>
        [Test]
        public static void ActionsForAMissingCellOrForeignOrganellesAreBlocked()
        {
            foreach (int cell in new[] { 2, 3 })
                foreach (KeyValuePair<string, InputFrame> action in EveryAction(Rich().Cells[0]))
                {
                    Game idle = Rich(), g = Rich();
                    idle.Step(InputFrame.None);
                    int events = idle.Events.Count;
                    g.Step(action.Value.In(cell));
                    Assert.Equal(idle.Checksum(), g.Checksum(), action.Key + " for cell " + (cell + 1) + " changes nothing");
                    GameEvent e = g.Events[g.Events.Count - 1];
                    string type = action.Key == "build" || action.Key == "place" ? "place-blocked" : action.Key.EndsWith("track", StringComparison.Ordinal) ? "track-blocked" : "cell-blocked";
                    Assert.Equal(type + " no-cell, cell " + (cell + 1), e.Type + " " + e.Detail, action.Key + ": the refusal");
                    Assert.Equal(events + 1, g.Events.Count, action.Key + ": one event more");
                }
            Game two = Rich();
            Cell one = two.Cells[0], other = two.Cells[1];
            foreach (InputFrame f in new[]
            {
                InputFrame.LayTrack(one.Organelles[0].Id, one.Organelles[2].Id), InputFrame.LayTrack(other.Organelles[0].Id, one.Organelles[2].Id),
                InputFrame.RemoveTrack(one.Organelles[0].Id, one.Organelles[1].Id)
            })
            {
                Game idle = Rich(), g = Rich();
                idle.Step(InputFrame.None);
                g.Step(f.In(1));
                Assert.Equal(idle.Checksum(), g.Checksum(), "a track input with cell 1's organelles, given in cell 2, changes nothing");
                GameEvent e = g.Events[g.Events.Count - 1];
                Assert.Equal("track-blocked " + (f.Remove ? "not-found" : "missing") + ", cell 2", e.Type + " " + e.Detail, "the refusal");
            }
        }

        /// <summary>AC-12: bits 48 to 55 hold the cell.</summary>
        [Test]
        public static void PackedCell()
        {
            var actions = EveryAction(Rich().Cells[0]).Select(x => x.Value).ToList();
            actions.Add(InputFrame.None);
            foreach (InputFrame f in actions)
            {
                Assert.Equal(0, InputFrame.Unpack(f.Pack()).Cell, "an input without cell bits is for cell 1");
                Assert.Equal(0UL, f.Pack() >> 48, "and cell 1 has none");
                for (int cell = 0; cell < 4; cell++)
                {
                    ulong p = f.In(cell).Pack();
                    Assert.Equal((ulong)cell, p >> 48, "bits 48 to 55");
                    Assert.Equal(f.In(cell), InputFrame.Unpack(p), "round trip");
                }
                for (int bit = 50; bit < 64; bit++)
                    Assert.Throws<FormatException>(() => InputFrame.Unpack(f.Pack() | 1UL << bit), "bit " + bit);
                Assert.Throws<FormatException>(() => f.In(4).Pack(), "cell 5");
                Assert.Throws<FormatException>(() => f.In(-1).Pack(), "cell 0");
            }
            Replay old = Replay.Parse("cytocoon-replay 2\ndifficulty easy\nseed 3\nframes 3\ninput 1*3 1*7 1*20001000b\n");
            Assert.True(old.At(0).Cell == 0 && old.At(1).Cell == 0, "older inputs are for cell 1");
        }

        /// <summary>AC-15: the queue keeps the cell an action was given in; selecting is not known to it or to the rules.</summary>
        [Test]
        public static void QueuedActionsKeepTheirCell()
        {
            Game g = Rich();
            var q = new InputQueue();
            q.Add(new InputFrame(Kind.Ribosome).In(1));
            q.Add(new InputFrame(Kind.Ribosome).In(0));
            q.Add(InputFrame.GrowMembrane.In(1));
            g.Step(q.Take());
            Assert.Equal("4 5", g.Cells[0].Organelles.Count + " " + g.Cells[1].Organelles.Count, "the first goes to cell 2");
            g.Step(q.Take());
            Assert.Equal("5 5", g.Cells[0].Organelles.Count + " " + g.Cells[1].Organelles.Count, "the second to cell 1");
            g.Step(q.Take());
            Assert.Equal("0 1", g.Cells[0].Grown + " " + g.Cells[1].Grown, "the third to cell 2");
        }

        // ---- The checksum (AC-14) ----

        /// <summary>Every number, flag and list of every cell and of the colony is in the checksum; the listed exceptions are remade from them.</summary>
        [Test]
        public static void ChecksumCoversEveryStateValue()
        {
            var derived = new[] { "waitedForDna", "layoutChanged" };
            Game g = Rich();
            for (int i = 0; i < 3; i++) g.Step(InputFrame.None);
            foreach (Cell c in g.Cells)
            {
                c.Viruses.Add(new Virus(500 + c.Number));
                c.SetStore(Molecule.Glucose, c.Storage);
            }
            g.Cells[0].Run(-1);
            g.Cells[1].Run(-1);
            Assert.True(g.Cells.All(c => c.Shipments.Count > 0 && c.Tracks.Count > 0), "both cells have shipments and tracks");
            int checkedFields = 0;
            var owners = new List<object>(g.Cells) { g };
            foreach (object owner in owners)
                foreach (FieldInfo f in owner.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (derived.Contains(f.Name)) continue;
                    object old = f.GetValue(owner);
                    object other = old is int ? (int)old + 1 : old is bool ? !(bool)old : old is ulong ? (ulong)old + 1 : old is Kind ? Kind.Lysosome : old is Outcome ? (object)Outcome.Timeout : null;
                    if (other == null || f.Name == "Seed") continue;   // the seed lives on in the random source
                    string before = g.Checksum();
                    f.SetValue(owner, other);
                    Assert.True(g.Checksum() != before, owner.GetType().Name + "." + f.Name + " is in the checksum");
                    f.SetValue(owner, old);
                    Assert.Equal(before, g.Checksum(), f.Name + " is restored");
                    checkedFields++;
                }
            Assert.True(checkedFields > 2 * 18 + 8, "checked " + checkedFields + " values");
            foreach (Cell c in g.Cells)
            {
                string where = " in cell " + c.Number;
                Changes(g, c.Organelles, "organelle" + where);
                Changes(g, c.Tracks, "track" + where);
                Changes(g, c.Shipments, "shipment" + where);
                Changes(g, c.Viruses, "virus" + where);
                string before = g.Checksum();
                var genes = (bool[])typeof(Cell).GetField("geneRead", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(c);
                foreach (Kind k in new[] { Kind.Vacuole, Kind.Lysosome, Kind.Peroxisome })
                {
                    genes[(int)k] = !genes[(int)k];
                    Assert.True(g.Checksum() != before, "the " + k + " gene" + where);
                    genes[(int)k] = !genes[(int)k];
                }
            }
            ulong random = g.Random.State;
            string now = g.Checksum();
            g.Random.State = random + 1;
            Assert.True(g.Checksum() != now, "the random source");
        }

        /// <summary>Changes every number and flag of the last item of a list, and the list's length.</summary>
        static void Changes<T>(Game g, List<T> list, string what)
        {
            string before = g.Checksum();
            int i = list.Count - 1;
            T item = list[i];
            foreach (FieldInfo f in typeof(T).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                object old = f.GetValue(item);
                object other = old is int ? (int)old + 1 : old is bool ? !(bool)old : old is Kind ? Kind.Lysosome : old is Molecule ? (object)Molecule.Lipids : null;
                if (other == null) continue;
                object boxed = item;
                f.SetValue(boxed, other);
                list[i] = (T)boxed;
                Assert.True(g.Checksum() != before, what + ": " + f.Name + " is in the checksum");
                list[i] = item;
            }
            list.RemoveAt(i);
            Assert.True(g.Checksum() != before, what + ": how many there are");
            list.Add(item);
            Assert.Equal(before, g.Checksum(), what + " is restored");
        }

        [Test]
        public static void SameSeedAndInputsSameChecksum()
        {
            foreach (string policy in new[] { "greedy-normal", "random-hard" })
            {
                ulong seed = policy == "random-hard" ? 4UL : 7UL;   // job 070: random-hard seed 7 now dies before a division (toxins)
                RunResult a = Runs.Bot(policy, seed, Fixtures.Data, 60000, null, null), b = Runs.Replay(a.Replay, Fixtures.Data);
                Assert.Equal(a.Checksum, b.Checksum, policy + ": a replay gives the same checksum");
                Assert.True(a.Events.Any(e => e.Type == "divide"), policy + ": with more than one cell");
            }
        }

        // ---- The bots (AC-20) ----

        [Test]
        public static void BotsPlayEveryCell()
        {
            foreach (string policy in new[] { "greedy-normal", "drift-normal", "random" })
            {
                RunResult r = Runs.Bot(policy, 2, Fixtures.Data, 60000, null, null);
                Assert.Equal(Outcome.Complete, r.Outcome, policy + ": completes");
                foreach (int cell in new[] { 1, 2, 3, 4 })
                    Assert.True(r.Events.Any(e => e.Cell == cell && (e.Type == "build" || e.Type == "grow" || e.Type == "gene-start")), policy + ": acts in cell " + cell);
            }
        }

        [Test]
        public static void GreedyWantsNoRibosomeInAFinishedCell()
        {
            Game g = Colony(Quiet, new[] { B, C });
            Fill(g.Cells[0], 4, 3, 1);
            Fill(g.Cells[1], 4, 3, 1);
            var v = new Observation(g);
            Assert.Equal(Kind.Ribosome, GreedyPolicy.Want(v.Cell(1)), "a cell with a division left");
            Assert.Equal(Kind.None, GreedyPolicy.Want(v.Cell(0)), "a finished one");
            Assert.Equal(0, v.Cell(0).AminoUse, "whose ribosomes use no amino acids");
        }

        [Test]
        public static void ColonyTuningRanges()
        {
            foreach (string bad in new[] { "goalCells = 1", "goalCells = 5", "settleFrames = -1", "settleFrames = 18001", "shareRate = -1", "shareRate = 2001", "shareKeepPercent = -1", "shareKeepPercent = 101" })
            {
                string message = "";
                try { New(bad + "\n"); }
                catch (FormatException e) { message = e.Message; }
                Assert.True(message.Contains(bad.Split(' ')[0]), bad + " is refused by name, got '" + message + "'");
            }
            foreach (string good in new[] { "goalCells = 2", "settleFrames = 18000", "shareRate = 0", "shareRate = 2000", "shareKeepPercent = 0", "shareKeepPercent = 100" }) New(good + "\n");
        }
    }
}
