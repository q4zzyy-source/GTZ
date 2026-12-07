"""PNG-превью карты: python Tools/preview_osm.py map.png [map.json]"""
import json, sys
from PIL import Image, ImageDraw
d = json.load(open(sys.argv[2] if len(sys.argv) > 2 else 'Assets/Resources/zhytomyr_map.json', encoding='utf-8'))
H = d.get('half', 1000); S = 1400
img = Image.new('RGB', (S, S), (64, 84, 58)); g = ImageDraw.Draw(img)
def P(x, z): return ((x + H) / (2 * H) * S, (H - z) / (2 * H) * S)
def pts(a): return [P(a[i], a[i + 1]) for i in range(0, len(a), 2)]
def tris(o, col):
    p = pts(o['pts']); t = o['tris']
    for i in range(0, len(t), 3): g.polygon([p[t[i]], p[t[i + 1]], p[t[i + 2]]], fill=col)
for a in d.get('areas', []): tris(a, {'forest': (40, 80, 40), 'park': (80, 130, 70), 'grass': (90, 120, 75), 'beach': (225, 205, 150), 'pier': (150, 150, 150)}[a['type']])
for w in d.get('water', []): tris(w, (60, 110, 160))
for l in d.get('waterLines', []): g.line(pts(l['pts']), fill=(60, 110, 160), width=max(1, int(l['width'] / (2 * H) * S)))
for b in d.get('buildings', []): tris(b, (170, 165, 160) if b['kind'] != 3 else (190, 150, 120))
for r in d['roads']:
    g.line(pts(r['pts']), fill=(250, 210, 120) if r['kind'] == 'main' else (235, 235, 235), width=max(1, int(r['width'] / (2 * H) * S)))
for l in d['landmarks']:
    x, y = P(l['x'], l['z']); g.ellipse([x - 5, y - 5, x + 5, y + 5], fill=(255, 60, 60)); g.text((x + 6, y - 6), l['type'], fill=(255, 255, 255))
x, y = P(d['spawnX'], d['spawnZ']); g.ellipse([x - 6, y - 6, x + 6, y + 6], fill=(0, 255, 255))
img.save(sys.argv[1])
