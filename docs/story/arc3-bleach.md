# Arc 3 : le monde des âmes (Bleach)

Id `arc3_bleach` — arène `soul_society` — univers Bleach — niveau du héros plafonné à **28**. Implémentation : `Assets/ShonenClash/Core/Story/Arc3BleachContent.cs`. Aucune réplique des œuvres n'est reprise.

**Durée visée** : 25 à 30 minutes. **Boss** : Byakuya, 2 phases. **Apprentissage** : `zanpakuto_liberee` (leçon d'Ichigo : entendre sa lame, puis la nommer). **Humeur de Kevin** : face à soi-même — honneur, perte, discipline. Combats sobres, ambiance de duel : on parle peu, on écoute.

## Séquence (11 nœuds : 5 combats dont le boss, 3 dialogues de duel, 1 tutoriel, 1 récompense, 1 fin)

| # | Id | Type | Contenu |
|---|---|---|---|
| 1 | `arc3_d1` | Dialogue | Arrivée, premier duel annoncé |
| 2 | `arc3_c1` | Combat | Garde des âmes (`ichigo`, Facile) |
| 3 | `arc3_c2` | Combat | Capitaine de garde (`byakuya`, Normal) |
| 4 | `arc3_c3` | Combat | Ichigo (`ichigo`, Normal) |
| 5 | `arc3_d2` | Dialogue | Leçon : entendre et nommer sa lame |
| 6 | `arc3_r1` | Récompense | `zanpakuto_liberee`, +1000 XP |
| 7 | `arc3_t1` | Tutoriel | Libérer sa lame |
| 8 | `arc3_c4` | Combat | Ichigo (`ichigo`, Difficile, 100 s) |
| 9 | `arc3_d3` | Dialogue | Byakuya juge la droiture de Kevin |
| 10 | `arc3_boss` | Boss | Byakuya (Normal, 2 phases) |
| 11 | `arc3_end` | Fin | Vers `arc4_onepiece` |

Soldats : modèles `ichigo`/`byakuya` sous un autre nom d'affichage. Difficulté : Facile, Normal, Normal, Difficile, puis boss Normal. Une manche, 90 s sauf indication, PV du héros non plafonnés. La récompense de 1000 XP est volontairement grosse : l'arc ne compte que quatre combats, et la libération de la lame doit se sentir comme un saut de niveau (plusieurs niveaux d'un coup).

## 1. `arc3_d1` — Arrivée

| Locuteur | Émotion | Réplique |
|---|---|---|
| Narration (G) | Neutre | Une ville blanche sous un ciel pâle. Le silence pèse. |
| Kevin (G) | Neutre | Le Noyau se calme ici. Tout est net, tout est bleu. |
| Le Noyau (D) | Neutre | Ici, on parle peu. On écoute. |
| Garde des âmes (D) | Colère | Les intrus passent par ma lame. Dégaine. |
| Kevin (G) | Détermination | Je préférerais discuter. Mais d'accord, un duel. |

## 2-3. `arc3_c1`, `arc3_c2` — Les gardes

- **c1 Garde des âmes** : « Il frappe en ligne droite : esquive de côté. » / « Un duel se gagne au rythme : garde, puis coupe. »
- **c2 Capitaine de garde** : « Il garde ses distances : ferme l'écart au dash. » / « Ses lames volantes se voient venir : esquive. »

## 4. `arc3_c3` — Ichigo

Ichigo juge la lame de Kevin avant de lui parler. Conseils : « Ichigo est rapide : garde, puis riposte sec. » / « Sa vague de lame file droit : esquive-la de côté. »

## 5. `arc3_d2` — Leçon : entendre sa lame

| Locuteur | Émotion | Réplique |
|---|---|---|
| Ichigo (D) | Neutre | Tu frappes bien. Mais ta lame ne te répond pas. |
| Kevin (G) | Neutre | Je n'ai pas de lame. J'ai un Noyau. |
| Ichigo (D) | Détermination | Ce que tu portes connaît déjà sa forme. Écoute-le. |
| Narration (G) | Neutre | Kevin ferme les yeux. Le bleu du lieu se mêle de violet. |
| Le Noyau (D) | Neutre | Je ne suis pas une arme. Je suis ton cœur qui bat. |
| Kevin (G) | Détermination | Alors je te donne un nom : Éclat. |
| Ichigo (D) | Surprise | Elle est née. Prends-en soin : elle te ressemble. |

## 6. `arc3_r1` — Lame libérée

+1000 XP, compétence et technique `zanpakuto_liberee`. Texte : « Éclat prend forme : une onde de lame qui porte la voix du Noyau. »

## 7. `arc3_t1` — « Libérer sa lame » (tutoriel)

| Étape | Instruction | Condition | Retour |
|---|---|---|---|
| 1 | Libère ta lame avec la touche de la technique. | `UseTechnique("zanpakuto_liberee")` | Éclat chante. L'onde fend l'air comme une promesse. |

## 8. `arc3_c4` — Ichigo (épreuve de la lame libérée)

Difficile, 100 s. Conseils : « Ichigo teste ta lame : mêle onde et garde parfaite. » / « Après sa vague, il est ouvert : fonce et coupe. »

## 9. `arc3_d3` — Le jugement de Byakuya

| Locuteur | Émotion | Réplique |
|---|---|---|
| Byakuya (D) | Neutre | Tu as libéré ta lame. L'as-tu mérité ? |
| Kevin (G) | Neutre | Je ne sais pas. Je sais pourquoi je me bats. |
| Byakuya (D) | Neutre | Alors montre ta droiture. Je ne juge que cela. |
| Kevin (G) | Détermination | Pas de feinte. Je te montre. |
| Narration (G) | Neutre | Mille pétales pâles se lèvent, silencieux comme la neige. |
| Byakuya (D) | Neutre | Ils n'épargnent pas les cœurs qui hésitent. |

## 10. `arc3_boss` — Byakuya

Niveau d'IA **Normal**, 120 s, une manche. Conseils phase 1 : « Byakuya garde ses distances : ferme l'écart au dash. » / « Ses pétales sont lents : esquive de côté, puis avance. »

- **Phase 1** (100 % → 50 %) : pétales à distance, pression propre et calme.
- **Bandeau de phase 2** : « Byakuya referme ses pétales en cage ! »
- **Phase 2** (50 % → 0) : **Cage de pétales**. Byakuya lève la main ; les pétales se rassemblent pendant **0,8 s** (signe avant-coureur) puis se referment en cage autour de Kevin. Réponses : fuir par la brèche lumineuse, ou garde parfaite avant l'impact. Byakuya est vulnérable une fois la cage rompue. Conseils : « Les pétales se rassemblent ? Fuis par la brèche claire ! » / « Une fois la cage rompue, il est ouvert : frappe ! »
- **Emplacement de technique** : les pétales sont la technique 1 de Byakuya (`byakuya_t1`, Senbonzakura) ; `Phase2SignatureSlot` = 0, comme Vegeta à l'arc 1. Sa technique 2 (Kidō) reste un tir rapide hors signature.

Byakuya est le maître-épreuve de la droiture : il juge Kevin sur son cœur, pas sur sa force.

## 11. `arc3_end` — Arc 3 terminé

Épilogue : « Byakuya rengaine : « Ta droiture est entière. » L'horizon se fend sur une mer sans fin. » Chapitre suivant : `arc4_onepiece`.
