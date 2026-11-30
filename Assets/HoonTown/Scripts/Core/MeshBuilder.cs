using System.Collections.Generic;
using UnityEngine;

namespace HoonTown
{
    /// <summary>
    /// Collects flat-shaded triangles into one mesh. Each material gets its own slot (submesh).
    /// Every face is added with a rough "outward" direction, and the builder fixes the triangle
    /// winding to match, so shapes never end up inside out.
    /// </summary>
    public class MB
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector3> norms = new List<Vector3>();
        readonly List<List<int>> subs = new List<List<int>>();
        readonly List<Material> mats = new List<Material>();

        /// <summary>Applied to every point added after it is set. Mirrors are fine.</summary>
        public Matrix4x4 M = Matrix4x4.identity;

        public int Slot(Material m)
        {
            int i = mats.IndexOf(m);
            if (i >= 0) return i;
            mats.Add(m);
            subs.Add(new List<int>());
            return mats.Count - 1;
        }

        public int VertexCount { get { return verts.Count; } }

        public void Tri(int slot, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            a = M.MultiplyPoint3x4(a); b = M.MultiplyPoint3x4(b); c = M.MultiplyPoint3x4(c);
            outward = M.MultiplyVector(outward);
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(n, outward) < 0f) { Vector3 t = b; b = c; c = t; n = -n; }
            n.Normalize();
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            norms.Add(n); norms.Add(n); norms.Add(n);
            List<int> s = subs[slot];
            s.Add(i); s.Add(i + 1); s.Add(i + 2);
        }

        /// <summary>Four corners given in order around the edge.</summary>
        public void Quad(int slot, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            Tri(slot, a, b, c, outward);
            Tri(slot, a, c, d, outward);
        }

        public void Box(int slot, Vector3 center, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3[] p = new Vector3[8];
            for (int i = 0; i < 8; i++)
                p[i] = center + new Vector3((i & 1) != 0 ? h.x : -h.x, (i & 2) != 0 ? h.y : -h.y, (i & 4) != 0 ? h.z : -h.z);
            Quad(slot, p[0], p[2], p[6], p[4], Vector3.left);
            Quad(slot, p[1], p[3], p[7], p[5], Vector3.right);
            Quad(slot, p[0], p[1], p[5], p[4], Vector3.down);
            Quad(slot, p[2], p[3], p[7], p[6], Vector3.up);
            Quad(slot, p[0], p[1], p[3], p[2], Vector3.back);
            Quad(slot, p[4], p[5], p[7], p[6], Vector3.forward);
        }

        public void Box(int slot, float cx, float cy, float cz, float sx, float sy, float sz)
        {
            Box(slot, new Vector3(cx, cy, cz), new Vector3(sx, sy, sz));
        }

        /// <summary>A box turned by a rotation around its own centre.</summary>
        public void BoxR(int slot, Vector3 center, Vector3 size, Quaternion rot)
        {
            Matrix4x4 keep = M;
            M = M * Matrix4x4.TRS(center, rot, Vector3.one);
            Box(slot, Vector3.zero, size);
            M = keep;
        }

        /// <summary>A flat outline in X/Y pushed out along Z, from z0 to z1.</summary>
        public void Prism(int slot, IList<Vector2> poly, float z0, float z1, bool caps = true)
        {
            int n = poly.Count;
            if (n < 3) return;
            bool ccw = SignedArea(poly) > 0f;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % n];
                Vector2 e = b - a;
                Vector3 outward = ccw ? new Vector3(e.y, -e.x, 0f) : new Vector3(-e.y, e.x, 0f);
                Quad(slot, new Vector3(a.x, a.y, z0), new Vector3(b.x, b.y, z0), new Vector3(b.x, b.y, z1), new Vector3(a.x, a.y, z1), outward);
            }
            if (!caps) return;
            List<int> tris = Triangulate(poly);
            float hi = Mathf.Max(z0, z1), lo = Mathf.Min(z0, z1);
            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                Vector2 a = poly[tris[i]], b = poly[tris[i + 1]], c = poly[tris[i + 2]];
                Tri(slot, new Vector3(a.x, a.y, hi), new Vector3(b.x, b.y, hi), new Vector3(c.x, c.y, hi), Vector3.forward);
                Tri(slot, new Vector3(a.x, a.y, lo), new Vector3(b.x, b.y, lo), new Vector3(c.x, c.y, lo), Vector3.back);
            }
        }

        /// <summary>A tube or cone between two points. Radii can differ.</summary>
        public void Cylinder(int slot, Vector3 a, Vector3 b, float ra, float rb, int seg, bool capA, bool capB)
        {
            Vector3 axis = (b - a).normalized;
            Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 other = Vector3.Cross(axis, side);
            for (int i = 0; i < seg; i++)
            {
                float t0 = (i / (float)seg) * Mathf.PI * 2f, t1 = ((i + 1) / (float)seg) * Mathf.PI * 2f;
                Vector3 d0 = side * Mathf.Cos(t0) + other * Mathf.Sin(t0);
                Vector3 d1 = side * Mathf.Cos(t1) + other * Mathf.Sin(t1);
                Vector3 mid = (d0 + d1) * 0.5f;
                Quad(slot, a + d0 * ra, a + d1 * ra, b + d1 * rb, b + d0 * rb, mid);
                if (capA && ra > 0f) Tri(slot, a, a + d0 * ra, a + d1 * ra, -axis);
                if (capB && rb > 0f) Tri(slot, b, b + d0 * rb, b + d1 * rb, axis);
            }
        }

        /// <summary>A flat washer shape facing along "facing". Inner radius 0 gives a disc.</summary>
        public void Ring(int slot, Vector3 center, Vector3 facing, float rIn, float rOut, int seg)
        {
            Vector3 axis = facing.normalized;
            Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 other = Vector3.Cross(axis, side);
            for (int i = 0; i < seg; i++)
            {
                float t0 = (i / (float)seg) * Mathf.PI * 2f, t1 = ((i + 1) / (float)seg) * Mathf.PI * 2f;
                Vector3 d0 = side * Mathf.Cos(t0) + other * Mathf.Sin(t0);
                Vector3 d1 = side * Mathf.Cos(t1) + other * Mathf.Sin(t1);
                Quad(slot, center + d0 * rIn, center + d0 * rOut, center + d1 * rOut, center + d1 * rIn, axis);
            }
        }

        public Mesh Build(string name)
        {
            Mesh m = new Mesh();
            m.name = name;
            if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.subMeshCount = subs.Count;
            for (int i = 0; i < subs.Count; i++) m.SetTriangles(subs[i], i);
            m.RecalculateBounds();
            return m;
        }

        public Material[] Materials() { return mats.ToArray(); }

        /// <summary>Turns everything collected so far into a visible object.</summary>
        public GameObject ToObject(string name, Transform parent, bool castShadows = true)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = Build(name);
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = Materials();
            r.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = true;
            return go;
        }

        // ---------- polygon helpers ----------
        public static float SignedArea(IList<Vector2> p)
        {
            float a = 0f;
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 u = p[i], v = p[(i + 1) % p.Count];
                a += u.x * v.y - v.x * u.y;
            }
            return a * 0.5f;
        }

        static float Cross2(Vector2 a, Vector2 b) { return a.x * b.y - a.y * b.x; }

        static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            const float eps = 1e-7f;
            return Cross2(b - a, p - a) > eps && Cross2(c - b, p - b) > eps && Cross2(a - c, p - c) > eps;
        }

        /// <summary>Cuts an outline (which may have dents, like wheel arches) into triangles.</summary>
        public static List<int> Triangulate(IList<Vector2> p)
        {
            List<int> result = new List<int>();
            int n = p.Count;
            if (n < 3) return result;
            bool ccw = SignedArea(p) > 0f;
            List<int> idx = new List<int>(n);
            for (int i = 0; i < n; i++) idx.Add(ccw ? i : n - 1 - i);
            int guard = 0;
            while (idx.Count > 3 && guard++ < 20000)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int i0 = idx[(i + idx.Count - 1) % idx.Count], i1 = idx[i], i2 = idx[(i + 1) % idx.Count];
                    Vector2 a = p[i0], b = p[i1], c = p[i2];
                    if (Cross2(b - a, c - b) <= 1e-9f) continue; // a dent or a straight run, not an ear
                    bool blocked = false;
                    for (int j = 0; j < idx.Count; j++)
                    {
                        int k = idx[j];
                        if (k == i0 || k == i1 || k == i2) continue;
                        if (Inside(p[k], a, b, c)) { blocked = true; break; }
                    }
                    if (blocked) continue;
                    result.Add(i0); result.Add(i1); result.Add(i2);
                    idx.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (clipped) continue;
                // Nothing could be cut: drop a point that sits on a straight run and try again.
                int drop = 0;
                for (int i = 0; i < idx.Count; i++)
                {
                    Vector2 a = p[idx[(i + idx.Count - 1) % idx.Count]], b = p[idx[i]], c = p[idx[(i + 1) % idx.Count]];
                    if (Mathf.Abs(Cross2(b - a, c - b)) <= 1e-9f) { drop = i; break; }
                }
                idx.RemoveAt(drop);
            }
            if (idx.Count == 3) { result.Add(idx[0]); result.Add(idx[1]); result.Add(idx[2]); }
            return result;
        }
    }
}
