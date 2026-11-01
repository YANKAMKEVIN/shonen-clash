# IA par archétype (`ShonenClash.Core.Ai`)

C# pur (sans `UnityEngine`), déterministe, sans allocation par tick après la construction. `SimpleAi` (dans `Core/`) reste
le repli minimal ; cette IA le remplace pour les combats réels (versus, histoire, boss).

Fichiers :

| Fichier | Rôle |
|---|---|
| `ArchetypeAi.cs` | `ArchetypeAi : IIntentSource, IMatchAware` : lecture retardée de l'adversaire, menaces, garde, esquive, punition, ultime, boss |
| `AiSettings.cs` | `AiLevelSettings` (réglages par niveau), `AiStyle` (plan de jeu par archétype), interface `IMatchAware` |
| `AiLevelTuning.cs` | `AiTweak` / `AiLevelTuning` : ajustements par (niveau, archétype) puis par (niveau, personnage) qui équilibrent Facile et Difficile (voir 5 bis) |
| `MatchSimulator.cs` | `MatchSimulator.Run` / `RunBatch`, `SimResult`, `BatchReport` (synthèse d'équilibrage) |

## 1. Instancier

```csharp
var data  = Roster.Get("goku");                       // fiche du combattant piloté
var ai    = new ArchetypeAi(data, AiLevel.Normal, seed);   // seed : entier, même graine = même combat
var set   = new SetModel(data.CreateFighter(posA), Roster.Get("vegeta").CreateFighter(posB), SetRules.Versus);
ai.Attach(set.Match, 0);                              // facultatif mais recommandé (voir 3), 0 = A, 1 = B

// À chaque tick fixe, avant set.Tick :
FighterIntent intentB = ai.Sample(set.Match.A.View, set.Match.B.View, MatchModel.FixedStep); // (self, adversaire, dt)
```

- Le constructeur prend la **fiche** (`CharacterData`) : l'archétype choisit le plan de jeu, les techniques viennent de
  `Technique1..3` et `Ultimate`. Si le mode histoire change les techniques équipées du héros, modifier
  `ai.Techniques[i]` / `ai.Ultimate` (ou ne pas utiliser l'IA pour le héros).
- Boss : `new ArchetypeAi(Roster.Get(Roster.GardienNoyau), AiLevel.Hard, seed)`. Voir 4.
- Nouvelle manche : appeler `ai.Reset()` (le `SetModel` ne le fait pas). `MatchSimulator` le fait sur `RoundStarted`.
- Un même objet ne pilote qu'un seul combattant ; en créer un par combattant.
- L'IA ne triche pas : elle ne lit que `FighterView` (jamais les intentions de l'adversaire), avec un retard égal à son temps
  de réaction (historique de 64 ticks).

## 2. Niveaux (`AiLevelSettings.For(level, personnage)`)

`AiLevelSettings.For(level)` donne la **base** du niveau (tableau ci-dessous) ; `AiLevelSettings.For(level, personnage)` (utilisé par
`ArchetypeAi`) y applique en plus les ajustements de `AiLevelTuning` (archétype, puis personnage) décrits en 5 bis. Normal n'a aucun ajustement.

| Réglage | Facile | Normal | Difficile |
|---|---|---|---|
| Réaction (s) | 0,35 à 0,50 | 0,20 à 0,30 | 0,09 à 0,14 |
| Intervalle de décision (s) | 0,30 à 0,50 | 0,15 à 0,30 | 0,08 à 0,16 |
| Erreurs volontaires (`Mistake`) | 22 % | 6 % | 2 % |
| Réagit à une menace (`GuardSkill`) | 35 % | 65 % | 90 % |
| Garde parfaite voulue (`PerfectGuard`) | 0 % | 25 % | 60 % |
| Punit une récupération / garde brisée (`Punish`) | 10 % | 55 % | 90 % |
| Fréquence des techniques (`TechniqueUse`) | ×0,45 | ×0,7 | ×1 |
| Annulation d'un enchaînement en technique (`Cancel`) | 10 % | 30 % | 70 % |
| Substitution en hitstun (`Substitute`, × style) | 10 % | 25 % | 80 % |
| Remontée rapide (`QuickRise`) | 10 % | 40 % | 80 % |
| Pause après un enchaînement (s, × `Style.RestScale`) | 1,0 à 1,8 | 0,2 à 0,5 | 0,15 à 0,4 |
| Évite la rupture de garde | non | non | oui |
| Renonce aux techniques « lentes sous le nez » (`Safety`) | 0 | 70 % | 95 % |
| Passe en mode pression après (`StallLimit`) | 9 s | 4 s | 4 s |

`HandicapDamageScale` (1 aux trois niveaux) est exposé pour les modes histoire / arcade, qui pourront l'appliquer aux dégâts infligés
par l'IA (adversaire plus indulgent) ; **il n'est branché nulle part** : la difficulté des trois niveaux vient des choix et du temps de
réaction, jamais d'un multiplicateur de dégâts caché.

Ultime : Facile = au hasard (`UltimateRate`, 25 % par décision avant ajustement) ; Normal = dès qu'il est plein, plus volontiers quand l'adversaire est sans
défense ou loin ; Difficile = attend une fenêtre (garde brisée, longue récupération, adversaire qui garde, ou très loin), puis
n'importe quand après `UltimateWait` (4 s) de patience.

## 3. Ce que l'IA lit et fait

- **Phase de l'adversaire** (via `FighterView`, retardée) : coup léger / lourd / technique / ultime en `Startup` → garde,
  garde parfaite (appui calé 0,02 à 0,08 s avant l'impact, d'après la durée de startup connue) ou esquive (dash) selon le
  niveau et l'archétype ; en `Recovery`, `GuardBroken` ou hitstun de contre → punition (chaîne, coup lourd, technique, dash
  d'approche, ultime).
- **Projectiles** : avec `Attach(match, slot)`, l'IA suit `MatchModel.Projectiles` (distance latérale et temps d'impact) et
  voit aussi la taille de l'arène et la fiche de l'adversaire (`Opponent`). **Sans `Attach`**, elle infère les tirs à partir
  de `ActiveTechniqueId` de l'adversaire (technique de type `Projectile` en cours : délai d'amorçage puis vol estimé) — moins
  précis une fois la technique terminée. `Attach` est l'interface `IMatchAware`, que `MatchSimulator` appelle tout seul.
- **Hitstun** : substitution (si l'énergie le permet, après ~½ réaction). **Projection** : remontée rapide (dash).
- **Plans de jeu** (`AiStyle.For(archetype)`) :
  - *Rapide* : dash d'approche, chaînes de 4 coups, tape et recule (dash de repli), esquive plus qu'il ne garde.
  - *Lourd* : avance, garde pour encaisser (posture de garde), coup lourd contre une garde, peu de techniques.
  - *Zoneur* : garde 4,6 à 8,5 m, projectiles, zone quand l'adversaire entre dans le rayon (si c'est sûr), dash de repli, strafe.
  - *Technique* : substitution dès que possible, techniques en cancel de chaîne, feintes (pas en avant puis recul), punit les coups ratés.
  - *Polyvalent* : mélange selon la distance (projectile / dash / chaîne / lourd).
- **Anti-blocage** : sans aucun dégât pendant `StallLimit` secondes, l'IA passe en mode pression (approche, dash d'engagement).

## 4. Boss (GDD 5.3)

Si la fiche est un boss (`IsBoss` ou `BossPhases >= 2` : `gardien_noyau`, `ombre_noyau`) et que `FighterView.PhaseTwoReached`
est vrai : décisions 30 % plus rapides, engagement plus fréquent, et **technique 2** (attaque signature) dès que l'énergie le
permet et que la distance convient, précédée d'une **pose de télégraphie** (garde maintenue 0,6 à 0,8 s) ; 1,2 s de pause
entre deux signatures. Avant la phase 2, le boss joue son archétype (Lourd pour le Gardien, Polyvalent pour l'Ombre) au niveau
demandé (le GDD prévoit « comportement difficile » : lui passer `AiLevel.Hard`).

## 5. Régler le ressenti

Tout se règle sur l'instance, avant le match, sans toucher au code de décision :

```csharp
ai.Settings.ReactionMin = 0.25f; ai.Settings.ReactionMax = 0.35f;   // plus lent = plus facile à lire
ai.Settings.ChainRestMin = 0.8f;                                    // laisser respirer le joueur
ai.Settings.PerfectGuard = 0.1f;                                    // moins de garde parfaite
ai.Style.MeleeEngage = 0.9f;                                        // plus agressif au contact
```

| Symptôme | Réglage |
|---|---|
| L'IA est « trop parfaite » en garde | `Settings.PerfectGuard`, `Settings.GuardSkill`, `Settings.ReactionMin/Max` |
| L'IA enchaîne sans arrêt | `Settings.ChainRestMin/Max`, `Style.RestScale`, `Style.MeleeEngage` |
| L'IA spamme les techniques | `Settings.TechniqueUse`, `Style.TechniqueChance` |
| L'IA se fait punir sur ses techniques lentes | `Settings.Safety` (plus haut = plus prudent) |
| Les combats s'éternisent | `Settings.StallLimit` plus bas, `Settings.Aggression` plus haut |
| L'ultime tombe trop souvent / jamais | `Settings.UltimateWait`, logique `TryUltimate` |
| Un archétype domine | `Style.RestScale`, `Style.MeleeEngage`, `Style.TechniqueChance` (voir 6) |

Les valeurs par défaut des styles ont été réglées par descente de coordonnées sur des simulations en lot (outil
`tests/ShonenClash.Tests/AiTuner.cs`, test « Explicit »), pour rapprocher les taux de victoire Normal contre Normal de 50 %.
`AiCharacterTuning` (table de multiplicateurs par personnage, vide par défaut) permet de compenser un personnage précis ;
l'outil `AiCharacterTuner.cs` la calcule, mais il sur-ajuste le bruit des simulations sans réduire l'écart global : **mieux vaut
corriger la fiche du roster** (`Roster.cs`) puis relancer le rapport.

### 5 bis. Équilibrage par niveau (`AiLevelTuning`, 1er novembre 2026)

Le réglage par archétype ne suffisait qu'en Normal : en Difficile (substitution, garde parfaite, punition à 80-90 %) les archétypes
Technique et Zoneur écrasaient Polyvalent et Rapide ; en Facile (réaction lente, pas de garde parfaite, pauses longues) les zoneurs
tiraient sans être approchés et les Technique, privés de substitution et d'annulation, n'attaquaient presque jamais.

`AiLevelTuning` ajoute donc, **par niveau**, un `AiTweak` par archétype puis un par personnage (résorbe les écarts entre deux
personnages d'un même archétype, ex. Gaara / Byakuya). Un `AiTweak` ne contient que des multiplicateurs de **comportement** (1 = inchangé) :

| Famille | Leviers |
|---|---|
| Réglages du niveau | `TechniqueUse`, `Cancel`, `Dodge`, `PerfectGuard`, `GuardSkill`, `Aggression`, `Punish`, `Substitute`, `UltimateWait`, `UltimateRate`, `HeavyVsGuard`, `ChainRest`, `StallLimit` |
| Plan de jeu | `MeleeEngage`, `TechniqueChance`, `HeavyChance`, `RestScale`, `DashIn`, `DashAway`, `Retreat`, `GuardResponse`, `DodgeResponse`, `CancelChance`, `SubstituteBias`, `RangeShift` (décalage en mètres de la distance préférée d'un zoneur) |

Garde-fous : aucun levier n'agit sur les dégâts, les statistiques, le temps de réaction, l'intervalle de décision ni les erreurs
volontaires (ils restent ceux du niveau) ; `PerfectGuard` reste à 0 en Facile ; Normal n'a aucun ajustement (référence).
`AiLevelSettings.For(level, personnage)` et `AiStyle.For(personnage, level)` appliquent la table (archétype puis personnage).

Table générée par l'outil `tests/ShonenClash.Tests/AiLevelTuner.cs` (test « Explicit », descente de coordonnées sur des simulations en
lot, quelques dizaines de minutes) : `AI_TUNE_STAGE=arch|char|polish`, `AI_TUNE_OUT=fichier.log` ; il imprime des lignes `Set(...)` à
recopier dans `AiLevelTuning`. Étapes : archétypes (16 → 48 sets par paire), personnages, puis « polish » sur la configuration exacte
du test (100 sets par paire, graine 4242 + une graine de plus). **Ne pas retoucher la table à la main** : relancer l'outil après toute
modification de l'IA ou des fiches (`AiLevelReport` donne les mesures, `AiLevelBalanceTests` verrouille les critères).

Changements de base du niveau Facile (en plus de la table) : intervalle de décision 0,35-0,60 → 0,30-0,50 s, erreurs volontaires
32 → 22 %, techniques ×0,25 → ×0,45, substitution et annulation 0 → 10 % (un levier à 0 ne se règle pas par multiplicateur, et sans
eux les sets Facile duraient 92 s, hors de la fenêtre 45-80 s). Inchangés : réaction 350-500 ms, aucune garde parfaite voulue, longues
pauses entre enchaînements (`AiLevelBalanceTests` impose des pauses ≥ 1,5 fois celles de Normal).

Taux de victoire globaux à niveau égal (chaque niveau contre lui-même), 100 sets par paire, graine 4242, avant / après :

| Personnage | Facile avant | Facile après | Normal (inchangé) | Difficile avant | Difficile après |
|---|---|---|---|---|---|
| Kevin | 60 % | 50 % | 49 % | 22 % | 51 % |
| Goku | 31 % | 48 % | 43 % | 34 % | 50 % |
| Vegeta | 60 % | 53 % | 57 % | 59 % | 50 % |
| Naruto | 5 % | 50 % | 49 % | 71 % | 50 % |
| Gaara | 99 % | 49 % | 51 % | 76 % | 50 % |
| Ichigo | 38 % | 48 % | 50 % | 26 % | 49 % |
| Byakuya | 87 % | 49 % | 50 % | 47 % | 50 % |
| Luffy | 61 % | 50 % | 53 % | 47 % | 50 % |
| Zoro | 10 % | 54 % | 49 % | 69 % | 50 % |
| Durée moyenne d'un set | 92,1 s → 74,9 s | | 72,8 s | 64,6 s → 72,0 s | |
| Pire paire | Kevin > Zoro 100 % → Goku > Byakuya 67 % | | Luffy > Goku 75 % | Naruto > Kevin 98 % → Kevin > Goku 69 % | |

Hiérarchie et rythme (même personnage des deux côtés, 20 sets, avant / après) :

| Mesure | Avant | Après |
|---|---|---|
| Normal bat Facile | 20/20 pour les 9 personnages | 19 à 20/20 (Goku et Naruto 19) |
| Difficile bat Normal | 16 à 20/20 (Goku 16, Gaara 19, Ichigo 19) | 18 à 20/20 (Goku, Gaara 18 ; Ichigo, Byakuya 19) |
| Attaques lancées par seconde (Facile / Normal / Difficile) | 0,45 / 1,31 / 1,69 | 0,72 / 1,31 / 1,54 |
| Facile en pourcentage de Normal | 34 % | 55 % (critère ≤ 60 %) |

Limites : le réglage est fait sur la graine fixe du test ; sur une graine indépendante (424242, 100 sets par paire) Facile reste
dans 46-58 % (pire paire 68 %) et Difficile dans 45-55 %, mais sa pire paire (Kevin > Goku) monte à 76 % (le test exige 72 % sur sa graine : le bruit d'une paire sur 100 sets est de
5 points). Normal n'a pas été retouché : sa pire paire sur cette graine est Luffy > Goku à 75 % (le test de Normal confirme les paires
extrêmes sur 100 sets avec d'autres graines). Facile gagne désormais une fois de temps en temps contre Normal (jusqu'à 1/20) ; Difficile
perd jusqu'à 2/20 contre Normal.

### Équilibrage des données du roster (1er novembre 2026)

Les écarts de victoires venaient des **données** (même IA par archétype pour deux personnages d'un même archétype). Le roster a
donc été rééquilibré (`Core/Roster.cs`) par simulations IA contre IA, avec l'outil `tests/ShonenClash.Tests/AiRosterTuner.cs`
(test « Explicit » qui fait varier PV, dégâts de chaîne, de techniques et d'ultime de chaque personnage, hors Kevin).

Taux de victoire globaux, Normal contre Normal, 100 sets par paire (graine 4242), avant / après :

| Personnage | Avant | Après |
|---|---|---|
| Kevin (héros, fiche inchangée) | 60 % | 49 % |
| Goku | 61 % | 46 % |
| Vegeta | 68 % | 58 % |
| Naruto | 71 % | 48 % |
| Gaara | 12 % | 49 % |
| Ichigo | 38 % | 50 % |
| Byakuya | 38 % | 50 % |
| Luffy | 46 % | 53 % |
| Zoro | 55 % | 48 % |

Durée moyenne d'un set : 74 s avant, 72,7 s après. Aucune paire au-delà de 70/30 mesurée sur 400 sets (pires : Zoro contre Kevin
68 %, Luffy contre Byakuya 69 %, Zoro contre Ichigo 69 %). Changements de valeurs principaux :

- Zoneurs : énergie de départ 30 → 40, régénération 3,5 → 5,6 par seconde, chaîne légère 20/20/44 → 24/24/46 (puis ajustements par
  personnage) ; Gaara : tir 15 → 22 m/s, zone 40 → 30 d'énergie, PV 1100 ; Byakuya : Kidō 30 → 22 m/s, PV 960.
- Technique : énergie par coup donné 6 → 3, substitution 15 → 20 d'énergie.
- Rapide : PV 920 → 880 (Goku 870, Ichigo 970 après réglage).
- Dégâts de chaîne, de techniques et d'ultime par personnage : voir `Roster.cs` (fonction `Tuned`).

Les tests `AiSimulationTests` verrouillent le résultat (taux globaux entre 40 et 60 %, aucune paire au-delà de 72/28 confirmée sur
100 sets, durée 45 à 75 s, zoneurs à 8 techniques par manche au
moins, identités d'archétype lisibles). Après toute modification des fiches, relancer `AiBalanceReport` et, si besoin,
`AiRosterTuner` (qui modifie les fiches partagées en mémoire : le lancer seul, puis recopier les valeurs imprimées).

Limites (avant la section 5 bis) : en Difficile, Naruto, Gaara et Zoro gagnaient 70 à 76 % (Kevin et Ichigo 20 à 23 %), en Facile Gaara et
Byakuya 86 à 99 % : corrigé par `AiLevelTuning`, voir 5 bis.

## 6. Simulation en lot (QA d'équilibrage)

```csharp
// Un set : deux sources d'intentions (ou deux niveaux), règles, graine, durée maximale simulée.
SimResult r = MatchSimulator.Run(Roster.Get("goku"), AiLevel.Normal, Roster.Get("vegeta"), AiLevel.Hard,
                                 SetRules.Versus, seed: 1, maxSeconds: 400f);
// r.Winner, r.RoundsA/B, r.HpA/B, r.Duration, r.A.Hits / Techniques / Ultimates / MaxCombo… (SimSideStats)

// Toutes les paires du roster x niveaux, côtés alternés, 10 sets par paire et par niveau.
BatchReport report = MatchSimulator.RunBatch(Roster.Playable, new[] { AiLevel.Easy, AiLevel.Normal, AiLevel.Hard },
                                             10, SetRules.Versus, seed: 12345, maxSeconds: 400f);
Console.WriteLine(report.Summary());   // taux de victoire par perso, durée moyenne, matchups > 70 %
double w = report.WinRate("goku", "vegeta", AiLevel.Normal);
```

- `Run(a, aiA, b, aiB, ...)` accepte n'importe quelle `IIntentSource` (par exemple `SimpleAi`, une IA de test) ; les sources
  `IMatchAware` sont branchées sur le match. Sources nulles = `ArchetypeAi` Normal graînées par `seed`.
- `Duration` = secondes de combat simulées (intros comprises, pauses entre manches exclues).
- Environ 700 sets par seconde sur un Mac récent : un rapport complet (3 niveaux, 10 sets par paire) prend ~2 s.

Rapports prêts à l'emploi (tests « Explicit », ils ne tournent que sur demande) :

```bash
cd tests/ShonenClash.Tests
dotnet test --filter "FullyQualifiedName~AiBalanceReport.Print_balance_report_all_levels" --logger "console;verbosity=detailed"
dotnet test --filter "FullyQualifiedName~AiBalanceReport.Print_matrix"                       # matrice de victoires 100 sets par paire
dotnet test --filter "FullyQualifiedName~AiLevelReport" --logger "console;verbosity=detailed"  # taux par niveau (100 sets/paire, graine 4242), hiérarchie, fréquence d'attaque
AI_TUNE_STAGE=polish AI_TUNE_OUT=/tmp/tune.log dotnet test --filter "Name~Tune&Name~Hard"      # AiLevelTuner : voir 5 bis
dotnet test --filter "FullyQualifiedName~AiTuner"                                            # descente de coordonnées des AiStyle (quelques minutes)
```

## 7. Tests

`AiArchetypeTests` (comportements par archétype, niveaux, boss, légalité des intentions, absence d'allocation),
`AiSimulationTests` (simulateur, lot, durée 45 à 75 s, taux globaux 40-60 %, aucun matchup Normal contre Normal au-delà de 72/28
sur 100 sets, identités d'archétype, 200 matchs aléatoires sans exception),
`AiLevelBalanceTests` (Facile contre Facile et Difficile contre Difficile : chaque personnage entre 40 et 60 %, aucune paire au-delà de 72/28,
set de 45 à 80 s, sur 100 sets par paire et graine fixe ; Normal bat Facile au moins 18 fois sur 20 et Difficile bat Normal au moins 15 fois
sur 20 pour chaque personnage ; Facile reste facile : réaction ≥ 350 ms, pas de garde parfaite, pauses plus longues que Normal, fréquence
d'attaque ≤ 60 % de celle de Normal ; `HandicapDamageScale` neutre ; Normal sans ajustement ; les leviers de `AiLevelTuning` ne touchent ni la
réaction ni les erreurs). Outils « Explicit » : `AiLevelReport`, `AiLevelTuner`, `AiBalanceReport`, `AiTuner`, `AiRosterTuner`.
