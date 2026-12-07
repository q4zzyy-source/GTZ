using System;
using UnityEngine;

namespace GTZ
{
    // Данные карты лежат в Assets/Resources/zhytomyr_map.json — их можно править без перекомпиляции.
    // Координаты: x — восток, z — север, метры. (0,0) — Соборний майдан.

    [Serializable]
    public class RoadDef
    {
        public string name;
        public string kind;   // main | street | pedestrian
        public float width;
        public float[] pts;   // x0,z0, x1,z1, ...

        public bool IsPedestrian { get { return kind == "pedestrian"; } }
        public bool IsMain { get { return kind == "main"; } }
        public int PointCount { get { return pts == null ? 0 : pts.Length / 2; } }
        public Vector2 P(int i) { return new Vector2(pts[i * 2], pts[i * 2 + 1]); }
    }

    [Serializable]
    public class LandmarkDef
    {
        public string name, type;
        public float x, z, w, d;
        public Vector2 Pos { get { return new Vector2(x, z); } }
        public Rect Rect { get { return new Rect(x - w * 0.5f, z - d * 0.5f, w, d); } }
    }

    [Serializable]
    public class ParkDef
    {
        public string name;
        public float x, z, w, d;
        public bool forest;
        public Rect Rect { get { return new Rect(x - w * 0.5f, z - d * 0.5f, w, d); } }
    }

    [Serializable]
    public class DistrictDef
    {
        public string name;
        public float x, z;
    }

    /// <summary>Полигон из OpenStreetMap (вода, парк, лес, трава), уже триангулированный импортёром.</summary>
    [Serializable]
    public class OsmPoly
    {
        public string type, name;
        public float[] pts;
        public int[] tris;
        public int Count { get { return pts == null ? 0 : pts.Length / 2; } }
        public Vector2 P(int i) { return new Vector2(pts[i * 2], pts[i * 2 + 1]); }
    }

    [Serializable]
    public class OsmLine
    {
        public float width;
        public float[] pts;
        public int Count { get { return pts == null ? 0 : pts.Length / 2; } }
        public Vector2 P(int i) { return new Vector2(pts[i * 2], pts[i * 2 + 1]); }
    }

    /// <summary>Реальный контур здания (против часовой), высота, тип застройки (0 старый центр, 1 панелька, 2 высотка, 3 частный дом).</summary>
    [Serializable]
    public class OsmBuilding
    {
        public float h;
        public int kind, roof;
        public float[] pts;
        public int[] tris;
        public int Count { get { return pts == null ? 0 : pts.Length / 2; } }
        public Vector2 P(int i) { return new Vector2(pts[i * 2], pts[i * 2 + 1]); }
    }

    [Serializable]
    public class MapData
    {
        // Реальная карта из OpenStreetMap (Tools/osm_import.py). Если false — стилизованная карта.
        public bool osm;
        public string city = "Житомир";   // название города (для интерфейса и табличек)
        public string plate = "AM";       // код региона на номерах
        public bool seaside;              // город у моря: пальмы, пляжи
        public float half = 1150f;
        public OsmPoly[] water, areas;
        public OsmLine[] waterLines;
        public OsmBuilding[] buildings;
        public string attribution;

        public float radius = 850, riverWidth = 55, gridSpacing = 150;
        public float[] river;
        public RoadDef[] roads;
        public string[] secondaryNames;
        public LandmarkDef[] landmarks;
        public ParkDef[] parks;
        public DistrictDef[] districts;
        public float spawnX, spawnZ;

        public static MapData Load()
        {
            var ta = Resources.Load<TextAsset>("city_map");
            if (ta == null) ta = Resources.Load<TextAsset>("zhytomyr_map");
            if (ta == null)
            {
                Debug.LogError("[GTZ] Не найден Resources/city_map.json");
                return new MapData { river = new float[0], roads = new RoadDef[0], secondaryNames = new[] { "вулиця" },
                    landmarks = new LandmarkDef[0], parks = new ParkDef[0], districts = new DistrictDef[0] };
            }
            return JsonUtility.FromJson<MapData>(ta.text);
        }

        public LandmarkDef FindLandmark(string type)
        {
            foreach (var l in landmarks) if (l.type == type) return l;
            return null;
        }
    }
}
