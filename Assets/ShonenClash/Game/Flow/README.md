# Flow : coquille du menu et écrans P2 (`ShonenClash.Game.Flow`)

Tout le menu est construit par code au lancement de la scène `Menu` (scène 0, un seul objet avec `MenuBootstrap`).
Aucune texture ni police importée : sprites générés (`UiKit`), police `LegacyRuntime.ttf`. Navigation au doigt ; la touche
Escape (bouton Retour Android dans l'Input System) fait « Retour ».

## Fichiers

| Fichier | Rôle |
|---|---|
| `GameSession.cs` | Contrat statique menu <-> arène (mode, persos, règles, `LastOutcome`) et options d'exécution (`ButtonScale`, `Vibration`, `ShowFps`) |
| `MenuShell.cs` | Registre d'écrans : `RegisterPanel`, `ShowPanel`, `Back`, identifiants (`Home`, `Select`, `Options`, `Story`, `LocalPvp`) |
| `MenuBootstrap.cs` | Coquille : Canvas, caméra, EventSystem, fond, zone sûre, conteneur de panneaux, pile de navigation, bouton Retour, profil et options |
| `MenuBackground.cs` | Fond animé : dégradé, bandes diagonales qui défilent, halo d'accent (canvas imbriqué, ne coûte rien aux écrans) |
| `UiKit.cs` | Boîte à outils uGUI statique + composants (`UiButton`, `UiToggle`, `UiSlider`, `UiChoice`, `UiList`, `UiToast`, `UiModal`) |
| `HomePanel.cs` | Accueil (`accueil`) |
| `SelectPanel.cs` | Sélection du Versus IA (`selection`) |
| `OptionsPanel.cs` | Options (`options`) |
| `LastFightPanel.cs` | Panneau « Dernier combat » au retour de l'arène |
| `MenuPrefs.cs` | Derniers choix de la sélection et option fps (clé `menu_prefs_v1`) |
| `../Save/PlayerPrefsSaveStore.cs` | `ISaveStore` sur `PlayerPrefs` (`Flush`, `AutoFlush`) |

## Cycle de vie

1. `MenuBootstrap.Awake` : sauts vers l'arène pour `-shonen-autotest` / `-shonen-preview` ; sinon `Time.timeScale = 1`,
   chargement du profil (`Reload`), des préférences du menu, application des options (`ApplyOptions`), `AudioDirector.Warmup`, puis `BuildMenu`.
2. `BuildMenu` crée le Canvas (ScaleWithScreenSize 1920×1080, match 0,5), la caméra et l'EventSystem s'ils manquent, le fond,
   la zone sûre (`Screen.safeArea`), le conteneur de panneaux, le bouton Retour, la couche `OverlayRoot` (modales, messages),
   enregistre les trois écrans propres et branche `MenuShell.ShowPanelHandler` / `BackHandler`.
3. Retour d'arène (`GameSession.LastOutcome.Valid`) : mode Histoire -> ouvre `histoire` ; PvP local -> ouvre `pvp_local`
   (ces modules lisent `LastOutcome` et le consomment eux-mêmes) ; sinon Accueil + panneau « Dernier combat » (Rejouer / OK),
   après quoi `LastOutcome` est remis à zéro.
4. Les panneaux sont construits **à la demande** au premier affichage, puis conservés (masqués). Un identifiant inconnu affiche
   « BIENTÔT » ; si l'écran s'enregistre plus tard, il est construit pour de bon à l'affichage suivant. Une exception dans un
   constructeur est journalisée et remplacée par « BIENTÔT » (le menu ne plante pas).

## Navigation

- `MenuShell.ShowPanel(id)` empile le panneau courant ; `MenuShell.Back()` dépile. Afficher `accueil` vide la pile. Revenir vers
  un écran déjà dans la pile la coupe jusqu'à lui.
- Le bouton « RETOUR » commun (haut gauche, 280×96, dans la zone sûre) est visible partout sauf sur l'Accueil.
  `MenuBootstrap.SetBackButtonVisible(false)` le masque pour le panneau courant (réarmé à chaque changement d'écran).
  **Laisser libre la zone haut gauche (environ 330×130)** dans les écrans.
- Escape / Retour Android : ferme la modale ouverte, sinon revient en arrière ; sans effet sur l'Accueil.

## Ajouter un écran

```csharp
using ShonenClash.Game.Flow;

// Une fois, avant que le menu s'affiche (par exemple [RuntimeInitializeOnLoadMethod(AfterAssembliesLoaded)]) ou
// n'importe quand avant le premier MenuShell.ShowPanel("mon_ecran").
MenuShell.RegisterPanel("mon_ecran", container =>
{
    RectTransform root = UiKit.Stretch(container, "MonEcran");
    UiKit.Title(root, "Titre", "MON ÉCRAN", 70);
    UiButton b = UiKit.Button(root, "Ok", "VALIDER", UiKit.Accent, () => MenuShell.Back(), 44, SfxId.UiConfirm);
    b.Rect.anchorMin = b.Rect.anchorMax = new Vector2(0.5f, 0.5f);
    b.Rect.sizeDelta = new Vector2(520f, 112f);
    return root.gameObject;
});
MenuShell.ShowPanel("mon_ecran");
```

Le constructeur reçoit un conteneur plein écran (dans la zone sûre) et renvoie la racine du panneau. Il n'est appelé qu'une fois par
chargement de la scène Menu. Pour rafraîchir l'écran à chaque affichage : `MenuBootstrap.SetOnShown("mon_ecran", () => ...)`
(appelé après la construction, puis à chaque retour sur l'écran).

Dimensions : le Canvas fait 1920×1080 de référence, mais avec `match = 0,5` la hauteur utile descend à environ 940 sur un
téléphone 20:9. Concevoir pour une zone **1800×900** centrée et ancrer par fractions plutôt qu'en pixels absolus.
Toute zone tactile fait au moins 96 de haut (`UiKit.MinTouch`).

## `UiKit` (API)

| Appel | Rôle |
|---|---|
| `Button(parent, name, text, color, onClick, fontSize = 40, sfx = UiTap)` -> `UiButton` | Bouton à coins taillés, rebond au toucher, `SetSelected`, `SetInteractable`, `SetText`, `SetAccent`, `SetBaseColor`, `Rect`, `Label` |
| `Toggle(parent, name, label, value, onChanged)` -> `UiToggle` | Interrupteur OUI/NON sur une ligne (96), `Value`, `SetValue(v, notify)` |
| `Slider(parent, name, label, min, max, value, wholeNumbers, format, onChanged, onReleased)` -> `UiSlider` | Curseur sur une ligne (96) ; `Row`, `Value`, `SetValue(v, notify)` ; `onReleased` au relâchement (bon moment pour sauvegarder) |
| `Choice(parent, name, labels, selected, onChanged, fontSize)` -> `UiChoice` | Segments exclusifs (96), `Value`, `SetValue(i, notify)` |
| `ScrollList(parent, name, spacing, padding)` -> `UiList` | Liste verticale défilante ; `AddItem(name, height)` renvoie la ligne |
| `Panel9(parent, name, fill, border, borderColor)` | Panneau à coins taillés (sprite 9-slice) avec cadre |
| `Title(parent, name, text, size, color, align)` | Titre à l'impact : gras italique, contour épais, ombre |
| `Label(parent, name, text, size, align, color, style)` | Texte avec ombre légère (ne bloque pas les touches) |
| `Disc(parent, name, color, size)` | Disque antialiasé (pastilles d'énergie) |
| `Toast(parent, text, seconds)` | Message bref en bas d'écran |
| `Stretch / Anchored / Place / TopRow` | Création de `RectTransform` (plein parent / fractions / taille fixe / pile verticale) |
| `CutFill`, `CutRing`, `Circle`, `Soft` | Sprites procéduraux partagés |
| `Accent`, `Gold`, `Cyan`, `Good`, `Danger`, `Neutral`, `Panel`, `PanelLight`, `TextMain`, `TextDim`, `Ink` | Palette |
| `UiModal.Show(MenuBootstrap.OverlayRoot, title, body, titleColor, params UiModalButton[])` | Fenêtre modale empilable ; un clic de bouton la ferme puis appelle son action ; Retour/Escape ferme la plus haute |

Aucune allocation par frame une fois l'écran construit : les seuls `Update` sont l'animation de rebond des boutons (sortie
immédiate au repos), le fond et les toasts. Le texte dynamique est reformaté uniquement quand la valeur change.

## Profil, options, sauvegarde

- `MenuBootstrap.Profile` (jamais null) est relu depuis `PlayerPrefs` à chaque ouverture de la scène Menu. **Toute modification doit
  être suivie de `MenuBootstrap.SaveProfile()`** (ou `MarkProfileDirty()` : écrit à la fermeture du panneau Options, quand l'application
  passe en pause ou à la destruction de la scène). `MenuBootstrap.Repository` et `MenuBootstrap.Store` donnent le `ProfileRepository` et le `ISaveStore`.
- Clé du profil : `profile_v1` (JSON, voir `Core/Progression/README.md`). Clé des préférences du menu : `menu_prefs_v1`
  (affichage des fps, derniers choix de la sélection : persos, IA, arène, manches, temps), car `PlayerOptions` n'a pas ces champs.
- **Options : où elles sont lues et écrites.**
  - Écrites par `OptionsPanel` dans `Profile.Options` (`VibrationEnabled`, `ButtonScale` 0,8 à 1,3, `SfxVolume` 0 à 1) et sauvegardées au relâchement des curseurs.
  - Recopiées par `MenuBootstrap.ApplyOptions()` (au démarrage du menu, après chaque changement et après une réinitialisation) vers
    `GameSession.ButtonScale`, `GameSession.Vibration` et `AudioDirector.SfxVolume`. **`GameSession` est la source de vérité d'exécution**
    pour l'arène : le HUD doit lire `GameSession.ButtonScale`, le retour haptique `GameSession.Vibration`, l'affichage fps `GameSession.ShowFps`.
  - `GameSession.ShowFps` est lu/écrit via `MenuPrefs` (pas de champ dans le profil).
- Réinitialiser la progression : double confirmation, puis `MenuBootstrap.ResetProfile()` (profil neuf écrit sur le disque, options réappliquées).

## Combat depuis le menu

- **Combat rapide** : `ResetToQuick`, mode `Quick`, `kevin` contre un adversaire aléatoire du roster, IA Normal, arène aléatoire, 2 manches, 90 s.
- **Versus IA** -> `SelectPanel` : mode `Versus`, choix libres (le même perso des deux côtés est permis), puis `SceneManager.LoadScene(GameSession.ArenaScene)`.
  L'option d'arène « ALÉATOIRE » tire un thème parmi `ArenaTheme.Ids` au moment du lancement.
- Dans les deux cas `GameSession.IsConfigured = true` et `LastOutcome` est remis à zéro avant de charger l'arène.
