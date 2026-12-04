# Shonen Clash — GDD de cadrage V1

Nom de travail : **Shonen Clash**. Statut : jeu original, publiable.

> **Mise à jour du 4 décembre 2026.** Ce document a été écrit pour un fan game qui reprenait quatre licences existantes. Kevin a décidé le 30 novembre de passer en **univers original** : les quatre licences sont remplacées par quatre mondes créés pour le jeu (les Éclats), décrits dans `docs/story/bible.md`. Les noms ont été remplacés ici ; les passages qui parlent encore de « licence » sont à lire comme « Éclat », et les sections sur le statut non publié et les modèles tiers ne s'appliquent plus.

Version du document : V1 (cadrage). Moteur : Unity 6 + URP. Cible : Android d'abord (Galaxy S24 de dev), iOS plus tard.

---

## 1. Pitch

**Pitch en 3 lignes**

1. Un jeu de combat arène 3D mobile : caméra derrière le perso, lock sur l'adversaire, dash, combos, techniques, ultimes cinématiques.
2. Tu incarnes un héros original, tombé dans un monde où quatre Éclats (les Cimes d'Ambre, le Val des Lanternes, la Cité des Cloches et l'Archipel des Marées) se percutent. Tu progresses, tu apprends leurs styles, tu affrontes leurs champions.
3. Solo (histoire + versus IA) et duel en PvP local entre deux téléphones. Pas de compte, pas de boutique, pas de réseau.

**Ce que le jeu n'est pas**

- Pas un jeu publié, pas un jeu en ligne, pas un jeu monétisé.
- Pas un jeu de combat 2D à input complexes (pas de quarts de cercle).
- Pas une simulation de frames "esport" : on vise la lisibilité et le plaisir sur tactile.
- Pas un gacha : le roster se débloque par la progression.
- Pas un portage fidèle des mécaniques officielles de chaque licence.

---

## 2. Boucles de jeu

### 2.1 Boucle moment à moment (un round, 60 à 90 s)

| Phase | Durée | Ce que fait le joueur |
|---|---|---|
| Intro | 3 à 5 s | Entrée des persos, lock automatique, compte à rebours. |
| Neutre | 10 à 20 s | Approche, dash, jeu de distance, projectiles, lecture de l'adversaire. |
| Engagement | 15 à 30 s | Combos au sol, garde, esquive, contre-attaque. |
| Pic | 5 à 15 s | Jauge pleine : ultime tenté, garanti ou esquivé. |
| Fin | 3 s | KO ou timer à 0, ralenti, écran de résultat. |

Le round se joue en 1 victoire gagnante au mode histoire, en "meilleur des 3" au versus (réglable).
Cible de tension : un round reste ouvert jusqu'au bout grâce à la remontée (voir 3.8) et au timer.

### 2.2 Boucle méta

```
Combat -> XP + points de compétence -> niveau du héros
   -> nouvelles techniques / stats / formes
   -> chapitre suivant -> persos de l'arc jouables en versus
   -> retour au combat avec plus d'options
```

| Élément | Gain | Déblocage |
|---|---|---|
| Niveau du héros | XP par combat (bonus : rang, combo, pas de dégât) | Points de stats, emplacements de techniques |
| Compétences | 1 point par niveau | Arbre à 4 branches (ki, Encre, Résonance, Marée) |
| Roster jouable | Fin d'un chapitre | 2 persos de l'arc deviennent jouables en versus |
| Modes | Fin du prologue | Versus IA, puis PvP local (toujours dispo, sans condition) |

Le PvP local n'est jamais verrouillé par la progression : deux amis doivent pouvoir jouer tout de suite.
Le roster complet du PvP est disponible dès le début ; seul le contenu du solo se déverrouille. Décision à confirmer (section 11).

---

## 3. Système de combat

### 3.1 Actions

| Action | Effet | Coût / contrainte |
|---|---|---|
| Déplacement | Mouvement libre autour de la cible (strafe) quand lock actif | — |
| Attaque légère | Chaîne de 3 à 5 coups, enchaînement automatique par taps | Gratuit |
| Attaque lourde (maintenir) | Coup chargé, brise-garde partiel | Gratuit |
| Dash | Rapproche vers la cible (ou esquive latérale selon stick) | Consomme de l'endurance de dash |
| Garde (maintenir) | Réduit les dégâts, remplit la jauge de garde | Brisable |
| Esquive / substitution | Évite un coup au timing, contre-déplacement | Consomme de l'énergie |
| Technique 1/2/3 | Projectile, zone, ou coup spécial | Énergie |
| Ultime | Attaque cinématique si elle touche | Jauge pleine |
| Saut / vol | Passage en combat aérien (contexte) | — |
| Remontée | Se relever vite après une chute | Énergie |

### 3.2 Contrôles tactiles (paysage)

Choix : **paysage** (validé par Kevin le 1er novembre 2026). Raison 1 : deux pouces tiennent confortablement stick + boutons, et l'arène a besoin de largeur pour lire la distance et les projectiles.
Raison 2 : la caméra derrière le perso avec lock a besoin d'un champ large ; en portrait, l'adversaire sort du cadre dès qu'il s'éloigne.

```
+--------------------------------------------------------------+
| [PV J1 ======]        [ 01:12 ]        [====== PV J2]        |
| [Énergie ==]                                  [== Énergie]   |
|                                                              |
|                       (arène 3D)                             |
|                                                              |
|                                              [T1]  [T2]      |
|    .-----.                                                   |
|   /   o   \                              [ATK]      [T3]     |
|   \  stick /                                                 |
|    '-----'                    [GARDE]   [DASH]    [ULTI]     |
+--------------------------------------------------------------+
```

| Zone | Contrôle |
|---|---|
| Gauche | Stick virtuel flottant : déplacement, direction de l'esquive. |
| Droite, gros bouton | ATK : tap = combo, maintenir = coup lourd. |
| Droite, proches | DASH, GARDE (maintenir). |
| Droite, haut | T1, T2, T3 : techniques assignées (3e emplacement débloqué en cours d'histoire). |
| Droite, coin | ULTI : s'allume quand la jauge est pleine. |
| Glisser sur la zone libre | Ajuste la caméra (le lock reste prioritaire). |

Règles tactile :
- Boutons de 9 à 11 mm minimum, position et taille réglables dans les options.
- Aucun geste complexe : tap, maintien, glissé simple seulement.
- Vibration courte sur coup touché, garde brisée, ultime.
- Retour visuel clair d'état (bouton grisé si coût insuffisant).

### 3.3 Combos

- **Combo au sol** : 4 à 5 touches légères, la dernière peut projeter. Un tap lourd termine en brise-garde ou en lanceur.
- **Combo aérien** : un lanceur envoie l'adversaire en l'air, le joueur suit (dash vers la cible) et enchaîne 3 touches. Fin : smash vers le sol.
- **Cancel** : une technique peut annuler la fin d'un enchaînement (fenêtre de frames courte). C'est la source de combos "propres".
- **Dégâts dégressifs** : chaque touche d'un combo réduit les dégâts suivants (anti-boucle infinie). Le combo se coupe de lui-même après un seuil.
- **Combo affiché** : compteur, rang (D à S), bonus d'XP en histoire.

### 3.4 Jauge d'énergie

- Une seule jauge d'énergie par perso (0 à 100), nommée selon la licence à l'écran mais identique en mécanique.
- Elle se remplit en attaquant, en recevant des coups, en garde parfaite, et lentement au repos (la charge volontaire est possible : maintenir une pose, vulnérable).
- Elle se dépense en techniques, esquive/substitution, remontée.
- L'ultime utilise une **jauge séparée** (0 à 3 barres) qui se remplit surtout par les dégâts infligés et reçus. Ultime = 3 barres, variante "éveillée" = optionnelle plus tard.

### 3.5 Garde et brisage de garde

- Garde maintenue : -70 % de dégâts, déplacement ralenti, le perso reste lockable.
- Chaque coup bloqué charge une **jauge de garde**. Pleine = garde brisée : 1,5 s d'étourdissement.
- **Garde parfaite** : tap de garde juste avant l'impact (fenêtre ~120 ms). Aucun dégât, regain d'énergie, l'attaquant est repoussé.
- Les coups lourds et certaines techniques ignorent partiellement la garde. La garde ne protège pas des projections ni de l'ultime.
- Pas de garde infinie : la jauge de garde se régénère seulement hors blocage.

### 3.6 Esquive / substitution

- Dash latéral au bon timing contre une attaque = **esquive parfaite** : ralenti court, contre-attaque gratuite.
- **Substitution** (coûte de l'énergie) : en sortie de combo adverse, téléporte derrière l'attaquant. Nom et habillage visuel propres à chaque licence (silhouette d'encre, pas du diapason, éclair de Souffle, dérive de marée), mécanique identique.
- Une esquive ne protège pas des ultimes déjà lancés (déclenchés = garantis s'ils partent sur une cible non protégée).

### 3.7 Vie, timer, victoire

| Élément | Valeur de départ (à équilibrer) |
|---|---|
| Vie | 1000 PV de base, ajustés par archétype et niveau |
| Timer | 90 s par round (60 s en versus rapide) |
| Victoire | Vie adverse à 0, ou plus de vie à la fin du timer |
| Égalité | Mort subite de 15 s |
| Manches | 1 en histoire, 2 gagnantes en versus |

### 3.8 Remontée (comeback)

- **Récupération au sol** : après une projection, appuyer au bon moment au sol pour se relever sans dégât (consomme un peu d'énergie).
- **Dernier souffle** : sous 25 % de vie, la jauge d'ultime se remplit plus vite (+25 %). Pas de buff de dégâts caché.
- **Pas de swing violent** : un ultime ne tue pas un perso à plein de vie.

### 3.9 Différences gameplay par univers (archétypes)

| Univers | Identité de gameplay | Lecture pour le joueur |
|---|---|---|
| Cimes d'Ambre | Ki, rayons, vitesse, aura. Tir à distance, pression et téléportation. | Zoning et rush ; énergie très présente. |
| Mio | Clones, pièges, substitution, jutsu à effet. Beaucoup de contrôle et de ruses. | Technique ; substitution moins chère. |
| Cloches | Lame et énergie. Coups tranchants, ondes de lame, changement de forme (shikai). | Mélée-distance ; mode "forme libérée" temporaire. |
| Archipel des Marées | Corps à corps de force, extension de membres, Marée (garde et lecture). | Lourd ; garde et brisage plus forts. |

Ces différences sont portées par des **données** (coûts, vitesses, dégâts, états spécifiques), pas par des systèmes séparés. Un seul moteur de combat.

---

## 4. Héros original et roster V1

### 4.1 Le héros : trois options

Concept commun : le héros est un jeune combattant sans passé clair, apparu au moment où quatre mondes se sont mis à se percuter à travers des "fissures". Il n'appartient à aucun univers, donc il peut apprendre de tous.

**Origine (commune)** : une étoile tombée il y a longtemps a laissé un cœur d'énergie brute, le **Noyau**. Le héros l'a absorbé enfant. Le Noyau est un "traducteur" : il convertit l'énergie d'un univers en une autre. C'est pourquoi les quatre mondes le perçoivent, le craignent ou le convoitent, et pourquoi il croise leurs champions.

**Style de combat** : un système d'emprunts. Il apprend par rencontre, une famille de techniques par univers :

| Source | Ce qu'il emprunte |
|---|---|
| Cimes d'Ambre | Ki : tirs, aura, vol, déplacements instantanés |
| Mio | Encre : clones, substitution, techniques à effet |
| Cloches | Résonance : une lame qui évolue (scellée, libérée), ondes de lame |
| Archipel des Marées | Marée et fruit du démon : renforcement du corps, une capacité élémentaire unique |

| Option | Nom | Idée |
|---|---|---|
| A | **Kaï Hoshino** | "Hoshino" = champ d'étoiles. Prénom court, lisible, international. Le lien avec l'étoile tombée est direct. |
| B | **Ren Takamine** | "Takamine" = sommet. Ton plus sobre, un peu mentor-élève. Moins évocateur de l'origine. |
| C | **Jin Mizuhara** | "Mizuhara" = plaine d'eau. Style fluide, l'eau comme symbole de l'adaptation. Plus risqué à illustrer (eau). |

**Décision (Kevin, 1er novembre 2026) : le héros s'appelle Kevin Hoshino.** Le nom de famille garde le lien avec l'étoile tombée et le Noyau ; les options A à C restent ci-dessus pour mémoire.

### 4.2 Roster V1 (9 combattants jouables)

Héros + 2 persos par licence, un bon spread d'archétypes (rapide, lourd, zoneur, technique : deux chacun).

| Perso | Licence | Archétype | Technique 1 | Technique 2 | Ultime |
|---|---|---|---|---|---|
| Kevin Hoshino | Original | Polyvalent évolutif | Tir de Noyau (projectile) | Frappe convertie (change selon la forme) | Éclat de Noyau (cinématique, 4 phases) |
| Sora | Cimes d'Ambre | Rapide | Souffle ardent | Téléportation + coup | Souffle ardent amplifié |
| Odai | Cimes d'Ambre | Lourd | Big Bang Attack | Galick Gun | Final Flash |
| Mio | Mio | Technique | Multiclonage + attaque coordonnée | Sceau-tourbillon | Rasenshuriken |
| Tessa | Mio | Zoneur | Sable offensif (prise à distance) | Tsunami de sable | Funérailles du désert |
| Ren | Cloches | Rapide | Écho tranchant | Shunpo + coup | Mugetsu |
| Liora | Cloches | Zoneur | Éclats chantants (pétales dirigés) | Kidō (tir à effet) | Éclats chantants Kageyoshi |
| Brakka | Archipel des Marées | Lourd | Pistol (poing élastique) | Gatling (rafale) | Gear Fourth : Kong Gun |
| Ilan | Archipel des Marées | Technique | Oni Giri | Tatsumaki (tourbillon de lames) | Asura (trois lames) |

Notes :
- Le **héros** n'a pas d'archétype fixe : il gagne des techniques de chaque univers au fil de l'histoire, puis compose sa liste de 3 emplacements.
- Les noms de techniques ci-dessus sont des références de travail. Les dégâts, coûts et frames sont des valeurs à régler en playtest, pas à reproduire des œuvres.
- Un seul perso "lourd" ou "zoneur" par licence maximum dans l'équilibrage initial, pour garder des matchups lisibles.

---

## 5. Mode histoire

### 5.1 Structure

| Chapitre | Univers / thème | Contenu | Boss |
|---|---|---|---|
| Prologue | Original | Éveil du Noyau, tutoriel guidé (déplacement, garde, combo) | Gardien du Noyau (créé pour le jeu) |
| Arc 1 | Cimes d'Ambre | Fissure dans un monde de ki. Apprentissage du ki. | Odai |
| Arc 2 | Mio | Village et forêt. Apprentissage du Encre. | Tessa |
| Arc 3 | Cloches | Monde des âmes. Éveil de la lame (Résonance). | Liora |
| Arc 4 | Archipel des Marées | Mer et navire. Marée et fruit du démon. | Brakka |
| Final | Tous | Les fissures convergent ; le Noyau est menacé | Ombre du Noyau (créée pour le jeu) |

Chaque chapitre : 4 à 6 combats + 1 boss + 2 à 3 dialogues. Durée visée : 25 à 40 minutes par chapitre (dev solo).

### 5.2 Progression du héros

| Niveau | Gain |
|---|---|
| 1 à 5 | Combos de base, esquive, 1 technique (Tir de Noyau) |
| 6 à 12 | Compétences de l'arc Cimes d'Ambre (téléportation, aura) |
| 13 à 20 | Compétences Encre (clones, substitution améliorée) |
| 21 à 28 | Résonance : forme libérée (mode temporaire) |
| 29 à 36 | Marée (garde parfaite élargie), capacité unique de fruit du démon |
| 37 à 40 | Forme finale du Noyau (passif + ultime étendu) |

Règles :
- Le niveau plafonne par chapitre pour éviter le sur-niveau écrasant.
- Les compétences se déverrouillent au passage d'arc, les niveaux ouvrent seulement des stats/points.
- Les 3 emplacements de techniques sont modifiables entre deux combats.

### 5.3 Boss

- Un boss a une barre de vie en 2 phases ; la phase 2 introduit une nouvelle attaque lisible (télégraphiée).
- Les boss sont des "puzzles de combat" : un schéma d'attaque à apprendre, pas un sac à PV.
- Les ultimes du boss sont esquivables par une action précise (indice visuel en 0,6 s).

---

## 6. PvP local

### 6.1 Pourquoi pas d'écran partagé

Sur un téléphone, deux joueurs sur le même écran n'ont pas la place : chaque pouce a besoin de sa zone de contrôle, et la vue 3D d'un jeu de combat perdrait toute lisibilité. L'écran partagé n'a donc aucun sens ici. On joue chacun sur son téléphone.

### 6.2 Déroulé d'une session

1. L'un des joueurs choisit "Héberger", l'autre "Rejoindre".
2. Découverte sur le même réseau Wi-Fi (ou point d'accès d'un des deux téléphones).
3. Choix du perso, validation mutuelle (écran "prêt").
4. Compte à rebours synchronisé, round(s).
5. Écran de résultat, revanche, ou retour au menu.

### 6.3 Contraintes techniques

| Sujet | Option | Choix V1 |
|---|---|---|
| Transport | Wi-Fi local (UDP/Netcode) vs Bluetooth | **Wi-Fi local d'abord**. Bluetooth reporté : bande passante et latence peu fiables, plugin natif en plus. |
| Modèle | Lockstep déterministe vs autorité d'un téléphone | **Autorité de l'hôte** : l'hôte simule, le client envoie ses intentions. Le déterminisme flottant entre appareils Android est un risque inutile. |
| Tick | 30 Hz de simulation, rendu 60 Hz | Interpolation côté client |
| Latence acceptable | < 60 ms aller-retour sur Wi-Fi local | Retour local immédiat pour le mouvement, correction douce |
| Anti-triche | Sans objet | Jeu entre amis |

Stack pressentie : Netcode for GameObjects avec Unity Transport (UDP), ou une couche réseau fine maison si Netcode s'avère trop lourd. À valider en P4.
Principe : le client envoie des **intentions** (même format que l'IA), l'hôte renvoie des états. Voir section 9.

### 6.4 Reporté à plus tard

- PvP en ligne, matchmaking, classements.
- Bluetooth.
- Rollback netcode, spectateur, replays.
- Crossplay Android/iOS (à vérifier après le port iOS).

---

## 7. IA adverse

### 7.1 Niveaux de difficulté

| Niveau | Réaction | Comportement |
|---|---|---|
| Facile | 500 à 700 ms | Attaque peu, garde rarement, pas de cancel |
| Normal | 300 à 400 ms | Enchaîne, garde, utilise les techniques, esquive parfois |
| Difficile | 150 à 250 ms | Punit les erreurs, mélange les approches, substitue |
| Boss | Selon scripts | Phases scriptées + comportement difficile |

L'IA ne triche pas : pas d'inputs instantanés, pas de lecture des inputs du joueur. Sa difficulté vient du temps de réaction et des choix, pas de stats cachées.

### 7.2 Comportement par archétype

| Archétype | Plan de jeu de l'IA |
|---|---|
| Rapide | Dash fréquents, pression, tape et recule, cherche le dos de l'adversaire. |
| Lourd | Avance, garde pour encaisser, vise le brise-garde et les coups lourds. |
| Zoneur | Garde la distance, projectiles, recule quand le joueur approche, pièges. |
| Technique | Mélange feintes, clones/substitutions, punit les attaques ratées. |

Implémentation : un arbre de comportement léger par archétype, qui sort des **intentions** (voir 9.8). Pas de ML.

---

## 8. Direction artistique

### 8.1 Style

- **Cel-shading / toon** : rendu 3D, ombres tranchées, contours (outline) par shader.
- **Auras et énergie** : meshes translucides animés, particules, distorsion légère. Une couleur d'énergie par univers (jaune/bleu ki, vert Encre, bleu spirituel, rouge/orange Marée).
- **UI anime** : cadres taillés, typographie à l'impact, bandeaux à l'ouverture des ultimes, onomatopées stylisées pour les gros coups.
- **Caméra** : plans larges pour la lisibilité, zooms et angles dramatiques pendant les ultimes (Timeline).

### 8.2 Stratégie d'assets : réalisme pour un dev solo, sans assets officiels

Règle : **aucun asset officiel ripé** (modèles, sons, extraits). Tous les personnages sont des modèles originaux "inspirés de" : silhouettes, couleurs et accessoires reconnaissables, mais fabriqués par nous. C'est aussi une garde-fou pour le projet perso.

| Source | Usage | Avantage | Limite |
|---|---|---|---|
| **VRoid Studio** (export VRM, puis conversion FBX) | Persos humanoïdes anime | Gratuit, rapide, style adapté | Cheveux/vêtements complexes limités, retouches Blender utiles |
| **Mixamo** (auto-rig + animations) | Rig humanoïde + base d'animations | Gratuit, rig fiable | Animations génériques, pas de combat anime marqué |
| **Asset Store** ("anime character", packs d'animations de combat) | Gain de temps ciblé | Qualité variable mais rapide | Coût, licence à vérifier, style à harmoniser |
| **Blender** | Retouches, accessoires, animations maison | Contrôle total | Temps |
| **VFX Graph / Shader Graph + packs** | Auras, impacts, ultimes | Réutilisable entre persos | Optimiser pour mobile (voir ci-dessous) |

### 8.3 Ordre de grandeur du coût d'un perso

| Poste | Estimation (dev solo) |
|---|---|
| Modèle (VRoid + retouches) | 0,5 à 2 jours |
| Rig / adaptation humanoïde Unity | 0,5 jour |
| 15 à 25 animations (idle, marche, dash, 5 coups, garde, esquive, hit, KO, 3 techniques, ultime) | 2 à 4 jours (Mixamo + retouches) ; plus avec animations maison |
| Données (ScriptableObjects, hitboxes, réglages) | 1 à 2 jours |
| VFX propres au perso | 1 à 3 jours |
| **Total par perso** | **environ 5 à 12 jours**, selon la réutilisation |

Avec 9 persos : 2 à 4 mois de production d'assets, d'où la règle de séquençage ci-dessous.

### 8.4 Conseils pratiques

- **Commencer avec des placeholders** : capsules, puis un mannequin Mixamo générique. Le combat doit être fun avant d'être beau.
- **Mutualiser** : un squelette humanoïde commun, un set d'animations de base partagé (déplacements, garde, dégâts), des variations par perso.
- **Un perso à la fois** : un perso terminé (modèle, animations, ultime) avant d'attaquer le suivant.
- **Budget mobile** : 15 à 25 k triangles par perso max, 1 à 2 matériaux, textures 1024 ou 2048, outline par passe URP (pas de post-process lourd), VFX avec budget de particules.
- **Animations d'ultime** : cinématiques courtes (4 à 8 s), construites en Timeline avec poses clés et caméra ; ce sont elles qui donnent l'impression de "gros jeu".

---

## 9. Architecture technique recommandée (Unity)

Haut niveau, sans code.

### 9.1 Données : ScriptableObjects

- `CharacterDef` : stats, archétype, références de modèle, liste de techniques, ultime, couleur d'énergie.
- `MoveDef` : frames de départ / actives / récupération, dégâts, coûts, hitboxes, effets (projection, brise-garde), animation, VFX, sons.
- `SkillTreeDef`, `ChapterDef`, `EncounterDef`, `AIProfileDef`.
- Tout ce qui s'équilibre vit dans des assets, pas dans le code.

### 9.2 Machine à états de combat

États : Idle, Move, Dash, Attack (avec sous-étapes), Guard, Hitstun, Knockdown, Launched, Technique, Ultimate, Dead.
Une transition = une règle explicite (priorités, cancels). Un état connaît ses frames (simulation à pas fixe).

### 9.3 Hitbox / hurtbox par frames

- Les hitboxes sont définies dans `MoveDef` (frames actives, volumes), pas dans l'animation seule.
- Détection par volumes simples (sphères/capsules) à pas fixe ; pas de physique pour la résolution des coups.
- Un frame data viewer en Editor (outil maison) pour régler sans lancer le jeu.

### 9.4 Buffer d'inputs

- Les actions appuyées pendant la récupération sont mémorisées 150 à 200 ms et exécutées au premier frame possible.
- Sur tactile, le buffer compense l'imprécision du doigt : il est indispensable.

### 9.5 Caméra : Cinemachine

- Caméra principale en "troisième personne avec lock" (cadre entre le joueur et la cible).
- Caméras dédiées aux ultimes, déclenchées par Timeline.
- Gestion des obstacles et de la distance (zoom si l'adversaire s'éloigne).

### 9.6 Input System

- Actions abstraites (Move, Attack, Dash, Guard, Tech1-3, Ultimate) mappées sur contrôles tactiles à l'écran.
- Le mappage tactile est une couche remplaçable (manette et clavier pour tests en Editor).

### 9.7 Timeline pour les ultimes

- Chaque ultime = une Timeline : caméra, animations de deux persos, VFX, sons, dégâts appliqués à des marqueurs précis.
- Le gameplay est suspendu pendant la séquence ; les résultats sont déterministes (touché = séquence jouée).

### 9.8 Couche "intentions" commune (joueur, IA, PvP)

Chaque combattant est piloté par une structure d'**intentions par tick** (axe de déplacement, attaque, dash, garde, technique N, ultime...).

```
Joueur (tactile) ----\
IA (arbres de comportement) --> [ Intentions ] --> Combattant (FSM + hitbox)
Réseau (client distant) ----/
```

- Le combattant ne sait pas qui le pilote.
- Le PvP local envoie ces intentions au téléphone hôte, qui simule.
- L'IA et les tests automatiques utilisent exactement la même entrée : on peut rejouer un combat en enregistrant les intentions.

### 9.9 Tests

| Type | Cible |
|---|---|
| EditMode | Données (`MoveDef` valides), calculs de dégâts, buffer d'inputs, transitions de la FSM, progression/XP |
| PlayMode | Un round de bout en bout avec deux IA, le lock, la garde, le KO, le timer ; aucune exception en 1 000 rounds simulés |
| Manuels | Ressenti tactile, perf et température sur S24 |

Cible perf : 60 fps stable sur S24, 30 fps minimum sur appareil plus modeste (à définir).

---

## 10. Plan de prototypage

| Jalon | Objectif | Contenu | Critère de "c'est fini" |
|---|---|---|---|
| **P0** | Valider le feeling de base | 2 capsules, arène simple, lock, déplacement, dash, garde, vie, timer, contrôles tactiles, build sur S24 | Un round complet jouable au doigt sur le S24, 60 fps, sans bug bloquant. Se bat contre un 2e joueur simulé (IA basique). |
| **P1** | Un vrai perso | 1 modèle animé (Mixamo/VRoid), combo au sol, 1 technique, 1 ultime Timeline, jauges, VFX de base, buffer d'inputs | Un combat contre l'IA basique est fun 3 minutes d'affilée ; l'ultime se joue sans bug. |
| **P2** | Versus IA | Héros + 2 adversaires, 3 niveaux d'IA, sélection de perso, écran de résultat, data en ScriptableObjects | On peut jouer 20 combats variés sans crash ; chaque archétype se joue différemment. |
| **P3** | Histoire | Prologue + chapitre 1 (Cimes d'Ambre), dialogues, progression (XP, arbre, 3 techniques), boss | Chapitre terminable de bout en bout, sauvegarde/chargement fiable, progression visible. |
| **P4** | PvP local | Découverte Wi-Fi, hôte/client, intentions réseau, synchronisation, revanche | Deux téléphones jouent un match complet sans désynchronisation, latence perçue correcte, déconnexion gérée proprement. |

Après P4 : chapitres 2 à 4, roster complet, polish (DA, sons, options), puis iOS.

Règles de séquençage :
- Ne pas avancer au jalon suivant tant que le critère précédent n'est pas atteint.
- À chaque jalon : mise à jour du fichier d'état du projet, build installé sur S24, notes de playtest.
- Toujours tester au doigt sur téléphone : l'Editor ne dit rien du ressenti tactile.

---

## 11. Risques et questions ouvertes

- **Charge d'assets** : 9 persos avec 15 à 25 animations et un ultime chacun, c'est le vrai risque de planning. Mitigation : jalons stricts, mutualisation, scope réduit à 5 persos si besoin.
- **Contrôles tactiles** : un jeu de combat 3D sur écran sans boutons physiques est difficile. Mitigation : buffer d'inputs, aides à la visée/lock, tests précoces dès P0.
- **Performance et chauffe sur mobile** : cel-shading, outline, VFX et deux persos détaillés. Mitigation : budgets stricts, profilage dès P1, VFX simples.
- **PvP local** : synchronisation et latence ; Bluetooth non couvert. À valider tôt par un prototype réseau isolé (avant P4).
- **Équilibrage** : 9 persos x 3 techniques x ultime ; matchups déséquilibrés. Mitigation : données centralisées, simulations IA vs IA en lot.
- **Aspects légaux et dépôt** : projet privé, non publié, non distribué. Si un jour cela change, tout le contenu sous licence est à remplacer. À garder en tête pour le dépôt Git (dépôt privé).
- **Assets tiers** : vérifier les licences (VRoid : conditions d'utilisation des modèles ; Mixamo : usage Adobe ; Asset Store). Garder une liste dans le repo.
- **Question ouverte 1** : le roster de versus est-il entièrement débloqué dès le départ, ou lié à l'histoire ?
- **Question ouverte 2** : la forme finale du héros est-elle un mode jouable en versus, ou seulement en histoire ?
- **Question ouverte 3** : niveau de doublage / voix (aucune voix, sons génériques, ou voix IA) ?
