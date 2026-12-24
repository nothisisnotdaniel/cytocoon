using System.Collections.Generic;
using Cytocoon.Core;
using Cytocoon.Look;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Cytocoon.Game
{
    /// <summary>
    /// The only place that reads devices. It turns keys, clicks and HUD taps into actions in the hand's
    /// <see cref="InputQueue"/> (job 067: first in, first out, one per fixed step, up to 32), which go through
    /// <see cref="Session.Tick"/> like replay and bot input; each action carries the cell selected when it was given
    /// (job 068, <see cref="CellHand"/>). Keys: 1-7 choose a kind to place (transporter, mitochondrion, ribosome,
    /// vacuole, lysosome, ER, peroxisome (job 070); the same key again drops it), T chooses the track tool, G grows the
    /// membrane by one room, V, L and P pick the vacuole, the lysosome (job 066) and the peroxisome gene (job 070) for
    /// the nucleus, N opens or closes the nucleus panel,
    /// C selects the next cell (job 068), Space pauses, Tab changes the speed (1x, 2x, 3x), Esc drops the choice or
    /// cancels a drag, X or Delete removes the track under the pointer. Mouse: a left click on another cell selects it
    /// and does nothing else; in the selected cell a left click with a kind chosen places it there, and a left press
    /// on an organelle dragged 8 px or more to another organelle lays a track; a right click (or Ctrl + click on macOS)
    /// on a track removes it, anywhere else drops the choice. A press on a HUD rectangle never reaches the floor. The
    /// pointer's floor point is the camera ray met with the floor, in rule units of the selected cell, rounded: only
    /// that goes into an input. The selection, the choice, the drag, pause, speed and the panel never reach the rules.
    /// </summary>
    public sealed class PlatformInput
    {
        /// <summary>A press must move this many pixels to become a track drag.</summary>
        public const float DragPixels = 8f;

        /// <summary>The selected cell, the chosen kind or tool, the drag and the queue (view only until a step takes an action).</summary>
        public readonly CellHand Hand = new CellHand();
        /// <summary>The message box's line (real time, view only).</summary>
        public readonly MessageLine Messages = new MessageLine();

        public InputQueue Queue { get { return Hand.Queue; } }
        /// <summary>The index of the selected cell (0 is cell 1).</summary>
        public int Selected { get { return Hand.Selected; } }
        public Kind Chosen { get { return Hand.Chosen; } }
        public bool TrackTool { get { return Hand.TrackTool; } }
        /// <summary>The organelle a press started on (0 for none) and whether it moved far enough to be a track drag.</summary>
        public int DragFrom { get { return Hand.DragFrom; } }
        public bool Dragging { get { return Hand.Dragging; } }

        public bool PausePressed { get; private set; }
        public bool SpeedPressed { get; private set; }
        /// <summary>N was pressed: open or close the nucleus panel (view only).</summary>
        public bool NucleusPressed { get; private set; }

        /// <summary>True when a pointer is there; then <see cref="PointerX"/> and <see cref="PointerY"/> are its place in window pixels, y down.</summary>
        public bool HasPointer { get; private set; }
        public float PointerX { get; private set; }
        public float PointerY { get; private set; }

        /// <summary>What lies under the pointer, seen from the selected cell.</summary>
        public PointerTarget Target { get; private set; }
        /// <summary>True when the pointer is over the selected cell's floor and not over the HUD; then <see cref="Floor"/> is its rule point.</summary>
        public bool OnFloor { get { return Target.Over == Over.Floor; } }
        public Spot Floor { get { return Target.Spot; } }
        /// <summary>The organelle id under the pointer, or 0.</summary>
        public int HoverOrganelle { get { return OnFloor ? Target.Organelle : 0; } }
        /// <summary>True when the pointer is over a track (and not over an organelle); then <see cref="HoverTrackValue"/> is it.</summary>
        public bool HoverTrack { get { return OnFloor && Target.OnTrack; } }
        public Track HoverTrackValue { get { return Target.Track; } }
        /// <summary>The colony's floor point under the pointer (world units of the colony), when <see cref="HasFloorPoint"/>.</summary>
        public bool HasFloorPoint { get; private set; }
        public Vec3 FloorPoint { get; private set; }

        float pressX, pressY;

        /// <summary>The HUD rectangles drawn in the last OnGUI: a press inside one never reaches the floor.</summary>
        public readonly List<HudRect> HudRects = new List<HudRect>();

        /// <summary>The answer to the player's own action: shown at once (real time, view only).</summary>
        public void Say(string message) { Messages.Answer(message, Time.unscaledTimeAsDouble); }

        /// <summary>News about the colony: waits its turn in the message box.</summary>
        public void Tell(string message) { Messages.Tell(message); }

        void Answer(string refused) { if (refused != null) Say(refused); }

        /// <summary>A kind chosen with its key or build button: the same one again drops it.</summary>
        public void Choose(Kind k) { Hand.Choose(k); }

        /// <summary>The track tool chosen with T or its button: again drops it.</summary>
        public void ChooseTrack() { Hand.ChooseTrack(); }

        /// <summary>Drops the chosen kind or tool, and any drag.</summary>
        public void Drop() { Hand.Drop(); }

        /// <summary>Selects a cell (the strip, a click, C); false when it was selected already.</summary>
        public bool Select(int cell) { return Hand.Select(cell); }

        /// <summary>"Grow the membrane" chosen in the HUD, for the selected cell.</summary>
        public void QueueGrow() { Answer(Hand.Give(InputFrame.GrowMembrane)); }

        /// <summary>A gene picked in the HUD or with its key, for the selected cell.</summary>
        public void QueueGene(Kind k) { Answer(Hand.Give(InputFrame.PickGene(k))); }

        bool OverHud(float x, float y)
        {
            foreach (HudRect r in HudRects) if (r.Contains(x, y)) return true;
            return false;
        }

        /// <summary>
        /// Call once per rendered frame with the camera and the colony: reads the devices, finds what is under the
        /// pointer and queues the actions. They wait until fixed steps take them.
        /// </summary>
        public void Poll(Camera cam, ColonyView colony, Observation v)
        {
            PausePressed = SpeedPressed = NucleusPressed = TitlePressed = false;
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            HasPointer = mouse != null;
            HasFloorPoint = false;
            var target = new PointerTarget { Cell = -1 };
            if (mouse != null)
            {
                Vector2 at = mouse.position.ReadValue();
                PointerX = at.x;
                PointerY = Screen.height - at.y;
                bool overHud = OverHud(PointerX, PointerY);
                if (overHud) target.Over = Over.Hud;
                else if (cam != null && colony != null)
                {
                    Ray ray = cam.ScreenPointToRay(new Vector3(at.x, at.y, 0f));
                    Transform root = colony.Root.transform;
                    Vector3 o = root.InverseTransformPoint(ray.origin), d = root.InverseTransformDirection(ray.direction);
                    Vec3 hit;
                    if (RuleSpace.OnFloor(new Vec3(o.x, o.y, o.z), new Vec3(d.x, d.y, d.z), colony.Cell(0).FloorTop, out hit))
                    {
                        HasFloorPoint = true;
                        FloorPoint = hit;
                        target = PointerTarget.At(colony.Grid, v, Selected, false, hit.X, hit.Z);
                    }
                }
            }
            if (v.Over)
            {
                // job 076: on the ending screen only Return, Enter or keypad Enter acts (back to the title); the
                // game keys and the presses into the world do nothing
                Target = new PointerTarget { Cell = -1, Over = target.Over == Over.Hud ? Over.Hud : Over.Nothing };
                TitlePressed = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
                return;
            }
            Target = target;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) Choose(Kind.Transporter);
                if (kb.digit2Key.wasPressedThisFrame) Choose(Kind.Mitochondrion);
                if (kb.digit3Key.wasPressedThisFrame) Choose(Kind.Ribosome);
                if (kb.digit4Key.wasPressedThisFrame) Choose(Kind.Vacuole);
                if (kb.digit5Key.wasPressedThisFrame) Choose(Kind.Lysosome);
                if (kb.digit6Key.wasPressedThisFrame) Choose(Kind.Er);
                if (kb.digit7Key.wasPressedThisFrame) Choose(Kind.Peroxisome);
                if (kb.tKey.wasPressedThisFrame) ChooseTrack();
                if (kb.gKey.wasPressedThisFrame) QueueGrow();
                if (kb.vKey.wasPressedThisFrame) QueueGene(Kind.Vacuole);
                if (kb.lKey.wasPressedThisFrame) QueueGene(Kind.Lysosome);
                if (kb.pKey.wasPressedThisFrame) QueueGene(Kind.Peroxisome);
                if (kb.cKey.wasPressedThisFrame) Hand.Next(v.Cells);
                if (kb.escapeKey.wasPressedThisFrame) Hand.Escape();
                if (kb.xKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame) Answer(Hand.RemoveTrack(Target));
                NucleusPressed = kb.nKey.wasPressedThisFrame;
                PausePressed = kb.spaceKey.wasPressedThisFrame;
                SpeedPressed = kb.tabKey.wasPressedThisFrame;
            }
            if (mouse == null) return;
            bool mac = Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor;
            bool ctrl = kb != null && kb.ctrlKey.isPressed;
            bool leftDown = mouse.leftButton.wasPressedThisFrame, rightDown = mouse.rightButton.wasPressedThisFrame;
            if (leftDown && mac && ctrl) { leftDown = false; rightDown = true; }
            if (rightDown) Answer(Hand.RightPress(Target));
            if (leftDown)
            {
                Answer(Hand.Press(Target));
                pressX = PointerX;
                pressY = PointerY;
            }
            if (DragFrom != 0 && mouse.leftButton.isPressed && !Dragging)
            {
                float dx = PointerX - pressX, dy = PointerY - pressY;
                if (dx * dx + dy * dy >= DragPixels * DragPixels) Hand.Drag();
            }
            if (DragFrom != 0 && mouse.leftButton.wasReleasedThisFrame) Answer(Hand.Release(Target));
        }

        /// <summary>True on the frame Return, Enter or keypad Enter was pressed on the ending screen (job 076).</summary>
        public bool TitlePressed { get; private set; }

        /// <summary>The input of one fixed step: the oldest waiting action.</summary>
        public InputFrame Read() { return Queue.Take(); }
    }
}
