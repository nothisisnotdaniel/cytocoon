using System;
using System.Collections.Generic;
using Cytocoon.Core;
using Cytocoon.Look;
using UnityEngine;

namespace Cytocoon.Game
{
    /// <summary>
    /// Draws what the player sees (an <see cref="Observation"/>) as simple 3D shapes under the fixed isometric
    /// camera: the painted membrane wall and floor of job 058 (<see cref="PaintedMembrane"/>, or a ring of membrane
    /// beads on a floor cylinder when that look cannot load), the painted nucleus of job 059
    /// (<see cref="PaintedNucleus"/>, or the old rose sphere when that look cannot load), and one shape per organelle
    /// standing at its rule spot (job 067: rule (x, y) is world (x / 100, floor, y / 100)): the painted transporter
    /// of job 060, mitochondrion of job 049 and ER of job 065, or their fallbacks, and placeholder spheres for the
    /// rest. An organelle under construction is its translucent ghost (the ghost material, no painting). The hover
    /// preview of the chosen kind, the placements waiting in the input queue, the ghost track of a drag, the tracks
    /// and the molecules on the move (<see cref="CytoskeletonView"/>) come from job 067. Viruses are dark cubes inside
    /// the transporter ring. Since job 070 the peroxisome is a plum sac with a crystal core, and <see cref="ToxinView"/>
    /// draws the toxin haze outside the wall, the shards inside, the dimming of slowed machines and the peroxisome's steam. Since job 068 a cell view draws one cell of the colony (<see cref="ColonyView"/> holds
    /// four): <see cref="Body"/> stands at the cell's place and holds the wall (<see cref="CellWall"/>, which also bends
    /// during a birth and draws the selected cell's rim) and the nucleus; <see cref="Root"/>, inside it, holds the
    /// organelles, tracks, molecules and viruses and grows in with a daughter. Only the selected cell shows the hover
    /// preview and the ghost track; every cell shows its own waiting placements. Floats live only here; it never
    /// changes the game state.
    /// </summary>
    public sealed class CellView
    {
        public const float CellRadius = 4f;
        static readonly Color Membrane = Hex(0xD9805F), Rose = Hex(0xD682A0), Plum = Hex(0x70589A), Ochre = Hex(0xD6A24C),
                              Water = Hex(0x6E8FB0), Threat = Hex(0x2E1F3A), Floor = Hex(0x4A2A2E);
        public static readonly Color Background = Hex(0x2A1A1D);

        /// <summary>The cell at its place: the wall, the nucleus and <see cref="Root"/>.</summary>
        public readonly GameObject Body;
        /// <summary>The cell's inside: organelles, tracks, molecules, viruses and the player's ghosts.</summary>
        public readonly GameObject Root;
        readonly Material baseMaterial;
        readonly Dictionary<Color, Material> materials;
        readonly CellWall wall;
        readonly List<GameObject> organelles = new List<GameObject>();
        readonly List<Kind> organelleKinds = new List<Kind>();
        readonly List<GameObject> viruses = new List<GameObject>();
        readonly List<MitoProjector> mitos = new List<MitoProjector>();
        readonly MitoLook look;
        readonly MembraneModel membrane;
        readonly NucleusModel nucleus;
        readonly TransporterModel transporter;
        readonly ErModel er;
        GameObject firstEr;
        // the painted ribosome, vacuole and lysosome (job 071), each null when its look is off; the first built one of each
        readonly LatheModel ribosome, vacuole, lysosome;
        readonly GameObject[] firstLathe = new GameObject[3];
        readonly List<bool> organellePainted = new List<bool>();
        readonly TransporterRing ring;
        long organelleKey = -1, virusKey = -1;
        readonly CytoskeletonView cyto;
        readonly Material ghost, hatched;
        /// <summary>The peroxisome's translucent plum sac (job 070), a copy of the ghost look in plum.</summary>
        readonly Material peroxisomeSac;
        /// <summary>The haze, shards, veils and steam of toxins in this cell (job 070).</summary>
        readonly ToxinView toxins;
        Vec3 firstTransporter;
        readonly GameObject[] previews = new GameObject[Kinds.Count + 1];
        readonly Vector3[] previewBase = new Vector3[Kinds.Count + 1];
        readonly bool[] previewHatched = new bool[Kinds.Count + 1];
        readonly List<GameObject> waiting = new List<GameObject>();
        long waitingKey = -1;

        static Color Hex(int rgb) { return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255); }

        /// <summary>
        /// One cell of the colony under parent. The colony's first cell loads the looks; the others pass it as shared
        /// and use its materials and molecule meshes (job 068). rimMaterial draws the selected cell's rim.
        /// </summary>
        public CellView(Transform parent, CellView shared = null, Material rimMaterial = null)
        {
            Body = new GameObject("Cell");
            Body.transform.SetParent(parent, false);
            Root = new GameObject("CellView");
            Root.transform.SetParent(Body.transform, false);
            if (shared != null)
            {
                baseMaterial = shared.baseMaterial;
                materials = shared.materials;
            }
            else
            {
                var probe = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                baseMaterial = probe.GetComponent<Renderer>().sharedMaterial;
                Kill(probe);
                materials = new Dictionary<Color, Material>();
            }
            membrane = PaintedMembrane.Load();
            // the painted wall and floor (job 058), made once; it bends during a birth and carries the rim (job 068)
            wall = new CellWall(Body.transform, membrane, OuterRadius, WallHeight, rimMaterial != null ? rimMaterial : Mat(Hex(0xF1E4D6)));
            if (membrane == null)
            {
                var floor = Shape(PrimitiveType.Cylinder, Floor, Vector3.zero, new Vector3(CellRadius * 2f, FallbackFloorTop, CellRadius * 2f));
                floor.name = "Cytoplasm";
                floor.transform.SetParent(Body.transform, false);
                for (int i = 0; i < 56; i++)
                {
                    float a = i * Mathf.PI * 2f / 56;
                    var bead = Shape(PrimitiveType.Sphere, Membrane, new Vector3(Mathf.Cos(a), 0.25f, Mathf.Sin(a)) * CellRadius, Vector3.one * BeadSize);
                    bead.name = "Membrane";
                    bead.transform.SetParent(Body.transform, false);
                }
            }
            nucleus = PaintedNucleus.Load();
            if (nucleus != null) PaintedNucleus.Create(Body.transform);   // the painted nucleus (job 059), made once
            else
            {
                GameObject sphere = Shape(PrimitiveType.Sphere, Rose, new Vector3(0, 0.6f, 0), new Vector3(1.8f, 1.2f, 1.8f));
                sphere.name = "Nucleus";
                sphere.transform.SetParent(Body.transform, false);
            }
            look = PaintedMito.Load();
            er = PaintedEr.Load();   // the painted ER (job 065): mesh, painting and material, made once
            transporter = PaintedTransporter.Load();   // the painted transporter (job 060): mesh, painting and material, made once
            // the painted ribosome, vacuole and lysosome (job 071): mesh, painting and material per kind, made once
            ribosome = PaintedLathe.Load(Kind.Ribosome);
            vacuole = PaintedLathe.Load(Kind.Vacuole);
            lysosome = PaintedLathe.Load(Kind.Lysosome);
            // The transporter ring (job 062), made once: the inner face and the floor's top of the membrane in use, the
            // widest radius of the shape drawn, and the placement values of transporter.txt (PaintedTransporter.Data is
            // null only when that file cannot be parsed; the ring then uses its built-in fallback values).
            ring = TransporterLook.Ring(membrane != null ? membrane.InnerRadius : CellRadius - BeadSize / 2f,
                                        membrane != null ? 0f : FallbackFloorTop,
                                        transporter != null ? transporter.Data.MachineRadius : CylinderRadius,
                                        PaintedTransporter.Data);
            // job 067: tracks and molecules on the move, the ghost materials, and one hover-preview ghost per kind
            cyto = new CytoskeletonView(Root.transform, Mat, FloorTop, shared != null ? shared.cyto : null);
            ghost = cyto.Ghost(false);
            hatched = cyto.Ghost(true);
            peroxisomeSac = new Material(ghost) { name = "peroxisome sac" };
            peroxisomeSac.SetColor("_Color", Plum);
            if (peroxisomeSac.HasProperty("_Alpha")) peroxisomeSac.SetFloat("_Alpha", SacAlpha);
            float wallInner = membrane != null ? membrane.InnerRadius : CellRadius - BeadSize / 2f;
            toxins = new ToxinView(Body.transform, Root.transform, Mat, ghost, OuterRadius, ShardInner, wallInner - 0.25f, FloorTop);
            foreach (Kind k in Kinds.All)
            {
                GameObject g = MakeShape(k, 0, 0f, 0f, true);
                g.name = "preview " + Kinds.Id(k);
                previewBase[(int)k] = g.transform.localPosition;
                g.SetActive(false);
                previews[(int)k] = g;
            }
        }

        /// <summary>The spots of the placements still waiting in the queue, with their kind (the HUD writes "waiting" there).</summary>
        public readonly List<InputFrame> WaitingPlaces = new List<InputFrame>();

        /// <summary>The outer radius of the wall: the painted one's, or the bead ring's outside.</summary>
        public float OuterRadius { get { return membrane != null ? membrane.OuterRadius : CellRadius + BeadSize / 2f; } }

        /// <summary>The height of the wall's top above the floor.</summary>
        public float WallHeight { get { return membrane != null ? membrane.Data.WallHeight : 0.25f + BeadSize / 2f; } }

        /// <summary>The wall: it bends during a birth and draws the selected cell's rim.</summary>
        public CellWall Wall { get { return wall; } }

        /// <summary>The tracks and molecules of this cell (the colony draws its crossing molecules with the same look).</summary>
        public CytoskeletonView Cyto { get { return cyto; } }

        /// <summary>
        /// The hover preview and the ghost track of the player's input (only in the selected cell), and the placements
        /// waiting in the queue for this cell.
        /// </summary>
        void DrawPlayer(Observation v, PlatformInput input, bool selected)
        {
            Kind chosen = selected && input != null && input.OnFloor && !v.Over ? input.Chosen : Kind.None;
            foreach (Kind k in Kinds.All)
            {
                GameObject g = previews[(int)k];
                if (k != chosen)
                {
                    if (g.activeSelf) g.SetActive(false);
                    continue;
                }
                PlaceResult r = Pick.Preview(v, k, input.Floor.X, input.Floor.Y, input.Queue.Waiting);
                Vec3 at = RuleSpace.World(r.X, r.Y, 0f);
                g.transform.localPosition = previewBase[(int)k] + new Vector3(at.X, 0f, at.Z);
                if (previewHatched[(int)k] != !r.Allowed)
                {
                    previewHatched[(int)k] = !r.Allowed;
                    Ghosted(g, r.Allowed ? ghost : hatched);
                }
                if (!g.activeSelf) g.SetActive(true);
            }
            WaitingPlaces.Clear();
            long key = 17;
            if (input != null)
                foreach (InputFrame f in input.Queue.Waiting)
                    if (f.Place != Kind.None && f.Cell == v.Number - 1)
                    {
                        PlaceResult at = v.SpotCheck(f.Place, f.X, f.Y);
                        WaitingPlaces.Add(InputFrame.PlaceAt(f.Place, at.X, at.Y));
                        key = unchecked(((key * 31 + (int)f.Place) * 65537 + at.X) * 65537 + at.Y);
                    }
            if (key != waitingKey)
            {
                waitingKey = key;
                foreach (GameObject g in waiting) Kill(g);
                waiting.Clear();
                foreach (InputFrame f in WaitingPlaces)
                {
                    GameObject g = MakeShape(f.Place, 0, f.X, f.Y, true);
                    g.name = "waiting " + Kinds.Id(f.Place);
                    waiting.Add(g);
                }
            }
            bool drag = selected && input != null && input.DragFrom != 0 && input.Dragging;
            Organelle from, to;
            if (drag && v.Find(input.DragFrom, out from))
            {
                float bx = input.Floor.X, by = input.Floor.Y;
                if (input.HoverOrganelle != 0 && v.Find(input.HoverOrganelle, out to)) { bx = to.X; by = to.Y; }
                cyto.DrawGhostTrack(input.OnFloor, from.X, from.Y, bx, by);
            }
            else cyto.DrawGhostTrack(false, 0f, 0f, 0f, 0f);
        }

        /// <summary>Destroys an object, also in edit mode (the editor's shot command draws without playing).</summary>
        static void Kill(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }

        /// <summary>The first mitochondrion drawn (null when there is none or the painted look is off).</summary>
        public MitoProjector FirstMito { get { return mitos.Count > 0 ? mitos[0] : null; } }

        /// <summary>The world point at the middle of a mitochondrion (for the close-up shot).</summary>
        public Vector3 MitoCentre(MitoProjector p)
        {
            Vec3 c = p.Pose.ToWorld(look.Model.Centre);
            return Root.transform.TransformPoint(new Vector3(c.X, c.Y, c.Z));
        }

        /// <summary>The orthographic size of the close-up shot (closeUpSize), or 0 when the painted look is off.</summary>
        public float CloseUpSize { get { return look != null ? look.Data.CloseUpSize : 0f; } }

        /// <summary>True when the membrane is the painted wall and floor of job 058, false for the bead fallback.</summary>
        public bool PaintedMembraneOn { get { return membrane != null; } }

        /// <summary>
        /// The world point of the `membrane close` shot: on the wall's centre line at angle 225° (towards the camera),
        /// half way up the wall; and that shot's orthographic size. Only when the painted membrane is on.
        /// </summary>
        public Vector3 MembraneCloseUpPoint
        {
            get
            {
                float a = 225f * Mathf.Deg2Rad;
                return Root.transform.TransformPoint(new Vector3(Mathf.Cos(a) * CellRadius, membrane.Data.WallHeight / 2f, Mathf.Sin(a) * CellRadius));
            }
        }

        public float MembraneCloseUpSize { get { return membrane != null ? membrane.Data.CloseUpSize : 0f; } }

        /// <summary>True when the nucleus is the painted proxy of job 059, false for the rose sphere fallback.</summary>
        public bool PaintedNucleusOn { get { return nucleus != null; } }

        /// <summary>
        /// The world point of the `nucleus close` shot: on the nucleus's axis, half way up the dome; and that shot's
        /// orthographic size (closeUpSize). Only when the painted nucleus is on.
        /// </summary>
        public Vector3 NucleusCloseUpPoint
        {
            get { return Root.transform.TransformPoint(new Vector3(0f, PaintedNucleus.Lift + (nucleus != null ? nucleus.Data.DomeHeight / 2f : 0.6f), 0f)); }
        }

        public float NucleusCloseUpSize { get { return nucleus != null ? nucleus.Data.CloseUpSize : 0f; } }

        /// <summary>The bead fallback of the membrane: spheres this wide on the cell radius, on a flat floor cylinder whose top is this high.</summary>
        const float BeadSize = 0.55f, FallbackFloorTop = 0.05f;

        /// <summary>The fallback transporter's radius: a cylinder primitive (radius 0.5) scaled by 0.45.</summary>
        const float CylinderRadius = Footprints.Cylinder;

        /// <summary>
        /// Half the widest horizontal size of the shapes on the floor slots (job 062): the ribosome at the top of its
        /// pulse, the vacuole, the lysosome (and any other sphere placeholder), the capsule fallback of the
        /// mitochondrion, and the virus cube.
        /// </summary>
        const float RibosomeFootprint = Footprints.Ribosome, VacuoleFootprint = Footprints.Vacuole, SphereFootprint = Footprints.Sphere, CapsuleFootprint = Footprints.Capsule, VirusFootprint = Footprints.Virus;

        /// <summary>The radius the viruses sat on before job 062; capped like a floor slot.</summary>
        const float VirusRadius = 3.1f;

        /// <summary>The fallback transporter is a cylinder primitive (2 high) scaled by 0.5: 1 world unit high, its centre half of that above the base.</summary>
        const float TransporterHeight = 1f;

        /// <summary>True when the transporters are the painted machines of job 060, false for the cylinder fallback.</summary>
        public bool PaintedTransporterOn { get { return transporter != null; } }

        /// <summary>
        /// The world point of the `transporter close` shot: on the first transporter's axis (its rule spot, job 067),
        /// half its height above its base on the
        /// floor; and that shot's orthographic size (closeUpSize). Only when the painted transporter is on.
        /// </summary>
        public Vector3 TransporterCloseUpPoint
        {
            get
            {
                Vec3 b = firstTransporter;
                float h = transporter != null ? transporter.Top / 2f : TransporterHeight / 2f;
                return Root.transform.TransformPoint(new Vector3(b.X, b.Y + h, b.Z));
            }
        }

        public float TransporterCloseUpSize { get { return transporter != null ? transporter.Data.CloseUpSize : 0f; } }

        /// <summary>One painted mitochondrion for organelle id: the shared mesh on the floor of slot i, with its own projector.</summary>
        /// <summary>True when the painted ER (job 065) is drawn, false when the cylinder stack stands in for it.</summary>
        public bool PaintedErOn { get { return er != null; } }

        /// <summary>True when the cell drawn last has an ER (it always has: the cell starts with one).</summary>
        public bool HasEr { get { return firstEr != null; } }

        /// <summary>What the `er close` shot looks at: the axis of the first ER, half way up its chimneys.</summary>
        public Vector3 ErCloseUpPoint
        {
            get
            {
                float h = er != null ? er.Top * er.Data.ErScale / 2f : ErFallbackHeight / 2f;
                return firstEr.transform.position + Vector3.up * h;
            }
        }

        /// <summary>The orthographic size of the `er close` shot: closeUpSize of er.txt.</summary>
        public float ErCloseUpSize { get { return er != null ? er.Data.CloseUpSize : 0f; } }

        /// <summary>The painted look of a lathe kind (job 071), or null when it is off (or the kind is not one).</summary>
        LatheModel Lathe(Kind k)
        {
            return k == Kind.Ribosome ? ribosome : k == Kind.Vacuole ? vacuole : k == Kind.Lysosome ? lysosome : null;
        }

        static int LatheSlot(Kind k) { return k == Kind.Ribosome ? 0 : k == Kind.Vacuole ? 1 : k == Kind.Lysosome ? 2 : -1; }

        /// <summary>True when the painted ribosome, vacuole or lysosome (job 071) is drawn, false when its sphere stands in.</summary>
        public bool PaintedLatheOn(Kind k) { return Lathe(k) != null; }

        /// <summary>True when the cell drawn last has a built organelle of that lathe kind.</summary>
        public bool HasBuilt(Kind k) { int s = LatheSlot(k); return s >= 0 && firstLathe[s] != null; }

        /// <summary>What the `organelles` close shots look at: the axis of the first built one of the kind, half way up it.</summary>
        public Vector3 LatheCloseUpPoint(Kind k)
        {
            LatheModel m = Lathe(k);
            GameObject go = firstLathe[LatheSlot(k)];
            float h = m != null ? m.Top / 2f : 0f;
            return go.transform.position + Vector3.up * h;
        }

        /// <summary>The orthographic size of the kind's `organelles` close shot: closeUpSize of its data file.</summary>
        public float LatheCloseUpSize(Kind k) { LatheModel m = Lathe(k); return m != null ? m.Data.CloseUpSize : 0f; }

        /// <summary>The fallback ER: three flat plum cylinders, each narrower than the one below; its floor radius and its height.</summary>
        const float ErFallbackFootprint = Footprints.ErFallback, ErFallbackHeight = 0.36f;

        /// <summary>The plum stack of three flat cylinders drawn when the painted ER cannot load, its axis at (x, z) on the floor.</summary>
        GameObject ErFallback(Vector3 slot)
        {
            var stack = new GameObject();
            stack.transform.SetParent(Root.transform, false);
            stack.transform.localPosition = new Vector3(slot.x, PaintedEr.Lift, slot.z);
            float layer = ErFallbackHeight / 3f;
            for (int i = 0; i < 3; i++)
            {
                // Unity's cylinder is 1 wide and 2 high at scale 1
                float width = ErFallbackFootprint * 2f * (1f - 0.25f * i);
                var disc = Shape(PrimitiveType.Cylinder, Plum, Vector3.zero, new Vector3(width, layer / 2f, width));
                disc.transform.SetParent(stack.transform, false);
                disc.transform.localPosition = new Vector3(0f, layer * (i + 0.5f), 0f);
                disc.name = "terrace " + (i + 1);
            }
            return stack;
        }

        GameObject PaintedMitochondrion(int id, Vector3 slot)
        {
            InstancePose pose = MitoLook.Pose(look.Data, id, 0.0, slot.x, 0.02f, slot.z);
            var go = new GameObject();
            go.transform.SetParent(Root.transform, false);
            go.transform.localPosition = new Vector3(pose.Origin.X, pose.Origin.Y, pose.Origin.Z);
            go.transform.localRotation = Quaternion.Euler(0f, pose.YawDeg, 0f);
            go.transform.localScale = Vector3.one * pose.Scale;
            go.AddComponent<MeshFilter>().sharedMesh = PaintedMito.Mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = PaintedMito.Materials;
            var p = go.AddComponent<MitoProjector>();
            p.Init(look, id, pose, r);
            mitos.Add(p);
            return go;
        }

        /// <summary>A lit material of one colour, shared by everything this cell draws in it (job 076: the seam's teeth).</summary>
        public Material Colour(Color c) { return Mat(c); }

        Material Mat(Color c)
        {
            Material m;
            if (!materials.TryGetValue(c, out m))
            {
                m = new Material(baseMaterial) { color = c };
                materials[c] = m;
            }
            return m;
        }

        GameObject Shape(PrimitiveType type, Color c, Vector3 pos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            Kill(go.GetComponent<Collider>());
            go.transform.SetParent(Root.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = Mat(c);
            return go;
        }

        /// <summary>Points an orthographic camera at the cell from the fixed isometric angle.</summary>
        public static void Fit(Camera cam)
        {
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Background;
            cam.transform.rotation = Quaternion.Euler(35.264f, 45f, 0f);
            cam.transform.position = -cam.transform.forward * 40f;
            cam.orthographicSize = 6.5f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
        }

        /// <summary>The height of the floor's top: the painted floor's 0, or the fallback cylinder's top.</summary>
        public float FloorTop { get { return membrane != null ? 0f : FallbackFloorTop; } }

        /// <summary>The world point of a rule spot on the floor, up above it (rule (x, y) is world (x / 100, floor, y / 100)).</summary>
        public Vector3 RuleWorld(float x, float y, float up)
        {
            Vec3 p = RuleSpace.World(x, y, FloorTop + up);
            return Root.transform.TransformPoint(new Vector3(p.X, p.Y, p.Z));
        }

        /// <summary>
        /// One shape of a kind standing on rule spot (x, y): the painted machine where its look loaded, else the
        /// placeholder. A ghost (under construction, the hover preview, a waiting placement) gets the ghost material on
        /// every part and no painting.
        /// </summary>
        GameObject MakeShape(Kind k, int id, float x, float y, bool asGhost)
        {
            Vec3 p = RuleSpace.World(x, y, FloorTop);
            GameObject go;
            switch (k)
            {
                case Kind.Transporter:
                    if (transporter != null) go = PaintedTransporter.Create(Root.transform, p);
                    else go = Shape(PrimitiveType.Cylinder, Plum, new Vector3(p.X, p.Y + TransporterHeight / 2f, p.Z), new Vector3(CylinderRadius * 2f, TransporterHeight / 2f, CylinderRadius * 2f));
                    break;
                case Kind.Mitochondrion:
                    if (look != null && !asGhost) go = PaintedMitochondrion(id, new Vector3(p.X, 0f, p.Z));
                    else if (look != null)
                    {
                        // the painted mitochondrion's mesh without its projector: a ghost has no painting
                        InstancePose pose = MitoLook.Pose(look.Data, id, 0.0, p.X, 0.02f, p.Z);
                        go = new GameObject();
                        go.transform.SetParent(Root.transform, false);
                        go.transform.localPosition = new Vector3(pose.Origin.X, pose.Origin.Y, pose.Origin.Z);
                        go.transform.localRotation = Quaternion.Euler(0f, pose.YawDeg, 0f);
                        go.transform.localScale = Vector3.one * pose.Scale;
                        go.AddComponent<MeshFilter>().sharedMesh = PaintedMito.Mesh;
                        go.AddComponent<MeshRenderer>();
                    }
                    else
                    {
                        go = Shape(PrimitiveType.Capsule, Ochre, new Vector3(p.X, 0.35f, p.Z), new Vector3(0.6f, 0.7f, 0.6f));
                        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    }
                    break;
                case Kind.Er:
                    go = er != null ? PaintedEr.Create(Root.transform, p.X, p.Z) : ErFallback(new Vector3(p.X, 0f, p.Z));
                    break;
                // the painted dome, crater and sac (job 071), each with today's sphere when its look is off
                case Kind.Ribosome:
                    if (ribosome != null) go = PaintedLathe.Create(Kind.Ribosome, Root.transform, p.X, p.Z, FloorTop);
                    else go = Shape(PrimitiveType.Sphere, Rose, new Vector3(p.X, 0.35f, p.Z), Vector3.one * 0.4f);
                    break;
                case Kind.Vacuole:
                    if (vacuole != null) go = PaintedLathe.Create(Kind.Vacuole, Root.transform, p.X, p.Z, FloorTop);
                    else go = Shape(PrimitiveType.Sphere, Water, new Vector3(p.X, 0.35f, p.Z), Vector3.one * 0.95f);
                    break;
                case Kind.Lysosome:
                    if (lysosome != null) go = PaintedLathe.Create(Kind.Lysosome, Root.transform, p.X, p.Z, FloorTop);
                    else go = Shape(PrimitiveType.Sphere, Plum, new Vector3(p.X, 0.35f, p.Z), Vector3.one * 0.6f);
                    break;
                case Kind.Peroxisome: go = Peroxisome(new Vector3(p.X, 0f, p.Z)); break;
                default: go = Shape(PrimitiveType.Sphere, Plum, new Vector3(p.X, 0.35f, p.Z), Vector3.one * 0.6f); break;
            }
            if (asGhost) Ghosted(go, ghost);
            return go;
        }

        /// <summary>The peroxisome's sac: about as wide as a ribosome cluster, its centre this high, and how see-through it is.</summary>
        const float SacSize = Footprints.Peroxisome * 2f, SacLift = 0.35f, SacAlpha = 0.55f;

        /// <summary>Where the shards drift in to: just outside the nucleus.</summary>
        const float ShardInner = 1.15f;

        /// <summary>
        /// The peroxisome (job 070) standing at floor point slot: a glossy translucent plum sac with a large pale
        /// faceted crystal core seen through its skin, as in the binding mockup. Made in code, no file.
        /// </summary>
        GameObject Peroxisome(Vector3 slot)
        {
            var go = new GameObject();
            go.transform.SetParent(Root.transform, false);
            go.transform.localPosition = new Vector3(slot.x, SacLift, slot.z);
            var core = new GameObject("crystal core");
            core.transform.SetParent(go.transform, false);
            core.transform.localScale = Vector3.one * SacSize * 0.32f;
            core.transform.localRotation = Quaternion.Euler(0f, 30f, 12f);
            core.AddComponent<MeshFilter>().sharedMesh = ToxinView.CrystalMesh;
            core.AddComponent<MeshRenderer>().sharedMaterial = Mat(Hex(0xEDE6F2));
            var sac = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Kill(sac.GetComponent<Collider>());
            sac.name = "sac";
            sac.transform.SetParent(go.transform, false);
            sac.transform.localScale = new Vector3(SacSize, SacSize * 0.85f, SacSize);
            sac.GetComponent<Renderer>().sharedMaterial = peroxisomeSac;
            return go;
        }

        /// <summary>Puts a material on every renderer of a shape and drops its painting.</summary>
        static void Ghosted(GameObject go, Material m)
        {
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[Math.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < mats.Length; i++) mats[i] = m;
                r.sharedMaterials = mats;
                r.SetPropertyBlock(null);
            }
        }

        /// <summary>The organelles drawn under construction, with their rule spot and percentage (the HUD draws their sacs).</summary>
        public readonly List<Organelle> UnderConstruction = new List<Organelle>();

        /// <summary>
        /// Draws the view of one cell; alpha (0..1) is how far the clock is into the next fixed step, for smooth motion.
        /// The player's input (may be null) gives the waiting placements and, in the selected cell, the hover preview,
        /// the ghost track and the hovered track. Objects are made only when the organelles or viruses change.
        /// </summary>
        public void Draw(Observation v, double alpha, PlatformInput input = null, bool selected = true)
        {
            // a cheap key of the organelles and their state: no garbage per frame
            long key = 17;
            UnderConstruction.Clear();
            foreach (Organelle o in v.OrganelleList())
            {
                key = unchecked(key * 1000003L + o.Id * 2 + (o.Built ? 1 : 0));
                if (!o.Built) UnderConstruction.Add(o);
            }
            if (key != organelleKey)
            {
                organelleKey = key;
                foreach (var go in organelles) Kill(go);
                organelles.Clear();
                mitos.Clear();
                organelleKinds.Clear();
                organellePainted.Clear();
                firstEr = null;
                for (int s = 0; s < firstLathe.Length; s++) firstLathe[s] = null;
                bool anyTransporter = false;
                foreach (Organelle o in v.OrganelleList())
                {
                    // every organelle stands at its rule spot (job 067); one under construction is its ghost
                    GameObject go = MakeShape(o.Kind, o.Id, o.X, o.Y, !o.Built);
                    if (o.Kind == Kind.Er && o.Built && firstEr == null) firstEr = go;
                    if (o.Kind == Kind.Transporter && !anyTransporter)
                    {
                        anyTransporter = true;
                        firstTransporter = RuleSpace.World(o.X, o.Y, FloorTop);
                    }
                    go.name = Kinds.Id(o.Kind) + " " + o.Id + (o.Built ? "" : " (building)");
                    organelles.Add(go);
                    int slot = LatheSlot(o.Kind);
                    if (slot >= 0 && o.Built && firstLathe[slot] == null) firstLathe[slot] = go;
                    organelleKinds.Add(o.Built ? o.Kind : Kind.None);
                    organellePainted.Add(Lathe(o.Kind) != null);
                }
                toxins.Organelles(v, mitos);
            }
            DrawPlayer(v, input, selected);
            bool hover = selected && input != null && input.HoverTrack;
            cyto.DrawTracks(v, hover, hover ? input.HoverTrackValue : default(Track));
            cyto.DrawShipments(v, alpha, (v.Frame + alpha) / Core.Game.StepsPerSecond);
            IEnumerable<Virus> vs = v.VirusList();
            long vkey = 17;
            foreach (Virus x in vs) vkey = unchecked(vkey * 1000003L + x.Id);
            if (vkey != virusKey)
            {
                virusKey = vkey;
                foreach (var go in viruses) Kill(go);
                viruses.Clear();
                foreach (Virus x in vs)
                {
                    float a = x.Id * 1.7f;
                    float r = TransporterLook.SlotRadius(VirusRadius, VirusFootprint, ring);   // inside the transporter ring (job 062)
                    var go = Shape(PrimitiveType.Cube, Threat, new Vector3(Mathf.Cos(a) * r, 0.5f, Mathf.Sin(a) * r), Vector3.one * 0.4f);
                    go.name = "virus " + x.Id;
                    viruses.Add(go);
                }
            }
            // Cosmetic motion from the fixed-step clock (never from wall time), interpolated within a step.
            // Mitochondria never turn (job 049): only their glow breathes.
            double clock = (v.Frame + alpha) / Core.Game.StepsPerSecond;
            float t = (float)clock;
            toxins.Draw(v, clock);   // before the glow: it sets how far toxins dim the mitochondria
            foreach (MitoProjector p in mitos) p.Breathe(clock);
            for (int i = 0; i < organelles.Count; i++)
            {
                if (organelleKinds[i] != Kind.Ribosome) continue;
                // the painted dome swells by pulse of ribosome.txt (job 071); the fallback ball keeps its old pulse
                if (organellePainted[i]) organelles[i].transform.localScale = Vector3.one * LatheLook.Pulse(ribosome.Data.Pulse, clock, i);
                else organelles[i].transform.localScale = Vector3.one * (0.4f + 0.04f * Mathf.Sin(t * 2f + i));
            }
            for (int i = 0; i < viruses.Count; i++) viruses[i].transform.localRotation = Quaternion.Euler(45f, t * 15f + i * 30f, 45f);
        }

        /// <summary>Frees the meshes this cell made beyond its objects (its wall's).</summary>
        public void Free()
        {
            wall.Free();
            toxins.Free();
            Kill(peroxisomeSac);
        }
    }
}
