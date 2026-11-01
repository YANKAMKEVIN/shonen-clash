# Audio : effets sonores synthétisés par code

Décision (docs/tech/plan-p1-p4.md) : aucune voix, aucun fichier audio tiers. La musique de fond, écartée en V1, est
réintroduite pour la phase de polish à condition d'être désactivable : voir la section « Musique » en bas de ce fichier.
Tous les effets sont calculés au lancement par `SfxSynth` / `SfxRecipes` (C# pur, 44,1 kHz mono, déterministe)
puis lus par `AudioDirector`. Namespace : `ShonenClash.Game.Audio`. Aucun asset, aucun package.

| Fichier | Rôle |
|---|---|
| `SfxId.cs` | Enum des 25 effets |
| `SfxSynth.cs` | Oscillateurs (sinus, carré, dent de scie, triangle, PolyBLEP), glissandos, ADSR, cloches inharmoniques, bruit blanc filtré (passe-bas / passe-haut à un pôle, coupure balayée), distorsion douce, écho, mélange, normalisation |
| `SfxRecipes.cs` | Une recette par effet (aucun appel Unity : exécutable sur un thread de fond) |
| `SfxBank.cs` | Génération (thread de fond) puis création d'un `AudioClip` par id (thread principal) |
| `AudioDirector.cs` | Singleton, pool de 8 voix, limitation, priorités, volume global, mode silencieux |
| `SfxPreview.cs` | Démo : joue toute la banque à la suite avec un log par effet |

## Les effets

| SfxId | Son | Durée |
|---|---|---|
| `LightHit1` / `LightHit2` | Impact sourd (thump grave + bouffée de bruit) | 0,16 s |
| `LightHit3` | Idem, plus grave (fin de combo) | 0,22 s |
| `HeavyHit` | Gros impact saturé, sub-grave, craquement | 0,50 s |
| `Blocked` | Clac métallique court | 0,22 s |
| `PerfectGuard` | Ting cristallin, durable | 0,95 s |
| `GuardBreak` | Verre qui casse (choc + pluie d'éclats aléatoires seedés) | 1,00 s |
| `Whoosh` | Coup dans le vide (souffle qui monte), discret | 0,36 s |
| `Dash` | Souffle + zip tonal montant | 0,30 s |
| `Substitution` | Pouf de fumée | 0,42 s |
| `ProjectileFire` | Tir d'énergie (pew descendant + souffle + recul) | 0,42 s |
| `ProjectileHit` | Petite explosion | 0,55 s |
| `EnergyCharge` | Montée d'énergie (couches avec vibrato) | 1,20 s |
| `UltimateStart` | Impact grave immédiat + longue montée | 1,20 s |
| `UltimateHit` | Explosion longue avec grondement et écho | 1,90 s |
| `Ko` | Gong grave | 2,60 s |
| `RoundStart` | « Ding-ding » de gong (2 frappes) | 1,70 s |
| `TimerTick` | Tic d'horloge | 0,09 s |
| `UiTap` | Tap de bouton | 0,07 s |
| `UiConfirm` | Deux notes montantes | 0,30 s |
| `UiBack` | Deux notes descendantes | 0,20 s |
| `LevelUp` | Arpège do-mi-sol-do | 0,95 s |
| `Victory` | Fanfare de 4 notes (sol-do-mi-sol) | 1,90 s |
| `Defeat` | Descente de 3 notes (la-fa-ré) | 1,90 s |
| `DialogueBlip` | Bip de texte 8 bits (varier le pitch à chaque lettre) | 0,05 s |

Total : environ 19 s d'audio, soit 3,4 Mo de floats en mémoire (les `AudioClip` non compressés).

## Utilisation

```csharp
using ShonenClash.Game.Audio;

// Au démarrage (GameBootstrap) : lance la génération en tâche de fond, ~0,1 à 0,5 s sur mobile, sans bloquer.
AudioDirector.Warmup();

// Options : relier au curseur « Effets sonores » (0 à 1).
AudioDirector.SfxVolume = 0.8f;

// Jouer (raccourci statique, sans effet en mode silencieux ou si la banque n'est pas encore prête) :
AudioDirector.Sfx(SfxId.LightHit1);
AudioDirector.Sfx(SfxId.Whoosh, volume: 0.6f);
AudioDirector.Sfx(SfxId.DialogueBlip, 1f, pitchJitter: 0.12f);

// Ou via l'instance :
AudioDirector.Instance.Play(SfxId.Ko);
```

- `Play(SfxId id, float volume = 1, float pitchJitter = 0.05)` : `volume` relatif 0–1 (multiplié par `SfxVolume`),
  `pitchJitter` = variation aléatoire de hauteur en fraction (0,05 = ±5 %). Mettre 0 pour un son strictement identique.
- **Limitation** : un même id ne rejoue pas avant 40 ms (les coups multiples d'un même tick ne se cumulent pas).
- **Voix** : 8 `AudioSource`. Si tout est occupé, un nouvel effet prend la voix la moins prioritaire (la plus ancienne)
  seulement si elle est de priorité inférieure ou égale ; sinon il est ignoré.
  Priorités : 3 = ultime, K.O., début de manche, level up, victoire, défaite ; 2 = coup lourd, garde parfaite, brisage,
  projectiles, charge ; 1 = coups légers, garde, whoosh, dash, substitution ; 0 = interface, tic, bip.
  L'ultime et le K.O. coupent donc les impacts légers quand les voix manquent.
- **Mode silencieux** : `AudioDirector.Muted` est vrai par défaut en batchmode ou avec l'argument `-shonen-autotest`
  (la banque n'est même pas générée). Forçable : `AudioDirector.Muted = false/true`.
- **Pas prêt** : tant que la génération n'est pas terminée (`AudioDirector.Instance.IsReady`), les appels sont ignorés sans erreur.
- **Zéro allocation par frame** : le composant se désactive une fois la banque chargée ; `Play` n'alloue pas.
- Prérequis : un `AudioListener` dans la scène (normalement sur la caméra principale).

### Vérification d'écoute

Ajouter `SfxPreview` à un objet (ou appeler `SfxPreview.Spawn()`, ou `StartCoroutine(preview.PlayAll())`) :
les 25 effets défilent avec un log `[SfxPreview] 4/25 HeavyHit (0.50 s, priorité 2)`. Désactiver `Muted` avant si besoin.

## Où brancher chaque événement de jeu

| Événement | SfxId | Où (fichier / moment) |
|---|---|---|
| Coup léger touché (combo 1, 2) | `LightHit1`, `LightHit2` en alternance | `MatchManager` : résolution d'un coup touché |
| 3e coup du combo / dernier coup | `LightHit3` | idem |
| Coup lourd touché, fin de combo | `HeavyHit` | idem |
| Coup bloqué | `Blocked` | idem, garde normale |
| Garde parfaite | `PerfectGuard` | idem, fenêtre de garde parfaite |
| Jauge de garde brisée | `GuardBreak` | idem |
| Coup dans le vide (animation d'attaque sans contact) | `Whoosh` | fin de la phase active sans touche |
| Dash / esquive | `Dash` | `FighterController` : début du dash |
| Substitution réussie | `Substitution` | idem |
| Technique projectile lancée | `ProjectileFire` | à l'apparition du projectile |
| Projectile touche / explose | `ProjectileHit` | à l'impact |
| Chargement d'énergie / de technique | `EnergyCharge` | début de la charge (volume 0,6 si répété) |
| Début d'ultime (bandeau, caméra) | `UltimateStart` | `HudController` : bandeau d'ultime |
| Impact d'ultime | `UltimateHit` | à la fin de la cinématique, au contact |
| K.O. | `Ko` | `MatchManager` : fin de manche |
| Début de manche (« FIGHT ! ») | `RoundStart` | bannière de début de manche |
| 10 dernières secondes du chrono | `TimerTick` | `HudController` : chaque seconde, volume 0,5 |
| Tap sur un bouton de menu / HUD | `UiTap` | tous les boutons |
| Valider (démarrer le combat, choisir un perso) | `UiConfirm` | menus |
| Retour / annuler | `UiBack` | menus |
| Passage de niveau | `LevelUp` | écran de résultat / progression |
| Victoire du match | `Victory` | écran de résultat |
| Défaite | `Defeat` | écran de résultat |
| Lettre affichée dans un dialogue | `DialogueBlip` | histoire, `pitchJitter` ≈ 0,12 ; un bip toutes les 2 lettres |

## Coût de génération

Mesuré hors Unity sur le Mac (même code, .NET 8, Release) : environ 30 ms pour les 19 s d'audio sur un seul cœur.
Sur un téléphone, compter 5 à 10 fois plus (150 à 300 ms de CPU), réparti en tâche de fond sur plusieurs cœurs
(`Parallel.For`), puis 6 `AudioClip` créés par frame (`SetData`). Largement sous le budget de 1,5 s.
`AudioDirector.Instance.LoadStats` donne le temps réel mesuré (`WallMs`, `CpuMs`) ; il est aussi journalisé au démarrage.

## Ajouter un son

1. Ajouter une valeur **à la fin** de l'enum `SfxId` (l'ordre sert d'index).
2. Écrire une méthode dans `SfxRecipes` : allouer un buffer (`SfxSynth.Alloc(durée)`), empiler des couches
   (`AddTone`, `AddNoise`, `AddBell`), traiter (`SoftClip`, `Echo`, `LowPass`), puis `return SfxSynth.Finish(buffer, pic)`.
3. Ajouter le `case` correspondant dans `SfxRecipes.Build`.
4. Donner sa priorité dans `AudioDirector.PriorityOf` (par défaut 0).
5. `SfxBank.Count` et `SfxPreview` suivent l'enum automatiquement. Vérifier avec `tools/csc-check.sh Game`.

Règles de synthèse : aucune source aléatoire non seedée (utiliser `SfxSynth.Seed` / `Random01`), pas d'API Unity dans
`SfxSynth` et `SfxRecipes`, finir par `Finish` (fondus anti-clic + normalisation), éviter les durées inutiles
(chaque seconde coûte environ 3,4 Mo de mémoire).

## Limites connues

- Les sons n'ont pas pu être écoutés par l'agent : les niveaux (pics normalisés par effet) et les timbres sont à ajuster à l'oreille sur Mac puis sur téléphone.
- Mono, sans spatialisation. Pas de pan par combattant (à ajouter via `AudioSource.panStereo` si utile).
- Pas de voix (décision V1). La musique est décrite plus bas.
- Les `AudioClip` sont créés non compressés en 44,1 kHz ; Unity rééchantillonne à la fréquence de sortie de l'appareil.

---

# Musique de fond procédurale

Même principe que les effets : tout est synthétisé par code (aucun fichier audio, aucun package), déterministe, désactivable.
Les morceaux sont des **boucles stéréo** de 8 mesures (14 à 19 s) et deux jingles (5 et 8 s).

| Fichier | Rôle |
|---|---|
| `MusicMotif.cs` | Types de description d'un morceau : `MusicMotif` (tempo, tonalité, accords, sections), `MusicSection` (basse, lead, nappe, percussions), `Chord`, `DrumPattern`, `MusicScales`, énumérations de timbres |
| `MusicThemes.cs` | Les 9 thèmes, écrits comme des données (gamme, tempo, progression, motifs rythmiques) |
| `MusicSynth.cs` | `MusicSynth.Render(motif)` : rendu en C# pur (thread de fond) avec les oscillateurs, enveloppes et filtres de `SfxSynth` |
| `MusicDirector.cs` | Singleton MonoBehaviour : génération à la demande, fondus enchaînés, ducking, intensité, volume, activation |
| `MusicPreview.cs` | Démo : joue chaque thème 8 s avec une montée d'intensité et un log |

## Les thèmes

| Id | Contexte | Tempo / tonalité | Caractère |
|---|---|---|---|
| `menu` | Menus | 100 BPM, do majeur | Calme : accords maj7, lead sinus avec écho, percussions très légères |
| `noyau` | Arène du Noyau | 110 BPM, ré dorien | Mystérieux : lead synthé en dent de scie filtrée avec écho pointé, nappe sombre, grosse caisse lente |
| `terres_ki` | Terres du Ki | 140 BPM, mi pentatonique mineure | Énergique : lead pincé, basse en doubles-croches, accords de puissance, taiko fort et shaker |
| `foret_ninja` | Forêt ninja | 108 BPM, la mineur (gamme hirajoshi) | Flûte synthétique (sinus + harmonique + souffle), basse carrée pincée, blocs de bois et tic de charley |
| `soul_society` | Soul Society | 100 BPM en demi-tempo, ré mineur | Lent et solennel : grosse nappe en dent de scie (attaque 1,1 s), basse sinus, cloches, grosse caisse rare |
| `pont_navire` | Pont du navire | 120 BPM swing, sol majeur | Allègre : accordéon (deux carrés désaccordés + vibrato), basse « oum-pah », accords courts sur les temps 2 et 4 |
| `final` | Combat final | 130 BPM, la mineur | Hybride : quatre sections de 2 mesures (synthé du Noyau, pincé pentatonique, flûte et bois, accordéon) sur une nappe continue |
| `victoire` | Fin de set gagné | 128 BPM, do majeur | Jingle de 3,75 s + résonance (5,3 s) : fanfare aux cuivres synthétiques, taiko |
| `defaite` | Fin de set perdu | 84 BPM, la mineur | Jingle (7,9 s) : ligne descendante, nappe sombre, un coup grave |

Les ids d'arène sont exactement ceux d'`ArenaTheme` (`noyau`, `terres_ki`, `foret_ninja`, `soul_society`, `pont_navire`) :
`MusicDirector.Play(arenaId)` suffit.

## Couches et mixage

- **Basse** : carré, dent de scie ou sinus, passe-bas ; motifs de 16 doubles-croches (`1` fondamentale, `3` tierce, `5` quinte, `8` octave, `-` tenue).
- **Lead** : mélodie générée par marche aléatoire seedée dans la gamme du thème, rappelée vers les notes de l'accord sur les temps forts ;
  phrases de 4 mesures répétées avec une fin variée à la reprise. Timbres : sinus, triangle, flûte, accordéon, synthé, pincé, cloche, cuivre.
- **Nappe** : accords (voicing serré, voix alternées gauche/droite, léger désaccord) tenus toute la mesure, ou accords courts (« pah »).
- **Percussions** : grosse caisse (sinus glissant), caisse claire (bruit filtré), charley (bruit court), plus tom/bois/cloche selon la panoplie (`DrumKit`).
- **Couche d'intensité** (`Drive`) : une seconde piste de percussions plus dense, rendue dans un clip séparé, lue en synchronisation et
  montée par `SetIntensity`.
- Panoramique de puissance constante par couche (basse et grosse caisse au centre, charley à droite, tom à gauche, nappe ±55 %, lead légèrement à gauche).
- Boucle sans clic : chaque couche est rendue avec 2 s de résonance au-delà de la dernière mesure, qui est **repliée sur le début** de la
  boucle (la fin de l'accord recouvre l'attaque du suivant, comme un fondu enchaîné). Le jingle, lui, a un fondu de sortie de 0,4 s.
- Écrêtage doux, puis normalisation du **pic de la somme base + intensité à −6 dBFS** (0,501).
- Les mesures identiques (nappe, basse, percussions, phrases répétées) ne sont synthétisées qu'une fois puis recopiées.
- Sortie en 22 050 Hz stéréo (filtre [1 3 3 1] avant décimation) : la musique de fond n'a pas besoin des aigus, et la mémoire est divisée par deux.

## API `MusicDirector`

```csharp
using ShonenClash.Game.Audio;

MusicDirector.Play("menu");                   // fondu enchaîné de 1,5 s depuis le thème en cours ; sans effet s'il joue déjà
MusicDirector.Play(arenaId, 1f);              // ids d'arène
MusicDirector.Play("victoire", 0.3f);         // jingle (ne boucle pas, s'arrête seul)
MusicDirector.Stop(1f);                       // fondu de sortie
MusicDirector.Volume = 0.5f;                  // 0–1, statique, défaut 0,5 (à relier à l'option)
MusicDirector.Enabled = true;                 // statique, défaut vrai ; faux = ne génère ni ne joue rien, libère la mémoire
MusicDirector.Duck(true);                     // -6 dB en 0,25 s (cinématique d'ultime) ; Duck(false) pour revenir
MusicDirector.SetIntensity(0.7f);             // 0–1 : ouvre le filtre (4,5 kHz -> plein spectre), ajoute la couche de percussions à partir de 0,3
MusicDirector.Prepare("terres_ki");           // génère à l'avance sans jouer (facultatif)
```

- `Play` remet l'intensité à 0. Montée de l'intensité en 0,5 s, descente en 2 s. Appeler `SetIntensity` quand l'état change, pas à chaque frame.
- La génération se fait au premier besoin, **un thème à la fois** en tâche de fond (`Task.Run`) ; le thème démarre dès qu'il est prêt
  (quelques dizaines de ms sur ordinateur). Les `AudioClip` sont créés sur le thread principal (`AudioClip.Create` + `SetData`), comme `SfxBank`.
  Au plus 4 thèmes restent en mémoire (le moins récent est détruit), soit environ 25 Mo au maximum.
- Deux platines (base + couche d'intensité + `AudioLowPassFilter`) pour les fondus enchaînés à puissance constante ; démarrage planifié
  (`PlayScheduled`) pour que les deux pistes partent au même échantillon.
- Silencieux (aucune génération) si `AudioDirector.Muted` (batchmode, `-shonen-autotest`) ou `MusicDirector.Enabled == false`.
  Le dernier thème demandé est mémorisé : il reprend quand on repasse `Enabled` à vrai ou quand le volume remonte au-dessus de 0.
- **Zéro allocation par frame** : le composant s'endort (`enabled = false`) dès que rien ne bouge ; `Update` n'alloue rien.
  Les sources ignorent `AudioListener.pause`.

## Coût de génération

Mesuré hors Unity sur le Mac (même code, .NET 8, Release, un seul cœur) avec un petit programme de test (non versionné) :

| Thème | Durée audio | CPU |
|---|---|---|
| menu | 19,2 s | 43 ms |
| noyau | 17,5 s | 48 ms |
| terres_ki | 13,7 s | 31 ms |
| foret_ninja | 17,8 s | 49 ms |
| soul_society | 19,2 s | 50 ms |
| pont_navire | 16,0 s | 43 ms |
| final | 14,8 s | 56 ms |
| victoire / defaite | 5,3 s / 7,9 s | 11 ms / 12 ms |

Soit environ 30 à 55 ms par boucle, 340 ms pour les 9 thèmes. Sur téléphone, compter 3 à 4 fois plus : **120 à 200 ms de CPU par thème**,
en tâche de fond. Comme la génération est à la demande, une session typique (menu puis une arène) coûte 250 à 400 ms de CPU cumulés,
jamais les 9 thèmes à la fois. Mémoire d'un thème : 4,8 à 6,8 Mo (base + intensité, 22 kHz stéréo). À mesurer sur l'appareil : le log
`[ShonenClash] Musique « id » prête : … génération N ms de CPU` donne le temps réel (sur le thread de fond).

## Branchement (à faire par l'orchestrateur, hors périmètre de l'agent musique)

1. **Menu** : `Game/Flow/MenuBootstrap.cs`, dans `Awake`, juste après `AudioDirector.Warmup();` (ligne ~149) :
   `MusicDirector.Play(MusicThemes.Menu, 0.5f);`
2. **Combat** : `Game/GameBootstrap.cs`, juste après la construction de l'arène (`Arena = ArenaBuilder.Build(...)`, ligne ~84) :
   `MusicDirector.Play(arenaId, 1f);` (le mode `-shonen-autotest` et le soak sont déjà silencieux via `AudioDirector.Muted`).
   Pour le combat final de l'histoire (chapitre `final`) : `MusicDirector.Play(MusicThemes.Final, 1f);` à la place.
3. **Ultime** : `Game/Combat/UltimateDirector.cs`, dans `Begin` (ligne ~145, à côté du `UltimateStart`) : `MusicDirector.Duck(true);`
   et dans `End` (ligne ~239) ainsi que dans `OnDisable` si `_playing` : `MusicDirector.Duck(false);`.
4. **Intensité** : dans le code qui suit les PV (HUD ou `MatchManager`), par exemple
   `MusicDirector.SetIntensity(hpFraction < 0.3f ? 1f : hpFraction < 0.6f ? 0.5f : 0f)` quand le palier change (pas à chaque frame),
   et `SetIntensity(1f)` pendant le dernier souffle / la mort subite.
5. **Fin de set** : `Game/MatchManager.cs`, dans `Finish` (ligne ~208, juste après le `AudioDirector.Sfx(... Victory/Defeat ...)`) :
   `MusicDirector.Play(winner == LocalSlot ? MusicThemes.Victory : MusicThemes.Defeat, 0.3f);` (match nul : `MusicDirector.Stop(0.5f);`).
   Au retour au menu, `MenuBootstrap.Awake` relance `menu`.
6. **Option « Musique »** :
   - `Core/Progression/StoryProgress.cs`, classe `PlayerOptions` : ajouter `public const float DefaultMusicVolume = 0.5f;`, un champ privé
     `_musicVolume` et la propriété `MusicVolume` (même forme que `SfxVolume`, lignes 71 à 90, bornée 0–1).
   - `Core/Progression/ProfileSerializer.cs` : écrire `w.Name("musicVolume"); w.Value(profile.Options.MusicVolume);` à côté de la ligne 72 et lire
     `result.Options.MusicVolume = ReadFloat(options, "musicVolume", PlayerOptions.DefaultMusicVolume);` à côté de la ligne 145
     (les profils existants retombent sur la valeur par défaut).
   - `Game/Flow/MenuBootstrap.cs`, `ApplyOptions` (ligne ~88) : `MusicDirector.Volume = o.MusicVolume;` et
     `MusicDirector.Enabled = o.MusicVolume > 0.001f;` (rien n'est généré quand la musique est coupée).
   - `Game/Flow/OptionsPanel.cs` : un second curseur copié de `_volume` (lignes 60 à 73), libellé `"MUSIQUE"`, qui écrit
     `MenuBootstrap.Profile.Options.MusicVolume = v / 100f`, et la resynchronisation dans `OnShown` (ligne ~125).
7. **Tests** : pas de test NUnit possible (le rendu est dans `Game/`, hors du noyau testé). `tools/csc-check.sh Game` vérifie la compilation.

## Vérification d'écoute

Ajouter `MusicPreview` à un objet (ou `MusicPreview.Spawn()`) : les 9 thèmes défilent, 8 s chacun, avec un log
`[MusicPreview] 3/9 terres_ki (140 BPM, 8 mesures, 13.7 s, boucle)` et deux montées d'intensité. Mettre `AudioDirector.Muted = false` avant
si besoin (le mode silencieux est actif en batchmode et avec `-shonen-autotest`).

## Limites connues

- Les morceaux n'ont pas pu être écoutés par l'agent : tempo, tonalités, timbres, niveaux relatifs des couches et mélodies générées sont
  à juger à l'oreille (Mac, puis téléphone). Les réglages sont tous dans `MusicThemes.cs` (gains `LeadGain`, `PadGain`, `BassGain`, `DrumGain`,
  motifs, coupures) et le mixage global dans `MusicSynth.cs` (constantes `*Mix`, `*Pan`).
- Vérifié hors Unity : déterminisme (deux rendus identiques), pic de la somme à −6 dBFS, saut à la jonction de boucle inférieur à 0,007
  (le saut maximal entre échantillons voisins est de 0,05 à 0,09), pas de composante continue.
- La mélodie est générée (marche aléatoire sous contraintes d'accord), pas composée : elle reste cohérente avec l'harmonie mais peut manquer
  de direction. Pour fixer une mélodie précise, remplir `MusicMotif.FixedLead` (comme les jingles).
- Les motifs rythmiques doivent faire 16 ou 32 caractères (un multiple de 16) ; sinon la mesure suivante démarre au milieu du motif.
- Le volume est linéaire en amplitude (pas de courbe logarithmique) ; le curseur d'options peut appliquer `v * v` si les bas niveaux sont trop forts.
