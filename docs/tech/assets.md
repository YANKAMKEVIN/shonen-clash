# Assets tiers

| Dossier | Source | Licence / conditions | Contenu |
|---|---|---|---|
| `Assets/ShonenClash/Characters/Import/YBot/` | Mixamo (Adobe), exporté le 2 novembre 2026 depuis le compte de Kevin, format « FBX for Unity », 30 fps | Conditions d'utilisation Mixamo (usage dans des projets, y compris commerciaux ; pas de redistribution des fichiers bruts). Projet perso non distribué. | `YBot_TPose.fbx` (personnage avec maillage, pose en T) + 13 animations sans maillage : Idle (Fighting Idle, boxe), Walk (Walking, sur place), Run (Running, sur place), Punch1 (Jab Cross), Punch2 (Hook Punch), Kick (Roundhouse Kick), Heavy (Elbow Punch), Block (Body Block), Hit (Head Hit), Knockdown (Knocked Down To Stomach), GetUp (Getting Up From Back), Victory (Victory, boxe), Death (Dying) |
| `Assets/ShonenClash/Resources/Fonts/` | Police Bangers (Vernon Adams, The Bangers Project Authors), fichier `Bangers-Regular.ttf` du dépôt google/fonts, ajoutée le 20 novembre 2026 | SIL Open Font License 1.1 (texte joint : `Bangers-OFL.txt`) ; usage et redistribution libres avec la licence, pas de vente de la police seule | Police d'affichage des titres, bandeaux, rangs et chiffres du chrono (`MenuShell.DisplayFont`, `UiKit.Display`, `HudKit.Display`) ; les textes courants gardent la police intégrée ; sans le fichier, repli automatique sur celle-ci |
| `Assets/ShonenClash/Resources/Fonts/` | Police Reggae One (Fontworks Inc.), fichier `ReggaeOne-Regular.ttf` du dépôt google/fonts réduit au sous-ensemble latin (fontTools, 103 Ko), ajoutée le 4 décembre 2026 | SIL Open Font License 1.1 (texte joint : `ReggaeOne-OFL.txt`) ; usage et redistribution libres avec la licence, pas de vente de la police seule | Police de titre de l'identité « planche de manga » (`MenuShell.DisplayFont`) ; Bangers reste livrée (citée par les crédits du noyau) mais n'est plus affichée |

Méthode d'export (sans téléchargement navigateur, qui ne fonctionne pas dans le navigateur intégré) : une fois connecté
sur mixamo.com, appels à l'API du site depuis la page (`/api/v1/products` pour chercher, `/api/v1/products/<id>?character_id=`
pour le `gms_hash`, `POST /api/v1/animations/export`, puis `/api/v1/characters/<id>/monitor` jusqu'à `completed`), et
`curl` de l'URL signée (valable 5 minutes) vers le projet. Voir la session du 2 novembre 2026.

À remplacer plus tard par les personnages VRoid de Kevin ; les animations Mixamo se retargettent sur tout rig humanoïde.

## Intégration dans le jeu

- **Import** : `Assets/ShonenClash/Editor/CharacterImportSettings.cs` (`AssetPostprocessor`, version 2) règle tout FBX sous
  `Assets/ShonenClash/Characters/` : Humanoid, avatar créé depuis `<Nom>_TPose.fbx` et copié par les `<Nom>@<Clip>.fbx`, matériaux non
  importés, échelle 1, compression optimale, clip nommé d'après le `@`, boucle pour Idle / Walk / Run, racine cuite (tout sur place).
  Incrémenter `Version` après toute modification des règles pour forcer le réimport.
- **Ressources** : `BuildScript.Setup` (et chaque import de FBX de personnage) génère `Assets/ShonenClash/Resources/Characters/kevin/`
  `Model.prefab` + `ClipSet.asset` (`MixamoClipSet`). Ajouter un modèle = un dossier `Characters/Import/<Nom>/` (même nommage) + une
  ligne dans `CharacterModels.All` (`Editor/CharacterModels.cs`, C# pur lu par `CharacterImportSettings.Models` :
  `("<Nom>", "<Nom>", new[] { "<id>" })`). `CharacterModelsTests` (dotnet, hors Unity) vérifie que chaque id du roster a
  une ligne et que les fichiers de chaque ligne existent.
- **Runtime** : `CharacterVisualFactory` charge `Resources/Characters/<id>/ClipSet` ; sans lui, le mannequin procédural. Lecture par
  Playables, table actions → clips et repères des coups : `Assets/ShonenClash/Game/Visual/README.md`, section « Modèles Mixamo ».
- **Repères mesurés** par cinématique directe des courbes FBX (distance poing / coude / pied → bassin, avancée vers +Z, en temps
  normalisé) : Punch1 jab tendu 0,20 (82 cm, z +66), direct tendu 0,335 (77 cm, z +68), garde 0,51 ; Punch2 armé jusqu'à 0,36–0,40,
  crochet au plus loin 0,49 (84 cm) ; Heavy coude armé 0,20, au plus loin 0,37 (z +49) avec une fente de 68 cm du bassin vers l'avant ;
  Kick immobile jusqu'à 0,19, pied au plus loin 0,37–0,43 (90 cm, à hauteur de tête) ; Hit tête rejetée 0,21 ; Knockdown sur le ventre
  0,69 ; GetUp allongé jusqu'à 0,32, debout à 0,70 ; Death au sol à 0,64 ; Block bras au plus haut 0,31–0,43. Tous les coups partent
  vers +Z ; le bassin tourne pendant le geste (jusqu'à 110° sur le coup de pied) mais revient à son lacet et à sa position de départ
  en fin de clip (racine cuite, pas de dérive). Script d'analyse : hors dépôt (parseur FBX binaire en Python, session du 2 novembre 2026).
  Durées : Idle 3,3 s, Walk 1,03, Run 0,63, Punch1 1,97, Punch2 2,17, Kick 2,5, Heavy 1,73, Block 3,43, Hit 1,43, Knockdown 2,8,
  GetUp 8,33, Victory 4,5, Death 4,4.
- **Clips ajoutés** : GetUpStomach (8,6 s ; allongé jusqu'à 0,12, appui des mains 0,14–0,23, à genoux 0,40, debout 0,54–0,70)
  remplace GetUp après le Knockdown ; Dodge (2,23 s ; esquive basse 0–0,30, pas de retrait 0,40–0,75, bassin -35 cm) sert aux dashs
  latéraux et arrière ; Taunt (1,63 s ; retour en garde à 0,98). Le Knockdown d'origine recule le bassin de 1,7 m et le tourne de 95° :
  depuis la version 2 de l'import, ses XZ et lacet (et les XZ de Dodge) ne sont plus cuits, la chute se fait au pied de la capsule et
  GetUpStomach repart du même endroit.
- **Modèles du roster** (T-pose seule, clips du Y Bot partagés) : goku Remy (remplacé par un VRoid le 3 nov.), vegeta Vanguard, naruto Ninja, gaara Yaku, ichigo
  Paladin, byakuya Kachujin, luffy Brute (hache masquée), zoro Castle Guard 01, gardien_noyau Exo Gray, ombre_noyau Nightshade.
  Tailles d'origine très variables (Remy est exporté environ deux fois trop grand) : normalisées à l'exécution (1,8 m, Luffy × 1,1,
  boss × 1,2). Couleurs : `MixamoPalettes` (look de `CharacterLook`), voir le README des visuels.
- **Poids** : les exports Mixamo incorporent des textures (4 à 26 par modèle) que le projet n'utilise pas (`materialImportMode = None`,
  `ExtractTextures` jamais appelé). `tools/fbx-strip-embedded.py` vide ces blobs (`Video/Content`) dans le FBX binaire sans rien
  changer d'autre (aller-retour vérifié octet pour octet avec `--check`) : 220 Mo → 32 Mo pour les 27 fichiers, `.meta` et GUID
  conservés, réimport Unity identique. À lancer sur chaque nouvel export : `python3 -I tools/fbx-strip-embedded.py --in-place <fbx>`.
  Historique git réécrit le 2 nov. 2026 (`git filter-repo --blob-callback` appliquant le même outil à chaque blob FBX,
  force push validé par Kevin) : pack de 210 Mo à 22 Mo, arbre de HEAD identique. Sauvegarde d'avant purge :
  `~/dev/shonen-clash-pre-purge.bundle` (220 Mo, hors dépôt, à supprimer quand on n'en veut plus).

## Modèles VRoid (VRM → FBX texturé)

Chaîne prête depuis le 2 nov. 2026, vérifiée avec le modèle d'essai **Seed-san** (VirtualCast, VRM Public License 1.0,
`samples/Seed-san` du dépôt `vrm-c/vrm-specification`) sous l'id `vroid_seed`. Les personnages de Kevin dessinés dans
VRoid Studio suivront le même chemin.

1. **Conversion** (Blender 5.2 + extension officielle « VRM format », `blender -b --command extension install vrm --enable`) :
   `blender -b --python tools/vrm-to-fbx.py -- <perso.vrm> Assets/ShonenClash/Characters/Import/VRoid/<nom> <nom>`
   → `<nom>_TPose.fbx`, les textures de couleur de base en PNG, et `<nom>_materials.json` (correspondance humanoïde du VRM,
   un bloc par matériau : texture, couleur, mode alpha, double face). Les normales, masques et ombrages MToon ne sont pas copiés.
2. **Déclaration** : une ligne `("VRoid/<nom>", "<nom>", new[] { "<id>" })` dans `CharacterModels.All`. Pour un perso du
   roster, la ligne existe déjà (modèle Mixamo actuel, qui sert de repli) : il suffit de préfixer son dossier,
   `("vegeta", "vegeta", …)` → `("VRoid/vegeta", "vegeta", …)`. Lancer `dotnet test` : `CharacterModelsTests` échoue si
   le T-pose, le JSON, une texture ou un os humanoïde obligatoire manque.
3. **Import** (`Setup`) : avatar humanoïde construit d'après la correspondance du JSON (les os VRoid/Blender n'ont pas les noms
   qu'Unity devine), matériaux FBX importés pour leurs noms puis remplacés par des toon texturés
   (`Resources/Characters/<id>/Materials/*.mat`, shader `ShonenClash/Toon` avec `_Cutoff` pour les mèches et cils, `_Cull` double
   face), textures limitées à 1024 px. `ClipSet.Textured = true` : à l'exécution `MixamoRig` copie ces matériaux (contour, flash de
   coup), sans palette ni tête posée ; les 16 clips du Y Bot sont retargetés comme pour Mixamo.
4. **Essai sans toucher au roster** : `-shonen-model kevin=vroid_seed` (preview, autotest, jeu) ou `model:kevin=vroid_seed` dans
   `autotest.txt` sur Android. Un vrai personnage prendra directement son id de roster dans `Models`.

**Héros Kevin Hoshino** (2 nov. 2026) : créé dans VRoid Studio 2.16 (installé dans /Applications, piloté par Claude, projet
`~/Documents/kevin_hoshino.vroid`, export `~/dev/shonen-clash-vrm/kevin_hoshino.vrm`, VRM 1.0, 6 matériaux, atlas 2048). Direction de
Kevin : style ninja à la Darui (peau foncée, carrure, haut gris clair à col montant et poignets sombres, pantalon tactique noir,
bottes) avec des cheveux blancs hérissés façon Ichigo et des iris violets (couleur du Noyau). Importé sous `Import/VRoid/kevin/`,
id de roster `kevin` (le Y Bot ne sert plus qu'aux clips partagés).

**Goku** (3 nov. 2026) : d'abord modélisé par Claude dans VRoid Studio (projet `~/Documents/goku.vroid`, VRM gardé dans
`~/dev/shonen-clash-vrm/goku_claude_vroid.vrm`), mais Kevin l'a trouvé trop peu ressemblant (pas de pointes, visage générique).
Remplacé le même jour par le **VRM « Goku [dragon ball] » d'Aluria Casoru sur VRoid Hub**
(https://hub.vroid.com/en/characters/4878225170159878895/models/8251722306431448087, téléchargé par Kevin depuis son compte
pixiv ; conditions d'utilisation du modèle : avatar, violence, usage commercial, redistribution et modifications autorisés,
**attribution requise** : « Aluria Casoru » ; d'après les commentaires c'est une extraction de Dragon Ball Xenoverse, ce qui
reste cohérent avec le statut de fan game privé). Fichier `~/dev/shonen-clash-vrm/goku_aluria.vrm` (2,6 Mo, VRM 0.0 exporté
par UniVRM 0.51, 19 k triangles, 21 matériaux, 54 os humanoïdes, T-pose, 2,04 m ramenés à 1,8 m à l'exécution, pas
d'expressions ni de spring bones). Deux règles génériques ajoutées à `tools/vrm-to-fbx.py` pour ce genre de modèle : les
faces des matériaux à alpha 0 sont supprimées (ici les cheveux, sourcils et yeux Super Saiyan cachés, 1 440 faces) et un
facteur de couleur gris identique sur tous les matériaux (ici 0,61) est remis à blanc, sinon le toon du jeu rend le modèle
sombre. Importé sous `Import/VRoid/goku/` (18 textures), id `goku`.

### Personnages restants (état au 21 nov. 2026)

Ordre de recherche décidé le 3 nov. : d'abord un VRM sur VRoid Hub (même style que Kevin et Goku, chaîne directe), sinon un
FBX rigé Sketchfab. Aucun fichier n'est téléchargé par les agents : c'est Kevin qui récupère les modèles depuis ses comptes
(VRoid Hub / pixiv, Sketchfab) ou les dessine dans VRoid Studio. Chaque personnage garde son modèle Mixamo hybride tant que
sa ligne de `CharacterModels.All` n'est pas basculée.

| Id | Perso | Modèle actuel (repli) | Pistes VRoid Hub | Pistes Sketchfab (CC Attribution déclarée, souvent des extractions de jeux) |
|---|---|---|---|---|
| `vegeta` | Vegeta | Mixamo Vanguard | à chercher | « DBFZ_Vegeta_Broly_Movie » (20062020year, 37 k faces) |
| `naruto` | Naruto | Mixamo Ninja | modèles téléchargeables repérés, à passer en revue | « Naruto & Sasuke Low Poly + Rig + Texture » (ronildo.facanha, 12 k) ; « Naruto Rigged » (rithul.kamesh, 18 k) |
| `gaara` | Gaara | Mixamo Yaku | à chercher | Kacilo (8,5 k) |
| `ichigo` | Ichigo | Mixamo Paladin | modèles téléchargeables repérés, à passer en revue | « Shinigami Adventures » (20062020year, 13 k) ; witsanusuperball (5,5 k) |
| `byakuya` | Byakuya | Mixamo Kachujin | à chercher | « Byakuya Kuchiki (General) » (Cyrone, 4,6 k) |
| `luffy` | Luffy | Mixamo Brute (hache masquée) | à chercher | nitwit.friends (12,5 k) ; zourte2486 (13,5 k) |
| `zoro` | Zoro | Mixamo Castle Guard 01 | à chercher | Cyrone (8,7 k, ou post-timeskip 21 k) |
| `gardien_noyau` | Gardien du Noyau (boss) | Mixamo Exo Gray | personnage original : pas de modèle de fan, à dessiner dans VRoid Studio | — |
| `ombre_noyau` | Ombre du Noyau (boss) | Mixamo Nightshade | personnage original : pas de modèle de fan, à dessiner dans VRoid Studio | — |

The Models Resource est derrière une vérification anti-bot (non consulté). Noter pour chaque modèle retenu l'auteur et ses
conditions (attribution) dans ce fichier, comme pour Goku.

**Limite de la chaîne pour un FBX Sketchfab** : `tools/vrm-to-fbx.py` n'ouvre que des VRM (`import_scene.vrm`). Un FBX rigé
posé hors de `Import/VRoid/` passe par l'import Mixamo (matériaux non importés, palette de couleurs au lieu des textures) ;
posé sous `Import/VRoid/`, il lui faut un `<nom>_materials.json` (textures, et os humanoïdes, sinon Unity devine la
correspondance d'après les noms d'os). Le plus simple : dans Blender, importer le FBX, l'exporter en VRM avec l'extension
« VRM format » (assignation des os humanoïdes dans son panneau), puis suivre la chaîne VRoid ci-dessus. Pas encore essayé.

Astuces VRoid Studio (pilotage par Claude) : les champs hex se vident avec Fin + Retour arrière, les décimaux prennent la virgule,
le pinceau ne peint qu'à partir du deuxième mouvement après l'appui (commencer dans la zone de dessin par deux micro-déplacements),
largeur max 295 ≈ 60 px à l'écran, les bandes se posent tous les 50 px ; « Save as new item » à la fermeture de l'éditeur de texture.

Limites connues : pas d'expressions (blend shapes non importés, visage fixe), matériaux BLEND rendus en découpe nette, pas de
spring bones (cheveux rigides).
