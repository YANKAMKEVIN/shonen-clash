# Mannequin procédural (`ShonenClash.Game.Visual`)

Personnage humanoïde articulé de style anime, entièrement construit par code (primitives + maillages générés), animé par poses.
Le gameplay ne parle qu'à l'interface `IFighterAnimator` : un vrai rig (Mixamo, VRoid...) pourra la remplacer plus tard
sans toucher au noyau ni au contrôleur.

## Vue d'ensemble

| Fichier | Rôle |
|---|---|
| `IFighterAnimator.cs` | `IFighterAnimator`, `AnimatorInput` (struct d'entrée, `Variant` compris), `MannequinAction` (enum des actions visuelles) |
| `MannequinRig.cs` | Hiérarchie de pivots, matériaux, API (pose, flash, traînée, expressions, mains, smear, formes du héros) |
| `MannequinRig.Parts.cs` | Pièces : bassin, abdomen, buste + cou, tête, visage, bras, poings / mains ouvertes, jambes, pieds, tenues |
| `MannequinRig.Hair.cs` | Coiffures en mèches (calotte + mèches effilées et courbées, une table de 13 nombres par mèche) |
| `MannequinFace.cs` | Forme analytique de la tête + construction des 7 expressions (traits plats projetés sur la peau) |
| `MannequinLook.cs` | Silhouette : taille, carrure, bras, coiffure, couleurs, accessoires (flags), marques du visage, archétype, émissivité |
| `CharacterLook.cs` | Préréglages par id (`kevin`, `goku`, `vegeta`, `naruto`, `gaara`, `ichigo`, `byakuya`, `luffy`, `zoro`, `gardien_noyau`, `ombre_noyau`) + `HeroForms` |
| `Pose.cs`, `PoseClip.cs` | `Pose` (16 rotations + décalage du bassin, cinématique et IK des jambes), `PoseClip` (clés + slerp + easing, overshoot) |
| `PoseLibrary.cs` | Toutes les poses et tous les clips (écrits en degrés), intros par archétype, deux victoires |
| `MannequinAnimator.cs` | Implémente `IFighterAnimator` : transitions 60–120 ms, locomotion 4 directions, couches additives, pieds plantés, smear, visage, mains |
| `MannequinActionMapper.cs` | `FighterView` + combo/phase → `AnimatorInput`. **Le fichier que l'orchestrateur étend** pour les nouveaux états |
| `MannequinPreview.cs` | Démo : enchaîne toutes les actions sur la ligne des 11 personnages ; pas figés et trio de visages pour les captures |
| `MannequinMeshBuilder.cs` | Boîtes, ellipsoïdes, capsules, membres effilés, cônes, tores, mèches, polygones plats, fondus en sous-maillages par matériau |

Repère : le personnage regarde **+Z**, son haut est **+Y**, sa droite est **+X**. Le pivot du rig est **au sol, entre les pieds** :
poser le rig sous un `GameObject` dont l'origine est au sol (c'est le cas de `FighterController`).

## Silhouette

- Proportions anime (`MannequinProportions`) : bassin à 55 % de la taille (jambes longues), épaules larges (deltoïdes marqués),
  hanches étroites, tête d'environ 1/7 de la taille, cou fin.
- Torse en deux pièces : **buste** (lathe en V, pectoraux, trapèzes, cou) sur le pivot `Torso`, **abdomen** (taille marquée) sur une pièce
  enfant du bassin qui suit la moitié de la rotation du torse (`MannequinRig.Abdomen`) : le buste se plie et se tord en douceur.
- Membres effilés (`AddLimb` : galbe du biceps, de l'avant-bras, de la cuisse, du mollet), sphères de coude et de genou (pas de trou au pli).
- Mains : **poing** (dos de la main, rouleau des doigts repliés, pouce en travers) et **main ouverte** (paume, doigts serrés, pouce écarté),
  deux maillages par main échangés sans allocation (`SetHandShape`). La main droite reste fermée quand elle tient une lame.
- Pieds orientés : tige + bout arrondi + semelle ; bottes (tige montante), sandales (semelle, lanières, orteils).
- Tête : crâne + mâchoire qui avance (menton pointu), oreilles, petit nez ; cheveux en mèches par personnage ; les boss ont un crâne nu
  avec un cristal flottant (`Crystal`) ou une couronne d'éclats (`CrystalCrown`) émissifs.

### Visage et expressions

Le visage est un Renderer à part (`Face`, enfant de la tête) qui porte 7 maillages préconstruits, un par `MannequinExpression` :
`Neutral`, `Focus` (attaque : paupières mi-closes, sourcils en V, dents serrées), `Shout` (frappe lourde, technique, ultime),
`Pain` (coup reçu : yeux en chevrons), `KO` (yeux fermés), `Smile` (victoire, provocation), `Blink`.
Yeux en amande : blanc + iris (couleur `look.Eyes`) + pupille + reflet + trait de cils ; sourcils (cheveux assombris) ; bouche.
Marques optionnelles (`MannequinFaceMark`) : moustaches de joues, cernes, cicatrice. Tout est en polygones plats dont les sommets sont
projetés sur la surface analytique de la tête (`MannequinFace.SurfaceZ`), 1 à 5 mm devant la peau, sans texture ni contour.
`rig.SetExpression(e)` change l'expression ; l'animateur le fait seul (et cligne des yeux au repos) tant que `AutoFace` est vrai.

### Coiffures

| Style | Personnages | Forme |
|---|---|---|
| `Swept` | kevin | pointes rabattues vers l'arrière, frange asymétrique sur un œil, pattes |
| `Wild` | goku | grandes pointes rayonnantes, trois mèches de front |
| `Flame` | vegeta | flamme de pointes dressées, front dégagé (pointe en V) |
| `Spiky` | naruto | pointes moyennes tout autour + mèches de front (sous le bandeau) |
| `Shaggy` | ichigo | hérissé mi-long, inégal, mèches pointues |
| `Long` | byakuya | nappes lisses dans le dos, mèches latérales, mèche entre les yeux (+ barrettes) |
| `Messy` | luffy (sous le chapeau), gaara | court en bataille, petites mèches qui retombent |
| `Crop` | zoro | très court, quelques épis |
| `None` | boss | crâne nu + cristal |

Chaque mèche : 13 nombres en rayons de tête (racine sur la calotte, direction de pousse, courbure, longueur, largeur, épaisseur, bout).
Pour une nouvelle coiffure : ajouter une valeur à `HairStyle` (à la fin), deux tables (pointes, mèches de front) et un `case` dans `BuildHair`.

### Tenues (accessoires)

`Trim` (col + ceinture à boucle), `Sash` (ceinture nouée à pans), `Wristbands`, `Gloves` (+ revers), `Headband` (plaque + nœud),
`Scarf` (tour de cou + deux pans), `OpenVest`, `Jacket` (empiècement d'épaules, col montant, fermeture), `Armor` (plastron + épaulettes),
`ShortCape`, `LongCoat` (pans des côtés et du dos), `WidePants` (hakama), `Shorts`, `Boots`, `Sandals`, `Armband`, `HairClips`,
`StrawHat`, `BladeBack`, `BladeHand`, `TripleBlades`, `GourdBack`, `Crystal`, `CrystalCrown`. Couleurs : celles de `CharacterLook`.

## Instancier un mannequin

```csharp
MannequinLook look = CharacterLook.ForId("goku");              // ou ForId(id, couleurDeRepli) pour un id inconnu
MannequinRig rig = MannequinRig.Create(transform, look, baseMaterial);   // baseMaterial : URP Lit ou gabarit toon (peut être null)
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

- `HitImpulse` ne doit valoir > 0 que pendant **une frame** (c'est un déclencheur, pas un niveau) : il lance la secousse, le flash et le coup du lapin.
- `ActionProgress` est fourni par le mapper pour les coups ; il vaut `-1` pour tout le reste, et l'animateur utilise alors son horloge interne.
- Le rig a son propre `Transform` racine : le `CharacterController` (capsule de gameplay) ne bouge pas, seule la hiérarchie du rig s'anime.
- Hauteur du mannequin : `look.Height` (1,6 – 2,0 m). Le `CharacterController` de P0 mesure 2 m ; ne pas le changer, seul le visuel varie.

## Actions

`MannequinActionMapper.ActionFor` couvre les états du noyau (neutre, dash, garde, coups légers, lourd, techniques, ultime, garde brisée,
projection, K.O., substitution). Sans état noyau, le contrôleur force : `GetUp`, `Victory`, et les nouvelles actions :

| Action | Clip | Variante (`input.Variant`) |
|---|---|---|
| `Intro` | pose d'entrée par archétype : **Rapide** garde basse mobile (rebond en boucle), **Lourd** bras croisés, **Zoneur** main tendue paume ouverte, **Technique** sceau des mains, **Polyvalent** poing dans la paume | 0 = archétype du look (`look.Archetype`), sinon 1 + `Archetype` |
| `Taunt` | provocation : bras tendu paume vers le haut, deux appels du poignet, poing sur la hanche, sourire | — |
| `Victory` | **1** poing levé (l'autre poing sur la hanche), **2** bras croisés, menton levé | 0 = par défaut du look (Lourd et Zoneur croisent les bras) |
| `KO` | en deux temps : les genoux plient (à genoux, buste affaissé), un arrêt, puis chute face contre terre, tête sur le côté, petit rebond | — |

Pour forcer une intro : `input.Action = MannequinAction.Intro; input.ActionProgress = -1f;` pendant ~1,5 s avant le combat.

## Animation

- **Frappes** (startup 0 → 0,35, active 0,35 → 0,55, recovery 0,55 → 1) : anticipation (armé, poids en arrière) → frappe (`Ease.Snap`)
  → **dépassement** (hanches, épaule et bassin vont un peu plus loin) → retour → récupération. Les hanches pivotent avec le coup ; le pied
  avant glisse un peu en avant sur les directs, le pied arrière pivote.
- **Pieds plantés** : les poses au sol sont écrites avec `Planted(...)` / `PlantFeet(...)` (IK à deux os, `Pose.SolveLeg`) : le bassin avance,
  plonge ou tourne sans que les pieds glissent. Pendant le jeu, l'animateur replante les pieds sous les couches additives (respiration,
  balancement du poids, secousse) : en idle, les pieds ne bougent pas d'un millimètre, les genoux absorbent.
- **Garde** : avant-bras verticaux devant le visage (positions ajustées numériquement), poids sur la jambe arrière.
- **Course** penchée (24°), rebond avec phase de vol ; **dash** très penché, bras rejetés en arrière, traînée qui s'allonge et s'élargit.
- **Coup reçu** : buste renversé + **coup du lapin** (ressort amorti sur la tête et le cou, avec un petit rebond).
- **Smear** : pendant la fenêtre active, l'avant-bras qui frappe (ou le tibia du coup de pied) s'allonge de ~28 % en s'affinant
  (`MannequinRig.SetSmear`, échelle du pivot ; le poing s'allonge avec lui). Le contour toon suit le maillage étiré.
- **Expressions** et **mains** : choisies par l'animateur selon l'action et sa progression (`MannequinAnimator.ExpressionFor`) ;
  `AutoFace`, `AutoHands`, `ExpressionOverride` pour les désactiver ou les imposer.

## Ajouter une pose ou un clip

Tout est dans `PoseLibrary.cs`. Les angles sont en degrés, les poses se lisent à voix haute :

```csharp
var p = Fight("MaPose", 20f);                 // garde de combat de base (pieds plantés), buste tourné de 20°
p.Arm(false, up: 98f, az: 30f, twist: 0f, elbow: 3f);   // bras gauche tendu devant
p.Arm(true,  45f, -25f, 0f, 115f);            // bras droit en garde
Twist(p, 12f, 8f, 10f);                       // bassin, buste (yaw) et inclinaison du buste
Planted(p, 0f, -0.05f, 0.03f);                // bassin (x, y, z en fraction de la taille), pieds replantés sur la garde, enregistre
```

- `Arm(right, up, az, twist, elbow, wrist)` : `up` 0 = bras pendu, 90 = horizontal, 180 = vers le haut ; `az` 0 = devant, +90 = vers l'extérieur,
  −90 = en travers du corps, 180 = derrière. **Si le buste tourne de Ty degrés, viser droit devant demande `az = +Ty` au bras gauche et `-Ty` au bras droit.**
  `wrist` > 0 relève la main vers le dos de la main, < 0 la plie vers la paume.
- Pieds au sol : `Planted(p, px, py, pz, lx, lz, lyaw, rx, rz, ryaw)` (cibles des chevilles en fraction de la taille) ou `Stand(...)`.
  Une jambe en l'air : `LegAz(...)` + `PlantOne(p, false, x, z, yaw)` pour l'autre. Jambes libres (chutes, saut) : `Leg` / `LegAz` puis `Fin(p)`
  (`GroundFit` : le point le plus bas touche le sol).
- `Joint(joint, pitch, yaw, roll)` : pitch + = vers l'avant, yaw + = vers la droite, roll + = vers la gauche. `Pelvis` à −90 couche le corps sur le dos,
  à +90 face contre terre.
- `Over(strike, nom, yaw, pitch, avance)` : pose de dépassement d'une frappe.
- Un clip : `Clip("Nom", dureeSecondes, boucle, MannequinAction.X).Key(0f, pose).Key(0.4f, autre, Ease.Snap)...` ; les clés sont triées par temps normalisé 0–1.
  `Ease` s'applique au segment qui **arrive** sur la clé ; `Ease.BackOut` dépasse la clé d'environ 8 % puis y revient.
- Une nouvelle action : ajouter une valeur à `MannequinAction` (à la fin, pour ne pas décaler les indices), créer son clip, l'étendre dans le mapper.

Vérifier une pose sans lancer Unity : la cinématique (`GroundFit`, `SolveLeg`, positions des chevilles / genoux) et la construction du visage sont
du C# pur ; un petit harnais (stubs de `Vector3` / `Quaternion` / `Mesh`) compilé avec le dotnet embarqué d'Unity a servi à vérifier les pieds au sol
dans tous les clips, l'IK, l'orientation des triangles du visage, des mèches et des membres, et à ajuster les mains (garde, bras croisés, sceau...).

## Aperçu (`MannequinPreview`, mode `-shonen-preview`)

- La séquence commence par `Intro` (chaque perso joue l'intro de son archétype : les 5 poses sont visibles sur la ligne),
  puis toutes les actions, la provocation, les deux victoires et le K.O.
- `HoldStep(libellé)` fige la ligne sur un pas (captures déterministes) ; `HoldStep(null)` reprend la séquence.
- `SpawnFaces(material, position)` crée un trio de têtes (`kevin`, `naruto`, `gaara` par défaut), `SetExpression(e)` impose l'expression,
  `FrameFaces(camera)` cadre les trois visages de face.
- `PreviewRunner` ajoute, après les arènes et les gros plans : la ligne figée sur l'intro, la garde, un direct (smear), le coup lourd,
  la provocation, les deux victoires et le K.O. (arène du pont, de jour), le héros en intro, puis une capture par expression du trio de visages.

## Performance mobile

- **≤ 24 Renderers** par mannequin : 16 segments (abdomen compris) + visage + traînée = **18** (19 avec la lame de forme libérée du héros).
  Cheveux et accessoires sont fondus dans le Renderer du segment qui les porte (sous-maillages par matériau : 13 matériaux par rig, un par rôle de couleur).
- Visage et mains : maillages préconstruits échangés (`MeshFilter.sharedMesh`) avec des sous-maillages fixes : pas d'allocation, pas de changement de matériaux.
- Aucune allocation par frame : poses en tableaux, quaternions par valeur, IK sans allocation, pas de `Find`, pas de LINQ. Tout se construit à `Create` / au premier accès à `PoseLibrary`.
- Les Renderers n'utilisent ni light probes, ni reflection probes, ni motion vectors ; la traînée, le visage et la lame ne projettent pas d'ombre.
- Les traits du visage n'ont pas de contour (matériaux `Eyes`, `Sclera`, `Brow`, `Mouth`) ; les cheveux ont un contour radial (facettes plates sans fente).
- L'étirement de frappe ne touche l'échelle des pivots que quand il change.
- Les matériaux et maillages du rig sont détruits avec lui (`OnDestroy`). `SetFlash` ne touche aux matériaux que pendant un flash.

## Remplacer par un rig Mixamo (ou VRoid) plus tard

1. Importer le modèle en Humanoid, créer un `AnimatorController` avec un état par `MannequinAction` (ou un arbre de mélange pour la locomotion :
   paramètres `Forward` / `Right`).
2. Écrire `MixamoFighterAnimator : MonoBehaviour, IFighterAnimator` : `Apply` copie `input.LocalForward`, `input.LocalRight` dans l'Animator,
   déclenche l'état correspondant à `input.Action` (`CrossFade` de 0,06 – 0,12 s, comme ici) et lit `input.ActionProgress`
   (`Animator.Play(state, layer, normalizedTime)`) pour caler les coups sur la fenêtre active.
3. Garder `MannequinActionMapper` tel quel : c'est lui qui relie le noyau à `AnimatorInput`, quel que soit l'animateur.
4. Remplacer la ligne `MannequinAnimator.Attach(rig)` par l'animateur du nouveau rig. Le `FighterController` ne change pas : il ne connaît que `IFighterAnimator`.
5. Les couches additives (respiration, balancement, lean, secousse, coup du lapin) et l'IK des pieds sont dans `MannequinAnimator` ; les reprendre
   en `LateUpdate` sur les os du nouveau rig si on les veut.

## Limites connues

- Combat au sol uniquement : `Grounded = false` replie simplement les jambes (réservé à un éventuel combat aérien).
- Cheveux, écharpe, cape et pans de manteau sont rigides (pas de physique) ; les pans de manteau peuvent traverser une jambe sur un coup de pied haut.
- Les mains n'ont qu'un axe de poignet : le sceau et la paume tendue sont des approximations lisibles, pas des mains détaillées.
- Les poses et la géométrie ont été validées numériquement (pieds au sol, IK, mains devant le visage, triangles bien orientés) mais l'aspect final
  (taille des yeux, longueur des mèches, épaisseur des tenues) se règle sur les captures de `MannequinPreview` : tables de `MannequinRig.Hair.cs`,
  constantes en tête de `MannequinFace.cs`, mesures de `MannequinRig.Parts.cs`.
