using UnityEngine;

namespace GTZ
{
    /// <summary>Миникарта (ортокамера сверху, поворачивается вместе с камерой) и нарисованная карта города для экрана «M».</summary>
    public class Minimap : MonoBehaviour
    {
        public Camera MiniCam { get; private set; }
        public RenderTexture MiniRT { get; private set; }
        public Texture2D FullMap { get; private set; }
        public float FullMapHalf { get; private set; }

        public void Init(CityGenerator city)
        {
            MiniRT = new RenderTexture(512, 320, 16);
            MiniRT.name = "MinimapRT";
            var go = new GameObject("MinimapCamera");
            MiniCam = go.AddComponent<Camera>();
            MiniCam.orthographic = true;
            MiniCam.orthographicSize = 95f;
            MiniCam.targetTexture = MiniRT;
            MiniCam.clearFlags = CameraClearFlags.SolidColor;
            MiniCam.backgroundColor = new Color(0.3f, 0.4f, 0.28f);
            MiniCam.cullingMask = Compat.WorldMask;
            MiniCam.nearClipPlane = 1f;
            MiniCam.farClipPlane = 800f;
            MiniCam.allowHDR = false;
            MiniCam.allowMSAA = false;
            MiniCam.depth = -10;
            go.AddComponent<NoFogCamera>();
            MiniCam.enabled = false;

            FullMapHalf = CityGenerator.WorldHalf;
            FullMap = MapPainter.Paint(city, 2048, FullMapHalf);
        }

        void LateUpdate()
        {
            var gm = GameManager.I;
            if (gm == null || MiniCam == null) return;
            bool show = gm.State == GameState.Playing || gm.State == GameState.Paused || gm.State == GameState.Dead;
            MiniCam.enabled = show;
            if (!show) return;
            Vector3 f = gm.FocusPoint;
            var p = gm.Player;
            float zoom = (p != null && p.CurrentVehicle != null) ? 95f + Mathf.Clamp(p.CurrentVehicle.Speed, 0f, 40f) * 1.6f : 75f;
            MiniCam.orthographicSize = Mathf.Lerp(MiniCam.orthographicSize, zoom, Time.unscaledDeltaTime * 2f);
            MiniCam.transform.position = new Vector3(f.x, 400f, f.z);
            MiniCam.transform.rotation = Quaternion.Euler(90f, gm.Rig.Yaw, 0f);
        }

        /// <summary>Мировая точка → нормализованные координаты миникарты (0..1, y вниз).</summary>
        public Vector2 WorldToMini(Vector3 world)
        {
            Vector3 v = MiniCam.WorldToViewportPoint(world);
            return new Vector2(v.x, 1f - v.y);
        }

        public Vector2 WorldToFullMap(Vector3 world)
        {
            return new Vector2((world.x + FullMapHalf) / (2f * FullMapHalf), 1f - (world.z + FullMapHalf) / (2f * FullMapHalf));
        }
    }

    /// <summary>Отключает туман на время рендера этой камеры (иначе сверху всё в дымке).</summary>
    public class NoFogCamera : MonoBehaviour
    {
        bool prev;
        void OnPreRender() { prev = RenderSettings.fog; RenderSettings.fog = false; }
        void OnPostRender() { RenderSettings.fog = prev; }
    }
}
