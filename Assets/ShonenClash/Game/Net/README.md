# PvP local côté Unity — `ShonenClash.Game.Net`

Couche Unity du PvP local Wi-Fi (P4). Le protocole, les sessions et l'état diffusé vivent dans `Core/Net`
(voir `Assets/ShonenClash/Core/Net/README.md`, testés hors Unity) ; ici : le cycle de vie des sockets, l'écran
« PvP local » et le pont avec l'arène.

## Fichiers

| Fichier | Rôle |
|---|---|
| `NetRunner.cs` | MonoBehaviour `DontDestroyOnLoad`, ordre d'exécution −200. Possède les `UdpChannel`, la session (`HostSession` / `ClientSession`), la découverte LAN et le verrou multicast Android. `Tick` une fois par pas de 1/60 s (accumulateur en temps réel dans `Update`, avant la boucle de `MatchManager` ; insensible au ralenti de l'ultime), découverte en `Update`, nettoyage (`Bye`, sockets) à `Shutdown`, `OnApplicationQuit`, `OnDestroy` et au retour sur la scène Menu |
| `LocalNetworkInfo.cs` | IPv4 locale du téléphone (interface Wi-Fi, sinon `WifiManager` sous Android, sinon la route par défaut) et broadcast dirigé du sous-réseau |
| `LocalPvpPanel.cs` | Écran `MenuShell.LocalPvp` (uGUI construit par code), enregistré par `[RuntimeInitializeOnLoadMethod]` ; nom du joueur (`PlayerPrefs` « player_name ») |
| `NetUi.cs` | Constructeurs uGUI (texte, bouton, champ de saisie) dans le style du HUD |
| `NetMatchBridge.cs` | Pont arène ↔ session, créé par `GameBootstrap.OnMatchCreated` en mode LocalPvpHost / LocalPvpClient : sources d'intentions, publication des états, application côté client, résultat, revanche, déconnexion |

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
Arène : NetMatchBridge ── compte à rebours commun ── set ── résultat ── REVANCHE (même session, arène rechargée)
           ou MENU / déconnexion ── NetRunner.Shutdown() ── Menu (qui rouvre cet écran et affiche le motif)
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
- Pas de pause en PvP : le bouton pause du HUD propose de quitter le combat (les ticks réseau tournent en temps réel).
- Isolation client (Wi-Fi invité, certains routeurs) : ni découverte ni connexion possibles ; le point d'accès d'un des
  deux téléphones fonctionne en général (saisie de l'IP affichée par l'hôte si le broadcast ne passe pas).
- iOS (plus tard) : `NSLocalNetworkUsageDescription` et entitlement multicast.

## Pont arène (`NetMatchBridge`)

| | Hôte | Client |
|---|---|---|
| Intentions | P1 = tactile (`PlayerIntentSource`), `P2.Source = host.RemoteIntents` | à chaque pas réseau (`NetRunner.SessionTicked`) : `PlayerIntentSource` → `SendIntent` (combattant B) |
| Simulation | gelée pendant le compte à rebours (session Ready), libérée en Fighting | `SimulationEnabled = false`, combattants en pilotage externe |
| État | `AfterTick` : `NetStateBuilder.RecordTick` + `PublishState` (30 Hz) ; positions de départ publiées pendant le compte à rebours | `BeforeVisualUpdate` : état interpolé → `ApplyExternalState` (P1 = A, P2 = B), `ProjectileView.Report`, `UltimateDirector.SetExternalState` (temps recalé de `Interpolator.Lag`), `Hud.SetExternalScore` |
| Événements | routeur local | `MatchEventReceived` → `MatchManager.DispatchEvents` (VFX, sons, bannières, combos) ; `RoundFinished` affiché par le pont (K.O. lu dans l'état, pas dans le modèle local) ; `SetFinished` ignoré |
| Fin | `Finished` → `host.EndMatch(vainqueur, manches A, manches B)` | `MatchEnd` → `MatchManager.FinishExternal(résumé du point de vue de A)` |
| Vue | caméra derrière A | caméra derrière B (`ArenaCamera.SetTargets(P2, P1)`), contrôles tactiles liés à P2 |

Commun : repères « VOUS · nom » / « ADV · nom » sous les barres ; compte à rebours 3-2-1 ; le bouton pause du HUD
ouvre « Quitter le combat ? » (pas de pause en réseau) ; écran de résultat propre au PvP (VICTOIRE / DÉFAITE du point
de vue local, manches, REVANCHE, MENU). REVANCHE → `RequestRematch` ; quand les deux l'ont demandée, la session
revient au lobby, chacun se remet prêt automatiquement, et le `Start` suivant recharge l'arène avec la même session
(sockets ouvertes, `GameSession` inchangée). Déconnexion en combat → bannière « ADVERSAIRE PARTI » / « CONNEXION
PERDUE », `LastOutcome.Disconnected = true`, retour au menu au bout de 3 s ; sur l'écran de résultat, REVANCHE se grise
et le motif s'affiche. Couvert hors Unity par `NetEndToEndTests` (set complet et revanche à 10 % de perte, 60 ms).

### Limites du pont

- Les panneaux du HUD restent A à gauche, B à droite sur les deux téléphones (le HUD n'a pas d'option de miroir) ;
  les repères « VOUS » / « ADV » indiquent le côté local. Un miroir complet demande une option dans `HudController`.
- Client : jauge de garde non affichée (`FighterController.GuardRatio` vaut 0 en pilotage externe), stats de l'écran
  de résultat réduites aux manches.
- Les événements arrivent avec l'état le plus récent alors que les positions sont interpolées (≈ 33 ms de décalage).

### À tester à deux téléphones

1. Héberger / Rejoindre par la liste, puis par IP manuelle ; refus d'un 3e téléphone (« Ce salon a déjà un adversaire »).
2. Lobby : persos des deux côtés, arène et manches changées par l'hôte visibles chez le client, Prêt / annuler.
3. Compte à rebours identique sur les deux écrans, arène chargée des deux côtés.
4. Combat : contrôles du client (B), caméra derrière soi, techniques, ultime (cinématique et ralenti chez les deux),
   projectiles, mort subite, bannières de manches, chrono et scores identiques.
5. Fin : même résultat (VICTOIRE d'un côté, DÉFAITE de l'autre), REVANCHE des deux côtés → nouveau combat, puis MENU.
6. Déconnexion : couper le Wi-Fi d'un téléphone en plein combat (retour menu des deux côtés en ≈ 3 s, motif affiché),
   quitter par le bouton pause, verrouiller un téléphone.
7. Point d'accès d'un des deux téléphones (découverte ou saisie d'IP).

## Mode de test réseau sans humain (`NetAutotest.cs`)

Inactif par défaut (aucun changement de comportement sans option). Activé au lancement par
`[RuntimeInitializeOnLoadMethod]`, sans toucher au menu :

| Où | Syntaxe |
|---|---|
| Ligne de commande (Mac) | `-shonen-net-autotest host` · `-shonen-net-autotest join` (découverte) · `-shonen-net-autotest join:192.168.1.20` (ou `join:IP:port`) ; facultatifs : `-shonen-net-rematch`, `-shonen-net-out <dossier>` |
| Fichier (téléphone) | `Application.persistentDataPath/net-autotest.txt`, une ligne : `host` ou `join` ou `join:IP`, puis `rematch` et `out:<dossier>` facultatifs. Lu puis **supprimé** au lancement. Exemple adb : `adb shell "echo 'join:192.168.1.20 rematch' > /sdcard/Android/data/com.kevinyankam.shonenclash/files/net-autotest.txt"` |

Déroulé : hôte « Autotest » (kevin, arène cimes_ambre, 1 manche gagnante), prêt dès que le client est au lobby ; client
« Autotest-client » (sora), prêt dès le lobby, réessaie toutes les secondes tant que l'hôte ne répond pas ; dans
l'arène, le joueur local est une IA Normal (`GameBootstrap.AiFactory`, via `NetMatchBridge.LocalSourceFactory`).
Journal `[ShonenClash][Net] autotest : …` à chaque étape (salon, lobby, prêt, compte à rebours, début, fin de manche,
fin de set avec manches et RTT moyen, revanche, déconnexion, résultats, sortie). Fin du set → `net-results.json` puis
`Application.Quit(ok ? 0 : 1)` 3 s plus tard ; avec `rematch`, revanche demandée 2,5 s après le 1er set et sortie après
le 2e. Échec (déconnexion, délai global de 900 s, revanche impossible) → résultat `ok: false` et sortie avec le code 1.

`net-results.json` (dossier `-shonen-net-out`, sinon `Application.persistentDataPath`) :

```json
{
  "ok": true,                 // set(s) terminé(s) sans déconnexion
  "role": "host",             // ou "client"
  "scoresA": 1, "scoresB": 0, // manches du dernier set (A = hôte, B = client)
  "sets": [[1,0],[0,1]],      // manches de chaque set
  "setsWanted": 2,
  "rttAvgMs": 12.5,           // moyenne d'un échantillon par seconde, -1 si aucun Pong
  "statesReceived": 2900,     // client (0 côté hôte)
  "statesSent": 2950,         // hôte (0 côté client)
  "intentsSent": 5800,        // client : trames d'intentions envoyées
  "intentsReceived": 5600,    // hôte : trames d'intentions reçues
  "desyncs": 3,               // client : sauts > 2 m de l'interpolateur (inclut les téléportations légitimes : reset de manche, substitution)
  "elapsed": 142.3,           // secondes depuis le lancement du mode
  "error": null               // motif de l'échec sinon
}
```
