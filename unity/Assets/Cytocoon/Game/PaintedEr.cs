using System;
using System.IO;
using Cytocoon.Look;
using UnityEngine;

namespace Cytocoon.Game
{
    /// <summary>
    /// The painted ER (job 065): the look data, the proxy mesh (terraces and chimneys), the bled copy of the painting
    /// <c>Resources/er-iso-v1</c> and one body material of the shader <c>Cytocoon/MitoPainted</c> with its glow off.
    /// They are made once, the first time a cell view asks. When the data, the painting or the shader cannot be
    /// used, <see cref="Load"/> logs one warning per process and returns null, and the cell view draws a plum stack
    /// of three flat cylinders, so play never depends on the look. Independent of the fallbacks of the other painted
    /// organelles. An ER never moves, so nothing here reads a clock.
    /// </summary>
    public static class PaintedEr
    {
        public const string Painting = "er-iso-v1";

        /// <summary>An ER stands just above the painted floor, like the mitochondria.</summary>
        public const float Lift = 0.02f;

        static bool tried, warned;
        static ErModel model;
        static Mesh mesh;
        static Material body;
        static Texture2D bled;
        static MaterialPropertyBlock block;

        /// <summary>Loads the shared look once; null (after one warning) when the data, the painting or the shader is missing or bad.</summary>
        public static ErModel Load()
        {
            if (tried && (model == null || (mesh != null && body != null && bled != null))) return model;
            tried = true;
            model = null;
            try
            {
                string text = File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "data", ErData.File));
                ErData data = ErData.Parse(text);
                ErModel m = ErModel.Build(data);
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
                var painting = Resources.Load<Texture2D>(Painting);
                if (painting == null) throw new FileNotFoundException("the painting Resources/" + Painting + " is missing");
                bled = PaintedMito.Bleed(painting, Painting, data.KeyTolerance, data.BleedPx, data.PaintW);
                Resources.UnloadAsset(painting);   // only the bled copy is drawn
                mesh = BuildMesh(m);
                body = NewMaterial(shader, data);
                block = NewBlock(m.Projection);
                model = m;
            }
            catch (Exception e)
            {
                model = null;
                if (warned) return null;
                warned = true;
                Debug.LogWarning("Cytocoon: the painted ER is off, drawing a stack of cylinders instead: " + e.Message);
            }
            return model;
        }

        static Mesh BuildMesh(ErModel m)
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
            var mesh = new Mesh { name = "er proxy" };
            mesh.vertices = vs;
            mesh.normals = ns;
            mesh.colors32 = cs;
            mesh.SetTriangles(m.Triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        static Color Hex(int rgb) { return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255); }

        static Material NewMaterial(Shader shader, ErData d)
        {
            var m = new Material(shader) { name = "er painted" };
            Vec3 light = IsoCamera.Light;
            m.SetTexture(MitoShader.MainTex, bled);
            m.SetColor(MitoShader.KeyColor, Hex(ErData.Background));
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
        /// The projection planes as a property block, shared by every ER renderer: a renderer with a property block is
        /// never merged into a dynamic batch, so its object space stays the proxy's space the planes are made for.
        /// </summary>
        static MaterialPropertyBlock NewBlock(ErProjection projection)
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
        /// One ER under parent, its axis at (x, z) on the floor, with no rotation (the painting is made for the fixed
        /// camera) and the scale erScale: the shared mesh and the shared material. Made only when the organelle list
        /// changes; it never builds the mesh, the painting or the material.
        /// </summary>
        public static GameObject Create(Transform parent, float x, float z)
        {
            var go = new GameObject();
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, Lift, z);
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one * model.Data.ErScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = body;
            r.SetPropertyBlock(block);
            return go;
        }
    }
}
