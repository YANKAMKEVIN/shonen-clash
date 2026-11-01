# Arc 1 : les Terres du ki (Dragon Ball)

Id `arc1_dragonball` — arène `terres_ki` — univers Dragon Ball — niveau du héros plafonné à **12**. Implémentation : `Assets/ShonenClash/Core/Story/Arc1DragonBallContent.cs`. Aucune réplique des œuvres n'est reprise.

**Durée visée** : 25 à 35 minutes. **Boss** : Vegeta, 2 phases. **Apprentissage** : `ki_teleport` (leçon de Goku) puis `ki_aura` (leçon de Goku, déclenchée devant Vegeta).

## Séquence (13 nœuds : 6 combats dont le boss, 3 dialogues, 1 tutoriel, 2 récompenses, 1 fin)

| # | Id | Type | Contenu |
|---|---|---|---|
| 1 | `arc1_d1` | Dialogue | Arrivée dans les Terres du ki |
| 2 | `arc1_c1` | Combat | Soldat de la fissure (`goku`, Facile) |
| 3 | `arc1_c2` | Combat | Garde de la fissure (`vegeta`, Facile) |
| 4 | `arc1_c3` | Combat | Goku (`goku`, Normal) |
| 5 | `arc1_d2` | Dialogue | Première leçon : la téléportation |
| 6 | `arc1_r1` | Récompense | `ki_teleport`, +250 XP |
| 7 | `arc1_t1` | Tutoriel | Surgir et parer |
| 8 | `arc1_c4` | Combat | Capitaine de la fissure (`vegeta`, Normal) |
| 9 | `arc1_c5` | Combat | Goku (`goku`, Difficile, 100 s) |
| 10 | `arc1_d3` | Dialogue | Deuxième leçon : l'aura, et l'arrivée de Vegeta |
| 11 | `arc1_r2` | Récompense | `ki_aura`, +300 XP |
| 12 | `arc1_boss` | Boss | Vegeta (Difficile, 2 phases) |
| 13 | `arc1_end` | Fin | Vers `arc2_naruto` |

Soldats : les noms d'affichage diffèrent du roster (les modèles sont ceux de Goku/Vegeta, teinte de matériau distincte). Combats 1 à 5 : une manche, 90 s sauf indication, PV du héros non plafonnés.

## 1. `arc1_d1` — Arrivée

| Locuteur | Émotion | Réplique |
|---|---|---|
| Narration (G) | Neutre | La fissure te recrache dans un désert de roche dorée. |
| Kevin (G) | Surprise | L'air vibre… Le Noyau réagit à chaque souffle. |
| Soldat de la fissure (D) | Colère | Intrus ! Cette zone est fermée sur ordre du Prince. |
| Kevin (G) | Détermination | Je ne cherche pas la bagarre. Enfin… pas encore. |

## 2-3. `arc1_c1`, `arc1_c2` — Les soldats

- **c1 Soldat de la fissure** : « Les soldats foncent tout droit : esquive de côté. » / « Maintiens ATK pour un coup lourd qui brise la garde. »
- **c2 Garde de la fissure** : « Celui-ci garde souvent : casse sa garde au coup lourd. » / « Un Tir de Noyau (T1) l'oblige à bouger. »

## 4. `arc1_c3` — Goku

Goku vient voir ce qui perturbe le ki. Il n'attaque pas pour tuer : il teste. Conseils : « Goku est rapide : n'attaque pas à l'aveugle. » / « Garde, attends sa fin de combo, puis riposte. »

## 5. `arc1_d2` — Première leçon : la téléportation

| Locuteur | Émotion | Réplique |
|---|---|---|
| Goku (D) | Joie | Haha ! Tu encaisses bien. Tu t'appelles comment ? |
| Kevin (G) | Neutre | Kevin Hoshino. Pour le reste… je cherche encore. |
| Goku (D) | Surprise | Ton énergie change de couleur quand tu frappes. |
| Kevin (G) | Neutre | C'est le Noyau. Il traduit tout ce qu'il touche. |
| Goku (D) | Joie | Génial ! Alors apprends ça : le ki, ça se déplace. |
| Goku (D) | Détermination | Fixe ta cible. Ne cours pas : sois déjà là. |
| Kevin (G) | Surprise | Se déplacer sans bouger… Le Noyau a compris ! |

## 6. `arc1_r1` — Téléportation du ki

+250 XP, compétence et technique `ki_teleport`. Texte : « Kevin sait désormais surgir dans le dos de sa cible. »

## 7. `arc1_t1` — « Surgir et parer » (tutoriel)

| Étape | Instruction | Condition | Retour |
|---|---|---|---|
| 1 | Lance ta Téléportation pour apparaître dans son dos. | `UseTechnique("ki_teleport")` | Il ne t'a pas vu venir ! |
| 2 | Garde parfaite : tape GARDE juste avant l'impact. | `PerfectGuard(1)` (le mannequin attaque) | Pile au bon instant. Le ki est une affaire de rythme. |

## 8-9. `arc1_c4`, `arc1_c5`

- **c4 Capitaine de la fissure** (Normal) : « Il charge ses coups : téléporte-toi dans son dos. » / « Après une garde parfaite, il est grand ouvert. »
- **c5 Goku** (Difficile, 100 s) : Goku ne retient plus ses coups. « Goku ne retient plus ses coups : lis son rythme. » / « Mélange téléportation et garde parfaite. »

## 10. `arc1_d3` — Deuxième leçon : l'aura, puis Vegeta

| Locuteur | Émotion | Réplique |
|---|---|---|
| Goku (D) | Joie | Dernière leçon : l'aura. Elle protège autant qu'elle frappe. |
| Kevin (G) | Détermination | Comme ça ? Je laisse le Noyau déborder… |
| Narration (G) | Neutre | Une aura dorée, striée de violet, enveloppe Kevin. |
| Goku (D) | Surprise | Waouh. Même lui va la sentir d'ici. |
| Vegeta (D) | Colère | Je l'ai sentie. Qui gonfle son aura sur mon terrain ? |
| Kevin (G) | Détermination | Kevin Hoshino. J'apprends. |
| Vegeta (D) | Colère | Alors apprends à perdre. Je ne retiens aucun coup. |

## 11. `arc1_r2` — Aura de ki

+300 XP, compétence `ki_aura` (pas de technique offerte : l'aura est un mode). Texte : « L'aura renforce la garde de Kevin et nourrit sa jauge d'énergie. »

## 12. `arc1_boss` — Vegeta

Niveau d'IA **Difficile**, 120 s, une manche. Conseils phase 1 : « Vegeta écrase la garde : garde parfaite ou esquive. » / « Téléporte-toi derrière lui après chacun de ses combos. »

- **Phase 1** (100 % → 50 %) : pression au corps à corps, coups lourds qui entament la garde, quelques tirs.
- **Bandeau de phase 2** : « Vegeta libère toute sa puissance ! »
- **Phase 2** (50 % → 0) : **Sphère écarlate**. Vegeta lève la main : une sphère rouge enfle au-dessus de lui pendant **0,8 s** et son aura vire au rouge (signe avant-coureur lisible), puis la sphère part en ligne droite. Réponses : téléportation dans son dos, esquive de côté, ou garde parfaite. Il est vulnérable juste après. Conseils : « Aura rouge ? Une sphère arrive : esquive de côté ! » / « Après la sphère, il est vide : téléporte-toi et frappe. »

## 13. `arc1_end` — Arc 1 terminé

Épilogue : « Vegeta recule, le souffle court : « Reviens plus fort. » Derrière Kevin, la fissure s'ouvre sur une forêt verte. » Chapitre suivant : `arc2_naruto`.
