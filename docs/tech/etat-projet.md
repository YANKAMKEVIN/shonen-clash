# Shonen Clash — état du projet

Dernière mise à jour : 1er novembre 2026 (jalon P0).

## En une phrase

Fan game perso (jamais publié) de combat **arène 3D** mobile réunissant Dragon Ball, Naruto, Bleach et One Piece, avec un héros original fixe, **Kevin Hoshino**, qui a sa propre histoire et sa progression. Unity 6 URP, Android d'abord, iOS plus tard.

## Décisions prises (ne pas rouvrir sans Kevin)

| Sujet | Décision |
|---|---|
| Univers | Fan game perso avec les vrais personnages des 4 licences, non publié sur les stores |
| Format | Arène 3D style Naruto Storm / Jump Force / DB Legends |
| Portée V1 | Solo (histoire + versus IA) + PvP local entre deux téléphones. Pas de PvP en ligne |
| Héros | **Kevin Hoshino**, héros original fixe, progression par chapitres (décidé le 1er novembre 2026) |
| Orientation | Paysage uniquement (autorotation gauche/droite, pas de portrait) |
| Moteur | Unity 6000.6.3f1 + URP (même éditeur que KevChess, Check, Turbo Pattes) |
| Plateformes | Android + iOS déclarés ; tests Android seulement dans un premier temps |
| Monétisation | Aucune |
| Nom | Shonen Clash (nom de travail) |

## Chaîne technique

- Projet : `~/dev/shonen-clash`, template `com.unity.template.urp-blank`.
- Dépôt : GitHub privé `YANKAMKEVIN/shonen-clash`, branche `main`.
- Éditeur : `/Applications/Unity/Hub/Editor/6000.6.3f1` avec modules Android, iOS, Web.
- Packages au-delà du template : Cinemachine 6.6, Animation Rigging 6.6, Pipeline (`com.unity.pipeline`, pour piloter l'éditeur via `unity command`).
- Identifiant : `com.kevinyankam.shonenclash`, version 0.1.0, Android IL2CPP ARM64, min SDK 26.
- Appareils : Galaxy S24 (`RFCX80Y0FVX`) quand il est branché, sinon Galaxy A17 (`R5GYB2R7W2Y`). `adb` : `~/Library/Android/sdk/platform-tools/adb`.

### Organisation du code

```
Assets/ShonenClash/
  Core/    ShonenClash.Core   C# pur, sans UnityEngine : Planar, FighterIntent/IIntentSource,
                              FighterStats, FighterModel (FSM), CombatResolver, MatchModel, SimpleAi
  Game/    ShonenClash.Game   Unity :
    *.cs (racine)             GameBootstrap (lit GameSession, construit arène + persos du roster + caméra + HUD,
                              AiFactory, OnMatchCreated), MatchManager (SetModel à pas fixe dans Update,
                              événements -> retours, pause, fin de set, SimulationEnabled pour le client PvP),
                              FighterController (mannequin + animateur, aura, traînée, ApplyExternalState),
                              PlayerIntentSource (Input System : stick, ATK, DASH, GARDE, T1-T3, ULTI),
                              ArenaCamera (Cinemachine, recul sur projectiles), PerfLogger (fps, draw calls),
                              AutotestRunner, PreviewRunner, CharacterDef (SO, inutilisé depuis P1)
    Combat/                   ProjectileView (boules / rayons, pool), UltimateDirector (cinématique d'ultime :
                              séquenceur piloté par CinematicProgress, caméra dédiée, ralenti de rendu),
                              CombatEventRouter (MatchEvent -> VFX, sons, vibrations, HUD), FighterSetup
                              (techniques équipées, facteurs PV/dégâts), Haptics, CombatPalette
    Hud/                      HudController (barres, ultime 3 crans, garde, combo/rang, timer, bannières,
                              bandeau d'ultime, pause, résultat ; ShowBanner/ShowHint/SetControlsVisible),
                              FighterPanel, TouchControls (stick flottant FloatingStick, ATK/DASH/GARDE,
                              T1-T3, ULTI), UiKit (namespace ShonenClash.Game.Ui)
    Visual/                   mannequin procédural (MannequinRig, MannequinAnimator, MannequinActionMapper…)
    Art/                      shaders toon, ArenaBuilder/ArenaTheme, HitVfx, AuraFactory, EnergyBeam
    Audio/                    sons synthétisés (AudioDirector, SfxId)
    Flow/                     GameSession (contrat menu <-> arène), MenuShell, MenuBootstrap
  Editor/  ShonenClash.Editor BuildScript (Setup, BuildAndroid, BuildMac)
  Scenes/Arena.unity          un seul objet « ShonenClash » avec GameBootstrap + matériau de référence
  Materials/Base.mat          URP Lit de référence (garantit le shader dans le build)
Assets/Editor/ProjectBootstrap/  scripts de bootstrap headless (packages, import) ; inoffensifs
tests/ShonenClash.Tests/    NUnit sur Core, hors Unity (dotnet test)
```

Principe : **couche d'intentions** commune. Joueur tactile, IA et (plus tard) réseau produisent un `FighterIntent` par tick fixe (1/60 s) ; `FighterModel` ne sait pas qui le pilote. Les positions réelles passent par `CharacterController` et sont renvoyées au modèle.

### Commandes

```bash
# Tests du noyau (dotnet du SDK embarqué dans Unity)
DOTNET=/Applications/Unity/Hub/Editor/6000.6.3f1/Unity.app/Contents/Resources/Scripting/DotNetSdk/dotnet
(cd tests/ShonenClash.Tests && $DOTNET test --nologo -v q)

# Configuration + compilation headless
U=/Applications/Unity/Hub/Editor/6000.6.3f1/Unity.app/Contents/MacOS/Unity
$U -batchmode -nographics -quit -projectPath ~/dev/shonen-clash -executeMethod ShonenClash.EditorTools.BuildScript.Setup -logFile Logs/setup.log

# Build macOS + autotest (deux IA, captures, results.json, code de sortie 0/1)
$U -batchmode -quit -projectPath ~/dev/shonen-clash -buildTarget OSXUniversal -executeMethod ShonenClash.EditorTools.BuildScript.BuildMac -logFile Logs/build-mac.log
"Builds/macOS/ShonenClash.app/Contents/MacOS/Shonen Clash" -shonen-autotest ~/dev/shonen-clash/Logs/autotest-N -logFile ~/dev/shonen-clash/Logs/autotest-N.log -screen-width 1920 -screen-height 1080

# Build Android + installation
$U -batchmode -quit -projectPath ~/dev/shonen-clash -buildTarget Android -executeMethod ShonenClash.EditorTools.BuildScript.BuildAndroid -logFile Logs/build-android.log
~/Library/Android/sdk/platform-tools/adb -s <serial> install -r Builds/Android/ShonenClash.apk
~/Library/Android/sdk/platform-tools/adb -s <serial> shell am start -n com.kevinyankam.shonenclash/com.unity3d.player.UnityPlayerGameActivity
~/Library/Android/sdk/platform-tools/adb -s <serial> logcat -s Unity | grep ShonenClash   # fps toutes les 5 s, fin de round
```

Options de lancement (ignorées quand le menu a configuré `GameSession`) :
- `-shonen-ai easy|normal|hard` : niveau de l'IA adverse (P2).
- `-shonen-p1 <id>`, `-shonen-p2 <id>` : persos du roster (défaut `kevin` contre `goku`).
- `-shonen-arena <id>` : `noyau` (défaut), `terres_ki`, `foret_ninja`, `soul_society`, `pont_navire`.
- `-shonen-autotest <dossier>` : deux IA du roster sur un set complet accéléré ×3, captures (`01-intro`, `02-combat`,
  `03-technique`, `04-ultime` si une cinématique survient, `05-resultat`), `results.json` (ok, erreurs, vainqueur, manches,
  techniques, ultimes lancés/réussis, cinématiques, fps min, draw calls max) et code de sortie 0/1.
- `-shonen-preview <dossier>` : captures des 5 arènes et des mannequins, sans combat.
- Endurance (critère P2, 20 combats) : Mac `-shonen-autotest-soak -shonen-fights 20 -shonen-autotest <dossier>`
  (+ `-shonen-ai`, `-shonen-speed 1|2|3`, défaut 3) ; Android : écrire `soak fights:20 ai:normal speed:1` dans
  `files/autotest.txt` du dossier de l'app (`adb push autotest.txt /sdcard/Android/data/com.kevinyankam.shonenclash/files/`),
  relancer l'app ; résultat `files/autotest-soak/soak-results.json` (`adb pull`), logs `[ShonenClash][Soak]`.

Clavier sur Mac : WASD ou flèches = déplacement, J = attaque (maintenir = coup lourd), K = dash (pendant un hitstun :
substitution), L = garde, U / I / O = techniques T1 / T2 / T3, P = ultime.

### Pièges connus

- En batchmode, toujours passer `-buildTarget` : `BuildScript` s'arrête (code 3) si la cible active ne correspond pas (sinon URP retire des passes de shaders, monde invisible sur mobile).
- `Handheld.Vibrate()` n'existe que sous `UNITY_ANDROID || UNITY_IOS` : garder le `#if`.
- Une `Image` uGUI sans sprite ignore le mode `Filled` : les barres utilisent un sprite blanc.
- Cinemachine 3 : `BindingMode` vit dans `Unity.Cinemachine.TargetTracking`.
- L'exécutable Mac s'appelle `Shonen Clash` (avec espace) dans le bundle.

## Documents

- `docs/gdd/concept-v1.md` : cadrage V1 (pitch, combat, roster, histoire, PvP local, DA et stratégie d'assets, architecture, jalons P0 à P4, risques).
- `docs/qa/p0-playtest.md` : relevé de test du jalon P0 sur appareil (A17, 1er novembre 2026).
- `docs/tech/etat-projet.md` : ce fichier.

## Fait

- [x] Cadrage concept, format, portée, moteur, plateformes ; GDD V1.
- [x] Projet créé, dépôt GitHub privé, module iOS, packages.
- [x] **P0 noyau** : FSM de combat (neutre, dash, attaque en chaîne de 3, garde, hitstun, mort), buffer d'inputs, endurance, résolution des coups par portée et cône, round avec intro/timer/KO/égalité, IA basique à 3 niveaux. 26 tests NUnit verts.
- [x] **P0 Unity** : arène, capsules, caméra lock Cinemachine, HUD (barres, timer, bannières, résultat, Rejouer), stick + ATK/DASH/GARDE tactiles, vibration sur coup, autotest Mac vert (deux IA, 0 erreur, 60 fps).
- [x] **P0 appareil** : APK installé sur le Galaxy A17, 60 fps (min 59), stick/ATK/DASH/GARDE/Rejouer vérifiés par touches simulées et captures, aucune exception (voir `docs/qa/p0-playtest.md`). Reste le ressenti au doigt par Kevin et la même passe sur le S24.

## Prochaine tâche

Terminer la recette P0 sur appareil (S24 dès qu'il est branché), noter le ressenti tactile, puis **P1** : un vrai personnage animé (Mixamo/VRoid), combo au sol avec animations, une technique, un ultime Timeline, jauges d'énergie et d'ultime, VFX de base.

## Prompt de reprise (à copier dans une session neuve)

```
Projet Shonen Clash dans ~/dev/shonen-clash (Unity 6000.6.3f1, URP, Android).
Lis docs/tech/etat-projet.md (chaîne de build, pièges), docs/qa/p0-playtest.md, puis docs/gdd/concept-v1.md.
Prochaine tâche : voir « Prochaine tâche » dans l'état-projet.
Respecte les décisions prises ; lance les tests dotnet et l'autotest Mac avant tout build Android.
```
