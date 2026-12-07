using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GTZ
{
    public struct RoadSeg
    {
        public Vector2 A, B;
        public float HalfWidth;
        public RoadDef Road;
        public Vector2 Dir { get { return (B - A).normalized; } }
    }

    public struct RoadPoint
    {
        public Vector3 Pos;
        public Vector3 Dir;
        public float HalfWidth;
        public RoadDef Road;
    }

    /// <summary>
    /// Строит стилизованный Житомир из zhytomyr_map.json: улицы, Тетерев, парки, памятные места,
    /// жилые кварталы (центр — старая застройка, средний пояс — панельки, окраины — частный сектор).
    /// </summary>
    public partial class CityGenerator : MonoBehaviour
    {
        public static CityGenerator I;

        public MapData Map { get; private set; }
        public readonly List<RoadSeg> Segs = new List<RoadSeg>();
        public readonly List<RoadPoint> RoadPoints = new List<RoadPoint>();
        public float Progress;
        public string Status = "";
        public Vector3 SpawnPoint, PoliceStationPoint, HospitalPoint;
        public static float WorldHalf = 1200f;

        System.Random rng;
        Transform root, colRoot, propRoot, chunkRoot;
        readonly Dictionary<Vector2Int, Dictionary<Material, MeshBuilder>> chunks = new Dictionary<Vector2Int, Dictionary<Material, MeshBuilder>>();
        const float ChunkSize = 200f;
        readonly List<Rect> blocked = new List<Rect>();
        Vector2[] river;
        float riverHalf;

        Material[] oldMats, panelMats, towerMats, houseMats, leafMats, roofHouseMats, awningMats;
        Material roofMat, trunkMat, pineMat, shopMat, corniceMat, balconyMat;

        float R() { return (float)rng.NextDouble(); }
        float R(float a, float b) { return a + (b - a) * (float)rng.NextDouble(); }

        void Awake() { I = this; }

        void Step(string s, float p) { Status = s; Progress = p; }

        public IEnumerator Generate()
        {
            Tex.Init();
            Map = MapData.Load();
            rng = new System.Random(1884); // рік, коли Житомиру... просто фіксований сід
            root = new GameObject("City").transform;
            colRoot = new GameObject("Colliders").transform; colRoot.SetParent(root);
            propRoot = new GameObject("Props").transform; propRoot.SetParent(root);
            chunkRoot = new GameObject("Chunks").transform; chunkRoot.SetParent(root);
            river = ToV2(Map.river);
            riverHalf = Map.riverWidth * 0.5f;
            foreach (var l in Map.landmarks) blocked.Add(Expand(l.Rect, 6f));
            foreach (var p in Map.parks) blocked.Add(p.Rect);
            CreateMaterials();

            if (Map.osm)
            {
                WorldHalf = Map.half + 80f;
                Step("Карта OpenStreetMap", 0.01f); yield return null;
                InitGrid();
                Step("Земля", 0.04f); BuildGround(); yield return null;
                Step("Вулиці", 0.08f); BuildRoadData(); StampRoadFlags(); BuildRoads(); yield return null;
                Step(Map.seaside ? "Море" : "Річка", 0.16f); BuildWaterOsm(); yield return null;
                Step("Парки і ліси", 0.22f); BuildAreasOsm(); yield return null;
                Step("Пам'ятні місця", 0.34f); BuildLandmarks(); yield return null;
                Step("Будинки", 0.4f); yield return StartCoroutine(BuildBuildingsOsm());
                Step("Дерева", 0.86f); BuildStreetTrees(); yield return null;
                Step("Таблички вулиць", 0.9f); BuildSignsOsm(); yield return null;
                Step("Оптимізація", 0.95f); FlushChunks(); yield return null;
                ComputePoints();
                Step("Готово", 1f);
                yield break;
            }

            Step("Земля", 0.02f); BuildGround(); yield return null;
            Step("Вулиці", 0.08f); BuildRoadData(); BuildRoads(); yield return null;
            Step("Річка Тетерів", 0.18f); BuildRiver(); yield return null;
            Step("Парки і ліси", 0.24f); BuildParks(); yield return null;
            Step("Пам'ятні місця", 0.32f); BuildLandmarks(); yield return null;
            Step("Будинки", 0.4f); yield return StartCoroutine(BuildBuildings());
            Step("Дерева", 0.86f); BuildStreetTrees(); yield return null;
            Step("Таблички вулиць", 0.9f); BuildSigns(); yield return null;
            Step("Оптимізація", 0.95f); FlushChunks(); yield return null;
            ComputePoints();
            Step("Готово", 1f);
        }

        // ---------------------------------------------------------------- materials

        void CreateMaterials()
        {
            if (Map != null && Map.seaside)
                // приморская пастель: крем, охра, розовый, мятный, голубой, персик
                oldMats = MakeWallMats(new[] {
                    new Color(0.98f, 0.9f, 0.76f), new Color(0.95f, 0.78f, 0.52f), new Color(0.97f, 0.74f, 0.74f),
                    new Color(0.72f, 0.92f, 0.82f), new Color(0.72f, 0.85f, 0.96f), new Color(0.99f, 0.8f, 0.64f),
                    new Color(0.99f, 0.96f, 0.9f) });
            else
            oldMats = MakeWallMats(new[] {
                new Color(0.96f, 0.86f, 0.7f), new Color(0.92f, 0.76f, 0.66f), new Color(0.82f, 0.87f, 0.76f),
                new Color(0.97f, 0.93f, 0.85f), new Color(0.88f, 0.72f, 0.58f), new Color(0.78f, 0.82f, 0.9f) });
            panelMats = MakeWallMats(new[] {
                new Color(0.84f, 0.82f, 0.77f), new Color(0.72f, 0.72f, 0.72f), new Color(0.88f, 0.84f, 0.72f),
                new Color(0.8f, 0.77f, 0.74f) });
            towerMats = MakeWallMats(new[] { new Color(0.86f, 0.9f, 0.95f), new Color(0.95f, 0.95f, 0.95f), new Color(0.78f, 0.86f, 0.84f) });
            houseMats = MakeWallMats(new[] {
                new Color(0.97f, 0.92f, 0.82f), new Color(0.86f, 0.91f, 0.96f), new Color(0.93f, 0.87f, 0.62f), new Color(0.8f, 0.66f, 0.55f) });
            roofHouseMats = new[] { Mats.Get(new Color(0.55f, 0.22f, 0.16f)), Mats.Get(new Color(0.36f, 0.37f, 0.42f)), Mats.Get(new Color(0.26f, 0.42f, 0.32f)) };
            leafMats = new[] { Mats.Get(new Color(0.24f, 0.45f, 0.18f)), Mats.Get(new Color(0.32f, 0.52f, 0.2f)), Mats.Get(new Color(0.2f, 0.38f, 0.16f)) };
            roofMat = Mats.Get(new Color(0.3f, 0.3f, 0.32f));
            trunkMat = Mats.Get(new Color(0.36f, 0.26f, 0.18f));
            pineMat = Mats.Get(new Color(0.13f, 0.3f, 0.17f));
            shopMat = Mats.Get(Color.white, 0.55f, 0.1f, Tex.Shop);
            corniceMat = Mats.Get(new Color(0.82f, 0.8f, 0.76f), 0.15f);
            balconyMat = Mats.Get(new Color(0.68f, 0.67f, 0.64f), 0.1f);
            awningMats = new[] { Mats.Get(new Color(0.65f, 0.12f, 0.12f), 0.2f), Mats.Get(new Color(0.12f, 0.35f, 0.25f), 0.2f), Mats.Get(new Color(0.15f, 0.2f, 0.45f), 0.2f) };
        }

        static Material[] MakeWallMats(Color[] cols)
        {
            var m = new Material[cols.Length];
            for (int i = 0; i < cols.Length; i++) m[i] = Mats.Get(cols[i], 0.1f, 0f, Tex.Window);
            return m;
        }

        // ---------------------------------------------------------------- helpers

        static Vector2[] ToV2(float[] a)
        {
            if (a == null) return new Vector2[0];
            var r = new Vector2[a.Length / 2];
            for (int i = 0; i < r.Length; i++) r[i] = new Vector2(a[i * 2], a[i * 2 + 1]);
            return r;
        }

        static Rect Expand(Rect r, float m) { return new Rect(r.x - m, r.y - m, r.width + 2 * m, r.height + 2 * m); }

        public bool InBlocked(Vector2 p, float margin)
        {
            foreach (var r in blocked)
                if (p.x > r.xMin - margin && p.x < r.xMax + margin && p.y > r.yMin - margin && p.y < r.yMax + margin) return true;
            return false;
        }

        public float RiverDist(Vector2 p)
        {
            if (waterDist != null) return WaterDistAt(p);
            float best = float.MaxValue;
            for (int i = 0; i < river.Length - 1; i++)
                best = Mathf.Min(best, Compat.DistPointSeg(p, river[i], river[i + 1]));
            return best;
        }

        /// <summary>Ближайшая дорога (по расстоянию до края полотна). Возвращает расстояние до оси.</summary>
        public float NearestRoad(Vector2 p, out RoadSeg seg)
        {
            float bestEdge = float.MaxValue, bestDist = float.MaxValue;
            seg = default(RoadSeg);
            for (int i = 0; i < Segs.Count; i++)
            {
                var s = Segs[i];
                float d = Compat.DistPointSeg(p, s.A, s.B);
                float e = d - s.HalfWidth;
                if (e < bestEdge) { bestEdge = e; bestDist = d; seg = s; }
            }
            return bestDist;
        }

        float NearestEdge(Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i < Segs.Count; i++)
                best = Mathf.Min(best, Compat.DistPointSeg(p, Segs[i].A, Segs[i].B) - Segs[i].HalfWidth);
            return best;
        }

        float NearestMainDist(Vector2 p)
        {
            float best = float.MaxValue;
            foreach (var s in Segs)
                if (s.Road.kind != "street") best = Mathf.Min(best, Compat.DistPointSeg(p, s.A, s.B));
            return best;
        }

        public string StreetNameAt(Vector3 pos, float maxDist = 30f)
        {
            if (Segs.Count == 0) return "";
            RoadSeg s;
            float d = NearestRoad(pos.XZ(), out s);
            if (d - s.HalfWidth > maxDist) return "";
            return s.Road.name;
        }

        public string DistrictAt(Vector3 pos)
        {
            if (Map == null || Map.districts == null) return "";
            Vector2 p = pos.XZ();
            if (p.magnitude > Map.radius + 60f) return "Околиці";
            string best = "";
            float bd = float.MaxValue;
            foreach (var d in Map.districts)
            {
                float dd = Vector2.Distance(p, new Vector2(d.x, d.z));
                if (dd < bd) { bd = dd; best = d.name; }
            }
            return best;
        }

        public bool IsInWater(Vector3 pos)
        {
            if (waterDist != null)
            {
                Vector2 q = pos.XZ();
                return WaterDistAt(q) < 0.5f && !HasFlag(q, FlagRoad) && !HasFlag(q, FlagDry); // мост, пирс, пляж
            }
            if (river == null) return false;
            Vector2 p = pos.XZ();
            if (RiverDist(p) > riverHalf - 3f) return false;
            foreach (var s in Segs)
                if (Compat.DistPointSeg(p, s.A, s.B) < s.HalfWidth + 1f) return false; // міст
            return true;
        }

        MeshBuilder Builder(Vector2 p, Material m)
        {
            var key = new Vector2Int(Mathf.FloorToInt(p.x / ChunkSize), Mathf.FloorToInt(p.y / ChunkSize));
            Dictionary<Material, MeshBuilder> dict;
            if (!chunks.TryGetValue(key, out dict)) { dict = new Dictionary<Material, MeshBuilder>(); chunks[key] = dict; }
            MeshBuilder mb;
            if (!dict.TryGetValue(m, out mb) || mb.VertexCount > 60000)
            {
                if (mb != null) mb.ToGameObject("Chunk_" + key.x + "_" + key.y, m, chunkRoot);
                mb = new MeshBuilder();
                dict[m] = mb;
            }
            return mb;
        }

        void AddCollider(Vector3 center, Quaternion rot, Vector3 size)
        {
            var go = new GameObject("col");
            go.transform.SetParent(colRoot, false);
            go.transform.position = center;
            go.transform.rotation = rot;
            go.AddComponent<BoxCollider>().size = size;
        }

        // ---------------------------------------------------------------- ground

        void BuildGround()
        {
            var mb = new MeshBuilder();
            mb.RectWorldUV(Vector2.zero, new Vector2(WorldHalf * 2, WorldHalf * 2), 0f, 8f);
            var g = mb.ToGameObject("Ground", Mats.Get(Color.white, 0.05f, 0f, Tex.Grass), root, false);
            var col = g.AddComponent<BoxCollider>();
            col.center = new Vector3(0, -0.5f, 0);
            col.size = new Vector3(WorldHalf * 2, 1f, WorldHalf * 2);

            float e = WorldHalf - 40f;
            AddCollider(new Vector3(e, 20, 0), Quaternion.identity, new Vector3(2, 40, WorldHalf * 2));
            AddCollider(new Vector3(-e, 20, 0), Quaternion.identity, new Vector3(2, 40, WorldHalf * 2));
            AddCollider(new Vector3(0, 20, e), Quaternion.identity, new Vector3(WorldHalf * 2, 40, 2));
            AddCollider(new Vector3(0, 20, -e), Quaternion.identity, new Vector3(WorldHalf * 2, 40, 2));
        }

        // ---------------------------------------------------------------- roads

        void BuildRoadData()
        {
            foreach (var road in Map.roads)
                for (int i = 0; i < road.PointCount - 1; i++)
                    Segs.Add(new RoadSeg { A = road.P(i), B = road.P(i + 1), HalfWidth = road.width * 0.5f, Road = road });
            if (Map.osm) return; // на реальной карте все улицы уже есть

            // Сітка другорядних вулиць між головними магістралями.
            float sp = Map.gridSpacing;
            int n = Mathf.CeilToInt(Map.radius / sp);
            int nameIdx = 0;
            for (int axis = 0; axis < 2; axis++)
            {
                for (int k = -n; k < n; k++)
                {
                    float c = k * sp + sp * 0.5f;
                    var road = new RoadDef { name = NextName(ref nameIdx), kind = "street", width = 11f };
                    for (int i = -n; i < n; i++)
                    {
                        float a0 = i * sp + sp * 0.5f, a1 = (i + 1) * sp + sp * 0.5f;
                        Vector2 a = axis == 0 ? new Vector2(a0, c) : new Vector2(c, a0);
                        Vector2 b = axis == 0 ? new Vector2(a1, c) : new Vector2(c, a1);
                        if (SecondaryOk(a, b)) Segs.Add(new RoadSeg { A = a, B = b, HalfWidth = 5.5f, Road = road });
                    }
                }
            }
        }

        string NextName(ref int idx)
        {
            var names = Map.secondaryNames;
            if (names == null || names.Length == 0) return "вулиця";
            return names[(idx++) % names.Length];
        }

        bool SecondaryOk(Vector2 a, Vector2 b)
        {
            Vector2 mid = (a + b) * 0.5f;
            if (mid.magnitude > Map.radius - 20f) return false;
            for (int s = 0; s <= 10; s++)
            {
                Vector2 p = Vector2.Lerp(a, b, s / 10f);
                if (RiverDist(p) < riverHalf + 12f) return false;
                if (InBlocked(p, 2f)) return false;
            }
            if (NearestMainDist(mid) < 30f) return false;
            return true;
        }

        void BuildRoads()
        {
            var road = new MeshBuilder();
            var roadSmall = new MeshBuilder();
            var walk = new MeshBuilder();
            var paving = new MeshBuilder();
            int mainIdx = 0;
            foreach (var s in Segs)
            {
                float hw = s.HalfWidth;
                if (s.Road.IsPedestrian)
                {
                    paving.StripWorldUV(s.A, s.B, hw, 0.05f, 4f, hw);
                    walk.StripWorldUV(s.A, s.B, hw + 3f, 0.015f, 4f, hw + 3f);
                }
                else if (s.Road.kind == "street")
                {
                    bool horizontal = Mathf.Abs(s.A.y - s.B.y) < 0.1f;
                    roadSmall.Strip(s.A, s.B, hw, horizontal ? 0.035f : 0.04f, 8f, hw);
                    walk.StripWorldUV(s.A, s.B, hw + 3f, 0.015f, 4f, hw + 3f);
                }
                else
                {
                    road.Strip(s.A, s.B, hw, 0.06f + (mainIdx++ % 30) * 0.002f, 8f, hw * 0.6f);
                    walk.StripWorldUV(s.A, s.B, hw + 4f, 0.015f, 4f, hw + 4f);
                }
            }
            var plaza = Map.FindLandmark("plaza");
            if (plaza != null) paving.DiskWorldUV(plaza.Pos, plaza.w * 0.58f, 0.14f, 4f, 48);

            road.ToGameObject("Roads_Main", Mats.Get(Color.white, 0.2f, 0f, Tex.Road), root, false);
            roadSmall.ToGameObject("Roads_Small", Mats.Get(Color.white, 0.15f, 0f, Tex.RoadSmall), root, false);
            walk.ToGameObject("Sidewalks", Mats.Get(Color.white, 0.1f, 0f, Tex.Sidewalk), root, false);
            paving.ToGameObject("Paving", Mats.Get(Color.white, 0.1f, 0f, Tex.Paving), root, false);
        }

        // ---------------------------------------------------------------- river

        void BuildRiver()
        {
            var water = new MeshBuilder();
            var sand = new MeshBuilder();
            for (int i = 0; i < river.Length - 1; i++)
            {
                water.StripWorldUV(river[i], river[i + 1], riverHalf, 0.025f, 12f, riverHalf * 0.75f);
                sand.StripWorldUV(river[i], river[i + 1], riverHalf + 9f, 0.012f, 6f, (riverHalf + 9f) * 0.75f);
            }
            water.ToGameObject("River_Teteriv", Mats.Get(new Color(0.75f, 0.9f, 1f), 0.9f, 0f, Tex.Water), root, false);
            sand.ToGameObject("River_Banks", Mats.Get(Color.white, 0.05f, 0f, Tex.Sand), root, false);

            // Перила на мостах.
            var rail = Mats.Get(new Color(0.55f, 0.57f, 0.6f), 0.3f, 0.4f);
            foreach (var s in Segs)
            {
                if (s.Road.kind == "street") continue;
                float len = Vector2.Distance(s.A, s.B);
                Vector2 dir = s.Dir;
                float runStart = -1f;
                for (float t = 0; t <= len + 0.01f; t += 2f)
                {
                    bool over = RiverDist(s.A + dir * t) < riverHalf + 6f;
                    if (over && runStart < 0) runStart = t;
                    if ((!over || t + 2f > len) && runStart >= 0)
                    {
                        float a = runStart, b = t;
                        if (b - a > 4f) Railings(s.A + dir * a, s.A + dir * b, s.HalfWidth, rail);
                        runStart = -1f;
                    }
                }
            }
        }

        void Railings(Vector2 a, Vector2 b, float hw, Material m)
        {
            Vector2 d = (b - a).normalized;
            Vector2 r = new Vector2(d.y, -d.x);
            float len = Vector2.Distance(a, b);
            Quaternion rot = Quaternion.LookRotation(d.X0Z());
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 c = (a + b) * 0.5f + r * side * (hw + 0.4f);
                var go = Compat.Prim(PrimitiveType.Cube, propRoot, c.X0Z(0.6f), new Vector3(0.35f, 1.2f, len), m, true);
                go.transform.rotation = rot;
                go.name = "BridgeRail";
            }
        }

        // ---------------------------------------------------------------- parks

        void BuildParks()
        {
            var grass = new MeshBuilder();
            var paths = new MeshBuilder();
            foreach (var p in Map.parks)
            {
                Vector2 c = new Vector2(p.x, p.z);
                if (!p.forest)
                {
                    grass.RectWorldUV(c, new Vector2(p.w, p.d), 0.008f, 5f);
                    paths.StripWorldUV(c + new Vector2(-p.w * 0.5f, 0), c + new Vector2(p.w * 0.5f, 0), 2f, 0.02f, 4f, 0f);
                    paths.StripWorldUV(c + new Vector2(0, -p.d * 0.5f), c + new Vector2(0, p.d * 0.5f), 2f, 0.022f, 4f, 0f);
                    var lab = new GameObject("Park_" + p.name);
                    lab.transform.SetParent(propRoot);
                    lab.transform.position = c.X0Z(0);
                    Compat.Label(lab.transform, p.name, new Vector3(0, 9f, 0), 2.5f, new Color(0.85f, 1f, 0.8f), true);
                }
                float area = p.w * p.d;
                int count = Mathf.RoundToInt(area / (p.forest ? 200f : 380f));
                for (int i = 0; i < count; i++)
                {
                    Vector2 pt = c + new Vector2(R(-0.5f, 0.5f) * p.w, R(-0.5f, 0.5f) * p.d);
                    if (!p.forest && (Mathf.Abs(pt.x - c.x) < 4f || Mathf.Abs(pt.y - c.y) < 4f)) continue;
                    if (RiverDist(pt) < riverHalf + 4f) continue;
                    if (NearestEdge(pt) < 3f) continue;
                    AddTree(pt, p.forest ? R() < 0.8f : R() < 0.2f);
                }
            }
            grass.ToGameObject("Parks", Mats.Get(new Color(0.8f, 1f, 0.75f), 0.05f, 0f, Tex.Grass), root, false);
            paths.ToGameObject("ParkPaths", Mats.Get(Color.white, 0.1f, 0f, Tex.Paving), root, false);
        }

        void AddTree(Vector2 p, bool pine)
        {
            float s = R(0.8f, 1.3f);
            Quaternion rot = Quaternion.Euler(0, R(0, 90), 0);
            Vector3 bp = p.X0Z(0);
            Builder(p, trunkMat).BoxWalls(bp, rot, new Vector3(0.4f * s, 3f * s, 0.4f * s), Vector2.one);
            if (pine)
            {
                var c = Builder(p, pineMat);
                for (int k = 0; k < 3; k++)
                {
                    float w = (3.4f - 0.9f * k) * s;
                    c.Box(bp + Vector3.up * (2.2f + k * 1.8f) * s, rot * Quaternion.Euler(0, 45 * k, 0), new Vector3(w, 2.2f * s, w));
                }
            }
            else
            {
                var c = Builder(p, leafMats[rng.Next(leafMats.Length)]);
                c.Box(bp + Vector3.up * 2.6f * s, rot, new Vector3(3.6f * s, 3f * s, 3.6f * s));
                c.Box(bp + Vector3.up * 4.4f * s, rot * Quaternion.Euler(0, 45, 0), new Vector3(2.6f * s, 2.2f * s, 2.6f * s));
            }
            AddCollider(bp + Vector3.up * 1.5f * s, rot, new Vector3(0.5f * s, 3f * s, 0.5f * s));
        }

        // ---------------------------------------------------------------- landmarks

        void BuildLandmarks()
        {
            var lmRoot = new GameObject("Landmarks").transform;
            lmRoot.SetParent(root);
            foreach (var l in Map.landmarks)
            {
                var t = new GameObject("LM_" + l.name).transform;
                t.SetParent(lmRoot);
                t.position = l.Pos.X0Z(0);
                float h = 12f;
                switch (l.type)
                {
                    case "plaza": h = Plaza(t); break;
                    case "cathedral": h = Cathedral(t); break;
                    case "museum": h = Museum(t); break;
                    case "market": h = Market(t); break;
                    case "theatre": h = Theatre(t); break;
                    case "stadium": h = Stadium(t); break;
                    case "police": h = Police(t); break;
                    case "hospital": h = Hospital(t); break;
                    case "station": h = Station(t); break;
                    case "mall": h = Mall(t); break;
                    case "tower": h = Tower(t); break;
                    case "hill": h = Hill(t); break;
                    case "stairs": h = Stairs(t); break;
                }
                Compat.Label(t, l.name, new Vector3(0, h + 5f, 0), 3f, new Color(1f, 0.92f, 0.75f), true);
            }
        }

        GameObject P(PrimitiveType type, Transform t, float x, float y, float z, float sx, float sy, float sz, Material m, bool col = true)
        {
            return Compat.Prim(type, t, new Vector3(x, y, z), new Vector3(sx, sy, sz), m, col);
        }

        float Plaza(Transform t)
        {
            var stone = Mats.Get(new Color(0.7f, 0.68f, 0.64f));
            var water = Mats.Get(new Color(0.35f, 0.6f, 0.8f), 0.9f);
            P(PrimitiveType.Cylinder, t, 0, 0.5f, 0, 16, 0.5f, 16, stone);
            P(PrimitiveType.Cylinder, t, 0, 0.55f, 0, 14.5f, 0.52f, 14.5f, water, false);
            P(PrimitiveType.Cylinder, t, 0, 2f, 0, 1.6f, 2f, 1.6f, stone);
            P(PrimitiveType.Sphere, t, 0, 4.4f, 0, 2.2f, 1.2f, 2.2f, stone, false);
            return 6f;
        }

        float Cathedral(Transform t)
        {
            var white = Mats.Get(new Color(0.96f, 0.95f, 0.9f));
            var gold = Mats.Get(new Color(1f, 0.78f, 0.3f), 0.75f, 0.9f);
            P(PrimitiveType.Cube, t, 0, 7, 0, 22, 14, 22, white);
            P(PrimitiveType.Cylinder, t, 0, 18, 0, 9, 4, 9, white);
            P(PrimitiveType.Sphere, t, 0, 23.5f, 0, 9.5f, 9.5f, 9.5f, gold, false);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    P(PrimitiveType.Cylinder, t, sx * 7, 16.5f, sz * 7, 4, 2.5f, 4, white, false);
                    P(PrimitiveType.Sphere, t, sx * 7, 20f, sz * 7, 4.5f, 4.5f, 4.5f, gold, false);
                }
            P(PrimitiveType.Cube, t, 0, 30, 0, 0.3f, 3.5f, 0.3f, gold, false);
            P(PrimitiveType.Cube, t, 0, 30.6f, 0, 1.6f, 0.3f, 0.3f, gold, false);
            P(PrimitiveType.Cube, t, 0, 13, -15, 7, 26, 7, white);
            P(PrimitiveType.Sphere, t, 0, 27.5f, -15, 5, 5, 5, gold, false);
            return 32f;
        }

        float Museum(Transform t)
        {
            var body = Mats.Get(new Color(0.85f, 0.89f, 0.96f), 0.6f, 0.1f);
            var white = Mats.Get(new Color(0.95f, 0.95f, 0.97f), 0.5f);
            var red = Mats.Get(new Color(0.8f, 0.15f, 0.12f));
            P(PrimitiveType.Cube, t, 0, 4.5f, -10, 30, 9, 22, body);
            P(PrimitiveType.Cylinder, t, 0, 10, 14, 2.6f, 10, 2.6f, white);
            P(PrimitiveType.Sphere, t, 0, 21, 14, 2.6f, 5, 2.6f, red, false);
            for (int i = 0; i < 3; i++)
            {
                var fin = P(PrimitiveType.Cube, t, 0, 2.2f, 14, 0.25f, 4f, 2.4f, red, false);
                fin.transform.localRotation = Quaternion.Euler(0, i * 120f, 0);
                fin.transform.localPosition += fin.transform.localRotation * new Vector3(0, 0, 1.8f);
            }
            return 24f;
        }

        float Market(Transform t)
        {
            var hall = Mats.Get(new Color(0.82f, 0.66f, 0.46f));
            P(PrimitiveType.Cube, t, 0, 4, 4, 46, 8, 20, hall);
            Color[] cols = { new Color(0.9f, 0.2f, 0.2f), new Color(0.2f, 0.5f, 0.9f), new Color(0.95f, 0.8f, 0.2f), new Color(0.3f, 0.75f, 0.35f) };
            var stallMat = Mats.Get(new Color(0.75f, 0.72f, 0.68f));
            for (int i = 0; i < 8; i++)
            {
                float x = -20f + i * 5.7f;
                P(PrimitiveType.Cube, t, x, 1.1f, -10, 4, 2.2f, 2.6f, stallMat);
                P(PrimitiveType.Cube, t, x, 2.6f, -11, 4.4f, 0.15f, 2.2f, Mats.Get(cols[i % cols.Length]), false);
            }
            return 9f;
        }

        float Theatre(Transform t)
        {
            var cream = Mats.Get(new Color(0.93f, 0.88f, 0.76f));
            P(PrimitiveType.Cube, t, 0, 8, 4, 36, 16, 20, cream);
            for (int i = 0; i < 6; i++)
                P(PrimitiveType.Cylinder, t, -12.5f + i * 5f, 6, -8, 1.4f, 6, 1.4f, cream);
            P(PrimitiveType.Cube, t, 0, 13.2f, -8, 30, 2.4f, 4, cream);
            P(PrimitiveType.Cube, t, 0, 0.3f, -11, 30, 0.6f, 3, cream);
            return 17f;
        }

        float Stadium(Transform t)
        {
            P(PrimitiveType.Cube, t, 0, 0.05f, 0, 72, 0.1f, 48, Mats.Get(new Color(0.3f, 0.6f, 0.25f)), false);
            var blue = Mats.Get(new Color(0.2f, 0.35f, 0.7f));
            var grey = Mats.Get(new Color(0.6f, 0.6f, 0.62f));
            P(PrimitiveType.Cube, t, 0, 3.5f, 30, 84, 7, 8, blue);
            P(PrimitiveType.Cube, t, 0, 3.5f, -30, 84, 7, 8, blue);
            P(PrimitiveType.Cube, t, 42, 3.5f, 0, 8, 7, 52, grey);
            P(PrimitiveType.Cube, t, -42, 3.5f, 0, 8, 7, 52, grey);
            var lamp = Mats.Get(new Color(1f, 0.97f, 0.85f), 0.5f, 0f, null, 1.5f);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    P(PrimitiveType.Cube, t, sx * 47, 14, sz * 35, 0.6f, 28, 0.6f, grey);
                    P(PrimitiveType.Cube, t, sx * 47, 28.5f, sz * 35, 4, 2, 0.6f, lamp, false);
                }
            return 30f;
        }

        float Police(Transform t)
        {
            P(PrimitiveType.Cube, t, 0, 5, 0, 30, 10, 20, Mats.Get(new Color(0.92f, 0.94f, 0.98f)));
            P(PrimitiveType.Cube, t, 0, 7.4f, 0, 30.3f, 1.2f, 20.3f, Mats.Get(new Color(0.1f, 0.3f, 0.8f)), false);
            Compat.Label(t, "ПОЛІЦІЯ", new Vector3(0, 9f, -10.3f), 1.6f, new Color(0.1f, 0.25f, 0.7f), false);
            return 11f;
        }

        float Hospital(Transform t)
        {
            P(PrimitiveType.Cube, t, 0, 9, 0, 40, 18, 22, Mats.Get(new Color(0.96f, 0.97f, 0.97f)));
            var red = Mats.Get(new Color(0.9f, 0.1f, 0.1f), 0.3f, 0f, null, 0.8f);
            P(PrimitiveType.Cube, t, 0, 13, -11.2f, 6, 1.6f, 0.3f, red, false);
            P(PrimitiveType.Cube, t, 0, 13, -11.2f, 1.6f, 6, 0.3f, red, false);
            Compat.Label(t, "ЛІКАРНЯ", new Vector3(0, 7.5f, -11.3f), 1.8f, new Color(0.8f, 0.1f, 0.1f), false);
            return 19f;
        }

        float Station(Transform t)
        {
            var cream = Mats.Get(new Color(0.96f, 0.88f, 0.6f));
            var white = Mats.Get(Color.white);
            var grey = Mats.Get(new Color(0.5f, 0.5f, 0.52f));
            P(PrimitiveType.Cube, t, 0, 6.5f, 8, 64, 13, 16, cream);
            P(PrimitiveType.Cube, t, 0, 12, 8, 12, 24, 14, cream);
            var clock = P(PrimitiveType.Cylinder, t, 0, 19, 15.2f, 5, 0.3f, 5, white, false);
            clock.transform.localRotation = Quaternion.Euler(90, 0, 0);
            P(PrimitiveType.Sphere, t, 0, 25, 8, 3, 3, 3, Mats.Get(new Color(0.3f, 0.5f, 0.45f), 0.4f), false);
            P(PrimitiveType.Cube, t, 0, 0.5f, -12, 130, 1f, 8, grey);
            P(PrimitiveType.Cube, t, 0, 5, -12, 120, 0.4f, 6, Mats.Get(new Color(0.35f, 0.4f, 0.45f)), false);
            for (int r = 0; r < 2; r++)
                P(PrimitiveType.Cube, t, 0, 0.08f, -19 - r * 1.5f, 140, 0.16f, 0.2f, Mats.Get(new Color(0.3f, 0.28f, 0.26f), 0.6f, 0.8f), false);
            var lab = Compat.Label(t, Map.city.ToUpper(), new Vector3(0, 11.5f, 16.3f), 2f, new Color(0.2f, 0.25f, 0.4f), false);
            lab.transform.localRotation = Quaternion.Euler(0, 180, 0);
            return 26f;
        }

        float Mall(Transform t)
        {
            P(PrimitiveType.Cube, t, 0, 7, 0, 60, 14, 40, Mats.Get(new Color(0.45f, 0.6f, 0.75f), 0.85f, 0.3f));
            P(PrimitiveType.Cube, t, 0, 14.3f, 0, 61, 0.8f, 41, Mats.Get(new Color(0.9f, 0.9f, 0.92f)), false);
            Compat.Label(t, "ТОРГОВИЙ ЦЕНТР", new Vector3(0, 11f, -20.3f), 2f, new Color(1f, 0.4f, 0.6f), false);
            return 15f;
        }

        float Tower(Transform t)
        {
            var red = Mats.Get(new Color(0.85f, 0.2f, 0.15f));
            var white = Mats.Get(new Color(0.95f, 0.95f, 0.95f));
            float y = 0;
            for (int i = 0; i < 8; i++)
            {
                float w = Mathf.Lerp(7f, 2f, i / 7f);
                P(PrimitiveType.Cube, t, 0, y + 7.5f, 0, w, 15f, w, i % 2 == 0 ? red : white, i == 0);
                y += 15f;
            }
            P(PrimitiveType.Cylinder, t, 0, y + 6f, 0, 0.4f, 6f, 0.4f, white, false);
            P(PrimitiveType.Sphere, t, 0, y + 12.5f, 0, 1.2f, 1.2f, 1.2f, Mats.Get(Color.red, 0.5f, 0f, null, 3f), false);
            return y + 14f;
        }

        float Hill(Transform t)
        {
            P(PrimitiveType.Cylinder, t, 0, 0.3f, 0, 34, 0.3f, 26, Mats.Get(new Color(0.35f, 0.55f, 0.28f)), false);
            P(PrimitiveType.Cube, t, 0, 6, 0, 2, 12, 2, Mats.Get(new Color(0.75f, 0.73f, 0.7f)));
            P(PrimitiveType.Cube, t, 0, 0.6f, 0, 5, 1.2f, 5, Mats.Get(new Color(0.6f, 0.58f, 0.55f)));
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                AddTree(t.position.XZ() + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 13f, false);
            }
            return 12f;
        }

        // ---------------------------------------------------------------- buildings

        IEnumerator BuildBuildings()
        {
            float step = 26f, R0 = Map.radius;
            int rows = Mathf.CeilToInt(2 * R0 / step), row = 0;
            for (float z = -R0; z <= R0; z += step, row++)
            {
                for (float x = -R0; x <= R0; x += step)
                {
                    Vector2 p = new Vector2(x + R(-4f, 4f), z + R(-4f, 4f));
                    float r = p.magnitude;
                    if (r > R0) continue;
                    TryPlaceBuilding(p, r);
                }
                if (row % 3 == 0)
                {
                    Progress = 0.4f + 0.45f * row / rows;
                    yield return null;
                }
            }
        }

        void TryPlaceBuilding(Vector2 p, float r)
        {
            if (InBlocked(p, 8f)) return;
            float rd = RiverDist(p);
            if (rd < riverHalf + 14f) return;

            bool bohunia = p.x < -280f && p.y > 280f;
            bool houses = r > 640f || (bohunia && R() < 0.6f);
            int kind;
            float w, dpt, h;
            if (r < 260f)
            {
                kind = 0; w = R(12, 18); dpt = R(11, 16);
                h = Mathf.Round(R(2f, 5f)) * 3.4f;
                if (r > 140f && R() < 0.15f) h = 27f;
            }
            else if (!houses)
            {
                float q = R();
                if (q < 0.55f) { kind = 1; w = R(14, 19); dpt = R(11, 13); h = 15f; }
                else if (q < 0.85f) { kind = 1; w = R(14, 19); dpt = R(12, 14); h = 27f; }
                else { kind = 2; w = R(13, 16); dpt = R(13, 16); h = Mathf.Round(R(12f, 16f)) * 3f; }
            }
            else
            {
                if (R() < 0.35f) return;
                kind = 3; w = R(7, 10); dpt = R(7, 10); h = R() < 0.5f ? 3.2f : 6.2f;
            }

            float half = Mathf.Max(w, dpt) * 0.55f;
            RoadSeg seg;
            float d = NearestRoad(p, out seg);
            if (d - seg.HalfWidth < half + 5f) return;
            if (rd < riverHalf + 14f + half) return;

            Vector2 dir = seg.Dir;
            Quaternion rot = Quaternion.Euler(0, Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg, 0);
            Vector3 size = new Vector3(dpt, h, w);
            Vector3 bp = p.X0Z(0);

            Material wall;
            switch (kind)
            {
                case 0: wall = oldMats[rng.Next(oldMats.Length)]; break;
                case 1: wall = panelMats[rng.Next(panelMats.Length)]; break;
                case 2: wall = towerMats[rng.Next(towerMats.Length)]; break;
                default: wall = houseMats[rng.Next(houseMats.Length)]; break;
            }
            float floorH = kind == 0 ? 3.4f : 3f;
            Builder(p, wall).BoxWalls(bp, rot, size, new Vector2(8f, floorH * 2f), rng.Next(2) * 4f / 8f);
            // Витрины: старый центр и дома у магистралей
            bool shops = kind != 3 && (kind == 0 || (seg.Road != null && seg.Road.kind == "main") || R() < 0.25f);
            if (shops)
            {
                float sh = floorH + 0.2f;
                Builder(p, shopMat).BoxWalls(bp, rot, new Vector3(dpt + 0.25f, sh, w + 0.25f), new Vector2(4f, sh));
                // козырёк над витринами со стороны улицы и наоборот
                var awn = awningMats[rng.Next(awningMats.Length)];
                for (int sd = -1; sd <= 1; sd += 2)
                    Builder(p, awn).Box(bp + rot * new Vector3(sd * (dpt * 0.5f + 0.75f), sh - 0.05f, 0), rot, new Vector3(1.3f, 0.12f, w * 0.9f));
            }
            if (kind == 3)
                Builder(p, roofHouseMats[rng.Next(roofHouseMats.Length)]).GableRoof(bp, rot, size, R(2f, 3.2f));
            else
            {
                Builder(p, roofMat).BoxTop(bp, rot, size, 4f);
                // карниз / парапет
                float ch = kind == 0 ? 0.9f : 0.6f, ov = kind == 0 ? 0.6f : 0.3f;
                var cor = Builder(p, corniceMat);
                cor.BoxWalls(bp + Vector3.up * (h - 0.15f), rot, new Vector3(dpt + ov, ch, w + ov), new Vector2(4f, ch));
                cor.BoxTop(bp + Vector3.up * (h - 0.15f), rot, new Vector3(dpt + ov, ch, w + ov), 4f);
                if (kind == 0)
                    cor.BoxWalls(bp + Vector3.up * (floorH + 0.25f), rot, new Vector3(dpt + 0.3f, 0.25f, w + 0.3f), new Vector2(4f, 0.25f));
                if (kind != 0 && R() < 0.5f) // будка ліфта на даху
                    Builder(p, roofMat).Box(bp + Vector3.up * (h + ch - 0.15f), rot, new Vector3(3, 2.5f, 4));
                // балконы на панельках (длинные фасады ±X)
                if (kind == 1)
                {
                    var bal = Builder(p, balconyMat);
                    int floors = Mathf.RoundToInt(h / 3f);
                    int cols = Mathf.FloorToInt(w / 4f);
                    float z0 = -(cols - 1) * 2f;
                    for (int c = 0; c < cols; c++)
                    {
                        if ((c + rng.Next(2)) % 2 != 0) continue;
                        for (int f = 1; f < floors; f++)
                            for (int sd = -1; sd <= 1; sd += 2)
                                bal.Box(bp + rot * new Vector3(sd * (dpt * 0.5f + 0.55f), f * 3f - 0.05f, z0 + c * 4f), rot, new Vector3(1.1f, 1.05f, 3.2f));
                    }
                }
            }
            AddCollider(bp + Vector3.up * h * 0.5f, rot, size);
        }

        // ---------------------------------------------------------------- street trees & signs

        void BuildStreetTrees()
        {
            foreach (var s in Segs)
            {
                if (s.Road.kind != "main") continue;
                float len = Vector2.Distance(s.A, s.B);
                Vector2 dir = s.Dir, rgt = new Vector2(dir.y, -dir.x);
                for (float t = 10f; t < len - 10f; t += 22f)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        if (R() > 0.7f) continue;
                        Vector2 p = s.A + dir * t + rgt * side * (s.HalfWidth + 2.5f);
                        if (p.magnitude < 55f) continue;
                        if (RiverDist(p) < riverHalf + 6f) continue;
                        if (InBlocked(p, 0f)) continue;
                        if (NearestEdge(p) < 1.5f) continue;
                        if (Occupied(p)) continue;
                        if (Map.seaside && RiverDist(p) < 650f) AddPalm(p); else AddTree(p, false);
                    }
                }
            }
        }

        void BuildSigns()
        {
            var signRoot = new GameObject("StreetSigns").transform;
            signRoot.SetParent(propRoot);
            var pole = Mats.Get(new Color(0.25f, 0.26f, 0.28f), 0.4f, 0.6f);
            var plate = Mats.Get(new Color(0.08f, 0.28f, 0.62f), 0.4f);
            foreach (var road in Map.roads)
            {
                for (int i = 0; i < road.PointCount - 1; i++)
                {
                    Vector2 a = road.P(i), b = road.P(i + 1);
                    Vector2 dir = (b - a).normalized, rgt = new Vector2(dir.y, -dir.x);
                    float hw = road.width * 0.5f;
                    Vector2 p = a + dir * (hw + 10f) + rgt * (hw + 2.5f);
                    if (RiverDist(p) < riverHalf + 4f || NearestEdge(p) < 1f) continue;
                    Sign(signRoot, p, dir, road.name, pole, plate);
                }
            }
            int k = 0;
            foreach (var s in Segs)
            {
                if (s.Road.kind != "street") continue;
                if ((k++ % 2) != 0) continue;
                Vector2 dir = s.Dir, rgt = new Vector2(dir.y, -dir.x);
                Vector2 p = s.A + dir * 14f + rgt * (s.HalfWidth + 2f);
                if (NearestEdge(p) < 1f) continue;
                Sign(signRoot, p, dir, s.Road.name, pole, plate);
            }
        }

        void Sign(Transform parent, Vector2 pos, Vector2 dir, string name, Material pole, Material plate)
        {
            var go = new GameObject("Sign_" + name);
            go.transform.SetParent(parent);
            go.transform.position = pos.X0Z(0);
            go.transform.rotation = Quaternion.LookRotation(dir.X0Z());
            float w = 0.6f + name.Length * 0.19f;
            Compat.Prim(PrimitiveType.Cylinder, go.transform, new Vector3(0, 1.6f, 0), new Vector3(0.12f, 1.6f, 0.12f), pole);
            Compat.Prim(PrimitiveType.Cube, go.transform, new Vector3(0, 3.35f, 0), new Vector3(w, 0.55f, 0.06f), plate);
            Compat.Label(go.transform, name, new Vector3(0, 3.35f, -0.045f), 0.32f, Color.white, false);
            var back = Compat.Label(go.transform, name, new Vector3(0, 3.35f, 0.045f), 0.32f, Color.white, false);
            back.transform.localRotation = Quaternion.Euler(0, 180, 0);
        }

        // ---------------------------------------------------------------- finalize

        void FlushChunks()
        {
            foreach (var kv in chunks)
                foreach (var mm in kv.Value)
                    if (mm.Value.VertexCount > 0)
                        mm.Value.ToGameObject("Chunk_" + kv.Key.x + "_" + kv.Key.y, mm.Key, chunkRoot);
            chunks.Clear();
        }

        void ComputePoints()
        {
            foreach (var s in Segs)
            {
                if (s.Road.IsPedestrian) continue;
                float len = Vector2.Distance(s.A, s.B);
                Vector2 dir = s.Dir;
                for (float t = 6f; t < len - 6f; t += 14f)
                {
                    Vector2 p = s.A + dir * t;
                    if (RiverDist(p) < riverHalf + 4f || InBlocked(p, 0f) || Occupied(p)) continue;
                    RoadPoints.Add(new RoadPoint { Pos = p.X0Z(0), Dir = dir.X0Z(), HalfWidth = s.HalfWidth, Road = s.Road });
                }
            }
            SpawnPoint = new Vector3(Map.spawnX, 0, Map.spawnZ);
            var pol = Map.FindLandmark("police");
            PoliceStationPoint = pol != null ? new Vector3(pol.x, 0, pol.z - pol.d * 0.5f - 6f) : SpawnPoint;
            var hos = Map.FindLandmark("hospital");
            HospitalPoint = hos != null ? new Vector3(hos.x, 0, hos.z - hos.d * 0.5f - 6f) : SpawnPoint;
        }
    }
}
