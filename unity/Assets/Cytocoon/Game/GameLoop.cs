using System;
using System.IO;
using Cytocoon.Core;
using Cytocoon.Look;
using UnityEngine;

namespace Cytocoon.Game
{
    /// <summary>
    /// The Unity side of a run: reads the data files, steps the rules at a fixed 60 Hz from its own time
    /// accumulator (game logic never sees frame time), feeds them platform input through the input layer (one queued action per fixed step, job 067) and
    /// draws the result, interpolating between steps. Pause stops the accumulator and speed (1x, 2x, 3x) scales
    /// it; neither reaches the rules. Every human run is recorded; the replay is saved when the run ends.
    /// </summary>
    public sealed class GameLoop : MonoBehaviour
    {
        const double Step = 1.0 / Cytocoon.Core.Game.StepsPerSecond;
        const int MaxStepsPerFrame = 8;

        public Difficulty difficulty = Difficulty.Normal;
        public Camera viewCamera;

        readonly PlatformInput input = new PlatformInput();
        Session session;
        CellView view;
        double accumulator;
        bool saved;

        public Session Session { get { return session; } }
        /// <summary>The view of the current run (the editor's shot command frames the close-up with it).</summary>
        public CellView View { get { return view; } }
        public PlatformInput PlayerInput { get { return input; } }
        public bool Paused { get; set; }
        public int Speed { get; private set; } = 1;
        /// <summary>Whether the nucleus panel of the HUD is open (job 066): view only, closed at the start of a game.</summary>
        public bool NucleusPanelOpen { get; set; }

        /// <summary>
        /// Where the nucleus is in the window, in pixels with y down, through the game camera (the HUD draws the
        /// nucleus's tag there); the window's centre when there is no camera.
        /// </summary>
        public Vector2 NucleusScreenPoint
        {
            get
            {
                if (viewCamera == null || view == null) return new Vector2(Screen.width / 2f, Screen.height / 2f);
                Vector3 p = viewCamera.WorldToScreenPoint(view.NucleusCloseUpPoint);
                return new Vector2(p.x, Screen.height - p.y);
            }
        }

        public static GameData LoadData()
        {
            return new GameData(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "data", "tuning.txt")));
        }

        void Start()
        {
            // The seed is picked once, outside the rules, and stored in the replay.
            Begin(unchecked((ulong)Environment.TickCount));
        }

        /// <summary>Starts a new run (also used by the editor's shot command).</summary>
        public void Begin(ulong seed)
        {
            session = new Session(LoadData().NewGame(difficulty, seed), 0);
            session.SoftlockFrames = int.MaxValue; // a human may leave the cell running; the watchdog is for bots
            accumulator = 0;
            saved = false;
            NucleusPanelOpen = false;
            input.Queue.Clear();
            input.Drop();
            if (view != null)
            {
                if (Application.isPlaying) Destroy(view.Root);
                else DestroyImmediate(view.Root);
            }
            view = new CellView(transform);
            if (viewCamera == null) viewCamera = Camera.main;
            if (viewCamera != null) CellView.Fit(viewCamera);
            RenderSettings.ambientLight = new Color32(0x6a, 0x4a, 0x4e, 255);
            Render();
        }

        /// <summary>One fixed step with the given input; the editor's shot command drives runs with this.</summary>
        public void Tick(InputFrame f) { session.Tick(f); }

        public void Render() { view.Draw(session.View, accumulator / Step, input); }

        public void CycleSpeed() { Speed = Speed % 3 + 1; }

        void Update()
        {
            if (session == null) return;
            input.Poll(viewCamera, view.Root.transform, view.FloorTop, session.View);
            if (input.PausePressed) Paused = !Paused;
            if (input.SpeedPressed) CycleSpeed();
            if (input.NucleusPressed) NucleusPanelOpen = !NucleusPanelOpen;
            if (!Paused) accumulator += Math.Min(Time.unscaledDeltaTime, 0.25) * Speed;
            int steps = 0, max = MaxStepsPerFrame * Speed;
            while (accumulator >= Step && steps < max && !session.Done)
            {
                int seen = session.Game.Events.Count;
                session.Tick(input.Read());
                // a queued placement the rules refused after all: its reason in the message box (view only)
                for (int e = seen; e < session.Game.Events.Count; e++)
                    if (session.Game.Events[e].Type == "place-blocked") input.Say(HudText.PlaceBlocked(session.View, session.Game.Events[e].Detail));
                accumulator -= Step;
                steps++;
            }
            if (steps == max) accumulator = 0;
            Render();
            if (session.Done && !saved) SaveReplay();
        }

        void OnGUI()
        {
            if (session != null) Hud.Draw(this);
        }

        public void Restart() { Begin(unchecked((ulong)Environment.TickCount)); }

        void SaveReplay()
        {
            saved = true;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "replays");
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, Tuning.Name(difficulty) + "-" + session.Game.Seed + ".replay");
                File.WriteAllText(file, session.Recorder.Replay.Write());
                Debug.Log("Cytocoon: " + Outcomes.Id(session.Outcome) + ", replay saved to " + file);
            }
            catch (IOException e)
            {
                Debug.LogWarning("Cytocoon: could not save the replay: " + e.Message);
            }
        }
    }
}
