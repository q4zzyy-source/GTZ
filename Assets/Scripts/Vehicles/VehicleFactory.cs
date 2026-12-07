using UnityEngine;

namespace GTZ
{
    public enum VehicleType { Sedan, Hatchback, Suv, Minibus, Police }

    /// <summary>Собирает машины: кузов из вытянутых профилей (CarMeshes), фары, колёса, мигалки.</summary>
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

            // габариты: ширина и длина (форма кузова — в CarMeshes)
            float w = 1.85f, len = 4.4f;
            float mass = 1250f;
            switch (type)
            {
                case VehicleType.Sedan:
                    vc.ModelName = SedanNames[rng.Next(SedanNames.Length)];
                    break;
                case VehicleType.Hatchback:
                    len = 3.9f; mass = 1050f;
                    vc.ModelName = HatchNames[rng.Next(HatchNames.Length)];
                    vc.MaxSpeed = 38f; vc.TurnRate = 2.1f;
                    break;
                case VehicleType.Suv:
                    w = 1.95f; len = 4.6f; mass = 1700f;
                    vc.ModelName = SuvNames[rng.Next(SuvNames.Length)];
                    vc.MaxSpeed = 40f; vc.Acceleration = 10f; vc.Grip = 6.5f;
                    vc.SuspensionRest = 0.55f;
                    break;
                case VehicleType.Minibus:
                    w = 2.05f; len = 5.6f; mass = 2600f;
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

            var paintMat = Mats.Get(paint, 0.78f, 0.35f);
            var glassMat = Mats.Get(new Color(0.06f, 0.08f, 0.11f), 0.95f, 0.4f);
            var darkMat = Mats.Get(new Color(0.06f, 0.06f, 0.065f), 0.25f);
            var headMat = Mats.Get(new Color(1f, 0.97f, 0.88f), 0.9f, 0f, null, 1.6f);
            var tailMat = Mats.Get(new Color(0.55f, 0.04f, 0.04f), 0.7f);

            Transform t = go.transform;
            float bodyY = -0.05f;
            var set = CarMeshes.Get(type, w, len);
            MeshPart(t, "Body", set.Body, paintMat, bodyY);
            MeshPart(t, "Glass", set.Glass, glassMat, bodyY);
            MeshPart(t, "Trim", set.Trim, darkMat, bodyY);
            float roofTop = bodyY + set.Roof;
            float headY = bodyY + set.HeadY, tailY = bodyY + set.TailY;
            for (int s = -1; s <= 1; s += 2)
            {
                Compat.Prim(PrimitiveType.Cube, t, new Vector3(s * w * 0.34f, headY, len * 0.5f + 0.01f), new Vector3(0.42f, 0.12f, 0.04f), headMat);
                // зеркала
                Compat.Prim(PrimitiveType.Cube, t, new Vector3(s * (w * 0.5f + 0.08f), bodyY + set.StripeY + 0.3f, len * 0.18f), new Vector3(0.14f, 0.1f, 0.06f), paintMat);
            }
            // номерные знаки (код региона из карты: Одещина — BH)
            var plateMat = Mats.Get(new Color(0.95f, 0.95f, 0.93f), 0.4f);
            var cg = CityGenerator.I;
            string region = cg != null && cg.Map != null && !string.IsNullOrEmpty(cg.Map.plate) ? cg.Map.plate : "AM";
            string plate = region + " " + rng.Next(1000, 9999) + " " + (char)('A' + rng.Next(26)) + (char)('A' + rng.Next(26));
            float plateY = Mathf.Min(headY, tailY) - 0.14f;
            Compat.Prim(PrimitiveType.Cube, t, new Vector3(0, plateY, len * 0.5f + 0.03f), new Vector3(0.52f, 0.12f, 0.02f), plateMat);
            Compat.Label(t, plate, new Vector3(0, plateY, len * 0.5f + 0.045f), 0.08f, new Color(0.05f, 0.05f, 0.08f), false)
                .transform.localRotation = Quaternion.Euler(0, 180, 0);
            Compat.Prim(PrimitiveType.Cube, t, new Vector3(0, plateY, -len * 0.5f - 0.03f), new Vector3(0.52f, 0.12f, 0.02f), plateMat);
            Compat.Label(t, plate, new Vector3(0, plateY, -len * 0.5f - 0.045f), 0.08f, new Color(0.05f, 0.05f, 0.08f), false);
            // решётка радиатора
            Compat.Prim(PrimitiveType.Cube, t, new Vector3(0, headY, len * 0.5f + 0.012f), new Vector3(w * 0.32f, 0.11f, 0.03f), darkMat);
            vc.BrakeLights = new Renderer[2];
            for (int s = -1, i = 0; s <= 1; s += 2, i++)
            {
                vc.BrakeLights[i] = Compat.Prim(PrimitiveType.Cube, t, new Vector3(s * w * 0.36f, tailY, -len * 0.5f - 0.01f), new Vector3(0.38f, 0.12f, 0.04f), tailMat).GetComponent<Renderer>();
            }

            if (type == VehicleType.Police)
            {
                var blue = Mats.Get(new Color(0.05f, 0.25f, 0.75f), 0.7f, 0.2f);
                for (int s = -1; s <= 1; s += 2)
                    Compat.Prim(PrimitiveType.Cube, t, new Vector3(s * (w * 0.5f + 0.006f), bodyY + set.StripeY, 0), new Vector3(0.02f, 0.16f, len * 0.86f), blue);
                float barY = roofTop + 0.07f, barZ = set.RoofZ;
                Compat.Prim(PrimitiveType.Cube, t, new Vector3(0, barY - 0.04f, barZ), new Vector3(1.2f, 0.06f, 0.28f), darkMat);
                vc.SirenRed = Compat.Prim(PrimitiveType.Cube, t, new Vector3(-0.3f, barY, barZ), new Vector3(0.55f, 0.12f, 0.25f),
                    Mats.Get(new Color(1f, 0.1f, 0.1f), 0.6f, 0f, null, 3f)).GetComponent<Renderer>();
                vc.SirenBlue = Compat.Prim(PrimitiveType.Cube, t, new Vector3(0.3f, barY, barZ), new Vector3(0.55f, 0.12f, 0.25f),
                    Mats.Get(new Color(0.1f, 0.3f, 1f), 0.6f, 0f, null, 3f)).GetComponent<Renderer>();
                var lgo = new GameObject("SirenLight");
                lgo.transform.SetParent(t, false);
                lgo.transform.localPosition = new Vector3(0, barY + 0.5f, barZ);
                var light = lgo.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 14f;
                light.intensity = 3f;
                light.enabled = false;
                vc.SirenLight = light;
                // текст TextMesh читается со стороны -Z — сзади машины поворот не нужен
                Compat.Label(t, "ПОЛІЦІЯ", new Vector3(0, tailY + 0.13f, -len * 0.5f - 0.03f), 0.16f, new Color(0.05f, 0.25f, 0.75f), false);
                // надпись на дверях
                for (int sd = -1; sd <= 1; sd += 2)
                    Compat.Label(t, "ПОЛІЦІЯ", new Vector3(sd * (w * 0.5f + 0.02f), bodyY + set.StripeY + 0.17f, 0), 0.17f, new Color(0.05f, 0.25f, 0.75f), false)
                        .transform.localRotation = Quaternion.Euler(0, sd * -90f, 0);
            }
            else if (type == VehicleType.Minibus)
            {
                Compat.Label(t, "№ 2", new Vector3(0, roofTop - 0.25f, len * 0.5f - 0.2f), 0.25f, new Color(1f, 0.6f, 0.1f), false)
                    .transform.localRotation = Quaternion.Euler(0, 180, 0);
            }

            // Колёса
            float wx = w * 0.5f - 0.05f, wz = len * 0.5f - 0.75f, wy = bodyY - 0.05f;
            vc.WheelMounts = new[] { new Vector3(-wx, wy, wz), new Vector3(wx, wy, wz), new Vector3(-wx, wy, -wz), new Vector3(wx, wy, -wz) };
            vc.WheelPivots = new Transform[4];
            vc.WheelSpinners = new Transform[4];
            var tyre = Mats.Get(new Color(0.07f, 0.07f, 0.07f), 0.1f);
            var rim = Mats.Get(new Color(0.78f, 0.78f, 0.8f), 0.8f, 0.85f);
            var rimDark = Mats.Get(new Color(0.18f, 0.18f, 0.2f), 0.5f, 0.6f);
            for (int i = 0; i < 4; i++)
            {
                var pivot = new GameObject("Wheel" + i).transform;
                pivot.SetParent(t, false);
                pivot.localPosition = vc.WheelMounts[i];
                var spinner = new GameObject("Spin").transform;
                spinner.SetParent(pivot, false);
                float d = vc.WheelRadius * 2f;
                float side = i % 2 == 0 ? -1f : 1f;
                var tyreGo = Compat.Prim(PrimitiveType.Cylinder, spinner, Vector3.zero, new Vector3(d, 0.11f, d), tyre);
                tyreGo.transform.localRotation = Quaternion.Euler(0, 0, 90);
                // боковина шины чуть уже — скруглённый профиль
                var wall = Compat.Prim(PrimitiveType.Cylinder, spinner, Vector3.zero, new Vector3(d * 0.94f, 0.125f, d * 0.94f), tyre);
                wall.transform.localRotation = Quaternion.Euler(0, 0, 90);
                // диск: обод, спицы, колпачок
                var rimGo = Compat.Prim(PrimitiveType.Cylinder, spinner, new Vector3(side * 0.03f, 0, 0), new Vector3(d * 0.66f, 0.07f, d * 0.66f), rimDark);
                rimGo.transform.localRotation = Quaternion.Euler(0, 0, 90);
                for (int k = 0; k < 3; k++)
                {
                    var spoke = Compat.Prim(PrimitiveType.Cube, spinner, new Vector3(side * 0.066f, 0, 0), new Vector3(0.02f, d * 0.62f, 0.07f), rim);
                    spoke.transform.localRotation = Quaternion.Euler(k * 60f, 0, 0);
                }
                var hub = Compat.Prim(PrimitiveType.Cylinder, spinner, new Vector3(side * 0.07f, 0, 0), new Vector3(0.12f, 0.012f, 0.12f), rim);
                hub.transform.localRotation = Quaternion.Euler(0, 0, 90);
                vc.WheelPivots[i] = pivot;
                vc.WheelSpinners[i] = spinner;
            }

            var col = go.AddComponent<BoxCollider>();
            float colBottom = bodyY + set.Bottom + 0.05f;
            col.center = new Vector3(0, (colBottom + roofTop) * 0.5f, 0);
            col.size = new Vector3(w, roofTop - colBottom, len);

            Compat.SetLayerRecursive(go, Compat.IgnoreRaycastLayer);
            return vc;
        }

        static void MeshPart(Transform parent, string name, Mesh mesh, Material mat, float y)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0, y, 0);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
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
