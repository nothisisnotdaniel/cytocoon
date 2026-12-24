using System;
using System.Collections.Generic;
using System.IO;
using Cytocoon.Core;
using Cytocoon.Look;
using UnityEngine;

namespace Cytocoon.Game
{
    /// <summary>
    /// The colony on screen (job 068): four <see cref="CellView"/>s made up front, each shown from its birth at its
    /// place (<see cref="ColonyPlaces"/>: neighbouring walls touch); the birth's figure eight over divideSeconds of game
    /// time (<see cref="BirthShape"/>); the selected cell's rim; the amber molecules that cross where walls touch while
    /// something passes there (<see cref="CrossingFlow"/>); the camera that glides to the selected cell
    /// (<see cref="CameraGlide"/>); and the trouble sac above each cell in trouble (<see cref="CellStatus"/>), drawn in
    /// the world so shots show it too. Since job 076 it draws the finale: along each seam the rose adhesion teeth
    /// (<see cref="SeamLook"/>) and the two cells pressing together into a flat seam, and on the ending screen no rim and
    /// a camera that pulls out to the whole organism (<see cref="EndCamera"/>). Its look comes from <c>data/colony.txt</c> (<see cref="ColonyData"/>; one warning
    /// and the start values when it cannot load). Everything is made in the constructor; a frame only moves, shows and
    /// hides. View only: it never changes the game state.
    /// </summary>
    public sealed class ColonyView
    {
        static readonly Color Cream = Hex(0xF1E4D6), Bruise = Hex(0x2E1F3A), Rose = Hex(0xD682A0), Ink = Hex(0x12070B);
        /// <summary>A seam tooth's size in world units: across the seam, the share of its slot along it, the ink outline, its height over the wall's top.</summary>
        const float ToothAcross = 0.42f, ToothAlong = 0.62f, ToothInk = 0.035f, ToothLift = 0.03f, ToothStagger = 0.07f;
        /// <summary>The trouble sac's look in pixels at its text size: padding, icon, gap, border radius.</summary>
        const float SacPad = 10f, SacIcon = 24f, SacGap = 8f;
        /// <summary>The rim's brightness.</summary>
        const float RimGlow = 0.8f;
        /// <summary>A crossing molecule's size against a moving one in a cell, so it shows at the colony's distance.</summary>
        const float CrossingScale = 2.2f;

        public readonly GameObject Root;
        public readonly ColonyData Data;
        /// <summary>Where the four places lie.</summary>
        public readonly ColonyPlaces Grid;
        readonly CellView[] cells = new CellView[Core.Places.Count];
        readonly Material rim;
        readonly CameraGlide glide = new CameraGlide();
        readonly CrossingFlow flow = new CrossingFlow();
        readonly CrossingFlow.Dot[] dots;
        readonly GameObject[,] crossing;
        readonly MeshFilter[,] crossingShape;
        readonly TroubleHold[] holds = new TroubleHold[Core.Places.Count];
        readonly Sac[] sacs = new Sac[Core.Places.Count];
        readonly Font font;
        readonly Sprite sacSprite;
        readonly Sprite[] stateIcons = new Sprite[Enum.GetValues(typeof(CellState)).Length];
        int sampled = int.MinValue;
        static bool warned;
        /// <summary>The teeth of each seam (job 076): one mesh per pair, ink outlines under rose teeth, made again when the count changes.</summary>
        readonly GameObject[] teeth = new GameObject[Core.Places.PairCount];
        readonly Mesh[] teethMesh = new Mesh[Core.Places.PairCount];
        readonly int[] teethShown = new int[Core.Places.PairCount];
        readonly float[][] planes = new float[Core.Places.Count][];

        /// <summary>One trouble sac: the bruise-purple back, the icon and the text.</summary>
        sealed class Sac
        {
            public GameObject Root;
            public SpriteRenderer Back, Icon;
            public TextMesh Text;
            public CellState State = CellState.None;
            public float TextWidth;
        }

        static Color Hex(int rgb) { return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255); }

        public ColonyView(Transform parent)
        {
            Root = new GameObject("Colony");
            Root.transform.SetParent(parent, false);
            Data = Load();
            Shader glow = Resources.Load<Shader>("Glow");
            rim = glow != null ? new Material(glow) { name = "selected rim" } : null;
            if (rim != null)
            {
                rim.SetColor("_Color", Cream);
                rim.SetFloat("_Glow", RimGlow);
            }
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = new CellView(Root.transform, i == 0 ? null : cells[0], rim);
                cells[i].Body.name = "Cell " + (i + 1);
                if (i > 0) cells[i].Body.SetActive(false);
            }
            Grid = new ColonyPlaces(cells[0].OuterRadius);
            int max = Data.CrossingMax;
            dots = new CrossingFlow.Dot[max];
            crossing = new GameObject[Core.Places.PairCount, max];
            crossingShape = new MeshFilter[Core.Places.PairCount, max];
            for (int p = 0; p < Core.Places.PairCount; p++)
                for (int i = 0; i < max; i++)
                {
                    var go = new GameObject("crossing " + p + "." + i);
                    go.transform.SetParent(Root.transform, false);
                    crossingShape[p, i] = go.AddComponent<MeshFilter>();
                    go.AddComponent<MeshRenderer>().sharedMaterial = cells[0].Cyto.Glow;
                    go.SetActive(false);
                    crossing[p, i] = go;
                }
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            sacSprite = Rounded();
            foreach (CellState s in Enum.GetValues(typeof(CellState)))
                if (s != CellState.None) stateIcons[(int)s] = IconSprite(s);
            for (int i = 0; i < sacs.Length; i++)
            {
                holds[i] = new TroubleHold();
                sacs[i] = NewSac(i);
            }
            var toothMaterials = new[] { cells[0].Colour(Ink), cells[0].Colour(Rose) };
            for (int p = 0; p < teeth.Length; p++)
            {
                teeth[p] = new GameObject("seam teeth " + p);
                teeth[p].transform.SetParent(Root.transform, false);
                teethMesh[p] = new Mesh { name = "seam teeth " + p };
                teeth[p].AddComponent<MeshFilter>().sharedMesh = teethMesh[p];
                teeth[p].AddComponent<MeshRenderer>().sharedMaterials = toothMaterials;
                teeth[p].SetActive(false);
                teethShown[p] = -1;
            }
            for (int i = 0; i < planes.Length; i++) planes[i] = new float[4];
        }

        /// <summary>colony.txt, or its start values after one warning.</summary>
        static ColonyData Load()
        {
            try
            {
                return ColonyData.Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "data", ColonyData.File)));
            }
            catch (Exception e)
            {
                if (!warned) Debug.LogWarning("Cytocoon: " + ColonyData.File + " could not load (" + e.Message + "); the colony uses its start values");
                warned = true;
                return ColonyData.Fallback();
            }
        }

        /// <summary>The view of the cell at index i (0 is cell 1).</summary>
        public CellView Cell(int i) { return cells[i]; }

        /// <summary>The world point of a floor point of the colony.</summary>
        public Vector3 World(Vec3 p) { return Root.transform.TransformPoint(new Vector3(p.X, p.Y, p.Z)); }

        /// <summary>The floor point of the colony under a world point.</summary>
        public Vec3 Local(Vector3 w)
        {
            Vector3 p = Root.transform.InverseTransformPoint(w);
            return new Vec3(p.x, p.y, p.z);
        }

        /// <summary>How far a birth is: 1 when the cell at index i is not being born.</summary>
        public float Birth(Observation v, int i, double alpha)
        {
            return i == 0 ? 1f : BirthShape.Done(v.Cell(i).Age + alpha, Data.DivideSeconds);
        }

        /// <summary>
        /// Draws the colony: every cell there is, the births, the rim of the selected cell (with two or more cells) and
        /// the molecules crossing the touch points.
        /// </summary>
        public void Draw(Observation v, double alpha, PlatformInput input, int selected)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                bool there = i < v.Cells;
                if (cells[i].Body.activeSelf != there) cells[i].Body.SetActive(there);
                bend[i] = false;
                if (!there) continue;
                cells[i].Body.transform.localPosition = Point(Grid.Centre(v.Cell(i).Place) + Pressed(v, v.Cell(i).Place, planes[i]));
                cells[i].Root.transform.localScale = Vector3.one;
            }
            // births: the daughter slides out of her mother's place, both bend into a figure eight, her inside grows in
            for (int i = 1; i < v.Cells; i++)
            {
                float done = Birth(v, i, alpha);
                if (done >= 1f) continue;
                Observation c = v.Cell(i);
                int mother = v.IndexAt(ColonyPlaces.MotherOf(c.Place));
                if (mother < 0) continue;
                Vec3 from = Grid.Centre(v.Cell(mother).Place), to = Grid.Centre(c.Place), d = to - from;
                float ax = d.X / Grid.Spacing, az = d.Z / Grid.Spacing;
                float separation = BirthShape.Separation(done, Grid.Spacing), shoulder = BirthShape.ShoulderAt(done);
                cells[i].Body.transform.localPosition = Point(from) + new Vector3(ax, 0f, az) * separation;
                cells[i].Root.transform.localScale = Vector3.one * Mathf.Max(0.001f, BirthShape.Inside(done));
                Bend(i, -ax, -az, separation, shoulder);
                Bend(mother, ax, az, separation, shoulder);
            }
            for (int i = 0; i < v.Cells; i++)
            {
                if (bend[i]) cells[i].Wall.Birth(bendX[i], bendZ[i], bendSeparation[i], bendShoulder[i]);
                else if (IsPressed(planes[i])) cells[i].Wall.Press(planes[i]);
                else cells[i].Wall.Whole();
            }
            for (int i = 0; i < v.Cells; i++)
            {
                // the rim follows a whole wall only: during a pinch it would run along the neck; none on the ending screen
                cells[i].Wall.Rim(i == selected && v.Cells > 1 && rim != null && !bend[i] && !v.Over);
                cells[i].Draw(v.Cell(i), alpha, input, i == selected);
            }
            DrawCrossing(v, alpha);
            DrawTeeth(v, alpha);
        }

        // ---- the seams (job 076)

        /// <summary>
        /// How far the cell at a place has moved towards its glued neighbours (half of each seam's press), and the
        /// distance to its flat faces towards +x, −x, +z and −z (infinity where nothing presses).
        /// </summary>
        Vec3 Pressed(Observation v, int place, float[] faces)
        {
            Vec3 shift = new Vec3(0f, 0f, 0f);
            for (int k = 0; k < 4; k++) faces[k] = float.PositiveInfinity;
            for (int p = 0; p < Core.Places.PairCount; p++)
            {
                if (!Core.Game.PairHas(p, place) || !v.IsSeam(p)) continue;
                float press = SeamLook.Press(v.SeamFraction(p), Data.SeamPress);
                if (press <= 0f) continue;
                int other = Core.Places.PairFirst(p) == place ? Core.Places.PairSecond(p) : Core.Places.PairFirst(p);
                Vec3 d = (Grid.Centre(other) - Grid.Centre(place)) / Grid.Spacing;
                shift = shift + d * (press / 2f);
                int face = d.X > 0.5f ? 0 : d.X < -0.5f ? 1 : d.Z > 0.5f ? 2 : 3;
                faces[face] = SeamLook.Plane(Grid.Outer, press);
            }
            return shift;
        }

        static bool IsPressed(float[] faces)
        {
            foreach (float f in faces) if (!float.IsPositiveInfinity(f)) return true;
            return false;
        }

        /// <summary>The rose teeth of every seam, floor(fraction × seamTeeth), from both ends towards the middle; none while a cell of the seam is being born.</summary>
        void DrawTeeth(Observation v, double alpha)
        {
            int n = Data.SeamTeeth;
            for (int p = 0; p < Core.Places.PairCount; p++)
            {
                int a = v.IndexAt(Core.Places.PairFirst(p)), b = v.IndexAt(Core.Places.PairSecond(p));
                int count = a >= 0 && b >= 0 && Birth(v, a, alpha) >= 1f && Birth(v, b, alpha) >= 1f ? SeamLook.Teeth(v.SeamFraction(p), n) : 0;
                bool on = count > 0;
                if (teeth[p].activeSelf != on) teeth[p].SetActive(on);
                if (!on || count == teethShown[p]) continue;
                teethShown[p] = count;
                MakeTeeth(p, count, n);
            }
        }

        /// <summary>The mesh of a seam's first count teeth: one ink quad under each rose one, flat on the walls' top.</summary>
        void MakeTeeth(int p, int count, int n)
        {
            Vec3 touch = Grid.Touch(p), first = Grid.Centre(Core.Places.PairFirst(p)), second = Grid.Centre(Core.Places.PairSecond(p));
            Vec3 across = (second - first) / Grid.Spacing, along = new Vec3(-across.Z, 0f, across.X);
            float length = SeamLook.Length(Grid.Outer, Data.SeamPress), slot = length / n, top = cells[0].WallHeight + ToothLift;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var ink = new List<int>();
            var rose = new List<int>();
            for (int k = 0; k < count; k++)
            {
                int at = SeamLook.Slot(k, n);
                // the teeth of the two walls take turns, like a zipper's: each sits a little towards its own wall
                float stagger = (at % 2 == 0 ? -1f : 1f) * ToothStagger;
                Vec3 c = touch + along * SeamLook.Offset(at, n, length) + across * stagger;
                Quad(verts, normals, ink, c, across, along, ToothAcross / 2f + ToothInk, slot * ToothAlong / 2f + ToothInk, top);
                Quad(verts, normals, rose, c, across, along, ToothAcross / 2f, slot * ToothAlong / 2f, top + 0.01f);
            }
            Mesh m = teethMesh[p];
            m.Clear();
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.subMeshCount = 2;
            m.SetTriangles(ink, 0);
            m.SetTriangles(rose, 1);
            m.RecalculateBounds();
        }

        static void Quad(List<Vector3> verts, List<Vector3> normals, List<int> tris, Vec3 c, Vec3 across, Vec3 along, float halfAcross, float halfAlong, float y)
        {
            int i = verts.Count;
            foreach (float[] corner in new[] { new[] { -1f, -1f }, new[] { 1f, -1f }, new[] { 1f, 1f }, new[] { -1f, 1f } })
            {
                Vec3 q = c + across * (corner[0] * halfAcross) + along * (corner[1] * halfAlong);
                verts.Add(new Vector3(q.X, y, q.Z));
                normals.Add(Vector3.up);
            }
            // both windings, so the tooth shows from any side
            tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2, i, i + 1, i + 2, i, i + 2, i + 3 });
        }

        readonly bool[] bend = new bool[Core.Places.Count];
        readonly float[] bendX = new float[Core.Places.Count], bendZ = new float[Core.Places.Count],
                         bendSeparation = new float[Core.Places.Count], bendShoulder = new float[Core.Places.Count];

        void Bend(int i, float ax, float az, float separation, float shoulder)
        {
            bend[i] = true;
            bendX[i] = ax;
            bendZ[i] = az;
            bendSeparation[i] = separation;
            bendShoulder[i] = shoulder;
        }

        static Vector3 Point(Vec3 p) { return new Vector3(p.X, p.Y, p.Z); }

        /// <summary>The molecules crossing each touching pair while something passes there, over the walls from giver to receiver.</summary>
        void DrawCrossing(Observation v, double alpha)
        {
            if (v.Frame != sampled)
            {
                sampled = v.Frame;
                flow.Sample(v);
            }
            double clock = (v.Frame + alpha) / Core.Game.StepsPerSecond;
            float lift = cells[0].WallHeight;
            for (int p = 0; p < Core.Places.PairCount; p++)
            {
                int a = v.IndexAt(Core.Places.PairFirst(p)), b = v.IndexAt(Core.Places.PairSecond(p));
                int n = 0;
                if (a >= 0 && b >= 0 && Birth(v, a, alpha) >= 1f && Birth(v, b, alpha) >= 1f) n = flow.Dots(p, clock, Data.CrossingMax, dots);
                if (n == 0)
                {
                    // nothing passes here: hide the pair's molecules without working out their path
                    for (int i = 0; i < crossing.GetLength(1); i++)
                        if (crossing[p, i].activeSelf) crossing[p, i].SetActive(false);
                    continue;
                }
                Vec3 touch = Grid.Touch(p), first = Grid.Centre(Core.Places.PairFirst(p)), second = Grid.Centre(Core.Places.PairSecond(p));
                Vec3 along = (second - first) / Grid.Spacing, side = new Vec3(-along.Z, 0f, along.X);
                for (int i = 0; i < crossing.GetLength(1); i++)
                {
                    GameObject go = crossing[p, i];
                    bool on = i < n;
                    if (go.activeSelf != on) go.SetActive(on);
                    if (!on) continue;
                    CrossingFlow.Dot dot = dots[i];
                    float t = dot.Forward ? dot.Share : 1f - dot.Share, arc = Mathf.Sin(Mathf.PI * t);
                    // spread across the touch point, each in its own lane
                    float lane = ((i * 0.618034f) % 1f - 0.5f) * 1.1f;
                    Vec3 at = touch + along * ((t - 0.5f) * 2.2f) + side * lane;
                    go.transform.localPosition = new Vector3(at.X, 0.25f + (lift + 0.3f) * arc, at.Z);
                    go.transform.localRotation = Quaternion.Euler(0f, i * 47f + (float)clock * 40f, 0f);
                    go.transform.localScale = Vector3.one * CrossingScale * Mathf.Clamp01(arc * 3f);
                    Mesh shape = cells[0].Cyto.ShapeOf(dot.Molecule);
                    if (crossingShape[p, i].sharedMesh != shape) crossingShape[p, i].sharedMesh = shape;
                }
            }
        }

        /// <summary>The flow of what passes, for the touch point's tooltip.</summary>
        public CrossingFlow Flow { get { return flow; } }

        // ---- camera

        /// <summary>
        /// Points the camera at the selected cell: a glide over cameraSeconds of real time (dt), or a jump; with two or
        /// more cells far enough out that the centres of all cells are in the picture.
        /// </summary>
        public void Aim(Camera cam, Observation v, int selected, float aspect, float dt, bool jump)
        {
            if (v.Over)
            {
                // job 076: the ending camera pulls out to the whole organism
                Vec3 o = EndCamera.Target(Grid, v);
                glide.Aim(o.X, o.Z, Data.EndCameraSize);
                glide.Advance(jump ? 0f : dt, jump ? 0f : Data.EndCameraSeconds);
                cam.transform.position = World(new Vec3(glide.X, 0f, glide.Z)) - cam.transform.forward * 40f;
                cam.orthographicSize = glide.Size;
                return;
            }
            Vec3 c = Grid.Centre(v.Cell(selected).Place);
            glide.Aim(c.X, c.Z, CameraGlide.SizeFor(Grid, v, selected, aspect, Data.CameraSize));
            glide.Advance(jump ? 0f : dt, jump ? 0f : Data.CameraSeconds);
            cam.transform.position = World(new Vec3(glide.X, 0f, glide.Z)) - cam.transform.forward * 40f;
            cam.orthographicSize = glide.Size;
        }

        /// <summary>Where a world point is in a picture of width × height pixels (y down) through the camera.</summary>
        public Vector2 OnScreen(Camera cam, Vector3 world, float width, float height)
        {
            Vector3 d = world - (cam.transform.position + cam.transform.forward * 40f);
            float px = height / (2f * cam.orthographicSize);
            return new Vector2(width / 2f + Vector3.Dot(d, cam.transform.right) * px, height / 2f - Vector3.Dot(d, cam.transform.up) * px);
        }

        /// <summary>The highest point of a cell on screen: the top of its back wall.</summary>
        Vector3 Top(int i)
        {
            Vector3 back = new Vector3(1f, 0f, 1f).normalized * Grid.Outer;
            return cells[i].Body.transform.TransformPoint(back + Vector3.up * cells[i].WallHeight);
        }

        // ---- trouble sacs

        /// <summary>
        /// Shows a bruise-purple sac with the icon and the text of its trouble above each cell in trouble, selected or
        /// not, kept at least a second (real time) and placed beside the HUD; none when show is false (the end box).
        /// </summary>
        public void DrawSacs(Camera cam, Observation v, HudLayout layout, double realTime, bool show)
        {
            float u = 2f * cam.orthographicSize / layout.Height;   // world units per pixel
            for (int i = 0; i < sacs.Length; i++)
            {
                Sac s = sacs[i];
                CellStatus shown = statuses[i] = i < v.Cells ? holds[i].Update(CellStatus.Of(v.Cell(i), Data.TroubleHealthPercent), realTime) : default(CellStatus);
                bool on = show && shown.Trouble;
                if (s.Root.activeSelf != on) s.Root.SetActive(on);
                if (!on) continue;
                int fontPx = layout.FontPx;
                if (s.State != shown.State || s.Text.text != shown.Text || s.Text.fontSize != fontPx)
                {
                    s.State = shown.State;
                    s.Text.fontSize = fontPx;
                    s.Text.text = shown.Text;
                    s.Icon.sprite = stateIcons[(int)shown.State];
                    s.TextWidth = Measure(shown.Text, fontPx);
                }
                float k = layout.Scale, h = 36f * k, icon = SacIcon * k, w = SacPad * k * 2f + icon + SacGap * k + s.TextWidth;
                Vector2 top = OnScreen(cam, Top(i), layout.Width, layout.Height);
                HudRect r = layout.TroubleSac(top.x, top.y - 4f * k, w, h);
                // the sac's top left corner, one unit in front of the camera; children are laid out in pixels
                Transform t = cam.transform;
                Vector3 centre = t.position + t.forward * 40f;
                s.Root.transform.position = centre + t.forward * -39f + t.right * ((r.X - layout.Width / 2f) * u) + t.up * ((layout.Height / 2f - r.Y) * u);
                s.Root.transform.rotation = t.rotation;
                s.Root.transform.localScale = Vector3.one * u;
                s.Back.size = new Vector2(r.W, r.H);
                s.Back.transform.localPosition = new Vector3(r.W / 2f, -r.H / 2f, 0f);
                s.Icon.transform.localPosition = new Vector3(SacPad * k + icon / 2f, -r.H / 2f, 0f);
                s.Icon.transform.localScale = Vector3.one * (icon / StatusIcons.Size);
                s.Text.transform.localPosition = new Vector3(SacPad * k + icon + SacGap * k, -r.H / 2f, 0f);
            }
        }

        readonly CellStatus[] statuses = new CellStatus[Core.Places.Count];

        /// <summary>The status of the cell at index i as last drawn (a trouble kept its second), for the colony strip.</summary>
        public CellStatus Status(int i) { return statuses[i]; }

        /// <summary>The width of a text at a size in the HUD's font, in pixels.</summary>
        float Measure(string text, int size)
        {
            font.RequestCharactersInTexture(text, size, FontStyle.Normal);
            float w = 0f;
            foreach (char ch in text)
            {
                CharacterInfo info;
                if (font.GetCharacterInfo(ch, out info, size, FontStyle.Normal)) w += info.advance;
            }
            return w;
        }

        Sac NewSac(int i)
        {
            var s = new Sac { Root = new GameObject("trouble sac " + (i + 1)) };
            s.Root.transform.SetParent(Root.transform, false);
            var back = new GameObject("back");
            back.transform.SetParent(s.Root.transform, false);
            s.Back = back.AddComponent<SpriteRenderer>();
            s.Back.sprite = sacSprite;
            s.Back.drawMode = SpriteDrawMode.Sliced;
            s.Back.color = Bruise;
            s.Back.sortingOrder = 10;
            var icon = new GameObject("icon");
            icon.transform.SetParent(s.Root.transform, false);
            s.Icon = icon.AddComponent<SpriteRenderer>();
            s.Icon.sortingOrder = 11;
            var text = new GameObject("text");
            text.transform.SetParent(s.Root.transform, false);
            s.Text = text.AddComponent<TextMesh>();
            s.Text.font = font;
            s.Text.characterSize = 10f;   // one font pixel is one pixel of the sac's layout
            s.Text.anchor = TextAnchor.MiddleLeft;
            s.Text.color = Cream;
            var tr = text.GetComponent<MeshRenderer>();
            tr.sharedMaterial = font.material;
            tr.sortingOrder = 12;
            s.Root.SetActive(false);
            return s;
        }

        /// <summary>A white rounded square for the sliced sac back: 32 px, corners of 8 px, a 1 px lighter rim.</summary>
        static Sprite Rounded()
        {
            const int n = 32, radius = 8;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, n - radius), cy = Mathf.Clamp(y + 0.5f, radius, n - radius);
                    float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    float a = Mathf.Clamp01(radius - d + 0.5f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 245));
                }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "trouble sac", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(px);
            t.Apply(false, true);
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect, new Vector4(radius + 1, radius + 1, radius + 1, radius + 1));
        }

        /// <summary>The icon of a state in cream, for the sac.</summary>
        static Sprite IconSprite(CellState s)
        {
            int n = StatusIcons.Size;
            bool[] mask = StatusIcons.Mask(s);
            var px = new Color32[n * n];
            Color32 cream = (Color32)Cream, clear = new Color32(0, 0, 0, 0);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++) px[(n - 1 - y) * n + x] = mask[y * n + x] ? cream : clear;   // a texture's first row is its bottom
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "status " + s, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(px);
            t.Apply(false, true);
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 1f);
        }

        /// <summary>The texture of a status icon in the HUD's colours (the strip uses the same shapes).</summary>
        public Texture2D IconTexture(CellState s) { return stateIcons[(int)s].texture; }

        /// <summary>Frees what the colony made: the cells' meshes, the rim material and the sac pictures, then its objects.</summary>
        public void Free()
        {
            foreach (CellView c in cells) c.Free();
            foreach (Mesh m in teethMesh) Kill(m);
            Kill(rim);
            Kill(sacSprite.texture);
            Kill(sacSprite);
            foreach (Sprite icon in stateIcons)
                if (icon != null)
                {
                    Kill(icon.texture);
                    Kill(icon);
                }
            Kill(Root);
        }

        static void Kill(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }
    }
}
