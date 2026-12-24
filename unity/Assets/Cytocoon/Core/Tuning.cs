using System;
using System.Collections.Generic;
using System.Globalization;

namespace Cytocoon.Core
{
    public enum Difficulty { Easy, Normal, Hard }

    /// <summary>
    /// The tunables of the rules, read from data/tuning.txt: "key = value" lines of whole numbers, '#' starts a
    /// comment, and "easy.key", "normal.key", "hard.key" override "key" on one difficulty. Molecule amounts are in
    /// milli-molecules (1000 = one molecule) unless the key ends in a cost or storage size, which are whole
    /// molecules; rates are per fixed step (60 per second); percentages are whole percent.
    /// </summary>
    public sealed class Tuning
    {
        public readonly Difficulty Difficulty;
        public readonly int DivideProteins, DivideLipids, SpaceBase, SpaceMax, GrowLipids, StorageBase, StoragePerVacuole;
        public readonly int StartGlucose, StartOxygen, StartAtp, StartAmino, StartLipids, StartNucleotides;
        public readonly int StartTransporters, StartMitochondria, StartRibosomes, StartErs;
        public readonly int ImportGlucose, ImportAmino, ImportNucleotide, OxygenInflow;
        public readonly int MitoGlucose, MitoOxygen, MitoAtp;
        public readonly int RiboAmino, RiboAtp, RiboProtein;
        public readonly int ErUseGlucose, ErUseAtp, ErMakeLipid;
        public readonly int UpkeepAtp, VirusDrainAtp;
        public readonly int StarveDamage, Heal, SetbackHealth;
        public readonly bool CanDie;
        public readonly int EnvFrames, FoodMin, FoodMax, OxygenMin, OxygenMax;
        public readonly int VirusCheckFrames, VirusChance, VirusMax, VirusLifeFrames, LysosomeFrames;
        /// <summary>Build costs in whole molecules, indexed by (int)Kind.</summary>
        public readonly int[] CostAtp = new int[Kinds.Count + 1], CostAmino = new int[Kinds.Count + 1];
        /// <summary>The nucleus (job 066): the most nucleotides it takes per step, and the whole nucleotides one DNA copy takes.</summary>
        public readonly int NucleusRate, DivideNucleotides;
        /// <summary>Nucleotides to read the gene of a kind, in whole molecules, indexed by (int)Kind; 0 for a kind without a gene.</summary>
        public readonly int[] GeneCost = new int[Kinds.Count + 1];

        // Placement and logistics (job 067). Positions and sizes are rule units, hundredths of a world unit.
        /// <summary>The circle the transporters stand on, and how far out a transporter click must be to snap to it.</summary>
        public readonly int WallRadius, WallBand;
        /// <summary>The nucleus disc: no organelle and no track inside it.</summary>
        public readonly int NucleusRadius;
        /// <summary>The least free floor between two footprints, and between a footprint and the nucleus or the transporter ring.</summary>
        public readonly int PlaceGap;
        /// <summary>Footprint radius of each kind, indexed by (int)Kind ("&lt;kind id&gt;Size").</summary>
        public readonly int[] Size = new int[Kinds.Count + 1];
        /// <summary>Steps an organelle is under construction.</summary>
        public readonly int BuildFrames;
        /// <summary>One shipment carries this many runs' worth of an input.</summary>
        public readonly int ParcelSteps;
        /// <summary>Steps per world unit of drift and of a track, and the longest any trip takes.</summary>
        public readonly int DiffuseFrames, TrackFrames, TripMaxFrames;
        /// <summary>Amino acids a track costs per world unit, the share of it given back on removal, and the most tracks.</summary>
        public readonly int TrackAminoPerUnit, TrackRefundPercent, TrackMax;

        // The colony (job 068).
        /// <summary>How many cells the colony grows to.</summary>
        public readonly int GoalCells;

        // The finale (job 076): ribosomes of a full colony glue the touching walls.
        /// <summary>Whole adhesion proteins one seam needs to be glued.</summary>
        public readonly int GlueSeam;
        /// <summary>Milli-amino acids and milli-ATP one ribosome step of gluing uses, and the milli-adhesion proteins it adds.</summary>
        public readonly int GlueAmino, GlueAtp, GlueMake;
        /// <summary>The most of one molecule that passes a touching wall per step, in milli-molecules; 0 turns sharing off.</summary>
        public readonly int ShareRate;
        /// <summary>A cell gives only what it holds above this share of its storage.</summary>
        public readonly int ShareKeepPercent;

        // Toxins and the peroxisome (job 070). Toxin amounts are milli-toxins per step unless the key says whole.
        /// <summary>Steps before the first spell roll, steps between rolls, and the percent chance a roll brings a spell.</summary>
        public readonly int ToxinGraceFrames, ToxinCheckFrames, ToxinChance;
        /// <summary>Steps a spell is coming (the haze gathers), then steps it seeps.</summary>
        public readonly int ToxinWarnFrames, ToxinSpellFrames;
        /// <summary>Milli-toxins per step that seep into every cell while seeping, and that a cell clears on its own.</summary>
        public readonly int ToxinSeep, ToxinDecay;
        /// <summary>Whole toxins: the most a cell holds, where slowing starts, and where harm starts.</summary>
        public readonly int ToxinMax, ToxinSlowFrom, ToxinHarmFrom;
        /// <summary>Percent of slow per whole toxin above <see cref="ToxinSlowFrom"/>, and the most slow.</summary>
        public readonly int ToxinSlowPerToxin, ToxinSlowMax;
        /// <summary>Health lost per step while poisoned.</summary>
        public readonly int ToxinDamage;
        /// <summary>The most milli-toxins one peroxisome breaks down per step, and the milli-oxygen it uses at that rate.</summary>
        public readonly int PeroxisomeToxin, PeroxisomeOxygen;

        /// <summary>The nearest distance from the centre a kind other than the transporter may stand at: nucleusRadius + size + placeGap.</summary>
        public int NearestRadius(Kind k) { return NucleusRadius + Size[(int)k] + PlaceGap; }

        /// <summary>The farthest distance from the centre a kind other than the transporter may stand at: wallRadius − transporterSize − size − placeGap.</summary>
        public int FarthestRadius(Kind k) { return WallRadius - Size[(int)Kind.Transporter] - Size[(int)k] - PlaceGap; }

        public static Difficulty ParseDifficulty(string s)
        {
            switch (s)
            {
                case "easy": return Difficulty.Easy;
                case "normal": return Difficulty.Normal;
                case "hard": return Difficulty.Hard;
                default: throw new FormatException("unknown difficulty '" + s + "' (easy, normal, hard)");
            }
        }

        public static string Name(Difficulty d) { return d == Difficulty.Easy ? "easy" : d == Difficulty.Hard ? "hard" : "normal"; }

        public static Tuning Parse(string text, Difficulty difficulty)
        {
            var values = new Dictionary<string, int>(StringComparer.Ordinal);
            int lineNo = 0;
            foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                lineNo++;
                string line = raw;
                int hash = line.IndexOf('#');
                if (hash >= 0) line = line.Substring(0, hash);
                line = line.Trim();
                if (line.Length == 0) continue;
                int eq = line.IndexOf('=');
                int v;
                if (eq < 0 || !int.TryParse(line.Substring(eq + 1).Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v))
                    throw new FormatException("tuning line " + lineNo + ": expected 'key = whole number'");
                values[line.Substring(0, eq).Trim()] = v;
            }
            return new Tuning(values, difficulty);
        }

        Tuning(Dictionary<string, int> v, Difficulty d)
        {
            Difficulty = d;
            string p = Name(d) + ".";
            Func<string, int> get = key =>
            {
                int x;
                if (v.TryGetValue(p + key, out x) || v.TryGetValue(key, out x))
                {
                    if (x < 0) throw new FormatException("tuning: '" + key + "' must not be negative");
                    return x;
                }
                throw new FormatException("tuning: missing '" + key + "'");
            };
            Func<string, int, int, int> ranged = (key, min, max) =>
            {
                int x = get(key);
                if (x < min || x > max) throw new FormatException("tuning: '" + key + "' must be " + min + ".." + max + ", not " + x);
                return x;
            };
            DivideProteins = get("divideProteins");
            DivideLipids = get("divideLipids");
            SpaceBase = get("spaceBase");
            SpaceMax = get("spaceMax");
            GrowLipids = get("growLipids");
            StorageBase = get("storageBase");
            StoragePerVacuole = get("storagePerVacuole");
            StartGlucose = get("startGlucose");
            StartOxygen = get("startOxygen");
            StartAtp = get("startAtp");
            StartAmino = get("startAmino");
            StartLipids = get("startLipids");
            StartNucleotides = get("startNucleotides");
            StartTransporters = get("startTransporters");
            StartMitochondria = get("startMitochondria");
            StartRibosomes = ranged("startRibosomes", 1, 3);
            StartErs = get("startErs");
            ImportGlucose = get("importGlucose");
            ImportAmino = get("importAmino");
            ImportNucleotide = get("importNucleotide");
            OxygenInflow = get("oxygenInflow");
            MitoGlucose = get("mitoGlucose");
            MitoOxygen = get("mitoOxygen");
            MitoAtp = get("mitoAtp");
            RiboAmino = get("riboAmino");
            RiboAtp = get("riboAtp");
            RiboProtein = get("riboProtein");
            ErUseGlucose = get("erUseGlucose");
            ErUseAtp = get("erUseAtp");
            ErMakeLipid = get("erMakeLipid");
            UpkeepAtp = get("upkeepAtp");
            VirusDrainAtp = get("virusDrainAtp");
            StarveDamage = get("starveDamage");
            Heal = get("heal");
            SetbackHealth = get("setbackHealth");
            CanDie = get("canDie") != 0;
            EnvFrames = get("envFrames");
            FoodMin = get("foodMin");
            FoodMax = get("foodMax");
            OxygenMin = get("oxygenMin");
            OxygenMax = get("oxygenMax");
            VirusCheckFrames = get("virusCheckFrames");
            VirusChance = get("virusChance");
            VirusMax = get("virusMax");
            VirusLifeFrames = get("virusLifeFrames");
            LysosomeFrames = get("lysosomeFrames");
            foreach (Kind k in Kinds.All)
            {
                CostAtp[(int)k] = get(Kinds.Id(k) + "Atp");
                CostAmino[(int)k] = get(Kinds.Id(k) + "Amino");
            }
            NucleusRate = get("nucleusRate");
            DivideNucleotides = get("divideNucleotides");
            foreach (Kind k in Kinds.All)
                if (Kinds.HasGene(k)) GeneCost[(int)k] = get(Kinds.Id(k) + "Gene");
            WallRadius = ranged("wallRadius", 300, 380);
            WallBand = ranged("wallBand", 200, WallRadius);
            NucleusRadius = ranged("nucleusRadius", 80, 140);
            PlaceGap = ranged("placeGap", 0, 30);
            Size[(int)Kind.Transporter] = ranged("transporterSize", 25, 50);
            Size[(int)Kind.Mitochondrion] = ranged("mitochondrionSize", 40, 100);
            Size[(int)Kind.Ribosome] = ranged("ribosomeSize", 15, 50);
            Size[(int)Kind.Vacuole] = ranged("vacuoleSize", 30, 80);
            Size[(int)Kind.Lysosome] = ranged("lysosomeSize", 20, 60);
            Size[(int)Kind.Er] = ranged("erSize", 40, 95);
            Size[(int)Kind.Peroxisome] = ranged("peroxisomeSize", 20, 60);
            ranged("peroxisomeAtp", 20, 120);
            ranged("peroxisomeAmino", 5, 60);
            ranged("peroxisomeGene", 5, 80);
            ToxinGraceFrames = ranged("toxinGraceFrames", 0, 36000);
            ToxinCheckFrames = ranged("toxinCheckFrames", 60, 3600);
            ToxinChance = ranged("toxinChance", 0, 100);
            ToxinWarnFrames = ranged("toxinWarnFrames", 0, 1800);
            ToxinSpellFrames = ranged("toxinSpellFrames", 300, 7200);
            ToxinSeep = ranged("toxinSeep", 0, 200);
            ToxinDecay = ranged("toxinDecay", 1, 100);
            ToxinMax = ranged("toxinMax", 20, 400);
            ToxinHarmFrom = get("toxinHarmFrom");
            ToxinSlowFrom = ranged("toxinSlowFrom", 0, ToxinHarmFrom);
            ToxinHarmFrom = ranged("toxinHarmFrom", ToxinSlowFrom, ToxinMax);
            ToxinSlowPerToxin = ranged("toxinSlowPerToxin", 1, 10);
            ToxinSlowMax = ranged("toxinSlowMax", 0, 90);
            ToxinDamage = ranged("toxinDamage", 0, 10);
            PeroxisomeToxin = ranged("peroxisomeToxin", 10, 300);
            PeroxisomeOxygen = ranged("peroxisomeOxygen", 1, 100);
            BuildFrames = ranged("buildFrames", 0, 1800);
            ParcelSteps = ranged("parcelSteps", 30, 600);
            DiffuseFrames = ranged("diffuseFrames", 40, 400);
            TrackFrames = ranged("trackFrames", 2, 60);
            TripMaxFrames = ranged("tripMaxFrames", 120, 4 * ParcelSteps);
            TrackAminoPerUnit = ranged("trackAminoPerUnit", 1, 20);
            TrackRefundPercent = ranged("trackRefundPercent", 0, 100);
            TrackMax = ranged("trackMax", 8, 80);
            GoalCells = ranged("goalCells", 2, Places.Count);
            GlueSeam = ranged("glueSeam", 20, 400);
            GlueAmino = ranged("glueAmino", 5, 60);
            GlueAtp = ranged("glueAtp", 20, 300);
            GlueMake = ranged("glueMake", 5, 60);
            ShareRate = ranged("shareRate", 0, 2000);
            ShareKeepPercent = ranged("shareKeepPercent", 0, 100);
            if (TrackFrames >= DiffuseFrames) throw new FormatException("tuning: 'trackFrames' must be below 'diffuseFrames' (a track is faster than drift)");
            foreach (Kind k in Kinds.All)
                if (k != Kind.Transporter && NearestRadius(k) > FarthestRadius(k))
                    throw new FormatException("tuning: '" + Kinds.Id(k) + "Size' leaves no band between the nucleus and the transporter ring");
            if (DivideProteins < 1 || EnvFrames < 1 || VirusCheckFrames < 1 || LysosomeFrames < 1 || VirusLifeFrames < 1)
                throw new FormatException("tuning: divideProteins and the frame counts must be at least 1");
            // A division or a grow that needs more lipids than the cell can ever store would be a softlock (job 065).
            if (DivideLipids > StorageBase) throw new FormatException("tuning: 'divideLipids' must not be above 'storageBase'");
            if (GrowLipids > StorageBase) throw new FormatException("tuning: 'growLipids' must not be above 'storageBase'");
            if (SpaceMax < SpaceBase) throw new FormatException("tuning: 'spaceMax' must not be below 'spaceBase'");
            if (StartErs < 1) throw new FormatException("tuning: 'startErs' must be at least 1 (the starter ER is the way out of a cell without lipids)");
            // The nucleus (job 066): a copy or a gene that can never be paid would stop the cell from dividing for good.
            if (NucleusRate < 1) throw new FormatException("tuning: 'nucleusRate' must be at least 1");
            if (DivideNucleotides < 1) throw new FormatException("tuning: 'divideNucleotides' must be at least 1");
            foreach (Kind k in Kinds.All)
                if (Kinds.HasGene(k) && GeneCost[(int)k] < 1) throw new FormatException("tuning: '" + Kinds.Id(k) + "Gene' must be at least 1");
            if (StartTransporters < 1) throw new FormatException("tuning: 'startTransporters' must be at least 1 (the starter transporter brings in the nucleotides)");
            if ((long)StartTransporters * ImportNucleotide * FoodMin / 100 < 1)
                throw new FormatException("tuning: startTransporters x importNucleotide x foodMin / 100 must be at least 1 (else the DNA copy never finishes)");
            if (FoodMax < FoodMin || OxygenMax < OxygenMin)
                throw new FormatException("tuning: foodMax/oxygenMax must not be below foodMin/oxygenMin");
            if (SetbackHealth < 1 || SetbackHealth > Game.FullHealth)
                throw new FormatException("tuning: setbackHealth must be 1.." + Game.FullHealth);
        }
    }
}
