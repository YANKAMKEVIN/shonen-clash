# Arc 2 : la forêt ninja (Naruto)

Id `arc2_naruto` — arène `foret_ninja` — univers Naruto — niveau du héros plafonné à **20**. Implémentation : `Assets/ShonenClash/Core/Story/Arc2NarutoContent.cs`. Aucune réplique des œuvres n'est reprise.

**Durée visée** : 25 à 35 minutes. **Boss** : Gaara, 2 phases. **Apprentissage** : `ninja_clones` puis `ninja_substitution` (deux leçons de Naruto, la seconde devant Gaara). **Humeur de Kevin** : doute, solitude — « Et si je n'étais qu'un reflet ? ». Le monde ninja valorise l'équipe et la ruse.

## Séquence (14 nœuds : 6 combats dont le boss, 3 dialogues, 2 tutoriels, 2 récompenses, 1 fin)

| # | Id | Type | Contenu |
|---|---|---|---|
| 1 | `arc2_d1` | Dialogue | Arrivée dans la forêt, doute de Kevin |
| 2 | `arc2_c1` | Combat | Ninja de la fissure (`naruto`, Facile) |
| 3 | `arc2_c2` | Combat | Sentinelle des dunes (`gaara`, Normal) |
| 4 | `arc2_c3` | Combat | Naruto (`naruto`, Normal) |
| 5 | `arc2_d2` | Dialogue | Première leçon : les clones |
| 6 | `arc2_r1` | Récompense | `ninja_clones`, +400 XP |
| 7 | `arc2_t1` | Tutoriel | Lancer les clones |
| 8 | `arc2_c4` | Combat | Capitaine des dunes (`gaara`, Normal) |
| 9 | `arc2_c5` | Combat | Naruto (`naruto`, Difficile, 100 s) |
| 10 | `arc2_d3` | Dialogue | Deuxième leçon : la substitution, et l'arrivée de Gaara |
| 11 | `arc2_r2` | Récompense | `ninja_substitution`, +450 XP |
| 12 | `arc2_t2` | Tutoriel | Se substituer sous les coups du mannequin |
| 13 | `arc2_boss` | Boss | Gaara (Normal, 2 phases) |
| 14 | `arc2_end` | Fin | Vers `arc3_bleach` |

Soldats : les noms d'affichage diffèrent du roster (modèles `naruto`/`gaara`, teinte de matériau distincte). Difficulté : Facile, Normal, Normal, Normal, Difficile, puis boss Normal ; jamais deux combats Difficiles d'affilée. Une manche, 90 s sauf indication, PV du héros non plafonnés.

## 1. `arc2_d1` — Arrivée

| Locuteur | Émotion | Réplique |
|---|---|---|
| Narration (G) | Neutre | La fissure te dépose dans une forêt humide aux cimes vertes. |
| Kevin (G) | Neutre | Plus de désert doré. Et personne à qui parler… |
| Le Noyau (D) | Neutre | Ici, je prends la couleur des feuilles. |
| Kevin (G) | Douleur | Et si je n'étais qu'un reflet, partout où je passe ? |
| Ninja de la fissure (D) | Colère | Qui rôde dans nos bois ? Montre-toi, étranger ! |
| Kevin (G) | Détermination | Je cherche juste le passage. Mais si tu insistes… |

## 2-3. `arc2_c1`, `arc2_c2` — Les ninjas anonymes

- **c1 Ninja de la fissure** : « Il bondit d'arbre en arbre : garde, puis riposte. » / « Un Tir de Noyau (T1) le punit quand il retombe. »
- **c2 Sentinelle des dunes** : « Il garde ses distances : ferme l'écart avec un dash. » / « Casse sa garde au coup lourd, puis enchaîne. »

## 4. `arc2_c3` — Naruto

Naruto teste Kevin sans le haïr. Conseils : « Naruto bouge sans cesse : n'attaque pas à l'aveugle. » / « Garde parfaite sur son assaut, puis frappe. »

## 5. `arc2_d2` — Première leçon : les clones

| Locuteur | Émotion | Réplique |
|---|---|---|
| Naruto (D) | Joie | Pas mal ! Tu te bats comme si tu étais seul au monde. |
| Kevin (G) | Neutre | Je suis seul. Depuis le début. |
| Naruto (D) | Détermination | Alors apprends ça : un clone, c'est une pensée en plus. |
| Naruto (D) | Détermination | Chacun doit être assumé, sinon il tremble et il s'efface. |
| Kevin (G) | Surprise | Le Noyau les traduit… Ce sont des copies de moi ? |
| Le Noyau (D) | Neutre | Pas des copies. Des toi qui acceptent de t'aider. |
| Naruto (D) | Joie | Voilà ! Essaie, je garde le terrain pour toi. |

## 6. `arc2_r1` — Clones de l'ombre

+400 XP, compétence et technique `ninja_clones`. Texte : « Chaque clone est une pensée : Kevin apprend à toutes les assumer. »

## 7. `arc2_t1` — « Clones de l'ombre » (tutoriel)

| Étape | Instruction | Condition | Retour |
|---|---|---|---|
| 1 | Lance tes Clones de l'ombre avec la touche de la technique. | `UseTechnique("ninja_clones")` | Ils frappent tous ensemble. Tu n'es plus seul. |

## 8-9. `arc2_c4`, `arc2_c5`

- **c4 Capitaine des dunes** (Normal) : « Ses tirs de sable sont lents : dash de côté. » / « Quand il recule, place tes clones sur lui. »
- **c5 Naruto** (Difficile, 100 s) : « Naruto enchaîne vite : garde, puis riposte juste après. » / « Ses clones sont nombreux : vise celui qui frappe. »

## 10. `arc2_d3` — Deuxième leçon : la substitution, puis Gaara

| Locuteur | Émotion | Réplique |
|---|---|---|
| Naruto (D) | Joie | Dernier tour : la substitution. Un autre prend ta place. |
| Kevin (G) | Surprise | Me laisser remplacer ? Pour mieux me retrouver ? |
| Naruto (D) | Détermination | Une bûche prend le coup. Toi, tu reparais ailleurs. |
| Narration (G) | Neutre | Le sable se lève entre les arbres, doux comme une marée. |
| Gaara (D) | Neutre | Il y a une bête en toi. Comme en moi. |
| Kevin (G) | Détermination | Une étoile, pas une bête. Je crois. |
| Gaara (D) | Neutre | On porte tous quelque chose. Montre-moi comment. |
| Naruto (D) | Détermination | Il te teste. Tiens bon, et ne reste pas seul. |

## 11. `arc2_r2` — Substitution améliorée

+450 XP, compétence `ninja_substitution` (pas de technique offerte : c'est un passif de la substitution). Texte : « Kevin laisse un autre prendre le coup, et se retrouve ailleurs. »

## 12. `arc2_t2` — « Substitution » (tutoriel)

| Étape | Instruction | Condition | Retour |
|---|---|---|---|
| 1 | Quand le mannequin frappe, appuie sur SUBSTITUTION. | `SubstituteTimes(1)` (le mannequin attaque) | Il a frappé une bûche ! Tu reparais dans son dos. |

`SubstituteTimes(n)` est une condition ajoutée avec cet arc : elle compte les événements `MatchEventType.Substitution` du héros. La substitution coûte de l'énergie : le pont de combat doit remplir l'énergie du héros pendant l'étape.

## 13. `arc2_boss` — Gaara

Niveau d'IA **Normal**, 120 s, une manche. Conseils phase 1 : « Gaara garde ses distances : rapproche-toi au dash. » / « Son sable pousse fort : une garde parfaite l'ouvre. »

- **Phase 1** (100 % → 50 %) : tirs de sable, distance, tsunami de sable de temps en temps.
- **Bandeau de phase 2** : « Le sable de Gaara se referme en cercle ! »
- **Phase 2** (50 % → 0) : **Cercle de sable** (technique 2 de Gaara, emplacement 1). Le sable tremble autour de Kevin pendant **0,8 s** (signe avant-coureur), puis se referme en cercle. Réponses : sortir du cercle au dash, ou se substituer (la leçon qui vient d'être apprise) pour reparaître derrière Gaara. Gaara est vulnérable ensuite. Conseils : « Le sable tremble ? Un cercle se ferme : sors-en ! » / « Substitue-toi : tu reparais dans son dos. »

Gaara est le maître-épreuve de la solitude : il montre ce que Kevin refuse de devenir.

## 14. `arc2_end` — Arc 2 terminé

Épilogue : « Le sable retombe. Gaara incline la tête : « Reste debout. » La fissure s'ouvre sur des nuages blancs, une ville claire. » Chapitre suivant : `arc3_bleach`.
