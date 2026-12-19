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
    /// <see cref="Explain"/>. Since job 067 the build row has a seventh button, Track; a build button chooses the kind
    /// to place, and the HUD draws the place preview's sac, the track sac, the track and organelle tooltips (supply),
    /// the construction percentages, the "waiting" placements and the message box. It reads the
    /// <see cref="Observation"/> and sends grows and gene picks through <see cref="PlatformInput"/>, never into the
    /// rules directly. The UI jobs replace it (ART.md, living frames).
    /// </summary>
    public static class Hud
    {
        static GUIStyle box, label, button, tip, panel;
        static Texture2D[] icons;
        static Texture2D tipBack, barBack, barFill;
        static readonly string[] Keys = { "1", "2", "3", "4", "5", "6" };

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

        /// <summary>How long a message stays in the message box, seconds of real time (view only).</summary>
        const float MessageSeconds = 3f;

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

        /// <summary>The layout of the current screen size: built again only when the size changes.</summary>
        static HudLayout layout;

        public static void Draw(GameLoop loop)
        {
            Observation v = loop.Session.View;
            if (layout == null || layout.Width != Screen.width || layout.Height != Screen.height) layout = new HudLayout(Screen.width, Screen.height);
            HudLayout l = layout;
            float s = l.Scale;
            Styles();
            box.fontSize = label.fontSize = button.fontSize = tip.fontSize = l.FontPx;
            int pad = Mathf.RoundToInt(8 * s);
            tip.padding = new RectOffset(pad, pad, pad / 2, pad / 2);

            PlatformInput input = loop.PlayerInput;
            string explain = null;
            drawn.Clear();
            drawn.Add(l.Status); drawn.Add(l.Grow); drawn.Add(l.Pause); drawn.Add(l.Speed); drawn.Add(l.Track);
            drawn.AddRange(l.Build);
            GUI.Box(R(l.Status), GUIContent.none, box);
            for (int i = 0; i < Molecules.Count; i++)
            {
                Molecule m = Molecules.All[i];
                GUI.DrawTexture(R(l.MoleculeIcon[i]), icons[i], ScaleMode.ScaleToFit, true);
                HudRect row = l.MoleculeRow[i];
                float indent = l.MoleculeIcon[i].W + 8 * s;
                GUI.Label(new Rect(row.X + indent, row.Y, row.W - indent, row.H), Molecules.Name(m) + " " + v.Amount(m), label);
                if (input.HasPointer && row.Contains(input.PointerX, input.PointerY)) explain = Explain.Of(m);
            }
            // The divisions count moved from the growth line to the room line (job 066): the growth line now also
            // tells the wait for the DNA copy and would no longer fit the box with it.
            string[] lines =
            {
                HudText.Growth(v),
                HudText.Dna(v),
                "Health " + v.Health / 10 + " %" + (v.Starving ? "  starving" : "") + "  ·  Viruses " + v.Viruses,
                "Outside: food " + v.FoodPercent + " %, oxygen " + v.OxygenPercent + " %",
                "Divisions " + v.Divisions + " of " + v.GoalDivisions + "  ·  Room " + v.Organelles + " / " + v.Space + " (most " + v.SpaceMax + ")",
                "Storage " + v.Storage + " of each molecule",
            };
            float lineH = l.Text.H / HudLayout.TextLines;
            for (int i = 0; i < lines.Length; i++) GUI.Label(new Rect(l.Text.X, l.Text.Y + i * lineH, l.Text.W, lineH), lines[i], label);

            GUI.enabled = v.CanGrow;
            if (GUI.Button(R(l.Grow), "G  Grow +1 room / " + v.GrowCost + " lipids", button)) input.QueueGrow();
            GUI.enabled = true;
            if (input.HasPointer && l.Grow.Contains(input.PointerX, input.PointerY)) explain = Explain.Grow;

            if (GUI.Button(R(l.Pause), loop.Paused ? "Play" : "Pause", button)) loop.Paused = !loop.Paused;
            if (GUI.Button(R(l.Speed), "Speed " + loop.Speed + "x", button)) loop.CycleSpeed();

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
            // The nucleus: its tag at the nucleus's place on screen and, when open, the panel beside it. Not over the
            // end-of-game box, which lies at the same place.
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
            if (v.Over)
            {
                string end = v.End == Outcome.Complete ? "The cell became multicellular." : "The cell died.";
                drawn.Add(new HudRect(Screen.width / 2f - 220 * s, Screen.height / 2f - 50 * s, 440 * s, 154 * s));
                GUI.Box(new Rect(Screen.width / 2f - 220 * s, Screen.height / 2f - 50 * s, 440 * s, 100 * s), end, box);
                if (GUI.Button(new Rect(Screen.width / 2f - 80 * s, Screen.height / 2f + 60 * s, 160 * s, 44 * s), "Again", button)) loop.Restart();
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
            if (sac != null)
            {
                Vector2 size = tip.CalcSize(new GUIContent(sac));
                GUI.Label(R(l.Sac(input.PointerX, input.PointerY, size.x, size.y)), sac, tip);
            }
            // a queued action the rules refused after all, or a full queue: 3 seconds of real time above the build row
            if (input.Message != null && Time.unscaledTime - input.MessageTime < MessageSeconds)
                GUI.Label(R(l.Message), input.Message, tip);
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
