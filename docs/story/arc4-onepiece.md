# Arc 4 : la mer et le navire (One Piece)

Id `arc4_onepiece` — arène `pont_navire` — univers One Piece — niveau du héros plafonné à **36**. Implémentation : `Assets/ShonenClash/Core/Story/Arc4OnePieceContent.cs`. Aucune réplique des œuvres n'est reprise.

**Durée visée** : 30 à 40 minutes. **Boss** : Luffy, 2 phases. **Apprentissage** : `haki_garde` (leçon de Zoro) puis `fruit_capacite` (leçon de Luffy, le Noyau traduit le fruit). **Humeur de Kevin** : liberté et loyauté. Pour la première fois, il se bat *pour* quelqu'un : un équipage qui l'accueille.

## Séquence (13 nœuds : 6 combats dont le boss, 3 dialogues, 1 tutoriel, 2 récompenses, 1 fin)

| # | Id | Type | Contenu |
|---|---|---|---|
| 1 | `arc4_d1` | Dialogue | Arrivée sur le pont, Kevin choisit de défendre l'équipage |
| 2 | `arc4_c1` | Combat | Matelot de la fissure (`luffy`, Normal) |
| 3 | `arc4_c2` | Combat | Sabreur de la fissure (`zoro`, Normal) |
| 4 | `arc4_c3` | Combat | Zoro (`zoro`, Normal) |
| 5 | `arc4_d2` | Dialogue | Première leçon : le haki de garde |
| 6 | `arc4_r1` | Récompense | `haki_garde`, +450 XP |
| 7 | `arc4_t1` | Tutoriel | Deux gardes parfaites |
| 8 | `arc4_c4` | Combat | Maître d'armes de la fissure (`zoro`, Normal) |
| 9 | `arc4_c5` | Combat | Zoro (`zoro`, Difficile, 100 s) |
| 10 | `arc4_d3` | Dialogue | Deuxième leçon : le fruit, puis l'épreuve de Luffy |
| 11 | `arc4_r2` | Récompense | `fruit_capacite`, +500 XP |
| 12 | `arc4_boss` | Boss | Luffy (Difficile, dégâts ×0,85, 2 phases) |
| 13 | `arc4_end` | Fin | Vers `final` |

Soldats : modèles `luffy`/`zoro` sous un autre nom d'affichage, toujours en Normal ; Zoro, sous son nom, est l'épreuve (Normal puis Difficile). Difficulté : jamais deux Difficiles d'affilée. Une manche, 90 s sauf indication, PV du héros non plafonnés.

## 1. `arc4_d1` — Arrivée sur le pont

| Locuteur | Émotion | Réplique |
|---|---|---|
| Narration (G) | Neutre | Une mer d'acier et d'écume. Un navire tangue sous tes pieds. |
| Kevin (G) | Surprise | Du bois, du vent… et le Noyau qui rougit. |
| Matelot de la fissure (D) | Colère | Ce navire est à nous ! À l'eau, ou bats-toi ! |
| Zoro (D) | Neutre | Tu tombes bien. Ces types veulent notre pont. |
| Kevin (G) | Détermination | Alors on le tient ensemble. Je me bats avec vous. |
| Zoro (D) | Joie | Ne gêne pas mon bras, et on s'entendra. |

## 2-4. `arc4_c1` à `arc4_c3`

- **c1 Matelot de la fissure** : « Il charge tête baissée : esquive de côté, puis frappe. » / « Maintiens ATK pour un coup lourd qui brise sa garde. »
- **c2 Sabreur de la fissure** : « Ses coups de lame percent la garde : esquive. » / « Après sa ruée, il est ouvert : combo. »
- **c3 Zoro** : « Zoro est précis : lis son rythme avant de frapper. » / « Sa tornade de lames se voit venir : recule ou garde. »

## 5. `arc4_d2` — Première leçon : le haki de garde

| Locuteur | Émotion | Réplique |
|---|---|---|
| Zoro (D) | Neutre | Ta garde est belle. Elle ne sent pas les coups venir. |
| Kevin (G) | Surprise | Les sentir avant de les voir ? |
| Zoro (D) | Détermination | C'est le haki. Étends ta garde au-delà de ton corps. |
| Kevin (G) | Détermination | Comme étendre le Noyau au-delà de ma peau. |
| Zoro (D) | Neutre | Voilà. Ne ferme plus les yeux : écoute le pont. |

## 6. `arc4_r1` — Haki de garde

+450 XP, compétence `haki_garde` (pas de technique offerte : c'est un passif de la garde). Texte : « Ta garde parfaite devient généreuse : elle sent le coup avant qu'il parte. »

## 7. `arc4_t1` — « Haki de garde » (tutoriel)

| Étape | Instruction | Condition | Retour |
|---|---|---|---|
| 1 | Réussis 2 gardes parfaites : GARDE juste avant l'impact. | `PerfectGuard(2)` (le mannequin attaque) | Tu sens le coup avant qu'il parte. C'est le haki. |

## 8-9. `arc4_c4`, `arc4_c5`

- **c4 Maître d'armes de la fissure** (Normal) : « Il presse la garde : garde parfaite, puis contre-attaque. » / « Un Tir de Noyau (T1) l'oblige à rompre son élan. »
- **c5 Zoro** (Difficile, 100 s) : « Zoro ne retient plus ses lames : lis son rythme. » / « Garde parfaite sur sa ruée, puis enchaîne. »

## 10. `arc4_d3` — Deuxième leçon : le fruit, puis Luffy

| Locuteur | Émotion | Réplique |
|---|---|---|
| Luffy (D) | Joie | C'est toi qui tiens notre pont ? Moi, c'est Luffy ! |
| Kevin (G) | Neutre | Kevin Hoshino. Merci de m'avoir laissé monter. |
| Luffy (D) | Joie | Je te prête un tour de mon fruit. Le Noyau fera le reste ! |
| Narration (G) | Neutre | Le Noyau puise la lumière du fruit et la plie à sa façon. |
| Kevin (G) | Surprise | Mon bras s'allonge comme une onde. C'est génial ! |
| Luffy (D) | Détermination | Maintenant dis-moi : qu'est-ce que tu protèges, ici ? |
| Kevin (G) | Détermination | L'équipage. Ce pont. Ceux qui m'ont accueilli. |
| Luffy (D) | Détermination | Alors montre-le-moi, poing contre poing. |

## 11. `arc4_r2` — Capacité du fruit

+500 XP, compétence et technique `fruit_capacite`. Texte : « Le Noyau traduit le fruit : un bras d'énergie qui s'étire et projette au sol. »

## 12. `arc4_boss` — Luffy

Niveau d'IA **Difficile**, 120 s, une manche, **dégâts de l'adversaire ×0,85** (le seul boss d'arc en Difficile avec l'Ombre : il garde sa pression mais pardonne un peu plus). Conseils phase 1 : « Luffy est lourd : garde parfaite ou esquive de côté. » / « Ta Capacité du fruit le surprend : lance-la de loin. »

- **Phase 1** (100 % → 50 %) : coups lourds et ruées, tirs de poing à distance.
- **Bandeau de phase 2** : « Luffy gonfle son bras : le poing géant arrive ! »
- **Phase 2** (50 % → 0) : **Poing géant** (technique 2 de Luffy, emplacement 1). Son bras gonfle pendant **0,8 s** (signe avant-coureur visible), puis le poing s'abat en zone autour de lui. Réponses : reculer hors de la zone, ou garde parfaite ; il est ouvert après. Conseils : « Son bras gonfle ? Un poing géant arrive : recule ! » / « Après le poing, son bras est lent : fonce et frappe. »

Luffy est le maître-épreuve de la loyauté : il teste ce que Kevin protégera.

## 13. `arc4_end` — Arc 4 terminé

Épilogue : « Luffy rit, le poing encore tendu : « Tu es des nôtres. » Au-dessus du navire, les quatre fissures se rejoignent. » Le Noyau s'emballe. Chapitre suivant : `final`.
