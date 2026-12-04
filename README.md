# Shonen Clash

Jeu de combat en arène 3D sur mobile, dans un univers original : quatre mondes (les Cimes d'Ambre, le Val des Lanternes, la Cité des Cloches et l'Archipel des Marées) autour d'un
héros original, Kevin Hoshino. Unity 6 (6000.6.3f1) + URP, Android d'abord, iOS ensuite. Histoire en 6 chapitres, modes
Arcade / Survie / Entraînement, IA à 3 niveaux, PvP local Wi-Fi entre deux téléphones.

L'état détaillé, les décisions et la prochaine tâche sont dans [`docs/tech/etat-projet.md`](docs/tech/etat-projet.md).

## Lancer les tests (sans Unity)

Le noyau du jeu est du C# pur (`Assets/ShonenClash/Core`) testé hors moteur avec NUnit :

```bash
dotnet test tests/ShonenClash.Tests --nologo                          # suite complète (~30 s)
SHONEN_TEST_CULTURE=fr-FR dotnet test tests/ShonenClash.Tests --nologo   # même suite en culture française
dotnet build tests/ShonenClash.Core.Std --nologo                     # le noyau compile dans le profil Unity (netstandard2.1, C# 9)
python3 tools/check-meta.py                                          # chaque fichier de Assets/ a son .meta
```

Sur le Mac, le dotnet du SDK embarqué dans Unity convient aussi, et `tools/csc-check.sh` compile Core, Game et Editor
avec les références de Unity en 2 s. La CI (`.github/workflows/tests.yml`) enchaîne ces vérifications ; un rapport
d'équilibrage de l'IA tourne chaque semaine (`ai-report.yml`).

## Structure

```
Assets/ShonenClash/
  Core/     C# pur, sans UnityEngine : combat (FighterModel, MatchModel, SetModel), IA, réseau, progression, histoire, modes
  Game/     Unity : arène, HUD, menus, visuels, audio, ponts des modes et du réseau (tout est construit par code)
  Editor/   BuildScript (Setup, builds Android / Mac / iOS), import des modèles, icônes
tests/
  ShonenClash.Tests/      tests NUnit du noyau (+ rapports d'équilibrage « Explicit »)
  ShonenClash.Core.Std/   compilation du noyau en netstandard2.1
tools/      csc-check.sh, check-meta.py, chaîne VRoid (vrm-to-fbx.py)
docs/       gdd/ (cadrage), tech/ (état, API du noyau, frame data, assets), story/ (bible, scripts), qa/ (relevés de test)
```

Chaque dossier du code a son README (API, branchement côté Unity). `docs/tech/core-api.md` décrit le noyau,
`docs/tech/frame-data.md` les timings de chaque coup, `docs/a-faire-mac.md` ce qui reste à faire ou vérifier dans Unity.

## Documents

- [`docs/gdd/concept-v1.md`](docs/gdd/concept-v1.md) : game design V1.
- [`docs/story/bible.md`](docs/story/bible.md) : univers, héros, règles d'écriture.
- [`docs/tech/assets.md`](docs/tech/assets.md) : assets tiers et leurs licences (crédits en jeu : `Core/Ux/Credits.cs`).
