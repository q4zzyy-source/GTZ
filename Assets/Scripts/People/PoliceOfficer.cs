using System.Collections.Generic;
using UnityEngine;

namespace GTZ
{
    /// <summary>Полицейский, вышедший из машины: бежит за игроком пешком, при поимке — арест. Возвращается к машине, если игрок уехал.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PoliceOfficer : MonoBehaviour
    {
        public static readonly List<PoliceOfficer> All = new List<PoliceOfficer>();

        public PoliceAI Unit;
        public bool Returning { get; private set; }
        public float RunSpeed = 6.3f;

        CharacterController cc;
        CharacterRig rig;
        float vy, lifetime;

        public static PoliceOfficer Spawn(Vector3 pos, PoliceAI unit)
        {
            var go = new GameObject("PoliceOfficer");
            go.layer = Compat.IgnoreRaycastLayer;
            go.transform.position = pos;
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.33f; cc.center = new Vector3(0, 0.9f, 0); cc.stepOffset = 0.45f;
            var o = go.AddComponent<PoliceOfficer>();
            o.cc = cc;
            o.Unit = unit;
            o.rig = CharacterRig.Build(go.transform, new Color(0.15f, 0.22f, 0.45f), new Color(0.1f, 0.12f, 0.2f), new Color(0.92f, 0.76f, 0.62f));
            // кепка
            // форменная кепка с козырьком
            var capM = Mats.Get(new Color(0.08f, 0.1f, 0.2f), 0.3f);
            Compat.Prim(PrimitiveType.Cylinder, o.rig.Head, new Vector3(0, 0.22f, 0), new Vector3(0.26f, 0.05f, 0.28f), capM);
            Compat.Prim(PrimitiveType.Cylinder, o.rig.Head, new Vector3(0, 0.19f, 0.13f), new Vector3(0.18f, 0.01f, 0.12f), Mats.Get(new Color(0.03f, 0.03f, 0.04f), 0.6f));
            return o;
        }

        void Awake() { All.Add(this); }
        void OnDestroy() { All.Remove(this); }

        public float DistToPlayer
        {
            get
            {
                var p = PlayerController.I;
                return p == null ? 999f : Vector3.Distance(p.transform.position, transform.position);
            }
        }

        void Update()
        {
            var gm = GameManager.I;
            var p = PlayerController.I;
            if (gm == null || p == null || cc == null) return;
            if (gm.State != GameState.Playing) { rig.Animate(0f, true); return; }
            lifetime += Time.deltaTime;

            var ws = WantedSystem.I;
            bool chase = ws != null && ws.Stars > 0 && p.CurrentVehicle == null && DistToPlayer < 90f;
            Returning = !chase;

            Vector3 target;
            float speed;
            if (chase) { target = p.transform.position; speed = RunSpeed; }
            else if (Unit != null)
            {
                target = Unit.transform.position;
                speed = 4.5f;
                if (Vector3.Distance(target, transform.position) < 3.2f)
                {
                    Unit.OfficerReturned();
                    Destroy(gameObject);
                    return;
                }
            }
            else
            {
                target = transform.position;
                speed = 0f;
                if (DistToPlayer > 80f || lifetime > 60f) { Destroy(gameObject); return; }
            }

            Vector3 dir = target - transform.position;
            dir.y = 0f;
            float dist = dir.magnitude;
            if (chase && dist < 1.2f) speed = 0f;
            Vector3 move = dist > 0.1f ? dir / dist * speed : Vector3.zero;
            if (dist > 0.1f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 10f);
            if (cc.isGrounded && vy < 0f) vy = -2f;
            vy += -20f * Time.deltaTime;
            cc.Move((move + Vector3.up * vy) * Time.deltaTime);
            rig.Animate(move.magnitude, cc.isGrounded);
        }
    }
}
