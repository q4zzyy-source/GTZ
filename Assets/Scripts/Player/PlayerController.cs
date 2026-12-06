using UnityEngine;

namespace GTZ
{
    /// <summary>Игрок от третьего лица: ходьба/бег/прыжок, посадка в машину (F), здоровье, деньги.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController I;

        public float WalkSpeed = 3.4f, RunSpeed = 7.5f, JumpSpeed = 5.5f, Gravity = -20f;
        public float Health = 100f, MaxHealth = 100f;
        public int Money = 500;

        public VehicleController CurrentVehicle { get; private set; }
        public VehicleController NearbyVehicle { get; private set; }
        public bool InWater { get; private set; }
        public float HorizontalSpeed { get; private set; }

        CharacterController cc;
        CharacterRig rig;
        Vector3 velocity;
        float yaw, hitCooldown, lastDamageTime = -100f, nearbyTimer;

        bool InputEnabled { get { return GameManager.I != null && GameManager.I.State == GameState.Playing; } }

        void Awake()
        {
            I = this;
            gameObject.layer = Compat.IgnoreRaycastLayer;
            cc = GetComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.45f;
            cc.slopeLimit = 50f;
            cc.skinWidth = 0.05f;
            rig = CharacterRig.Build(transform, new Color(0.95f, 0.35f, 0.55f), new Color(0.15f, 0.2f, 0.35f), new Color(0.93f, 0.76f, 0.62f));
        }

        void Update()
        {
            if (!InputEnabled) return;
            hitCooldown -= Time.deltaTime;

            // Регенерация до половины здоровья, как принято в жанре
            if (Time.time - lastDamageTime > 8f && Health < MaxHealth * 0.5f)
                Health = Mathf.Min(MaxHealth * 0.5f, Health + 4f * Time.deltaTime);

            if (CurrentVehicle != null)
            {
                DriveInput();
                if (Input.GetKeyDown(KeyCode.F)) ExitVehicle();
                return;
            }

            nearbyTimer -= Time.deltaTime;
            if (nearbyTimer <= 0f) { nearbyTimer = 0.15f; NearbyVehicle = FindNearbyVehicle(); }
            if (Input.GetKeyDown(KeyCode.F) && NearbyVehicle != null)
            {
                EnterVehicle(NearbyVehicle);
                return;
            }
            Move();
        }

        void LateUpdate()
        {
            if (CurrentVehicle != null) transform.position = CurrentVehicle.transform.position;
        }

        static float Axis(KeyCode pos, KeyCode pos2, KeyCode neg, KeyCode neg2)
        {
            float v = 0f;
            if (Input.GetKey(pos) || Input.GetKey(pos2)) v += 1f;
            if (Input.GetKey(neg) || Input.GetKey(neg2)) v -= 1f;
            return v;
        }

        void Move()
        {
            float h = Axis(KeyCode.D, KeyCode.RightArrow, KeyCode.A, KeyCode.LeftArrow);
            float v = Axis(KeyCode.W, KeyCode.UpArrow, KeyCode.S, KeyCode.DownArrow);
            Transform cam = GameManager.I.Cam.transform;
            Vector3 f = cam.forward; f.y = 0; f.Normalize();
            Vector3 r = cam.right; r.y = 0; r.Normalize();
            Vector3 move = f * v + r * h;
            if (move.sqrMagnitude > 1f) move.Normalize();

            InWater = CityGenerator.I != null && CityGenerator.I.IsInWater(transform.position);
            float spd = Input.GetKey(KeyCode.LeftShift) ? RunSpeed : WalkSpeed;
            if (InWater) spd *= 0.45f;

            if (move.sqrMagnitude > 0.01f)
            {
                float target = Mathf.Atan2(move.x, move.z) * Mathf.Rad2Deg;
                yaw = Mathf.MoveTowardsAngle(yaw, target, 720f * Time.deltaTime);
                transform.rotation = Quaternion.Euler(0, yaw, 0);
            }

            if (cc.isGrounded)
            {
                if (velocity.y < 0f) velocity.y = -2f;
                if (Input.GetKeyDown(KeyCode.Space) && !InWater) velocity.y = JumpSpeed;
            }
            velocity.y += Gravity * Time.deltaTime;

            Vector3 horizontal = move * spd;
            HorizontalSpeed = horizontal.magnitude;
            cc.Move((horizontal + Vector3.up * velocity.y) * Time.deltaTime);
            rig.Animate(HorizontalSpeed, cc.isGrounded);

            if (transform.position.y < -30f && CityGenerator.I != null) Teleport(CityGenerator.I.SpawnPoint, 0f);
        }

        VehicleController FindNearbyVehicle()
        {
            VehicleController best = null;
            float bd = 4.2f;
            foreach (var vc in VehicleController.All)
            {
                if (vc == null || vc.Driver == DriverType.Player) continue;
                if (vc.Driver == DriverType.AI)
                {
                    var pai = vc.GetComponent<PoliceAI>();
                    bool enterable = vc.GetComponent<TrafficAI>() != null || (pai != null && pai.Deployed);
                    if (!enterable) continue;
                }
                float d = Vector3.Distance(vc.transform.position, transform.position + Vector3.up * 0.8f);
                if (d < bd) { bd = d; best = vc; }
            }
            return best;
        }

        void DriveInput()
        {
            var vc = CurrentVehicle;
            vc.Throttle = Axis(KeyCode.W, KeyCode.UpArrow, KeyCode.S, KeyCode.DownArrow);
            vc.Steer = Axis(KeyCode.D, KeyCode.RightArrow, KeyCode.A, KeyCode.LeftArrow);
            vc.Handbrake = Input.GetKey(KeyCode.Space);
            if (vc.IsPolice && Input.GetKeyDown(KeyCode.E)) vc.Sirens = !vc.Sirens;
            HorizontalSpeed = vc.Speed;
        }

        public void EnterVehicle(VehicleController vc)
        {
            if (vc == null || vc.Driver == DriverType.Player) return;
            bool carjack = false;
            if (vc.Driver == DriverType.AI)
            {
                var pai = vc.GetComponent<PoliceAI>();
                if (pai != null)
                {
                    if (!pai.Deployed) return;
                    pai.Abandon();
                }
                else if (vc.GetComponent<TrafficAI>() != null && TrafficManager.I != null)
                {
                    TrafficManager.I.Eject(vc);
                    carjack = true;
                }
                else return;
            }
            bool wasEmpty = vc.Driver == DriverType.None && !carjack;
            CurrentVehicle = vc;
            vc.Driver = DriverType.Player;
            vc.Handbrake = false;
            vc.Body.isKinematic = false;
            cc.enabled = false;
            rig.gameObject.SetActive(false);
            NearbyVehicle = null;
            if (GameUI.I != null) GameUI.I.Notify(vc.ModelName);
            if (WantedSystem.I != null)
            {
                if (carjack) WantedSystem.I.OnCarjack(vc);
                else if (wasEmpty) WantedSystem.I.OnVehicleStolen(vc);
            }
        }

        public void ExitVehicle()
        {
            var vc = CurrentVehicle;
            if (vc == null) return;
            Vector3 p = vc.GetExitPoint();
            vc.Driver = DriverType.None;
            vc.Throttle = 0f; vc.Steer = 0f; vc.Handbrake = true;
            vc.Sirens = false;
            CurrentVehicle = null;
            transform.position = p;
            yaw = vc.transform.eulerAngles.y;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            velocity = Vector3.zero;
            cc.enabled = true;
            rig.gameObject.SetActive(true);
        }

        public void TakeDamage(float amount, VehicleController attacker)
        {
            if (hitCooldown > 0f || Health <= 0f) return;
            if (GameManager.I == null || GameManager.I.State != GameState.Playing) return;
            hitCooldown = 0.6f;
            lastDamageTime = Time.time;
            Health -= amount;
            if (Health <= 0f)
            {
                Health = 0f;
                GameManager.I.OnPlayerWasted();
            }
        }

        public void Teleport(Vector3 pos, float newYaw)
        {
            if (CurrentVehicle != null) ExitVehicle();
            cc.enabled = false;
            transform.position = pos + Vector3.up * 0.1f;
            yaw = newYaw;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            velocity = Vector3.zero;
            cc.enabled = true;
        }

        public void SetVisible(bool visible)
        {
            rig.gameObject.SetActive(visible && CurrentVehicle == null);
        }

        public float Yaw { get { return CurrentVehicle != null ? CurrentVehicle.transform.eulerAngles.y : yaw; } }
    }
}
