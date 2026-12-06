using UnityEngine;

namespace GTZ
{
    /// <summary>Человечек из капсул и сфер с процедурной анимацией ходьбы. Пригодится и для пешеходов (этап 2).</summary>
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

            var cap = PrimitiveType.Capsule;
            var sph = PrimitiveType.Sphere;
            Transform r = root.transform;
            // Ноги: бедро + голень одной капсулой, обувь — сплюснутая сфера
            rig.LegL = Limb(r, new Vector3(-0.11f, 0.97f, 0), 0.92f, 0.17f, pantsM, shoeM, true);
            rig.LegR = Limb(r, new Vector3(0.11f, 0.97f, 0), 0.92f, 0.17f, pantsM, shoeM, true);
            Compat.Prim(sph, r, new Vector3(0, 1.0f, 0), new Vector3(0.38f, 0.24f, 0.24f), pantsM); // таз
            // Торс: капсула, сужение к талии, плечи
            rig.Torso = new GameObject("Torso").transform;
            rig.Torso.SetParent(r, false);
            rig.Torso.localPosition = new Vector3(0, 1.05f, 0);
            Compat.Prim(cap, rig.Torso, new Vector3(0, 0.28f, 0), new Vector3(0.36f, 0.3f, 0.22f), shirtM);
            Compat.Prim(cap, rig.Torso, new Vector3(0, 0.5f, 0), new Vector3(0.2f, 0.24f, 0.2f), shirtM).transform.localRotation = Quaternion.Euler(0, 0, 90); // плечи
            Compat.Prim(cap, rig.Torso, new Vector3(0, 0.66f, 0), new Vector3(0.1f, 0.06f, 0.1f), skinM); // шея
            Compat.Prim(sph, rig.Torso, new Vector3(0, 0.82f, 0.01f), new Vector3(0.22f, 0.26f, 0.24f), skinM); // голова
            Compat.Prim(sph, rig.Torso, new Vector3(0, 0.87f, -0.015f), new Vector3(0.235f, 0.2f, 0.25f), hairM); // волосы
            Compat.Prim(sph, rig.Torso, new Vector3(0, 0.8f, 0.12f), new Vector3(0.04f, 0.05f, 0.05f), skinM); // нос
            rig.ArmL = Limb(r, new Vector3(-0.27f, 1.55f, 0), 0.64f, 0.11f, shirtM, skinM, false);
            rig.ArmR = Limb(r, new Vector3(0.27f, 1.55f, 0), 0.64f, 0.11f, shirtM, skinM, false);
            Compat.SetLayerRecursive(root, Compat.IgnoreRaycastLayer);
            return rig;
        }

        static Transform Limb(Transform parent, Vector3 pivotPos, float len, float thick, Material m, Material endM, bool leg)
        {
            var pivot = new GameObject("Limb").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = pivotPos;
            float l = leg ? len - 0.06f : len - 0.08f;
            Compat.Prim(PrimitiveType.Capsule, pivot, new Vector3(0, -l * 0.5f, 0), new Vector3(thick, l * 0.5f, thick), m);
            if (leg)
                Compat.Prim(PrimitiveType.Sphere, pivot, new Vector3(0, -len + 0.05f, 0.05f), new Vector3(thick * 1.05f, 0.1f, 0.28f), endM);
            else
                Compat.Prim(PrimitiveType.Sphere, pivot, new Vector3(0, -len + 0.04f, 0), new Vector3(0.09f, 0.11f, 0.09f), endM);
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
            if (Torso != null) Torso.localRotation = Quaternion.Euler(Mathf.Clamp01(speed / 8f) * 8f, 0, s * amp * 0.04f);
        }
    }
}
