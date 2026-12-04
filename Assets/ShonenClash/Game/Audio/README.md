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

# Musique de fond composée

Même principe que les effets : tout est synthétisé par code (aucun fichier audio, aucun package), déterministe, désactivable.
Mais la musique n'est plus tirée au hasard : c'est une **partition**. Un seul leitmotif, celui de Kevin Hoshino, revient dans tous les
morceaux sous des couleurs différentes ; chaque morceau a une progression d'accords écrite, une basse qui suit les fondamentales, des nappes sur les accords,
une batterie écrite mesure par mesure et un contre-chant sur sa section B. Les morceaux sont des **boucles stéréo de 8 mesures** (13,7 à 19,6 s)
et deux jingles (7,0 et 11,9 s). Personne n'a encore écouté le résultat : tout est vérifié par des mesures (voir plus bas), pas à l'oreille.

| Fichier | Rôle |
|---|---|
| `MusicMotif.cs` | Types de description d'un morceau : `MusicMotif` (tempo, tonalité, gamme, accords, lignes), `MusicLine` (une ligne mélodique écrite), `MusicSection` (basse, nappe, batterie), `Chord`, `DrumPattern`, `MusicScales`, énumérations de timbres |
| `MusicScore.cs` | Écriture de mélodies en degrés de gamme (`MusicScore.Line`), vérification (`Check`), et **le leitmotif** (`MusicScore.Leitmotif`) |
| `MusicThemes.cs` | Les 9 thèmes, écrits comme une partition (accords, phrases, motifs de basse et de batterie) |
| `MusicSynth.cs` | `MusicSynth.Render(motif)` : rendu en C# pur à 22,05 kHz (thread de fond) : oscillateurs, filtres, réverbération, mixage par couches, limiteur |
| `MusicDirector.cs` | Singleton MonoBehaviour : génération à la demande, fondus enchaînés, ducking, intensité, volume, activation |
| `MusicPreview.cs` | Démo : joue chaque thème 8 s avec une montée d'intensité et un log |

## Le leitmotif de Kevin Hoshino

Quatre mesures en 4/4, mode **dorien** (ré dorien : ré mi fa sol la si do). Mélodie simple et chantable : un élan répété sur la tonique qui monte de tierce en quinte
(« le cri »), une retombée sur la sixte dorienne, puis une montée par degrés jusqu'à l'octave et une résolution sur la tonique.

```
        m.1                          m.2                    m.3                                  m.4
 ré4(noire) ré(croche) mi(croche) fa(noire) la(noire) | si(blanche) la(noire) fa(noire) | sol(noire) la(croche) si(croche) do5(noire) ré5(noire) | la4(noire) fa(noire) ré(blanche)
 degrés : 1   1   2   3   5                              6    5    3                       4   5    6    7    1'                             5   3   1
 notation : 1:1 1:.5 2:.5 3:1 5:1 | 6:2 5:1 3:1 | 4:1 5:.5 6:.5 7:1 1':1 | 5:1 3:1 1:2
 accords  : Rém7                    Sol                  Do                                Rém7          (i · IV · VII · i)
```

- **Le cri** (mesures 1–2, `MusicScore.LeitmotifHook`) : c'est la citation de deux mesures, reconnaissable dans tous les thèmes.
- **La réponse** (mesures 3–4, `MusicScore.LeitmotifAnswer`) : la montée vers l'octave et la résolution.
- Il est écrit en **degrés de gamme**, pas en notes : la même phrase prend la couleur de la gamme qu'on lui donne
  (`MusicScore.Line(MusicScore.LeitmotifHook, MusicScales.Major, ...)` donne la version majeure, `NaturalMinor` la version mineure, `invert: true` le renversement).

| Thème | Comment le leitmotif y apparaît | Gamme / tonique | Timbre |
|---|---|---|---|
| `noyau` | **en entier** (mesures 1–4), puis le cri en reprise (7–8) | ré dorien, ré 4 | synthé dent de scie filtré, écho pointé |
| `cimes_ambre` | le cri (1–2 et 7–8), la réponse en **séquence montante** d'une quarte (3–4) | mi **majeur**, mi 4 | pincé + cuivres, énergique |
| `val_lanternes` | le cri (1–2 et 7–8) et la réponse (3–4) une octave plus haut | la **mineur** naturel, la 3 (+12) | **flûte**, contre-chant pincé « koto » |
| `cite_cloches` | le cri (1–2 et 7–8) et la réponse (3–4), la sixte devient si♭ | ré mineur naturel, ré 4 | **cloches**, lent et solennel (98 BPM, notes longues, nappe à attaque de 1,1 s) |
| `archipel_marees` | le cri (1–2 et 7–8) et la réponse (3–4) | sol majeur, sol 4 | **accordéon**, allègre, swing |
| `final` | **apothéose** : le leitmotif entier en ré dorien (1–4), puis **un ton plus haut** en mi dorien (5–8) | ré puis mi dorien | cuivres + synthé + flûte (octave) + accordéon + pincé (second passage) |
| `victoire` | le cri en fanfare, puis sol – do aigu tenu | do majeur, do 4 | cuivres + pincé à l'octave, taiko |
| `defaite` | le cri **renversé** (les intervalles montent → ils descendent : la la sol fa ré · do ré fa) puis chute sur la grave | la mineur naturel, la 4 | triangle + cloche, nappe sombre |
| `menu` | une mélodie propre au menu, puis le cri en douceur à la reprise (7–8) | do majeur, do 4 | sinus + cloche, calme |

## Les thèmes

| Id | Contexte | Tonalité · tempo · durée | Forme | Accords (1 par mesure) | Batterie |
|---|---|---|---|---|---|
| `menu` | Menus | do majeur · 100 BPM · 19,2 s | A A' B A | Do△7 · La m7 · Fa△7 · Sol · Mi m7 · La m7 · Do△7 · Fa△7 | électro très légère (grosse caisse fantôme, tic de charley), caisse claire douce en seconde moitié |
| `noyau` | Arène du Noyau | ré dorien · 112 BPM · 17,1 s | A A' B A, leitmotif en entier | Rém7 · Sol · Do · Rém7 \| Fa · Do · Rém7 · Sol | électro : demi-tempo (caisse claire sur le temps 3) puis contretemps classique |
| `cimes_ambre` | Cimes d'Ambre | mi majeur · 140 BPM · 13,7 s | A A' B A | Mi · Do♯m · La · Si \| Do♯m · La · Mi · Si | **taiko** synthétique : grosse caisse profonde, tambour aigu, shaker, tom grave |
| `val_lanternes` | Val des Lanternes | la mineur · 108 BPM · 17,8 s | A A' B A | Lam · Fa · Do · Lam \| Rém · Mi7 · Lam · Fa | **bois** : tambour sourd, deux blocs de bois, tic de charley |
| `cite_cloches` | Cité des Cloches | ré mineur · 98 BPM · 19,6 s | A A' B A | Rém · Si♭ · Solm · Rém \| Si♭ · Lam · Rém · Si♭ | **cymbale douce** (qui s'ouvre), grosse caisse rare et longue, cloches |
| `archipel_marees` | Pont du navire | sol majeur · 120 BPM swing · 16,0 s | A A' B A | Sol · Do · Sol · Ré sus4 \| Mim · Do · Sol · Ré | électro : grosse caisse sur 1 et 3, claquement sur 2 et 4, charley en croches ; basse « oum-pah », accords courts sur 2 et 4 |
| `final` | Combat final | ré dorien → mi dorien · 132 BPM · 14,5 s | leitmotif entier ×2, modulation à la mesure 5 | Rém7 · Sol · Do · Rém7 \| Mim7 · La · Ré · La7 (le La7 ramène sur le Rém7 de la boucle) | taiko + (intensité) électro dense, crash sur la modulation |
| `victoire` | Fin de set gagné | do majeur · 138 BPM · 3 mesures + 1,8 s | jingle | Do · Fa · Do | taiko, roulement de caisse claire, crash final |
| `defaite` | Fin de set perdu | la mineur · 76 BPM · 3 mesures + 2,4 s | jingle | Rém · Fa · Lam | un coup grave, cloche, cymbale douce |

Les ids d'arène sont exactement ceux d'`ArenaTheme` : `MusicDirector.Play(arenaId)` suffit.

### Forme

Les boucles de 8 mesures suivent **A A' B A** en unités de deux mesures :

| Mesures | Partie | Ce qui se passe |
|---|---|---|
| 1–2 | A | le cri du leitmotif |
| 3–4 | A' | la réponse (`noyau` : leitmotif complet ; arènes : phrase propre au thème dérivée du cri) |
| 5–6 | B | thème secondaire, plus aigu, **contre-chant** (une seconde ligne qui n'existe que là) ; le **filtre du lead s'ouvre** (de 1,5–3 kHz jusqu'à 5–7,5 kHz sur les deux mesures) |
| 7–8 | A | retour du cri ; le filtre se referme |

La section B se termine en descendant vers la tonique du cri, qui revient à la mesure 7.

### Harmonie, basse, nappes

- Une progression de 8 accords, un par mesure, écrite thème par thème (voir le tableau). Les fins de boucle retombent sur la dominante ou la sous-dominante pour que la boucle reboucle sur un enchaînement naturel.
- **Basse** : motif écrit par mesure (16 doubles-croches, ou 8 croches avec l'aide `Bs(...)`). Caractères : `1` fondamentale, `3` tierce, `5` quinte, `7` septième,
  `8` octave, `2 4 6` degrés de la gamme (notes de passage), `<` / `>` note d'approche juste sous / au-dessus de la fondamentale de la mesure suivante, `-` tenue, `.` silence.
  Les fondamentales sont placées dans l'octave la plus proche de la mesure précédente (la ligne marche au lieu de sauter).
- **Nappe** : l'accord de la mesure tenu en voicing serré (voix alternées gauche / droite, léger désaccord), ou accords courts sur les temps 2 et 4 (« pah »),
  avec une **petite réverbération** (quatre filtres en peigne de 30 à 45 ms, aigus adoucis dans la boucle, différents à gauche et à droite).

### Rythme

Les motifs de batterie sont **écrits** pour chaque mesure (aucun hasard). Chaque `DrumPattern` donne quatre voix (grosse caisse, caisse claire, charley, percussion) sur 8 mesures ;
`.` silence, `o` coup léger, `x` coup, `X` accent (sur le charley, `X` = crash ; sur le kit solennel, la cymbale douce plus forte).

- Les 4 premières mesures et les 4 dernières **diffèrent** (demi-tempo puis contretemps dans `noyau`, rythme plus chargé dans la seconde moitié partout).
- **Roulement** (doubles-croches de caisse claire en crescendo) à la fin de chaque moitié.
- **Break** juste avant la reprise (les cinq arènes ; `menu` reste calme, `final` ne s'arrête jamais) : sur la seconde moitié de la mesure 6, la batterie et la basse se taisent ; la caisse claire roule, puis la mesure 7 repart avec un crash. (`cite_cloches` : la cymbale s'ouvre à la place du roulement.)
- La **couche d'intensité** (`Drive`) suit la même structure (même break), avec des motifs plus denses.

## Timbres

- **Lead** (une `MusicLine` par voix) : enveloppe adaptée à chaque timbre (attaque 2 à 70 ms) et **vibrato tardif et léger** (5 Hz, 0,2 à 0,5 % de la fréquence, qui n'apparaît qu'après 0,1 à 0,3 s : les notes
  courtes restent droites). Flûte et cuivre attaquent légèrement en dessous de la hauteur (35 à 40 cents) puis la rejoignent. Timbres : sinus, triangle, flûte, accordéon, synthé, pincé, cloche, cuivre.
- **Filtre** : passe-bas du lead automatisé, il s'ouvre sur toute la section B (`CutoffCurve`, de 1,5–3 kHz à 5–7,5 kHz).
- **Écho** du lead (délai en temps, rétroaction adoucie) et réverbération courte des nappes.

## Mixage

Chaque couche est rendue à part puis normalisée à son niveau de référence (**pic de la couche**), avant d'être sommée :

| Couche | Niveau | Remarque |
|---|---|---|
| Lead (toutes les lignes) | −8 dB | |
| Basse | −10 dB | |
| Batterie | −9 dB | |
| Nappe | −14 dB | |
| Couche d'intensité | −11 dB | s'ajoute à la batterie |

Le niveau efficace d'une couche est plafonné à « niveau − 10,5 dB » : une basse sinus tenue ne devient pas plus forte que le lead. Des corrections par morceau existent (`LeadTrimDb`, `PadTrimDb`, `BassTrimDb`, `DrumTrimDb`).

La somme (base + intensité) passe ensuite dans un **limiteur à anticipation** (5 ms, relâchement 60 ms : seul le gain varie, aucune distorsion, plus aucun écrêtage) précédé d'un gain d'entrée qui rapproche le niveau efficace de la cible
(jusqu'à +4,5 dB poussés dans le limiteur), puis le **pic de la somme est ajusté à −6 dBFS** (0,5012) et la composante continue retirée.
Les boucles sont traitées circulairement ; les résonances qui dépassent la fin sont **repliées sur le début** (fondu enchaîné naturel, aucun clic).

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
MusicDirector.Prepare("cimes_ambre");           // génère à l'avance sans jouer (facultatif)
```

- `Play` remet l'intensité à 0. Montée de l'intensité en 0,5 s, descente en 2 s. Appeler `SetIntensity` quand l'état change, pas à chaque frame.
- La génération se fait au premier besoin, **un thème à la fois** en tâche de fond (`Task.Run`) ; le thème démarre dès qu'il est prêt
  (quelques dizaines de ms sur ordinateur). Les `AudioClip` sont créés sur le thread principal (`AudioClip.Create` + `SetData`), comme `SfxBank`.
  Au plus 4 thèmes restent en mémoire (le moins récent est détruit), soit 28 Mo au maximum. Pendant le rendu, une vingtaine de Mo de tableaux temporaires sont alloués (thread de fond).
- Deux platines (base + couche d'intensité + `AudioLowPassFilter`) pour les fondus enchaînés à puissance constante ; démarrage planifié
  (`PlayScheduled`) pour que les deux pistes partent au même échantillon.
- Silencieux (aucune génération) si `AudioDirector.Muted` (batchmode, `-shonen-autotest`) ou `MusicDirector.Enabled == false`.
  Le dernier thème demandé est mémorisé : il reprend quand on repasse `Enabled` à vrai ou quand le volume remonte au-dessus de 0.
- **Zéro allocation par frame** : le composant s'endort (`enabled = false`) dès que rien ne bouge ; `Update` n'alloue rien.
  Les sources ignorent `AudioListener.pause`.

## Mesures objectives

Programme de mesure hors Unity (même code, .NET 8, Release), versionné sous forme de tests NUnit **Explicit** : `tests/ShonenClash.Tests/MusicQualityTests.cs`
(le projet de tests compile les fichiers purs de `Game/Audio`).

```
dotnet test tests/ShonenClash.Tests --filter "FullyQualifiedName~MusicQuality"        # rapport + vérifications
MUSIC_WAV_DIR=/chemin dotnet test tests/ShonenClash.Tests --filter "FullyQualifiedName~MusicQuality.Rapport"   # + export des WAV d'écoute
```

Résultats (Mac M3, minimum de 20 rendus, machine chargée par d'autres sessions ; pic = pic de la somme base + intensité) :

| Thème | Durée | CPU de génération | Pic | RMS base | RMS avec intensité | Saut à la jonction / p99,9 des écarts |
|---|---|---|---|---|---|---|
| menu | 19,2 s | 39 ms | −6,00 dBFS | −19,6 dB | −19,1 dB | 0,25 |
| noyau | 17,1 s | 37 ms | −6,00 | −20,5 | −19,9 | 0,07 |
| cimes_ambre | 13,7 s | 35 ms | −6,00 | −20,5 | −18,8 | 0,03 |
| val_lanternes | 17,8 s | 43 ms | −6,00 | −20,0 | −19,1 | 0,06 |
| cite_cloches | 19,6 s | 47 ms | −6,00 | −19,8 | −18,0 | 0,05 |
| archipel_marees | 16,0 s | 31 ms | −6,00 | −19,9 | −18,8 | 0,00 |
| final | 14,5 s | 52 ms | −6,00 | −19,5 | −19,3 | 0,04 |
| victoire | 7,0 s | 12 ms | −6,00 | −19,7 | −19,7 | |
| defaite | 11,9 s | 18 ms | −6,00 | −18,8 | −18,8 | |

- **Pic** : −6,00 dBFS pour tous, aucun échantillon au-dessus (pas de saturation).
- **Niveau efficace** : toutes les boucles dans 1,0 dB (−20,5 à −19,5 dB), jingles compris 1,7 dB : bien dans les ±2 dB.
- **Clic de boucle** : le saut entre le dernier et le premier échantillon est au plus 0,25 fois le 99,9e centile des écarts entre échantillons voisins (donc inaudible).
- **Composante continue** : moins de 0,0004 en valeur absolue.
- **Boucles** : 19,6 s au plus (`cite_cloches`), toutes ≤ 20 s.
- **Génération** : 12 à 52 ms par thème sur un cœur, même avec le Mac saturé (charge 50) ; le Mac au repos ira plus vite. Sur téléphone, compter 3 à 4 fois plus (100 à 200 ms de CPU par thème, en tâche de fond).
  Le log `[ShonenClash] Musique « id » prête : … génération N ms de CPU` donne le temps réel sur l'appareil.
- Déterminisme vérifié (deux rendus identiques). Mémoire d'un thème : 1,2 à 6,9 Mo (base + intensité, 22,05 kHz stéréo).

## Écrire ou modifier un thème

1. **Tonalité et gamme** : `KeyRoot` (note MIDI de la tonique, 60 = do central), `Scale` (`MusicScales.Dorian`, `Major`, `NaturalMinor`...), `Bpm`, `Bars = 8` (8 mesures à 98 BPM font déjà 19,6 s : une boucle ne doit pas dépasser 20 s).
2. **Accords** : un `C(fondamentale en demi-tons au-dessus de la tonique, ChordKind)` par mesure. Ex. en ré dorien : `C(0, Min7), C(5, Major), C(10, Major), C(0, Min7)` = Rém7 · Sol · Do · Rém7.
3. **Mélodie** : une `MusicLine` par voix, avec `MusicScore.Line(notation, gamme, tempsDeDépart, transposition)`. Notation en degrés : `"1:1 1:.5 2:.5 3:1 5:1 | 6:2 5:1 3:1"` (`1` à `7`, `'` octave au-dessus, `,` en dessous,
   `#` / `b` altérations, `:durée` en temps, `r` silence, `|` barre de mesure). Pour citer le leitmotif : `MusicScore.LeitmotifHook` (le cri), `LeitmotifAnswer`, `Leitmotif`.
   `MusicScore.Check(notation, gamme)` vérifie la notation (les tests le font pour toutes les constantes `Nt…` de `MusicThemes`). Assembler les parties avec `MusicScore.Join(...)`.
4. **Forme** : A (temps 0) · A' (temps 8) · B (temps 16, avec le contre-chant et `OpenOnB(fermé, ouvert, reprise)` pour le filtre) · A (temps 24).
5. **Basse, nappe, batterie** dans une `MusicSection` : `Bass = Bs("1.1.1.5<", ...)` (huit chaînes de 8 croches ou de 16 doubles-croches, une par mesure), `Drums = new DrumPattern(kit, kick, snare, hat, perc)` avec `D(...)` pour les 8 mesures,
   `Drive` pour la couche d'intensité. Chaque motif doit couvrir exactement les `Bars` mesures (les tests le vérifient). Écrire la variation de la seconde moitié, un roulement en fin de moitié et le break avant la reprise.
6. **Mixage** : ne pas régler les gains des couches (ils sont normalisés) ; utiliser `LeadGain` / `Gain` d'une ligne pour l'équilibre entre voix, et `LeadTrimDb`, `PadTrimDb`, `BassTrimDb`, `DrumTrimDb` pour un morceau trop faible ou trop fort sur une couche.
7. Ajouter l'id à `MusicThemes.Ids`, `Get` et la constante ; vérifier avec `tools/csc-check.sh Game` puis les tests Explicit (`MusicQuality`) : pic, niveau, boucle, structure.

## Branchement

Déjà branché : menu (`MenuBootstrap`), arène ou combat final (`GameBootstrap`), ducking pendant l'ultime (`UltimateDirector`), fin de set (`MatchManager` : jingle de victoire ou de défaite, arrêt en cas de match nul), option « Musique » (volume et activation).
**Pas encore branché** : `MusicDirector.SetIntensity(...)` (couche d'intensité) : par exemple
`MusicDirector.SetIntensity(hpFraction < 0.3f ? 1f : hpFraction < 0.6f ? 0.5f : 0f)` quand le palier de PV change (pas à chaque frame), et `SetIntensity(1f)` pendant le dernier souffle / la mort subite.

## Vérification d'écoute

Ajouter `MusicPreview` à un objet (ou `MusicPreview.Spawn()`) : les 9 thèmes défilent, 8 s chacun, avec un log
`[MusicPreview] 3/9 cimes_ambre (140 BPM, 8 mesures, 13.7 s, boucle)` et deux montées d'intensité. Mettre `AudioDirector.Muted = false` avant
si besoin (le mode silencieux est actif en batchmode et avec `-shonen-autotest`). Les WAV exportés par les tests (boucles répétées deux fois, versions `_intense`) permettent d'écouter sans lancer Unity.

## Limites connues

- Rien n'a été écouté par l'agent : tempo, timbres, niveaux relatifs et choix de notes sont validés par les mesures et par l'harmonie (chaque note forte du lead a été comparée à l'accord de sa mesure), pas par l'oreille. Les réglages sont tous dans `MusicThemes.cs` et les constantes de `MusicSynth.cs`.
- Rendu mono par couche avec panoramique (pas de vraie stéréo large) ; sortie en 22,05 kHz (pas d'aigus au-delà de 10 kHz).
- Une boucle de 8 mesures répète deux fois le cri ; sur des sessions longues la répétition peut lasser : un second thème par arène (16 mesures) coûterait plus de 20 s de boucle.
- Le volume est linéaire en amplitude (pas de courbe logarithmique) ; le curseur d'options peut appliquer `v * v` si les bas niveaux sont trop forts.
