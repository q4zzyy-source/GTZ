using UnityEngine;

namespace GTZ
{
    /// <summary>Поддерживает толпу пешеходов вокруг игрока.</summary>
    public class PedestrianManager : MonoBehaviour
    {
        public static PedestrianManager I;
        public static readonly int[] DensityPeds = { 18, 36, 56 };

        public int MaxPeds = 36;
        RoadGraph graph;
        Transform root;
        float timer;

        void Awake() { I = this; }

        public void Init(RoadGraph g)
        {
            graph = g;
            root = new GameObject("Pedestrians").transform;
            ApplyDensity();
        }

        public void ApplyDensity()
        {
            MaxPeds = DensityPeds[Mathf.Clamp(PlayerPrefs.GetInt("gtz_traffic", 1), 0, 2)];
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || graph == null) return;
            if (gm.State != GameState.Playing && gm.State != GameState.Dead) return;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = 0.35f;

            Vector3 focus = gm.FocusPoint;
            int alive = 0;
            for (int i = Pedestrian.All.Count - 1; i >= 0; i--)
            {
                var p = Pedestrian.All[i];
                if (p == null) continue;
                float d = Vector3.Distance(p.transform.position, focus);
                if (d > 190f) { Destroy(p.gameObject); continue; }
                if (!p.IsDead) alive++;
            }
            for (int k = 0; k < 3 && alive < MaxPeds; k++)
                if (TrySpawn(focus)) alive++;
        }

        bool TrySpawn(Vector3 focus)
        {
            if (graph.Edges.Count == 0) return false;
            var cam = gameObject.GetComponent<GameManager>().Cam;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                var e = graph.Edges[Random.Range(0, graph.Edges.Count)];
                var from = Random.value < 0.5f ? e.A : e.B;
                float s = Random.Range(0f, e.Length);
                int side = Random.value < 0.5f ? -1 : 1;
                Vector3 pos = e.SidewalkPoint(from, s, side);
                float d = Vector3.Distance(pos, focus);
                if (d < 35f || d > 150f) continue;
                Vector3 v = cam.WorldToViewportPoint(pos);
                bool inView = v.z > 0 && v.x > -0.1f && v.x < 1.1f && v.y > -0.1f && v.y < 1.1f;
                if (inView && d < 70f) continue;
                if (CityGenerator.I != null && (CityGenerator.I.IsInWater(pos) || CityGenerator.I.InBlocked(pos.XZ(), -2f))) continue;
                var ped = Pedestrian.Create(pos, root);
                ped.PlaceOnSidewalk(e, from, s, side);
                return true;
            }
            return false;
        }

        /// <summary>Пешеход в произвольной точке (например, выкинутый из машины водитель).</summary>
        public Pedestrian SpawnAt(Vector3 pos)
        {
            var ped = Pedestrian.Create(pos, root);
            ped.SetFree();
            return ped;
        }

        public void DespawnAll()
        {
            for (int i = Pedestrian.All.Count - 1; i >= 0; i--)
                if (Pedestrian.All[i] != null) Destroy(Pedestrian.All[i].gameObject);
        }
    }
}
