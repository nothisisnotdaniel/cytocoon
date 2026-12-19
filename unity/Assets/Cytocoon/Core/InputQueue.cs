using System.Collections.Generic;

namespace Cytocoon.Core
{
    /// <summary>
    /// The player's actions waiting for the rules (job 067): first in, first out, one per fixed step, at most
    /// <see cref="Capacity"/>. It replaces "the last choice wins", so several placements made while paused all reach
    /// the rules, in order. Plain C#: the input layer fills it and each fixed step takes one frame from it.
    /// </summary>
    public sealed class InputQueue
    {
        public const int Capacity = 32;

        /// <summary>The message shown when a 33rd action is refused.</summary>
        public const string FullMessage = "Too many actions waiting: let the cell catch up.";

        readonly Queue<InputFrame> waiting = new Queue<InputFrame>();

        public int Count { get { return waiting.Count; } }

        /// <summary>Adds an action at the end. Returns null when it was taken, else the message why not (the queue is full).</summary>
        public string Add(InputFrame f)
        {
            if (f.Actions == 0) return null;
            if (waiting.Count >= Capacity) return FullMessage;
            waiting.Enqueue(f);
            return null;
        }

        /// <summary>The input of one fixed step: the oldest action, or no input when none waits.</summary>
        public InputFrame Take()
        {
            return waiting.Count > 0 ? waiting.Dequeue() : InputFrame.None;
        }

        /// <summary>The actions waiting, oldest first (the view draws queued placements as "waiting" ghosts).</summary>
        public IEnumerable<InputFrame> Waiting { get { return waiting; } }

        public void Clear() { waiting.Clear(); }
    }
}
