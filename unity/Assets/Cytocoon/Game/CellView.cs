using System.Collections.Generic;
using Cytocoon.Core;
using UnityEngine;

namespace Cytocoon.Game
{
    /// <summary>
    /// Draws what the player sees (an <see cref="Observation"/>) as simple 3D shapes under the fixed isometric
    /// camera: a ring of membrane beads, the nucleus, one shape per organelle, viruses as dark cubes and finished
    /// divisions as small daughter cells. Placeholder look from the adapter job in the ART.md palette; the art
    /// jobs replace it. Floats live only here; it never changes the game state.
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
        string organelleKey = "", virusKey = "";
        int daughterCount = -1;

        static Color Hex(int rgb) { return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255); }

        public CellView(Transform parent)
        {
            Root = new GameObject("CellView");
            Root.transform.SetParent(parent, false);
            var probe = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            baseMaterial = probe.GetComponent<Renderer>().sharedMaterial;
            Object.Destroy(probe);
            var floor = Shape(PrimitiveType.Cylinder, Floor, Vector3.zero, new Vector3(CellRadius * 2f, 0.05f, CellRadius * 2f));
            floor.name = "Cytoplasm";
            for (int i = 0; i < 56; i++)
            {
                float a = i * Mathf.PI * 2f / 56;
                var bead = Shape(PrimitiveType.Sphere, Membrane, new Vector3(Mathf.Cos(a), 0.25f, Mathf.Sin(a)) * CellRadius, Vector3.one * 0.55f);
                bead.name = "Membrane";
            }
            Shape(PrimitiveType.Sphere, Rose, new Vector3(0, 0.6f, 0), new Vector3(1.8f, 1.2f, 1.8f)).name = "Nucleus";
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
            Object.Destroy(go.GetComponent<Collider>());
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
                foreach (var go in organelles) Object.Destroy(go);
                organelles.Clear();
                organelleKinds.Clear();
                int slot = 0, ring = 0;
                foreach (Organelle o in list)
                {
                    GameObject go;
                    switch (o.Kind)
                    {
                        case Kind.Transporter:
                        {
                            float a = ring++ * 0.9f + 0.3f;
                            go = Shape(PrimitiveType.Cylinder, Plum, new Vector3(Mathf.Cos(a), 0.3f, Mathf.Sin(a)) * CellRadius, new Vector3(0.45f, 0.5f, 0.45f));
                            break;
                        }
                        case Kind.Mitochondrion: go = Shape(PrimitiveType.Capsule, Ochre, Slot(slot++), new Vector3(0.6f, 0.7f, 0.6f)); break;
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
                foreach (var go in viruses) Object.Destroy(go);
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
                foreach (var go in daughters) Object.Destroy(go);
                daughters.Clear();
                for (int i = 0; i < v.Divisions; i++)
                {
                    float a = 2.2f + i * 0.75f;
                    daughters.Add(Shape(PrimitiveType.Sphere, Membrane, new Vector3(Mathf.Cos(a), 0.2f, Mathf.Sin(a)) * (CellRadius + 1.6f), new Vector3(1.6f, 0.7f, 1.6f)));
                }
            }
            // Cosmetic motion from the fixed-step clock (never from wall time), interpolated within a step.
            float t = (float)((v.Frame + alpha) / Core.Game.StepsPerSecond);
            for (int i = 0; i < organelles.Count; i++)
            {
                if (organelleKinds[i] == Kind.Mitochondrion) organelles[i].transform.localRotation = Quaternion.Euler(90f, t * 20f + i * 40f, 0f);
                else if (organelleKinds[i] == Kind.Ribosome) organelles[i].transform.localScale = Vector3.one * (0.4f + 0.04f * Mathf.Sin(t * 2f + i));
            }
            for (int i = 0; i < viruses.Count; i++) viruses[i].transform.localRotation = Quaternion.Euler(45f, t * 15f + i * 30f, 45f);
        }
    }
}
