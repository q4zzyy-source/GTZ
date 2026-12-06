using System.Collections.Generic;
using UnityEngine;

namespace GTZ
{
    /// <summary>
    /// Пешеход: гуляет по тротуарам вдоль графа дорог, убегает от опасности, может быть сбит машиной.
    /// Коллайдер — триггер, чтобы машины не «врезались» в человека как в стену.
    /// </summary>
    public class Pedestrian : MonoBehaviour
    {
        public static readonly List<Pedestrian> All = new List<Pedestrian>();
        public enum PedState { Walk, Flee, Dead, Free }

        public PedState State { get; private set; }
        public bool IsDead { get { return State == PedState.Dead; } }

        CharacterRig rig;
        Rigidbody rb;
        RoadEdge edge;
        RoadNode from;
        float s, walkSpeed, fleeTimer, deadTimer, threatTimer, curSpeed;
        int side;
        Vector3 freeDir;

        static readonly Color[] Shirts = {
            new Color(0.9f, 0.9f, 0.9f), new Color(0.2f, 0.3f, 0.6f), new Color(0.7f, 0.15f, 0.15f), new Color(0.15f, 0.15f, 0.15f),
            new Color(0.3f, 0.6f, 0.35f), new Color(0.95f, 0.75f, 0.2f), new Color(0.55f, 0.35f, 0.6f), new Color(0.95f, 0.5f, 0.6f) };
        static readonly Color[] Pants = {
            new Color(0.15f, 0.2f, 0.35f), new Color(0.1f, 0.1f, 0.1f), new Color(0.35f, 0.3f, 0.25f), new Color(0.5f, 0.5f, 0.55f) };
        static readonly Color[] Skins = {
            new Color(0.95f, 0.8f, 0.68f), new Color(0.88f, 0.7f, 0.56f), new Color(0.75f, 0.56f, 0.42f), new Color(0.5f, 0.35f, 0.25f) };

        public static Pedestrian Create(Vector3 pos, Transform parent)
        {
            var go = new GameObject("Pedestrian");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.layer = Compat.IgnoreRaycastLayer;
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            var col = go.AddComponent<CapsuleCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0, 0.9f, 0);
            col.height = 1.8f;
            col.radius = 0.35f;
            var ped = go.AddComponent<Pedestrian>();
            ped.rb = rb;
            ped.rig = CharacterRig.Build(go.transform,
                Shirts[Random.Range(0, Shirts.Length)], Pants[Random.Range(0, Pants.Length)], Skins[Random.Range(0, Skins.Length)]);
            ped.walkSpeed = Random.Range(1.1f, 1.7f);
            return ped;
        }

        public void PlaceOnSidewalk(RoadEdge e, RoadNode f, float startS, int sd)
        {
            edge = e; from = f; s = startS; side = sd;
            State = PedState.Walk;
            Vector3 p = edge.SidewalkPoint(from, s, side);
            transform.position = p;
            rb.position = p;
        }

        /// <summary>Свободный режим (без привязки к тротуару): просто бежит в сторону, потом исчезает.</summary>
        public void SetFree() { State = PedState.Free; edge = null; }

        void Awake() { All.Add(this); }
        void OnDestroy() { All.Remove(this); }

        public void Flee(Vector3 threat, float seconds)
        {
            if (IsDead) return;
            fleeTimer = seconds;
            if (State == PedState.Walk && edge != null)
            {
                // Разворачиваемся, если угроза впереди
                Vector2 dir = edge.DirFrom(from);
                if (Vector2.Dot(dir, threat.XZ() - transform.position.XZ()) > 0f)
                {
                    from = edge.Other(from);
                    s = edge.Length - s;
                    side = -side;
                }
                State = PedState.Flee;
            }
            else if (State == PedState.Free || edge == null)
            {
                freeDir = transform.position - threat;
                freeDir.y = 0f;
                if (freeDir.sqrMagnitude < 0.01f) freeDir = Random.insideUnitSphere;
                freeDir.y = 0f;
                freeDir.Normalize();
                State = PedState.Free;
            }
        }

        void FixedUpdate()
        {
            if (IsDead || rb == null) return;
            var gm = GameManager.I;
            if (gm != null && gm.State == GameState.Paused) return;
            float dt = Time.fixedDeltaTime;
            Vector3 pos = rb.position;

            if (State == PedState.Free)
            {
                curSpeed = 5.5f;
                Vector3 np = pos + freeDir * curSpeed * dt;
                if (Physics.Raycast(pos + Vector3.up, freeDir, 1.2f, Compat.WorldMask, QueryTriggerInteraction.Ignore))
                    freeDir = Quaternion.Euler(0, 90f, 0) * freeDir;
                rb.MovePosition(np);
                Face(freeDir, dt);
                return;
            }

            if (State == PedState.Flee)
            {
                fleeTimer -= dt;
                if (fleeTimer <= 0f) State = PedState.Walk;
            }
            curSpeed = State == PedState.Flee ? 5.5f : walkSpeed;

            Vector3 target = edge.SidewalkPoint(from, s, side);
            if ((target - pos).sqrMagnitude < 9f) s += curSpeed * dt;
            if (s >= edge.Length)
            {
                var node = edge.Other(from);
                RoadEdge nextE = edge;
                int count = 0;
                foreach (var e in node.Edges) if (e != edge) count++;
                if (count > 0)
                {
                    int pick = Random.Range(0, count);
                    foreach (var e in node.Edges)
                    {
                        if (e == edge) continue;
                        if (pick-- == 0) { nextE = e; break; }
                    }
                    s -= edge.Length;
                    from = node;
                    edge = nextE;
                }
                else
                {
                    from = node; // тупик — идём обратно по другой стороне
                    s = 0f;
                    side = -side;
                }
                target = edge.SidewalkPoint(from, s, side);
            }
            Vector3 move = Vector3.MoveTowards(pos, target, curSpeed * 1.3f * dt);
            Vector3 delta = move - pos;
            rb.MovePosition(move);
            if (delta.sqrMagnitude > 1e-6f) Face(delta.normalized, dt);
        }

        void Face(Vector3 dir, float dt)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) return;
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, Quaternion.LookRotation(dir), dt * 8f));
        }

        void Update()
        {
            if (IsDead)
            {
                deadTimer -= Time.deltaTime;
                if (deadTimer <= 0f) Destroy(gameObject);
                return;
            }
            rig.Animate(curSpeed, true);

            threatTimer -= Time.deltaTime;
            if (threatTimer > 0f) return;
            threatTimer = 0.3f;
            var p = PlayerController.I;
            if (p == null || GameManager.I == null || GameManager.I.State != GameState.Playing) return;
            Vector3 my = transform.position;
            var vc = p.CurrentVehicle;
            if (vc != null)
            {
                Vector3 d = my - vc.transform.position;
                if (d.sqrMagnitude < 14f * 14f && vc.Speed > 7f && Vector3.Dot(vc.Body.Vel(), d) > 0f) Flee(vc.transform.position, 5f);
            }
            var ws = WantedSystem.I;
            if (ws != null && ws.Stars > 0 && (p.transform.position - my).sqrMagnitude < 22f * 22f) Flee(p.transform.position, 6f);
        }

        void OnTriggerEnter(Collider other)
        {
            if (IsDead) return;
            var vc = other.GetComponentInParent<VehicleController>();
            if (vc == null || vc.Body == null || vc.Body.isKinematic) return;
            float spd = vc.Speed;
            if (spd > 4f) Hit(vc, spd);
            else if (spd > 1f) Flee(vc.transform.position, 4f);
        }

        public void Hit(VehicleController by, float speed)
        {
            if (IsDead) return;
            State = PedState.Dead;
            deadTimer = 25f;
            var col = GetComponent<Collider>();
            if (col != null) col.enabled = false;
            Vector3 dir = by.Body.Vel();
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = by.transform.forward;
            dir.Normalize();
            Vector3 p = transform.position + dir * Mathf.Clamp(speed * 0.25f, 1f, 5f);
            p.y = 0.15f;
            rb.interpolation = RigidbodyInterpolation.None;
            Quaternion lying = Quaternion.LookRotation(dir) * Quaternion.Euler(90f, 0f, 0f);
            transform.SetPositionAndRotation(p, lying);
            rb.position = p;
            rb.rotation = lying;
            rig.Animate(0f, true);
            if (by.Driver == DriverType.Player && WantedSystem.I != null) WantedSystem.I.OnPedestrianHit(transform.position);
        }
    }
}
