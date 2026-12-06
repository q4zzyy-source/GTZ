using UnityEngine;

namespace GTZ
{
    public enum VehicleType { Sedan, Hatchback, Suv, Minibus, Police }

    /// <summary>Собирает машины из примитивов. Позже сюда можно подставить настоящие модели.</summary>
    public static class VehicleFactory
    {
        static readonly Color[] CivilColors = {
            new Color(0.85f, 0.85f, 0.87f), new Color(0.1f, 0.1f, 0.12f), new Color(0.6f, 0.08f, 0.1f),
            new Color(0.12f, 0.25f, 0.55f), new Color(0.75f, 0.75f, 0.78f), new Color(0.2f, 0.4f, 0.25f),
            new Color(0.9f, 0.55f, 0.1f), new Color(0.95f, 0.95f, 0.95f), new Color(0.35f, 0.3f, 0.28f),
            new Color(0.45f, 0.1f, 0.45f) };

        static readonly string[] SedanNames = { "Lada Vesta", "Skoda Octavia", "Toyota Camry", "ВАЗ-2107", "Daewoo Lanos" };
        static readonly string[] HatchNames = { "VW Golf", "Renault Logan", "ЗАЗ Forza", "Hyundai i30" };
        static readonly string[] SuvNames = { "Toyota RAV4", "Mitsubishi Outlander", "Renault Duster" };

        public static VehicleController Create(VehicleType type, Vector3 pos, Quaternion rot, System.Random rng = null)
        {
            if (rng == null) rng = new System.Random();
            var go = new GameObject(type.ToString());
            go.transform.SetPositionAndRotation(pos, rot);
            go.layer = Compat.IgnoreRaycastLayer;

            var rb = go.AddComponent<Rigidbody>();
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.SetDamping(0.05f, 2f);

            var vc = go.AddComponent<VehicleController>();
            Color paint = CivilColors[rng.Next(CivilColors.Length)];

            // габариты: ширина, высота кузова, длина, высота кабины, длина кабины, смещение кабины
            float w = 1.85f, bodyH = 0.65f, len = 4.4f, cabH = 0.55f, cabL = 2.2f, cabZ = -0.2f;
            float mass = 1250f;
            switch (type)
            {
                case VehicleType.Sedan:
                    vc.ModelName = SedanNames[rng.Next(SedanNames.Length)];
                    break;
                case VehicleType.Hatchback:
                    len = 3.9f; cabL = 2.1f; cabZ = -0.35f; mass = 1050f;
                    vc.ModelName = HatchNames[rng.Next(HatchNames.Length)];
                    vc.MaxSpeed = 38f; vc.TurnRate = 2.1f;
                    break;
                case VehicleType.Suv:
                    w = 1.95f; bodyH = 0.85f; len = 4.6f; cabH = 0.7f; cabL = 2.6f; cabZ = -0.3f; mass = 1700f;
                    vc.ModelName = SuvNames[rng.Next(SuvNames.Length)];
                    vc.MaxSpeed = 40f; vc.Acceleration = 10f; vc.Grip = 6.5f;
                    vc.SuspensionRest = 0.55f;
                    break;
                case VehicleType.Minibus:
                    w = 2.05f; bodyH = 1.2f; len = 5.6f; cabH = 0.9f; cabL = 4.6f; cabZ = -0.4f; mass = 2600f;
                    paint = new Color(0.98f, 0.82f, 0.1f);
                    vc.ModelName = "Маршрутка «Богдан»";
                    vc.MaxSpeed = 30f; vc.Acceleration = 7f; vc.TurnRate = 1.4f; vc.Grip = 6f;
                    vc.SuspensionRest = 0.5f;
                    break;
                case VehicleType.Police:
                    paint = new Color(0.95f, 0.96f, 0.98f);
                    vc.ModelName = "Поліція";
                    vc.IsPolice = true;
                    vc.MaxSpeed = 46f; vc.Acceleration = 13f; vc.Grip = 8f;
                    break;
            }
            rb.mass = mass;
            vc.Spring = mass * 25f;
            vc.Damper = mass * 2.6f;
            rb.centerOfMass = new Vector3(0, -0.35f, 0);

            var paintMat = Mats.Get(paint, 0.65f, 0.3f);
            var glassMat = Mats.Get(new Color(0.12f, 0.16f, 0.22f), 0.9f, 0.2f);
            var darkMat = Mats.Get(new Color(0.08f, 0.08f, 0.08f), 0.2f);
            var headMat = Mats.Get(new Color(1f, 0.97f, 0.85f), 0.8f, 0f, null, 1.2f);
            var tailMat = Mats.Get(new Color(0.5f, 0.05f, 0.05f), 0.5f);

            Transform t = go.transform;
            float bodyY = -0.05f;
            Compat.Prim(PrimitiveType.Cube, t, new Vector3(0, bodyY, 0), new Vector3(w, bodyH, len), paintMat);
            float cabY = bodyY + bodyH * 0.5f + cabH * 0.5f;
            Compat.Prim(PrimitiveType.Cube, t, new Vector3(0, cabY, cabZ), new Vector3(w * 0.9f, cabH, cabL), glassMat);
            Compat.Prim(PrimitiveType.Cube, t, new Vector3(0, cabY + cabH * 0.5f + 0.03f, cabZ), new Vector3(w * 0.88f, 0.06f, cabL * 0.95f), paintMat);
            Compat.Prim(PrimitiveType.Cube, t, new Vector3(0, bodyY - bodyH * 0.35f, len * 0.5f + 0.02f), new Vector3(w * 1.01f, 0.18f, 0.12f), darkMat);
            Compat.Prim(PrimitiveType.Cube, t, new Vector3(0, bodyY - bodyH * 0.35f, -len * 0.5f - 0.02f), new Vector3(w * 1.01f, 0.18f, 0.12f), darkMat);
            for (int s = -1; s <= 1; s += 2)
            {
                Compat.Prim(PrimitiveType.Cube, t, new Vector3(s * w * 0.35f, bodyY + bodyH * 0.2f, len * 0.5f + 0.01f), new Vector3(0.35f, 0.14f, 0.05f), headMat);
            }
            vc.BrakeLights = new Renderer[2];
            for (int s = -1, i = 0; s <= 1; s += 2, i++)
            {
                vc.BrakeLights[i] = Compat.Prim(PrimitiveType.Cube, t, new Vector3(s * w * 0.38f, bodyY + bodyH * 0.2f, -len * 0.5f - 0.01f), new Vector3(0.3f, 0.14f, 0.05f), tailMat).GetComponent<Renderer>();
            }

            if (type == VehicleType.Police)
            {
                var blue = Mats.Get(new Color(0.05f, 0.25f, 0.75f), 0.6f, 0.2f);
                for (int s = -1; s <= 1; s += 2)
                    Compat.Prim(PrimitiveType.Cube, t, new Vector3(s * (w * 0.5f + 0.005f), bodyY, 0), new Vector3(0.02f, bodyH * 0.35f, len * 0.9f), blue);
                float barY = cabY + cabH * 0.5f + 0.12f;
                vc.SirenRed = Compat.Prim(PrimitiveType.Cube, t, new Vector3(-0.3f, barY, cabZ), new Vector3(0.55f, 0.14f, 0.25f),
                    Mats.Get(new Color(1f, 0.1f, 0.1f), 0.6f, 0f, null, 3f)).GetComponent<Renderer>();
                vc.SirenBlue = Compat.Prim(PrimitiveType.Cube, t, new Vector3(0.3f, barY, cabZ), new Vector3(0.55f, 0.14f, 0.25f),
                    Mats.Get(new Color(0.1f, 0.3f, 1f), 0.6f, 0f, null, 3f)).GetComponent<Renderer>();
                var lgo = new GameObject("SirenLight");
                lgo.transform.SetParent(t, false);
                lgo.transform.localPosition = new Vector3(0, barY + 0.5f, cabZ);
                var light = lgo.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 14f;
                light.intensity = 3f;
                light.enabled = false;
                vc.SirenLight = light;
                Compat.Label(t, "ПОЛІЦІЯ", new Vector3(0, bodyY + 0.05f, -len * 0.5f - 0.04f), 0.18f, new Color(0.05f, 0.25f, 0.75f), false)
                    .transform.localRotation = Quaternion.Euler(0, 180, 0);
            }
            else if (type == VehicleType.Minibus)
            {
                Compat.Label(t, "№ 2", new Vector3(0, cabY + 0.2f, len * 0.5f - 0.3f + 0.05f), 0.25f, Color.black, false)
                    .transform.localRotation = Quaternion.Euler(0, 180, 0);
            }

            // Колёса
            float wx = w * 0.5f - 0.05f, wz = len * 0.5f - 0.75f, wy = bodyY - 0.05f;
            vc.WheelMounts = new[] { new Vector3(-wx, wy, wz), new Vector3(wx, wy, wz), new Vector3(-wx, wy, -wz), new Vector3(wx, wy, -wz) };
            vc.WheelPivots = new Transform[4];
            vc.WheelSpinners = new Transform[4];
            var tyre = Mats.Get(new Color(0.07f, 0.07f, 0.07f), 0.1f);
            var rim = Mats.Get(new Color(0.7f, 0.7f, 0.72f), 0.7f, 0.8f);
            for (int i = 0; i < 4; i++)
            {
                var pivot = new GameObject("Wheel" + i).transform;
                pivot.SetParent(t, false);
                pivot.localPosition = vc.WheelMounts[i];
                var spinner = new GameObject("Spin").transform;
                spinner.SetParent(pivot, false);
                float d = vc.WheelRadius * 2f;
                var tyreGo = Compat.Prim(PrimitiveType.Cylinder, spinner, Vector3.zero, new Vector3(d, 0.13f, d), tyre);
                tyreGo.transform.localRotation = Quaternion.Euler(0, 0, 90);
                var rimGo = Compat.Prim(PrimitiveType.Cylinder, spinner, new Vector3((i % 2 == 0 ? -1 : 1) * 0.02f, 0, 0), new Vector3(d * 0.6f, 0.135f, d * 0.6f), rim);
                rimGo.transform.localRotation = Quaternion.Euler(0, 0, 90);
                vc.WheelPivots[i] = pivot;
                vc.WheelSpinners[i] = spinner;
            }

            var col = go.AddComponent<BoxCollider>();
            float totalH = bodyH + cabH;
            col.center = new Vector3(0, bodyY - bodyH * 0.5f + totalH * 0.5f + 0.05f, 0);
            col.size = new Vector3(w, totalH - 0.1f, len);

            Compat.SetLayerRecursive(go, Compat.IgnoreRaycastLayer);
            return vc;
        }

        public static VehicleType RandomCivilType(System.Random rng)
        {
            int r = rng.Next(100);
            if (r < 40) return VehicleType.Sedan;
            if (r < 72) return VehicleType.Hatchback;
            if (r < 92) return VehicleType.Suv;
            return VehicleType.Minibus;
        }
    }
}
