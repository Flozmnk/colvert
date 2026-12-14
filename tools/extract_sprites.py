"""Découpe la planche de sprites de Colvert en PNG transparents.

Usage : python3 tools/extract_sprites.py <planche.jpg> <dossier_sortie>

La planche (1344x615) est sur fond de papier quadrillé crème, avec des légendes
sous chaque pose. Les cases sont mesurées une fois pour toutes ci-dessous.
Produit aussi skin.json et colvert.ico (dans le dossier parent de skins/).
Les emotes dessinées sur la planche (notes, cœurs, Z…) sont retirées : l'appli les anime elle-même.
Chaque pose est aussi coupée au cou en deux calques (corps / tête) pour animer la tête séparément.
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


# Le cou (bas de la tête), en fraction de la hauteur du canard, quand la détection automatique se trompe
# (visage rouge de la colère, tête penchée de la tristesse).
NECK_OVERRIDE = {"angry": 0.60, "sad": 0.56}
NECK_OVERLAP = 4   # px : la tête déborde un peu sur le corps pour cacher la jointure quand elle bouge


def main_component(alpha: np.ndarray) -> np.ndarray:
    """Le plus grand morceau opaque : le canard, sans les emotes dessinées autour (notes, cœurs, Z…)."""
    mask = alpha > 40
    h, w = mask.shape
    labels = np.zeros((h, w), dtype=np.int32)
    best_size, best_label, current = 0, 0, 0
    for sy in range(h):
        for sx in range(w):
            if not mask[sy, sx] or labels[sy, sx]:
                continue
            current += 1
            labels[sy, sx] = current
            q = deque([(sy, sx)])
            size = 0
            while q:
                y, x = q.popleft()
                size += 1
                for dy in (-1, 0, 1):
                    for dx in (-1, 0, 1):
                        ny, nx = y + dy, x + dx
                        if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not labels[ny, nx]:
                            labels[ny, nx] = current
                            q.append((ny, nx))
            if size > best_size:
                best_size, best_label = size, current
    keep = labels == best_label
    # Garde aussi le bord adouci (alpha faible) autour du canard.
    return np.asarray(Image.fromarray((keep * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(3))) > 0


def find_neck(rgba: np.ndarray, body: np.ndarray, name: str) -> int:
    ys = np.where(body.any(axis=1))[0]
    top, bottom = int(ys[0]), int(ys[-1])
    height = bottom - top
    if name in NECK_OVERRIDE:
        return int(top + NECK_OVERRIDE[name] * height)
    r, g, b = (rgba[..., i].astype(int) for i in range(3))
    red = body & (r > 150) & (g < 120) & (b < 120)
    white = body & (r > 200) & (g > 200) & (b > 190)
    for y in range(int(top + 0.40 * height), bottom):
        if red[y].sum() >= 5 and white[max(top, y - 2):y + 12].sum() >= 6:
            return y
    return int(top + 0.57 * height)


def split_layers(img: Image.Image, name: str):
    """Canard nettoyé (sans emotes), son corps et sa tête sur des images de même taille, et la hauteur du cou."""
    rgba = np.asarray(img).copy()
    body_mask = main_component(rgba[..., 3])
    rgba[..., 3] = np.where(body_mask, rgba[..., 3], 0)
    clean = Image.fromarray(rgba)

    neck = find_neck(rgba, body_mask, name)
    head = rgba.copy()
    head[neck + NECK_OVERLAP:, :, 3] = 0
    body = rgba.copy()
    body[:max(0, neck - 2), :, 3] = 0
    cols = np.where(rgba[neck - 1:neck + 2, :, 3].max(axis=0) > 128)[0]
    pivot_x = float(cols.mean()) / img.width if cols.size else 0.5
    return clean, Image.fromarray(body), Image.fromarray(head), round(neck / img.height, 3), round(pivot_x, 3)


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
        clean, body, head, neck_y, pivot_x = split_layers(img, fname)
        clean.save(out / f"{fname}.png")
        body.save(out / f"{fname}_body.png")
        head.save(out / f"{fname}_head.png")
        poses[pose] = {
            "frames": [f"{fname}.png"],
            "body": f"{fname}_body.png",
            "head": f"{fname}_head.png",
            "neckY": neck_y,
            "pivotX": pivot_x,
            "footY": foot_y(clean),
            "scale": ROW_SCALE[box[1]],
        }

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
