using System.Collections.Generic;
using UnityEngine;

namespace AnimeMaze
{
    /// <summary>Small helper for building procedural meshes quad by quad.</summary>
    public class MeshBuilder
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> tris = new List<int>();

        public int VertexCount => verts.Count;

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Vector3 facing)
        {
            int s = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            normals.Add(na); normals.Add(nb); normals.Add(nc); normals.Add(nd);
            uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));
            Vector3 cr = Vector3.Cross(b - a, c - a);
            if (cr.sqrMagnitude < 1e-12f) cr = Vector3.Cross(c - a, d - a);
            if (Vector3.Dot(cr, facing) >= 0f)
            {
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
                tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
            }
            else
            {
                tris.Add(s); tris.Add(s + 2); tris.Add(s + 1);
                tris.Add(s); tris.Add(s + 3); tris.Add(s + 2);
            }
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            Quad(a, b, c, d, normal, normal, normal, normal, normal);
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
        {
            int s = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            normals.Add(normal); normals.Add(normal); normals.Add(normal);
            uvs.Add(new Vector2(0.5f, 0.5f)); uvs.Add(new Vector2(0, 1)); uvs.Add(new Vector2(1, 1));
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) >= 0f) { tris.Add(s); tris.Add(s + 1); tris.Add(s + 2); }
            else { tris.Add(s); tris.Add(s + 2); tris.Add(s + 1); }
        }

        public void AddPrism(Vector3 c, float radius, float y0, float y1, int sides, float rotation)
        {
            for (int k = 0; k < sides; k++)
            {
                float a0 = rotation + k * Mathf.PI * 2f / sides;
                float a1 = rotation + (k + 1) * Mathf.PI * 2f / sides;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                Vector3 d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                Vector3 p0 = c + d0 * radius, p1 = c + d1 * radius;
                Vector3 nrm = (d0 + d1).normalized;
                Quad(p0 + Vector3.up * y0, p1 + Vector3.up * y0, p1 + Vector3.up * y1, p0 + Vector3.up * y1, nrm);
                Tri(c + Vector3.up * y1, p0 + Vector3.up * y1, p1 + Vector3.up * y1, Vector3.up);
            }
        }

        public void AddDisc(Vector3 center, float radius, int segments)
        {
            for (int k = 0; k < segments; k++)
            {
                float a0 = k * Mathf.PI * 2f / segments, a1 = (k + 1) * Mathf.PI * 2f / segments;
                Tri(center, center + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * radius,
                    center + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * radius, Vector3.up);
            }
        }

        public void AddSphere(Vector3 c, float r, int lon, int lat)
        {
            for (int i = 0; i < lat; i++)
            {
                float t0 = Mathf.PI * i / lat, t1 = Mathf.PI * (i + 1) / lat;
                for (int j = 0; j < lon; j++)
                {
                    float f0 = Mathf.PI * 2f * j / lon, f1 = Mathf.PI * 2f * (j + 1) / lon;
                    Vector3 n00 = SpherePt(t0, f0), n10 = SpherePt(t1, f0), n11 = SpherePt(t1, f1), n01 = SpherePt(t0, f1);
                    Quad(c + n00 * r, c + n10 * r, c + n11 * r, c + n01 * r, n00, n10, n11, n01, (n00 + n10 + n11 + n01).normalized);
                }
            }
        }

        static Vector3 SpherePt(float theta, float phi)
        {
            return new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi));
        }

        public void AddCone(Vector3 basePos, int segments, float rBottom, float rTop, float height, bool flat, bool capBottom)
        {
            for (int k = 0; k < segments; k++)
            {
                float a0 = k * Mathf.PI * 2f / segments, a1 = (k + 1) * Mathf.PI * 2f / segments, am = (a0 + a1) * 0.5f;
                Vector3 b0 = basePos + new Vector3(Mathf.Cos(a0) * rBottom, 0, Mathf.Sin(a0) * rBottom);
                Vector3 b1 = basePos + new Vector3(Mathf.Cos(a1) * rBottom, 0, Mathf.Sin(a1) * rBottom);
                Vector3 t0 = basePos + new Vector3(Mathf.Cos(a0) * rTop, height, Mathf.Sin(a0) * rTop);
                Vector3 t1 = basePos + new Vector3(Mathf.Cos(a1) * rTop, height, Mathf.Sin(a1) * rTop);
                Vector3 n0 = new Vector3(Mathf.Cos(a0) * height, rBottom - rTop, Mathf.Sin(a0) * height).normalized;
                Vector3 n1 = new Vector3(Mathf.Cos(a1) * height, rBottom - rTop, Mathf.Sin(a1) * height).normalized;
                Vector3 nm = new Vector3(Mathf.Cos(am) * height, rBottom - rTop, Mathf.Sin(am) * height).normalized;
                if (flat) { n0 = nm; n1 = nm; }
                Quad(b0, b1, t1, t0, n0, n1, n1, n0, nm);
                if (rTop > 0.0001f) Tri(basePos + Vector3.up * height, t0, t1, Vector3.up);
                if (capBottom) Tri(basePos, b1, b0, Vector3.down);
            }
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }

    public static class MeshUtil
    {
        public static Mesh Cone(int segments, float rBottom, float rTop, float height, bool flat, bool capBottom, string name = "Cone")
        {
            var mb = new MeshBuilder();
            mb.AddCone(Vector3.zero, segments, rBottom, rTop, height, flat, capBottom);
            return mb.ToMesh(name);
        }
    }
}
