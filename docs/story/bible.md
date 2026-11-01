# Shonen Clash — bible de l'histoire

Référence d'écriture pour le mode histoire. Cadrage produit : `docs/gdd/concept-v1.md` (sections 1, 4.1, 5). Contrat de données : `docs/tech/plan-p1-p4.md` et `Assets/ShonenClash/Core/Story/`. Tout le texte du jeu est en français.

## 1. L'univers en trois phrases

Quatre mondes (Dragon Ball, Naruto, Bleach, One Piece) se percutent à travers des **fissures**. Un jeune combattant sans passé, **Kevin Hoshino**, porte en lui le **Noyau**, un cœur d'énergie tombé d'une étoile. Le Noyau traduit l'énergie d'un monde en une autre : Kevin peut donc apprendre de chacun, et tous le perçoivent, le craignent ou le convoitent.

## 2. Le Noyau

- **Origine** : une étoile tombée il y a très longtemps a laissé un cœur d'énergie brute. Kevin l'a avalé enfant. Il n'a aucun souvenir de ce jour.
- **Nature** : un *traducteur*. Il ne crée pas la puissance, il convertit celle qu'il touche (ki, chakra, énergie spirituelle, haki) en énergie de Noyau, puis la restitue sous la forme du monde où Kevin se trouve. Sa couleur est le **violet** ; elle se teinte de l'univers visité (doré en Terres du ki, vert en forêt ninja, etc.).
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
| Arc 1 Dragon Ball | Émerveillement, confiance qui monte | Apprendre n'est pas voler : on se fait offrir ce qu'on sait recevoir | `ki_teleport`, `ki_aura` |
| Arc 2 Naruto | Doute, solitude : « Et si je n'étais qu'un reflet ? » | La force se multiplie en s'appuyant sur les autres (clones, substitution) | `ninja_clones`, `ninja_substitution` |
| Arc 3 Bleach | Face à soi : honneur, perte, discipline | Sa lame est son propre cœur ; il doit s'accepter pour la libérer | `zanpakuto_liberee` |
| Arc 4 One Piece | Liberté et loyauté : il se choisit une cause | Se battre *pour* quelqu'un rend plus fort que se battre *contre* | `haki_garde`, `fruit_capacite` |
| Final | Acceptation : il choisit ce qu'il est | Le Noyau n'est ni une arme ni un fardeau : c'est lui | `noyau_forme_finale` |

## 4. Les champions des licences

Règles de traitement pour rester dans le cadre du fan game personnel :

- Chaque champion garde son **caractère** (Goku : joyeux et avide de combat ; Vegeta : fier et exigeant ; etc.) mais **aucune réplique des œuvres n'est reprise ni citée**. Toute phrase est écrite pour ce jeu.
- Ils ne sont pas des méchants : ils testent Kevin à leur manière. Le boss d'un arc est un **maître-épreuve**, pas un ennemi à haïr.
- Les « soldats » sont des modèles de champions (`goku`, `vegeta`) à niveau d'IA Easy/Normal sous un **autre nom d'affichage** (Soldat de la fissure, Garde de la fissure, Capitaine de la fissure). Côté visuel, une teinte de matériau les distingue.
- Pas de crossover de lore : les mondes ne se connaissent pas, ils *découvrent* Kevin et les fissures en même temps que lui.

## 5. Règles d'écriture

1. **Une compétence = une rencontre.** Kevin n'apprend jamais seul ; un champion lui montre, le Noyau traduit.
2. **Lisible sur téléphone.** Au plus **2 lignes de 60 caractères** par réplique. Une idée par réplique. Lecture d'une réplique : 2 à 4 secondes.
3. **Court et percutant.** Un dialogue = 4 à 8 répliques. Un chapitre = 2 à 3 dialogues, jamais plus.
4. **Montrer par le combat.** Une leçon se joue (tutoriel, combat) avant d'être expliquée. Le texte commente, il ne remplace pas.
5. **Ton shōnen.** Énergie, humour sec, détermination. Pas de cynisme, pas de gore, pas de grossièreté. Un « Haha ! » vaut mieux qu'une tirade.
6. **Aucune citation des œuvres.** Ni répliques, ni cris d'attaque officiels dans les dialogues. Les noms propres (personnages, lieux génériques) sont permis.
7. **Phrases françaises naturelles.** Tutoiement entre combattants. Pas d'anglicismes (« ki », « aura » sont déjà du français courant du genre).
8. **Émotions utiles.** Chaque réplique a une émotion (Neutre, Colère, Joie, Surprise, Détermination, Douleur) qui sert au portrait ; ne pas mettre Joie pendant une menace.
9. **Un seul fil.** Pas de sous-intrigue d'arc : chaque chapitre fait avancer l'évolution de Kevin et se termine sur la fissure vers le suivant.
10. **Cohérence des identifiants.** Les ids du code (`arc1_c3`, `arc1_boss`, `ki_teleport`...) sont les mêmes que dans les documents de script.

## 6. Pipeline de contenu

- Les textes vivent dans `Assets/ShonenClash/Core/Story/*Content.cs` (une classe par chapitre) ; les documents `prologue.md` et `arc1-dragonball.md` en sont la version lisible.
- Les tests `tests/ShonenClash.Tests/StoryCatalogTests.cs` vérifient ids, longueurs de lignes, références au plan et navigation. Tout nouveau chapitre doit les satisfaire.
- Ajouter un chapitre : créer `ArcNContent.cs`, l'ajouter à `StoryCatalog`, écrire son document, étendre les tests de comptage.
