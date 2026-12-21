using System;
using System.Collections.Generic;
using System.IO;
using Cytocoon.Core;
using Cytocoon.Look;
using UnityEngine;

namespace Cytocoon.Game
{
    /// <summary>
    /// The cytoskeleton of job 067: the tracks as braided ochre-and-cream tubes with an ink outline on small knotted
    /// feet, the ghost track while the player drags one, and the shipments on their way as small groups of amber
    /// glowing molecules (glucose a flat hexagon, amino acids a chain of beads, ATP a star), carried by a rose
    /// two-footed motor protein on a track hop and wobbling along a drift hop. The look comes from
    /// <c>data/tracks.txt</c> (<see cref="TracksData"/>); when it cannot load, one warning is logged and tracks are
    /// plain lines and molecules plain dots. Track meshes are made only when the track set changes; molecule groups
    /// and motors come from a pool made up front, so a rendered frame instantiates nothing. View only.
    /// </summary>
    public sealed class CytoskeletonView
    {
        static readonly Color Ochre = Hex(0xD6A24C), Cream = Hex(0xF1E4D6), Amber = Hex(0xFFAA3C), Rose = Hex(0xD682A0), Ink = Hex(0x1A1012);

        /// <summary>Groups made up front: more than the shipments a full cell has on their way at once.</summary>
        const int PoolStart = 64;
        /// <summary>Molecules per group.</summary>
        const int PerGroup = 3;
        /// <summary>The tube's axis lies this far above the floor (the feet hold it up).</summary>
        const float Lift = 0.1f;
        /// <summary>Dashes of the ghost track.</summary>
        const int Dashes = 24;

        static Color Hex(int rgb) { return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255); }

        readonly Transform root;
        readonly Func<Color, Material> mat;
        readonly float floor;
        readonly TracksData data;
        readonly bool plain;
        readonly Material glow, ghost, ghostHatched, hover;
        readonly Mesh hexagon, beads, star, dot;
        readonly List<GameObject> trackObjects = new List<GameObject>();
        readonly List<Renderer> trackTubes = new List<Renderer>();
        readonly List<Track> drawnTracks = new List<Track>();
        readonly List<Group> pool = new List<Group>();
        readonly GameObject[] dashes = new GameObject[Dashes];
        long trackKey = -1;
        /// <summary>Per drawn track: whether its rim shows the hover colour now.</summary>
        readonly List<bool> trackHovered = new List<bool>();

        /// <summary>One pooled shipment: its molecules and the motor that carries them on a track.</summary>
        sealed class Group
        {
            public GameObject Root, Motor;
            public MeshFilter[] Molecules;
        }

        public TracksData Data { get { return data; } }

        /// <summary>
        /// The cytoskeleton of one cell under root. The first cell's loads tracks.txt (one warning when it cannot) and
        /// makes the materials and molecule meshes; every other cell of the colony shares them (job 068), so a colony
        /// warns once and its molecules draw with one material.
        /// </summary>
        public CytoskeletonView(Transform root, Func<Color, Material> mat, float floor, CytoskeletonView shared = null)
        {
            this.root = root;
            this.mat = mat;
            this.floor = floor;
            if (shared != null)
            {
                data = shared.data;
                plain = shared.plain;
                glow = shared.glow;
                ghost = shared.ghost;
                ghostHatched = shared.ghostHatched;
                hover = shared.hover;
                hexagon = shared.hexagon;
                star = shared.star;
                dot = shared.dot;
                beads = shared.beads;
            }
            else
            {
                try
                {
                    data = TracksData.Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "data", TracksData.File)));
                }
                catch (Exception e)
                {
                    Debug.LogWarning("Cytocoon: " + TracksData.File + " could not load (" + e.Message + "); tracks are plain lines and molecules plain dots");
                    data = TracksData.Fallback();
                    plain = true;
                }
                glow = Shaded("Glow", Amber);
                if (glow.HasProperty("_Glow")) glow.SetFloat("_Glow", data.Glow);
                ghost = NewGhost(false);
                ghostHatched = NewGhost(true);
                hover = mat(Cream);
                hexagon = Prism(6, 0.07f, 0.025f, 0f);
                star = Prism(10, 0.07f, 0.02f, 0.45f);
                dot = Prism(8, 0.04f, 0.04f, 0f);
                beads = Beads();
            }
            for (int i = 0; i < PoolStart; i++) pool.Add(NewGroup());
            for (int i = 0; i < Dashes; i++)
            {
                var d = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Kill(d.GetComponent<Collider>());
                d.name = "ghost track dash";
                d.transform.SetParent(root, false);
                d.GetComponent<Renderer>().sharedMaterial = ghost;
                d.SetActive(false);
                dashes[i] = d;
            }
        }

        static void Kill(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }

        /// <summary>A material on the shader of the art folder's Resources (Ghost, Glow), or a plain one when it is missing.</summary>
        Material Shaded(string shader, Color c)
        {
            Shader s = Resources.Load<Shader>(shader);
            if (s == null) return mat(c);
            var m = new Material(s) { color = c };
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            return m;
        }

        /// <summary>The ghost material (ghostAlpha, fresnel rim); hatched and dim for a refused spot. Shared by the colony.</summary>
        public Material Ghost(bool hatched) { return hatched ? ghostHatched : ghost; }

        /// <summary>The amber glowing material of the molecules.</summary>
        public Material Glow { get { return glow; } }

        Material NewGhost(bool hatched)
        {
            Color cream = Cream;
            cream.a = data.GhostAlpha * (hatched ? 0.6f : 1f);
            Material m = Shaded("Ghost", hatched ? cream * 0.6f : cream);
            if (m.HasProperty("_Alpha")) m.SetFloat("_Alpha", data.GhostAlpha * (hatched ? 0.6f : 1f));
            if (m.HasProperty("_Hatch")) m.SetFloat("_Hatch", hatched ? 1f : 0f);
            return m;
        }

        Vector3 At(float x, float y, float up) { return new Vector3(x / RuleSpace.UnitsPerWorld, floor + up, y / RuleSpace.UnitsPerWorld); }

        // ---- meshes, built once or when the track set changes

        /// <summary>A flat prism of n corners (radius r, half height h); inner > 0 makes every second corner that share of r (a star).</summary>
        static Mesh Prism(int n, float r, float h, float inner)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            v.Add(new Vector3(0, h, 0));
            v.Add(new Vector3(0, -h, 0));
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n, rr = inner > 0f && i % 2 == 1 ? r * inner : r;
                v.Add(new Vector3(Mathf.Cos(a) * rr, h, Mathf.Sin(a) * rr));
                v.Add(new Vector3(Mathf.Cos(a) * rr, -h, Mathf.Sin(a) * rr));
            }
            for (int i = 0; i < n; i++)
            {
                int a = 2 + 2 * i, b = 2 + 2 * ((i + 1) % n);
                t.Add(0); t.Add(b); t.Add(a);
                t.Add(1); t.Add(a + 1); t.Add(b + 1);
                t.Add(a); t.Add(b); t.Add(a + 1);
                t.Add(b); t.Add(b + 1); t.Add(a + 1);
            }
            var m = new Mesh { name = "molecule" };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Three beads in a short chain: the amino acid shape.</summary>
        static Mesh Beads()
        {
            Mesh one = Prism(8, 0.035f, 0.03f, 0f);
            var parts = new CombineInstance[3];
            for (int i = 0; i < 3; i++) parts[i] = new CombineInstance { mesh = one, transform = Matrix4x4.Translate(new Vector3((i - 1) * 0.06f, 0f, (i % 2) * 0.02f)) };
            var m = new Mesh { name = "amino beads" };
            m.CombineMeshes(parts, true, true);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Adds a tube of the given radius along points p to v and t; inward turns the faces inside out (the ink outline).</summary>
        static void Tube(List<Vector3> p, float radius, int sides, bool inward, List<Vector3> v, List<int> t)
        {
            int start = v.Count;
            for (int i = 0; i < p.Count; i++)
            {
                Vector3 along = (i + 1 < p.Count ? p[i + 1] - p[i] : p[i] - p[i - 1]).normalized;
                Vector3 side = Vector3.Cross(along, Vector3.up);
                if (side.sqrMagnitude < 1e-6f) side = Vector3.right;
                side.Normalize();
                Vector3 up = Vector3.Cross(side, along);
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    v.Add(p[i] + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius);
                }
            }
            for (int i = 0; i + 1 < p.Count; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a = start + i * sides + s, b = start + i * sides + (s + 1) % sides, c = a + sides, d = b + sides;
                    if (inward) { t.Add(a); t.Add(b); t.Add(c); t.Add(b); t.Add(d); t.Add(c); }
                    else { t.Add(a); t.Add(c); t.Add(b); t.Add(b); t.Add(c); t.Add(d); }
                }
        }

        /// <summary>The braided tube between two floor points: strands twisting round the axis in two sub-meshes (ochre, cream), and the ink outline.</summary>
        Mesh Braid(Vector3 a, Vector3 b)
        {
            float len = Vector3.Distance(a, b);
            int segments = Math.Max(2, Mathf.CeilToInt(len * 24f));
            Vector3 along = (b - a).normalized, side = Vector3.Cross(along, Vector3.up).normalized, up = Vector3.Cross(side, along);
            var v = new List<Vector3>();
            var ochre = new List<int>();
            var cream = new List<int>();
            var ink = new List<int>();
            int strands = plain ? 1 : data.Strands;
            float r = data.TubeRadius, strandR = plain ? r * 0.5f : r * 0.5f, swing = plain ? 0f : r * 0.55f;
            for (int s = 0; s < strands; s++)
            {
                var pts = new List<Vector3>();
                for (int i = 0; i <= segments; i++)
                {
                    float f = (float)i / segments;
                    float ang = Mathf.PI * 2f * (data.TwistPerUnit * len * f + (float)s / strands);
                    pts.Add(Vector3.Lerp(a, b, f) + (side * Mathf.Cos(ang) + up * Mathf.Sin(ang)) * swing);
                }
                Tube(pts, strandR, 6, false, v, s % 2 == 0 ? ochre : cream);
            }
            if (!plain)
            {
                var axis = new List<Vector3> { a, Vector3.Lerp(a, b, 0.5f), b };
                Tube(axis, r * 1.3f, 8, true, v, ink);
            }
            var m = new Mesh { name = "track" };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.subMeshCount = 3;
            m.SetTriangles(ochre, 0);
            m.SetTriangles(cream, 1);
            m.SetTriangles(ink, 2);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        Group NewGroup()
        {
            var g = new Group { Root = new GameObject("shipment"), Molecules = new MeshFilter[PerGroup] };
            g.Root.transform.SetParent(root, false);
            for (int i = 0; i < PerGroup; i++)
            {
                var m = new GameObject("molecule");
                m.transform.SetParent(g.Root.transform, false);
                float a = i * Mathf.PI * 2f / PerGroup;
                m.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.06f, 0.02f * i, Mathf.Sin(a) * 0.06f);
                m.transform.localRotation = Quaternion.Euler(0f, i * 40f, 0f);
                g.Molecules[i] = m.AddComponent<MeshFilter>();
                m.AddComponent<MeshRenderer>().sharedMaterial = glow;
            }
            // the motor protein: a rose body under the cargo on two feet
            g.Motor = new GameObject("motor");
            g.Motor.transform.SetParent(g.Root.transform, false);
            var body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Kill(body.GetComponent<Collider>());
            body.transform.SetParent(g.Motor.transform, false);
            body.transform.localPosition = new Vector3(0f, -0.06f, 0f);
            body.transform.localScale = new Vector3(0.09f, 0.07f, 0.09f);
            body.GetComponent<Renderer>().sharedMaterial = mat(Rose);
            for (int f = 0; f < 2; f++)
            {
                var foot = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Kill(foot.GetComponent<Collider>());
                foot.name = "foot";
                foot.transform.SetParent(g.Motor.transform, false);
                foot.transform.localPosition = new Vector3(f == 0 ? -0.035f : 0.035f, -0.11f, 0f);
                foot.transform.localScale = new Vector3(0.025f, 0.035f, 0.025f);
                foot.GetComponent<Renderer>().sharedMaterial = mat(Rose);
            }
            g.Root.SetActive(false);
            return g;
        }

        /// <summary>The mesh of a molecule: hexagon, beads or star (a dot when tracks.txt could not load).</summary>
        public Mesh ShapeOf(Molecule m)
        {
            if (plain) return dot;
            switch (m)
            {
                case Molecule.Glucose: return hexagon;
                case Molecule.Amino: return beads;
                default: return star;
            }
        }

        // ---- drawing

        /// <summary>Remakes the track meshes when the track set changed; gives the hovered track the hover rim.</summary>
        public void DrawTracks(Observation v, bool hovered, Track hoverTrack)
        {
            // A cheap order-sensitive key of the track set: no garbage per frame (ids are below 65536).
            long k = 17;
            foreach (Track t in v.TrackList()) k = unchecked(k * 1000003L + ((long)t.A << 16 | (long)t.B));
            if (k != trackKey)
            {
                trackKey = k;
                foreach (GameObject go in trackObjects)
                {
                    Kill(go.GetComponent<MeshFilter>().sharedMesh);   // each braid is its own mesh
                    Kill(go);
                }
                trackObjects.Clear();
                trackTubes.Clear();
                drawnTracks.Clear();
                trackHovered.Clear();
                Material[] tube = { mat(Ochre), mat(Cream), mat(Ink) };
                foreach (Track t in v.TrackList())
                {
                    Organelle oa, ob;
                    if (!v.Find(t.A, out oa) || !v.Find(t.B, out ob)) continue;
                    Vector3 a = At(oa.X, oa.Y, Lift), b = At(ob.X, ob.Y, Lift);
                    var go = new GameObject("track " + t.A + "-" + t.B);
                    go.transform.SetParent(root, false);
                    go.AddComponent<MeshFilter>().sharedMesh = Braid(a, b);
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterials = tube;
                    trackObjects.Add(go);
                    trackTubes.Add(r);
                    drawnTracks.Add(t);
                    trackHovered.Add(false);
                    if (plain) continue;
                    // knotted feet at even spacing between the two ends
                    float len = Vector3.Distance(a, b);
                    int feet = Math.Max(1, Mathf.FloorToInt(len / data.FootSpacing));
                    for (int i = 1; i <= feet; i++)
                    {
                        float f = (float)i / (feet + 1);
                        var foot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        Kill(foot.GetComponent<Collider>());
                        foot.name = "foot";
                        foot.transform.SetParent(go.transform, false);
                        Vector3 p = Vector3.Lerp(a, b, f);
                        foot.transform.localPosition = new Vector3(p.x, floor + Lift / 2f, p.z);
                        foot.transform.localScale = new Vector3(data.TubeRadius * 2.2f, Lift, data.TubeRadius * 2.2f);
                        foot.GetComponent<Renderer>().sharedMaterial = mat(Ochre);
                    }
                }
            }
            for (int i = 0; i < trackTubes.Count; i++)
            {
                bool on = hovered && drawnTracks[i].Joins(hoverTrack.A, hoverTrack.B);
                if (on == trackHovered[i]) continue;   // materials change only when the hover does
                trackHovered[i] = on;
                trackTubes[i].sharedMaterials = new[] { mat(Ochre), mat(Cream), on ? hover : mat(Ink) };
            }
        }

        /// <summary>The dashed ghost track from rule point a to rule point b, or none.</summary>
        public void DrawGhostTrack(bool show, float ax, float ay, float bx, float by)
        {
            Vector3 a = At(ax, ay, Lift), b = At(bx, by, Lift);
            float len = Vector3.Distance(a, b);
            for (int i = 0; i < Dashes; i++)
            {
                bool on = show && len > 0.01f;
                dashes[i].SetActive(on);
                if (!on) continue;
                float f0 = (i + 0.2f) / Dashes, f1 = (i + 0.7f) / Dashes;
                Vector3 p = Vector3.Lerp(a, b, (f0 + f1) / 2f);
                dashes[i].transform.localPosition = p;
                dashes[i].transform.localRotation = Quaternion.LookRotation(b - a, Vector3.up);
                dashes[i].transform.localScale = new Vector3(data.TubeRadius * 2f, data.TubeRadius * 2f, len * (f1 - f0));
            }
        }

        /// <summary>Moves the pooled groups onto the shipments on their way, interpolating within the step.</summary>
        public void DrawShipments(Observation v, double alpha, double clock)
        {
            int n = 0;
            foreach (Shipment s in v.ShipmentList())
            {
                if (n == pool.Count) break;   // the pool never grows during a frame: more shipments than it holds are not drawn
                Group g = pool[n++];
                double share = Math.Min(1.0, (s.Done + alpha) / Math.Max(1, s.Steps));
                double x, y;
                bool onTrack;
                ShipmentPath.Position(s.Route, share, s.Id, clock, data.DriftWobble, out x, out y, out onTrack);
                // arrival: a soft fade into the machine over the last tenth of the trip
                float size = share > 0.9 ? (float)((1.0 - share) / 0.1) : 1f;
                g.Root.transform.localPosition = At((float)x, (float)y, Lift + data.TubeRadius + 0.12f);
                g.Root.transform.localScale = Vector3.one * Mathf.Max(0.05f, size);
                Mesh shape = ShapeOf(s.Molecule);
                foreach (MeshFilter f in g.Molecules) if (f.sharedMesh != shape) f.sharedMesh = shape;
                if (g.Motor.activeSelf != (onTrack && !plain)) g.Motor.SetActive(onTrack && !plain);
                if (!g.Root.activeSelf) g.Root.SetActive(true);
            }
            for (int i = n; i < pool.Count; i++) if (pool[i].Root.activeSelf) pool[i].Root.SetActive(false);
        }
    }
}
