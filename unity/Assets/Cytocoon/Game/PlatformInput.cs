using System.Collections.Generic;
using Cytocoon.Core;
using Cytocoon.Look;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Cytocoon.Game
{
    /// <summary>
    /// The only place that reads devices. It turns keys, clicks and HUD taps into actions in an
    /// <see cref="InputQueue"/> (job 067: first in, first out, one per fixed step, up to 32), which go through
    /// <see cref="Session.Tick"/> like replay and bot input. Keys: 1-6 choose a kind to place (transporter,
    /// mitochondrion, ribosome, vacuole, lysosome, ER; the same key again drops it), T chooses the track tool, G grows
    /// the membrane by one room, V and L pick the vacuole and the lysosome gene for the nucleus (job 066), N opens or
    /// closes the nucleus panel, Space pauses, Tab changes the speed (1x, 2x, 3x), Esc drops the choice or cancels a
    /// drag, X or Delete removes the track under the pointer. Mouse: a left click on the floor with a kind chosen
    /// places it there; a left press on an organelle dragged 8 px or more to another organelle lays a track; a right
    /// click (or Ctrl + click on macOS) on a track removes it, anywhere else drops the choice. A press on a HUD
    /// rectangle never reaches the floor. The pointer's floor point is the camera ray met with the floor, in rule
    /// units, rounded: only that goes into an input. The choice, the drag, pause, speed and the panel never reach the
    /// rules.
    /// </summary>
    public sealed class PlatformInput
    {
        /// <summary>A press must move this many pixels to become a track drag.</summary>
        public const float DragPixels = 8f;

        public readonly InputQueue Queue = new InputQueue();

        public bool PausePressed { get; private set; }
        public bool SpeedPressed { get; private set; }
        /// <summary>N was pressed: open or close the nucleus panel (view only).</summary>
        public bool NucleusPressed { get; private set; }

        /// <summary>True when a pointer is there; then <see cref="PointerX"/> and <see cref="PointerY"/> are its place in window pixels, y down.</summary>
        public bool HasPointer { get; private set; }
        public float PointerX { get; private set; }
        public float PointerY { get; private set; }

        /// <summary>True when the pointer is over the floor and not over the HUD; then <see cref="Floor"/> is its rule point.</summary>
        public bool OnFloor { get; private set; }
        public Spot Floor { get; private set; }
        /// <summary>The organelle id under the pointer, or 0.</summary>
        public int HoverOrganelle { get; private set; }
        /// <summary>True when the pointer is over a track (and not over an organelle); then <see cref="HoverTrackValue"/> is it.</summary>
        public bool HoverTrack { get; private set; }
        public Track HoverTrackValue { get; private set; }

        /// <summary>The kind chosen to place (view only), or None.</summary>
        public Kind Chosen { get; private set; }
        /// <summary>True while the track tool is chosen (view only).</summary>
        public bool TrackTool { get; private set; }

        /// <summary>The organelle a press started on (0 for none) and whether it moved far enough to be a track drag.</summary>
        public int DragFrom { get; private set; }
        public bool Dragging { get; private set; }
        float pressX, pressY;

        /// <summary>The last message for the message box above the build row, and the real time it was given (view only).</summary>
        public string Message { get; private set; }
        public float MessageTime { get; private set; }

        /// <summary>The HUD rectangles drawn in the last OnGUI: a press inside one never reaches the floor.</summary>
        public readonly List<HudRect> HudRects = new List<HudRect>();

        /// <summary>Shows a message in the message box for a while (real time, view only).</summary>
        public void Say(string message)
        {
            Message = message;
            MessageTime = Time.unscaledTime;
        }

        void Add(InputFrame f)
        {
            string refused = Queue.Add(f);
            if (refused != null) Say(refused);
        }

        /// <summary>A kind chosen with its key or build button: the same one again drops it.</summary>
        public void Choose(Kind k)
        {
            Chosen = Chosen == k ? Kind.None : k;
            if (Chosen != Kind.None) TrackTool = false;
        }

        /// <summary>The track tool chosen with T or its button: again drops it.</summary>
        public void ChooseTrack()
        {
            TrackTool = !TrackTool;
            if (TrackTool) Chosen = Kind.None;
        }

        /// <summary>Drops the chosen kind or tool, and any drag.</summary>
        public void Drop()
        {
            Chosen = Kind.None;
            TrackTool = false;
            DragFrom = 0;
            Dragging = false;
        }

        /// <summary>"Grow the membrane" chosen in the HUD.</summary>
        public void QueueGrow() { Add(InputFrame.GrowMembrane); }

        /// <summary>A gene picked in the HUD or with its key.</summary>
        public void QueueGene(Kind k) { Add(InputFrame.PickGene(k)); }

        bool OverHud(float x, float y)
        {
            foreach (HudRect r in HudRects) if (r.Contains(x, y)) return true;
            return false;
        }

        /// <summary>
        /// Call once per rendered frame with the camera, the cell's transform and the floor's height: reads the
        /// devices, finds what is under the pointer and queues the actions. They wait until fixed steps take them.
        /// </summary>
        public void Poll(Camera cam, Transform cell, float floor, Observation v)
        {
            PausePressed = SpeedPressed = NucleusPressed = false;
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            HasPointer = mouse != null;
            OnFloor = false;
            HoverOrganelle = 0;
            HoverTrack = false;
            if (mouse != null)
            {
                Vector2 at = mouse.position.ReadValue();
                PointerX = at.x;
                PointerY = Screen.height - at.y;
                if (cam != null && cell != null && !OverHud(PointerX, PointerY))
                {
                    Ray ray = cam.ScreenPointToRay(new Vector3(at.x, at.y, 0f));
                    Vector3 o = cell.InverseTransformPoint(ray.origin), d = cell.InverseTransformDirection(ray.direction);
                    Vec3 hit;
                    if (RuleSpace.OnFloor(new Vec3(o.x, o.y, o.z), new Vec3(d.x, d.y, d.z), floor, out hit))
                    {
                        OnFloor = true;
                        Floor = RuleSpace.Rule(hit.X, hit.Z);
                        HoverOrganelle = Pick.Organelle(v, Floor.X, Floor.Y);
                        Track t;
                        if (HoverOrganelle == 0 && Pick.Track(v, Floor.X, Floor.Y, out t)) { HoverTrack = true; HoverTrackValue = t; }
                    }
                }
            }
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) Choose(Kind.Transporter);
                if (kb.digit2Key.wasPressedThisFrame) Choose(Kind.Mitochondrion);
                if (kb.digit3Key.wasPressedThisFrame) Choose(Kind.Ribosome);
                if (kb.digit4Key.wasPressedThisFrame) Choose(Kind.Vacuole);
                if (kb.digit5Key.wasPressedThisFrame) Choose(Kind.Lysosome);
                if (kb.digit6Key.wasPressedThisFrame) Choose(Kind.Er);
                if (kb.tKey.wasPressedThisFrame) ChooseTrack();
                if (kb.gKey.wasPressedThisFrame) QueueGrow();
                if (kb.vKey.wasPressedThisFrame) QueueGene(Kind.Vacuole);
                if (kb.lKey.wasPressedThisFrame) QueueGene(Kind.Lysosome);
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    if (DragFrom != 0) { DragFrom = 0; Dragging = false; }
                    else Drop();
                }
                if ((kb.xKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame) && HoverTrack)
                    Add(InputFrame.RemoveTrack(HoverTrackValue.A, HoverTrackValue.B));
                NucleusPressed = kb.nKey.wasPressedThisFrame;
                PausePressed = kb.spaceKey.wasPressedThisFrame;
                SpeedPressed = kb.tabKey.wasPressedThisFrame;
            }
            if (mouse == null) return;
            bool mac = Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor;
            bool ctrl = kb != null && kb.ctrlKey.isPressed;
            bool leftDown = mouse.leftButton.wasPressedThisFrame, rightDown = mouse.rightButton.wasPressedThisFrame;
            if (leftDown && mac && ctrl) { leftDown = false; rightDown = true; }
            if (rightDown && !OverHud(PointerX, PointerY))
            {
                if (HoverTrack) Add(InputFrame.RemoveTrack(HoverTrackValue.A, HoverTrackValue.B));
                else Drop();
            }
            if (leftDown && OnFloor)
            {
                if (Chosen != Kind.None) Add(InputFrame.PlaceAt(Chosen, Floor.X, Floor.Y));
                else if (HoverOrganelle != 0)
                {
                    DragFrom = HoverOrganelle;
                    Dragging = false;
                    pressX = PointerX;
                    pressY = PointerY;
                }
            }
            if (DragFrom != 0 && mouse.leftButton.isPressed && !Dragging)
            {
                float dx = PointerX - pressX, dy = PointerY - pressY;
                if (dx * dx + dy * dy >= DragPixels * DragPixels) Dragging = true;
            }
            if (DragFrom != 0 && mouse.leftButton.wasReleasedThisFrame)
            {
                if (Dragging && OnFloor && HoverOrganelle != 0 && HoverOrganelle != DragFrom) Add(InputFrame.LayTrack(DragFrom, HoverOrganelle));
                DragFrom = 0;
                Dragging = false;
            }
        }

        /// <summary>The input of one fixed step: the oldest waiting action.</summary>
        public InputFrame Read() { return Queue.Take(); }
    }
}
