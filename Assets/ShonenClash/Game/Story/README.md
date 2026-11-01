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
| `StoryBattleBridge.cs` | **Vide (phase 2)** : la doc de la classe décrit tout ce qu'il devra faire dans l'arène. |

## Flux complet

1. Menu → onglet Histoire : `StoryPanel.Build` crée (ou retrouve) le `StoryRunner`, qui charge le profil
   (`ProfileRepository` sur `StoryRunner.SaveStoreFactory()`). La carte montre chaque chapitre écrit : verrouillé / en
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

- **Sauvegarde** : `StoryRunner.SaveStoreFactory` vaut `() => new InMemorySaveStore()` (perdu à la fermeture).
  L'orchestrateur doit écrire, après la fusion de p2-flow :
  `StoryRunner.SaveStoreFactory = () => new PlayerPrefsSaveStore();` (avant la première ouverture de l'écran Histoire,
  par exemple dans `MenuBootstrap.Awake`). Si un autre écran tient déjà un `PlayerProfile`, utiliser le même stockage.
- **Coquille du menu** : le panneau suppose `MenuShell.ShowPanelHandler` / `BackHandler` branchés par p2-flow. Le bouton
  « Retour » appelle `MenuShell.Back()`.
- **Sons** : `UiTap` sur tous les boutons, `UiConfirm`, `UiBack`, `DialogueBlip`, `LevelUp`, `Victory`, `Defeat`
  (via `AudioDirector.Sfx`, sans effet en mode silencieux).

## Attend la phase 2 (après la fusion de p1-unity)

`StoryBattleBridge` (voir sa doc) : application des techniques/bonus/plafond de PV du héros et des facteurs de
l'adversaire dans l'arène, indices pendant le combat (`Hud.ShowHint`), bannière « PHASE 2 » + nom de l'attaque signature
sur `PhaseTwo`, superposition du tutoriel (consigne, progression, éloge, passer), mannequin d'entraînement à la place
de l'IA, remplissage de `GameSession.LastOutcome` et retour au menu. L'IA (agent ai) doit utiliser
`BattleNode.Phase2SignatureSlot` (ou la technique 2 des boss) en phase 2.

## Limites connues

- **Compétences offertes** : `PlayerProfile` n'a pas d'API de don gratuit ; `StoryRewards.GrantSkill` ajoute la
  compétence même sans prérequis, mais son coût compte dans les points dépensés. Avec la courbe actuelle le héros a
  largement les points (niveau ~11 au début de l'arc 1). Proposition : `PlayerProfile.GrantSkill(id)` qui exclut les
  compétences offertes du coût (côté Progression).
- Pas de rejeu des combats déjà gagnés ni de réinitialisation depuis l'écran (`StoryRunner.ResetProgress()` existe).
- L'interface n'a pas été vue dans Unity (agent sans éditeur) : tailles et positions à vérifier sur appareil, en
  particulier la largeur des colonnes de l'arbre sur un écran 4:3.
