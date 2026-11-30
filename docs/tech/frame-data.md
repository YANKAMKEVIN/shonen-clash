# Frame data

Généré par `tests/ShonenClash.Tests/FrameDataTable.cs` depuis `Roster`, `FighterStats` et `TechniqueDef` : ne pas modifier à la main.
Régénérer : `dotnet test tests/ShonenClash.Tests --filter FullyQualifiedName~FrameDataTable`.

Images à 60 i/s (1 image = 16,7 ms). Dém. = démarrage, Act. = actif, Réc. = récupération. Coût = énergie réellement dépensée (coût de la technique × facteur du personnage). Portée en mètres (zone : rayon ; tir : distance maximale).

## Commun à tous

| Action | Dém. | Act. | Réc. | Dégâts | Note |
|---|---|---|---|---|---|
| Saisie (ATK + GARDE) | 6 | 3 | 21 (ratée 33) | 90 | imblocable, projette, portée 1,7 m |
| Esquive parfaite | — | 7 | — | — | dash latéral ; l'attaquant est déséquilibré 27 images |
| Garde parfaite | — | 7 | — | — | l'attaquant est étourdi 18 images |

## Kevin Hoshino (`kevin`)

Polyvalent, 1000 PV, marche 5 m/s, dash 14 m/s (13 images), portée 2,4 m, hitstun 21 images.

| Coup | Type | Dém. | Act. | Réc. | Dégâts | Coût | Portée |
|---|---|---|---|---|---|---|---|
| Léger 1 | coup | 7 | 5 | 16 | 25 | — | 2,4 |
| Léger 2 | coup | 7 | 5 | 16 | 25 | — | 2,4 |
| Léger 3 | coup | 10 | 6 | 25 | 55 | — | 2,4 |
| Lourd | coup | 20 | 6 | 27 | 80 | — | 2,4 |
| Tir de Noyau | tir | 13 | 6 | 21 | 70 | 25 | 14 |
| Frappe convertie | ruée | 18 | 6 | 24 | 95 | 30 | 7 |
| Éclat de Noyau (ultime) | ruée | 27 | 7 | 36 | 320 | 3 barres | 6 |

## Sora Kazane (`sora`)

Rapide, 870 PV, marche 5,8 m/s, dash 16 m/s (13 images), portée 2,4 m, hitstun 21 images.

| Coup | Type | Dém. | Act. | Réc. | Dégâts | Coût | Portée |
|---|---|---|---|---|---|---|---|
| Léger 1 | coup | 6 | 4 | 13 | 23 | — | 2,4 |
| Léger 2 | coup | 6 | 4 | 13 | 23 | — | 2,4 |
| Léger 3 | coup | 6 | 4 | 14 | 25,1 | — | 2,4 |
| Léger 4 | coup | 8 | 5 | 22 | 48,2 | — | 2,4 |
| Lourd | coup | 18 | 5 | 25 | 73,3 | — | 2,4 |
| Souffle ardent | tir | 24 | 6 | 24 | 115 | 35 | 16 |
| Pas de braise | ruée | 12 | 6 | 21 | 50 | 30 | 9 |
| Tempête de braises (ultime) | tir | 36 | 7 | 36 | 380 | 3 barres | 18 |

## Maîtresse Odaï (`odai`)

Lourd, 1150 PV, marche 4,4 m/s, dash 12,5 m/s (13 images), portée 2,4 m, hitstun 21 images.

| Coup | Type | Dém. | Act. | Réc. | Dégâts | Coût | Portée |
|---|---|---|---|---|---|---|---|
| Léger 1 | coup | 8 | 5 | 18 | 29,9 | — | 2,4 |
| Léger 2 | coup | 8 | 5 | 18 | 29,9 | — | 2,4 |
| Léger 3 | coup | 11 | 7 | 29 | 65,7 | — | 2,4 |
| Lourd | coup | 23 | 7 | 30 | 104,5 | — | 2,4 |
| Paume du sommet | tir | 21 | 6 | 27 | 120 | 35 | 14 |
| Colonne d'ambre | tir | 27 | 6 | 27 | 120 | 40 | 16 |
| Effondrement des cimes (ultime) | tir | 42 | 7 | 36 | 320 | 3 barres | 18 |

## Mio Sumika (`mio`)

Technique, 930 PV, marche 5 m/s, dash 14 m/s (13 images), portée 2,4 m, hitstun 21 images.

| Coup | Type | Dém. | Act. | Réc. | Dégâts | Coût | Portée |
|---|---|---|---|---|---|---|---|
| Léger 1 | coup | 7 | 5 | 16 | 27,6 | — | 2,4 |
| Léger 2 | coup | 7 | 5 | 16 | 27,6 | — | 2,4 |
| Léger 3 | coup | 10 | 6 | 25 | 60,6 | — | 2,4 |
| Lourd | coup | 20 | 6 | 27 | 88,2 | — | 2,4 |
| Doubles d'encre : assaut | zone | 21 | 7 | 27 | 70 | 24 | 3,2 |
| Sceau-tourbillon | ruée | 18 | 6 | 24 | 105 | 28 | 6 |
| Grand sceau tournoyant (ultime) | tir | 36 | 7 | 36 | 310 | 3 barres | 16 |

## Tessa Kuro (`tessa`)

Zoneur, 1100 PV, marche 4,8 m/s, dash 14 m/s (13 images), portée 2,2 m, hitstun 21 images.

| Coup | Type | Dém. | Act. | Réc. | Dégâts | Coût | Portée |
|---|---|---|---|---|---|---|---|
| Léger 1 | coup | 8 | 5 | 17 | 26,4 | — | 2,2 |
| Léger 2 | coup | 8 | 5 | 17 | 26,4 | — | 2,2 |
| Léger 3 | coup | 10 | 6 | 26 | 50,6 | — | 2,2 |
| Lourd | coup | 22 | 6 | 29 | 71,5 | — | 2,2 |
| Trait d'encre | tir | 18 | 6 | 21 | 85 | 25 | 15 |
| Mur de papier | zone | 30 | 7 | 27 | 110 | 30 | 4,5 |
| Calligraphie finale (ultime) | zone | 42 | 7 | 36 | 400 | 3 barres | 6 |

## Ren Akashi (`ren`)

Rapide, 970 PV, marche 5,8 m/s, dash 16 m/s (13 images), portée 2,4 m, hitstun 21 images.

| Coup | Type | Dém. | Act. | Réc. | Dégâts | Coût | Portée |
|---|---|---|---|---|---|---|---|
| Léger 1 | coup | 6 | 4 | 13 | 24,3 | — | 2,4 |
| Léger 2 | coup | 6 | 4 | 13 | 24,3 | — | 2,4 |
| Léger 3 | coup | 6 | 4 | 14 | 26,5 | — | 2,4 |
| Léger 4 | coup | 8 | 5 | 22 | 50,7 | — | 2,4 |
| Lourd | coup | 18 | 5 | 25 | 77,2 | — | 2,4 |
| Écho tranchant | tir | 18 | 6 | 24 | 100 | 30 | 14 |
| Pas du diapason | ruée | 12 | 6 | 21 | 80 | 30 | 9 |
| Dernier carillon (ultime) | ruée | 30 | 7 | 36 | 350 | 3 barres | 9 |

## Dame Liora Vey (`liora`)

Zoneur, 960 PV, marche 4,8 m/s, dash 14 m/s (13 images), portée 2,2 m, hitstun 21 images.

| Coup | Type | Dém. | Act. | Réc. | Dégâts | Coût | Portée |
|---|---|---|---|---|---|---|---|
| Léger 1 | coup | 8 | 5 | 17 | 25,1 | — | 2,2 |
| Léger 2 | coup | 8 | 5 | 17 | 25,1 | — | 2,2 |
| Léger 3 | coup | 10 | 6 | 26 | 48,2 | — | 2,2 |
| Lourd | coup | 22 | 6 | 29 | 68,1 | — | 2,2 |
| Éclats chantants | tir | 21 | 6 | 21 | 90 | 30 | 16 |
| Note perçante | tir | 15 | 5 | 18 | 90 | 25 | 18 |
| Chœur de verre (ultime) | zone | 36 | 7 | 36 | 370 | 3 barres | 6,5 |

## Brakka Grand-Ancre (`brakka`)

Lourd, 1150 PV, marche 4,4 m/s, dash 12,5 m/s (13 images), portée 2,4 m, hitstun 21 images.

| Coup | Type | Dém. | Act. | Réc. | Dégâts | Coût | Portée |
|---|---|---|---|---|---|---|---|
| Léger 1 | coup | 8 | 5 | 18 | 33,1 | — | 2,4 |
| Léger 2 | coup | 8 | 5 | 18 | 33,1 | — | 2,4 |
| Léger 3 | coup | 11 | 7 | 29 | 72,8 | — | 2,4 |
| Lourd | coup | 23 | 7 | 30 | 115,8 | — | 2,4 |
| Ancre lancée | tir | 15 | 6 | 21 | 70 | 25 | 8 |
| Moulinet de chaîne | zone | 18 | 7 | 27 | 110 | 35 | 3 |
| Abordage du colosse (ultime) | ruée | 33 | 7 | 36 | 350 | 3 barres | 7 |

## Ilan Morvoile (`ilan`)

Technique, 980 PV, marche 5 m/s, dash 14 m/s (13 images), portée 2,4 m, hitstun 21 images.

| Coup | Type | Dém. | Act. | Réc. | Dégâts | Coût | Portée |
|---|---|---|---|---|---|---|---|
| Léger 1 | coup | 7 | 5 | 16 | 28,3 | — | 2,4 |
| Léger 2 | coup | 7 | 5 | 16 | 28,3 | — | 2,4 |
| Léger 3 | coup | 10 | 6 | 25 | 62,2 | — | 2,4 |
| Lourd | coup | 20 | 6 | 27 | 90,4 | — | 2,4 |
| Harpon-boussole | ruée | 15 | 6 | 24 | 100 | 24 | 7 |
| Dérive de marée | zone | 24 | 7 | 27 | 110 | 28 | 3,5 |
| Grand courant (ultime) | ruée | 30 | 7 | 36 | 350 | 3 barres | 6 |

## Gardien du Noyau (`gardien_noyau`, boss)

Lourd, 1500 PV, marche 4,4 m/s, dash 12,5 m/s (13 images), portée 2,4 m, hitstun 21 images.

| Coup | Type | Dém. | Act. | Réc. | Dégâts | Coût | Portée |
|---|---|---|---|---|---|---|---|
| Léger 1 | coup | 8 | 5 | 18 | 30 | — | 2,4 |
| Léger 2 | coup | 8 | 5 | 18 | 30 | — | 2,4 |
| Léger 3 | coup | 11 | 7 | 29 | 66 | — | 2,4 |
| Lourd | coup | 23 | 7 | 30 | 105 | — | 2,4 |
| Éclat de pierre | tir | 24 | 6 | 24 | 90 | 25 | 14 |
| Onde du Noyau | zone | 45 | 9 | 42 | 150 | 40 | 5,5 |
| Effondrement du Noyau (ultime) | zone | 48 | 7 | 36 | 300 | 3 barres | 6 |

## Ombre du Noyau (`ombre_noyau`, boss)

Polyvalent, 1700 PV, marche 5 m/s, dash 14 m/s (13 images), portée 2,4 m, hitstun 21 images.

| Coup | Type | Dém. | Act. | Réc. | Dégâts | Coût | Portée |
|---|---|---|---|---|---|---|---|
| Léger 1 | coup | 7 | 5 | 16 | 27,5 | — | 2,4 |
| Léger 2 | coup | 7 | 5 | 16 | 27,5 | — | 2,4 |
| Léger 3 | coup | 10 | 6 | 25 | 60,5 | — | 2,4 |
| Lourd | coup | 20 | 6 | 27 | 80 | — | 2,4 |
| Tir d'ombre | tir | 15 | 6 | 24 | 85 | 21,3 | 15 |
| Éclipse noire | zone | 48 | 9 | 42 | 160 | 34 | 5,5 |
| Éclipse du Noyau (ultime) | tir | 39 | 7 | 36 | 350 | 3 barres | 18 |
