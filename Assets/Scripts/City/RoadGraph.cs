using System.Collections.Generic;
using UnityEngine;

namespace GTZ
{
    public class RoadNode
    {
        public int Id;
        public Vector2 Pos;
        public readonly List<RoadEdge> Edges = new List<RoadEdge>();
        public TrafficLight Light;
        public Vector3 Pos3 { get { return Pos.X0Z(); } }
    }

    public class RoadEdge
    {
        public int Id;
        public RoadNode A, B;
        public RoadDef Road;
        public float HalfWidth, Length;

        public RoadNode Other(RoadNode n) { return n == A ? B : A; }
        public Vector2 DirFrom(RoadNode n) { return (Other(n).Pos - n.Pos) / Mathf.Max(Length, 0.001f); }
        public bool IsMain { get { return Road.kind != "street"; } }

        /// <summary>Смещение полосы вправо от оси (правостороннее движение).</summary>
        public float LaneOffset { get { return Road.kind == "street" ? 2.4f : Mathf.Min(HalfWidth * 0.45f, 4.5f); } }

        public Vector3 LanePoint(RoadNode from, float s)
        {
            Vector2 d = DirFrom(from);
            Vector2 r = new Vector2(d.y, -d.x);
            return (from.Pos + d * s + r * LaneOffset).X0Z();
        }

        public Vector3 SidewalkPoint(RoadNode from, float s, int side)
        {
            Vector2 d = DirFrom(from);
            Vector2 r = new Vector2(d.y, -d.x);
            return (from.Pos + d * s + r * side * (HalfWidth + 2.3f)).X0Z();
        }

        /// <summary>Расстояние вдоль ребра от узла from до проекции точки.</summary>
        public float Project(RoadNode from, Vector3 p)
        {
            return Vector2.Dot(p.XZ() - from.Pos, DirFrom(from));
        }
    }

    /// <summary>
    /// Граф дорог: узлы на перекрёстках (включая пересечения магистралей с сеткой улиц и Т-образные примыкания).
    /// Используется трафиком, пешеходами, светофорами и маршрутами полиции.
    /// </summary>
    public class RoadGraph
    {
        public readonly List<RoadNode> Nodes = new List<RoadNode>();
        public readonly List<RoadEdge> Edges = new List<RoadEdge>();
        readonly Dictionary<Vector2Int, List<RoadNode>> grid = new Dictionary<Vector2Int, List<RoadNode>>();
        const float Merge = 9f;
        const float Cell = 20f;

        RoadNode GetNode(Vector2 p)
        {
            var c = new Vector2Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell));
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    List<RoadNode> list;
                    if (!grid.TryGetValue(new Vector2Int(c.x + dx, c.y + dy), out list)) continue;
                    foreach (var n in list) if ((n.Pos - p).sqrMagnitude < Merge * Merge) return n;
                }
            var node = new RoadNode { Id = Nodes.Count, Pos = p };
            Nodes.Add(node);
            List<RoadNode> cellList;
            if (!grid.TryGetValue(c, out cellList)) { cellList = new List<RoadNode>(); grid[c] = cellList; }
            cellList.Add(node);
            return node;
        }

        void Connect(RoadNode a, RoadNode b, RoadSeg src)
        {
            if (a == b) return;
            foreach (var e in a.Edges) if (e.Other(a) == b) return;
            var edge = new RoadEdge { Id = Edges.Count, A = a, B = b, Road = src.Road, HalfWidth = src.HalfWidth, Length = Vector2.Distance(a.Pos, b.Pos) };
            if (edge.Length < 1f) return;
            Edges.Add(edge);
            a.Edges.Add(edge);
            b.Edges.Add(edge);
        }

        static Vector2Int EndKey(Vector2 p) { return new Vector2Int(Mathf.RoundToInt(p.x * 2f), Mathf.RoundToInt(p.y * 2f)); }

        static bool Intersect(Vector2 p, Vector2 p2, Vector2 q, Vector2 q2, out float t, out float u)
        {
            Vector2 r = p2 - p, s = q2 - q;
            float den = r.x * s.y - r.y * s.x;
            t = u = 0f;
            if (Mathf.Abs(den) < 1e-6f) return false;
            Vector2 qp = q - p;
            t = (qp.x * s.y - qp.y * s.x) / den;
            u = (qp.x * r.y - qp.y * r.x) / den;
            return t >= 0f && t <= 1f && u >= 0f && u <= 1f;
        }

        public static RoadGraph Build(List<RoadSeg> allSegs)
        {
            var g = new RoadGraph();
            var segs = new List<RoadSeg>();
            foreach (var s in allSegs) if (!s.Road.IsPedestrian) segs.Add(s);
            int n = segs.Count;
            var cuts = new List<float>[n];
            for (int i = 0; i < n; i++) cuts[i] = new List<float> { 0f, 1f };

            // Концы, общие для нескольких отрезков (вершины полилиний OSM), — не тупики: их не притягиваем.
            var endCount = new Dictionary<Vector2Int, int>();
            for (int i = 0; i < n; i++)
            {
                for (int end = 0; end < 2; end++)
                {
                    var k = EndKey(end == 0 ? segs[i].A : segs[i].B);
                    int c; endCount.TryGetValue(k, out c); endCount[k] = c + 1;
                }
            }

            // 1) Т-примыкания: конец одной улицы рядом с серединой другой — притягиваем к оси.
            for (int j = 0; j < n; j++)
            {
                for (int end = 0; end < 2; end++)
                {
                    Vector2 e = end == 0 ? segs[j].A : segs[j].B;
                    int shared; endCount.TryGetValue(EndKey(e), out shared);
                    if (shared > 1) continue;
                    for (int i = 0; i < n; i++)
                    {
                        if (i == j) continue;
                        var si = segs[i];
                        Vector2 ab = si.B - si.A;
                        float len2 = ab.sqrMagnitude;
                        if (len2 < 1f) continue;
                        float t = Vector2.Dot(e - si.A, ab) / len2;
                        if (t < 0.02f || t > 0.98f) continue;
                        Vector2 proj = si.A + ab * t;
                        if (Vector2.Distance(e, proj) > si.HalfWidth + 6f) continue;
                        cuts[i].Add(t);
                        var sj = segs[j];
                        if (end == 0) sj.A = proj; else sj.B = proj;
                        segs[j] = sj;
                        break;
                    }
                }
            }

            // 2) Пересечения отрезков.
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    float t, u;
                    if (Intersect(segs[i].A, segs[i].B, segs[j].A, segs[j].B, out t, out u))
                    {
                        if (t > 0.001f && t < 0.999f) cuts[i].Add(t);
                        if (u > 0.001f && u < 0.999f) cuts[j].Add(u);
                    }
                }

            // 3) Узлы и рёбра.
            for (int i = 0; i < n; i++)
            {
                var s = segs[i];
                cuts[i].Sort();
                RoadNode prev = null;
                foreach (float t in cuts[i])
                {
                    var node = g.GetNode(Vector2.Lerp(s.A, s.B, t));
                    if (prev != null) g.Connect(prev, node, s);
                    prev = node;
                }
            }
            return g;
        }

        public RoadNode NearestNode(Vector3 p)
        {
            RoadNode best = null;
            float bd = float.MaxValue;
            Vector2 q = p.XZ();
            foreach (var n in Nodes)
            {
                if (n.Edges.Count == 0) continue;
                float d = (n.Pos - q).sqrMagnitude;
                if (d < bd) { bd = d; best = n; }
            }
            return best;
        }

        public RoadEdge NearestEdge(Vector3 p, out RoadNode from, out float s)
        {
            RoadEdge best = null;
            float bd = float.MaxValue;
            Vector2 q = p.XZ();
            foreach (var e in Edges)
            {
                float d = Compat.DistPointSeg(q, e.A.Pos, e.B.Pos);
                if (d < bd) { bd = d; best = e; }
            }
            from = best != null ? best.A : null;
            s = best != null ? Mathf.Clamp(best.Project(best.A, p), 0f, best.Length) : 0f;
            return best;
        }

        /// <summary>A* по узлам. Возвращает список узлов от start до goal (или null).</summary>
        public List<RoadNode> FindPath(RoadNode start, RoadNode goal, int maxIter = 4000)
        {
            if (start == null || goal == null) return null;
            if (start == goal) return new List<RoadNode> { start };
            var gScore = new Dictionary<RoadNode, float>();
            var came = new Dictionary<RoadNode, RoadNode>();
            var open = new List<RoadNode> { start };
            var closed = new HashSet<RoadNode>();
            gScore[start] = 0f;
            int guard = 0;
            while (open.Count > 0 && guard++ < maxIter)
            {
                RoadNode cur = open[0];
                float bestF = float.MaxValue;
                foreach (var o in open)
                {
                    float f = gScore[o] + Vector2.Distance(o.Pos, goal.Pos);
                    if (f < bestF) { bestF = f; cur = o; }
                }
                if (cur == goal)
                {
                    var path = new List<RoadNode> { cur };
                    while (came.ContainsKey(cur)) { cur = came[cur]; path.Add(cur); }
                    path.Reverse();
                    return path;
                }
                open.Remove(cur);
                closed.Add(cur);
                foreach (var e in cur.Edges)
                {
                    var nb = e.Other(cur);
                    if (closed.Contains(nb)) continue;
                    float tentative = gScore[cur] + e.Length * (e.IsMain ? 0.85f : 1f);
                    float old;
                    if (!gScore.TryGetValue(nb, out old) || tentative < old)
                    {
                        gScore[nb] = tentative;
                        came[nb] = cur;
                        if (!open.Contains(nb)) open.Add(nb);
                    }
                }
            }
            return null;
        }
    }
}
