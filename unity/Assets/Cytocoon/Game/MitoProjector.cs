using Cytocoon.Look;
using UnityEngine;

namespace Cytocoon.Game
{
    /// <summary>
    /// One mitochondrion's projector: it holds this instance's fit (its pose and the painting projection of the
    /// shared proxy mesh) and hands it to the painted material through a per-renderer property block, together
    /// with the breathing glow of this organelle. The projection works on object-space positions, so the paint
    /// stays on the same part of the mesh in every slot and at every size. View only: it never touches the rules.
    /// </summary>
    public sealed class MitoProjector : MonoBehaviour
    {
        static readonly int PaintU = Shader.PropertyToID(MitoShader.PaintU), PaintV = Shader.PropertyToID(MitoShader.PaintV),
                            Glow = Shader.PropertyToID(MitoShader.Glow);

        MitoData data;
        Renderer target;
        MaterialPropertyBlock block;
        Vector4 u, v;
        float lastGlow = float.NaN;

        /// <summary>The organelle Id this mitochondrion draws (its breath phase comes from it).</summary>
        public int Id { get; private set; }

        /// <summary>Where this instance stands: its origin on the floor, its uniform size and the painting's yaw.</summary>
        public InstancePose Pose { get; private set; }

        /// <summary>Sets up the projector for one instance of the shared look.</summary>
        public void Init(MitoLook look, int id, InstancePose pose, Renderer renderer)
        {
            data = look.Data;
            Id = id;
            Pose = pose;
            target = renderer;
            float[] pu, pv;
            look.Model.Projection.UvPlanes(out pu, out pv);
            u = new Vector4(pu[0], pu[1], pu[2], pu[3]);
            v = new Vector4(pv[0], pv[1], pv[2], pv[3]);
            block = new MaterialPropertyBlock();
            Breathe(0.0);
        }

        /// <summary>How far toxins dim this mitochondrion (job 070, 0..dimMax): its glow fades by that share.</summary>
        public float Dim { get; set; }

        /// <summary>Sets the glow for the cosmetic clock t (seconds of game time, (Frame + alpha) / 60), faded by <see cref="Dim"/>.</summary>
        public void Breathe(double t)
        {
            if (target == null) return;
            float g = MitoLook.Glow(data, t, Id) * (1f - Dim);
            if (g == lastGlow) return;   // paused: nothing to send
            lastGlow = g;
            block.SetVector(PaintU, u);
            block.SetVector(PaintV, v);
            block.SetFloat(Glow, g);
            target.SetPropertyBlock(block);
        }
    }
}
