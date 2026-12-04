# Arc 1 : les Cimes d'Ambre

Id `arc1_ambre` — arène `cimes_ambre` — niveau du héros plafonné à **12**. Généré depuis `Assets/ShonenClash/Core/Story/Arc1AmbreContent.cs` par `tools/story-docs.py` : ne pas modifier à la main.

Sur des pitons au-dessus des nuages, Kevin apprend le Souffle, puis défie Maîtresse Odaï.

## Séquence (13 nœuds)

| # | Id | Type | Contenu |
|---|---|---|---|
| 1 | `arc1_d1` | Dialogue | Arrivée sur les Cimes d'Ambre |
| 2 | `arc1_c1` | Combat | Novice des Cimes (`sora`, Facile) |
| 3 | `arc1_c2` | Combat | Gardien de la terrasse (`odai`, Facile) |
| 4 | `arc1_c3` | Combat | Sora (`sora`, Normal) |
| 5 | `arc1_d2` | Dialogue | Première leçon : l'Éclair de Souffle |
| 6 | `arc1_r1` | Récompense | `souffle_eclair`, +250 XP |
| 7 | `arc1_t1` | Tutoriel | Surgir et parer |
| 8 | `arc1_c4` | Combat | Doyen de la terrasse (`odai`, Normal) |
| 9 | `arc1_c5` | Combat | Sora (`sora`, Normal, 100 s) |
| 10 | `arc1_d3` | Dialogue | Deuxième leçon : l'aura, et l'arrivée de Maîtresse Odaï |
| 11 | `arc1_r2` | Récompense | `souffle_aura`, +300 XP |
| 12 | `arc1_boss` | Boss | Maîtresse Odaï (`odai`, Normal, 120 s, 2 phases) |
| 13 | `arc1_end` | Fin | Vers `arc2_lanternes` |

## `arc1_d1` — Arrivée sur les Cimes d'Ambre

| Locuteur | Émotion | Réplique |
|---|---|---|
| Narration | Neutre | La fissure te recrache sur un piton, au-dessus des nuages. |
| Kevin | Surprise | L'air est chaud… Le Noyau réagit à chaque respiration. |
| Novice des Cimes | Colère | Halte ! La terrasse est fermée sur ordre de l'Abbesse. |
| Kevin | Détermination | Je ne cherche pas la bagarre. Enfin… pas encore. |

## `arc1_c1` — Novice des Cimes

- Conseil : « Les novices foncent tout droit : esquive de côté. »
- Conseil : « Maintiens ATK pour un coup lourd qui brise la garde. »

## `arc1_c2` — Gardien de la terrasse

- Conseil : « Celui-ci garde souvent : casse sa garde au coup lourd. »
- Conseil : « Un Tir de Noyau (T1) l'oblige à bouger. »

## `arc1_c3` — Sora

- Conseil : « Sora est rapide : n'attaque pas à l'aveugle. »
- Conseil : « Garde, attends sa fin de combo, puis riposte. »

## `arc1_d2` — Première leçon : l'Éclair de Souffle

| Locuteur | Émotion | Réplique |
|---|---|---|
| Sora | Joie | Haha ! Tu encaisses bien. Tu t'appelles comment ? |
| Kevin | Neutre | Kevin Hoshino. Pour le reste… je cherche encore. |
| Sora | Surprise | Ton énergie change de couleur quand tu frappes. |
| Kevin | Neutre | C'est le Noyau. Il traduit tout ce qu'il touche. |
| Sora | Joie | Génial ! Alors apprends ça : ici, on respire le vent. |
| Sora | Détermination | Inspire, fixe ta cible, expire. Tu y es déjà. |
| Kevin | Surprise | Voyager sur un souffle… Le Noyau a compris ! |

## `arc1_r1` — Éclair de Souffle

Kevin sait désormais surgir dans le dos de sa cible. Compétence `souffle_eclair`, +250 XP.

## `arc1_t1` — Surgir et parer (tutoriel)

- « Lance ton Éclair de Souffle pour surgir dans son dos. » (UseTechnique "souffle_eclair") → « Il ne t'a pas vu venir ! »
- « Garde parfaite : tape GARDE juste avant l'impact. » (PerfectGuard 1) → « Pile au bon instant. Le Souffle est une affaire de rythme. »

## `arc1_c4` — Doyen de la terrasse

- Conseil : « Il charge ses coups : surgis dans son dos. »
- Conseil : « Après une garde parfaite, il est grand ouvert. »

## `arc1_c5` — Sora

- Conseil : « Sora ne retient plus ses coups : lis son rythme. »
- Conseil : « Mélange Éclair de Souffle et garde parfaite. »

## `arc1_d3` — Deuxième leçon : l'aura, et l'arrivée de Maîtresse Odaï

| Locuteur | Émotion | Réplique |
|---|---|---|
| Sora | Joie | Dernière leçon : l'aura. Garde ton souffle autour de toi. |
| Kevin | Détermination | Comme ça ? Je laisse le Noyau déborder… |
| Narration | Neutre | Une aura d'ambre, striée de violet, enveloppe Kevin. |
| Sora | Surprise | Waouh. Même l'Abbesse va la sentir d'ici. |
| Maîtresse Odaï | Colère | Je l'ai sentie. Qui respire si fort sur ma terrasse ? |
| Kevin | Détermination | Kevin Hoshino. J'apprends. |
| Maîtresse Odaï | Colère | Alors apprends à tomber. Ici, personne ne m'a battue. |

## `arc1_r2` — Aura de Souffle

L'aura renforce la garde de Kevin et nourrit sa jauge d'énergie. Compétence `souffle_aura`, +300 XP.

## `arc1_boss` — Maîtresse Odaï (boss)

- Conseil : « Odaï écrase la garde : garde parfaite ou esquive. »
- Conseil : « Surgis derrière elle après chacun de ses combos. »
- Phase 2 à 50 % des PV, bandeau : « Maîtresse Odaï rassemble tout son Souffle ! »
- Signature : **Paume du sommet**. Maîtresse Odaï recule la paume : l'air se comprime devant elle pendant 0,8 s, son aura vire au cuivre, puis l'onde part en ligne droite. Surgir dans son dos, esquiver de côté, ou garde parfaite.
- Conseil de phase 2 : « Aura de cuivre ? Sa paume arrive : esquive de côté ! »
- Conseil de phase 2 : « Après la paume, elle reprend son souffle : frappe. »

## `arc1_end` — Arc 1 terminé

Odaï baisse la paume, essoufflée : « Reviens plus fort. » / Derrière Kevin, la fissure s'ouvre sur un val de lanternes.
