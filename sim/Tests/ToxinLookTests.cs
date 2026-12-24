using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Cytocoon.Core;
using Cytocoon.Look;

namespace Cytocoon.Sim.Tests
{
    /// <summary>The look of toxins and the peroxisome (job 070): the strip status, the HUD texts, the layout, the shards and toxins.txt.</summary>
    public static class ToxinLookTests
    {
        const string Quiet = "virusChance = 0\nfoodMin = 100\nfoodMax = 100\noxygenMin = 100\noxygenMax = 100\ntoxinChance = 0\n";

        static Game New() { return Fixtures.With(Quiet).NewGame(Difficulty.Normal, 1); }

        static void Expect(CellState state, string text, bool trouble, Observation v, string what)
        {
            CellStatus s = CellStatus.Of(v, 50);
            Assert.Equal(state, s.State, what);
            Assert.Equal(text, s.Text, what);
            Assert.Equal(trouble, s.Trouble, what + ": trouble");
        }

        // ---- status (AC-16)

        /// <summary>AC-16: "Toxins harm it" between "Virus inside" and "Starving", "Slowed n %" between "Starving" and the waits.</summary>
        [Test]
        public static void ToxinRowsSitInTheirPlaces()
        {
            Game g = New();
            Cell c = g.Cells[0];
            Tuning t = g.Tuning;
            var v = new Observation(g);
            c.Viruses.Add(new Virus());
            c.Starving = true;
            c.Toxins = t.ToxinHarmFrom * Game.Milli;
            Expect(CellState.Virus, "Virus inside", true, v, "a virus comes before the toxins");
            c.Viruses.Clear();
            Expect(CellState.Toxins, "Toxins harm it", true, v, "poisoned comes before starving");
            c.Health = 400;
            Expect(CellState.LowHealth, "Low health 40 %", true, v, "low health comes first of all");
            c.Health = Game.FullHealth;
            c.Toxins = (t.ToxinSlowFrom + 5) * Game.Milli;
            int slow = Cell.SlowAt(t, t.ToxinSlowFrom + 5);
            Expect(CellState.Starving, "Starving", true, v, "below toxinHarmFrom the starving shows");
            c.Starving = false;
            Expect(CellState.Slowed, "Slowed " + slow + " %", false, v, "fed and slowed");
            c.Lipids = 0;
            c.WaitingForLipids = true;
            Expect(CellState.Slowed, "Slowed " + slow + " %", false, v, "slowed comes before the waits");
            c.Toxins = t.ToxinSlowFrom * Game.Milli;
            Expect(CellState.NeedsLipids, "Needs lipids", false, v, "at toxinSlowFrom nothing is slowed");
            Assert.True(CellStatus.IsTrouble(CellState.Toxins) && !CellStatus.IsTrouble(CellState.Slowed), "toxins are trouble, the slow is not");
        }

        /// <summary>AC-16: the shard and the hourglass have their own shapes.</summary>
        [Test]
        public static void ToxinIconsHaveTheirOwnShapes()
        {
            bool[] shard = StatusIcons.Mask(CellState.Toxins), glass = StatusIcons.Mask(CellState.Slowed);
            foreach (CellState s in Enum.GetValues(typeof(CellState)))
            {
                if (s == CellState.None) continue;
                bool[] other = StatusIcons.Mask(s);
                if (s != CellState.Toxins) Assert.True(shard.Zip(other, (a, b) => a != b).Count(d => d) > 120, "the shard differs from " + s);
                if (s != CellState.Slowed) Assert.True(glass.Zip(other, (a, b) => a != b).Count(d => d) > 120, "the hourglass differs from " + s);
            }
        }

        // ---- HUD texts (AC-17)

        /// <summary>AC-17: the outside line, the toxin line and the peroxisome tooltip.</summary>
        [Test]
        public static void ToxinHudTexts()
        {
            Game g = New();
            Tuning t = g.Tuning;
            var v = new Observation(g);
            Assert.Equal("Outside: food 100 %, oxygen 100 %", HudText.Outside(v), "nothing when clear");
            g.ForceToxinSpell();
            Assert.Equal("Outside: food 100 %, oxygen 100 %  \u00b7  toxins in " + HudText.Clock(t.ToxinWarnFrames), HudText.Outside(v), "coming");
            Assert.Equal("0:10", HudText.Clock(600), "m:ss");
            for (int s = 0; s < t.ToxinWarnFrames + 60; s++) g.Step(InputFrame.None);
            Assert.Equal(ToxinPhase.Seeping, g.Toxins.Phase, "seeping");
            Assert.Equal("Outside: food 100 %, oxygen 100 %  \u00b7  toxins seeping " + HudText.Clock(g.Toxins.Left), HudText.Outside(v), "seeping");
            Assert.Equal("0:29", HudText.Clock(t.ToxinSpellFrames - 60), "the time left");

            Cell c = g.Cells[0];
            c.Toxins = 0;
            Assert.Equal("Toxins 0", HudText.ToxinLine(v), "no toxins");
            c.Toxins = 5000;
            Assert.Equal("Toxins 5 / " + t.ToxinMax, HudText.ToxinLine(v), "below the slow");
            c.Toxins = 23000;
            Assert.Equal("Toxins 23 / 100  \u00b7  machines slowed 13 %", HudText.ToxinLine(v), "slowed");
            Assert.True(HudText.Health(v).Contains("poisoned") == false, "not poisoned at 23");
            c.Toxins = t.ToxinHarmFrom * Game.Milli;
            Assert.True(HudText.Health(v).Contains("poisoned"), "the health line says poisoned");

            c.Toxins = 0;
            Assert.Equal("Peroxisome  \u00b7  breaks down up to 3.6 toxins/s  \u00b7  uses up to 1.2 oxygen/s  \u00b7  idle: no toxins", HudText.PeroxisomeTip(v), "the tooltip from the tunables");
            c.Toxins = 1;
            Assert.Equal("Peroxisome  \u00b7  breaks down up to " + HudText.PerSecond(t.PeroxisomeToxin) + " toxins/s  \u00b7  uses up to " + HudText.PerSecond(t.PeroxisomeOxygen) + " oxygen/s", HudText.PeroxisomeTip(v), "working");
            Assert.Equal("P", HudText.GeneKey(Kind.Peroxisome), "the gene key");
        }

        // ---- layout (AC-18)

        /// <summary>AC-18: seven status lines, eight build buttons and three genes fit with text of at least 14 px.</summary>
        [Test]
        public static void ToxinHudFits()
        {
            Assert.Equal(7, HudLayout.TextLines, "seven status lines");
            Assert.Equal(3, HudLayout.GeneKinds.Length, "three gene buttons");
            foreach (float[] size in new[] { new[] { 1280f, 720f }, new[] { 1920f, 1080f } })
            {
                var l = new HudLayout(size[0], size[1]);
                string at = size[0] + "x" + size[1];
                Assert.True(l.FontPx >= 14, at + ": text of " + l.FontPx + " px");
                Assert.True(l.Text.H >= HudLayout.TextLines * l.FontPx, at + ": the text box holds seven lines");
                Assert.True(l.Text.Bottom <= l.Status.Bottom && l.Status.Inside(size[0], size[1]), at + ": the lines are in the status box, in the window");
                Assert.Equal(Kinds.Count, l.Build.Length, at + ": seven kinds");
                foreach (HudRect b in l.Build)
                {
                    Assert.True(b.Inside(size[0], size[1]), at + ": a build button is in the window");
                    Assert.True(!b.Overlaps(l.Status) && !b.Overlaps(l.Track), at + ": a build button overlaps nothing");
                }
                NucleusLayout n = l.Nucleus(size[0] / 2f, size[1] / 2f);
                Assert.Equal(3, n.Gene.Length, at + ": three gene buttons");
                for (int i = 0; i < n.Gene.Length; i++)
                {
                    Assert.True(n.Gene[i].Inside(size[0], size[1]) && n.Gene[i].X >= n.Panel.X && n.Gene[i].Bottom <= n.Panel.Bottom, at + ": gene " + i + " is in the panel");
                    for (int j = 0; j < i; j++) Assert.True(!n.Gene[i].Overlaps(n.Gene[j]), at + ": genes " + j + " and " + i + " apart");
                }
            }
        }

        // ---- shards (AC-19)

        /// <summary>AC-19: min(shardMax, ceil(toxins / toxinsPerShard)), and spots from index, cell and clock only.</summary>
        [Test]
        public static void ShardCountAndSpots()
        {
            Assert.Equal(0, ToxinShards.Count(0, 4, 20), "no toxins, no shards");
            Assert.Equal(1, ToxinShards.Count(1, 4, 20), "one toxin, one shard");
            Assert.Equal(1, ToxinShards.Count(4, 4, 20), "four, one");
            Assert.Equal(2, ToxinShards.Count(5, 4, 20), "five, two");
            Assert.Equal(20, ToxinShards.Count(100, 4, 20), "capped at shardMax");
            for (int toxins = 0; toxins <= 400; toxins++)
                Assert.Equal(Math.Min(20, (toxins + 3) / 4), ToxinShards.Count(toxins, 4, 20), "count at " + toxins);
            foreach (double clock in new[] { 0.0, 1.5, 37.25, 600.0 })
                for (int cell = 0; cell < 4; cell++)
                    for (int i = 0; i < 20; i++)
                    {
                        Vec3 a = ToxinShards.Spot(i, cell, clock, 0.15f, 1.15f, 2.6f), b = ToxinShards.Spot(i, cell, clock, 0.15f, 1.15f, 2.6f);
                        Assert.True(a.X == b.X && a.Y == b.Y && a.Z == b.Z, "the same spot for the same inputs");
                        double r = Math.Sqrt(a.X * a.X + a.Z * a.Z);
                        Assert.True(r >= 1.15 - 1e-4 && r <= 2.6 + 1e-4, "shard " + i + " lies in the band, r " + r);
                        if (i > 0)
                        {
                            Vec3 o = ToxinShards.Spot(i - 1, cell, clock, 0.15f, 1.15f, 2.6f);
                            Assert.True(o.X != a.X || o.Z != a.Z, "two shards are apart");
                        }
                    }
            Assert.Equal(0f, ToxinShards.Dim(0, 60, 0.5f), "no slow, no dim");
            Assert.Equal(0.5f, ToxinShards.Dim(60, 60, 0.5f), "the most slow, the most dim");
            Assert.Equal(1f, ToxinShards.Haze(ToxinPhase.Seeping, 100, 600, -1, 1.5f), "full haze while seeping");
            Assert.Equal(0f, ToxinShards.Haze(ToxinPhase.Clear, 0, 600, -1, 1.5f), "no haze before any spell");
            Assert.True(Math.Abs(ToxinShards.Haze(ToxinPhase.Coming, 600, 600, -1, 1.5f) - 1f / 3f) < 1e-5, "a third as it starts gathering");
        }

        // ---- toxins.txt (AC-15)

        [Test]
        public static void ToxinsDataParsesAndChecksItsRanges()
        {
            string path = Path.Combine(TestRunner.Root, "unity", "Assets", "StreamingAssets", "data", ToxinsData.File);
            ToxinsData real = ToxinsData.Parse(File.ReadAllText(path)), start = ToxinsData.Fallback();
            foreach (MitoData.Tunable t in ToxinsData.Tunables)
            {
                Assert.Equal(start.Get(t.Name), real.Get(t.Name), t.Name + ": the fallback is the start value in toxins.txt");
                foreach (float bad in new[] { t.Min - 0.5f, t.Max + 0.5f })
                {
                    var lines = new List<string>();
                    foreach (MitoData.Tunable u in ToxinsData.Tunables)
                        lines.Add(u.Name + " = " + (u.Name == t.Name ? bad : start.Get(u.Name)).ToString(CultureInfo.InvariantCulture));
                    Refused(string.Join("\n", lines), t.Name);
                }
            }
            string ok = string.Join("\n", ToxinsData.Tunables.Select(t => t.Name + " = " + start.Get(t.Name).ToString(CultureInfo.InvariantCulture)));
            Assert.Equal(4, ToxinsData.Parse(ok).ToxinsPerShard, "toxinsPerShard");
            Refused(ok.Replace("toxinsPerShard = 4", "toxinsPerShard = 4.5"), "toxinsPerShard");
            Refused(ok.Replace("shardMax = 20", ""), "shardMax");
            Refused(ok + "\nwobble = 1", "wobble");
            // review nit (PR #10): the file is capped before parsing; comments that push it past MaxBytes are refused
            Assert.True(new FileInfo(path).Length <= ToxinsData.MaxBytes, "toxins.txt is within MaxBytes");
            Refused(ok + "\n#" + new string('x', ToxinsData.MaxBytes), "longer than " + ToxinsData.MaxBytes);
            Assert.Equal(4, ToxinsData.Parse(ok + "\n#" + new string('x', ToxinsData.MaxBytes - ok.Length - 2)).ToxinsPerShard, "a file of exactly MaxBytes still loads");
        }

        static void Refused(string text, string names)
        {
            try { ToxinsData.Parse(text); }
            catch (FormatException e)
            {
                Assert.True(e.Message.Contains(names), "'" + e.Message + "' names " + names);
                return;
            }
            Assert.True(false, "toxins.txt is refused: " + names);
        }

        /// <summary>The haze shader the asset-maker draws declares the name and the properties the view sets.</summary>
        [Test]
        public static void HazeShaderKeepsItsContract()
        {
            string path = Path.Combine(TestRunner.Root, "unity", "Assets", "Art", "Toxins", "Resources", HazeShader.Resource + ".shader");
            if (!File.Exists(path)) return;   // the view falls back to a ghost copy until the asset is made
            string text = File.ReadAllText(path);
            Assert.True(text.Contains("Shader \"" + HazeShader.Name + "\""), "the shader is named " + HazeShader.Name);
            foreach (string p in HazeShader.All) Assert.True(text.Contains(p), "it declares " + p);
        }
    }
}
