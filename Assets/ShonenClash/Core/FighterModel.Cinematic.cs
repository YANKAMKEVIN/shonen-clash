using System;

namespace ShonenClash.Core
{
    /// <summary>Cinématique d'ultime, pilotée par MatchModel : gel des deux combattants, fin avec ou sans dégâts.</summary>
    public sealed partial class FighterModel
    {
        internal void BeginCinematicOwner(TechniqueDef ultimate)
        {
            // Second ultime d'un échange lancé par un combattant que le premier vient de mettre K.O. : il passe quand
            // même, mais son lanceur reste à terre (état Dead).
            if (IsAlive)
            {
                Enter(FighterState.Ultimate);
                ActiveTechnique = ultimate;
                ActiveTechniqueSlot = UltimateSlot;
                Phase = AttackPhase.Active;
            }
            InCinematic = true;
            _knockback = Planar.Zero;
            Freeze();
        }

        internal void BeginCinematicVictim()
        {
            Enter(FighterState.Hitstun);
            _stunDuration = float.MaxValue;
            InCinematic = true;
            _knockback = Planar.Zero;
            Freeze();
        }

        internal void EndCinematicOwner()
        {
            InCinematic = false;
            UltimatesLanded++;
            if (IsAlive) Enter(FighterState.Neutral);
        }

        /// <summary>
        /// Échange d'ultimes : le lanceur du second, renversé par le premier juste avant sa propre cinématique, reprend
        /// sa chute (même recul, sans compter un second renversement).
        /// </summary>
        internal void ResumeKnockdown(Planar knockback)
        {
            if (!IsAlive) return;
            _knockback = knockback;
            Enter(FighterState.Knockdown);
        }

        /// <summary>Fin de cinématique sans effet (manche déjà décidée) : l'attaquant revient au neutre sans compter l'ultime.</summary>
        internal void CancelCinematicOwner()
        {
            InCinematic = false;
            if (IsAlive) Enter(FighterState.Neutral);
        }

        /// <summary>Fin de cinématique sans dégâts pour la victime : elle sort de l'étourdissement infini.</summary>
        internal void CancelCinematicVictim()
        {
            InCinematic = false;
            _stunDuration = 0f;
            if (IsAlive) Enter(FighterState.Neutral);
        }

        /// <summary>
        /// Dégâts de l'ultime en fin de cinématique : imblocables, non dégressifs, mais un ultime ne tue jamais
        /// un combattant qui était à PV pleins (il reste au moins 1 PV). Projette au sol.
        /// </summary>
        internal HitOutcome ApplyUltimateHit(float damage, Planar fromAttackerDir, float knockback)
        {
            InCinematic = false;
            LastHitDamage = 0f;
            LastHitComboIndex = 0;
            if (!IsAlive) return HitOutcome.Miss;
            int n = (State == FighterState.Hitstun || State == FighterState.GuardBroken) ? ComboHitsTaken + 1 : 1;
            float dmg = damage;
            if (Hp >= Stats.MaxHp - 1e-3f) dmg = Math.Min(dmg, Hp - 1f);
            dmg = Math.Max(0f, dmg);
            ApplyDamage(dmg);
            LastHitDamage = dmg;
            LastHitComboIndex = n;
            HitsTaken++;
            GainUltimate(dmg * Stats.UltimatePerDamageTaken);
            _knockback = fromAttackerDir * knockback;
            if (Hp <= 0f) { Enter(FighterState.Dead); return HitOutcome.Killed; }
            EnterKnockdown();
            return HitOutcome.Hit;
        }

        /// <summary>Annule la vitesse et les signaux du tick (combattant gelé par une cinématique).</summary>
        internal void Freeze()
        {
            Velocity = Planar.Zero;
            HitWindowOpened = false;
            TechniqueWindowOpened = false;
            GrabWindowOpened = false;
            TeleportedThisTick = false;
        }
    }
}
