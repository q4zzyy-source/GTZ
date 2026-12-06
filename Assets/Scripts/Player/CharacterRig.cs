using UnityEngine;

namespace GTZ
{
    /// <summary>
    /// Человечек из капсул и сфер: двухзвенные ноги и руки (колени, локти), голова с лицом,
    /// разные причёски, кепки, телосложение. Процедурная анимация ходьбы/бега.
    /// </summary>
    public class CharacterRig : MonoBehaviour
    {
        public Transform LegL, LegR, ArmL, ArmR, Torso, Head;
        Transform shinL, shinR, foreL, foreR;
        float phase;
        float bob;

        static readonly Color[] HairColors = {
            new Color(0.12f, 0.08f, 0.05f), new Color(0.25f, 0.16f, 0.09f), new Color(0.45f, 0.3f, 0.16f),
            new Color(0.75f, 0.6f, 0.35f), new Color(0.05f, 0.05f, 0.05f), new Color(0.55f, 0.55f, 0.55f) };

        public static CharacterRig Build(Transform parent, Color shirt, Color pants, Color skin)
        {
            var root = new GameObject("Model");
            root.transform.SetParent(parent, false);
            var rig = root.AddComponent<CharacterRig>();
            var shirtM = Mats.Get(shirt, 0.15f);
            var pantsM = Mats.Get(pants, 0.1f);
            var skinM = Mats.Get(skin, 0.3f);
            var shoeM = Mats.Get(new Color(0.08f, 0.08f, 0.09f), 0.35f);
            var hairM = Mats.Get(HairColors[Random.Range(0, HairColors.Length)], 0.25f);
            var eyeM = Mats.Get(new Color(0.06f, 0.05f, 0.05f), 0.6f);
            var cap = PrimitiveType.Capsule;
            var sph = PrimitiveType.Sphere;
            Transform r = root.transform;

            float build = Random.Range(0.9f, 1.15f);   // ширина плеч/корпуса
            int hairStyle = Random.Range(0, 5);        // 0 короткая, 1 длинная, 2 лысый, 3 кепка, 4 хвост

            // Ноги: бедро + голень (колено), обувь
            rig.LegL = Leg(r, new Vector3(-0.11f, 0.97f, 0), pantsM, shoeM, out rig.shinL);
            rig.LegR = Leg(r, new Vector3(0.11f, 0.97f, 0), pantsM, shoeM, out rig.shinR);
            Compat.Prim(sph, r, new Vector3(0, 1.0f, 0), new Vector3(0.37f * build, 0.24f, 0.24f), pantsM); // таз
            Compat.Prim(PrimitiveType.Cylinder, r, new Vector3(0, 1.06f, 0), new Vector3(0.36f * build, 0.03f, 0.23f), shoeM); // ремень

            // Торс
            rig.Torso = new GameObject("Torso").transform;
            rig.Torso.SetParent(r, false);
            rig.Torso.localPosition = new Vector3(0, 1.05f, 0);
            Transform T = rig.Torso;
            Compat.Prim(cap, T, new Vector3(0, 0.27f, 0), new Vector3(0.34f * build, 0.3f, 0.21f), shirtM);
            Compat.Prim(cap, T, new Vector3(0, 0.45f, 0.01f), new Vector3(0.3f * build, 0.2f, 0.23f), shirtM); // грудь
            Compat.Prim(cap, T, new Vector3(0, 0.52f, 0), new Vector3(0.19f, 0.25f * build, 0.19f), shirtM).transform.localRotation = Quaternion.Euler(0, 0, 90); // плечи
            Compat.Prim(PrimitiveType.Cylinder, T, new Vector3(0, 0.63f, 0.005f), new Vector3(0.17f, 0.03f, 0.17f), shirtM); // воротник
            Compat.Prim(cap, T, new Vector3(0, 0.67f, 0), new Vector3(0.1f, 0.06f, 0.1f), skinM); // шея

            // Голова
            rig.Head = new GameObject("Head").transform;
            rig.Head.SetParent(T, false);
            rig.Head.localPosition = new Vector3(0, 0.72f, 0.01f);
            Transform H = rig.Head;
            Compat.Prim(sph, H, new Vector3(0, 0.11f, 0), new Vector3(0.21f, 0.25f, 0.23f), skinM);
            Compat.Prim(sph, H, new Vector3(0, 0.04f, 0.04f), new Vector3(0.17f, 0.13f, 0.17f), skinM); // челюсть
            Compat.Prim(sph, H, new Vector3(0, 0.1f, 0.115f), new Vector3(0.04f, 0.055f, 0.05f), skinM); // нос
            for (int s = -1; s <= 1; s += 2)
            {
                Compat.Prim(sph, H, new Vector3(s * 0.045f, 0.14f, 0.1f), new Vector3(0.028f, 0.022f, 0.02f), eyeM);
                Compat.Prim(sph, H, new Vector3(s * 0.105f, 0.11f, 0), new Vector3(0.035f, 0.06f, 0.04f), skinM); // уши
            }
            switch (hairStyle)
            {
                case 0:
                    Compat.Prim(sph, H, new Vector3(0, 0.17f, -0.015f), new Vector3(0.225f, 0.2f, 0.24f), hairM);
                    break;
                case 1:
                    Compat.Prim(sph, H, new Vector3(0, 0.16f, -0.02f), new Vector3(0.235f, 0.22f, 0.25f), hairM);
                    Compat.Prim(cap, H, new Vector3(0, 0.0f, -0.08f), new Vector3(0.22f, 0.14f, 0.12f), hairM);
                    break;
                case 2:
                    break;
                case 3:
                    var capM = Mats.Get(Random.value < 0.5f ? shirt * 0.7f : new Color(0.12f, 0.12f, 0.14f), 0.2f);
                    Compat.Prim(sph, H, new Vector3(0, 0.2f, -0.005f), new Vector3(0.23f, 0.15f, 0.245f), capM);
                    Compat.Prim(PrimitiveType.Cylinder, H, new Vector3(0, 0.19f, 0.12f), new Vector3(0.18f, 0.008f, 0.14f), capM); // козырёк
                    break;
                default:
                    Compat.Prim(sph, H, new Vector3(0, 0.17f, -0.015f), new Vector3(0.225f, 0.2f, 0.24f), hairM);
                    Compat.Prim(cap, H, new Vector3(0, 0.08f, -0.14f), new Vector3(0.07f, 0.09f, 0.07f), hairM).transform.localRotation = Quaternion.Euler(-25, 0, 0);
                    break;
            }

            // Руки: плечо + предплечье (локоть), кисть
            float sx = 0.26f * build;
            rig.ArmL = Arm(r, new Vector3(-sx, 1.55f, 0), shirtM, skinM, out rig.foreL);
            rig.ArmR = Arm(r, new Vector3(sx, 1.55f, 0), shirtM, skinM, out rig.foreR);
            Compat.SetLayerRecursive(root, Compat.IgnoreRaycastLayer);
            return rig;
        }

        static Transform Leg(Transform parent, Vector3 hip, Material m, Material shoe, out Transform shin)
        {
            var thigh = new GameObject("Thigh").transform;
            thigh.SetParent(parent, false);
            thigh.localPosition = hip;
            Compat.Prim(PrimitiveType.Capsule, thigh, new Vector3(0, -0.24f, 0), new Vector3(0.18f, 0.27f, 0.18f), m);
            shin = new GameObject("Shin").transform;
            shin.SetParent(thigh, false);
            shin.localPosition = new Vector3(0, -0.46f, 0);
            Compat.Prim(PrimitiveType.Capsule, shin, new Vector3(0, -0.22f, 0), new Vector3(0.15f, 0.25f, 0.15f), m);
            Compat.Prim(PrimitiveType.Sphere, shin, new Vector3(0, -0.46f, 0.05f), new Vector3(0.13f, 0.1f, 0.27f), shoe);
            return thigh;
        }

        static Transform Arm(Transform parent, Vector3 shoulder, Material m, Material skin, out Transform fore)
        {
            var upper = new GameObject("UpperArm").transform;
            upper.SetParent(parent, false);
            upper.localPosition = shoulder;
            Compat.Prim(PrimitiveType.Capsule, upper, new Vector3(0, -0.15f, 0), new Vector3(0.12f, 0.17f, 0.12f), m);
            fore = new GameObject("Forearm").transform;
            fore.SetParent(upper, false);
            fore.localPosition = new Vector3(0, -0.3f, 0);
            Compat.Prim(PrimitiveType.Capsule, fore, new Vector3(0, -0.13f, 0), new Vector3(0.1f, 0.15f, 0.1f), m);
            Compat.Prim(PrimitiveType.Sphere, fore, new Vector3(0, -0.29f, 0.01f), new Vector3(0.085f, 0.11f, 0.06f), skin);
            return upper;
        }

        /// <summary>speed — горизонтальная скорость, м/с.</summary>
        public void Animate(float speed, bool grounded)
        {
            float run = Mathf.Clamp01((speed - 3f) / 4f);
            float amp = Mathf.Clamp01(speed / 6f) * Mathf.Lerp(32f, 50f, run);
            phase += Time.deltaTime * (4f + speed * 1.25f);
            float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
            if (!grounded) { s = 0.5f; c = 0f; amp = 30f; }
            if (speed < 0.2f && grounded) amp = Mathf.Lerp(amp, 0, 0.5f);

            LegL.localRotation = Quaternion.Euler(s * amp, 0, 0);
            LegR.localRotation = Quaternion.Euler(-s * amp, 0, 0);
            // колено сгибается, когда нога идёт назад и выносится вперёд
            float kneeAmp = Mathf.Lerp(35f, 80f, run) * Mathf.Clamp01(speed / 3f);
            shinL.localRotation = Quaternion.Euler(Mathf.Max(0f, -c) * kneeAmp + (grounded ? 0f : 40f), 0, 0);
            shinR.localRotation = Quaternion.Euler(Mathf.Max(0f, c) * kneeAmp + (grounded ? 0f : 40f), 0, 0);

            ArmL.localRotation = Quaternion.Euler(-s * amp * 0.8f, 0, 5f);
            ArmR.localRotation = Quaternion.Euler(s * amp * 0.8f, 0, -5f);
            float elbow = Mathf.Lerp(12f, 75f, run);
            foreL.localRotation = Quaternion.Euler(-elbow - Mathf.Max(0f, -s) * 15f, 0, 0);
            foreR.localRotation = Quaternion.Euler(-elbow - Mathf.Max(0f, s) * 15f, 0, 0);

            if (Torso != null)
            {
                bob = grounded ? Mathf.Abs(c) * 0.035f * Mathf.Clamp01(speed / 3f) : 0f;
                Torso.localPosition = new Vector3(0, 1.05f + bob, 0);
                Torso.localRotation = Quaternion.Euler(Mathf.Lerp(2f, 12f, run) * Mathf.Clamp01(speed / 2f), s * amp * 0.12f, s * amp * 0.03f);
            }
            if (Head != null) Head.localRotation = Quaternion.Euler(-Mathf.Lerp(2f, 10f, run) * Mathf.Clamp01(speed / 2f), -s * amp * 0.08f, 0);
        }
    }
}
