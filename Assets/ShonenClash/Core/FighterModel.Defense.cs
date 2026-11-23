using System;

namespace ShonenClash.Core
{
    /// <summary>Coups reçus (garde, garde parfaite, esquive parfaite, dégressivité), étourdissement, substitution, projection et relevée.</summary>
    public sealed partial class FighterModel
    {
        void DoSubstitute()
        {
            Energy -= Stats.SubstituteEnergyCost;
            _bufferedSubstitute = -1f;
            Position = _targetPos + Facing * Stats.SubstituteBehindDistance;
            TeleportedThisTick = true;
            _knockback = Planar.Zero;
            Velocity = Planar.Zero;
            Enter(FighterState.Substitute);
            InvulnerableTime = Stats.SubstituteInvulnerableSeconds;
            Substitutions++;
            Emit(MatchEventType.Substitution, null, -1, Position);
        }

        void GetUp(bool quick)
        {
            Enter(FighterState.Neutral);
            InvulnerableTime = Stats.GetUpInvulnerableSeconds;
            Emit(MatchEventType.GetUp, null, -1, Position, quick ? 1f : 0f);
        }

        void EnterKnockdown()
        {
            Enter(FighterState.Knockdown);
            Knockdowns++;
            Emit(MatchEventType.Knockdown);
        }

        /// <summary>Applique un coup reçu (API P0). <paramref name="fromAttackerDir"/> : direction unitaire attaquant → défenseur.</summary>
        public HitOutcome ReceiveHit(float damage, Planar fromAttackerDir, float knockbackSpeed) =>
            ReceiveHit(new HitInfo { Damage = damage, Knockback = knockbackSpeed }, fromAttackerDir);

        /// <summary>Applique un coup reçu. <paramref name="fromAttackerDir"/> : direction unitaire attaquant → défenseur.</summary>
        public HitOutcome ReceiveHit(in HitInfo hit, Planar fromAttackerDir)
        {
            LastHitDamage = 0f;
            LastHitComboIndex = 0;
            if (!IsAlive || IsInvulnerable || InCinematic) return HitOutcome.Miss;

            if (InPerfectDodgeWindow && !hit.Unblockable)
            {
                PerfectDodges++;
                AddEnergy(Stats.EnergyOnPerfectDodge);
                return HitOutcome.PerfectDodge;
            }

            bool facingAttacker = Planar.Dot(Facing, -fromAttackerDir) > 0f;
            if (State == FighterState.Guard && facingAttacker && !hit.Unblockable)
            {
                if (_guardPressedAgo <= Stats.PerfectGuardWindow + 1e-4f)
                {
                    AddEnergy(Stats.EnergyOnPerfectGuard);
                    PerfectGuards++;
                    HitsBlocked++;
                    return HitOutcome.PerfectGuard;
                }

                float pierce = Clamp(hit.GuardPierce, 0f, 1f);
                float factor = Stats.GuardDamageFactor + (1f - Stats.GuardDamageFactor) * pierce;
                float blocked = hit.Damage * factor;
                ApplyDamage(blocked);
                LastHitDamage = blocked;
                _knockback = fromAttackerDir * Stats.GuardPushback;
                HitsBlocked++;
                AddEnergy(Stats.EnergyOnBlockTaken);
                GainUltimate(blocked * Stats.UltimatePerDamageTaken);
                if (Hp <= 0f) { Enter(FighterState.Dead); return HitOutcome.Killed; }

                GuardGauge += (hit.Damage + hit.GuardFill) * Stats.GuardFillPerDamage;
                if (GuardGauge >= Stats.GuardGaugeMax)
                {
                    GuardGauge = 0f;
                    GuardBreaksSuffered++;
                    Enter(FighterState.GuardBroken);
                    return HitOutcome.GuardBroken;
                }
                return HitOutcome.Blocked;
            }

            int n = (State == FighterState.Hitstun || State == FighterState.GuardBroken) ? ComboHitsTaken + 1 : 1;
            float scale = hit.Unscaled ? 1f : ComboScale(n);
            if (State == FighterState.Charge) scale *= Stats.ChargeDamageTakenFactor;
            float dmg = hit.Damage * scale;
            ApplyDamage(dmg);
            LastHitDamage = dmg;
            LastHitComboIndex = n;
            _knockback = fromAttackerDir * hit.Knockback;
            HitsTaken++;
            AddEnergy(Stats.EnergyOnHitTaken);
            GainUltimate(dmg * Stats.UltimatePerDamageTaken);
            if (Hp <= 0f) { Enter(FighterState.Dead); return HitOutcome.Killed; }

            // Coupure anti-boucle : au-delà du seuil, la touche projette au sol (invulnérable), le combo s'arrête.
            if (hit.Knockdown || n >= Stats.ComboCutoffHits) EnterKnockdown();
            else
            {
                Enter(FighterState.Hitstun);
                ComboHitsTaken = n;
                _stunDuration = Stats.HitstunDuration;
            }
            return HitOutcome.Hit;
        }

        /// <summary>Multiplicateur de dégâts de la n-ième touche d'un combo (1 = première).</summary>
        public float ComboScale(int n) =>
            Math.Max(Stats.ComboMinScale, 1f - Stats.ComboDecayPerHit * Math.Max(0, n - 1));

        /// <summary>Étourdit sans dégâts (attaquant repoussé par une garde parfaite).</summary>
        public void Stagger(float seconds, Planar push)
        {
            if (!IsAlive || InCinematic) return;
            _knockback = push;
            Enter(FighterState.Hitstun);
            _stunDuration = seconds;
        }
    }
}
