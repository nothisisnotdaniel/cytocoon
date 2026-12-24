using Cytocoon.Core;
using Cytocoon.Look;
using UnityEngine;

namespace Cytocoon.Game
{
    /// <summary>
    /// Placeholder HUD (immediate-mode GUI): the six molecules with their icons, growth and room top left, the Grow
    /// button under them, pause and speed top right, the build menu along the bottom, and a one-line explanation at
    /// the pointer over a molecule row, a build button or the Grow button (job 065). At the nucleus it draws a tag
    /// that tells what the nucleus does, and a panel beside it (opened with the tag or N) with the DNA copy and one
    /// button per gene (job 066). Where things go comes from <see cref="HudLayout"/>, the icon shapes from
    /// <see cref="MoleculeIcons"/>, the nucleus's words from <see cref="HudText"/> and the explanations from
    /// <see cref="Explain"/>. Since job 067 the build row has a Track button after the kinds (job 070: seven kinds, key 7 the peroxisome, and Track); a build button chooses the kind
    /// to place, and the HUD draws the place preview's sac, the track sac, the track and organelle tooltips (supply),
    /// the construction percentages, the "waiting" placements and the message box. It reads the
    /// <see cref="Observation"/> and sends grows and gene picks through <see cref="PlatformInput"/>, never into the
    /// rules directly. Since job 068 it shows the selected cell of the colony: the status box starts with the cell and
    /// the count of cells, a strip under Pause and Speed lists every cell with its status (a click selects it), the
    /// touch points between cells have a tooltip of what passes, and the message box takes the colony's news in turn.
    /// Since job 070 the status box has a toxin line, the outside line counts down a toxin spell, and hovering either
    /// explains the haze or toxins. Since job 076 a seam's tooltip tells its glue while the colony glues, and when the
    /// run ends the HUD draws nothing but the ending window (<see cref="EndingLayout"/>), which fades in after a delay
    /// of real time and leads back to the title. The UI jobs replace it (ART.md, living frames).
    /// </summary>
    public static class Hud
    {
        static GUIStyle box, label, button, tip, panel;
        static Texture2D[] icons;
        static Texture2D tipBack, barBack, barFill;
        /// <summary>The status box's outside line and toxin line (job 070), counted from 0.</summary>
        const int OutsideLine = 3, ToxinLine = 4;
        static readonly string[] Keys = { "1", "2", "3", "4", "5", "6", "7" };

        static Color32 Hex(int rgb) { return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255); }

        /// <summary>The icon of a molecule: its mask in its palette colour with a cream rim, clear outside.</summary>
        static Texture2D Icon(Molecule m)
        {
            int n = MoleculeIcons.Size;
            bool[] mask = MoleculeIcons.Mask(m), rim = MoleculeIcons.Rim(mask);
            Color32 fill = Hex(MoleculeIcons.Colour(m)), cream = Hex(MoleculeIcons.Cream), clear = new Color32(0, 0, 0, 0);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int i = y * n + x;
                    px[(n - 1 - y) * n + x] = !mask[i] ? clear : rim[i] ? cream : fill;   // a texture's first row is its bottom
                }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "icon " + Molecules.Name(m), filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        static Texture2D Pixel(Color32 c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        static void Styles()
        {
            if (box != null && icons != null && icons[0] != null && tipBack != null && barBack != null && barFill != null) return;
            Color cream = Hex(MoleculeIcons.Cream);
            box = new GUIStyle(GUI.skin.box);
            label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Overflow };
            label.normal.textColor = cream;
            button = new GUIStyle(GUI.skin.button);
            tipBack = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            tipBack.SetPixel(0, 0, new Color32(0x1A, 0x10, 0x12, 245));
            tipBack.Apply();
            barBack = Pixel(new Color32(0x4A, 0x34, 0x3A, 255));
            barFill = Pixel(Hex(MoleculeIcons.Cream));
            panel = new GUIStyle(GUI.skin.box);
            panel.normal.background = tipBack;
            tip = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
            tip.normal.background = tipBack;
            tip.normal.textColor = cream;
            icons = new Texture2D[Molecules.Count];
            for (int i = 0; i < Molecules.Count; i++) icons[i] = Icon(Molecules.All[i]);
        }

        static Rect R(HudRect r) { return new Rect(r.X, r.Y, r.W, r.H); }

        /// <summary>How near the pointer must be to a touch point, in pixels at 1280×720, for its tooltip.</summary>
        const float TouchPixels = 28f;

        /// <summary>The HUD rectangles of this draw: a press on one never reaches the floor.</summary>
        static readonly System.Collections.Generic.List<HudRect> drawn = new System.Collections.Generic.List<HudRect>();

        /// <summary>The cream rim of a chosen button.</summary>
        static void Rim(HudRect r, float s)
        {
            float w = Mathf.Max(2f, 3f * s);
            GUI.DrawTexture(new Rect(r.X, r.Y, r.W, w), barFill);
            GUI.DrawTexture(new Rect(r.X, r.Bottom - w, r.W, w), barFill);
            GUI.DrawTexture(new Rect(r.X, r.Y, w, r.H), barFill);
            GUI.DrawTexture(new Rect(r.Right - w, r.Y, w, r.H), barFill);
        }

        /// <summary>A small sac with a text at a world point, kept inside the window; nothing when the point is behind the camera.</summary>
        static void Sac(HudLayout l, Camera cam, Vector3 world, string text)
        {
            Vector3 p = cam.WorldToScreenPoint(world);
            if (p.z < 0f) return;
            Vector2 size = tip.CalcSize(new GUIContent(text));
            float x = p.x - size.x / 2f, y = Screen.height - p.y - size.y;
            GUI.Label(new Rect(Mathf.Clamp(x, 0f, Mathf.Max(0f, l.Width - size.x)), Mathf.Clamp(y, 0f, Mathf.Max(0f, l.Height - size.y)), size.x, size.y), text, tip);
        }

        static Texture2D[] stateIcons;

        /// <summary>The icon of a cell's status for the strip: its mask in cream, clear outside.</summary>
        static Texture2D StateIcon(CellState st)
        {
            if (stateIcons == null) stateIcons = new Texture2D[System.Enum.GetValues(typeof(CellState)).Length];
            if (stateIcons[(int)st] != null) return stateIcons[(int)st];
            int n = StatusIcons.Size;
            bool[] mask = StatusIcons.Mask(st);
            Color32 cream = Hex(MoleculeIcons.Cream), clear = new Color32(0, 0, 0, 0);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++) px[(n - 1 - y) * n + x] = mask[y * n + x] ? cream : clear;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "status " + st, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(px);
            t.Apply(false, true);
            return stateIcons[(int)st] = t;
        }

        /// <summary>A rim of the given width around a rectangle.</summary>
        static void Outline(HudRect r, float w)
        {
            GUI.DrawTexture(new Rect(r.X, r.Y, r.W, w), barFill);
            GUI.DrawTexture(new Rect(r.X, r.Bottom - w, r.W, w), barFill);
            GUI.DrawTexture(new Rect(r.X, r.Y, w, r.H), barFill);
            GUI.DrawTexture(new Rect(r.Right - w, r.Y, w, r.H), barFill);
        }

        /// <summary>
        /// The colony strip (job 068), with two or more cells: one sac per cell with its number, status icon and status
        /// text; the selected one has a thicker outline; a click selects the cell.
        /// </summary>
        static void Strip(GameLoop loop, Observation colony, HudLayout l, PlatformInput input)
        {
            if (colony.Cells < 2) return;
            float s = l.Scale;
            for (int i = 0; i < colony.Cells; i++)
            {
                CellStatus st = loop.Colony.Status(i);
                if (st.State == CellState.None) st = CellStatus.Of(colony.Cell(i), loop.Colony.Data.TroubleHealthPercent);
                drawn.Add(l.Strip[i]);
                GUI.Box(R(l.Strip[i]), GUIContent.none, panel);
                Outline(l.Strip[i], Mathf.Max(1f, (i == input.Selected ? 3f : 1f) * s));
                GUI.Label(R(l.StripNumber[i]), (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), label);
                GUI.DrawTexture(R(l.StripIcon[i]), StateIcon(st.State), ScaleMode.ScaleToFit, true);
                GUI.Label(R(l.StripText[i]), st.Text, label);
                if (GUI.Button(R(l.Strip[i]), GUIContent.none, GUIStyle.none)) input.Select(i);
            }
        }

        static GUIStyle endHeading, endBody;

        /// <summary>
        /// The ending screen (job 076): nothing of the HUD but a membrane window in the lower third, with the heading,
        /// a line, the time played, the difficulty and "Back to the title". It appears after endWindowDelaySeconds of
        /// real time and fades in over endWindowFadeSeconds.
        /// </summary>
        static void Ending(GameLoop loop, Observation v, PlatformInput input)
        {
            ColonyData data = loop.Colony.Data;
            double since = loop.OverSince < 0.0 ? 0.0 : Time.unscaledTimeAsDouble - loop.OverSince;
            float shown = (float)(since - data.EndWindowDelaySeconds);
            float fade = data.EndWindowFadeSeconds <= 0f ? (shown >= 0f ? 1f : 0f) : Mathf.Clamp01(shown / data.EndWindowFadeSeconds);
            input.HudRects.Clear();
            if (fade <= 0f) return;
            var e = new EndingLayout(Screen.width, Screen.height);
            input.HudRects.Add(e.Window);
            if (endHeading == null)
            {
                endHeading = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                endBody = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
            }
            endHeading.fontSize = e.HeadingPx;
            endBody.fontSize = button.fontSize = e.BodyPx;
            Color was = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade);
            GUI.Box(R(e.Window), GUIContent.none, panel);
            Outline(e.Window, Mathf.Max(2f, 2f * e.Scale));
            GUI.Label(R(e.Heading), HudText.EndHeading(v, loop.Died), endHeading);
            GUI.Label(R(e.Line), HudText.EndLine(v, loop.Died), endBody);
            GUI.Label(R(e.Time), HudText.EndTime(v), endBody);
            GUI.Label(R(e.Difficulty), HudText.EndDifficulty(v), endBody);
            bool pressed = GUI.Button(R(e.Button), HudText.EndButton, button);
            GUI.color = was;
            if (pressed && fade >= 1f) loop.ToTitle();
        }

        /// <summary>The tooltip of a glued or gluing seam under the pointer while the colony glues (job 076), or null.</summary>
        static string Seam(GameLoop loop, Observation colony, HudLayout l, PlatformInput input)
        {
            Camera cam = loop.viewCamera;
            if (cam == null || !input.HasPointer || !colony.GoalReached) return null;
            float near = TouchPixels * l.Scale;
            for (int p = 0; p < Places.PairCount; p++)
            {
                if (!colony.IsSeam(p)) continue;
                Vector3 at = loop.Colony.World(loop.Colony.Grid.Touch(p)) + Vector3.up * loop.Colony.Cell(0).WallHeight;
                Vector3 sp = cam.WorldToScreenPoint(at);
                float dx = sp.x - input.PointerX, dy = Screen.height - sp.y - input.PointerY;
                if (dx * dx + dy * dy <= near * near) return HudText.SeamTip(colony, p);
            }
            return null;
        }

        /// <summary>The tooltip of the touch point under the pointer: what passes there, or null.</summary>
        static string Passing(GameLoop loop, Observation colony, HudLayout l, PlatformInput input)
        {
            Camera cam = loop.viewCamera;
            if (cam == null || !input.HasPointer || colony.Cells < 2) return null;
            float near = TouchPixels * l.Scale;
            for (int p = 0; p < Places.PairCount; p++)
            {
                Vector3 at = loop.Colony.World(loop.Colony.Grid.Touch(p)) + Vector3.up * loop.Colony.Cell(0).WallHeight;
                Vector3 sp = cam.WorldToScreenPoint(at);
                float dx = sp.x - input.PointerX, dy = Screen.height - sp.y - input.PointerY;
                if (dx * dx + dy * dy > near * near) continue;
                string words = HudText.Passing(colony, loop.Colony.Flow, p);
                if (words != null) return words;
            }
            return null;
        }

        public static void Draw(GameLoop loop)
        {
            PlatformInput input = loop.PlayerInput;
            Observation colony = loop.Session.View;
            Observation v = colony.Cell(input.Selected);
            HudLayout l = loop.Layout(Screen.width, Screen.height);
            float s = l.Scale;
            Styles();
            if (v.Over)
            {
                Ending(loop, v, input);
                return;
            }
            box.fontSize = label.fontSize = button.fontSize = tip.fontSize = l.FontPx;
            int pad = Mathf.RoundToInt(8 * s);
            tip.padding = new RectOffset(pad, pad, pad / 2, pad / 2);

            string explain = null;
            drawn.Clear();
            drawn.Add(l.Status); drawn.Add(l.Grow); drawn.Add(l.Pause); drawn.Add(l.Speed); drawn.Add(l.Track);
            drawn.AddRange(l.Build);
            GUI.Box(R(l.Status), GUIContent.none, box);
            GUI.Label(R(l.Title), HudText.Title(v), label);
            for (int i = 0; i < Molecules.Count; i++)
            {
                Molecule m = Molecules.All[i];
                GUI.DrawTexture(R(l.MoleculeIcon[i]), icons[i], ScaleMode.ScaleToFit, true);
                HudRect row = l.MoleculeRow[i];
                float indent = l.MoleculeIcon[i].W + 8 * s;
                GUI.Label(new Rect(row.X + indent, row.Y, row.W - indent, row.H), Molecules.Name(m) + " " + v.Amount(m), label);
                if (input.HasPointer && row.Contains(input.PointerX, input.PointerY)) explain = Explain.Of(m);
            }
            // The count of cells is in the title line (job 068); the room line keeps only the room.
            string[] lines =
            {
                HudText.Growth(v),
                HudText.Dna(v),
                HudText.Health(v),
                HudText.Outside(v),
                HudText.ToxinLine(v),
                "Room " + v.Organelles + " / " + v.Space + " (most " + v.SpaceMax + ")",
                "Storage " + v.Storage + " of each molecule",
            };
            float lineH = l.Text.H / HudLayout.TextLines;
            for (int i = 0; i < lines.Length; i++)
            {
                var line = new HudRect(l.Text.X, l.Text.Y + i * lineH, l.Text.W, lineH);
                GUI.Label(R(line), lines[i], label);
                if (!input.HasPointer || !line.Contains(input.PointerX, input.PointerY)) continue;
                // the outside line explains the haze while a spell is on; the toxin line explains toxins (job 070)
                if (i == OutsideLine && v.ToxinPhase != ToxinPhase.Clear) explain = Explain.Haze;
                if (i == ToxinLine) explain = Explain.Toxins;
            }

            GUI.enabled = v.CanGrow;
            if (GUI.Button(R(l.Grow), "G  Grow +1 room / " + v.GrowCost + " lipids", button)) input.QueueGrow();
            GUI.enabled = true;
            if (input.HasPointer && l.Grow.Contains(input.PointerX, input.PointerY)) explain = Explain.Grow;

            if (GUI.Button(R(l.Pause), loop.Paused ? "Play" : "Pause", button)) loop.Paused = !loop.Paused;
            if (GUI.Button(R(l.Speed), "Speed " + loop.Speed + "x", button)) loop.CycleSpeed();
            Strip(loop, colony, l, input);

            for (int i = 0; i < Kinds.Count; i++)
            {
                Kind k = Kinds.All[i];
                // "6  ER / 50 ATP, 20 amino", the cost on its own line so the long names fit the button; a kind whose
                // gene is not read yet says so instead of its cost and stays greyed. A click chooses the kind to place
                // (job 067); the chosen one gets a cream rim and the word "chosen".
                GUI.enabled = v.Unlocked(k);
                string text = HudText.BuildButton(v, k, Keys[i]);
                if (input.Chosen == k) text = text.Replace("\n", " \u00b7 chosen\n");
                if (GUI.Button(R(l.Build[i]), text, button)) input.Choose(k);
                GUI.enabled = true;
                if (input.Chosen == k) Rim(l.Build[i], s);
                if (input.HasPointer && l.Build[i].Contains(input.PointerX, input.PointerY)) explain = Explain.Of(k);
            }
            // the Track button (job 067), the seventh of the build row
            string trackText = HudText.TrackButton(v);
            if (input.TrackTool) trackText = trackText.Replace("\n", " \u00b7 chosen\n");
            if (GUI.Button(R(l.Track), trackText, button)) input.ChooseTrack();
            if (input.TrackTool) Rim(l.Track, s);
            if (input.HasPointer && l.Track.Contains(input.PointerX, input.PointerY)) explain = Explain.Track;
            // The nucleus: its tag at the nucleus's place on screen and, when open, the panel beside it.
            if (!v.Over)
            {
                Vector2 at = loop.NucleusScreenPoint;
                NucleusLayout n = l.Nucleus(at.x, at.y);
                drawn.Add(n.Tag);
                if (loop.NucleusPanelOpen) drawn.Add(n.Panel);
                if (GUI.Button(R(n.Tag), HudText.Tag(v), button)) loop.NucleusPanelOpen = !loop.NucleusPanelOpen;
                if (input.HasPointer && n.Tag.Contains(input.PointerX, input.PointerY)) explain = Explain.Nucleus;
                if (loop.NucleusPanelOpen)
                {
                    GUI.Box(R(n.Panel), GUIContent.none, panel);
                    GUI.Label(R(n.Title), HudText.PanelTitle, label);
                    GUI.Label(R(n.CopyLine), HudText.CopyLine(v), label);
                    GUI.DrawTexture(R(n.Bar), barBack);
                    GUI.DrawTexture(R(n.BarFill(v.DnaPercent)), barFill);
                    GUI.Label(R(n.Note), HudText.CopyNote(v), label);
                    if (input.HasPointer && (n.CopyLine.Contains(input.PointerX, input.PointerY) || n.Bar.Contains(input.PointerX, input.PointerY)
                                             || n.Note.Contains(input.PointerX, input.PointerY))) explain = Explain.DnaCopy;
                    for (int i = 0; i < HudLayout.GeneKinds.Length; i++)
                    {
                        Kind k = HudLayout.GeneKinds[i];
                        GUI.enabled = v.CanPickGene(k);
                        if (GUI.Button(R(n.Gene[i]), HudText.GeneButton(v, k), button)) input.QueueGene(k);
                        GUI.enabled = true;
                        if (input.HasPointer && n.Gene[i].Contains(input.PointerX, input.PointerY)) explain = Explain.OfGene(k);
                    }
                }
            }
            // the world-side sacs and tooltips (job 067): construction percentages, waiting placements, the place
            // preview, the track being drawn, the hovered track or organelle
            Camera cam = loop.viewCamera;
            if (cam != null && loop.View != null && !v.Over)
            {
                foreach (Organelle o in loop.View.UnderConstruction)
                    Sac(l, cam, loop.View.RuleWorld(o.X, o.Y, 0.9f), HudText.Construction(v.BuildPercent(o)));
                foreach (InputFrame f in loop.View.WaitingPlaces)
                    Sac(l, cam, loop.View.RuleWorld(f.X, f.Y, 0.9f), "waiting");
            }
            string sac = null;
            if (!v.Over && input.OnFloor && input.Chosen != Kind.None)
                sac = HudText.PlaceSac(v, input.Chosen, Pick.Preview(v, input.Chosen, input.Floor.X, input.Floor.Y, input.Queue.Waiting));
            else if (!v.Over && input.DragFrom != 0 && input.Dragging)
            {
                if (input.HoverOrganelle != 0)
                {
                    int length, cost;
                    string reason = v.TrackCheck(input.DragFrom, input.HoverOrganelle, out length, out cost);
                    sac = HudText.TrackSac(reason, cost, v.TrackMax);
                }
                else sac = HudText.TrackSac("missing", 0, v.TrackMax);
            }
            else if (explain == null && input.OnFloor && input.HoverOrganelle != 0)
            {
                Organelle o;
                if (v.Find(input.HoverOrganelle, out o)) explain = HudText.OrganelleTip(v, o);
            }
            else if (explain == null && input.OnFloor && input.HoverTrack) explain = HudText.TrackTip(v, input.HoverTrackValue);
            if (explain == null && sac == null) explain = Seam(loop, colony, l, input);
            if (explain == null && sac == null) explain = Passing(loop, colony, l, input);
            if (sac != null)
            {
                Vector2 size = tip.CalcSize(new GUIContent(sac));
                GUI.Label(R(l.Sac(input.PointerX, input.PointerY, size.x, size.y)), sac, tip);
            }
            // a refused action at once, the colony's news in turn: 3 seconds of real time each above the build row
            string message = input.Messages.Current(Time.unscaledTimeAsDouble);
            if (message != null) GUI.Label(R(l.Message), message, tip);
            input.HudRects.Clear();
            input.HudRects.AddRange(drawn);
            if (explain != null)
            {
                // the one-line explanation at the pointer: cream on dark, the HUD's text size (18 px at 1280×720)
                Vector2 size = tip.CalcSize(new GUIContent(explain));
                GUI.Label(R(l.Tooltip(input.PointerX, input.PointerY, size.x, size.y)), explain, tip);
            }
        }
    }
}
