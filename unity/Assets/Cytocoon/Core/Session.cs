using System;

namespace Cytocoon.Core
{
    /// <summary>
    /// One run: the game, the input layer (every input goes through <see cref="Tick"/>, which records it),
    /// and the run's watchdogs: a frame limit (timeout), a softlock check (no progress and no play-state change
    /// for <see cref="SoftlockFrames"/> steps) and errors (crash). The Unity loop, the replay player and the
    /// bots all drive a Session the same way.
    /// </summary>
    public sealed class Session
    {
        public const int DefaultSoftlockFrames = 600;

        public readonly Game Game;
        /// <summary>The view of cell 1; <see cref="Observation.Cell"/> gives the others.</summary>
        public readonly Observation View;
        public readonly Recorder Recorder;
        public int MaxFrames;
        public int SoftlockFrames = DefaultSoftlockFrames;

        public Outcome Outcome { get; private set; }
        public string CrashMessage { get; private set; }

        ulong lastHash;
        long lastProgress = long.MinValue;
        int still;

        public Session(Game game, int maxFrames)
        {
            Game = game;
            View = new Observation(game);
            Recorder = new Recorder(game.Tuning.Difficulty, game.Seed);
            MaxFrames = maxFrames;
        }

        public bool Done { get { return Outcome != Outcome.None; } }

        /// <summary>One fixed update with one input.</summary>
        public void Tick(InputFrame input)
        {
            if (Done) return;
            try
            {
                Recorder.Add(input);
                Game.Step(input);
            }
            catch (Exception e)
            {
                Crash(e);
                return;
            }
            if (Game.End != Outcome.None)
            {
                Outcome = Game.End;
                return;
            }
            ulong h = Game.StateHash(false).Value;
            long p = Game.ProgressKey;
            if (h == lastHash && p == lastProgress) still++;
            else still = 0;
            lastHash = h;
            lastProgress = p;
            if (still >= SoftlockFrames)
            {
                Outcome = Outcome.Softlock;
                Game.Emit("softlock");
            }
            else if (MaxFrames > 0 && Game.Frame >= MaxFrames)
            {
                Outcome = Outcome.Timeout;
                Game.Emit("timeout");
            }
        }

        /// <summary>Ends the run as a crash (an error in the rules, an input source or a policy).</summary>
        public void Crash(Exception e)
        {
            if (Done) return;
            CrashMessage = e.GetType().Name + ": " + e.Message;
            Outcome = Outcome.Crash;
            Game.Emit("crash", CrashMessage);
        }
    }
}
