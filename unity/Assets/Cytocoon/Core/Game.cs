using System;
using System.Collections.Generic;

namespace Cytocoon.Core
{
    /// <summary>
    /// The rules of Cytocoon: a colony that grows from one cell to <see cref="Tuning.GoalCells"/> (job 068). Pure C#, no
    /// engine, no clock, no floats: everything is whole numbers stepped by <see cref="Step"/>, one fixed update of
    /// 1/60 s. The only randomness is <see cref="Random"/>. Each step runs the one input in the cell it names, the
    /// environment and the toxin spell (job 070), every cell in order of birth (<see cref="Cell"/>), the divisions, the sharing through touching
    /// walls (<see cref="Sharing"/>) and the goal check. Once the last cell is born (event "goal") the ribosomes of
    /// every cell glue the touching walls (job 076): the run is complete when every seam is glued (event "organism"). The rules don't know which cell the player
    /// has selected: that belongs to the view.
    /// </summary>
    public sealed class Game
    {
        public const int StepsPerSecond = 60;
        public const int FullHealth = 1000;
        public const int Milli = 1000;

        public readonly Tuning Tuning;
        public readonly ulong Seed;
        public readonly Rng Random;
        public readonly List<GameEvent> Events = new List<GameEvent>();

        /// <summary>Fixed steps simulated so far.</summary>
        public int Frame { get; private set; }
        public Outcome End { get; private set; }

        /// <summary>The cells in order of birth: cell n is at index n - 1.</summary>
        public readonly List<Cell> Cells = new List<Cell>();

        /// <summary>1 once a cell died, which ends the run (hard).</summary>
        public int Deaths { get; private set; }
        /// <summary>True from the "goal" event (the birth of the last cell) on.</summary>
        public bool GoalReached { get; private set; }

        /// <summary>
        /// The glue of each touching pair in pair order (<see cref="Places"/>), milli-adhesion proteins from 0 to
        /// glueSeam × 1000 (job 076). Only a seam, a pair whose two places both hold a cell, ever gets glue.
        /// </summary>
        readonly int[] glue = new int[Places.PairCount];

        /// <summary>The outside of every cell, in percent of the normal supply.</summary>
        public int Food { get; private set; }
        public int OxygenOutside { get; private set; }

        /// <summary>The colony's toxin spell (job 070): clear, coming or seeping, shared by every cell.</summary>
        public readonly ToxinSpell Toxins;
        readonly List<string> spellEvents = new List<string>(2);

        /// <summary>
        /// What passed across each touching pair in the last step, in milli-molecules, indexed pair × 6 + molecule in HUD
        /// order: above 0 from the pair's first place to its second, below 0 the other way. For the view; no rule reads it.
        /// </summary>
        public readonly int[] Passed = new int[Places.PairCount * Sharing.Molecules];

        int nextId = 1;
        int nextShipment = 1;
        int envTimer;
        /// <summary>One bit per pair, direction and molecule that has crossed in this run: the first crossing emits "share".</summary>
        ulong shared;

        public Game(Tuning tuning, ulong seed)
        {
            Tuning = tuning;
            Seed = seed;
            Random = new Rng(seed);
            Toxins = new ToxinSpell(tuning);
            Cells.Add(new Cell(this, 1, Places.First, null));
            NewEnvironment();
            Emit("start");
        }

        /// <summary>True once the colony has all its cells: no cell divides any more.</summary>
        public bool Full { get { return Cells.Count >= Tuning.GoalCells; } }

        /// <summary>True from the step after "goal" until the run ends: the ribosomes of a full colony make adhesion proteins.</summary>
        public bool Gluing { get { return GoalReached && End == Outcome.None; } }

        /// <summary>Milli-adhesion proteins one seam needs.</summary>
        public int SeamNeed { get { return Tuning.GlueSeam * Milli; } }

        /// <summary>True when both places of a pair hold a cell.</summary>
        public bool IsSeam(int pair) { return At(Places.PairFirst(pair)) != null && At(Places.PairSecond(pair)) != null; }

        /// <summary>The glue of a pair, in milli-adhesion proteins.</summary>
        public int Glue(int pair) { return glue[pair]; }

        /// <summary>True when a seam's glue has reached <see cref="SeamNeed"/>.</summary>
        public bool SeamGlued(int pair) { return IsSeam(pair) && glue[pair] >= SeamNeed; }

        /// <summary>The seams of the colony.</summary>
        public int Seams
        {
            get
            {
                int n = 0;
                for (int pair = 0; pair < Places.PairCount; pair++) if (IsSeam(pair)) n++;
                return n;
            }
        }

        /// <summary>The glued seams of the colony.</summary>
        public int SeamsGlued
        {
            get
            {
                int n = 0;
                for (int pair = 0; pair < Places.PairCount; pair++) if (SeamGlued(pair)) n++;
                return n;
            }
        }

        /// <summary>The glue of all seams together.</summary>
        public long TotalGlue
        {
            get
            {
                long n = 0;
                for (int pair = 0; pair < Places.PairCount; pair++) n += glue[pair];
                return n;
            }
        }

        /// <summary>True when a pair touches this place.</summary>
        public static bool PairHas(int pair, int place) { return Places.PairFirst(pair) == place || Places.PairSecond(pair) == place; }

        /// <summary>
        /// The target of a gluing ribosome at a place (rule 4): its unglued seam with the least glue, ties to the lower
        /// pair index; -1 when its seams are all glued.
        /// </summary>
        public int GlueTarget(int place)
        {
            int best = -1;
            for (int pair = 0; pair < Places.PairCount; pair++)
            {
                if (!PairHas(pair, place) || !IsSeam(pair) || glue[pair] >= SeamNeed) continue;
                if (best < 0 || glue[pair] < glue[best]) best = pair;
            }
            return best;
        }

        /// <summary>Adds glue to a seam, never above <see cref="SeamNeed"/>; the addition that glues it emits "seam".</summary>
        internal void AddGlue(int pair, int amount)
        {
            if (glue[pair] >= SeamNeed) return;
            glue[pair] = Math.Min(SeamNeed, glue[pair] + amount);
            if (glue[pair] < SeamNeed) return;
            int a = At(Places.PairFirst(pair)).Number, b = At(Places.PairSecond(pair)).Number;
            Emit("seam", "cell " + Math.Min(a, b) + " and cell " + Math.Max(a, b));
        }

        /// <summary>
        /// Sets a seam's glue: for tests and bot start states only (job 076), like <see cref="ForceToxinSpell"/>. It
        /// emits nothing and never ends the run by itself.
        /// </summary>
        public void SetGlue(int pair, int amount) { glue[pair] = Math.Max(0, Math.Min(SeamNeed, amount)); }

        /// <summary>The cell at a place of the square, or null.</summary>
        public Cell At(int place)
        {
            foreach (Cell c in Cells) if (c.Place == place) return c;
            return null;
        }

        /// <summary>Divisions in the whole colony.</summary>
        public int Divisions { get { return Cells.Count - 1; } }

        /// <summary>Setbacks in the whole colony (easy and normal).</summary>
        public int Setbacks
        {
            get
            {
                int n = 0;
                foreach (Cell c in Cells) n += c.Setbacks;
                return n;
            }
        }

        /// <summary>
        /// Share of the goal reached (job 076, rule 8): cells born plus the furthest protein stock of a cell that can
        /// still divide, then the gluing as one more step the size of a division. 1 only when the run is complete.
        /// </summary>
        public double Progress
        {
            get
            {
                if (End == Outcome.Complete) return 1.0;
                double p;
                if (Full)
                {
                    long need = (long)Seams * SeamNeed;
                    p = (Tuning.GoalCells - 1 + (need > 0 ? (double)TotalGlue / need : 0)) / Tuning.GoalCells;
                }
                else
                {
                    int most = 0;
                    foreach (Cell c in Cells) if (!c.Finished) most = Math.Max(most, c.Proteins);
                    p = (Cells.Count - 1 + (double)most / Tuning.DivideProteins) / Tuning.GoalCells;
                }
                return Math.Min(0.99, p);
            }
        }

        /// <summary>A whole number that changes with progress; the softlock check watches it.</summary>
        public long ProgressKey
        {
            get
            {
                long key = (long)(Cells.Count - 1) * Tuning.GoalCells * Tuning.DivideProteins;
                foreach (Cell c in Cells) key += c.Proteins;
                return key + TotalGlue;
            }
        }

        /// <summary>Adds an event; cell is the number of the cell it is about, 0 for one of the whole colony.</summary>
        public void Emit(string type, string text = null, int cell = 0) { Events.Add(new GameEvent(Frame, type, text, cell)); }

        internal int NewId() { return nextId++; }

        internal int NewShipmentId() { return nextShipment++; }

        /// <summary>A cell died (hard): the run is over.</summary>
        internal void Die()
        {
            Deaths++;
            End = Outcome.Fail;
        }

        /// <summary>One fixed update with one input.</summary>
        public void Step(InputFrame input)
        {
            if (End != Outcome.None) return;
            if (input.Actions > 1) throw new ArgumentException("a step carries one action (build, grow, gene, place or track), not several");
            if (input.Cell < 0 || input.Cell >= Places.Count) throw new ArgumentException("bad cell " + input.Cell);
            Array.Clear(Passed, 0, Passed.Length);
            int placed = -1;
            if (input.Actions == 1)
            {
                if (input.Cell < Cells.Count) placed = Cells[input.Cell].Act(input);
                else Emit(input.IsTrack ? "track-blocked" : input.Build != Kind.None || input.Place != Kind.None ? "place-blocked" : "cell-blocked", "no-cell", input.Cell + 1);
            }

            if (--envTimer <= 0)
            {
                NewEnvironment();
                Emit("environment", "food " + Food + "%, oxygen " + OxygenOutside + "%");
            }
            Toxins.Step(Tuning, Random, spellEvents);
            EmitSpellEvents();

            for (int i = 0; i < Cells.Count && End == Outcome.None; i++) Cells[i].Run(i == input.Cell ? placed : -1);
            if (End == Outcome.None)
            {
                StepDivisions();
                StepSharing();
                StepGoal();
            }
            Frame++;
        }

        void EmitSpellEvents()
        {
            foreach (string e in spellEvents) Emit(e);
            spellEvents.Clear();
        }

        /// <summary>
        /// Starts a toxin spell now (coming), as a hit of the roll does, with its event: for tests and bot start
        /// states only (job 070). Does nothing unless the outside is clear.
        /// </summary>
        public void ForceToxinSpell()
        {
            Toxins.Force(Tuning, spellEvents);
            EmitSpellEvents();
        }

        /// <summary>Every cell that is ready divides, in order of birth, while the colony has room for a cell.</summary>
        void StepDivisions()
        {
            int mothers = Cells.Count;
            for (int i = 0; i < mothers; i++)
            {
                Cell mother = Cells[i];
                if (mother.ReadyToDivide)
                {
                    int place = Places.Daughter(mother.Place, mother.Divisions);
                    mother.PayDivision();
                    var daughter = new Cell(this, Cells.Count + 1, place, mother);
                    Cells.Add(daughter);
                    Emit("divide", "cell " + daughter.Number + " born", mother.Number);
                }
            }
            for (int i = 0; i < mothers; i++) Cells[i].StepWaits();
        }

        /// <summary>Each touching pair once, in a fixed order, for each molecule in HUD order: surplus flows to the emptier cell.</summary>
        internal void StepSharing()
        {
            if (Cells.Count < 2 || Tuning.ShareRate == 0) return;
            for (int pair = 0; pair < Places.PairCount; pair++)
            {
                Cell a = At(Places.PairFirst(pair)), b = At(Places.PairSecond(pair));
                // A cell born in this step starts the next one with exactly its start stores.
                if (a == null || b == null || a.BornFrame == Frame || b.BornFrame == Frame) continue;
                int storageA = a.Storage, storageB = b.Storage;
                for (int i = 0; i < Sharing.Molecules; i++)
                {
                    Molecule m = Molecules.All[i];
                    bool forth = Sharing.Fuller(a.Store(m), storageA, b.Store(m), storageB);
                    Cell giver = forth ? a : b, receiver = forth ? b : a;
                    int amount = Sharing.Amount(giver.Store(m), forth ? storageA : storageB, receiver.Store(m), forth ? storageB : storageA,
                        Tuning.ShareRate, Tuning.ShareKeepPercent, m == Molecule.Lipids && !giver.Finished ? Tuning.DivideLipids * Milli : 0);
                    if (amount == 0) continue;
                    giver.SetStore(m, giver.Store(m) - amount);
                    receiver.SetStore(m, receiver.Store(m) + amount);
                    Passed[pair * Sharing.Molecules + i] = forth ? amount : -amount;
                    ulong bit = 1UL << ((pair * 2 + (forth ? 0 : 1)) * Sharing.Molecules + i);
                    if ((shared & bit) != 0) continue;
                    shared |= bit;
                    Emit("share", "cell " + giver.Number + " to cell " + receiver.Number + ": " + Molecules.Name(m));
                }
            }
        }

        /// <summary>
        /// The last birth emits "goal" and starts the gluing on the next step (job 076, rule 2); the run is complete on
        /// the step its last seam is glued (rule 6).
        /// </summary>
        void StepGoal()
        {
            if (!GoalReached)
            {
                if (!Full) return;
                GoalReached = true;
                Emit("goal", (Tuning.GoalCells == 2 ? "two" : Tuning.GoalCells == 3 ? "three" : "four") + " cells");
                return;
            }
            if (SeamsGlued < Seams) return;
            End = Outcome.Complete;
            Emit("organism", "the first multicellular organism");
        }

        void NewEnvironment()
        {
            Food = Tuning.FoodMin + Random.Range(Tuning.FoodMax - Tuning.FoodMin + 1);
            OxygenOutside = Tuning.OxygenMin + Random.Range(Tuning.OxygenMax - Tuning.OxygenMin + 1);
            envTimer = Tuning.EnvFrames;
        }

        /// <summary>
        /// The state checksum: everything that decides play, in a fixed order. With withClock false it leaves out
        /// the frame counter and the pure timers, so the softlock check sees only play-relevant changes.
        /// </summary>
        public Hash StateHash(bool withClock)
        {
            Hash h = Hash.Start();
            if (withClock)
            {
                h.Add(Frame);
                h.Add(Random.State);
                h.Add(envTimer);
                h.Add(nextId);
                h.Add(nextShipment);
            }
            h.Add((int)End);
            h.Add(Deaths);
            h.Add(GoalReached);
            for (int pair = 0; pair < Places.PairCount; pair++) h.Add(glue[pair]);
            h.Add(Food);
            h.Add(OxygenOutside);
            Toxins.AddTo(ref h, withClock);
            h.Add(shared);
            h.Add(Cells.Count);
            foreach (Cell c in Cells) c.AddTo(ref h, withClock);
            return h;
        }

        public string Checksum() { return StateHash(true).Hex; }
    }
}
