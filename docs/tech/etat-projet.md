# Shonen Clash — état du projet

Dernière mise à jour : 4 décembre 2026 (refonte d'identité visuelle « planche de manga », v0.3.0, 678 tests ; détails dans `docs/tech/identite-visuelle.md`). Avant : 23 novembre 2026 (main : P1 → P4, « suite », « finition 1 », chaîne VRoid, ux15 et suite fusionnées ; branche `claude/idees-50` en relecture). Historique : P1 → P4 validé au doigt par Kevin ; la finition 1 et ux15 attendent ses essais au doigt.

## En une phrase

Jeu de combat **arène 3D** mobile dans un univers original (quatre Éclats : les Cimes d'Ambre, le Val des Lanternes, la Cité des Cloches et l'Archipel des Marées), avec un héros original fixe, **Kevin Hoshino**, qui a sa propre histoire et sa progression. Unity 6 URP, Android d'abord, iOS plus tard.

## Décisions prises (ne pas rouvrir sans Kevin)

| Sujet | Décision |
|---|---|
| Univers | **Univers original** (décision de Kevin du 30 novembre 2026) : quatre Éclats et huit champions créés pour le jeu, voir `docs/story/bible.md`. Les modèles 3D provisoires restent à remplacer (lot 3) avant toute publication |
| Format | Arène 3D style Mio Storm / Jump Force / DB Legends |
| Portée V1 | Solo (histoire + versus IA) + PvP local entre deux téléphones. Pas de PvP en ligne |
| Héros | **Kevin Hoshino**, héros original fixe, progression par chapitres (décidé le 1er novembre 2026) |
| Orientation | Paysage uniquement (autorotation gauche/droite, pas de portrait) |
| Moteur | Unity 6000.6.3f1 + URP (même éditeur que KevChess, Check, Turbo Pattes) |
| Plateformes | Android + iOS déclarés ; tests Android seulement dans un premier temps |
| Monétisation | Aucune |
| Nom | Shonen Clash (nom de travail) |
| Ultime au gong | Un ultime qui touche sur le tick du gong ne compte pas (21-22 nov.) |
| Ultimes simultanés | Deux ultimes qui touchent sur le même tick passent tous les deux, l'un après l'autre ; K.O. jugé après les deux (23 nov.) |
| Charge de ki | Bouton dédié « KI », maintenu (pas GARDE + stick bas) (23 nov.) |
| Saisie | ATK pendant GARDE (23 nov.) |
| Esquive parfaite | Enseignée au tutoriel de l'arc 3 (Cloches) (23 nov.) |

Décisions prises **en l'absence de Kevin** pendant l'exécution autonome P1 → P4 (à confirmer à son retour), détaillées dans `docs/tech/plan-p1-p4.md` : mannequins procéduraux au lieu de Mixamo/VRoid, pas de combat aérien en V1, roster versus entièrement débloqué, forme finale du héros en histoire seulement, aucune voix et sons synthétisés, réseau UDP maison (autorité de l'hôte), versus en 2 manches gagnantes / histoire en 1 manche, tout le texte en français, deux scènes (Menu, Arena) construites par code.

## Chaîne technique

- Projet : `~/dev/shonen-clash`, template `com.unity.template.urp-blank`.
- Dépôt : GitHub privé `YANKAMKEVIN/shonen-clash`, branche `main`.
- Éditeur : `/Applications/Unity/Hub/Editor/6000.6.3f1` avec modules Android, iOS, Web.
- Packages au-delà du template : Cinemachine 6.6, Animation Rigging 6.6, Pipeline (`com.unity.pipeline`, pour piloter l'éditeur via `unity command`).
- Identifiant : `com.kevinyankam.shonenclash`, version 0.1.0, Android IL2CPP ARM64, min SDK 26, permission Internet forcée + permissions Wi-Fi/multicast injectées dans le manifeste au build (`Editor/AndroidManifestPermissions.cs`).
- Appareils : Galaxy S24 (`RFCX80Y0FVX`) quand il est branché, sinon Galaxy A17 (`R5GYB2R7W2Y`). `adb` : `~/Library/Android/sdk/platform-tools/adb`. L'A17 est partagé avec la session KeRush : demander avant de l'utiliser longtemps.
- **Machine : 8 Go de RAM** → un seul éditeur Unity à la fois. Les agents ne lancent jamais Unity : ils compilent avec `tools/csc-check.sh` (Roslyn + fichiers .rsp générés par Unity, 2 s) et travaillent dans des worktrees git ; l'orchestrateur fusionne, génère les `.meta` (Setup), construit et pousse.

### Organisation du code

```
Assets/ShonenClash/
  Core/    ShonenClash.Core   C# pur, sans UnityEngine (tests dotnet hors Unity)
    *.cs                      Planar, FighterIntent/IIntentSource, FighterStats, FighterState/FighterView,
                              FighterModel (FSM : neutre, dash, chaîne légère, coup lourd, garde, garde parfaite,
                              garde brisée, hitstun, projection/relevée, technique, ultime, substitution, mort),
                              TechniqueDef (Projectile/Zone/Rush), ProjectileModel, CombatResolver, MatchModel
                              (round, projectiles, cinématique d'ultime, événements), SetModel (manches, mort subite),
                              MatchEvent, CharacterData + Roster (9 persos + 2 boss), HeroTechniques (arbre du héros),
                              HeroSkillEffects (effets réels des compétences : aura, forme libérée, Marée, forme finale…),
                              SimpleAi (repli)
    Ai/                       ArchetypeAi (5 archétypes × 3 niveaux, boss phase 2), AiSettings, AiLevelTuning (réglages par
                              niveau/perso issus de l'outil AiLevelTuner), MatchSimulator (lots)
    Net/                      UdpChannel/LoopbackNetwork, NetProtocol/NetWriter/NetReader, IntentCodec, NetMatchState,
                              NetStateBuilder, HostSession/ClientSession, StateInterpolator, LanDiscovery/LanBeacon
    Progression/              PlayerProfile, XpCurve, LevelCaps, XpRewards, SkillTree, ISaveStore, ProfileSerializer
                              (JSON maison), ProfileRepository
    Modes/                    ArcadeLadder, SurvivalRun, ArcadeScore (logique pure des modes Arcade/Survie)
    Story/                    StoryCatalog (6 chapitres : prologue, arcs 1 à 4, final ; un fichier *Content.cs chacun),
                              nœuds (Dialogue, Battle, Tutorial, Reward, ChapterEnd), StorySession, TutorialEvaluator,
                              TrainingDummyIntent
  Game/    ShonenClash.Game   Unity, tout construit par code
    *.cs (racine)             GameBootstrap (lit GameSession, construit arène + persos + caméra + HUD, AiFactory,
                              OnMatchCreated), MatchManager (pas fixe dans Update, événements, pause, fin de set,
                              SimulationEnabled), FighterController (mannequin, aura, traînée, ApplyExternalState),
                              PlayerIntentSource (stick, ATK, DASH, GARDE, T1-T3, ULTI ; substitution = DASH en hitstun),
                              ArenaCamera, PerfLogger, AutotestRunner, PreviewRunner
    Combat/                   ProjectileView, UltimateDirector (séquenceur de cinématique), CombatEventRouter,
                              FighterSetup, Haptics, CombatPalette, FeelDirector + FeelSettings (hit-stop visuel,
                              secousses, ralenti K.O., plans d'intro/victoire ; FeelSettings.Enabled pour tout couper)
    Hud/                      HudController (miroir pour le slot B, zones sûres), FighterPanel, TouchControls, HudKit
    Visual/                   Mixamo* (rig humanoïde : MixamoRig, MixamoAnimator, MixamoClipSet/Map, fabrique, aperçu) ;
                              mannequin procédural v2 (MannequinRig + Parts + Hair, MannequinFace (7 expressions),
                              PoseLibrary, MannequinAnimator, CharacterLook, MannequinPreview)
    Art/                      ToonMaterials, ArenaBuilder/ArenaTheme (5 thèmes), HitVfx, AuraFactory, EnergyBeam
    Audio/                    SfxSynth, SfxBank (25 effets), AudioDirector ; MusicScore/MusicThemes/MusicSynth/MusicDirector
                              (musique composée : leitmotiv de Kevin, 7 boucles + 2 jingles, intensité selon les PV)
    Flow/                     GameSession (contrat menu <-> arène), MenuShell (registre d'écrans), MenuBootstrap,
                              UiKit, HomePanel, SelectPanel, OptionsPanel, LastFightPanel, MenuPrefs, MenuBackground,
                              LoadingOverlay + SceneFlow (fondu de chargement)
    Modes/                    panneaux Arcade/Survie/Entraînement et leurs ponts d'arène (ModeBridge), résultats
    Save/                     PlayerPrefsSaveStore
    Story/                    StoryRunner (directeur), StoryPanel (6 chapitres, rejeu), DialogueBox, StoryScreens
                              (carte-titre, récompense, fin d'histoire), StoryBattleBridge (tutoriel, indices, boss 2 phases,
                              compétences du héros), StoryReplay, StoryAutotest
    Net/                      NetRunner, LocalPvpPanel, NetMatchBridge (hôte/client dans l'arène), NetAutotest,
                              LocalNetworkInfo
  Editor/  ShonenClash.Editor BuildScript (Setup, BuildAndroid, BuildMac, BuildIosSimulator/Device, scènes, matériaux de
                              référence des shaders), Branding (icônes générées par code, splash), AndroidManifestPermissions
  Branding/                   icônes PNG générées (1024/512/192/48, adaptative Android)
  Shaders/                    Toon (cel + contour), Aura, EnergyBeam, Sky ; 6 thèmes d'arène dont « Le Noyau fissuré » (final)
  Resources/ShaderRefs/       matériaux qui référencent les shaders maison (anti-stripping au build)
  Scenes/Menu.unity, Arena.unity   un objet chacune (MenuBootstrap, GameBootstrap)
  Materials/Base.mat          URP Lit de référence
docs/                         gdd/, tech/ (etat-projet, plan-p1-p4, core-api), qa/, story/ (bible, scripts)
tests/ShonenClash.Tests/      NUnit sur Core et la table des modèles (511 tests sur main, 639 avec claude/idees-50), tests « Explicit » d'équilibrage IA
tests/ShonenClash.Core.Std/   compilation du noyau en netstandard2.1 (profil Unity) — branche claude/idees-50
tools/csc-check.sh            compilation Roslyn sans Unity (Core, Game, Editor)
```

Principe : **couche d'intentions** commune. Joueur tactile, IA et réseau produisent un `FighterIntent` par tick fixe (1/60 s) ; `FighterModel` ne sait pas qui le pilote. Le client PvP ne simule pas : il envoie ses intentions et affiche les états de l'hôte. Les README de chaque dossier décrivent l'API ; `docs/tech/core-api.md` décrit le noyau.

### Commandes

```bash
# Tests du noyau (dotnet du SDK embarqué dans Unity)
DOTNET=/Applications/Unity/Hub/Editor/6000.6.3f1/Unity.app/Contents/Resources/Scripting/DotNetSdk/dotnet
(cd tests/ShonenClash.Tests && $DOTNET test --nologo -v q)

# Compilation sans Unity (2 s) — à lancer avant chaque commit
tools/csc-check.sh            # Core, Game, Editor

# Configuration + import + métas (seul moment où Unity tourne en dehors des builds)
U=/Applications/Unity/Hub/Editor/6000.6.3f1/Unity.app/Contents/MacOS/Unity
$U -batchmode -nographics -quit -projectPath ~/dev/shonen-clash -executeMethod ShonenClash.EditorTools.BuildScript.Setup -logFile Logs/setup.log

# Build macOS, puis autotests (code de sortie 0/1, results.json + captures dans le dossier)
$U -batchmode -quit -projectPath ~/dev/shonen-clash -buildTarget OSXUniversal -executeMethod ShonenClash.EditorTools.BuildScript.BuildMac -logFile Logs/build-mac.log
APP="Builds/macOS/ShonenClash.app/Contents/MacOS/Shonen Clash"
"$APP" -shonen-autotest ~/dev/shonen-clash/Logs/autotest-N -logFile ~/dev/shonen-clash/Logs/autotest-N.log -screen-width 1920 -screen-height 1080 -screen-fullscreen 0
"$APP" -shonen-preview ~/dev/shonen-clash/Logs/preview-N ...            # captures des 5 arènes + mannequins
"$APP" -shonen-story-autotest ~/dev/shonen-clash/Logs/story-N -shonen-story-chapter all ...   # prologue + arc 1
"$APP" -shonen-net-autotest host -shonen-net-out ~/dev/shonen-clash/Logs/net-N [-shonen-net-rematch] ...   # hôte PvP

# Build iOS (simulateur) : projet Xcode puis compilation et lancement
$U -batchmode -quit -projectPath ~/dev/shonen-clash -buildTarget iOS -executeMethod ShonenClash.EditorTools.BuildScript.BuildIosSimulator -logFile Logs/build-ios-sim.log
(cd Builds/iOS-sim && xcodebuild -project Unity-iPhone.xcodeproj -scheme Unity-iPhone -sdk iphonesimulator -configuration Debug -derivedDataPath ~/dev/shonen-clash/Logs/ios-dd -destination 'generic/platform=iOS Simulator' CODE_SIGNING_ALLOWED=NO build)
xcrun simctl boot <udid> ; xcrun simctl install <udid> Logs/ios-dd/Build/Products/Debug-iphonesimulator/ShonenClash.app ; xcrun simctl launch <udid> com.kevinyankam.shonenclash

# Build Android + installation
$U -batchmode -quit -projectPath ~/dev/shonen-clash -buildTarget Android -executeMethod ShonenClash.EditorTools.BuildScript.BuildAndroid -logFile Logs/build-android.log
ADB=~/Library/Android/sdk/platform-tools/adb
$ADB -s <serial> install -r Builds/Android/ShonenClash.apk
$ADB -s <serial> shell am start -n com.kevinyankam.shonenclash/com.unity3d.player.UnityPlayerGameActivity
$ADB -s <serial> logcat -s Unity | grep ShonenClash

# Modes de test sur téléphone (pas d'arguments sur Android : fichier lu puis supprimé au lancement)
$ADB -s <serial> shell "echo 'join:192.168.1.124 rematch' > /sdcard/Android/data/com.kevinyankam.shonenclash/files/net-autotest.txt"
$ADB -s <serial> pull /sdcard/Android/data/com.kevinyankam.shonenclash/files/net-results.json
```

Options de lancement de l'arène : `-shonen-ai easy|normal|hard`, `-shonen-p1 <id>`, `-shonen-p2 <id>`, `-shonen-arena <id>`.
Endurance (critère P2) : Mac `-shonen-autotest-soak -shonen-fights 20 -shonen-autotest <dossier> [-shonen-speed 1|2|3]` ; Android : fichier `files/autotest.txt` contenant `soak fights:20 ai:normal speed:1`, résultats dans `files/autotest-soak/soak-results.json` (`adb pull`).
Clavier sur Mac : WASD/flèches = déplacement, J = attaque (maintenir = coup lourd), K = dash (substitution en hitstun), L = garde, U/I/O = techniques, P = ultime.

### Pièges connus

- En batchmode, toujours passer `-buildTarget` : `BuildScript` s'arrête (code 3) si la cible active ne correspond pas (sinon URP retire des passes de shaders, monde invisible sur mobile).
- **Shaders maison** : ne pas les mettre dans « Always Included Shaders » (le build échoue à écrire `unity_builtin_extra`, assertion `m_LockCount`). Ils sont référencés par des matériaux sous `Resources/ShaderRefs/` créés par `Setup`.
- Le `.gitignore` Unity ignore `*.csproj` : le projet de tests est explicitement dé-ignoré (`!tests/**/*.csproj`).
- `Handheld.Vibrate()` / JNI : garder `#if UNITY_ANDROID || UNITY_IOS`.
- Une `Image` uGUI sans sprite ignore le mode `Filled` : les barres utilisent un sprite blanc.
- Cinemachine 3 : `BindingMode` vit dans `Unity.Cinemachine.TargetTracking`.
- L'exécutable Mac s'appelle `Shonen Clash` (avec espace) dans le bundle.
- `MenuBootstrap.CurrentPanel` est statique : remis à null dans `OnDestroy`, sinon l'écran est vide au retour d'arène.
- Deux boîtes à outils UI existent (menu : `Flow.UiKit` ; HUD : `HudKit`) : ne pas les fusionner sans relire les usages.
- Dans les scripts zsh, `$VAR` non quoté ne découpe pas les mots : passer par `xargs`.

## Documents

- `docs/gdd/concept-v1.md` : cadrage V1. `docs/tech/plan-p1-p4.md` : plan autonome, décisions sans Kevin, contrats. `docs/tech/core-api.md` : API du noyau.
- `docs/story/` : bible du héros, scripts du prologue et de l'arc 1, résumé des arcs suivants.
- `docs/qa/p0-playtest.md`, `docs/qa/p1-p4-playtest.md` : relevés de test.

## Fait

- [x] Cadrage, GDD V1, projet, dépôt, packages.
- [x] **P0** : prototype deux capsules jouable sur A17 et S24 (60 fps).
- [x] **P1** : noyau étendu (énergie, ultime cinématique, coup lourd, garde parfaite/brisée, techniques, projectiles, substitution, combos, manches), mannequins procéduraux toon avec contours, 5 arènes, VFX et sons synthétisés, HUD complet (T1-T3, ULTI, combo, manches), cinématique d'ultime ; autotest Mac vert, 60 fps sur A17.
- [x] **P2** : menus (accueil, sélection 9 persos, options, dernier combat), IA par archétype à 3 niveaux, simulateur de sets ; équilibrage des fiches du roster (voir `Core/Ai/README.md`).
- [x] **P3** : prologue + arc 1 (dialogues, tutoriel, boss 2 phases, récompenses), progression (niveaux 1–40 plafonnés par chapitre, arbre, 3 emplacements), sauvegarde PlayerPrefs, autotest histoire vert de bout en bout.
- [x] **iOS** : build simulateur fonctionnel (menu + combat), `BuildIosDevice` prêt pour un iPhone.
- [x] **P4** : PvP local Wi-Fi maison (découverte, lobby, hôte/client, interpolation, revanche, déconnexion) vérifié entre le Mac et l'A17 (RTT 33 ms, scores identiques, revanche OK).

- [x] **Sora VRoid Hub (3 nov.)** : le Sora dessiné par Claude dans VRoid Studio a été jugé trop peu ressemblant par Kevin ; remplacé par le VRM « Sora [dragon ball] » d'Aluria Casoru (VRoid Hub, attribution requise), id `sora`. Détails et règles de conversion ajoutées (`tools/vrm-to-fbx.py`) dans `docs/tech/assets.md`.
- [x] **Chaîne VRoid (2 nov. après-midi)** : `tools/vrm-to-fbx.py` (Blender 5.2 + extension VRM officielle) → FBX + PNG + `_materials.json` (correspondance humanoïde, matériaux) ; import texturé (`CharacterImportSettings`, dossier `Import/VRoid/`), matériaux toon texturés avec découpe alpha (`_Cutoff`) et double face, `ClipSet.Textured`, substitution de modèle `-shonen-model a=b` / `model:a=b`. Vérifiée avec Seed-san (`vroid_seed`) : galerie, autotest Mac vert, A17 3 sets à 60 fps (VRoid contre VRoid). Détails : `docs/tech/assets.md`.
- [x] **Mixamo roster (2 nov.)** : 11 modèles Mixamo (un par perso et boss), clips partagés, hybride tête/coiffure/visage/accessoires des mannequins sur les modèles (`Game/Visual/MixamoMannequinKit.cs`). FBX allégés de 220 à 32 Mo (`tools/fbx-strip-embedded.py`, textures incorporées vidées) ; têtes et accessoires vérifiés en mouvement. Historique git purgé des versions lourdes (filter-repo + force push validé par Kevin, pack 210 → 22 Mo).
- [x] **Identité « planche de manga » (4 déc.)** : toute l'interface refaite (écran titre en page de manga avec Kevin Hoshino encré depuis son modèle 3D, menus, fenêtres, pause, résultat, HUD), module `Game/Theme/` (palette `#FFFFFF` `#111111` `#F23D3D` `#FFD400`, police Reggae One, cases d'encre inclinées, bulles d'onomatopée, trames, verbe « COMBATTRE ! », traits de concentration au repos). 39 tests de thème (contrastes WCAG, vocabulaire, glyphes de la police, encrage). Vérifié sur build macOS (galerie `-shonen-ui-gallery`, autotests). Planche : `~/dev/_identites/shonen-clash-avant-apres.png`. Reste à voir au doigt sur l'A17 (lisibilité, fluidité du menu, taille des boutons).
- [x] **Mixamo (2 nov.)** : Y Bot + 13 animations de combat exportés via l'API du site (Kevin connecté dans le navigateur intégré), import humanoïde automatique (`Editor/CharacterImportSettings`), `MixamoAnimator` (Playables, clips pilotés par la progression du noyau), prefab + ClipSet générés sous `Resources/Characters/kevin`, repli mannequin pour les autres. Vérifié Mac + A17 à 60 fps.
- [x] **Finition 1 (1er nov. nuit)** : mannequins v2 (visages, cheveux, tenues, intro par archétype), modes Arcade (tour des mondes), Survie, Entraînement, difficulté d'histoire, IA Facile/Difficile équilibrées, musique composée, icône + écran de chargement + v0.2.0, arène du final.
- [x] **CI et ultime au gong (21-22 nov.)** : workflow `tests.yml` (dotnet test, dépôt privé : CI non lancée, vérifier en local) ; règle de Kevin « un ultime qui touche au gong ne compte pas » (`claude/ultimate-void-after-time-up` fusionnée, `claude/ultimate-at-time-up` refusée).
- [x] **ux15 (22 nov.)** : 15 améliorations UI/UX (pause automatique, confirmation, alerte de PV, écran de résultat mis en scène, disposition gaucher, aide-mémoire, chargement, carte du profil, vibrations graduées, pictogrammes, police Bangers, chrono).
- [x] **Suite (22 nov.)** : table des modèles de personnages testée hors Unity (`Editor/CharacterModels.cs`), pistes par perso ; dette Y Bot close.
- [ ] **Idées faisables hors Unity (23 nov., branche `claude/idees-50`, à relire)** : pause réseau, délai d'entrée de l'hôte, prédiction du client, code de salon ; esquive parfaite, saisie, charge de ki ; replays, empreinte de déterminisme, fuzz et équité P1/P2 (deux corrections) ; sauvegarde à copies tournantes, stats de versus (profil v2), historique, épreuves, fins d'Arcade, bonus de Survie, « Facile pour ce combat » ; frame data, CI netstandard / .meta / fr-FR / rapport IA. Décisions de Kevin appliquées le 23 nov. : charge de ki sur un bouton dédié « KI », deux ultimes sur le même tick passent tous les deux (l'un après l'autre, K.O. jugé après les deux), esquive parfaite enseignée au tutoriel de l'arc 3, saisie = ATK pendant GARDE gardée. Côté Unity : `docs/a-faire-mac.md`.
- [x] **Suite (1er nov. soir)** : arcs 2 à 4 et final écrits et jouables (47 nœuds, boss à deux phases, autotest 6 chapitres), compétences du héros à effet réel avec leurs visuels, polish du ressenti (hit-stop, caméra, bannières anime, VFX), musique procédurale, build iOS simulateur.

## Prochaine tâche

Décision de Kevin (2 nov. 2026) : les corps Mixamo hybrides sont **gardés** comme base visuelle ; la ressemblance réelle des
personnages viendra de vrais modèles, pas d'un retour aux mannequins.

0. **Héros VRoid en place** (2 nov. soir) : Kevin Hoshino modélisé dans VRoid Studio par Claude selon la direction de Kevin (ninja
   à la Darui, cheveux blancs façon Ren, iris violets), id `kevin`. **Validé par Kevin** (« Ça me va »). Retouches possibles dans `~/Documents/kevin_hoshino.vroid`. A17 : 3 sets à 60 fps, 0 erreur, 181 Mo (APK 45 Mo installé).
0b. **Sora VRoid Hub** (3 nov.) : premier essai VRoid Studio par Claude rejeté par Kevin (« il ne ressemble pas vraiment à Sora »).
   Recherche de modèles de fans (VRoid Hub, Sketchfab) ; Kevin a choisi le VRM d'Aluria Casoru sur VRoid Hub (téléchargé depuis son
   compte pixiv, conditions : tout autorisé sauf l'absence d'attribution ; extraction de Xenoverse d'après les commentaires). Id `sora`,
   galerie OK. Autotest Mac vert (Kevin contre Sora, 3 rounds, 0 erreur). A17 : APK construit, téléphone débranché au moment du test, à installer et à passer (3 sets) au prochain branchement. Pour les suivants (Odai, Mio, Tessa, Ren, Liora, Brakka, Ilan,
   boss) : chercher d'abord un VRM sur VRoid Hub (même style, chaîne directe), sinon un FBX rigé Sketchfab (styles disparates,
   rig à vérifier). Les pistes Sketchfab repérées sont listées dans `docs/tech/assets.md`.
1. **Un vrai modèle par personnage** : la chaîne VRoid est prête (`docs/tech/assets.md`, section VRoid). Il manque les
   personnages eux-mêmes : Kevin les dessine dans VRoid Studio (export VRM), ou fournit des références pour les faire ; ensuite
   `tools/vrm-to-fbx.py` puis, dans `Editor/CharacterModels.cs`, préfixer le dossier de la ligne du perso par `VRoid/`
   (les lignes existent toutes, en repli sur le modèle Mixamo actuel ; `CharacterModelsTests` vérifie les fichiers).
   Pistes par perso : tableau « Personnages restants » de `docs/tech/assets.md` (les deux boss sont originaux : à dessiner). À prévoir avec de vrais persos : expressions
   (blend shapes), cheveux à ressorts, réglage de l'ombrage toon sur les visages.
   Alternative : d'autres personnages Mixamo via l'API (Kevin connecté dans le navigateur intégré).
2. **Vraie UI** quand Kevin fournit ses maquettes (menus, HUD, boutons tactiles : l'actuel est un placeholder).
3. Retours au doigt (`docs/qa/p1-p4-playtest.md`, « Non vérifié ») : ressenti tactile, difficulté, PvP entre deux téléphones, S24 quand branché.
4. Dette technique : iOS sur un vrai iPhone (`BuildIosDevice` + signature). La fusion des deux `SkinnedMeshRenderer` du
   Y Bot est sans objet (vérifié le 21 nov.) : aucune ligne de `CharacterModels.All` ne pointe sur `YBot_TPose.fbx`, aucun
   `Resources/Characters/<id>` n'en est issu, le Y Bot ne sert plus que de source des clips (`YBot@*.fbx`).

## Prompt de reprise (à copier dans une session neuve)

```
Projet Shonen Clash dans ~/dev/shonen-clash (Unity 6000.6.3f1, URP, Android, 8 Go de RAM : un seul Unity à la fois).
Lis docs/tech/etat-projet.md, docs/tech/plan-p1-p4.md, docs/qa/p1-p4-playtest.md, puis docs/gdd/concept-v1.md.
Prochaine tâche : voir « Prochaine tâche » dans l'état-projet.
Respecte les décisions prises ; tools/csc-check.sh + dotnet test avant tout build ; autotests Mac avant tout build Android.
```
