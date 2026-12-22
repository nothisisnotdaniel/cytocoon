using System.Collections.Generic;

namespace Cytocoon.Core
{
    /// <summary>The phases of a toxin spell (job 070): the outside is clear, a haze is coming, or toxins seep in.</summary>
    public enum ToxinPhase { Clear = 0, Coming = 1, Seeping = 2 }

    /// <summary>
    /// The colony's toxin spell state (job 070, rules 1 to 3), shared by every cell like the food and oxygen outside.
    /// No spell before step <see cref="Tuning.ToxinGraceFrames"/>; then, while the outside is clear, one roll every
    /// <see cref="Tuning.ToxinCheckFrames"/> steps with <see cref="Tuning.ToxinChance"/> percent. A hit is coming for
    /// <see cref="Tuning.ToxinWarnFrames"/> steps, then seeping for <see cref="Tuning.ToxinSpellFrames"/> steps, then
    /// clear, and the roll timer starts over. It steps on its own from the tuning and a <see cref="Rng"/>, with no
    /// cell in it, so a test can step it alone; the game steps it with <see cref="Game.Random"/>. Whole numbers only.
    /// </summary>
    public sealed class ToxinSpell
    {
        /// <summary>The events of the spell: rolled, seeping begins, over.</summary>
        public const string ComingEvent = "toxin-coming", SeepingEvent = "toxins", EndEvent = "toxins-end";

        public ToxinPhase Phase { get; private set; }
        /// <summary>Steps left in the coming or seeping phase (0 while clear).</summary>
        public int Left { get; private set; }
        /// <summary>Steps until the next roll while clear: the roll happens on the step it is 0.</summary>
        public int RollTimer { get; private set; }

        /// <summary>A run starts clear, with the grace before the first roll.</summary>
        public ToxinSpell(Tuning t)
        {
            Phase = ToxinPhase.Clear;
            RollTimer = t.ToxinGraceFrames;
        }

        /// <summary>
        /// One step: rolls while clear and the timer is out, else counts the phase down. The events of the step are
        /// added to <paramref name="events"/> in order. A hit with no warning seeps at once.
        /// </summary>
        public void Step(Tuning t, Rng random, List<string> events)
        {
            switch (Phase)
            {
                case ToxinPhase.Clear:
                    if (RollTimer > 0)
                    {
                        RollTimer--;
                        return;
                    }
                    RollTimer = t.ToxinCheckFrames - 1;
                    if (random.Chance(t.ToxinChance)) Come(t, events);
                    return;
                case ToxinPhase.Coming:
                    if (--Left <= 0) Seep(t, events);
                    return;
                default:
                    if (--Left <= 0)
                    {
                        Phase = ToxinPhase.Clear;
                        Left = 0;
                        RollTimer = t.ToxinCheckFrames - 1;
                        events.Add(EndEvent);
                    }
                    return;
            }
        }

        /// <summary>
        /// Starts a spell now, as a hit of the roll does: coming for <see cref="Tuning.ToxinWarnFrames"/> steps (for
        /// tests and the bots' start states). Does nothing unless the outside is clear.
        /// </summary>
        public void Force(Tuning t, List<string> events)
        {
            if (Phase == ToxinPhase.Clear) Come(t, events);
        }

        void Come(Tuning t, List<string> events)
        {
            Phase = ToxinPhase.Coming;
            Left = t.ToxinWarnFrames;
            events.Add(ComingEvent);
            if (Left <= 0) Seep(t, events);
        }

        void Seep(Tuning t, List<string> events)
        {
            Phase = ToxinPhase.Seeping;
            Left = t.ToxinSpellFrames;
            events.Add(SeepingEvent);
        }

        /// <summary>The phase always; the steps left and the roll timer only with the clock, like the other timers.</summary>
        public void AddTo(ref Hash h, bool withClock)
        {
            h.Add((int)Phase);
            if (!withClock) return;
            h.Add(Left);
            h.Add(RollTimer);
        }
    }
}
