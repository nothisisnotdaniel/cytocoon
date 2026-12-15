using System;
using System.IO;
using Cytocoon.Look;
using UnityEngine;

namespace Cytocoon.Game
{
    /// <summary>
    /// The painted membrane (job 058): the look data, the proxy mesh (ring wall and floor disc), the bled copy of
    /// the painting <c>Resources/membrane-iso-v1</c> and one body material of the shader <c>Cytocoon/MitoPainted</c>
    /// with its glow off. They are made once, the first time a cell view asks. When the data, the painting or the
    /// shader cannot be used, <see cref="Load"/> logs one warning per process and returns null, and the cell view
    /// draws the old bead ring and floor, so play never depends on the look. Independent of the painted
    /// mitochondrion's own fallback. The membrane never moves, so nothing here reads a clock.
    /// </summary>
    public static class PaintedMembrane
    {
        public const string Painting = "membrane-iso-v1";

        static bool tried, warned;
        static MembraneModel model;
        static Mesh mesh;
        static Material body;
        static Texture2D bled;

        public static Mesh Mesh { get { return mesh; } }
        public static Material Material { get { return body; } }

        /// <summary>Loads the shared look once; null (after one warning) when the data, the painting or the shader is missing or bad.</summary>
        public static MembraneModel Load()
        {
            if (tried && (model == null || (mesh != null && body != null && bled != null))) return model;
            tried = true;
            model = null;
            try
            {
                string text = File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "data", MembraneData.File));
                MembraneData data = MembraneData.Parse(text);
                MembraneModel m = MembraneModel.Build(data, CellView.CellRadius);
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
                model = m;
            }
            catch (Exception e)
            {
                model = null;
                if (warned) return null;
                warned = true;
                Debug.LogWarning("Cytocoon: the painted membrane is off, drawing beads instead: " + e.Message);
            }
            return model;
        }

        static Mesh BuildMesh(MembraneModel m)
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
                cs[i] = new Color32(0, 0, 0, 255);   // no glow fold, pipe or chimney mouth
            }
            var mesh = new Mesh { name = "membrane proxy" };
            mesh.indexFormat = n > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = vs;
            mesh.normals = ns;
            mesh.colors32 = cs;
            mesh.SetTriangles(m.Triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        static Color Hex(int rgb) { return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255); }

        static Material NewMaterial(Shader shader, MembraneData d)
        {
            var m = new Material(shader) { name = "membrane painted" };
            Vec3 light = IsoCamera.Light;
            m.SetTexture(MitoShader.MainTex, bled);
            m.SetColor(MitoShader.KeyColor, Hex(MembraneData.Background));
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
        /// The one membrane object under the cell view's root: the shared mesh at the cell's origin, with no yaw, and
        /// its projection planes in a property block, set once. Never rebuilt by <see cref="CellView.Draw"/>.
        /// </summary>
        public static GameObject Create(Transform parent)
        {
            var go = new GameObject("Membrane");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = body;
            float[] pu, pv;
            model.Projection.UvPlanes(out pu, out pv);
            var block = new MaterialPropertyBlock();
            block.SetVector(Shader.PropertyToID(MitoShader.PaintU), new Vector4(pu[0], pu[1], pu[2], pu[3]));
            block.SetVector(Shader.PropertyToID(MitoShader.PaintV), new Vector4(pv[0], pv[1], pv[2], pv[3]));
            block.SetFloat(Shader.PropertyToID(MitoShader.Glow), 0f);
            r.SetPropertyBlock(block);
            return go;
        }
    }
}
