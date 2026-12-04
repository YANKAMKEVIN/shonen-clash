# Arc 3 : la Cité des Cloches

Id `arc3_cloches` — arène `cite_cloches` — niveau du héros plafonné à **28**. Généré depuis `Assets/ShonenClash/Core/Story/Arc3ClochesContent.cs` par `tools/story-docs.py` : ne pas modifier à la main.

Dans une cité de silence et de duels, Kevin accorde sa lame, puis subit le jugement de Dame Liora.

## Séquence (11 nœuds)

| # | Id | Type | Contenu |
|---|---|---|---|
| 1 | `arc3_d1` | Dialogue | Arrivée : duel d'accueil |
| 2 | `arc3_c1` | Combat | Sonneur de garde (`ren`, Facile) |
| 3 | `arc3_c2` | Combat | Prêtresse du beffroi (`liora`, Normal) |
| 4 | `arc3_c3` | Combat | Ren (`ren`, Normal) |
| 5 | `arc3_d2` | Dialogue | Leçon : entendre et accorder sa lame |
| 6 | `arc3_r1` | Récompense | `resonance_liberee`, +1000 XP |
| 7 | `arc3_t1` | Tutoriel | Accorder sa lame |
| 8 | `arc3_c4` | Combat | Ren (`ren`, Normal, 100 s) |
| 9 | `arc3_d3` | Dialogue | Dame Liora juge la justesse de Kevin |
| 10 | `arc3_boss` | Boss | Dame Liora (`liora`, Normal, 120 s, 2 phases) |
| 11 | `arc3_end` | Fin | Vers `arc4_marees` |

## `arc3_d1` — Arrivée : duel d'accueil

| Locuteur | Émotion | Réplique |
|---|---|---|
| Narration | Neutre | Une ville blanche, toute en hauteur. / Mille cloches, et aucune ne sonne. |
| Kevin | Neutre | Le Noyau se calme ici. Tout est net, tout est bleu. |
| Le Noyau | Neutre | Ici, on parle peu. On écoute. |
| Sonneur de garde | Colère | Nul ne monte au beffroi sans un duel. En garde. |
| Kevin | Détermination | Je préférerais discuter. Mais d'accord, un duel. |

## `arc3_c1` — Sonneur de garde

- Conseil : « Il frappe en ligne droite : esquive de côté. »
- Conseil : « Un duel se gagne au rythme : garde, puis coupe. »

## `arc3_c2` — Prêtresse du beffroi

- Conseil : « Elle garde ses distances : ferme l'écart au dash. »
- Conseil : « Ses éclats de verre se voient venir : esquive. »

## `arc3_c3` — Ren

- Conseil : « Ren est rapide : garde, puis riposte sec. »
- Conseil : « Son écho tranchant file droit : esquive-le de côté. »

## `arc3_d2` — Leçon : entendre et accorder sa lame

| Locuteur | Émotion | Réplique |
|---|---|---|
| Ren | Neutre | Tu frappes juste. Mais rien ne résonne en toi. |
| Kevin | Neutre | Je n'ai pas de lame. J'ai un Noyau. |
| Ren | Détermination | Tout ce qu'on porte a une note. Écoute la tienne. |
| Narration | Neutre | Kevin ferme les yeux. Une cloche, au loin, répond au violet. |
| Le Noyau | Neutre | Je ne suis pas une arme. Je suis ton cœur qui bat. |
| Kevin | Détermination | Alors je te donne un nom : Éclat. |
| Ren | Surprise | Elle sonne juste. Moi, je cherche encore ma note. |

## `arc3_r1` — Lame accordée

Éclat prend forme : une onde de lame qui porte la voix du Noyau. Compétence `resonance_liberee`, +1000 XP.

## `arc3_t1` — Accorder sa lame (tutoriel)

- « Accorde ta lame avec la touche de la technique. » (UseTechnique "resonance_liberee") → « Éclat chante. L'onde fend l'air comme une promesse. »
- « Esquive parfaite : DASH de côté juste avant l'impact. » (PerfectDodge 1) → « Entre deux battements ! Il n'a tranché que ton ombre. »

## `arc3_c4` — Ren

- Conseil : « Ren teste ta lame : mêle onde et garde parfaite. »
- Conseil : « Après son écho, il est ouvert : fonce et coupe. »

## `arc3_d3` — Dame Liora juge la justesse de Kevin

| Locuteur | Émotion | Réplique |
|---|---|---|
| Dame Liora | Neutre | Tu as accordé ta lame. Sonne-t-elle vrai ? |
| Kevin | Neutre | Je ne sais pas. Je sais pourquoi je me bats. |
| Dame Liora | Neutre | Alors fais-moi entendre ta justesse. Je ne juge que cela. |
| Kevin | Détermination | Pas de feinte. Je te montre. |
| Narration | Neutre | Mille éclats de verre se lèvent et tintent, pluie figée. |
| Dame Liora | Neutre | Ils n'épargnent pas les cœurs qui sonnent faux. |

## `arc3_boss` — Dame Liora (boss)

- Conseil : « Liora garde ses distances : ferme l'écart au dash. »
- Conseil : « Ses éclats sont lents : esquive de côté, puis avance. »
- Phase 2 à 50 % des PV, bandeau : « Dame Liora referme ses éclats en cage ! »
- Signature : **Cage de verre**. Dame Liora lève la main : les éclats se rassemblent en chantant pendant 0,8 s puis se referment en cage autour de Kevin. Fuir par la brèche lumineuse, ou garde parfaite avant l'impact.
- Conseil de phase 2 : « Le verre chante plus fort ? Fuis par la brèche claire ! »
- Conseil de phase 2 : « Une fois la cage rompue, elle est ouverte : frappe ! »

## `arc3_end` — Arc 3 terminé

Les éclats retombent. Liora s'incline : « Tu sonnes juste. » / Le ciel se fend sur des îles portées par les courants.
