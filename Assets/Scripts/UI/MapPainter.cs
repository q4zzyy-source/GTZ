using UnityEngine;

namespace GTZ
{
    /// <summary>
    /// Рисует карту города в обычную Texture2D прямо из данных (вода, парки, здания, улицы).
    /// В отличие от снимка камерой в RenderTexture, такая текстура не «теряется» при смене
    /// полноэкранного режима — поэтому карта больше не бывает пустой.
    /// </summary>
    public static class MapPainter
    {
        static Color32[] px;
        static int S;
        static float half;

        static readonly Color32 Ground = new Color32(27, 31, 35, 255);
        static readonly Color32 Lawn = new Color32(33, 48, 40, 255);
        static readonly Color32 Park = new Color32(36, 66, 48, 255);
        static readonly Color32 Forest = new Color32(28, 54, 38, 255);
        static readonly Color32 Water = new Color32(38, 86, 128, 255);
        static readonly Color32 House = new Color32(52, 55, 61, 255);
        static readonly Color32 Block = new Color32(62, 66, 74, 255);
        static readonly Color32 Street = new Color32(122, 128, 138, 255);
        static readonly Color32 Main = new Color32(236, 228, 210, 255);
        static readonly Color32 Sand = new Color32(150, 132, 96, 255);
        static readonly Color32 Pier = new Color32(88, 92, 100, 255);
        static readonly Color32 Casing = new Color32(14, 16, 18, 255);
        static readonly Color32 Walk = new Color32(104, 96, 84, 255);

        public static Texture2D Paint(CityGenerator city, int size, float worldHalf)
        {
            S = size;
            half = worldHalf;
            px = new Color32[S * S];
            for (int i = 0; i < px.Length; i++) px[i] = Ground;
            var map = city.Map;

            if (map.areas != null)
                foreach (var a in map.areas)
                    if (a.type != "beach" && a.type != "pier") Poly(a.pts, a.tris, a.type == "forest" ? Forest : (a.type == "park" ? Park : Lawn));
            if (map.parks != null)
                foreach (var p in map.parks)
                {
                    Rect r = p.Rect;
                    Quad(new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax), new Vector2(r.xMax, r.yMin), p.forest ? Forest : Park);
                }
            if (map.water != null)
                foreach (var w in map.water) Poly(w.pts, w.tris, Water);
            if (map.waterLines != null)
                foreach (var l in map.waterLines)
                    for (int i = 0; i < l.Count - 1; i++) Seg(l.P(i), l.P(i + 1), Mathf.Max(l.width * 0.5f, half / S), Water);
            if (map.river != null && map.river.Length >= 4)
                for (int i = 0; i + 3 < map.river.Length; i += 2)
                    Seg(new Vector2(map.river[i], map.river[i + 1]), new Vector2(map.river[i + 2], map.river[i + 3]), map.riverWidth * 0.5f, Water);
            // пляжи и пирсы поверх воды
            if (map.areas != null)
                foreach (var a in map.areas)
                    if (a.type == "beach" || a.type == "pier") Poly(a.pts, a.tris, a.type == "beach" ? Sand : Pier);
            if (map.buildings != null)
                foreach (var b in map.buildings) Poly(b.pts, b.tris, b.kind == 3 ? House : Block);

            float minW = half / S * 1.2f; // не тоньше ~1 пикселя
            foreach (var s in city.Segs)
                if (!s.Road.IsMain) Seg(s.A, s.B, Mathf.Max(s.HalfWidth * 0.8f, minW), s.Road.IsPedestrian ? Walk : Street);
            foreach (var s in city.Segs)
                if (s.Road.IsMain) Seg(s.A, s.B, Mathf.Max(s.HalfWidth, minW * 1.5f) + minW * 1.2f, Casing);
            foreach (var s in city.Segs)
                if (s.Road.IsMain) Seg(s.A, s.B, Mathf.Max(s.HalfWidth, minW * 1.5f), Main);

            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true);
            tex.name = "CityMap";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 2;
            tex.SetPixels32(px);
            tex.Apply(true, false);
            px = null;
            return tex;
        }

        static Vector2 ToPx(Vector2 w)
        {
            return new Vector2((w.x + half) / (2f * half) * S, (w.y + half) / (2f * half) * S);
        }

        static void Poly(float[] pts, int[] tris, Color32 c)
        {
            if (pts == null || tris == null) return;
            for (int t = 0; t + 2 < tris.Length; t += 3)
                Tri(new Vector2(pts[tris[t] * 2], pts[tris[t] * 2 + 1]),
                    new Vector2(pts[tris[t + 1] * 2], pts[tris[t + 1] * 2 + 1]),
                    new Vector2(pts[tris[t + 2] * 2], pts[tris[t + 2] * 2 + 1]), c);
        }

        static void Seg(Vector2 a, Vector2 b, float hw, Color32 c)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;
            Vector2 dir = d / len, r = new Vector2(dir.y, -dir.x) * hw;
            a -= dir * hw * 0.5f; b += dir * hw * 0.5f;
            Quad(a - r, b - r, b + r, a + r, c);
        }

        static void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 col)
        {
            Tri(a, b, c, col);
            Tri(a, c, d, col);
        }

        // Заливка треугольника построчно (мировые координаты → пиксели)
        static void Tri(Vector2 wa, Vector2 wb, Vector2 wc, Color32 c)
        {
            Vector2 a = ToPx(wa), b = ToPx(wb), p = ToPx(wc);
            float minY = Mathf.Min(a.y, Mathf.Min(b.y, p.y)), maxY = Mathf.Max(a.y, Mathf.Max(b.y, p.y));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(minY)), y1 = Mathf.Min(S - 1, Mathf.CeilToInt(maxY));
            for (int y = y0; y <= y1; y++)
            {
                float fy = y + 0.5f;
                float xa = float.MaxValue, xb = float.MinValue;
                Edge(a, b, fy, ref xa, ref xb);
                Edge(b, p, fy, ref xa, ref xb);
                Edge(p, a, fy, ref xa, ref xb);
                if (xa > xb) continue;
                int x0 = Mathf.Max(0, Mathf.RoundToInt(xa)), x1 = Mathf.Min(S - 1, Mathf.RoundToInt(xb) - 1);
                if (x1 < x0 && x0 < S) x1 = x0; // тонкие объекты — хотя бы пиксель
                int row = y * S;
                for (int x = x0; x <= x1; x++) px[row + x] = c;
            }
        }

        static void Edge(Vector2 p, Vector2 q, float y, ref float xa, ref float xb)
        {
            if ((p.y > y) == (q.y > y)) return;
            float x = p.x + (y - p.y) / (q.y - p.y) * (q.x - p.x);
            if (x < xa) xa = x;
            if (x > xb) xb = x;
        }
    }
}
