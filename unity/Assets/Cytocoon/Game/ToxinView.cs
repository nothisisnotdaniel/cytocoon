using System;
using System.Collections.Generic;
using System.IO;
using Cytocoon.Core;
using Cytocoon.Look;
using UnityEngine;

namespace Cytocoon.Game
{
    /// <summary>
    /// What toxins look like in one cell (job 070): the green-grey haze ring outside the wall (thickening while a spell
    /// is coming, full while it seeps, fading over hazeSeconds after), the pale grey-green crystal shards inside (one
    /// per toxinsPerShard toxins, up to shardMax, their spots from <see cref="ToxinShards"/>), the grey veil over
    /// slowed mitochondria, ERs and ribosomes (dimMax at toxinSlowMax), and above each working peroxisome its steam
    /// puffs (up to steamMax) with the nearest shard drifting into it. The haze uses the Haze shader of the art folder
    /// (<see cref="HazeShader"/>), or the ghost look in the haze colour when it is missing. Its look comes from
    /// <c>data/toxins.txt</c> (<see cref="ToxinsData"/>; one warning and the start values when it cannot load). Objects
    /// are pooled: shards and puffs are made once, veils and puffs when the organelles change, never per frame. Every
    /// motion comes from the fixed-step clock. View only: it never changes the game state.
    /// </summary>
    public sealed class ToxinView
    {
        static readonly Color HazeColour = Hex(0x6F7A5E), ShardColour = Hex(0xA9B8A0), Grey = Hex(0x7C7480), Steam = Hex(0xE9E4DA);
        /// <summary>How far the haze reaches beyond the wall, world units, and how often its noise repeats around the ring.</summary>
        const float HazeWidth = 1.3f, HazeRepeats = 6f;
        /// <summary>A shard's size, and its height above the floor.</summary>
        const float ShardScale = 0.16f, ShardLift = 0.18f;
        /// <summary>The seconds one shard takes to drift into a working peroxisome; the veil's radius over a machine.</summary>
        const float Swallow = 1.6f, VeilRadius = 0.55f;

        static ToxinsData data;
        static bool warned;
        static Mesh shardMesh, crystalMesh;
        static readonly Dictionary<float, Mesh> rings = new Dictionary<float, Mesh>();

        readonly Transform inside;
        readonly float inner, outer, floor;
        readonly GameObject haze;
        readonly Material hazeMaterial, veilMaterial, steamMaterial;
        readonly bool hazeShaded;
        readonly GameObject[] shards;
        readonly List<GameObject> veils = new List<GameObject>();
        readonly List<Vector3> peroxisomes = new List<Vector3>();
        readonly List<int> peroxisomeIds = new List<int>();
        readonly List<GameObject> puffs = new List<GameObject>();
        readonly List<MitoProjector> mitos = new List<MitoProjector>();
        double lastSeeping = double.NaN;
        float shownAlpha = -1f, shownVeil = -1f;

        static Color Hex(int rgb) { return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255); }

        /// <summary>toxins.txt, or its start values after one warning.</summary>
        public static ToxinsData Data
        {
            get
            {
                if (data != null) return data;
                try
                {
                    string path = Path.Combine(Application.streamingAssetsPath, "data", ToxinsData.File);
                    // the size cap comes before the read: a file over MaxBytes is never read whole
                    if (new FileInfo(path).Length > ToxinsData.MaxBytes) throw new FormatException(ToxinsData.File + " is longer than " + ToxinsData.MaxBytes + " bytes");
                    data = ToxinsData.Parse(File.ReadAllText(path));
                }
                catch (Exception e)
                {
                    if (!warned) Debug.LogWarning("Cytocoon: " + ToxinsData.File + " could not load (" + e.Message + "); toxins use their start values");
                    warned = true;
                    data = ToxinsData.Fallback();
                }
                return data;
            }
        }

        /// <summary>
        /// The toxin look of one cell: the haze under body (outside the wall: inner is the wall's outer radius), the
        /// shards and the rest under inside (the cell's floor: shards come in at shardOuter and drift in to shardInner,
        /// the nucleus's edge). mat gives a plain material of a colour; ghost is the shared ghost material the veils, puffs and the
        /// haze fallback copy.
        /// </summary>
        public ToxinView(Transform body, Transform inside, Func<Color, Material> mat, Material ghost, float wallOuter, float shardInner, float shardOuter, float floorTop)
        {
            this.inside = inside;
            inner = shardInner;
            outer = Math.Max(inner + 0.5f, shardOuter);
            floor = floorTop;
            ToxinsData d = Data;
            Shader s = Resources.Load<Shader>(HazeShader.Resource);
            hazeShaded = s != null;
            hazeMaterial = hazeShaded ? new Material(s) { name = "toxin haze" } : new Material(ghost) { name = "toxin haze (ghost)" };
            hazeMaterial.SetColor(HazeShader.Color, HazeColour);
            haze = new GameObject("toxin haze");
            haze.transform.SetParent(body, false);
            haze.transform.localPosition = new Vector3(0f, floorTop + 0.04f, 0f);
            haze.AddComponent<MeshFilter>().sharedMesh = Ring(wallOuter * 0.97f);
            haze.AddComponent<MeshRenderer>().sharedMaterial = hazeMaterial;
            haze.SetActive(false);

            veilMaterial = new Material(ghost) { name = "toxin veil" };
            veilMaterial.SetColor("_Color", Grey);
            steamMaterial = new Material(ghost) { name = "peroxisome steam" };
            steamMaterial.SetColor("_Color", Steam);
            if (steamMaterial.HasProperty("_Alpha")) steamMaterial.SetFloat("_Alpha", 0.5f);

            Material shard = mat(ShardColour);
            shards = new GameObject[d.ShardMax];
            for (int i = 0; i < shards.Length; i++)
            {
                var go = new GameObject("toxin shard " + i);
                go.transform.SetParent(inside, false);
                go.transform.localScale = Vector3.one * ShardScale;
                go.AddComponent<MeshFilter>().sharedMesh = ShardMesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = shard;
                go.SetActive(false);
                shards[i] = go;
            }
        }

        /// <summary>The peroxisome's faceted crystal core, shared: an octahedron with flat facets.</summary>
        public static Mesh CrystalMesh
        {
            get
            {
                if (crystalMesh == null) crystalMesh = Faceted("peroxisome crystal", new[]
                {
                    new Vector3(0f, 1f, 0f), new Vector3(0f, -1f, 0f),
                    new Vector3(0.62f, 0f, 0f), new Vector3(0f, 0f, 0.62f), new Vector3(-0.62f, 0f, 0f), new Vector3(0f, 0f, -0.62f),
                }, new[] { 0, 3, 2, 0, 4, 3, 0, 5, 4, 0, 2, 5, 1, 2, 3, 1, 3, 4, 1, 4, 5, 1, 5, 2 });
                return crystalMesh;
            }
        }

        /// <summary>The toxin shard, shared: a jagged, leaning bipyramid with uneven corners, matte and flat-faceted.</summary>
        static Mesh ShardMesh
        {
            get
            {
                if (shardMesh != null) return shardMesh;
                float[] reach = { 0.55f, 0.3f, 0.62f, 0.25f, 0.48f };
                var v = new List<Vector3> { new Vector3(0.25f, 1.1f, 0.1f), new Vector3(-0.15f, -0.7f, -0.05f) };
                for (int i = 0; i < reach.Length; i++)
                {
                    float a = i * Mathf.PI * 2f / reach.Length;
                    v.Add(new Vector3(Mathf.Cos(a) * reach[i], (i % 2) * 0.15f, Mathf.Sin(a) * reach[i] * 0.6f));
                }
                var t = new List<int>();
                for (int i = 0; i < reach.Length; i++)
                {
                    int a = 2 + i, b = 2 + (i + 1) % reach.Length;
                    t.AddRange(new[] { 0, b, a, 1, a, b });
                }
                shardMesh = Faceted("toxin shard", v.ToArray(), t.ToArray());
                return shardMesh;
            }
        }

        /// <summary>A mesh with one normal per facet: each triangle gets its own three corners.</summary>
        static Mesh Faceted(string name, Vector3[] corners, int[] triangles)
        {
            var v = new Vector3[triangles.Length];
            var t = new int[triangles.Length];
            for (int i = 0; i < triangles.Length; i++)
            {
                v[i] = corners[triangles[i]];
                t[i] = i;
            }
            var m = new Mesh { name = name, vertices = v, triangles = t };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>The flat haze ring from radius r outward by HazeWidth: uv.x around (HazeRepeats times), uv.y 0 at the wall to 1 outside.</summary>
        static Mesh Ring(float r)
        {
            Mesh m;
            if (rings.TryGetValue(r, out m) && m != null) return m;
            const int n = 96;
            var v = new Vector3[(n + 1) * 2];
            var uv = new Vector2[v.Length];
            var t = new int[n * 6];
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n, c = Mathf.Cos(a), s = Mathf.Sin(a);
                v[i * 2] = new Vector3(c * r, 0f, s * r);
                v[i * 2 + 1] = new Vector3(c * (r + HazeWidth), 0f, s * (r + HazeWidth));
                uv[i * 2] = new Vector2(i * HazeRepeats / n, 0f);
                uv[i * 2 + 1] = new Vector2(i * HazeRepeats / n, 1f);
                if (i == n) continue;
                int k = i * 6, b = i * 2;
                t[k] = b; t[k + 1] = b + 1; t[k + 2] = b + 2;
                t[k + 3] = b + 2; t[k + 4] = b + 1; t[k + 5] = b + 3;
            }
            m = new Mesh { name = "toxin haze ring", vertices = v, uv = uv, triangles = t };
            m.RecalculateNormals();
            m.RecalculateBounds();
            rings[r] = m;
            return m;
        }

        /// <summary>
        /// Called when the cell's organelles were made anew: a veil over every built mitochondrion, ER and ribosome, and
        /// the steam puffs of every built peroxisome; projectors are the cell's painted mitochondria, whose glow fades
        /// with the dimming.
        /// </summary>
        public void Organelles(Observation v, IEnumerable<MitoProjector> projectors)
        {
            foreach (GameObject g in veils) Kill(g);
            foreach (GameObject g in puffs) Kill(g);
            veils.Clear();
            puffs.Clear();
            peroxisomes.Clear();
            peroxisomeIds.Clear();
            mitos.Clear();
            mitos.AddRange(projectors);
            int steam = Data.SteamMax;
            foreach (Organelle o in v.OrganelleList())
            {
                if (!o.Built) continue;
                Vec3 spot = RuleSpace.World(o.X, o.Y, floor);
                if (o.Kind == Kind.Mitochondrion || o.Kind == Kind.Er || o.Kind == Kind.Ribosome)
                {
                    var veil = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Kill(veil.GetComponent<Collider>());
                    veil.name = "toxin veil " + o.Id;
                    veil.transform.SetParent(inside, false);
                    veil.transform.localPosition = new Vector3(spot.X, floor + 0.3f, spot.Z);
                    veil.transform.localScale = new Vector3(VeilRadius * 2f, 0.7f, VeilRadius * 2f);
                    veil.GetComponent<Renderer>().sharedMaterial = veilMaterial;
                    veil.SetActive(false);
                    veils.Add(veil);
                }
                if (o.Kind != Kind.Peroxisome) continue;
                peroxisomes.Add(new Vector3(spot.X, floor, spot.Z));
                peroxisomeIds.Add(o.Id);
                for (int p = 0; p < steam; p++)
                {
                    var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Kill(puff.GetComponent<Collider>());
                    puff.name = "peroxisome steam " + o.Id + "." + p;
                    puff.transform.SetParent(inside, false);
                    puff.GetComponent<Renderer>().sharedMaterial = steamMaterial;
                    puff.SetActive(false);
                    puffs.Add(puff);
                }
            }
            shownVeil = -1f;
        }

        /// <summary>Draws the haze, the shards, the veils and the steam for the cell's observation at clock (seconds of the fixed-step clock).</summary>
        public void Draw(Observation v, double clock)
        {
            ToxinsData d = Data;
            DrawHaze(v, clock, d);
            float dim = ToxinShards.Dim(v.Slow, v.ToxinSlowMax, d.DimMax);
            if (dim != shownVeil)
            {
                shownVeil = dim;
                if (veilMaterial.HasProperty("_Alpha")) veilMaterial.SetFloat("_Alpha", dim);
                foreach (GameObject g in veils) if (g.activeSelf != dim > 0f) g.SetActive(dim > 0f);
            }
            foreach (MitoProjector p in mitos) p.Dim = dim;
            int count = ToxinShards.Count(v.Toxins, d.ToxinsPerShard, d.ShardMax);
            for (int i = 0; i < shards.Length; i++)
            {
                bool on = i < count;
                if (shards[i].activeSelf != on) shards[i].SetActive(on);
                if (!on) continue;
                Vec3 p = ToxinShards.Spot(i, v.Number, clock, d.ShardDrift, inner, outer);
                shards[i].transform.localPosition = new Vector3(p.X, floor + ShardLift, p.Z);
                shards[i].transform.localRotation = Quaternion.Euler(18f, ToxinShards.Spin(i, clock), 24f);
                shards[i].transform.localScale = Vector3.one * ShardScale;
            }
            DrawPeroxisomes(v, clock, d, count);
        }

        /// <summary>The haze ring: its thickness from the spell's phase, fading for hazeSeconds after a spell ends.</summary>
        void DrawHaze(Observation v, double clock, ToxinsData d)
        {
            if (v.ToxinPhase == ToxinPhase.Seeping) lastSeeping = clock;
            else if (v.ToxinPhase == ToxinPhase.Coming || clock < lastSeeping) lastSeeping = double.NaN;
            double since = double.IsNaN(lastSeeping) ? -1.0 : clock - lastSeeping;
            float level = ToxinShards.Haze(v.ToxinPhase, v.ToxinPhaseLeft, v.ToxinWarnFrames, since, d.HazeSeconds);
            bool on = level > 0f;
            if (haze.activeSelf != on) haze.SetActive(on);
            if (!on) return;
            float alpha = level * d.HazeAlpha;
            if (alpha != shownAlpha)
            {
                shownAlpha = alpha;
                if (hazeMaterial.HasProperty(HazeShader.Alpha)) hazeMaterial.SetFloat(HazeShader.Alpha, alpha);
            }
            if (hazeShaded) hazeMaterial.SetFloat(HazeShader.Clock, (float)clock);
        }

        /// <summary>The steam of each peroxisome that worked in the last step, and the nearest shard drifting into it.</summary>
        void DrawPeroxisomes(Observation v, double clock, ToxinsData d, int shardCount)
        {
            int steam = d.SteamMax;
            for (int k = 0; k < peroxisomes.Count; k++)
            {
                Organelle o;
                bool working = v.Find(peroxisomeIds[k], out o) && o.Broken > 0;
                Vector3 at = peroxisomes[k];
                for (int p = 0; p < steam; p++)
                {
                    GameObject puff = puffs[k * steam + p];
                    if (puff.activeSelf != working) puff.SetActive(working);
                    if (!working) continue;
                    // each puff rises from the sac, grows and sways, one after the other: about 0.6 rises per second
                    float rise = Frac(clock * 0.6 + (double)p / steam + k * 0.37);
                    float sway = Mathf.Sin((float)clock * 1.3f + p * 2.1f) * 0.08f;
                    puff.transform.localPosition = at + new Vector3(sway, 0.45f + rise * 0.9f, sway * 0.5f);
                    puff.transform.localScale = Vector3.one * (p % 3 == 0 ? 0.05f : 0.09f + 0.14f * rise);
                }
                if (!working || shardCount == 0) continue;
                // the nearest shard drifts into the sac and shrinks, then comes in again at the wall
                int nearest = 0;
                float best = float.MaxValue;
                for (int i = 0; i < shardCount; i++)
                {
                    float dist = (shards[i].transform.localPosition - at).sqrMagnitude;
                    if (dist < best) { best = dist; nearest = i; }
                }
                float done = Frac(clock / Swallow + k * 0.5);
                Transform s = shards[nearest].transform;
                s.localPosition = Vector3.Lerp(s.localPosition, at + new Vector3(0f, ShardLift, 0f), done);
                s.localScale = Vector3.one * ShardScale * (1f - done);
            }
        }

        static float Frac(double x) { return (float)(x - Math.Floor(x)); }

        static void Kill(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }

        /// <summary>Frees the materials this cell made (the meshes are shared and stay).</summary>
        public void Free()
        {
            Kill(hazeMaterial);
            Kill(veilMaterial);
            Kill(steamMaterial);
        }
    }
}
