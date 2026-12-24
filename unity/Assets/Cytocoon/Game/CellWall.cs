using System;
using System.Collections.Generic;
using Cytocoon.Look;
using UnityEngine;

namespace Cytocoon.Game
{
    /// <summary>
    /// A cell's wall in the colony (job 068): the painted membrane of job 058 on the shared mesh, bent into its half of
    /// the figure eight while a birth pinches (<see cref="BirthShape"/>), and the soft warm light rim of the selected
    /// cell. The bent wall is a copy of the shared mesh, made once per cell when it is first needed and reused; its
    /// paint stays in place because the shader projects the painting from where each point was before it moved (uv0,
    /// <see cref="MitoShader.PaintFromUv"/>). The rim is one mesh of three rings around the wall's foot, raised to the
    /// wall's top where the wall hides it, drawn additive in cream; its outer ring faces away from the camera, so the
    /// glow fades out. Since job 076 the same copy also flattens the wall along a glued seam (<see cref="Press"/>):
    /// every point beyond a seam's flat face is moved onto it. View only.
    /// </summary>
    public sealed class CellWall
    {
        /// <summary>The rim's rings: how far out of the wall's outer face, in world units.</summary>
        static readonly float[] RimOut = { 0f, 0.16f, 0.5f };
        static readonly int PaintFromUvId = Shader.PropertyToID(MitoShader.PaintFromUv);

        readonly MembraneModel model;
        readonly float outer, wallHeight;
        readonly GameObject wall, rim;
        readonly MeshFilter wallFilter;
        readonly MeshRenderer wallRenderer;
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        Mesh bent;
        Vector3[] rest, verts, norms;
        int bentAxis = -1;
        bool bending;
        readonly Mesh rimMesh;
        readonly Vector3[] rimVerts, rimNorms;
        readonly int steps;
        bool rimBent = true;
        /// <summary>True while the copy has the model's own triangles (no split), as <see cref="Press"/> needs.</summary>
        bool plainTriangles;
        /// <summary>The flat faces last pressed: towards +x, −x, +z and −z.</summary>
        readonly float[] pressed = { -1f, -1f, -1f, -1f };

        /// <summary>
        /// The wall of a cell under body: the painted membrane when model is not null (else the caller draws the bead
        /// fallback, which only slides), and the rim, hidden until <see cref="Rim"/> turns it on.
        /// </summary>
        public CellWall(Transform body, MembraneModel model, float outer, float wallHeight, Material rimMaterial)
        {
            this.model = model;
            this.outer = outer;
            this.wallHeight = wallHeight;
            if (model != null)
            {
                wall = PaintedMembrane.Create(body);
                wallFilter = wall.GetComponent<MeshFilter>();
                wallRenderer = wall.GetComponent<MeshRenderer>();
            }
            steps = model != null ? model.Data.WallSegments : 128;
            rim = new GameObject("Selected rim");
            rim.transform.SetParent(body, false);
            int n = (steps + 1) * RimOut.Length;
            rimVerts = new Vector3[n];
            rimNorms = new Vector3[n];
            var tris = new List<int>();
            for (int j = 0; j < steps; j++)
                for (int r = 0; r + 1 < RimOut.Length; r++)
                {
                    int a = Rim(j, r), b = Rim(j + 1, r), c = Rim(j, r + 1), d = Rim(j + 1, r + 1);
                    // both windings: the band is seen from above and, where it stands up behind the wall, from the side
                    tris.AddRange(new[] { a, b, c, b, d, c, a, c, b, b, c, d });
                }
            rimMesh = new Mesh { name = "selected rim" };
            rimMesh.MarkDynamic();
            rimMesh.vertices = rimVerts;
            rimMesh.SetTriangles(tris, 0);
            rim.AddComponent<MeshFilter>().sharedMesh = rimMesh;
            rim.AddComponent<MeshRenderer>().sharedMaterial = rimMaterial;
            ShapeRim(0f, 0f, 1f, 0f);
            rim.SetActive(false);
        }

        int Rim(int j, int r) { return j * RimOut.Length + r; }

        /// <summary>Shows or hides the selected cell's rim.</summary>
        public void Rim(bool on) { if (rim.activeSelf != on) rim.SetActive(on); }

        /// <summary>The whole round wall: the shared mesh again, and the round rim.</summary>
        public void Whole()
        {
            if (rimBent) ShapeRim(0f, 0f, 1f, 0f);
            if (!bending) return;
            bending = false;
            wallFilter.sharedMesh = PaintedMembrane.Mesh;
            SetPaintFromUv(0f);
        }

        void SetPaintFromUv(float on)
        {
            wallRenderer.GetPropertyBlock(block);
            block.SetFloat(PaintFromUvId, on);
            wallRenderer.SetPropertyBlock(block);
        }

        /// <summary>
        /// Bends the wall and the rim into this cell's half of a birth: the other cell lies along (ax, az) (a unit
        /// vector along x or z), separation and shoulder from <see cref="BirthShape"/>.
        /// </summary>
        public void Birth(float ax, float az, float separation, float shoulder)
        {
            if (BirthShape.Neck(outer, separation, shoulder) <= 0f)
            {
                Whole();
                return;
            }
            ShapeRim(separation, shoulder, ax, az);
            if (model == null) return;
            int axis = ((int)Math.Round(Math.Atan2(az, ax) / (2.0 * Math.PI) * steps) % steps + steps) % steps;
            if (bent == null) MakeBent();
            if (axis != bentAxis) Split(axis);
            int profile = model.ProfileCount, wallCount = model.WallVertexCount, centre = wallCount;
            float px = -az, pz = ax;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 p = rest[i];
                float r = Mathf.Sqrt(p.x * p.x + p.z * p.z);
                if (r < 1e-4f) { verts[i] = p; continue; }
                int k;
                bool floor = i > wallCount && i <= wallCount + steps, dup = i >= model.Vertices.Count;
                if (dup) k = axis;
                else if (floor) k = i - centre - 1;
                else k = i / profile;
                int delta = ((k - axis) % steps + steps) % steps;
                if (delta >= steps / 2) delta -= steps;
                float angle = delta * 2f * Mathf.PI / steps;
                if (delta == 0) angle = dup ? -1e-4f : 1e-4f;   // the split ring: one copy per side of the neck
                float along, across, oa, oc;
                BirthShape.Map(r, outer, angle, separation, shoulder, out along, out across, out oa, out oc);
                verts[i] = new Vector3(along * ax + across * px, p.y, along * az + across * pz);
                Vec3 n0 = dup ? model.Normals[i - model.Vertices.Count + model.WallIndex(axis, 0)] : model.Normals[i];
                if (dup && i - model.Vertices.Count >= profile) n0 = Vec3.UnitY;
                float radial = Mathf.Sqrt(n0.X * n0.X + n0.Z * n0.Z);
                norms[i] = floor || (dup && i - model.Vertices.Count >= profile) ? Vector3.up
                         : new Vector3(radial * (oa * ax + oc * px), n0.Y, radial * (oa * az + oc * pz));
            }
            bent.vertices = verts;
            bent.normals = norms;
            bent.RecalculateBounds();
            if (!bending)
            {
                bending = true;
                wallFilter.sharedMesh = bent;
                SetPaintFromUv(1f);
            }
        }

        /// <summary>
        /// Flattens the wall along its glued seams (job 076): planes holds the distance from the cell's centre to the
        /// flat face towards +x, −x, +z and −z (<see cref="SeamLook.Plane"/>), or infinity where there is no pressed
        /// seam. Every point of the wall beyond a face is moved onto it and faces along the seam's axis.
        /// </summary>
        public void Press(float[] planes)
        {
            if (model == null) return;
            if (bending && plainTriangles && Same(planes)) return;
            for (int k = 0; k < 4; k++) pressed[k] = planes[k];
            if (bent == null) MakeBent();
            if (!plainTriangles)
            {
                bent.vertices = rest;
                bent.SetUVs(0, rest);   // where each point was: the shader paints from here
                bent.SetTriangles(model.Triangles, 0);
                plainTriangles = true;
                bentAxis = -1;
            }
            int n = model.Vertices.Count;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = rest[i];
                Vec3 n0 = model.Normals[i];
                Vector3 normal = new Vector3(n0.X, n0.Y, n0.Z);
                if (p.x > planes[0]) { p.x = planes[0]; normal = Vector3.right; }
                if (p.x < -planes[1]) { p.x = -planes[1]; normal = Vector3.left; }
                if (p.z > planes[2]) { p.z = planes[2]; normal = Vector3.forward; }
                if (p.z < -planes[3]) { p.z = -planes[3]; normal = Vector3.back; }
                verts[i] = p;
                norms[i] = normal;
            }
            for (int i = n; i < verts.Length; i++)
            {
                verts[i] = rest[i];
                norms[i] = Vector3.up;
            }
            bent.vertices = verts;
            bent.normals = norms;
            bent.RecalculateBounds();
            if (rimBent) ShapeRim(0f, 0f, 1f, 0f);
            if (!bending)
            {
                bending = true;
                wallFilter.sharedMesh = bent;
                SetPaintFromUv(1f);
            }
        }

        bool Same(float[] planes)
        {
            for (int k = 0; k < 4; k++) if (Math.Abs(planes[k] - pressed[k]) > 1e-5f) return false;
            return true;
        }

        /// <summary>The copy of the shared wall that bends: the model's points, plus the ring and floor point at the neck twice.</summary>
        void MakeBent()
        {
            int n = model.Vertices.Count, profile = model.ProfileCount;
            rest = new Vector3[n + profile + 1];
            for (int i = 0; i < n; i++) rest[i] = new Vector3(model.Vertices[i].X, model.Vertices[i].Y, model.Vertices[i].Z);
            verts = new Vector3[rest.Length];
            norms = new Vector3[rest.Length];
            bent = new Mesh { name = "membrane bent" };
            bent.MarkDynamic();
            var colours = new Color32[rest.Length];
            for (int i = 0; i < colours.Length; i++) colours[i] = new Color32(0, 0, 0, 255);
            bent.vertices = rest;
            bent.colors32 = colours;
        }

        /// <summary>The triangles with the wall's ring and floor point at the axis split in two, one per side, and the floor's gap between them filled.</summary>
        void Split(int axis)
        {
            bentAxis = axis;
            plainTriangles = false;
            int n = model.Vertices.Count, profile = model.ProfileCount, wallCount = model.WallVertexCount;
            for (int j = 0; j < profile; j++) rest[n + j] = rest[model.WallIndex(axis, j)];
            rest[n + profile] = rest[wallCount + 1 + axis];
            bent.vertices = rest;
            bent.SetUVs(0, rest);   // where each point was: the shader paints from here
            var tris = new List<int>(model.Triangles);
            int perStrip = (profile - 1) * 6, before = ((axis - 1) % steps + steps) % steps;
            for (int t = before * perStrip; t < (before + 1) * perStrip; t++)
            {
                int v = tris[t];
                if (v >= 0 && v < wallCount && v / profile == axis) tris[t] = n + v % profile;
            }
            int floorStart = steps * perStrip + before * 3, ring = wallCount + 1 + axis;
            for (int t = floorStart; t < floorStart + 3; t++) if (tris[t] == ring) tris[t] = n + profile;
            tris.Add(wallCount); tris.Add(ring); tris.Add(n + profile);
            bent.SetTriangles(tris, 0);
            bent.RecalculateBounds();
        }

        /// <summary>The rim around the round wall (separation 0) or around this cell's half of a birth.</summary>
        void ShapeRim(float separation, float shoulder, float ax, float az)
        {
            bool bentNow = separation > 0f;
            Vector3 toCamera = -new Vector3(IsoCamera.Forward.X, IsoCamera.Forward.Y, IsoCamera.Forward.Z).normalized;
            Vector3 back = new Vector3(1f, 0f, 1f).normalized;
            float px = -az, pz = ax;
            for (int j = 0; j <= steps; j++)
            {
                float angle = -Mathf.PI + j * 2f * Mathf.PI / steps;
                float along = outer * Mathf.Cos(angle), across = outer * Mathf.Sin(angle), oa = Mathf.Cos(angle), oc = Mathf.Sin(angle);
                if (bentNow) BirthShape.Map(outer, outer, angle, separation, shoulder, out along, out across, out oa, out oc);
                var at = new Vector3(along * ax + across * px, 0f, along * az + across * pz);
                var outward = new Vector3(oa * ax + oc * px, 0f, oa * az + oc * pz);
                // up to the wall's top where the wall stands between the camera and the rim's foot
                float behind = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.3f, 0.6f, Vector3.Dot(outward, back)));
                Vector3 side = outward - Vector3.Dot(outward, toCamera) * toCamera;
                side = side.sqrMagnitude > 1e-6f ? side.normalized : Vector3.up;
                for (int r = 0; r < RimOut.Length; r++)
                {
                    int i = Rim(j, r);
                    rimVerts[i] = at + outward * RimOut[r] + Vector3.up * (0.02f + behind * wallHeight);
                    rimNorms[i] = r == 0 ? toCamera : r == 1 ? (toCamera * 0.5f + side).normalized : side;
                }
            }
            if (bentNow)
            {
                // nothing glows inside the open neck
                int mid = steps / 2;
                for (int r = 0; r < RimOut.Length; r++) rimNorms[Rim(mid, r)] = Vector3.Cross(toCamera, Vector3.up).normalized;
            }
            rimBent = bentNow;
            rimMesh.vertices = rimVerts;
            rimMesh.normals = rimNorms;
            rimMesh.RecalculateBounds();
        }

        /// <summary>Frees the meshes this wall made (the shared one stays).</summary>
        public void Free()
        {
            if (bent != null) Kill(bent);
            Kill(rimMesh);
        }

        static void Kill(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }
    }
}
