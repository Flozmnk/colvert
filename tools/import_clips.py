"""Importe les planches d'animations de Flo (6 images × 8 rangées, fond blanc) en « clips » image par image.

Usage : python3 tools/import_clips.py <dossier_skin> <planche1.jpg> <planche2.jpg> …
        (les planches dans l'ordre de SHEETS ci-dessous)

Chaque planche contient 2 émotions ; pour chacune, 4 rangées = 4 directions (face, 3/4, profil, dos),
6 images par rangée, jouées de gauche à droite. Les effets dessinés (notes, Zz, larmes, poussière…) sont gardés :
ils font partie de l'animation.
Écrit <dossier_skin>/clips/<clip>_<direction>_<n>.png et <dossier_skin>/clips.json.
"""
import json
import sys
from collections import deque
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageFilter

# Dans l'ordre des planches envoyées par Flo : (émotion des rangées 1-4, émotion des rangées 5-8)
SHEETS = [
    ("joy", "sing"),
    ("sleepy", "sleepy_sit"),
    ("think", "puzzled"),
    ("laugh", "happy_tears"),
    ("surprise", "shock"),
    ("angry", "furious"),
    ("sad", "cry"),
    ("love", "lovestruck"),
]
DIRECTIONS = ["front", "three_quarter", "profile", "back"]
COLS, ROWS = 6, 8
REFERENCE_HEIGHT = 169    # hauteur du canard de face sur la première planche (front.png), référence de taille


def find_bands(ink: np.ndarray, count: int) -> list[int] | None:
    """Si le dessin forme exactement `count` bandes séparées par du blanc, bornes au milieu des espaces."""
    filled = ink > 2
    runs, start = [], None
    for i, v in enumerate(filled):
        if v and start is None:
            start = i
        if not v and start is not None:
            runs.append([start, i])
            start = None
    if start is not None:
        runs.append([start, len(filled)])
    # Fusionne les bandes séparées par un tout petit espace (effets dessinés, notes…).
    merged = []
    for r in runs:
        if merged and r[0] - merged[-1][1] < 10:
            merged[-1][1] = r[1]
        else:
            merged.append(r)
    merged = [r for r in merged if r[1] - r[0] >= 20]
    if len(merged) != count:
        return None
    bounds = [max(0, merged[0][0] - 4)]
    for a, b in zip(merged, merged[1:]):
        bounds.append((a[1] + b[0]) // 2)
    bounds.append(min(len(filled), merged[-1][1] + 4))
    return bounds


def find_grid(ink: np.ndarray, count: int) -> list[int]:
    """Bornes de `count` cases le long d'un axe : on cherche le pas et le décalage dont les lignes
    de séparation traversent le moins de dessin possible."""
    n = ink.size
    smooth = np.convolve(ink, np.ones(5) / 5, mode="same")
    drawn = np.where(ink > 2)[0]
    first, last = (int(drawn[0]), int(drawn[-1])) if drawn.size else (0, n - 1)
    best, best_score = None, None
    for pitch in range(int(0.8 * n / count), n // count + 1):
        for offset in range(0, n - pitch * count + 1):
            # La grille doit contenir tout le dessin (sinon on coupe la première ou la dernière rangée).
            if offset > first or offset + pitch * count < min(n - 1, last):
                continue
            lines = [offset + k * pitch for k in range(count + 1)]
            score = sum(smooth[min(n - 1, x)] for x in lines)
            if best_score is None or score < best_score - 1e-9:
                best, best_score = lines, score
    return best


def remove_background(cell: np.ndarray) -> np.ndarray:
    """Alpha de la silhouette.

    1. Silhouette pleine : tout ce qui n'est pas du fond, contours refermés, trous bouchés (le ventre
       et le pull blancs restent opaques même si leur contour est pâle).
    2. Les « trous » bouchés qui sont en fait du fond pris au piège (entre l'aile, la tête et le corps,
       entre les pattes) redeviennent transparents : ils sont d'un blanc pur et uniforme, alors que le
       ventre est ombré et légèrement crème.
    3. Le liseré clair laissé autour des contours (fond mêlé au dessin) est retiré.
    """
    rgb = cell.astype(np.int32)
    mn, mx = rgb.min(axis=2), rgb.max(axis=2)
    ink = ((mn < 228) | (mx - mn > 28)).astype(np.uint8) * 255
    closed = cv2.morphologyEx(ink, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
    h, w = closed.shape
    flood = closed.copy()
    mask = np.zeros((h + 2, w + 2), np.uint8)
    border = [(x, 0) for x in range(w)] + [(x, h - 1) for x in range(w)] + \
             [(0, y) for y in range(h)] + [(w - 1, y) for y in range(h)]
    for x, y in border:
        if flood[y, x] == 0:
            cv2.floodFill(flood, mask, (x, y), 128)
    solid = flood != 128

    # 2. Fond pris au piège : zones intérieures de blanc pur (≥ 247, sans teinte).
    pure = (mn >= 242) & (mx - mn <= 10)
    holes = (solid & (ink == 0)).astype(np.uint8)
    n, labels, stats, _ = cv2.connectedComponentsWithStats(holes, connectivity=4)
    for i in range(1, n):
        area = stats[i, cv2.CC_STAT_AREA]
        if area < 6:
            continue
        region = labels == i
        if pure[region].mean() >= 0.75:
            grown = cv2.dilate(region.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
            solid[grown & (mn >= 238) & (mx - mn <= 12)] = False

    # 3. Liseré : on épluche, depuis l'extérieur, les pixels très clairs collés au fond (2 passes).
    light = (mn >= 222) & (mx - mn <= 22)
    for _ in range(2):
        outside = cv2.dilate((~solid).astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        solid[outside & light & solid] = False

    solid = cv2.erode(solid.astype(np.uint8), np.ones((2, 2), np.uint8)) > 0
    solid = drop_specks(solid, 12)
    solid = drop_neighbour_bits(solid)
    alpha = Image.fromarray((solid * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6))
    return np.asarray(alpha)


def drop_neighbour_bits(mask: np.ndarray) -> np.ndarray:
    """Retire les morceaux d'un voisin coupés par la grille : petits et collés au bord de la case."""
    n, labels, stats, _ = cv2.connectedComponentsWithStats(mask.astype(np.uint8), connectivity=8)
    if n <= 2:
        return mask
    biggest = int(stats[1:, cv2.CC_STAT_AREA].max())
    h, w = mask.shape
    keep = mask.copy()
    for i in range(1, n):
        x, y, cw, ch, area = stats[i]
        touches = x == 0 or y == 0 or x + cw >= w or y + ch >= h
        if touches and area < 0.15 * biggest:
            keep[labels == i] = False
    return keep


def drop_specks(mask: np.ndarray, min_size: int) -> np.ndarray:
    h, w = mask.shape
    seen = np.zeros_like(mask)
    keep = np.zeros_like(mask)
    for sy in range(h):
        for sx in range(w):
            if mask[sy, sx] and not seen[sy, sx]:
                pts, q = [], deque([(sy, sx)])
                seen[sy, sx] = True
                while q:
                    y, x = q.popleft()
                    pts.append((y, x))
                    for dy in (-1, 0, 1):
                        for dx in (-1, 0, 1):
                            ny, nx = y + dy, x + dx
                            if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not seen[ny, nx]:
                                seen[ny, nx] = True
                                q.append((ny, nx))
                if len(pts) >= min_size:
                    for y, x in pts:
                        keep[y, x] = True
    return keep


def yellow(rgba: np.ndarray) -> np.ndarray:
    r, g, b, a = (rgba[..., i].astype(np.int32) for i in range(4))
    return (a > 128) & (r > 190) & (g > 150) & (b < 120) & (r - b > 90)


def teal(rgba: np.ndarray) -> np.ndarray:
    r, g, b, a = (rgba[..., i].astype(np.int32) for i in range(4))
    return (a > 128) & (g > r + 25) & (b > r + 15) & (g > 80)


def head_width(rgba: np.ndarray) -> int:
    t = teal(rgba)
    rows = t.sum(axis=1)
    return int(rows.max()) if rows.size else 0


def duck_height(rgba: np.ndarray) -> int:
    """Hauteur du plus grand morceau opaque (le canard sans ses effets)."""
    m = (rgba[..., 3] > 128).astype(np.uint8)
    n, labels, stats, _ = cv2.connectedComponentsWithStats(m, connectivity=8)
    if n <= 1:
        return 0
    biggest = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    return int(stats[biggest, cv2.CC_STAT_HEIGHT])


def faces_left(rgba: np.ndarray) -> bool:
    """Le bec (jaune, dans la moitié haute) est-il à gauche du centre de la tête ?"""
    t = teal(rgba)
    ys, xs = np.where(t)
    if xs.size == 0:
        return True
    y = yellow(rgba)
    y[int(np.percentile(ys, 85)):] = False          # pas les pattes
    by, bx = np.where(y)
    if bx.size == 0:
        return True
    return float(bx.mean()) < float(xs.mean())


def duck_center_x(rgba: np.ndarray) -> float:
    m = (rgba[..., 3] > 128).astype(np.uint8)
    n, labels, stats, centroids = cv2.connectedComponentsWithStats(m, connectivity=8)
    if n <= 1:
        return rgba.shape[1] / 2
    biggest = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    return float(stats[biggest, cv2.CC_STAT_LEFT] + stats[biggest, cv2.CC_STAT_WIDTH] / 2)


def align_row(frames: list[np.ndarray]) -> list[np.ndarray]:
    """Met les 6 images d'une rangée sur un même canevas, le canard centré (les cases n'ont pas toutes la même largeur)."""
    centers = [duck_center_x(f) for f in frames]
    half = int(np.ceil(max(max(c, f.shape[1] - c) for c, f in zip(centers, frames)))) + 2
    height = max(f.shape[0] for f in frames)
    out = []
    for c, f in zip(centers, frames):
        canvas = np.zeros((height, 2 * half, 4), np.uint8)
        x0 = int(round(half - c))
        canvas[height - f.shape[0]:, x0:x0 + f.shape[1]] = f
        out.append(canvas)
    return out


def ground_y(frames: list[np.ndarray]) -> int:
    """Ligne du sol de la rangée : médiane du bas des pattes jaunes."""
    bottoms = []
    for f in frames:
        y = yellow(f)
        y[: f.shape[0] // 2] = False
        ys = np.where(y.any(axis=1))[0]
        if ys.size:
            bottoms.append(int(ys[-1]))
    if bottoms:
        return int(np.median(bottoms))
    alpha_rows = [np.where(f[..., 3].max(axis=1) > 128)[0] for f in frames]
    return int(np.median([r[-1] for r in alpha_rows if r.size]))


def main(skin_dir: str, sheets: list[str]) -> None:
    out = Path(skin_dir) / "clips"
    out.mkdir(parents=True, exist_ok=True)
    for old in out.glob("*.png"):
        old.unlink()
    clips = {}

    for sheet_path, names in zip(sheets, SHEETS):
        sheet = np.asarray(Image.open(sheet_path).convert("RGB"))
        mn = sheet.astype(np.int32).min(axis=2)
        ink = mn < 215
        col_ink, row_ink = ink.sum(axis=0).astype(float), ink.sum(axis=1).astype(float)
        xs = find_bands(col_ink, COLS) or find_grid(col_ink, COLS)
        ys = find_bands(row_ink, ROWS) or find_grid(row_ink, ROWS)
        cells = [[None] * COLS for _ in range(ROWS)]
        for r in range(ROWS):
            for c in range(COLS):
                cell = sheet[ys[r]:ys[r + 1], xs[c]:xs[c + 1]]
                rgba = np.dstack([cell, remove_background(cell)])
                cells[r][c] = rgba

        h_ref = duck_height(cells[0][0])
        scale = round(REFERENCE_HEIGHT / h_ref, 3) if h_ref else 1.0
        for half, name in enumerate(names):
            directions = {}
            for d, direction in enumerate(DIRECTIONS):
                frames = align_row(cells[half * 4 + d])
                ground = ground_y(frames)
                union = np.zeros(frames[0].shape[:2], bool)
                for f in frames:
                    union |= f[..., 3] > 10
                ys, xs = np.where(union)
                top, bottom = max(0, ys.min() - 2), min(union.shape[0], max(ys.max(), ground) + 3)
                left, right = max(0, xs.min() - 2), min(union.shape[1], xs.max() + 3)
                files = []
                for i, f in enumerate(frames):
                    img = Image.fromarray(f[top:bottom, left:right].astype(np.uint8), "RGBA")
                    file = f"{name}_{direction}_{i}.png"
                    img.save(out / file)
                    files.append(f"clips/{file}")
                directions[direction] = {
                    "frames": files,
                    "footY": round((ground + 1 - top) / (bottom - top), 3),
                    "facesLeft": bool(faces_left(frames[0])) if direction in ("three_quarter", "profile") else False,
                }
            clips[name] = {"scale": scale, "directions": directions}
        print(f"{Path(sheet_path).name}: {names} (échelle {scale})")

    (Path(skin_dir) / "clips.json").write_text(json.dumps({"clips": clips}, indent=1, ensure_ascii=False), encoding="utf-8")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2:])
