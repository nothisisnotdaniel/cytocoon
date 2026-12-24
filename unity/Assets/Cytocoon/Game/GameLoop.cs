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
    /// it; neither reaches the rules. Every human run is recorded; the replay is saved when the run ends. The colony
    /// (job 068) is drawn by a <see cref="ColonyView"/>; the camera glides to the selected cell in real time.
    /// </summary>
    public sealed class GameLoop : MonoBehaviour
    {
        const double Step = 1.0 / Cytocoon.Core.Game.StepsPerSecond;
        const int MaxStepsPerFrame = 8;

        public Difficulty difficulty = Difficulty.Normal;
        public Camera viewCamera;

        readonly PlatformInput input = new PlatformInput();
        Session session;
        ColonyView colony;
        int shownSelected = -1;
        /// <summary>The cell that died, from its "death" event (its number; 0 while none has).</summary>
        int died;
        bool toldShare;
        /// <summary>Whether this run has told of a toxin spell yet: the first message is the full one (job 070).</summary>
        bool toldSpell;
        double accumulator;
        bool saved;

        public Session Session { get { return session; } }
        /// <summary>The view of the selected cell (the editor's shot command frames the close-up with it).</summary>
        public CellView View { get { return colony == null ? null : colony.Cell(input.Selected); } }
        /// <summary>The view of the colony of the current run.</summary>
        public ColonyView Colony { get { return colony; } }
        /// <summary>The cell that died, by its number; 0 while none has.</summary>
        public int Died { get { return died; } }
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
                if (viewCamera == null || colony == null) return new Vector2(Screen.width / 2f, Screen.height / 2f);
                Vector3 p = viewCamera.WorldToScreenPoint(View.NucleusCloseUpPoint);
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
            OverSince = -1.0;
            NucleusPanelOpen = false;
            died = 0;
            toldShare = false;
            toldSpell = false;
            input.Hand.Reset();
            input.Messages.Clear();
            if (colony != null) colony.Free();
            colony = new ColonyView(transform);
            shownSelected = -1;
            if (viewCamera == null) viewCamera = Camera.main;
            if (viewCamera != null) CellView.Fit(viewCamera);
            RenderSettings.ambientLight = new Color32(0x6a, 0x4a, 0x4e, 255);
            Aim(0f, true);
            Render();
        }

        /// <summary>Points the camera at the selected cell: a glide over dt seconds of real time, or a jump.</summary>
        public void Aim(float dt, bool jump)
        {
            if (viewCamera == null) return;
            float aspect = viewCamera.pixelHeight > 0 ? viewCamera.pixelWidth / (float)viewCamera.pixelHeight : 16f / 9f;
            colony.Aim(viewCamera, session.View, input.Selected, aspect, dt, jump);
        }

        /// <summary>The messages and facts the HUD takes from the events of the steps since the given count.</summary>
        void Watch(int seen)
        {
            Observation v = session.View;
            var events = session.Game.Events;
            for (int e = seen; e < events.Count; e++)
            {
                GameEvent ev = events[e];
                if (ev.Type == "death" && died == 0) died = ev.Cell;
                if (ev.Type == "share" && !toldShare)
                {
                    toldShare = true;
                    input.Tell(HudText.FirstShare);
                }
                string refused = HudText.Refused(v, ev, input.Selected);
                if (refused != null) input.Say(refused);
                else
                {
                    input.Tell(HudText.News(v, events, e, !toldSpell));
                    if (ev.Type == ToxinSpell.ComingEvent) toldSpell = true;
                }
            }
        }

        /// <summary>One fixed step with the given input; the editor's shot command drives runs with this.</summary>
        public void Tick(InputFrame f)
        {
            int seen = session.Game.Events.Count;
            session.Tick(f);
            Watch(seen);
        }

        public void Render() { Render(Screen.width, Screen.height); }

        HudLayout layout;

        /// <summary>The HUD's layout for a window of the given size, made again only when the size changes.</summary>
        public HudLayout Layout(float width, float height)
        {
            if (layout == null || layout.Width != width || layout.Height != height) layout = new HudLayout(width, height);
            return layout;
        }

        /// <summary>Draws the colony for a picture of the given size in pixels (the trouble sacs keep clear of its HUD).</summary>
        public void Render(float width, float height)
        {
            if (input.Selected >= session.View.Cells) input.Hand.Reset();
            if (input.Selected != shownSelected)
            {
                // another cell: the nucleus panel belongs to the cell it was opened for
                if (shownSelected >= 0) NucleusPanelOpen = false;
                shownSelected = input.Selected;
            }
            colony.Draw(session.View, accumulator / Step, input, input.Selected);
            if (viewCamera != null)
                colony.DrawSacs(viewCamera, session.View, Layout(width, height), Time.unscaledTimeAsDouble, !session.View.Over);
        }

        public void CycleSpeed() { Speed = Speed % 3 + 1; }

        void Update()
        {
            if (session == null) return;
            input.Poll(viewCamera, colony, session.View);
            if (input.PausePressed) Paused = !Paused;
            if (input.SpeedPressed) CycleSpeed();
            if (input.NucleusPressed) NucleusPanelOpen = !NucleusPanelOpen;
            if (!Paused) accumulator += Math.Min(Time.unscaledDeltaTime, 0.25) * Speed;
            int steps = 0, max = MaxStepsPerFrame * Speed;
            while (accumulator >= Step && steps < max && !session.Done)
            {
                Tick(input.Read());
                accumulator -= Step;
                steps++;
            }
            if (steps == max) accumulator = 0;
            Aim(Time.unscaledDeltaTime, false);
            Render();
            if (session.Done && !saved) SaveReplay();
            if (session.View.Over && OverSince < 0.0) OverSince = Time.unscaledTimeAsDouble;
            if (session.View.Over && input.TitlePressed && EndWindowShown >= 1f) ToTitle();   // only once the window is fully in
        }

        /// <summary>The real time the ending screen began (job 076), or −1 while the run goes on; the HUD fades its window in from it.</summary>
        public double OverSince { get; private set; } = -1.0;

        /// <summary>How far the ending window has faded in, 0 to 1: after endWindowDelaySeconds of real time, over endWindowFadeSeconds.</summary>
        public float EndWindowShown
        {
            get
            {
                if (OverSince < 0.0 || colony == null) return 0f;
                float shown = (float)(Time.unscaledTimeAsDouble - OverSince - colony.Data.EndWindowDelaySeconds);
                float fade = colony.Data.EndWindowFadeSeconds;
                return fade <= 0f ? (shown >= 0f ? 1f : 0f) : Mathf.Clamp01(shown / fade);
            }
        }

        /// <summary>
        /// Leaves the ending screen (job 076). There is no title screen yet (story #37 points this at it): until then it
        /// starts a new run on the same difficulty with a new seed, which is where the game opens. The finished run's
        /// replay is already saved (on <see cref="Session.Done"/>).
        /// </summary>
        public void ToTitle()
        {
            if (!saved && session != null && session.Done) SaveReplay();
            Begin(unchecked((ulong)Environment.TickCount));
        }

        void OnGUI()
        {
            if (session != null) Hud.Draw(this);
        }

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
