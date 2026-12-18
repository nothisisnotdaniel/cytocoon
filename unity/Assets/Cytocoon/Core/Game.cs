using System;
using System.Collections.Generic;

namespace Cytocoon.Core
{
    /// <summary>One organelle in the cell. Id is unique per run and only grows.</summary>
    public struct Organelle
    {
        public int Id;
        public Kind Kind;
        public bool Starter;

        public Organelle(int id, Kind kind, bool starter) { Id = id; Kind = kind; Starter = starter; }
    }

    /// <summary>A virus inside the cell.</summary>
    public struct Virus
    {
        public int Id;
        public int Age;

        public Virus(int id) { Id = id; Age = 0; }
    }

    /// <summary>
    /// The rules of Cytocoon: one cell's economy. Pure C#, no engine, no clock, no floats: everything is whole
    /// numbers stepped by <see cref="Step"/>, one fixed update of 1/60 s. The only randomness is <see cref="Random"/>.
    /// Six molecules and two chains (job 065): transporters bring in glucose, amino acids and nucleotides,
    /// mitochondria burn glucose with oxygen into ATP, ribosomes turn amino acids and ATP into proteins, and the
    /// ER turns glucose and ATP into lipids. Lipids buy room (the player grows the membrane) and every division
    /// takes <see cref="Tuning.DivideProteins"/> proteins and <see cref="Tuning.DivideLipids"/> lipids; after
    /// <see cref="Tuning.GoalDivisions"/> divisions the cell is multicellular (the goal). A machine pauses while
    /// its product is full. The nucleus (job 066) takes nucleotides from the store for one job at a time: it reads
    /// the gene the player picked (a read gene unlocks the vacuole or the lysosome for the rest of the game), else
    /// it copies its DNA; a division also needs a full copy, <see cref="Tuning.DivideNucleotides"/> nucleotides.
    /// The outside changes (food, oxygen), viruses get in and drain ATP; a cell that cannot pay its upkeep loses
    /// health and, at 0, suffers a setback (easy, normal) or dies (hard).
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

        // Molecules, in milli-molecules.
        public int Glucose { get; private set; }
        public int Oxygen { get; private set; }
        public int Atp { get; private set; }
        public int Amino { get; private set; }
        public int Lipids { get; private set; }
        public int Nucleotides { get; private set; }
        /// <summary>What the ribosomes built towards the next division, 0..divideProteins: a stock of the cell, not a molecule, not capped by storage.</summary>
        public int Proteins { get; private set; }
        /// <summary>How many times the membrane was grown: one more room each.</summary>
        public int Grown { get; private set; }
        /// <summary>True while proteins are ready and the division waits for lipids.</summary>
        public bool WaitingForLipids { get; private set; }
        /// <summary>Nucleotides in the DNA copy for the next division, 0..divideNucleotides x 1000 (job 066).</summary>
        public int DnaCopied { get; private set; }
        /// <summary>The kind whose gene the nucleus reads now, or None.</summary>
        public Kind Reading { get; private set; }
        /// <summary>Nucleotides read of the gene being read, in milli-molecules; 0 while no gene is read.</summary>
        public int GeneRead { get; private set; }
        public int Divisions { get; private set; }
        public int Health { get; private set; }
        public bool Starving { get; private set; }
        public int Deaths { get; private set; }
        public int Setbacks { get; private set; }

        /// <summary>The outside, in percent of the normal supply.</summary>
        public int Food { get; private set; }
        public int OxygenOutside { get; private set; }

        /// <summary>In build order; the order is part of the state.</summary>
        public readonly List<Organelle> Organelles = new List<Organelle>();
        /// <summary>Oldest first.</summary>
        public readonly List<Virus> Viruses = new List<Virus>();

        int nextId = 1;
        int envTimer;
        int virusTimer;
        int lysosomeTimer;
        readonly int[] counts = new int[Kinds.Count + 1];
        /// <summary>Indexed by (int)Kind: true once the gene of a kind with a gene is read. Nothing ever sets it back.</summary>
        readonly bool[] geneRead = new bool[Kinds.Count + 1];

        public Game(Tuning tuning, ulong seed)
        {
            Tuning = tuning;
            Seed = seed;
            Random = new Rng(seed);
            Glucose = tuning.StartGlucose;
            Oxygen = tuning.StartOxygen;
            Atp = tuning.StartAtp;
            Amino = tuning.StartAmino;
            Lipids = tuning.StartLipids;
            Nucleotides = tuning.StartNucleotides;
            Health = FullHealth;
            for (int i = 0; i < tuning.StartTransporters; i++) Add(Kind.Transporter, true);
            for (int i = 0; i < tuning.StartMitochondria; i++) Add(Kind.Mitochondrion, true);
            for (int i = 0; i < tuning.StartRibosomes; i++) Add(Kind.Ribosome, true);
            for (int i = 0; i < tuning.StartErs; i++) Add(Kind.Er, true);
            NewEnvironment();
            Emit("start");
        }

        public int Count(Kind k) { return counts[(int)k]; }

        /// <summary>How many organelles fit in the cell now: the base room plus one for every grow.</summary>
        public int Space { get { return Tuning.SpaceBase + Grown; } }

        /// <summary>True when the grow input would work now: enough lipids, room below the most, the run not over.</summary>
        public bool CanGrow
        {
            get { return End == Outcome.None && Space < Tuning.SpaceMax && Lipids >= Tuning.GrowLipids * Milli; }
        }

        /// <summary>The most of each molecule the cell can hold, in milli-molecules.</summary>
        public int Storage { get { return (Tuning.StorageBase + Tuning.StoragePerVacuole * Count(Kind.Vacuole)) * Milli; } }

        /// <summary>Share of the goal reached, 0..1 (divisions plus proteins towards the next one).</summary>
        public double Progress
        {
            get { return Math.Min(1.0, (Divisions + (double)Proteins / Tuning.DivideProteins) / Tuning.GoalDivisions); }
        }

        /// <summary>A whole number that grows with progress; the softlock check watches it.</summary>
        public long ProgressKey { get { return (long)Divisions * Tuning.DivideProteins + Proteins; } }

        /// <summary>Nucleotides one DNA copy takes, in milli-molecules.</summary>
        public int DnaNeeded { get { return Tuning.DivideNucleotides * Milli; } }

        /// <summary>True while the DNA copy for the next division is complete.</summary>
        public bool DnaFull { get { return DnaCopied >= DnaNeeded; } }

        /// <summary>True exactly while proteins are ready and the division waits for the DNA copy.</summary>
        public bool WaitingForDna { get { return Proteins >= Tuning.DivideProteins && !DnaFull; } }

        /// <summary>True when the nucleus has nothing to do: no gene is read and the DNA copy is full.</summary>
        public bool NucleusIdle { get { return Reading == Kind.None && DnaFull; } }

        /// <summary>False only for a kind with a gene that the nucleus has not read yet: such a kind cannot be built.</summary>
        public bool Unlocked(Kind k)
        {
            return k != Kind.None && (!Kinds.HasGene(k) || geneRead[(int)k]);
        }

        /// <summary>True when the gene pick of a kind would work now: the run not over, the kind locked, no gene being read.</summary>
        public bool CanPickGene(Kind k)
        {
            return End == Outcome.None && Kinds.HasGene(k) && !geneRead[(int)k] && Reading == Kind.None;
        }

        /// <summary>What the nucleus would take from the store in a step now, in milli-molecules (0 when idle or the store is empty).</summary>
        public int NucleusTake
        {
            get
            {
                int rest = Reading != Kind.None ? Tuning.GeneCost[(int)Reading] * Milli - GeneRead : DnaNeeded - DnaCopied;
                return Math.Max(0, Math.Min(Tuning.NucleusRate, Math.Min(Nucleotides, rest)));
            }
        }

        public bool CanBuild(Kind k)
        {
            if (k == Kind.None || End != Outcome.None || !Unlocked(k)) return false;
            return Organelles.Count < Space && Atp >= Tuning.CostAtp[(int)k] * Milli && Amino >= Tuning.CostAmino[(int)k] * Milli;
        }

        public void Emit(string type, string detail = null) { Events.Add(new GameEvent(Frame, type, detail)); }

        /// <summary>One fixed update with one input.</summary>
        public void Step(InputFrame input)
        {
            if (End != Outcome.None) return;
            if (input.Actions > 1) throw new ArgumentException("a step carries one build, one grow or one gene pick, not several");
            bool waitedForDna = WaitingForDna;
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
                if (CanBuild(input.Build))
                {
                    Atp -= Tuning.CostAtp[(int)input.Build] * Milli;
                    Amino -= Tuning.CostAmino[(int)input.Build] * Milli;
                    Add(input.Build, false);
                    Emit("build", Kinds.Id(input.Build));
                }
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

            if (--envTimer <= 0)
            {
                NewEnvironment();
                Emit("environment", "food " + Food + "%, oxygen " + OxygenOutside + "%");
            }

            // Transport and machines, in a fixed order: import, mitochondria, upkeep, ERs, ribosomes, nucleus. A machine
            // does nothing in a step where an input is short or its product is full (ATP and lipids at storage,
            // proteins at divideProteins).
            int cap = Storage;
            Glucose += Count(Kind.Transporter) * Tuning.ImportGlucose * Food / 100;
            Amino += Count(Kind.Transporter) * Tuning.ImportAmino * Food / 100;
            Nucleotides += Count(Kind.Transporter) * Tuning.ImportNucleotide * Food / 100;
            Oxygen += Tuning.OxygenInflow * OxygenOutside / 100;
            for (int i = 0; i < Count(Kind.Mitochondrion); i++)
            {
                if (Atp >= cap || Glucose < Tuning.MitoGlucose || Oxygen < Tuning.MitoOxygen) break;
                Glucose -= Tuning.MitoGlucose;
                Oxygen -= Tuning.MitoOxygen;
                Atp += Tuning.MitoAtp;
            }
            int upkeep = Organelles.Count * Tuning.UpkeepAtp + Viruses.Count * Tuning.VirusDrainAtp;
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
            // ERs before ribosomes: when ATP is short, lipids are served first.
            for (int i = 0; i < Count(Kind.Er); i++)
            {
                if (Lipids >= cap || Glucose < Tuning.ErUseGlucose || Atp < Tuning.ErUseAtp) break;
                Glucose -= Tuning.ErUseGlucose;
                Atp -= Tuning.ErUseAtp;
                Lipids += Tuning.ErMakeLipid;
            }
            for (int i = 0; i < Count(Kind.Ribosome); i++)
            {
                if (Proteins >= Tuning.DivideProteins || Amino < Tuning.RiboAmino || Atp < Tuning.RiboAtp) break;
                Amino -= Tuning.RiboAmino;
                Atp -= Tuning.RiboAtp;
                Proteins = Math.Min(Tuning.DivideProteins, Proteins + Tuning.RiboProtein);
            }
            StepNucleus();
            Glucose = Math.Min(Glucose, cap);
            Oxygen = Math.Min(Oxygen, cap);
            Atp = Math.Min(Atp, cap);
            Amino = Math.Min(Amino, cap);
            Lipids = Math.Min(Lipids, cap);
            Nucleotides = Math.Min(Nucleotides, cap);

            StepViruses();
            StepHealth();
            if (End == Outcome.None && Proteins >= Tuning.DivideProteins)
            {
                if (Lipids >= Tuning.DivideLipids * Milli && DnaFull)
                {
                    Proteins = 0;
                    Lipids -= Tuning.DivideLipids * Milli;
                    DnaCopied = 0;   // the nucleus starts the next copy on the next step
                    WaitingForLipids = false;
                    Divisions++;
                    Emit("divide", Divisions + " of " + Tuning.GoalDivisions);
                    if (Divisions >= Tuning.GoalDivisions)
                    {
                        Emit("goal", "multicellular");
                        End = Outcome.Complete;
                    }
                }
                else
                {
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
            }
            Frame++;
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
            else if (!DnaFull)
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
            int lysosomes = Count(Kind.Lysosome);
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
                if (Random.Chance(Tuning.VirusChance) && Viruses.Count < Tuning.VirusMax)
                {
                    Viruses.Add(new Virus(nextId++));
                    Emit("virus");
                }
            }
        }

        void StepHealth()
        {
            if (Starving) Health = Math.Max(0, Health - Tuning.StarveDamage);
            else Health = Math.Min(FullHealth, Health + Tuning.Heal);
            if (Health > 0) return;
            if (Tuning.CanDie)
            {
                Deaths++;
                Emit("death");
                Emit("fail", "the cell died");
                End = Outcome.Fail;
                return;
            }
            Setbacks++;
            for (int i = Organelles.Count - 1; i >= 0; i--)
            {
                if (Organelles[i].Starter) continue;
                counts[(int)Organelles[i].Kind]--;
                Emit("setback", Kinds.Id(Organelles[i].Kind) + " broke down");
                Organelles.RemoveAt(i);
                Health = Tuning.SetbackHealth;
                return;
            }
            Emit("setback", "the cell recovers");
            Health = Tuning.SetbackHealth;
        }

        void Add(Kind k, bool starter)
        {
            Organelles.Add(new Organelle(nextId++, k, starter));
            counts[(int)k]++;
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
                h.Add(virusTimer);
                h.Add(lysosomeTimer);
                h.Add(nextId);
            }
            h.Add((int)End);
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
            h.Add(WaitingForDna);
            foreach (Kind k in Kinds.All)
                if (Kinds.HasGene(k)) h.Add(geneRead[(int)k]);
            h.Add((int)Reading);
            h.Add(GeneRead);
            h.Add(Divisions);
            h.Add(Health);
            h.Add(Starving);
            h.Add(Deaths);
            h.Add(Setbacks);
            h.Add(Food);
            h.Add(OxygenOutside);
            h.Add(Organelles.Count);
            foreach (Organelle o in Organelles)
            {
                h.Add(o.Id);
                h.Add((int)o.Kind);
                h.Add(o.Starter);
            }
            h.Add(Viruses.Count);
            foreach (Virus v in Viruses)
            {
                h.Add(v.Id);
                if (withClock) h.Add(v.Age);
            }
            return h;
        }

        public string Checksum() { return StateHash(true).Hex; }
    }
}
