"""Generate the app and tray icons. Requires Pillow (python3 -m pip install Pillow)."""
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "src/InternetMonitor.Windows/Assets"
PREVIEW = ROOT / "docs/images"
ASSETS.mkdir(parents=True, exist_ok=True)
PREVIEW.mkdir(parents=True, exist_ok=True)

NAVY = "#172B4D"
BORDER = "#405679"
BARS = [(15, 39, 22, 50), (28, 30, 35, 50), (41, 18, 48, 50)]
DOT = (15, 18, 23, 26)
VARIANTS = {
    "app": ("#FFFFFF", "#60A5FA"),
    "tray-good": ("#22C55E", "#22C55E"),
    "tray-slow": ("#F59E0B", "#F59E0B"),
    "tray-offline": ("#EF4444", "#EF4444"),
    "tray-checking": ("#94A3B8", "#94A3B8"),
}
SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]

for name, (foreground, dot_color) in VARIANTS.items():
    # Draw the same 64-unit geometry as the SVG at high resolution.
    scale = 16
    image = Image.new("RGBA", (64 * scale, 64 * scale))
    draw = ImageDraw.Draw(image)

    def box(bounds):
        return tuple(round(v * scale) for v in bounds)

    draw.rounded_rectangle(box((2, 2, 62, 62)), radius=14 * scale,
                           fill=NAVY, outline=BORDER, width=2 * scale)
    for bounds in BARS:
        draw.rounded_rectangle(box(bounds), radius=2 * scale, fill=foreground)
    draw.ellipse(box(DOT), fill=dot_color)

    svg = [
        '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64">',
        f'<rect x="2" y="2" width="60" height="60" rx="14" fill="{NAVY}" stroke="{BORDER}" stroke-width="2"/>',
    ]
    for x1, y1, x2, y2 in BARS:
        svg.append(f'<rect x="{x1}" y="{y1}" width="{x2-x1}" height="{y2-y1}" rx="2" fill="{foreground}"/>')
    svg.append(f'<circle cx="19" cy="22" r="4" fill="{dot_color}"/>')
    svg.append('</svg>')
    (ASSETS / f"{name}.svg").write_text("\n".join(svg) + "\n", encoding="utf-8")

    master = image.resize((256, 256), Image.Resampling.LANCZOS)
    master.save(ASSETS / f"{name}.ico", sizes=[(s, s) for s in SIZES])
    if name == "app":
        master.save(PREVIEW / "internet-monitor-icon.png")
