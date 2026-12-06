using System.Collections.Generic;
using UnityEngine;

namespace GTZ
{
    /// <summary>Держит вокруг игрока заданное число машин трафика: спавнит вне поля зрения, удаляет далёкие и застрявшие.</summary>
    public class TrafficManager : MonoBehaviour
    {
        public static TrafficManager I;
        public static readonly int[] DensityCars = { 14, 28, 44 };

        public int MaxCars = 28;
        readonly List<TrafficAI> cars = new List<TrafficAI>();
        RoadGraph graph;
        float timer;
        Transform root;

        void Awake() { I = this; }

        public void Init(RoadGraph g)
        {
            graph = g;
            root = new GameObject("Traffic").transform;
            ApplyDensity();
        }

        public void ApplyDensity()
        {
            int d = Mathf.Clamp(PlayerPrefs.GetInt("gtz_traffic", 1), 0, 2);
            MaxCars = DensityCars[d];
        }

        bool Active
        {
            get
            {
                var gm = GameManager.I;
                return gm != null && graph != null && (gm.State == GameState.Playing || gm.State == GameState.Dead);
            }
        }

        void Update()
        {
            if (!Active) return;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = 0.4f;

            Vector3 focus = GameManager.I.FocusPoint;
            for (int i = cars.Count - 1; i >= 0; i--)
            {
                var c = cars[i];
                if (c == null) { cars.RemoveAt(i); continue; }
                if (c.Car == null || c.Car.Driver != DriverType.AI) { cars.RemoveAt(i); continue; }
                float d = Vector3.Distance(c.transform.position, focus);
                bool visible = InView(c.transform.position);
                if ((d > 280f && !visible) || d > 420f || (c.StuckTime > 12f && !visible) || c.transform.position.y < -10f)
                {
                    Destroy(c.gameObject);
                    cars.RemoveAt(i);
                }
            }
            for (int k = 0; k < 2 && cars.Count < MaxCars; k++) TrySpawn(focus);
        }

        static bool InView(Vector3 pos)
        {
            var cam = GameManager.I.Cam;
            Vector3 v = cam.WorldToViewportPoint(pos);
            return v.z > 0 && v.x > -0.15f && v.x < 1.15f && v.y > -0.15f && v.y < 1.15f;
        }

        void TrySpawn(Vector3 focus)
        {
            if (graph.Edges.Count == 0) return;
            for (int attempt = 0; attempt < 15; attempt++)
            {
                var e = graph.Edges[Random.Range(0, graph.Edges.Count)];
                if (e.Length < 30f) continue;
                var from = Random.value < 0.5f ? e.A : e.B;
                float s = Random.Range(12f, e.Length - 12f);
                Vector3 pos = e.LanePoint(from, s);
                float d = Vector3.Distance(pos, focus);
                if (d < 90f || d > 240f) continue;
                if (d < 170f && InView(pos)) continue;
                if (CityGenerator.I != null && CityGenerator.I.IsInWater(pos)) continue;
                bool free = true;
                foreach (var vc in VehicleController.All)
                    if (vc != null && (vc.transform.position - pos).sqrMagnitude < 100f) { free = false; break; }
                if (!free) continue;

                Vector2 dir = e.DirFrom(from);
                var car = VehicleFactory.Create(VehicleFactory.RandomCivilType(new System.Random(Random.Range(0, 1 << 30))),
                    pos + Vector3.up * 0.85f, Quaternion.LookRotation(dir.X0Z()));
                car.transform.SetParent(root, true);
                car.Driver = DriverType.AI;
                var ai = car.gameObject.AddComponent<TrafficAI>();
                ai.Init(e, from);
                cars.Add(ai);
                return;
            }
        }

        /// <summary>Игрок выкидывает водителя: ИИ снимается, из машины выбегает испуганный пешеход.</summary>
        public void Eject(VehicleController vc)
        {
            var ai = vc.GetComponent<TrafficAI>();
            if (ai != null)
            {
                cars.Remove(ai);
                Destroy(ai);
            }
            vc.Driver = DriverType.None;
            Vector3 exit = vc.GetExitPoint();
            if (PedestrianManager.I != null)
            {
                var ped = PedestrianManager.I.SpawnAt(exit);
                if (ped != null) ped.Flee(vc.transform.position, 8f);
            }
        }

        public void DespawnAll()
        {
            foreach (var c in cars) if (c != null) Destroy(c.gameObject);
            cars.Clear();
        }
    }
}
