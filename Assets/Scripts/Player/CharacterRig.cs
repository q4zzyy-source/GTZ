using UnityEngine;

namespace GTZ
{
    /// <summary>Простой человечек из примитивов с процедурной анимацией ходьбы. Пригодится и для пешеходов (этап 2).</summary>
    public class CharacterRig : MonoBehaviour
    {
        public Transform LegL, LegR, ArmL, ArmR, Torso;
        float phase;

        public static CharacterRig Build(Transform parent, Color shirt, Color pants, Color skin)
        {
            var root = new GameObject("Model");
            root.transform.SetParent(parent, false);
            var rig = root.AddComponent<CharacterRig>();
            var shirtM = Mats.Get(shirt, 0.15f);
            var pantsM = Mats.Get(pants, 0.1f);
            var skinM = Mats.Get(skin, 0.25f);
            var shoeM = Mats.Get(new Color(0.1f, 0.1f, 0.1f), 0.3f);
            var hairM = Mats.Get(new Color(0.2f, 0.13f, 0.08f), 0.2f);

            rig.LegL = Limb(root.transform, new Vector3(-0.12f, 0.95f, 0), new Vector3(0.18f, 0.9f, 0.2f), pantsM, shoeM);
            rig.LegR = Limb(root.transform, new Vector3(0.12f, 0.95f, 0), new Vector3(0.18f, 0.9f, 0.2f), pantsM, shoeM);
            rig.Torso = Compat.Prim(PrimitiveType.Cube, root.transform, new Vector3(0, 1.3f, 0), new Vector3(0.48f, 0.65f, 0.26f), shirtM).transform;
            Compat.Prim(PrimitiveType.Sphere, root.transform, new Vector3(0, 1.78f, 0), new Vector3(0.27f, 0.3f, 0.28f), skinM);
            Compat.Prim(PrimitiveType.Sphere, root.transform, new Vector3(0, 1.86f, -0.02f), new Vector3(0.28f, 0.17f, 0.28f), hairM);
            rig.ArmL = Limb(root.transform, new Vector3(-0.31f, 1.58f, 0), new Vector3(0.13f, 0.62f, 0.15f), shirtM, skinM);
            rig.ArmR = Limb(root.transform, new Vector3(0.31f, 1.58f, 0), new Vector3(0.13f, 0.62f, 0.15f), shirtM, skinM);
            Compat.SetLayerRecursive(root, Compat.IgnoreRaycastLayer);
            return rig;
        }

        static Transform Limb(Transform parent, Vector3 pivotPos, Vector3 size, Material m, Material endM)
        {
            var pivot = new GameObject("Limb").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = pivotPos;
            Compat.Prim(PrimitiveType.Cube, pivot, new Vector3(0, -size.y * 0.5f, 0), size, m);
            Compat.Prim(PrimitiveType.Cube, pivot, new Vector3(0, -size.y + 0.05f, 0.03f), new Vector3(size.x * 1.05f, 0.1f, size.z * 1.3f), endM);
            return pivot;
        }

        /// <summary>speed — горизонтальная скорость, м/с.</summary>
        public void Animate(float speed, bool grounded)
        {
            float amp = Mathf.Clamp01(speed / 7f) * 45f;
            phase += Time.deltaTime * (4f + speed * 1.3f);
            float s = Mathf.Sin(phase);
            if (!grounded) { s = 0.6f; amp = 30f; }
            if (speed < 0.2f && grounded) amp = Mathf.Lerp(amp, 0, 0.5f);
            LegL.localRotation = Quaternion.Euler(s * amp, 0, 0);
            LegR.localRotation = Quaternion.Euler(-s * amp, 0, 0);
            ArmL.localRotation = Quaternion.Euler(-s * amp * 0.8f, 0, 4f);
            ArmR.localRotation = Quaternion.Euler(s * amp * 0.8f, 0, -4f);
            if (Torso != null) Torso.localRotation = Quaternion.Euler(Mathf.Clamp01(speed / 8f) * 8f, 0, 0);
        }
    }
}
