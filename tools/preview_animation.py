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
        blink = Image.open(SKIN / p["blink"]).convert("RGBA").resize(size, Image.LANCZOS) if "blink" in p else None
        feet = [(Image.open(SKIN / f["file"]).convert("RGBA").resize(size, Image.LANCZOS), f["pivotX"], f["pivotY"])
                for f in p.get("feet", [])]
        cache[name] = dict(body=body.resize(size, Image.LANCZOS), head=head.resize(size, Image.LANCZOS),
                           blink=blink, feet=feet, foot=p["footY"], neck=p["neckY"], pivot=p["pivotX"], k=k)
    return cache[name]


def font(size, bold=False):
    for f in (["DejaVuSans-Bold.ttf"] if bold else []) + ["DejaVuSans.ttf"]:
        try:
            return ImageFont.truetype(f, size)
        except OSError:
            continue
    return ImageFont.load_default()


def sprite(name, body_t, head_t, mirror=False, limbs=None, blink=False, turn=1.0):
    """Assemble pattes + corps + tête tournée, puis applique la déformation du corps. Renvoie (image, point des pieds)."""
    p = pose(name)
    w, h = p["body"].size
    img = Image.new("RGBA", (w, h))
    s = DISPLAY / 110
    for i, (foot, px, py) in enumerate(p["feet"]):
        dx, dy, rot = (limbs[i] if limbs and i < len(limbs) else (0, 0, 0))
        f = foot.rotate(-rot, resample=Image.BICUBIC, center=(px * w, py * h))
        img.alpha_composite(f, (round(dx * s), round(dy * s)))
    img.alpha_composite(p["body"])
    piv = (p["pivot"] * w, p["neck"] * h)
    src = p["blink"] if blink and p["blink"] is not None else p["head"]
    head = src.rotate(-head_t[1], resample=Image.BICUBIC, center=piv)
    img.alpha_composite(head, (0, round(head_t[0])))
    if mirror:
        img = img.transpose(Image.FLIP_LEFT_RIGHT)
    off, sx, sy, rot = body_t
    sx *= abs(turn)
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


def limbs(state, t, st=1.0):
    def step(ph):
        sn = math.sin(ph); return (3 * sn, -3 * max(0, sn), 9 * sn)
    if state == "walk":
        ph = 2 * math.pi * 2 * t; return [step(ph), step(ph + math.pi)]
    if state == "held":
        return [(0, 2, 12 * math.sin(2 * math.pi * 1.3 * t)), (0, 2, 12 * math.sin(2 * math.pi * 1.3 * t + 0.9))]
    if state == "fall":
        return [(0, 1, 18 * math.sin(8 * math.pi * t)), (0, 1, -18 * math.sin(8 * math.pi * t))]
    if state == "dance":
        return [(0, -4 * max(0, math.sin(2 * math.pi * 1.2 * t)), 0), (0, -4 * max(0, math.sin(2 * math.pi * 1.2 * t + math.pi)), 0)]
    return None


def blinking(t):
    u = frac(t / 4.1) * 4.1
    return u < 0.13 or (int(t / 4.1) % 3 == 0 and 0.25 < u < 0.38)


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


def frame(bg=BG):
    return Image.new("RGBA", (W, H), bg + (255,))


def scene_frames():
    frames = []
    T = 1 / FPS
    # 1. Il parle et cligne des yeux
    text = "Salut Flo ! Héhéhé…"
    for i in range(int(3.2 * FPS)):
        t = i * T + 3.9
        k = min(len(text), int((t - 3.9) / 0.062))
        talking = k < len(text) and text[k] not in " !…"
        talk = abs(math.sin(math.pi * (t % 0.062) / 0.062)) if talking else 0
        c = frame()
        place(c, sprite("Front", body_anim("idle", t), head_anim("idle", t, talk=talk), blink=blinking(t)), W / 2)
        bubble(c, text, k, W / 2, FLOOR - 1.05 * DISPLAY)
        frames.append(c)
    # 2. Il marche (les pattes avancent à tour de rôle), fait demi-tour en douceur et repart
    x, facing, turn = 70.0, 1, 1.0
    for i in range(int(5 * FPS)):
        t = i * T
        if x > W - 70 and facing == 1: facing = -1
        target = -1.0 if facing == 1 else 1.0   # profil regarde à gauche : miroir quand il va à droite
        step = 2 * T / 0.16
        turn = target if abs(target - turn) <= step else turn + math.copysign(step, target - turn)
        ts = turn if abs(turn) >= 0.08 else math.copysign(0.08, turn or target)
        x += facing * 70 * T * (1 if abs(turn) > 0.9 else 0.2)
        c = frame()
        img = sprite("Profile", body_anim("walk", t), head_anim("walk", t), mirror=ts < 0,
                     limbs=limbs("walk", t), blink=blinking(t + 1), turn=ts)
        place(c, img, x)
        frames.append(c)
    # 3. Attrapé : il pendouille, les pattes se balancent, il traîne derrière la souris
    for i in range(int(2.5 * FPS)):
        t = i * T
        vx = 600 * math.cos(2 * math.pi * 0.6 * t)
        off, sx, sy, rot = body_anim("idle", t)
        rot = 8 * math.sin(2 * math.pi * 1.5 * t) + max(-18, min(18, -vx / 80))
        c = frame()
        x = W / 2 + 80 * math.sin(2 * math.pi * 0.6 * t)
        spr = sprite("Surprised", (off - 40, 0.98, 1.04, rot), (0, 4 * math.sin(4 * math.pi * t)), limbs=limbs("held", t))
        place(c, spr, x)
        d = ImageDraw.Draw(c)
        d.polygon([(x, 60), (x + 10, 78), (x + 4, 77), (x + 8, 88), (x + 5, 89), (x + 1, 79), (x - 4, 84)], fill=(30, 30, 30))
        frames.append(c)
    # 4. Il tombe en pédalant, atterrit (écrasement), puis s'assoit et cligne des yeux
    y0 = -60.0
    for i in range(int(4 * FPS)):
        t = i * T
        c = frame()
        if t < 0.55:
            y = y0 + 0.5 * 2200 * (t ** 2) * 0.35
            spr = sprite("Surprised", (0, 0.96, 1.05, 3 * math.sin(10 * t)), (0, 0), limbs=limbs("fall", t))
            img, foot, _ = spr
            c.alpha_composite(img, (round(W / 2 - foot[0]), round(min(FLOOR, y + 160) - foot[1])))
        elif t < 1.4:
            spr = sprite("Front", body_anim("idle", t, since_landing=t - 0.55), head_anim("idle", t))
            place(c, spr, W / 2)
        else:
            place(c, sprite("Sit", body_anim("sit", t), head_anim("idle", t), blink=blinking(t + 2.4)), W / 2)
        frames.append(c)
    # 5. Il s'accroupit et saute de joie
    for i in range(int(2 * FPS)):
        t = i * T
        c = frame()
        if t < 0.12:
            k = math.sin(math.pi / 2 * t / 0.12); body = (0, 1 + 0.12 * k, 1 - 0.14 * k, 0); y = 0
        else:
            u = t - 0.12; y = max(0, 300 * u - 0.5 * 1300 * u * u)
            st = min(1, u / 0.33); body = (0, 1 - 0.08 * (1 - st), 1 + 0.10 * (1 - st), 0)
            if y == 0 and u > 0.3:
                land = u - 0.46
                body = body_anim("idle", t, since_landing=max(0, land))
        spr = sprite("Joy", body, head_anim("idle", t), limbs=limbs("fall", t) if 0 < y else None)
        img, foot, _ = spr
        c.alpha_composite(img, (round(W / 2 - foot[0]), round(FLOOR - y - foot[1])))
        layer = Image.new("RGBA", (W, H)); emotes(layer, "sparkles", t, W / 2, FLOOR - y - DISPLAY * 0.95)
        c.alpha_composite(layer); frames.append(c)
    # 6. Il danse : les pattes tapent en rythme
    for i in range(int(3 * FPS)):
        t = i * T
        c = frame()
        name = "Joy" if (t % 4) < 3 else "Laugh"
        place(c, sprite(name, body_anim("dance", t), head_anim("dance", t), limbs=limbs("dance", t)), W / 2)
        layer = Image.new("RGBA", (W, H)); emotes(layer, "notes", t, W / 2, FLOOR - DISPLAY * 0.95)
        c.alpha_composite(layer); frames.append(c)
    # 7. Il dort
    for i in range(int(2.5 * FPS)):
        t = i * T
        c = frame()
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
