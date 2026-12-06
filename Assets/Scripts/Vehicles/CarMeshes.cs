using System.Collections.Generic;
using UnityEngine;

namespace GTZ
{
    /// <summary>
    /// Кузова машин из профилей (вид сбоку), вытянутых по ширине: капот, лобовое, крыша, багажник —
    /// вместо коробок. Меши кэшируются по типу.
    /// </summary>
    public static class CarMeshes
    {
        public class Set
        {
            public Mesh Body, Glass, Trim;
            public float Bottom, Roof, RoofZ, HeadY, TailY, StripeY;
        }
        static readonly Dictionary<VehicleType, Set> cache = new Dictionary<VehicleType, Set>();

        // Профили задаются как (z, y) — z вперёд, y вверх, в локальных координатах машины (центр кузова ~ 0).
        public static Set Get(VehicleType type, float width, float length)
        {
            Set s;
            if (cache.TryGetValue(type, out s)) return s;
            float L = length * 0.5f, hw = width * 0.5f;
            Vector2[] body, cabin;
            float roofY;
            switch (type)
            {
                case VehicleType.Hatchback:
                    body = new[] { V(-L, -0.36f), V(-L - 0.02f, -0.05f), V(-L, 0.14f), V(-L + 0.1f, 0.3f), V(L - 1.25f, 0.31f), V(L - 0.7f, 0.25f),
                                   V(L - 0.25f, 0.17f), V(L - 0.05f, 0.06f), V(L, -0.1f), V(L - 0.02f, -0.36f) };
                    cabin = new[] { V(-L + 0.14f, 0.31f), V(-L + 0.24f, 0.7f), V(-L + 0.42f, 0.88f), V(L - 2.0f, 0.9f), V(L - 1.7f, 0.82f), V(L - 1.28f, 0.31f) };
                    roofY = 0.88f;
                    break;
                case VehicleType.Suv:
                    body = new[] { V(-L, -0.4f), V(-L - 0.02f, 0.0f), V(-L, 0.32f), V(-L + 0.1f, 0.48f), V(L - 1.15f, 0.49f), V(L - 0.55f, 0.45f),
                                   V(L - 0.2f, 0.38f), V(L - 0.04f, 0.22f), V(L, -0.05f), V(L - 0.03f, -0.4f) };
                    cabin = new[] { V(-L + 0.14f, 0.49f), V(-L + 0.22f, 0.95f), V(-L + 0.36f, 1.13f), V(L - 1.85f, 1.15f), V(L - 1.6f, 1.06f), V(L - 1.2f, 0.49f) };
                    roofY = 1.14f;
                    break;
                case VehicleType.Minibus:
                    body = new[] { V(-L, -0.62f), V(-L, 0.5f), V(L - 0.35f, 0.5f), V(L, 0.2f), V(L, -0.62f) };
                    cabin = new[] { V(-L + 0.05f, 0.5f), V(-L + 0.07f, 1.3f), V(-L + 0.16f, 1.4f), V(L - 1.0f, 1.41f), V(L - 0.8f, 1.3f), V(L - 0.3f, 0.5f) };
                    roofY = 1.4f;
                    break;
                default: // седан и полиция
                    body = new[] { V(-L, -0.36f), V(-L - 0.02f, -0.1f), V(-L, 0.1f), V(-L + 0.12f, 0.24f), V(-L + 0.45f, 0.3f), V(-L + 0.95f, 0.31f),
                                   V(L - 1.45f, 0.29f), V(L - 0.8f, 0.24f), V(L - 0.3f, 0.16f), V(L - 0.06f, 0.06f), V(L, -0.1f), V(L - 0.02f, -0.36f) };
                    cabin = new[] { V(-L + 0.98f, 0.31f), V(-L + 1.3f, 0.66f), V(-L + 1.6f, 0.8f), V(L - 2.3f, 0.83f), V(L - 1.95f, 0.76f), V(L - 1.48f, 0.29f) };
                    roofY = 0.82f;
                    break;
            }
            s = new Set();
            s.Bottom = body[0].y;
            s.Roof = roofY + 0.05f;
            s.RoofZ = (cabin[2].x + cabin[3].x) * 0.5f;
            s.HeadY = Mathf.Lerp(body[body.Length - 1].y, body[body.Length - 2].y, 0.72f);
            s.TailY = Mathf.Lerp(body[0].y, body[1].y, 0.8f);
            s.StripeY = Mathf.Lerp(body[0].y, cabin[0].y, 0.55f);
            var mb = new MeshBuilder();
            Extrude(mb, body, hw, hw * 0.95f);
            // B-стойка (между передней и задней дверью) цвета кузова
            float cy0 = cabin[0].y, cy1 = roofY;
            float bz = Mathf.Lerp(cabin[1].x, cabin[cabin.Length - 2].x, type == VehicleType.Minibus ? 0.8f : 0.47f);
            for (int sd = -1; sd <= 1; sd += 2)
                mb.Box(new Vector3(sd * hw * 0.86f, cy0, bz), Quaternion.identity, new Vector3(hw * 0.2f, cy1 - cy0, 0.12f));
            // Крыша цвета кузова
            float rz0 = cabin[2].x + 0.03f, rz1 = cabin[3].x - 0.03f;
            Extrude(mb, new[] { V(rz0, roofY - 0.01f), V(rz0 + 0.03f, roofY + 0.05f), V(rz1 - 0.03f, roofY + 0.05f), V(rz1, roofY - 0.01f) }, hw * 0.8f, hw * 0.8f);
            s.Body = mb.Build(type + "_body");
            var gb = new MeshBuilder();
            Extrude(gb, cabin, hw * 0.94f, hw * 0.8f);
            s.Glass = gb.Build(type + "_glass");
            var tb = new MeshBuilder();
            // Бамперы и пороги
            tb.Box(new Vector3(0, -0.36f, L - 0.06f), Quaternion.identity, new Vector3(width * 1.02f, 0.2f, 0.18f));
            tb.Box(new Vector3(0, -0.36f, -L + 0.06f), Quaternion.identity, new Vector3(width * 1.02f, 0.2f, 0.18f));
            tb.Box(new Vector3(0, -0.38f, 0), Quaternion.identity, new Vector3(width * 1.01f, 0.1f, length * 0.6f));
            // Колёсные арки (тёмные полукруги на боковинах) и линии дверей
            float wz = length * 0.5f - 0.75f, wy = -0.05f;
            for (int sd = -1; sd <= 1; sd += 2)
            {
                float x = sd * (hw * 1.0f + 0.006f);
                for (int w = -1; w <= 1; w += 2)
                {
                    Vector3 cc = new Vector3(x, wy, w * wz);
                    const int seg = 10;
                    const float rz = 0.44f;
                    float ry = Mathf.Clamp(Mathf.Min(TopAt(body, w * wz - rz), TopAt(body, w * wz + rz)) - 0.07f - wy, 0.2f, 0.44f);
                    for (int k = 0; k < seg; k++)
                    {
                        float a0 = Mathf.PI * k / seg, a1 = Mathf.PI * (k + 1) / seg;
                        Vector3 p0 = cc + new Vector3(0, Mathf.Sin(a0) * ry, Mathf.Cos(a0) * rz);
                        Vector3 p1 = cc + new Vector3(0, Mathf.Sin(a1) * ry, Mathf.Cos(a1) * rz);
                        TriFacing(tb, cc, p0, p1, sd < 0 ? Vector3.left : Vector3.right);
                    }
                }
                if (type != VehicleType.Minibus)
                {
                    float dz0 = cabin[0].x + 0.1f, dz1 = bz;
                    tb.Box(new Vector3(x, body[0].y + 0.08f, dz0), Quaternion.identity, new Vector3(0.012f, cabin[0].y - body[0].y - 0.12f, 0.025f));
                    tb.Box(new Vector3(x, body[0].y + 0.08f, dz1), Quaternion.identity, new Vector3(0.012f, cabin[0].y - body[0].y - 0.12f, 0.025f));
                    // ручки дверей
                    tb.Box(new Vector3(x, cabin[0].y - 0.12f, dz1 + 0.35f), Quaternion.identity, new Vector3(0.03f, 0.04f, 0.2f));
                    tb.Box(new Vector3(x, cabin[0].y - 0.12f, dz1 - 0.6f), Quaternion.identity, new Vector3(0.03f, 0.04f, 0.2f));
                }
            }
            s.Trim = tb.Build(type + "_trim");
            cache[type] = s;
            return s;
        }

        static Vector2 V(float z, float y) { return new Vector2(z, y); }

        /// <summary>Высота верхней кромки профиля в точке z.</summary>
        static float TopAt(Vector2[] prof, float z)
        {
            float best = float.MinValue;
            for (int i = 0; i < prof.Length; i++)
            {
                Vector2 a = prof[i], b = prof[(i + 1) % prof.Length];
                if ((a.x - z) * (b.x - z) > 0f || Mathf.Abs(b.x - a.x) < 1e-4f) continue;
                float t = (z - a.x) / (b.x - a.x);
                best = Mathf.Max(best, Mathf.Lerp(a.y, b.y, t));
            }
            return best == float.MinValue ? 0f : best;
        }

        /// <summary>
        /// Вытягивает профиль вдоль X. Нижние точки на ширине hwBottom, верхние сужаются до hwTop (завал боковин).
        /// </summary>
        static void Extrude(MeshBuilder mb, Vector2[] prof, float hwBottom, float hwTop)
        {
            float minY = float.MaxValue, maxY = float.MinValue;
            Vector2 c = Vector2.zero;
            foreach (var p in prof) { minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y); c += p; }
            c /= prof.Length;
            int n = prof.Length;
            var left = new Vector3[n];
            var right = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float t = maxY > minY ? (prof[i].y - minY) / (maxY - minY) : 0f;
                float hw = Mathf.Lerp(hwBottom, hwTop, t);
                left[i] = new Vector3(-hw, prof[i].y, prof[i].x);
                right[i] = new Vector3(hw, prof[i].y, prof[i].x);
            }
            float cy = c.y, cz = c.x;
            // Боковины — веер из центра (профили звёздные относительно центра)
            Vector3 cl = new Vector3(-Mathf.Lerp(hwBottom, hwTop, 0.5f), cy, cz), cr = new Vector3(-cl.x, cy, cz);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                TriFacing(mb, cl, left[i], left[j], Vector3.left);
                TriFacing(mb, cr, right[i], right[j], Vector3.right);
                // Обод между боковинами
                Vector3 mid = (left[i] + left[j] + right[i] + right[j]) * 0.25f;
                Vector3 outward = new Vector3(0, mid.y - cy, mid.z - cz);
                QuadFacing(mb, left[i], left[j], right[j], right[i], outward);
            }
        }

        static void TriFacing(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c, Vector3 dir)
        {
            Vector3 nrm = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(nrm, dir) < 0f) { var t = b; b = c; c = t; }
            mb.Tri(a, b, c, Vector2.zero, Vector2.up, Vector2.one);
        }

        static void QuadFacing(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 dir)
        {
            Vector3 nrm = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(nrm, dir) < 0f) { var t = b; b = d; d = t; }
            mb.Quad(a, b, c, d, Vector2.zero, Vector2.one);
        }
    }
}
