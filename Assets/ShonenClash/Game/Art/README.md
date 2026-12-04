# Art : shaders toon, auras, arènes et VFX d'impact

Tout est généré par code : aucun fichier de texture, aucun Shader Graph, aucun package. Les shaders sont des fichiers HLSL écrits à la main dans `Assets/ShonenClash/Shaders/` ; le C# est dans ce dossier (namespace `ShonenClash.Game.Art`).

Les shaders n'ont **pas pu être compilés** par l'agent qui les a écrits (Unity n'est jamais lancé). Les passes sont recopiées du schéma de `Lit.shader` d'URP 17 présent dans le projet (Library/PackageCache), mais la première ouverture dans l'éditeur doit être vérifiée : voir « Points à vérifier dans le log Unity ».

## Contenu

| Fichier | Rôle |
|---|---|
| `Shaders/Toon.shader` | `ShonenClash/Toon` : cel-shading, rim, émissif, ombres, contour |
| `Shaders/Aura.shader` | `ShonenClash/Aura` : aura additive à bruit défilant (aussi traînées et flashs) |
| `Shaders/EnergyBeam.shader` | `ShonenClash/EnergyBeam` : rayon d'énergie sur un tube |
| `Shaders/Sky.shader` | `ShonenClash/Sky` : ciel en dégradé pour le dôme d'arène |
| `ToonMaterials.cs` | Fabrique de matériaux avec repli sur URP Lit |
| `ArtMeshes.cs` | Cube, sphère, cône, cylindre, pyramide, cristal, quad, anneau, tube générés par code |
| `ProceduralTextures.cs` | Textures de sol tuilables (dalles, sable, herbe, pierre, planches, eau) |
| `ArenaTheme.cs` | Données des 5 arènes |
| `ArenaBuilder.cs` | `ArenaBuilder.Build(...)` et le composant `ArenaRoot` |
| `AuraFactory.cs` | Pose une aura autour d'un corps |
| `EnergyBeam.cs` | Rayon d'énergie réutilisable |
| `HitVfx.cs` | Flash, onde de choc, onomatopée, traînée de dash |
| `FeelVfx.cs` | Éclats, traits de vitesse, silhouette de substitution, anneau de charge d'ultime (voir « Ressenti ») |

## Shaders et paramètres

### `ShonenClash/Toon`
Éclairage de la lumière directionnelle principale uniquement (pas de lumières additionnelles). Compatible SRP Batcher.

| Propriété | Défaut | Effet |
|---|---|---|
| `_BaseMap` / `_BaseColor` | blanc | Texture et couleur de base |
| `_ShadowTint` | (0.55, 0.5, 0.72) | Teinte multipliée dans les zones d'ombre |
| `_Steps` | 3 | Paliers de la rampe : 2 ou 3 |
| `_EmissionColor` (HDR) | noir | Ajouté à la couleur finale (cristaux, anneau, flash des persos) |
| `_RimColor` (HDR) | blanc, alpha 0.45 | Rim light ; l'alpha règle la force (0 = aucun rim) |
| `_RimPower` | 3 | Plus haut = bande de rim plus fine |
| `_OutlineColor` | quasi noir | Couleur du contour |
| `_OutlineWidth` | 0.02 | Épaisseur du contour, stable à l'écran (0.02 ≈ 5 px sur 1080 px de haut). 0 = aucun |
| `_OutlineRadial` | 0 | Contour radial depuis le centre de l'objet : pour les cubes (sinon les arêtes vives se disjoignent) |
| `_Cull` | Back | Mettre Off pour une surface à deux faces |
| `_ReceiveShadowsOff` | 0 | Coche pour ne pas recevoir d'ombres |

Passes : `ForwardLit` (UniversalForward), `Outline` (SRPDefaultUnlit, `Cull Front`), `ShadowCaster`, `DepthOnly`, `DepthNormals`. Fallback `Hidden/InternalErrorShader`.

Le contour est une passe de plus par objet : `ToonMaterials.Toon(..., outline: 0)` la désactive (`SetShaderPassEnabled("SRPDefaultUnlit", false)`), ce qui économise un draw call. Sur de petites formes rondes (capsules, sphères, cônes), le contour est correct ; sur des cubes, mettre `_OutlineRadial` (le contour part du centre de l'objet) ou ne pas mettre de contour.

### `ShonenClash/Aura`
Transparent additif (`Blend SrcAlpha One`), `ZWrite Off`, file Transparent. Deux couches de bruit 3D procédural qui défilent en sens inverse, plus un fresnel pour les bords. Le bruit est calculé en coordonnées monde relatives à l'origine de l'objet : le motif suit l'objet, et l'échelle est en cellules par mètre.

| Propriété | Défaut | Effet |
|---|---|---|
| `_Color` (HDR) | jaune | Couleur d'énergie (alpha = opacité maximale) |
| `_Intensity` | 1.5 | Multiplicateur de luminosité |
| `_Speed` | 1.2 | Vitesse de défilement du bruit |
| `_Scale` | 3 | Cellules de bruit par mètre |
| `_FresnelPower` | 2 | Plus haut = aura concentrée sur les bords |
| `_Coverage` | 0.3 | Seuil du bruit : plus haut = flammes plus clairsemées |
| `_ScrollDir` | (0,1,0) | Direction du défilement en monde (aura qui monte) |
| `_Flat` | 0 | 1 = mode à plat : pas de fresnel, couleur de sommet appliquée (TrailRenderer) |
| `_Radial` | 0 | 1 = atténuation radiale d'après les UV (flash sur un quad) |

### `ShonenClash/EnergyBeam`
Le maillage attendu est un tube d'axe Z de 0 à 1, `UV.x` = tour, `UV.y` = position le long du rayon : `ArtMeshes.CreateTube`. La longueur monde vient de l'échelle Z de l'objet.

Propriétés : `_Color`, `_CoreColor`, `_Intensity`, `_Speed` (m/s), `_Scale`, `_CoreSharpness`, `_HeadSize`, `_HeadGlow`, `_TailFade`.

### `ShonenClash/Sky`
Dégradé `_TopColor` / `_HorizonColor` / `_BottomColor` selon la direction de vue, `_Exponent` pour la courbure. Le vertex shader colle le dôme au plan lointain : il passe toujours derrière la scène, quel que soit le `far` de la caméra.

## Créer les matériaux

Toujours par `ToonMaterials` (jamais `new Material(shader)` à la main) : si un shader manque, la méthode replie sur le matériau URP Lit et ne plante pas.

```csharp
ToonMaterials.DefaultFallbackLit = BaseMaterial;               // une fois, au démarrage

Material body  = ToonMaterials.Toon(new Color(0.2f, 0.5f, 1f)); // contour 0.02 par défaut
Material crys  = ToonMaterials.Toon(violet, emission: violet * 1.2f, outline: 0f);
Material aura  = ToonMaterials.Aura(energyColor, 1.6f);
Material flat  = ToonMaterials.AuraFlat(energyColor, 1.8f, radial: false);
Material beam  = ToonMaterials.Beam(energyColor, Color.white, 1.8f);
Material sky   = ToonMaterials.Sky(top, horizon, bottom);      // null si le shader manque

ToonMaterials.SetRim(body, Color.white, 0.45f, 3f);
ToonMaterials.SetSteps(body, 2);
ToonMaterials.SetOutline(body, 0.03f);                          // active/désactive aussi la passe
ToonMaterials.SetBaseMap(mat, texture, new Vector2(8, 8));
```

Chaque appel crée un nouveau `Material` : les garder et les détruire avec leur propriétaire (les helpers de ce dossier le font déjà). Pour un combattant, animer `_BaseColor` / `_EmissionColor` via `SetColor` avec les identifiants `ToonMaterials.BaseColorId` et `EmissionColorId` (le flash de coup de `FighterController` fonctionne tel quel avec `_BaseColor`).

## Anti-stripping (à faire par l'orchestrateur)

Le jeu construit tout par code et retrouve les shaders par `Shader.Find("ShonenClash/...")`. Un build ne conserve que les shaders **référencés par un asset inclus** ou listés dans **Always Included Shaders**. Rien dans la scène ne référence ces shaders : sans action, `Shader.Find` renverra `null` dans l'APK (le code replie alors sur URP Lit, sans plantage mais sans toon).

Marche à suivre, dans `Editor/BuildScript.cs`, avant `BuildPipeline.BuildPlayer` :

```csharp
static void EnsureAlwaysIncludedShaders()
{
    string[] names = { "ShonenClash/Toon", "ShonenClash/Aura", "ShonenClash/EnergyBeam", "ShonenClash/Sky" };
    var gs = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("ProjectSettings/GraphicsSettings.asset");
    var so = new SerializedObject(gs);
    SerializedProperty list = so.FindProperty("m_AlwaysIncludedShaders");
    foreach (string n in names)
    {
        Shader s = Shader.Find(n);
        if (s == null) { Debug.LogError("Shader introuvable : " + n); continue; }
        bool present = false;
        for (int i = 0; i < list.arraySize; i++)
            if (list.GetArrayElementAtIndex(i).objectReferenceValue == s) { present = true; break; }
        if (present) continue;
        list.arraySize++;
        list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = s;
    }
    so.ApplyModifiedProperties();
    AssetDatabase.SaveAssets();
}
```

Alternative équivalente : créer un matériau `.mat` par shader sous `Assets/ShonenClash/Resources/` (ou référencé par la scène `Arena`).

Remarques :
- Un shader « Always Included » compile toutes ses variantes `multi_compile` ; URP en retire déjà beaucoup d'après les réglages de l'asset de pipeline (ombres, soft shadows). Le coût de build est acceptable pour 4 shaders.
- `TextMesh` (onomatopées) utilise le matériau de la police intégrée `LegacyRuntime.ttf` (shader `GUI/Text Shader`). Si ce shader était absent du build, `HitVfx` désactive proprement les onomatopées (message d'avertissement) ; l'ajouter aux Always Included Shaders si besoin.

## `ArenaBuilder` : construire une arène

```csharp
ToonMaterials.DefaultFallbackLit = BaseMaterial;
ArenaTheme theme = ArenaTheme.ForId("cimes_ambre");      // noyau | cimes_ambre | val_lanternes | cite_cloches | archipel_marees
ArenaRoot arena = ArenaBuilder.Build(theme, ArenaHalfSize, BaseMaterial);
// ... plus tard : Destroy(arena.gameObject);
```

`Build` remplace entièrement `GameBootstrap.BuildArena()` : l'orchestrateur supprime l'ancien sol, l'anneau, les murets et le `Sun`, car `Build` crée :
- le sol (boîte avec `BoxCollider`, face haute en y = 0) texturé par code, et un sol extérieur (ou la mer animée sur le pont) ;
- les colliders invisibles de murs aux mêmes positions qu'en P0 (faces intérieures à ±`halfSize`, 4 m de haut) ;
- un liseré lumineux le long des murs et un anneau central de repère (couleur de l'anneau du thème, émissif qui pulse) ;
- les murs visibles du thème (`LowWall` pour Cité des Cloches, `Balustrade` pour le pont) ;
- le décor, **combiné en un maillage par matériau** (cristaux, mesas, arbres, pagodes, mât et voiles…), sans collider, placé à plus de 1,8 fois la demi-largeur du centre pour ne jamais gêner la caméra. Règle de lisibilité : rien de plus haut que 6 m à moins de 2 fois la demi-largeur (hors mât et pylônes fins) ; les dalles flottantes du Noyau ont été retirées pour cette raison ;
- le dôme de ciel (shader `Sky`), la lumière directionnelle `Sun` (ombres douces, orientée selon le thème), l'ambiance plate, le brouillard linéaire.

`ArenaRoot.ApplyToCamera(cam)` règle la caméra en couleur unie (horizon du thème), repli propre si le dôme manque ; `Build` l'applique déjà à `Camera.main` s'il existe. Comme `ArenaCamera.Create` est appelé après l'arène dans `GameBootstrap`, appeler `arena.ApplyToCamera(Camera.main)` après la création de la caméra.

Les ids de `ArenaTheme.Ids` suivent le contrat de `docs/tech/plan-p1-p4.md`. Chaque thème expose aussi `Energy`, la couleur d'énergie associée (violet noyau, jaune cimes_ambre, vert forêt, bleu Cité des Cloches, rouge-orange navire), utilisable pour teinter auras et rayons.

Budget (par thème, hors combattants et HUD) : de 8 à 16 renderers, soit 9 à 16 draw calls ; les passes de contour du décor arrondi (rochers, arbres) en ajoutent une par matériau concerné ; aucun caster d'ombre en dehors des combattants (le sol les reçoit) ; une seule lumière ; aucun post-process. Largement sous les 60 draw calls.

Pas de dépendance au hasard Unity : le décor est déterministe (`System.Random` seedé par `ArenaTheme.Seed`).

## `AuraFactory` et `EnergyBeam`

```csharp
// Aura autour d'un combattant (capsule de 2 m) :
Renderer aura = AuraFactory.Attach(fighter.transform, theme.Energy, 1.6f,
    new Vector3(0f, 1f, 0f), new Vector3(1.7f, 2.5f, 1.7f), BaseMaterial);
aura.gameObject.SetActive(false);     // activée pendant la charge / l'ultime

// Rayon (par ex. T1 de Sora) :
var beam = EnergyBeam.Create(energy, Color.white, 1.8f, BaseMaterial);
beam.Fire(origin, direction, length: 12f, radius: 0.6f, duration: 1.2f);
// pendant le tir : beam.SetPose(newOrigin, newDirection);  puis beam.Stop() pour couper
```

## `HitVfx` : effets d'impact

```csharp
var vfx = HitVfx.Create(BaseMaterial);          // une fois par combat (HitVfx.Instance ensuite)

vfx.Hit(hitPoint, energyColor, heavy: false);   // flash + onde ; heavy ajoute une onomatopée
vfx.Flash(hitPoint, Color.white, size: 1.6f);
vfx.Shockwave(groundPoint, energyColor, radius: 3f);
vfx.Onomatopoeia(hitPoint, OnomatopoeiaKind.Doom, energyColor, size: 1.2f);   // Bam, Krak, Doom

TrailRenderer trail = HitVfx.AttachDashTrail(fighter.gameObject, energyColor);
trail.emitting = true;                          // pendant le dash seulement
```

Pools fixes créés dans `Create` (6 flashs, 4 ondes, 3 TextMesh par mot) : aucune allocation pendant le jeu, aucune création de GameObject. Si le pool est plein, le plus ancien effet est recyclé. `HitVfx.UseUnscaledTime = true` laisse tourner les effets pendant un hit-stop. Les onomatopées sont des `TextMesh` (police intégrée, texte fixé par mot et préparé à l'avance) avec une ombre noire derrière ; elles se tournent vers la caméra.

## Ressenti du combat (hit-stop, caméra, bannières, VFX)

Couche purement visuelle : le noyau et la boucle de `MatchManager` ne sont pas modifiés. Réglages regroupés dans
`Combat/FeelSettings.cs` (champs statiques) ; `FeelSettings.Enabled = false` coupe tout (mesures stables), le mode endurance
(`-shonen-autotest-soak` ou session en cours) le coupe tout seul, et `GameSession.ReducedMotion` est lu par réflexion s'il existe
(garde hit-stop et flashs, retire secousses, ralenti, travellings, défilements, pulsations d'échelle).

| Élément | Où | Principe |
|---|---|---|
| Hit-stop 40–90 ms | `Combat/FeelDirector` + `FighterController.UpdateVisual` | Horloge visuelle `FeelDirector.VisualScale` (0 = gel). Le mannequin ne s'anime plus et reste sur place (décalage du nœud `Mannequin` sous le corps) pendant que la simulation continue ; rattrapage en ~0,1 s. La caméra rend la pose de la dernière frame non gelée |
| Ralenti de K.O. 0,3× / 0,8 s | idem | Même horloge à 0,3 ; `FeelVfx.EffectTimeScale` ralentit aussi `HitVfx` et `FeelVfx`. Jamais `Time.timeScale` (il ralentirait les ticks, et l'autotest le fixe à 3) |
| Secousse | `ArenaCamera.AddShake` | Trauma amorti, bruit de Perlin, appliqué à la caméra Unity dans `beginCameraRendering` puis annulé après le rendu (Cinemachine ne le voit pas) ; marche aussi pendant les plans d'ultime |
| Zoom de K.O., intro, victoire | `ArenaCamera.KoZoom / PlayIntro / PlayVictory` | Zoom = facteur de FOV au rendu ; intro = Bézier du trois-quarts adversaire au trois-quarts joueur pendant « PRÊT ? », coupe franche au début, retour amorti sur « COMBAT ! » ; victoire = orbite lente autour du vainqueur |
| Bannières | `HudController.ShowBanner / ShowUltimateBanner`, sprites `HudKit.CutBand`, `Stripes`, `SpeedLines` | Bandeau taillé 9-slice, bande d'accent, bandes diagonales qui défilent, « slam » 1,4 → 1 + flash + secousse pour COMBAT / K.O. / MANCHE / MORT SUBITE / PHASE ; ultime plein écran avec deux couches de traits de vitesse. Canvas imbriqués |
| Aura liée à l'énergie | `FighterController` | Éteinte sous 35 %, puis 0,22 → 0,8, pulsée au plein |
| Charge d'ultime | `FeelVfx.ChargeRing` + `FeelDirector` | Anneau pulsant au sol et secousse entretenue pendant le startup et le plan rapproché |
| Garde parfaite / brisée | `CombatEventRouter` | Éclat bleu + « PARÉ » + quelques éclats / gerbe d'éclats de verre (un seul maillage dynamique) |
| Substitution | idem | « POUF » + silhouette d'aura qui monte et s'estompe au point de départ |
| Projectiles | `ProjectileView` | Traînée (TrailRenderer en pool) aux couleurs du lanceur, éclair de départ, impact agrandi |
| Ruées | `FighterController` → `FeelVfx.EmitStreaks` | Traits de vitesse orientés vers la caméra (un seul maillage dynamique) pendant dash, ruée, substitution |
| Boutons | `Hud/TouchControls` | T1-T3 / ULTI pulsent (échelle + halo) quand ils deviennent disponibles ; halo ATK qui clignote pendant la fenêtre d'enchaînement (`FighterController.ComboChainOpen`). Libellé court + coût de la technique effective (`FighterController.GetTechnique` → `FighterModel.EffectiveTechnique`) : « Libérer » 45 → « Onde » 35 (bleu) en forme libérée, avec pulsation au changement |
| Buff d'aura (`souffle_aura`) | `FighterController` (état), `CombatEventRouter` (`BuffStarted`) | Aura or ↔ violet pulsée à 1,7 (l'aura d'énergie plafonne vers 1), particules montantes (`FeelVfx.EmitRising`, pool des traits de vitesse), fondu de 0,7 s à la fin ; au début : onde dorée, flash, `EnergyCharge`, « AURA DE KI » |
| Forme libérée (`resonance_liberee`) | idem (`FormReleased` / `FormEnded`) | Lame « Éclat » en main (Renderer séparé `MannequinRig.EnsureReleaseBlade`, préparé à la construction pour le héros, émissif bleu avec pic d'allumage), `EnergyColor` bleu spirituel (onde, impacts, aura 0,7, traînée de dash), contour × 1,7, traînée de lame à la pointe pendant les coups ; à l'ouverture : flash, onde, « ÉCLAT ! », éclats, secousse, « FORME LIBÉRÉE » |
| Forme finale (`HasFinalForm`) | `FighterController`, `HudController.ShowUltimateBanner` | Accent émissif 2,8 (1,5 sinon), cheveux violet clair légèrement émissifs, yeux lumineux, aura de base 0,32 toujours visible ; bandeau d'ultime « ÉCLAT DE NOYAU — FORME FINALE » en violet clair |
| HUD des formes | `Hud/FighterPanel` | Pastilles « É » (bleu) et « A » (or) après le nom avec anneau de temps restant, barres de 92 px sous le portrait avec les secondes, liseré du portrait violet clair pulsé en forme finale. Client PvP : états lus dans `NetFighterState` (`NetMatchBridge.Apply` → `ApplyExternalState`) |

Budget : au plus ~12 draw calls ajoutés en même temps (éclats 1, traits 1, silhouettes 2, anneaux 2, traînées de projectiles
1 par tir, onomatopées nouvelles 2 par mot affiché, bannières 4 à 6 seulement pendant leur affichage). Aucune allocation par
frame (pools fixes, maillages dynamiques réutilisés, textures et sprites générés une fois), aucun `Find` par frame, pas de post-process.

## Points à vérifier dans le log Unity (première ouverture)

1. Aucune ligne `Shader error in 'ShonenClash/...'` ni `Shader warning` : à la première compilation, regarder surtout Toon (`ForwardLit`, les macros de brouillard / ombres) et EnergyBeam / Aura (`UNITY_MATRIX_M._m03`).
2. Dans l'inspecteur de chaque shader, `SRP Batcher: compatible` doit être affiché (Toon, Aura, EnergyBeam, Sky).
3. Visuel de `Toon` : les ombres de mannequin se projettent sur le sol, le contour a une épaisseur d'environ 5 px sur un écran 1080p, pas de trous aux arêtes d'un cube sans `_OutlineRadial`.
4. Dôme de ciel : si l'écran reste uni, vérifier le `ZTest` / reversed-Z (Sky.shader met `positionCS.z` au plan lointain) ; le repli est la couleur de fond de la caméra.
5. En build Android : `Shader.Find` ne renvoie pas `null` (voir l'avertissement `[Art] Shader introuvable...` dans logcat) ; sinon, anti-stripping non appliqué.
6. Onomatopées : lisibles et orientées vers la caméra ; sinon avertissement `[HitVfx] Police par défaut introuvable`.
7. Rendu différé : la passe `ForwardLit` de `Toon` est taguée `UniversalForward` (rendu forward ; il ne s'affichera pas en rendu différé pur). Le projet cible le forward mobile.
