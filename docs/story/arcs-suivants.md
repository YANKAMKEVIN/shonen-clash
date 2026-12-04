# Histoire V1 : index des chapitres et points de cohérence

Les six chapitres de l'histoire V1 sont écrits et codés (`Assets/ShonenClash/Core/Story/*Content.cs`). Ce document est l'index : chaque chapitre a son script lisible (mêmes ids que le code). Ton et règles d'écriture : `bible.md`.

| Chapitre | Id | Arène | Plafond | Combats (boss compris) | Compétences | Script |
|---|---|---|---|---|---|---|
| Prologue | `prologue` | `noyau` | 5 | 3 (Gardien du Noyau, Normal) | `noyau_tir` | `prologue.md` |
| Arc 1 Cimes d'Ambre | `arc1_ambre` | `cimes_ambre` | 12 | 6 (Odai, Difficile) | `souffle_eclair`, `souffle_aura` | `arc1-cimes-ambre.md` |
| Arc 2 Val des Lanternes | `arc2_lanternes` | `val_lanternes` | 20 | 6 (Tessa, Normal) | `encre_doubles`, `encre_substitution` | `arc2-val-lanternes.md` |
| Arc 3 Cité des Cloches | `arc3_cloches` | `cite_cloches` | 28 | 5 (Liora, Normal) | `resonance_liberee` | `arc3-cite-cloches.md` |
| Arc 4 Archipel des Marées | `arc4_marees` | `archipel_marees` | 36 | 6 (Brakka, Difficile ×0,85 dégâts) | `maree_garde`, `maree_courant` | `arc4-archipel-marees.md` |
| Final | `final` | `noyau` | 40 | 4 (Ombre du Noyau, Difficile ×0,9 dégâts) | `noyau_forme_finale` | `final.md` |

Après le final, `StoryCatalog.NextChapter` renvoie `null` et le dernier nœud affiche « Fin de l'histoire V1 » : `StorySession.CompleteChapter` marque l'histoire terminée.

## Fil conducteur

Chaque fissure franchie apprend une chose à Kevin et en révèle une sur le Noyau. À la fin de l'arc 4, Kevin a compris que les fissures convergent vers lui (le Noyau est l'ultime éclat d'une étoile brisée). Le final l'oblige à décider ce qu'il fait de ce pouvoir.

| Arc | Maître-épreuve | Ce qu'il enseigne | Signature de phase 2 (emplacement) |
|---|---|---|---|
| Prologue | Gardien du Noyau | Porter le Noyau sans le subir | Onde du Noyau (T2) |
| Arc 1 | Odai (fierté) | Apprendre n'est pas voler | Paume du sommet (T1) |
| Arc 2 | Tessa (solitude) | On porte tous quelque chose ; ne pas s'isoler | Cercle d'encre (T2) |
| Arc 3 | Liora (droiture) | Accorder sa lame, c'est s'écouter | Cage de verre (T1, les éclats) |
| Arc 4 | Brakka (loyauté) | Se battre *pour* quelqu'un | Grand moulinet (T2) |
| Final | Ombre du Noyau (doute) | Le Noyau n'est ni arme ni fardeau : c'est lui | Éclipse noire (T2) |

## Points de cohérence à tenir

- Une compétence par rencontre, jamais de pouvoir gratuit. Leçons : Sora (Éclair et Aura de Souffle), Mio (doubles d'encre, substitution), Ren (lame accordée), Ilan (garde de marée), Brakka (Grand courant), les quatre mondes ensemble (forme finale).
- Les boss d'arc sont des maîtres-épreuves : ils respectent Kevin à la fin. Tessa et Liora sont en Normal ; Odai, Brakka et l'Ombre en Difficile, avec des dégâts atténués pour Brakka (×0,85) et l'Ombre (×0,9).
- Jamais deux combats Difficiles d'affilée hors boss ; les adversaires anonymes (modèles de champions, nom d'affichage distinct) restent en Facile ou Normal.
- La couleur du Noyau (violet) se teinte de l'univers visité ; au final, elle redevient violette.
- La fin de chaque chapitre ouvre la fissure suivante par une image (ciel d'ambre, val de lanternes, ville blanche pleine de cloches, îles portées par les courants, quatre fissures qui se rejoignent) : c'est la dernière ligne de `ChapterEndNode.Epilogue`. Le final se clôt sur un ciel étoilé complet.
- Plafonds de niveau : prologue 5, arc 1 : 12, arc 2 : 20, arc 3 : 28, arc 4 : 36, final : 40 (GDD 5.2). Les récompenses d'XP des arcs 2 à 4 et du final (400/450, 1000, 450/500, 350) sont calibrées pour atteindre le plafond à peu près au boss et le niveau 40 au final (test `StoryFullPlaythroughTests`).
- Tutoriels : prologue (5 étapes), arc 1 (Éclair de Souffle, garde parfaite), arc 2 (doubles d'encre ; substitution avec la condition `SubstituteTimes`), arc 3 (lame accordée, esquive parfaite), arc 4 (garde de marée : `PerfectGuard(2)`).
