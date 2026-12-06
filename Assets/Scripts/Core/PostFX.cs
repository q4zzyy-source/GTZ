using UnityEngine;

namespace GTZ
{
    /// <summary>
    /// Пост-обработка камеры (встроенный пайплайн): bloom, тонмаппинг ACES, насыщенность/контраст, тёплый тон, виньетка.
    /// Шейдер лежит в Resources/GTZ/PostFX.shader, поэтому попадает в сборку. Отключается в настройках.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class PostFX : MonoBehaviour
    {
        public static bool Enabled = true;
        public float Threshold = 0.95f, Knee = 0.5f, BloomIntensity = 0.55f;
        public float Exposure = 1.15f, Saturation = 1.18f, Contrast = 1.08f, Vignette = 0.9f;
        public Color Tint = new Color(1.03f, 1f, 0.95f);

        Material mat;
        const int Levels = 5;
        readonly RenderTexture[] rts = new RenderTexture[Levels];

        void Awake()
        {
            Enabled = PlayerPrefs.GetInt("gtz_postfx", 1) == 1;
            var sh = Resources.Load<Shader>("GTZ/PostFX");
            if (sh == null) sh = Shader.Find("Hidden/GTZ/PostFX");
            if (sh != null && sh.isSupported) mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            else Debug.LogWarning("GTZ: PostFX shader unavailable, post-processing off");
            GetComponent<Camera>().allowHDR = true;
        }

        public static void SetEnabled(bool on)
        {
            Enabled = on;
            PlayerPrefs.SetInt("gtz_postfx", on ? 1 : 0);
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (!Enabled || mat == null) { Graphics.Blit(src, dst); return; }
            mat.SetFloat("_Threshold", Threshold);
            mat.SetFloat("_Knee", Knee);
            mat.SetFloat("_BloomIntensity", BloomIntensity);
            mat.SetFloat("_Exposure", Exposure);
            mat.SetFloat("_Saturation", Saturation);
            mat.SetFloat("_Contrast", Contrast);
            mat.SetColor("_Tint", Tint);
            mat.SetFloat("_Vignette", Vignette);

            int w = src.width / 2, h = src.height / 2;
            var fmt = src.format;
            int n = 0;
            RenderTexture prev = src;
            for (int i = 0; i < Levels && w >= 8 && h >= 8; i++)
            {
                rts[i] = RenderTexture.GetTemporary(w, h, 0, fmt);
                rts[i].filterMode = FilterMode.Bilinear;
                Graphics.Blit(prev, rts[i], mat, i == 0 ? 0 : 1);
                prev = rts[i];
                n++;
                w /= 2; h /= 2;
            }
            for (int i = n - 2; i >= 0; i--)
                Graphics.Blit(rts[i + 1], rts[i], mat, 2);
            mat.SetTexture("_BloomTex", n > 0 ? rts[0] : (Texture)Texture2D.blackTexture);
            Graphics.Blit(src, dst, mat, 3);
            for (int i = 0; i < n; i++) { RenderTexture.ReleaseTemporary(rts[i]); rts[i] = null; }
        }

        void OnDestroy() { if (mat != null) Destroy(mat); }
    }
}
