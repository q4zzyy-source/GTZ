using UnityEngine;

namespace GTZ
{
    /// <summary>Камера от третьего лица (орбита мышью, авто-выравнивание за машиной) + облёт города в меню.</summary>
    public class CameraRig : MonoBehaviour
    {
        public float Sensitivity = 3f;
        public bool InvertY;
        public float BaseFov = 65f;

        Camera cam;
        float yaw, pitch = 12f, dist = 5f, lastMouseTime;
        float menuAngle;
        Vector3 smoothPivot;

        void Awake()
        {
            cam = GetComponent<Camera>();
            Sensitivity = PlayerPrefs.GetFloat("gtz_sens", 3f);
            InvertY = PlayerPrefs.GetInt("gtz_invert", 0) == 1;
            BaseFov = PlayerPrefs.GetFloat("gtz_fov", 65f);
        }

        public void SnapBehindPlayer()
        {
            var p = PlayerController.I;
            if (p == null) return;
            yaw = p.Yaw;
            pitch = 12f;
            smoothPivot = p.transform.position + Vector3.up * 1.6f;
        }

        void LateUpdate()
        {
            var gm = GameManager.I;
            if (gm == null) return;
            if (gm.State == GameState.MainMenu || gm.State == GameState.Loading) { MenuFlyover(); return; }
            if (gm.State == GameState.Paused) return;
            Follow();
        }

        void MenuFlyover()
        {
            menuAngle += Time.unscaledDeltaTime * 3f;
            float a = menuAngle * Mathf.Deg2Rad;
            Vector3 center = new Vector3(40f, 0, -10f);
            Vector3 pos = center + new Vector3(Mathf.Cos(a) * 260f, 120f + Mathf.Sin(a * 0.7f) * 20f, Mathf.Sin(a) * 260f);
            transform.position = pos;
            transform.rotation = Quaternion.LookRotation(center + Vector3.up * 10f - pos);
            cam.fieldOfView = 55f;
        }

        void Follow()
        {
            var p = PlayerController.I;
            if (p == null) return;
            var vc = p.CurrentVehicle;
            bool inCar = vc != null;

            float mx = Input.GetAxis("Mouse X"), my = Input.GetAxis("Mouse Y");
            if (GameUI.I != null && GameUI.I.MapOpen) { mx = 0f; my = 0f; } // мышь двигает карту, а не камеру
            if (Mathf.Abs(mx) + Mathf.Abs(my) > 0.01f) lastMouseTime = Time.time;
            yaw += mx * Sensitivity;
            pitch += (InvertY ? my : -my) * Sensitivity;
            pitch = Mathf.Clamp(pitch, -25f, 70f);

            float speed = inCar ? vc.Speed : 0f;
            if (inCar && Time.time - lastMouseTime > 1.2f && speed > 3f)
            {
                float targetYaw = vc.transform.eulerAngles.y;
                if (vc.ForwardSpeed < -2f) targetYaw += 180f;
                yaw = Mathf.LerpAngle(yaw, targetYaw, Time.deltaTime * 2.5f);
                pitch = Mathf.Lerp(pitch, 10f, Time.deltaTime * 1.5f);
            }

            float targetDist = inCar ? (vc.IsPolice || vc.ModelName.Contains("Богдан") ? 9.5f : 7.5f) + speed * 0.05f : 4.5f;
            dist = Mathf.Lerp(dist, targetDist, Time.deltaTime * 3f);
            Vector3 pivotTarget = (inCar ? vc.transform.position + Vector3.up * 1.8f : p.transform.position + Vector3.up * 1.6f);
            smoothPivot = Vector3.Lerp(smoothPivot, pivotTarget, 1f - Mathf.Exp(-Time.deltaTime * (inCar ? 18f : 25f)));
            if ((smoothPivot - pivotTarget).sqrMagnitude > 100f) smoothPivot = pivotTarget;

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
            Vector3 dir = rot * Vector3.back;
            float d = dist;
            RaycastHit hit;
            if (Physics.SphereCast(smoothPivot, 0.3f, dir, out hit, dist, Compat.WorldMask, QueryTriggerInteraction.Ignore))
                d = Mathf.Max(0.8f, hit.distance - 0.1f);
            Vector3 pos = smoothPivot + dir * d;
            if (pos.y < 0.3f) pos.y = 0.3f;
            transform.SetPositionAndRotation(pos, rot);

            float fovTarget = BaseFov + (inCar ? Mathf.Clamp(speed - 10f, 0f, 30f) * 0.35f : 0f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fovTarget, Time.deltaTime * 3f);
        }

        public float Yaw { get { return yaw; } }
    }
}
