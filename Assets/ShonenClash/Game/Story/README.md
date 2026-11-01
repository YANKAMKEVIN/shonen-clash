# Mode histoire (`ShonenClash.Game.Story` + `ShonenClash.Core.Story`)

Agent p3-story, vague 2. Contenu (prologue, arc 1) : `Core/Story/*Content.cs` et `docs/story/*`. Progression :
`Core/Progression/README.md`. Contrat avec l'arène : `Game/Flow/GameSession.cs`.

## Ce qui existe

### Noyau (C# pur, testé : `tests/ShonenClash.Tests/Story*.cs`, `HeroTechniquesTests.cs`)

| Fichier | Rôle |
|---|---|
| `Core/HeroTechniques.cs` | Une `TechniqueDef` par compétence équipable : `noyau_tir`, `noyau_frappe` (roster), `ki_teleport` (ruée téléportée), `ki_aura` (zone courte), `ninja_clones` (zone à délai), `zanpakuto_liberee` (onde de lame), `fruit_capacite` (ruée longue). `Resolve(ids)` → 3 emplacements (null = vide), `Equip(hero, ids)`. L'id de technique = l'id de compétence. |
| `Core/Roster.cs` (boss) | Gardien du Noyau : t1 « Éclat de pierre » (tir), t2 **« Onde du Noyau »** (zone 5,5 m, startup 0,75 s, récupération 0,7 s). Ombre du Noyau : t2 « Éclipse noire » (zone 5,5 m, 0,8 s). |
| `Core/Story/StoryNodes.cs` | `BattleNode.Phase2SignatureSlot` : emplacement de la technique signature de phase 2 (Gardien 1, Vegeta 0, -1 hors boss). |
| `Core/Story/TutorialEvaluator.cs` | `TutorialEvaluator` : étapes `MoveFor`, `GuardHits`, `LandCombo`, `UseTechnique`, `DashTimes`, `PerfectGuard` à partir de `MatchModel.Events` + `FighterView` du héros ; `StepIndex`, `ProgressLabel` (« 2/3 », « 1,5/3 s »), `ProgressRatio`, `PraiseText` (éloge 1,6 s entre étapes), `StepJustCompleted`, `Completed`, `SkipStep`, `SkipAll`. `TrainingDummyIntent` : mannequin (`IIntentSource`) passif ou qui s'approche et frappe toutes les 1,8 s (coups lourds pour la garde parfaite). |
| `Core/Story/StorySession.cs` | Logique du mode histoire sur un `PlayerProfile` : nœud courant, `CompleteDialogue`, `CompleteTutorial`, `ClaimReward`, `ResolveBattle`, `CompleteChapter`, `PrepareBattle` (→ `StoryBattleSetup`), carte des chapitres (`GetAllStatuses`), `LevelSnapshot` (barre d'XP avant/après), `StoryRewards`, `StoryLoadout`. |

### Unity (`Game/Story`)

| Fichier | Rôle |
|---|---|
| `StoryRunner.cs` | Directeur `DontDestroyOnLoad` (`StoryRunner.Ensure()`), profil + session, enchaînement des nœuds, `GameSession` → arène, retour au menu, sauvegarde après chaque nœud, surimpression (ordre de tri 100). |
| `StoryPanel.cs` | Écran `MenuShell.Story` (enregistré par `[RuntimeInitializeOnLoadMethod]`) : onglets Chapitres / Compétences / Techniques. |
| `DialogueBox.cs` | Boîte de dialogue anime (portrait = pastille couleur + initiale, gauche/droite, machine à écrire avec `DialogueBlip`, cadre selon l'émotion, tap = finir la ligne puis suivante, « Passer »). |
| `StoryScreens.cs` | Écrans de récompense, de résultat de combat (détail d'XP, barre de niveau animée, `LevelUp`), de fin de chapitre ; `LevelBar`. |
| `StoryUi.cs` | Outils uGUI (style `HudController`), couleurs des locuteurs, émotions, univers. Aucune dépendance à `UiKit`. |
| `StoryBattleBridge.cs` | Pont arène (créé par `GameBootstrap.OnMatchCreated` en mode Story) : héros (techniques exactes, bonus de l'arbre, plafond de PV), indices, phase 2 des boss, tutoriel (mannequin, évaluateur, superposition), fin et retour au menu. |

## Flux complet

1. Menu → onglet Histoire : `StoryPanel.Build` crée (ou retrouve) le `StoryRunner`, qui travaille sur le profil du
   menu (`MenuBootstrap.Profile`, sauvegardé par `MenuBootstrap.SaveProfile()` : une seule instance pour les options et
   l'histoire ; `StoryRunner.UseMenuProfile = false` repasse sur un profil propre via `SaveStoreFactory`). La carte montre chaque chapitre écrit : verrouillé / en
   cours / terminé, titre, univers, combats gagnés x/N, barre de progression des nœuds ; le détail montre le résumé,
   le plafond de niveau, la prochaine étape et le bouton **COMMENCER / CONTINUER** (`StoryRunner.Continue()`).
2. `Continue()` joue le nœud courant (`profile.Story.CurrentChapter` + `NextNodeIndex`) :
   - **Dialogue** → `DialogueBox` ; à la fin, nœud suivant, sauvegarde, et on enchaîne.
   - **Récompense** → `StorySession.ClaimReward()` : XP, compétence offerte (`StoryRewards.GrantSkill`), technique
     équipée (`EnsureEquipped`, remplace T2 si T1/T2 sont pleins pour qu'elle soit jouable tout de suite) ; sauvegarde ;
     écran de récompense (son `LevelUp` si niveau) ; « Continuer » enchaîne.
   - **Combat / tutoriel** → `PrepareBattle()` puis `ApplyToGameSession` : `Mode = Story`, `P1 = kevin`,
     `P2 = adversaire` (mannequin = `kevin` nommé « Mannequin d'entraînement »), `P2DisplayName`, `AiLevel`, `ArenaId`,
     `RoundsToWin = 1`, `RoundSeconds` (999 s pour un tutoriel), facteurs PV/dégâts, `HeroHpCapped`,
     `HeroEquippedTechniqueIds` (profil ; un tutoriel y ajoute les techniques qu'il exige), `StoryChapterId`,
     `StoryNodeId`, `LastOutcome = default` ; chargement de la scène `Arena`.
   - **Dans l'arène** (`StoryBattleBridge`, abonné à `GameBootstrap.OnMatchCreated`, avant le premier tick) :
     - héros : `HeroTechniques.Equip` (les ids d'arbre que `FighterSetup` ne connaît pas), PV × `HpMultiplier`,
       énergie max × `EnergyMultiplier`, dégâts × `DamageMultiplier` (`FighterSetup.ApplyDamageFactor`), puis plafond
       `BattleRules.HeroHpCap`. L'adversaire (PV, dégâts, nom) est déjà réglé par `GameBootstrap` / `FighterSetup` ;
     - combat : `BattleNode.Hints` en rotation (`Hud.ShowHint`, 6 s, pause 3 s, 2 tours) ; boss : à `PhaseTwoReached`,
       bannière « PHASE 2 », flash violet, puis bannière du nom de la signature, `Phase2Banner` + `Phase2Hints` en indices,
       annonce (`ShowCallout`) à chaque lancer de la technique `Phase2SignatureSlot` ;
     - tutoriel : `P2.Source = TrainingDummyIntent`, `TutorialEvaluator.Tick(Set.Events, P1.Model.View)` sur
       `AfterTick`, superposition (titre + étape x/N, consigne ou éloge, barre et « 2/3 », « PASSER L'ÉTAPE »,
       « QUITTER »), PV des deux combattants remis à fond sous 50 %, énergie pleine pendant une étape de technique ;
       réussite → bannière « TUTORIEL RÉUSSI ! » puis `FinishExternal` (`P1Won = true`) ; « Quitter » →
       `LastOutcome` invalide pour l'histoire (`Valid`, `P1Won = false`) ;
     - fin : `ShowResultOnFinish = false` (l'écran de résultat est celui de l'histoire), retour au menu 2,8 s après la
       fin d'un combat (0,3 s après un tutoriel).
   - **Fin de chapitre** → `CompleteChapter()` : chapitre suivant, `AdvanceChapter()` libère l'XP conservée sous l'ancien
     plafond ; écran de fin (« Chapitre suivant » ou « La suite arrive bientôt »).
3. Retour de l'arène : la scène `Menu` se recharge ; un abonnement statique à `SceneManager.sceneLoaded` voit
   `GameSession.Mode == Story && LastOutcome.Valid`, attend une frame (la coquille se construit), ouvre
   `MenuShell.Story` puis traite le résultat une seule fois (`LastOutcome.Valid = false`), si `StoryNodeId` est bien le
   nœud courant :
   - **combat gagné** → `PlayerProfile.RecordBattle` (XP `XpRewards`, première victoire, meilleur rang), nœud suivant,
     sauvegarde, écran de résultat (détail d'XP, barre animée, points de compétence) → « Continuer » ;
   - **combat perdu** (ou nul, ou déconnexion) → XP de consolation, même nœud, « Réessayer » / « Quitter » ;
   - **tutoriel réussi** (`P1Won`) → nœud suivant ; on enchaîne sauf si c'est un combat (bouton « Continuer »).
4. Onglet **Compétences** : 6 colonnes (une par arc), carte par compétence (nom, type, coût ou « acquise », couleur
   selon `SkillTree.Evaluate`), détail en bas (description, prérequis, état) et **DÉBLOQUER** (`TryUnlockSkill`, sauvegarde).
5. Onglet **Techniques** : T1, T2, T3 (T3 verrouillé avant l'arc 2 ou les Clones), liste des techniques débloquées
   (type, énergie, dégâts) ; toucher = `EquipTechnique` sur l'emplacement choisi ; « Retirer » vide l'emplacement.

## Branché / à brancher

- **Sauvegarde** : profil partagé avec le menu (`MenuBootstrap.Profile` / `SaveProfile`, PlayerPrefs). Deux instances
  distinctes s'écraseraient (options contre avancement), d'où ce choix. `SaveStoreFactory` (réglé par `MenuBootstrap`)
  ne sert que si `UseMenuProfile = false`.
- **Coquille du menu** : `MenuBootstrap.OpenInitialPanel` ouvre déjà l'écran Histoire au retour d'un combat d'histoire ;
  le retour est le bouton commun de la coquille (le panneau n'en dessine pas).
- **Sons** : `UiTap` sur tous les boutons, `UiConfirm`, `UiBack`, `DialogueBlip`, `LevelUp`, `Victory`, `Defeat`
  (via `AudioDirector.Sfx`, sans effet en mode silencieux).

## Histoire complète (6 chapitres)

- **Carte des chapitres** : prologue → final, cartes compactes qui se partagent la hauteur disponible (au moins
  7 rangées, quelle que soit la taille de l'écran) ; chapitres verrouillés avec leur vrai titre, univers et plafond de
  niveau (sélectionnables pour lire le résumé) ; carte « X : bientôt » si un chapitre n'est pas encore écrit ; carte
  « Histoire terminée » après `final_end` (récapitulatif et bouton « REJOUER UN CHAPITRE »).
- **Carte-titre** (`ChapterTitleCard`) : à l'entrée d'un chapitre (premier nœud), plein écran de 2 s, bande inclinée à
  la couleur d'énergie de l'univers qui glisse depuis la gauche, « ARC 2 — LA FORÊT NINJA », univers et plafond,
  son `RoundStart` ; toucher pour passer. Une fois par chapitre et par session.
- **Écran de fin** (`StoryScreens.ShowStoryEnd`) après `final_end` : ciel étoilé procédural (texture déterministe,
  dérive lente), épilogue, « FIN DE L'HISTOIRE V1 », récapitulatif (niveau, combats gagnés / total, meilleur rang,
  meilleur combo), crédits, « RETOUR AU MENU » (accueil).
- **Rejouer un chapitre** (`StoryReplay`) — règle : sur un chapitre **terminé**, on rejoue **ses combats seulement**,
  dans l'ordre (boss compris, indices et phase 2), sans dialogues, tutoriels ni récompenses. **Le profil n'est jamais
  modifié** (ni XP, ni niveau, ni statistiques, ni meilleur rang, ni sauvegarde) : pas d'XP double possible. Le héros
  joue avec son équipement et ses compétences actuels. État en mémoire ; écran de résultat dédié (« COMBAT SUIVANT »,
  « RÉESSAYER », « QUITTER », « CHAPITRE REJOUÉ »).
- **Tutoriels** : `SubstituteTimes` (« 0/1 », énergie rechargée), `PerfectGuard(2)` de l'arc 4 : chaque coup lourd du
  mannequin est annoncé (« COUP LOURD ! » au-dessus de lui) quand il s'arme.
- **Boss** : bannière « PHASE 2 » + nom de la signature et annonce à chaque lancer pour tous les boss (Gardien, Vegeta,
  Gaara t2, Byakuya t1 = pétales, Luffy t2, Ombre t2), via `Phase2SignatureSlot`.

## Autotest du mode histoire (`StoryAutotest.cs`)

```
ShonenClash.app/Contents/MacOS/ShonenClash -shonen-story-autotest <dossier> \
    [-shonen-story-chapter all|prologue|arc1_dragonball|arc2_naruto|arc3_bleach|arc4_onepiece|final] -logFile <dossier>.log
```

- Défaut : `prologue`. `all` = les 6 chapitres à la suite. Un chapitre seul : les chapitres précédents sont « sautés »
  (`SkipChapter` : XP jusqu'au plafond de chaque chapitre, compétences et techniques offertes par leurs récompenses,
  combats marqués gagnés au rang C, puis `AdvanceChapter()`), donc le héros arrive au plafond du chapitre précédent.
- Tout combat perdu 2 fois ou plus est signalé dans `warnings` (« équilibrage : combat X perdu N fois »).
- Profil neuf **en mémoire** (`StoryRunner.UseMenuProfile = false`, `StoryRunner.StoreOverride = new InMemorySaveStore()`) :
  la sauvegarde PlayerPrefs n'est ni lue ni écrite par l'histoire.
- Enchaînement : écran Histoire → `Continue()` ; répliques avancées toutes les 0,4 s (log : nœud, n° de réplique,
  locuteur, nombre de caractères) ; tutoriel joué par `TutorialAutoPilot` (déplacement, garde, garde parfaite calée sur
  le startup du coup du mannequin, dash, combo, technique), étape passée de force après 20 s simulées (avertissement) ;
  combats : héros piloté par `GameBootstrap.AiFactory` en Hard, `Time.timeScale = 3`, défaite → « Réessayer » au plus
  3 fois ; récompenses, résultats et fin de chapitre validés en cliquant (par code) leurs boutons.
- À chaque nœud validé : `ProfileSerializer` aller-retour (relu = identique), dépôt du directeur relu (= profil courant),
  aucune régression (chapitre, nœud, XP, combats gagnés, compétences). Log `[ShonenClash][Story]`.
- Captures : `01-dialogue.png`, `02-tutoriel.png`, `03-phase2.png` (si la phase 2 survient), `04-recompense.png`,
  `05-fin-chapitre.png`, `06-histoire-final.png`, `07-carte-titre.png` (première carte-titre), `08-fin-histoire.png`
  (après `final_end`).
- `story-results.json` : `ok`, `chapters` (id, terminé, nœuds parcourus / total, combats gagnés / perdus / relancés,
  étapes de tutoriel passées de force, durée), `profileLevel`, `profileXp`, `skillsUnlocked`, `currentChapter`,
  `saveRoundTrips`, `saveRoundTripsOk`, `captures`, `warnings`, `errors` (erreurs et exceptions Unity). Sortie 0 si ok, 1 sinon.
- Non couvert : interactions tactiles réelles (boutons cliqués par code, pas de raycast), arbre de compétences et
  équipement (aucun achat), « Quitter » du tutoriel, relance de l'appli (la persistance testée est celle du
  `ISaveStore` en mémoire, pas PlayerPrefs sur disque), lisibilité des écrans (à juger sur les captures).

## Retour au menu : contournement

`MenuBootstrap.CurrentPanel` est statique et n'est jamais remis à zéro : au rechargement de la scène Menu, s'il vaut
déjà « histoire », `OpenInitialPanel` / `ShowPanel(Story)` ne construisent rien (écran vide, seulement le fond). Le
`StoryRunner` passe alors par l'accueil puis l'écran Histoire (`StoryPanel.IsShown`). Correctif propre côté menu :
remettre `CurrentPanel = null` dans `MenuBootstrap.OnDestroy` (le même problème touche l'accueil au retour d'un combat
rapide lancé depuis l'accueil).

## À vérifier à l'exécution (pas vu dans Unity)

- Prologue de bout en bout : dialogue → tutoriel (5 étapes, la garde parfaite de l'arc 1 avec les coups lourds du
  mannequin) → combats → boss (bannière PHASE 2 à 50 %) → récompense → fin de chapitre → arc 1.
- Position de la superposition du tutoriel (haut centre, y = −215, 1200 × 200) par rapport au bouton pause et aux
  blocs de vie du HUD ; lisibilité des indices en bas (au-dessus des contrôles tactiles ?).
- Le menu pause « MENU » en plein combat d'histoire renvoie à l'accueil sans résultat (rien n'est enregistré).
- L'IA de boss (agent ai) doit utiliser `BattleNode.Phase2SignatureSlot` (ou la technique 2 des boss) en phase 2 ;
  sinon l'annonce de la signature n'apparaît que si l'IA lance cette technique.

## Limites connues

- **Compétences offertes** : `PlayerProfile` n'a pas d'API de don gratuit ; `StoryRewards.GrantSkill` ajoute la
  compétence même sans prérequis, mais son coût compte dans les points dépensés. Avec la courbe actuelle le héros a
  largement les points (niveau ~11 au début de l'arc 1). Proposition : `PlayerProfile.GrantSkill(id)` qui exclut les
  compétences offertes du coût (côté Progression).
- Pas de réinitialisation depuis l'écran (`StoryRunner.ResetProgress()` existe).
- L'interface n'a pas été vue dans Unity (agent sans éditeur) : tailles et positions à vérifier sur appareil, en
  particulier la largeur des colonnes de l'arbre sur un écran 4:3.
