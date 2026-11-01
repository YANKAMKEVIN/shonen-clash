# Mannequin procédural (`ShonenClash.Game.Visual`)

Personnage humanoïde articulé, entièrement construit par code (primitives + maillages générés), animé par poses.
Le gameplay ne parle qu'à l'interface `IFighterAnimator` : un vrai rig (Mixamo, VRoid...) pourra la remplacer plus tard
sans toucher au noyau ni au contrôleur.

## Vue d'ensemble

| Fichier | Rôle |
|---|---|
| `IFighterAnimator.cs` | `IFighterAnimator`, `AnimatorInput` (struct d'entrée), `MannequinAction` (enum des actions visuelles) |
| `MannequinRig.cs` | Hiérarchie de pivots + 1 Renderer par segment (15) + traînée de dash = **16 Renderers**, sans collider |
| `MannequinLook.cs` | Paramètres de silhouette : taille, carrure, bras, cheveux, couleurs, accessoires (flags), émissivité |
| `CharacterLook.cs` | Préréglages par id (`kevin`, `goku`, `vegeta`, `naruto`, `gaara`, `ichigo`, `byakuya`, `luffy`, `zoro`, `gardien_noyau`, `ombre_noyau`) |
| `Pose.cs`, `PoseClip.cs` | `Pose` (16 rotations + décalage du bassin), `PoseClip` (clés + slerp + easing) |
| `PoseLibrary.cs` | Toutes les poses et tous les clips (écrits en degrés) |
| `MannequinAnimator.cs` | Implémente `IFighterAnimator` : transition 60–120 ms, locomotion 4 directions, couches additives |
| `MannequinActionMapper.cs` | `FighterView` + combo/phase → `AnimatorInput`. **Le fichier que l'orchestrateur étend** pour les nouveaux états |
| `MannequinPreview.cs` | Démo : enchaîne toutes les actions sur la ligne des 11 personnages (capture d'écran d'autotest) |
| `MannequinMeshBuilder.cs` | Boîtes, ellipsoïdes, capsules, cônes, tores fondus en un maillage à sous-maillages par matériau |

Repère : le personnage regarde **+Z**, son haut est **+Y**, sa droite est **+X**. Le pivot du rig est **au sol, entre les pieds** :
poser le rig sous un `GameObject` dont l'origine est au sol (c'est le cas de `FighterController`).

## Instancier un mannequin

```csharp
MannequinLook look = CharacterLook.ForId("goku");              // ou ForId(id, couleurDeRepli) pour un id inconnu
MannequinRig rig = MannequinRig.Create(transform, look, baseMaterial);   // baseMaterial : URP Lit (peut être null)
MannequinAnimator anim = MannequinAnimator.Attach(rig);        // ajoute le composant sur le même GameObject
```

Chaque frame :

```csharp
var m = Model;                                                  // FighterModel
MannequinActionMapper.PhaseOf(m.StateTime, m.CurrentStep, out var phase, out var phaseProgress);
AnimatorInput input = MannequinActionMapper.FromView(m.View, m.ComboIndex, phase, phaseProgress);

// Vitesse locale (m/s) : avant = dans la direction du regard, droite = Facing.Right.
input.LocalForward = Planar.Dot(m.Velocity, m.Facing);
input.LocalRight   = Planar.Dot(m.Velocity, m.Facing.Right);
input.Grounded     = true;
// Au tick où un coup est reçu (OnHitReceived) : input.HitImpulse = 1f; input.HitWasBlocked = outcome == HitOutcome.Blocked;

anim.Apply(in input, Time.deltaTime);                           // IFighterAnimator.Apply
```

Points d'attention pour `FighterController` :

- Désactiver `Body`, `Visor`, `Fist`, `Shield` : le mannequin les remplace. Le flash de coup est géré par l'animateur
  (`HitImpulse > 0` → flash blanc, cyan si `HitWasBlocked`) ; supprimer `_bodyMat` / `_flashLeft` et la bascule du `Dead`.
- `HitImpulse` ne doit valoir > 0 que pendant **une frame** (c'est un déclencheur, pas un niveau).
- `ActionProgress` est fourni par le mapper pour les coups ; il vaut `-1` pour tout le reste, et l'animateur utilise alors son horloge interne.
- Le rig a son propre `Transform` racine : le `CharacterController` (capsule de gameplay) ne bouge pas, seule la hiérarchie du rig s'anime.
- Hauteur du mannequin : `look.Height` (1,6 – 2,0 m). Le `CharacterController` de P0 mesure 2 m ; ne pas le changer, seul le visuel varie.

## Mapper les états du noyau

`MannequinActionMapper.ActionFor(FighterState, comboIndex)` couvre aujourd'hui `Neutral`, `Dash`, `Attack` (combo 0/1/2+ → `Light1/2/3`),
`Guard`, `Hitstun`, `Dead`. Quand les nouveaux états arrivent (Technique, Ultimate, GuardBroken, Knockdown...), ajouter des `case` :

```csharp
case FighterState.GuardBroken: return MannequinAction.GuardBroken;
case FighterState.Knockdown:   return MannequinAction.Knockdown;
case FighterState.GetUp:       return MannequinAction.GetUp;
case FighterState.Technique:   return projectile ? MannequinAction.TechProjectile : zone ? MannequinAction.TechZone : MannequinAction.TechRush;
case FighterState.UltimateCharge:  return MannequinAction.UltimateCharge;
case FighterState.UltimateRelease: return MannequinAction.UltimateRelease;
```

`Idle` signifie « neutre » : l'animateur choisit seul entre idle, marche (4 directions) et course d'après `LocalForward` / `LocalRight`
(`WalkStartSpeed`, `WalkFullSpeed`, `RunStartSpeed`, `RunFullSpeed` sont réglables sur le composant).

Progression des coups : les clips d'attaque sont écrits sur des repères fixes (startup 0 → 0,35 ; active 0,35 → 0,55 ; recovery 0,55 → 1).
`AttackProgress(phase, phaseProgress)` fait la conversion, quelles que soient les durées réelles du coup : la frappe tombe toujours dans la fenêtre active.
Pour une technique ou un ultime qui a ses propres phases, fournir `ActionProgress` sur les mêmes repères, ou le laisser à `-1` (horloge interne).

## Ajouter une pose ou un clip

Tout est dans `PoseLibrary.cs`. Les angles sont en degrés, les poses se lisent à voix haute :

```csharp
var p = Fight("MaPose", 20f);                 // garde de combat de base, buste tourné de 20°
p.Arm(false, up: 98f, az: 30f, twist: 0f, elbow: 3f);   // bras gauche tendu devant
p.Arm(true,  45f, -25f, 0f, 115f);            // bras droit en garde
p.Leg(false, fwd: 36f, side: 6f, knee: 42f);  // jambe gauche en avant, cheville auto
p.Joint(MannequinJoint.Torso, pitch: 10f);    // penche le buste vers l'avant
Fin(p);                                       // pose le corps sur le sol, plante les pieds, enregistre la pose
```

- `Arm(right, up, az, twist, elbow, wrist)` : `up` 0 = bras pendu, 90 = horizontal, 180 = vers le haut ; `az` 0 = devant, +90 = vers l'extérieur,
  −90 = en travers du corps, 180 = derrière. **Si le buste tourne de Ty degrés, viser droit devant demande `az = +Ty` au bras gauche et `-Ty` au bras droit.**
- `Leg(right, fwd, side, knee)` pour la marche et les gardes ; `LegAz(right, up, az, knee)` pour les coups de pied (coordonnées sphériques).
- `Joint(joint, pitch, yaw, roll)` : pitch + = vers l'avant, yaw + = vers la droite, roll + = vers la gauche. `Pelvis` à −90 couche le corps sur le dos.
- `Fin(p)` appelle `GroundFit` : cinématique directe des jambes et du corps, le bassin est abaissé pour que le point le plus bas touche le sol,
  puis le pied resté juste au-dessus est ramené au sol (genou déplié). Pour un cycle de marche, utiliser `GroundFit(false)` (le pied levé fait partie du cycle).
- Un clip : `Clip("Nom", dureeSecondes, boucle, MannequinAction.X).Key(0f, pose).Key(0.4f, autre, Ease.Snap)...` ; les clés sont triées par temps normalisé 0–1.
  `Ease` s'applique au segment qui **arrive** sur la clé. L'association action → clip se fait par le 3ᵉ argument de `Clip`.
- Une nouvelle action : ajouter une valeur à `MannequinAction` (à la fin, pour ne pas décaler les indices), créer son clip, l'étendre dans le mapper.

Vérifier une pose sans lancer Unity : le calcul de cinématique directe de `Pose.GroundFit` est pur C#, il se teste avec un petit harnais
(les types `Vector3`/`Quaternion` d'Unity sont réimplémentés dans un fichier de stub).

## Performance mobile

- **≤ 20 Renderers** par mannequin (16 en pratique) ; les cheveux et accessoires sont fondus dans le Renderer du segment qui les porte
  (sous-maillages par matériau : 10 matériaux instanciés par rig au maximum, un par rôle de couleur).
- Aucune allocation par frame : poses en tableaux, quaternions par valeur, pas de `Find`, pas de LINQ. Tout se construit à `Create` / au premier accès à `PoseLibrary`.
- Les Renderers n'utilisent ni light probes, ni reflection probes, ni motion vectors ; la traînée de dash ne projette pas d'ombre.
- Les matériaux et maillages du rig sont détruits avec lui (`OnDestroy`).
- `SetFlash` ne touche aux matériaux que pendant un flash.

## Remplacer par un rig Mixamo (ou VRoid) plus tard

1. Importer le modèle en Humanoid, créer un `AnimatorController` avec un état par `MannequinAction` (ou un arbre de mélange pour la locomotion :
   paramètres `Forward` / `Right`).
2. Écrire `MixamoFighterAnimator : MonoBehaviour, IFighterAnimator` : `Apply` copie `input.LocalForward`, `input.LocalRight` dans l'Animator,
   déclenche l'état correspondant à `input.Action` (`CrossFade` de 0,06 – 0,12 s, comme ici) et lit `input.ActionProgress`
   (`Animator.Play(state, layer, normalizedTime)`) pour caler les coups sur la fenêtre active.
3. Garder `MannequinActionMapper` tel quel : c'est lui qui relie le noyau à `AnimatorInput`, quel que soit l'animateur.
4. Remplacer la ligne `MannequinAnimator.Attach(rig)` par l'animateur du nouveau rig. Le `FighterController` ne change pas : il ne connaît que `IFighterAnimator`.
5. Les couches additives (respiration, lean, secousse) sont dans `MannequinAnimator.ApplyAdditive` ; les reprendre en `LateUpdate` sur les os du nouveau rig si on les veut.

## Limites connues

- Combat au sol uniquement : `Grounded = false` replie simplement les jambes (réservé à un éventuel combat aérien).
- Les cheveux et accessoires sont rigides (pas de physique) ; l'écharpe et la cape ne flottent pas.
- Les poses ont été validées numériquement (cinématique directe : mains devant le visage, pieds au sol, coups qui portent vers l'avant) mais pas encore à l'écran :
  les premières captures via `MannequinPreview` serviront à ajuster les angles dans `PoseLibrary.cs`.
