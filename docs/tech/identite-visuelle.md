# Identité visuelle : « planche de manga »

Refonte du 4 décembre 2026 (branche `claude/identite-*`). Toute l'interface (écran titre, menus, fenêtres, HUD) se lit
comme une page de manga imprimée : cases cernées d'encre, trames de points, onomatopées géantes, noir et blanc avec **une
couleur par combattant**. Le code de l'identité est rassemblé dans `Assets/ShonenClash/Game/Theme/`.

## Les cinq choix

| Choix | Décision | Où |
|---|---|---|
| Matière | Papier blanc, encre noire, trames de points (aplats de gris interdits hors trames) ; rouge et jaune réservés aux actions et aux deux combattants | `MangaPalette`, `MangaTheme` (sprites générés : cases, bulles d'onomatopée, trames, traits de concentration) |
| Lettrage | **Reggae One** (Fontworks, SIL OFL 1.1), sous-ensemble latin embarqué avec sa licence, accents français vérifiés par test | `Resources/Fonts/ReggaeOne-Regular.ttf`, `MenuShell.DisplayFont` |
| Forme des boutons | Case de manga : bord d'encre épais, ombre franche décalée, légère inclinaison stable (−1,2°, 0° ou +1,2° selon le nom) ; boutons de combat en bulles d'onomatopée | `UiKit.Button`, `HudKit.Button`, `TouchControls` |
| Vocabulaire | Verbe principal « COMBATTRE ! » (jamais « Jouer ») lettré comme une onomatopée, avec « DOKA » ; libellés en capitales | `MangaVocabulary` |
| Mouvement au repos | Les traits de concentration frémissent (trois tirages alternés à 8 images/s, comme une planche animée image par image) et les « GO » tremblent | `MangaIdleMotion` |

## Palette

| Rôle | Couleur | Texte posé dessus |
|---|---|---|
| Papier | `#FFFFFF` | encre (18,9:1) |
| Encre | `#111111` | papier |
| Rouge (action, combattant de gauche) | `#F23D3D` | encre ; le rouge sur papier n'est permis qu'en lettrage de 48 px et plus (3,8:1) |
| Jaune (sélection, combattant de droite) | `#FFD400` | encre |

Les écrans d'origine passent des couleurs quelconques ; `MangaPalette.RoleOf` les ramène à un rôle (rouges et oranges =
action, jaunes et verts = sélection, très sombres = encre, le reste = papier). L'histoire et le PvP local gardent leurs
textes clairs sur une « page noire » (convention des pages de chapitre de manga). Les tests
`tests/ShonenClash.Tests/Theme/` vérifient la palette exacte, les contrastes WCAG (4,5:1 pour tout texte courant), le
vocabulaire, les glyphes réellement présents dans la police et l'encrage du portrait.

## Portrait du héros

L'écran titre montre Kevin Hoshino encré à partir de son modèle 3D : rendu une fois par session dans une texture sur fond
vert, puis encré sur le processeur (`MangaInker` : contour, encre des ombres, trames des demi-teintes, papier des lumières),
puis cadré sur sa silhouette (`MangaInker.OpaqueBounds`). Coût : environ une image au lancement du menu, rien ensuite.

## Captures

`~/dev/_identites/shonen-clash-avant-apres.png` (avant en haut, après en bas). Galerie complète :
`"Shonen Clash" -shonen-ui-gallery <dossier>` (outil `UiGalleryRunner`, 9 écrans).
