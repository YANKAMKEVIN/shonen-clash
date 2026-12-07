# À faire sur le Mac de Kevin

Suite de la branche `claude/idees-50` (23 novembre 2026, décisions de Kevin appliquées le même jour). Tout ce qui demande
Unity, Xcode, un téléphone ou une décision de Kevin. Le noyau (C# pur) est fait et testé hors Unity (639 tests verts, aussi en
fr-FR, noyau compilé en netstandard2.1) ; **rien côté `Game/` n'a été compilé ni lancé** (seule modification : l'autopilote
du tutoriel dans `Game/Story/StoryAutotest.cs`) : commencer par la section 0.

Rappel des commandes : `tools/csc-check.sh` (Core + Game + Editor en 2 s), `dotnet test tests/ShonenClash.Tests`, Setup
puis autotests Mac (voir `docs/tech/etat-projet.md`, « Commandes »).

## Identité « planche de manga » (4 décembre 2026, v0.3.0)

Faite et vérifiée sur Mac (build macOS, galerie `-shonen-ui-gallery`, autotests). À voir sur téléphone :

- [ ] A17 : écran titre (portrait encré de Kevin, traits de concentration qui frémissent), fluidité du menu (60 fps attendus,
      le portrait est calculé une fois au lancement).
- [ ] Boutons de combat en bulles d'onomatopée : zone tactile inchangée, vérifier au pouce qu'aucun appui ne se perd.
- [ ] Lisibilité en plein soleil du HUD (bandeaux d'encre, chrono sur case papier).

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
      combat ont changé (voir section 2). Le tutoriel de l'arc 3 a une étape d'esquive parfaite : `TutorialAutoPilot` a un cas
      `PerfectDodge` écrit sans Unity (dash latéral 0,05 s avant l'impact, même règle que le test C# qui la réussit) ; si
      l'autotest bloque sur `arc3_t1`, c'est là qu'il faut regarder (sens de `MoveX` dans l'arène, seuil 0,05 s).
- [ ] Autotest réseau Mac ↔ A17 (`-shonen-net-autotest host` / `join:…`) vert : le protocole a un message de plus (Pause),
      ignoré par un ancien build.
- [ ] `python3 tools/check-meta.py` : OK. Avertissement attendu pour `Assets/Resources.meta` (dossier vide côté git,
      rempli chez toi par des fichiers ignorés) : rien à faire, ou supprimer le `.meta` si le dossier n'existe pas.

## 1. Décisions de Kevin (réglages prudents mis par défaut, faciles à changer)

- [x] **Saisie = ATK pendant GARDE** (idée 12) : **gardée telle quelle** (décision du 23 nov.). Réglages : `FighterStats.Grab*`.
- [x] **Geste de la charge de ki** (idée 24) : **un bouton dédié « KI »** (décision du 23 nov.), pas GARDE + stick bas. Noyau
      fait (`CommandSheet.ChargeButton`, aide-mémoire, historique d'entrées) ; bouton à poser, voir section 2. Réglages :
      `FighterStats.Charge*`.
- [x] **Deux ultimes sur le même tick** (idée 5) : **les deux passent** l'un après l'autre (décision du 23 nov.), A montré en
      premier, K.O. jugé après les deux (double K.O. = nul). Unity à adapter, voir section 2.
- [x] **Esquive parfaite** (idée 6) : étape placée dans **le tutoriel de l'arc 3 (Bleach)**, après la libération d'Éclat
      (décision du 23 nov.). Réglages inchangés : fenêtre 0,12 s, dash à plus de 45° du lock, attaquant déséquilibré 0,45 s,
      +8 énergie (`FighterStats.PerfectDodge*`). Textes de l'étape à relire (`Core/Story/Arc3BleachContent.cs`).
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
      (~0,25 s à 30 %), traînée. L'étape est dans `arc3_t1` et l'autopilote a son cas (section 0) ; essai au doigt du
      tutoriel de l'arc 3 : l'étape doit se réussir en quelques essais.
- [ ] **Échange d'ultimes** (décision 2) — `Game/Combat/UltimateDirector.cs`, `Tick()` : les deux cinématiques s'enchaînent
      sur le même tick (`CinematicActive` ne repasse jamais à faux entre les deux, seul `CinematicOwner` change). Ajouter
      avant `if (active && !_playing …)` : `if (_playing && active && owner >= 0 && owner != _owner) End();` pour relancer
      bandeau, caméra et ralenti avec le second lanceur (même chose côté client PvP, qui passe par `SetExternalState`).
      Un lanceur mis K.O. par le premier ultime garde l'état `Dead` pendant le sien : vérifier que `UltimateDirector` le
      montre quand même (pose de K.O. ou override de cinématique). Essai : autotest ou entraînement, deux ultimes de Zoro
      lancés sur le même tick (`SlotSymmetryTests.Two_ultimates_connecting_on_the_same_tick_favour_nobody` donne le réglage).
- [ ] **Saisie** (idée 12, geste ATK + GARDE gardé) — `MannequinActionMapper` : `FighterState.Grab` (pose de saisie),
      événements `Grab` / `GrabMissed` / `GrabClash` (son, secousse) ; `MixamoClipMap` si un clip de projection existe. Le geste
      fonctionne déjà.
- [ ] **Charge de ki** (idée 24, bouton dédié décidé) — à caler sur les maquettes de Kevin (emplacement, taille, pictogramme) :
      dans `PlayerIntentSource`, une action `Charge` maintenue (`ChargePath`, par exemple `<Gamepad>/leftTrigger`, clavier
      `H`) lue comme `intent.ChargeHeld = _charge.IsPressed()` ; dans `TouchControls.Create`, un bouton libellé
      `CommandSheet.ChargeButton` (« KI ») branché sur ce chemin ; pose et aura sur `FighterState.Charge`
      (`MannequinActionMapper`). L'aide-mémoire de la pause l'affiche déjà (8 gestes, la mise en page tient). Essai : maintenir
      KI au neutre remplit l'énergie, le relâcher ou attaquer l'annule, GARDE + stick bas reste une garde.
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

## Lot 1 de l'univers original (30 novembre 2026)

Les licences sont retirées du code (ids, roster, compétences, arènes) ; l'histoire garde son ancien texte jusqu'au lot 2.

- [ ] `tools/csc-check.sh` : le code Unity (Game, Editor) a été renommé mécaniquement sans Unity sous la main.
- [ ] Ouvrir le projet une fois (ou `BuildScript.Setup`) : les dossiers `Resources/Characters/<id>` sont renommés
      (`goku` → `sora`, etc.), vérifier que chaque perso charge bien son modèle.
- [ ] Autotests combat, histoire et réseau sur le build macOS.

## Lot 2 de l'univers original (4 décembre 2026)

Histoire, épreuves, fins d'arcade et bible réécrites dans l'univers original. Rien de nouveau à brancher dans Unity.

- [ ] `tools/csc-check.sh` (toujours à faire depuis le lot 1) : quelques textes et constantes du code Unity ont encore changé
      (`StoryScreens`, `StoryPanel`, `CombatEventRouter`, `MusicThemes`).
- [ ] Autotest d'histoire `-shonen-story-chapter all` : Tessa ne parle plus (ses répliques sont des narrations), vérifier
      que le dialogue `arc2_d3` s'affiche bien.
