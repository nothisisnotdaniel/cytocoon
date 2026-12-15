using System;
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
    /// Shader contract (<c>Resources/MitoPainted.shader</c>, name <c>Cytocoon/MitoPainted</c>, built-in pipeline,
    /// tag <c>DisableBatching = True</c> because it works on object-space positions):
    /// <list type="bullet">
    /// <item><c>_MainTex</c>: the bled painting. The painting coordinate of a fragment is
    /// <c>(dot(objectPos, _PaintU.xyz) + _PaintU.w, dot(objectPos, _PaintV.xyz) + _PaintV.w)</c>
    /// (per renderer, from MitoProjector).</item>
    /// <item><c>_KeyColor</c> (#2A1A1D) and <c>_KeyTolerance</c>: a sample within the tolerance of the key in
    /// every channel is discarded.</item>
    /// <item><c>_Shade</c> (shadeAmount): the blend of up to 2 cel tones from <c>_LightDir</c> (world space,
    /// towards the light) over the painting.</item>
    /// <item><c>_OutlinePx</c> and <c>_InkColor</c> (#12070B): an inverted-hull ink outline of that many screen
    /// pixels; none when <c>_GlowPass</c> is 1.</item>
    /// <item>Vertex colour: r = 1 on the glow fold, g = 1 on the pipes, b = 1 on the chimney mouths (drawn in
    /// <c>_InkColor</c>).</item>
    /// <item><c>_GlowPass</c> 1 (the glow material, submesh 1): <c>_GlowColor</c> (#FFAA3C) times <c>_Glow</c>
    /// (per renderer), blended with <c>Blend [_SrcBlend] [_DstBlend]</c> (One One) and <c>ZWrite [_ZWrite]</c>
    /// (0), queue 3000. The body material (submesh 0) is opaque: One Zero, ZWrite 1.</item>
    /// </list>
    /// </remarks>
    public static class PaintedMito
    {
        public const string DataFile = "mitochondrion.txt", Painting = "mitochondrion-iso-v1", ShaderName = "Cytocoon/MitoPainted";

        static bool tried;
        static MitoLook look;
        static Mesh mesh;
        static Material body, glow;
        static Texture2D bled;

        public static MitoLook Look { get { return look; } }
        public static Mesh Mesh { get { return mesh; } }
        public static Material[] Materials { get { return new[] { body, glow }; } }

        /// <summary>Loads the shared look once; null (after one warning) when the data or the painting is missing or bad.</summary>
        public static MitoLook Load()
        {
            if (tried && (look == null || (mesh != null && body != null && glow != null && bled != null))) return look;
            tried = true;
            look = null;
            try
            {
                string text = File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "data", DataFile));
                var l = MitoLook.Parse(text);
                Shader shader = Resources.Load<Shader>("MitoPainted");
                if (shader == null) shader = Shader.Find(ShaderName);
                if (shader == null) throw new FileNotFoundException("the shader " + ShaderName + " (Resources/MitoPainted) is missing");
                if (!shader.isSupported) throw new InvalidOperationException("the shader " + ShaderName + " is not supported on this device");
                var painting = Resources.Load<Texture2D>(Painting);
                if (painting == null) throw new FileNotFoundException("the painting Resources/" + Painting + " is missing");
                bled = Bleed(painting, l.Data);
                mesh = BuildMesh(l.Model);
                body = NewMaterial(shader, l.Data, false);
                glow = NewMaterial(shader, l.Data, true);
                look = l;
            }
            catch (Exception e)
            {
                // Any failure of the look (bad data, a missing file, a missing shader or painting) only turns the look off.
                Debug.LogWarning("Cytocoon: the painted mitochondrion is off, drawing capsules instead: " + e.Message);
            }
            return look;
        }

        /// <summary>The bled working copy of the painting: one readable copy through the GPU, bled, compressed and frozen.</summary>
        static Texture2D Bleed(Texture2D painting, MitoData data)
        {
            int w = painting.width, h = painting.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            Graphics.Blit(painting, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(w, h, TextureFormat.RGB24, true) { name = Painting + " (bled)" };
            copy.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            Color32[] px = copy.GetPixels32();
            var rgb = new int[px.Length];
            for (int i = 0; i < px.Length; i++) rgb[i] = px[i].r << 16 | px[i].g << 8 | px[i].b;
            // bleedPx is measured on the painting; the imported texture may be smaller (max size 2048).
            int[] o = PaintBleed.Apply(rgb, w, h, MitoData.Background, data.KeyTolerance, data.BleedPx * w / data.PaintW);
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
            m.SetTexture("_MainTex", bled);
            m.SetColor("_KeyColor", Hex(MitoData.Background));
            m.SetFloat("_KeyTolerance", d.KeyTolerance);
            m.SetFloat("_Shade", d.ShadeAmount);
            m.SetVector("_LightDir", new Vector4(light.X, light.Y, light.Z, 0f));
            m.SetColor("_InkColor", Hex(0x12070B));
            m.SetColor("_GlowColor", Hex(0xFFAA3C));
            m.SetFloat("_OutlinePx", glowPass ? 0f : d.OutlinePx);
            m.SetFloat("_GlowPass", glowPass ? 1f : 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlend", (float)(glowPass ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.Zero));
            m.SetFloat("_ZWrite", glowPass ? 0f : 1f);
            if (glowPass) m.renderQueue = 3000;
            return m;
        }
    }
}
