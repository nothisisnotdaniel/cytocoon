using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Cytocoon.Core;
using Cytocoon.Game;
using Cytocoon.Look;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Cytocoon.EditorTools
{
    /// <summary>
    /// Batchmode entry points called by adapter.py through -executeMethod. Arguments come as
    /// "-cytocoonX value" pairs. Each ends the editor with EditorApplication.Exit: 0 ok, 1 failed, 2 bad arguments,
    /// 3 a build module is missing. Output goes only to the path given by -cytocoonOut (under build/, git-ignored).
    /// </summary>
    public static class Commands
    {
        public const string MainScene = "Assets/Scenes/Main.unity";

        static string Arg(string name, string fallback = null)
        {
            string[] a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return fallback;
        }

        static void Done(int code, string message)
        {
            if (code == 0) Debug.Log("CYTOCOON: " + message);
            else Debug.LogError("CYTOCOON: " + message);
            EditorApplication.Exit(code);
        }

        /// <summary>-cytocoonTarget macos|windows|ios -cytocoonOut DIR -cytocoonReplays DIR</summary>
        public static void Build()
        {
            try
            {
                string target = Arg("-cytocoonTarget", "macos");
                string outDir = Path.GetFullPath(Arg("-cytocoonOut", "../build/" + target));
                BuildTarget bt;
                BuildTargetGroup group;
                string path, module;
                switch (target)
                {
                    case "macos": bt = BuildTarget.StandaloneOSX; group = BuildTargetGroup.Standalone; path = Path.Combine(outDir, "Cytocoon.app"); module = "Mac Build Support"; break;
                    case "windows": bt = BuildTarget.StandaloneWindows64; group = BuildTargetGroup.Standalone; path = Path.Combine(outDir, "Cytocoon.exe"); module = "Windows Build Support (Mono)"; break;
                    case "ios": bt = BuildTarget.iOS; group = BuildTargetGroup.iOS; path = Path.Combine(outDir, "xcode"); module = "iOS Build Support"; break;
                    default: Done(2, "unknown target '" + target + "' (macos, windows, ios)"); return;
                }
                if (!BuildPipeline.IsBuildTargetSupported(group, bt))
                {
                    Done(3, "the " + target + " build needs the Unity module '" + module + "' for " + Application.unityVersion + ": install it in Unity Hub (Installs, Add modules)");
                    return;
                }
                RunReplays(Arg("-cytocoonReplays"), Path.Combine(outDir, "unity-replays.json"));
                var options = new BuildPlayerOptions
                {
                    scenes = new[] { MainScene },
                    locationPathName = path,
                    target = bt,
                    targetGroup = group,
                    options = BuildOptions.None
                };
                BuildReport report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result != BuildResult.Succeeded)
                {
                    Done(1, target + " build " + report.summary.result + " with " + report.summary.totalErrors + " error(s)");
                    return;
                }
                Done(0, target + " build ok: " + path + " (" + report.summary.totalSize + " bytes)");
            }
            catch (Exception e)
            {
                Done(1, "build crashed: " + e);
            }
        }

        /// <summary>
        /// Runs every replay in dir under Unity's own C# runtime and writes {file: {outcome, frames, checksum}}, so
        /// the runner can check that Unity and the headless .NET host agree on the rules.
        /// </summary>
        static void RunReplays(string dir, string outFile)
        {
            var sb = new StringBuilder("{");
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
            {
                var files = new List<string>(Directory.GetFiles(dir, "*.replay"));
                files.Sort(string.CompareOrdinal);
                GameData data = GameLoop.LoadData();
                for (int i = 0; i < files.Count; i++)
                {
                    RunResult r = Runs.Replay(Replay.Parse(File.ReadAllText(files[i])), data);
                    if (i > 0) sb.Append(", ");
                    sb.Append(Json.Str(Path.GetFileName(files[i]))).Append(": {\"outcome\": ").Append(Json.Str(Outcomes.Id(r.Outcome)))
                      .Append(", \"frames\": ").Append(r.Frames).Append(", \"checksum\": ").Append(Json.Str(r.Checksum)).Append('}');
                }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(outFile));
            File.WriteAllText(outFile, sb.Append("}\n").ToString());
        }

        /// <summary>-cytocoonScene start (moment first-frame|grown|virus), mito (moment whole|close), membrane (moment close), nucleus (moment close), transporter (moment close), er (moment close), tracks (moment laid|ghost), colony (moment two|four-trouble|birth, job 068), toxins (moment haze|peroxisome, job 070) or organelles (moment whole|ribosome|vacuole|lysosome, job 071) or finale (moment gluing|organism, job 076) -cytocoonOut FILE.png</summary>
        public static void Shot()
        {
            try
            {
                string scene = Arg("-cytocoonScene", "start"), moment = Arg("-cytocoonMoment", "first-frame");
                string file = Path.GetFullPath(Arg("-cytocoonOut", "../build/shots/" + scene + "-" + moment + ".png"));
                string[] moments;
                switch (scene)
                {
                    case "start": moments = new[] { "first-frame", "grown", "virus" }; break;
                    case "mito": moments = new[] { "whole", "close" }; break;
                    case "membrane": moments = new[] { "close" }; break;
                    case "nucleus": moments = new[] { "close" }; break;
                    case "transporter": moments = new[] { "close" }; break;
                    case "er": moments = new[] { "close" }; break;
                    case "tracks": moments = new[] { "laid", "ghost" }; break;
                    case "colony": moments = new[] { "two", "four-trouble", "birth" }; break;
                    case "toxins": moments = new[] { "haze", "peroxisome" }; break;
                    case "organelles": moments = new[] { "whole", "ribosome", "vacuole", "lysosome" }; break;
                    case "finale": moments = new[] { "gluing", "organism" }; break;
                    default: Done(2, "unknown scene '" + scene + "' (start, mito, membrane, nucleus, transporter, er, tracks, colony, toxins, organelles)"); return;
                }
                if (Array.IndexOf(moments, moment) < 0) { Done(2, "unknown moment '" + moment + "' for scene " + scene + " (" + string.Join(", ", moments) + ")"); return; }
                EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
                var loop = UnityEngine.Object.FindFirstObjectByType<GameLoop>();
                if (loop == null) { Done(1, MainScene + " has no GameLoop"); return; }
                var cam = loop.viewCamera != null ? loop.viewCamera : Camera.main;
                if (scene == "tracks" || scene == "organelles" || scene == "finale") loop.difficulty = Difficulty.Normal;   // the greedy normal run, the organelles run
                if (scene == "colony" && moment == "four-trouble")
                {
                    string missing = FourInTrouble(loop);
                    if (missing != null) { Done(1, missing); return; }
                }
                else if (scene == "toxins")
                {
                    string missing = ToxinMoment(loop, moment);
                    if (missing != null) { Done(1, missing); return; }
                }
                else if (scene == "organelles") loop.Begin(OrganelleShot.Seed);
                else loop.Begin(1);
                int birthSteps = (int)Math.Round(loop.Colony.Data.DivideSeconds * Cytocoon.Core.Game.StepsPerSecond);
                // first-frame, membrane close, nucleus close, transporter close and er close: the first-frame state.
                if (moment == "first-frame" || scene == "membrane" || scene == "nucleus" || scene == "transporter" || scene == "er") loop.Tick(InputFrame.None);
                else if (scene == "tracks")
                {
                    // laid: the greedy normal seed-1 run on the step its third track is laid; ghost: that run on the
                    // first step a non-starter is under construction (job 067)
                    Difficulty d;
                    IPolicy bot = Policies.Create("greedy-normal", 1, out d);
                    bool found = false;
                    for (int i = 0; i < 60000 && !loop.Session.Done && !found; i++)
                    {
                        loop.Tick(bot.Decide(loop.Session.View));
                        Observation v = loop.Session.View;
                        if (moment == "laid") found = v.Tracks >= 3;
                        else foreach (Organelle o in v.OrganelleList()) if (!o.Starter && !o.Built) found = true;
                    }
                    if (!found) { Done(1, "tracks " + moment + ": the greedy normal seed-1 run never got there"); return; }
                }
                else if (scene == "toxins") { }   // ToxinMoment stopped on the step
                else if (scene == "organelles")
                {
                    // every moment: the scripted normal seed-1 run (job 071) on the first step cell 1 has a built
                    // ribosome, vacuole and lysosome
                    bool found = OrganelleShot.Reached(loop.Session.View);
                    for (int i = 0; i < OrganelleShot.MaxSteps && !loop.Session.Done && !found; i++)
                    {
                        loop.Tick(OrganelleShot.Next(loop.Session.View));
                        found = OrganelleShot.Reached(loop.Session.View);
                    }
                    if (!found) { Done(1, "organelles " + moment + ": the scripted seed-1 run has no built ribosome, vacuole and lysosome in cell 1 after " + OrganelleShot.MaxSteps + " steps"); return; }
                }
                else if (scene == "finale")
                {
                    // the greedy normal seed-1 run (job 076): gluing on the first step a seam is at least half glued,
                    // framed as the game frames cell 1; organism once the run is complete (the jump below settles the
                    // ending camera; the OnGUI window is not in shots)
                    Difficulty d;
                    IPolicy bot = Policies.Create("greedy", 1, out d);
                    bool found = false;
                    for (int i = 0; i < 120000 && !loop.Session.Done && !found; i++)
                    {
                        loop.Tick(bot.Decide(loop.Session.View));
                        Observation v = loop.Session.View;
                        if (moment == "gluing")
                            for (int p = 0; p < Cytocoon.Core.Places.PairCount; p++) found |= v.IsSeam(p) && v.SeamPercent(p) >= 50;
                    }
                    if (moment == "organism") found = loop.Session.Done && loop.Session.Outcome == Outcome.Complete;
                    if (!found) { Done(1, "finale " + moment + ": the greedy normal seed-1 run never got there"); return; }
                }
                else if (scene == "colony" && moment != "four-trouble")
                {
                    // two: the greedy seed-1 run once its second cell's birth has ended; birth: half way through that birth
                    Difficulty d;
                    IPolicy bot = Policies.Create("greedy", 1, out d);
                    int until = moment == "birth" ? birthSteps / 2 : birthSteps;
                    bool found = false;
                    for (int i = 0; i < 60000 && !loop.Session.Done && !found; i++)
                    {
                        loop.Tick(bot.Decide(loop.Session.View));
                        Observation v = loop.Session.View;
                        found = v.Cells >= 2 && v.Cell(1).Age >= until;
                    }
                    if (!found) { Done(1, "colony " + moment + ": the greedy seed-1 run never got there"); return; }
                }
                else if (scene != "colony")
                {
                    // grown and both mito moments: the greedy seed-1 run until its third cell's birth has ended (a
                    // colony since job 068); virus: until two viruses.
                    Difficulty d;
                    IPolicy bot = Policies.Create("greedy", 1, out d);
                    for (int i = 0; i < 60000 && !loop.Session.Done; i++)
                    {
                        loop.Tick(bot.Decide(loop.Session.View));
                        Observation v = loop.Session.View;
                        if (moment != "virus" && v.Cells >= 3 && v.Cell(2).Age >= birthSteps) break;
                        if (moment == "virus" && v.Viruses >= 2) break;
                    }
                }
                loop.Aim(0f, true);
                loop.Render(1280f, 720f);
                if (scene == "membrane")
                {
                    // the wall point at angle 225° (towards the camera), half way up, at closeUpSize of membrane.txt
                    if (!loop.View.PaintedMembraneOn) { Done(1, "membrane close: the painted membrane is off (see the warning above)"); return; }
                    cam.transform.position = loop.View.MembraneCloseUpPoint - cam.transform.forward * 40f;
                    cam.orthographicSize = loop.View.MembraneCloseUpSize;
                }
                else if (scene == "nucleus")
                {
                    // the middle of the painted nucleus, at closeUpSize of nucleus.txt
                    if (!loop.View.PaintedNucleusOn) { Done(1, "nucleus close: the painted nucleus is off (see the warning above)"); return; }
                    cam.transform.position = loop.View.NucleusCloseUpPoint - cam.transform.forward * 40f;
                    cam.orthographicSize = loop.View.NucleusCloseUpSize;
                }
                else if (scene == "transporter")
                {
                    // the first transporter's axis, half its height above its base, at closeUpSize of transporter.txt
                    if (!loop.View.PaintedTransporterOn) { Done(1, "transporter close: the painted transporter is off (see the warning above)"); return; }
                    cam.transform.position = loop.View.TransporterCloseUpPoint - cam.transform.forward * 40f;
                    cam.orthographicSize = loop.View.TransporterCloseUpSize;
                }
                else if (scene == "er")
                {
                    // the starter ER's axis, half way up, at closeUpSize of er.txt
                    if (!loop.View.PaintedErOn) { Done(1, "er close: the painted ER is off (see the warning above)"); return; }
                    if (!loop.View.HasEr) { Done(1, "er close: the first frame has no ER"); return; }
                    cam.transform.position = loop.View.ErCloseUpPoint - cam.transform.forward * 40f;
                    cam.orthographicSize = loop.View.ErCloseUpSize;
                }
                else if (scene == "organelles" && moment != "whole")
                {
                    // the axis of cell 1's first built organelle of the kind, half its height above its base, at closeUpSize of its file
                    Kind k = moment == "ribosome" ? Kind.Ribosome : moment == "vacuole" ? Kind.Vacuole : Kind.Lysosome;
                    if (!loop.View.PaintedLatheOn(k)) { Done(1, "organelles " + moment + ": the painted " + moment + " is off (see the warning above)"); return; }
                    if (!loop.View.HasBuilt(k)) { Done(1, "organelles " + moment + ": cell 1 has no built " + moment); return; }
                    cam.transform.position = loop.View.LatheCloseUpPoint(k) - cam.transform.forward * 40f;
                    cam.orthographicSize = loop.View.LatheCloseUpSize(k);
                }
                else if (moment == "close")
                {
                    MitoProjector first = loop.View.FirstMito;
                    if (first == null) { Done(1, "mito close: the grown state has no painted mitochondrion (none built, or the look is off: see the warning above)"); return; }
                    cam.transform.position = loop.View.MitoCentre(first) - cam.transform.forward * 40f;
                    cam.orthographicSize = loop.View.CloseUpSize;
                }
                Capture(cam, file);
                Done(0, "shot " + file);
            }
            catch (Exception e)
            {
                Done(1, "shot crashed: " + e);
            }
        }

        /// <summary>
        /// Starts the first run of seeds 1-40 (policy random-hard) that reaches four cells and then has a cell in trouble
        /// (job 068), stopped on that step with every birth ended. Null when found, else the message why not.
        /// </summary>
        static string FourInTrouble(GameLoop loop)
        {
            loop.difficulty = Difficulty.Hard;
            int percent = loop.Colony == null ? 50 : loop.Colony.Data.TroubleHealthPercent;
            for (ulong seed = 1; seed <= 40; seed++)
            {
                Difficulty d;
                IPolicy bot = Policies.Create("random-hard", seed, out d);
                loop.Begin(seed);
                int born = int.MaxValue;
                for (int i = 0; i < 120000 && !loop.Session.Done; i++)
                {
                    loop.Tick(bot.Decide(loop.Session.View));
                    Observation v = loop.Session.View;
                    if (v.Cells < 4) continue;
                    born = Math.Min(born, v.Frame);
                    if (v.Frame - born < 2 * loop.Colony.Data.DivideSeconds * Cytocoon.Core.Game.StepsPerSecond) continue;
                    for (int c = 0; c < v.Cells; c++)
                        if (Cytocoon.Look.CellStatus.Of(v.Cell(c), percent).Trouble) return null;
                }
            }
            return "colony four-trouble: no random-hard run of seeds 1-40 reached four cells with a cell in trouble";
        }

        /// <summary>
        /// The toxin moments (job 070), stopped on their step: haze, the first greedy-hard run of seeds 1-40 on the first
        /// step its cell 1 holds at least toxinSlowFrom toxins while toxins seep in; peroxisome, the first such run with,
        /// after that step, a built peroxisome of cell 1 at work, on its first step. Null when found, else why not.
        /// </summary>
        static string ToxinMoment(GameLoop loop, string moment)
        {
            loop.difficulty = Difficulty.Hard;
            for (ulong seed = 1; seed <= 40; seed++)
            {
                Difficulty d;
                IPolicy bot = Policies.Create("greedy-hard", seed, out d);
                loop.Begin(seed);
                bool haze = false;
                for (int i = 0; i < 120000 && !loop.Session.Done; i++)
                {
                    loop.Tick(bot.Decide(loop.Session.View));
                    Observation one = loop.Session.View.Cell(0);
                    if (!haze && one.ToxinPhase == ToxinPhase.Seeping && one.Toxins >= one.ToxinSlowFrom)
                    {
                        haze = true;
                        if (moment == "haze") return null;
                    }
                    if (!haze) continue;
                    foreach (Organelle o in one.OrganelleList())
                        if (o.Kind == Kind.Peroxisome && o.Built && o.Broken > 0) return null;
                }
                // peroxisome: a run whose cell 1 had no room for one goes on to the next seed
            }
            if (moment == "peroxisome") return "toxins peroxisome: no greedy-hard run of seeds 1-40 had a peroxisome of cell 1 at work after the haze";
            return "toxins " + moment + ": no greedy-hard run of seeds 1-40 had cell 1 at toxinSlowFrom toxins while they seep in";
        }

        /// <summary>Renders the camera into a 1280×720 PNG at file.</summary>
        static void Capture(Camera cam, string file)
        {
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, tex.EncodeToPNG());
        }
    }
}
