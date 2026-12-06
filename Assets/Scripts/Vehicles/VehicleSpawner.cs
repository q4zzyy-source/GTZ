using System.Collections.Generic;
using UnityEngine;

namespace GTZ
{
    /// <summary>Расставляет припаркованные машины вдоль улиц (этап 1). Трафик с ИИ — этап 2.</summary>
    public class VehicleSpawner : MonoBehaviour
    {
        public int ParkedCount = 170;
        public RoadGraph Graph;
        readonly List<Vector3> used = new List<Vector3>();

        public void SpawnParked(CityGenerator city)
        {
            var rng = new System.Random(777);
            var parent = new GameObject("ParkedCars").transform;
            int attempts = 0, placed = 0;
            var pts = city.RoadPoints;
            if (pts.Count == 0) return;

            // Пара машин гарантированно рядом с точкой старта
            Vector3 sp = city.SpawnPoint;
            TryPlace(city, sp + new Vector3(8f, 0, 6f), Quaternion.Euler(0, 90, 0), VehicleType.Sedan, rng, parent);
            TryPlace(city, sp + new Vector3(-6f, 0, 10f), Quaternion.Euler(0, 180, 0), VehicleType.Hatchback, rng, parent);

            // Полицейские машины у отделения (украсть такую — сразу розыск)
            var pol = city.Map.FindLandmark("police");
            if (pol != null)
            {
                for (int i = 0; i < 2; i++)
                    TryPlace(city, new Vector3(pol.x - 8f + i * 16f, 0, pol.z - pol.d * 0.5f - 4f), Quaternion.Euler(0, 90, 0), VehicleType.Police, rng, parent);
            }

            while (placed < ParkedCount && attempts < ParkedCount * 8)
            {
                attempts++;
                var p = pts[rng.Next(pts.Count)];
                if (p.Road.IsPedestrian) continue;
                int side = rng.Next(2) == 0 ? -1 : 1;
                Vector3 right = Vector3.Cross(Vector3.up, p.Dir);
                Vector3 pos = p.Pos + right * side * (p.HalfWidth - (p.Road.kind == "street" ? 0.9f : 1.3f));
                Quaternion rot = Quaternion.LookRotation(p.Dir * side);
                if (TryPlace(city, pos, rot, VehicleFactory.RandomCivilType(rng), rng, parent)) placed++;
            }
        }

        bool TryPlace(CityGenerator city, Vector3 pos, Quaternion rot, VehicleType type, System.Random rng, Transform parent)
        {
            foreach (var u in used) if ((u - pos).sqrMagnitude < 8f * 8f) return false;
            if (pos.XZ().magnitude < 48f && type != VehicleType.Sedan && type != VehicleType.Hatchback) return false;
            if (city.IsInWater(pos)) return false;
            if (Graph != null && type != VehicleType.Police)
                foreach (var n in Graph.Nodes)
                    if (n.Edges.Count > 2 && (n.Pos3 - pos).sqrMagnitude < 18f * 18f) return false;
            var vc = VehicleFactory.Create(type, pos + Vector3.up * 0.85f, rot, rng);
            vc.transform.SetParent(parent, true);
            used.Add(pos);
            return true;
        }
    }
}
