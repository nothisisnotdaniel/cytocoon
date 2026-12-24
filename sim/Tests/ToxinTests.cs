using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Cytocoon.Core;

namespace Cytocoon.Sim.Tests
{
    /// <summary>The rules of toxin spells and the peroxisome (job 070).</summary>
    public static class ToxinTests
    {
        /// <summary>No viruses, a constant outside of 100 % and no spell but the forced ones.</summary>
        const string Quiet = "virusChance = 0\nfoodMin = 100\nfoodMax = 100\noxygenMin = 100\noxygenMax = 100\ntoxinChance = 0\n";
        const int Milli = Game.Milli;

        static Game New(string lines = "", Difficulty d = Difficulty.Normal, ulong seed = 1) { return Fixtures.With(Quiet + lines).NewGame(d, seed); }

        static Tuning TuningOf(Difficulty d, string lines = "") { return Tuning.Parse(Fixtures.TuningText + "\n" + lines + "\n", d); }

        /// <summary>Marks the peroxisome gene as read in a cell, as the nucleus does at the end of the read.</summary>
        static void ReadGene(Cell c, Kind k = Kind.Peroxisome)
        {
            var genes = (bool[])typeof(Cell).GetField("geneRead", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(c);
            genes[(int)k] = true;
        }

        /// <summary>Places a kind at its auto spot in cell 0 outside a step, as the action of a step does; the index.</summary>
        static int Place(Game g, Kind k)
        {
            Cell c = g.Cells[0];
            c.Atp = c.Storage;
            c.Amino = c.Storage;
            int i = c.Act(new InputFrame(k));
            Assert.True(i >= 0, Kinds.Id(k) + " is placed");
            return i;
        }

        /// <summary>Steps until every organelle of cell 0 is built.</summary>
        static void BuildAll(Game g)
        {
            for (int s = 0; s < 2000 && g.Cells[0].Organelles.Any(o => !o.Built); s++) g.Step(InputFrame.None);
            Assert.True(g.Cells[0].Organelles.All(o => o.Built), "everything is built");
        }

        static int Count(Game g, string type) { return g.Events.Count(e => e.Type == type); }

        // ---- spells (AC-2, AC-3)

        /// <summary>AC-2: grace, a roll every toxinCheckFrames, coming then seeping for exactly their steps, events once each in order.</summary>
        [Test]
        public static void SpellPhasesFollowRuleTwo()
        {
            Tuning t = TuningOf(Difficulty.Normal, "toxinChance = 100");
            var spell = new ToxinSpell(t);
            var rng = new Rng(7);
            var events = new List<string>();
            var at = new List<KeyValuePair<int, string>>();
            ToxinPhase last = ToxinPhase.Clear;
            var lengths = new List<KeyValuePair<ToxinPhase, int>>();
            int since = 0;
            for (int step = 0; step < 30000; step++)
            {
                spell.Step(t, rng, events);
                foreach (string e in events) at.Add(new KeyValuePair<int, string>(step, e));
                events.Clear();
                since++;
                if (spell.Phase != last)
                {
                    lengths.Add(new KeyValuePair<ToxinPhase, int>(last, since));
                    last = spell.Phase;
                    since = 0;
                }
            }
            Assert.True(at.Count >= 9, "several spells in 30000 steps, got " + at.Count + " events");
            Assert.Equal(t.ToxinGraceFrames, at[0].Key, "the first roll hits at the end of the grace");
            string[] order = { ToxinSpell.ComingEvent, ToxinSpell.SeepingEvent, ToxinSpell.EndEvent };
            for (int i = 0; i < at.Count; i++) Assert.Equal(order[i % 3], at[i].Value, "event " + i + " in order");
            for (int i = 0; i + 2 < at.Count; i += 3)
            {
                Assert.Equal(t.ToxinWarnFrames, at[i + 1].Key - at[i].Key, "coming lasts toxinWarnFrames, spell " + i / 3);
                Assert.Equal(t.ToxinSpellFrames, at[i + 2].Key - at[i + 1].Key, "seeping lasts toxinSpellFrames, spell " + i / 3);
                if (i + 3 < at.Count) Assert.Equal(t.ToxinCheckFrames, at[i + 3].Key - at[i + 2].Key, "the next roll comes toxinCheckFrames after the end");
            }
            foreach (var l in lengths.Skip(1))
            {
                if (l.Key == ToxinPhase.Coming) Assert.Equal(t.ToxinWarnFrames, l.Value, "steps in coming");
                if (l.Key == ToxinPhase.Seeping) Assert.Equal(t.ToxinSpellFrames, l.Value, "steps in seeping");
            }

            // chance 0: no spell ever, and the random source is drawn only on the roll steps
            Tuning none = TuningOf(Difficulty.Normal, "toxinChance = 0");
            var calm = new ToxinSpell(none);
            var r = new Rng(7);
            for (int step = 0; step < 36000; step++)
            {
                ulong before = r.State;
                calm.Step(none, r, events);
                bool roll = step >= none.ToxinGraceFrames && (step - none.ToxinGraceFrames) % none.ToxinCheckFrames == 0;
                Assert.Equal(roll, r.State != before, "a roll at step " + step + " only on the check steps");
                Assert.Equal(ToxinPhase.Clear, calm.Phase, "always clear");
            }
            Assert.Equal(0, events.Count, "no events at chance 0");
            var forced = new ToxinSpell(none);
            forced.Force(none, events);
            forced.Force(none, events);
            Assert.Equal(1, events.Count, "a forced spell never overlaps another");
        }

        /// <summary>AC-3: the spell state alone for 36000 steps, seeds 1 to 20: easy &lt; normal &lt; hard.</summary>
        [Test]
        public static void SpellsAreRarerOnEasyAndMoreFrequentOnHard()
        {
            var totals = new Dictionary<Difficulty, int>();
            foreach (Difficulty d in new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard })
            {
                Tuning t = TuningOf(d);
                int spells = 0, steps = 0;
                var events = new List<string>();
                for (ulong seed = 1; seed <= 20; seed++)
                {
                    var spell = new ToxinSpell(t);
                    var rng = new Rng(seed);
                    for (int s = 0; s < 36000; s++, steps++)
                    {
                        spell.Step(t, rng, events);
                        spells += events.Count(e => e == ToxinSpell.ComingEvent);
                        events.Clear();
                    }
                }
                Assert.Equal(20 * 36000, steps, d + ": every run lasts all 36000 steps");
                totals[d] = spells;
            }
            Assert.True(totals[Difficulty.Easy] < totals[Difficulty.Normal] && totals[Difficulty.Normal] < totals[Difficulty.Hard],
                "easy " + totals[Difficulty.Easy] + " < normal " + totals[Difficulty.Normal] + " < hard " + totals[Difficulty.Hard]);
            Assert.True(totals[Difficulty.Easy] > 10, "easy still has spells: " + totals[Difficulty.Easy]);
        }

        // ---- toxins in a cell (AC-4 to AC-8)

        /// <summary>AC-4: the seep, the cap, the decay, a daughter at 0 and no crossing of a wall, in a two-cell colony.</summary>
        [Test]
        public static void SeepCapDecayAndNoCrossing()
        {
            Game g = New("toxinDamage = 0");
            Tuning t = g.Tuning;
            Cell a = g.Cells[0];
            a.Divisions++;
            var b = new Cell(g, 2, 1, a);
            g.Cells.Add(b);
            g.Step(InputFrame.None);
            a.Toxins = t.ToxinMax * Milli;
            Assert.Equal(0, b.Toxins, "cell 2 starts clean");
            g.ForceToxinSpell();
            // forced at the end of a step: the step that ends the warning is the first that seeps
            for (int s = 0; s < t.ToxinWarnFrames - 1; s++)
            {
                int wasA = a.Toxins;
                g.Step(InputFrame.None);
                Assert.Equal(Math.Max(0, wasA - t.ToxinDecay), a.Toxins, "cell 1 only decays while the spell is coming, step " + s);
                Assert.Equal(0, b.Toxins, "cell 1's toxins never cross into cell 2, step " + s);
            }
            Assert.Equal(ToxinPhase.Coming, g.Toxins.Phase, "still coming");
            a.Toxins = t.ToxinMax * Milli;
            for (int s = 0; s < t.ToxinSpellFrames; s++)
            {
                int wasA = a.Toxins, wasB = b.Toxins;
                g.Step(InputFrame.None);
                Assert.Equal(Math.Max(0, Math.Min(t.ToxinMax * Milli, wasA + t.ToxinSeep) - t.ToxinDecay), a.Toxins, "cell 1 at the cap, step " + s);
                Assert.Equal(Math.Max(0, Math.Min(t.ToxinMax * Milli, wasB + t.ToxinSeep) - t.ToxinDecay), b.Toxins, "cell 2 gains the seep less the decay, step " + s);
            }
            Assert.Equal(ToxinPhase.Seeping, g.Toxins.Phase, "seeping for exactly toxinSpellFrames steps");
            g.Step(InputFrame.None);
            Assert.Equal(ToxinPhase.Clear, g.Toxins.Phase, "clear again");
            for (int s = 0; s < 6000; s++)
            {
                int wasB = b.Toxins;
                g.Step(InputFrame.None);
                Assert.Equal(Math.Max(0, wasB - t.ToxinDecay), b.Toxins, "decay never below 0, step " + s);
            }
            Assert.Equal(0, a.Toxins + b.Toxins, "both clean");
            a.Toxins = 40 * Milli;
            a.Divisions++;
            var daughter = new Cell(g, 3, 2, a);
            Assert.Equal(0, daughter.Toxins, "a daughter is born with 0 toxins");
            Assert.Equal(0, daughter.SlowCounter, "and no slow counter");
            Assert.Equal(0, a.Setbacks + b.Setbacks, "no setbacks");
        }

        /// <summary>AC-5: one forced spell on every difficulty: clean again, no setback, no death, health falls by the poisoned steps × toxinDamage.</summary>
        [Test]
        public static void OneSpellNeverSetsBackAHealthyCell()
        {
            var loss = new Dictionary<Difficulty, int>();
            foreach (Difficulty d in new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard })
            {
                Game g = New("", d);
                Cell c = g.Cells[0];
                g.ForceToxinSpell();
                int poisoned = 0, lowest = c.Health, steps = 0;
                for (; steps < 20000 && (g.Toxins.Phase != ToxinPhase.Clear || c.Toxins > 0); steps++)
                {
                    c.Atp = c.Storage;   // fed, so it doesn't starve
                    g.Step(InputFrame.None);
                    if (c.Poisoned) poisoned++;
                    lowest = Math.Min(lowest, c.Health);
                    Assert.True(!c.Starving, d + ": fed at step " + steps);
                }
                Assert.Equal(0, c.Toxins, d + ": the toxins return to 0");
                Assert.True(Fixtures.HasEvent(g, "toxin-clean"), d + ": toxin-clean fires");
                Assert.Equal(0, c.Setbacks, d + ": no setback");
                Assert.Equal(Outcome.None, g.End, d + ": no death, the run goes on");
                Assert.Equal(Game.FullHealth - poisoned * g.Tuning.ToxinDamage, lowest, d + ": health falls by the poisoned steps × toxinDamage");
                loss[d] = Game.FullHealth - lowest;
                Assert.Equal(1, Count(g, "toxin-clean"), d + ": toxin-clean once");
                Assert.Equal(poisoned > 0 ? 1 : 0, Count(g, "toxin-harm"), d + ": toxin-harm once per crossing");
                Assert.Equal(1, Count(g, "toxin-slow"), d + ": toxin-slow once per crossing");
            }
            Assert.Equal(0, loss[Difficulty.Easy], "easy never poisons in one spell");
            Assert.True(loss[Difficulty.Normal] >= 300 && loss[Difficulty.Normal] <= 370, "normal loses about 334, got " + loss[Difficulty.Normal]);
            Assert.True(loss[Difficulty.Hard] >= loss[Difficulty.Normal] && loss[Difficulty.Hard] < Game.FullHealth, "hard loses at least normal's and less than all, got " + loss[Difficulty.Hard]);
        }

        /// <summary>AC-6: at a fixed toxin level the mitochondria, ERs and ribosomes skip exactly slow × 10 of 1000 steps; the rest never skips.</summary>
        [Test]
        public static void TheSlowIsExactlyRuleSeven()
        {
            Tuning tuning = TuningOf(Difficulty.Normal);
            foreach (int slow in new[] { 0, 25, tuning.ToxinSlowMax })
            {
                Game g = New(Fixtures.Instant);
                Tuning t = g.Tuning;
                Cell c = g.Cells[0];
                ReadGene(c);
                int p = Place(g, Kind.Peroxisome);
                Fixtures.Stocked(g);
                int whole = t.ToxinSlowFrom + (slow + t.ToxinSlowPerToxin - 1) / t.ToxinSlowPerToxin;
                Assert.Equal(slow, Cell.SlowAt(t, whole), "the slow at " + whole + " toxins");
                int mito = 0, er = 0, ribo = 0, nucleus = 0, imports = 0, peroxisome = 0;
                c.SlowCounter = 0;
                for (int s = 0; s < 1000; s++)
                {
                    c.Toxins = whole * Milli;
                    c.Health = Game.FullHealth;
                    c.Atp = 0;
                    c.Lipids = 0;
                    c.Proteins = 0;
                    c.Glucose = 0;
                    c.Oxygen = c.Storage;
                    c.Nucleotides = c.Storage;
                    c.DnaCopied = 0;
                    var before = c.Organelles.ToList();
                    g.Step(InputFrame.None);
                    for (int i = 0; i < c.Organelles.Count; i++)
                    {
                        Organelle o = c.Organelles[i], was = before[i];
                        if (o.Kind == Kind.Mitochondrion && o.StockGlucose < was.StockGlucose) mito++;
                        if (o.Kind == Kind.Er && o.StockGlucose < was.StockGlucose) er++;
                        if (o.Kind == Kind.Ribosome && o.StockAmino < was.StockAmino) ribo++;
                    }
                    if (c.DnaCopied > 0) nucleus++;
                    if (c.Glucose > 0) imports++;
                    if (c.Toxins == whole * Milli - t.PeroxisomeToxin - t.ToxinDecay && c.Organelles[p].Broken == t.PeroxisomeToxin) peroxisome++;
                }
                int skipped = slow * 10;
                foreach (var m in new[] { Tuple.Create("mitochondria", mito, c.Built(Kind.Mitochondrion)), Tuple.Create("ERs", er, c.Built(Kind.Er)), Tuple.Create("ribosomes", ribo, c.Built(Kind.Ribosome)) })
                    Assert.True(Math.Abs(1000 - m.Item2 - skipped) <= 1, "slow " + slow + ": the " + m.Item1 + " skip " + (1000 - m.Item2) + " steps, rule 7 says " + skipped);
                Assert.Equal(1000, nucleus, "slow " + slow + ": the nucleus never skips");
                Assert.Equal(1000, imports, "slow " + slow + ": the imports never skip");
                Assert.Equal(1000, peroxisome, "slow " + slow + ": the peroxisome never skips");
            }
        }

        /// <summary>AC-7: the health step below, at and above toxinHarmFrom, starving and not.</summary>
        [Test]
        public static void PoisonedFollowsRuleEight()
        {
            Tuning t = TuningOf(Difficulty.Normal);
            int below = t.ToxinHarmFrom * Milli - 1, at = t.ToxinHarmFrom * Milli, above = (t.ToxinHarmFrom + 7) * Milli;
            foreach (bool starving in new[] { false, true })
                foreach (int level in new[] { below, at, above })
                {
                    Game g = Fixtures.Stocked(New());
                    Cell c = g.Cells[0];
                    c.Health = 500;
                    c.Toxins = level + t.ToxinDecay;   // what is left after this step's decay
                    if (starving)
                    {
                        c.Atp = 0;
                        for (int i = 0; i < c.Organelles.Count; i++)
                        {
                            Organelle o = c.Organelles[i];
                            o.StockGlucose = 0;
                            c.Organelles[i] = o;
                        }
                    }
                    else c.Atp = c.Storage / 2;
                    g.Step(InputFrame.None);
                    string what = (starving ? "starving" : "fed") + " at " + level + " milli-toxins";
                    Assert.Equal(level, c.Toxins, what + ": the decay");
                    Assert.Equal(starving, c.Starving, what + ": starving");
                    bool poisoned = level >= t.ToxinHarmFrom * Milli;
                    Assert.Equal(poisoned, c.Poisoned, what + ": poisoned");
                    int loss = (starving ? t.StarveDamage : 0) + (poisoned ? t.ToxinDamage : 0);
                    Assert.Equal(loss > 0 ? 500 - loss : 500 + t.Heal, c.Health, what + ": the health step");
                }
        }

        /// <summary>AC-8: health 0 while poisoned: a setback spares the peroxisome and clears the toxins (easy, normal), death on hard.</summary>
        [Test]
        public static void HealthZeroWhilePoisoned()
        {
            foreach (Difficulty d in new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard })
                foreach (bool another in new[] { true, false })
                {
                    Game g = New(Fixtures.Instant, d);
                    Tuning t = g.Tuning;
                    Cell c = g.Cells[0];
                    ReadGene(c);
                    if (another) Place(g, Kind.Mitochondrion);
                    Place(g, Kind.Peroxisome);
                    Fixtures.Stocked(g);
                    int mitos = c.Count(Kind.Mitochondrion);
                    c.Atp = c.Storage;
                    c.Health = t.ToxinDamage;
                    c.Toxins = (t.ToxinHarmFrom + 20) * Milli;
                    c.SlowCounter = 50;
                    c.Oxygen = 0;   // the peroxisome can't help in this step
                    g.Step(InputFrame.None);
                    string what = d + (another ? ", a mitochondrion and then a peroxisome" : ", only a peroxisome");
                    if (d == Difficulty.Hard)
                    {
                        Assert.Equal(Outcome.Fail, g.End, what + ": the run ends fail");
                        Assert.True(Fixtures.HasEvent(g, "death"), what + ": death");
                        continue;
                    }
                    Assert.Equal(Outcome.None, g.End, what + ": the run goes on");
                    Assert.Equal(1, c.Setbacks, what + ": one setback");
                    Assert.Equal(0, c.Toxins, what + ": the toxins are cleared");
                    Assert.Equal(0, c.SlowCounter, what + ": the slow counter is cleared");
                    Assert.True(Fixtures.HasEvent(g, "toxin-clean"), what + ": toxin-clean fires");
                    GameEvent setback = g.Events.Last(e => e.Type == "setback");
                    if (another)
                    {
                        Assert.Equal("mitochondrion broke down", setback.Text, what);
                        Assert.Equal(1, c.Count(Kind.Peroxisome), what + ": the peroxisome stays");
                        Assert.Equal(mitos - 1, c.Count(Kind.Mitochondrion), what + ": the mitochondrion goes");
                    }
                    else
                    {
                        Assert.Equal("peroxisome broke down", setback.Text, what);
                        Assert.Equal(0, c.Count(Kind.Peroxisome), what + ": the peroxisome goes when it is the only non-starter");
                    }
                }

            // hard kills through toxins: no peroxisome, 300 health, fed, one forced spell (heal 0 so it can't heal up during the warning)
            Game h = New("heal = 0", Difficulty.Hard);
            Cell cell = h.Cells[0];
            cell.Health = 300;
            h.ForceToxinSpell();
            for (int s = 0; s < 10000 && h.End == Outcome.None; s++)
            {
                cell.Atp = cell.Storage;
                h.Step(InputFrame.None);
            }
            Assert.Equal(Outcome.Fail, h.End, "hard: the cell at 300 health dies in the spell");
            Assert.True(Fixtures.HasEvent(h, "death"), "hard: death");
            Assert.True(h.Frame < h.Tuning.ToxinWarnFrames + h.Tuning.ToxinSpellFrames + 1000, "it dies during the spell, at step " + h.Frame);
        }

        // ---- the peroxisome (AC-9 to AC-11)

        /// <summary>AC-9: locked before its gene, the gene by code 14, the costs, and a daughter born after the read.</summary>
        [Test]
        public static void PeroxisomeGeneAndBuild()
        {
            Game a = New(), b = New();
            Cell c = a.Cells[0];
            Assert.True(!c.Unlocked(Kind.Peroxisome), "the peroxisome starts locked");
            Assert.True(Kinds.HasGene(Kind.Peroxisome), "it has a gene");
            foreach (InputFrame f in new[] { InputFrame.Unpack(13), InputFrame.PlaceAt(Kind.Peroxisome, 0, 60) })
            {
                a.Step(f);
                b.Step(InputFrame.None);
                GameEvent blocked = a.Events.Last();
                Assert.Equal("place-blocked", blocked.Type, "a locked build is refused");
                Assert.Equal("peroxisome locked", blocked.Text, "with the reason");
                Assert.Equal(b.Checksum(), a.Checksum(), "nothing paid, nothing changed");
            }
            Cell early = new Cell(a, 2, 1, c);
            a.Step(InputFrame.Unpack(14));
            Assert.Equal(Kind.Peroxisome, c.Reading, "code 14 starts the peroxisome gene");
            int steps = 0;
            while (!c.Unlocked(Kind.Peroxisome) && steps++ < 40000) a.Step(InputFrame.None);
            GameEvent gene = a.Events.Last(e => e.Type == "gene");
            Assert.Equal("peroxisome unlocked", gene.Text, "the gene event");
            Assert.True(!early.Unlocked(Kind.Peroxisome), "a daughter born before the read stays locked");
            c.Atp = c.Storage;
            c.Amino = c.Storage;
            int atp = c.Atp, amino = c.Amino;
            Assert.True(c.Act(new InputFrame(Kind.Peroxisome)) >= 0, "now it builds");
            Assert.Equal(a.Tuning.CostAtp[(int)Kind.Peroxisome] * Milli, atp - c.Atp, "pays peroxisomeAtp");
            Assert.Equal(a.Tuning.CostAmino[(int)Kind.Peroxisome] * Milli, amino - c.Amino, "pays peroxisomeAmino");
            Assert.Equal(40, a.Tuning.CostAtp[(int)Kind.Peroxisome], "peroxisomeAtp from tuning.txt");
            c.Divisions++;
            var late = new Cell(a, 3, 2, c);
            Assert.True(late.Unlocked(Kind.Peroxisome), "a daughter born after the read inherits the gene");
            Assert.True(late.CheckAuto(Kind.Peroxisome).Reason != "locked", "and can build it at once");
            Assert.True(a.Cells[0].CheckAuto(Kind.Peroxisome).Reason != "locked", "the mother too");
        }

        /// <summary>The toxins and oxygen rule 13 leaves after the peroxisomes of one step, in list order.</summary>
        static void Expected(Tuning t, int peroxisomes, ref int toxins, ref int oxygen)
        {
            for (int i = 0; i < peroxisomes; i++)
            {
                int broken = (int)Math.Min(Math.Min(t.PeroxisomeToxin, toxins), (long)oxygen * t.PeroxisomeToxin / t.PeroxisomeOxygen);
                if (toxins <= 0 || oxygen <= 0) broken = 0;
                toxins -= broken;
                oxygen -= (int)(((long)broken * t.PeroxisomeOxygen + t.PeroxisomeToxin - 1) / t.PeroxisomeToxin);
            }
        }

        /// <summary>AC-10: one and two peroxisomes at full, short and empty oxygen, toxins below the rate, and one under construction.</summary>
        [Test]
        public static void PeroxisomeWorksAsRuleThirteen()
        {
            const string NoInflow = "oxygenMin = 0\noxygenMax = 0\n";
            foreach (int count in new[] { 1, 2 })
                foreach (int oxygen in new[] { 100000, 30, 7, 0 })
                    foreach (int toxins in new[] { 30000, 50, 0 })
                    {
                        Game g = New(Fixtures.Instant + NoInflow);
                        Tuning t = g.Tuning;
                        Cell c = g.Cells[0];
                        ReadGene(c);
                        for (int i = 0; i < count; i++) Place(g, Kind.Peroxisome);
                        g.Step(InputFrame.None);
                        Fixtures.Stocked(g);
                        c.Atp = c.Storage;   // the mitochondria rest at a full store, so they use no oxygen
                        c.Toxins = toxins;
                        c.Oxygen = oxygen;
                        int wantToxins = toxins, wantOxygen = oxygen;
                        Expected(t, count, ref wantToxins, ref wantOxygen);
                        wantToxins = Math.Max(0, wantToxins - t.ToxinDecay);
                        g.Step(InputFrame.None);
                        string what = count + " peroxisomes, " + oxygen + " milli-oxygen, " + toxins + " milli-toxins";
                        Assert.Equal(wantToxins, c.Toxins, what + ": toxins");
                        Assert.Equal(Math.Min(wantOxygen, c.Storage), c.Oxygen, what + ": oxygen");
                        Assert.True(c.Oxygen >= 0, what + ": oxygen never below 0");
                        if (toxins == 0 || oxygen == 0) Assert.Equal(oxygen == 0 ? 0 : Math.Min(oxygen, c.Storage), c.Oxygen, what + ": nothing used");
                    }

            // the mitochondria take the oxygen first
            Game m = New(Fixtures.Instant + NoInflow);
            Cell mc = m.Cells[0];
            ReadGene(mc);
            Place(m, Kind.Peroxisome);
            m.Step(InputFrame.None);
            Fixtures.Stocked(m);
            mc.Atp = 0;
            mc.Oxygen = m.Tuning.MitoOxygen * mc.Built(Kind.Mitochondrion);
            mc.Toxins = 10000;
            m.Step(InputFrame.None);
            Assert.Equal(10000 - m.Tuning.ToxinDecay, mc.Toxins, "the mitochondria used the oxygen before the peroxisome");

            // one under construction does nothing
            Game u = New(NoInflow);
            Cell uc = u.Cells[0];
            ReadGene(uc);
            Place(u, Kind.Peroxisome);
            u.Step(InputFrame.None);
            Fixtures.Stocked(u);
            uc.Atp = uc.Storage;
            uc.Toxins = 10000;
            uc.Oxygen = 5000;
            u.Step(InputFrame.None);
            Assert.Equal(10000 - u.Tuning.ToxinDecay, uc.Toxins, "under construction it breaks nothing down");
            Assert.Equal(5000, uc.Oxygen, "and uses no oxygen");
        }

        /// <summary>AC-11: in a forced normal spell one peroxisome keeps the cell at or below toxinSlowFrom; without it the slow reaches 40 %.</summary>
        [Test]
        public static void APeroxisomePaysOff()
        {
            foreach (bool with in new[] { true, false })
            {
                Game g = New(Fixtures.Instant);
                Cell c = g.Cells[0];
                if (with)
                {
                    ReadGene(c);
                    Place(g, Kind.Peroxisome);
                }
                g.ForceToxinSpell();
                int most = 0, slow = 0;
                for (int s = 0; s < g.Tuning.ToxinWarnFrames + g.Tuning.ToxinSpellFrames + 10; s++)
                {
                    g.Step(InputFrame.None);
                    most = Math.Max(most, c.WholeToxins);
                    slow = Math.Max(slow, c.Slow);
                }
                if (with) Assert.True(most <= g.Tuning.ToxinSlowFrom, "with a peroxisome the cell holds at most " + most + " toxins");
                else Assert.True(slow >= 40, "without one the slow reaches " + slow + " %");
            }
        }

        // ---- inputs and the checksum (AC-12, AC-13)

        /// <summary>AC-12: codes 13 and 14 and place kind 7 survive packing for every cell; every replay file still parses.</summary>
        [Test]
        public static void PeroxisomeInputsPack()
        {
            for (int cell = 0; cell < Places.Count; cell++)
            {
                ulong high = (ulong)cell << InputFrame.CellShift;
                InputFrame build = new InputFrame(Kind.Peroxisome).In(cell), gene = InputFrame.PickGene(Kind.Peroxisome).In(cell), place = InputFrame.PlaceAt(Kind.Peroxisome, -120, 75).In(cell);
                Assert.Equal(13UL | high, build.Pack(), "code 13 in cell " + cell);
                Assert.Equal(14UL | high, gene.Pack(), "code 14 in cell " + cell);
                Assert.Equal(7UL, place.Pack() >> 8 & 0xFF, "place kind 7 in cell " + cell);
                foreach (InputFrame f in new[] { build, gene, place })
                {
                    InputFrame back = InputFrame.Unpack(f.Pack());
                    Assert.Equal(f.Pack(), back.Pack(), "round trip in cell " + cell);
                    Assert.Equal(cell, back.Cell, "the cell");
                }
                Assert.Equal(Kind.Peroxisome, InputFrame.Unpack(13UL | high).Build, "13 builds the peroxisome");
                Assert.Equal(Kind.Peroxisome, InputFrame.Unpack(14UL | high).Gene, "14 picks its gene");
                InputFrame p = InputFrame.Unpack(place.Pack());
                Assert.True(p.Place == Kind.Peroxisome && p.X == -120 && p.Y == 75, "the place keeps kind and spot");
            }
            for (byte code = 1; code <= 6; code++) Assert.Equal((Kind)code, InputFrame.Unpack(code).Build, "code " + code + " builds as before");
            Assert.True(InputFrame.Unpack(7).Grow, "7 still grows");
            Assert.Throws<FormatException>(() => InputFrame.Unpack(15), "code 15");
            Assert.Throws<FormatException>(() => InputFrame.Unpack(10UL | 8UL << 8 | 32768UL << 16 | 32768UL << 32), "place kind 8");
            string folder = Path.Combine(TestRunner.Root, "playtest", "replays");
            int files = 0;
            foreach (string path in Directory.GetFiles(folder, "*.replay"))
            {
                Replay.Parse(File.ReadAllText(path));
                files++;
            }
            Assert.True(files > 5, "every one of " + files + " replay files parses");
        }

        /// <summary>AC-13: same seed and inputs, same checksum; the phase, toxins, slow counter (with the clock) and the gene change it.</summary>
        [Test]
        public static void ChecksumCoversToxins()
        {
            Func<Game> run = () =>
            {
                Game r = Fixtures.Data.NewGame(Difficulty.Normal, 3);
                r.ForceToxinSpell();
                for (int s = 0; s < 3000; s++) r.Step(s == 0 ? InputFrame.PickGene(Kind.Peroxisome) : InputFrame.None);
                return r;
            };
            Assert.Equal(run().Checksum(), run().Checksum(), "same seed and inputs, same checksum");

            Game a = New(), b = New();
            Assert.Equal(b.Checksum(), a.Checksum(), "the same start");
            a.ForceToxinSpell();
            Assert.True(a.Checksum() != b.Checksum(), "the phase");
            Assert.True(a.StateHash(false).Hex != b.StateHash(false).Hex, "the phase is in the hash without the clock");

            Game c = New();
            string before = c.Checksum(), noClock = c.StateHash(false).Hex;
            c.Cells[0].Toxins += 1;
            Assert.True(c.Checksum() != before && c.StateHash(false).Hex != noClock, "a cell's toxins, always");
            c.Cells[0].Toxins -= 1;
            c.Cells[0].SlowCounter += 1;
            Assert.True(c.Checksum() != before, "the slow counter with the clock");
            Assert.Equal(noClock, c.StateHash(false).Hex, "and not without it");
            c.Cells[0].SlowCounter -= 1;
            ReadGene(c.Cells[0]);
            Assert.True(c.Checksum() != before, "the peroxisome gene");

            Tuning t = TuningOf(Difficulty.Normal);
            var x = new ToxinSpell(t);
            var y = new ToxinSpell(t);
            y.Step(t, new Rng(1), new List<string>());
            Hash hx = Hash.Start(), hy = Hash.Start(), nx = Hash.Start(), ny = Hash.Start();
            x.AddTo(ref hx, true);
            y.AddTo(ref hy, true);
            x.AddTo(ref nx, false);
            y.AddTo(ref ny, false);
            Assert.True(hx.Value != hy.Value, "the roll timer with the clock");
            Assert.Equal(nx.Value, ny.Value, "and not without it");
        }

        // ---- tuning (AC-15)

        /// <summary>AC-15: every new key refuses a value outside its range, with its name in the message.</summary>
        [Test]
        public static void ToxinTuningRefusesBadValues()
        {
            string[] bad =
            {
                "toxinGraceFrames = -1", "toxinGraceFrames = 36001", "toxinCheckFrames = 59", "toxinCheckFrames = 3601",
                "toxinChance = -1", "toxinChance = 101", "toxinWarnFrames = 1801", "toxinSpellFrames = 299", "toxinSpellFrames = 7201",
                "toxinSeep = 201", "toxinDecay = 0", "toxinDecay = 101", "toxinMax = 19", "toxinMax = 401",
                "toxinHarmFrom = 9", "toxinHarmFrom = 101", "toxinSlowFrom = 51", "toxinSlowPerToxin = 0", "toxinSlowPerToxin = 11",
                "toxinSlowMax = 91", "toxinDamage = 11", "toxinDamage = -1", "peroxisomeToxin = 9", "peroxisomeToxin = 301",
                "peroxisomeOxygen = 0", "peroxisomeOxygen = 101", "peroxisomeGene = 4", "peroxisomeGene = 81",
                "peroxisomeAtp = 19", "peroxisomeAmino = 61", "peroxisomeSize = 19", "peroxisomeSize = 61",
            };
            foreach (string line in bad)
            {
                string key = line.Substring(0, line.IndexOf(' '));
                try
                {
                    TuningOf(Difficulty.Normal, line);
                    Assert.True(false, line + " is refused");
                }
                catch (FormatException e)
                {
                    // toxinHarmFrom below toxinSlowFrom is the same refusal as toxinSlowFrom above toxinHarmFrom
                    bool names = e.Message.Contains(key) || key == "toxinHarmFrom" && e.Message.Contains("toxinSlowFrom");
                    Assert.True(names, "'" + e.Message + "' names " + key);
                }
            }
            Assert.Throws<FormatException>(() => TuningOf(Difficulty.Hard, "hard.toxinChance = 101"), "a difficulty override is checked too");
            Tuning ok = TuningOf(Difficulty.Normal, "toxinSlowMax = 90\ntoxinHarmFrom = 10\ntoxinSlowFrom = 10");
            Assert.Equal(90, ok.ToxinSlowMax, "90 is allowed");
            Assert.Equal(10, ok.ToxinHarmFrom, "toxinHarmFrom may equal toxinSlowFrom");
        }

        // ---- greedy bots (AC-20)

        /// <summary>The start state of AC-20: one normal cell, DNA copy full, lysosome gene read, 20 nucleotides, full ATP and amino acids.</summary>
        static Game GreedyStart()
        {
            Game g = Fixtures.With("virusChance = 0\n").NewGame(Difficulty.Normal, 1);
            Cell c = g.Cells[0];
            c.DnaCopied = c.DnaNeeded;
            ReadGene(c, Kind.Lysosome);
            c.Nucleotides = g.Tuning.GeneCost[(int)Kind.Peroxisome] * Milli;
            c.Atp = c.Storage;
            c.Amino = c.Storage;
            Assert.True(c.Organelles.Count < c.Space, "there is free room");
            return g;
        }

        /// <summary>AC-20: greedy picks the peroxisome gene at step 0, with a spell coming or clear, and builds one in time.</summary>
        [Test]
        public static void GreedyLearnsTheDefenceInTime()
        {
            Game g = GreedyStart();
            g.ForceToxinSpell();
            var greedy = new GreedyPolicy();
            Assert.Equal(20, g.Tuning.GeneCost[(int)Kind.Peroxisome], "peroxisomeGene");
            int builtAt = -1;
            for (int s = 0; s < g.Tuning.ToxinWarnFrames + g.Tuning.ToxinSpellFrames && builtAt < 0; s++)
            {
                g.Step(greedy.Decide(new Observation(g)));
                if (s == 0) Assert.Equal(Kind.Peroxisome, g.Cells[0].Reading, "the gene is picked on the first decision");
                if (g.Cells[0].Built(Kind.Peroxisome) > 0) builtAt = s;
            }
            if (builtAt < 0)
            {
                Cell c = g.Cells[0];
                string log = string.Join(" | ", g.Events.Where(e => e.Type != "environment").Take(40).Select(e => e.Frame + " " + e.Type + " " + e.Text));
                Assert.True(false, "no peroxisome by 2400: reading " + c.Reading + ", unlocked " + c.Unlocked(Kind.Peroxisome) + ", atp " + c.Atp + ", amino " + c.Amino + ", organelles " + c.Organelles.Count + "/" + c.Space + ": " + log);
            }
            Assert.True(builtAt <= 2100, "built by about step 1920, got " + builtAt);

            Game clear = GreedyStart();
            Assert.Equal(ToxinPhase.Clear, clear.Toxins.Phase, "no spell yet");
            clear.Step(new GreedyPolicy().Decide(new Observation(clear)));
            Assert.Equal(Kind.Peroxisome, clear.Cells[0].Reading, "an idle nucleus picks the peroxisome gene with no spell too");
        }
    }
}
