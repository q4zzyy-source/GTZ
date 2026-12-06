using System.Collections.Generic;
using UnityEngine;

namespace GTZ
{
    /// <summary>
    /// Розыск 0–5 звёзд. Звёзды даются за преступления на глазах у полиции/свидетелей.
    /// Пока полиция видит игрока — таймер не идёт. Скрылся и переждал — розыск снят.
    /// </summary>
    public class WantedSystem : MonoBehaviour
    {
        public static WantedSystem I;

        public int Stars { get; private set; }
        public bool PlayerSeen { get; private set; }
        public Vector3 LastKnownPos { get; private set; }
        public float BustProgress { get; private set; }
        public readonly List<PoliceAI> Units = new List<PoliceAI>();

        public float SearchTime { get { return 8f + Stars * 5f; } }
        public float SearchRadius { get { return 60f + Stars * 30f; } }
        public float TimeUnseen { get { return Time.time - lastSeenTime; } }

        float lastSeenTime, spawnTimer, seenTimer, bustTimer;
        readonly Dictionary<string, float> crimeCooldown = new Dictionary<string, float>();
        static readonly int[] UnitsPerStar = { 0, 2, 3, 5, 7, 9 };

        void Awake() { I = this; }

        bool Playing { get { return GameManager.I != null && GameManager.I.State == GameState.Playing; } }

        Vector3 PlayerPos
        {
            get
            {
                var p = PlayerController.I;
                if (p == null) return Vector3.zero;
                return p.CurrentVehicle != null ? p.CurrentVehicle.transform.position : p.transform.position;
            }
        }

        public void ReportCrime(int stars, string text, Vector3 pos, bool witnessed)
        {
            if (!Playing || !witnessed) return;
            float until;
            if (crimeCooldown.TryGetValue(text, out until) && Time.time < until) return;
            crimeCooldown[text] = Time.time + 4f;

            int before = Stars;
            Stars = Mathf.Clamp(Stars + stars, 0, 5);
            lastSeenTime = Time.time;
            PlayerSeen = true;
            LastKnownPos = pos;
            if (Stars > before && GameUI.I != null) GameUI.I.Notify(text);
            if (before == 0 && Stars > 0) spawnTimer = 1.5f;
        }

        public void OnVehicleStolen(VehicleController vc)
        {
            Vector3 pos = vc.transform.position;
            if (vc.IsPolice)
            {
                ReportCrime(2, "Викрадення поліцейського авто", pos, true);
                return;
            }
            bool witnessed = AnyPoliceSees(pos, 60f) || Random.value < 0.25f;
            if (witnessed) ReportCrime(1, "Викрадення авто — свідки викликали поліцію", pos, true);
        }

        public void OnPedestrianHit(Vector3 pos)
        {
            bool witnessed = AnyPoliceSees(pos, 70f) || Random.value < 0.55f;
            if (witnessed) ReportCrime(1, "Наїзд на пішохода", pos, true);
        }

        public void OnCarjack(VehicleController vc)
        {
            Vector3 pos = vc.transform.position;
            bool witnessed = AnyPoliceSees(pos, 60f) || Random.value < 0.6f;
            if (witnessed) ReportCrime(1, "Викрадення авто з водієм", pos, true);
        }

        /// <summary>Чит/отладка: добавить звезду.</summary>
        public void DebugAddStar()
        {
            ReportCrime(1, "Розшук +1 (F1)", PlayerPos, true);
            crimeCooldown.Remove("Розшук +1 (F1)");
        }

        public void Clear(bool silent)
        {
            if (Stars > 0 && !silent && GameUI.I != null) GameUI.I.Notify("Розшук знято");
            Stars = 0;
            PlayerSeen = false;
            BustProgress = 0f;
            bustTimer = 0f;
            foreach (var u in Units) if (u != null) u.Retreating = true;
        }

        public void DespawnAll()
        {
            foreach (var u in Units) if (u != null) Destroy(u.gameObject);
            Units.Clear();
            for (int i = PoliceOfficer.All.Count - 1; i >= 0; i--)
                if (PoliceOfficer.All[i] != null) Destroy(PoliceOfficer.All[i].gameObject);
        }

        bool AnyPoliceSees(Vector3 pos, float range)
        {
            foreach (var vc in VehicleController.All)
            {
                if (vc == null || !vc.IsPolice || vc.Driver == DriverType.Player) continue;
                if (HasLineOfSight(vc.transform.position + Vector3.up * 1.2f, pos + Vector3.up * 1f, range)) return true;
            }
            return false;
        }

        static bool HasLineOfSight(Vector3 from, Vector3 to, float range)
        {
            Vector3 d = to - from;
            if (d.magnitude > range) return false;
            return !Physics.Raycast(from, d.normalized, d.magnitude, Compat.WorldMask, QueryTriggerInteraction.Ignore);
        }

        void Update()
        {
            if (!Playing) return;
            Units.RemoveAll(u => u == null);
            Vector3 pp = PlayerPos;

            // Уборка отступивших/далёких машин
            for (int i = Units.Count - 1; i >= 0; i--)
            {
                var u = Units[i];
                float d = Vector3.Distance(u.transform.position, pp);
                if (d > 420f || (u.Retreating && d > 70f && !InView(u.transform.position)))
                {
                    Destroy(u.gameObject);
                    Units.RemoveAt(i);
                }
            }

            if (Stars == 0) { BustProgress = 0f; return; }

            seenTimer -= Time.deltaTime;
            if (seenTimer <= 0f)
            {
                seenTimer = 0.25f;
                PlayerSeen = false;
                foreach (var u in Units)
                {
                    if (u == null || u.Retreating) continue;
                    float d = Vector3.Distance(u.transform.position, pp);
                    if (d < 25f || HasLineOfSight(u.transform.position + Vector3.up * 1.2f, pp + Vector3.up, 90f))
                    {
                        PlayerSeen = true;
                        break;
                    }
                }
                if (!PlayerSeen)
                    foreach (var o in PoliceOfficer.All)
                        if (o != null && HasLineOfSight(o.transform.position + Vector3.up * 1.6f, pp + Vector3.up, 60f)) { PlayerSeen = true; break; }
                if (PlayerSeen)
                {
                    lastSeenTime = Time.time;
                    LastKnownPos = pp;
                }
            }

            if (!PlayerSeen && TimeUnseen > SearchTime)
            {
                Clear(false);
                return;
            }

            spawnTimer -= Time.deltaTime;
            if (Units.Count < UnitsPerStar[Stars] && spawnTimer <= 0f)
            {
                spawnTimer = 2.5f;
                SpawnUnit(pp);
            }

            UpdateBust(pp);
        }

        void UpdateBust(Vector3 pp)
        {
            var p = PlayerController.I;
            bool onFoot = p.CurrentVehicle == null;
            float playerSpeed = onFoot ? p.HorizontalSpeed : p.CurrentVehicle.Speed;
            bool near = false;
            float rate = 1f;
            if (onFoot)
            {
                foreach (var o in PoliceOfficer.All)
                    if (o != null && !o.Returning && o.DistToPlayer < 1.9f) { near = true; rate = 1.5f; break; }
            }
            if (!near && playerSpeed < 2.5f)
            {
                foreach (var u in Units)
                {
                    if (u == null || u.Retreating) continue;
                    if (Vector3.Distance(u.transform.position, pp) < (onFoot ? 7.5f : 6.5f) && u.Car.Speed < 4f) { near = true; break; }
                }
            }
            bustTimer = near ? bustTimer + Time.deltaTime * rate : Mathf.Max(0f, bustTimer - Time.deltaTime * 2f);
            float need = onFoot ? 2f : 3f;
            BustProgress = Mathf.Clamp01(bustTimer / need);
            if (bustTimer >= need)
            {
                bustTimer = 0f;
                BustProgress = 0f;
                GameManager.I.OnPlayerBusted();
            }
        }

        static bool InView(Vector3 pos)
        {
            var cam = GameManager.I.Cam;
            Vector3 v = cam.WorldToViewportPoint(pos);
            return v.z > 0 && v.x > -0.1f && v.x < 1.1f && v.y > -0.1f && v.y < 1.1f;
        }

        void SpawnUnit(Vector3 pp)
        {
            var city = CityGenerator.I;
            if (city == null || city.RoadPoints.Count == 0) return;
            RoadPoint best = default(RoadPoint);
            bool found = false;
            for (int i = 0; i < 40; i++)
            {
                var rp = city.RoadPoints[Random.Range(0, city.RoadPoints.Count)];
                float d = Vector3.Distance(rp.Pos, pp);
                if (d < 130f || d > 260f) continue;
                best = rp;
                found = true;
                if (!InView(rp.Pos)) break;
            }
            if (!found) return;
            Vector3 toPlayer = pp - best.Pos;
            Vector3 dir = Vector3.Dot(best.Dir, toPlayer) >= 0 ? best.Dir : -best.Dir;
            var vc = VehicleFactory.Create(VehicleType.Police, best.Pos + Vector3.up * 0.85f, Quaternion.LookRotation(dir));
            vc.Driver = DriverType.AI;
            vc.Sirens = true;
            var ai = vc.gameObject.AddComponent<PoliceAI>();
            Units.Add(ai);
        }
    }
}
