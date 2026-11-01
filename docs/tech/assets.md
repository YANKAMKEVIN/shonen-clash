# Assets tiers

| Dossier | Source | Licence / conditions | Contenu |
|---|---|---|---|
| `Assets/ShonenClash/Characters/Import/YBot/` | Mixamo (Adobe), exporté le 2 novembre 2026 depuis le compte de Kevin, format « FBX for Unity », 30 fps | Conditions d'utilisation Mixamo (usage dans des projets, y compris commerciaux ; pas de redistribution des fichiers bruts). Projet perso non distribué. | `YBot_TPose.fbx` (personnage avec maillage, pose en T) + 13 animations sans maillage : Idle (Fighting Idle, boxe), Walk (Walking, sur place), Run (Running, sur place), Punch1 (Jab Cross), Punch2 (Hook Punch), Kick (Roundhouse Kick), Heavy (Elbow Punch), Block (Body Block), Hit (Head Hit), Knockdown (Knocked Down To Stomach), GetUp (Getting Up From Back), Victory (Victory, boxe), Death (Dying) |

Méthode d'export (sans téléchargement navigateur, qui ne fonctionne pas dans le navigateur intégré) : une fois connecté
sur mixamo.com, appels à l'API du site depuis la page (`/api/v1/products` pour chercher, `/api/v1/products/<id>?character_id=`
pour le `gms_hash`, `POST /api/v1/animations/export`, puis `/api/v1/characters/<id>/monitor` jusqu'à `completed`), et
`curl` de l'URL signée (valable 5 minutes) vers le projet. Voir la session du 2 novembre 2026.

À remplacer plus tard par les personnages VRoid de Kevin ; les animations Mixamo se retargettent sur tout rig humanoïde.

## Intégration dans le jeu

- **Import** : `Assets/ShonenClash/Editor/CharacterImportSettings.cs` (`AssetPostprocessor`, version 1) règle tout FBX sous
  `Assets/ShonenClash/Characters/` : Humanoid, avatar créé depuis `<Nom>_TPose.fbx` et copié par les `<Nom>@<Clip>.fbx`, matériaux non
  importés, échelle 1, compression optimale, clip nommé d'après le `@`, boucle pour Idle / Walk / Run, racine cuite (tout sur place).
  Incrémenter `Version` après toute modification des règles pour forcer le réimport.
- **Ressources** : `BuildScript.Setup` (et chaque import de FBX de personnage) génère `Assets/ShonenClash/Resources/Characters/kevin/`
  `Model.prefab` + `ClipSet.asset` (`MixamoClipSet`). Ajouter un modèle = un dossier `Characters/Import/<Nom>/` (même nommage) + une
  ligne dans `CharacterImportSettings.Models` (`("<Nom>", "<Nom>", new[] { "<id>" })`).
- **Runtime** : `CharacterVisualFactory` charge `Resources/Characters/<id>/ClipSet` ; sans lui, le mannequin procédural. Lecture par
  Playables, table actions → clips et repères des coups : `Assets/ShonenClash/Game/Visual/README.md`, section « Modèles Mixamo ».
- **Repères mesurés** (angle du coude / du genou qui frappe dans les courbes FBX, en temps normalisé) : Punch1 jab tendu 0,20, direct
  tendu 0,34, garde 0,51 ; Punch2 crochet 0,43 ; Heavy coude 0,33 ; Kick genou tendu 0,39 ; Hit tête rejetée 0,21 ; Knockdown sur le
  ventre 0,69 ; GetUp allongé jusqu'à 0,32, debout à 0,70 ; Death au sol à 0,64 ; Block bras au plus haut 0,31–0,43.
  Durées : Idle 3,3 s, Walk 1,03, Run 0,63, Punch1 1,97, Punch2 2,17, Kick 2,5, Heavy 1,73, Block 3,43, Hit 1,43, Knockdown 2,8,
  GetUp 8,33, Victory 4,5, Death 4,4.
- **Défaut de la sélection** : Knockdown finit sur le ventre, GetUp part du dos (fondu de 200 ms en guise de roulade) ; à remplacer par
  « Getting Up From Stomach » si la capture choque.
