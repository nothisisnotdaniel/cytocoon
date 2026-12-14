using Cytocoon.Core;
using UnityEngine.InputSystem;

namespace Cytocoon.Game
{
    /// <summary>
    /// The only place that reads devices. It turns keys and HUD taps into one <see cref="InputFrame"/> per fixed
    /// step, which goes through <see cref="Session.Tick"/> like replay and bot input. Keys: 1-5 build
    /// (transporter, mitochondrion, ribosome, vacuole, lysosome), Space pauses, Tab changes the speed (1x, 2x, 3x).
    /// Pause and speed never reach the rules: they only change how many steps run per rendered frame.
    /// </summary>
    public sealed class PlatformInput
    {
        Kind queued = Kind.None;

        public bool PausePressed { get; private set; }
        public bool SpeedPressed { get; private set; }

        /// <summary>A build chosen in the HUD; it reaches the rules at the next fixed step.</summary>
        public void Queue(Kind k) { queued = k; }
        public Kind Queued { get { return queued; } }

        /// <summary>Call once per rendered frame; presses are kept until a fixed step reads them.</summary>
        public void Poll()
        {
            PausePressed = SpeedPressed = false;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame) queued = Kind.Transporter;
            if (kb.digit2Key.wasPressedThisFrame) queued = Kind.Mitochondrion;
            if (kb.digit3Key.wasPressedThisFrame) queued = Kind.Ribosome;
            if (kb.digit4Key.wasPressedThisFrame) queued = Kind.Vacuole;
            if (kb.digit5Key.wasPressedThisFrame) queued = Kind.Lysosome;
            PausePressed = kb.spaceKey.wasPressedThisFrame;
            SpeedPressed = kb.tabKey.wasPressedThisFrame;
        }

        /// <summary>The input of one fixed step.</summary>
        public InputFrame Read()
        {
            var f = new InputFrame(queued);
            queued = Kind.None;
            return f;
        }
    }
}
