# À faire sur le Mac de Kevin

Suite de la branche `claude/idees-50` (23 novembre 2026). Tout ce qui demande Unity, Xcode, un téléphone ou une décision de
Kevin. Le noyau (C# pur) est fait et testé hors Unity (626 tests verts, aussi en fr-FR, noyau compilé en netstandard2.1) ;
**rien côté `Game/` n'a été compilé ni lancé** : commencer par la section 0.

Rappel des commandes : `tools/csc-check.sh` (Core + Game + Editor en 2 s), `dotnet test tests/ShonenClash.Tests`, Setup
puis autotests Mac (voir `docs/tech/etat-projet.md`, « Commandes »).

## 0. Vérifier d'abord ce qui a été codé sans Unity

- [ ] `git checkout claude/idees-50` puis `tools/csc-check.sh` : Core, Game et Editor compilent (nouveaux fichiers Core,
      énumérations allongées, `FighterModel` en classe partielle). Attendu : trois « OK ».
- [ ] Ouvrir le projet (ou `BuildScript.Setup` en batchmode) : import sans erreur ; les `.meta` créés à la main pour les
      nouveaux fichiers (`Core/FighterModel.*.cs`, `MatchReplay.cs`, `Net/IntentDelayLine.cs`, `Net/MovementPredictor.cs`,
      `Ux/Credits.cs`, `Modes/TrainingReadout.cs`, `Modes/ArcadeEndings.cs`, `Progression/VersusRecords.cs`,
      `Progression/RecentFights.cs`, `Story/Challenges.cs`) sont gardés tels quels (`git status` propre après l'import).
- [ ] Template retiré (idée 41) : plus d'`Assets/TutorialInfo` ni de `Readme.asset`, plus de SampleScene dans File > Build
      Profiles ; Menu et Arena toujours en scènes 0 et 1. Attendu : aucune erreur « missing script ».
- [ ] Autotest combat Mac (`-shonen-autotest`) et autotest histoire (`-shonen-story-autotest … all`) verts : les règles de
      combat ont changé (voir section 2).
- [ ] Autotest réseau Mac ↔ A17 (`-shonen-net-autotest host` / `join:…`) vert : le protocole a un message de plus (Pause),
      ignoré par un ancien build.
- [ ] `python3 tools/check-meta.py` : OK. Avertissement attendu pour `Assets/Resources.meta` (dossier vide côté git,
      rempli chez toi par des fichiers ignorés) : rien à faire, ou supprimer le `.meta` si le dossier n'existe pas.

## 1. Décisions de Kevin (réglages prudents mis par défaut, faciles à changer)

- [ ] **Saisie = ATK pendant GARDE** (idée 12) : avant, ATK depuis la garde lançait un coup léger ; maintenant c'est une
      saisie. Garder, ou choisir un autre geste. Réglages : `FighterStats.Grab*`.
- [ ] **Geste de la charge de ki** (idée 24) : `FighterIntent.ChargeHeld` existe, aucun bouton ne le pose encore.
      Proposition : maintenir GARDE + stick vers le bas, ou un bouton dédié. Réglages : `FighterStats.Charge*`.
- [ ] **Choc de deux ultimes simultanés** (idée 5) : aucun ne passe (les deux jauges sont perdues). Alternative : les deux
      passent l'un après l'autre, ou celui qui a le moins de PV gagne.
- [ ] **Esquive parfaite** (idée 6) : fenêtre 0,12 s, dash à plus de 45° du lock, attaquant déséquilibré 0,45 s, +8 énergie
      (`FighterStats.PerfectDodge*`) ; dans quel chapitre placer l'étape de tutoriel `TutorialCondition.PerfectDodge(1)`.
- [ ] Textes : **fins d'Arcade** (`Core/Modes/ArcadeEndings.cs`), **épreuves** (`Core/Story/Challenges.cs` : combats,
      seuils, XP, titres), **crédits** (`Core/Ux/Credits.cs`, signé « Kevin »).
- [ ] **Bonus de Survie** (idée 22) : mode choix désactivé par défaut (le +15 % automatique reste) ; valeurs Soin +30 %,
      Énergie pleine, Dégâts +10 % (plafond +50 %).
- [ ] **Délai d'entrée de l'hôte** (idée 7) : automatique (RTT/2) par défaut ; `HostOptions.LocalInputDelayTicks = 0` le coupe.

## 2. Brancher dans Unity ce que le noyau sait déjà faire

- [ ] **Pause réseau** (idée 2) — `Game/Net/NetMatchBridge.cs` : dans `OnApplicationPause(true)` appeler
      `session.SetLocalAway(true)` (et `false` au retour) ; tant que `session.MatchFrozen`, ne pas avancer le
      `MatchManager` ; panneau « Adversaire absent (17 s) » avec `RemoteAwayTimeLeft` sur `RemoteAwayChanged`.
      Essai : deux téléphones, recevoir un appel pendant le combat, revenir avant 20 s → le combat reprend.
- [ ] **Délai d'entrée de l'hôte** (idée 7) — côté hôte, envelopper la source tactile :
      `new DelayedIntentSource(touch, host.MatchLocalInputDelayTicks)` au début de chaque combat.
- [ ] **Prédiction du client** (idée 8) — `NetMatchBridge` côté client : un `MovementPredictor` par combat ; à chaque tick
      fixe `Tick(intent envoyé, LatestState.B, LatestState.Tick, position affichée de A, stats de B, RTT en ticks, dt)`,
      et afficher `Position` pour le combattant local (A reste interpolé). Ressenti à juger sur deux téléphones.
- [ ] **Code de salon** (idée 23) — `LocalPvpPanel` : l'hôte affiche `address.RoomCode()` ; le champ du client accepte
      « 124 » via `NetAddress.TryParseHostInput(texte, IP locale de LocalNetworkInfo, port, out adresse)`.
- [ ] **Esquive parfaite** (idée 6) — `FeelDirector` / `CombatEventRouter` sur `MatchEventType.PerfectDodge` : ralenti court
      (~0,25 s à 30 %), traînée ; `StoryAutotest.TutorialAutoPilot` : cas `PerfectDodge` (dash latéral 2 ticks avant
      l'impact) avant d'ajouter l'étape à un chapitre.
- [ ] **Saisie** (idée 12) — `MannequinActionMapper` : `FighterState.Grab` (pose de saisie), événements `Grab` / `GrabMissed` /
      `GrabClash` (son, secousse) ; `MixamoClipMap` si un clip de projection existe. Le geste fonctionne déjà (ATK + GARDE).
- [ ] **Charge de ki** (idée 24) — pose et aura sur `FighterState.Charge`, puis le geste décidé dans `PlayerIntentSource`.
- [ ] **Entraînement** (idées 13, 14) — `TrainingBridge` : afficher `FrameAdvantageMeter.Label` (« +3 / -5 ») après chaque
      coup et `InputHistory.Entries` ; boutons ENREGISTRER / REJOUER (`DummyBehavior.Record` / `Playback`), pendant
      l'enregistrement router le stick vers le mannequin avec `FeedPilotIntent`.
- [ ] **Sauvegarde** (idée 9) — `MenuBootstrap.Reload` et `StoryRunner` : afficher `ProfileLoadResult.Message` (bandeau) au
      lieu du seul `Debug.LogWarning` ; gérer aussi `RestoredFromBackup`.
- [ ] **Crédits** (idée 10) — bouton CRÉDITS dans `OptionsPanel` qui liste `Credits.Sections()`.
- [ ] **Replays** (idée 11) — `MatchRecorder` dans `MatchManager` (un `Record` par `SetModel.Tick`), bouton REVOIR sur
      l'écran de résultat (`MatchReplayer`), sauvegarde du dernier enregistrement pour le rapport de bug (idée 45).
- [ ] **Stats de versus et historique** (idées 18, 40) — à la fin d'un versus / Arcade / Survie / PvP :
      `profile.Versus.Record(perso, adversaire, ±1/0)` et `profile.Recent.Add(new FightRecord {…})` ; écran de stats et
      liste des 10 derniers combats à côté de `LastFightPanel`.
- [ ] **Épreuves** (idée 19) — écran listé après l'histoire (`ChallengeCatalog.IsUnlocked`) ; dans `StoryBattleBridge`, un
      `ChallengeTracker` observé à chaque tick, puis `profile.CompleteChallenge(...)` si `Succeeded`.
- [ ] **Facile pour ce combat** (idée 20) — écran de défaite : si `session.ShouldOfferEasyFight`, boîte « 3 défaites de
      suite… » (`StoryDifficultyRules.EasyOfferText`) → `AcceptEasyFight()` ; `StoryRunner.CurrentDifficulty()` doit lire
      `setup.Difficulty` au lieu de l'option globale.
- [ ] **Fins d'Arcade** (idée 21) — `ModeResultsPanel` après le boss : `ArcadeEndings.For(perso)`.
- [ ] **Bonus de Survie** (idée 22) — si validé : `new SurvivalRun(…, bonusChoice: true)`, écran de choix sur
      `PendingChoice` (`Offer`, `SurvivalRun.Label`), énergie pleine via `ConsumeFullEnergy()`, dégâts via
      `PlayerDamageFactor` (par exemple sur `FighterModel.DamageMultiplier` du joueur).

## 3. Idées à faire entièrement sur le Mac

- [ ] **1. Victoire d'histoire sauvegardée dès la fin du combat** — `StoryRunner` / `MatchManager.Finished` : appeler
      `StorySession.ResolveBattle` et sauvegarder tout de suite en mode Histoire (au lieu d'attendre le retour au menu via
      `GameSession.LastOutcome`). Essai A17 : gagner, tuer l'app sur l'écran de résultat, relancer → combat validé.
- [ ] **3. Écran allumé** — `Screen.sleepTimeout = SleepTimeout.NeverSleep` dans l'arène, `LocalPvpPanel` et `DialogueBox`,
      `SleepTimeout.SystemSetting` au retour au menu. Essai : téléphone posé 2 min au lobby, il ne s'éteint pas.
- [ ] **15. Option « Réduire les effets »** — `OptionsPanel` : interrupteur lié à `FeelSettings.Enabled`, enregistré dans
      `PlayerOptions` (nouveau champ, lu avec tolérance). Attendu : plus de secousses ni de flashs.
- [ ] **16. Dialogues** — `DialogueBox` : vitesse (lent / normal / rapide autour de 42 car./s), mode auto, historique ;
      à caler sur les maquettes de Kevin.
- [ ] **17. Match miroir** — teinte ou contour coloré pour P2 quand les deux persos sont identiques (`ToonMaterials`,
      `CombatPalette`).
- [ ] **25. Perso aléatoire** — case « ? » pour P1 et P2 dans `SelectPanel` et au lobby PvP.
- [ ] **26. Position des boutons** — mode « déplacer les boutons » dans les options, décalages dans `PlayerOptions`.
- [ ] **27. Glisser pour orienter la caméra** — `ArenaCamera`, zone libre de l'écran, lock prioritaire ; essai au doigt.
- [ ] **28. Menus à 30 i/s** — `MenuBootstrap` : `Application.targetFrameRate = 30` ; l'arène garde 60. Mesure A17.
- [ ] **29. Retirer vroid_seed du build** — sortir `Resources/Characters/vroid_seed` de `Resources` ou l'exclure dans
      `BuildScript` hors build de dev ; vérifier la taille de l'APK (−6,6 Mo) et `-shonen-model kevin=vroid_seed` en dev.
- [ ] **30. Chauffe sur 20 minutes** — `PerfLogger` : état thermique et batterie dans `soak-results.json` ; endurance A17.
- [ ] **31. Cache des musiques** — `MusicDirector` : PCM de `MusicSynth.Render` mis en cache dans `persistentDataPath`
      (clé = hachage du thème) ; comparer le temps de lancement.
- [ ] **32. Autotests en build de dev seulement** — `AutotestRunner`, `NetAutotest`, `StoryAutotest` derrière
      `Debug.isDebugBuild` ou un define posé par `BuildScript`.
- [ ] **33. Ultime annulé au gong** — scénario d'autotest Mac dédié : ultime qui touche sur le tick du gong ; vérifier que
      `MatchManager` et `UltimateDirector` gèrent `CinematicEnded` à 0 dégât après `RoundFinished`.
- [ ] **42. Pause PvP par événement** — `HudController.PauseRequested` au lieu de `transform.Find("Top/Pause")` dans
      `NetMatchBridge`.
- [ ] **44. Découper HudController** — avec les maquettes de Kevin (barres, chrono, boutons, résultat).
- [ ] **45. Rapport de bug exportable** — bouton des options : 200 dernières lignes de log, version, dernier replay
      (`MatchRecording.Serialize()`), partage du fichier.
- [ ] **46. Clé de signature Android fixe** — keystore personnel hors dépôt, lu par `BuildScript` (chemin et mots de passe
      en variables d'environnement, jamais dans git).
- [ ] **47. Numéro de build** — `AndroidBundleVersionCode` = nombre de commits dans `BuildScript`, version + commit sur
      l'accueil.
- [ ] **50. Haptique iOS** — petit plugin `UIImpactFeedbackGenerator` (Xcode, iPhone) branché dans `Haptics.cs`.

## 4. Branches à supprimer sur origin (idée 49, avec ton accord — rien n'a été supprimé)

| Branche | État | Proposition |
|---|---|---|
| `claude/ultimate-at-time-up` | refusée (remplacée par `ultimate-void-after-time-up`), non fusionnée | supprimer, ne jamais fusionner |
| `claude/ultimate-void-after-time-up` | fusionnée dans main | supprimer |
| `claude/ci-dotnet-tests` | fusionnée dans main | supprimer |
| `claude/ux15` | fusionnée dans main | supprimer |
| `claude/suite` | fusionnée dans main | supprimer |
| `claude/idees-50` | cette branche, à relire | garder jusqu'à la fusion |

Commande, une fois d'accord : `git push origin --delete claude/ultimate-at-time-up claude/ultimate-void-after-time-up claude/ci-dotnet-tests claude/ux15 claude/suite`.
