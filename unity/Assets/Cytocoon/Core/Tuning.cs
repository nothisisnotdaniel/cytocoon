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
        public readonly int GoalDivisions, DivideProteins, DivideLipids, SpaceBase, SpaceMax, GrowLipids, StorageBase, StoragePerVacuole;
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
            GoalDivisions = get("goalDivisions");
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
            StartRibosomes = get("startRibosomes");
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
            if (GoalDivisions < 1 || DivideProteins < 1 || EnvFrames < 1 || VirusCheckFrames < 1 || LysosomeFrames < 1 || VirusLifeFrames < 1)
                throw new FormatException("tuning: goalDivisions, divideProteins and the frame counts must be at least 1");
            // A division or a grow that needs more lipids than the cell can ever store would be a softlock (job 065).
            if (DivideLipids > StorageBase) throw new FormatException("tuning: 'divideLipids' must not be above 'storageBase'");
            if (GrowLipids > StorageBase) throw new FormatException("tuning: 'growLipids' must not be above 'storageBase'");
            if (SpaceMax < SpaceBase) throw new FormatException("tuning: 'spaceMax' must not be below 'spaceBase'");
            if (StartErs < 1) throw new FormatException("tuning: 'startErs' must be at least 1 (the starter ER is the way out of a cell without lipids)");
            if (FoodMax < FoodMin || OxygenMax < OxygenMin)
                throw new FormatException("tuning: foodMax/oxygenMax must not be below foodMin/oxygenMin");
            if (SetbackHealth < 1 || SetbackHealth > Game.FullHealth)
                throw new FormatException("tuning: setbackHealth must be 1.." + Game.FullHealth);
        }
    }
}
