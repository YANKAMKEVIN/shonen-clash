# Game/Modes — Arcade, Survie, Entraînement

Trois modes classiques de jeu de combat, branchés sur l'arène sans toucher à `GameBootstrap` ni au HUD.
La logique pure (tirages, score, soins, continue, mannequin) vit dans `Core/Modes` et est testée hors Unity
(`tests/ShonenClash.Tests/Modes*.cs`).

## Flux

```
Accueil ── ARCADE ──────────► ArcadePanel (grille + records)
   │                           ├─ TOUR DES MONDES ─► ModeSession.StartArcade ─► arène (combat 1/8)
   │                           └─ SURVIE ──────────► ModeSession.StartSurvival ─► arène (adversaire 1)
   └─ ENTRAÎNEMENT ────► TrainingPanel (grille + perso du mannequin) ─► ModeSession.StartTraining ─► arène du Noyau

Arène : GameBootstrap.OnMatchCreated ─► ModeBridge (selon GameSession.Mode) ─► ArcadeBridge / SurvivalBridge / TrainingBridge
Fin de combat ─► écran intermédiaire dans l'arène (superposition) ─► combat suivant = rechargement de la scène Arena
Fin de série ─► record dans le profil ─► scène Menu ─► ModeResultsPanel (empilé sur l'accueil)
```

- **`ModeSession`** (statique) : tournée `ArcadeRun` ou série `SurvivalRun` en cours, réglages d'entraînement, résultat
  à afficher. Survit aux rechargements de l'arène. Remplit `GameSession` (mode, persos, arène, IA, 1 manche, chrono,
  facteurs adverses, `P1StartHpRatio`) puis charge l'arène. Enregistre les écrans du menu (`BeforeSceneLoad`) et ouvre
  l'écran de résultats au retour au menu (`SceneManager.sceneLoaded`, après l'`Awake` de `MenuBootstrap`).
- **`ModeBridge`** (base) : `ShowResultOnFinish = false`, superposition propre (Canvas d'ordre 30, zone sûre), PV de départ
  de P1 (réappliqués si une égalité relance une manche), bouton pause du HUD détourné (`Top/Pause` : REPRENDRE /
  QUITTER avec confirmation), touche Retour (Échap) = pause. Les écrans utilisent `UiKit` / `UiModal` du menu.

## Arcade « Tour des mondes »

- 8 combats : 7 adversaires du roster jouable tirés sans doublon (le perso du joueur exclu), puis le boss
  **Gardien du Noyau** (IA en mode boss, bannière « PHASE 2 ») dans l'arène du Noyau. Les 5 arènes tournent, jamais deux
  fois de suite la même. IA : 2 Facile, 3 Normal, 3 Difficile. 1 manche gagnante de 60 s.
- PV conservés : on commence chaque combat avec les PV de fin du précédent + 30 % des PV max.
- 1 « continue » : après une défaite, CONTINUER recommence le combat avec les PV qu'on avait au début de ce combat ;
  TERMINER finit la tournée (le score compte).
- Score d'une victoire = PV restants × 5000 × multiplicateur d'IA (1 / 1,5 / 2) + 50 par seconde restante
  + bonus de rang de combo (D 0, C 250, B 500, A 1000, S 2000). Affiché entre les combats et à la fin.
- Pause → « QUITTER LA TOURNÉE ? » : abandon, score non enregistré.
- Écran final (menu) : score, temps total, record du personnage, détail des combats ; REJOUER / MENU.

## Survie

- Une seule barre de PV pour toute la série, +15 % des PV max par victoire. Adversaires sans fin : roster jouable en
  boucle, remélangé à chaque tour (jamais le même deux fois de suite), arènes en rotation.
- IA : Facile (adversaires 1–3), Normal (4–7), Difficile ensuite ; au-delà, PV adverses +6 % et dégâts +4 % par
  adversaire (plafonds ×1,6 et ×1,4).
- Score = victoires, puis dégâts infligés pour départager. Pause → « ARRÊTER LA SURVIE ? » (victoires comptées).

## Entraînement

- Arène du Noyau, chrono masqué (manche de 99 999 s), contrôles tactiles visibles.
- PV infinis des deux côtés : remis au maximum 2 s après le dernier coup reçu, et jamais sous la moitié avant un tick.
  Un K.O. accidentel (coup énorme) relance simplement une manche (manches gagnantes et maximum mis à 100 000).
- Joueur : énergie infinie, jauge d'ultime toujours pleine.
- Panneau dépliable « MANNEQUIN : … ▼ » en haut : immobile, garde, garde parfaite (réappui juste avant l'impact,
  `TrainingDummyBrain`), attaque toutes les N s (1 à 4 s, `TrainingDummyIntent`), IA Facile / Normal / Difficile
  (`ArchetypeAi` via `GameBootstrap.AiFactory`), et « REPLACER LES COMBATTANTS ».
- Encadré à gauche : dégâts du dernier coup (gardé, paré, ultime), combo en cours puis dernier combo (coups, dégâts, rang).
- On quitte par la pause.

## Champs ajoutés

- `GameSession` : `GameMode.Arcade`, `GameMode.Survival`, `GameMode.Training` (à la fin de l'enum), `P1StartHpRatio`.
- `PlayerProfile.Modes` (`ModeRecords`) : `ArcadeBestScores` (meilleur score par identifiant de perso), `ArcadeClears`,
  `SurvivalBestWins`, `SurvivalBestDamage`, `SurvivalBestCharacter`. JSON : objet `"modes"`
  (`arcadeBest`, `arcadeClears`, `survivalWins`, `survivalDamage`, `survivalCharacter`).
- `PlayerOptions.StoryDifficulty` (`Easy` / `Normal` / `Hard`, défaut Normal), JSON `options.storyDifficulty`
  (`"easy"`, `"normal"`, `"hard"`). Réglée dans Options (« DIFFICULTÉ HISTOIRE ») et appliquée par
  `StoryRunner.ApplyToGameSession` : Facile ×0,8 PV / ×0,7 dégâts adverses, Difficile ×1,15 / ×1,2
  (`Core/Modes/StoryDifficultyRules`).

## Fichiers

| Fichier | Rôle |
|---|---|
| `ModeSession.cs` | état statique des séries, lancement des combats, records, retour au menu |
| `ModeBridge.cs` | base des ponts (superposition, pause, PV de départ, écrans différés) |
| `ArcadeBridge.cs`, `SurvivalBridge.cs`, `TrainingBridge.cs` | un pont par mode |
| `ArcadePanel.cs`, `TrainingPanel.cs`, `ModeResultsPanel.cs` | écrans du menu (`arcade`, `entrainement`, `modes_resultats`) |
| `CharacterGrid.cs` | grille de choix d'un combattant (style de `SelectPanel`, sans le modifier) |
| `Core/Modes/*` | `ArcadeLadder`, `ArcadeRun`, `ArcadeScore`, `SurvivalRun`, `TrainingDummyBrain`, `StoryDifficultyRules`, `ModeRandom` |
