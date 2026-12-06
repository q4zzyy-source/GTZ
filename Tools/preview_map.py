"""Рисует SVG-превью карты Житомира из Assets/Resources/zhytomyr_map.json (без сторонних библиотек)."""
import json, sys, os
src = os.path.join(os.path.dirname(__file__), "..", "Assets", "Resources", "zhytomyr_map.json")
out = sys.argv[1] if len(sys.argv) > 1 else "map_preview.svg"
m = json.load(open(src, encoding="utf-8"))
S = 1200
def P(x, z): return (x + S, S - z)
def poly(pts): return " ".join("%.0f,%.0f" % P(pts[i], pts[i+1]) for i in range(0, len(pts), 2))
o = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 %d %d" width="1000" height="1000" style="background:#6a8a55">' % (2*S, 2*S)]
o.append('<circle cx="%d" cy="%d" r="%d" fill="#7f9a6a"/>' % (S, S, m["radius"]))
for p in m["parks"]:
    x, y = P(p["x"] - p["w"]/2, p["z"] + p["d"]/2)
    o.append('<rect x="%.0f" y="%.0f" width="%d" height="%d" fill="%s"/>' % (x, y, p["w"], p["d"], "#2f5a2a" if p["forest"] else "#4c8a3c"))
o.append('<polyline points="%s" fill="none" stroke="#3a7fb0" stroke-width="%d"/>' % (poly(m["river"]), m["riverWidth"]))
for r in m["roads"]:
    col = "#d9c27a" if r["kind"] == "pedestrian" else "#333"
    o.append('<polyline points="%s" fill="none" stroke="%s" stroke-width="%d" stroke-linejoin="round"/>' % (poly(r["pts"]), col, r["width"]))
    x, y = P(r["pts"][2], r["pts"][3])
    o.append('<text x="%.0f" y="%.0f" font-size="22" fill="#fff">%s</text>' % (x, y - 12, r["name"]))
for l in m["landmarks"]:
    x, y = P(l["x"] - l["w"]/2, l["z"] + l["d"]/2)
    o.append('<rect x="%.0f" y="%.0f" width="%d" height="%d" fill="#e0508a" fill-opacity="0.8"/>' % (x, y, l["w"], l["d"]))
    o.append('<text x="%.0f" y="%.0f" font-size="18" fill="#ffd">%s</text>' % (x, y - 4, l["name"]))
for d in m["districts"]:
    x, y = P(d["x"], d["z"])
    o.append('<text x="%.0f" y="%.0f" font-size="40" fill="#fff" fill-opacity="0.6" text-anchor="middle">%s</text>' % (x, y, d["name"]))
o.append("</svg>")
open(out, "w", encoding="utf-8").write("\n".join(o))
print("written", out)
