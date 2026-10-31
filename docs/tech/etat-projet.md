# Shonen Clash — état du projet

Dernière mise à jour : 1er novembre 2026 (session de création).

## En une phrase

Fan game perso (jamais publié) de combat **arène 3D** mobile réunissant Dragon Ball, Naruto, Bleach et One Piece, avec un héros original fixe qui a sa propre histoire et sa progression. Unity 6 URP, Android d'abord (Galaxy S24), iOS plus tard.

## Décisions prises (ne pas rouvrir sans Kevin)

| Sujet | Décision |
|---|---|
| Univers | Fan game perso avec les vrais personnages des 4 licences, non publié sur les stores |
| Format | Arène 3D style Naruto Storm / Jump Force / DB Legends |
| Portée V1 | Solo (histoire + versus IA) + PvP local entre deux téléphones. Pas de PvP en ligne |
| Héros | Un héros original fixe, écrit par nous, progression par chapitres |
| Moteur | Unity 6000.6.3f1 + URP (même éditeur que KevChess, Check, Turbo Pattes) |
| Plateformes | Android + iOS déclarés ; tests Android seulement dans un premier temps |
| Monétisation | Aucune |
| Nom | Shonen Clash (nom de travail) |
| Héros | **Kevin Hoshino** (décidé le 1er novembre 2026) |
| Orientation | Paysage uniquement (autorotation gauche/droite, pas de portrait) |

## Chaîne technique

- Projet : `~/dev/shonen-clash`, template `com.unity.template.urp-blank`.
- Dépôt : GitHub privé `YANKAMKEVIN/shonen-clash`, branche `main`.
- Éditeur : `/Applications/Unity/Hub/Editor/6000.6.3f1` avec modules Android, iOS, Web.
- Packages au-delà du template : Cinemachine, Animation Rigging, Pipeline (`com.unity.pipeline`, pour piloter l'éditeur via `unity command`).
- Scripts de bootstrap headless dans `Assets/Editor/ProjectBootstrap/` (PackageInstaller, ProjectSaver). Inoffensifs tant qu'on ne les invoque pas ; supprimables plus tard.
- Build Android en batch : toujours passer `-buildTarget Android` (sinon URP retire des passes et le monde est invisible, cf. leçon KevChess).
- Test sur device : Galaxy S24 via `adb`.

## Documents

- `docs/gdd/concept-v1.md` : cadrage V1 (pitch, combat, roster, histoire, PvP local, DA et stratégie d'assets, architecture, jalons P0 à P4, risques).
- `docs/tech/etat-projet.md` : ce fichier.

## Fait

- [x] Cadrage concept, format, portée, moteur, plateformes.
- [x] Module iOS ajouté à l'éditeur 6000.6.3f1.
- [x] Projet créé, dépôt GitHub privé créé et lié.
- [x] GDD V1 rédigé.

## Prochaine tâche

**P0 — prototype « deux capsules » sur le S24** : scène d'arène plate, deux combattants placeholders, lock caméra Cinemachine, déplacement stick virtuel, dash, attaque légère, garde, barres de vie, timer, écran de victoire. Critère : jouable au doigt sur le S24 à 60 fps stables.

Nom du héros et orientation sont tranchés (voir tableau). P0 en cours.

## Prompt de reprise (à copier dans une session neuve)

```
Projet Shonen Clash dans ~/dev/shonen-clash (Unity 6000.6.3f1, URP, Android/S24).
Lis docs/tech/etat-projet.md puis docs/gdd/concept-v1.md.
Prochaine tâche : jalon P0 (prototype deux capsules) décrit dans l'état-projet.
Respecte les décisions prises ; vérifie `unity status` avant d'éditer une scène.
```
