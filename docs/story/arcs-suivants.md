# Arcs 2 à 4 et final : résumé de cohérence

Pas encore écrits ni codés. Ce résumé garde la cohérence quand ils le seront (voir `bible.md` pour le ton et les règles). Ids du plan : `arc2_naruto`, `arc3_bleach`, `arc4_onepiece`, `final`. Chaque chapitre : 4 à 6 combats + 1 boss en 2 phases, 2 à 3 dialogues, 25 à 40 minutes.

## Fil conducteur

Chaque fissure franchie apprend une chose à Kevin et en révèle une sur le Noyau. À la fin de l'arc 4, Kevin a compris que les fissures convergent vers lui (le Noyau est l'ultime éclat d'une étoile brisée). Le final l'oblige à décider ce qu'il fait de ce pouvoir.

## Arc 2 : forêt et village (Naruto)

- **Arène** `foret_ninja`, niveau du héros plafonné vers **20**. Énergie verte.
- **Compétences** : `ninja_clones` puis `ninja_substitution`.
- **Humeur de Kevin** : doute, solitude. Il se bat seul depuis le début ; le monde ninja valorise l'équipe et la ruse.
- **Rencontre** : Naruto apprend à Kevin les clones (chaque clone est une pensée à assumer) et la substitution (se laisser remplacer pour mieux se retrouver). Les soldats sont des ninjas anonymes (modèles `naruto`/`gaara` à niveau Facile/Normal sous d'autres noms).
- **Boss : Gaara** (`gaara`, zoneur). Phase 2 : le sable se referme en cercle (attaque lisible, à contourner). Gaara rappelle à Kevin qu'on peut porter un monstre en soi et choisir de rester humain. Il montre une solitude que Kevin refuse de devenir.
- **Fin** : la fissure s'ouvre sur un ciel de nuages blancs et une ville de pierre claire.

## Arc 3 : monde des âmes (Bleach)

- **Arène** `soul_society`, plafond vers **28**. Énergie bleue.
- **Compétence** : `zanpakuto_liberee` (forme libérée temporaire).
- **Humeur de Kevin** : confrontation avec soi. Il doit nommer sa lame, c'est-à-dire accepter ce qu'il est (honneur, perte, discipline).
- **Rencontre** : Ichigo l'entraîne à entendre sa lame ; la lame de Kevin prend la forme du Noyau. Combats sobres, ambiance de duel.
- **Boss : Byakuya** (`byakuya`, zoneur). Phase 2 : pétales dirigés en cage autour de Kevin (le sortir par la brèche lumineuse). Il juge Kevin sur sa droiture, pas sur sa force.
- **Fin** : l'horizon se fend sur une mer sans fin.

## Arc 4 : mer et navire (One Piece)

- **Arène** `pont_navire`, plafond vers **36**. Énergie rouge-orangé.
- **Compétences** : `haki_garde` puis `fruit_capacite`.
- **Humeur de Kevin** : liberté et loyauté. Pour la première fois, il se bat *pour* quelqu'un (un équipage qui l'accueille).
- **Rencontre** : Zoro enseigne la discipline de la garde élargie (haki) ; Luffy la capacité unique issue du fruit du démon (le Noyau la traduit en élément).
- **Boss : Luffy** (`luffy`, lourd). Phase 2 : « poing géant » annoncé par un gonflement visible. Luffy teste ce que Kevin protégera.
- **Fin** : les quatre fissures se rejoignent au-dessus du navire ; le Noyau s'emballe.

## Final : le Noyau menacé

- **Arène** : `noyau` retrouvée, déformée par les quatre mondes. Plafond **40**. Les quatre énergies se mêlent au violet.
- **Compétence** : `noyau_forme_finale` (passif + ultime étendu), forme finale en histoire seulement (plan : question ouverte 2).
- **Intrigue** : les champions (Goku, Naruto, Ichigo, Luffy) se tiennent à ses côtés sans combattre à sa place. Le Gardien revient, apaisé, comme dernier mentor.
- **Boss : Ombre du Noyau** (`ombre_noyau`, créée pour le jeu). C'est le Noyau tel qu'il serait si Kevin doutait de lui-même : copie sombre qui emprunte les styles des quatre mondes, une phase par moitié du combat. Phase 2 : elle reprend les gestes que Kevin a appris, mais à l'envers (même timing, esquive attendue). On la bat en acceptant de la reconnaître.
- **Fin** : Kevin garde le Noyau, ferme ou garde ouvertes les fissures à sa guise. Dernière image : lui, calme, sous un ciel étoilé complet.

## Points de cohérence à tenir

- Une compétence par rencontre, jamais de pouvoir gratuit.
- Les boss d'arc sont des maîtres-épreuves : Vegeta (fierté), Gaara (solitude), Byakuya (droiture), Luffy (loyauté). Ils respectent Kevin à la fin.
- La couleur du Noyau (violet) se teinte de l'univers visité ; au final, elle redevient violette.
- La fin de chaque chapitre ouvre la fissure suivante par une image (ciel, forêt, mer) : c'est la dernière ligne de `ChapterEndNode.Epilogue`.
- Plafonds de niveau : prologue 5, arc 1 : 12, arc 2 : 20, arc 3 : 28, arc 4 : 36, final : 40 (GDD 5.2).
