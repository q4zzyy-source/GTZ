"""
Импорт реального Житомира из OpenStreetMap в Assets/Resources/zhytomyr_map.json.

Данные карты: (c) участники OpenStreetMap, лицензия ODbL (https://www.openstreetmap.org/copyright).

Использование:
    python Tools/osm_import.py data.json places.json Assets/Resources/zhytomyr_map.json [odesa|zhytomyr]

data.json / places.json — ответы Overpass API (запросы см. в README, раздел «Карта»); для Одессы
places можно не качать отдельно — передайте тот же data.json (узлы place уже в нём).
Координаты игры: x — восток, z — север, метры от центра города (см. CITIES).
Море строится из линий natural=coastline: растр 2 м + заливка от восточного края.
"""
import json
import math
import sys

LAT0, LON0 = 50.2547, 28.6587
HALF = 2000.0          # квадрат 4 x 4 км
KX = 111320.0 * math.cos(math.radians(LAT0))
KZ = 110574.0
OLD_RADIUS = 800.0     # радиус «старого центра» (тип застройки 0)


def set_city(lat0, lon0, half):
    global LAT0, LON0, HALF, KX
    LAT0, LON0, HALF = lat0, lon0, half
    KX = 111320.0 * math.cos(math.radians(LAT0))


def proj(lat, lon):
    return ((lon - LON0) * KX, (lat - LAT0) * KZ)


def r1(v):
    return round(v, 1)


# ------------------------------------------------------------------ geometry helpers

def rdp(pts, eps):
    if len(pts) < 3:
        return pts
    a, b = pts[0], pts[-1]
    dx, dz = b[0] - a[0], b[1] - a[1]
    L = math.hypot(dx, dz)
    best, idx = -1.0, 0
    for i in range(1, len(pts) - 1):
        p = pts[i]
        if L < 1e-9:
            d = math.hypot(p[0] - a[0], p[1] - a[1])
        else:
            d = abs(dx * (a[1] - p[1]) - dz * (a[0] - p[0])) / L
        if d > best:
            best, idx = d, i
    if best > eps:
        return rdp(pts[:idx + 1], eps)[:-1] + rdp(pts[idx:], eps)
    return [a, b]


def area2(poly):
    s = 0.0
    for i in range(len(poly)):
        x0, z0 = poly[i]
        x1, z1 = poly[(i + 1) % len(poly)]
        s += x0 * z1 - x1 * z0
    return s  # >0 — против часовой (CCW)


def clip_poly(poly, h):
    """Sutherland–Hodgman по квадрату [-h, h]."""
    def clip(pts, inside, inter):
        out = []
        n = len(pts)
        for i in range(n):
            cur, prev = pts[i], pts[i - 1]
            ci, pi = inside(cur), inside(prev)
            if ci:
                if not pi:
                    out.append(inter(prev, cur))
                out.append(cur)
            elif pi:
                out.append(inter(prev, cur))
        return out

    def ix(a, b, x):
        t = (x - a[0]) / (b[0] - a[0])
        return (x, a[1] + (b[1] - a[1]) * t)

    def iz(a, b, z):
        t = (z - a[1]) / (b[1] - a[1])
        return (a[0] + (b[0] - a[0]) * t, z)

    p = clip(poly, lambda q: q[0] <= h, lambda a, b: ix(a, b, h))
    if p: p = clip(p, lambda q: q[0] >= -h, lambda a, b: ix(a, b, -h))
    if p: p = clip(p, lambda q: q[1] <= h, lambda a, b: iz(a, b, h))
    if p: p = clip(p, lambda q: q[1] >= -h, lambda a, b: iz(a, b, -h))
    return p


def clip_line(pts, h):
    """Режет полилинию по квадрату, возвращает список кусков."""
    def inside(p):
        return -h <= p[0] <= h and -h <= p[1] <= h

    def cross(a, b):
        # точка пересечения отрезка a(внутри)–b(снаружи) с границей
        lo, hi = 0.0, 1.0
        for _ in range(30):
            m = (lo + hi) / 2
            q = (a[0] + (b[0] - a[0]) * m, a[1] + (b[1] - a[1]) * m)
            if inside(q):
                lo = m
            else:
                hi = m
        return (a[0] + (b[0] - a[0]) * lo, a[1] + (b[1] - a[1]) * lo)

    runs, cur = [], []
    for i, p in enumerate(pts):
        if inside(p):
            if not cur and i > 0:
                cur.append(cross(p, pts[i - 1]))
            cur.append(p)
        else:
            if cur:
                cur.append(cross(pts[i - 1], p))
                runs.append(cur)
                cur = []
    if cur:
        runs.append(cur)
    return [r for r in runs if len(r) >= 2]


def point_in_tri(p, a, b, c):
    def s(p1, p2, p3):
        return (p1[0] - p3[0]) * (p2[1] - p3[1]) - (p2[0] - p3[0]) * (p1[1] - p3[1])
    d1, d2, d3 = s(p, a, b), s(p, b, c), s(p, c, a)
    neg = d1 < 0 or d2 < 0 or d3 < 0
    pos = d1 > 0 or d2 > 0 or d3 > 0
    return not (neg and pos)


def triangulate(poly):
    """Ear clipping; poly — CCW без повторов. Возвращает индексы треугольников (CCW)."""
    n = len(poly)
    if n < 3:
        return []
    idx = list(range(n))
    tris = []
    guard = 0
    while len(idx) > 3 and guard < n * n:
        guard += 1
        m = len(idx)
        ear = False
        for k in range(m):
            i0, i1, i2 = idx[k - 1], idx[k], idx[(k + 1) % m]
            a, b, c = poly[i0], poly[i1], poly[i2]
            cr = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
            if cr <= 1e-9:
                continue
            ok = True
            for j in idx:
                if j in (i0, i1, i2):
                    continue
                if point_in_tri(poly[j], a, b, c):
                    ok = False
                    break
            if ok:
                tris += [i0, i1, i2]
                del idx[k]
                ear = True
                break
        if not ear:
            # вырожденный полигон — веер, чтобы не зависнуть
            for k in range(1, len(idx) - 1):
                tris += [idx[0], idx[k], idx[k + 1]]
            return tris
    if len(idx) == 3:
        tris += idx
    return tris


def clean_ring(pts):
    out = []
    for p in pts:
        if not out or math.hypot(p[0] - out[-1][0], p[1] - out[-1][1]) > 0.05:
            out.append(p)
    if len(out) > 1 and math.hypot(out[0][0] - out[-1][0], out[0][1] - out[-1][1]) < 0.05:
        out.pop()
    return out


def prep_poly(pts, eps):
    pts = clean_ring(pts)
    if len(pts) < 3:
        return None
    closed = pts + [pts[0]]
    pts = rdp(closed, eps)[:-1]
    if len(pts) < 3:
        return None
    if area2(pts) < 0:
        pts.reverse()
    return pts


def flat(pts):
    out = []
    for x, z in pts:
        out += [r1(x), r1(z)]
    return out


def stitch(ways):
    """Склеивает куски внешнего контура мультиполигона в кольца."""
    segs = [list(w) for w in ways if len(w) >= 2]
    rings = []
    while segs:
        ring = segs.pop(0)
        changed = True
        while changed and ring[0] != ring[-1]:
            changed = False
            for i, s in enumerate(segs):
                if s[0] == ring[-1]:
                    ring += s[1:]
                elif s[-1] == ring[-1]:
                    ring += s[::-1][1:]
                elif s[-1] == ring[0]:
                    ring = s[:-1] + ring
                elif s[0] == ring[0]:
                    ring = s[::-1][:-1] + ring
                else:
                    continue
                segs.pop(i)
                changed = True
                break
        rings.append(ring)
    return rings


# ------------------------------------------------------------------ sea from coastline

def build_sea(coast_lines, hg, cell=2.0, extend=0.0):
    """Растеризует береговую линию, заливает море от восточного края, режет на полосы-трапеции."""
    n = int(math.ceil(2 * hg / cell))
    wall = bytearray(n * n)

    def cidx(x, z):
        return int((x + hg) / cell), int((z + hg) / cell)

    for line in coast_lines:
        for i in range(len(line) - 1):
            (x0, z0), (x1, z1) = line[i], line[i + 1]
            steps = int(max(abs(x1 - x0), abs(z1 - z0)) / (cell * 0.5)) + 1
            prev = None
            for k in range(steps + 1):
                t = k / steps
                cx, cz = cidx(x0 + (x1 - x0) * t, z0 + (z1 - z0) * t)
                cells = [(cx, cz)]
                # диагональный шаг — добавляем соседнюю клетку, иначе заливка «просочится» по углу
                if prev and prev[0] != cx and prev[1] != cz:
                    cells.append((cx, prev[1]))
                prev = (cx, cz)
                for ax, az in cells:
                    if 0 <= ax < n and 0 <= az < n:
                        wall[az * n + ax] = 1
    sea = bytearray(n * n)
    stack = [cz * n + (n - 1) for cz in range(n) if not wall[cz * n + n - 1]]
    while stack:
        i = stack.pop()
        if sea[i] or wall[i]:
            continue
        sea[i] = 1
        x, z = i % n, i // n
        if x > 0: stack.append(i - 1)
        if x < n - 1: stack.append(i + 1)
        if z > 0: stack.append(i - n)
        if z < n - 1: stack.append(i + n)
    # береговые клетки тоже вода (иначе щель по линии)
    for i in range(n * n):
        if wall[i]:
            x, z = i % n, i // n
            if (x > 0 and sea[i - 1]) or (x < n - 1 and sea[i + 1]):
                sea[i] = 2
    frac = sum(1 for v in sea if v) / float(n * n)
    print('sea fraction %.2f' % frac)
    if frac > 0.8:
        print('WARNING: море залило почти всё — береговая линия неполная')

    rows = []
    for z in range(n):
        runs, x = [], 0
        row = sea[z * n:(z + 1) * n]
        while x < n:
            if row[x]:
                x0 = x
                while x < n and row[x]:
                    x += 1
                runs.append((x0, x))
            else:
                x += 1
        rows.append(runs)

    def wx(c): return -hg + c * cell + (extend if c >= n else 0.0)  # у восточного края море тянем за границу
    out = []
    for z in range(n):
        runs = rows[z]
        nxt = rows[z + 1] if z + 1 < n else []
        zc, zn = -hg + (z + 0.5) * cell, -hg + (z + 1.5) * cell
        matched = len(runs) == len(nxt) and all(a[0] < b[1] and b[0] < a[1] for a, b in zip(runs, nxt))
        for k, (a0, a1) in enumerate(runs):
            if matched:
                b0, b1 = nxt[k]
                quad = [(wx(a0), zc), (wx(a1), zc), (wx(b1), zn), (wx(b0), zn)]
            else:
                quad = [(wx(a0), zc - cell * 0.5), (wx(a1), zc - cell * 0.5), (wx(a1), zc + cell * 0.5), (wx(a0), zc + cell * 0.5)]
            out.append(quad)
    # склеиваем подряд идущие прямоугольники/трапеции одной ширины по вертикали в длинные полосы
    merged = []
    for q in out:
        if merged:
            m = merged[-1]
            if abs(m[3][1] - q[0][1]) < 1e-6 and abs(m[3][0] - q[0][0]) < 1e-6 and abs(m[2][0] - q[1][0]) < 1e-6 \
                    and abs(q[0][0] - q[3][0]) < 1e-6 and abs(q[1][0] - q[2][0]) < 1e-6 \
                    and abs(m[0][0] - m[3][0]) < 1e-6 and abs(m[1][0] - m[2][0]) < 1e-6:
                merged[-1] = [m[0], m[1], q[2], q[3]]
                continue
        merged.append(q)
    res = []
    for q in merged:
        res.append({'type': 'sea', 'pts': flat(q), 'tris': [0, 1, 2, 0, 2, 3]})
    return res


# ------------------------------------------------------------------ main

ROAD_KIND = {
    'motorway': ('main', 18), 'trunk': ('main', 17), 'primary': ('main', 16), 'secondary': ('main', 14),
    'tertiary': ('street', 12), 'unclassified': ('street', 9), 'residential': ('street', 9),
    'living_street': ('street', 7), 'pedestrian': ('pedestrian', 7),
}

ODESA_LANDMARKS = [
    ('Міський сад', 'plaza', 46.48453, 30.73972, 60, 60),
    ('Спасо-Преображенський собор', 'cathedral', 46.48376, 30.73318, 34, 34),
    ('Оперний театр', 'theatre', 46.48544, 30.74125, 40, 34),
    ('Потьомкінські сходи', 'stairs', 46.48870, 30.74200, 30, 70),
    ('Привоз', 'market', 46.46800, 30.73250, 60, 40),
    ('Одеса-Головна', 'station', 46.46672, 30.74060, 120, 44),
    ('Стадіон «Динамо»', 'stadium', 46.46223, 30.75697, 100, 80),
    ('Приморське відділення поліції', 'police', 46.48291, 30.73704, 30, 22),
    ('Лікарня', 'hospital', 46.47142, 30.73845, 40, 22),
    ('ЦУМ', 'mall', 46.47070, 30.74038, 56, 40),
]

CITIES = {
    # центр, половина стороны квадрата, радиус старого центра
    'zhytomyr': (50.2547, 28.6587, 2000.0, 800.0),
    'odesa': (46.4680, 30.7480, 2800.0, 1900.0),
}

LANDMARKS = [
    # name, type, lat, lon, w, d
    ('Соборний майдан', 'plaza', None, None, 70, 70),
    ('Спасо-Преображенський собор', 'cathedral', 50.25749, 28.65749, 30, 30),
    ('Музей космонавтики ім. С. П. Корольова', 'museum', 50.25295, 28.67763, 30, 50),
    ('Житній ринок', 'market', 50.25665, 28.67527, 50, 34),
    ('Драмтеатр ім. І. Кочерги', 'theatre', 50.25362, 28.65938, 36, 28),
    ('Стадіон «Полісся»', 'stadium', 50.24622, 28.66900, 100, 80),
    ('Відділ поліції', 'police', 50.26566, 28.65163, 32, 22),
    ('Поліклініка', 'hospital', 50.25227, 28.67565, 40, 22),
    ('ЦУМ', 'mall', 50.25828, 28.66864, 60, 40),
    ('Замкова гора', 'hill', 50.25300, 28.65250, 50, 36),
]


def main(src, places_src, dst, city='zhytomyr'):
    global OLD_RADIUS
    lat0, lon0, half, oldr = CITIES[city]
    set_city(lat0, lon0, half)
    OLD_RADIUS = oldr
    landmarks = ODESA_LANDMARKS if city == 'odesa' else LANDMARKS
    d = json.load(open(src, encoding='utf-8'))
    places = json.load(open(places_src, encoding='utf-8'))
    H = HALF

    roads, water, areas, wlines, buildings = [], [], [], [], []
    coast = []
    plaza_pts = []

    def geom(e):
        return [proj(g['lat'], g['lon']) for g in e.get('geometry', []) if g]

    # ---- landmarks first (их площадки вычищаются от зданий OSM)
    for e in d['elements']:
        t = e.get('tags', {})
        if t.get('name') == 'Соборний майдан' and 'geometry' in e:
            plaza_pts += geom(e)
    lms = []
    for name, typ, lat, lon, w, dd in landmarks:
        if lat is None:
            if not plaza_pts:
                continue
            x = sum(p[0] for p in plaza_pts) / len(plaza_pts)
            z = sum(p[1] for p in plaza_pts) / len(plaza_pts)
        else:
            x, z = proj(lat, lon)
        lms.append({'name': name, 'type': typ, 'x': r1(x), 'z': r1(z), 'w': w, 'd': dd})

    def in_landmark(x, z, m=4):
        for l in lms:
            if l['type'] == 'plaza':
                continue
            if abs(x - l['x']) < l['w'] / 2 + m and abs(z - l['z']) < l['d'] / 2 + m:
                return True
        return False

    for e in d['elements']:
        t = e.get('tags', {})
        typ = e['type']
        if typ == 'way' and 'highway' in t and t['highway'] in ROAD_KIND:
            if t.get('area') == 'yes':
                continue
            kind, width = ROAD_KIND[t['highway']]
            lanes = t.get('lanes')
            if lanes and lanes.isdigit() and kind == 'main':
                width = max(width, min(24, int(lanes) * 3.5 + 3))
            pts = rdp(geom(e), 0.8)
            for run in clip_line(pts, H):
                if sum(math.hypot(run[i + 1][0] - run[i][0], run[i + 1][1] - run[i][1]) for i in range(len(run) - 1)) < 4:
                    continue
                roads.append({'name': t.get('name', ''), 'kind': kind, 'width': width, 'pts': flat(run)})
        elif typ == 'way' and 'building' in t:
            pts = prep_poly(geom(e), 0.25)
            if not pts:
                continue
            a = area2(pts) / 2
            if a < 12:
                continue
            cx = sum(p[0] for p in pts) / len(pts)
            cz = sum(p[1] for p in pts) / len(pts)
            if abs(cx) > H - 5 or abs(cz) > H - 5 or in_landmark(cx, cz):
                continue
            b = t.get('building')
            lv = t.get('building:levels', '')
            try:
                levels = int(float(lv.split(';')[0])) if lv else 0
            except ValueError:
                levels = 0
            hgt = 0.0
            try:
                hgt = float(t.get('height', '0').replace('m', '').strip() or 0)
            except ValueError:
                hgt = 0.0
            dist = math.hypot(cx, cz)
            # грубый, но детерминированный «рандом»
            hsh = (int(abs(cx) * 13 + abs(cz) * 7)) % 100
            if levels <= 0 and hgt <= 0:
                if b in ('garage', 'garages', 'shed', 'roof', 'kiosk', 'service', 'hut'):
                    levels = 1
                elif b in ('house', 'detached', 'semidetached_house', 'bungalow') or (a < 140 and dist > 700):
                    levels = 1 if hsh < 60 else 2
                elif b == 'apartments':
                    levels = 9 if a > 700 else 5
                elif a < 120:
                    levels = 1 + hsh % 2
                elif a < 450:
                    levels = 2 + hsh % 3
                else:
                    levels = 3 + hsh % 3 if dist < OLD_RADIUS + 100 else 5
            if hgt <= 0:
                hgt = levels * (3.4 if dist < OLD_RADIUS and levels <= 5 else 3.0)
            if b in ('garage', 'garages', 'shed', 'kiosk'):
                hgt = min(hgt, 3.0)
            if levels >= 10 or hgt >= 30:
                kind = 2
            elif hgt <= 7.5 and a < 260:
                kind = 3
            elif dist < OLD_RADIUS and hgt <= 18:
                kind = 0
            else:
                kind = 1
            roof = 1 if kind == 3 and len(pts) <= 8 and b not in ('garage', 'garages', 'shed', 'kiosk') else 0
            buildings.append({'h': r1(hgt), 'kind': kind, 'roof': roof, 'pts': flat(pts), 'tris': triangulate(pts)})
        elif typ == 'way' and t.get('natural') == 'coastline':
            coast.append(geom(e))
        elif typ == 'way' and t.get('man_made') in ('pier', 'breakwater'):
            g = geom(e)
            closed = len(g) > 3 and math.hypot(g[0][0] - g[-1][0], g[0][1] - g[-1][1]) < 0.5
            if closed:
                pts = prep_poly(g, 0.4)
                if pts:
                    pts = clip_poly(pts, H + 60)
                    pts = prep_poly(pts, 0.3) if pts else None
                if pts and area2(pts) / 2 > 20:
                    areas.append({'type': 'pier', 'name': t.get('name', ''), 'pts': flat(pts), 'tris': triangulate(pts)})
            else:
                w = 6 if t['man_made'] == 'pier' else 8
                for run in clip_line(rdp(g, 0.8), H + 60):
                    roads.append({'name': t.get('name', 'Причал' if t['man_made'] == 'pier' else 'Хвилеріз'),
                                  'kind': 'pedestrian', 'width': w, 'pts': flat(run)})
        elif typ == 'way' and t.get('natural') in ('beach', 'sand'):
            pts = prep_poly(geom(e), 0.8)
            if pts:
                pts = clip_poly(pts, H + 60)
                pts = prep_poly(pts, 0.4) if pts else None
            if pts and area2(pts) / 2 > 40:
                areas.append({'type': 'beach', 'name': t.get('name', ''), 'pts': flat(pts), 'tris': triangulate(pts)})
        elif t.get('natural') == 'water' or (typ == 'relation' and t.get('natural') == 'water'):
            rings = []
            if typ == 'way':
                rings = [geom(e)]
            else:
                outers = [[proj(g['lat'], g['lon']) for g in m.get('geometry', []) if g]
                          for m in e.get('members', []) if m.get('role') == 'outer' and m.get('type') == 'way']
                rings = stitch(outers)
            for ring in rings:
                pts = prep_poly(ring, 1.5)
                if not pts:
                    continue
                pts = clip_poly(pts, H + 40)
                pts = prep_poly(pts, 0.5) if pts else None
                if not pts or area2(pts) / 2 < 30:
                    continue
                water.append({'type': 'water', 'pts': flat(pts), 'tris': triangulate(pts)})
        elif typ == 'way' and 'waterway' in t:
            w = 14 if t['waterway'] == 'river' else 4
            for run in clip_line(rdp(geom(e), 1.0), H + 40):
                wlines.append({'width': w, 'pts': flat(run)})
        elif typ == 'way' and (t.get('leisure') in ('park', 'garden', 'pitch', 'stadium')
                               or t.get('landuse') in ('forest', 'grass', 'meadow', 'recreation_ground', 'cemetery')
                               or t.get('natural') == 'wood'):
            if t.get('leisure') == 'stadium':
                continue
            if t.get('landuse') == 'forest' or t.get('natural') == 'wood':
                at = 'forest'
            elif t.get('leisure') in ('park', 'garden') or t.get('landuse') in ('recreation_ground', 'cemetery'):
                at = 'park'
            else:
                at = 'grass'
            pts = prep_poly(geom(e), 1.0)
            if not pts:
                continue
            pts = clip_poly(pts, H)
            pts = prep_poly(pts, 0.5) if pts else None
            if not pts:
                continue
            a = area2(pts) / 2
            if a < (150 if at == 'grass' else 60):
                continue
            areas.append({'type': at, 'name': t.get('name', ''), 'pts': flat(pts), 'tris': triangulate(pts)})

    if coast:
        sea = build_sea(coast, H - 2, extend=90)
        water += sea
        print('sea pieces', len(sea))

    districts = []
    for e in places['elements']:
        t = e.get('tags', {})
        if 'place' not in t or not t.get('name') or e.get('type') != 'node':
            continue
        x, z = proj(e['lat'], e['lon'])
        if abs(x) < H + 300 and abs(z) < H + 300:
            districts.append({'name': t['name'], 'x': r1(x), 'z': r1(z)})

    # спавн — ближайшая вершина дороги к площади
    sx, sz = 0.0, 0.0
    plaza = next((l for l in lms if l['type'] == 'plaza'), None)
    px, pz = (plaza['x'], plaza['z']) if plaza else (0.0, 0.0)
    best = 1e18
    for r in roads:
        if r['kind'] == 'pedestrian':
            continue
        p = r['pts']
        for i in range(0, len(p), 2):
            dd = (p[i] - px - 40) ** 2 + (p[i + 1] - pz) ** 2
            if dd < best:
                best, sx, sz = dd, p[i], p[i + 1]

    out = {
        'osm': True,
        'half': H,
        'radius': H * 1.45,
        'riverWidth': 0,
        'gridSpacing': 0,
        'river': [],
        'roads': roads,
        'secondaryNames': [],
        'landmarks': lms,
        'parks': [],
        'districts': districts,
        'spawnX': r1(sx), 'spawnZ': r1(sz),
        'water': water,
        'waterLines': wlines,
        'areas': areas,
        'buildings': buildings,
        'city': {'odesa': 'Одеса', 'zhytomyr': 'Житомир'}.get(city, city),
        'plate': {'odesa': 'BH', 'zhytomyr': 'AM'}.get(city, 'AA'),
        'seaside': city == 'odesa',
        'attribution': '(c) OpenStreetMap contributors, ODbL',
    }
    with open(dst, 'w', encoding='utf-8') as f:
        json.dump(out, f, ensure_ascii=False, separators=(',', ':'))
    print('roads', len(roads), 'buildings', len(buildings), 'water', len(water), 'wlines', len(wlines),
          'areas', len(areas), 'districts', len(districts), 'landmarks', len(lms), 'spawn', sx, sz)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4] if len(sys.argv) > 4 else 'zhytomyr')
