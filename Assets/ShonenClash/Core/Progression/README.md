# Progression du héros (`ShonenClash.Core.Progression`)

C# pur (aucun `UnityEngine`, pas de réflexion, pas de `System.Text.Json`), déterministe, testé hors Unity
(`tests/ShonenClash.Tests/Progression*.cs`). Cadrage : GDD 2.2, 3.3, 5.1 et 5.2 ; identifiants : `docs/tech/plan-p1-p4.md`.

## Vue d'ensemble

| Type | Rôle |
|---|---|
| `PlayerProfile` | Tout l'état du joueur : niveau, XP, compétences, techniques équipées, histoire, stats, options |
| `XpCurve` | XP requise par niveau (1 à 40), conversions XP totale / niveau |
| `LevelCaps` | Plafond de niveau par chapitre (prologue 5, arc1 12, arc2 20, arc3 28, arc4 36, final 40) |
| `XpRewards` | XP d'un combat (`BattleResult` en entrée, `XpBreakdown` en sortie) |
| `SkillTree` / `SkillNode` | Arbre de compétences : contenu, points, déblocage, disponibilité, `StatModifiers` |
| `ChapterIds` | Identifiants et ordre des chapitres |
| `ISaveStore`, `InMemorySaveStore` | Stockage clé/valeur de texte (contrat du plan) et version mémoire pour les tests |
| `ProfileSerializer` | JSON écrit et lu à la main, tolérant, versionné |
| `ProfileRepository` | Charger / sauvegarder / réinitialiser, avec reprise sur profil corrompu |

## Règles à connaître

- **Niveau et plafond.** Le niveau est borné par le chapitre courant (`Story.CurrentChapter`). L'XP au-delà du plafond est
  **conservée** (`TotalXp`) mais ne fait pas monter : elle est libérée par `AdvanceChapter()`. `PendingLevels` et `BankedXp`
  disent ce qui attend.
- **Points de compétence.** 1 point par niveau gagné (39 au niveau 40). `SkillPointsAvailable = gagnés - dépensés`, calculé
  à partir des compétences débloquées : rien à synchroniser.
- **Compétences.** Elles s'ouvrent au passage d'arc (`SkillNode.UnlockChapter`), pas par le niveau seul, et demandent leurs
  prérequis. `noyau_tir` est offerte (coût 0). Tout l'arbre coûte 35 points, donc il est complet au niveau 40.
- **Techniques équipées.** 3 emplacements (T1, T2, T3). Un nouveau joueur a `noyau_tir` en T1. Les emplacements 0 et 1 sont
  ouverts d'emblée ; le 3e s'ouvre à l'arc 2 (Encre) ou dès que `encre_doubles` est débloquée. Seules les compétences
  marquées `IsTechnique` s'équipent (`noyau_tir`, `noyau_frappe`, `souffle_eclair`, `souffle_aura`, `encre_doubles`,
  `resonance_liberee`, `maree_courant`) ; `esquive`, `encre_substitution`, `Marée_garde`, `noyau_forme_finale` et les stats
  sont des passifs. Une technique qui vient d'être débloquée s'équipe d'elle-même dans le premier emplacement libre ouvert.
- **Rang de combo.** `ComboGrade` (D à S) est défini ici. Le noyau de combat a son propre calcul de rang : l'appelant
  convertit en `ComboGrade` au moment de construire le `BattleResult`.
- **Stats de l'arbre.** `profile.ComputeModifiers()` renvoie un `StatModifiers` (`HpMultiplier`, `EnergyMultiplier`,
  `DamageMultiplier`, 1,0 = aucun bonus). Le noyau de combat les applique : `MaxHp * HpMultiplier`, énergie max, dégâts infligés.

## XP d'un combat

Victoire : base 70, plus bonus de rang (D +0 %, C +10 %, B +25 %, A +45 %, S +70 %), plus bonus de PV restants (jusqu'à
+25 %), le tout multiplié par l'IA (facile 80 %, normal 100 %, difficile 130 %), plus 30 XP à la première victoire d'un nœud.
Défaite : 20 XP de consolation, ajustés par l'IA, sans bonus.

## Rythme de progression

La courbe (`XpCurve`) coûte 20 XP au niveau 1, monte de 30 XP par niveau jusqu'à 228 XP (niveau 8), reste à 228 jusqu'au
niveau 12, puis descend à 205 XP pour les arcs suivants. Total pour le niveau 40 : 7 464 XP. Elle est réglée avec
les combats et récompenses réels pour que le plafond de chaque chapitre tombe à peu près au boss :
prologue, niveau 5 au boss ; arc 1, niveau 9 à 11 avant le boss puis 12 au boss. `ProgressionPacingTests` rejoue ce
parcours (récompenses de nœuds de 150/250/300 XP comprises) ; les arcs 2 à 4 y sont une hypothèse à remplacer par le contenu réel.
Quand le contenu change (nombre de combats, récompenses), relancer ces tests et ajuster `XpCurve`/`XpRewards`.

## Compétences offertes par l'histoire

`profile.GrantSkill(id)` (récompense de nœud) débloque une compétence sans coût, sans prérequis ni condition d'arc, et
sans consommer de point de compétence (`GrantedSkills`, sauvegardées dans le profil). Une technique offerte s'équipe d'elle-même
dans un emplacement libre ouvert. Si la compétence avait été achetée, ses points sont rendus.

## Sauvegarde

- Clé unique `profile_v1` (`ProfileRepository.DefaultKey`). Le JSON contient `"version": 2`.
- Lecture tolérante : champs inconnus ignorés, champs manquants ou de mauvais type remplacés par les défauts d'un nouveau
  joueur, valeurs hors bornes corrigées (`PlayerProfile.Normalize()`). Seul un JSON mal formé est refusé.
- `Load()` ne renvoie jamais `null` : profil neuf si rien n'est sauvegardé (`Created`). Contenu corrompu : la copie de
  la sauvegarde précédente (`profile_v1_prev`, prise par chaque `Save()` si elle est lisible) est rendue
  (`RestoredFromBackup`), sinon profil neuf (`RecoveredFromCorruption`). Le contenu fautif est gardé dans 3 copies
  tournantes datées (`profile_v1_corrupt_1` à `_3`, date UTC sous `…_date`). `ProfileLoadResult.Message` donne le texte
  à afficher au menu. `Load()` n'écrit pas la clé principale : c'est le prochain `Save()` qui remplace le contenu corrompu.
- Migration : `ProfileSerializer.Migrate` amène un profil v1 en v2 (ajout des statistiques de versus `versus`, vides au départ). Une future v3 y ajoute son étape.

## Exemple d'usage côté Unity

Un `ISaveStore` sur `PlayerPrefs` (ou un fichier) à écrire dans `Game` :

```csharp
public sealed class PlayerPrefsSaveStore : ISaveStore
{
    public string Load(string key) => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;
    public void Save(string key, string value) { PlayerPrefs.SetString(key, value); PlayerPrefs.Save(); }
    public bool Has(string key) => PlayerPrefs.HasKey(key);
}
```

Démarrage :

```csharp
var repository = new ProfileRepository(new PlayerPrefsSaveStore());
ProfileLoadResult loaded = repository.Load();
PlayerProfile profile = loaded.Profile;
if (loaded.Status == ProfileLoadStatus.RecoveredFromCorruption)
    Debug.LogWarning("Sauvegarde illisible, copie dans " + loaded.BackupKey);
```

Appliquer l'arbre au héros au début d'un combat :

```csharp
StatModifiers mods = profile.ComputeModifiers();
heroStats.MaxHp *= mods.HpMultiplier;
// techniques : profile.EquippedTechniques[0..2] (ids "noyau_tir", ... ; null = emplacement vide)
```

Fin de combat, récompense, sauvegarde :

```csharp
var result = new BattleResult(won: match.Winner == 0, grade: ComboGrade.B,
    hpFraction: hero.Hp / hero.Stats.MaxHp, aiLevel: AiLevel.Normal, maxCombo: match.BestCombo);
BattleReport report = profile.RecordBattle("arc1_ambre_c2", result);

// Écran de résultat
// report.Xp.Base / RankBonus / HpBonus / AiAdjustment / FirstVictoryBonus / Total
// report.FirstVictory, report.NewBestRank
if (report.LevelUp.LeveledUp)
    ShowLevelUp(report.LevelUp.NewLevel, report.LevelUp.SkillPointsGained);
if (report.LevelUp.CappedByChapter)
    ShowHint("Niveau maximal du chapitre atteint : l'XP est conservée.");

if (result.Won) profile.Story.AdvanceNode();   // l'histoire avance
repository.Save(profile);
```

Fin de chapitre (nœud `ChapterEnd`) :

```csharp
LevelUpResult released = profile.AdvanceChapter();   // libère l'XP conservée sous l'ancien plafond
repository.Save(profile);
```

Écran de l'arbre de compétences :

```csharp
foreach (SkillNode node in SkillTree.All)
{
    SkillUnlockStatus status = SkillTree.Evaluate(profile, node.Id);
    // Ok = achetable ; AlreadyUnlocked = acquise ; ArcNotReached / PrerequisiteMissing = grisée ;
    // NotEnoughPoints = visible mais trop chère. node.Name / node.Description / node.Cost sont déjà en français.
}
label.text = $"Points : {profile.SkillPointsAvailable}";

if (profile.TryUnlockSkill("souffle_aura") == SkillUnlockStatus.Ok) repository.Save(profile);
// SkillTree.GetAvailable(profile) : arc atteint et prérequis remplis ; GetPurchasable : et abordables.
```

Équipement des techniques (entre deux combats) :

```csharp
for (int slot = 0; slot < PlayerProfile.SlotCount; slot++)
    slotButton[slot].interactable = profile.IsSlotUnlocked(slot);     // T3 verrouillé avant l'arc 2

EquipResult r = profile.EquipTechnique(slot: 1, "souffle_eclair");
// Ok, InvalidSlot, SlotLocked, SkillNotUnlocked, NotATechnique.
// Une technique déjà équipée ailleurs échange sa place avec l'occupant de l'emplacement visé.
profile.UnequipTechnique(2);
repository.Save(profile);
```

Options :

```csharp
profile.Options.VibrationEnabled = false;
profile.Options.ButtonScale = 1.2f;    // borné à 0,8 - 1,3
profile.Options.SfxVolume = 0.5f;      // borné à 0 - 1
repository.Save(profile);
```

Recommencer une partie : `profile = repository.Reset();`

## Limites connues

- Pas de réinitialisation des compétences (respec) : à ajouter si le besoin se confirme.
- Les valeurs d'équilibrage (courbe d'XP, primes, bonus de stats) sont des premières valeurs, à ajuster par simulation en vague 3.
- `Load()` ne protège pas contre une exception du `ISaveStore` (disque plein, accès refusé) : le `Save` côté Unity doit
  gérer ses erreurs d'E/S.
