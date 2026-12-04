# Arc 2 : le Val des Lanternes

Id `arc2_lanternes` — arène `val_lanternes` — niveau du héros plafonné à **20**. Généré depuis `Assets/ShonenClash/Core/Story/Arc2LanternesContent.cs` par `tools/story-docs.py` : ne pas modifier à la main.

Dans un val d'artisans et de ruse, Kevin apprend l'Encre et la substitution, puis affronte Tessa.

## Séquence (14 nœuds)

| # | Id | Type | Contenu |
|---|---|---|---|
| 1 | `arc2_d1` | Dialogue | Arrivée dans le val : doute et solitude |
| 2 | `arc2_c1` | Combat | Veilleur du val (`mio`, Facile) |
| 3 | `arc2_c2` | Combat | Copiste du pont (`tessa`, Normal) |
| 4 | `arc2_c3` | Combat | Mio (`mio`, Normal) |
| 5 | `arc2_d2` | Dialogue | Première leçon : les doubles d'encre |
| 6 | `arc2_r1` | Récompense | `encre_doubles`, +400 XP |
| 7 | `arc2_t1` | Tutoriel | Doubles d'encre |
| 8 | `arc2_c4` | Combat | Maître copiste (`tessa`, Normal) |
| 9 | `arc2_c5` | Combat | Mio (`mio`, Normal, 100 s) |
| 10 | `arc2_d3` | Dialogue | Deuxième leçon : la substitution, puis Tessa |
| 11 | `arc2_r2` | Récompense | `encre_substitution`, +450 XP |
| 12 | `arc2_t2` | Tutoriel | Substitution |
| 13 | `arc2_boss` | Boss | Tessa (`tessa`, Normal, 120 s, 2 phases) |
| 14 | `arc2_end` | Fin | Vers `arc3_cloches` |

## `arc2_d1` — Arrivée dans le val : doute et solitude

| Locuteur | Émotion | Réplique |
|---|---|---|
| Narration | Neutre | La fissure te dépose sous des cèdres piqués de lanternes. |
| Kevin | Neutre | Plus de vent chaud. Et personne à qui parler… |
| Le Noyau | Neutre | Ici, je prends la couleur de la mousse. |
| Kevin | Douleur | Et si je n'étais qu'un reflet, partout où je passe ? |
| Veilleur du val | Colère | Qui marche sans lanterne ? Montre-toi, étranger ! |
| Kevin | Détermination | Je cherche juste le passage. Mais si tu insistes… |

## `arc2_c1` — Veilleur du val

- Conseil : « Il bondit de branche en branche : garde, puis riposte. »
- Conseil : « Un Tir de Noyau (T1) le punit quand il retombe. »

## `arc2_c2` — Copiste du pont

- Conseil : « Elle garde ses distances : ferme l'écart avec un dash. »
- Conseil : « Casse sa garde au coup lourd, puis enchaîne. »

## `arc2_c3` — Mio

- Conseil : « Mio bouge sans cesse : n'attaque pas à l'aveugle. »
- Conseil : « Garde parfaite sur son assaut, puis frappe. »

## `arc2_d2` — Première leçon : les doubles d'encre

| Locuteur | Émotion | Réplique |
|---|---|---|
| Mio | Joie | Pas mal ! Tu te bats comme si tu étais seul au monde. |
| Kevin | Neutre | Je suis seul. Depuis le début. |
| Mio | Détermination | Alors apprends ça : un double, c'est un trait de toi. |
| Mio | Détermination | Trace-le sans trembler, sinon l'encre coule et il s'efface. |
| Kevin | Surprise | Le Noyau les traduit… Ce sont des copies de moi ? |
| Le Noyau | Neutre | Pas des copies. Des toi qui acceptent de t'aider. |
| Mio | Joie | Voilà ! Essaie, je garde le pont pour toi. |

## `arc2_r1` — Doubles d'encre

Chaque double est un trait de lui : Kevin apprend à tous les assumer. Compétence `encre_doubles`, +400 XP.

## `arc2_t1` — Doubles d'encre (tutoriel)

- « Lance tes Doubles d'encre avec la touche de la technique. » (UseTechnique "encre_doubles") → « Ils frappent tous ensemble. Tu n'es plus seul. »

## `arc2_c4` — Maître copiste

- Conseil : « Ses traits d'encre sont lents : dash de côté. »
- Conseil : « Quand il recule, place tes doubles sur lui. »

## `arc2_c5` — Mio

- Conseil : « Mio enchaîne vite : garde, puis riposte juste après. »
- Conseil : « Ses doubles sont nombreux : vise celle qui frappe. »

## `arc2_d3` — Deuxième leçon : la substitution, puis Tessa

| Locuteur | Émotion | Réplique |
|---|---|---|
| Mio | Joie | Dernier tour : la substitution. L'encre prend ta place. |
| Kevin | Surprise | Me laisser remplacer ? Pour mieux me retrouver ? |
| Mio | Détermination | Ta silhouette prend le coup. Toi, tu reparais ailleurs. |
| Narration | Neutre | Des feuilles de papier se lèvent entre les cèdres. |
| Narration | Neutre | Une femme en noir trace des signes dans l'air : / « Tu portes quelque chose. Moi aussi. » |
| Kevin | Détermination | Une étoile. Et toi, tout un val, on dirait. |
| Narration | Neutre | Tessa lève son pinceau. Dernier signe : « Montre-moi. » |
| Mio | Détermination | Elle ne parle jamais. Tiens bon, et ne reste pas seul. |

## `arc2_r2` — Substitution améliorée

Kevin laisse une silhouette d'encre prendre le coup, et se retrouve ailleurs. Compétence `encre_substitution`, +450 XP.

## `arc2_t2` — Substitution (tutoriel)

- « Quand le mannequin frappe, appuie sur SUBSTITUTION. » (SubstituteTimes 1) → « Il a frappé de l'encre ! Tu reparais dans son dos. »

## `arc2_boss` — Tessa (boss)

- Conseil : « Tessa garde ses distances : rapproche-toi au dash. »
- Conseil : « Son encre pousse fort : une garde parfaite l'ouvre. »
- Phase 2 à 50 % des PV, bandeau : « L'encre de Tessa se referme en cercle ! »
- Signature : **Cercle d'encre**. Un trait noir court au sol autour de Kevin pendant 0,8 s, puis le cercle se referme en murs de papier. Sortir du cercle au dash, ou se substituer pour reparaître derrière Tessa.
- Conseil de phase 2 : « Un trait noir au sol ? Le cercle se ferme : sors-en ! »
- Conseil de phase 2 : « Substitue-toi : tu reparais dans son dos. »

## `arc2_end` — Arc 2 terminé

Le papier retombe. Tessa trace un signe : « Reste debout. » / La fissure s'ouvre sur une ville blanche pleine de cloches.
