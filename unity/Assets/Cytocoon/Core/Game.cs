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
    /// its product is full. Nucleotides are only stored: the nucleus spends them in a later job.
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

        public bool CanBuild(Kind k)
        {
            if (k == Kind.None || End != Outcome.None) return false;
            return Organelles.Count < Space && Atp >= Tuning.CostAtp[(int)k] * Milli && Amino >= Tuning.CostAmino[(int)k] * Milli;
        }

        public void Emit(string type, string detail = null) { Events.Add(new GameEvent(Frame, type, detail)); }

        /// <summary>One fixed update with one input.</summary>
        public void Step(InputFrame input)
        {
            if (End != Outcome.None) return;
            if (input.Grow)
            {
                if (input.Build != Kind.None) throw new ArgumentException("a step carries a build or a grow, not both");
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

            if (--envTimer <= 0)
            {
                NewEnvironment();
                Emit("environment", "food " + Food + "%, oxygen " + OxygenOutside + "%");
            }

            // Transport and machines, in a fixed order: import, mitochondria, upkeep, ERs, ribosomes. A machine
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
                if (Lipids >= Tuning.DivideLipids * Milli)
                {
                    Proteins = 0;
                    Lipids -= Tuning.DivideLipids * Milli;
                    WaitingForLipids = false;
                    Divisions++;
                    Emit("divide", Divisions + " of " + Tuning.GoalDivisions);
                    if (Divisions >= Tuning.GoalDivisions)
                    {
                        Emit("goal", "multicellular");
                        End = Outcome.Complete;
                    }
                }
                else if (!WaitingForLipids)
                {
                    // The wait begins: ribosomes are paused (proteins are full) until the ER has made the lipids.
                    WaitingForLipids = true;
                    Emit("lipids-short", "needs " + Tuning.DivideLipids + " lipids to divide");
                }
            }
            Frame++;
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
