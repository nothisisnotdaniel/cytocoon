using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cytocoon.Core;
using Cytocoon.Look;

namespace Cytocoon.Sim.Tests
{
    /// <summary>The finale (job 076): the ribosomes of a full colony glue its seams, then the ending screen.</summary>
    public static class FinaleTests
    {
        /// <summary>No viruses, no toxins, and a constant outside of 100 %.</summary>
        const string Quiet = "virusChance = 0\ntoxinChance = 0\nfoodMin = 100\nfoodMax = 100\noxygenMin = 100\noxygenMax = 100\n";
        const string NoSharing = "shareRate = 0\n";
        /// <summary>A division every few steps: one run of a ribosome, one lipid and one nucleotide.</summary>
        const string QuickDivisions = "divideProteins = 20\ndivideLipids = 1\ndivideNucleotides = 1\nnucleusRate = 1000\nstartNucleotides = 5000\n";
        /// <summary>A short finale: 20 adhesion proteins a seam.</summary>
        const string QuickGlue = "glueSeam = 20\n";
        const int A = 0, B = 1, C = 2, D = 3;
        const int AB = 0, AC = 1, BD = 2, CD = 3;

        static Game New(string lines, Difficulty d = Difficulty.Normal, ulong seed = 1) { return Fixtures.With(lines).NewGame(d, seed); }

        /// <summary>A full colony of four (cells in A, B, C, D), one step old: the step of the "goal" event.</summary>
        static Game Full(string lines, Difficulty d = Difficulty.Normal)
        {
            Game g = New(lines, d);
            foreach (int p in new[] { B, C, D })
            {
                Cell mother = p == D ? g.At(B) : g.Cells[0];
                mother.Divisions++;
                g.Cells.Add(new Cell(g, g.Cells.Count + 1, p, mother));
            }
            g.Step(InputFrame.None);
            return g;
        }

        static List<GameEvent> Events(Game g, string type) { return g.Events.Where(e => e.Type == type).ToList(); }

        static int[] Glue(Game g) { return Enumerable.Range(0, Places.PairCount).Select(g.Glue).ToArray(); }

        static string Show(int[] glue) { return string.Join(" ", glue); }

        /// <summary>The indices of a cell's built ribosomes, in list order.</summary>
        static List<int> Ribosomes(Cell c)
        {
            var list = new List<int>();
            for (int i = 0; i < c.Organelles.Count; i++) if (c.Organelles[i].Built && c.Organelles[i].Kind == Kind.Ribosome) list.Add(i);
            return list;
        }

        static void SetStock(Cell c, int i, int amino, int atp)
        {
            Organelle o = c.Organelles[i];
            o.StockAmino = amino;
            o.StockAtp = atp;
            c.Organelles[i] = o;
        }

        /// <summary>Empties every ribosome's stock and every shipment on the way, so no ribosome works this step.</summary>
        static void Idle(Game g)
        {
            foreach (Cell c in g.Cells)
            {
                c.Shipments.Clear();
                foreach (int i in Ribosomes(c)) SetStock(c, i, 0, 0);
            }
        }

        /// <summary>Fills every input stock of every organelle in every cell.</summary>
        static void StockAll(Game g)
        {
            foreach (Cell c in g.Cells)
                for (int i = 0; i < c.Organelles.Count; i++)
                {
                    Organelle o = c.Organelles[i];
                    foreach (Molecule m in Cell.Inputs(o.Kind)) o.SetStock(m, Fixtures.Plenty);
                    c.Organelles[i] = o;
                }
        }

        // ---- AC-1: no glue before the colony is full

        [Test]
        public static void NoGlueBeforeTheColonyIsFull()
        {
            Game g = New(Quiet + QuickDivisions + "goalCells = 4\n");
            int steps = 0;
            while (Events(g, "goal").Count == 0 && steps++ < 5000)
            {
                // the ribosomes of cells that are finished before this step, with nothing on its way to them
                var rest = new List<KeyValuePair<Cell, int>>();
                var stock = new List<int>();
                foreach (Cell c in g.Cells)
                {
                    if (!c.Finished) continue;
                    foreach (int i in Ribosomes(c))
                    {
                        int id = c.Organelles[i].Id;
                        if (c.Shipments.Any(x => x.To == id)) continue;
                        rest.Add(new KeyValuePair<Cell, int>(c, i));
                        stock.Add(c.Organelles[i].StockAmino * 7 + c.Organelles[i].StockAtp);
                    }
                }
                g.Step(InputFrame.None);
                Assert.Equal("0 0 0 0", Show(Glue(g)), "no glue at step " + g.Frame);
                bool goal = Events(g, "goal").Count > 0;
                Assert.True(goal || (!g.Gluing && !g.Cells.Any(c => c.Gluing)), "no cell glues before the goal step, at step " + g.Frame);
                for (int k = 0; k < rest.Count; k++)
                {
                    Organelle o = rest[k].Key.Organelles[rest[k].Value];
                    Assert.Equal(stock[k], o.StockAmino * 7 + o.StockAtp, "a finished cell's ribosome rests at step " + g.Frame);
                }
            }
            Assert.Equal(1, Events(g, "goal").Count, "the goal came");
            Assert.True(g.GoalReached && g.Gluing && g.Cells.All(c => c.Gluing), "the gluing starts on the step after the goal");
            Assert.Equal("0 0 0 0", Show(Glue(g)), "and no glue yet on the goal step");
        }

        // ---- AC-2: one ribosome step

        [Test]
        public static void ARibosomeGluesItsLeastGluedSeam()
        {
            Game g = Full(Quiet + NoSharing + "startRibosomes = 3\n");
            Tuning t = g.Tuning;
            Assert.Equal("four cells", Events(g, "goal").Single().Text, "the fixture's step is the goal step");
            Idle(g);
            Cell one = g.Cells[0];
            List<int> r = Ribosomes(one);
            Assert.Equal(3, r.Count, "three ribosomes");
            SetStock(one, r[0], t.GlueAmino, t.GlueAtp);
            SetStock(one, r[1], t.GlueAmino - 1, Fixtures.Plenty);   // short of amino acids
            SetStock(one, r[2], t.GlueAmino + 5, t.GlueAtp + 7);
            g.SetGlue(AB, 1000);
            g.SetGlue(AC, 1000);   // a tie: the first goes to A–B, the lower pair
            g.Step(InputFrame.None);
            Assert.Equal((1000 + t.GlueMake) + " " + (1000 + t.GlueMake) + " 0 0", Show(Glue(g)), "A–B by the tie, nothing by the short one, then A–C, the least glued");
            Assert.Equal(0, one.Organelles[r[0]].StockAmino, "the first paid glueAmino");
            Assert.Equal(0, one.Organelles[r[0]].StockAtp, "and glueAtp");
            Assert.Equal(t.GlueAmino - 1, one.Organelles[r[1]].StockAmino, "the short one paid nothing");
            Assert.Equal(Fixtures.Plenty, one.Organelles[r[1]].StockAtp, "no ATP either");
            Assert.Equal(5, one.Organelles[r[2]].StockAmino, "the third paid glueAmino");
            Assert.Equal(7, one.Organelles[r[2]].StockAtp, "and glueAtp");

            // the target is the least glued of the cell's own seams: cell 4 (D) has B–D and C–D
            Idle(g);
            Cell four = g.Cells[3];
            SetStock(four, Ribosomes(four)[0], t.GlueAmino, t.GlueAtp);
            g.SetGlue(BD, 500);
            g.SetGlue(CD, 400);
            g.Step(InputFrame.None);
            Assert.Equal(400 + t.GlueMake, g.Glue(CD), "cell 4 glues C–D, its least glued seam");
            Assert.Equal(500, g.Glue(BD), "and not B–D");
        }

        // ---- AC-3: a seam is glued

        [Test]
        public static void ASeamIsGluedOnceAndNeverPassesItsNeed()
        {
            Game g = Full(Quiet + NoSharing + "startRibosomes = 2\n");
            Tuning t = g.Tuning;
            int need = g.SeamNeed;
            Assert.Equal(t.GlueSeam * 1000, need, "glueSeam × 1000");
            Idle(g);
            Cell one = g.Cells[0];
            List<int> r = Ribosomes(one);
            foreach (int i in r) SetStock(one, i, t.GlueAmino, t.GlueAtp);
            g.SetGlue(AB, need - t.GlueMake + 7);   // less than one glueMake short
            g.SetGlue(AC, need - 7);
            int seen = g.Events.Count;
            g.Step(InputFrame.None);
            Assert.Equal(need + " " + need + " 0 0", Show(Glue(g)), "both cut at the need: A–B by the first, A–C by the second");
            foreach (int i in r) Assert.Equal(0, one.Organelles[i].StockAmino + one.Organelles[i].StockAtp, "each paid in full though cut short");
            List<GameEvent> seams = g.Events.Skip(seen).Where(e => e.Type == "seam").ToList();
            Assert.Equal("cell 1 and cell 2|cell 1 and cell 3", string.Join("|", seams.Select(e => e.Text)), "one seam event each, lower cell first");
            Assert.True(seams.All(e => e.Cell == 0), "of the colony, cell 0");
            Assert.True(g.SeamGlued(AB) && g.SeamGlued(AC) && !g.SeamGlued(BD), "glued seams");

            // B glues its other seam now; nothing more on A–B
            StockAll(g);
            for (int i = 0; i < 50; i++)
            {
                g.Step(InputFrame.None);
                Assert.True(Glue(g).All(x => x <= need), "never above the need");
            }
            Assert.Equal(2, Events(g, "seam").Count(e => e.Text.StartsWith("cell 1 ", StringComparison.Ordinal)), "each seam glued once");
            Assert.Equal(need, g.Glue(AB), "glue stays");
        }

        // ---- AC-4: a glued cell rests, its neighbours glue on

        [Test]
        public static void AGluedCellRestsAndItsNeighboursGlueOn()
        {
            Game g = Full(Quiet + NoSharing);
            g.SetGlue(AB, g.SeamNeed);
            g.SetGlue(AC, g.SeamNeed);
            StockAll(g);
            Cell one = g.Cells[0];
            one.Shipments.Clear();
            foreach (Molecule m in Molecules.All) one.SetStore(m, one.Storage);
            int ribo = Ribosomes(one)[0];
            int amino = one.Organelles[ribo].StockAmino, atp = one.Organelles[ribo].StockAtp;
            int bd = g.Glue(BD), cd = g.Glue(CD);
            Assert.True(one.Glued && !one.Gluing, "cell 1 is glued");
            for (int i = 0; i < 30; i++)
            {
                g.Step(InputFrame.None);
                int id = one.Organelles[ribo].Id;
                Assert.True(!one.Shipments.Any(x => x.To == id), "no shipment to a glued cell's ribosome at step " + i);
            }
            Assert.Equal(amino, one.Organelles[ribo].StockAmino, "its ribosome uses no amino acids");
            Assert.Equal(atp, one.Organelles[ribo].StockAtp, "and no ATP");
            var v = new Observation(g);
            Assert.Equal(0, v.AminoUse, "and the view says so");
            Assert.True(g.Glue(BD) > bd && g.Glue(CD) > cd, "cells 2, 3 and 4 glue their other seams");
            Assert.True(g.Cells[1].Gluing && g.Cells[3].Gluing, "they are gluing");
        }

        /// <summary>Rule 5: a gluing cell's ribosomes get shipments with the gluing inputs.</summary>
        [Test]
        public static void AGluingCellsRibosomesAreFed()
        {
            Game g = Full(Quiet + NoSharing);
            Cell one = g.Cells[0];
            Tuning t = g.Tuning;
            Assert.Equal(t.GlueAmino, one.Use(Kind.Ribosome, Molecule.Amino), "it uses glueAmino");
            Assert.Equal(t.GlueAtp, one.Use(Kind.Ribosome, Molecule.Atp), "and glueAtp");
            var v = new Observation(g);
            Assert.Equal(one.Count(Kind.Ribosome) * t.GlueAmino, v.AminoUse, "the view's use rate");
            Idle(g);
            foreach (Molecule m in Molecules.All) one.SetStore(m, one.Storage);
            g.Step(InputFrame.None);
            int id = one.Organelles[Ribosomes(one)[0]].Id;
            Assert.True(one.Shipments.Any(x => x.To == id && x.Molecule == Molecule.Amino), "amino acids are sent");
            Assert.True(one.Shipments.Any(x => x.To == id && x.Molecule == Molecule.Atp), "and ATP");
        }

        // ---- AC-5 and AC-6: the end, and progress

        /// <summary>Runs a quick colony of the given size to its end and checks the goal, the end and the progress.</summary>
        static void RunsToTheOrganism(int cells, int seams)
        {
            string where = cells + " cells";
            Game g = New(Quiet + QuickDivisions + QuickGlue + "goalCells = " + cells + "\n");
            int steps = 0;
            double last = 0;
            while (Events(g, "goal").Count == 0 && steps++ < 5000)
            {
                Assert.True(g.End == Outcome.None && g.Progress < (cells - 1.0) / cells + 1e-9, where + ": below the gluing's share before the goal");
                g.Step(InputFrame.None);
            }
            Assert.Equal(seams, g.Seams, where + ": seams");
            Assert.Equal((cells - 1.0) / cells, g.Progress, where + ": progress at the goal step");
            last = g.Progress;
            while (g.End == Outcome.None && steps++ < 60000)
            {
                int before = g.SeamsGlued;
                Assert.True(before < seams, where + ": a seam is open while the run is");
                g.Step(InputFrame.None);
                if (g.End == Outcome.None)
                {
                    Assert.True(g.SeamsGlued < seams, where + ": open while a seam is");
                    Assert.True(g.Progress >= last && g.Progress <= 0.99, where + ": progress rises with the glue and stays at most 0.99");
                    last = g.Progress;
                }
            }
            Assert.Equal(Outcome.Complete, g.End, where + ": complete");
            Assert.Equal(seams, g.SeamsGlued, where + ": every seam glued");
            Assert.Equal(1.0, g.Progress, where + ": progress 1");
            GameEvent organism = Events(g, "organism").Single();
            Assert.Equal("the first multicellular organism", organism.Text, where + ": the organism");
            Assert.Equal(seams, Events(g, "seam").Count, where + ": one seam event a seam");
            Assert.Equal(organism.Frame, Events(g, "seam").Max(e => e.Frame), where + ": on the step the last seam is glued");
            Assert.True(last > (cells - 1.0) / cells, where + ": progress rose while gluing");
        }

        [Test]
        public static void GluingEndsTheRunOnTheLastSeam()
        {
            RunsToTheOrganism(2, 1);
            RunsToTheOrganism(3, 2);
            RunsToTheOrganism(4, 4);
        }

        [Test]
        public static void ProgressFollowsTheGlue()
        {
            Game g = Full(Quiet);
            Assert.Equal(0.75, g.Progress, "three of four at the goal step");
            g.SetGlue(AB, g.SeamNeed);
            g.SetGlue(AC, g.SeamNeed / 2);
            Assert.Equal((3 + 1.5 / 4) / 4, g.Progress, "the glue of all seams over their need");
            foreach (int pair in new[] { AC, BD }) g.SetGlue(pair, g.SeamNeed);
            g.SetGlue(CD, g.SeamNeed - 1);
            Assert.Equal(0.99, g.Progress, "capped at 0.99 before complete");
        }

        // ---- AC-7 and AC-8: state and softlock

        [Test]
        public static void GlueIsStateAndProgress()
        {
            Game a = Full(Quiet), b = Full(Quiet);
            Assert.Equal(a.StateHash(true).Hex, b.StateHash(true).Hex, "twins");
            b.SetGlue(BD, 5);
            Assert.True(a.StateHash(true).Hex != b.StateHash(true).Hex, "glue is in the hash with the clock");
            Assert.True(a.StateHash(false).Hex != b.StateHash(false).Hex, "and without it");
            Assert.True(a.Checksum() != b.Checksum(), "and in the checksum");
            Assert.True(b.ProgressKey == a.ProgressKey + 5, "and in the progress key");
            StockAll(a);
            long key = a.ProgressKey;
            a.Step(InputFrame.None);
            Assert.True(a.TotalGlue > 0 && a.ProgressKey > key, "the key rises while a ribosome glues");
        }

        [Test]
        public static void AGluingColonyIsNoSoftlock()
        {
            var s = new Session(New(Quiet + QuickDivisions + "goalCells = 2\nimportGlucose = 20\n"), 0);
            Assert.Equal(Session.DefaultSoftlockFrames, s.SoftlockFrames, "the default watch");
            for (int i = 0; i < 100000 && !s.Done; i++) s.Tick(InputFrame.None);
            Assert.Equal(Outcome.Complete, s.Outcome, "the glue is progress");
            Assert.True(Fixtures.HasEvent(s.Game, "organism"), "the organism");
        }

        [Test]
        public static void AWholeRunWithGluingRepeats()
        {
            GameData data = Fixtures.Data;
            RunResult one = Runs.Bot("greedy-normal", 4, data, Runs.BotMaxFrames, null, null);
            RunResult two = Runs.Bot("greedy-normal", 4, data, Runs.BotMaxFrames, null, null);
            Assert.Equal(Outcome.Complete, one.Outcome, "complete");
            Assert.True(one.Events.Any(e => e.Type == "organism") && one.Events.Count(e => e.Type == "seam") == 4, "four seams, then the organism");
            Assert.Equal(one.Checksum, two.Checksum, "the same checksum twice");
            Assert.Equal(one.Frames, two.Frames, "the same length");
        }

        // ---- AC-9: trouble while gluing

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

        [Test]
        public static void ASetbackWhileGluingKeepsTheGlue()
        {
            foreach (Difficulty d in new[] { Difficulty.Easy, Difficulty.Normal })
            {
                Game g = Full(Quiet + QuickGlue, d);
                g.SetGlue(AB, 5000);
                g.SetGlue(BD, 3000);
                int starters = g.Cells[1].Organelles.Count(o => o.Starter && o.Kind == Kind.Ribosome);
                Starve(g.Cells[1]);
                g.Step(InputFrame.None);
                Assert.Equal(1, Events(g, "setback").Count, d + ": a setback");
                Assert.Equal(starters, g.Cells[1].Organelles.Count(o => o.Starter && o.Kind == Kind.Ribosome), d + ": no starter ribosome broke");
                Assert.True(g.Glue(AB) >= 5000 && g.Glue(BD) >= 3000, d + ": no glue lost");
                for (int i = 0; i < 60000 && g.End == Outcome.None; i++) g.Step(InputFrame.None);
                Assert.Equal(Outcome.Complete, g.End, d + ": still complete");
                Assert.True(Fixtures.HasEvent(g, "organism"), d + ": the organism");
            }
            Game hard = Full(Quiet + QuickGlue, Difficulty.Hard);
            hard.SetGlue(AB, 5000);
            Starve(hard.Cells[1]);
            hard.Step(InputFrame.None);
            Assert.Equal(Outcome.Fail, hard.End, "a death while gluing ends the run on hard");
            Assert.Equal("cell 2", Events(hard, "death").Single().Detail, "the death");
            Assert.True(!Fixtures.HasEvent(hard, "organism"), "no organism");
            Assert.True(hard.Progress < 1, "not complete");
        }

        // ---- AC-10: tuning ranges

        [Test]
        public static void GlueTuningRanges()
        {
            foreach (string key in new[] { "glueSeam 20 400", "glueAmino 5 60", "glueAtp 20 300", "glueMake 5 60", "startRibosomes 1 3" })
            {
                string[] k = key.Split(' ');
                int min = int.Parse(k[1]), max = int.Parse(k[2]);
                foreach (int bad in new[] { min - 1, max + 1 })
                {
                    string message = "";
                    try { New(k[0] + " = " + bad + "\n"); }
                    catch (FormatException e) { message = e.Message; }
                    Assert.True(message.Contains(k[0]), k[0] + " = " + bad + " is refused by name, got '" + message + "'");
                }
                foreach (int good in new[] { min, max }) New(k[0] + " = " + good + "\n");
            }
            Assert.True(!Fixtures.TuningText.Contains("settleFrames"), "settleFrames is gone from tuning.txt");
            Assert.True(typeof(Tuning).GetField("SettleFrames") == null && typeof(Tuning).GetProperty("SettleFrames") == null, "and from Tuning");
        }

        // ---- AC-13: the length of the finale

        /// <summary>The steps from "goal" to "organism" of the greedy-normal runs of seeds 1 to 20, sorted.</summary>
        public static List<int> FinaleSteps()
        {
            GameData data = Fixtures.Data;
            var steps = new List<int>();
            for (ulong seed = 1; seed <= 20; seed++)
            {
                RunResult r = Runs.Bot("greedy-normal", seed, data, Runs.BotMaxFrames, null, null);
                Assert.Equal(Outcome.Complete, r.Outcome, "seed " + seed + " completes");
                int goal = r.Events.Single(e => e.Type == "goal").Frame, end = r.Events.Single(e => e.Type == "organism").Frame;
                steps.Add(end - goal);
            }
            steps.Sort();
            return steps;
        }

        [Test]
        public static void TheFinaleIsWorthPlayingButDoesNotDrag()
        {
            List<int> steps = FinaleSteps();
            int median = (steps[9] + steps[10]) / 2;
            Assert.True(median >= 1800 && median <= 9000, "median steps from goal to organism " + median + " (" + string.Join(" ", steps) + ") is between 1800 and 9000");
        }

        // ---- AC-14: bots

        [Test]
        public static void GreedyFeedsAGluingCellAndRestsAGluedOne()
        {
            // supply to spare, so only the ribosome rule speaks
            Game g = Full(Quiet + "importGlucose = 1000\nimportAmino = 1000\nmitoAtp = 5000\n");
            var v = new Observation(g);
            Assert.True(v.Cell(0).Finished && v.Cell(0).CellGluing, "a finished, gluing cell");
            Assert.Equal(Kind.Ribosome, GreedyPolicy.Want(v.Cell(0)), "greedy wants a ribosome there");
            Assert.True(v.Cell(0).AminoUse > 0, "whose ribosomes use amino acids");
            g.SetGlue(AB, g.SeamNeed);
            g.SetGlue(AC, g.SeamNeed);
            Assert.True(v.Cell(0).CellGlued, "a glued cell");
            Assert.Equal(Kind.None, GreedyPolicy.Want(v.Cell(0)), "greedy wants none there");
            Assert.Equal(0, v.Cell(0).AminoUse, "whose ribosomes rest");
            Assert.Equal(Kind.Ribosome, GreedyPolicy.Want(v.Cell(3)), "cell 4 still glues");

            // in a whole greedy run, ribosomes are built after the goal for the gluing
            RunResult run = Runs.Bot("greedy-normal", 1, Fixtures.Data, Runs.BotMaxFrames, null, null);
            int goal = run.Events.Single(e => e.Type == "goal").Frame;
            Assert.True(run.Events.Any(e => e.Type == "build" && e.Frame > goal && e.Text == Kinds.Id(Kind.Ribosome)), "greedy builds ribosomes while gluing");
        }

        // ---- AC-15 and AC-16: words

        [Test]
        public static void GluingWords()
        {
            Game g = Full(Quiet);
            var v = new Observation(g);
            g.SetGlue(AB, g.SeamNeed);
            g.SetGlue(BD, g.SeamNeed);
            g.SetGlue(AC, g.SeamNeed * 9 / 10);
            Assert.Equal("Cell 1  \u00b7  Gluing: 2 of 4 seams", HudText.Title(v), "the title");
            Assert.Equal("Four cells! Their ribosomes now make adhesion proteins to glue the walls together.", HudText.News(v, new GameEvent(1, "goal", "four cells")), "the goal message");
            Assert.Equal("Cells 1 and 2 are glued together.", HudText.News(v, new GameEvent(1, "seam", "cell 1 and cell 2")), "the seam message");
            Observation three = v.Cell(2);   // A–C at 90 %, C–D at 0
            Assert.Equal("Gluing 45 %", CellStatus.Of(three, 50).Text, "the strip of a gluing cell");
            Assert.Equal(CellState.Gluing, CellStatus.Of(three, 50).State, "its state");
            Assert.True(!CellStatus.Of(three, 50).Trouble, "a calm state");
            Assert.Equal("Adhesion proteins: this cell's seams 45 % glued", HudText.Growth(three), "the growth line while gluing");
            Organelle r = three.OrganelleList().First(o => o.Kind == Kind.Ribosome);
            string name = HudText.OrganelleTip(three, r).Split(' ')[0];
            Assert.Equal(name + " \u2013 makes adhesion proteins for the seams", HudText.OrganelleTip(three, r), "the ribosome while gluing");
            Observation two = v.Cell(1);   // A–B and B–D glued
            Assert.Equal("Glued", CellStatus.Of(two, 50).Text, "the strip of a glued cell");
            Assert.Equal(CellState.Glued, CellStatus.Of(two, 50).State, "its state");
            Assert.True(!CellStatus.Of(two, 50).Trouble, "a calm state too");
            Assert.Equal("This cell's walls are glued", HudText.Growth(two), "the growth line once glued");
            Organelle r2 = two.OrganelleList().First(o => o.Kind == Kind.Ribosome);
            Assert.Equal(name + " \u2013 rests: this cell's walls are glued", HudText.OrganelleTip(two, r2), "the ribosome once glued");
            Assert.Equal(Explain.Adhesion + " 90 % glued", HudText.SeamTip(v, AC), "the seam tooltip");
            Assert.Equal("Adhesion proteins \u2013 ribosomes make them from amino acids and ATP; they glue touching walls together. 90 % glued", HudText.SeamTip(v, AC), "its words");
            g.SetGlue(AC, g.SeamNeed * 45 / 100 + 5);
            Assert.Equal(Explain.Adhesion + " 45 % glued", HudText.SeamTip(v, AC), "rounded down");
            Assert.True(!StatusIcons.Mask(CellState.Gluing).SequenceEqual(StatusIcons.Mask(CellState.Glued)), "gluing and glued have their own icons");
            Assert.True(!StatusIcons.Mask(CellState.Gluing).SequenceEqual(StatusIcons.Mask(CellState.Supplier)), "and differ from the supplier's");
        }

        [Test]
        public static void EndingWords()
        {
            Game g = Full(Quiet + QuickGlue);
            var v = new Observation(g);
            for (int pair = 0; pair < Places.PairCount; pair++) g.SetGlue(pair, g.SeamNeed);
            g.Step(InputFrame.None);
            Assert.Equal(Outcome.Complete, g.End, "complete");
            Assert.Equal("The first multicellular organism", HudText.EndHeading(v, 0), "the heading");
            Assert.Equal("Four cells glued into one body.", HudText.EndLine(v, 0), "the line");
            Assert.Equal("Time played  31:04", "Time played  " + HudText.Clock(111840), "the time played of 111840 steps");
            Assert.Equal("Time played  " + HudText.Clock(g.Frame), HudText.EndTime(v), "from the run's steps");
            Assert.Equal("Difficulty  Normal", HudText.EndDifficulty(v), "the difficulty");
            Assert.Equal("Difficulty  Easy", HudText.EndDifficulty(new Observation(New(Quiet, Difficulty.Easy))), "easy");
            Assert.Equal("Difficulty  Hard", HudText.EndDifficulty(new Observation(New(Quiet, Difficulty.Hard))), "hard");
            Assert.Equal("Back to the title", HudText.EndButton, "the button");

            Game hard = Full(Quiet, Difficulty.Hard);
            Starve(hard.Cells[2]);
            hard.Step(InputFrame.None);
            var h = new Observation(hard);
            Assert.Equal("Cell 3 died.", HudText.EndHeading(h, 3), "a death");
            Assert.Equal("Its neighbours could not hold on without it.", HudText.EndLine(h, 3), "its line");
            Assert.Equal("The colony stopped.", HudText.EndHeading(new Observation(New(Quiet)), 0), "otherwise");
            Assert.Equal("", HudText.EndLine(new Observation(New(Quiet)), 0), "with no line");
        }

        // ---- AC-17: the ending window's layout

        [Test]
        public static void EndingWindowLayout()
        {
            foreach (float[] size in new[] { new[] { 1280f, 720f }, new[] { 1920f, 1080f } })
            {
                float w = size[0], h = size[1];
                string where = w + "×" + h;
                var l = new EndingLayout(w, h);
                foreach (HudRect r in new[] { l.Window, l.Heading, l.Line, l.Time, l.Difficulty, l.Button })
                {
                    Assert.True(r.X >= 0 && r.Y >= 0 && r.Right <= w && r.Bottom <= h, where + ": inside the screen");
                    Assert.True(r.Y >= h * 2f / 3f, where + ": in the lower third");
                }
                foreach (HudRect r in new[] { l.Heading, l.Line, l.Time, l.Difficulty, l.Button })
                    Assert.True(r.X >= l.Window.X && r.Right <= l.Window.Right && r.Y >= l.Window.Y && r.Bottom <= l.Window.Bottom, where + ": inside the window");
                Assert.True(l.Line.Y >= l.Heading.Bottom && l.Time.Y >= l.Line.Bottom && l.Difficulty.Y >= l.Time.Bottom && l.Button.Y >= l.Difficulty.Bottom, where + ": one under the other");
                Assert.True(l.HeadingPx >= 24 * h / 720f && l.BodyPx >= 18 * h / 720f, where + ": heading at least 24 px and body at least 18 px, scaled");
                Assert.True(l.Button.H >= 44 * h / 720f, where + ": the button at least 44 px tall");
                Assert.True(l.Heading.H >= l.HeadingPx * 1.2f && l.Time.H >= l.BodyPx * 1.2f, where + ": the lines hold their text");
            }
        }

        // ---- AC-18: the seam look and the ending camera

        [Test]
        public static void SeamLookMaths()
        {
            Assert.Equal(0, SeamLook.Teeth(0, 12), "no teeth at 0");
            Assert.Equal(12, SeamLook.Teeth(1, 12), "all at 1");
            Assert.Equal(5, SeamLook.Teeth(0.45, 12), "floor(0.45 × 12)");
            Assert.Equal(6, SeamLook.Teeth(0.5, 12), "floor(0.5 × 12)");
            Assert.Equal(32, SeamLook.Teeth(1.5, 32), "never more than seamTeeth");
            Assert.Equal("0 11 1 10 2 9 3 8 4 7 5 6", string.Join(" ", Enumerable.Range(0, 12).Select(k => SeamLook.Slot(k, 12))), "from both ends towards the middle");
            Assert.Equal("0 4 1 3 2", string.Join(" ", Enumerable.Range(0, 5).Select(k => SeamLook.Slot(k, 5))), "an odd count ends in the middle");
            float length = 2f;
            Assert.True(Math.Abs(SeamLook.Offset(0, 4, length) + 0.75f) < 1e-5f && Math.Abs(SeamLook.Offset(3, 4, length) - 0.75f) < 1e-5f, "slots spread along the seam around its middle");
            Assert.True(Math.Abs(SeamLook.Press(0.5, 0.25f) - 0.125f) < 1e-6f, "press = fraction × seamPress");
            Assert.True(SeamLook.Press(0, 0.25f) == 0f && Math.Abs(SeamLook.Press(1, 0.25f) - 0.25f) < 1e-6f, "from 0 to seamPress");
            Assert.True(Math.Abs(SeamLook.Plane(4.125f, 0.25f) - 4f) < 1e-5f, "each cell gives half the press");
            Assert.True(SeamLook.Length(4.125f, 0.25f) > 1.5f, "the teeth run along the flat stretch");

            var places = new ColonyPlaces(4.125f);
            Game g = Full(Quiet);
            Vec3 t = EndCamera.Target(places, new Observation(g));
            Vec3 mid = (places.Centre(A) + places.Centre(B) + places.Centre(C) + places.Centre(D)) / 4;
            Assert.True(Math.Abs(t.X - mid.X) < 1e-5f && Math.Abs(t.Z - mid.Z) < 1e-5f, "the centre of the four places");
            Game two = New(Quiet + "goalCells = 2\n");
            Vec3 one = EndCamera.Target(places, new Observation(two));
            Assert.True(Math.Abs(one.X - places.Centre(A).X) < 1e-5f && Math.Abs(one.Z - places.Centre(A).Z) < 1e-5f, "a lone cell's centre");
        }

        // ---- AC-19: colony.txt's new keys

        [Test]
        public static void FinaleLookKeysLoad()
        {
            string path = Path.Combine(TestRunner.Root, "unity", "Assets", "StreamingAssets", "data", ColonyData.File);
            ColonyData real = ColonyData.Parse(File.ReadAllText(path)), start = ColonyData.Fallback();
            foreach (ColonyData d in new[] { real, start })
            {
                Assert.Equal(12, d.SeamTeeth, "seamTeeth");
                Assert.Equal(0.25f, d.SeamPress, "seamPress");
                Assert.Equal(11f, d.EndCameraSize, "endCameraSize");
                Assert.Equal(2f, d.EndCameraSeconds, "endCameraSeconds");
                Assert.Equal(1.5f, d.EndWindowDelaySeconds, "endWindowDelaySeconds");
                Assert.Equal(0.8f, d.EndWindowFadeSeconds, "endWindowFadeSeconds");
            }
            Assert.True(ColonyData.WholeTunables.Contains("seamTeeth"), "seamTeeth is whole");
        }
    }
}
