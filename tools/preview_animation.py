"""Aperçu animé (GIF) des animations de Colvert, pour les montrer sans Windows.

Usage : python3 tools/preview_animation.py <sortie.gif>

C'est une reproduction approchée du moteur C# (ProceduralAnimator, HeadAnimator, EmoteAnimator,
fondu entre poses) : mêmes formules, rendu fait avec Pillow.
"""
import json
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
SKIN = ROOT / "src" / "Colvert.App" / "skins" / "defaut"
W, H = 360, 280
FPS = 20
DISPLAY = 150          # hauteur de la vue de face à l'écran (plus grand que dans l'appli, pour l'aperçu)
FLOOR = 240
BG = (242, 245, 248)

meta = json.loads((SKIN / "skin.json").read_text(encoding="utf-8"))
REF = meta["referenceHeight"]
cache = {}


def pose(name):
    if name not in cache:
        p = meta["poses"][name]
        body = Image.open(SKIN / p["body"]).convert("RGBA")
        head = Image.open(SKIN / p["head"]).convert("RGBA")
        k = DISPLAY / REF * p["scale"]
        size = (round(body.width * k), round(body.height * k))
        cache[name] = dict(body=body.resize(size, Image.LANCZOS), head=head.resize(size, Image.LANCZOS),
                           foot=p["footY"], neck=p["neckY"], pivot=p["pivotX"], k=k)
    return cache[name]


def font(size, bold=False):
    for f in (["DejaVuSans-Bold.ttf"] if bold else []) + ["DejaVuSans.ttf"]:
        try:
            return ImageFont.truetype(f, size)
        except OSError:
            continue
    return ImageFont.load_default()


def sprite(name, body_t, head_t, mirror=False):
    """Assemble corps + tête tournée, puis applique la déformation du corps. Renvoie (image, point des pieds)."""
    p = pose(name)
    w, h = p["body"].size
    img = p["body"].copy()
    piv = (p["pivot"] * w, p["neck"] * h)
    head = p["head"].rotate(-head_t[1], resample=Image.BICUBIC, center=piv)
    img.alpha_composite(head, (0, round(head_t[0])))
    if mirror:
        img = img.transpose(Image.FLIP_LEFT_RIGHT)
    off, sx, sy, rot = body_t
    nw, nh = max(1, round(w * sx)), max(1, round(h * sy))
    img = img.resize((nw, nh), Image.BICUBIC)
    foot = (nw / 2, p["foot"] * nh)
    pad = Image.new("RGBA", (nw + 80, nh + 80), (0, 0, 0, 0))
    pad.alpha_composite(img, (40, 40))
    pad = pad.rotate(-rot, resample=Image.BICUBIC, center=(foot[0] + 40, foot[1] + 40))
    return pad, (foot[0] + 40, foot[1] + 40 + off), (40 + nh * 0.03)


def place(canvas, spr, x, alpha=1.0):
    img, foot, _ = spr
    if alpha < 1:
        a = img.getchannel("A").point(lambda v: int(v * alpha))
        img = img.copy()
        img.putalpha(a)
    canvas.alpha_composite(img, (round(x - foot[0]), round(FLOOR - foot[1])))


# ------------------------------------------------------------------ formules du moteur

def body_anim(state, t, since_landing=10.0):
    off, sx, sy, rot = 0.0, 1.0, 1.0, 0.0
    if state == "walk":
        off = -4 * abs(math.sin(math.pi * 4 * t))
        rot = 4 * math.sin(math.pi * 4 * t)
    elif state == "sleep":
        w = math.sin(2 * math.pi * 0.2 * t); sy = 1 + 0.03 * w; sx = 1 - 0.015 * w
    elif state == "dance":
        off = -5 * abs(math.sin(2 * math.pi * 1.2 * t)); rot = 6 * math.sin(2 * math.pi * 0.6 * t)
    elif state == "petted":
        rot = 3 * math.sin(2 * math.pi * t)
        w = math.sin(2 * math.pi * 0.3 * t); sy = 1 + 0.02 * w; sx = 1 - 0.01 * w
    else:
        w = math.sin(2 * math.pi * 0.3 * t); sy = 1 + 0.02 * w; sx = 1 - 0.01 * w
    if 0 <= since_landing < 0.15:
        k = 1 - since_landing / 0.15; sx *= 1 + 0.2 * k; sy *= 1 - 0.2 * k
    return off * DISPLAY / 110, sx, sy, rot


def head_anim(state, t, talk=0.0, look=0.0, think=False):
    off, rot = 0.0, 0.0
    if state == "walk":
        off = -1.5 * abs(math.sin(math.pi * 4 * t - 0.5)); rot = -2 * math.sin(math.pi * 4 * t - 0.6)
    elif state == "sleep":
        off, rot = 2, 6 + math.sin(2 * math.pi * 0.2 * t)
    elif state == "petted":
        rot = 5 * math.sin(2 * math.pi * 0.8 * t)
    elif state == "dance":
        rot = 8 * math.sin(2 * math.pi * 1.2 * t); off = -2 * abs(math.sin(2 * math.pi * 2.4 * t))
    else:
        rot = 1.5 * math.sin(2 * math.pi * 0.25 * t) + 5 * look + (7 if think else 0)
        off = 0.6 * math.sin(2 * math.pi * 0.3 * t + 0.6)
    off -= 2.5 * talk; rot += 1.5 * talk
    return off * DISPLAY / 110, max(-10, min(10, rot))


def frac(x):
    return x - math.floor(x)


def heart(d, x, y, s, a):
    col = (247, 161, 181, int(255 * a)); r = 5 * s
    d.ellipse([x - 2 * r, y - r, x, y + r * 0.6], fill=col)
    d.ellipse([x, y - r, x + 2 * r, y + r * 0.6], fill=col)
    d.polygon([(x - 2 * r, y), (x + 2 * r, y), (x, y + 2.4 * r)], fill=col)


def star(d, x, y, s, a):
    r = 9 * s; c = (255, 213, 74, int(255 * a))
    d.polygon([(x, y - r), (x + r * 0.22, y - r * 0.22), (x + r, y), (x + r * 0.22, y + r * 0.22),
               (x, y + r), (x - r * 0.22, y + r * 0.22), (x - r, y), (x - r * 0.22, y - r * 0.22)], fill=c)


def emotes(layer, kind, t, ax, ay):
    d = ImageDraw.Draw(layer)
    s = DISPLAY / 110
    if kind == "hearts":
        for i in range(3):
            u = frac(t / 2.0 + i / 3); side = -1 if i % 2 == 0 else 1
            heart(d, ax + s * (side * (22 + 14 * u) + 5 * math.sin(4 * math.pi * u)), ay + s * (-6 - 44 * u),
                  s * (0.75 + 0.3 * u), math.sin(math.pi * u) * min(1, t / 0.25))
    elif kind == "zzz":
        for i in range(3):
            u = frac(t / 2.4 + i / 3)
            d.text((ax + s * (18 + 22 * u), ay + s * (-4 - 44 * u)), "Z", font=font(int(12 + 14 * u), True),
                   fill=(142, 166, 216, int(255 * math.sin(math.pi * u))), anchor="mm")
    elif kind == "sparkles":
        for i, (px, py) in enumerate([(-42, -8), (40, -22), (-30, -38), (34, 4)]):
            tw = abs(math.sin(math.pi * (t * 1.1 + i * 0.27)))
            star(d, ax + s * px, ay + s * py, s * (0.4 + 0.6 * tw), tw * min(1, t / 0.25))
    elif kind == "notes":
        for i in range(3):
            u = frac(t / 1.8 + i / 3); side = -1 if i % 2 == 0 else 1
            x = ax + s * (side * (26 + 14 * u) + 6 * math.sin(4 * math.pi * u)); y = ay + s * (-6 - 48 * u)
            d.text((x, y), "♪", font=font(int(20 * s * (0.75 + 0.3 * u)), True),
                   fill=(244, 162, 89, int(255 * math.sin(math.pi * u))), anchor="mm")
    elif kind == "question":
        d.text((ax + s * 30, ay + s * (-22 + 3 * math.sin(2 * math.pi * 0.8 * t))), "?", font=font(int(24 * s), True),
               fill=(142, 124, 195, 255), anchor="mm")


def bubble(canvas, text, shown, x, y):
    d = ImageDraw.Draw(canvas)
    f = font(14)
    full_w = d.textlength(text, font=f)
    w, h = full_w + 32, 40
    left, top = x - w / 2, y - h - 10
    d.rounded_rectangle([left, top, left + w, top + h], 18, fill=(255, 248, 231), outline=(234, 223, 200), width=2)
    d.polygon([(x - 8, top + h - 1), (x + 8, top + h - 1), (x, top + h + 9)], fill=(255, 248, 231))
    d.rounded_rectangle([left + 6, top - 10, left + 72, top + 8], 9, fill=(244, 162, 89))
    d.text((left + 39, top - 1), "Colvert", font=font(11, True), fill="white", anchor="mm")
    d.text((left + 16, top + 13), text[:shown], font=f, fill=(90, 70, 50))


def scene_frames():
    frames = []
    T = 1 / FPS
    # 1. Il parle (tête qui hoche à chaque syllabe)
    text = "Salut Flo ! Héhéhé…"
    for i in range(int(3.2 * FPS)):
        t = i * T
        k = min(len(text), int(t / 0.062))
        talking = k < len(text) and text[k] not in " !…"
        talk = abs(math.sin(math.pi * (t % 0.062) / 0.062)) if talking else 0
        c = Image.new("RGBA", (W, H), BG + (255,))
        spr = sprite("Front", body_anim("idle", t), head_anim("idle", t, talk=talk))
        place(c, spr, W / 2)
        bubble(c, text, k, W / 2, FLOOR - 1.05 * DISPLAY)
        frames.append(c)
    # 2. Il marche (rebond, balancement, tête en retard)
    for i in range(int(3 * FPS)):
        t = i * T
        c = Image.new("RGBA", (W, H), BG + (255,))
        place(c, sprite("Profile", body_anim("walk", t), head_anim("walk", t), mirror=True), 60 + 80 * t)
        frames.append(c)
    # 3. Caresse : fondu vers « amoureux » + cœurs
    for i in range(int(3 * FPS)):
        t = i * T
        c = Image.new("RGBA", (W, H), BG + (255,))
        fade = min(1, t / 0.12)
        place(c, sprite("Front", body_anim("idle", t), head_anim("idle", t)), W / 2, 1 - fade)
        pop = 1 + 0.06 * (1 - t / 0.16) if t < 0.16 else 1
        off, sx, sy, rot = body_anim("petted", t)
        place(c, sprite("Love", (off, sx * pop, sy * pop, rot), head_anim("petted", t)), W / 2, fade)
        layer = Image.new("RGBA", (W, H)); emotes(layer, "hearts", t, W / 2, FLOOR - DISPLAY * 0.98)
        c.alpha_composite(layer); frames.append(c)
    # 4. Il réfléchit (tête penchée, « ? »)
    for i in range(int(2.5 * FPS)):
        t = i * T
        c = Image.new("RGBA", (W, H), BG + (255,))
        place(c, sprite("Think", body_anim("idle", t), head_anim("idle", t, think=True)), W / 2)
        layer = Image.new("RGBA", (W, H)); emotes(layer, "question", t, W / 2, FLOOR - DISPLAY * 0.95)
        c.alpha_composite(layer); frames.append(c)
    # 5. Il danse (musique)
    for i in range(int(3.5 * FPS)):
        t = i * T
        c = Image.new("RGBA", (W, H), BG + (255,))
        name = "Joy" if (t % 4) < 3 else "Laugh"
        place(c, sprite(name, body_anim("dance", t), head_anim("dance", t)), W / 2)
        layer = Image.new("RGBA", (W, H)); emotes(layer, "notes", t, W / 2, FLOOR - DISPLAY * 0.95)
        emotes(layer, "sparkles", t, W / 2, FLOOR - DISPLAY * 0.95)
        c.alpha_composite(layer); frames.append(c)
    # 6. Il dort
    for i in range(int(3 * FPS)):
        t = i * T
        c = Image.new("RGBA", (W, H), BG + (255,))
        place(c, sprite("Sleep", body_anim("sleep", t), head_anim("sleep", t)), W / 2)
        layer = Image.new("RGBA", (W, H)); emotes(layer, "zzz", t, W / 2, FLOOR - DISPLAY * 0.8)
        c.alpha_composite(layer); frames.append(c)
    return frames


def main(out):
    frames = [f.convert("RGB").quantize(colors=128, method=Image.Quantize.MEDIANCUT) for f in scene_frames()]
    frames[0].save(out, save_all=True, append_images=frames[1:], duration=int(1000 / FPS), loop=0, disposal=1)
    print(f"{len(frames)} images -> {out}")


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else "apercu.gif")
