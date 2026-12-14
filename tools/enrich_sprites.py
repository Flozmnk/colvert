"""Deuxième passe sur les sprites découpés par extract_sprites.py : de quoi animer davantage sans nouveaux dessins.

Usage : python3 tools/enrich_sprites.py src/Colvert.App/skins/defaut

Pour chaque pose (quand c'est possible) :
- <pose>_blink.png : la tête avec les yeux fermés (yeux effacés par retouche automatique, paupière dessinée) ;
- <pose>_foot1.png, <pose>_foot2.png : les pattes séparées du corps (le corps ne les contient plus) ;
- nouvelle pose « Sit » : assis, yeux ouverts (tête de face posée sur le corps de la pose « endormi »).
Met à jour skin.json (champs blink, feet).
"""
import json
import sys
from collections import deque
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

NO_FEET = {"Sleep", "Sit"}
NO_BLINK = {"Angry", "Back"}   # yeux en colère : le clignement retouché ferait bizarre


def components(mask, connectivity=4):
    h, w = mask.shape
    labels = np.zeros((h, w), np.int32)
    out, k = [], 0
    steps = ((1, 0), (-1, 0), (0, 1), (0, -1)) if connectivity == 4 else \
        tuple((dy, dx) for dy in (-1, 0, 1) for dx in (-1, 0, 1) if dy or dx)
    for sy in range(h):
        for sx in range(w):
            if mask[sy, sx] and not labels[sy, sx]:
                k += 1
                labels[sy, sx] = k
                q, pts = deque([(sy, sx)]), []
                while q:
                    y, x = q.popleft()
                    pts.append((y, x))
                    for dy, dx in steps:
                        ny, nx = y + dy, x + dx
                        if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not labels[ny, nx]:
                            labels[ny, nx] = k
                            q.append((ny, nx))
                out.append(np.array(pts))
    return sorted(out, key=len, reverse=True)


def blink(head: Image.Image, neck_y: float) -> Image.Image | None:
    a = np.asarray(head.convert("RGBA")).astype(np.int32)
    r, g, b, al = (a[..., i] for i in range(4))
    ys = np.where(al.max(axis=1) > 100)[0]
    if ys.size == 0:
        return None
    top, neck = int(ys[0]), int(head.height * neck_y)
    white = (al > 150) & (r > 205) & (g > 205) & (b > 195)
    white[neck - int((neck - top) * 0.25):] = False
    eyes = [c for c in components(white) if len(c) >= 12][:2]
    if not eyes:
        return None

    # Masque géométrique : une ellipse un peu plus grande que le blanc de l'œil (contour noir compris).
    mask = np.zeros(al.shape, np.uint8)
    boxes = []
    for c in eyes:
        y0, x0 = c.min(axis=0)
        y1, x1 = c.max(axis=0)
        boxes.append((x0, y0, x1, y1))
        center = (int(round((x0 + x1) / 2)), int(round((y0 + y1) / 2)))
        axes = (int(round((x1 - x0) / 2 + 3)), int(round((y1 - y0) / 2 + 3)))
        cv2.ellipse(mask, center, axes, 0, 0, 360, 255, -1)
    mask[al < 100] = 0

    # Remplissage par la couleur de la tête autour de chaque œil, avec le léger dégradé vertical de l'ombrage.
    teal = (al > 200) & (g > r + 25) & (b > r + 15)
    out = a.copy().astype(np.float32)
    for x0, y0, x1, y1 in boxes:
        Y0, Y1, X0, X1 = max(0, y0 - 8), y1 + 9, max(0, x0 - 8), x1 + 9
        ring = teal[Y0:Y1, X0:X1] & (mask[Y0:Y1, X0:X1] == 0)
        if ring.sum() < 8:
            continue
        rows, cols = np.where(ring)
        vals = a[Y0:Y1, X0:X1][ring][:, :3].astype(np.float32)
        # Couleur = régression linéaire sur la hauteur (l'ombrage de la tête varie surtout de haut en bas).
        A = np.stack([rows, np.ones_like(rows)], axis=1).astype(np.float32)
        coef, *_ = np.linalg.lstsq(A, vals, rcond=None)
        for yy in range(Y0, Y1):
            col = coef[0] * (yy - Y0) + coef[1]
            line = mask[yy, X0:X1] > 0
            out[yy, X0:X1][line, :3] = col
    soft = cv2.GaussianBlur(mask.astype(np.float32) / 255, (5, 5), 1.0)[..., None]
    blended = out[..., :3] * soft + a[..., :3] * (1 - soft)
    result = a.copy().astype(np.float32)
    result[..., :3] = np.where(mask[..., None] > 0, out[..., :3], blended)
    img = Image.fromarray(np.clip(result, 0, 255).astype(np.uint8))
    draw = ImageDraw.Draw(img)
    for x0, y0, x1, y1 in boxes:
        h = y1 - y0
        cy = y0 + h * 0.6
        draw.arc([x0 + 1, cy - h * 0.3, x1 - 1, cy + h * 0.3], 20, 160, fill=(48, 42, 40, 255), width=2)
    return img


def split_feet(body: Image.Image):
    """Sépare les pattes (jaunes, en bas) du corps. Renvoie (corps sans pattes, [pattes], [(pivotX, pivotY)])."""
    a = np.asarray(body.convert("RGBA")).astype(np.int32)
    r, g, b, al = (a[..., i] for i in range(4))
    h = a.shape[0]
    yellow = (al > 120) & (r > 185) & (g > 135) & (b < 120) & (r - b > 80)
    yellow[: int(h * 0.72)] = False
    feet = [c for c in components(yellow, 8) if len(c) >= 15][:2]
    if not feet:
        return body, [], []

    top = min(int(c[:, 0].min()) for c in feet) - 1
    opaque = al > 20
    band = np.zeros_like(opaque)
    band[top:] = opaque[top:]
    parts = [c for c in components(band, 8) if len(c) >= 12]
    # Chaque morceau de la bande du bas qui touche une patte jaune est une patte.
    foot_masks = []
    for c in parts:
        m = np.zeros_like(opaque)
        m[c[:, 0], c[:, 1]] = True
        if any(m[f[:, 0], f[:, 1]].any() for f in feet):
            foot_masks.append(m)
    if not foot_masks:
        return body, [], []
    foot_masks = sorted(foot_masks, key=lambda m: np.where(m)[1].mean())[:2]

    body_arr = a.copy().astype(np.uint8)
    imgs, pivots = [], []
    for m in foot_masks:
        f = np.zeros_like(body_arr)
        f[m] = body_arr[m]
        body_arr[m & (np.arange(h)[:, None] > top + 1)] = 0
        ys, xs = np.where(m)
        imgs.append(Image.fromarray(f))
        pivots.append((round(float(xs.mean()) / body.width, 3), round(float(ys.min()) / body.height, 3)))
    return Image.fromarray(body_arr), imgs, pivots


def make_sit(folder: Path, meta: dict) -> None:
    """Pose assise, yeux ouverts : corps de « endormi » agrandi à l'échelle de la vue de face, tête de face."""
    sleep, front = meta["poses"]["Sleep"], meta["poses"]["Front"]
    k = sleep["scale"] / front["scale"]
    sbody = Image.open(folder / sleep["body"]).convert("RGBA")
    sbody = sbody.resize((round(sbody.width * k), round(sbody.height * k)), Image.LANCZOS)
    fhead = Image.open(folder / front["head"]).convert("RGBA")

    s_pivot = (sleep["pivotX"] * sbody.width, sleep["neckY"] * sbody.height)
    f_pivot = (front["pivotX"] * fhead.width, front["neckY"] * fhead.height)
    dx, dy = s_pivot[0] - f_pivot[0], s_pivot[1] - f_pivot[1] + 4
    left = int(min(0, dx)) - 2
    top = int(min(0, dy)) - 2
    w = int(max(sbody.width, dx + fhead.width) - left) + 4
    h = int(max(sbody.height, dy + fhead.height) - top) + 4

    body = Image.new("RGBA", (w, h))
    body.alpha_composite(sbody, (-left, -top))
    head = Image.new("RGBA", (w, h))
    head.alpha_composite(fhead, (int(dx - left), int(dy - top)))
    full = body.copy()
    full.alpha_composite(head)
    full.save(folder / "sit.png")
    body.save(folder / "sit_body.png")
    head.save(folder / "sit_head.png")

    a = np.asarray(full)[..., 3]
    rows = np.where(a.max(axis=1) > 128)[0]
    meta["poses"]["Sit"] = {
        "frames": ["sit.png"], "body": "sit_body.png", "head": "sit_head.png",
        "neckY": round((s_pivot[1] - top) / h, 3), "pivotX": round((s_pivot[0] - left) / w, 3),
        "footY": round((rows[-1] + 1) / h, 3), "scale": front["scale"],
    }


def main(folder: str) -> None:
    folder = Path(folder)
    meta = json.loads((folder / "skin.json").read_text(encoding="utf-8"))
    make_sit(folder, meta)

    for pose, p in meta["poses"].items():
        stem = Path(p["head"]).stem.removesuffix("_head")
        closed = None if pose in NO_BLINK else blink(Image.open(folder / p["head"]), p["neckY"])
        if closed is not None:
            closed.save(folder / f"{stem}_blink.png")
            p["blink"] = f"{stem}_blink.png"
        if pose in NO_FEET:
            continue
        body, feet, pivots = split_feet(Image.open(folder / p["body"]))
        if feet:
            body.save(folder / p["body"])
            p["feet"] = []
            for i, (f, (px, py)) in enumerate(zip(feet, pivots), start=1):
                f.save(folder / f"{stem}_foot{i}.png")
                p["feet"].append({"file": f"{stem}_foot{i}.png", "pivotX": px, "pivotY": py})
        print(f"{pose:13s} clignement {'oui' if closed else 'non'} · pattes {len(feet)}")

    (folder / "skin.json").write_text(json.dumps(meta, indent=2, ensure_ascii=False), encoding="utf-8")


if __name__ == "__main__":
    main(sys.argv[1])
