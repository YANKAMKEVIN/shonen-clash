# Shonen Clash — bible de l'univers et de l'histoire

Référence d'écriture pour le mode histoire. Cadrage produit : `docs/gdd/concept-v1.md` (sections 1, 4.1, 5). Contrat de données : `docs/tech/plan-p1-p4.md` et `Assets/ShonenClash/Core/Story/`. Tout le texte du jeu est en français.

## 1. L'univers en trois phrases

Une étoile s'est brisée il y a très longtemps. Quatre de ses éclats sont devenus des mondes, les **Éclats** : les Cimes d'Ambre, le Val des Lanternes, la Cité des Cloches et l'Archipel des Marées. Ils se percutent aujourd'hui à travers des **fissures**, parce que la dernière pièce de l'étoile, le **Noyau**, bat dans la poitrine d'un jeune combattant sans passé, **Kevin Hoshino**. Le Noyau traduit l'énergie d'un Éclat en une autre : Kevin peut donc apprendre de chacun, et tous le perçoivent, le craignent ou le convoitent.

Tout est original : mondes, personnages, énergies et noms de techniques ont été créés pour ce jeu. On s'inspire de genres (moines martiaux, artisans de l'ombre, gardiens spirituels, équipages libres), jamais d'une œuvre ni d'un personnage existant.

### Les quatre Éclats

| Éclat | Lieu et ambiance | Énergie | Couleur | Arène |
|---|---|---|---|---|
| Les Cimes d'Ambre (arc 1) | Monastères sur des pitons au-dessus des nuages, vents chauds, tournois rituels | Le **Souffle** : énergie respirée, explosive, portée par le corps | Ambre et cuivre | Terrasse des Vents (`cimes_ambre`) |
| Le Val des Lanternes (arc 2) | Forêt de cèdres sous la brume, villages de papier, artisans-combattants | L'**Encre** : on trace des signes qui deviennent pièges, doubles, silhouettes | Vert jade et noir d'encre | Pont des Lanternes (`val_lanternes`) |
| La Cité des Cloches (arc 3) | Ville verticale de pierre blanche, gardiens des âmes, silence et rites | La **Résonance** : armes-instruments qui vibrent à la note de l'âme | Bleu acier et argent | Beffroi de Cristal (`cite_cloches`) |
| L'Archipel des Marées (arc 4) | Îles reliées par des courants dans le ciel, équipages libres | La **Marée** : volonté qui pousse ou retient tout ce qui l'entoure | Corail et turquoise | Pont du *Vent-Libre* (`archipel_marees`) |

## 2. Le Noyau

- **Origine** : une étoile tombée il y a très longtemps a laissé un cœur d'énergie brute. Kevin l'a avalé enfant. Il n'a aucun souvenir de ce jour.
- **Nature** : un *traducteur*. Il ne crée pas la puissance, il convertit celle qu'il touche (Souffle, Encre, Résonance, Marée) en énergie de Noyau, puis la restitue sous la forme du monde où Kevin se trouve. Sa couleur est le **violet** ; elle se teinte de l'univers visité (ambre sur les Cimes, vert jade dans le Val, etc.).
- **Voix** : le Noyau parle peu, à la première personne, en phrases courtes et sensorielles (« Tu es en moi. Ou bien je suis en toi. »). Il ne donne jamais d'ordre sec : il suggère, il ressent. Dans le jeu il est un personnage de dialogue (`noyau`) sans combat.
- **Limites** : il n'apprend à Kevin que ce que Kevin a *vu et vécu*. Pas de pouvoir gratuit : chaque compétence naît d'une rencontre (règle d'écriture n°1).
- **Dangers** : plus Kevin le sollicite, plus le Noyau pèse. Il attire ceux qui veulent le prendre ou le détruire (arc final).

### Les fissures

- Des déchirures lumineuses entre mondes, de la taille d'une porte à celle d'un ciel. Elles s'ouvrent près de Kevin, et de plus en plus souvent.
- **Cause (révélée au final)** : le Noyau est la dernière pièce d'une étoile brisée ; chaque fissure est un éclat qui cherche à se rejoindre. Les mondes ne se percutent pas par hasard : ils *convergent vers Kevin*.
- **Gardien du Noyau** (`gardien_noyau`) : créature de pierre et de lumière violette qui garde la porte entre l'esprit de Kevin et le dehors. Il teste si Kevin peut porter le Noyau, sans haine.
- **Ombre du Noyau** (`ombre_noyau`) : boss final, ce que le Noyau deviendrait aux mains du doute de Kevin. Voir `arcs-suivants.md`.

## 3. Kevin Hoshino

**Âge apparent** : 17 ans. **Nom** : *Hoshino* = champ d'étoiles. **Archétype de jeu** : polyvalent évolutif.

### Caractère

- **Curieux** : il pose des questions avant de se battre et regarde comment les autres bougent.
- **Direct** : phrases courtes, pas de grands discours. Un humour sec qui désamorce (« Je ne cherche pas la bagarre. Enfin… pas encore. »).
- **Têtu mais honnête** : il avoue quand il ne sait pas (« Pour le reste… je cherche encore. »).
- **Respectueux des forts** : il ne se moque jamais d'un adversaire.
- **Défaut** : il veut tout comprendre seul, et met du temps à demander de l'aide.

### Arc émotionnel sur 5 chapitres (+ final)

| Chapitre | État de Kevin | Ce qu'il apprend sur lui | Compétence-symbole |
|---|---|---|---|
| Prologue | Peur et vertige : « Qu'est-ce que je porte ? » | Il peut tenir debout face à son propre pouvoir | `noyau_tir` |
| Arc 1 Cimes d'Ambre | Émerveillement, confiance qui monte | Apprendre n'est pas voler : on se fait offrir ce qu'on sait recevoir | `souffle_eclair`, `souffle_aura` |
| Arc 2 Val des Lanternes | Doute, solitude : « Et si je n'étais qu'un reflet ? » | La force se multiplie en s'appuyant sur les autres (doubles d'encre, substitution) | `encre_doubles`, `encre_substitution` |
| Arc 3 Cité des Cloches | Face à soi : honneur, perte, discipline | Sa lame est son propre cœur ; il doit s'écouter pour l'accorder | `resonance_liberee` |
| Arc 4 Archipel des Marées | Liberté et loyauté : il se choisit une cause | Se battre *pour* quelqu'un rend plus fort que se battre *contre* | `maree_garde`, `maree_courant` |
| Final | Acceptation : il choisit ce qu'il est | Le Noyau n'est ni une arme ni un fardeau : c'est lui | `noyau_forme_finale` |

## 4. Les champions des Éclats

Deux champions par Éclat, sur les archétypes de combat du roster. Aucun n'est un méchant : chacun teste Kevin à sa manière, et le boss d'un arc est un **maître-épreuve**, pas un ennemi à haïr.

| Champion | Id | Éclat | Archétype | Caractère et voix | Signature de combat |
|---|---|---|---|---|---|
| Sora Kazane | `sora` | Cimes d'Ambre | Rapide | Jeune moine rieur, obsédé par la vitesse. Tutoie tout le monde, rit avant de frapper | Souffle ardent, Pas de braise, pas qui laissent des braises |
| Maîtresse Odaï | `odai` | Cimes d'Ambre | Lourd | Abbesse sévère, championne invaincue de la terrasse. Phrases sèches, jamais d'insulte | Paume du sommet, Colonne d'ambre |
| Mio Sumika | `mio` | Val des Lanternes | Technique | Apprentie bavarde qui triche avec ses propres doubles. Chaleureuse, refuse qu'on reste seul | Doubles d'encre, Sceau-tourbillon |
| Tessa Kuro | `tessa` | Val des Lanternes | Zoneur | Calligraphe muette, garde du val. **Ne parle jamais** : elle trace des signes, rendus par la narration | Trait d'encre, Mur de papier |
| Ren Akashi | `ren` | Cité des Cloches | Rapide | Gardien novice trop sérieux, qui cherche encore sa propre note | Écho tranchant, Pas du diapason |
| Dame Liora Vey | `liora` | Cité des Cloches | Zoneur | Prêtresse aristocrate, froide et précise. Juge la justesse, pas la force | Éclats chantants, Note perçante |
| Brakka « Grand-Ancre » | `brakka` | Archipel des Marées | Lourd | Capitaine colosse du *Vent-Libre*, généreux et bruyant | Ancre lancée, Moulinet de chaîne |
| Ilan Morvoile | `ilan` | Archipel des Marées | Technique | Navigatrice rusée, lit les courants avant les coups. Humour pince-sans-rire | Harpon-boussole, Dérive de marée |

- Les adversaires anonymes sont des modèles de champions (`sora`, `odai`…) à niveau d'IA Facile ou Normal sous un **autre nom d'affichage** (Novice des Cimes, Veilleur du val, Sonneur de garde, Écumeur des courants). Côté visuel, une teinte de matériau les distingue.
- Les Éclats ne se connaissent pas : ils *découvrent* Kevin et les fissures en même temps que lui.

## 5. Règles d'écriture

1. **Une compétence = une rencontre.** Kevin n'apprend jamais seul ; un champion lui montre, le Noyau traduit.
2. **Lisible sur téléphone.** Au plus **2 lignes de 60 caractères** par réplique. Une idée par réplique. Lecture d'une réplique : 2 à 4 secondes.
3. **Court et percutant.** Un dialogue = 4 à 8 répliques. Un chapitre = 2 à 3 dialogues, jamais plus.
4. **Montrer par le combat.** Une leçon se joue (tutoriel, combat) avant d'être expliquée. Le texte commente, il ne remplace pas.
5. **Ton shōnen.** Énergie, humour sec, détermination. Pas de cynisme, pas de gore, pas de grossièreté. Un « Haha ! » vaut mieux qu'une tirade.
6. **Rien d'emprunté.** Aucun nom, réplique, cri d'attaque, tenue ou objet emblématique d'une œuvre existante. En cas de doute, on invente.
7. **Phrases françaises naturelles.** Tutoiement entre combattants. Pas d'anglicismes (« aura » est déjà du français courant du genre).
8. **Émotions utiles.** Chaque réplique a une émotion (Neutre, Colère, Joie, Surprise, Détermination, Douleur) qui sert au portrait ; ne pas mettre Joie pendant une menace.
9. **Un seul fil.** Pas de sous-intrigue d'arc : chaque chapitre fait avancer l'évolution de Kevin et se termine sur la fissure vers le suivant.
10. **Cohérence des identifiants.** Les ids du code (`arc1_c3`, `arc1_boss`, `ki_teleport`...) sont les mêmes que dans les documents de script.

## 6. Pipeline de contenu

- Les textes vivent dans `Assets/ShonenClash/Core/Story/*Content.cs` (une classe par chapitre) ; `prologue.md` et `final.md` en sont la version lisible, et les quatre scripts d'arc sont générés par `tools/story-docs.py`.
- Les tests `tests/ShonenClash.Tests/StoryCatalogTests.cs` vérifient ids, longueurs de lignes, références au plan et navigation. Tout nouveau chapitre doit les satisfaire.
- Ajouter un chapitre : créer `ArcNContent.cs`, l'ajouter à `StoryCatalog`, écrire son document, étendre les tests de comptage.
