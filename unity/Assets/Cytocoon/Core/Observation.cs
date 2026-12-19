using System;
using System.Collections.Generic;

namespace Cytocoon.Core
{
    /// <summary>
    /// What the player sees: the HUD (the six molecules, storage, proteins, room, health, the outside, the nucleus's genes and DNA copy), the organelles and viruses
    /// in the cell, and the numbers of the info windows (build costs, what each machine makes and uses).
    /// Bots read only this, and the Unity view draws only this. It never changes the game.
    /// </summary>
    public sealed class Observation
    {
        readonly Game g;

        public Observation(Game game) { g = game; }

        public int Frame { get { return g.Frame; } }
        public Difficulty Difficulty { get { return g.Tuning.Difficulty; } }
        public bool Over { get { return g.End != Outcome.None; } }
        public Outcome End { get { return g.End; } }

        /// <summary>Whole molecules, as the HUD shows them.</summary>
        public int Glucose { get { return g.Glucose / Game.Milli; } }
        public int Oxygen { get { return g.Oxygen / Game.Milli; } }
        public int Atp { get { return g.Atp / Game.Milli; } }
        public int Amino { get { return g.Amino / Game.Milli; } }
        public int Lipids { get { return g.Lipids / Game.Milli; } }
        public int Nucleotides { get { return g.Nucleotides / Game.Milli; } }
        public int Storage { get { return g.Storage / Game.Milli; } }

        /// <summary>The amount of one of the six molecules, in whole molecules.</summary>
        public int Amount(Molecule m)
        {
            switch (m)
            {
                case Molecule.Glucose: return Glucose;
                case Molecule.Oxygen: return Oxygen;
                case Molecule.Amino: return Amino;
                case Molecule.Atp: return Atp;
                case Molecule.Lipids: return Lipids;
                default: return Nucleotides;
            }
        }

        /// <summary>Proteins towards the next division, in percent of divideProteins.</summary>
        public int ProteinPercent { get { return (int)((long)g.Proteins * 100 / g.Tuning.DivideProteins); } }
        /// <summary>Lipids one division takes, in whole molecules.</summary>
        public int DivideLipids { get { return g.Tuning.DivideLipids; } }
        /// <summary>True while proteins are ready and the division waits for lipids.</summary>
        public bool WaitingForLipids { get { return g.WaitingForLipids; } }
        /// <summary>Lipids one more room costs, in whole molecules, and whether the grow input would work now.</summary>
        public int GrowCost { get { return g.Tuning.GrowLipids; } }
        public bool CanGrow { get { return g.CanGrow; } }
        public int Divisions { get { return g.Divisions; } }
        public int GoalDivisions { get { return g.Tuning.GoalDivisions; } }
        /// <summary>Health in tenths of a percent (0..1000).</summary>
        public int Health { get { return g.Health; } }
        public bool Starving { get { return g.Starving; } }

        public int FoodPercent { get { return g.Food; } }
        public int OxygenPercent { get { return g.OxygenOutside; } }

        public int Viruses { get { return g.Viruses.Count; } }
        public int Count(Kind k) { return g.Count(k); }
        public int Organelles { get { return g.Organelles.Count; } }
        /// <summary>The room: how many organelles the cell holds now, and the most the membrane can grow to.</summary>
        public int Space { get { return g.Space; } }
        public int SpaceMax { get { return g.Tuning.SpaceMax; } }

        /// <summary>Kinds and ids of the organelles in build order (for drawing).</summary>
        public IEnumerable<Organelle> OrganelleList() { return g.Organelles; }
        public IEnumerable<Virus> VirusList() { return g.Viruses; }

        public bool CanBuild(Kind k) { return g.CanBuild(k); }

        // The nucleus (job 066): genes and the DNA copy.
        /// <summary>False only for a kind whose gene the nucleus has not read yet; such a kind cannot be built.</summary>
        public bool Unlocked(Kind k) { return g.Unlocked(k); }
        /// <summary>True for the kinds that need a gene read (the vacuole and the lysosome).</summary>
        public bool HasGene(Kind k) { return Kinds.HasGene(k); }
        /// <summary>Nucleotides the gene of a kind takes, in whole molecules; 0 for a kind without a gene.</summary>
        public int GeneCost(Kind k) { return Kinds.HasGene(k) ? g.Tuning.GeneCost[(int)k] : 0; }
        /// <summary>True when the gene pick of a kind would work now.</summary>
        public bool CanPickGene(Kind k) { return g.CanPickGene(k); }
        /// <summary>The kind whose gene the nucleus reads now, or None.</summary>
        public Kind Reading { get { return g.Reading; } }
        /// <summary>How much of the gene being read is read, in percent (0 while none is read).</summary>
        public int ReadPercent
        {
            get { return g.Reading == Kind.None ? 0 : (int)((long)g.GeneRead * 100 / ((long)g.Tuning.GeneCost[(int)g.Reading] * Game.Milli)); }
        }
        /// <summary>The DNA copy for the next division, in percent and in whole nucleotides, and what a full copy takes.</summary>
        public int DnaPercent { get { return (int)((long)g.DnaCopied * 100 / g.DnaNeeded); } }
        public int DnaCopied { get { return g.DnaCopied / Game.Milli; } }
        public int DivideNucleotides { get { return g.Tuning.DivideNucleotides; } }
        public bool DnaFull { get { return g.DnaFull; } }
        /// <summary>True exactly while proteins are ready and the division waits for the DNA copy.</summary>
        public bool WaitingForDna { get { return g.WaitingForDna; } }
        /// <summary>True when the nucleus reads no gene and its DNA copy is full.</summary>
        public bool NucleusIdle { get { return g.NucleusIdle; } }
        /// <summary>Nucleotides the nucleus takes per step now, in milli-molecules (0 when idle or the store is empty).</summary>
        public int NucleusTake { get { return g.NucleusTake; } }
        // Placement, tracks and logistics (job 067). Spots and sizes are rule units, hundredths of a world unit.
        /// <summary>Built organelles of a kind (Count includes the ones under construction).</summary>
        public int Built(Kind k) { return g.Built(k); }
        /// <summary>Rule 2's check of a place, with the spot it would use; changes nothing.</summary>
        public PlaceResult PlaceCheck(Kind k, int x, int y) { return g.CheckPlace(k, x, y); }
        /// <summary>Rule 2's spot check alone (nucleus, wall, crowded, not-wall), without the costs.</summary>
        public PlaceResult SpotCheck(Kind k, int x, int y) { return g.CheckSpot(k, x, y); }
        /// <summary>Rule 5's candidate spots of a kind, in order.</summary>
        public List<Spot> Candidates(Kind k) { return g.Candidates(k); }
        /// <summary>Rule 5's auto spot of a kind with the costs (what input codes 1 to 6 would do).</summary>
        public PlaceResult AutoCheck(Kind k) { return g.CheckAuto(k); }
        /// <summary>Footprint radius of a kind.</summary>
        public int Size(Kind k) { return g.Tuning.Size[(int)k]; }
        public int WallRadius { get { return g.Tuning.WallRadius; } }
        public int WallBand { get { return g.Tuning.WallBand; } }
        public int NucleusRadius { get { return g.Tuning.NucleusRadius; } }
        public int PlaceGap { get { return g.Tuning.PlaceGap; } }
        public int BuildFrames { get { return g.Tuning.BuildFrames; } }
        public int ParcelSteps { get { return g.Tuning.ParcelSteps; } }
        /// <summary>Construction done of an organelle, in percent (100 once built).</summary>
        public int BuildPercent(Organelle o)
        {
            return o.Built || g.Tuning.BuildFrames == 0 ? 100 : Math.Max(0, Math.Min(99, (g.Tuning.BuildFrames - o.BuildLeft) * 100 / g.Tuning.BuildFrames));
        }
        /// <summary>The organelle with an id; false when there is none.</summary>
        public bool Find(int id, out Organelle o)
        {
            int i = g.IndexOf(id);
            o = i >= 0 ? g.Organelles[i] : default(Organelle);
            return i >= 0;
        }
        /// <summary>The tracks in the order they were laid.</summary>
        public IEnumerable<Track> TrackList() { return g.Tracks; }
        public int Tracks { get { return g.Tracks.Count; } }
        public int TrackMax { get { return g.Tuning.TrackMax; } }
        /// <summary>Rule 7's check of a track: null when allowed, else the reason; with its length and cost.</summary>
        public string TrackCheck(int a, int b, out int length, out int cost) { return g.CheckTrack(a, b, out length, out cost); }
        /// <summary>The amino acids a track of this length costs, and what its removal gives back.</summary>
        public int TrackCost(int length) { return g.TrackCost(length); }
        public int TrackRefund(int cost) { return g.TrackRefund(cost); }
        /// <summary>Amino acids a track costs per world unit of length.</summary>
        public int TrackAminoPerUnit { get { return g.Tuning.TrackAminoPerUnit; } }
        /// <summary>The shipments on their way, in the order they were sent.</summary>
        public IEnumerable<Shipment> ShipmentList() { return g.Shipments; }
        /// <summary>Rule 12's supply of an organelle in percent (100 for a kind that keeps no stock, and for an unknown id).</summary>
        public int Supply(int id)
        {
            int i = g.IndexOf(id);
            return i < 0 ? 100 : g.Supply(i);
        }
        /// <summary>Rule 11's route to an organelle for an input, or null (no such organelle, or no stock of it).</summary>
        public Route RouteTo(int id, Molecule m)
        {
            int i = g.IndexOf(id);
            return i < 0 ? null : g.RouteTo(i, m);
        }
        /// <summary>The inputs a kind keeps a stock of, in molecule order.</summary>
        public Molecule[] Inputs(Kind k) { return Game.Inputs(k); }

        public int CostAtp(Kind k) { return g.Tuning.CostAtp[(int)k]; }
        public int CostAmino(Kind k) { return g.Tuning.CostAmino[(int)k]; }

        // The info window figures, in milli-molecules per step at the current outside.
        public int GlucoseIn { get { return g.Count(Kind.Transporter) * g.Tuning.ImportGlucose * g.Food / 100; } }
        /// <summary>Mitochondria plus ERs.</summary>
        public int GlucoseUse { get { return g.Count(Kind.Mitochondrion) * g.Tuning.MitoGlucose + g.Count(Kind.Er) * g.Tuning.ErUseGlucose; } }
        public int OxygenIn { get { return g.Tuning.OxygenInflow * g.OxygenOutside / 100; } }
        public int OxygenUse { get { return g.Count(Kind.Mitochondrion) * g.Tuning.MitoOxygen; } }
        public int AminoIn { get { return g.Count(Kind.Transporter) * g.Tuning.ImportAmino * g.Food / 100; } }
        public int AminoUse { get { return g.Count(Kind.Ribosome) * g.Tuning.RiboAmino; } }
        public int NucleotidesIn { get { return g.Count(Kind.Transporter) * g.Tuning.ImportNucleotide * g.Food / 100; } }
        public int LipidsMade { get { return g.Count(Kind.Er) * g.Tuning.ErMakeLipid; } }
        public int AtpMade { get { return g.Count(Kind.Mitochondrion) * g.Tuning.MitoAtp; } }
        /// <summary>Ribosomes, ERs, upkeep and viruses.</summary>
        public int AtpUse
        {
            get
            {
                return g.Count(Kind.Ribosome) * g.Tuning.RiboAtp + g.Count(Kind.Er) * g.Tuning.ErUseAtp + g.Organelles.Count * g.Tuning.UpkeepAtp
                       + g.Viruses.Count * g.Tuning.VirusDrainAtp;
            }
        }
    }
}
