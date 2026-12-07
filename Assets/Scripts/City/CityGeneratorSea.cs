using UnityEngine;

namespace GTZ
{
    /// <summary>Приморские детали: пальмы, широкая лестница-монумент над портом.</summary>
    public partial class CityGenerator
    {
        Material palmTrunkMat, palmLeafMat, palmLeafMat2;

        /// <summary>Пальма: изогнутый ствол из сегментов и поникшие листья. Всё батчится в чанки.</summary>
        void AddPalm(Vector2 p)
        {
            if (palmTrunkMat == null)
            {
                palmTrunkMat = Mats.Get(new Color(0.55f, 0.43f, 0.3f), 0.1f);
                palmLeafMat = Mats.Get(new Color(0.22f, 0.5f, 0.2f), 0.2f);
                palmLeafMat2 = Mats.Get(new Color(0.3f, 0.58f, 0.22f), 0.2f);
            }
            float s = R(0.85f, 1.25f);
            float yaw = R(0f, 360f);
            Quaternion lean = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(R(3f, 9f), 0, 0);
            var trunk = Builder(p, palmTrunkMat);
            Vector3 pos = p.X0Z(0);
            const int segs = 6;
            float segH = 1.25f * s;
            Quaternion rot = Quaternion.Euler(0, yaw, 0);
            for (int i = 0; i < segs; i++)
            {
                float w = Mathf.Lerp(0.42f, 0.28f, i / (float)segs) * s;
                trunk.Box(pos, rot, new Vector3(w, segH * 1.04f, w));
                rot = rot * Quaternion.Euler(R(1f, 3f), 0, 0) * Quaternion.Slerp(Quaternion.identity, lean, 0.25f);
                pos += rot * Vector3.up * segH;
                // кольцо-утолщение (фактура ствола)
                trunk.Box(pos - rot * Vector3.up * 0.1f, rot, new Vector3(w * 1.15f, 0.12f, w * 1.15f));
            }
            Vector3 top = pos;
            var leaves = Builder(p, R() < 0.5f ? palmLeafMat : palmLeafMat2);
            int n = 8;
            for (int k = 0; k < n; k++)
            {
                float a = k * 360f / n + R(-12f, 12f);
                // лист из двух звеньев: сначала вверх-наружу, потом вниз
                Quaternion q1 = Quaternion.Euler(0, a, 0) * Quaternion.Euler(R(55f, 75f), 0, 0);
                float l1 = R(1.6f, 2.1f) * s;
                leaves.Box(top, q1, new Vector3(0.75f * s, l1, 0.06f));
                Vector3 mid = top + q1 * Vector3.up * l1;
                Quaternion q2 = Quaternion.Euler(0, a, 0) * Quaternion.Euler(R(110f, 135f), 0, 0);
                leaves.Box(mid, q2, new Vector3(0.6f * s, R(1.4f, 1.9f) * s, 0.05f));
            }
            // кокосы
            trunk.Box(top - Vector3.up * 0.35f, Quaternion.Euler(0, yaw, 0), new Vector3(0.45f * s, 0.3f * s, 0.45f * s));
            AddCollider(p.X0Z(1.5f), Quaternion.identity, new Vector3(0.45f, 3f, 0.45f));
        }

        /// <summary>Широкая лестница-монумент с площадками и памятником наверху (можно подняться).</summary>
        float Stairs(Transform t)
        {
            var stone = Mats.Get(new Color(0.82f, 0.78f, 0.7f), 0.15f);
            var stoneDark = Mats.Get(new Color(0.62f, 0.6f, 0.56f), 0.2f);
            var bronze = Mats.Get(new Color(0.35f, 0.42f, 0.32f), 0.6f, 0.6f);
            // поднимается в сторону -Z, наверху — площадка с памятником
            const int flights = 8, stepsPerFlight = 8;
            float stepH = 0.16f, stepD = 0.42f, landing = 2.6f;
            float z = 30f, y = 0f;
            for (int f = 0; f < flights; f++)
            {
                float width = Mathf.Lerp(21f, 13f, f / (float)(flights - 1)); // сужается кверху (обратная перспектива)
                for (int s = 0; s < stepsPerFlight; s++)
                {
                    y += stepH;
                    z -= stepD;
                    P(PrimitiveType.Cube, t, 0, y * 0.5f, z, width, y, stepD + 0.02f, stone);
                }
                z -= landing;
                P(PrimitiveType.Cube, t, 0, y * 0.5f, z + landing * 0.5f, width, y, landing + 0.02f, stoneDark);
                // парапеты по бокам
                for (int sd = -1; sd <= 1; sd += 2)
                    P(PrimitiveType.Cube, t, sd * (width * 0.5f + 0.25f), y + 0.4f, z + (landing + stepsPerFlight * stepD) * 0.5f, 0.5f, 0.8f, landing + stepsPerFlight * stepD, stoneDark);
            }
            // верхняя площадка и памятник
            P(PrimitiveType.Cube, t, 0, y * 0.5f, z - 6f, 26f, y, 12f, stoneDark);
            P(PrimitiveType.Cylinder, t, 0, y + 1.2f, z - 6f, 3f, 1.2f, 3f, stone);
            P(PrimitiveType.Capsule, t, 0, y + 3.6f, z - 6f, 0.9f, 1.3f, 0.9f, bronze, false);
            P(PrimitiveType.Sphere, t, 0, y + 5.2f, z - 6f, 0.55f, 0.6f, 0.55f, bronze, false);
            return y + 6f;
        }
    }

    /// <summary>Медленно двигает текстуру воды — лёгкая рябь/волны.</summary>
    public class WaterScroll : MonoBehaviour
    {
        Material m;
        void Start() { var r = GetComponent<Renderer>(); if (r != null) m = r.sharedMaterial; }
        void Update()
        {
            if (m == null) return;
            float t = Time.time;
            m.mainTextureOffset = new Vector2(t * 0.012f, Mathf.Sin(t * 0.3f) * 0.02f + t * 0.006f);
        }
    }
}
