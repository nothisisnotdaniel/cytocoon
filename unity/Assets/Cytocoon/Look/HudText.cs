using Cytocoon.Core;

namespace Cytocoon.Look
{
    /// <summary>
    /// The words of the placeholder HUD that tell what the nucleus does (job 066), built in plain C# from the
    /// <see cref="Observation"/> so the .NET host can test them; <c>Hud.cs</c> only draws them. State is always told
    /// in words and numbers, never by colour alone.
    /// </summary>
    public static class HudText
    {
        /// <summary>The key that picks the gene of a kind: V the vacuole's, L the lysosome's.</summary>
        public static string GeneKey(Kind k) { return k == Kind.Vacuole ? "V" : k == Kind.Lysosome ? "L" : ""; }

        /// <summary>"Vacuole gene", "Lysosome gene".</summary>
        public static string GeneName(Kind k)
        {
            string id = Kinds.Label(k);
            return char.ToUpperInvariant(id[0]) + id.Substring(1) + " gene";
        }

        /// <summary>The title of the nucleus panel.</summary>
        public const string PanelTitle = "Nucleus";

        /// <summary>The tag at the nucleus: what the nucleus does now.</summary>
        public static string Tag(Observation v)
        {
            if (v.Reading != Kind.None) return "N  Nucleus \u00b7 " + Kinds.Label(v.Reading) + " gene " + v.ReadPercent + " %";
            return v.DnaFull ? "N  Nucleus \u00b7 DNA copied" : "N  Nucleus \u00b7 DNA copy " + v.DnaPercent + " %";
        }

        /// <summary>The DNA copy line of the nucleus panel.</summary>
        public static string CopyLine(Observation v)
        {
            if (v.DnaFull) return "DNA copied, ready to divide";
            return "DNA copy " + v.DnaPercent + " %  (" + v.DnaCopied + " / " + v.DivideNucleotides + " nucleotides)";
        }

        /// <summary>The note under the copy bar: why the copy stands still, or empty.</summary>
        public static string CopyNote(Observation v)
        {
            return v.Reading != Kind.None && !v.DnaFull ? "DNA copy waits: reading a gene" : "";
        }

        /// <summary>The button of a gene in the nucleus panel; it can be clicked exactly while <see cref="Observation.CanPickGene"/>.</summary>
        public static string GeneButton(Observation v, Kind k)
        {
            if (v.Unlocked(k)) return GeneName(k) + ": unlocked";
            if (v.Reading == k) return GeneName(k) + ": reading " + v.ReadPercent + " %";
            if (v.Reading != Kind.None) return GeneName(k) + ": the nucleus is busy";
            return GeneKey(k) + "  " + GeneName(k) + " / " + v.GeneCost(k) + " nucleotides";
        }

        /// <summary>
        /// The two lines of a build button: "4  vacuole" over its cost, or over "locked: gene V in the nucleus" while
        /// the kind's gene is not read.
        /// </summary>
        public static string BuildButton(Observation v, Kind k, string key)
        {
            string second = v.Unlocked(k) ? v.CostAtp(k) + " ATP, " + v.CostAmino(k) + " amino" : "locked: gene " + GeneKey(k) + " in the nucleus";
            return key + "  " + Kinds.Label(k) + "\n" + second;
        }

        /// <summary>The growth line of the status box: proteins and lipids towards the division, or what the division waits for.</summary>
        public static string Growth(Observation v)
        {
            if (v.WaitingForDna)
                return "Proteins ready, needs the DNA copy: " + v.DnaPercent + " %"
                       + (v.WaitingForLipids ? " and lipids: " + v.Lipids + " / " + v.DivideLipids : "");
            if (v.WaitingForLipids) return "Proteins ready, needs lipids: " + v.Lipids + " / " + v.DivideLipids;
            return "Proteins " + v.ProteinPercent + " %  \u00b7  Lipids " + v.Lipids + " / " + v.DivideLipids + " to divide";
        }

        /// <summary>The DNA line of the status box, under the growth line.</summary>
        public static string Dna(Observation v)
        {
            if (v.DnaFull) return "DNA copied";
            return "DNA copy " + v.DnaPercent + " %" + (v.Reading != Kind.None ? ", waits for the " + Kinds.Label(v.Reading) + " gene" : "");
        }
    }
}
