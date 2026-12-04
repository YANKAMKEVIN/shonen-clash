# Shonen Clash — API du noyau de combat (P1/P2)

Référence pour les agents de la vague 2 (HUD, visuel, Timeline, réseau, IA, histoire). Tout vit dans
`Assets/ShonenClash/Core` (namespace `ShonenClash.Core`, C# pur, sans `UnityEngine`, déterministe).
Tests : `tests/ShonenClash.Tests` (89 tests NUnit). Rédigé le 1er novembre 2026 par l'agent core-combat.

## 1. Principes

- **Tick fixe** `MatchModel.FixedStep` = 1/60 s. Une seule boucle : `SetModel.Tick(intentA, intentB, dt)` (ou
  `MatchModel.Tick` pour une manche isolée), appelée depuis `FixedUpdate`.
- **Couche d'intentions** : joueur, IA et réseau produisent un `FighterIntent` par tick. Le modèle ne sait pas qui pilote.
- **Positions** : avec `MatchModel.AutoIntegrate = false` (Unity), le contrôleur applique `FighterModel.Velocity` au
  `CharacterController`, puis renvoie la position réelle avec `SetPosition`. **Exception** : quand
  `FighterModel.TeleportedThisTick` est vrai (substitution, ruée téléportée, reset de manche), le contrôleur doit
  **téléporter** le corps à `FighterModel.Position` (désactiver/réactiver le `CharacterController`) au lieu de le déplacer.
  Ce n'est pas encore fait dans `Game/FighterController.cs` (à brancher par p1-unity).
- **Événements** : `MatchModel.Events` (= `SetModel.Events`) liste les `MatchEvent` du dernier tick ; vidée au début
  de chaque tick. Les consommateurs la parcourent juste après `Tick`. Pas de `event` C#, pas d'allocation hors de la liste.
- **Lecture d'état** : `FighterModel.View` (struct `FighterView`) pour l'IA et le réseau ; les propriétés de
  `FighterModel` / `MatchModel` pour le HUD et le visuel.
- Indices de combattant partout : `0 = A`, `1 = B`, `-1 = aucun`.
- Les enums P0 gardent leurs numéros ; les valeurs P1 sont ajoutées à la fin (`FighterState`, `HitOutcome`, `MatchPhase`).

## 2. Entrées : `FighterIntent` (struct)

| Champ | Sémantique |
|---|---|
| `MoveX`, `MoveY` | Stick en espace lock (X latéral, Y vers la cible), [-1, 1] |
| `AttackPressed` | Front montant ATK : coup léger / enchaînement de la chaîne |
| `AttackHeld` | ATK maintenu ce tick. **Coup lourd détecté dans le modèle** : maintien ≥ `Stats.HeavyHoldSeconds` (0,25 s) → coup lourd (après le coup léger parti à l'appui, en annulant sa récupération). La source recopie seulement l'état du bouton |
| `DashPressed` | Front montant DASH ; au sol après une projection = remontée rapide (coûte de l'énergie) |
| `GuardHeld` | Garde maintenue. Le **front montant** ouvre la fenêtre de garde parfaite (`Stats.PerfectGuardWindow` = 0,12 s) |
| `Technique1Pressed`..`Technique3Pressed` | Fronts montants T1..T3 (emplacements 0..2) |
| `UltimatePressed` | Front montant ULTI (ignoré si jauge non pleine) |
| `SubstitutePressed` | Front montant substitution (n'agit qu'en hitstun, avec assez d'énergie) |

Aides : `TechniquePressed(slot)`, `WithTechnique(slot)`, `FighterIntent.None`. Tous les fronts montants passent par
un buffer de `Stats.InputBufferSeconds` (0,18 s). Interface `IIntentSource.Sample(in FighterView self, in FighterView opponent, float dt)`.

## 3. `FighterModel`

### Construction et techniques

- `new FighterModel(FighterStats stats, string name, Planar position, string characterId = "")` — ou mieux
  `Roster.Get(id).CreateFighter(position)` (réglages clonés, techniques et ultime équipés).
- `TechniqueDef[] Equipped` (3 emplacements, `null` = vide), `SetTechnique(slot, def)` ; `TechniqueDef Ultimate { get; set; }`.
  Remplaçables à tout moment (le mode histoire change celles du héros).
- `TechniqueCost(def)` (coût × `Stats.TechniqueCostFactor`), `CanUseTechnique(slot)`, `TechniqueReadyMask`, `CanUseUltimate`, `CanSubstitute`, `CanDash`.

### États (`FighterState`)

| État | Entrée | Sortie |
|---|---|---|
| `Neutral` | défaut | ultime > technique > lourd > dash > léger > garde |
| `Dash` | DASH + endurance | fin du dash, ou ATK à mi-dash |
| `Attack` | ATK (chaîne `Stats.LightChain`, `ComboIndex`) | fin de chaîne ; récupération annulable par technique, ultime, lourd |
| `Guard` | garde maintenue | relâchée ; garde brisée |
| `Hitstun` | coup reçu (ou recul de garde parfaite) | `HitstunDuration` ; substitution |
| `Dead` | PV à 0 | — |
| `HeavyAttack` | maintien ATK | fin du coup ; récupération annulable par technique / ultime |
| `Technique` | T1..T3 + énergie (`ActiveTechnique`, `ActiveTechniqueSlot`) | fin de la technique |
| `Ultimate` | ULTI + 3 barres ; reste dans cet état pendant la cinématique (`InCinematic`) | fin de technique ou de cinématique |
| `Knockdown` | coup qui projette (lourd, technique `Knockdown`, coupure de combo, ultime) ; **invulnérable** | `KnockdownSeconds` (1 s) ou remontée rapide, puis 0,2 s d'invulnérabilité |
| `GuardBroken` | jauge de garde pleine ; vulnérable | `GuardBreakStunSeconds` (1,5 s) |
| `Substitute` | substitution ; invulnérable | `SubstituteSeconds` (0,25 s), invulnérable 0,4 s |

`AttackPhase` (`Startup`, `Active`, `Recovery`) vaut pour `Attack`, `HeavyAttack`, `Technique`, `Ultimate`.
`StateTime` = temps dans l'état (pour piloter les poses).

### Propriétés lues par le monde extérieur

| Groupe | Membres |
|---|---|
| Identité | `Name`, `CharacterId`, `Stats` |
| Corps | `Position`, `Facing`, `Velocity`, `TeleportedThisTick`, `State`, `Phase`, `StateTime`, `ComboIndex` |
| Jauges | `Hp`, `Stamina`, `Energy` (0..`Stats.EnergyMax`), `UltimateGauge` (0..3, fractionnaire), `UltimateBars` (entier), `GuardGauge` (0..`Stats.GuardGaugeMax`) |
| Signaux du tick | `HitWindowOpened` (coup léger/lourd actif), `TechniqueWindowOpened` (technique/ultime active) |
| Divers | `IsAlive`, `IsInvulnerable`, `InvulnerableTime`, `InCinematic`, `PhaseTwoReached` (boss), `ActiveTechnique`, `ActiveTechniqueSlot` (3 = ultime) |
| Combo (attaquant) | `ComboCount`, `ComboDamage`, `ComboRank`, `LastComboHits`, `LastComboDamage`, `LastComboRank`, `BestComboHits`, `BestComboRank` |
| Combo (défenseur) | `ComboHitsTaken`, `LastHitDamage`, `LastHitComboIndex` |
| Stats cumulées (set entier) | `HitsLanded`, `HitsBlocked`, `HitsTaken`, `DamageDealt`, `PerfectGuards`, `GuardBreaksSuffered`, `TechniquesUsed`, `UltimatesLanded`, `Substitutions`, `Knockdowns` |

Méthodes utiles hors simulation : `SetEnergy`, `SetUltimateGauge`, `SetHp` (tutoriels, histoire, tests),
`ResetForRound(position, keepUltimate)`, `ReceiveHit(in HitInfo, dir)`, `ComboScale(n)`.

### Mécaniques et valeurs par défaut (Polyvalent)

- **Énergie** 0–100, départ 20 : +5 par coup donné, +4 par coup reçu, +2/+3 sur garde, +15 sur garde parfaite,
  +2,5/s en `Neutral`. Dépensée par techniques, substitution (25), remontée rapide (10).
- **Ultime** 0–3 barres : 0,0035 barre par dégât infligé (hors ultime), 0,0025 par dégât reçu ; ×1,25 sous 25 % de PV
  (« dernier souffle »). Lancer l'ultime vide la jauge (perdue si le startup est puni).
- **Garde** : −70 % de dégâts ; la jauge se remplit de `(dégâts + GuardFill) × GuardFillPerDamage` (0,6) ;
  pleine → `GuardBroken` 1,5 s. Ne se régénère (20/s) qu'hors `Guard`/`GuardBroken`. `GuardPierce` d'un coup = part
  de la réduction ignorée (coup lourd : 0,3). Garde parfaite : aucun dégât, +15 énergie, l'attaquant au corps à corps
  est repoussé et étourdi 0,3 s (`Stagger`), pas de recul pour un projectile.
- **Coup lourd** (`Stats.HeavyAttack`) : startup 0,34 s, 80 dégâts, perce 30 % de garde, +40 de jauge de garde, projette.
- **Combos** : la n-ième touche fait `max(0,35 ; 1 − 0,07 × (n − 1))` des dégâts ; la 10e touche projette au sol
  (coupure anti-boucle). Un combo se clôt quand la victime redevient libre (événement `ComboEnded`).
  Rang : score = touches + dégâts/100 → D ≥ 2, C ≥ 4, B ≥ 7, A ≥ 9, S ≥ 11 (`ComboRanks.Evaluate`).
- **Substitution** : en `Hitstun`, réapparaît à `SubstituteBehindDistance` (1,4 m) derrière l'adversaire.
- **Boss** : `Stats.BossPhases = 2`, `PhaseTwoReached` dès que PV < `PhaseTwoHpRatio` (50 %), événement `PhaseTwo`.

## 4. `FighterView` (readonly struct)

P0 : `Position, Facing, State, Phase, Hp, MaxHp, Stamina, StaminaMax, Radius, AttackReach`.
P1 : `Energy, EnergyMax, UltimateGauge, UltimateReady, GuardGauge, GuardGaugeMax, ComboCount, Invulnerable,
StateTime, TechniqueReadyMask, ActiveTechniqueId, PhaseTwoReached`.
Aides : `IsAlive, IsAttacking (léger ou lourd), IsGuarding, IsWindingUp, HpRatio, EnergyRatio, GuardRatio, TechniqueReady(slot)`.
L'ancien constructeur à 10 paramètres existe toujours (champs P1 à zéro).

## 5. Techniques : `TechniqueDef`, `TechniqueKind`, `ProjectileModel`

`TechniqueDef` (classe sérialisable, champs publics) : `Id`, `DisplayName` (FR), `Kind`, `EnergyCost`, `Startup`,
`Active`, `Recovery`, `Damage`, `Range`, `Speed`, `Radius`, `Knockback`, `GuardPierce`, `GuardFill`, `Knockdown`,
`Teleport`, `IsUltimate`, `CinematicSeconds`, `Total`, `Validate()`.

| `Kind` | Comportement |
|---|---|
| `Projectile` | À l'ouverture de la fenêtre active, `MatchModel` crée un `ProjectileModel` devant le lanceur (direction = `Facing`). Déplacement rectiligne `Speed`, collision par rayon (`Radius` + rayon du combattant), détruit au contact, à `Range`, hors de `[-ArenaHalfSize, ArenaHalfSize]²`, ou par choc avec un projectile adverse (un ultime traverse un tir normal) |
| `Zone` | À la fin du startup (= délai), touche si la cible est à `Range` + son rayon du lanceur, à 360° |
| `Rush` | Pendant le startup, ruée à `Speed` vers la cible (arrêt à 0,6 × portée de coup, ou après `Range` m) ; avec `Teleport`, saut immédiat devant la cible si elle est à `Range`. Coup à l'ouverture de la fenêtre active (portée de coup + 0,3 m, cône) |

`ProjectileModel` : `Id` (unique dans le match), `Owner`, `Technique`, `TechniqueId`, `Position`, `Direction`,
`Speed`, `Radius`, `MaxDistance`, `Traveled`, `Age`, `Alive`, `EndReason`, `IsUltimate`.
`MatchModel.Projectiles` les liste (un projectile détruit reste visible un tick avec `Alive = false`).

## 6. `MatchModel` (une manche)

- Construction : `new MatchModel(a, b, roundSeconds = 90f)` ; réglages `IntroSeconds` (1,2), `SuddenDeathSeconds` (15),
  `ArenaHalfSize` (12, aligné sur `GameBootstrap`), `AutoIntegrate`, `SpawnA/SpawnB` (positions de départ, capturées à la construction).
- Phases `MatchPhase` : `Intro` (intentions ignorées) → `Fighting` → `Finished`, avec `SuddenDeath` si les PV sont égaux
  au temps : prolongation de 15 s, **la première touche qui départage gagne** ; sans touche → nulle. `IsLive` = Fighting ou SuddenDeath.
- Résultat : `Winner` (-1 = nul), `IsDraw`, `WonByKo`, `WentToSuddenDeath`, `TimeLeft`, `Elapsed`, `PhaseTime`.
  Une fois `Finished`, plus aucun coup n'est résolu.
- `LastOutcomeA/B` : dernier `HitOutcome` des coups portés par A/B ce tick (corps à corps, techniques, projectiles, ultime).
- Accès : `A`, `B`, `Get(slot)`, `DirectionAToB`, `Distance`, `Projectiles`, `Events`, `ResetRound(keepUltimate)`.

### Cinématique d'ultime

Quand un ultime touche (ruée/zone à l'ouverture de sa fenêtre, ou projectile d'ultime au contact ; **imblocable**,
mais raté si la cible est invulnérable ou hors de portée) :

- `CinematicActive = true`, `CinematicOwner` (lanceur), `CinematicVictim`, `CinematicTechnique` / `CinematicTechniqueId`,
  `CinematicTime`, `CinematicDuration` (= `CinematicSeconds`, 3,5 s par défaut), `CinematicProgress` (0..1).
- Les deux combattants sont gelés (`InCinematic`, `Velocity` nulle, intentions ignorées), le timer et les projectiles aussi.
- À la fin : dégâts appliqués d'un bloc (non dégressifs ; **jamais mortels pour une cible à PV pleins** : il lui reste
  au moins 1 PV), la victime est projetée (`Knockdown`), événement `CinematicEnded` (`Amount` = dégâts).
- **Échange** (décision de Kevin, 23 nov.) : deux ultimes qui touchent sur le même tick passent tous les deux. La
  cinématique de A part d'abord (`UltimateTradePending` vrai pendant qu'elle joue), celle de B s'enchaîne sur le tick où
  la première finit (`CinematicActive` reste vrai, seul `CinematicOwner` change). Le K.O. n'est jugé qu'après les deux :
  un lanceur mis K.O. par le premier ultime voit le sien passer (il reste `Dead`), deux ultimes mortels donnent un nul.
  Au gong sur le tick du choc, les deux sont annulés.

### Événements `MatchEvent`

Champs : `Type`, `Fighter`, `Target`, `Amount`, `Position`, `TechniqueId`, `Slot` (0..2, 3 = ultime, -1),
`ProjectileId`, `Outcome`, `Reason` (`ProjectileEndReason`), `Hits`, `Rank`.

| Type | Données utiles |
|---|---|
| `FightStarted` | fin de l'intro |
| `Hit`, `Blocked`, `PerfectGuard`, `GuardBroken`, `Killed` | `Fighter` = attaquant, `Target`, `Amount` = dégâts appliqués, `Hits` = rang dans le combo, `TechniqueId` (null = coup normal), `Position` = victime |
| `Knockdown`, `GetUp` | `Fighter` = celui qui tombe/se relève ; `GetUp.Amount` = 1 si remontée rapide |
| `HeavyStarted` | coup lourd armé (télégraphe) |
| `TechniqueStarted` | `TechniqueId`, `Slot` |
| `ZoneTriggered` | `Position` = centre, `Amount` = rayon |
| `RushStarted` | `Position` = point d'arrivée visé |
| `ProjectileSpawned`, `ProjectileDestroyed` | `ProjectileId`, `TechniqueId`, `Position`, `Reason` |
| `UltimateStarted`, `UltimateMissed` | `TechniqueId` |
| `CinematicStarted`, `CinematicEnded` | `Fighter` = lanceur, `Target` = victime, `Amount` = durée / dégâts |
| `Substitution` | `Position` = arrivée |
| `ComboEnded` | `Hits`, `Rank`, `Amount` = dégâts (émis à partir de 2 touches) |
| `PhaseTwo` | boss passé en phase 2 |
| `SuddenDeathStarted` | `Amount` = durée |
| `RoundFinished` | `Fighter` = vainqueur (-1 = nul) |
| `RoundStarted`, `SetFinished` | émis par `SetModel` ; `RoundStarted.Amount` = numéro de manche |

## 7. `SetModel` (manches)

- `new SetModel(a, b, SetRules rules)` ; `SetRules.Versus` (2 manches gagnantes de 90 s, mort subite 15 s) ou
  `SetRules.Story` (1 manche ; une manche nulle se rejoue, 3 au plus). Champs : `RoundsToWin`, `RoundSeconds`,
  `SuddenDeathSeconds`, `RoundOverSeconds` (2,5 s de pause), `MaxRounds` (5), `CarryUltimate` (jauge d'ultime conservée, vrai).
- Un seul `MatchModel` réutilisé (`Match`) : les références Unity restent valides ; `ResetRound` replace les combattants
  à `SpawnA/SpawnB` (avec `TeleportedThisTick`) et remet PV, énergie, garde à zéro.
- Lecture : `Phase` (`Round`, `RoundOver`, `Finished`), `Round` (1, 2, 3…), `WinsA`, `WinsB`, `Wins(slot)`,
  `SetWinner` (-1 = nul), `IsSetDraw`, `IsFinished`, `RoundOverTimeLeft`, `Results` (`RoundResult` : `Round`, `Winner`,
  `IsDraw`, `ByKo`, `SuddenDeath`, `HpRatioA/B`, `Elapsed`), `Events`.
- Une manche nulle ne rapporte rien ; au-delà de `MaxRounds`, le set est nul (ou au plus de manches gagnées).

## 8. Personnages : `CharacterData`, `Roster`, enums

- `Universe { Original, Ambre, Lanternes, Cloches, Marees }`, `Archetype { Polyvalent, Rapide, Lourd, Zoneur, Technique }`,
  `RgbColor { R, G, B }`.
- `CharacterData` : `Id`, `DisplayName`, `Universe`, `Archetype`, `Stats`, `Technique1..3` (3 vide), `Ultimate`,
  `EnergyColor`, `IsBoss`, `BossPhases`, `PhaseTwoHpRatio`, `DefaultTechniques`, `CreateFighter(pos)`, `Validate()`.
- `Roster` : `Playable` (9, ordre de sélection : kevin, sora, odai, mio, tessa, ren, liora, brakka, ilan),
  `Bosses` (gardien_noyau, ombre_noyau), `All`, `Techniques`, `Get(id)`, `TryGet`, `FindTechnique(id)`,
  `StatsFor(archetype)`, `UniverseColor(universe)`, constantes d'ids (`Roster.Kevin`…).
- Ids de techniques : `<perso>_t1`, `<perso>_t2`, `<perso>_ulti` ; héros : `noyau_tir`, `noyau_frappe`, `kevin_ulti`.
- Les fiches et `TechniqueDef` du roster sont **partagées** : ne pas les modifier (cloner si l'histoire doit les altérer).

| Archétype | Différences (vs Polyvalent 1000 PV) |
|---|---|
| Rapide | 880 PV (base, ajustée par personnage), 5,8 m/s, dash 16 m/s pour 25 d'endurance, chaîne de 4 coups légers rapides |
| Lourd | 1150 PV, 4,4 m/s, coups +20 %, lourd 105 dégâts / perce 40 %, garde solide (remplissage 0,4, −75 %) |
| Zoneur | 950 PV (base), corps à corps faible (24/24/46, portée 2,2 m), énergie 40 au départ et 5,6/s, tirs forts |
| Technique | 980 PV, techniques −20 %, substitution 20, remontée 6, +3 énergie par coup |

## 9. Exemples par consommateur

### HUD

```csharp
var m = set.Match;
hpA.fillAmount = m.A.View.HpRatio;
energyA.fillAmount = m.A.View.EnergyRatio;
ultiA.fillAmount = m.A.UltimateGauge / FighterModel.UltimateBarsMax;   // 3 crans
ultiButton.interactable = m.A.CanUseUltimate;
for (int s = 0; s < 3; s++) techButtons[s].interactable = m.A.View.TechniqueReady(s);
timer.text = Mathf.CeilToInt(m.TimeLeft).ToString();
if (m.Phase == MatchPhase.SuddenDeath) banner.text = "MORT SUBITE";
comboA.text = m.A.ComboCount >= 2 ? $"{m.A.ComboCount} COUPS  {m.A.ComboRank}" : "";
score.text = $"{set.WinsA} - {set.WinsB}";
```

### Visuel (mannequin, VFX, sons)

```csharp
foreach (var e in set.Events)
    switch (e.Type)
    {
        case MatchEventType.Hit: vfx.Impact(e.Position, e.Amount); sfx.Hit(); break;
        case MatchEventType.PerfectGuard: vfx.Spark(e.Position); break;
        case MatchEventType.GuardBroken: vfx.GuardShatter(e.Position); vibrate(); break;
        case MatchEventType.ProjectileSpawned: projectiles[e.ProjectileId] = Spawn(e.TechniqueId, e.Position); break;
        case MatchEventType.ProjectileDestroyed: Despawn(projectiles, e.ProjectileId, e.Reason); break;
        case MatchEventType.ZoneTriggered: vfx.Shockwave(e.Position, e.Amount); break;
        case MatchEventType.Substitution: vfx.Puff(e.Position); break;
    }
foreach (var p in set.Match.Projectiles) if (p.Alive) projectiles[p.Id].position = ToVector3(p.Position);
animator.SetPose(model.State, model.Phase, model.StateTime, model.ComboIndex, model.ActiveTechnique?.Kind);
if (model.TeleportedThisTick) { cc.enabled = false; transform.position = ToVector3(model.Position); cc.enabled = true; }
```

### Timeline d'ultime

```csharp
if (!playing && m.CinematicActive)
{
    playing = true;
    var director = timelines[m.CinematicTechniqueId];          // une Timeline par ultime
    director.time = 0; director.Play();                       // durée = m.CinematicDuration
    BindActors(m.Get(m.CinematicOwner), m.Get(m.CinematicVictim));
}
if (playing && !m.CinematicActive) { playing = false; director.Stop(); }  // dégâts déjà appliqués (CinematicEnded)
// Facultatif : caler la Timeline sur la simulation : director.time = m.CinematicTime;
```

### Réseau (hôte autoritaire)

- Montant : sérialiser les 11 champs de `FighterIntent` (2 floats + 9 bits). `AttackHeld` et `GuardHeld` sont des
  états, les autres des fronts : côté client, accumuler les fronts entre deux envois pour ne pas en perdre.
- Descendant (30 Hz) : par combattant les champs de `FighterView` + `ComboIndex` ; par match `Phase`, `TimeLeft`,
  `Winner`, `CinematicActive/Owner/Time/TechniqueId`, la liste des projectiles vivants (`Id`, `Owner`, `TechniqueId`,
  `Position`), `SetModel.Round/WinsA/WinsB/Phase` ; et les `MatchEvent` du tick (pour les VFX/sons du client).
- La simulation est déterministe (aucun aléa dans le noyau hors `SimpleAi` seedée) : un enregistrement des intentions
  rejoue le combat.

### IA (vague 2, `Core/Ai`)

```csharp
public FighterIntent Sample(in FighterView self, in FighterView foe, float dt)
{
    var i = new FighterIntent();
    float d = Planar.Distance(self.Position, foe.Position);
    if (foe.IsWindingUp && d < self.AttackReach + 1f) i.GuardHeld = true;          // tap juste avant l'impact = parfaite
    else if (self.State == FighterState.Hitstun && self.Energy > 40f) i.SubstitutePressed = true;
    else if (self.UltimateReady && d < self.AttackReach) i.UltimatePressed = true;
    else if (d > 6f && self.TechniqueReady(0)) i.Technique1Pressed = true;
    else if (d < self.AttackReach) { i.AttackPressed = true; i.AttackHeld = foe.IsGuarding; } // lourd contre la garde
    else i.MoveY = 1f;
    return i;
}
```

Pour connaître les techniques (portée, type), garder la `CharacterData` du combattant (`Roster.Get(id)`) à côté de la vue.
`SimpleAi` reste l'IA P0 minimale (techniques et ultime occasionnels).

### Histoire / progression

```csharp
var hero = Roster.Get(Roster.Kevin).CreateFighter(new Planar(0f, -3f));
hero.SetTechnique(2, Roster.FindTechnique("sora_t1"));      // ou une TechniqueDef d'arbre de compétences
var boss = Roster.Get(Roster.GardienNoyau).CreateFighter(new Planar(0f, 3f));
var set = new SetModel(hero, boss, SetRules.Story);
// boss.PhaseTwoReached / événement PhaseTwo : déclencher la nouvelle attaque télégraphiée.
// Fin : set.SetWinner, hero.BestComboRank, hero.DamageDealt, hero.PerfectGuards… pour l'XP.
```

## 10. Limites connues

- Pas de combat aérien (décision du plan) ; le « lanceur » est une projection au sol.
- Esquive parfaite (dash latéral, GDD 3.6, enseignée au tutoriel de l'arc 3) et charge volontaire d'énergie
  (`FighterIntent.ChargeHeld`, bouton dédié « KI », GDD 3.4) : faites dans le noyau, branchement Unity dans
  `docs/a-faire-mac.md`. La forme libérée et le buff d'aura existent pour le héros seulement (section 11).
- Les techniques de l'arbre du héros vivent dans `HeroTechniques` ; leurs effets de compétence dans `HeroSkillEffects` (section 11).
- Un seul coup par technique (pas de multi-touches type Gatling) ; un projectile ne poursuit pas sa cible.
- Le visuel Unity doit honorer `TeleportedThisTick` et la `PlayerIntentSource` doit remplir `AttackHeld` et les
  nouveaux boutons ; tant que ce n'est pas fait, le jeu P0 compile et tourne à l'identique côté joueur.
- Équilibrage : les valeurs des fiches ont été réglées par simulations IA contre IA (Normal : 46 à 58 % de victoires par personnage, aucune paire au-delà de 70/30 mesuré) ; voir la section « Équilibrage des données du roster » de `Core/Ai/README.md`. Kevin (héros) garde la fiche Polyvalent de base.

## 11. Compétences du héros (`HeroSkillEffects`)

Ajouté le 1er novembre 2026 par l'agent hero-skills. `HeroSkillEffects` (C# pur, `Core/HeroSkillEffects.cs`) donne un
effet réel en combat à chaque compétence de l'arbre (`Core/Progression/SkillTree.cs`). Le héros est préparé **une fois,
avant le combat** ; ensuite tout est simulé par `FighterModel` (déterministe, aucune allocation par tick).

```csharp
HeroSkillEffects.Apply(hero, profile);                                   // raccourci : profil complet
HeroSkillEffects.Apply(hero, profile.UnlockedSkills, profile.ComputeModifiers());
```

- **Idempotent** : les réglages touchés sont capturés au premier appel et recalculés depuis ces valeurs d'origine ;
  rappeler `Apply` avec moins de compétences retire les effets absents. Remet PV au max et énergie à l'énergie de départ.
- Le héros doit avoir ses propres réglages (`CharacterData.CreateFighter` les clone). L'ultime partagé du roster n'est
  jamais modifié : `Apply` pose une copie (même id) quand il faut l'altérer.
- Sans `Apply`, un combattant garde exactement son comportement d'avant (IA, versus, réseau) : tous les nouveaux
  réglages valent leur neutre par défaut.
- `default(StatModifiers)` (multiplicateurs à 0) est traité comme neutre.

### Ce que fait chaque compétence

| Compétence | Effet en combat | Nombres |
|---|---|---|
| `pv_plus_N` | PV max × `StatModifiers.HpMultiplier` | +8 / +8 / +10 % |
| `energie_plus_N` | Énergie max × `EnergyMultiplier` | +10 / +10 / +15 % |
| `degats_plus_N` | `FighterModel.DamageMultiplier` : tous les dégâts infligés (coups, techniques, projectiles via `CombatResolver.Deliver` ; l'ultime via sa copie) | +5 / +5 / +8 % |
| `noyau_tir`, `noyau_frappe`, `souffle_eclair`, `encre_doubles`, `maree_courant` | Techniques équipables (`HeroTechniques`), rien de plus | — |
| `esquive` | Coût de substitution −25 % ; dash : endurance × 0,85 | 25 → 18,75 ; 35 → 29,75 |
| `encre_substitution` | Coût de substitution −40 % (multiplicatif avec l'esquive, plancher 8) ; appui de substitution mémorisé 0,30 s (au lieu de 0,18 s) ; substitution possible aussi en **garde brisée** | 25 → 15 ; avec esquive 11,25 |
| `souffle_aura` | La technique `souffle_aura` (zone) lance en plus un **buff** à l'ouverture de sa fenêtre : dégâts +15 %, régénération d'énergie × 1,5, aura visible. Relancer remet la durée au maximum | 6 s |
| `resonance_liberee` | Hors forme libérée, l'emplacement lance la **libération** (`HeroTechniques.BladeRelease` : zone 2,2 m, 40 dégâts, recul 7, coût 45, même id). À l'ouverture de sa fenêtre : **forme libérée** (vitesse de déplacement et de dash +12 %, dégâts +20 %, chaîne légère qui perce 25 % de la garde). En forme libérée, l'emplacement tire l'**onde de lame** (projectile, coût 35) | 8 s |
| `Marée_garde` | Fenêtre de garde parfaite 120 → 200 ms ; attaquant repoussé × 1,5 et étourdi +0,1 s | recul 6 → 9 ; stagger 0,3 → 0,4 s |
| `maree_courant` | En plus de la ruée : coup lourd recul × 1,5 (projette plus loin) | 7 → 10,5 |
| `noyau_forme_finale` | Passif : énergie de départ 40, jauge d'ultime +20 % plus vite (infligés et reçus). Ultime étendu : dégâts × 1,25, cinématique +1 s (imblocable, jamais mortel à PV pleins comme avant). `HasFinalForm` | ultime Kevin 320 → 400 ; 3,5 → 4,5 s |

Cumul des dégâts (hors ultime) : `OutgoingDamageScale = DamageMultiplier × 1,15 (aura) × 1,20 (forme libérée)`,
appliqué à chaque coup dans `CombatResolver.Deliver` (un projectile prend le multiplicateur du lanceur au moment du
contact). Les buffs temporaires ne s'appliquent pas à l'ultime. La zone de l'aura et celle de la libération profitent
de leur propre buff (lancé à l'ouverture de leur fenêtre, juste avant la résolution).

### Lecture d'état (HUD, visuel, réseau)

| Membre | Où | Sens |
|---|---|---|
| `AuraActive`, `AuraTimeLeft` | `FighterModel`, `FighterView`, `NetFighterState` | Buff d'aura en cours, temps restant (s) |
| `IsReleased`, `ReleasedTimeLeft` | idem | Forme libérée en cours, temps restant (s) |
| `HasFinalForm` | idem | Forme finale acquise |
| `DamageMultiplier`, `OutgoingDamageScale`, `SpeedScale` | `FighterModel` | Multiplicateurs courants |
| `EffectiveTechnique(slot)` | `FighterModel` | Technique que lancerait l'emplacement maintenant (libération ou onde) : libellé et coût du bouton |

Les minuteurs sont gelés pendant une cinématique d'ultime (comme le reste de la simulation) ; les formes temporaires
se terminent à l'échéance, au K.O. (tick suivant) et à `ResetForRound` (avec événement de fin).

### Événements (`MatchEventType`, ajoutés en fin d'enum)

| Type | Données |
|---|---|
| `BuffStarted` | `Fighter`, `TechniqueId = "souffle_aura"`, `Amount` = durée (6) ; réémis si relancé |
| `BuffEnded` | `Fighter`, `TechniqueId = "souffle_aura"` |
| `FormReleased` | `Fighter`, `TechniqueId = "resonance_liberee"`, `Amount` = durée (8) |
| `FormEnded` | `Fighter`, `TechniqueId = "resonance_liberee"` |

La libération émet aussi `TechniqueStarted` (id `resonance_liberee`, donc une étape de tutoriel `UseTechnique`
la compte) et `ZoneTriggered` (onde de choc).

### Réseau

`NetFighterState` porte les cinq champs en **format 3**, à la fin du bloc combattant (1 octet de drapeaux + 2 floats,
lus sous `r.Has(...)`) : un lecteur ancien les ignore, un écrivain ancien donne des valeurs neutres.

### Nouveaux réglages (`FighterStats`, neutres par défaut)

`SubstituteBufferSeconds` (0 = `InputBufferSeconds`) et `SubstituteFromGuardBroken` (faux), posés par
`encre_substitution`.

