using System;
using System.Diagnostics;
using System.IO;
using Cytocoon.Look;
using UnityEngine;

namespace Cytocoon.Game
{
    /// <summary>
    /// The shared pieces of the painted mitochondrion (job 049): the look data, the proxy mesh, the bled copy of
    /// the painting and the two materials. They are made once, the first time a cell view asks, and every
    /// instance shares them; each instance only adds its own <see cref="MitoProjector"/>. When the data or the
    /// painting cannot be loaded, <see cref="Load"/> logs one warning and returns null, and the cell view draws
    /// the old capsule instead, so play never depends on the look.
    /// </summary>
    /// <remarks>
    /// The shader is <c>Resources/MitoPainted.shader</c> (<c>Cytocoon/MitoPainted</c>); its property names are the
    /// contract in <see cref="MitoShader"/>, and a shader that lacks one turns the look off like a missing file.
    /// </remarks>
    public static class PaintedMito
    {
        public const string DataFile = "mitochondrion.txt", Painting = "mitochondrion-iso-v1";

        static bool tried, warned, timed;
        static MitoLook look;
        static Mesh mesh;
        static Material body, glow;
        static Texture2D bled;

        public static MitoLook Look { get { return look; } }
        public static Mesh Mesh { get { return mesh; } }
        static Material[] materials;

        /// <summary>The body and glow materials (submeshes 0 and 1), one shared array.</summary>
        public static Material[] Materials
        {
            get
            {
                if (materials == null || materials[0] != body || materials[1] != glow) materials = new[] { body, glow };
                return materials;
            }
        }

        /// <summary>Loads the shared look once; null (after one warning) when the data or the painting is missing or bad.</summary>
        public static MitoLook Load()
        {
            if (tried && (look == null || (mesh != null && body != null && glow != null && bled != null))) return look;
            tried = true;
            look = null;
            try
            {
                string text = File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "data", DataFile));
                // the build is timed with the host's clock (outside the rules); the look itself reads no clock
                var l = MitoLook.Parse(text, () => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency);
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
                bled = Bleed(painting, Painting, l.Data.KeyTolerance, l.Data.BleedPx, l.Data.PaintW);
                Resources.UnloadAsset(painting);   // only the bled copy is drawn
                mesh = BuildMesh(l.Model);
                body = NewMaterial(shader, l.Data, false);
                glow = NewMaterial(shader, l.Data, true);
                look = l;
                if (!timed)
                {
                    // one line per process, so the owner can read the cost of the hull shaping on every device (job 054)
                    timed = true;
                    UnityEngine.Debug.Log(l.Model.Times.Describe());
                }
            }
            catch (Exception e)
            {
                // Any failure of the look (bad data, a missing file, a missing shader or painting) only turns the look
                // off, with one warning per process.
                look = null;
                if (warned) return null;
                warned = true;
                UnityEngine.Debug.LogWarning("Cytocoon: the painted mitochondrion is off, drawing capsules instead: " + e.Message);
            }
            return look;
        }

        /// <summary>
        /// The bled working copy of a painting: one readable copy through the GPU, bled, compressed and frozen. Shared
        /// with the painted membrane (job 058); bleedPx is in pixels of a painting paintW wide.
        /// </summary>
        internal static Texture2D Bleed(Texture2D painting, string name, float keyTolerance, float bleedPx, float paintW)
        {
            int w = painting.width, h = painting.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            Graphics.Blit(painting, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(w, h, TextureFormat.RGB24, true) { name = name + " (bled)" };
            copy.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            Color32[] px = copy.GetPixels32();
            var rgb = new int[px.Length];
            for (int i = 0; i < px.Length; i++) rgb[i] = px[i].r << 16 | px[i].g << 8 | px[i].b;
            // bleedPx is measured on the painting; the imported texture may be smaller (max size 2048).
            int[] o = PaintBleed.Apply(rgb, w, h, MitoData.Background, keyTolerance, bleedPx * w / paintW);
            for (int i = 0; i < px.Length; i++) px[i] = new Color32((byte)(o[i] >> 16), (byte)(o[i] >> 8), (byte)o[i], 255);
            copy.SetPixels32(px);
            copy.wrapMode = TextureWrapMode.Clamp;
            copy.filterMode = FilterMode.Bilinear;
            copy.Apply(true, false);
            copy.Compress(false);
            copy.Apply(false, true);
            return copy;
        }

        static Mesh BuildMesh(MitoModel m)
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
                MitoPart part = m.Parts[i];
                cs[i] = new Color32(part == MitoPart.Glow ? (byte)255 : (byte)0, part == MitoPart.Pipe ? (byte)255 : (byte)0,
                                    part == MitoPart.Mouth ? (byte)255 : (byte)0, 255);
            }
            var mesh = new Mesh { name = "mitochondrion proxy" };
            mesh.indexFormat = n > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = vs;
            mesh.normals = ns;
            mesh.colors32 = cs;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(m.BodyTriangles, 0);
            mesh.SetTriangles(m.GlowTriangles, 1);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        static Color Hex(int rgb) { return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255); }

        static Material NewMaterial(Shader shader, MitoData d, bool glowPass)
        {
            var m = new Material(shader) { name = glowPass ? "mitochondrion glow" : "mitochondrion painted" };
            Vec3 light = IsoCamera.Light;
            m.SetTexture(MitoShader.MainTex, bled);
            m.SetColor(MitoShader.KeyColor, Hex(MitoData.Background));
            m.SetFloat(MitoShader.KeyTolerance, d.KeyTolerance);
            m.SetFloat(MitoShader.Shade, d.ShadeAmount);
            m.SetVector(MitoShader.LightDir, new Vector4(light.X, light.Y, light.Z, 0f));
            m.SetColor(MitoShader.InkColor, Hex(MitoShader.Ink));
            m.SetColor(MitoShader.GlowColor, Hex(MitoShader.Amber));
            m.SetFloat(MitoShader.OutlinePx, glowPass ? 0f : d.OutlinePx);
            m.SetFloat(MitoShader.GlowPass, glowPass ? 1f : 0f);
            m.SetFloat(MitoShader.SrcBlend, (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat(MitoShader.DstBlend, (float)(glowPass ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.Zero));
            m.SetFloat(MitoShader.ZWrite, glowPass ? 0f : 1f);
            if (glowPass) m.renderQueue = 3000;
            return m;
        }
    }
}
