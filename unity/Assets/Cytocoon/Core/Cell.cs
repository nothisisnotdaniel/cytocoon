using System;
using System.Collections.Generic;

namespace Cytocoon.Core
{
    /// <summary>
    /// One organelle in the cell. Id is unique per run and only grows. Since job 067 it stands at a spot (rule units,
    /// hundredths of a world unit from the cell's centre), may be under construction, and a consumer (a mitochondrion,
    /// an ER, a ribosome) keeps its own stock of each input, in milli-molecules.
    /// </summary>
    public struct Organelle
    {
        public int Id;
        public Kind Kind;
        public bool Starter;
        public int X, Y;
        /// <summary>Steps of construction left; 0 once built.</summary>
        public int BuildLeft;
        /// <summary>The consumer's stocks, in milli-molecules.</summary>
        public int StockGlucose, StockAmino, StockAtp;
        /// <summary>
        /// A peroxisome's milli-toxins broken down in the last step (job 070), for the view: set anew every step from
        /// the step's work, so no rule reads it; in the checksum with the clock only, like the timers.
        /// </summary>
        public int Broken;

        public Organelle(int id, Kind kind, bool starter) : this(id, kind, starter, 0, 0, 0) { }

        public Organelle(int id, Kind kind, bool starter, int x, int y, int buildLeft)
        {
            Id = id; Kind = kind; Starter = starter; X = x; Y = y; BuildLeft = buildLeft;
            StockGlucose = 0; StockAmino = 0; StockAtp = 0;
            Broken = 0;
        }

        public bool Built { get { return BuildLeft == 0; } }

        /// <summary>The stock of one input, in milli-molecules (0 for a molecule it has no stock of).</summary>
        public int Stock(Molecule m)
        {
            return m == Molecule.Glucose ? StockGlucose : m == Molecule.Amino ? StockAmino : m == Molecule.Atp ? StockAtp : 0;
        }

        /// <summary>Sets the stock of one input (glucose, amino acids or ATP).</summary>
        public void SetStock(Molecule m, int value)
        {
            if (m == Molecule.Glucose) StockGlucose = value;
            else if (m == Molecule.Amino) StockAmino = value;
            else if (m == Molecule.Atp) StockAtp = value;
            else throw new ArgumentException("no stock of " + m);
        }
    }

    /// <summary>A virus inside the cell.</summary>
    public struct Virus
    {
        public int Id;
        public int Age;

        public Virus(int id) { Id = id; Age = 0; }
    }

    /// <summary>
    /// One cell of the colony (job 068): its own economy, with its own stores, room, organelles, tracks, genes, DNA
    /// copy, health and viruses. Six molecules and two chains (job 065): transporters bring in glucose, amino acids
    /// and nucleotides, mitochondria burn glucose with oxygen into ATP, ribosomes turn amino acids and ATP into
    /// proteins, and the ER turns glucose and ATP into lipids. Lipids buy room (the player grows the membrane). A
    /// machine pauses while its product is full. The nucleus (job 066) takes nucleotides from the store for one job at
    /// a time: it reads the gene the player picked (a read gene unlocks the vacuole or the lysosome in this cell for the
    /// rest of the run), else it copies its DNA. A division takes <see cref="Tuning.DivideProteins"/> proteins,
    /// <see cref="Tuning.DivideLipids"/> lipids and a full copy of <see cref="Tuning.DivideNucleotides"/> nucleotides.
    /// A cell with no division left is <see cref="Finished"/>: it makes no more proteins and copies no DNA, and
    /// supplies its neighbours. Viruses get in and drain ATP; a cell that cannot pay its upkeep loses health and, at
    /// 0, suffers a setback (easy, normal) or dies (hard), which ends the run. What the cells share (the outside, the
    /// clock, the random source, the id counters) is the colony's: <see cref="Game"/>.
    /// </summary>
    public sealed class Cell
    {
        const int Milli = Game.Milli;
        const int FullHealth = Game.FullHealth;

        public readonly Game Colony;
        /// <summary>1 to 4, in order of birth.</summary>
        public readonly int Number;
        /// <summary>Where it sits in the 2×2 square (<see cref="Places"/>).</summary>
        public readonly int Place;
        /// <summary>The step it was born on. It takes no part in that step, not even in its sharing.</summary>
        public readonly int BornFrame;

        // Molecules, in milli-molecules.
        public int Glucose { get; internal set; }
        public int Oxygen { get; internal set; }
        public int Atp { get; internal set; }
        public int Amino { get; internal set; }
        public int Lipids { get; internal set; }
        public int Nucleotides { get; internal set; }
        /// <summary>What the ribosomes built towards the next division, 0..divideProteins: a stock of the cell, not a molecule, not capped by storage.</summary>
        public int Proteins { get; internal set; }
        /// <summary>How many times the membrane was grown: one more room each.</summary>
        public int Grown { get; internal set; }
        /// <summary>True while proteins are ready and the division waits for lipids.</summary>
        public bool WaitingForLipids { get; internal set; }
        /// <summary>Nucleotides in the DNA copy for the next division, 0..divideNucleotides x 1000 (job 066).</summary>
        public int DnaCopied { get; internal set; }
        /// <summary>The kind whose gene the nucleus reads now, or None.</summary>
        public Kind Reading { get; internal set; }
        /// <summary>Nucleotides read of the gene being read, in milli-molecules; 0 while no gene is read.</summary>
        public int GeneRead { get; internal set; }
        /// <summary>How often this cell has divided.</summary>
        public int Divisions { get; internal set; }
        public int Health { get; internal set; }
        public bool Starving { get; internal set; }
        /// <summary>Setbacks this cell suffered (easy and normal).</summary>
        public int Setbacks { get; internal set; }
        /// <summary>Toxins in the cell, in milli-toxins, 0..toxinMax x 1000 (job 070). Not a molecule: never shared, shipped or stored.</summary>
        public int Toxins { get; internal set; }
        /// <summary>The slow counter (job 070, rule 7): adds the slow every step; at 100 the machines skip a step.</summary>
        public int SlowCounter { get; internal set; }

        /// <summary>In build order; the order is part of the state.</summary>
        public readonly List<Organelle> Organelles = new List<Organelle>();
        /// <summary>Oldest first.</summary>
        public readonly List<Virus> Viruses = new List<Virus>();
        /// <summary>The cytoskeleton tracks, in the order they were laid (job 067).</summary>
        public readonly List<Track> Tracks = new List<Track>();
        /// <summary>Molecules on their way to a consumer, in the order they were sent (job 067).</summary>
        public readonly List<Shipment> Shipments = new List<Shipment>();

        /// <summary>WaitingForDna at the start of this step, to announce the wait on the step it begins; set anew in every step.</summary>
        bool waitedForDna;
        int virusTimer;
        int lysosomeTimer;
        readonly int[] counts = new int[Kinds.Count + 1];
        /// <summary>Indexed by (int)Kind: true once the gene of a kind with a gene is read. Nothing ever sets it back.</summary>
        readonly bool[] geneRead = new bool[Kinds.Count + 1];
        /// <summary>Indexed by (int)Kind: the built organelles of a kind (Count includes the ones under construction).</summary>
        readonly int[] builtCounts = new int[Kinds.Count + 1];
        /// <summary>Rule 11's routes, per organelle index and input slot (glucose, amino acids, ATP); remade when the layout changed.</summary>
        Route[] routes;
        bool layoutChanged = true;

        /// <summary>A new cell with the start stores and the four starters; a daughter knows every gene her mother has fully read.</summary>
        internal Cell(Game colony, int number, int place, Cell mother)
        {
            Colony = colony;
            Number = number;
            Place = place;
            BornFrame = colony.Frame;
            Tuning tuning = colony.Tuning;
            Glucose = tuning.StartGlucose;
            Oxygen = tuning.StartOxygen;
            Atp = tuning.StartAtp;
            Amino = tuning.StartAmino;
            Lipids = tuning.StartLipids;
            Nucleotides = tuning.StartNucleotides;
            Health = FullHealth;
            if (mother != null) Array.Copy(mother.geneRead, geneRead, geneRead.Length);
            for (int i = 0; i < tuning.StartTransporters; i++) AddStarter(Kind.Transporter);
            for (int i = 0; i < tuning.StartMitochondria; i++) AddStarter(Kind.Mitochondrion);
            for (int i = 0; i < tuning.StartRibosomes; i++) AddStarter(Kind.Ribosome);
            for (int i = 0; i < tuning.StartErs; i++) AddStarter(Kind.Er);
        }

        Tuning Tuning { get { return Colony.Tuning; } }

        void Emit(string type, string text = null) { Colony.Emit(type, text, Number); }

        /// <summary>Divisions this cell's place still allows; what it can really do also depends on <see cref="Finished"/>.</summary>
        public int DivisionsLeft { get { return Places.Divisions(Place) - Divisions; } }

        /// <summary>True when the cell will not divide again: its divisions are used up, or the colony is full. It makes no more proteins and no DNA copy.</summary>
        public bool Finished { get { return DivisionsLeft <= 0 || Colony.Full; } }

        /// <summary>
        /// Job 076, rule 3: a cell of a gluing colony with at least one of its seams not yet glued. Its ribosomes make
        /// adhesion proteins and get shipments again.
        /// </summary>
        public bool Gluing { get { return Colony.Gluing && Colony.GlueTarget(Place) >= 0; } }

        /// <summary>True once every seam of this cell is glued (a cell of a colony past its goal).</summary>
        public bool Glued { get { return Colony.GoalReached && Colony.GlueTarget(Place) < 0; } }

        /// <summary>The glue of this cell's own seams in percent of their total need, rounded down.</summary>
        public int SeamPercent
        {
            get
            {
                long have = 0, need = 0;
                for (int pair = 0; pair < Places.PairCount; pair++)
                {
                    if (!Game.PairHas(pair, Place) || !Colony.IsSeam(pair)) continue;
                    have += Colony.Glue(pair);
                    need += Colony.SeamNeed;
                }
                return need == 0 ? 0 : (int)(have * 100 / need);
            }
        }

        /// <summary>Organelles of a kind, built or under construction.</summary>
        public int Count(Kind k) { return counts[(int)k]; }

        /// <summary>Built organelles of a kind (job 067): the ones under construction do not count.</summary>
        public int Built(Kind k) { return builtCounts[(int)k]; }

        /// <summary>How many organelles fit in the cell now: the base room plus one for every grow.</summary>
        public int Space { get { return Tuning.SpaceBase + Grown; } }

        /// <summary>True when the grow input would work now: enough lipids, room below the most, the run not over.</summary>
        public bool CanGrow
        {
            get { return Colony.End == Outcome.None && Space < Tuning.SpaceMax && Lipids >= Tuning.GrowLipids * Milli; }
        }

        /// <summary>The most of each molecule the cell can hold, in milli-molecules.</summary>
        public int Storage { get { return (Tuning.StorageBase + Tuning.StoragePerVacuole * Built(Kind.Vacuole)) * Milli; } }

        /// <summary>Nucleotides one DNA copy takes, in milli-molecules.</summary>
        public int DnaNeeded { get { return Tuning.DivideNucleotides * Milli; } }

        /// <summary>True while the DNA copy for the next division is complete.</summary>
        public bool DnaFull { get { return DnaCopied >= DnaNeeded; } }

        /// <summary>True exactly while proteins are ready and the division waits for the DNA copy.</summary>
        public bool WaitingForDna { get { return !Finished && Proteins >= Tuning.DivideProteins && !DnaFull; } }

        /// <summary>True when the nucleus has nothing to do: no gene is read, and the DNA copy is full or the cell needs none any more.</summary>
        public bool NucleusIdle { get { return Reading == Kind.None && (DnaFull || Finished); } }

        /// <summary>False only for a kind with a gene that the nucleus has not read yet: such a kind cannot be built.</summary>
        public bool Unlocked(Kind k)
        {
            return k != Kind.None && (!Kinds.HasGene(k) || geneRead[(int)k]);
        }

        /// <summary>True when the gene pick of a kind would work now: the run not over, the kind locked, no gene being read.</summary>
        public bool CanPickGene(Kind k)
        {
            return Colony.End == Outcome.None && Kinds.HasGene(k) && !geneRead[(int)k] && Reading == Kind.None;
        }

        /// <summary>What the nucleus would take from the store in a step now, in milli-molecules (0 when idle or the store is empty).</summary>
        public int NucleusTake
        {
            get
            {
                if (NucleusIdle) return 0;
                int rest = Reading != Kind.None ? Tuning.GeneCost[(int)Reading] * Milli - GeneRead : DnaNeeded - DnaCopied;
                return Math.Max(0, Math.Min(Tuning.NucleusRate, Math.Min(Nucleotides, rest)));
            }
        }

        /// <summary>Whole toxins in the cell (job 070).</summary>
        public int WholeToxins { get { return Toxins / Milli; } }

        /// <summary>Rule 7's slow at a number of whole toxins: min(toxinSlowMax, (toxins − toxinSlowFrom) × toxinSlowPerToxin), 0 at or below toxinSlowFrom.</summary>
        public static int SlowAt(Tuning t, int wholeToxins)
        {
            if (wholeToxins <= t.ToxinSlowFrom) return 0;
            return (int)Math.Min(t.ToxinSlowMax, (long)(wholeToxins - t.ToxinSlowFrom) * t.ToxinSlowPerToxin);
        }

        /// <summary>The slow of the cell's machines now, in percent (job 070).</summary>
        public int Slow { get { return SlowAt(Tuning, WholeToxins); } }

        /// <summary>True while the cell holds at least toxinHarmFrom whole toxins (job 070, rule 8).</summary>
        public bool Poisoned { get { return WholeToxins >= Tuning.ToxinHarmFrom; } }

        public bool CanBuild(Kind k)
        {
            if (k == Kind.None || Colony.End != Outcome.None || !Unlocked(k)) return false;
            return Organelles.Count < Space && Atp >= Tuning.CostAtp[(int)k] * Milli && Amino >= Tuning.CostAmino[(int)k] * Milli;
        }

        /// <summary>Runs the one action of a step in this cell. Returns the index of an organelle placed by it, or -1.</summary>
        internal int Act(InputFrame input)
        {
            if (input.Grow)
            {
                if (CanGrow)
                {
                    Lipids -= Tuning.GrowLipids * Milli;
                    Grown++;
                    Emit("grow", "room " + Space);
                }
            }
            else if (input.Build != Kind.None)
            {
                if ((int)input.Build < 0 || (int)input.Build > Kinds.Count) throw new ArgumentException("bad build kind " + (int)input.Build);
                return TryPlace(input.Build, CheckAuto(input.Build));
            }
            else if (input.Place != Kind.None)
            {
                if ((int)input.Place < 0 || (int)input.Place > Kinds.Count) throw new ArgumentException("bad place kind " + (int)input.Place);
                return TryPlace(input.Place, CheckPlace(input.Place, input.X, input.Y));
            }
            else if (input.IsTrack)
            {
                if (input.Remove) TryRemoveTrack(input.TrackA, input.TrackB);
                else TryTrack(input.TrackA, input.TrackB);
            }
            else if (input.Gene != Kind.None)
            {
                if (!Kinds.HasGene(input.Gene)) throw new ArgumentException("no gene for kind " + (int)input.Gene);
                if (CanPickGene(input.Gene))
                {
                    // No cancel and no queue: one gene at a time, read to the end. The DNA copy waits meanwhile.
                    Reading = input.Gene;
                    GeneRead = 0;
                    Emit("gene-start", Kinds.Id(input.Gene));
                }
            }
            return -1;
        }

        /// <summary>One step of everything in the cell that needs no input; placed is the organelle <see cref="Act"/> added in this step, or -1.</summary>
        internal void Run(int placed)
        {
            waitedForDna = WaitingForDna;
            int toxinsBefore = Toxins;
            // Transport and machines, in a fixed order: imports, shipments, construction, new shipments, mitochondria,
            // upkeep, ERs, ribosomes, nucleus (job 067, rule 14). A machine does nothing in a step where an input in its
            // stock is short; the run stops while its product is full (ATP and lipids at storage, proteins at
            // divideProteins). Only built organelles work.
            int cap = Storage;
            int transporters = Built(Kind.Transporter);
            Glucose += transporters * Tuning.ImportGlucose * Colony.Food / 100;
            Amino += transporters * Tuning.ImportAmino * Colony.Food / 100;
            Nucleotides += transporters * Tuning.ImportNucleotide * Colony.Food / 100;
            Oxygen += Tuning.OxygenInflow * Colony.OxygenOutside / 100;
            // Toxins (job 070, rules 5 and 7): the seep next to the imports, then the slow once per step.
            if (Colony.Toxins.Phase == ToxinPhase.Seeping) Toxins = Math.Min(Tuning.ToxinMax * Milli, Toxins + Tuning.ToxinSeep);
            SlowCounter += Slow;
            bool skip = SlowCounter >= 100;
            if (skip) SlowCounter -= 100;
            MoveShipments();
            StepConstruction(placed);
            cap = Storage;
            SendShipments();
            int upkeep = Viruses.Count * Tuning.VirusDrainAtp;
            for (int i = 0; i < Organelles.Count; i++)
            {
                Organelle o = Organelles[i];
                if (!o.Built) continue;
                upkeep += Tuning.UpkeepAtp;
                if (o.Kind != Kind.Mitochondrion || skip) continue;
                if (Atp >= cap) continue;
                if (o.StockGlucose < Tuning.MitoGlucose || Oxygen < Tuning.MitoOxygen) continue;
                o.StockGlucose -= Tuning.MitoGlucose;
                Oxygen -= Tuning.MitoOxygen;
                Atp += Tuning.MitoAtp;
                Organelles[i] = o;
            }
            StepPeroxisomes();
            if (Atp >= upkeep)
            {
                Atp -= upkeep;
                if (Starving) Emit("fed");
                Starving = false;
            }
            else
            {
                Atp = 0;
                if (!Starving) Emit("starving");
                Starving = true;
            }
            // ERs before ribosomes, as before job 067.
            for (int i = 0; i < Organelles.Count; i++)
            {
                Organelle o = Organelles[i];
                if (!o.Built || o.Kind != Kind.Er) continue;
                if (Lipids >= cap || skip) break;
                if (o.StockGlucose < Tuning.ErUseGlucose || o.StockAtp < Tuning.ErUseAtp) continue;
                o.StockGlucose -= Tuning.ErUseGlucose;
                o.StockAtp -= Tuning.ErUseAtp;
                Lipids += Tuning.ErMakeLipid;
                Organelles[i] = o;
            }
            bool gluing = Gluing;
            for (int i = 0; i < Organelles.Count; i++)
            {
                Organelle o = Organelles[i];
                if (!o.Built || o.Kind != Kind.Ribosome) continue;
                if (gluing)
                {
                    // Job 076, rule 4: adhesion proteins for the least glued unglued seam of this cell.
                    if (skip) break;
                    int target = Colony.GlueTarget(Place);
                    if (target < 0) break;   // every seam of this cell is glued: the rest rest
                    if (o.StockAmino < Tuning.GlueAmino || o.StockAtp < Tuning.GlueAtp) continue;
                    o.StockAmino -= Tuning.GlueAmino;
                    o.StockAtp -= Tuning.GlueAtp;
                    Organelles[i] = o;
                    Colony.AddGlue(target, Tuning.GlueMake);
                    continue;
                }
                if (Finished || Proteins >= Tuning.DivideProteins || skip) break;   // a finished cell's ribosomes rest
                if (o.StockAmino < Tuning.RiboAmino || o.StockAtp < Tuning.RiboAtp) continue;
                o.StockAmino -= Tuning.RiboAmino;
                o.StockAtp -= Tuning.RiboAtp;
                Proteins = Math.Min(Tuning.DivideProteins, Proteins + Tuning.RiboProtein);
                Organelles[i] = o;
            }
            StepNucleus();
            Toxins = Math.Max(0, Toxins - Tuning.ToxinDecay);   // job 070, rule 6: the way out without a peroxisome
            Glucose = Math.Min(Glucose, cap);
            Oxygen = Math.Min(Oxygen, cap);
            Atp = Math.Min(Atp, cap);
            Amino = Math.Min(Amino, cap);
            Lipids = Math.Min(Lipids, cap);
            Nucleotides = Math.Min(Nucleotides, cap);

            StepViruses();
            StepHealth();
            StepToxinEvents(toxinsBefore);
        }

        /// <summary>
        /// Rule 13: each built peroxisome, in list order, breaks down min(peroxisomeToxin, toxins, oxygen ×
        /// peroxisomeToxin / peroxisomeOxygen) milli-toxins and uses ceil(broken × peroxisomeOxygen / peroxisomeToxin)
        /// milli-oxygen, never more than the store holds. Never slowed.
        /// </summary>
        void StepPeroxisomes()
        {
            if (Count(Kind.Peroxisome) == 0) return;
            int rate = Tuning.PeroxisomeToxin, oxygen = Tuning.PeroxisomeOxygen;
            for (int i = 0; i < Organelles.Count; i++)
            {
                Organelle o = Organelles[i];
                if (o.Kind != Kind.Peroxisome) continue;
                int broken = 0;
                if (o.Built && Toxins > 0 && Oxygen > 0)
                {
                    broken = (int)Math.Min(Math.Min(rate, Toxins), (long)Oxygen * rate / oxygen);
                    Toxins -= broken;
                    Oxygen -= (int)(((long)broken * oxygen + rate - 1) / rate);
                }
                if (o.Broken == broken) continue;
                o.Broken = broken;
                Organelles[i] = o;
            }
        }

        /// <summary>Rule 10: toxin-slow, toxin-harm and toxin-clean at the end of the step, once per crossing.</summary>
        void StepToxinEvents(int before)
        {
            int was = before / Milli, now = WholeToxins;
            if (was <= Tuning.ToxinSlowFrom && now > Tuning.ToxinSlowFrom) Emit("toxin-slow", Slow + "%");
            if (was < Tuning.ToxinHarmFrom && now >= Tuning.ToxinHarmFrom) Emit("toxin-harm");
            if (before > 0 && Toxins == 0) Emit("toxin-clean");
        }

        /// <summary>True when the cell divides on this step: a division left and everything it takes.</summary>
        internal bool ReadyToDivide
        {
            get { return !Finished && Proteins >= Tuning.DivideProteins && Lipids >= Tuning.DivideLipids * Milli && DnaFull; }
        }

        /// <summary>Pays for a division. The mother keeps everything else.</summary>
        internal void PayDivision()
        {
            Proteins = 0;
            Lipids -= Tuning.DivideLipids * Milli;
            DnaCopied = 0;   // the nucleus starts the next copy on the next step
            WaitingForLipids = false;
            Divisions++;
        }

        /// <summary>Announces what a cell with enough proteins still waits for, on the step the wait begins.</summary>
        internal void StepWaits()
        {
            if (Finished) WaitingForLipids = false;
            if (Finished || Proteins < Tuning.DivideProteins) return;
            if (Lipids < Tuning.DivideLipids * Milli && !WaitingForLipids)
            {
                // The wait begins: ribosomes are paused (proteins are full) until the ER has made the lipids.
                WaitingForLipids = true;
                Emit("lipids-short", "needs " + Tuning.DivideLipids + " lipids to divide");
            }
            // The wait for the DNA copy is computed; it is announced on the step it begins. Proteins never
            // fall and a copy never shrinks before the division, so that is at most once per division.
            if (WaitingForDna && !waitedForDna) Emit("dna-short", "needs the DNA copy to divide");
        }

        /// <summary>
        /// The nucleus works once per step and does the first job that applies: read the picked gene, else copy the
        /// DNA, else nothing. Both are paid step by step from whatever is in the store, so neither can get stuck.
        /// </summary>
        void StepNucleus()
        {
            int take = NucleusTake;
            if (Reading != Kind.None)
            {
                Nucleotides -= take;
                GeneRead += take;
                if (GeneRead >= Tuning.GeneCost[(int)Reading] * Milli)
                {
                    geneRead[(int)Reading] = true;
                    Emit("gene", Kinds.Id(Reading) + " unlocked");
                    Reading = Kind.None;
                    GeneRead = 0;
                }
            }
            else if (!NucleusIdle)
            {
                Nucleotides -= take;
                DnaCopied += take;
                if (DnaFull) Emit("dna-copied", "copy " + (Divisions + 1));
            }
        }

        void StepViruses()
        {
            for (int i = 0; i < Viruses.Count; i++)
            {
                Virus v = Viruses[i];
                v.Age++;
                Viruses[i] = v;
            }
            if (Viruses.Count > 0 && Viruses[0].Age >= Tuning.VirusLifeFrames)
            {
                Viruses.RemoveAt(0);
                Emit("virus-gone");
            }
            int lysosomes = Built(Kind.Lysosome);
            if (lysosomes > 0 && Viruses.Count > 0)
            {
                lysosomeTimer += lysosomes;
                if (lysosomeTimer >= Tuning.LysosomeFrames)
                {
                    lysosomeTimer = 0;
                    Viruses.RemoveAt(0);
                    Emit("virus-cleared");
                }
            }
            else lysosomeTimer = 0;
            if (++virusTimer >= Tuning.VirusCheckFrames)
            {
                virusTimer = 0;
                if (Colony.Random.Chance(Tuning.VirusChance) && Viruses.Count < Tuning.VirusMax)
                {
                    Viruses.Add(new Virus(Colony.NewId()));
                    Emit("virus");
                }
            }
        }

        /// <summary>
        /// Rule 8 (job 070): loss = (starving ? starveDamage : 0) + (poisoned ? toxinDamage : 0); a starving or poisoned
        /// cell doesn't heal. Poisoned is checked after the peroxisomes and the decay of the step.
        /// </summary>
        void StepHealth()
        {
            bool poisoned = Poisoned;
            if (Starving || poisoned)
                Health = Math.Max(0, Health - ((Starving ? Tuning.StarveDamage : 0) + (poisoned ? Tuning.ToxinDamage : 0)));
            else Health = Math.Min(FullHealth, Health + Tuning.Heal);
            if (Health > 0) return;
            if (Tuning.CanDie)
            {
                Emit("death");
                Emit("fail", "the cell died");
                Colony.Die();
                return;
            }
            Setbacks++;
            // Job 070, rule 9: the setback clears the toxins and the slow counter, and spares the peroxisomes while
            // another non-starter is left.
            Toxins = 0;
            SlowCounter = 0;
            Health = Tuning.SetbackHealth;
            int i = NewestNonStarter(false);
            if (i < 0) i = NewestNonStarter(true);
            if (i < 0)
            {
                Emit("setback", "the cell recovers");
                return;
            }
            Emit("setback", Kinds.Id(Organelles[i].Kind) + " broke down");
            BreakDown(i);
        }

        /// <summary>The index of the newest non-starter that is (peroxisome true) or is not a peroxisome, or -1.</summary>
        int NewestNonStarter(bool peroxisome)
        {
            for (int i = Organelles.Count - 1; i >= 0; i--)
                if (!Organelles[i].Starter && (Organelles[i].Kind == Kind.Peroxisome) == peroxisome) return i;
            return -1;
        }

        /// <summary>A starter: at its auto spot, already built (rule 6).</summary>
        void AddStarter(Kind k)
        {
            PlaceResult r = CheckSpotAuto(k);
            if (!r.Allowed) throw new FormatException("tuning: no auto spot left for the starter " + Kinds.Id(k));
            Organelles.Add(new Organelle(Colony.NewId(), k, true, r.X, r.Y, 0));
            counts[(int)k]++;
            builtCounts[(int)k]++;
        }

        // ---- Placement (job 067, rules 1 to 6) ----

        /// <summary>The cost part of rule 2 (locked, no-room, short-atp, short-amino), or allowed.</summary>
        public string CheckCosts(Kind k)
        {
            if (!Unlocked(k)) return "locked";
            if (Organelles.Count >= Space) return "no-room";
            if (Atp < Tuning.CostAtp[(int)k] * Milli) return "short-atp";
            if (Amino < Tuning.CostAmino[(int)k] * Milli) return "short-amino";
            return null;
        }

        /// <summary>Rule 2 in full: the costs, then the spot. The result's spot is where it would stand.</summary>
        public PlaceResult CheckPlace(Kind k, int x, int y)
        {
            string cost = CheckCosts(k);
            if (cost != null) return new PlaceResult { Reason = cost, X = x, Y = y };
            return CheckSpot(k, x, y);
        }

        /// <summary>The spot part of rule 2: not-wall (and the move onto the wall), nucleus, wall, crowded.</summary>
        public PlaceResult CheckSpot(Kind k, int x, int y)
        {
            var r = new PlaceResult { X = x, Y = y };
            int d = Geometry.Distance(0, 0, x, y);
            if (k == Kind.Transporter)
            {
                if (d < Tuning.WallBand) { r.Reason = "not-wall"; return r; }
                r.X = (int)((long)x * Tuning.WallRadius / d);
                r.Y = (int)((long)y * Tuning.WallRadius / d);
            }
            else if (d < Tuning.NearestRadius(k)) { r.Reason = "nucleus"; return r; }
            else if (d > Tuning.FarthestRadius(k)) { r.Reason = "wall"; return r; }
            int size = Tuning.Size[(int)k];
            foreach (Organelle o in Organelles)
            {
                if (Geometry.Distance(r.X, r.Y, o.X, o.Y) < size + Tuning.Size[(int)o.Kind] + Tuning.PlaceGap)
                {
                    r.Reason = "crowded";
                    r.Other = o.Kind;
                    return r;
                }
            }
            return r;
        }

        /// <summary>
        /// Rule 5's candidate spots of a kind, in order: 24 angles n × 7 mod 24 (× 15°); a transporter on wallRadius,
        /// any other kind at three radii per angle: the nearest allowed, the farthest and the middle. The nearest and
        /// farthest are taken 2 rule units inside the band, so the whole-number cosines never push a candidate out of it.
        /// </summary>
        public List<Spot> Candidates(Kind k)
        {
            var list = new List<Spot>();
            int[] radii;
            if (k == Kind.Transporter) radii = new[] { Tuning.WallRadius };
            else
            {
                int near = Tuning.NearestRadius(k), far = Tuning.FarthestRadius(k);
                radii = new[] { near + 2, far - 2, (near + far) / 2 };
            }
            for (int n = 0; n < 24; n++)
            {
                int a = Geometry.CandidateAngle(n);
                foreach (int r in radii)
                    list.Add(new Spot(r * Geometry.Cos24[a] / 1000, r * Geometry.Sin24(a) / 1000));
            }
            return list;
        }

        /// <summary>The spot of the first transporter in the list, or the centre without one.</summary>
        public Spot FirstTransporter
        {
            get
            {
                foreach (Organelle o in Organelles) if (o.Kind == Kind.Transporter) return new Spot(o.X, o.Y);
                return new Spot(0, 0);
            }
        }

        /// <summary>Rule 5's auto spot: the free candidate (a transporter the first, any other kind the one nearest the first transporter), else no-spot.</summary>
        public PlaceResult CheckSpotAuto(Kind k)
        {
            Spot first = FirstTransporter;
            PlaceResult best = new PlaceResult { Reason = "no-spot" };
            long bestD = long.MaxValue;
            foreach (Spot c in Candidates(k))
            {
                PlaceResult r = CheckSpot(k, c.X, c.Y);
                if (!r.Allowed) continue;
                if (k == Kind.Transporter) return r;
                long dx = r.X - first.X, dy = r.Y - first.Y;
                long d = dx * dx + dy * dy;
                if (d < bestD) { bestD = d; best = r; }
            }
            return best;
        }

        /// <summary>Rule 5 in full: the costs, then the auto spot.</summary>
        public PlaceResult CheckAuto(Kind k)
        {
            string cost = CheckCosts(k);
            if (cost != null) return new PlaceResult { Reason = cost };
            return CheckSpotAuto(k);
        }

        /// <summary>Rules 2 and 3: a refused place emits place-blocked; an allowed one pays and adds the organelle under construction. Returns its index, or -1.</summary>
        int TryPlace(Kind k, PlaceResult r)
        {
            if (!r.Allowed)
            {
                Emit("place-blocked", r.Detail(k));
                return -1;
            }
            Atp -= Tuning.CostAtp[(int)k] * Milli;
            Amino -= Tuning.CostAmino[(int)k] * Milli;
            Organelles.Add(new Organelle(Colony.NewId(), k, false, r.X, r.Y, Tuning.BuildFrames));
            counts[(int)k]++;
            layoutChanged = true;
            Emit("build", Kinds.Id(k));
            if (Tuning.BuildFrames == 0) Finish(Organelles.Count - 1);
            return Organelles.Count - 1;
        }

        /// <summary>Counts down the construction timers (rule 3); the organelle placed in this step (index skip) starts on the next.</summary>
        void StepConstruction(int skip)
        {
            for (int i = 0; i < Organelles.Count; i++)
            {
                Organelle o = Organelles[i];
                if (i == skip || o.BuildLeft == 0) continue;
                o.BuildLeft--;
                Organelles[i] = o;
                if (o.BuildLeft == 0) Finish(i);
            }
        }

        void Finish(int i)
        {
            builtCounts[(int)Organelles[i].Kind]++;
            layoutChanged = true;
            Emit("built", Kinds.Id(Organelles[i].Kind));
        }

        /// <summary>The list index of an organelle id, or -1.</summary>
        public int IndexOf(int id)
        {
            for (int i = 0; i < Organelles.Count; i++) if (Organelles[i].Id == id) return i;
            return -1;
        }

        /// <summary>
        /// Rule 15: breaks down the organelle at index i. Its tracks go (no refund); its stocks and the shipments on their
        /// way to it go back into the store, capped at storage; shipments that left it keep going.
        /// </summary>
        void BreakDown(int i)
        {
            Organelle o = Organelles[i];
            counts[(int)o.Kind]--;
            if (o.Built) builtCounts[(int)o.Kind]--;
            Organelles.RemoveAt(i);
            Tracks.RemoveAll(t => t.A == o.Id || t.B == o.Id);
            layoutChanged = true;
            int cap = Storage;
            ReturnToStore(Molecule.Glucose, o.StockGlucose, cap);
            ReturnToStore(Molecule.Amino, o.StockAmino, cap);
            ReturnToStore(Molecule.Atp, o.StockAtp, cap);
            for (int s = 0; s < Shipments.Count; s++)
                if (Shipments[s].To == o.Id) ReturnToStore(Shipments[s].Molecule, Shipments[s].Amount, cap);
            Shipments.RemoveAll(x => x.To == o.Id);
        }

        void ReturnToStore(Molecule m, int amount, int cap)
        {
            int have = Store(m);
            SetStore(m, Math.Max(have, Math.Min(cap, have + amount)));
        }

        /// <summary>The store of any of the six molecules, in milli-molecules.</summary>
        public int Store(Molecule m)
        {
            switch (m)
            {
                case Molecule.Glucose: return Glucose;
                case Molecule.Oxygen: return Oxygen;
                case Molecule.Atp: return Atp;
                case Molecule.Amino: return Amino;
                case Molecule.Lipids: return Lipids;
                case Molecule.Nucleotides: return Nucleotides;
                default: throw new ArgumentException("no store of " + m);
            }
        }

        internal void SetStore(Molecule m, int v)
        {
            switch (m)
            {
                case Molecule.Glucose: Glucose = v; break;
                case Molecule.Oxygen: Oxygen = v; break;
                case Molecule.Atp: Atp = v; break;
                case Molecule.Amino: Amino = v; break;
                case Molecule.Lipids: Lipids = v; break;
                case Molecule.Nucleotides: Nucleotides = v; break;
                default: throw new ArgumentException("no store of " + m);
            }
        }

        // ---- Tracks (job 067, rules 7 to 9) ----

        /// <summary>Rule 7's check of a track between two ids: the reason it is refused, or null; with its length and cost.</summary>
        public string CheckTrack(int a, int b, out int length, out int cost)
        {
            length = 0;
            cost = 0;
            if (a == b) return "same";
            int ia = IndexOf(a), ib = IndexOf(b);
            if (ia < 0 || ib < 0) return "missing";
            foreach (Track t in Tracks) if (t.Joins(a, b)) return "joined";
            Organelle oa = Organelles[ia], ob = Organelles[ib];
            length = Geometry.Distance(oa.X, oa.Y, ob.X, ob.Y);
            cost = TrackCost(length);
            if (Geometry.PassesWithin(oa.X, oa.Y, ob.X, ob.Y, Tuning.NucleusRadius)) return "nucleus";
            if (Tracks.Count >= Tuning.TrackMax) return "too-many";
            if (Amino < cost * Milli) return "short-amino";
            return null;
        }

        /// <summary>max(1, ceil(length × trackAminoPerUnit / 100)) whole amino acids.</summary>
        public int TrackCost(int length) { return Math.Max(1, (int)(((long)length * Tuning.TrackAminoPerUnit + 99) / 100)); }

        void TryTrack(int a, int b)
        {
            int length, cost;
            string reason = CheckTrack(a, b, out length, out cost);
            if (reason != null)
            {
                Emit("track-blocked", reason);
                return;
            }
            Amino -= cost * Milli;
            Tracks.Add(new Track(a, b, length, cost));
            layoutChanged = true;
            Emit("track", Kinds.Id(Organelles[IndexOf(a)].Kind) + "-" + Kinds.Id(Organelles[IndexOf(b)].Kind) + " " + cost);
        }

        /// <summary>floor(cost × trackRefundPercent / 100) whole amino acids.</summary>
        public int TrackRefund(int cost) { return cost * Tuning.TrackRefundPercent / 100; }

        void TryRemoveTrack(int a, int b)
        {
            int i = Tracks.FindIndex(t => t.Joins(a, b));
            if (i < 0)
            {
                Emit("track-blocked", "not-found");
                return;
            }
            int refund = TrackRefund(Tracks[i].Cost);
            Tracks.RemoveAt(i);
            layoutChanged = true;
            ReturnToStore(Molecule.Amino, refund * Milli, Storage);
            Emit("track-removed", refund.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        // ---- Logistics (job 067, rules 10 to 12) ----

        static readonly Molecule[] NoInputs = new Molecule[0];
        static readonly Molecule[] MitoInputs = { Molecule.Glucose };
        static readonly Molecule[] ErInputs = { Molecule.Glucose, Molecule.Atp };
        static readonly Molecule[] RiboInputs = { Molecule.Amino, Molecule.Atp };

        /// <summary>The inputs a kind keeps a stock of, in molecule order (rule 10); none for a kind that is no consumer.</summary>
        public static Molecule[] Inputs(Kind k)
        {
            return k == Kind.Mitochondrion ? MitoInputs : k == Kind.Er ? ErInputs : k == Kind.Ribosome ? RiboInputs : NoInputs;
        }

        /// <summary>The kind that supplies a molecule: transporters glucose and amino acids, mitochondria ATP.</summary>
        public static Kind SupplierOf(Molecule m) { return m == Molecule.Atp ? Kind.Mitochondrion : Kind.Transporter; }

        /// <summary>What one run of a kind uses of an input, in milli-molecules.</summary>
        public int Use(Kind k, Molecule m)
        {
            if (k == Kind.Mitochondrion) return m == Molecule.Glucose ? Tuning.MitoGlucose : 0;
            if (k == Kind.Er) return m == Molecule.Glucose ? Tuning.ErUseGlucose : m == Molecule.Atp ? Tuning.ErUseAtp : 0;
            if (k == Kind.Ribosome)
            {
                bool gluing = Gluing;
                if (m == Molecule.Amino) return gluing ? Tuning.GlueAmino : Tuning.RiboAmino;
                return m == Molecule.Atp ? gluing ? Tuning.GlueAtp : Tuning.RiboAtp : 0;
            }
            return 0;
        }

        /// <summary>One shipment: parcelSteps runs' worth of an input, in milli-molecules.</summary>
        public int Parcel(Kind k, Molecule m) { return Tuning.ParcelSteps * Use(k, m); }

        static int Slot(Molecule m) { return m == Molecule.Glucose ? 0 : m == Molecule.Amino ? 1 : 2; }

        /// <summary>The route of rule 11 to the organelle at index i for an input, or null when it keeps no stock of it.</summary>
        public Route RouteTo(int i, Molecule m)
        {
            if (Use(Organelles[i].Kind, m) == 0) return null;
            if (layoutChanged || routes == null) MakeRoutes();
            return routes[i * 3 + Slot(m)];
        }

        /// <summary>Rule 12's supply of the organelle at index i: min(100, parcelSteps × 100 / trip), the lowest over its inputs; 100 for a kind that is no consumer.</summary>
        public int Supply(int i)
        {
            int supply = 100;
            foreach (Molecule m in Inputs(Organelles[i].Kind))
                supply = Math.Min(supply, Math.Min(100, Tuning.ParcelSteps * 100 / RouteTo(i, m).Trip));
            return supply;
        }

        /// <summary>Rule 11: the shortest ways from the built suppliers of each molecule over the organelles.</summary>
        void MakeRoutes()
        {
            int n = Organelles.Count;
            routes = new Route[n * 3];
            var joined = new bool[n, n];
            foreach (Track t in Tracks)
            {
                int a = IndexOf(t.A), b = IndexOf(t.B);
                joined[a, b] = true;
                joined[b, a] = true;
            }
            MakeRoutesFrom(Kind.Transporter, joined, new[] { Molecule.Glucose, Molecule.Amino });
            MakeRoutesFrom(Kind.Mitochondrion, joined, new[] { Molecule.Atp });
            layoutChanged = false;
        }

        void MakeRoutesFrom(Kind supplier, bool[,] joined, Molecule[] molecules)
        {
            int n = Organelles.Count;
            var dist = new long[n];
            var src = new int[n];
            var pred = new int[n];
            var done = new bool[n];
            for (int i = 0; i < n; i++)
            {
                pred[i] = -1;
                bool source = Organelles[i].Kind == supplier && Organelles[i].Built;
                dist[i] = source ? 0 : long.MaxValue;
                src[i] = source ? i : int.MaxValue;
            }
            for (int step = 0; step < n; step++)
            {
                int u = -1;
                for (int i = 0; i < n; i++)
                    if (!done[i] && dist[i] != long.MaxValue && (u < 0 || dist[i] < dist[u] || (dist[i] == dist[u] && src[i] < src[u]))) u = i;
                if (u < 0) break;
                done[u] = true;
                for (int j = 0; j < n; j++)
                {
                    if (done[j]) continue;
                    long nd = dist[u] + HopSteps(u, j, joined[u, j]);
                    if (nd < dist[j] || (nd == dist[j] && src[u] < src[j]))
                    {
                        dist[j] = nd;
                        src[j] = src[u];
                        pred[j] = u;
                    }
                }
            }
            for (int i = 0; i < n; i++)
                foreach (Molecule m in molecules)
                    if (Use(Organelles[i].Kind, m) > 0) routes[i * 3 + Slot(m)] = MakeRoute(i, dist[i], pred);
        }

        int HopSteps(int a, int b, bool track)
        {
            Organelle oa = Organelles[a], ob = Organelles[b];
            return Geometry.HopSteps(Geometry.Distance(oa.X, oa.Y, ob.X, ob.Y), track ? Tuning.TrackFrames : Tuning.DiffuseFrames);
        }

        Route MakeRoute(int to, long dist, int[] pred)
        {
            Organelle c = Organelles[to];
            if (dist == long.MaxValue)
            {
                int len = Geometry.Distance(0, 0, c.X, c.Y);
                return new Route(0, new[] { 0, c.X }, new[] { 0, c.Y }, new[] { false }, new[] { Geometry.HopSteps(len, Tuning.DiffuseFrames) }, Tuning.TripMaxFrames);
            }
            var path = new List<int>();
            for (int i = to; i >= 0; i = pred[i]) path.Add(i);
            path.Reverse();
            int hops = path.Count - 1;
            var x = new int[path.Count];
            var y = new int[path.Count];
            var onTrack = new bool[hops];
            var steps = new int[hops];
            for (int p = 0; p < path.Count; p++)
            {
                x[p] = Organelles[path[p]].X;
                y[p] = Organelles[path[p]].Y;
            }
            for (int h = 0; h < hops; h++)
            {
                int a = Organelles[path[h]].Id, b = Organelles[path[h + 1]].Id;
                onTrack[h] = Tracks.Exists(t => t.Joins(a, b));
                steps[h] = HopSteps(path[h], path[h + 1], onTrack[h]);
            }
            int trip = (int)Math.Max(1, Math.Min(Tuning.TripMaxFrames, dist));
            return new Route(Organelles[path[0]].Id, x, y, onTrack, steps, trip);
        }

        /// <summary>Rule 12, first half: every shipment moves one step; on the step it arrives, its amount goes into the consumer's stock.</summary>
        void MoveShipments()
        {
            int keep = 0;
            for (int s = 0; s < Shipments.Count; s++)
            {
                Shipment x = Shipments[s];
                x.Done++;
                if (x.Done >= x.Steps)
                {
                    int i = IndexOf(x.To);
                    Organelle o = Organelles[i];
                    o.SetStock(x.Molecule, o.Stock(x.Molecule) + x.Amount);
                    Organelles[i] = o;
                    continue;
                }
                Shipments[keep++] = x;
            }
            Shipments.RemoveRange(keep, Shipments.Count - keep);
        }

        /// <summary>Rule 12, second half: built consumers whose stock is down to one parcel get a new shipment from the store.</summary>
        void SendShipments()
        {
            bool gluing = Gluing;
            for (int i = 0; i < Organelles.Count; i++)
            {
                Organelle o = Organelles[i];
                // A finished cell's ribosomes rest: nothing more is sent to them, so they use nothing beyond their upkeep.
                // Job 076: a gluing cell's ribosomes are fed again.
                if (!o.Built || (Finished && !gluing && o.Kind == Kind.Ribosome)) continue;
                foreach (Molecule m in Inputs(o.Kind))
                {
                    int use = Use(o.Kind, m), parcel = Parcel(o.Kind, m), store = Store(m);
                    if (o.Stock(m) > parcel || store < use || OnItsWay(o.Id, m)) continue;
                    int amount = Math.Min(parcel, store);
                    SetStore(m, store - amount);
                    Shipments.Add(new Shipment { Id = Colony.NewShipmentId(), To = o.Id, Molecule = m, Amount = amount, Route = RouteTo(i, m) });
                }
            }
        }

        bool OnItsWay(int to, Molecule m)
        {
            foreach (Shipment x in Shipments) if (x.To == to && x.Molecule == m) return true;
            return false;
        }

        /// <summary>Everything of this cell that decides play, in a fixed order; without the clock it leaves out the pure timers.</summary>
        internal void AddTo(ref Hash h, bool withClock)
        {
            h.Add(Number);
            h.Add(Place);
            if (withClock)
            {
                h.Add(BornFrame);
                h.Add(virusTimer);
                h.Add(lysosomeTimer);
            }
            h.Add(Glucose);
            h.Add(Oxygen);
            h.Add(Atp);
            h.Add(Amino);
            h.Add(Lipids);
            h.Add(Nucleotides);
            h.Add(Proteins);
            h.Add(Grown);
            h.Add(WaitingForLipids);
            h.Add(DnaCopied);
            foreach (Kind k in Kinds.All)
                if (Kinds.HasGene(k)) h.Add(geneRead[(int)k]);
            h.Add((int)Reading);
            h.Add(GeneRead);
            h.Add(Divisions);
            h.Add(Health);
            h.Add(Starving);
            h.Add(Setbacks);
            h.Add(Toxins);
            if (withClock) h.Add(SlowCounter);
            h.Add(Organelles.Count);
            foreach (Organelle o in Organelles)
            {
                h.Add(o.Id);
                h.Add((int)o.Kind);
                h.Add(o.Starter);
                h.Add(o.X);
                h.Add(o.Y);
                h.Add(o.BuildLeft);
                h.Add(o.StockGlucose);
                h.Add(o.StockAmino);
                h.Add(o.StockAtp);
                if (withClock) h.Add(o.Broken);
            }
            h.Add(Tracks.Count);
            foreach (Track t in Tracks)
            {
                h.Add(t.A);
                h.Add(t.B);
                h.Add(t.Length);
                h.Add(t.Cost);
            }
            h.Add(Shipments.Count);
            foreach (Shipment x in Shipments)
            {
                h.Add(x.Id);
                h.Add(x.To);
                h.Add((int)x.Molecule);
                h.Add(x.Amount);
                h.Add(x.Route.From);
                h.Add(x.Steps);
                if (withClock) h.Add(x.Done);
            }
            h.Add(Viruses.Count);
            foreach (Virus v in Viruses)
            {
                h.Add(v.Id);
                if (withClock) h.Add(v.Age);
            }
        }
    }
}
