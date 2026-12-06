using System.Collections.Generic;
using UnityEngine;

namespace GTZ
{
    /// <summary>Процедурные текстуры: окна, асфальт, плитка, иконки HUD. Никаких внешних ассетов.</summary>
    public static class Tex
    {
        public static Texture2D White, Window, Road, RoadSmall, Paving, Sidewalk, Grass, Water, Sand;
        public static Texture2D Star, Circle, Arrow, HGradient, VGradient;
        static bool inited;

        public static void Init()
        {
            if (inited) return;
            inited = true;
            White = Make("white", 4, 4, (x, y) => Color.white, false, false);
            Window = Make("window", 64, 64, WindowPx);
            Road = Make("road", 64, 256, (x, y) => RoadPx(x, y, true));
            RoadSmall = Make("roadSmall", 64, 256, (x, y) => RoadPx(x, y, false));
            Paving = Make("paving", 64, 64, PavingPx);
            Sidewalk = Make("sidewalk", 64, 64, SidewalkPx);
            Grass = Make("grass", 128, 128, GrassPx);
            Sand = Make("sand", 64, 64, (x, y) => { float n = Noise(x, y, 11) * 0.08f; return C(0.78f + n, 0.7f + n, 0.52f + n); });
            Water = Make("water", 64, 64, (x, y) => { float n = Noise(x / 2, y / 2, 7) * 0.06f; return C(0.15f + n, 0.36f + n, 0.45f + n); });
            Star = Make("star", 64, 64, (x, y) => Shape(x, y, StarPoly()), false, true);
            Circle = Make("circle", 64, 64, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32, 32));
                return new Color(1, 1, 1, Mathf.Clamp01(30f - d));
            }, false, true);
            Arrow = Make("arrow", 64, 64, (x, y) => Shape(x, y, new[] {
                new Vector2(32, 61), new Vector2(55, 5), new Vector2(32, 18), new Vector2(9, 5) }), false, true);
            HGradient = Make("hgrad", 256, 1, (x, y) => new Color(1, 1, 1, Mathf.Pow(1f - x / 255f, 1.4f)), false, false);
            VGradient = Make("vgrad", 1, 256, (x, y) => Color.Lerp(new Color(0.18f, 0.03f, 0.25f), new Color(0.95f, 0.38f, 0.45f), y / 255f), false, false);
        }

        static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }

        public static float Noise(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0xFFFF) / 65535f;
            }
        }

        static Texture2D Make(string name, int w, int h, System.Func<int, int, Color> f, bool repeat = true, bool mip = true)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, mip);
            t.name = name;
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = f(x, y);
            t.SetPixels(px);
            t.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.anisoLevel = repeat ? 4 : 0;
            t.Apply(mip, false);
            return t;
        }

        static Color WindowPx(int x, int y)
        {
            float n = 0.93f + Noise(x, y, 1) * 0.07f;
            if (y < 3) return C(0.72f * n, 0.72f * n, 0.72f * n);
            bool inWin = x >= 14 && x < 50 && y >= 16 && y < 52;
            if (!inWin) return C(n, n, n);
            bool frame = x < 16 || x >= 48 || y < 18 || y >= 50 || (x >= 31 && x < 33);
            if (frame) return C(0.9f, 0.9f, 0.88f);
            float g = (y - 18) / 32f * 0.12f;
            return C(0.2f + g, 0.27f + g, 0.36f + g);
        }

        static Color RoadPx(int x, int y, bool edges)
        {
            float a = 0.19f + Noise(x, y, 2) * 0.06f;
            Color c = C(a, a, a * 1.04f);
            if (x >= 30 && x < 34 && y < 128) c = C(0.88f, 0.88f, 0.85f);
            if (edges && ((x >= 3 && x < 5) || (x >= 59 && x < 61))) c = C(0.82f, 0.82f, 0.8f);
            return c;
        }

        static Color PavingPx(int x, int y)
        {
            if (x % 16 == 0 || y % 16 == 0) return C(0.42f, 0.4f, 0.38f);
            float t = Noise(x / 16, y / 16, 3) * 0.12f + Noise(x, y, 4) * 0.04f;
            return C(0.66f + t, 0.6f + t, 0.54f + t);
        }

        static Color SidewalkPx(int x, int y)
        {
            if (x % 32 == 0 || y % 32 == 0) return C(0.48f, 0.48f, 0.48f);
            float t = Noise(x / 32, y / 32, 5) * 0.06f + Noise(x, y, 6) * 0.05f;
            return C(0.62f + t, 0.62f + t, 0.6f + t);
        }

        static Color GrassPx(int x, int y)
        {
            float big = Noise(x / 8, y / 8, 8) * 0.07f;
            float n = Noise(x, y, 9) * 0.08f;
            return C(0.25f + big + n * 0.5f, 0.42f + big + n, 0.18f + n * 0.4f);
        }

        static Vector2[] StarPoly()
        {
            var pts = new List<Vector2>();
            for (int k = 0; k < 10; k++)
            {
                float ang = (90f + k * 36f) * Mathf.Deg2Rad;
                float r = (k % 2 == 0) ? 30f : 12.5f;
                pts.Add(new Vector2(32 + Mathf.Cos(ang) * r, 32 + Mathf.Sin(ang) * r));
            }
            return pts.ToArray();
        }

        static Color Shape(int x, int y, Vector2[] poly)
        {
            int inside = 0;
            for (int sy = 0; sy < 3; sy++)
                for (int sx = 0; sx < 3; sx++)
                    if (PointInPoly(new Vector2(x + (sx + 0.5f) / 3f, y + (sy + 0.5f) / 3f), poly)) inside++;
            return new Color(1, 1, 1, inside / 9f);
        }

        public static bool PointInPoly(Vector2 p, Vector2[] poly)
        {
            bool c = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if (((poly[i].y > p.y) != (poly[j].y > p.y)) &&
                    (p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x))
                    c = !c;
            }
            return c;
        }
    }

    /// <summary>Кэш материалов на стандартном шейдере.</summary>
    public static class Mats
    {
        static Material template;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        static Material Template
        {
            get
            {
                if (template != null) return template;
                Shader sh = Shader.Find("Standard");
                if (sh != null) template = new Material(sh);
                else
                {
                    var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    template = new Material(g.GetComponent<Renderer>().sharedMaterial);
                    Object.DestroyImmediate(g);
                }
                return template;
            }
        }

        public static Material Get(Color c, float smooth = 0.12f, float metal = 0f, Texture tex = null, float emission = 0f)
        {
            string key = string.Format("{0:F3}_{1:F3}_{2:F3}_{3:F3}_{4:F2}_{5:F2}_{6}_{7:F2}",
                c.r, c.g, c.b, c.a, smooth, metal, tex != null ? tex.name : "-", emission);
            Material m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            m = Create(c, smooth, metal, tex, emission);
            cache[key] = m;
            return m;
        }

        /// <summary>Отдельный (не кэшируемый) материал — для мигалок и т.п.</summary>
        public static Material Create(Color c, float smooth = 0.12f, float metal = 0f, Texture tex = null, float emission = 0f)
        {
            var m = new Material(Template);
            m.color = c;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (tex != null) m.mainTexture = tex;
            if (emission > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            return m;
        }
    }
}
