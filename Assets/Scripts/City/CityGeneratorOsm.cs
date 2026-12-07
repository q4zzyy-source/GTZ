using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GTZ
{
    /// <summary>
    /// Режим реальной карты (OpenStreetMap, Tools/osm_import.py): вода, парки и леса — настоящие полигоны,
    /// здания — настоящие контуры с высотой. Карта (c) участники OpenStreetMap, ODbL.
    /// </summary>
    public partial class CityGenerator
    {
        // Растровая сетка мира (2 м): расстояние до воды и флаги занятости.
        const float GridCell = 2f;
        int gridN;
        float gridOrigin;
        ushort[] waterDist;   // в единицах чамфера (3 = одна клетка)
        byte[] flags;         // FlagBuilding | FlagMainNear | FlagRoad
        const byte FlagBuilding = 1, FlagMainNear = 2, FlagRoad = 4, FlagDry = 8;
        readonly Dictionary<Vector2Int, MeshBuilder> colChunks = new Dictionary<Vector2Int, MeshBuilder>();

        public bool IsOsm { get { return Map != null && Map.osm; } }

        // ---------------------------------------------------------------- grid

        void InitGrid()
        {
            gridOrigin = -WorldHalf;
            gridN = Mathf.CeilToInt(2f * WorldHalf / GridCell);
            waterDist = new ushort[gridN * gridN];
            flags = new byte[gridN * gridN];
            const ushort Far = 60000;
            for (int i = 0; i < waterDist.Length; i++) waterDist[i] = Far;
            var wet = new bool[gridN * gridN];
            if (Map.water != null)
                foreach (var w in Map.water) RasterPoly(w.pts, w.tris, wet, null, 0);
            if (Map.waterLines != null)
                foreach (var l in Map.waterLines)
                    for (int i = 0; i < l.Count - 1; i++) StampSeg(l.P(i), l.P(i + 1), l.width * 0.5f, wet, null, 0);
            for (int i = 0; i < wet.Length; i++) if (wet[i]) waterDist[i] = 0;
            // Чамфер 3-4, два прохода
            int n = gridN;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int i = y * n + x;
                    int v = waterDist[i];
                    if (x > 0) v = Mathf.Min(v, waterDist[i - 1] + 3);
                    if (y > 0)
                    {
                        v = Mathf.Min(v, waterDist[i - n] + 3);
                        if (x > 0) v = Mathf.Min(v, waterDist[i - n - 1] + 4);
                        if (x < n - 1) v = Mathf.Min(v, waterDist[i - n + 1] + 4);
                    }
                    waterDist[i] = (ushort)Mathf.Min(v, Far);
                }
            for (int y = n - 1; y >= 0; y--)
                for (int x = n - 1; x >= 0; x--)
                {
                    int i = y * n + x;
                    int v = waterDist[i];
                    if (x < n - 1) v = Mathf.Min(v, waterDist[i + 1] + 3);
                    if (y < n - 1)
                    {
                        v = Mathf.Min(v, waterDist[i + n] + 3);
                        if (x < n - 1) v = Mathf.Min(v, waterDist[i + n + 1] + 4);
                        if (x > 0) v = Mathf.Min(v, waterDist[i + n - 1] + 4);
                    }
                    waterDist[i] = (ushort)v;
                }
            if (Map.buildings != null)
                foreach (var b in Map.buildings) RasterPoly(b.pts, b.tris, null, flags, FlagBuilding);
            if (Map.areas != null)
                foreach (var a in Map.areas)
                    if (a.type == "pier" || a.type == "beach") RasterPoly(a.pts, a.tris, null, flags, FlagDry);
        }

        void StampRoadFlags()
        {
            foreach (var s in Segs)
            {
                StampSeg(s.A, s.B, s.HalfWidth + 2.5f, null, flags, FlagRoad);
                if (s.Road.IsMain) StampSeg(s.A, s.B, s.HalfWidth + 14f, null, flags, FlagMainNear);
            }
        }

        int CellIndex(Vector2 p)
        {
            int x = Mathf.FloorToInt((p.x - gridOrigin) / GridCell);
            int y = Mathf.FloorToInt((p.y - gridOrigin) / GridCell);
            if (x < 0 || y < 0 || x >= gridN || y >= gridN) return -1;
            return y * gridN + x;
        }

        float WaterDistAt(Vector2 p)
        {
            int i = CellIndex(p);
            if (i < 0) return 9999f;
            return waterDist[i] * GridCell / 3f;
        }

        bool HasFlag(Vector2 p, byte f)
        {
            int i = CellIndex(p);
            return i >= 0 && (flags[i] & f) != 0;
        }

        /// <summary>Точка внутри здания OSM.</summary>
        public bool Occupied(Vector2 p) { return flags != null && HasFlag(p, FlagBuilding); }

        void RasterPoly(float[] pts, int[] tris, bool[] boolGrid, byte[] flagGrid, byte flag)
        {
            if (pts == null || tris == null) return;
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                Vector2 a = new Vector2(pts[tris[t] * 2], pts[tris[t] * 2 + 1]);
                Vector2 b = new Vector2(pts[tris[t + 1] * 2], pts[tris[t + 1] * 2 + 1]);
                Vector2 c = new Vector2(pts[tris[t + 2] * 2], pts[tris[t + 2] * 2 + 1]);
                RasterTri(a, b, c, boolGrid, flagGrid, flag);
            }
        }

        void RasterTri(Vector2 a, Vector2 b, Vector2 c, bool[] boolGrid, byte[] flagGrid, byte flag)
        {
            float minY = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), maxY = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
            int y0 = Mathf.Max(0, Mathf.FloorToInt((minY - gridOrigin) / GridCell));
            int y1 = Mathf.Min(gridN - 1, Mathf.FloorToInt((maxY - gridOrigin) / GridCell));
            for (int y = y0; y <= y1; y++)
            {
                float wy = gridOrigin + (y + 0.5f) * GridCell;
                float xa = float.MaxValue, xb = float.MinValue;
                EdgeX(a, b, wy, ref xa, ref xb);
                EdgeX(b, c, wy, ref xa, ref xb);
                EdgeX(c, a, wy, ref xa, ref xb);
                if (xa > xb) continue;
                int x0 = Mathf.Max(0, Mathf.CeilToInt((xa - gridOrigin) / GridCell - 0.5f));
                int x1 = Mathf.Min(gridN - 1, Mathf.FloorToInt((xb - gridOrigin) / GridCell - 0.5f));
                for (int x = x0; x <= x1; x++)
                {
                    int i = y * gridN + x;
                    if (boolGrid != null) boolGrid[i] = true;
                    if (flagGrid != null) flagGrid[i] |= flag;
                }
            }
        }

        static void EdgeX(Vector2 p, Vector2 q, float y, ref float xa, ref float xb)
        {
            if ((p.y > y) == (q.y > y)) return;
            float x = p.x + (y - p.y) / (q.y - p.y) * (q.x - p.x);
            if (x < xa) xa = x;
            if (x > xb) xb = x;
        }

        void StampSeg(Vector2 a, Vector2 b, float radius, bool[] boolGrid, byte[] flagGrid, byte flag)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;
            Vector2 dir = d / len, r = new Vector2(dir.y, -dir.x) * radius;
            Vector2 ea = a - dir * radius, eb = b + dir * radius;
            RasterTri(ea - r, eb - r, eb + r, boolGrid, flagGrid, flag);
            RasterTri(ea - r, eb + r, ea + r, boolGrid, flagGrid, flag);
        }

        // ---------------------------------------------------------------- water & areas

        void BuildWaterOsm()
        {
            var water = new MeshBuilder();
            if (Map.water != null)
                foreach (var w in Map.water) PolyTop(water, w.pts, w.tris, 0.025f, 12f);
            if (Map.waterLines != null)
                foreach (var l in Map.waterLines)
                    for (int i = 0; i < l.Count - 1; i++)
                        water.StripWorldUV(l.P(i), l.P(i + 1), l.width * 0.5f, 0.024f, 12f, l.width * 0.35f);
            var wm = Map.seaside ? Mats.Create(new Color(0.55f, 0.95f, 1f), 0.95f, 0.1f, Tex.Water) : Mats.Get(new Color(0.75f, 0.9f, 1f), 0.92f, 0f, Tex.Water);
            var wgo = water.ToGameObject("Water", wm, root, false);
            wgo.AddComponent<WaterScroll>();
            BuildBridgeRails();
        }

        void BuildBridgeRails()
        {
            var rail = Mats.Get(new Color(0.55f, 0.57f, 0.6f), 0.3f, 0.4f);
            foreach (var s in Segs)
            {
                if (s.Road.IsPedestrian) continue;
                float len = Vector2.Distance(s.A, s.B);
                Vector2 dir = s.Dir;
                float runStart = -1f;
                for (float t = 0; t <= len + 0.01f; t += 2f)
                {
                    bool over = RiverDist(s.A + dir * Mathf.Min(t, len)) < 1f;
                    if (over && runStart < 0) runStart = t;
                    if ((!over || t + 2f > len) && runStart >= 0)
                    {
                        float a = runStart, b = Mathf.Min(t, len);
                        if (b - a > 6f) Railings(s.A + dir * a, s.A + dir * b, s.HalfWidth, rail);
                        runStart = -1f;
                    }
                }
            }
        }

        static void PolyTop(MeshBuilder mb, float[] pts, int[] tris, float y, float uvScale)
        {
            if (pts == null || tris == null) return;
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                // треугольники импортёра — против часовой (вид сверху); для лицевой стороны вверх меняем порядок
                Vector2 a = new Vector2(pts[tris[t] * 2], pts[tris[t] * 2 + 1]);
                Vector2 b = new Vector2(pts[tris[t + 1] * 2], pts[tris[t + 1] * 2 + 1]);
                Vector2 c = new Vector2(pts[tris[t + 2] * 2], pts[tris[t + 2] * 2 + 1]);
                mb.Tri(a.X0Z(y), c.X0Z(y), b.X0Z(y), a / uvScale, c / uvScale, b / uvScale);
            }
        }

        void BuildAreasOsm()
        {
            var park = new MeshBuilder();
            var forest = new MeshBuilder();
            var grass = new MeshBuilder();
            var beach = new MeshBuilder();
            var pier = new MeshBuilder();
            int trees = 0;
            const int MaxTrees = 7000;
            if (Map.areas == null) return;
            foreach (var a in Map.areas)
            {
                if (a.type == "pier") { PolyTop(pier, a.pts, a.tris, 0.045f, 4f); continue; }
                bool isBeach = a.type == "beach";
                var mb = isBeach ? beach : (a.type == "forest" ? forest : (a.type == "park" ? park : grass));
                PolyTop(mb, a.pts, a.tris, isBeach ? 0.035f : (a.type == "grass" ? 0.006f : 0.008f), 5f);
                float density = isBeach ? 1f / 260f : (a.type == "forest" ? 1f / 140f : (a.type == "park" ? 1f / 380f : 1f / 2500f));
                for (int t = 0; t + 2 < a.tris.Length && trees < MaxTrees; t += 3)
                {
                    Vector2 p0 = a.P(a.tris[t]), p1 = a.P(a.tris[t + 1]), p2 = a.P(a.tris[t + 2]);
                    float area = Mathf.Abs((p1.x - p0.x) * (p2.y - p0.y) - (p2.x - p0.x) * (p1.y - p0.y)) * 0.5f;
                    float want = area * density;
                    int count = Mathf.FloorToInt(want) + (R() < want - Mathf.Floor(want) ? 1 : 0);
                    for (int k = 0; k < count && trees < MaxTrees; k++)
                    {
                        float u = R(), v = R();
                        if (u + v > 1f) { u = 1f - u; v = 1f - v; }
                        Vector2 pt = p0 + (p1 - p0) * u + (p2 - p0) * v;
                        if ((!isBeach && RiverDist(pt) < 3f) || HasFlag(pt, FlagBuilding) || HasFlag(pt, FlagRoad) || InBlocked(pt, 0f)) continue;
                        if (isBeach || (Map.seaside && a.type == "park" && RiverDist(pt) < 500f && R() < 0.5f)) AddPalm(pt);
                        else AddTree(pt, a.type == "forest" ? R() < 0.55f : R() < 0.15f);
                        trees++;
                    }
                }
            }
            park.ToGameObject("Parks", Mats.Get(new Color(0.8f, 1f, 0.75f), 0.05f, 0f, Tex.Grass), root, false);
            forest.ToGameObject("Forests", Mats.Get(new Color(0.6f, 0.78f, 0.58f), 0.05f, 0f, Tex.Grass), root, false);
            grass.ToGameObject("Lawns", Mats.Get(new Color(0.9f, 1f, 0.85f), 0.05f, 0f, Tex.Grass), root, false);
            beach.ToGameObject("Beaches", Mats.Get(new Color(1f, 0.97f, 0.9f), 0.05f, 0f, Tex.Sand), root, false);
            pier.ToGameObject("Piers", Mats.Get(new Color(0.85f, 0.85f, 0.85f), 0.1f, 0f, Tex.Sidewalk), root, false);
        }

        // ---------------------------------------------------------------- buildings

        MeshBuilder ColBuilder(Vector2 p)
        {
            var key = new Vector2Int(Mathf.FloorToInt(p.x / ChunkSize), Mathf.FloorToInt(p.y / ChunkSize));
            MeshBuilder mb;
            if (!colChunks.TryGetValue(key, out mb) || mb.VertexCount > 60000)
            {
                if (mb != null) MakeCollider(mb, key);
                mb = new MeshBuilder();
                colChunks[key] = mb;
            }
            return mb;
        }

        void MakeCollider(MeshBuilder mb, Vector2Int key)
        {
            var go = new GameObject("BuildingsCol_" + key.x + "_" + key.y);
            go.transform.SetParent(colRoot, false);
            go.AddComponent<MeshCollider>().sharedMesh = mb.Build("col_" + key.x + "_" + key.y);
        }

        void FlushColliders()
        {
            foreach (var kv in colChunks)
                if (kv.Value.VertexCount > 0) MakeCollider(kv.Value, kv.Key);
            colChunks.Clear();
        }

        IEnumerator BuildBuildingsOsm()
        {
            var list = Map.buildings;
            if (list == null) yield break;
            for (int i = 0; i < list.Length; i++)
            {
                BuildOsmBuilding(list[i], i);
                if (i % 400 == 0)
                {
                    Progress = 0.4f + 0.45f * i / list.Length;
                    yield return null;
                }
            }
            FlushColliders();
        }

        void BuildOsmBuilding(OsmBuilding b, int index)
        {
            int n = b.Count;
            if (n < 3) return;
            Vector2 c = Vector2.zero;
            for (int i = 0; i < n; i++) c += b.P(i);
            c /= n;
            var hr = new System.Random(index * 7919 + 17);
            float h = Mathf.Max(2.6f, b.h);
            float floorH = b.kind == 0 ? 3.4f : 3f;

            Material wall;
            switch (b.kind)
            {
                case 0: wall = oldMats[hr.Next(oldMats.Length)]; break;
                case 1: wall = panelMats[hr.Next(panelMats.Length)]; break;
                case 2: wall = towerMats[hr.Next(towerMats.Length)]; break;
                default: wall = houseMats[hr.Next(houseMats.Length)]; break;
            }
            var wmb = Builder(c, wall);
            var col = ColBuilder(c);
            bool canShop = b.kind == 0 || b.kind == 1;
            float uOff = hr.Next(2) * 0.5f;
            float perim = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector2 a2 = b.P(i), b2 = b.P((i + 1) % n);
                float len = Vector2.Distance(a2, b2);
                if (len < 0.05f) continue;
                Vector3 A0 = a2.X0Z(0), B0 = b2.X0Z(0), Ah = a2.X0Z(h), Bh = b2.X0Z(h);
                float u0 = uOff + perim / 8f, u1 = uOff + (perim + len) / 8f;
                float vTop = h / (floorH * 2f);
                wmb.Quad(A0, Ah, Bh, B0, new Vector2(u0, 0), new Vector2(u0, vTop), new Vector2(u1, vTop), new Vector2(u1, 0));
                col.Quad(A0, Ah, Bh, B0, Vector2.zero, Vector2.one);
                perim += len;

                // Витрины на фасадах, выходящих к магистралям
                if (canShop && len > 5f && h > 5f)
                {
                    Vector2 dir = (b2 - a2) / len;
                    Vector2 outN = new Vector2(dir.y, -dir.x);
                    Vector2 mid = (a2 + b2) * 0.5f;
                    if (HasFlag(mid + outN * 4f, FlagMainNear) && !HasFlag(mid + outN * 4f, FlagBuilding))
                    {
                        float sh = floorH + 0.2f;
                        Vector2 o = outN * 0.12f;
                        Builder(c, shopMat).Quad((a2 + o).X0Z(0), (a2 + o).X0Z(sh), (b2 + o).X0Z(sh), (b2 + o).X0Z(0),
                            Vector2.zero, new Vector2(0, 1), new Vector2(len / 4f, 1), new Vector2(len / 4f, 0));
                        // козырёк
                        Vector2 o2 = outN * 1.2f;
                        var awn = Builder(c, awningMats[hr.Next(awningMats.Length)]);
                        awn.Quad((b2 + o).X0Z(sh), (b2 + o2).X0Z(sh - 0.25f), (a2 + o2).X0Z(sh - 0.25f), (a2 + o).X0Z(sh), Vector2.zero, Vector2.one);
                        awn.Quad((a2 + o).X0Z(sh - 0.02f), (a2 + o2).X0Z(sh - 0.27f), (b2 + o2).X0Z(sh - 0.27f), (b2 + o).X0Z(sh - 0.02f), Vector2.zero, Vector2.one);
                    }
                }
            }

            if (b.roof == 1)
            {
                // Вальмовая (шатровая) крыша частного дома
                float extent = 0f;
                for (int i = 0; i < n; i++) extent = Mathf.Max(extent, Vector2.Distance(c, b.P(i)));
                Vector3 apex = c.X0Z(h + Mathf.Clamp(extent * 0.45f, 1.6f, 3.6f));
                var rmb = Builder(c, roofHouseMats[hr.Next(roofHouseMats.Length)]);
                for (int i = 0; i < n; i++)
                {
                    Vector2 a2 = b.P(i), b2 = b.P((i + 1) % n);
                    // небольшой свес
                    Vector2 ea = a2 + (a2 - c).normalized * 0.35f, eb = b2 + (b2 - c).normalized * 0.35f;
                    rmb.Tri(ea.X0Z(h - 0.15f), eb.X0Z(h - 0.15f), apex, Vector2.zero, new Vector2(1, 0), new Vector2(0.5f, 1));
                    col.Tri(a2.X0Z(h), b2.X0Z(h), apex, Vector2.zero, Vector2.zero, Vector2.zero);
                }
            }
            else
            {
                PolyTop(Builder(c, roofMat), b.pts, b.tris, h, 4f);
                PolyTop(col, b.pts, b.tris, h, 4f);
                // парапет на многоэтажках
                if (b.kind != 3 && h > 8f)
                {
                    var cor = Builder(c, corniceMat);
                    for (int i = 0; i < n; i++)
                    {
                        Vector2 a2 = b.P(i), b2 = b.P((i + 1) % n);
                        float len = Vector2.Distance(a2, b2);
                        if (len < 0.3f) continue;
                        Vector2 dir = (b2 - a2) / len, outN = new Vector2(dir.y, -dir.x) * 0.15f;
                        cor.Quad((a2 + outN).X0Z(h - 0.4f), (a2 + outN).X0Z(h + 0.6f), (b2 + outN).X0Z(h + 0.6f), (b2 + outN).X0Z(h - 0.4f), Vector2.zero, Vector2.one);
                        cor.Quad((b2 - outN).X0Z(h), (b2 - outN).X0Z(h + 0.6f), (a2 - outN).X0Z(h + 0.6f), (a2 - outN).X0Z(h), Vector2.zero, Vector2.one);
                    }
                    // будка лифта / вентиляция
                    if (b.kind != 0 && hr.NextDouble() < 0.6 && !HasEdgeNear(b, c, 3f))
                        Builder(c, roofMat).Box(c.X0Z(h), Quaternion.Euler(0, (float)hr.NextDouble() * 90f, 0), new Vector3(3f, 2.4f, 3.5f));
                }
            }
        }

        static bool HasEdgeNear(OsmBuilding b, Vector2 c, float r)
        {
            for (int i = 0; i < b.Count; i++)
                if (Compat.DistPointSeg(c, b.P(i), b.P((i + 1) % b.Count)) < r) return true;
            return false;
        }

        // ---------------------------------------------------------------- signs

        void BuildSignsOsm()
        {
            var signRoot = new GameObject("StreetSigns").transform;
            signRoot.SetParent(propRoot);
            var pole = Mats.Get(new Color(0.25f, 0.26f, 0.28f), 0.4f, 0.6f);
            var plate = Mats.Get(new Color(0.08f, 0.28f, 0.62f), 0.4f);
            // по одной табличке на улицу — у её самого длинного отрезка
            var best = new Dictionary<string, RoadSeg>();
            foreach (var s in Segs)
            {
                if (string.IsNullOrEmpty(s.Road.name)) continue;
                RoadSeg cur;
                if (!best.TryGetValue(s.Road.name, out cur) || (s.B - s.A).sqrMagnitude > (cur.B - cur.A).sqrMagnitude)
                    best[s.Road.name] = s;
            }
            foreach (var kv in best)
            {
                var s = kv.Value;
                float len = Vector2.Distance(s.A, s.B);
                if (len < 30f) continue;
                Vector2 dir = s.Dir, rgt = new Vector2(dir.y, -dir.x);
                Vector2 p = s.A + dir * Mathf.Min(14f, len * 0.3f) + rgt * (s.HalfWidth + 2.2f);
                if (RiverDist(p) < 2f || Occupied(p)) continue;
                Sign(signRoot, p, dir, kv.Key, pole, plate);
            }
        }
    }
}
