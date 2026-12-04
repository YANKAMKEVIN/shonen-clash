using ShonenClash.Core;
using ShonenClash.Core.Ux;
using ShonenClash.Game.Art;
using ShonenClash.Game.Audio;
using UnityEngine;

namespace ShonenClash.Game.Combat
{
    /// <summary>
    /// Traduit les <see cref="MatchEvent"/> du noyau en retours : VFX d'impact (<see cref="HitVfx"/>), sons
    /// (<see cref="AudioDirector"/>, table de Audio/README.md), vibrations, réactions du mannequin, messages du HUD.
    /// Utilisé tel quel par l'hôte (événements du tick) et par le client PvP (événements reçus du réseau).
    /// Compétences du héros : <c>BuffStarted</c> (aura de Souffle), <c>FormReleased</c> / <c>FormEnded</c> (forme libérée) donnent
    /// les retours ponctuels ; le look qui dure (aura, lame, couleur d'énergie) suit l'état dans <see cref="FighterController"/>.
    /// Aucune allocation : les événements sont des structs, les textes du HUD sont des constantes.
    /// </summary>
    public sealed class CombatEventRouter
    {
        readonly MatchManager _match;
        int _lightAlternate;

        /// <summary>Compteurs pour l'autotest et le résumé de fin.</summary>
        public int TechniquesStarted { get; private set; }
        public int UltimatesStarted { get; private set; }
        public int UltimatesLanded { get; private set; }
        public int ProjectilesSpawned { get; private set; }

        /// <summary>Directeur du ressenti (hit-stop, caméra) : reçoit chaque événement après les VFX et les sons.</summary>
        public FeelDirector Feel { get; }

        public CombatEventRouter(MatchManager match)
        {
            _match = match;
            Feel = FeelDirector.Create(match);
        }

        public void ResetCounters()
        {
            TechniquesStarted = UltimatesStarted = UltimatesLanded = ProjectilesSpawned = 0;
        }

        static readonly Color GuardBlue = new Color(0.3f, 0.65f, 1f);
        static readonly Color GuardIce = new Color(0.65f, 0.95f, 1f);

        public void Dispatch(in MatchEvent e)
        {
            HitVfx vfx = HitVfx.Instance;
            FeelVfx feelVfx = FeelSettings.Active ? FeelVfx.Instance : null;
            HudController hud = _match.Hud;
            FighterController actor = Fighter(e.Fighter);
            FighterController target = Fighter(e.Target);
            Color energy = actor != null ? actor.EnergyColor : Color.white;
            Vector3 at = ImpactPoint(e, target);
            bool heavyHit = false;

            switch (e.Type)
            {
                case MatchEventType.Hit:
                case MatchEventType.Killed:
                {
                    bool special = e.TechniqueId != null;
                    bool heavy = special || (actor != null && actor.State == FighterState.HeavyAttack) || e.Amount >= 50f || e.Type == MatchEventType.Killed;
                    heavyHit = heavy;
                    if (target != null) target.NotifyHit(false, heavy ? 1f : 0.7f);
                    if (actor != null) actor.NotifyStrikeLanded();
                    if (vfx != null) vfx.Hit(at, energy, heavy);
                    bool projectile = special && Visual.MannequinActionMapper.TechniqueKindOf(e.TechniqueId) == TechniqueKind.Projectile;
                    if (projectile && vfx != null && FeelSettings.Active)
                    {
                        // Impact de projectile plus lisible : grand flash du cœur d'énergie et anneau vertical.
                        vfx.Flash(at, CombatPalette.CoreOf(energy), 3.2f, 0.24f);
                        vfx.Shockwave(Ground(at), CombatPalette.CoreOf(energy), 2.8f, 0.3f);
                    }
                    if (projectile)
                        AudioDirector.Sfx(SfxId.ProjectileHit);
                    else if (heavy) AudioDirector.Sfx(SfxId.HeavyHit);
                    else
                    {
                        bool last = actor != null && actor.Model != null && actor.Model.ComboIndex >= 2;
                        AudioDirector.Sfx(last ? SfxId.LightHit3 : (_lightAlternate++ & 1) == 0 ? SfxId.LightHit1 : SfxId.LightHit2);
                    }
                    if (e.Type == MatchEventType.Killed) AudioDirector.Sfx(SfxId.Ko, 1f, 0f);
                    // Un coup reçu vibre plus fort qu'un coup donné, un coup lourd plus fort qu'un léger (HapticPatterns).
                    if (IsLocal(e.Target)) Haptics.Play(e.Type == MatchEventType.Killed ? HapticEvent.KoTaken : heavy ? HapticEvent.HeavyHitTaken : HapticEvent.LightHitTaken);
                    else if (IsLocal(e.Fighter)) Haptics.Play(heavy ? HapticEvent.HeavyHitDealt : HapticEvent.LightHitDealt);
                    break;
                }

                case MatchEventType.Blocked:
                    if (target != null) target.NotifyHit(true, 0.6f);
                    if (actor != null) actor.NotifyStrikeLanded();
                    if (vfx != null) vfx.Flash(at, new Color(0.45f, 0.95f, 1f), 1.1f, 0.14f);
                    AudioDirector.Sfx(SfxId.Blocked);
                    break;

                case MatchEventType.PerfectGuard:
                    if (target != null) target.NotifyHit(true, 0.3f);
                    if (actor != null) actor.NotifyStrikeLanded();
                    if (vfx != null)
                    {
                        vfx.Flash(at, Color.white, 2.2f, 0.22f);
                        vfx.Shockwave(Ground(at), new Color(0.6f, 1f, 1f), 2.4f, 0.35f);
                        if (FeelSettings.Active)
                        {
                            // Éclat bleu + « PARÉ ».
                            vfx.Flash(at, GuardBlue, 3.4f, 0.28f);
                            vfx.Onomatopoeia(at + Vector3.up * 0.7f, OnomatopoeiaKind.Pare, GuardIce, 1.1f);
                        }
                    }
                    if (feelVfx != null) feelVfx.Shards(at, GuardIce, FeelSettings.PerfectGuardShards, 4.5f, 0.18f);
                    AudioDirector.Sfx(SfxId.PerfectGuard);
                    if (hud != null) hud.ShowCallout(e.Target, "GARDE PARFAITE");
                    break;

                case MatchEventType.GuardBroken:
                    if (target != null) target.NotifyHit(false, 1f);
                    if (vfx != null)
                    {
                        vfx.Flash(at, new Color(0.6f, 1f, 1f), 2.6f, 0.25f);
                        vfx.Onomatopoeia(at + Vector3.up * 0.6f, OnomatopoeiaKind.Krak, new Color(0.7f, 1f, 1f), 1.2f);
                    }
                    // La garde vole en éclats.
                    if (feelVfx != null) feelVfx.Shards(at, GuardIce, FeelSettings.GuardBreakShards, 7f, 0.32f);
                    AudioDirector.Sfx(SfxId.GuardBreak);
                    if (hud != null) hud.ShowCallout(e.Target, "GARDE BRISÉE");
                    if (IsLocal(e.Target) || IsLocal(e.Fighter)) Haptics.Play(HapticEvent.GuardBroken);
                    break;

                case MatchEventType.Knockdown:
                    if (vfx != null && actor != null) vfx.Shockwave(actor.transform.position, new Color(0.85f, 0.8f, 0.7f), 1.6f, 0.4f);
                    break;

                case MatchEventType.HeavyStarted:
                    if (actor != null) actor.BurstAura(0.25f);
                    AudioDirector.Sfx(SfxId.Whoosh, 0.5f);
                    break;

                case MatchEventType.TechniqueStarted:
                    TechniquesStarted++;
                    if (actor != null) actor.BurstAura(0.45f);
                    AudioDirector.Sfx(SfxId.EnergyCharge, 0.45f);
                    break;

                case MatchEventType.ZoneTriggered:
                {
                    Vector3 c = CombatPalette.ToVector3(e.Position, 0.05f);
                    float radius = e.Amount > 0.1f ? e.Amount : 3f;
                    if (vfx != null)
                    {
                        vfx.Shockwave(c, energy, radius, 0.5f);
                        vfx.Flash(c + Vector3.up * 1f, CombatPalette.CoreOf(energy), radius * 0.8f, 0.25f);
                    }
                    AudioDirector.Sfx(SfxId.ProjectileHit, 0.8f);
                    break;
                }

                case MatchEventType.RushStarted:
                    AudioDirector.Sfx(SfxId.Dash);
                    break;

                case MatchEventType.ProjectileSpawned:
                    ProjectilesSpawned++;
                    // Éclair de départ à la main du lanceur : on voit d'où part le tir.
                    if (vfx != null && actor != null && FeelSettings.Active)
                        vfx.Flash(actor.HandPosition, CombatPalette.CoreOf(energy), 1.6f, 0.16f);
                    AudioDirector.Sfx(SfxId.ProjectileFire);
                    break;

                case MatchEventType.ProjectileDestroyed:
                    // Touche / garde : l'impact est déjà joué par Hit / Blocked. Ici : choc entre projectiles, fin de portée.
                    if (e.Reason == ProjectileEndReason.Clashed || e.Reason == ProjectileEndReason.OutOfRange || e.Reason == ProjectileEndReason.OutOfArena)
                    {
                        Vector3 p = CombatPalette.ToVector3(e.Position, ProjectileView.FlightHeight);
                        if (_match.Projectiles != null && _match.Projectiles.TryGetPosition(e.ProjectileId, out Vector3 vp)) p = vp;
                        if (vfx != null) vfx.Flash(p, CombatPalette.CoreOf(energy), e.Reason == ProjectileEndReason.Clashed ? 2.4f : 1.2f, 0.2f);
                        if (e.Reason == ProjectileEndReason.Clashed) AudioDirector.Sfx(SfxId.ProjectileHit);
                    }
                    break;

                case MatchEventType.UltimateStarted:
                    UltimatesStarted++;
                    if (actor != null) actor.BurstAura(0.6f);
                    AudioDirector.Sfx(SfxId.EnergyCharge, 0.9f, 0f);
                    break;

                case MatchEventType.UltimateMissed:
                    if (hud != null) hud.ShowCallout(e.Fighter, "RATÉ !");
                    break;

                case MatchEventType.CinematicStarted:
                    UltimatesLanded++;
                    // Bandeau, caméra et ralenti : UltimateDirector (lit l'état du modèle ou l'état externe).
                    break;

                case MatchEventType.CinematicEnded:
                    if (target != null) target.NotifyHit(false, 1f);
                    if (vfx != null && target != null)
                    {
                        vfx.Flash(target.ChestPosition, Color.white, 3.6f, 0.3f);
                        vfx.Shockwave(target.transform.position, energy, 5f, 0.6f);
                    }
                    AudioDirector.Sfx(SfxId.UltimateHit, 1f, 0f);
                    if (IsLocal(e.Target) || IsLocal(e.Fighter)) Haptics.Play(HapticEvent.UltimateHit);
                    break;

                case MatchEventType.Substitution:
                    if (vfx != null && actor != null)
                    {
                        Color smoke = new Color(0.85f, 0.85f, 0.9f);
                        vfx.Flash(actor.LastTeleportFrom + Vector3.up * 1f, smoke, 1.8f, 0.25f);
                        vfx.Flash(CombatPalette.ToVector3(e.Position, 1f), smoke, 1.4f, 0.2f);
                        if (FeelSettings.Active)
                            vfx.Onomatopoeia(actor.LastTeleportFrom + Vector3.up * (actor.Height + 0.2f), OnomatopoeiaKind.Pouf, smoke, 1f);
                    }
                    // « Pouf » : la silhouette laissée sur place s'estompe.
                    if (feelVfx != null && actor != null) feelVfx.Ghost(actor.LastTeleportFrom, actor.Height, actor.EnergyColor);
                    AudioDirector.Sfx(SfxId.Substitution);
                    if (hud != null) hud.ShowCallout(e.Fighter, "SUBSTITUTION");
                    break;

                // --- Compétences du héros : le look suivi par l'état est dans FighterController ; ici les retours ponctuels ---
                case MatchEventType.BuffStarted:
                    // Aura de Souffle : montée d'énergie, onde dorée au sol, éclat violet (réémis si relancé).
                    if (vfx != null && actor != null)
                    {
                        vfx.Shockwave(actor.transform.position, Visual.CharacterLook.HeroForms.AuraGold, 3.2f, 0.45f);
                        vfx.Flash(actor.ChestPosition, CombatPalette.CoreOf(Visual.CharacterLook.HeroForms.AuraViolet), 2.6f, 0.22f);
                    }
                    AudioDirector.Sfx(SfxId.EnergyCharge, 0.85f);
                    if (hud != null) hud.ShowCallout(e.Fighter, "AURA DE SOUFFLE");
                    if (IsLocal(e.Fighter)) Haptics.Play(HapticEvent.AuraBuff);
                    break;

                case MatchEventType.BuffEnded:
                    // Le fondu doux de l'aura est fait par le contrôleur ; rien de bruyant ici.
                    break;

                case MatchEventType.FormReleased:
                {
                    // Forme libérée : grand flash bleu, onde au sol, « ÉCLAT ! », éclats de la lame qui se forme, allumage de la lame.
                    Color blue = Visual.CharacterLook.HeroForms.SpiritBlue;
                    Color ice = Visual.CharacterLook.HeroForms.SpiritIce;
                    if (actor != null)
                    {
                        actor.NotifyFormReleased();
                        if (vfx != null)
                        {
                            vfx.Flash(actor.ChestPosition, Color.white, 3.8f, 0.3f);
                            vfx.Flash(actor.HandPosition, ice, 2.4f, 0.26f);
                            vfx.Shockwave(actor.transform.position, blue, 4.2f, 0.55f);
                            if (FeelSettings.Active)
                                vfx.Onomatopoeia(actor.transform.position + Vector3.up * (actor.Height + 0.35f), OnomatopoeiaKind.Eclat, ice, 1.25f);
                        }
                        if (feelVfx != null) feelVfx.Shards(actor.HandPosition, ice, 10, 4.5f, 0.2f);
                    }
                    AudioDirector.Sfx(SfxId.PerfectGuard, 0.7f);
                    AudioDirector.Sfx(SfxId.EnergyCharge, 0.8f);
                    if (hud != null) hud.ShowCallout(e.Fighter, "FORME LIBÉRÉE");
                    if (Feel != null) Feel.Shake(0.3f);
                    if (IsLocal(e.Fighter)) Haptics.Play(HapticEvent.FormReleased);
                    break;
                }

                case MatchEventType.FormEnded:
                    // Retour à la normale : la lame se dissout (petit éclat bleu à la main), souffle discret.
                    if (vfx != null && actor != null)
                        vfx.Flash(actor.HandPosition, Visual.CharacterLook.HeroForms.SpiritIce, 1.4f, 0.2f);
                    AudioDirector.Sfx(SfxId.Whoosh, 0.4f);
                    break;

                case MatchEventType.ComboEnded:
                    if (hud != null) hud.ShowComboResult(e.Fighter, e.Hits, e.Rank);
                    break;

                case MatchEventType.PhaseTwo:
                    if (actor != null) actor.SetPhaseTwoAura(true);
                    if (vfx != null && actor != null) vfx.Shockwave(actor.transform.position, energy, 4f, 0.6f);
                    AudioDirector.Sfx(SfxId.EnergyCharge, 1f, 0f);
                    if (hud != null) hud.ShowBanner("PHASE 2", 1.2f);
                    break;

                case MatchEventType.SuddenDeathStarted:
                    if (hud != null) hud.ShowBanner("MORT SUBITE", 1.5f);
                    AudioDirector.Sfx(SfxId.RoundStart, 0.8f, 0f);
                    break;

                case MatchEventType.FightStarted:
                    if (hud != null) hud.ShowBanner("COMBAT !", 0.9f);
                    AudioDirector.Sfx(SfxId.RoundStart, 1f, 0f);
                    break;

                case MatchEventType.RoundFinished:
                {
                    MatchModel m = _match.Model;
                    bool ko = m != null && m.WonByKo;
                    string text = e.Fighter < 0 ? "ÉGALITÉ" : ko ? "K.O. !" : "TEMPS ÉCOULÉ";
                    if (hud != null) hud.ShowBanner(text, 2f);
                    FighterController winner = Fighter(e.Fighter);
                    if (winner != null) winner.SetVictoryPose(true);
                    if (!ko) AudioDirector.Sfx(SfxId.Ko, 0.7f, 0f);
                    break;
                }

                case MatchEventType.RoundStarted:
                {
                    if (_match.P1 != null) { _match.P1.SetVictoryPose(false); _match.P1.SetPhaseTwoAura(false); }
                    if (_match.P2 != null) { _match.P2.SetVictoryPose(false); _match.P2.SetPhaseTwoAura(false); }
                    if (_match.Projectiles != null) _match.Projectiles.Clear();
                    if (FeelVfx.Instance != null) FeelVfx.Instance.Clear();
                    int round = Mathf.RoundToInt(e.Amount);
                    if (hud != null) hud.ShowBanner(RoundLabel(round), 1.1f);
                    break;
                }

                case MatchEventType.SetFinished:
                    _match.OnSetFinished();
                    break;
            }

            if (Feel != null) Feel.OnEvent(in e, heavyHit);
        }

        static string RoundLabel(int round)
        {
            switch (round)
            {
                case 1: return "MANCHE 1\n<size=64>PRÊT ?</size>";
                case 2: return "MANCHE 2\n<size=64>PRÊT ?</size>";
                case 3: return "MANCHE 3\n<size=64>PRÊT ?</size>";
                case 4: return "MANCHE 4\n<size=64>PRÊT ?</size>";
                case 5: return "MANCHE 5\n<size=64>PRÊT ?</size>";
                default: return "PRÊT ?";
            }
        }

        FighterController Fighter(int slot) => slot == 0 ? _match.P1 : slot == 1 ? _match.P2 : null;

        bool IsLocal(int slot) => slot >= 0 && _match.IsLocalSlot(slot);

        static Vector3 ImpactPoint(in MatchEvent e, FighterController target)
        {
            if (target != null) return target.ChestPosition;
            return CombatPalette.ToVector3(e.Position, 1.1f);
        }

        static Vector3 Ground(Vector3 p) => new Vector3(p.x, 0.05f, p.z);
    }
}
