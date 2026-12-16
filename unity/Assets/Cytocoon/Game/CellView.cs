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
    /// (<see cref="PaintedNucleus"/>, or the old rose sphere when that look cannot load), one shape per organelle (transporters
    /// are the painted machines of job 060, <see cref="PaintedTransporter"/>, or the old plum cylinders when that look
    /// cannot load; both stand at <see cref="TransporterLook.Place"/>), viruses as dark cubes and finished
    /// divisions as small daughter cells. Placeholder look from the adapter job in the ART.md palette; the art
    /// jobs replace it. Mitochondria are the painted proxy of job 049 (<see cref="PaintedMito"/>, one
    /// <see cref="MitoProjector"/> each), or the old capsule when that look cannot load. Floats live only here;
    /// it never changes the game state.
    /// </summary>
    public sealed class CellView
    {
        public const float CellRadius = 4f;
        static readonly Color Membrane = Hex(0xD9805F), Rose = Hex(0xD682A0), Plum = Hex(0x70589A), Ochre = Hex(0xD6A24C),
                              Water = Hex(0x6E8FB0), Threat = Hex(0x2E1F3A), Floor = Hex(0x4A2A2E);
        public static readonly Color Background = Hex(0x2A1A1D);

        public readonly GameObject Root;
        readonly Material baseMaterial;
        readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
        readonly List<GameObject> organelles = new List<GameObject>();
        readonly List<Kind> organelleKinds = new List<Kind>();
        readonly List<GameObject> viruses = new List<GameObject>();
        readonly List<GameObject> daughters = new List<GameObject>();
        readonly List<MitoProjector> mitos = new List<MitoProjector>();
        readonly MitoLook look;
        readonly MembraneModel membrane;
        readonly NucleusModel nucleus;
        readonly TransporterModel transporter;
        string organelleKey = "", virusKey = "";
        int daughterCount = -1;

        static Color Hex(int rgb) { return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255); }

        public CellView(Transform parent)
        {
            Root = new GameObject("CellView");
            Root.transform.SetParent(parent, false);
            var probe = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            baseMaterial = probe.GetComponent<Renderer>().sharedMaterial;
            Kill(probe);
            membrane = PaintedMembrane.Load();
            if (membrane != null) PaintedMembrane.Create(Root.transform);   // the painted wall and floor (job 058), made once
            else
            {
                var floor = Shape(PrimitiveType.Cylinder, Floor, Vector3.zero, new Vector3(CellRadius * 2f, 0.05f, CellRadius * 2f));
                floor.name = "Cytoplasm";
                for (int i = 0; i < 56; i++)
                {
                    float a = i * Mathf.PI * 2f / 56;
                    var bead = Shape(PrimitiveType.Sphere, Membrane, new Vector3(Mathf.Cos(a), 0.25f, Mathf.Sin(a)) * CellRadius, Vector3.one * 0.55f);
                    bead.name = "Membrane";
                }
            }
            nucleus = PaintedNucleus.Load();
            if (nucleus != null) PaintedNucleus.Create(Root.transform);   // the painted nucleus (job 059), made once
            else Shape(PrimitiveType.Sphere, Rose, new Vector3(0, 0.6f, 0), new Vector3(1.8f, 1.2f, 1.8f)).name = "Nucleus";
            look = PaintedMito.Load();
            transporter = PaintedTransporter.Load();   // the painted transporter (job 060): mesh, painting and material, made once
        }

        /// <summary>Destroys an object, also in edit mode (the editor's shot command draws without playing).</summary>
        static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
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

        /// <summary>
        /// The height of a transporter's base (job 060): the painted wall's top (wallHeight) when the painted membrane is
        /// on, else 0.7, the foot of the cylinder on the bead ring (its centre stood at 0.3 · CellRadius before job 058).
        /// </summary>
        float TransporterBaseY { get { return membrane != null ? membrane.Data.WallHeight : 0.7f; } }

        /// <summary>The fallback transporter is a cylinder primitive (2 high) scaled by 0.5: 1 world unit high, its centre half of that above the base.</summary>
        const float TransporterHeight = 1f;

        /// <summary>True when the transporters are the painted machines of job 060, false for the cylinder fallback.</summary>
        public bool PaintedTransporterOn { get { return transporter != null; } }

        /// <summary>
        /// The world point of the `transporter close` shot: on the first transporter's axis (ring place 0), half its height
        /// above its base; and that shot's orthographic size (closeUpSize). Only when the painted transporter is on.
        /// </summary>
        public Vector3 TransporterCloseUpPoint
        {
            get
            {
                Vec3 b = TransporterLook.Place(0, CellRadius, TransporterBaseY);
                float h = transporter != null ? transporter.Top / 2f : TransporterHeight / 2f;
                return Root.transform.TransformPoint(new Vector3(b.X, b.Y + h, b.Z));
            }
        }

        public float TransporterCloseUpSize { get { return transporter != null ? transporter.Data.CloseUpSize : 0f; } }

        /// <summary>One painted mitochondrion for organelle id: the shared mesh on the floor of slot i, with its own projector.</summary>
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

        static Vector3 Slot(int i)
        {
            float a = i * 2.39996f;
            float r = 1.6f + 1.9f * Mathf.Sqrt((i % 24 + 0.5f) / 24f);
            return new Vector3(Mathf.Cos(a) * r, 0.35f, Mathf.Sin(a) * r);
        }

        /// <summary>Draws the view; alpha (0..1) is how far the clock is into the next fixed step, for smooth motion.</summary>
        public void Draw(Observation v, double alpha)
        {
            var list = new List<Organelle>(v.OrganelleList());
            string key = list.Count + ":" + (list.Count > 0 ? list[list.Count - 1].Id : 0) + ":" + (list.Count > 0 ? list[0].Id : 0);
            if (key != organelleKey)
            {
                organelleKey = key;
                foreach (var go in organelles) Kill(go);
                organelles.Clear();
                mitos.Clear();
                organelleKinds.Clear();
                int slot = 0, ring = 0;
                foreach (Organelle o in list)
                {
                    GameObject go;
                    switch (o.Kind)
                    {
                        case Kind.Transporter:
                        {
                            Vec3 at = TransporterLook.Place(ring++, CellRadius, TransporterBaseY);
                            if (transporter != null) go = PaintedTransporter.Create(Root.transform, at);
                            else go = Shape(PrimitiveType.Cylinder, Plum, new Vector3(at.X, at.Y + TransporterHeight / 2f, at.Z), new Vector3(0.45f, TransporterHeight / 2f, 0.45f));
                            break;
                        }
                        case Kind.Mitochondrion:
                            if (look != null) go = PaintedMitochondrion(o.Id, Slot(slot++));
                            else
                            {
                                go = Shape(PrimitiveType.Capsule, Ochre, Slot(slot++), new Vector3(0.6f, 0.7f, 0.6f));
                                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                            }
                            break;
                        case Kind.Ribosome: go = Shape(PrimitiveType.Sphere, Rose, Slot(slot++), Vector3.one * 0.4f); break;
                        case Kind.Vacuole: go = Shape(PrimitiveType.Sphere, Water, Slot(slot++), Vector3.one * 0.95f); break;
                        default: go = Shape(PrimitiveType.Sphere, Plum, Slot(slot++), Vector3.one * 0.6f); break;
                    }
                    go.name = Kinds.Id(o.Kind) + " " + o.Id;
                    organelles.Add(go);
                    organelleKinds.Add(o.Kind);
                }
            }
            var vs = new List<Virus>(v.VirusList());
            string vkey = vs.Count + ":" + (vs.Count > 0 ? vs[0].Id : 0);
            if (vkey != virusKey)
            {
                virusKey = vkey;
                foreach (var go in viruses) Kill(go);
                viruses.Clear();
                foreach (Virus x in vs)
                {
                    float a = x.Id * 1.7f;
                    var go = Shape(PrimitiveType.Cube, Threat, new Vector3(Mathf.Cos(a) * 3.1f, 0.5f, Mathf.Sin(a) * 3.1f), Vector3.one * 0.4f);
                    go.name = "virus " + x.Id;
                    viruses.Add(go);
                }
            }
            if (v.Divisions != daughterCount)
            {
                daughterCount = v.Divisions;
                foreach (var go in daughters) Kill(go);
                daughters.Clear();
                for (int i = 0; i < v.Divisions; i++)
                {
                    float a = 2.2f + i * 0.75f;
                    daughters.Add(Shape(PrimitiveType.Sphere, Membrane, new Vector3(Mathf.Cos(a), 0.2f, Mathf.Sin(a)) * (CellRadius + 1.6f), new Vector3(1.6f, 0.7f, 1.6f)));
                }
            }
            // Cosmetic motion from the fixed-step clock (never from wall time), interpolated within a step.
            // Mitochondria never turn (job 049): only their glow breathes.
            double clock = (v.Frame + alpha) / Core.Game.StepsPerSecond;
            float t = (float)clock;
            foreach (MitoProjector p in mitos) p.Breathe(clock);
            for (int i = 0; i < organelles.Count; i++)
            {
                if (organelleKinds[i] == Kind.Ribosome) organelles[i].transform.localScale = Vector3.one * (0.4f + 0.04f * Mathf.Sin(t * 2f + i));
            }
            for (int i = 0; i < viruses.Count; i++) viruses[i].transform.localRotation = Quaternion.Euler(45f, t * 15f + i * 30f, 45f);
        }
    }
}
