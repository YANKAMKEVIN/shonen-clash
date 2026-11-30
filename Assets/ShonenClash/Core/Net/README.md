# Réseau local (PvP Wi-Fi) — `ShonenClash.Core.Net`

Couche réseau maison, fine, sur UDP (`System.Net.Sockets`), sans dépendance à Unity : tout se teste hors moteur
(`tests/ShonenClash.Tests/Net*.cs`, loopback simulé avec latence et pertes, plus un test UDP réel sur localhost).

Principes (GDD 6.3, plan P1–P4) : **l'hôte simule** (autorité), le client envoie ses **intentions** (même struct que
l'IA, `FighterIntent`), l'hôte renvoie des **états**. Découverte par broadcast LAN.

## Fichiers

| Fichier | Rôle |
|---|---|
| `INetChannel.cs`, `NetAddress.cs` | Transport de datagrammes non bloquant ; adresse IPv4 indépendante de System.Net |
| `UdpChannel.cs` | Socket UDP réelle, thread de réception, file thread-safe vidée par `Poll()` |
| `LoopbackNetwork.cs` | Réseau en mémoire pour les tests : latence, gigue, perte, broadcast, horloge manuelle, aléa seedé |
| `NetWriter.cs`, `NetReader.cs` | Binaire little-endian écrit à la main, blocs à longueur préfixée (extensibles) |
| `NetProtocol.cs` | En-tête, types de messages, codecs des messages de contrôle et des trames d'intentions |
| `IntentCodec.cs` | `FighterIntent` ↔ `PackedIntent` (masque de 32 bits + 2 axes sur 16 bits) |
| `NetMatchState.cs` | `NetMatchState` / `NetFighterState` / `NetProjectileState` / `NetMatchEvent` (état diffusé), `NetMatchRules` |
| `NetStateBuilder.cs` | Côté hôte : `SetModel` → `NetMatchState` sans allocation, fenêtre d'événements répétés |
| `NetSession.cs` | Socle commun : fiabilité, ping, timeout, Bye, lobby (perso, prêt, revanche) |
| `HostSession.cs`, `ClientSession.cs` | Machines à états hôte et client |
| `RemoteIntentSource.cs` | `IIntentSource` du combattant distant côté hôte |
| `StateInterpolator.cs` | Interpolation des positions côté client |
| `LanDiscovery.cs` | `LanBeacon` (hôte) et `LanDiscovery` (client) |

## Protocole

Tous les entiers en little-endian, floats IEEE 754 32 bits, chaînes UTF-8 préfixées par leur longueur (1 octet).

```
En-tête de jeu :  magic u16 = 0x4353 ("SC") | version u8 = 1 | type u8 | [séquence u16 si type < 16] | corps
Beacon (découverte, port 47777) : magic u32 "SCLB" | version u8 | bloc { salon str, port de jeu u16, ouvert u8 }
```

| Type | Sens | Fiable | Corps |
|---|---|---|---|
| `Hello` (1) | C → H | oui | nom str, version u8, nonce u32 |
| `Welcome` (2) | H → C | oui | slot u8 (=1), graine i32, règles {bloc : durée round f32, manches gagnantes u8, mort subite f32, arène str}, nom de l'hôte str |
| `SelectCharacter` (3) | ↔ | oui | id du perso str |
| `Ready` (4) | ↔ | oui | prêt u8 |
| `Start` (5) | H → C | oui | tick d'émission u32, tick de départ u32, compte à rebours f32, graine i32, perso hôte str, perso client str |
| `MatchEnd` (6) | H → C | oui | vainqueur i8 (-1 égalité), score hôte u8, score client u8 |
| `Rematch` (7) | ↔ | oui | — |
| `Bye` (8) | ↔ | oui* | raison u8 (`DisconnectReason`) |
| `Rules` (9) | H → C | oui | bloc règles (comme dans `Welcome`) : l'hôte a changé l'arène ou les manches au lobby |
| `Ack` (16) | ↔ | non | séquence acquittée u16 |
| `Ping` / `Pong` (17/18) | ↔ | non | horloge de l'émetteur du Ping en ms u32 (renvoyée telle quelle) |
| `IntentFrame` (19) | C → H | non | tick client u32, n u8, n × intention (boutons u32, axe X i16, axe Y i16), la plus récente d'abord |
| `StateFrame` (20) | H → C | non | version u8 (= 2), bloc match, bloc combattant A, bloc combattant B, n u8 + n × bloc projectile, n u8 + n × bloc événement |

Bloc match : tick u32, phase de manche u8, temps restant f32, manche u8 (1 = première), score A u8, score B u8,
vainqueur de la manche i8 | *format 2* : phase du set u8, manches gagnantes u8, vainqueur du set i8, pause entre manches f32,
temps dans la phase f32, drapeaux u8 (manche nulle, K.O., mort subite atteinte, cinématique, set nul), lanceur de la
cinématique i8, temps et durée de la cinématique f32, id de l'ultime str.

Bloc combattant : position X/Z f32, orientation X/Z f32, état u8, phase d'attaque u8, PV f32, PV max f32, énergie f32,
endurance f32, endurance max f32, jauge d'ultime f32, combo i32 | *format 2* : énergie max f32, jauge de garde f32,
garde max f32, temps dans l'état f32, rang dans la chaîne légère i8, rang de combo u8, techniques prêtes u8 (bits 0..2),
drapeaux u8 (ultime prêt, invulnérable, phase 2), technique en cours str.

Projectile : id i32, propriétaire i8, technique str, position X/Z, direction X/Z, vitesse, rayon f32, drapeaux u8 (vivant, ultime).
Événement (`MatchEvent` du noyau) : id u16 (croissant), type u8, auteur i8, cible i8, valeur f32, position X/Z f32,
emplacement i8, projectile i32, issue u8, raison u8, touches u8, rang u8, technique str.

Tailles : état courant < 320 octets ; pire cas (8 projectiles, 16 événements) < 1 300 octets, sous la limite d'un datagramme.
L'hôte répète chaque événement pendant `NetStateBuilder.EventWindowTicks` (15 ticks ≈ 7 états) ; le client les dédoublonne
par identifiant (`ClientSession.MatchEventReceived`, levé une fois par événement, dans l'ordre).

`Rules` (P4) permet à l'hôte de choisir l'arène et le nombre de manches après l'arrivée du client ; fiable et ordonné,
il arrive toujours avant `Start`. Un client P0 l'ignorerait (même version de protocole : ajout compatible).

`MatchEnd` ne figurait pas dans la liste initiale : il rend la transition vers l'écran de résultat fiable plutôt que de
la déduire d'un `StateFrame` qui peut se perdre.

**Fiabilité légère** (messages < 16) : chaque message porte une séquence 16 bits ; il est ré-émis toutes les 100 ms
jusqu'à son `Ack`. Le récepteur ne traite que la séquence attendue (ordre garanti) : un doublon est ré-acquitté, un
message en avance n'est ni traité ni acquitté (il reviendra). *`Bye` est traité dès réception, hors ordre, et envoyé
en rafale (3 copies) puis ré-émis pendant 1 s si `Tick` continue d'être appelé : celui qui part ne peut pas toujours attendre.

**Non fiable, daté par tick** : intentions et états. Tout paquet plus ancien que le dernier accepté est ignoré.
Chaque `IntentFrame` répète les 4 dernières intentions : un appui (front montant) survit à 3 pertes consécutives.
Les ticks de l'hôte et du client sont **monotones sur toute la session** (revanches comprises) ; `Start` porte le tick
d'émission pour filtrer les états retardés du match précédent.

**Version** : `NetProtocol.Version` change seulement pour une modification incompatible. Ajouter un champ en fin de
bloc ne casse rien : un lecteur ancien saute les octets inconnus, un lecteur récent met à zéro les champs absents.
Un `Hello` d'une autre version reçoit `Bye(VersionMismatch)`. Le beacon porte aussi la version
(`DiscoveredHost.IsCompatible`) pour griser les salons incompatibles avant même de se connecter.

## Séquence d'une session

```
Hôte (slot 0, A)                                    Client (slot 1, B)
Idle --Open()--> Lobby   ~~ beacon toutes les 0,5 s ~~>  LanDiscovery (liste, expiration 3 s)
                                                    Idle --Connect(adresse)--> Connecting
        <------------------------- Hello ---------
        --------- Welcome (slot, graine, règles) -->  Lobby
        <-------> SelectCharacter / Ready (les deux côtés, SetReady après SelectCharacter)
les deux prêts :
Ready   --------- Start (tick départ = maintenant + 3 s) -->  Ready (compte à rebours local − RTT/2)
tick départ atteint :
Fighting                                             Fighting (fin du compte à rebours ou 1er état ≥ tick départ)
        <------------------ IntentFrame (60 Hz) ---
        --- StateFrame (30 Hz) ------------------->  StateInterpolator
EndMatch(...) :
Finished -------- MatchEnd ------------------------>  Finished (écran de résultat)
        <-------> Rematch (les deux) : retour Lobby, persos conservés, prêts remis à zéro
Leave()/fermeture : Bye  ->  l'autre côté : Disconnected(RemoteLeft)
3 s sans aucun paquet (ping toutes les 0,5 s en lobby) : Disconnected(Timeout) des deux côtés
SetLocalAway(true) (OnApplicationPause) : Pause(away) en rafale -> l'autre côté : RemoteAway, délai porté à 20 s
SetLocalAway(false) au retour : Pause(retour) -> RemoteAway faux, le combat reprend
```

Pause réseau : tant que `MatchFrozen` est vrai (combat en cours et un joueur absent), l'hôte n'avance plus le
`MatchModel` ; les deux côtés affichent « adversaire absent » avec `RemoteAwayTimeLeft` (événement `RemoteAwayChanged`).
Un pair d'une version antérieure ignore le message Pause et garde l'ancien délai de 3 s.

`Disconnected` est terminal : pour rejouer après une déconnexion, créer une nouvelle session (et un nouveau canal).

## Branchement Unity (agent p4-net-unity)

Le canal appartient à l'appelant (le libérer après `Leave()`). Toutes les méthodes s'appellent sur le thread principal.

### Hôte

```csharp
var channel = new UdpChannel(NetProtocol.DefaultGamePort);           // ou port 0 (éphémère), le beacon annonce le vrai port
var host = new HostSession(channel, new HostOptions { PlayerName = profil.Nom, RoomName = "Salon de " + profil.Nom, Seed = graine });
host.Open();
host.PeerConnected += ...; host.RemoteCharacterChanged += ...; host.Disconnected += raison => ...;

void FixedUpdate()                         // dt = MatchModel.FixedStep : UN appel à Tick par tick de simulation
{
    host.Tick(Time.fixedDeltaTime);
    if (host.State == SessionState.Fighting)
    {
        FighterIntent a = toucheLocale.Sample(match.A.View, match.B.View, dt);   // joueur hôte
        FighterIntent b = host.RemoteIntents.Sample(match.B.View, match.A.View, dt); // client distant
        match.Tick(a, b, dt);
        if (matchTerminé) host.EndMatch(vainqueur, scoreHôte, scoreClient);
    }
    if (host.State >= SessionState.Ready && host.State <= SessionState.Finished)
        host.PublishState(ConstruireEtat(match));   // limité à 30 Hz en interne, tick rempli automatiquement
}
```

`ConstruireEtat` : un `NetStateBuilder` par match ; `builder.RecordTick(set)` juste après **chaque** `set.Tick`
(sinon les événements du tick sont perdus), puis `host.PublishState(builder.Build(set))`. `Build` remplit manche,
scores, phase du set, cinématique, les deux combattants (`NetFighterState.FromFighter`), projectiles et événements récents.

Pendant `Ready` (compte à rebours), le match peut déjà exister en phase d'intro : publier son état permet au client
d'afficher les positions de départ.

### Client

```csharp
var discoveryChannel = new UdpChannel(NetProtocol.DiscoveryPort, reuseAddress: true);
var discovery = new LanDiscovery(discoveryChannel);   // Update : discovery.Tick(Time.deltaTime) ; liste = discovery.Hosts
// choix d'un salon :
discoveryChannel.Dispose();
var channel = new UdpChannel();                       // port éphémère
var client = new ClientSession(channel, profil.Nom);
client.Connect(hôteChoisi.Address);                   // ou NetAddress.TryParse(saisie, NetProtocol.DefaultGamePort, out a)

void FixedUpdate()
{
    client.Tick(Time.fixedDeltaTime);                 // fait aussi avancer l'interpolateur
    client.SendIntent(toucheLocale.Sample(vueB, vueA, dt));   // sans effet hors Fighting
}

void Update()
{
    if (!client.Interpolator.HasState) return;
    NetMatchState s = client.Interpolator.Sample();
    // Transforms : s.A.Position / s.A.Facing → hôte, s.B → soi (Planar X/Z → Vector3 x/z).
    // Animations : s.A.State / s.A.Phase / s.A.StateTime / s.A.ComboIndex. HUD : Hp/MaxHp, Energy, Ultimate, Combo,
    // ComboRank, TechniqueReadyMask, s.TimeLeft, s.Round, s.ScoreA/B, s.SetPhase, s.IsSuddenDeath, s.CinematicActive.
    // Projectiles : s.Projectiles[i], position affichée = client.Interpolator.ProjectilePosition(p).
    // FighterView si besoin (HUD partagé avec le solo) : s.A.ToView(Roster.Get(id)).
}
// VFX, sons, bannières : client.MatchEventReceived += e => ... (e.ToMatchEvent() pour réutiliser le code du solo).
```

Le client **ne simule pas** : il n'instancie pas de `MatchModel`, il applique les états. `client.LatestState` donne
l'état brut le plus récent ; `client.CountdownLeft` le compte à rebours. Revanche : `RequestRematch()` des deux côtés
puis, en lobby, `SetReady(true)`. Quitter : `Leave()` puis libérer le canal.

## Points d'extension

- **Booléens de `FighterIntent`** : les 9 champs (dont AttackHeld, Technique1..3Pressed, UltimatePressed,
  SubstitutePressed) sont câblés dans `IntentCodec` ; un nouveau booléen prend un bit libre (9 à 31), s'ajoute à
  `Pack`/`Unpack` et, si c'est un front, à `EdgeMask`. Pas de changement de format ni de version.
- **Nouveaux champs d'état** (combattant ou match) : les ajouter à `NetFighterState` / `NetMatchState`, puis à la
  **fin** de `Write` et de `Read` (chaque lecture gardée par `r.Has(end, taille)`). Compatible dans les deux sens.
  Les enums `FighterState`, `AttackPhase`, `MatchPhase` sont transmis sur un octet : de nouvelles valeurs passent telles quelles.
- **Nouvelle section d'état** (liste) : l'écrire après la liste d'événements ; `Read` s'arrête aujourd'hui après les
  événements, un lecteur actuel ignore donc tout ce qui suit.

## Limites connues

- **Pas de prédiction côté client** : le client voit son propre combattant avec un retard d'environ RTT/2 + 33 ms
  d'interpolation (≈ 60–70 ms sur un bon Wi-Fi). Suffisant pour P4 ; une prédiction locale du déplacement
  (GDD : « retour local immédiat ») pourra s'ajouter côté Unity sans changer le protocole.
- **Un seul client** par hôte ; les autres reçoivent `Bye(SessionFull)`. Pas de reconnexion après `Disconnected`.
- **Android** : la réception de broadcast peut exiger un `WifiManager.MulticastLock` (à prendre côté Unity via
  `AndroidJavaObject` pendant la recherche) et la permission `CHANGE_WIFI_MULTICAST_STATE`. Certains routeurs
  (isolation client / AP isolation, Wi-Fi invité) bloquent le broadcast, voire le trafic entre appareils : prévoir la
  saisie manuelle de l'IP de l'hôte. Le broadcast limité (255.255.255.255) ne passe pas toujours sur un point d'accès
  mobile : `LanBeacon.AddTarget` permet d'ajouter le broadcast dirigé du sous-réseau (ex. 192.168.43.255).
- **iOS** (portage plus tard) : réseau local soumis à autorisation (`NSLocalNetworkUsageDescription`) et le broadcast
  demande l'entitlement `com.apple.developer.networking.multicast`.
- IPv4 uniquement. Pas de chiffrement ni d'anti-triche (jeu entre amis).
- `Tick` doit être appelé exactement une fois par tick de simulation : `CurrentTick` compte les appels (il sert de
  tick de l'hôte), le temps des délais (ré-émission, ping, timeout) est la somme des `dt`.
- Pendant une pause de l'application (téléphone verrouillé), plus de `Tick` : l'autre côté expire au bout de 3 s.
- Les fichiers `.meta` de ce dossier sont à générer par Unity (orchestrateur).
