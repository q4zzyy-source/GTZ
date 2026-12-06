using System.Collections.Generic;
using UnityEngine;

namespace GTZ
{
    /// <summary>
    /// Светофор на перекрёстке: рёбра делятся на две группы по оси (продольная/поперечная),
    /// группы получают зелёный по очереди. Головы светофоров стоят справа перед каждым въездом.
    /// </summary>
    public class TrafficLight : MonoBehaviour
    {
        public const float Green = 11f, Yellow = 3f;
        public const float StopDistance = 13f; // стоп-линия: столько метров до центра узла
        const float Cycle = 2f * (Green + Yellow);

        public RoadNode Node;
        readonly HashSet<RoadEdge> groupA = new HashSet<RoadEdge>();
        readonly List<Head> heads = new List<Head>();
        float offset, refresh;

        class Head { public RoadEdge Edge; public Renderer R, Y, G; }

        static Material redOn, redOff, yelOn, yelOff, grnOn, grnOff;

        /// <summary>0 — зелёный, 1 — жёлтый, 2 — красный для машин, въезжающих по ребру incoming.</summary>
        public int StateFor(RoadEdge incoming)
        {
            float t = Mathf.Repeat(Time.time + offset, Cycle);
            bool aPhase = t < Green + Yellow;
            float local = aPhase ? t : t - (Green + Yellow);
            int st = local < Green ? 0 : 1;
            bool inA = groupA.Contains(incoming);
            return inA == aPhase ? st : 2;
        }

        public static void BuildAll(RoadGraph graph, Transform parent)
        {
            if (redOn == null)
            {
                redOn = Mats.Get(new Color(1f, 0.1f, 0.05f), 0.6f, 0f, null, 3f);
                yelOn = Mats.Get(new Color(1f, 0.75f, 0.05f), 0.6f, 0f, null, 3f);
                grnOn = Mats.Get(new Color(0.1f, 1f, 0.35f), 0.6f, 0f, null, 3f);
                redOff = Mats.Get(new Color(0.25f, 0.05f, 0.05f), 0.6f);
                yelOff = Mats.Get(new Color(0.25f, 0.2f, 0.05f), 0.6f);
                grnOff = Mats.Get(new Color(0.05f, 0.22f, 0.08f), 0.6f);
            }
            var root = new GameObject("TrafficLights").transform;
            root.SetParent(parent);
            int seed = 0;
            foreach (var node in graph.Nodes)
            {
                if (node.Edges.Count < 3) continue;
                bool hasMain = false;
                foreach (var e in node.Edges) if (e.IsMain) hasMain = true;
                if (!hasMain) continue;
                bool shortEdge = false;
                foreach (var e in node.Edges) if (e.Length < StopDistance * 2f + 4f) shortEdge = true;
                if (shortEdge) continue;

                var go = new GameObject("TrafficLight_" + node.Id);
                go.transform.SetParent(root);
                go.transform.position = node.Pos3;
                var tl = go.AddComponent<TrafficLight>();
                tl.Node = node;
                tl.offset = (seed++ * 7.3f) % Cycle;
                node.Light = tl;

                Vector2 d0 = node.Edges[0].DirFrom(node);
                float a0 = Mathf.Atan2(d0.y, d0.x) * Mathf.Rad2Deg;
                bool anyB = false;
                foreach (var e in node.Edges)
                {
                    Vector2 d = e.DirFrom(node);
                    float a = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                    float diff = Mathf.Abs(Mathf.DeltaAngle(a, a0)) % 180f;
                    if (diff > 90f) diff = 180f - diff;
                    if (diff < 45f) tl.groupA.Add(e); else anyB = true;
                    tl.BuildHead(e);
                }
                if (!anyB) { node.Light = null; Destroy(go); }
            }
        }

        void BuildHead(RoadEdge e)
        {
            Vector2 dOut = e.DirFrom(Node);       // от перекрёстка к машине
            Vector2 drive = -dOut;                // направление движения машины к перекрёстку
            Vector2 right = new Vector2(drive.y, -drive.x);
            Vector2 pos = Node.Pos + dOut * (StopDistance - 1f) + right * (e.HalfWidth + 1.4f);

            var h = new GameObject("Head").transform;
            h.SetParent(transform, false);
            h.position = pos.X0Z(0);
            h.rotation = Quaternion.LookRotation(dOut.X0Z());
            var pole = Mats.Get(new Color(0.2f, 0.21f, 0.22f), 0.4f, 0.5f);
            Compat.Prim(PrimitiveType.Cylinder, h, new Vector3(0, 1.8f, 0), new Vector3(0.16f, 1.8f, 0.16f), pole, true);
            Compat.Prim(PrimitiveType.Cube, h, new Vector3(0, 4.1f, 0), new Vector3(0.45f, 1.3f, 0.3f), pole);
            var head = new Head { Edge = e };
            head.R = Compat.Prim(PrimitiveType.Sphere, h, new Vector3(0, 4.5f, 0.16f), Vector3.one * 0.3f, redOff).GetComponent<Renderer>();
            head.Y = Compat.Prim(PrimitiveType.Sphere, h, new Vector3(0, 4.1f, 0.16f), Vector3.one * 0.3f, yelOff).GetComponent<Renderer>();
            head.G = Compat.Prim(PrimitiveType.Sphere, h, new Vector3(0, 3.7f, 0.16f), Vector3.one * 0.3f, grnOff).GetComponent<Renderer>();
            heads.Add(head);
        }

        void Update()
        {
            refresh -= Time.deltaTime;
            if (refresh > 0f) return;
            refresh = 0.25f;
            var cam = Camera.main;
            if (cam != null && (cam.transform.position - transform.position).sqrMagnitude > 250f * 250f) return;
            foreach (var h in heads)
            {
                int st = StateFor(h.Edge);
                h.R.sharedMaterial = st == 2 ? redOn : redOff;
                h.Y.sharedMaterial = st == 1 ? yelOn : yelOff;
                h.G.sharedMaterial = st == 0 ? grnOn : grnOff;
            }
        }
    }
}
