# P0 — relevé de test sur appareil

Jalon P0 du GDD : deux capsules, arène, lock, déplacement, dash, garde, vie, timer, contrôles tactiles, build sur téléphone.
Critère : un round complet jouable au doigt, 60 fps, sans bug bloquant, contre une IA basique.

## Session du 1er novembre 2026 — Galaxy A17 (SM-A175F, Android 16, 1080×2340, 450 dpi)

Le S24 n'était pas branché ; l'A17 est plus modeste, donc un bon plancher de performance.

| Vérification | Méthode | Résultat |
|---|---|---|
| Installation et lancement | `adb install -r`, `am start` | OK, paysage forcé, écran 2340×1080 |
| Fréquence d'images | `[ShonenClash] fps moy …` dans logcat toutes les 5 s | **60,1 fps moyen, min 59,3** en combat ; une seule fenêtre à min 30 (reload de scène) |
| Stick virtuel | `input swipe` maintenu sur le stick, capture | Poignée déplacée, le combattant avance vers la cible |
| ATK (combo de 3) | 3 `input tap` espacés de 120 ms | Poing visible, barre adverse descend, `coups 3` dans le log de fin de round (160 PV avant rééquilibrage) |
| GARDE (maintien) | `input swipe` sans déplacement 2 s | Bouclier cyan affiché pendant le maintien |
| DASH | `input tap` | Flash blanc du dash |
| Barres de vie / endurance | Captures | Se vident correctement (bug du sprite manquant corrigé avant le build) |
| Fin de round, « Rejouer » | Tap sur le bouton | Scène rechargée, nouveau round |
| Erreurs | logcat `-s Unity AndroidRuntime` | Aucune exception. Seul log en erreur : `AssetPackManager` introuvable (Play Asset Delivery, attendu hors Play Store) |

### Constats de gameplay

- Rounds trop courts avec les premiers réglages : un joueur passif tombe en 10 s, deux IA finissent en 15 s. Rééquilibré après ce test : dégâts 25/25/55 (au lieu de 60/60/110), pause de 1,1 s (IA Normal) après chaque chaîne de 3 coups.
- Cadrage : avec la caméra dans l'axe, le joueur masque l'adversaire au corps à corps. Passé en vue « par-dessus l'épaule » (adversaire cadré au centre, joueur à gauche).
- Vibration sur coup non vérifiée à distance (pas de `dumpsys vibrator_manager` exploité cette fois).

### Seconde passe, build final P0 (dégâts 25/25/55, IA avec pause, caméra épaule)

| Vérification | Résultat |
|---|---|
| fps en combat (4 fenêtres de 5 s) | 60,1 moyen, min 59,3 |
| Exceptions | Aucune |
| Session scriptée : garde 8 s puis 4 × (3 ATK + dash) | Round de 23,7 s, joueur 7 coups placés, IA 40 coups (dont beaucoup bloqués), K.O. du joueur |

Lecture : techniquement le critère P0 est atteint (round complet au doigt, 60 fps, pas de bug bloquant). L'IA Normal reste dure pour un mannequin scripté qui ne se déplace pas ; à juger à la main. Si c'est frustrant, passer la difficulté par défaut à Easy dans `GameBootstrap.ReadAiLevel` ou allonger `_chainRest`.

### Reste à faire au doigt (Kevin)

- Ressenti du stick (taille, zone morte) et des boutons (9 à 11 mm : à 450 dpi, ATK fait 13 mm, DASH/GARDE 10 mm).
- Lisibilité de la distance et des coups qui touchent.
- Même passe sur le S24 dès qu'il est branché.
