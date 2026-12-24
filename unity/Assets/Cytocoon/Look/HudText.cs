using System.Globalization;
using Cytocoon.Core;

namespace Cytocoon.Look
{
    /// <summary>
    /// The words of the placeholder HUD that tell what the nucleus does (job 066) and, since job 067, the place
    /// preview, the track sac and tooltips, the construction percentage and the supply tooltip, built in plain C# from the
    /// <see cref="Observation"/> so the .NET host can test them; <c>Hud.cs</c> only draws them. State is always told
    /// in words and numbers, never by colour alone.
    /// </summary>
    public static class HudText
    {
        // The colony (job 068).

        /// <summary>The DNA line of a cell that will not divide again: it copies no DNA, so there is no percentage.</summary>
        public const string NoCopy = "No DNA copy needed any more";

        static readonly string[] Numbers = { "No", "One", "Two", "Three", "Four" };

        /// <summary>The first line of the status box: the cell it is about, and the cells the colony has or the seams it has glued (job 076).</summary>
        public static string Title(Observation v)
        {
            return "Cell " + v.Number + "  \u00b7  "
                   + (v.GoalReached ? "Gluing: " + v.SeamsGlued + " of " + v.Seams + " seams" : "Cells " + v.Cells + " of " + v.GoalCells);
        }

        /// <summary>Fixed steps as minutes and seconds, a started second counted whole: 2510 steps give "0:42".</summary>
        public static string Clock(int steps)
        {
            int s = (steps + Game.StepsPerSecond - 1) / Game.StepsPerSecond;
            return s / 60 + ":" + (s % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        // The ending screen (job 076).

        /// <summary>The ending window's heading: the organism, which cell died (its number; 0 when none did), or a stop.</summary>
        public static string EndHeading(Observation v, int died)
        {
            if (v.End == Outcome.Complete) return "The first multicellular organism";
            return died > 0 ? "Cell " + died + " died." : "The colony stopped.";
        }

        /// <summary>The line under the heading; empty for a run that stopped.</summary>
        public static string EndLine(Observation v, int died)
        {
            if (v.End == Outcome.Complete) return Numbers[v.GoalCells] + " cells glued into one body.";
            return died > 0 ? "Its neighbours could not hold on without it." : "";
        }

        /// <summary>The time played, from the run's fixed steps (game time, not the wall clock).</summary>
        public static string EndTime(Observation v) { return "Time played  " + Clock(v.Frame); }

        /// <summary>The difficulty of the run.</summary>
        public static string EndDifficulty(Observation v) { return "Difficulty  " + DifficultyName(v.Difficulty); }

        public static string DifficultyName(Difficulty d) { return d == Difficulty.Easy ? "Easy" : d == Difficulty.Hard ? "Hard" : "Normal"; }

        /// <summary>The ending window's one button.</summary>
        public const string EndButton = "Back to the title";

        /// <summary>The seam message: "cell 1 and cell 2" becomes "Cells 1 and 2 are glued together."</summary>
        public static string SeamGlued(string detail)
        {
            string[] w = (detail ?? "").Split(' ');
            if (w.Length != 5) return null;
            return "Cells " + w[1] + " and " + w[4] + " are glued together.";
        }

        /// <summary>The tooltip of a seam under the mouse: the explanation and its glue.</summary>
        public static string SeamTip(Observation v, int pair) { return Explain.Adhesion + " " + v.SeamPercent(pair) + " % glued"; }

        /// <summary>Shown with the first share of a run.</summary>
        public const string FirstShare = "Touching cells share what they have too much of.";

        /// <summary>The message about something that happened to a cell, or null when it is not worth one.</summary>
        public static string News(Observation v, GameEvent e)
        {
            string cell = "Cell " + e.Cell;
            switch (e.Type)
            {
                case "divide": return "Cell " + v.Cells + " was born beside cell " + e.Cell + ". Click it or press C.";
                case "virus": return cell + ": a virus got in.";
                case "setback": return cell + ": " + e.Text + ".";
                case ToxinSpell.ComingEvent: return ToxinComing(v, false);
                case "toxin-slow": return cell + ": toxins slow its machines.";
                case "toxin-harm": return cell + ": toxins harm it. Build a peroxisome.";
                case "toxin-clean": return cell + " is clean of toxins.";
                case "goal": return Numbers[v.GoalCells] + " cells! Their ribosomes now make adhesion proteins to glue the walls together.";
                case "seam": return SeamGlued(e.Text);
                case "gene": return e.Text == Kinds.Id(Kind.Peroxisome) + " unlocked" ? "Peroxisome gene read: you can build peroxisomes." : null;
                default: return null;
            }
        }

        // Toxins and the peroxisome (job 070).

        /// <summary>
        /// The message of a toxin spell that is coming: in full the first time in a run ("A toxin haze is gathering.
        /// Toxins seep in in 10 s; peroxisomes break them down."), else only its first sentence.
        /// </summary>
        public static string ToxinComing(Observation v, bool first)
        {
            const string gathering = "A toxin haze is gathering.";
            if (!first) return gathering;
            int seconds = (v.ToxinPhaseLeft + Game.StepsPerSecond - 1) / Game.StepsPerSecond;
            return gathering + " Toxins seep in in " + seconds + " s; peroxisomes break them down.";
        }

        /// <summary>
        /// The message of the event at index i of a run's events, with the toxin rules of the Feedback (job 070): the
        /// first <c>toxin-coming</c> of a run in full, and no message for a <c>toxin-clean</c> that follows a setback of
        /// the same cell in the same step (the player reads the setback only).
        /// </summary>
        public static string News(Observation v, System.Collections.Generic.IReadOnlyList<GameEvent> events, int i, bool firstSpell)
        {
            GameEvent e = events[i];
            if (e.Type == ToxinSpell.ComingEvent) return ToxinComing(v, firstSpell);
            if (e.Type == "toxin-clean")
                for (int j = i - 1; j >= 0 && events[j].Frame == e.Frame; j--)
                    if (events[j].Type == "setback" && events[j].Cell == e.Cell) return null;
            return News(v, e);
        }

        /// <summary>The outside line of the status box: "Outside: food 90 %, oxygen 80 %", with " · toxins in 0:08" while a spell is coming and " · toxins seeping 0:21" while it seeps.</summary>
        public static string Outside(Observation v)
        {
            string line = "Outside: food " + v.FoodPercent + " %, oxygen " + v.OxygenPercent + " %";
            if (v.ToxinPhase == ToxinPhase.Coming) return line + "  \u00b7  toxins in " + Clock(v.ToxinPhaseLeft);
            if (v.ToxinPhase == ToxinPhase.Seeping) return line + "  \u00b7  toxins seeping " + Clock(v.ToxinPhaseLeft);
            return line;
        }

        /// <summary>The toxin line of the status box: "Toxins 23 / 100 · machines slowed 13 %", "Toxins 5 / 100" below the slow, "Toxins 0" with none.</summary>
        public static string ToxinLine(Observation v)
        {
            if (v.MilliToxins == 0) return "Toxins 0";
            string line = "Toxins " + v.Toxins + " / " + v.ToxinMax;
            return v.Slow > 0 ? line + "  \u00b7  machines slowed " + v.Slow + " %" : line;
        }

        /// <summary>The health line of the status box: "Health 80 %  starving  poisoned  ·  Viruses 2".</summary>
        public static string Health(Observation v)
        {
            return "Health " + v.Health / 10 + " %" + (v.Starving ? "  starving" : "") + (v.Poisoned ? "  poisoned" : "") + "  \u00b7  Viruses " + v.Viruses;
        }

        /// <summary>A rate per step in milli units as whole units per second with one decimal: 60 gives "3.6".</summary>
        public static string PerSecond(int milliPerStep)
        {
            return (milliPerStep * Game.StepsPerSecond / 1000.0).ToString("0.0", CultureInfo.InvariantCulture);
        }

        /// <summary>The tooltip of a built peroxisome: "Peroxisome · breaks down up to 3.6 toxins/s · uses up to 1.2 oxygen/s", plus " · idle: no toxins" while its cell holds none.</summary>
        public static string PeroxisomeTip(Observation v)
        {
            string tip = "Peroxisome  \u00b7  breaks down up to " + PerSecond(v.PeroxisomeToxin) + " toxins/s  \u00b7  uses up to " + PerSecond(v.PeroxisomeOxygen) + " oxygen/s";
            return v.MilliToxins == 0 ? tip + "  \u00b7  idle: no toxins" : tip;
        }

        /// <summary>Whether toxins slow a kind: mitochondria, ERs and ribosomes (rule 7).</summary>
        public static bool Slowed(Kind k) { return k == Kind.Mitochondrion || k == Kind.Er || k == Kind.Ribosome; }

        /// <summary>
        /// The message of a placement the rules refused, in today's words, for the cell it was meant for; its number goes
        /// in front when it isn't the selected cell (an index from 0). Null for any other event.
        /// </summary>
        public static string Refused(Observation v, GameEvent e, int selected)
        {
            if (e.Type != "place-blocked" || e.Cell < 1 || e.Cell > v.Cells) return null;
            string words = PlaceBlocked(v.Cell(e.Cell - 1), e.Text);
            return words.Length == 0 ? null : e.Cell - 1 == selected ? words : "Cell " + e.Cell + ": " + words;
        }

        /// <summary>The tooltip of a touch point: "Cell 1 gives cell 2 ATP, glucose"; null when nothing passes there.</summary>
        public static string Passing(Observation v, CrossingFlow flow, int pair)
        {
            int a = v.IndexAt(Places.PairFirst(pair)), b = v.IndexAt(Places.PairSecond(pair));
            if (a < 0 || b < 0) return null;
            string to = "", back = "";
            foreach (Molecule m in Molecules.All)
            {
                bool forward;
                if (!flow.Passing(pair, m, out forward)) continue;
                if (forward) to += (to.Length > 0 ? ", " : "") + Lower(m);
                else back += (back.Length > 0 ? ", " : "") + Lower(m);
            }
            if (to.Length > 0) to = "Cell " + (a + 1) + " gives cell " + (b + 1) + " " + to;
            if (back.Length > 0) back = "Cell " + (b + 1) + " gives cell " + (a + 1) + " " + back;
            return to.Length == 0 && back.Length == 0 ? null : to.Length > 0 && back.Length > 0 ? to + "; " + char.ToLowerInvariant(back[0]) + back.Substring(1) : to + back;
        }

        /// <summary>The key that picks the gene of a kind: V the vacuole's, L the lysosome's, P the peroxisome's (job 070).</summary>
        public static string GeneKey(Kind k) { return k == Kind.Vacuole ? "V" : k == Kind.Lysosome ? "L" : k == Kind.Peroxisome ? "P" : ""; }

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
            if (v.Finished && v.Reading == Kind.None) return "N  Nucleus";
            if (v.Reading != Kind.None) return "N  Nucleus \u00b7 " + Kinds.Label(v.Reading) + " gene " + v.ReadPercent + " %";
            return v.DnaFull ? "N  Nucleus \u00b7 DNA copied" : "N  Nucleus \u00b7 DNA copy " + v.DnaPercent + " %";
        }

        /// <summary>The DNA copy line of the nucleus panel.</summary>
        public static string CopyLine(Observation v)
        {
            if (v.Finished) return NoCopy;
            if (v.DnaFull) return "DNA copied, ready to divide";
            return "DNA copy " + v.DnaPercent + " %  (" + v.DnaCopied + " / " + v.DivideNucleotides + " nucleotides)";
        }

        /// <summary>The note under the copy bar: why the copy stands still, or empty.</summary>
        public static string CopyNote(Observation v)
        {
            return !v.Finished && v.Reading != Kind.None && !v.DnaFull ? "DNA copy waits: reading a gene" : "";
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
            if (v.CellGluing) return "Adhesion proteins: this cell's seams " + v.CellSeamPercent + " % glued";
            if (v.CellGlued) return "This cell's walls are glued";
            if (v.Finished) return "Finished dividing: supplies its neighbours";
            if (v.WaitingForDna)
                return "Proteins ready, needs the DNA copy: " + v.DnaPercent + " %"
                       + (v.WaitingForLipids ? " and lipids: " + v.Lipids + " / " + v.DivideLipids : "");
            if (v.WaitingForLipids) return "Proteins ready, needs lipids: " + v.Lipids + " / " + v.DivideLipids;
            return "Proteins " + v.ProteinPercent + " %  \u00b7  Lipids " + v.Lipids + " / " + v.DivideLipids + " to divide";
        }

        /// <summary>The DNA line of the status box, under the growth line.</summary>
        public static string Dna(Observation v)
        {
            if (v.Finished) return NoCopy;
            if (v.DnaFull) return "DNA copied";
            return "DNA copy " + v.DnaPercent + " %" + (v.Reading != Kind.None ? ", waits for the " + Kinds.Label(v.Reading) + " gene" : "");
        }

        /// <summary>"Mitochondrion", "ER": a kind's name as the first word of a line.</summary>
        public static string Name(Kind k)
        {
            string id = Kinds.Label(k);
            return char.ToUpperInvariant(id[0]) + id.Substring(1);
        }

        /// <summary>A molecule's name inside a line: "amino acids", "ATP".</summary>
        public static string Lower(Molecule m)
        {
            string n = Molecules.Name(m);
            return m == Molecule.Atp ? n : n.ToLowerInvariant();
        }

        /// <summary>The two lines of the Track button (job 067): "T  Track" over its price per length.</summary>
        public static string TrackButton(Observation v)
        {
            return "T  Track\n" + v.TrackAminoPerUnit + " amino acids per length";
        }

        /// <summary>
        /// The sac of the place preview (job 067): the cost for an allowed spot ("Mitochondrion – 60 ATP, 15 amino
        /// acids"), else the reason the rules give.
        /// </summary>
        public static string PlaceSac(Observation v, Kind k, PlaceResult r)
        {
            string name = Name(k);
            switch (r.Reason)
            {
                case null: return name + " \u2013 " + v.CostAtp(k) + " ATP, " + v.CostAmino(k) + " amino acids";
                case "locked": return name + ": locked, read gene " + GeneKey(k) + " in the nucleus";
                case "no-room": return "No room: grow the membrane (G)";
                case "short-atp": return "Needs " + v.CostAtp(k) + " ATP";
                case "short-amino": return "Needs " + v.CostAmino(k) + " amino acids";
                case "not-wall": return name + ": only at the wall";
                case "nucleus": return name + ": too close to the nucleus";
                case "wall": return name + ": too close to the wall";
                case "crowded": return name + ": too close to the " + Kinds.Label(r.Other);
                default: return name + ": no free spot";
            }
        }

        /// <summary>
        /// The sac of a track being drawn (job 067): its cost when allowed ("Track – 12 amino acids"), else the
        /// reason the rules give for the track check.
        /// </summary>
        public static string TrackSac(string reason, int cost, int trackMax)
        {
            switch (reason)
            {
                case null: return "Track \u2013 " + cost + " amino acids";
                case "nucleus": return "Track: the nucleus is in the way";
                case "joined": return "Track: already joined";
                case "short-amino": return "Track: needs " + cost + " amino acids";
                case "too-many": return "Track: the cell has its most tracks (" + trackMax + ")";
                case "same": return "Track: drag to another organelle";
                default: return "Track: drag to an organelle";
            }
        }

        /// <summary>A rule length in world units with one decimal: 310 gives "3.1".</summary>
        public static string Length(int ruleLength)
        {
            return (ruleLength / 100.0).ToString("0.0", CultureInfo.InvariantCulture);
        }

        /// <summary>The tooltip of a laid track (job 067): "Track – 3.1 long · right click to remove (refund 6 amino acids)".</summary>
        public static string TrackTip(Observation v, Track t)
        {
            return "Track \u2013 " + Length(t.Length) + " long \u00b7 right click to remove (refund " + v.TrackRefund(t.Cost) + " amino acids)";
        }

        /// <summary>The sac beside an organelle under construction: "62%".</summary>
        public static string Construction(int percent) { return percent + "%"; }

        /// <summary>
        /// The tooltip of an organelle (job 067). A machine with stocks tells its supply and how each input comes:
        /// "Ribosome – supply 64 %: amino acids drift, ATP on a track"; one under construction tells its percentage;
        /// any other gives its name and the explanation of its kind.
        /// </summary>
        public static string OrganelleTip(Observation v, Organelle o)
        {
            string name = Name(o.Kind);
            if (!o.Built) return name + " \u2013 being built, " + Construction(v.BuildPercent(o));
            if (o.Kind == Kind.Peroxisome) return PeroxisomeTip(v);
            string slowed = Slowed(o.Kind) && v.Slow > 0 ? "  \u00b7  slowed " + v.Slow + " % by toxins" : "";
            if (o.Kind == Kind.Ribosome && v.CellGluing) return name + " \u2013 makes adhesion proteins for the seams" + slowed;
            if (o.Kind == Kind.Ribosome && v.CellGlued) return name + " \u2013 rests: this cell's walls are glued" + slowed;
            if (o.Kind == Kind.Ribosome && v.Finished) return name + " \u2013 rests: this cell has finished dividing" + slowed;
            Molecule[] inputs = v.Inputs(o.Kind);
            if (inputs.Length == 0) return Explain.Of(o.Kind);
            var parts = new System.Text.StringBuilder();
            foreach (Molecule m in inputs)
            {
                Route r = v.RouteTo(o.Id, m);
                if (parts.Length > 0) parts.Append(", ");
                parts.Append(Lower(m)).Append(r != null && r.HasTrack ? " on a track" : " drift");
            }
            return name + " \u2013 supply " + v.Supply(o.Id) + " %: " + parts + slowed;
        }

        /// <summary>The kind with this id ("mitochondrion", "er"), or None.</summary>
        static Kind KindOf(string id)
        {
            foreach (Kind k in Kinds.All) if (Kinds.Id(k) == id) return k;
            return Kind.None;
        }

        /// <summary>
        /// The message of a queued placement the rules refused (job 067), from its place-blocked detail
        /// ("mitochondrion crowded ribosome"): the same words as the preview sac; empty when the detail is not one.
        /// </summary>
        public static string PlaceBlocked(Observation v, string detail)
        {
            if (string.IsNullOrEmpty(detail)) return "";
            string[] p = detail.Split(' ');
            Kind k = KindOf(p[0]);
            if (k == Kind.None || p.Length < 2) return "";
            var r = new PlaceResult { Reason = p[1], Other = p.Length > 2 ? KindOf(p[2]) : Kind.None };
            return PlaceSac(v, k, r);
        }
    }
}
