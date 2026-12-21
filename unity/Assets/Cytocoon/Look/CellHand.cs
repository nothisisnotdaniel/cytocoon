using System.Collections.Generic;
using Cytocoon.Core;

namespace Cytocoon.Look
{
    /// <summary>What the pointer is over (job 068): the HUD first, then another cell, then the selected cell's world.</summary>
    public enum Over { Nothing, Hud, OtherCell, Floor }

    /// <summary>What lies under the pointer, seen from the selected cell.</summary>
    public struct PointerTarget
    {
        public Over Over;
        /// <summary>The index of the other cell under the pointer (<see cref="Look.Over.OtherCell"/>).</summary>
        public int Cell;
        /// <summary>The rule point of the selected cell under the pointer (<see cref="Look.Over.Floor"/>), and what lies there.</summary>
        public Spot Spot;
        public int Organelle;
        public bool OnTrack;
        public Track Track;

        /// <summary>
        /// The target at a floor point in world units. A HUD part wins over everything; inside the wall of a cell that
        /// isn't selected only that cell counts, never its floor, organelles or tracks.
        /// </summary>
        public static PointerTarget At(ColonyPlaces places, Observation v, int selected, bool overHud, float x, float z)
        {
            var t = new PointerTarget { Cell = -1 };
            if (overHud)
            {
                t.Over = Over.Hud;
                return t;
            }
            int cell = places.CellAt(v, x, z);
            if (cell >= 0 && cell != selected)
            {
                t.Over = Over.OtherCell;
                t.Cell = cell;
                return t;
            }
            Observation own = v.Cell(selected);
            Vec3 c = places.Centre(own.Place);
            t.Over = Over.Floor;
            t.Spot = RuleSpace.Rule(x - c.X, z - c.Z);
            t.Organelle = Pick.Organelle(own, t.Spot.X, t.Spot.Y);
            Track track;
            if (t.Organelle == 0 && Pick.Track(own, t.Spot.X, t.Spot.Y, out track)) { t.OnTrack = true; t.Track = track; }
            return t;
        }
    }

    /// <summary>
    /// The player's hand (job 068): the selected cell, the chosen kind or tool, the track being drawn, and the queue of
    /// actions given but not run yet. All of it is view only; an action reaches the rules through the queue and carries
    /// the cell that was selected when it was given. Switching to another cell drops the chosen kind and the started
    /// track. Engine-free, so the .NET host tests it.
    /// </summary>
    public sealed class CellHand
    {
        /// <summary>The actions given, oldest first; each fixed step takes one.</summary>
        public readonly InputQueue Queue = new InputQueue();

        /// <summary>The index of the selected cell: 0 is cell 1, where every run starts.</summary>
        public int Selected { get; private set; }
        /// <summary>The kind chosen to place, or None.</summary>
        public Kind Chosen { get; private set; }
        /// <summary>True while the track tool is chosen.</summary>
        public bool TrackTool { get; private set; }
        /// <summary>The organelle a press started on (0 for none) and whether it moved far enough to be a track drag.</summary>
        public int DragFrom { get; private set; }
        public bool Dragging { get; private set; }

        /// <summary>A new run: cell 1 with an empty hand and queue.</summary>
        public void Reset()
        {
            Selected = 0;
            Queue.Clear();
            Drop();
        }

        /// <summary>Selects a cell; a change drops the chosen kind and the started track. True when it changed.</summary>
        public bool Select(int cell)
        {
            if (cell == Selected) return false;
            Selected = cell;
            Drop();
            return true;
        }

        /// <summary>The next cell in order of number, after the last one cell 1; nothing with one cell.</summary>
        public bool Next(int cells) { return cells > 1 && Select((Selected + 1) % cells); }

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
            EndDrag();
        }

        /// <summary>Ends a drag without laying a track.</summary>
        public void EndDrag()
        {
            DragFrom = 0;
            Dragging = false;
        }

        /// <summary>Escape: the drag first, then the chosen kind.</summary>
        public void Escape()
        {
            if (DragFrom != 0) EndDrag();
            else Drop();
        }

        /// <summary>Gives an action to the selected cell. Null when it was taken, else the message why not.</summary>
        public string Give(InputFrame f) { return Queue.Add(f.In(Selected)); }

        /// <summary>
        /// The left button goes down: another cell is selected and nothing else happens; in the selected cell the chosen
        /// kind is placed, or a drag starts on an organelle. Returns the message of a full queue, else null.
        /// </summary>
        public string Press(PointerTarget t)
        {
            if (t.Over == Over.OtherCell)
            {
                Select(t.Cell);
                return null;
            }
            if (t.Over != Over.Floor) return null;
            if (Chosen != Kind.None) return Give(InputFrame.PlaceAt(Chosen, t.Spot.X, t.Spot.Y));
            DragFrom = t.Organelle;
            Dragging = false;
            return null;
        }

        /// <summary>The pressed pointer moved far enough to be a drag.</summary>
        public void Drag() { if (DragFrom != 0) Dragging = true; }

        /// <summary>The left button goes up: a drag that ends on another organelle of the selected cell lays a track.</summary>
        public string Release(PointerTarget t)
        {
            int from = DragFrom;
            bool drag = Dragging;
            EndDrag();
            if (!drag || t.Over != Over.Floor || t.Organelle == 0 || t.Organelle == from) return null;
            return Give(InputFrame.LayTrack(from, t.Organelle));
        }

        /// <summary>The right button: removes the track under it, else drops the chosen kind; on another cell it only drops.</summary>
        public string RightPress(PointerTarget t)
        {
            if (t.Over == Over.Hud) return null;
            if (t.Over == Over.Floor && t.OnTrack) return RemoveTrack(t);
            Drop();
            return null;
        }

        /// <summary>X or Delete: removes the track under the pointer.</summary>
        public string RemoveTrack(PointerTarget t)
        {
            return t.Over == Over.Floor && t.OnTrack ? Give(InputFrame.RemoveTrack(t.Track.A, t.Track.B)) : null;
        }
    }

    /// <summary>
    /// The message box (job 068): messages about the colony wait their turn, each shown for a while; the answer to the
    /// player's own action comes at once. Real time, view only.
    /// </summary>
    public sealed class MessageLine
    {
        public const double Seconds = 3.0;
        /// <summary>The most messages that wait; more are dropped, for old news helps nobody.</summary>
        public const int MostWaiting = 3;

        readonly List<string> waiting = new List<string>();
        string shown;
        double since;

        /// <summary>A message that waits for the one shown now.</summary>
        public void Tell(string message)
        {
            if (string.IsNullOrEmpty(message) || message == shown || waiting.Contains(message) || waiting.Count >= MostWaiting) return;
            waiting.Add(message);
        }

        /// <summary>A message shown at once; the one it interrupts comes back after it.</summary>
        public void Answer(string message, double now)
        {
            if (string.IsNullOrEmpty(message)) return;
            string cut = Current(now);
            if (cut != null && cut != message && !waiting.Contains(cut) && waiting.Count < MostWaiting) waiting.Insert(0, cut);
            shown = message;
            since = now;
        }

        /// <summary>The message to show now, or null.</summary>
        public string Current(double now)
        {
            if (shown != null && now - since >= Seconds) shown = null;
            if (shown == null && waiting.Count > 0)
            {
                shown = waiting[0];
                waiting.RemoveAt(0);
                since = now;
            }
            return shown;
        }

        public void Clear()
        {
            waiting.Clear();
            shown = null;
        }
    }
}
