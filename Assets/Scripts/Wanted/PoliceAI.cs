using UnityEngine;

namespace GTZ
{
    /// <summary>
    /// Простая погоня (этап 1): едет к игроку/последней известной точке, объезжает препятствия лучами,
    /// сдаёт назад, если застрял. Навигация по графу дорог — этап 2.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public class PoliceAI : MonoBehaviour
    {
        public bool Retreating;
        public VehicleController Car { get; private set; }

        float stuckTimer, reverseTimer, avoidSteer, avoidTimer;
        float pathTimer, deployCooldown;
        System.Collections.Generic.List<RoadNode> path;
        int pathIdx;
        PoliceOfficer officer;

        public bool Deployed { get { return officer != null; } }

        public void OfficerReturned()
        {
            officer = null;
            deployCooldown = 6f;
        }

        /// <summary>Игрок угнал машину, пока полицейский бегал: ИИ снимается, офицер остаётся пешком.</summary>
        public void Abandon()
        {
            if (officer != null) officer.Unit = null;
            officer = null;
            Car.Driver = DriverType.None;
            Car.Sirens = false;
            if (WantedSystem.I != null) WantedSystem.I.Units.Remove(this);
            Destroy(this);
        }

        void OnDestroy()
        {
            if (officer != null) officer.Unit = null;
        }

        void Awake()
        {
            Car = GetComponent<VehicleController>();
            Car.Driver = DriverType.AI;
            Car.Sirens = true;
        }

        void FixedUpdate()
        {
            var ws = WantedSystem.I;
            var p = PlayerController.I;
            if (ws == null || p == null || GameManager.I == null) return;
            if (GameManager.I.State != GameState.Playing) { Car.Throttle = 0f; return; }
            if (ws.Stars == 0) Retreating = true;
            deployCooldown -= Time.fixedDeltaTime;

            // Полицейский вышел из машины — машина стоит
            if (officer != null)
            {
                Car.Throttle = 0f;
                Car.Steer = 0f;
                Car.Handbrake = true;
                return;
            }

            // Игрок пешком рядом — высаживаем офицера
            if (!Retreating && p.CurrentVehicle == null && deployCooldown <= 0f && Car.Speed < 3f &&
                Vector3.Distance(p.transform.position, transform.position) < 24f)
            {
                officer = PoliceOfficer.Spawn(Car.GetExitPoint(), this);
                return;
            }

            if (Retreating)
            {
                Car.Sirens = false;
                Car.Throttle = 0f;
                Car.Steer = 0f;
                Car.Handbrake = true;
                return;
            }

            float dt = Time.fixedDeltaTime;
            Vector3 target;
            if (ws.PlayerSeen)
            {
                if (p.CurrentVehicle != null) target = p.CurrentVehicle.transform.position + p.CurrentVehicle.Body.Vel() * 0.6f;
                else target = p.transform.position;
            }
            else target = ws.LastKnownPos;

            float finalDist = Vector3.Distance(new Vector3(target.x, 0, target.z), new Vector3(transform.position.x, 0, transform.position.z));
            bool following = false;
            var graph = GameManager.I.Graph;
            if (graph != null && finalDist > 50f)
            {
                pathTimer -= dt;
                if (pathTimer <= 0f || path == null)
                {
                    pathTimer = 1.5f;
                    path = graph.FindPath(graph.NearestNode(transform.position), graph.NearestNode(target));
                    pathIdx = 0;
                    if (path != null && path.Count > 1)
                    {
                        Vector3 n0 = path[0].Pos3 - transform.position;
                        if (Vector3.Dot(n0, transform.forward) < 0f && n0.magnitude < 40f) pathIdx = 1;
                    }
                }
                if (path != null)
                {
                    while (pathIdx < path.Count && Vector3.Distance(path[pathIdx].Pos3, new Vector3(transform.position.x, 0, transform.position.z)) < 14f) pathIdx++;
                    if (pathIdx < path.Count - 1)
                    {
                        target = path[pathIdx].Pos3;
                        following = true;
                    }
                }
            }
            else path = null;

            Vector3 to = target - transform.position;
            to.y = 0f;
            float dist = following ? finalDist : to.magnitude;
            Vector3 local = transform.InverseTransformDirection(to);
            float angle = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            float fwd = Car.ForwardSpeed;

            float steer = Mathf.Clamp(angle / 35f, -1f, 1f);
            float desiredSpeed = Mathf.Clamp(dist * 0.7f, 0f, Car.MaxSpeed);
            if (following && Mathf.Abs(angle) > 45f && to.magnitude < 30f) desiredSpeed = Mathf.Min(desiredSpeed, 11f);
            float throttle = fwd < desiredSpeed ? 1f : (fwd > desiredSpeed + 3f ? -0.6f : 0f);
            Car.Handbrake = false;

            if (dist < 7f)
            {
                throttle = fwd > 0.5f ? -1f : 0f;
                Car.Handbrake = Mathf.Abs(fwd) < 1f;
            }
            else if (Mathf.Abs(angle) > 110f && dist > 10f && !following)
            {
                steer = Mathf.Sign(angle);
                if (fwd > 12f) throttle = -0.5f;
            }

            // Объезд препятствий (здания, деревья, перила)
            avoidTimer -= dt;
            Vector3 origin = transform.position + Vector3.up * 0.4f + transform.forward * 2.4f;
            float look = 6f + Mathf.Abs(fwd) * 0.8f;
            RaycastHit hit;
            if (fwd > -1f && Physics.Raycast(origin, transform.forward, out hit, look, Compat.WorldMask, QueryTriggerInteraction.Ignore)
                && hit.normal.y < 0.5f && dist > 8f)
            {
                float l = Probe(origin, -35f), r = Probe(origin, 35f);
                avoidSteer = l > r ? -1f : 1f;
                avoidTimer = 0.4f;
                if (hit.distance < 5f && fwd > 8f) throttle = -0.5f;
            }
            if (avoidTimer > 0f) steer = avoidSteer;

            // Застрял — сдать назад
            if (throttle > 0.3f && Mathf.Abs(fwd) < 1.2f && dist > 8f) stuckTimer += dt;
            else stuckTimer = 0f;
            if (stuckTimer > 1.3f)
            {
                reverseTimer = 1.4f;
                stuckTimer = 0f;
            }
            if (reverseTimer > 0f)
            {
                reverseTimer -= dt;
                throttle = -1f;
                steer = -steer;
            }

            Car.Throttle = throttle;
            Car.Steer = steer;
        }

        float Probe(Vector3 origin, float ang)
        {
            Vector3 dir = Quaternion.Euler(0, ang, 0) * transform.forward;
            RaycastHit hit;
            if (Physics.Raycast(origin, dir, out hit, 30f, Compat.WorldMask, QueryTriggerInteraction.Ignore)) return hit.distance;
            return 30f;
        }
    }
}
