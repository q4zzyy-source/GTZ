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
                    body = new[] { V(-L, -0.36f), V(-L, 0.12f), V(-L + 0.12f, 0.3f), V(L - 1.25f, 0.3f), V(L - 0.3f, 0.18f), V(L, 0.02f), V(L, -0.36f) };
                    cabin = new[] { V(-L + 0.14f, 0.3f), V(-L + 0.32f, 0.86f), V(L - 1.9f, 0.88f), V(L - 1.28f, 0.3f) };
                    roofY = 0.88f;
                    break;
                case VehicleType.Suv:
                    body = new[] { V(-L, -0.4f), V(-L, 0.3f), V(-L + 0.1f, 0.48f), V(L - 1.15f, 0.48f), V(L - 0.25f, 0.4f), V(L, 0.2f), V(L, -0.4f) };
                    cabin = new[] { V(-L + 0.14f, 0.48f), V(-L + 0.3f, 1.12f), V(L - 1.75f, 1.14f), V(L - 1.2f, 0.48f) };
                    roofY = 1.14f;
                    break;
                case VehicleType.Minibus:
                    body = new[] { V(-L, -0.62f), V(-L, 0.5f), V(L - 0.35f, 0.5f), V(L, 0.2f), V(L, -0.62f) };
                    cabin = new[] { V(-L + 0.05f, 0.5f), V(-L + 0.08f, 1.38f), V(L - 0.9f, 1.4f), V(L - 0.3f, 0.5f) };
                    roofY = 1.4f;
                    break;
                default: // седан и полиция
                    body = new[] { V(-L, -0.36f), V(-L, 0.08f), V(-L + 0.2f, 0.28f), V(-L + 0.95f, 0.3f), V(L - 1.45f, 0.28f), V(L - 0.3f, 0.17f), V(L, 0.0f), V(L, -0.36f) };
                    cabin = new[] { V(-L + 0.98f, 0.3f), V(-L + 1.55f, 0.8f), V(L - 2.05f, 0.82f), V(L - 1.48f, 0.28f) };
                    roofY = 0.82f;
                    break;
            }
            s = new Set();
            s.Bottom = body[0].y;
            s.Roof = roofY + 0.05f;
            s.RoofZ = (cabin[1].x + cabin[2].x) * 0.5f;
            s.HeadY = Mathf.Lerp(body[body.Length - 1].y, body[body.Length - 2].y, 0.72f);
            s.TailY = Mathf.Lerp(body[0].y, body[1].y, 0.8f);
            s.StripeY = Mathf.Lerp(body[0].y, cabin[0].y, 0.55f);
            var mb = new MeshBuilder();
            Extrude(mb, body, hw, hw);
            // Крыша цвета кузова
            float rz0 = cabin[1].x + 0.05f, rz1 = cabin[2].x - 0.05f;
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
            s.Trim = tb.Build(type + "_trim");
            cache[type] = s;
            return s;
        }

        static Vector2 V(float z, float y) { return new Vector2(z, y); }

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
