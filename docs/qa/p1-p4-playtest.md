# Recette P1 → P4 (exécution autonome, 1er novembre 2026)

Relevé des vérifications faites sans Kevin, par l'orchestrateur et les agents. Tout ce qui est noté « vérifié » l'a été
par un test automatique (dotnet, autotest Mac, autotest réseau, autotest histoire) ou par une passe adb sur appareil
avec captures. Ce qui n'a pas pu l'être est listé en fin de document pour les retours de Kevin.

## Appareils

- Galaxy A17 (`R5GYB2R7W2Y`, Android 16, 2340×1080) : passes adb, PvP local côté client.
- Galaxy S24 (`RFCX80Y0FVX`) : passe P0 au matin (58,8 fps), débranché ensuite.
- Mac (build `Builds/macOS/ShonenClash.app`) : autotests, hôte PvP local.

## Noyau (hors Unity)

- 347 tests NUnit verts (`tests/ShonenClash.Tests`) : combat P1/P2 (énergie, ultime, coup lourd, garde parfaite,
  brisage, techniques projectile/zone/rush, substitution, dégressivité, manches, mort subite), roster, IA par archétype
  et simulateur, réseau (codec, sessions, perte 10–20 %, latence 60–80 ms, revanche), progression (courbe, plafonds,
  arbre, sauvegarde, rythme des chapitres), histoire (catalogue, tutoriel, session).

## P1 — un vrai perso (vérifié)

- Autotest Mac (deux IA, ×3) : set complet 2-0 en 55 s, 28 techniques, 4 ultimes lancés dont 1 réussi avec cinématique
  capturée, 0 erreur (`Logs/autotest-w2`).
- Galaxy A17 : 60 fps (min 59) en combat, HUD complet, mannequin toon avec contours, combo ATK et garde réagissent aux
  touches simulées, aucune exception (captures `a17-arena1`, `a17-atk`, `a17-garde`).
- Aperçu visuel : 5 arènes thématisées, 11 mannequins, poses lisibles (`Logs/preview-w1`).

## P2 — versus IA (vérifié)

- Menus sur A17 : accueil, sélection (grille 9 persos, IA, arène, manches, timer), options, écran PvP ; retour d'arène
  avec panneau « Dernier combat ».
- IA par archétype : 3 niveaux, Difficile bat Facile 20/20 pour chaque perso. Fiches du roster rééquilibrées par
  simulation (100 sets par paire) : tous les persos entre 46 et 58 % en Normal (Gaara 12 % → 49 %, Naruto 71 % → 48 %),
  aucune paire au-delà de 70/30, set moyen 73 s (`Core/Ai/README.md`). Difficile et Facile ne sont équilibrés qu'à moitié.
- Endurance Mac (`-shonen-autotest-soak`, ×3) : 20 sets IA contre IA sur les 9 persos et les 5 arènes, 20/20 terminés,
  0 erreur, mémoire stable 175–182 Mo, 59,4 fps (`Logs/soak-mac`).
- Endurance sur le Galaxy A17 (vitesse réelle, ~10 min) : 20/20 sets terminés, 0 erreur, 60,1 fps de moyenne (creux
  au chargement de scène), mémoire 146–164 Mo stable (`Logs/soak-a17`). Mêmes vainqueurs et mêmes durées simulées
  que sur Mac : la simulation est déterministe entre appareils.

## P3 — histoire (vérifié)

- Autotest histoire Mac, prologue + arc 1 : tous les nœuds parcourus (dialogues, tutoriel 5 étapes joué par IA, 9
  combats dont 2 relances, boss en phase 2 avec bannière, récompenses, fin de chapitre), 17 allers-retours de
  sauvegarde identiques, 0 erreur Unity (`Logs/story-w3`). Relance après correctifs et nouvelle courbe d'XP
  (`Logs/story-w3b`) : `ok`, 8/8 et 13/13 nœuds, héros niveau 12 avec 11 points de compétence en fin d'arc 1,
  22 allers-retours de sauvegarde, écran Histoire final correct (chapitres terminés, « Arc 2 : bientôt »).
- Dernière passe après l'équilibrage du roster (`Logs/story-final2`) : `ok`, 1 seule relance (arc1_c4) ; le combat 5 de
  l'arc 1 (Goku) a été ramené en IA Normal car l'IA Difficile le perdait 4 fois de suite après l'équilibrage.
- Correctifs issus du test : rapport d'autotest, écran Histoire vide au retour d'arène (menu), scène de dialogue
  opaque, courbe d'XP (le héros atteignait le plafond du chapitre dès le premier combat).

## P4 — PvP local (vérifié entre Mac et A17)

- Mac hôte / A17 client sur le même Wi-Fi, découverte par IP : lobby, prêt, compte à rebours synchronisé, set complet,
  mêmes scores des deux côtés (1-0), RTT moyen 33 ms, 820 états reçus, 1 463 intentions envoyées, 2 recalages > 2 m
  (remise en place de manche), fermeture propre (`Logs/net-w3`).
- Revanche (`rematch` des deux côtés) : deux sets d'affilée sur la même session, scores identiques des deux côtés,
  RTT 30–32 ms, 0 désynchronisation côté hôte, 3 recalages côté client (remises en place), sortie propre (`Logs/net-w3r`).

## Suite : arcs 2 à 4, final, compétences, polish, musique (vérifié)

- Autotest histoire sur les **six chapitres** (`Logs/story-w7`) : 58 nœuds parcourus, 30 combats gagnés avec 2 relances
  (boss Byakuya et Ombre du Noyau perdus une fois), héros niveau 40 avec les 9 compétences d'histoire, 0 erreur Unity,
  captures de la carte-titre et de l'écran de fin. Difficulté retenue : combats hors boss en Normal au plus, boss en
  Normal (deux phases) sauf Luffy en Difficile atténué.
- Combat avec le polish du ressenti (hit-stop visuel, secousses, bannières anime, VFX, musique) : autotest Mac vert ;
  Galaxy A17 : 6 sets IA contre IA à 60 fps, mémoire 164–172 Mo, 0 erreur (`Logs/soak-a17-w6`).
- Non vu en jeu : visuels des formes du héros (aura, forme libérée, forme finale) et musique à l'oreille.

## Finition 1 : mannequins v2, modes, IA par niveau, musique composée, habillage (vérifié)

- Aperçu Mac (`Logs/preview-w9`) : 11 mannequins v2 (visages, cheveux, tenues, poses d'intro par archétype, 7
  expressions), 6 arènes dont « Le Noyau fissuré ».
- Autotests Mac : combat vert ; histoire six chapitres verte (niveau 40, 2 relances : Gaara et l'Ombre une fois).
- IA : Facile et Difficile équilibrés par archétype (40–60 % à niveau égal, graine fixe), hiérarchie conservée.
- Galaxy A17 (APK v0.2.0 avec icône) : accueil à six boutons, 6 sets d'endurance à 60 fps avec mannequins v2 et
  polish, mémoire 160–182 Mo, 0 erreur (`Logs/soak-a17-w9`).
- Non vu en jeu : modes Arcade/Survie/Entraînement au doigt (écrans et ponts non couverts par les autotests), musique
  composée à l'oreille (extraits WAV transmis à Kevin), écran de chargement et splash.

## Modèle Mixamo sur le héros (vérifié)

- Y Bot + 13 animations exportés depuis le compte Mixamo de Kevin (voir `docs/tech/assets.md`), import humanoïde
  automatique, lecture des clips pilotée par les phases du combat (Playables), matériau toon + contour.
- Bande de captures de profil (`Logs/preview-mix2/*timing*`) : jab tendu à 0,4 de progression, crochet à 0,5, coup de
  pied tendu à 0,4, coude en avant à 0,5 : le contact visuel coïncide avec la fenêtre active du noyau.
- Autotest Mac vert avec le héros Mixamo ; Galaxy A17 : 3 sets à 60 fps, mémoire 173–191 Mo, 0 erreur.
- Suite (2 nov.) : **un modèle Mixamo par personnage** (Remy, Vanguard, Ninja, Yaku, Paladin, Kachujin, Brute, Castle Guard,
  Exo Gray, Nightshade), clips partagés du Y Bot par retarget humanoïde, 3 clips de plus (relevée du ventre, esquive,
  provocation), puis **hybride** : tête, coiffure, visage à expressions et accessoires des mannequins posés sur les os des
  modèles. Aperçu Mac OK (`Logs/preview-hybrid`), autotest vert, A17 à 60 fps avec deux modèles (APK +8 Mo).
- 2 nov. (midi), Kevin garde les corps Mixamo. Têtes et accessoires **vérifiés en mouvement** (coup de pied, au sol,
  combat Mac : `Logs/preview-hybrid/37…41`, `Logs/autotest-hybrid/02-combat.png`) : tout suit les os sans décrochage.
  **FBX allégés** 220 → 32 Mo (`tools/fbx-strip-embedded.py`, blobs de textures vidés, aller-retour octet pour octet
  sur les 27 fichiers) : réimport Unity identique (prefabs inchangés), galerie identique (`Logs/preview-strip`),
  deux autotests Mac verts (0 erreur, 59 fps de moyenne ; creux d'une image aux captures d'écran variables d'un passage
  à l'autre, déjà présents avant), APK 41,5 Mo. A17 : 4 sets (kevin/goku/vegeta/naruto/gaara), 60 fps de moyenne, 0 erreur, 180–202 Mo.
- Historique git purgé des FBX lourds (2 nov., force push validé par Kevin). La fusion des maillages du Y Bot est devenue sans objet (21 nov.) : depuis le héros VRoid, le Y Bot ne fournit plus que les clips partagés et n'est jamais affiché.
- **Goku VRoid Hub** (3 nov.) : VRM d'Aluria Casoru importé sous l'id `goku` à la place du Goku VRoid Studio de Claude (jugé trop
  peu ressemblant par Kevin) : galerie (`Logs/preview-goku2/44-mixamo-modele-goku.png`, pointes, gi, ceinture, bottes ; variantes
  Super Saiyan cachées retirées à la conversion, facteur gris 0,61 neutralisé), autotest Mac vert (`Logs/autotest-goku2/results.json` : Kevin contre Goku, 3 rounds, 0 erreur, 0 exception, 61 s). Galaxy A17 : débranché, soak à faire au prochain branchement.
- **Héros VRoid** (2 nov. soir) : Kevin Hoshino modélisé dans VRoid Studio (style Darui, cheveux blancs façon Ichigo), importé sous
  l'id `kevin` : galerie (`Logs/preview-kevin/43-mixamo-modele-kevin.png`, `13-heros-kevin-*.png`), autotest Mac vert (0 erreur),
  combat capturé (`Logs/autotest-kevin/02-combat.png`), APK 45,1 Mo. Galaxy A17 : 3 sets (Kevin VRoid contre Goku au premier), 60 fps de moyenne, 0 erreur, 181 Mo. Look validé par Kevin.
- **Chaîne VRoid vérifiée** (2 nov. après-midi) avec Seed-san (VRM 1.0, 45 k triangles, 17 matériaux, 7 textures) substitué à
  Kevin : galerie (`Logs/preview-vroid/43-mixamo-modele-kevin.png`, visage et cheveux texturés, contour toon), autotest Mac vert
  (0 erreur, 59 fps de moyenne), combat capturé (`Logs/autotest-vroid/02-combat.png`). Le bras robot du modèle d'essai reste en
  pose de liaison (membre hors humanoïde, propre à ce modèle). Galaxy A17 (APK 45 Mo) : 3 sets avec `model:kevin=vroid_seed,goku=vroid_seed`
  (VRoid contre VRoid au premier set), 60 fps de moyenne, 0 erreur, 178 Mo.

## iOS (simulateur, vérifié)

- `BuildScript.BuildIosSimulator` → projet Xcode `Builds/iOS-sim`, compilé avec `xcodebuild` (SDK simulateur, sans
  signature), installé et lancé sur un iPhone 16 Pro simulé : menu puis combat rapide (arène pont_navire, toon, HUD)
  rendus correctement en paysage (`Logs/ios-sim-menu.png`, `Logs/ios-sim-combat.png`). Pas d'iPhone physique testé.

## Non vérifié (retours de Kevin)

- Ressenti au doigt : taille des boutons, stick flottant, lisibilité des coups et des techniques, difficulté des IA.
- PvP local entre deux téléphones (A17 + S24), découverte par broadcast (testé par IP), coupure Wi-Fi en plein combat.
- Histoire au doigt : tutoriel réel, arbre de compétences et équipement (non exercés par l'autotest), lisibilité des
  dialogues sur téléphone.
- Chauffe et autonomie sur une session de 20 minutes.
