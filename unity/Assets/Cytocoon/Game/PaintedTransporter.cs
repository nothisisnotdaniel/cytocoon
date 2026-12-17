using System;
using System.IO;
using Cytocoon.Look;
using UnityEngine;

namespace Cytocoon.Game
{
    /// <summary>
    /// The painted transporter (job 060): the look data, the proxy mesh (one lathe: collar, stalk and head) that every
    /// transporter shares, the bled copy of the painting <c>Resources/transporter-iso-v1</c> and one body material of
    /// the shader <c>Cytocoon/MitoPainted</c> with its glow off and the projection planes set. They are made once, the
    /// first time a cell view asks. When the data, the painting or the shader cannot be used, <see cref="Load"/> logs
    /// one warning per process and returns null, and the cell view draws the old plum cylinders, so play never
    /// depends on the look. Independent of the fallbacks of the painted mitochondrion, membrane and nucleus. The
    /// transporters never move, so nothing here reads a clock.
    /// </summary>
    public static class PaintedTransporter
    {
        public const string Painting = "transporter-iso-v1";

        static bool tried, warned;
        static TransporterModel model;
        static TransporterData parsed;
        static Mesh mesh;
        static Material body;
        static Texture2D bled;
        static MaterialPropertyBlock block;

        public static Mesh Mesh { get { return mesh; } }
        public static Material Material { get { return body; } }

        /// <summary>
        /// The look data of `transporter.txt` once <see cref="Load"/> has parsed it, also when the painting or the
        /// shader then failed (the cylinders stand on the ring from the file's values, job 062); null when the file
        /// itself is missing or bad.
        /// </summary>
        public static TransporterData Data { get { return parsed; } }

        /// <summary>Loads the shared look once; null (after one warning) when the data, the painting or the shader is missing or bad.</summary>
        public static TransporterModel Load()
        {
            // Load once. A failed load stays failed (one warning per process). A good load is made again only when Unity
            // destroyed its mesh, material or painting (a scene reload in the editor).
            bool failed = tried && model == null;
            bool stillAlive = mesh != null && body != null && bled != null;
            if (failed || (tried && stillAlive)) return model;
            tried = true;
            model = null;
            parsed = null;
            try
            {
                string text = File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "data", TransporterData.File));
                TransporterData data = TransporterData.Parse(text);
                parsed = data;
                TransporterModel m = TransporterModel.Build(data);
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
                body = NewMaterial(shader, data, m.Projection);
                block = NewBlock(m.Projection);
                model = m;
            }
            catch (Exception e)
            {
                model = null;
                if (warned) return null;
                warned = true;
                Debug.LogWarning("Cytocoon: the painted transporter is off, drawing the cylinder instead: " + e.Message);
            }
            return model;
        }

        static Mesh BuildMesh(TransporterModel m)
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
            var mesh = new Mesh { name = "transporter proxy" };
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

        static Material NewMaterial(Shader shader, TransporterData d, TransporterProjection projection)
        {
            var m = new Material(shader) { name = "transporter painted" };
            Vec3 light = IsoCamera.Light;
            float[] pu, pv;
            projection.UvPlanes(out pu, out pv);
            m.SetTexture(MitoShader.MainTex, bled);
            m.SetVector(MitoShader.PaintU, new Vector4(pu[0], pu[1], pu[2], pu[3]));
            m.SetVector(MitoShader.PaintV, new Vector4(pv[0], pv[1], pv[2], pv[3]));
            m.SetColor(MitoShader.KeyColor, Hex(TransporterData.Background));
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
        /// The same planes as a property block, shared by every transporter renderer: a renderer with a property block
        /// is never merged into a dynamic batch, so its object space stays the proxy's space the planes are made for.
        /// </summary>
        static MaterialPropertyBlock NewBlock(TransporterProjection projection)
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
        /// One transporter under parent at its base point (on the floor beside the wall, job 062; the collar sinks
        /// collarSink into the floor), with no rotation and scale 1: the shared mesh and the shared
        /// material. Made only when the organelle list changes; it never builds the mesh, the painting or the material.
        /// </summary>
        public static GameObject Create(Transform parent, Vec3 basePoint)
        {
            var go = new GameObject();
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(basePoint.X, basePoint.Y, basePoint.Z);
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = body;
            r.SetPropertyBlock(block);
            return go;
        }
    }
}
