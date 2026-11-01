# PvP local côté Unity — `ShonenClash.Game.Net`

Couche Unity du PvP local Wi-Fi (P4). Le protocole, les sessions et l'état diffusé vivent dans `Core/Net`
(voir `Assets/ShonenClash/Core/Net/README.md`, testés hors Unity) ; ici : le cycle de vie des sockets, l'écran
« PvP local » et, en phase 2, le pont avec l'arène.

## Fichiers

| Fichier | Rôle |
|---|---|
| `NetRunner.cs` | MonoBehaviour `DontDestroyOnLoad`, ordre d'exécution −200. Possède les `UdpChannel`, la session (`HostSession` / `ClientSession`), la découverte LAN et le verrou multicast Android. `Tick` une fois par `FixedUpdate`, découverte en `Update`, nettoyage (`Bye`, sockets) à `Shutdown`, `OnApplicationQuit`, `OnDestroy` et au retour sur la scène Menu |
| `LocalNetworkInfo.cs` | IPv4 locale du téléphone (interface Wi-Fi, sinon `WifiManager` sous Android, sinon la route par défaut) et broadcast dirigé du sous-réseau |
| `LocalPvpPanel.cs` | Écran `MenuShell.LocalPvp` (uGUI construit par code), enregistré par `[RuntimeInitializeOnLoadMethod]` ; nom du joueur (`PlayerPrefs` « player_name ») |
| `NetUi.cs` | Constructeurs uGUI (texte, bouton, champ de saisie) dans le style du HUD |
| `NetMatchBridge.cs` | Pont arène ↔ session : **vide, documenté** (phase 2) |

## Flux

```
Menu ── MenuShell.ShowPanel("pvp_local") ──> Accueil : nom du joueur, HÉBERGER / REJOINDRE
HÉBERGER : NetRunner.StartHost(nom, règles) ── port 47778 (éphémère si occupé) ── beacon « nom » toutes les 0,5 s
           (255.255.255.255 + broadcast dirigé du sous-réseau) ── « En attente… » + IP locale à communiquer
REJOINDRE : NetRunner.StartBrowsing() ── liste des salons (rafraîchie 4×/s, grisés si complets / autre version)
           ou IP saisie (« 192.168.1.20 » ou « IP:port ») ── NetRunner.Join(adresse, nom)
Lobby (les deux) : grille des 9 persos (SelectCharacter), l'hôte choisit l'arène et 1–3 manches gagnantes
           (HostSession.SetRules → message Rules), « PRÊT » des deux côtés
Les deux prêts : Start (compte à rebours 3 s, tick de départ commun) ── NetRunner.MatchStart
           ── GameSession { Mode = LocalPvpHost/Client, P1 = perso hôte (A), P2 = perso client (B), ArenaId,
              RoundsToWin, RoundSeconds, NetSession, IsConfigured } ── LoadSceneAsync(GameSession.ArenaScene)
Arène (phase 2) : NetMatchBridge ── fin, revanche, déconnexion ── retour Menu ── NetRunner.Shutdown()
```

Sur **les deux** téléphones P1 = combattant A = hôte et P2 = B = client ; le joueur local est
`NetSession.LocalSlot` (0 hôte, 1 client). Le compte à rebours se poursuit pendant le chargement asynchrone de
l'arène (`NetRunner.CountdownLeft`), le réseau continue de tourner pendant ce temps.

### Erreurs gérées

| Cas | Comportement |
|---|---|
| Port de jeu 47778 occupé | l'hôte prend un port éphémère ; l'IP affichée devient « IP:port » (annoncé aussi par le beacon) |
| Port de découverte 47777 occupé | « Recherche automatique indisponible » ; la saisie d'IP reste possible |
| Aucune réponse (3 s) | « Aucune réponse de l'hôte. Vérifiez l'IP et le Wi-Fi (isolation client possible) » → accueil |
| Hôte plein | `Bye(SessionFull)` → « Ce salon a déjà un adversaire » |
| Version différente | « Versions du jeu différentes : mettez les deux téléphones à jour » |
| Départ / perte du pair dans le lobby | « L'adversaire a quitté le salon » / « Connexion perdue » → accueil (sockets fermées) |
| Écran quitté sans lancer de match | `OnDisable` → `Shutdown()` : aucune socket ne reste ouverte |

## Permissions Android (à faire par l'orchestrateur)

| Permission | Pourquoi | Comment |
|---|---|---|
| `android.permission.INTERNET` | toute socket UDP | `PlayerSettings.Android.forceInternetPermission = true` (« Internet Access : Require ») — aujourd'hui `ForceInternetPermission: 0` dans `ProjectSettings.asset` : Unity ne l'ajoute pas forcément pour `System.Net.Sockets` |
| `android.permission.ACCESS_WIFI_STATE` | `WifiManager.getConnectionInfo()` (IP locale de secours) | manifeste |
| `android.permission.CHANGE_WIFI_MULTICAST_STATE` | `WifiManager.createMulticastLock` : sans le verrou, beaucoup de téléphones jettent les broadcasts reçus (découverte) | manifeste |

Le plus simple : *Player Settings → Publishing Settings → Custom Main Manifest*, puis dans
`Assets/Plugins/Android/AndroidManifest.xml`, sous `<manifest>` :

```xml
<uses-permission android:name="android.permission.INTERNET" />
<uses-permission android:name="android.permission.ACCESS_WIFI_STATE" />
<uses-permission android:name="android.permission.CHANGE_WIFI_MULTICAST_STATE" />
```

(ou un `IPostGenerateGradleAndroidProject` dans `Editor/` qui les injecte dans le manifeste de `unityLibrary`).
Toutes trois sont des permissions « normales » : aucune demande à l'utilisateur. Si le verrou ne peut pas être pris
(permission absente), le jeu le journalise et continue ; seule la découverte risque de ne rien trouver.
À surveiller : Android 16 introduit une protection du réseau local (permission dédiée) en option, qui deviendra
obligatoire pour les cibles SDK futures ; à ajouter le jour où `AndroidTargetSdkVersion` l'exige.

## Limites

- Pas de prédiction locale : le client voit son perso avec ≈ RTT/2 + 33 ms de retard (voir `Core/Net/README.md`).
- Un seul adversaire ; pas de reconnexion après une déconnexion (nouvelle session obligatoire).
- Téléphone verrouillé ou application en pause : plus de tick, l'autre côté expire en 3 s.
- Pas de `Time.timeScale = 0` en PvP (les ticks réseau sont dans `FixedUpdate`).
- Isolation client (Wi-Fi invité, certains routeurs) : ni découverte ni connexion possibles ; le point d'accès d'un des
  deux téléphones fonctionne en général (saisie de l'IP affichée par l'hôte si le broadcast ne passe pas).
- iOS (plus tard) : `NSLocalNetworkUsageDescription` et entitlement multicast.

## Phase 2 : pont arène (`NetMatchBridge`)

À écrire après la fusion de p1-unity. API attendue côté arène :

- `MatchManager` : `Model` (le `SetModel`), `P1` / `P2` (`FighterController`), `SimulationEnabled`, événements
  `BeforeTick` / `AfterTick` (dans `FixedUpdate`, après la simulation d'un tick), `Finished`, et une source d'intentions
  par combattant (`FighterController.Source` ou équivalent, `IIntentSource`).
- `FighterController.ApplyExternalState(pos, facing, state, phase, hp, energy, ultimate, combo)` ; idéalement aussi
  `stateTime` et `comboIndex` (poses du mannequin), `activeTechniqueId` (visuel de la technique) et une téléportation
  sans interpolation (le client reçoit des sauts > 2 m tels quels).
- HUD : un moyen de l'alimenter depuis un `NetMatchState` plutôt que depuis le modèle (PV, énergie, ultime, combo,
  techniques prêtes, timer, manche, scores, mort subite) et de rejouer les bannières à partir des `MatchEvent`.
- Projectiles et VFX : une entrée « spawn / move / despawn par id » et « jouer un `MatchEvent` » côté client.
- Écran de résultat : boutons « Revanche » et « Menu » branchables.

Détail du câblage : commentaire de classe de `NetMatchBridge.cs`.
