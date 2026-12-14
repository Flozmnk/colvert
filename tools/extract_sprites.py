"""Découpe la planche de sprites de Colvert en PNG transparents.

Usage : python3 tools/extract_sprites.py <planche.jpg> <dossier_sortie>

La planche (1344x615) est sur fond de papier quadrillé crème, avec des légendes
sous chaque pose. Les cases sont mesurées une fois pour toutes ci-dessous.
Produit aussi skin.json et colvert.ico (dans le dossier parent de skins/).
"""
import json
import sys
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

# (nom de fichier, clé Pose, x0, y0, x1, y1) — coordonnées dans la planche 1344x615
CELLS = [
    ("front", "Front", 181, 0, 307, 181),
    ("profile", "Profile", 447, 0, 596, 181),
    ("back", "Back", 746, 0, 872, 181),
    ("three_quarter", "ThreeQuarter", 1029, 0, 1159, 181),
    ("joy", "Joy", 68, 249, 228, 404),
    ("angry", "Angry", 284, 249, 429, 404),
    ("love", "Love", 486, 249, 644, 404),
    ("sad", "Sad", 712, 249, 846, 404),
    ("surprised", "Surprised", 920, 249, 1059, 404),
    ("laugh", "Laugh", 1117, 249, 1275, 404),
    ("walk", "Walk", 313, 465, 410, 581),
    ("wave", "Wave", 523, 465, 624, 581),
    ("sleep", "Sleep", 736, 465, 841, 581),
    ("think", "Think", 948, 465, 1054, 581),
]

COLOR_TOL = 40.0       # distance RGB max au papier
GRID_SAT_MAX = 0.13    # lignes du quadrillage : peu saturées…
GRID_VAL_MIN = 0.66    # …et claires
MIN_COMPONENT = 40     # px : on garde les petites emotes détachées au-dessus

# Les trois rangées de la planche ne sont pas dessinées à la même taille. Mesure de la
# largeur de tête (sans emote) : rangée 1 ≈ 106 px, rangée 2 ≈ 86 px, rangée 3 ≈ 62 px.
# « scale » ramène chaque pose à la taille de la rangée 1 (référence = front).
ROW_SCALE = {0: 1.0, 249: round(106 / 86, 3), 465: round(106 / 62, 3)}


def background_mask(cell: np.ndarray, paper: np.ndarray) -> np.ndarray:
    """Pixels « papier ou quadrillage » connectés aux bords de la case."""
    rgb = cell.astype(np.float32)
    dist = np.sqrt(((rgb - paper) ** 2).sum(axis=2))
    mx = rgb.max(axis=2)
    mn = rgb.min(axis=2)
    sat = (mx - mn) / np.maximum(mx, 1)
    val = mx / 255.0
    candidate = (dist < COLOR_TOL) | ((sat < GRID_SAT_MAX) & (val > GRID_VAL_MIN) & (dist < 75))

    h, w = candidate.shape
    bg = np.zeros_like(candidate)
    q = deque()
    for x in range(w):
        for y in (0, h - 1):
            if candidate[y, x] and not bg[y, x]:
                bg[y, x] = True
                q.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if candidate[y, x] and not bg[y, x]:
                bg[y, x] = True
                q.append((y, x))
    while q:
        y, x = q.popleft()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = y + dy, x + dx
            if 0 <= ny < h and 0 <= nx < w and candidate[ny, nx] and not bg[ny, nx]:
                bg[ny, nx] = True
                q.append((ny, nx))
    return bg


def drop_small_components(fg: np.ndarray) -> np.ndarray:
    h, w = fg.shape
    seen = np.zeros_like(fg)
    keep = np.zeros_like(fg)
    for sy in range(h):
        for sx in range(w):
            if fg[sy, sx] and not seen[sy, sx]:
                comp = []
                q = deque([(sy, sx)])
                seen[sy, sx] = True
                while q:
                    y, x = q.popleft()
                    comp.append((y, x))
                    for dy in (-1, 0, 1):
                        for dx in (-1, 0, 1):
                            ny, nx = y + dy, x + dx
                            if 0 <= ny < h and 0 <= nx < w and fg[ny, nx] and not seen[ny, nx]:
                                seen[ny, nx] = True
                                q.append((ny, nx))
                if len(comp) >= MIN_COMPONENT:
                    for y, x in comp:
                        keep[y, x] = True
    return keep


def extract(sheet: Image.Image, box, paper) -> Image.Image:
    x0, y0, x1, y1 = box
    cell = np.asarray(sheet.crop((x0, y0, x1, y1)).convert("RGB"))
    fg = ~background_mask(cell, paper)
    eroded = Image.fromarray((fg * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(3))  # retire le liseré crème
    fg = drop_small_components(np.asarray(eroded) > 127)    # après érosion : plus de poussières isolées

    alpha = Image.fromarray((fg * 255).astype(np.uint8))
    alpha = alpha.filter(ImageFilter.GaussianBlur(0.8))      # contour adouci

    rgba = Image.fromarray(cell).convert("RGBA")
    rgba.putalpha(alpha)
    bbox = rgba.getchannel("A").point(lambda a: 255 if a > 8 else 0).getbbox()
    rgba = rgba.crop(bbox)
    pad = 4
    out = Image.new("RGBA", (rgba.width + 2 * pad, rgba.height + 2 * pad), (0, 0, 0, 0))
    out.paste(rgba, (pad, pad))
    return out


def foot_y(img: Image.Image) -> float:
    a = np.asarray(img.getchannel("A"))
    rows = np.where(a.max(axis=1) > 128)[0]
    return round(float(rows[-1] + 1) / img.height, 3)


def main(sheet_path: str, out_dir: str) -> None:
    sheet = Image.open(sheet_path).convert("RGB")
    arr = np.asarray(sheet).astype(np.float32)
    border = np.concatenate([arr[:3].reshape(-1, 3), arr[-3:].reshape(-1, 3),
                             arr[:, :3].reshape(-1, 3), arr[:, -3:].reshape(-1, 3)])
    paper = np.median(border, axis=0)

    out = Path(out_dir)
    out.mkdir(parents=True, exist_ok=True)
    poses = {}
    for fname, pose, *box in CELLS:
        img = extract(sheet, box, paper)
        img.save(out / f"{fname}.png")
        poses[pose] = {"frames": [f"{fname}.png"], "footY": foot_y(img), "scale": ROW_SCALE[box[1]]}

    reference = Image.open(out / "front.png").height
    skin = {"name": out.name, "profileFaces": "left", "referenceHeight": reference, "poses": poses}
    (out / "skin.json").write_text(json.dumps(skin, indent=2, ensure_ascii=False), encoding="utf-8")

    # Icône : la tête de la vue de face, dans un carré transparent.
    front = Image.open(out / "front.png")
    head = front.crop((0, 0, front.width, int(front.height * 0.62)))
    side = max(head.size)
    square = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    square.paste(head, ((side - head.width) // 2, (side - head.height) // 2))
    square.save(out.parent.parent / "colvert.ico", sizes=[(16, 16), (32, 32), (48, 48), (256, 256)])
    print(f"{len(CELLS)} sprites -> {out}")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
