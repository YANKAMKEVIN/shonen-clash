#!/usr/bin/env python3
"""Régénère les scripts lisibles des quatre arcs (docs/story/arcN-*.md) à partir du code
(Assets/ShonenClash/Core/Story/Arc*Content.cs), pour que les deux ne divergent jamais.

    python3 -I tools/story-docs.py            # écrit les quatre fichiers
    python3 -I tools/story-docs.py --check    # code de sortie 1 si un fichier n'est pas à jour
"""
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
SRC = ROOT / "Assets/ShonenClash/Core/Story"
OUT = ROOT / "docs/story"
ARCS = [
    ("Arc1AmbreContent.cs", "arc1-cimes-ambre.md"),
    ("Arc2LanternesContent.cs", "arc2-val-lanternes.md"),
    ("Arc3ClochesContent.cs", "arc3-cite-cloches.md"),
    ("Arc4MareesContent.cs", "arc4-archipel-marees.md"),
]
EMOTIONS = {"Neutral": "Neutre", "Anger": "Colère", "Joy": "Joie", "Surprise": "Surprise",
            "Determination": "Détermination", "Pain": "Douleur"}
LEVELS = {"Easy": "Facile", "Normal": "Normal", "Hard": "Difficile"}
STR = r'"((?:[^"\\]|\\.)*)"'


def strings(text):
    """Chaînes littérales d'un fragment, les concaténations « "a" + "b" » réunies."""
    joined = re.sub(r'"\s*\+\s*"', "", text)
    return [m.replace('\\n', " / ").replace('\\"', '"') for m in re.findall(STR, joined)]


def split_nodes(body):
    """Découpe la liste de nœuds en (commentaire, source) au niveau d'indentation des nœuds."""
    nodes, comment, current = [], "", []
    for line in body.split("\n"):
        if re.match(r" {16}// ", line):
            if current:
                nodes.append((comment, "\n".join(current)))
                current = []
            comment = line.strip()[3:]
            continue
        if re.match(r" {16}(new \w+Node\(|Battle\(|AsBoss\()", line) and current:
            nodes.append((comment, "\n".join(current)))
            current = []
        if line.strip():
            current.append(line)
    if current:
        nodes.append((comment, "\n".join(current)))
    return nodes


def battle(src):
    m = re.search(r'Battle\("(\w+)", "(\w+)", "([^"]+)", AiLevel\.(\w+)', src)
    node_id, model, name, level = m.groups()
    timer = re.search(r"TimerSeconds = (\d+)f", src)
    factor = re.search(r"OpponentDamageFactor = ([\d.]+)f", src)
    head = src[m.end():].split("phase2HpRatio")[0]
    hints = [s for s in strings(head)]
    return node_id, model, name, LEVELS[level], timer.group(1) if timer else None, factor.group(1) if factor else None, hints


def render(source_name):
    text = (SRC / source_name).read_text(encoding="utf-8")
    chapter = re.search(r'return new Chapter\(ChapterId, "([^"]+)", StoryUniverse\.\w+, Arena, (\d+),\s*"([^"]+)"', text)
    title, cap, summary = chapter.groups()
    chapter_id = re.search(r'ChapterId = "(\w+)"', text).group(1)
    arena = re.search(r'const string Arena = "(\w+)"', text).group(1)
    body = text[text.index("var nodes = new List<StoryNode>"):text.index("return new Chapter(")]
    body = body[body.index("{") + 1:body.rindex("};")]
    out = [f"# {title}", "",
           f"Id `{chapter_id}` — arène `{arena}` — niveau du héros plafonné à **{cap}**. "
           f"Généré depuis `Assets/ShonenClash/Core/Story/{source_name}` par `tools/story-docs.py` : "
           "ne pas modifier à la main.", "", summary, ""]
    rows, sections = [], []
    for index, (comment, src) in enumerate(split_nodes(body), 1):
        if src.lstrip().startswith("new DialogueNode"):
            node_id = re.search(r'DialogueNode\("(\w+)"', src).group(1)
            rows.append((node_id, "Dialogue", comment.split(". ", 1)[-1]))
            sec = [f"## `{node_id}` — {comment.split('. ', 1)[-1]}", "", "| Locuteur | Émotion | Réplique |", "|---|---|---|"]
            for line in src.split("\n")[1:]:
                line = line.strip()
                if line.startswith("Narration("):
                    sec.append(f"| Narration | Neutre | {strings(line)[0]} |")
                elif line.startswith("Kevin("):
                    emotion = re.search(r"DialogueEmotion\.(\w+)", line).group(1)
                    sec.append(f"| Kevin | {EMOTIONS[emotion]} | {strings(line)[0]} |")
                elif line.startswith("Line("):
                    emotion = re.search(r"DialogueEmotion\.(\w+)", line).group(1)
                    name, said = strings(line)[0], strings(line)[1]
                    sec.append(f"| {name} | {EMOTIONS[emotion]} | {said} |")
            sections.append("\n".join(sec))
        elif src.lstrip().startswith("Battle("):
            node_id, model, name, level, timer, factor, hints = battle(src)
            extra = f", {timer} s" if timer else ""
            rows.append((node_id, "Combat", f"{name} (`{model}`, {level}{extra})"))
            sections.append(f"## `{node_id}` — {name}\n\n" + "\n".join(f"- Conseil : « {h} »" for h in hints))
        elif src.lstrip().startswith("AsBoss("):
            node_id, model, name, level, timer, factor, hints = battle(src)
            extra = (f", {timer} s" if timer else "") + (f", dégâts ×{factor.replace('.', ',')}" if factor else "")
            rows.append((node_id, "Boss", f"{name} (`{model}`, {level}{extra}, 2 phases)"))
            tail = src[src.index("phase2HpRatio"):]
            sig = re.search(r'signatureName: "([^"]+)"', tail).group(1)
            desc = strings(tail[tail.index("signatureDescription"):tail.index("telegraphSeconds")])[0]
            banner = re.search(r'banner: "([^"]+)"', tail).group(1)
            p2 = strings(tail[tail.index("phase2Hints"):])
            sec = [f"## `{node_id}` — {name} (boss)", ""]
            sec += [f"- Conseil : « {h} »" for h in hints]
            sec += [f"- Phase 2 à 50 % des PV, bandeau : « {banner} »", f"- Signature : **{sig}**. {desc}"]
            sec += [f"- Conseil de phase 2 : « {h} »" for h in p2]
            sections.append("\n".join(sec))
        elif src.lstrip().startswith("new RewardNode"):
            node_id, name = re.search(r'RewardNode\("(\w+)", "([^"]+)"', src).groups()
            desc = strings(src)[2]
            xp = re.search(r"xp: (\d+)", src).group(1)
            skill = re.search(r'unlockedSkillId: "(\w+)"', src).group(1)
            rows.append((node_id, "Récompense", f"`{skill}`, +{xp} XP"))
            sections.append(f"## `{node_id}` — {name}\n\n{desc} Compétence `{skill}`, +{xp} XP.")
        elif src.lstrip().startswith("new TutorialNode"):
            node_id, name = re.search(r'TutorialNode\("(\w+)", "([^"]+)"', src).groups()
            rows.append((node_id, "Tutoriel", name))
            sec = [f"## `{node_id}` — {name} (tutoriel)", ""]
            for step in re.finditer(r'new TutorialStep\(' + STR + r',\s*TutorialCondition\.(\w+)\(([^)]*)\), ' + STR, src):
                sec.append(f"- « {step.group(1)} » ({step.group(2)} {step.group(3)}) → « {step.group(4)} »")
            sections.append("\n".join(sec))
        elif src.lstrip().startswith("new ChapterEndNode"):
            node_id = re.search(r'ChapterEndNode\("(\w+)"', src).group(1)
            parts = strings(src)
            rows.append((node_id, "Fin", f"Vers `{parts[-1]}`"))
            sections.append(f"## `{node_id}` — {parts[1]}\n\n{parts[2]}")
    out += [f"## Séquence ({len(rows)} nœuds)", "", "| # | Id | Type | Contenu |", "|---|---|---|---|"]
    out += [f"| {i} | `{r[0]}` | {r[1]} | {r[2]} |" for i, r in enumerate(rows, 1)]
    out.append("")
    out.append("\n\n".join(sections))
    return "\n".join(out) + "\n"


def main():
    check = "--check" in sys.argv
    stale = []
    for source_name, doc_name in ARCS:
        content = render(source_name)
        target = OUT / doc_name
        if check:
            if not target.exists() or target.read_text(encoding="utf-8") != content:
                stale.append(doc_name)
        else:
            target.write_text(content, encoding="utf-8")
            print("écrit", target.relative_to(ROOT))
    if stale:
        print("pas à jour :", ", ".join(stale))
        sys.exit(1)


if __name__ == "__main__":
    main()
