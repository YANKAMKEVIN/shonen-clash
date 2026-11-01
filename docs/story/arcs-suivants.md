# Histoire V1 : index des chapitres et points de cohérence

Les six chapitres de l'histoire V1 sont écrits et codés (`Assets/ShonenClash/Core/Story/*Content.cs`). Ce document est l'index : chaque chapitre a son script lisible (mêmes ids que le code). Ton et règles d'écriture : `bible.md`.

| Chapitre | Id | Arène | Plafond | Combats (boss compris) | Compétences | Script |
|---|---|---|---|---|---|---|
| Prologue | `prologue` | `noyau` | 5 | 3 (Gardien du Noyau, Normal) | `noyau_tir` | `prologue.md` |
| Arc 1 Dragon Ball | `arc1_dragonball` | `terres_ki` | 12 | 6 (Vegeta, Difficile) | `ki_teleport`, `ki_aura` | `arc1-dragonball.md` |
| Arc 2 Naruto | `arc2_naruto` | `foret_ninja` | 20 | 6 (Gaara, Normal) | `ninja_clones`, `ninja_substitution` | `arc2-naruto.md` |
| Arc 3 Bleach | `arc3_bleach` | `soul_society` | 28 | 5 (Byakuya, Normal) | `zanpakuto_liberee` | `arc3-bleach.md` |
| Arc 4 One Piece | `arc4_onepiece` | `pont_navire` | 36 | 6 (Luffy, Difficile ×0,85 dégâts) | `haki_garde`, `fruit_capacite` | `arc4-onepiece.md` |
| Final | `final` | `noyau` | 40 | 4 (Ombre du Noyau, Difficile ×0,9 dégâts) | `noyau_forme_finale` | `final.md` |

Après le final, `StoryCatalog.NextChapter` renvoie `null` et le dernier nœud affiche « Fin de l'histoire V1 » : `StorySession.CompleteChapter` marque l'histoire terminée.

## Fil conducteur

Chaque fissure franchie apprend une chose à Kevin et en révèle une sur le Noyau. À la fin de l'arc 4, Kevin a compris que les fissures convergent vers lui (le Noyau est l'ultime éclat d'une étoile brisée). Le final l'oblige à décider ce qu'il fait de ce pouvoir.

| Arc | Maître-épreuve | Ce qu'il enseigne | Signature de phase 2 (emplacement) |
|---|---|---|---|
| Prologue | Gardien du Noyau | Porter le Noyau sans le subir | Onde du Noyau (T2) |
| Arc 1 | Vegeta (fierté) | Apprendre n'est pas voler | Sphère écarlate (T1) |
| Arc 2 | Gaara (solitude) | On peut porter une bête et rester humain ; ne pas s'isoler | Cercle de sable (T2) |
| Arc 3 | Byakuya (droiture) | Nommer sa lame, c'est s'accepter | Cage de pétales (T1, les pétales) |
| Arc 4 | Luffy (loyauté) | Se battre *pour* quelqu'un | Poing géant (T2) |
| Final | Ombre du Noyau (doute) | Le Noyau n'est ni arme ni fardeau : c'est lui | Éclipse noire (T2) |

## Points de cohérence à tenir

- Une compétence par rencontre, jamais de pouvoir gratuit. Leçons : Goku (téléportation, aura), Naruto (clones, substitution), Ichigo (lame), Zoro (haki de garde), Luffy (fruit), les quatre mondes ensemble (forme finale).
- Les boss d'arc sont des maîtres-épreuves : ils respectent Kevin à la fin. Gaara et Byakuya sont en Normal ; Vegeta, Luffy et l'Ombre en Difficile, avec des dégâts atténués pour Luffy (×0,85) et l'Ombre (×0,9).
- Jamais deux combats Difficiles d'affilée hors boss ; les soldats de la fissure (modèles de champions, nom d'affichage distinct) restent en Facile ou Normal.
- La couleur du Noyau (violet) se teinte de l'univers visité ; au final, elle redevient violette.
- La fin de chaque chapitre ouvre la fissure suivante par une image (ciel doré, forêt, nuages et ville claire, mer sans fin, quatre fissures qui se rejoignent) : c'est la dernière ligne de `ChapterEndNode.Epilogue`. Le final se clôt sur un ciel étoilé complet.
- Plafonds de niveau : prologue 5, arc 1 : 12, arc 2 : 20, arc 3 : 28, arc 4 : 36, final : 40 (GDD 5.2). Les récompenses d'XP des arcs 2 à 4 et du final (400/450, 1000, 450/500, 350) sont calibrées pour atteindre le plafond à peu près au boss et le niveau 40 au final (test `StoryFullPlaythroughTests`).
- Tutoriels : prologue (5 étapes), arc 1 (téléportation, garde parfaite), arc 2 (clones ; substitution avec la condition `SubstituteTimes`), arc 3 (lame libérée), arc 4 (haki : `PerfectGuard(2)`).
