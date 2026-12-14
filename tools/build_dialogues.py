"""Convertit docs/dialogues-colvert.md en src/Colvert.Core/Dialogue/dialogues.json.

Usage : python3 tools/build_dialogues.py

Chaque catégorie est une liste d'« entrées » ; une entrée est une suite de bulles
(le plus souvent une seule). Les phrases trop longues pour une bulle (> 90 caractères)
sont coupées en deux bulles à une fin de phrase.
"""
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SOURCE = ROOT / "docs" / "dialogues-colvert.md"
TARGET = ROOT / "src" / "Colvert.Core" / "Dialogue" / "dialogues.json"
MAX = 90

# Titre en gras (début) -> catégorie
BOLD = [
    ("Palier 1", "pester1"), ("Palier 2", "pester2"), ("Palier 3", "pester3"),
    ("Il a faim", "hungry"), ("Il est fatigué", "sleepy"),
    ("Tu le caresses", "petted"), ("Tu le nourris", "fed"), ("Tu joues à la balle", "ball"),
    ("Tu cliques sur lui", "click"), ("Trop de clics", "click_spam"), ("Tu l'attrapes", "grabbed"),
    ("Tu le réveilles la nuit", "woken"),
    ("Tu le chatouilles", "tickle"), ("Tu lui rapportes la balle", "ball_again"),
    ("Il en a assez de la balle", "ball_tired"), ("Tu tiens la nourriture trop haut", "food_tease"),
    ("Il attrape la nourriture", "food_catch"), ("Aïe", "ouch"),
    ("Cache-cache : il va se cacher", "hide_start"), ("Cache-cache : un indice", "hide_hint"),
    ("Cache-cache : tu l'as trouvé", "hide_found"), ("Cache-cache : tu ne l'as pas trouvé", "hide_timeout"),
    ("Il regarde la vue", "view"), ("Il passe devant ta fenêtre", "curious"),
    ("Au coin", "corner"), ("Il boude", "sulk"), ("Réconciliation", "reconcile"),
    ("Matin", "morning"), ("Midi", "noon"), ("Après-midi", "afternoon"), ("Soir", "evening"),
    ("Nuit", "night"), ("Ton retour", "return"), ("Retour après plusieurs jours", "return_long"),
    ("Tu écoutes de la musique", "music"), ("Tu tapes beaucoup", "typing"),
    ("Hiver", "winter"), ("Nouvel An", "newyear"), ("Ton anniversaire", "birthday_user"),
    ("Son anniversaire", "birthday_pet"), ("Il t'offre un cadeau", "gift"),
]

FED = [("Pomme :", "fed_apple"), ("Cookie :", "fed_cookie"), ("Gâteau :", "fed_cake"), ("(général)", "fed_any")]

LEVEL_UP = [
    "Oh ! J'ai l'impression qu'on est encore plus copains, {surnom}. Héhéhé !",
    "Mon cœur fait des petits bonds. C'est l'amitié… ou la faim. Les deux ?",
    "Tu sais quoi ? Je t'aime bien. Presque autant que les gâteaux. C'est beaucoup.",
    "Un cœur de plus ! Je vais le garder précieusement. Sous mon pull, héhéhé.",
]


def clean(text: str) -> str:
    text = text.strip()
    text = re.sub(r"\*\((.*?)\)\*\s*", "", text)          # *(didascalie)* → retirée
    text = re.sub(r"\*([^*]+)\*", r"(\1)", text)            # *soupir* → (soupir)
    return re.sub(r"\s+", " ", text).strip()


def split_bubbles(text: str) -> list[str]:
    if len(text) <= MAX:
        return [text]
    cuts = [m.end() for m in re.finditer(r"[.!?…](\s|$)", text) if m.end() < len(text)]
    if not cuts:
        cuts = [m.start() for m in re.finditer(r",\s", text)]
    best = min(cuts, key=lambda c: abs(c - len(text) / 2)) if cuts else len(text) // 2
    left, right = text[:best].strip(), text[best:].strip(" ,")
    return split_bubbles(left) + split_bubbles(right)


def main() -> None:
    lines = SOURCE.read_text(encoding="utf-8").splitlines()
    cats: dict[str, list[list[str]]] = {}
    stories: list[dict] = []
    letters: list[str] = []
    section = ""
    current: str | None = None
    story: dict | None = None
    letter: list[str] = []

    def add(cat: str, text: str) -> None:
        cats.setdefault(cat, []).append(split_bubbles(clean(text)))

    def flush_letter() -> None:
        nonlocal letter
        if letter:
            letters.append("\n".join(letter))
            letter = []

    for raw in lines:
        line = raw.rstrip()
        if line.startswith("## "):
            flush_letter()
            section = line[3:]
            current, story = None, None
            if section.startswith("2."):
                current = "thoughts"
            continue

        if section.startswith("1."):
            m = re.match(r"\*\*(.+)\*\*$", line)
            if m:
                story = {"title": m.group(1), "lines": []}
                stories.append(story)
            elif story is not None and re.match(r"\d+\. ", line):
                for b in split_bubbles(clean(line.split(". ", 1)[1])):
                    story["lines"].append(b)
            continue

        if section.startswith("10."):
            if line.startswith(">"):
                letter.append(line.lstrip("> ").rstrip())
            elif not line.strip():
                flush_letter()
            continue

        if section.startswith("11."):
            m = re.match(r"\d+\. (.*)", line)
            if m:
                add("intro", m.group(1))
            continue

        m = re.match(r"\*\*(.+?)\*\*", line)
        if m:
            title = m.group(1)
            current = next((c for t, c in BOLD if title.startswith(t)), None)
            continue

        if current and line.startswith("- "):
            text = line[2:]
            if current == "fed":
                for prefix, cat in FED:
                    if text.startswith(prefix):
                        add(cat, text[len(prefix):])
                        break
            else:
                add(current, text)
    flush_letter()

    for text in LEVEL_UP:
        add("level_up", text)

    data = {
        "categories": {k: v for k, v in sorted(cats.items())},
        "stories": stories,
        "letters": letters,
    }
    TARGET.parent.mkdir(parents=True, exist_ok=True)
    TARGET.write_text(json.dumps(data, ensure_ascii=False, indent=1), encoding="utf-8")
    longest = max((len(b) for es in cats.values() for e in es for b in e), default=0)
    print(f"{len(cats)} catégories, {len(stories)} histoires, {len(letters)} lettres, bulle la plus longue : {longest}")


if __name__ == "__main__":
    main()
