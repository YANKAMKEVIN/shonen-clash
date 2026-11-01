# Audio : effets sonores synthétisés par code

Décision (docs/tech/plan-p1-p4.md) : aucune voix, aucun fichier audio tiers, pas de musique en V1.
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
- Pas de musique ni de voix (décision V1).
- Les `AudioClip` sont créés non compressés en 44,1 kHz ; Unity rééchantillonne à la fréquence de sortie de l'appareil.
