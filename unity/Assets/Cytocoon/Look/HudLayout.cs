using System;
using Cytocoon.Core;

namespace Cytocoon.Look
{
    /// <summary>A rectangle of the HUD in window pixels (x to the right, y down).</summary>
    public readonly struct HudRect
    {
        public readonly float X, Y, W, H;
        public HudRect(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }
        public float Right { get { return X + W; } }
        public float Bottom { get { return Y + H; } }
        public bool Contains(float px, float py) { return px >= X && px < Right && py >= Y && py < Bottom; }
        public bool Overlaps(HudRect o) { return X < o.Right && o.X < Right && Y < o.Bottom && o.Y < Bottom; }
        public bool Inside(float width, float height) { return X >= 0f && Y >= 0f && Right <= width && Bottom <= height; }
    }

    /// <summary>
    /// Where the nucleus's HUD goes for one place of the nucleus on screen (job 066): the tag (a button just under
    /// the nucleus's point) and the panel beside it with its title, the DNA copy line, the copy bar, a note line and
    /// one button per gene. All of it lies inside the window wherever the nucleus's point is.
    /// </summary>
    public sealed class NucleusLayout
    {
        public HudRect Tag, Panel, Title, CopyLine, Bar, Note;
        /// <summary>One button per gene, in the order of <see cref="HudLayout.GeneKinds"/>.</summary>
        public HudRect[] Gene;

        /// <summary>The filled part of the copy bar for a percentage (0..100): it fills from left to right.</summary>
        public HudRect BarFill(int percent)
        {
            float share = Math.Max(0, Math.Min(100, percent)) / 100f;
            return new HudRect(Bar.X, Bar.Y, Bar.W * share, Bar.H);
        }
    }

    /// <summary>
    /// Where the placeholder HUD puts its parts in a window (job 065), in plain C# so the .NET host can test it:
    /// the status box top left (six molecule rows with an icon each, then the text lines), the Grow button under it,
    /// pause and speed top right and the build row along the bottom: one build button per kind (seven since job
    /// 070) and, since job 067, the Track button, with a message box above it. Everything scales with the window's
    /// height (720 = 1) and the build buttons shrink to fit a narrow window. <c>Hud.cs</c> only draws it.
    /// </summary>
    public sealed class HudLayout
    {
        /// <summary>The lines of the status box above the molecule rows (job 068): the cell and the colony.</summary>
        public const int TitleLines = 1;

        /// <summary>The text lines of the status box under the molecule rows: growth, the DNA copy, health and viruses, outside, toxins (job 070), room, storage.</summary>
        public const int TextLines = 7;

        /// <summary>The kinds with a gene, in <see cref="Kinds.All"/> order: one gene button each in the nucleus panel.</summary>
        public static readonly Kind[] GeneKinds = Array.FindAll(Kinds.All, Kinds.HasGene);

        /// <summary>The smallest text of the HUD and its tooltips in a 1280×720 window, px.</summary>
        public const int BaseFontPx = 18;

        public readonly float Width, Height, Scale;
        public readonly int FontPx;
        public readonly HudRect Status, Grow, Pause, Speed;
        public readonly HudRect[] Build = new HudRect[Kinds.Count];
        public readonly HudRect[] MoleculeRow = new HudRect[Molecules.Count];
        public readonly HudRect[] MoleculeIcon = new HudRect[Molecules.Count];
        /// <summary>The text lines under the molecule rows, as one rectangle.</summary>
        public readonly HudRect Text;
        /// <summary>The first line of the status box: "Cell 2" and the count of cells (job 068).</summary>
        public readonly HudRect Title;

        /// <summary>
        /// The colony strip (job 068), drawn with two or more cells: a column of sacs under Pause and Speed, one per cell
        /// in order of number, each with the number, the status icon and the status text.
        /// </summary>
        public readonly HudRect[] Strip = new HudRect[Places.Count], StripNumber = new HudRect[Places.Count],
                                  StripIcon = new HudRect[Places.Count], StripText = new HudRect[Places.Count];

        public HudLayout(float width, float height)
        {
            Width = width;
            Height = height;
            float s = Scale = Math.Max(1f, height / 720f);
            FontPx = (int)MathF.Round(BaseFontPx * s);
            float margin = 10f * s, pad = 8f * s, row = 26f * s;
            float statusW = Math.Min(560f * s, width - 2f * margin);
            Status = new HudRect(margin, margin, statusW, 2f * pad + (TitleLines + Molecules.Count + TextLines) * row);
            Title = new HudRect(Status.X + pad, Status.Y + pad, statusW - 2f * pad, TitleLines * row);
            float rows = Title.Bottom;
            for (int i = 0; i < Molecules.Count; i++)
            {
                MoleculeRow[i] = new HudRect(Status.X + pad, rows + i * row, statusW - 2f * pad, row);
                MoleculeIcon[i] = new HudRect(Status.X + pad, rows + i * row + 2f * s, row - 4f * s, row - 4f * s);
            }
            Text = new HudRect(Status.X + pad, rows + Molecules.Count * row, statusW - 2f * pad, TextLines * row);
            Grow = new HudRect(margin, Status.Bottom + 6f * s, Math.Min(360f * s, statusW), 40f * s);
            Pause = new HudRect(width - 250f * s, margin, 110f * s, 40f * s);
            Speed = new HudRect(width - 130f * s, margin, 120f * s, 40f * s);
            float stripW = 240f * s, stripH = 40f * s, icon = 26f * s;
            for (int i = 0; i < Strip.Length; i++)
            {
                float y = Pause.Bottom + 10f * s + i * (stripH + 6f * s);
                HudRect r = Strip[i] = new HudRect(width - margin - stripW, y, stripW, stripH);
                StripNumber[i] = new HudRect(r.X + 12f * s, r.Y, 18f * s, r.H);
                StripIcon[i] = new HudRect(StripNumber[i].Right + 4f * s, r.Y + (r.H - icon) / 2f, icon, icon);
                StripText[i] = new HudRect(StripIcon[i].Right + 8f * s, r.Y, r.Right - 8f * s - StripIcon[i].Right - 8f * s, r.H);
            }
            float gap = 8f * s, h = 64f * s;
            int n = BuildRow;
            float w = Math.Min(200f * s, (width - 2f * margin - gap * (n - 1)) / n);
            float x0 = (width - (w * n + gap * (n - 1))) / 2f;
            for (int i = 0; i < Kinds.Count; i++) Build[i] = new HudRect(x0 + i * (w + gap), height - h - margin, w, h);
            Track = new HudRect(x0 + Kinds.Count * (w + gap), height - h - margin, w, h);
            float messageW = Math.Min(720f * s, width - 2f * margin), messageH = 36f * s;
            Message = new HudRect((width - messageW) / 2f, Track.Y - gap - messageH, messageW, messageH);
        }

        /// <summary>The buttons of the build row: the seven kinds (job 070) and the Track button (job 067).</summary>
        public const int BuildRow = Kinds.Count + 1;

        /// <summary>The Track button, the last of the build row (job 067; the eighth since job 070).</summary>
        public readonly HudRect Track;

        /// <summary>The message box above the build row: a queued placement refused, a full queue (job 067).</summary>
        public readonly HudRect Message;

        /// <summary>
        /// Where a sac of the given size goes for a pointer at (px, py) (job 067: the place preview and the track
        /// sac): above and right of the pointer, moved to stay inside the window.
        /// </summary>
        public HudRect Sac(float px, float py, float w, float h)
        {
            float x = px + 14f * Scale, y = py - h - 14f * Scale;
            if (x + w > Width) x = px - w - 14f * Scale;
            if (y < 0f) y = py + 24f * Scale;
            return Kept(x, y, Math.Min(w, Width), Math.Min(h, Height));
        }

        /// <summary>
        /// Where the trouble sac of a cell goes (job 068): centred just above the point over the cell, moved to lie inside
        /// the window and beside the status box, the strip and the build row.
        /// </summary>
        public HudRect TroubleSac(float px, float py, float w, float h)
        {
            float gap = 8f * Scale;
            HudRect r = Kept(px - w / 2f, py - h, w, h);
            if (r.Bottom > Message.Y - gap) r = Kept(r.X, Message.Y - gap - h, w, h);
            if (r.Overlaps(Status) || r.Overlaps(Grow)) r = Kept(Status.Right + gap, r.Y, w, h);
            if (r.Overlaps(Pause) || r.Overlaps(Speed) || Array.Exists(Strip, r.Overlaps)) r = Kept(Strip[0].X - gap - w, r.Y, w, h);
            return r;
        }

        /// <summary>A rectangle of the given size at (x, y), moved to lie fully inside the window.</summary>
        HudRect Kept(float x, float y, float w, float h)
        {
            return new HudRect(Math.Max(0f, Math.Min(x, Width - w)), Math.Max(0f, Math.Min(y, Height - h)), w, h);
        }

        /// <summary>
        /// The nucleus's tag and panel for the nucleus's point (nx, ny) in window pixels (y down; the point may lie
        /// outside the window). The tag sits just under the point, so the painted nucleus stays in view; the panel goes
        /// to the tag's right, else its left, else under or over it, whichever lies inside the window first.
        /// </summary>
        public NucleusLayout Nucleus(float nx, float ny)
        {
            float s = Scale, margin = 10f * s, pad = 12f * s, row = 26f * s, gap = 8f * s;
            float tagW = Math.Min(340f * s, Width), tagH = Math.Min(36f * s, Height);
            var n = new NucleusLayout();
            n.Tag = Kept(nx - tagW / 2f, ny + 50f * s, tagW, tagH);
            float buttonH = 40f * s, buttonGap = 6f * s, barH = 10f * s;
            float w = Math.Min(380f * s, Width);
            float h = Math.Min(2f * pad + 3f * row + barH + 4f * s + GeneKinds.Length * (buttonH + buttonGap), Height);
            float midY = n.Tag.Y + tagH / 2f - h / 2f, midX = n.Tag.X + tagW / 2f - w / 2f;
            HudRect[] tries =
            {
                new HudRect(n.Tag.Right + gap, midY, w, h), new HudRect(n.Tag.X - gap - w, midY, w, h),
                new HudRect(midX, n.Tag.Bottom + gap, w, h), new HudRect(midX, n.Tag.Y - gap - h, w, h)
            };
            n.Panel = Kept(tries[0].X, tries[0].Y, w, h);
            foreach (HudRect t in tries)
            {
                // sideways the panel may slide up or down to stay inside; it is taken when it then misses the tag
                HudRect kept = Kept(t.X, t.Y, w, h);
                if (kept.Overlaps(n.Tag)) continue;
                n.Panel = kept;
                break;
            }
            float x = n.Panel.X + pad, y = n.Panel.Y + pad, inner = w - 2f * pad;
            n.Title = new HudRect(x, y, inner, row);
            n.CopyLine = new HudRect(x, y + row, inner, row);
            n.Bar = new HudRect(x, y + 2f * row + 2f * s, inner, barH);
            n.Note = new HudRect(x, n.Bar.Bottom + 2f * s, inner, row);
            n.Gene = new HudRect[GeneKinds.Length];
            for (int i = 0; i < GeneKinds.Length; i++)
                n.Gene[i] = new HudRect(x, n.Note.Bottom + buttonGap + i * (buttonH + buttonGap), inner, buttonH);
            return n;
        }

        /// <summary>Where the tooltip box of the given size goes for a pointer at (px, py): beside the pointer, moved to stay inside the window.</summary>
        public HudRect Tooltip(float px, float py, float w, float h)
        {
            float x = px + 16f * Scale, y = py + 20f * Scale;
            if (x + w > Width) x = Width - w;
            if (y + h > Height) y = py - h - 8f * Scale;
            return Kept(x, y, Math.Min(w, Width), Math.Min(h, Height));
        }
    }

    /// <summary>
    /// The ending window (job 076): a membrane window in the lower third of the screen, so the organism stays in view
    /// above it, with the heading, one line under it, the time played, the difficulty and one button. It scales with
    /// the window's height (720 = 1), as <see cref="HudLayout"/> does.
    /// </summary>
    public sealed class EndingLayout
    {
        /// <summary>The heading's and the body's text size in a 1280×720 window, px.</summary>
        public const int BaseHeadingPx = 28, BaseBodyPx = HudLayout.BaseFontPx;

        public readonly float Width, Height, Scale;
        public readonly int HeadingPx, BodyPx;
        public readonly HudRect Window, Heading, Line, Time, Difficulty, Button;

        public EndingLayout(float width, float height)
        {
            Width = width;
            Height = height;
            float s = Scale = Math.Max(1f, height / 720f);
            HeadingPx = (int)MathF.Round(BaseHeadingPx * s);
            BodyPx = (int)MathF.Round(BaseBodyPx * s);
            float margin = 10f * s, pad = 14f * s, heading = 36f * s, row = 26f * s, buttonH = 48f * s;
            float w = Math.Min(640f * s, width - 2f * margin);
            float h = pad + heading + 4f * s + 3f * row + 10f * s + buttonH + pad;
            Window = new HudRect((width - w) / 2f, height - margin - h, w, h);
            float x = Window.X + pad, inner = w - 2f * pad, y = Window.Y + pad;
            Heading = new HudRect(x, y, inner, heading);
            y = Heading.Bottom + 4f * s;
            Line = new HudRect(x, y, inner, row);
            Time = new HudRect(x, Line.Bottom, inner, row);
            Difficulty = new HudRect(x, Time.Bottom, inner, row);
            float buttonW = Math.Min(280f * s, inner);
            Button = new HudRect(Window.X + (w - buttonW) / 2f, Difficulty.Bottom + 10f * s, buttonW, buttonH);
        }
    }
}
