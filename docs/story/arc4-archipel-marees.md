# Arc 4 : l'Archipel des Marées

Id `arc4_marees` — arène `archipel_marees` — niveau du héros plafonné à **36**. Généré depuis `Assets/ShonenClash/Core/Story/Arc4MareesContent.cs` par `tools/story-docs.py` : ne pas modifier à la main.

Pour la première fois, Kevin se bat pour un équipage : garde de marée, Grand courant, puis Brakka.

## Séquence (13 nœuds)

| # | Id | Type | Contenu |
|---|---|---|---|
| 1 | `arc4_d1` | Dialogue | Arrivée sur le pont : première fois que Kevin se bat pour d'autres |
| 2 | `arc4_c1` | Combat | Écumeur des courants (`brakka`, Normal) |
| 3 | `arc4_c2` | Combat | Harponneuse des courants (`ilan`, Normal) |
| 4 | `arc4_c3` | Combat | Ilan (`ilan`, Normal) |
| 5 | `arc4_d2` | Dialogue | Première leçon : la garde de marée |
| 6 | `arc4_r1` | Récompense | `maree_garde`, +450 XP |
| 7 | `arc4_t1` | Tutoriel | Garde de marée |
| 8 | `arc4_c4` | Combat | Seconde des écumeurs (`ilan`, Normal) |
| 9 | `arc4_c5` | Combat | Ilan (`ilan`, Normal, 100 s) |
| 10 | `arc4_d3` | Dialogue | Deuxième leçon : le Grand courant, puis l'épreuve de Brakka |
| 11 | `arc4_r2` | Récompense | `maree_courant`, +500 XP |
| 12 | `arc4_boss` | Boss | Brakka (`brakka`, Difficile, 120 s, dégâts ×0,85, 2 phases) |
| 13 | `arc4_end` | Fin | Vers `final` |

## `arc4_d1` — Arrivée sur le pont : première fois que Kevin se bat pour d'autres

| Locuteur | Émotion | Réplique |
|---|---|---|
| Narration | Neutre | Des îles dans le ciel, reliées par des courants. / Un pont de navire tangue sous tes pieds. |
| Kevin | Surprise | Du bois, du vent… et le Noyau qui vire au corail. |
| Écumeur des courants | Colère | Ce navire est à nous ! Saute, ou bats-toi ! |
| Ilan | Neutre | Tu tombes bien. Ces types veulent le Vent-Libre. |
| Kevin | Détermination | Alors on le tient ensemble. Je me bats avec vous. |
| Ilan | Joie | Reste hors de mon harpon, et on s'entendra. |

## `arc4_c1` — Écumeur des courants

- Conseil : « Il charge tête baissée : esquive de côté, puis frappe. »
- Conseil : « Maintiens ATK pour un coup lourd qui brise sa garde. »

## `arc4_c2` — Harponneuse des courants

- Conseil : « Son harpon perce la garde : esquive. »
- Conseil : « Après sa ruée, elle est ouverte : combo. »

## `arc4_c3` — Ilan

- Conseil : « Ilan est précise : lis son rythme avant de frapper. »
- Conseil : « Sa dérive de marée se voit venir : recule ou garde. »

## `arc4_d2` — Première leçon : la garde de marée

| Locuteur | Émotion | Réplique |
|---|---|---|
| Ilan | Neutre | Ta garde est belle. Elle ne sent pas les coups venir. |
| Kevin | Surprise | Les sentir avant de les voir ? |
| Ilan | Détermination | Tout coup pousse un courant devant lui. Lis-le. |
| Kevin | Détermination | Comme étendre le Noyau au-delà de ma peau. |
| Ilan | Neutre | Voilà. Ne ferme plus les yeux : écoute le pont. |

## `arc4_r1` — Garde de marée

Ta garde parfaite devient généreuse : elle sent le coup avant qu'il parte. Compétence `maree_garde`, +450 XP.

## `arc4_t1` — Garde de marée (tutoriel)

- « Réussis 2 gardes parfaites : GARDE juste avant l'impact. » (PerfectGuard 2) → « Tu sens le coup avant qu'il parte. C'est la Marée. »

## `arc4_c4` — Seconde des écumeurs

- Conseil : « Elle presse la garde : garde parfaite, puis contre. »
- Conseil : « Un Tir de Noyau (T1) l'oblige à rompre son élan. »

## `arc4_c5` — Ilan

- Conseil : « Ilan ne retient plus son harpon : lis son rythme. »
- Conseil : « Garde parfaite sur sa ruée, puis enchaîne. »

## `arc4_d3` — Deuxième leçon : le Grand courant, puis l'épreuve de Brakka

| Locuteur | Émotion | Réplique |
|---|---|---|
| Brakka | Joie | C'est toi qui tiens mon pont ? Moi, c'est Brakka ! |
| Kevin | Neutre | Kevin Hoshino. Merci de m'avoir laissé monter. |
| Brakka | Joie | Attrape ma chaîne ! Sens comme le courant la tire. |
| Narration | Neutre | Le Noyau goûte le courant, puis le pousse à sa façon. |
| Kevin | Surprise | Mon bras part comme une vague. C'est génial ! |
| Brakka | Détermination | Maintenant dis-moi : qu'est-ce que tu protèges, ici ? |
| Kevin | Détermination | L'équipage. Ce pont. Ceux qui m'ont accueilli. |
| Brakka | Détermination | Alors montre-le-moi, poing contre ancre. |

## `arc4_r2` — Grand courant

Le Noyau traduit la Marée : un bras d'énergie qui s'étire et projette au sol. Compétence `maree_courant`, +500 XP.

## `arc4_boss` — Brakka (boss)

- Conseil : « Brakka est lourd : garde parfaite ou esquive de côté. »
- Conseil : « Ton Grand courant le surprend : lance-le de loin. »
- Phase 2 à 50 % des PV, bandeau : « Brakka fait tournoyer son ancre : écarte-toi ! »
- Signature : **Grand moulinet**. Brakka fait tourner son ancre au bout de la chaîne pendant 0,8 s (signe visible), puis elle s'abat en zone autour de lui. Reculer hors de la zone, ou garde parfaite ; il est ouvert après.
- Conseil de phase 2 : « Sa chaîne siffle ? L'ancre va s'abattre : recule ! »
- Conseil de phase 2 : « Après le moulinet, il ramène sa chaîne : frappe. »

## `arc4_end` — Arc 4 terminé

Brakka rit, l'ancre sur l'épaule : « Tu es des nôtres. » / Au-dessus du navire, les quatre fissures se rejoignent.
