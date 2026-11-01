# Shonen Clash — plan d'exécution P1 → P4 (autonome)

Rédigé le 1er novembre 2026. Kevin a demandé de lancer en parallèle tout ce qui peut l'être et ne fera ses retours
qu'à la fin de P4. Ce document fixe les décisions prises en son absence, les contrats partagés entre agents, et le
découpage en vagues. À lire avant tout travail sur le projet. Le cadrage reste `docs/gdd/concept-v1.md`.

## 1. Décisions prises en l'absence de Kevin (à confirmer à son retour)

| Sujet | Décision | Pourquoi |
|---|---|---|
| Assets personnages | **Mannequins procéduraux** (primitives articulées, animation par poses en code), style toon. Pas de Mixamo/VRoid tant que Kevin n'est pas là (comptes Adobe/Pixiv dans le navigateur). Le visuel est derrière une interface `IFighterAnimator` : un vrai rig se branche plus tard sans toucher au gameplay. | Seul chemin 100 % autonome et sans question de licence |
| Combat aérien | **Hors périmètre P1–P4.** Combat au sol uniquement ; le lanceur devient une projection au sol (knockdown + relevée). | Le GDD le marque contextuel ; coût animation/caméra élevé |
| Question ouverte 1 (roster) | Roster **entièrement débloqué** en versus dès le départ. L'histoire ne débloque que les compétences du héros. | Jeu entre amis |
| Question ouverte 2 (forme finale) | Forme finale du héros **en histoire seulement** (V1). | Équilibrage versus |
| Question ouverte 3 (voix) | **Aucune voix.** Effets sonores synthétisés par code (pas de fichiers audio tiers). Pas de musique en V1. | Autonomie, licences |
| Réseau | Couche **maison fine** sur UDP (System.Net.Sockets), autorité de l'hôte, découverte par broadcast LAN. Pas de Netcode for GameObjects. | Contrôle total, pas de package, testable hors Unity |
| Manches | Versus : 2 manches gagnantes, 90 s. Histoire : 1 manche. Égalité : mort subite 15 s. | GDD 3.7 |
| Langue | Tout le texte du jeu en **français**. | Kevin |
| Scènes | Une seule scène `Arena` + une scène `Menu`, tout construit par code (comme P0). | Pas d'édition de YAML |

## 2. Contraintes machine et règles de travail

- **8 Go de RAM** : un seul éditeur Unity à la fois, lancé uniquement par l'orchestrateur. Les agents ne lancent jamais Unity.
- Vérification de compilation sans Unity : `tools/csc-check.sh [Core|Game|Editor]` (Roslyn + .rsp de Unity, 2 s). À lancer avant chaque commit.
- Tests du noyau : `cd tests/ShonenClash.Tests && $DOTNET test` (voir `docs/tech/etat-projet.md`).
- Chaque agent travaille dans **son worktree git**, sur **ses fichiers** (liste dans son brief), commits sur sa branche, pas de push, pas de merge. L'orchestrateur fusionne, génère les `.meta` via Unity, compile, teste, pousse.
- Pas de nouvel asmdef : C# pur dans `Assets/ShonenClash/Core` (aucun `using UnityEngine`), code Unity dans `Assets/ShonenClash/Game`, éditeur dans `Assets/ShonenClash/Editor`.
- Pas de nouveau package UPM sans l'accord de l'orchestrateur.
- Pas de réflexion ni de `System.Text.Json` dans le noyau (IL2CPP + stripping) : sérialisation écrite à la main.
- Déterminisme du noyau : pas de `System.Random` partagé non seedé, pas de `DateTime.Now` dans la simulation.
- Vibration : `#if UNITY_ANDROID || UNITY_IOS`. Builds batch : toujours `-buildTarget`.

## 3. Contrats partagés (identifiants et types)

### Identifiants (chaînes, minuscules, sans accent)

- Personnages : `kevin`, `goku`, `vegeta`, `naruto`, `gaara`, `ichigo`, `byakuya`, `luffy`, `zoro`. Boss créés pour le jeu : `gardien_noyau`, `ombre_noyau`.
- Techniques d'un perso du roster : `<perso>_t1`, `<perso>_t2`, `<perso>_ulti` (ex. `goku_t1` = Kaméhaméha).
- Compétences du héros (arbre, GDD 5.2) : `noyau_tir` (T1 de départ), `noyau_frappe`, `esquive`, `ki_teleport`, `ki_aura`, `ninja_clones`, `ninja_substitution`, `zanpakuto_liberee`, `haki_garde`, `fruit_capacite`, `noyau_forme_finale`, et stats `pv_plus_N`, `energie_plus_N`, `degats_plus_N`.
- Chapitres : `prologue`, `arc1_dragonball`, `arc2_naruto`, `arc3_bleach`, `arc4_onepiece`, `final`. Combats : `<chapitre>_c1`…`_cN`, boss `<chapitre>_boss`.
- Arènes : `noyau` (originale), `terres_ki`, `foret_ninja`, `soul_society`, `pont_navire`, `noyau_final` (le Noyau fissuré par les quatre mondes : combats et boss du chapitre `final` ; les dialogues et le chapitre gardent `noyau`).

### Enums du noyau (namespace `ShonenClash.Core`)

- `Universe { Original, DragonBall, Naruto, Bleach, OnePiece }`
- `Archetype { Polyvalent, Rapide, Lourd, Zoneur, Technique }`
- `AiLevel { Easy, Normal, Hard }` (existe déjà)
- Couleur d'énergie par univers (côté Unity) : Original violet, DragonBall jaune-bleu, Naruto vert, Bleach bleu, OnePiece rouge-orange.

### Simulation

- Tick fixe 1/60 s (`MatchModel.FixedStep`). Le réseau envoie les intentions à chaque tick (paquets légers) et l'état à 30 Hz.
- `FighterIntent` (struct) est le seul canal d'entrée : joueur tactile, IA et réseau le produisent. Les nouveaux champs P1 (AttackHeld, Technique1..3Pressed, UltimatePressed, SubstitutePressed) sont ajoutés par l'agent noyau ; le codec réseau est mis à jour par l'orchestrateur à la fusion.
- `FighterView` est la seule lecture de l'état d'un combattant par le monde extérieur (visuel, HUD, réseau).

### Sauvegarde

- `ISaveStore { string Load(string key); void Save(string key, string value); bool Has(string key); }` ; clé unique `profile_v1`. Côté Unity : `PlayerPrefs` ou fichier dans `Application.persistentDataPath`.

### Histoire

- Un chapitre = liste ordonnée de nœuds : `Dialogue` (lignes : locuteur, texte, émotion), `Battle` (adversaire, niveau d'IA, arène, règles, indices tutoriels), `Tutorial` (étapes avec condition de réussite : `MoveFor(s)`, `GuardHits(n)`, `LandCombo(n)`, `UseTechnique(id)`, `DashTimes(n)`), `Reward` (XP, déblocage), `ChapterEnd`.

## 4. Vagues

### Vague 1 (parallèle, pas de dépendance entre agents)

| Agent | Modèle | Périmètre (fichiers) | Livrable |
|---|---|---|---|
| core-combat | Opus | `Core/*` existants + nouveaux, `tests/*` | Énergie, jauge d'ultime, coup lourd, jauge de garde / brisage / garde parfaite, techniques data-driven (projectile, zone, rush), projectiles, ultime avec phase cinématique, substitution, dégâts dégressifs + compteur/rang de combo, manches (2 gagnantes) et mort subite, données des 9 persos + 2 boss (`Roster`), doc `docs/tech/core-api.md` |
| net-core | Opus | `Core/Net/*`, `tests/Net*` | Transport UDP + loopback, découverte LAN, protocole hôte/client (intentions ↑, états ↓), interpolation, gestion déconnexion, tests |
| progression | Sonnet | `Core/Progression/*`, tests | Profil joueur, XP et niveaux (1–40, plafond par chapitre), arbre de compétences, emplacements de techniques, sauvegarde JSON maison, tests |
| story | Sonnet | `Core/Story/*`, `docs/story/*` | Données du prologue (tutoriel + Gardien du Noyau) et de l'arc 1 Dragon Ball (4–6 combats, 2–3 dialogues, boss Vegeta en 2 phases), textes en français |
| mannequin | Sonnet | `Game/Visual/*` | Rig procédural articulé, bibliothèque de poses, `IFighterAnimator`, silhouettes par perso |
| toon-art | Sonnet | `Assets/ShonenClash/Shaders/*`, `Game/Art/*` | Shader toon URP + contour, shader d'aura, thèmes d'arène (5) construits par code |
| audio | Sonnet | `Game/Audio/*` | Synthèse d'effets sonores par code, banque et lecteur, mixage simple |

### Vague 2 (après fusion de la vague 1)

| Agent | Périmètre | Livrable |
|---|---|---|
| ai | `Core/Ai/*` | IA par archétype utilisant techniques, ultime, garde parfaite, substitution ; 3 niveaux ; simulations en lot |
| p1-unity | `Game/*` combat | Branchement mannequin + états, VFX (particules par code), HUD complet (énergie, ultime, combo, T1–T3, ULTI), ultime en Timeline, projectiles visuels |
| p2-flow | `Game/Menu/*`, `Game/Select/*` | Menu principal, sélection de perso, écran de résultat, manches, ScriptableObjects générés depuis `Roster` |
| p3-story | `Game/Story/*` | Mode histoire : carte de chapitre, dialogues, tutoriel, boss 2 phases, progression et sauvegarde branchées |
| p4-net-unity | `Game/Net/*` | Héberger / Rejoindre, lobby, intentions réseau, interpolation, revanche, déconnexion |
| qa-auto | `Game/Autotest*`, `tools/*` | Autotests étendus (20 combats IA vs IA en lot, histoire bout en bout, réseau en loopback) |

### Vague 3

QA sur appareil (A17, puis S24), performance, équilibrage par simulations, corrections, `docs/qa/p1-p4-playtest.md`, mise à jour de `docs/tech/etat-projet.md`.

## 5. Critères de sortie (GDD section 10, inchangés)

P1 : un combat contre l'IA tient 3 minutes, l'ultime se joue sans bug. P2 : 20 combats variés sans crash, archétypes distincts.
P3 : prologue + arc 1 terminables, sauvegarde fiable. P4 : match complet entre deux téléphones, déconnexion propre.
