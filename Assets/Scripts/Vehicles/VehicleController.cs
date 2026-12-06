using System.Collections.Generic;
using UnityEngine;

namespace GTZ
{
    public enum DriverType { None, Player, AI }

    /// <summary>
    /// Аркадная машина на лучевой подвеске (без WheelCollider — стабильнее и проще настраивать).
    /// Вход: throttle (-1..1), steer (-1..1), handbrake.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class VehicleController : MonoBehaviour
    {
        public static readonly List<VehicleController> All = new List<VehicleController>();

        [Header("Характеристики")]
        public string ModelName = "Авто";
        public float MaxSpeed = 42f;        // м/с (~150 км/ч)
        public float Acceleration = 11f;    // м/с²
        public float BrakeForce = 22f;
        public float TurnRate = 1.9f;       // рад/с на малой скорости
        public float Grip = 7f;
        public bool IsPolice;

        [Header("Подвеска")]
        public float SuspensionRest = 0.45f;
        public float WheelRadius = 0.35f;
        public float Spring = 30000f;
        public float Damper = 3200f;

        [HideInInspector] public float Throttle, Steer;
        [HideInInspector] public bool Handbrake;
        public DriverType Driver = DriverType.None;
        public float Health = 1000f;

        public Rigidbody Body { get; private set; }
        public float Speed { get { return Body != null ? Body.Vel().magnitude : 0f; } }
        public float ForwardSpeed { get { return Body != null ? Vector3.Dot(Body.Vel(), transform.forward) : 0f; } }
        public bool Grounded { get; private set; }
        public bool Sirens;

        // Заполняется VehicleFactory
        [HideInInspector] public Vector3[] WheelMounts;
        [HideInInspector] public Transform[] WheelPivots;   // поворот (Y)
        [HideInInspector] public Transform[] WheelSpinners; // вращение (X)
        [HideInInspector] public Renderer SirenRed, SirenBlue;
        [HideInInspector] public Light SirenLight;
        [HideInInspector] public Renderer[] BrakeLights;
        Material brakeOn, brakeOff;

        float spin, flipTimer, activityTimer, sirenTimer;
        float[] wheelDist;

        void Awake()
        {
            Body = GetComponent<Rigidbody>();
            All.Add(this);
        }

        void OnDestroy() { All.Remove(this); }

        void Start()
        {
            wheelDist = new float[WheelMounts != null ? WheelMounts.Length : 0];
            brakeOn = Mats.Get(new Color(1f, 0.1f, 0.05f), 0.5f, 0f, null, 2.5f);
            brakeOff = Mats.Get(new Color(0.5f, 0.05f, 0.05f), 0.5f);
            UpdateActivation(true);
        }

        public bool HasDriver { get { return Driver != DriverType.None; } }

        void Update()
        {
            activityTimer -= Time.deltaTime;
            if (activityTimer <= 0f)
            {
                activityTimer = 0.5f;
                UpdateActivation(false);
            }
            UpdateVisuals();
        }

        /// <summary>Далёкие пустые машины замораживаются (kinematic), чтобы не тратить физику.</summary>
        void UpdateActivation(bool force)
        {
            if (Body == null) return;
            bool shouldBeActive = HasDriver;
            if (!shouldBeActive)
            {
                Vector3 focus = GameManager.I != null ? GameManager.I.FocusPoint : transform.position;
                float dist = Vector3.Distance(focus, transform.position);
                shouldBeActive = dist < 90f || (!Body.isKinematic && Speed > 0.5f);
            }
            if (Body.isKinematic == shouldBeActive || force)
            {
                Body.isKinematic = !shouldBeActive;
                if (shouldBeActive) Body.WakeUp();
            }
        }

        void FixedUpdate()
        {
            if (Body.isKinematic) return;
            float dt = Time.fixedDeltaTime;
            int grounded = 0;
            Vector3 up = transform.up;

            if (!HasDriver) { Throttle = 0f; Steer = 0f; Handbrake = true; }

            for (int i = 0; i < WheelMounts.Length; i++)
            {
                Vector3 origin = transform.TransformPoint(WheelMounts[i]);
                float maxLen = SuspensionRest + WheelRadius;
                RaycastHit hit;
                if (Physics.Raycast(origin, -up, out hit, maxLen, Compat.WorldMask, QueryTriggerInteraction.Ignore))
                {
                    grounded++;
                    float compression = maxLen - hit.distance;
                    float vel = Vector3.Dot(Body.GetPointVelocity(origin), up);
                    float force = compression * Spring - vel * Damper;
                    if (force > 0f) Body.AddForceAtPosition(up * force, origin);
                    wheelDist[i] = hit.distance;
                }
                else wheelDist[i] = maxLen;
            }

            Grounded = grounded > 0;
            float gf = grounded / (float)Mathf.Max(1, WheelMounts.Length);
            Vector3 v = Body.Vel();
            float fwd = Vector3.Dot(v, transform.forward);
            float lat = Vector3.Dot(v, transform.right);

            bool inWater = CityGenerator.I != null && CityGenerator.I.IsInWater(transform.position);
            float maxSpd = inWater ? 5f : MaxSpeed;
            float healthFactor = Health > 150f ? 1f : 0.35f;

            if (grounded > 0)
            {
                float accel = 0f;
                if (Throttle > 0.01f)
                {
                    if (fwd < -0.5f) accel = BrakeForce * Throttle;
                    else if (fwd < maxSpd) accel = Acceleration * Throttle * healthFactor * Mathf.Lerp(1.25f, 0.55f, fwd / maxSpd);
                }
                else if (Throttle < -0.01f)
                {
                    if (fwd > 0.5f) accel = -BrakeForce * -Throttle;
                    else if (fwd > -maxSpd * 0.35f) accel = Acceleration * 0.6f * Throttle * healthFactor;
                }
                else
                {
                    accel = -fwd * 0.35f; // накат
                }
                if (Handbrake) accel -= Mathf.Sign(fwd) * Mathf.Min(Mathf.Abs(fwd) * 3f, 9f);
                if (inWater) accel -= fwd * 1.5f;

                Body.AddForce(transform.forward * accel * gf, ForceMode.Acceleration);

                float grip = Handbrake ? Grip * 0.25f : Grip;
                Body.AddForce(-transform.right * lat * grip * gf, ForceMode.Acceleration);

                // Руль: целевая угловая скорость
                float speedFactor = Mathf.Clamp01(Mathf.Abs(fwd) / 4f);
                float highSpeedReduce = Mathf.Lerp(1f, 0.5f, Mathf.Abs(fwd) / MaxSpeed);
                float targetYaw = Steer * TurnRate * speedFactor * highSpeedReduce * Mathf.Sign(fwd == 0 ? 1 : fwd);
                if (Handbrake) targetYaw *= 1.35f;
                Vector3 lav = transform.InverseTransformDirection(Body.angularVelocity);
                lav.y = Mathf.Lerp(lav.y, targetYaw, Mathf.Clamp01(gf * 8f * dt));
                Body.angularVelocity = transform.TransformDirection(lav);

                // Прижимная сила
                Body.AddForce(-up * Mathf.Abs(fwd) * 0.6f, ForceMode.Acceleration);
            }

            // Автопереворот, если машина легла на бок
            if (Vector3.Dot(up, Vector3.up) < 0.3f && Speed < 2f)
            {
                flipTimer += dt;
                if (flipTimer > 2.5f)
                {
                    flipTimer = 0f;
                    transform.position += Vector3.up * 1.5f;
                    transform.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 0);
                    Body.SetVel(Vector3.zero);
                    Body.angularVelocity = Vector3.zero;
                }
            }
            else flipTimer = 0f;

            spin += fwd / WheelRadius * Mathf.Rad2Deg * dt;
        }

        void UpdateVisuals()
        {
            if (WheelPivots != null)
            {
                for (int i = 0; i < WheelPivots.Length; i++)
                {
                    if (WheelPivots[i] == null) continue;
                    float d = (wheelDist != null && i < wheelDist.Length && !Body.isKinematic) ? wheelDist[i] : SuspensionRest * 0.75f + WheelRadius;
                    Vector3 lp = WheelMounts[i];
                    lp.y -= d - WheelRadius;
                    WheelPivots[i].localPosition = lp;
                    bool front = WheelMounts[i].z > 0f;
                    WheelPivots[i].localRotation = Quaternion.Euler(0, front ? Steer * 30f : 0f, 0);
                    if (WheelSpinners != null && WheelSpinners[i] != null)
                        WheelSpinners[i].localRotation = Quaternion.Euler(spin, 0, 0);
                }
            }

            if (BrakeLights != null)
            {
                bool braking = HasDriver && (Handbrake || (Throttle < -0.1f && ForwardSpeed > 0.5f));
                foreach (var r in BrakeLights) if (r != null) r.sharedMaterial = braking ? brakeOn : brakeOff;
            }

            if (IsPolice && SirenRed != null)
            {
                if (Sirens)
                {
                    sirenTimer += Time.deltaTime;
                    bool phase = Mathf.Repeat(sirenTimer, 0.5f) < 0.25f;
                    SirenRed.enabled = phase;
                    SirenBlue.enabled = !phase;
                    if (SirenLight != null)
                    {
                        SirenLight.enabled = true;
                        SirenLight.color = phase ? new Color(1f, 0.1f, 0.1f) : new Color(0.1f, 0.3f, 1f);
                    }
                }
                else
                {
                    SirenRed.enabled = SirenBlue.enabled = true;
                    if (SirenLight != null) SirenLight.enabled = false;
                }
            }
        }

        void OnCollisionEnter(Collision c)
        {
            float impact = c.relativeVelocity.magnitude;
            if (impact > 6f) Health -= (impact - 6f) * 12f;

            var player = c.collider.GetComponentInParent<PlayerController>();
            if (player != null && player.CurrentVehicle == null && impact > 4f)
            {
                player.TakeDamage(impact * 4f, Driver == DriverType.Player ? null : this);
            }

            if (Driver == DriverType.Player && impact > 3f)
            {
                var other = c.collider.GetComponentInParent<VehicleController>();
                if (other != null && other.IsPolice && WantedSystem.I != null)
                    WantedSystem.I.ReportCrime(1, "Напад на поліцейське авто", transform.position, true);
            }
        }

        /// <summary>Точка выхода водителя (слева, затем справа, затем сверху).</summary>
        public Vector3 GetExitPoint()
        {
            Vector3[] candidates = {
                transform.position - transform.right * 2f,
                transform.position + transform.right * 2f,
                transform.position - transform.forward * 3.5f,
                transform.position + Vector3.up * 2.5f };
            foreach (var c in candidates)
            {
                Vector3 p = new Vector3(c.x, Mathf.Max(c.y, 0.1f), c.z);
                if (!Physics.CheckCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.5f, 0.35f, Compat.WorldMask, QueryTriggerInteraction.Ignore))
                    return p;
            }
            return transform.position + Vector3.up * 2.5f;
        }
    }
}
