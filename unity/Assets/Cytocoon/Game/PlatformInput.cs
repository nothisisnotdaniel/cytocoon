using Cytocoon.Core;
using UnityEngine.InputSystem;

namespace Cytocoon.Game
{
    /// <summary>
    /// The only place that reads devices. It turns keys and HUD taps into one <see cref="InputFrame"/> per fixed
    /// step, which goes through <see cref="Session.Tick"/> like replay and bot input. Keys: 1-6 build
    /// (transporter, mitochondrion, ribosome, vacuole, lysosome, ER), G grows the membrane by one room, V and L pick
    /// the vacuole and the lysosome gene for the nucleus (job 066), N opens or closes the nucleus panel, Space
    /// pauses, Tab changes the speed (1x, 2x, 3x). Pause, speed and the panel never reach the rules: they only change
    /// how many steps run per rendered frame or what the HUD shows. A build, grow or gene pick chosen while paused
    /// waits here for the next fixed step. The
    /// pointer's place is read here too (the HUD shows its one-line explanations there); it never reaches the rules.
    /// </summary>
    public sealed class PlatformInput
    {
        InputFrame queued = InputFrame.None;

        public bool PausePressed { get; private set; }
        public bool SpeedPressed { get; private set; }
        /// <summary>N was pressed: open or close the nucleus panel (view only).</summary>
        public bool NucleusPressed { get; private set; }

        /// <summary>True when a pointer is there; then <see cref="PointerX"/> and <see cref="PointerY"/> are its place in window pixels, y down.</summary>
        public bool HasPointer { get; private set; }
        public float PointerX { get; private set; }
        public float PointerY { get; private set; }

        /// <summary>A build chosen in the HUD; it reaches the rules at the next fixed step.</summary>
        public void Queue(Kind k) { queued = new InputFrame(k); }

        /// <summary>"Grow the membrane" chosen in the HUD; it reaches the rules at the next fixed step.</summary>
        public void QueueGrow() { queued = InputFrame.GrowMembrane; }

        /// <summary>A gene picked in the HUD or with its key; it reaches the rules at the next fixed step.</summary>
        public void QueueGene(Kind k) { queued = InputFrame.PickGene(k); }

        /// <summary>What waits for the next fixed step (the last choice wins: a step carries one action).</summary>
        public InputFrame Queued { get { return queued; } }

        /// <summary>Call once per rendered frame; presses are kept until a fixed step reads them.</summary>
        public void Poll()
        {
            PausePressed = SpeedPressed = NucleusPressed = false;
            var mouse = Mouse.current;
            HasPointer = mouse != null;
            if (mouse != null)
            {
                var at = mouse.position.ReadValue();
                PointerX = at.x;
                PointerY = UnityEngine.Screen.height - at.y;
            }
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame) Queue(Kind.Transporter);
            if (kb.digit2Key.wasPressedThisFrame) Queue(Kind.Mitochondrion);
            if (kb.digit3Key.wasPressedThisFrame) Queue(Kind.Ribosome);
            if (kb.digit4Key.wasPressedThisFrame) Queue(Kind.Vacuole);
            if (kb.digit5Key.wasPressedThisFrame) Queue(Kind.Lysosome);
            if (kb.digit6Key.wasPressedThisFrame) Queue(Kind.Er);
            if (kb.gKey.wasPressedThisFrame) QueueGrow();
            if (kb.vKey.wasPressedThisFrame) QueueGene(Kind.Vacuole);
            if (kb.lKey.wasPressedThisFrame) QueueGene(Kind.Lysosome);
            NucleusPressed = kb.nKey.wasPressedThisFrame;
            PausePressed = kb.spaceKey.wasPressedThisFrame;
            SpeedPressed = kb.tabKey.wasPressedThisFrame;
        }

        /// <summary>The input of one fixed step.</summary>
        public InputFrame Read()
        {
            InputFrame f = queued;
            queued = InputFrame.None;
            return f;
        }
    }
}
