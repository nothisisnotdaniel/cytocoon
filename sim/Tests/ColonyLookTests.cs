using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cytocoon.Core;
using Cytocoon.Look;

namespace Cytocoon.Sim.Tests
{
    /// <summary>What the player sees and does with a colony (job 068): status, strip, picking, camera, selection, birth, words.</summary>
    public static class ColonyLookTests
    {
        const string Quiet = "virusChance = 0\nfoodMin = 100\nfoodMax = 100\noxygenMin = 100\noxygenMax = 100\n";

        /// <summary>The wall's outer radius of the shipped membrane.</summary>
        static ColonyPlaces Shipped()
        {
            string text = File.ReadAllText(Path.Combine(TestRunner.Root, "unity", "Assets", "StreamingAssets", "data", MembraneData.File));
            return new ColonyPlaces(MembraneModel.Build(MembraneData.Parse(text), 4f).OuterRadius);
        }

        /// <summary>A colony of n cells in the order A, B, C, D.</summary>
        static Game Colony(int n, string lines = Quiet)
        {
            Game g = Fixtures.With(lines).NewGame(Difficulty.Normal, 1);
            for (int place = 1; place < n; place++)
            {
                Cell mother = place == 3 ? g.At(1) : g.Cells[0];
                mother.Divisions++;
                g.Cells.Add(new Cell(g, g.Cells.Count + 1, place, mother));
            }
            g.Step(InputFrame.None);
            return g;
        }

        /// <summary>Proteins, lipids and the DNA copy of a cell that waits for its division; the waits are worked out by a step.</summary>
        static void Waits(Game g, Cell c, bool lipids, bool dna)
        {
            c.Proteins = g.Tuning.DivideProteins;
            c.Lipids = lipids ? 0 : c.Storage;
            c.DnaCopied = dna ? 0 : c.DnaNeeded;
            g.Step(InputFrame.None);
        }

        // ---- colony.txt

        [Test]
        public static void ColonyDataParsesAndChecksItsRanges()
        {
            string path = Path.Combine(TestRunner.Root, "unity", "Assets", "StreamingAssets", "data", ColonyData.File);
            ColonyData real = ColonyData.Parse(File.ReadAllText(path)), start = ColonyData.Fallback();
            foreach (MitoData.Tunable t in ColonyData.Tunables)
            {
                Assert.True(real.Get(t.Name) >= t.Min && real.Get(t.Name) <= t.Max, t.Name + " is in its range");
                Assert.True(start.Get(t.Name) >= t.Min && start.Get(t.Name) <= t.Max, t.Name + "'s fallback is in its range");
                foreach (float bad in new[] { t.Min - 0.5f, t.Max + 0.5f })
                {
                    var lines = new List<string>();
                    foreach (MitoData.Tunable u in ColonyData.Tunables)
                        lines.Add(u.Name + " = " + (u.Name == t.Name ? bad : start.Get(u.Name)).ToString(System.Globalization.CultureInfo.InvariantCulture));
                    Refused(string.Join("\n", lines), t.Name);
                }
            }
            string ok = string.Join("\n", ColonyData.Tunables.Select(t => t.Name + " = " + start.Get(t.Name).ToString(System.Globalization.CultureInfo.InvariantCulture)));
            Assert.Equal(8, ColonyData.Parse(ok).CrossingMax, "crossingMax");
            Refused(ok.Replace("crossingMax = 8", "crossingMax = 8.5"), "crossingMax");
            Refused(ok.Replace("crossingMax = 8", ""), "crossingMax");
            string after = "line " + (ColonyData.Tunables.Count() + 1);
            Refused(ok + "\ncrossingMax = 8", after);
            Refused(ok + "\nwobble = 1", "wobble");
            Refused(ok.Replace("cameraSize = 8", "cameraSize = wide"), "cameraSize");
            Refused(ok + "\nnonsense", after);
        }

        static void Refused(string text, string names)
        {
            try { ColonyData.Parse(text); }
            catch (FormatException e)
            {
                Assert.True(e.Message.Contains(names), "'" + e.Message + "' names " + names);
                return;
            }
            Assert.True(false, "colony.txt is refused: " + names);
        }

        // ---- status (AC-16)

        /// <summary>AC-16: every row of the strip's table.</summary>
        [Test]
        public static void StatusOfEveryRow()
        {
            var two = new Observation(Colony(2));
            Expect(CellState.Growing, "Growing " + two.ProteinPercent + " %", false, two, "a cell with a division left");
            Expect(CellState.Growing, "Growing " + two.Cell(1).ProteinPercent + " %", false, two.Cell(1), "a young daughter");
            var three = new Observation(Colony(3));
            Expect(CellState.Supplier, "Supplier", false, three.Cell(2), "a finished cell before the goal");
            // job 076: past the goal, a cell glues its seams, then it is glued
            Game full = Colony(4);
            var four = new Observation(full);
            for (int i = 0; i < 4; i++) Expect(CellState.Gluing, "Gluing 0 %", false, four.Cell(i), "gluing cell " + (i + 1));
            full.SetGlue(0, full.SeamNeed);
            full.SetGlue(1, full.SeamNeed * 9 / 10);
            Expect(CellState.Gluing, "Gluing 95 %", false, four.Cell(0), "cell 1 with one seam glued and one at 90 %");
            Expect(CellState.Gluing, "Gluing 50 %", false, four.Cell(1), "cell 2 with one of its two seams glued");
            Expect(CellState.Gluing, "Gluing 45 %", false, four.Cell(2), "cell 3 with one seam at 90 %");
            full.SetGlue(1, full.SeamNeed);
            Expect(CellState.Glued, "Glued", false, four.Cell(0), "cell 1 with both seams glued");
        }

        static void Expect(CellState state, string text, bool trouble, Observation v, string what)
        {
            CellStatus s = CellStatus.Of(v, 50);
            Assert.Equal(state, s.State, what);
            Assert.Equal(text, s.Text, what);
            Assert.Equal(trouble, s.Trouble, what + ": trouble");
            CellStatus sac = new TroubleHold().Update(s, 0.0);
            Assert.Equal(trouble ? state : CellState.None, sac.State, what + ": the trouble sac");
        }

        /// <summary>AC-16: rows that apply together show the first; each one taken away shows the next.</summary>
        [Test]
        public static void StatusIsTheFirstThatApplies()
        {
            Game g = Colony(2, Quiet + "importGlucose = 0\nstartAtp = 0\nstartGlucose = 0\n");
            Cell c = g.Cells[1];
            Observation v = new Observation(g).Cell(1);
            Waits(g, c, true, true);
            c.Health = 499;
            c.Viruses.Add(new Virus());
            Assert.True(v.Starving && v.WaitingForLipids && v.WaitingForDna, "the cell starves and waits for both");
            Expect(CellState.LowHealth, "Low health 49 %", true, v, "everything at once");
            c.Health = 500;
            Expect(CellState.Virus, "Virus inside", true, v, "health at the border is not low");
            c.Viruses.Clear();
            Expect(CellState.Starving, "Starving", true, v, "no virus left");
            c.Starving = false;
            Expect(CellState.NeedsLipids, "Needs lipids", false, v, "fed again");
            c.Health = 1000;
            Waits(g, c, false, true);
            c.Starving = false;
            Expect(CellState.NeedsDna, "Needs DNA copy", false, v, "with lipids");
            c.Proteins = g.Tuning.DivideProteins / 4;
            c.Lipids = 0;
            c.WaitingForLipids = false;   // as after a division
            Expect(CellState.Growing, "Growing 25 %", false, v, "without the proteins it grows");
            c.Health = 100;
            Expect(CellState.LowHealth, "Low health 10 %", true, v, "a growing cell in trouble");
        }

        /// <summary>AC-16: a supplier in trouble shows its trouble.</summary>
        [Test]
        public static void ASupplierInTrouble()
        {
            Game g = Colony(3);
            Observation v = new Observation(g).Cell(2);
            g.Cells[2].Viruses.Add(new Virus());
            Expect(CellState.Virus, "Virus inside", true, v, "virus in a supplier");
            g.Cells[2].Viruses.Clear();
            Expect(CellState.Supplier, "Supplier", false, v, "and without it");
        }

        [Test]
        public static void TroubleSacStaysASecond()
        {
            var hold = new TroubleHold();
            var virus = new CellStatus(CellState.Virus, "Virus inside");
            var hungry = new CellStatus(CellState.Starving, "Starving");
            var fine = new CellStatus(CellState.Supplier, "Supplier");
            Assert.True(!hold.Update(fine, 0.0).Trouble, "no trouble, no sac");
            Assert.Equal(CellState.Virus, hold.Update(virus, 1.0).State, "on at once");
            Assert.Equal(CellState.Virus, hold.Update(fine, 1.1).State, "still there after a blink");
            Assert.Equal(CellState.Virus, hold.Update(fine, 1.9).State, "and up to a second");
            Assert.Equal(CellState.None, hold.Update(fine, 2.0).State, "then gone");
            hold.Update(virus, 5.0);
            Assert.Equal(CellState.Starving, hold.Update(hungry, 5.2).State, "another trouble shows at once");
            hold.Update(hungry, 9.0);
            Assert.Equal(CellState.None, hold.Update(fine, 9.1).State, "a long trouble ends at once");
        }

        /// <summary>No signal rests on colour alone: every state has its own icon shape.</summary>
        [Test]
        public static void StatusIconsDiffer()
        {
            var masks = new List<bool[]>();
            foreach (CellState s in Enum.GetValues(typeof(CellState)))
            {
                if (s == CellState.None) continue;
                bool[] mask = StatusIcons.Mask(s);
                int on = mask.Count(b => b);
                Assert.True(on > 120 && on < 900, s + "'s icon has " + on + " pixels");
                foreach (bool[] other in masks)
                    Assert.True(mask.Zip(other, (a, b) => a != b).Count(d => d) > 120, s + "'s icon differs clearly from every other");
                masks.Add(mask);
            }
        }

        // ---- layout (AC-17)

        /// <summary>Widths of Arial's characters in thousandths of the text size (the HUD's font has the same).</summary>
        static float TextWidth(string text, float px)
        {
            const string letters = "abcdefghijklmnopqrstuvwxyz";
            int[] lower = { 556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556, 556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500 };
            float sum = 0f;
            foreach (char c in text)
            {
                int i = letters.IndexOf(c);
                sum += i >= 0 ? lower[i] : c == ' ' || c == '.' || c == ',' || c == ':' || c == '!' ? 278 : c == '%' ? 889 : char.IsDigit(c) ? 556 : c == 'I' ? 278 : 778;
            }
            return sum * px / 1000f;
        }

        /// <summary>AC-17: the strip with four cells overlaps nothing, holds its longest text, and its text is at least 14 px.</summary>
        [Test]
        public static void StripFitsBesideTheHud()
        {
            foreach (var size in new[] { new[] { 1280f, 720f }, new[] { 1920f, 1080f } })
            {
                var l = new HudLayout(size[0], size[1]);
                string at = size[0] + "x" + size[1] + ": ";
                NucleusLayout n = l.Nucleus(size[0] / 2f, size[1] / 2f);   // the camera looks at the selected cell's nucleus
                var parts = new List<HudRect> { l.Status, l.Grow, l.Pause, l.Speed, l.Track, l.Message, n.Tag, n.Panel };
                parts.AddRange(l.Build);
                Assert.Equal(4, l.Strip.Length, at + "four sacs");
                for (int i = 0; i < 4; i++)
                {
                    HudRect r = l.Strip[i];
                    Assert.True(r.Inside(l.Width, l.Height), at + "sac " + (i + 1) + " is in the window");
                    foreach (HudRect p in parts) Assert.True(!r.Overlaps(p), at + "sac " + (i + 1) + " overlaps no other part");
                    if (i > 0) Assert.True(r.Y >= l.Strip[i - 1].Bottom, at + "in order of number, one under the other");
                    HudRect[] inside = { l.StripNumber[i], l.StripIcon[i], l.StripText[i] };
                    for (int j = 0; j < 3; j++)
                    {
                        Assert.True(inside[j].X >= r.X && inside[j].Right <= r.Right && inside[j].Y >= r.Y && inside[j].Bottom <= r.Bottom, at + "part " + j + " is in its sac");
                        if (j > 0) Assert.True(!inside[j].Overlaps(inside[j - 1]), at + "part " + j + " is clear of the one before");
                    }
                    foreach (string text in new[] { "Low health 89 %", "Virus inside", "Starving", "Needs lipids", "Needs DNA copy", "Growing 100 %", "Supplier" })
                        Assert.True(TextWidth(text, l.FontPx) <= l.StripText[i].W, at + "'" + text + "' fits: " + TextWidth(text, l.FontPx) + " in " + l.StripText[i].W);
                    Assert.True(l.StripText[i].H >= l.FontPx * 1.2f, at + "the text's height fits");
                }
                Assert.True(l.FontPx >= 14, at + "the text is at least 14 px");
            }
        }

        [Test]
        public static void TitleAndMessagesFit()
        {
            Game g = Colony(4);
            Observation v = new Observation(g);
            foreach (var size in new[] { new[] { 1280f, 720f }, new[] { 1920f, 1080f } })
            {
                var l = new HudLayout(size[0], size[1]);
                Assert.True(l.Title.Y >= l.Status.Y && l.Title.Bottom <= l.MoleculeRow[0].Y && l.Title.H >= l.FontPx * 1.2f, "the title line is over the molecules");
                Assert.True(l.Text.Bottom <= l.Status.Bottom, "all lines are in the box");
                Assert.True(TextWidth(HudText.Title(v), l.FontPx) <= l.Title.W, "the gluing line fits");
                Assert.True(TextWidth("Cell 4 was born beside cell 2. Click it or press C.", l.FontPx) <= l.Message.W - 2 * 8 * l.Scale, "the birth message fits");
                Assert.True(TextWidth("Cell 4: Mitochondrion: too close to the mitochondrion", l.FontPx) <= l.Message.W - 2 * 8 * l.Scale, "a refusal fits");
            }
        }

        [Test]
        public static void TroubleSacsKeepClearOfTheHud()
        {
            foreach (var size in new[] { new[] { 1280f, 720f }, new[] { 1920f, 1080f } })
            {
                var l = new HudLayout(size[0], size[1]);
                float w = 210f * l.Scale, h = 36f * l.Scale;
                for (float x = -200f; x <= size[0] + 200f; x += 40f)
                    for (float y = -200f; y <= size[1] + 200f; y += 40f)
                    {
                        HudRect r = l.TroubleSac(x, y, w, h);
                        Assert.True(r.Inside(l.Width, l.Height), "inside the window for " + x + ", " + y);
                        var parts = new List<HudRect> { l.Status, l.Grow, l.Pause, l.Speed, l.Track, l.Message };
                        parts.AddRange(l.Build);
                        parts.AddRange(l.Strip);
                        Assert.True(!parts.Exists(r.Overlaps), "beside every HUD part for " + x + ", " + y);
                    }
                HudRect free = l.TroubleSac(size[0] * 0.6f, size[1] * 0.5f, w, h);
                Assert.Equal(size[1] * 0.5f, free.Bottom, "just above the point when nothing is in the way");
            }
        }

        // ---- picking and camera (AC-18)

        /// <summary>Side by side walls touch: the spacing is twice the outer radius, and diagonal cells don't touch.</summary>
        [Test]
        public static void WallsTouch()
        {
            ColonyPlaces p = Shipped();
            for (int pair = 0; pair < Places.PairCount; pair++)
            {
                Vec3 a = p.Centre(Places.PairFirst(pair)), b = p.Centre(Places.PairSecond(pair));
                Assert.True(Math.Abs((b - a).Length - 2f * p.Outer) < 1e-4f, "pair " + pair + " touches without a gap or an overlap");
                Assert.True(Math.Abs((p.Touch(pair) - a).Length - p.Outer) < 1e-4f && Math.Abs((p.Touch(pair) - b).Length - p.Outer) < 1e-4f, "at the touch point");
            }
            Assert.True((p.Centre(3) - p.Centre(0)).Length > 2f * p.Outer + 1f && (p.Centre(2) - p.Centre(1)).Length > 2f * p.Outer + 1f, "the diagonals are apart");
        }

        /// <summary>AC-18: a press anywhere inside another cell's wall selects it and gives no action, whatever is in the hand.</summary>
        [Test]
        public static void AnotherCellIsOnlySelected()
        {
            Game g = Colony(4);
            var v = new Observation(g);
            ColonyPlaces p = Shipped();
            for (int from = 0; from < 4; from++)
                for (int to = 0; to < 4; to++)
                {
                    if (to == from) continue;
                    Vec3 c = p.Centre(v.Cell(to).Place);
                    var spots = new List<Vec3> { c, c + new Vec3(p.Outer - 0.05f, 0f, 0f), c + new Vec3(0f, 0f, 0.05f - p.Outer) };
                    foreach (Organelle o in v.Cell(to).OrganelleList()) spots.Add(c + new Vec3(o.X / 100f, 0f, o.Y / 100f));
                    foreach (Vec3 s in spots)
                    {
                        var hand = new CellHand();
                        hand.Select(from);
                        hand.Choose(Kind.Ribosome);
                        PointerTarget t = PointerTarget.At(p, v, from, false, s.X, s.Z);
                        Assert.Equal(Over.OtherCell, t.Over, "over cell " + (to + 1) + " from cell " + (from + 1));
                        Assert.True(t.Organelle == 0 && !t.OnTrack, "its organelles and tracks don't react");
                        hand.RightPress(t);
                        Assert.True(hand.Chosen == Kind.None && hand.Selected == from && hand.Queue.Count == 0, "a right click only drops the chosen kind");
                        hand.Choose(Kind.Ribosome);
                        hand.Press(t);
                        Assert.Equal(to, hand.Selected, "a left click selects it");
                        Assert.Equal(0, hand.Queue.Count, "and gives no action");
                        Assert.Equal(0, hand.DragFrom, "and starts no track");
                    }
                }
        }

        /// <summary>AC-18: a HUD part wins over the cell under it.</summary>
        [Test]
        public static void TheHudWins()
        {
            var v = new Observation(Colony(4));
            ColonyPlaces p = Shipped();
            Vec3 c = p.Centre(1);
            PointerTarget t = PointerTarget.At(p, v, 0, true, c.X, c.Z);
            Assert.Equal(Over.Hud, t.Over, "over the HUD");
            var hand = new CellHand();
            hand.Choose(Kind.Er);
            hand.Press(t);
            hand.RightPress(t);
            hand.Release(t);
            Assert.True(hand.Selected == 0 && hand.Chosen == Kind.Er && hand.Queue.Count == 0, "a press on the HUD reaches no cell");
        }

        /// <summary>Inside the selected cell a press works as before, in that cell's own rule units.</summary>
        [Test]
        public static void TheSelectedCellTakesThePress()
        {
            Game g = Colony(2);
            var v = new Observation(g);
            ColonyPlaces p = Shipped();
            Vec3 c = p.Centre(v.Cell(1).Place);
            var hand = new CellHand();
            hand.Select(1);
            hand.Choose(Kind.Ribosome);
            hand.Press(PointerTarget.At(p, v, 1, false, c.X + 1.5f, c.Z - 2f));
            InputFrame f = hand.Queue.Take();
            Assert.True(f.Place == Kind.Ribosome && f.X == 150 && f.Y == -200 && f.Cell == 1, "placed at its own spot: " + f.X + ", " + f.Y + " in cell " + (f.Cell + 1));
            hand.Drop();
            List<Organelle> os = v.Cell(1).OrganelleList().ToList();
            Func<Organelle, PointerTarget> on = o => PointerTarget.At(p, v, 1, false, c.X + o.X / 100f, c.Z + o.Y / 100f);
            hand.Press(on(os[0]));
            hand.Drag();
            hand.Release(on(os[1]));
            f = hand.Queue.Take();
            Assert.True(f.TrackA == os[0].Id && f.TrackB == os[1].Id && f.Cell == 1, "a drag lays a track in it");
            hand.Press(on(os[0]));
            hand.Drag();
            hand.Release(PointerTarget.At(p, v, 1, false, 0f, 0f));
            Assert.Equal(0, hand.Queue.Count, "a drag that ends on another cell lays nothing");
            Assert.Equal(1, hand.Selected, "and doesn't switch");
        }

        /// <summary>AC-18: from every selected cell the centres of all four cells are inside the picture at both sizes, also mid-glide.</summary>
        [Test]
        public static void AllCentresInThePicture()
        {
            var v = new Observation(Colony(4));
            ColonyPlaces p = Shipped();
            foreach (float aspect in new[] { 1280f / 720f, 1920f / 1080f })
                foreach (float cameraSize in new[] { 6.5f, 8f, 12f })
                    for (int from = 0; from < 4; from++)
                        for (int to = 0; to < 4; to++)
                        {
                            var cam = new CameraGlide();
                            Vec3 a = p.Centre(v.Cell(from).Place), b = p.Centre(v.Cell(to).Place);
                            cam.Aim(a.X, a.Z, CameraGlide.SizeFor(p, v, from, aspect, cameraSize));
                            Assert.True(cam.X == a.X && cam.Z == a.Z, "the first aim jumps");
                            cam.Aim(b.X, b.Z, CameraGlide.SizeFor(p, v, to, aspect, cameraSize));
                            for (int step = 0; step <= 10; step++)
                            {
                                for (int i = 0; i < 4; i++)
                                {
                                    Vec3 c = p.Centre(v.Cell(i).Place);
                                    float right, up;
                                    CameraGlide.OnScreen(c.X, c.Z, cam.X, cam.Z, out right, out up);
                                    Assert.True(Math.Abs(up) < cam.Size && Math.Abs(right) < cam.Size * aspect, "cell " + (i + 1) + " from " + (from + 1) + " to " + (to + 1) + " at " + step);
                                }
                                cam.Advance(0.04f, 0.4f);
                            }
                            Assert.True(cam.X == b.X && cam.Z == b.Z && cam.Size >= cameraSize, "the glide ends on the selected cell");
                        }
            Assert.Equal(CameraGlide.OneCell, CameraGlide.SizeFor(p, new Observation(Colony(1)), 0, 16f / 9f, 8f), "one cell keeps today's size");
        }

        [Test]
        public static void CameraJumpsWithZeroSeconds()
        {
            var cam = new CameraGlide();
            cam.Aim(0f, 0f, 6.5f);
            cam.Aim(8f, 0f, 8f);
            cam.Advance(0f, 0f);
            Assert.True(cam.X == 8f && cam.Size == 8f, "at once");
        }

        // ---- selection (AC-19, AC-14, AC-15)

        /// <summary>AC-19: C goes 1, 2, 3, 4, 1 through the cells there are, and does nothing with one cell.</summary>
        [Test]
        public static void NextGoesRoundTheCells()
        {
            var hand = new CellHand();
            Assert.Equal(0, hand.Selected, "a run starts with cell 1");
            hand.Choose(Kind.Er);
            Assert.True(!hand.Next(1) && hand.Selected == 0 && hand.Chosen == Kind.Er, "with one cell nothing happens");
            for (int cells = 2; cells <= 4; cells++)
            {
                hand.Reset();
                for (int i = 1; i <= 2 * cells; i++)
                {
                    Assert.True(hand.Next(cells), "switched");
                    Assert.Equal(i % cells, hand.Selected, cells + " cells, press " + i);
                }
            }
        }

        /// <summary>AC-19: every way of switching drops the chosen kind, the tool and the started track.</summary>
        [Test]
        public static void SwitchingEmptiesTheHand()
        {
            foreach (string way in new[] { "key", "strip", "cell" })
            {
                var hand = new CellHand();
                Action go = () =>
                {
                    int to = (hand.Selected + 1) % 3;
                    if (way == "key") hand.Next(3);
                    else if (way == "strip") hand.Select(to);
                    else hand.Press(new PointerTarget { Over = Over.OtherCell, Cell = to });
                };
                hand.Choose(Kind.Vacuole);
                go();
                Assert.Equal(Kind.None, hand.Chosen, way + ": the chosen kind is dropped");
                hand.ChooseTrack();
                go();
                Assert.True(!hand.TrackTool, way + ": the track tool is dropped");
                hand.Press(new PointerTarget { Over = Over.Floor, Organelle = 7 });
                hand.Drag();
                Assert.True(hand.DragFrom == 7 && hand.Dragging, way + ": a track is started");
                go();
                Assert.True(hand.DragFrom == 0 && !hand.Dragging, way + ": the started track is dropped");
                hand.Release(new PointerTarget { Over = Over.Floor, Organelle = 8 });
                Assert.Equal(0, hand.Queue.Count, way + ": and never laid");
            }
            var same = new CellHand();
            same.Choose(Kind.Er);
            same.Select(0);
            Assert.Equal(Kind.Er, same.Chosen, "selecting the selected cell changes nothing");
        }

        /// <summary>AC-15: an action keeps the cell that was selected when it was given.</summary>
        [Test]
        public static void AnActionKeepsItsCell()
        {
            Game g = Colony(2);
            var hand = new CellHand();
            hand.Select(1);
            hand.Give(InputFrame.GrowMembrane);
            hand.Select(0);
            foreach (Cell c in g.Cells) c.Lipids = c.Storage;
            int one = g.Cells[0].Space, two = g.Cells[1].Space;
            g.Step(hand.Queue.Take());
            Assert.Equal(two + 1, g.Cells[1].Space, "cell 2 grows, for it was selected when G was pressed");
            Assert.Equal(one, g.Cells[0].Space, "cell 1, selected now, doesn't");
        }

        /// <summary>AC-14: selecting cells doesn't change the checksum.</summary>
        [Test]
        public static void SelectingIsViewOnly()
        {
            Game a = Colony(4), b = Colony(4);
            var hand = new CellHand();
            for (int i = 0; i < 300; i++)
            {
                hand.Next(4);
                a.Step(InputFrame.None);
                b.Step(hand.Queue.Take());
                Assert.Equal(a.StateHash(true), b.StateHash(true), "step " + i);
            }
        }

        // ---- birth and crossing

        /// <summary>The halves of a birth meet on the middle plane without a gap, and end as two whole touching circles.</summary>
        [Test]
        public static void BirthIsAClosedFigureEight()
        {
            const float outer = 4.125f, inner = 3.875f, spacing = 8.25f;
            float before = float.MaxValue;
            for (int s = 0; s <= 20; s++)
            {
                float done = s / 20f, d = BirthShape.Separation(done, spacing), shoulder = BirthShape.ShoulderAt(done);
                float neck = BirthShape.Neck(outer, d, shoulder);
                Assert.True(neck <= before + 1e-4f, "the neck only narrows: " + neck + " after " + before);
                before = neck;
                foreach (float r in new[] { inner, outer })
                {
                    float px = 0f, py = 0f;
                    for (int i = 0; i <= 720; i++)
                    {
                        float angle = -MathF.PI + i * MathF.PI / 360f, x, y, nx, ny;
                        BirthShape.Map(r, outer, angle, d, shoulder, out x, out y, out nx, out ny);
                        Assert.True(x <= d / 2f + 1e-3f || done >= 1f, "each cell draws only its own half");
                        Assert.True(Math.Abs(nx * nx + ny * ny - 1f) < 1e-3f, "a unit direction");
                        bool atNeck = Math.Abs(angle) < 0.02f;
                        if (i > 0 && !atNeck) Assert.True((x - px) * (x - px) + (y - py) * (y - py) < 0.09f, "the outline has no jump at " + angle + ", " + done);
                        px = x; py = y;
                        if (done >= 1f) Assert.True(Math.Abs(x - r * MathF.Cos(angle)) < 0.02f && Math.Abs(y - r * MathF.Sin(angle)) < 0.02f, "a whole circle at the end");
                    }
                }
                float mx, my, ax, ay;
                BirthShape.Map(outer, outer, 0.0001f, d, shoulder, out mx, out my, out ax, out ay);
                if (done < 1f && neck > 0f) Assert.True(Math.Abs(my - neck) < 0.02f && Math.Abs(mx - d / 2f) < 0.02f, "the wall reaches the middle plane at the neck");
            }
            Assert.Equal(0f, BirthShape.Neck(outer, spacing, 0f), "and the neck closes");
            float half = BirthShape.Neck(outer, BirthShape.Separation(0.5f, spacing), BirthShape.ShoulderAt(0.5f));
            Assert.True(half < outer * 0.8f && half > 1f, "halfway it is a figure eight, neck " + half);
        }

        [Test]
        public static void BirthLastsDivideSeconds()
        {
            Assert.Equal(0f, BirthShape.Done(0, 2f), "at the birth");
            Assert.Equal(0.5f, BirthShape.Done(60, 2f), "halfway");
            Assert.Equal(1f, BirthShape.Done(120, 2f), "after 2 seconds");
            Assert.Equal(1f, BirthShape.Done(0, 0f), "0 seconds: no pinching picture");
            Assert.True(BirthShape.Inside(0.5f) == 0f && BirthShape.Inside(1f) == 1f, "the organelles grow in over the second half");
        }

        /// <summary>Molecules cross only where something passes, from giver to receiver, and at most crossingMax at once.</summary>
        [Test]
        public static void CrossingFollowsTheSharing()
        {
            Game g = Colony(4, Quiet + "shareRate = 300\n");
            var v = new Observation(g);
            var flow = new CrossingFlow();
            var dots = new CrossingFlow.Dot[24];
            flow.Sample(v);
            for (int p = 0; p < 4; p++)
                foreach (Molecule m in Molecules.All) g.Passed[p * Sharing.Molecules + (int)m] = 0;
            flow = new CrossingFlow();
            flow.Sample(v);
            Assert.Equal(0, flow.Dots(0, 1.0, 8, dots), "nothing passes, nothing crosses");
            Assert.Equal(null, HudText.Passing(v, flow, 0), "and there is no tooltip");
            g.Passed[(int)Molecule.Atp] = 5;
            g.Passed[(int)Molecule.Glucose] = 5;
            flow.Sample(v);
            int n = flow.Dots(0, 1.0, 8, dots);
            Assert.Equal(4, n, "two molecules of each kind");
            for (int i = 0; i < n; i++) Assert.True(dots[i].Forward && dots[i].Share >= 0f && dots[i].Share < 1f && (dots[i].Molecule == Molecule.Atp || dots[i].Molecule == Molecule.Glucose), "of the kinds that pass, from giver to receiver");
            Assert.Equal("Cell 1 gives cell 2 glucose, ATP", HudText.Passing(v, flow, 0), "the tooltip");
            Assert.Equal(0, flow.Dots(1, 1.0, 8, dots), "not at another pair");
            g.Passed[(int)Molecule.Lipids] = -5;
            flow.Sample(v);
            Assert.Equal("Cell 1 gives cell 2 glucose, ATP; cell 2 gives cell 1 lipids", HudText.Passing(v, flow, 0), "both ways");
            foreach (Molecule m in Molecules.All) g.Passed[(int)m] = 5;
            flow.Sample(v);
            for (int max = 1; max <= 24; max++) Assert.True(flow.Dots(0, 1.3, max, dots) <= max, "at most " + max);
            var seen = new HashSet<Molecule>();
            for (int i = 0; i < 60; i++)
            {
                flow.Dots(0, i * 0.25, 1, dots);
                seen.Add(dots[0].Molecule);
            }
            Assert.Equal(6, seen.Count, "with room for one, the kinds take turns");
            foreach (Molecule m in Molecules.All) g.Passed[(int)m] = 0;
            for (int i = 0; i < CrossingFlow.HoldFrames + 1; i++) g.Step(InputFrame.None);
            foreach (Molecule m in Molecules.All) g.Passed[(int)m] = 0;
            var late = new Observation(g);
            flow.Sample(late);
            Assert.Equal(0, flow.Dots(0, 5.0, 8, dots), "soon after the last one it stops");
        }

        // ---- words

        [Test]
        public static void WordsOfTheColony()
        {
            Game g = Colony(2);
            Observation v = new Observation(g);
            Assert.Equal("Cell 2  \u00b7  Cells 2 of 4", HudText.Title(v.Cell(1)), "the status box starts with the cell");
            Assert.Equal("Cell 2 was born beside cell 1. Click it or press C.", HudText.News(v, new GameEvent(1, "divide", "cell 2 born", 1)), "a birth");
            Assert.Equal("Cell 2: a virus got in.", HudText.News(v, new GameEvent(1, "virus", null, 2)), "a virus");
            Assert.Equal("Cell 2: ribosome broke down.", HudText.News(v, new GameEvent(1, "setback", "ribosome broke down", 2)), "a setback");
            Assert.Equal(null, HudText.News(v, new GameEvent(1, "grow", "room 11", 2)), "no message for the player's own action");
            var no = new GameEvent(1, "place-blocked", "mitochondrion wall", 2);
            Assert.Equal("Mitochondrion: too close to the wall", HudText.Refused(v, no, 1), "today's words in the selected cell");
            Assert.Equal("Cell 2: Mitochondrion: too close to the wall", HudText.Refused(v, no, 0), "with the number when it isn't selected");
            Assert.Equal("0:42", HudText.Clock(2510), "a started second counts");
            Assert.Equal("1:00", HudText.Clock(3600), "a minute");
            Assert.Equal("0:00", HudText.Clock(0), "the end");
            Assert.Equal("Cell 2 died.", HudText.EndHeading(v, 2), "the ending names the cell that died");
        }

        [Test]
        public static void WordsOfAFinishedCell()
        {
            Game g = Colony(3);
            Observation v = new Observation(g).Cell(2);
            Assert.True(v.Finished, "cell 3 is finished");
            Assert.Equal("Finished dividing: supplies its neighbours", HudText.Growth(v), "the growth line");
            foreach (string s in new[] { HudText.Dna(v), HudText.Tag(v), HudText.CopyLine(v), HudText.CopyNote(v) })
                Assert.True(!s.Contains("%"), "no copy percentage: " + s);
            Organelle r = v.OrganelleList().First(o => o.Kind == Kind.Ribosome);
            Assert.True(HudText.OrganelleTip(v, r).Contains("rests"), "the ribosome's tooltip says it rests");
            Observation two = new Observation(g).Cell(0);
            Assert.True(!two.Finished || !HudText.OrganelleTip(two, two.OrganelleList().First()).Contains("%%"), "words are whole");
        }

        [Test]
        public static void MessagesWaitTheirTurn()
        {
            var m = new MessageLine();
            Assert.Equal(null, m.Current(0), "nothing");
            m.Tell("a");
            m.Tell("b");
            m.Tell("b");
            Assert.Equal("a", m.Current(1.0), "the first");
            Assert.Equal("a", m.Current(3.9), "for three seconds");
            Assert.Equal("b", m.Current(4.0), "then the next");
            m.Answer("no", 5.0);
            Assert.Equal("no", m.Current(5.0), "an answer comes at once");
            Assert.Equal("b", m.Current(8.0), "and what it cut comes back");
            Assert.Equal(null, m.Current(11.0), "each only once");
            for (int i = 0; i < 9; i++) m.Tell("news " + i);
            int shown = 0;
            for (double t = 12; t < 60; t += 3) if (m.Current(t) != null) shown++;
            Assert.Equal(MessageLine.MostWaiting, shown, "old news is dropped");
        }

        /// <summary>A placement waiting for another cell doesn't take a spot in this one.</summary>
        [Test]
        public static void WaitingPlacementsCountInTheirCell()
        {
            Game g = Colony(2);
            foreach (Cell c in g.Cells) { c.Atp = c.Storage; c.Amino = c.Storage; }
            Observation v = new Observation(g);
            PlaceResult free = v.AutoCheck(Kind.Mitochondrion);
            InputFrame w = InputFrame.PlaceAt(Kind.Mitochondrion, free.X, free.Y);
            Assert.True(Pick.Preview(v, Kind.Mitochondrion, free.X, free.Y, new[] { w.In(1) }).Allowed, "waiting in cell 2");
            Assert.Equal("crowded", Pick.Preview(v, Kind.Mitochondrion, free.X, free.Y, new[] { w }).Reason, "waiting in cell 1");
        }
    }
}
