using System;
using System.Collections.Generic;

namespace Cytocoon.Core
{
    /// <summary>
    /// What the player sees: the HUD (the six molecules, storage, proteins, room, health, the outside, the nucleus's genes and DNA copy), the organelles and viruses
    /// in the cell, and the numbers of the info windows (build costs, what each machine makes and uses).
    /// Since job 068 it is one cell's view: <see cref="Cell"/> gives the others, and the colony's own facts (the cells,
    /// the gluing of the seams, what passes through the walls) are the same in all of them.
    /// Bots read only this, and the Unity view draws only this. It never changes the game.
    /// </summary>
    public sealed class Observation
    {
        readonly Game colony;
        readonly Cell c;
        /// <summary>One observation per cell, in order of birth; shared by all of them.</summary>
        readonly List<Observation> all;

        /// <summary>The view of cell 1.</summary>
        public Observation(Game game) : this(game, game.Cells[0], new List<Observation>()) { all.Add(this); }

        Observation(Game game, Cell cell, List<Observation> cells) { colony = game; c = cell; all = cells; }

        // The colony (job 068).
        /// <summary>How many cells there are now, and how many the colony grows to.</summary>
        public int Cells { get { return colony.Cells.Count; } }
        public int GoalCells { get { return colony.Tuning.GoalCells; } }

        /// <summary>The view of a cell, counted from 0.</summary>
        public Observation Cell(int index)
        {
            while (all.Count < colony.Cells.Count) all.Add(new Observation(colony, colony.Cells[all.Count], all));
            return all[index];
        }

        /// <summary>This cell's number, 1 to 4 in order of birth, and its place in the square (<see cref="Places"/>).</summary>
        public int Number { get { return c.Number; } }
        public int Place { get { return c.Place; } }
        /// <summary>Steps since this cell was born.</summary>
        public int Age { get { return colony.Frame - c.BornFrame; } }
        /// <summary>True when this cell will not divide again: its ribosomes rest and it copies no DNA.</summary>
        public bool Finished { get { return c.Finished; } }
        // The finale (job 076).
        /// <summary>True from the step after "goal" until the run ends: the ribosomes glue the seams.</summary>
        public bool Gluing { get { return colony.Gluing; } }
        /// <summary>True from the "goal" event on.</summary>
        public bool GoalReached { get { return colony.GoalReached; } }
        /// <summary>The seams of the colony (touching pairs whose places both hold a cell), and how many are glued.</summary>
        public int Seams { get { return colony.Seams; } }
        public int SeamsGlued { get { return colony.SeamsGlued; } }
        /// <summary>True when the pair is a seam.</summary>
        public bool IsSeam(int pair) { return colony.IsSeam(pair); }
        /// <summary>A seam's glue in percent of its need, rounded down; 0 for a pair that is no seam.</summary>
        public int SeamPercent(int pair) { return colony.IsSeam(pair) ? (int)((long)colony.Glue(pair) * 100 / colony.SeamNeed) : 0; }
        /// <summary>A seam's glue as a fraction of its need, 0 to 1, for the view.</summary>
        public double SeamFraction(int pair) { return colony.IsSeam(pair) ? (double)colony.Glue(pair) / colony.SeamNeed : 0; }
        public bool SeamGlued(int pair) { return colony.SeamGlued(pair); }
        /// <summary>True while this cell glues (a seam of it is not yet glued), and true once all its seams are glued.</summary>
        public bool CellGluing { get { return c.Gluing; } }
        public bool CellGlued { get { return c.Glued; } }
        /// <summary>The glue of this cell's own seams in percent of their total need, rounded down.</summary>
        public int CellSeamPercent { get { return c.SeamPercent; } }
        /// <summary>What passed across a touching pair in the last step, in milli-molecules; above 0 from its first place to its second.</summary>
        public int Passed(int pair, Molecule m) { return colony.Passed[pair * Sharing.Molecules + (int)m]; }
        /// <summary>The index of the cell at a place, or -1.</summary>
        public int IndexAt(int place)
        {
            for (int i = 0; i < colony.Cells.Count; i++) if (colony.Cells[i].Place == place) return i;
            return -1;
        }

        public int Frame { get { return colony.Frame; } }
        public Difficulty Difficulty { get { return colony.Tuning.Difficulty; } }
        public bool Over { get { return colony.End != Outcome.None; } }
        public Outcome End { get { return colony.End; } }

        /// <summary>Whole molecules, as the HUD shows them.</summary>
        public int Glucose { get { return c.Glucose / Game.Milli; } }
        public int Oxygen { get { return c.Oxygen / Game.Milli; } }
        public int Atp { get { return c.Atp / Game.Milli; } }
        public int Amino { get { return c.Amino / Game.Milli; } }
        public int Lipids { get { return c.Lipids / Game.Milli; } }
        public int Nucleotides { get { return c.Nucleotides / Game.Milli; } }
        public int Storage { get { return c.Storage / Game.Milli; } }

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
        public int ProteinPercent { get { return (int)((long)c.Proteins * 100 / colony.Tuning.DivideProteins); } }
        /// <summary>Lipids one division takes, in whole molecules.</summary>
        public int DivideLipids { get { return colony.Tuning.DivideLipids; } }
        /// <summary>True while proteins are ready and the division waits for lipids.</summary>
        public bool WaitingForLipids { get { return c.WaitingForLipids; } }
        /// <summary>Lipids one more room costs, in whole molecules, and whether the grow input would work now.</summary>
        public int GrowCost { get { return colony.Tuning.GrowLipids; } }
        public bool CanGrow { get { return c.CanGrow; } }
        /// <summary>Health in tenths of a percent (0..1000).</summary>
        public int Health { get { return c.Health; } }
        public bool Starving { get { return c.Starving; } }

        public int FoodPercent { get { return colony.Food; } }
        public int OxygenPercent { get { return colony.OxygenOutside; } }

        public int Viruses { get { return c.Viruses.Count; } }

        // Toxins and the peroxisome (job 070).
        /// <summary>The colony's toxin spell phase, and the steps left in it (0 while clear).</summary>
        public ToxinPhase ToxinPhase { get { return colony.Toxins.Phase; } }
        public int ToxinPhaseLeft { get { return colony.Toxins.Left; } }
        /// <summary>Steps a spell is coming before it seeps, for the haze that thickens over them.</summary>
        public int ToxinWarnFrames { get { return colony.Tuning.ToxinWarnFrames; } }
        /// <summary>This cell's toxins: whole, and in milli-toxins.</summary>
        public int Toxins { get { return c.WholeToxins; } }
        public int MilliToxins { get { return c.Toxins; } }
        /// <summary>The slow of this cell's machines now, in percent, and whether it is poisoned.</summary>
        public int Slow { get { return c.Slow; } }
        public bool Poisoned { get { return c.Poisoned; } }
        /// <summary>Whole toxins where the slow starts, where harm starts, and the most a cell holds.</summary>
        public int ToxinSlowFrom { get { return colony.Tuning.ToxinSlowFrom; } }
        public int ToxinHarmFrom { get { return colony.Tuning.ToxinHarmFrom; } }
        public int ToxinMax { get { return colony.Tuning.ToxinMax; } }
        /// <summary>The most slow, in percent.</summary>
        public int ToxinSlowMax { get { return colony.Tuning.ToxinSlowMax; } }
        /// <summary>The most milli-toxins one peroxisome breaks down per step, and the milli-oxygen it uses at that rate.</summary>
        public int PeroxisomeToxin { get { return colony.Tuning.PeroxisomeToxin; } }
        public int PeroxisomeOxygen { get { return colony.Tuning.PeroxisomeOxygen; } }
        public int Count(Kind k) { return c.Count(k); }
        public int Organelles { get { return c.Organelles.Count; } }
        /// <summary>The room: how many organelles the cell holds now, and the most the membrane can grow to.</summary>
        public int Space { get { return c.Space; } }
        public int SpaceMax { get { return colony.Tuning.SpaceMax; } }

        /// <summary>Kinds and ids of the organelles in build order (for drawing).</summary>
        public IEnumerable<Organelle> OrganelleList() { return c.Organelles; }
        public IEnumerable<Virus> VirusList() { return c.Viruses; }

        public bool CanBuild(Kind k) { return c.CanBuild(k); }

        // The nucleus (job 066): genes and the DNA copy.
        /// <summary>False only for a kind whose gene the nucleus has not read yet; such a kind cannot be built.</summary>
        public bool Unlocked(Kind k) { return c.Unlocked(k); }
        /// <summary>True for the kinds that need a gene read (the vacuole and the lysosome).</summary>
        public bool HasGene(Kind k) { return Kinds.HasGene(k); }
        /// <summary>Nucleotides the gene of a kind takes, in whole molecules; 0 for a kind without a gene.</summary>
        public int GeneCost(Kind k) { return Kinds.HasGene(k) ? colony.Tuning.GeneCost[(int)k] : 0; }
        /// <summary>True when the gene pick of a kind would work now.</summary>
        public bool CanPickGene(Kind k) { return c.CanPickGene(k); }
        /// <summary>The kind whose gene the nucleus reads now, or None.</summary>
        public Kind Reading { get { return c.Reading; } }
        /// <summary>How much of the gene being read is read, in percent (0 while none is read).</summary>
        public int ReadPercent
        {
            get { return c.Reading == Kind.None ? 0 : (int)((long)c.GeneRead * 100 / ((long)colony.Tuning.GeneCost[(int)c.Reading] * Game.Milli)); }
        }
        /// <summary>The DNA copy for the next division, in percent and in whole nucleotides, and what a full copy takes.</summary>
        public int DnaPercent { get { return (int)((long)c.DnaCopied * 100 / c.DnaNeeded); } }
        public int DnaCopied { get { return c.DnaCopied / Game.Milli; } }
        public int DivideNucleotides { get { return colony.Tuning.DivideNucleotides; } }
        public bool DnaFull { get { return c.DnaFull; } }
        /// <summary>True exactly while proteins are ready and the division waits for the DNA copy.</summary>
        public bool WaitingForDna { get { return c.WaitingForDna; } }
        /// <summary>True when the nucleus reads no gene and its DNA copy is full, or the cell needs none any more.</summary>
        public bool NucleusIdle { get { return c.NucleusIdle; } }
        /// <summary>Nucleotides the nucleus takes per step now, in milli-molecules (0 when idle or the store is empty).</summary>
        public int NucleusTake { get { return c.NucleusTake; } }
        // Placement, tracks and logistics (job 067). Spots and sizes are rule units, hundredths of a world unit.
        /// <summary>Built organelles of a kind (Count includes the ones under construction).</summary>
        public int Built(Kind k) { return c.Built(k); }
        /// <summary>Rule 2's check of a place, with the spot it would use; changes nothing.</summary>
        public PlaceResult PlaceCheck(Kind k, int x, int y) { return c.CheckPlace(k, x, y); }
        /// <summary>Rule 2's spot check alone (nucleus, wall, crowded, not-wall), without the costs.</summary>
        public PlaceResult SpotCheck(Kind k, int x, int y) { return c.CheckSpot(k, x, y); }
        /// <summary>Rule 5's candidate spots of a kind, in order.</summary>
        public List<Spot> Candidates(Kind k) { return c.Candidates(k); }
        /// <summary>Rule 5's auto spot of a kind with the costs (what input codes 1 to 6 would do).</summary>
        public PlaceResult AutoCheck(Kind k) { return c.CheckAuto(k); }
        /// <summary>Footprint radius of a kind.</summary>
        public int Size(Kind k) { return colony.Tuning.Size[(int)k]; }
        public int WallRadius { get { return colony.Tuning.WallRadius; } }
        public int WallBand { get { return colony.Tuning.WallBand; } }
        public int NucleusRadius { get { return colony.Tuning.NucleusRadius; } }
        public int PlaceGap { get { return colony.Tuning.PlaceGap; } }
        public int BuildFrames { get { return colony.Tuning.BuildFrames; } }
        public int ParcelSteps { get { return colony.Tuning.ParcelSteps; } }
        /// <summary>Construction done of an organelle, in percent (100 once built).</summary>
        public int BuildPercent(Organelle o)
        {
            return o.Built || colony.Tuning.BuildFrames == 0 ? 100 : Math.Max(0, Math.Min(99, (colony.Tuning.BuildFrames - o.BuildLeft) * 100 / colony.Tuning.BuildFrames));
        }
        /// <summary>The organelle with an id; false when there is none.</summary>
        public bool Find(int id, out Organelle o)
        {
            int i = c.IndexOf(id);
            o = i >= 0 ? c.Organelles[i] : default(Organelle);
            return i >= 0;
        }
        /// <summary>The tracks in the order they were laid.</summary>
        public IEnumerable<Track> TrackList() { return c.Tracks; }
        public int Tracks { get { return c.Tracks.Count; } }
        public int TrackMax { get { return colony.Tuning.TrackMax; } }
        /// <summary>Rule 7's check of a track: null when allowed, else the reason; with its length and cost.</summary>
        public string TrackCheck(int a, int b, out int length, out int cost) { return c.CheckTrack(a, b, out length, out cost); }
        /// <summary>The amino acids a track of this length costs, and what its removal gives back.</summary>
        public int TrackCost(int length) { return c.TrackCost(length); }
        public int TrackRefund(int cost) { return c.TrackRefund(cost); }
        /// <summary>Amino acids a track costs per world unit of length.</summary>
        public int TrackAminoPerUnit { get { return colony.Tuning.TrackAminoPerUnit; } }
        /// <summary>The shipments on their way, in the order they were sent.</summary>
        public IEnumerable<Shipment> ShipmentList() { return c.Shipments; }
        /// <summary>Rule 12's supply of an organelle in percent (100 for a kind that keeps no stock, and for an unknown id).</summary>
        public int Supply(int id)
        {
            int i = c.IndexOf(id);
            return i < 0 ? 100 : c.Supply(i);
        }
        /// <summary>Rule 11's route to an organelle for an input, or null (no such organelle, or no stock of it).</summary>
        public Route RouteTo(int id, Molecule m)
        {
            int i = c.IndexOf(id);
            return i < 0 ? null : c.RouteTo(i, m);
        }
        /// <summary>The inputs a kind keeps a stock of, in molecule order.</summary>
        public Molecule[] Inputs(Kind k) { return Core.Cell.Inputs(k); }

        public int CostAtp(Kind k) { return colony.Tuning.CostAtp[(int)k]; }
        public int CostAmino(Kind k) { return colony.Tuning.CostAmino[(int)k]; }

        // The info window figures, in milli-molecules per step at the current outside.
        public int GlucoseIn { get { return c.Count(Kind.Transporter) * colony.Tuning.ImportGlucose * colony.Food / 100; } }
        /// <summary>Mitochondria plus ERs.</summary>
        public int GlucoseUse { get { return c.Count(Kind.Mitochondrion) * colony.Tuning.MitoGlucose + c.Count(Kind.Er) * colony.Tuning.ErUseGlucose; } }
        public int OxygenIn { get { return colony.Tuning.OxygenInflow * colony.OxygenOutside / 100; } }
        /// <summary>Mitochondria, plus built peroxisomes at their full rate (job 070).</summary>
        public int OxygenUse { get { return c.Count(Kind.Mitochondrion) * colony.Tuning.MitoOxygen + c.Built(Kind.Peroxisome) * colony.Tuning.PeroxisomeOxygen; } }
        public int AminoIn { get { return c.Count(Kind.Transporter) * colony.Tuning.ImportAmino * colony.Food / 100; } }
        /// <summary>Ribosomes that work: none in a cell that finished dividing and is not gluing (job 076).</summary>
        int Ribosomes { get { return c.Finished && !c.Gluing ? 0 : c.Count(Kind.Ribosome); } }
        public int AminoUse { get { return Ribosomes * (c.Gluing ? colony.Tuning.GlueAmino : colony.Tuning.RiboAmino); } }
        public int NucleotidesIn { get { return c.Count(Kind.Transporter) * colony.Tuning.ImportNucleotide * colony.Food / 100; } }
        public int LipidsMade { get { return c.Count(Kind.Er) * colony.Tuning.ErMakeLipid; } }
        public int AtpMade { get { return c.Count(Kind.Mitochondrion) * colony.Tuning.MitoAtp; } }
        /// <summary>Ribosomes, ERs, upkeep and viruses.</summary>
        public int AtpUse
        {
            get
            {
                return Ribosomes * (c.Gluing ? colony.Tuning.GlueAtp : colony.Tuning.RiboAtp) + c.Count(Kind.Er) * colony.Tuning.ErUseAtp + c.Organelles.Count * colony.Tuning.UpkeepAtp
                       + c.Viruses.Count * colony.Tuning.VirusDrainAtp;
            }
        }
    }
}
