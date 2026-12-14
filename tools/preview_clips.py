"""Aperçu GIF des animations image par image importées des planches de Flo (tools/import_clips.py).

Usage : python3 tools/preview_clips.py <sortie.gif>
"""
import json
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
SKIN = ROOT / "src" / "Colvert.App" / "skins" / "defaut"
W, H, FLOOR, DISPLAY, FPS = 360, 280, 245, 150, 20
REF = json.loads((SKIN / "skin.json").read_text(encoding="utf-8"))["referenceHeight"]
CLIPS = json.loads((SKIN / "clips.json").read_text(encoding="utf-8"))["clips"]

# (légende, clip, direction, première, dernière, mode, images/s, durée)
SCENES = [
    ("Coucou !", "joy", "front", 1, 2, "pingpong", 5, 2.0),
    ("Il chantonne", "sing", "front", 0, 5, "loop", 4, 3.0),
    ("Caresse", "love", "front", 0, 5, "once", 8, 2.0),
    ("Yeux en cœur (7 cœurs)", "lovestruck", "front", 0, 5, "once", 8, 2.0),
    ("Surpris", "surprise", "front", 0, 5, "once", 10, 1.6),
    ("Attrapé à la souris", "shock", "front", 1, 4, "pingpong", 8, 2.0),
    ("Il réfléchit", "think", "three_quarter", 0, 5, "once", 4, 2.4),
    ("Grognon", "angry", "front", 0, 5, "once", 8, 2.0),
    ("Il boude", "sad", "front", 0, 5, "loopfrom3", 3, 3.0),
    ("Au coin", "sad", "back", 0, 5, "pingpong", 2, 2.5),
    ("Il s'endort", "sleepy_sit", "front", 0, 5, "loopfrom3", 2.5, 3.5),
    ("Il danse", "joy", "front", 3, 5, "pingpong", 6, 1.6),
    ("Il danse (suite)", "sing", "back", 0, 5, "loop", 5, 1.6),
]


def frame_at(first, last, mode, fps, t):
    n = last - first + 1
    idx = int(t * fps)
    if mode == "once":
        rel = min(idx, n - 1)
    elif mode == "pingpong":
        period = 2 * n - 2
        i = idx % period
        rel = i if i < n else period - i
    elif mode == "loopfrom3":
        rel = idx if idx < n else 3 + (idx - n) % (n - 3)
    else:
        rel = idx % n
    return first + rel


def main(out):
    font = ImageFont.truetype("DejaVuSans.ttf", 15)
    frames = []
    for label, name, direction, first, last, mode, fps, dur in SCENES:
        clip = CLIPS[name]
        d = clip["directions"][direction]
        k = DISPLAY / REF * clip["scale"] / 1.15
        imgs = [Image.open(SKIN / f).convert("RGBA") for f in d["frames"]]
        imgs = [im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS) for im in imgs]
        for i in range(int(dur * FPS)):
            t = i / FPS
            im = imgs[frame_at(first, last, mode, fps, t)]
            c = Image.new("RGBA", (W, H), (242, 245, 248, 255))
            c.alpha_composite(im, (round(W / 2 - im.width / 2), round(FLOOR - d["footY"] * im.height)))
            ImageDraw.Draw(c).text((W / 2, 22), label, font=font, fill=(90, 70, 50), anchor="mm")
            frames.append(c.convert("RGB").quantize(colors=128, method=Image.Quantize.MEDIANCUT))
    frames[0].save(out, save_all=True, append_images=frames[1:], duration=int(1000 / FPS), loop=0, disposal=1)
    print(f"{len(frames)} images -> {out}")


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else "apercu-clips.gif")
