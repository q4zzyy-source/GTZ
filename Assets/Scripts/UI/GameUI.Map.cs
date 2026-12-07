using System.Collections.Generic;
using UnityEngine;

namespace GTZ
{
    /// <summary>
    /// Полноэкранная карта города (M): перетаскивание, масштаб к курсору, легенда, иконки мест,
    /// названия улиц, подсказка под курсором, метка с GPS-маршрутом по дорогам.
    /// </summary>
    public partial class GameUI
    {
        float mapZoom = 2.5f;
        Vector2 mapCenter = new Vector2(0.5f, 0.5f); // нормализованные координаты текстуры (x вправо, y вниз)
        bool mapWasOpen, mapDragging, mapMoved;
        Vector2 mapDragStart;

        struct StreetLabel { public string Name; public Vector3 Pos; public float Angle; public bool Main; }
        List<StreetLabel> streetLabels;
        readonly List<Rect> placedLabels = new List<Rect>();

        static readonly Color GpsColor = new Color(0.62f, 0.4f, 1f);
        static readonly Color MapBg = new Color(0.106f, 0.122f, 0.137f);

        // ---------------------------------------------------------------- GPS

        public static class Gps
        {
            public static bool HasTarget;
            public static Vector3 Target;
            public static readonly List<Vector3> Route = new List<Vector3>();
            public static float Length;
            static float nextCalc;

            public static void Set(Vector3 world)
            {
                HasTarget = true;
                Target = world;
                nextCalc = 0f;
                Update(true);
            }

            public static void Clear() { HasTarget = false; Route.Clear(); Length = 0f; }

            public static void Update(bool force = false)
            {
                var gm = GameManager.I;
                if (!HasTarget || gm == null || gm.Graph == null) return;
                Vector3 from = gm.FocusPoint;
                if (Vector2.Distance(from.XZ(), Target.XZ()) < 25f)
                {
                    Clear();
                    if (I != null) I.Notify("Ви на місці.");
                    return;
                }
                if (!force && Time.unscaledTime < nextCalc) return;
                nextCalc = Time.unscaledTime + 1.5f;
                Route.Clear();
                var a = gm.Graph.NearestNode(from);
                var b = gm.Graph.NearestNode(Target);
                var path = gm.Graph.FindPath(a, b, 30000);
                Route.Add(from);
                if (path != null) foreach (var n in path) Route.Add(n.Pos3);
                Route.Add(Target);
                Length = 0f;
                for (int i = 0; i < Route.Count - 1; i++) Length += Vector3.Distance(Route[i], Route[i + 1]);
            }
        }

        static string FormatDist(float m)
        {
            return m >= 1000f ? (m / 1000f).ToString("0.0") + " км" : Mathf.RoundToInt(m / 10f) * 10 + " м";
        }

        // ---------------------------------------------------------------- markers

        struct LmStyle { public Color Col; public string Glyph; public string Label; }

        static LmStyle StyleFor(string type)
        {
            switch (type)
            {
                case "police": return new LmStyle { Col = new Color(0.25f, 0.5f, 1f), Glyph = "П", Label = "Поліція" };
                case "hospital": return new LmStyle { Col = new Color(0.95f, 0.25f, 0.3f), Glyph = "+", Label = "Лікарня" };
                case "mall": return new LmStyle { Col = new Color(0.75f, 0.4f, 0.95f), Glyph = "₴", Label = "Магазини" };
                case "market": return new LmStyle { Col = new Color(1f, 0.6f, 0.15f), Glyph = "Р", Label = "Ринок" };
                case "stadium": return new LmStyle { Col = new Color(0.3f, 0.8f, 0.4f), Glyph = "С", Label = "Стадіон" };
                case "museum": return new LmStyle { Col = new Color(0.3f, 0.85f, 0.95f), Glyph = "М", Label = "Музей" };
                case "cathedral": return new LmStyle { Col = new Color(1f, 0.82f, 0.3f), Glyph = "Х", Label = "Храм" };
                case "theatre": return new LmStyle { Col = new Color(0.95f, 0.45f, 0.65f), Glyph = "Т", Label = "Театр" };
                case "station": return new LmStyle { Col = new Color(0.6f, 0.65f, 0.7f), Glyph = "В", Label = "Вокзал" };
                case "stairs": return new LmStyle { Col = new Color(0.95f, 0.85f, 0.6f), Glyph = "Л", Label = "Сходи" };
                case "plaza": return new LmStyle { Col = new Color(0.9f, 0.9f, 0.9f), Glyph = "•", Label = "Площа" };
                default: return new LmStyle { Col = new Color(0.8f, 0.75f, 0.6f), Glyph = "!", Label = "Пам'ятка" };
            }
        }

        void Marker(Vector2 c, float r, Color col, string glyph)
        {
            Img(new Rect(c.x - r - 3, c.y - r - 3, (r + 3) * 2, (r + 3) * 2), Tex.Circle, new Color(0, 0, 0, 0.75f));
            Img(new Rect(c.x - r, c.y - r, r * 2, r * 2), Tex.Circle, col);
            Text(new Rect(c.x - r, c.y - r, r * 2, r * 2), glyph, CenterMid(Sized(sMapLabel, Mathf.RoundToInt(r * 1.25f))), new Color(0.05f, 0.05f, 0.07f), 0f);
        }

        static void Line(Vector2 a, Vector2 b, float w, Color c)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.5f) return;
            Matrix4x4 m = GUI.matrix;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            GUIUtility.RotateAroundPivot(ang, a);
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(a.x, a.y - w * 0.5f, len, w), Tex.White);
            GUI.color = old;
            GUI.matrix = m;
        }

        // ---------------------------------------------------------------- street labels

        void BuildStreetLabels()
        {
            streetLabels = new List<StreetLabel>();
            var city = GameManager.I.City;
            if (city == null) return;
            var byName = new Dictionary<string, List<RoadSeg>>();
            foreach (var s in city.Segs)
            {
                if (string.IsNullOrEmpty(s.Road.name) || s.Road.IsPedestrian) continue;
                if (Vector2.Distance(s.A, s.B) < 45f) continue;
                List<RoadSeg> l;
                if (!byName.TryGetValue(s.Road.name, out l)) { l = new List<RoadSeg>(); byName[s.Road.name] = l; }
                l.Add(s);
            }
            foreach (var kv in byName)
            {
                kv.Value.Sort((x, y) => (y.B - y.A).sqrMagnitude.CompareTo((x.B - x.A).sqrMagnitude));
                var used = new List<Vector2>();
                foreach (var s in kv.Value)
                {
                    Vector2 mid = (s.A + s.B) * 0.5f;
                    bool far = true;
                    foreach (var u in used) if (Vector2.Distance(u, mid) < 450f) { far = false; break; }
                    if (!far) continue;
                    used.Add(mid);
                    Vector2 d = s.B - s.A;
                    float ang = Mathf.Atan2(-d.y, d.x) * Mathf.Rad2Deg; // на экране y вниз
                    if (ang > 90f) ang -= 180f;
                    if (ang < -90f) ang += 180f;
                    streetLabels.Add(new StreetLabel { Name = ShortName(kv.Key), Pos = mid.X0Z(), Angle = ang, Main = s.Road.IsMain });
                    if (used.Count >= 4) break;
                }
            }
            // магистрали первыми — им приоритет при наложении
            streetLabels.Sort((x, y) => y.Main.CompareTo(x.Main));
        }

        static string ShortName(string n)
        {
            return n.Replace("вулиця ", "вул. ").Replace(" вулиця", "").Replace("провулок ", "пров. ").Replace(" провулок", " пров.")
                    .Replace("проспект ", "просп. ").Replace("площа ", "пл. ").Replace("майдан ", "м. ");
        }

        bool PlaceLabel(Rect r)
        {
            foreach (var p in placedLabels) if (p.Overlaps(r)) return false;
            placedLabels.Add(r);
            return true;
        }

        // ---------------------------------------------------------------- map

        void DrawMap()
        {
            var gm = GameManager.I;
            var mm = gm.Minimap;
            if (mm == null || mm.FullMap == null || gm.City == null) return;
            if (streetLabels == null) BuildStreetLabels();
            var map = gm.City.Map;
            float W = VW, Hh = RefH;

            if (!mapWasOpen)
            {
                mapCenter = mm.WorldToFullMap(gm.FocusPoint);
                mapWasOpen = true;
            }

            // ---- ввод
            var ev = Event.current;
            Vector2 mouse = ev.mousePosition;
            float size = Hh * mapZoom;
            Vector2 tpos = new Vector2(W * 0.5f - mapCenter.x * size, Hh * 0.5f - mapCenter.y * size);
            switch (ev.type)
            {
                case EventType.ScrollWheel:
                    {
                        Vector2 m = (mouse - tpos) / size;
                        float nz = Mathf.Clamp(mapZoom * (ev.delta.y < 0 ? 1.25f : 0.8f), 1f, 10f);
                        float ns = Hh * nz;
                        Vector2 ntpos = mouse - m * ns;
                        mapCenter = new Vector2((W * 0.5f - ntpos.x) / ns, (Hh * 0.5f - ntpos.y) / ns);
                        mapZoom = nz;
                        ev.Use();
                        break;
                    }
                case EventType.MouseDown:
                    if (ev.button == 0) { mapDragging = true; mapMoved = false; mapDragStart = mouse; ev.Use(); }
                    else if (ev.button == 1) { Gps.Clear(); ev.Use(); }
                    break;
                case EventType.MouseDrag:
                    if (mapDragging)
                    {
                        mapCenter -= ev.delta / size;
                        if ((mouse - mapDragStart).sqrMagnitude > 25f) mapMoved = true;
                        ev.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (ev.button == 0 && mapDragging)
                    {
                        mapDragging = false;
                        if (!mapMoved)
                        {
                            Vector2 m = (mouse - tpos) / size;
                            Gps.Set(MapToWorld(m, mm));
                            Notify("Мітку встановлено. Маршрут показано на мінікарті.");
                        }
                        ev.Use();
                    }
                    break;
                case EventType.KeyDown:
                    if (ev.keyCode == KeyCode.Space) { mapCenter = mm.WorldToFullMap(gm.FocusPoint); ev.Use(); }
                    if (ev.keyCode == KeyCode.Equals || ev.keyCode == KeyCode.KeypadPlus) mapZoom = Mathf.Min(10f, mapZoom * 1.25f);
                    if (ev.keyCode == KeyCode.Minus || ev.keyCode == KeyCode.KeypadMinus) mapZoom = Mathf.Max(1f, mapZoom * 0.8f);
                    break;
            }
            mapCenter.x = Mathf.Clamp01(mapCenter.x);
            mapCenter.y = Mathf.Clamp01(mapCenter.y);
            size = Hh * mapZoom;
            tpos = new Vector2(W * 0.5f - mapCenter.x * size, Hh * 0.5f - mapCenter.y * size);
            float S = size;
            Vector2 T = tpos;
            System.Func<Vector3, Vector2> toScr = w => { Vector2 m = mm.WorldToFullMap(w); return T + m * S; };
            float pxPerM = size / (2f * mm.FullMapHalf);

            // ---- подложка и текстура
            Box(new Rect(0, 0, W, Hh), MapBg);
            GUI.DrawTexture(new Rect(tpos.x, tpos.y, size, size), mm.FullMap, ScaleMode.StretchToFill, false);
            placedLabels.Clear();

            // ---- GPS-маршрут
            Gps.Update();
            if (Gps.HasTarget && Gps.Route.Count > 1)
            {
                float lw = Mathf.Clamp(pxPerM * 6f, 4f, 10f);
                for (int i = 0; i < Gps.Route.Count - 1; i++)
                    Line(toScr(Gps.Route[i]), toScr(Gps.Route[i + 1]), lw + 4f, new Color(0, 0, 0, 0.6f));
                for (int i = 0; i < Gps.Route.Count - 1; i++)
                    Line(toScr(Gps.Route[i]), toScr(Gps.Route[i + 1]), lw, GpsColor);
            }

            // ---- метки (иконки мест) — сначала резервируем место, чтобы подписи их не перекрывали
            foreach (var l in map.landmarks)
            {
                Vector2 v = toScr(new Vector3(l.x, 0, l.z));
                placedLabels.Add(new Rect(v.x - 16, v.y - 16, 32, 32));
            }

            // ---- названия улиц (при приближении)
            if (mapZoom >= 2.6f)
            {
                float alpha = Mathf.Clamp01((mapZoom - 2.6f) / 0.8f);
                foreach (var sl in streetLabels)
                {
                    if (!sl.Main && mapZoom < 4f) continue;
                    Vector2 v = toScr(sl.Pos);
                    if (v.x < -100 || v.y < -40 || v.x > W + 100 || v.y > Hh + 40) continue;
                    var st = Sized(sMapLabel, sl.Main ? 17 : 14);
                    float tw = st.CalcSize(new GUIContent(sl.Name)).x;
                    // габарит повёрнутой подписи (грубо — по осям)
                    float ca = Mathf.Abs(Mathf.Cos(sl.Angle * Mathf.Deg2Rad)), sa = Mathf.Abs(Mathf.Sin(sl.Angle * Mathf.Deg2Rad));
                    float bw = tw * ca + 18 * sa, bh = tw * sa + 18 * ca;
                    if (!PlaceLabel(new Rect(v.x - bw * 0.5f, v.y - bh * 0.5f, bw, bh))) continue;
                    Matrix4x4 old = GUI.matrix;
                    GUIUtility.RotateAroundPivot(sl.Angle, v);
                    Text(new Rect(v.x - tw * 0.5f - 4, v.y - 11, tw + 8, 22), sl.Name, CenterMid(st),
                        sl.Main ? new Color(1f, 0.95f, 0.85f, alpha) : new Color(0.85f, 0.88f, 0.92f, alpha * 0.9f), 1.5f, alpha);
                    GUI.matrix = old;
                }
            }

            // ---- районы (издалека)
            if (mapZoom < 4.5f && map.districts != null)
            {
                float alpha = Mathf.Clamp01((4.5f - mapZoom) / 1.2f) * 0.75f;
                var dst = Sized(sSub, 16);
                foreach (var d in map.districts)
                {
                    Vector2 v = toScr(new Vector3(d.x, 0, d.z));
                    string nm = d.name.ToUpper();
                    float tw = dst.CalcSize(new GUIContent(nm)).x;
                    if (!PlaceLabel(new Rect(v.x - tw * 0.5f, v.y - 12, tw, 24))) continue;
                    Text(new Rect(v.x - tw * 0.5f - 10, v.y - 12, tw + 20, 24), nm, CenterMid(dst), new Color(1f, 1f, 1f, alpha), 1.5f);
                }
            }

            // ---- иконки мест + подписи
            string hoverName = null;
            foreach (var l in map.landmarks)
            {
                var stl = StyleFor(l.type);
                Vector2 v = toScr(new Vector3(l.x, 0, l.z));
                bool hover = (mouse - v).sqrMagnitude < 18f * 18f;
                Marker(v, hover ? 17f : 14f, stl.Col, stl.Glyph);
                if (hover) hoverName = l.name;
                if (mapZoom >= 2f || hover)
                {
                    var st = Sized(sMapLabel, 15);
                    float tw = st.CalcSize(new GUIContent(l.name)).x;
                    Rect lr = new Rect(v.x + 20, v.y - 11, tw + 12, 22);
                    if (hover || PlaceLabel(lr))
                    {
                        Box(lr, new Color(0, 0, 0, 0.55f));
                        Text(new Rect(lr.x + 6, lr.y, tw + 4, 22), l.name, CenterMid(st), Color.white, 0f);
                    }
                }
            }

            // ---- полиция
            var ws = gm.Wanted;
            if (ws != null)
            {
                bool flash = Mathf.Repeat(Time.unscaledTime, 0.5f) < 0.25f;
                foreach (var u in ws.Units)
                {
                    if (u == null) continue;
                    Vector2 v = toScr(u.transform.position);
                    Img(new Rect(v.x - 8, v.y - 8, 16, 16), Tex.Circle, new Color(0, 0, 0, 0.7f));
                    Img(new Rect(v.x - 6, v.y - 6, 12, 12), Tex.Circle, flash ? new Color(1f, 0.25f, 0.25f) : new Color(0.3f, 0.5f, 1f));
                }
            }

            // ---- метка GPS
            if (Gps.HasTarget)
            {
                Vector2 v = toScr(Gps.Target);
                float bounce = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f)) * 4f;
                Line(new Vector2(v.x, v.y), new Vector2(v.x, v.y - 26 - bounce), 3f, GpsColor);
                Marker(new Vector2(v.x, v.y - 32 - bounce), 12f, GpsColor, "•");
            }

            // ---- игрок
            var p = gm.Player;
            Vector2 pv = toScr(gm.FocusPoint);
            Img(new Rect(pv.x - 20, pv.y - 20, 40, 40), Tex.Circle, new Color(1, 1, 1, 0.18f + 0.1f * Mathf.Sin(Time.unscaledTime * 4f)));
            RotatedImg(new Rect(pv.x - 15, pv.y - 15, 30, 30), Tex.Arrow, new Color(0, 0, 0, 0.7f), p.Yaw);
            RotatedImg(new Rect(pv.x - 12, pv.y - 12, 24, 24), Tex.Arrow, Color.white, p.Yaw);

            // ---- шапка: название + что под курсором
            Box(new Rect(0, 0, W, 96), new Color(0, 0, 0, 0.55f));
            Text(new Rect(60, 14, 600, 50), CityName.ToUpper(), Sized(sTitle, 46), Color.white, 0f);
            Box(new Rect(64, 64, 60, 4), Pink);
            Vector3 mw = MapToWorld((mouse - tpos) / size, mm);
            string under = hoverName;
            if (under == null)
            {
                string st = gm.City.StreetNameAt(mw, 18f);
                string dn = gm.City.DistrictAt(mw);
                under = string.IsNullOrEmpty(st) ? dn : st + "   ·   " + dn;
            }
            Text(new Rect(140, 54, 1100, 30), under, Sized(sSub, 20), Pink, 0f);
            if (Gps.HasTarget)
                Text(new Rect(W - 760, 22, 700, 50), "МІТКА  ·  " + FormatDist(Gps.Length), RightAligned(Sized(sSub, 26)), GpsColor, 0f);

            // ---- легенда
            DrawLegend(new Rect(W - 300, 130, 250, 0), map);

            // ---- масштабная линейка
            float[] nice = { 50, 100, 200, 500, 1000, 2000 };
            float meters = 100;
            foreach (var n in nice) if (n * pxPerM <= 180f) meters = n;
            float bar = meters * pxPerM;
            Rect sb = new Rect(60, Hh - 120, bar, 4);
            Box(new Rect(sb.x - 2, sb.y - 2, sb.width + 4, sb.height + 4), new Color(0, 0, 0, 0.6f));
            Box(sb, Color.white);
            Text(new Rect(sb.x, sb.y - 30, 200, 26), FormatDist(meters), Sized(sSub, 18), Color.white, 1.5f);

            // ---- подсказки
            Box(new Rect(0, Hh - 64, W, 64), new Color(0, 0, 0, 0.6f));
            float hx = 60;
            hx = KeyHint(hx, "ЛКМ", "Мітка");
            hx = KeyHint(hx, "ПКМ", "Прибрати мітку");
            hx = KeyHint(hx, "Тягнути", "Рух");
            hx = KeyHint(hx, "Колесо", "Масштаб");
            hx = KeyHint(hx, "Пробіл", "До гравця");
            KeyHint(hx, "M", "Закрити");
            if (!string.IsNullOrEmpty(map.attribution))
                Text(new Rect(W - 560, Hh - 48, 520, 30), "Дані карти © OpenStreetMap contributors", RightAligned(sSmall), Dim, 0f);
        }

        void DrawLegend(Rect at, MapData map)
        {
            var types = new List<string>();
            foreach (var l in map.landmarks) if (l.type != "plaza" && !types.Contains(l.type)) types.Add(l.type);
            float rowH = 34;
            Rect r = new Rect(at.x, at.y, at.width, 56 + (types.Count + 3) * rowH);
            Box(r, Panel);
            Box(new Rect(r.x, r.y, r.width, 3), Pink);
            Text(new Rect(r.x + 18, r.y + 14, r.width - 30, 26), "ЛЕГЕНДА", Sized(sSub, 18), Dim, 0f);
            float y = r.y + 52;
            var st = Sized(sNotify, 18);
            foreach (var t in types)
            {
                var s = StyleFor(t);
                Marker(new Vector2(r.x + 32, y + rowH * 0.5f), 11f, s.Col, s.Glyph);
                Text(new Rect(r.x + 56, y + 4, r.width - 66, 26), s.Label, st, Color.white, 0f);
                y += rowH;
            }
            // гравець, поліція, мітка
            RotatedImg(new Rect(r.x + 22, y + 7, 20, 20), Tex.Arrow, Color.white, 0f);
            Text(new Rect(r.x + 56, y + 4, r.width - 66, 26), "Ви", st, Color.white, 0f);
            y += rowH;
            Img(new Rect(r.x + 26, y + 11, 12, 12), Tex.Circle, new Color(0.3f, 0.5f, 1f));
            Text(new Rect(r.x + 56, y + 4, r.width - 66, 26), "Поліція", st, Color.white, 0f);
            y += rowH;
            Marker(new Vector2(r.x + 32, y + rowH * 0.5f), 11f, GpsColor, "•");
            Text(new Rect(r.x + 56, y + 4, r.width - 66, 26), "Мітка / маршрут", st, Color.white, 0f);
        }

        static Vector3 MapToWorld(Vector2 m, Minimap mm)
        {
            float H = mm.FullMapHalf;
            return new Vector3(m.x * 2f * H - H, 0f, (1f - m.y) * 2f * H - H);
        }

        /// <summary>Маршрут GPS и метка на мини-карте.</summary>
        void DrawMinimapGps(Rect r, Minimap mm)
        {
            if (!Gps.HasTarget) return;
            Gps.Update();
            var pts = Gps.Route;
            Vector2 prev = Vector2.zero;
            bool havePrev = false;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 v = mm.WorldToMini(pts[i]);
                Vector2 sp = new Vector2(r.x + v.x * r.width, r.y + v.y * r.height);
                if (havePrev)
                {
                    // рисуем только кусок внутри рамки — грубое отсечение по точкам
                    Vector2 a = prev, b = sp;
                    if (ClipToRect(ref a, ref b, r)) Line(a, b, 5f, GpsColor);
                }
                prev = sp;
                havePrev = true;
            }
            Vector2 tv = mm.WorldToMini(Gps.Target);
            float tx = r.x + Mathf.Clamp(tv.x, 0.04f, 0.96f) * r.width, ty = r.y + Mathf.Clamp(tv.y, 0.05f, 0.95f) * r.height;
            Marker(new Vector2(tx, ty), 9f, GpsColor, "•");
            Text(new Rect(r.x, r.y - 34, r.width, 30), "МІТКА  " + FormatDist(Gps.Length), Sized(sSub, 20), GpsColor, 1.5f);
        }

        // Отсечение отрезка прямоугольником (Лианг–Барски)
        static bool ClipToRect(ref Vector2 a, ref Vector2 b, Rect r)
        {
            float t0 = 0f, t1 = 1f;
            Vector2 d = b - a;
            float[] p = { -d.x, d.x, -d.y, d.y };
            float[] q = { a.x - r.xMin, r.xMax - a.x, a.y - r.yMin, r.yMax - a.y };
            for (int i = 0; i < 4; i++)
            {
                if (Mathf.Abs(p[i]) < 1e-6f) { if (q[i] < 0) return false; continue; }
                float t = q[i] / p[i];
                if (p[i] < 0) { if (t > t1) return false; if (t > t0) t0 = t; }
                else { if (t < t0) return false; if (t < t1) t1 = t; }
            }
            Vector2 na = a + d * t0, nb = a + d * t1;
            a = na; b = nb;
            return true;
        }
    }
}
