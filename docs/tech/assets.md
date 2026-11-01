# Assets tiers

| Dossier | Source | Licence / conditions | Contenu |
|---|---|---|---|
| `Assets/ShonenClash/Characters/Import/YBot/` | Mixamo (Adobe), exporté le 2 novembre 2026 depuis le compte de Kevin, format « FBX for Unity », 30 fps | Conditions d'utilisation Mixamo (usage dans des projets, y compris commerciaux ; pas de redistribution des fichiers bruts). Projet perso non distribué. | `YBot_TPose.fbx` (personnage avec maillage, pose en T) + 13 animations sans maillage : Idle (Fighting Idle, boxe), Walk (Walking, sur place), Run (Running, sur place), Punch1 (Jab Cross), Punch2 (Hook Punch), Kick (Roundhouse Kick), Heavy (Elbow Punch), Block (Body Block), Hit (Head Hit), Knockdown (Knocked Down To Stomach), GetUp (Getting Up From Back), Victory (Victory, boxe), Death (Dying) |

Méthode d'export (sans téléchargement navigateur, qui ne fonctionne pas dans le navigateur intégré) : une fois connecté
sur mixamo.com, appels à l'API du site depuis la page (`/api/v1/products` pour chercher, `/api/v1/products/<id>?character_id=`
pour le `gms_hash`, `POST /api/v1/animations/export`, puis `/api/v1/characters/<id>/monitor` jusqu'à `completed`), et
`curl` de l'URL signée (valable 5 minutes) vers le projet. Voir la session du 2 novembre 2026.

À remplacer plus tard par les personnages VRoid de Kevin ; les animations Mixamo se retargettent sur tout rig humanoïde.
