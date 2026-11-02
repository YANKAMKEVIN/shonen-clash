# Mannequin procédural (`ShonenClash.Game.Visual`)

Personnage humanoïde articulé de style anime, entièrement construit par code (primitives + maillages générés), animé par poses.
Le gameplay ne parle qu'à l'interface `IFighterAnimator` : les personnages qui ont un modèle Mixamo (le héros `kevin` pour
l'instant) sont rendus par `MixamoRig` + `MixamoAnimator` derrière la même interface, les autres restent en mannequin
(section [Modèles Mixamo](#modèles-mixamo)).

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
| `MixamoVisualFactory.cs` | `CharacterVisualFactory.Create` : modèle Mixamo si `Resources/Characters/<id>/ClipSet` existe, sinon mannequin ; `MixamoTint` (teintes par id) |
| `MixamoClipSet.cs` | `MixamoClip` (13 clips) + `MixamoClipSet` (ScriptableObject : prefab du modèle, avatar, un clip par `MixamoClip`) |
| `MixamoClipMap.cs` | Table actions → clips : `MixamoClipTiming` (Start / Contact / End, mode de lecture, durée, transition) |
| `MixamoRig.cs` | Modèle instancié sous le nœud `Mannequin` : os résolus, matériaux toon, flash, contour, lame de forme libérée |
| `MixamoAnimator.cs` | Implémente `IFighterAnimator` avec les Playables (graphe manuel, mélangeur à 2 entrées), additifs post-évaluation |
| `MixamoPreview.cs` | Aperçu Mixamo pour les captures (`Shots`, `Hold`, gros plan, place au bout de la ligne) |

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

## Modèles Mixamo

### Chaîne complète

1. **Import** (`Editor/CharacterImportSettings.cs`, `AssetPostprocessor` versionné) : tout FBX sous `Assets/ShonenClash/Characters/`.
   T-pose (`<Nom>_TPose.fbx`) en Humanoid avec avatar créé depuis le modèle ; animations (`<Nom>@<Clip>.fbx`) en Humanoid avec l'avatar
   du T-pose copié (`sourceAvatar`), un clip nommé d'après la partie après le `@`, boucle pour Idle / Walk / Run, racine cuite dans la
   pose (rotation, hauteur, XZ, d'après l'original : tout joue sur place). Matériaux non importés, ni caméras ni lumières, échelle 1.
2. **Ressources** : `CharacterImportSettings.BuildCharacterResources()` (appelé par `BuildScript.Setup`, après chaque import de FBX de
   personnage, et par le menu *Shonen Clash › Personnages : regénérer les ressources Mixamo*) écrit, pour chaque id de
   `CharacterImportSettings.Models`, `Assets/ShonenClash/Resources/Characters/<id>/Model.prefab` et `ClipSet.asset`. Un modèle par
   personnage du roster : kevin (Y Bot), goku (Remy), vegeta (Vanguard), naruto (Ninja), gaara (Yaku), ichigo (Paladin), byakuya
   (Kachujin), luffy (Brute), zoro (Castle Guard 01), gardien_noyau (Exo Gray), ombre_noyau (Nightshade). Un dossier sans clip `@`
   prend les clips humanoïdes du Y Bot (retarget par l'avatar).
3. **Runtime** : `FighterController.Init` appelle `CharacterVisualFactory.Create(transform, id, look, baseMaterial, out animator, …)`.
   `Resources.Load<MixamoClipSet>("Characters/<id>/ClipSet")` ; absent → Y Bot teinté si `MixamoAnimator.UseForAll` (vrai par
   défaut : ids hors roster, tests), mannequin procédural sinon.
4. **Hiérarchie** : `Fighter / Mannequin (MixamoRig, MixamoAnimator) / Model (Animator, squelette mixamorig, SkinnedMeshRenderer…)`.
   Le nœud `Mannequin` est celui que le contrôleur décale pendant le hit-stop ; `Model` porte l'échelle de normalisation et est tourné
   (lacet) par l'animateur pour les pas latéraux et l'esquive.
5. **Taille** : hauteur mesurée sur les bornes des maillages en pose de liaison, `Model` mis à l'échelle pour 1,8 m (Luffy × 1,1, boss
   × 1,2) ; `MixamoRig.Height` = cette cible (aura, poitrine, cadrage). La portée des coups reste celle du noyau.

### Lecture (Playables)

`PlayableGraph` en mise à jour manuelle, `AnimationMixerPlayable` à 2 entrées (courante qui monte, précédente qui descend),
deux `AnimationClipPlayable` par clip (un par entrée : on peut fondre Punch1 vers Punch1, jab → direct). Chaque frame, l'animateur fixe le
temps de chaque clip puis appelle `Evaluate(0)` ; `FighterController` passe `dt × FeelDirector.VisualScale` et n'appelle pas `Apply`
pendant un gel : hit-stop et ralenti de K.O. sont donc respectés. Après l'évaluation, couches additives sur les os (lean, secousse et
coup du lapin sur coup reçu, tremblement de charge et d'armé du coup lourd, vacillement de garde brisée) et flash de `_BaseColor`.

- **Progression** (coups, techniques : `ActionProgress ≥ 0`) : startup 0 → 0,35 = clip `Start → Contact`, fenêtre active 0,35 → 0,55 =
  `Contact` → 12 % de la suite (membre tendu pendant que le coup peut toucher), recovery 0,55 → 1 = jusqu'à `End`.
- **Horloge** (réactions, ultime, K.O.) : `Start → End` joué en `Seconds`, puis figé sur `End`. **Figé** : pose fixe à `Contact`.
- **Locomotion** : repos / marche / course selon la vitesse lissée (hystérésis 0,35 / 0,2 et 3,2 / 2,6 m/s), cadence = vitesse / vitesse de
  référence (1,5 et 4,6 m/s), marche arrière = clip à l'envers, déplacement latéral = corps tourné jusqu'à 45° vers le mouvement.

### Table actions → clips

Repères en temps normalisé du clip, mesurés par cinématique directe sur les courbes des FBX : Contact = extension maximale (distance poing / coude / pied → bassin, avancée vers +Z), Start = fin de la mise en garde, End = retour en garde.

| Action | Clip | Mode | Start / Contact / End | Durée / vitesse | Fondu |
|---|---|---|---|---|---|
| Idle, Walk, Run | Idle / Walk / Run | locomotion | — | cadence selon la vitesse | 120 ms (100 ms entre allures) |
| Intro | Idle | boucle | — | × 1 | 120 ms |
| Dash vers l'avant (≤ 60° du regard) | Run | boucle | — | × 1,6, lean 15° | 80 ms |
| Dash latéral / arrière (et substitution) | Dodge | horloge | 0,40 / 0,55 / 0,75 (pas de retrait) | 0,26 s, dos tourné vers le déplacement (60° au plus) | 80 ms |
| Guard | Block | figé | 0,37 (bras au plus haut) | — | 90 ms |
| GuardBroken | Hit | horloge | 0,02 / 0,21 / 0,40 | 0,45 s puis figé + vacillement | 80 ms |
| Light1 (jab) | Punch1 | progression | 0,10 / 0,20 / 0,29 | — | 80 ms |
| Light2 (direct) | Punch1 | progression | 0,22 / 0,335 / 0,47 | — | 80 ms |
| Light3 (crochet) | Punch2 | progression | 0,36 / 0,49 / 0,78 | — | 80 ms |
| Heavy (coude) | Heavy | progression | 0,20 / 0,37 / 0,80 | tremblement pendant l'armé | 80 ms |
| TechProjectile | Punch2 | progression | 0,36 / 0,49 / 0,78 | — | 80 ms |
| TechZone | Heavy | progression | 0,20 / 0,37 / 0,80 | — | 80 ms |
| TechRush | Kick | progression | 0,20 / 0,39 / 0,80 | — | 80 ms |
| Hit | Hit | horloge | 0,02 / 0,21 / 0,55 | 0,42 s (relancé à chaque coup) | 80 ms |
| Knockdown | Knockdown | horloge | 0,10 / 0,69 / 0,80 | 0,85 s puis au sol, sur place (XZ et lacet non cuits) | 80 ms |
| GetUp | GetUpStomach | horloge | 0,28 / 0,55 / 0,70 | 0,7 s (relevée depuis le ventre) | 150 ms |
| UltimateCharge | Block | figé | 0,37 | + tremblement | 120 ms |
| UltimateRelease | Heavy | horloge | 0,20 / 0,37 / 0,80 | 0,9 s | 80 ms |
| KO | Death | horloge | 0,05 / 0,60 / 0,66 | 1,6 s puis au sol | 90 ms |
| Victory | Victory | boucle | — | × 1 | 120 ms |
| Taunt | Taunt | horloge | 0 / 0,45 / 0,98 | vitesse naturelle puis garde | 120 ms |

Sans progression (ex. une technique forcée par une cinématique), une action « progression » se rabat sur l'horloge (durée de la colonne).
Clips ajoutés absents d'un ancien `ClipSet` : ancien mappage (`MixamoClipMap.Fallback` : GetUp depuis le dos à 0,37 → 0,70 en 200 ms,
Dash = course accélérée partout, Taunt = première moitié de Victory). Tout autre clip manquant est remplacé par Idle.

### Apparence et formes du héros

- Les matériaux des FBX ne sont pas importés : un matériau toon par rôle utilisé (`MixamoRig.Part`, contour 0,018, rim léger),
  couleurs de `MixamoPalettes` d'après `CharacterLook`. Rôle d'un maillage d'après son nom : `Hair`/`Lash`/`Moustache` → cheveux,
  `Eye`/`Teeth` → yeux (sans contour), `Shoe`/`Boot` → chaussures, `Bottom`/`Pant` → bas, `Top`/`Shirt` → tenue, `Body` → peau si le
  modèle a des vêtements séparés (sinon tenue), `Joint`/`Visor`/`Earring` → accent ; 2e matériau d'un maillage → accent
  (rôles imposés pour gaara : peau puis tenue ; luffy : peau puis yeux). Armes (`Axe`, `Weapon`) masquées (hache du Brute).
- Tenue = couleur principale du look (éclaircie si trop sombre), accent = couleur d'énergie du perso en émissif ; modèle à un seul
  matériau (Ninja, Castle Guard, Nightshade…) = une seule teinte. `kevin` : surface gris bleuté du Y Bot, articulations violettes.
  Boss monochromes émissifs comme leurs mannequins (tenue partout, lueur et rim de la couleur d'accent, yeux lumineux).
- Flash de coup : `_BaseColor` de tous les matériaux vers blanc (cyan si bloqué), 0,14 s, comme le mannequin.
- Forme libérée : contour épaissi, lame émissive tenue dans le poing droit (`MixamoRig.EnsureReleaseBlade`, préparée à la construction) ;
  forme finale : articulations violet clair plus lumineuses. `FighterController.HandPosition` suit l'os de la main droite.

### Hybride : tête, coiffure, visage et accessoires du mannequin

Les modèles Mixamo n'ont ni visage ni coiffure lisibles (et la moitié n'a qu'un matériau) : avec `MixamoRig.HybridParts` (vrai par
défaut), `MixamoRig` crée un **kit** (`MannequinRig.CreateKit`, `MixamoMannequinKit.cs`) : un `MannequinRig` partiel, sans corps ni
membres, dont les pivots sont accrochés aux os humanoïdes en pose de liaison (repère du modèle, échelle compensée en mètres) :

| Pivot du kit | Os | Contenu | Échelle |
|---|---|---|---|
| `KitHead` | `Head` (avancé de 70 % du décalage avant de `HeadTop_End`) | crâne anime (peau, oreilles, nez), mèches de la coiffure du look, bandeau (Naruto), chapeau de paille (Luffy), barrettes (Byakuya), gemme + cristal flottant / couronne (boss), visage plat à 7 expressions | rayon = (Head → HeadTop_End) / 2,06 × 1,1 |
| `KitTorso` | `UpperChest` (origine à l'os `Spine`) | col (liseré), écharpe (Kevin, Byakuya), cape courte (boss), grande lame dans le dos (Ichigo), gourde (Gaara) | torse du mannequin calé sur Spine → Neck, carrure sur l'écart des épaules |
| `KitPelvis` | `Hips` | ceinture (liseré), ceinture nouée (Goku), trois lames à la hanche (Zoro), fourreau à la hanche (Byakuya, dont la lame est en main sur le mannequin), pans de manteau (Kevin, Gaara) | hauteur et écart des hanches |

- L'os `Head` du modèle est réduit à 0,78 : la tête d'origine reste à l'intérieur du crâne posé. Les maillages de cheveux, yeux et
  cils d'origine (Remy, Brute, Exo Gray) sont masqués.
- Coques de buste du mannequin non posées (gilet ouvert, armure, veste) : le modèle porte ses vêtements.
- Modèle à une seule teinte (un rôle, un matériau : Vanguard, Ninja, Yaku, Paladin, Kachujin, Castle Guard, Nightshade…) : col et
  ceinture ajoutés d'office, accent émissif à la couleur d'énergie.
- Expressions : `MixamoAnimator` applique les règles du mannequin (`MannequinAnimator.ExpressionFor` + clignement) au visage posé ;
  `ExpressionOverride` pour l'aperçu. Flash de coup et contour épaissi de la forme libérée s'appliquent aussi au kit.
- Budget : 4 Renderers ajoutés au plus (tête, visage, buste, bassin), sous-maillages par matériau ; rien n'est construit en combat.

### Performance

Y Bot ≈ 55 k triangles en 2 SkinnedMeshRenderer (surface, articulations) : 4 draw calls contour compris (contre ~40 pour un
mannequin). Les autres modèles : 5 k (Castle Guard) à 35 k triangles (Remy, 7 maillages), 1 à 9 SkinnedMeshRenderer, au plus 7
matériaux (un par rôle) : ~2 à 14 draw calls. Ombre projetée par la tenue et la peau seulement ; pas de motion vectors ni de probes,
`updateWhenOffscreen` coupé. Graphe, playables et matériaux construits une fois ; aucun `Find`, aucune allocation par frame.

### Aperçu

`MixamoPreview.SpawnRosterRow(lineup, material)` place les 11 modèles Mixamo en rangée derrière la ligne de `MannequinPreview`
(chacun derrière son mannequin, décalé d'une demi-place) ; `FrameLineupWithRow(cam, lineup)` cadre les deux rangées. `PreviewRunner`
capture ensuite un gros plan en repos par modèle (`NN-mixamo-modele-<id>.png`, modèle avancé devant la ligne) pour vérifier échelle et
teintes (et les têtes posées). En fin de séquence, `SpawnFaceTrio` (kevin, naruto, gaara) + `FrameFaces` : une capture par
expression des visages posés (`NN-visages-mixamo-<expression>.png`). Pour le héros : `Hold(action, progression)` + `FrameCloseUp(cam)` pour chaque entrée de `MixamoPreview.Shots` (repos, jab / direct / crochet à 40 %, coup de pied à 45 %, coude, garde, coup reçu, au sol, victoire).
Le gros plan trois-quarts est pris de face : un coup tendu vers +Z (vers la caméra) y paraît replié. Pour juger le timing,
**bande de timing** (`PreviewRunner`, captures `NN-mixamo-timing-<coup>-<p>.png`) : `TimingActions` (jab, direct, crochet, coude,
coup de pied), héros avancé devant la ligne, `FrameProfile(cam, côtéDuMembre)` puis `SetProgress(p)` pour p = 0,1 → 0,9.
Attendu : membre tendu à 0,4–0,5.

### Limites connues

- La relevée depuis le ventre est jouée environ 6 fois plus vite que l'original (4,1 s de clip en 0,7 s, minuteur du contrôleur).
- Pas de clip de pas chassé ni de marche arrière dédiée : corps tourné vers le déplacement, marche à l'envers.
- Mains non animées (pas de sceaux ni de mains ouvertes).
- Kit hybride : placement mesuré en pose de liaison, à vérifier sur les gros plans (tête trop avancée ou trop haute : réglages
  `MixamoRig.KitHeadForward`, `KitHeadScale`, `ModelHeadShrink` ; accessoires de buste qui flottent ou traversent le torse : ils
  suivent les proportions du mannequin, calées sur le cou, les épaules et les hanches du modèle). Un casque d'origine volumineux
  (Paladin) peut dépasser du crâne posé.
- Les rôles par sous-maillage suivent l'ordre des matériaux du FBX, perdu à l'import (matériaux non importés) : à vérifier sur
  les gros plans (gaara, luffy, byakuya) et à corriger dans `MixamoPalettes.SubmeshRolesFor`.

## Limites connues

- Combat au sol uniquement : `Grounded = false` replie simplement les jambes (réservé à un éventuel combat aérien).
- Cheveux, écharpe, cape et pans de manteau sont rigides (pas de physique) ; les pans de manteau peuvent traverser une jambe sur un coup de pied haut.
- Les mains n'ont qu'un axe de poignet : le sceau et la paume tendue sont des approximations lisibles, pas des mains détaillées.
- Les poses et la géométrie ont été validées numériquement (pieds au sol, IK, mains devant le visage, triangles bien orientés) mais l'aspect final
  (taille des yeux, longueur des mèches, épaisseur des tenues) se règle sur les captures de `MannequinPreview` : tables de `MannequinRig.Hair.cs`,
  constantes en tête de `MannequinFace.cs`, mesures de `MannequinRig.Parts.cs`.
