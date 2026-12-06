using UnityEngine;

namespace GTZ
{
    /// <summary>
    /// Водитель городского трафика: едет по правой полосе по графу дорог, на перекрёстках выбирает
    /// случайный поворот, стоит на красный, тормозит перед машинами, пешеходами и игроком.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public class TrafficAI : MonoBehaviour
    {
        public VehicleController Car { get; private set; }
        public float StuckTime { get; private set; }

        RoadEdge edge, next;
        RoadNode from;
        float cruise = 1f;
        float panicTimer;

        RoadNode To { get { return edge.Other(from); } }

        public void Init(RoadEdge e, RoadNode fromNode)
        {
            Car = GetComponent<VehicleController>();
            Car.Driver = DriverType.AI;
            edge = e;
            from = fromNode;
            next = PickNext(edge, To);
            cruise = Random.Range(0.85f, 1.12f);
        }

        static RoadEdge PickNext(RoadEdge cur, RoadNode node)
        {
            int count = 0;
            foreach (var e in node.Edges) if (e != cur) count++;
            if (count == 0) return cur; // тупик — разворот
            // Чаще едем прямо
            Vector2 inDir = -cur.DirFrom(node);
            RoadEdge best = null;
            float bestScore = float.MinValue;
            foreach (var e in node.Edges)
            {
                if (e == cur) continue;
                float straight = Vector2.Dot(inDir, e.DirFrom(node));
                float score = straight * 0.8f + Random.value * 1.4f;
                if (score > bestScore) { bestScore = score; best = e; }
            }
            return best;
        }

        public void Panic(float seconds) { panicTimer = seconds; }

        void FixedUpdate()
        {
            if (Car == null || edge == null) return;
            if (Car.Driver != DriverType.AI) { enabled = false; return; }
            var gm = GameManager.I;
            if (gm == null || gm.State != GameState.Playing) { Car.Throttle = 0f; Car.Handbrake = true; return; }

            float dt = Time.fixedDeltaTime;
            panicTimer -= dt;
            Vector3 pos = transform.position;
            float s = edge.Project(from, pos);
            bool deadEnd = next == edge;
            bool advance = s > edge.Length - 1.5f;
            if (!advance && !deadEnd && Vector2.Distance(pos.XZ(), To.Pos) < 12f && next.Project(To, pos) > 1f) advance = true;
            if (deadEnd && s > edge.Length - 6f) advance = true;
            if (advance)
            {
                from = To;
                edge = next;
                next = PickNext(edge, To);
                s = edge.Project(from, pos);
            }

            float speed = Car.ForwardSpeed;
            float look = 5f + Mathf.Abs(speed) * 0.6f;
            Vector3 target = Ahead(s + look);

            float limit = (edge.Road.kind == "street" ? 9f : 14f) * cruise;
            if (panicTimer > 0f) limit *= 1.6f;
            float distToNode = edge.Length - s;
            float turn = Vector2.Angle(-edge.DirFrom(To), next.DirFrom(To));
            if (turn > 30f && distToNode < 25f)
                limit = Mathf.Min(limit, Mathf.Lerp(5f, limit, Mathf.Clamp01((distToNode - 8f) / 17f)));

            var light = To.Light;
            if (light != null && panicTimer <= 0f)
            {
                int st = light.StateFor(edge);
                float stopDist = distToNode - TrafficLight.StopDistance;
                if (st != 0 && stopDist > -1f && (st == 2 || stopDist > 6f))
                    limit = Mathf.Min(limit, Mathf.Max(0f, stopDist * 0.5f));
            }

            limit = Mathf.Min(limit, ObstacleLimit());

            float err = limit - speed;
            Car.Throttle = Mathf.Clamp(err * 0.35f, -1f, 1f);
            if (limit < 0.3f && Mathf.Abs(speed) < 1f) { Car.Throttle = 0f; Car.Handbrake = true; }
            else Car.Handbrake = false;

            Vector3 local = transform.InverseTransformPoint(target);
            float ang = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            Car.Steer = Mathf.Clamp(ang / 28f, -1f, 1f);

            if (limit > 3f && Mathf.Abs(speed) < 0.5f) StuckTime += dt; else StuckTime = 0f;
        }

        Vector3 Ahead(float sT)
        {
            if (sT <= edge.Length) return edge.LanePoint(from, Mathf.Max(0f, sT));
            return next.LanePoint(To, Mathf.Min(sT - edge.Length, next.Length));
        }

        float ObstacleLimit()
        {
            float best = 99f;
            Vector3 pos = transform.position, fwd = transform.forward, right = transform.right;
            foreach (var vc in VehicleController.All)
            {
                if (vc == null || vc == Car) continue;
                Vector3 d = vc.transform.position - pos;
                if (d.sqrMagnitude > 900f) continue;
                float ahead = Vector3.Dot(d, fwd);
                if (ahead < 0.5f) continue;
                if (Mathf.Abs(Vector3.Dot(d, right)) > 1.9f) continue;
                best = Mathf.Min(best, (ahead - 7f) * 0.7f);
            }
            var p = PlayerController.I;
            if (p != null && p.CurrentVehicle == null)
                best = Mathf.Min(best, PersonLimit(p.transform.position, pos, fwd, right));
            foreach (var ped in Pedestrian.All)
            {
                if (ped == null || ped.IsDead) continue;
                best = Mathf.Min(best, PersonLimit(ped.transform.position, pos, fwd, right));
            }
            return Mathf.Max(0f, best);
        }

        static float PersonLimit(Vector3 who, Vector3 pos, Vector3 fwd, Vector3 right)
        {
            Vector3 d = who - pos;
            if (d.sqrMagnitude > 400f) return 99f;
            float ahead = Vector3.Dot(d, fwd);
            if (ahead < 0.5f || Mathf.Abs(Vector3.Dot(d, right)) > 1.6f) return 99f;
            return (ahead - 5f) * 0.6f;
        }
    }
}
