using System;
using System.IO;
using Cytocoon.Core;
using Cytocoon.Look;
using UnityEngine;

namespace Cytocoon.Game
{
    /// <summary>
    /// The painted ribosome, vacuole and lysosome (job 071): for each kind its look data (`data/ribosome.txt`,
    /// `vacuole.txt`, `lysosome.txt`), its lathe proxy mesh, the bled copy of its painting
    /// (<c>Resources/ribosome-iso-v1</c>, <c>vacuole-iso-v1</c>, <c>lysosome-iso-v1</c>) and one body material of the
    /// shader <c>Cytocoon/MitoPainted</c> with its glow off, set up as for the ER. They are made once per kind and per
    /// process, the first time a cell view asks. When a kind's data, painting or the shader cannot be used,
    /// <see cref="Load"/> logs one warning per process and kind and returns null, and the cell view draws that kind's
    /// old sphere, so play never depends on the look. Each kind's fallback is independent of the others. Nothing here
    /// reads a clock: the ribosome's swell is set by the cell view from the fixed-step clock (<see cref="LatheLook.Pulse"/>).
    /// </summary>
    public static class PaintedLathe
    {
        sealed class Look
        {
            public bool Tried, Warned;
            public LatheModel Model;
            public Mesh Mesh;
            public Material Body;
            public Texture2D Bled;
            public MaterialPropertyBlock Block;
        }

        static readonly Look[] looks = { new Look(), new Look(), new Look() };

        static int Slot(Kind k)
        {
            switch (k)
            {
                case Kind.Ribosome: return 0;
                case Kind.Vacuole: return 1;
                case Kind.Lysosome: return 2;
                default: return -1;
            }
        }

        /// <summary>The kind's name in the warning and its data file and painting.</summary>
        public static string Name(Kind k) { return k == Kind.Ribosome ? "ribosome" : k == Kind.Vacuole ? "vacuole" : "lysosome"; }
        public static string File(Kind k) { return LatheData.Files[Math.Max(0, Slot(k))]; }
        public static string Painting(Kind k) { return Name(k) + "-iso-v1"; }

        /// <summary>Loads the kind's shared look once; null (after one warning per kind) when its data, painting or the shader is missing or bad.</summary>
        public static LatheModel Load(Kind kind)
        {
            int slot = Slot(kind);
            if (slot < 0) return null;
            Look l = looks[slot];
            if (l.Tried && (l.Model == null || (l.Mesh != null && l.Body != null && l.Bled != null))) return l.Model;
            l.Tried = true;
            l.Model = null;
            try
            {
                string text = System.IO.File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "data", File(kind)));
                LatheData data = LatheData.Parse(text, File(kind));
                LatheModel m = LatheModel.Build(data);
                string misfit = m.Projection.Misfit();
                if (misfit != null) throw new FormatException(misfit);
                Shader shader = Resources.Load<Shader>(MitoShader.Resource);
                if (shader == null) shader = Shader.Find(MitoShader.Name);
                if (shader == null) throw new FileNotFoundException("the shader " + MitoShader.Name + " (Resources/" + MitoShader.Resource + ") is missing");
                if (!shader.isSupported) throw new InvalidOperationException("the shader " + MitoShader.Name + " is not supported on this device");
                var probe = new Material(shader);
                foreach (string property in MitoShader.All)
                    if (!probe.HasProperty(property))
                    {
                        UnityEngine.Object.DestroyImmediate(probe);
                        throw new InvalidOperationException("the shader " + MitoShader.Name + " has no property " + property);
                    }
                UnityEngine.Object.DestroyImmediate(probe);
                string name = Painting(kind);
                var painting = Resources.Load<Texture2D>(name);
                if (painting == null) throw new FileNotFoundException("the painting Resources/" + name + " is missing");
                l.Bled = PaintedMito.Bleed(painting, name, data.KeyTolerance, data.BleedPx, data.PaintW);
                Resources.UnloadAsset(painting);   // only the bled copy is drawn
                l.Mesh = BuildMesh(m, Name(kind));
                l.Body = NewMaterial(shader, data, l.Bled, Name(kind));
                l.Block = NewBlock(m.Projection);
                l.Model = m;
            }
            catch (Exception e)
            {
                l.Model = null;
                if (l.Warned) return null;
                l.Warned = true;
                Debug.LogWarning("Cytocoon: the painted " + Name(kind) + " is off, drawing the sphere instead: " + e.Message);
            }
            return l.Model;
        }

        static Mesh BuildMesh(LatheModel m, string name)
        {
            int n = m.Vertices.Count;
            var vs = new Vector3[n];
            var ns = new Vector3[n];
            var cs = new Color32[n];
            for (int i = 0; i < n; i++)
            {
                Vec3 p = m.Vertices[i], q = m.Normals[i];
                vs[i] = new Vector3(p.X, p.Y, p.Z);
                ns[i] = new Vector3(q.X, q.Y, q.Z);
                cs[i] = new Color32(0, 0, 0, 255);   // no glow anywhere
            }
            var mesh = new Mesh { name = name + " proxy" };
            mesh.vertices = vs;
            mesh.normals = ns;
            mesh.colors32 = cs;
            mesh.SetTriangles(m.Triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        static Color Hex(int rgb) { return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255); }

        static Material NewMaterial(Shader shader, LatheData d, Texture2D bled, string name)
        {
            var m = new Material(shader) { name = name + " painted" };
            Vec3 light = IsoCamera.Light;
            m.SetTexture(MitoShader.MainTex, bled);
            m.SetColor(MitoShader.KeyColor, Hex(LatheData.Background));
            m.SetFloat(MitoShader.KeyTolerance, d.KeyTolerance);
            m.SetFloat(MitoShader.Shade, d.ShadeAmount);
            m.SetVector(MitoShader.LightDir, new Vector4(light.X, light.Y, light.Z, 0f));
            m.SetColor(MitoShader.InkColor, Hex(MitoShader.Ink));
            m.SetColor(MitoShader.GlowColor, Hex(MitoShader.Amber));
            m.SetFloat(MitoShader.Glow, 0f);
            m.SetFloat(MitoShader.OutlinePx, d.OutlinePx);
            m.SetFloat(MitoShader.GlowPass, 0f);
            m.SetFloat(MitoShader.SrcBlend, (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat(MitoShader.DstBlend, (float)UnityEngine.Rendering.BlendMode.Zero);
            m.SetFloat(MitoShader.ZWrite, 1f);
            return m;
        }

        /// <summary>
        /// The projection planes as a property block, shared by every renderer of the kind: a renderer with a property
        /// block is never merged into a dynamic batch, so its object space stays the proxy's space the planes are made for.
        /// </summary>
        static MaterialPropertyBlock NewBlock(LatheProjection projection)
        {
            float[] pu, pv;
            projection.UvPlanes(out pu, out pv);
            var b = new MaterialPropertyBlock();
            b.SetVector(Shader.PropertyToID(MitoShader.PaintU), new Vector4(pu[0], pu[1], pu[2], pu[3]));
            b.SetVector(Shader.PropertyToID(MitoShader.PaintV), new Vector4(pv[0], pv[1], pv[2], pv[3]));
            b.SetFloat(Shader.PropertyToID(MitoShader.Glow), 0f);
            return b;
        }

        /// <summary>
        /// One organelle of the kind under parent, its axis at (x, z) on the floor whose top is floorTop: at
        /// (x, floorTop + lift, z), no rotation (the painting is made for the fixed camera) and scale 1 (the ribosome's
        /// swell sets its scale later). The shared mesh, material and property block; made only when the organelle list
        /// changes, it never builds the mesh, the painting or the material. Call only when <see cref="Load"/> gave a model.
        /// </summary>
        public static GameObject Create(Kind kind, Transform parent, float x, float z, float floorTop = 0f)
        {
            Look l = looks[Slot(kind)];
            var go = new GameObject();
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, floorTop + l.Model.Data.Lift, z);
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            go.AddComponent<MeshFilter>().sharedMesh = l.Mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = l.Body;
            r.SetPropertyBlock(l.Block);
            return go;
        }
    }
}
