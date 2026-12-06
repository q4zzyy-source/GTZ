using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GTZ
{
    /// <summary>
    /// Собирает много простых коробок/квадов в один меш (один draw call на материал и чанк).
    /// Порядок вершин квада: BL, TL, TR, BR — по часовой стрелке, если смотреть на лицевую сторону.
    /// </summary>
    public class MeshBuilder
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> t = new List<int>();

        public int VertexCount { get { return v.Count; } }

        public void Quad(Vector3 bl, Vector3 tl, Vector3 tr, Vector3 br, Vector2 uvBL, Vector2 uvTR)
        {
            Quad(bl, tl, tr, br, uvBL, new Vector2(uvBL.x, uvTR.y), uvTR, new Vector2(uvTR.x, uvBL.y));
        }

        public void Quad(Vector3 bl, Vector3 tl, Vector3 tr, Vector3 br, Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3)
        {
            int i = v.Count;
            Vector3 nn = Vector3.Cross(tl - bl, tr - bl).normalized;
            v.Add(bl); v.Add(tl); v.Add(tr); v.Add(br);
            n.Add(nn); n.Add(nn); n.Add(nn); n.Add(nn);
            uv.Add(u0); uv.Add(u1); uv.Add(u2); uv.Add(u3);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
            t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            int i = v.Count;
            Vector3 nn = Vector3.Cross(b - a, c - a).normalized;
            v.Add(a); v.Add(b); v.Add(c);
            n.Add(nn); n.Add(nn); n.Add(nn);
            uv.Add(ua); uv.Add(ub); uv.Add(uc);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        /// <summary>Плоский квад на высоте y вдоль отрезка a→b (дорога). UV: u поперёк, v вдоль (длина / vScale).</summary>
        public void Strip(Vector2 a, Vector2 b, float halfWidth, float y, float vScale, float extend)
        {
            Vector2 d = (b - a);
            float len = d.magnitude;
            if (len < 0.01f) return;
            d /= len;
            a -= d * extend; b += d * extend; len += extend * 2f;
            Vector2 r = new Vector2(d.y, -d.x);
            Vector3 bl = (a - r * halfWidth).X0Z(y), br = (a + r * halfWidth).X0Z(y);
            Vector3 tl = (b - r * halfWidth).X0Z(y), tr = (b + r * halfWidth).X0Z(y);
            Quad(bl, tl, tr, br, new Vector2(0, 0), new Vector2(0, len / vScale), new Vector2(1, len / vScale), new Vector2(1, 0));
        }

        /// <summary>То же, но UV в мировых координатах (для тротуаров/воды — без мерцания на пересечениях).</summary>
        public void StripWorldUV(Vector2 a, Vector2 b, float halfWidth, float y, float uvScale, float extend)
        {
            Vector2 d = (b - a);
            float len = d.magnitude;
            if (len < 0.01f) return;
            d /= len;
            a -= d * extend; b += d * extend;
            Vector2 r = new Vector2(d.y, -d.x);
            Vector2 pbl = a - r * halfWidth, pbr = a + r * halfWidth, ptl = b - r * halfWidth, ptr = b + r * halfWidth;
            Quad(pbl.X0Z(y), ptl.X0Z(y), ptr.X0Z(y), pbr.X0Z(y),
                pbl / uvScale, ptl / uvScale, ptr / uvScale, pbr / uvScale);
        }

        public void RectWorldUV(Vector2 center, Vector2 size, float y, float uvScale)
        {
            Vector2 h = size * 0.5f;
            Vector2 bl = center + new Vector2(-h.x, -h.y), tl = center + new Vector2(-h.x, h.y);
            Vector2 tr = center + new Vector2(h.x, h.y), br = center + new Vector2(h.x, -h.y);
            Quad(bl.X0Z(y), tl.X0Z(y), tr.X0Z(y), br.X0Z(y), bl / uvScale, tl / uvScale, tr / uvScale, br / uvScale);
        }

        public void DiskWorldUV(Vector2 center, float radius, float y, float uvScale, int seg = 32)
        {
            Vector3 c = center.X0Z(y);
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector2 p0 = center + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * radius;
                Vector2 p1 = center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * radius;
                Tri(c, p1.X0Z(y), p0.X0Z(y), center / uvScale, p1 / uvScale, p0 / uvScale);
            }
        }

        /// <summary>4 стены коробки. basePos — центр основания. UV: метры / uvScale (окна 4м x 3м).</summary>
        public void BoxWalls(Vector3 basePos, Quaternion rot, Vector3 size, Vector2 uvScale, float uOffset = 0f)
        {
            float hx = size.x * 0.5f, hz = size.z * 0.5f;
            Face(basePos, rot, Vector3.forward, hz, size.x, size.y, uvScale, uOffset);
            Face(basePos, rot, Vector3.back, hz, size.x, size.y, uvScale, uOffset);
            Face(basePos, rot, Vector3.right, hx, size.z, size.y, uvScale, uOffset);
            Face(basePos, rot, Vector3.left, hx, size.z, size.y, uvScale, uOffset);
        }

        void Face(Vector3 basePos, Quaternion rot, Vector3 nLocal, float ext, float width, float height, Vector2 uvScale, float uOff)
        {
            Vector3 r = Vector3.Cross(Vector3.up, -nLocal);
            Vector3 c = nLocal * ext;
            Vector3 bl = c - r * width * 0.5f, br = c + r * width * 0.5f;
            Vector3 tl = bl + Vector3.up * height, tr = br + Vector3.up * height;
            Quad(basePos + rot * bl, basePos + rot * tl, basePos + rot * tr, basePos + rot * br,
                new Vector2(uOff, 0), new Vector2(uOff + width / uvScale.x, height / uvScale.y));
        }

        public void BoxTop(Vector3 basePos, Quaternion rot, Vector3 size, float uvScale)
        {
            float hx = size.x * 0.5f, hz = size.z * 0.5f, y = size.y;
            Quad(basePos + rot * new Vector3(-hx, y, -hz), basePos + rot * new Vector3(-hx, y, hz),
                basePos + rot * new Vector3(hx, y, hz), basePos + rot * new Vector3(hx, y, -hz),
                Vector2.zero, new Vector2(size.x / uvScale, size.z / uvScale));
        }

        /// <summary>Двускатная крыша над коробкой size (конёк вдоль локальной оси Z).</summary>
        public void GableRoof(Vector3 basePos, Quaternion rot, Vector3 size, float roofH)
        {
            float hx = size.x * 0.5f + 0.4f, hz = size.z * 0.5f + 0.4f, y = size.y, top = y + roofH;
            Vector2 u0 = Vector2.zero, u1 = new Vector2(1, 1);
            Quad(basePos + rot * new Vector3(-hx, y, hz), basePos + rot * new Vector3(0, top, hz),
                basePos + rot * new Vector3(0, top, -hz), basePos + rot * new Vector3(-hx, y, -hz), u0, u1);
            Quad(basePos + rot * new Vector3(hx, y, -hz), basePos + rot * new Vector3(0, top, -hz),
                basePos + rot * new Vector3(0, top, hz), basePos + rot * new Vector3(hx, y, hz), u0, u1);
            hz -= 0.4f; hx -= 0.4f;
            Tri(basePos + rot * new Vector3(hx, y, hz), basePos + rot * new Vector3(0, top, hz), basePos + rot * new Vector3(-hx, y, hz),
                Vector2.zero, new Vector2(0.5f, 1), new Vector2(1, 0));
            Tri(basePos + rot * new Vector3(-hx, y, -hz), basePos + rot * new Vector3(0, top, -hz), basePos + rot * new Vector3(hx, y, -hz),
                Vector2.zero, new Vector2(0.5f, 1), new Vector2(1, 0));
        }

        /// <summary>Полная коробка (стены + верх) с UV 0..1 на грань.</summary>
        public void Box(Vector3 basePos, Quaternion rot, Vector3 size)
        {
            BoxWalls(basePos, rot, size, new Vector2(size.x, size.y));
            BoxTop(basePos, rot, size, Mathf.Max(size.x, 0.01f));
        }

        public Mesh Build(string name)
        {
            var m = new Mesh();
            m.name = name;
            m.indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        public GameObject ToGameObject(string name, Material mat, Transform parent, bool castShadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = Build(name);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }
    }
}
