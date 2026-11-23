using System;

namespace ShonenClash.Core
{
    /// <summary>Coups au corps à corps : chaîne légère, coup lourd, dash, saisie, crédit des coups portés et combos.</summary>
    public sealed partial class FighterModel
    {
        void TickAttack()
        {
            AttackStep step = CurrentStep;
            AttackPhase previous = Phase;
            float t = StateTime;
            Phase = PhaseAt(t, step.Startup, step.Active);

            if (previous == AttackPhase.Startup && Phase == AttackPhase.Active)
            {
                _strike = step;
                // Forme libérée : la chaîne légère perce une part de la garde.
                if (_releaseTime > 0f && _strike.GuardPierce < HeroSkillEffects.ReleasedLightGuardPierce)
                    _strike.GuardPierce = HeroSkillEffects.ReleasedLightGuardPierce;
                HitWindowOpened = true;
            }

            if (Phase != AttackPhase.Recovery) Velocity += Facing * step.Lunge;

            // Cancel : une technique, un ultime ou le coup lourd annulent la récupération d'un coup léger.
            if (Phase == AttackPhase.Recovery)
            {
                if (TryStartSpecial()) return;
                if (_bufferedHeavy > 0f) { StartHeavy(); return; }
            }

            bool canChain = ComboIndex + 1 < Stats.LightChain.Length;
            if (_bufferedAttack > 0f && canChain && Phase != AttackPhase.Startup)
            {
                _nextAttackQueued = true;
                _bufferedAttack = -1f;
            }

            if (Phase == AttackPhase.Recovery && previous == AttackPhase.Active && _nextAttackQueued)
            {
                StartAttack(ComboIndex + 1);
                return;
            }

            if (t >= step.Total)
            {
                if (_nextAttackQueued && canChain) StartAttack(ComboIndex + 1);
                else Enter(FighterState.Neutral);
            }
        }

        void TickHeavy()
        {
            AttackStep step = Stats.HeavyAttack;
            AttackPhase previous = Phase;
            Phase = PhaseAt(StateTime, step.Startup, step.Active);
            if (previous == AttackPhase.Startup && Phase == AttackPhase.Active)
            {
                _strike = step;
                HitWindowOpened = true;
            }
            if (Phase != AttackPhase.Recovery) Velocity += Facing * step.Lunge;
            if (Phase == AttackPhase.Recovery && TryStartSpecial()) return;
            if (StateTime >= step.Total) Enter(FighterState.Neutral);
        }

        void StartGrab()
        {
            _bufferedGrab = -1f;
            _bufferedAttack = -1f;
            _bufferedHeavy = -1f;
            _heavyTriggered = true; // garder ATK enfoncé après la saisie ne déclenche pas de coup lourd
            _grabConnected = false;
            Enter(FighterState.Grab);
            Phase = AttackPhase.Startup;
        }

        void TickGrab()
        {
            AttackPhase previous = Phase;
            Phase = PhaseAt(StateTime, Stats.GrabStartup, Stats.GrabActive);
            if (previous == AttackPhase.Startup && Phase == AttackPhase.Active) GrabWindowOpened = true;
            float recovery = _grabConnected ? Stats.GrabRecovery : Stats.GrabWhiffRecovery;
            if (StateTime >= Stats.GrabStartup + Stats.GrabActive + recovery) Enter(FighterState.Neutral);
        }

        /// <summary>La saisie de ce tick a pris (récupération courte) ; appelé par le match.</summary>
        internal void OnGrabLanded()
        {
            _grabConnected = true;
            GrabsLanded++;
        }

        /// <summary>Saisie cassée par une saisie simultanée : repoussé, retour au neutre.</summary>
        internal void BreakGrab(Planar push)
        {
            _knockback = push;
            Enter(FighterState.Neutral);
        }

        /// <summary>Saisissable : vivant, au sol, pas invulnérable, pas en cinématique, pas déjà étourdi par un coup.</summary>
        public bool CanBeGrabbed => IsAlive && !IsInvulnerable && !InCinematic && State != FighterState.Hitstun;

        void StartDash(Planar move)
        {
            Stamina -= Stats.DashStaminaCost;
            _dashDir = move.Magnitude > 0.2f ? move.Normalized : Facing;
            _dashLateral = Stats.PerfectDodgeWindow > 0f && Math.Abs(Planar.Dot(_dashDir, Facing.Right)) >= Stats.PerfectDodgeLateralMin;
            _bufferedDash = -1f;
            Enter(FighterState.Dash);
            // Le dash part dès le tick de l'appui, pas au suivant.
            Velocity += _dashDir * (Stats.DashSpeed * SpeedScale);
        }

        void StartAttack(int index)
        {
            ComboIndex = index;
            _nextAttackQueued = false;
            _bufferedAttack = -1f;
            Enter(FighterState.Attack);
            Phase = AttackPhase.Startup;
            Velocity += Facing * CurrentStep.Lunge;
        }

        void StartHeavy()
        {
            _bufferedHeavy = -1f;
            _bufferedAttack = -1f;
            Enter(FighterState.HeavyAttack);
            Phase = AttackPhase.Startup;
            Velocity += Facing * Stats.HeavyAttack.Lunge;
            Emit(MatchEventType.HeavyStarted);
        }

        /// <summary>Enregistre un coup porté (dégâts réellement appliqués, rang de la touche dans le combo du défenseur).</summary>
        public void RegisterLanded(HitOutcome outcome, float damageApplied, int defenderComboHits = 1, bool fromUltimate = false)
        {
            if (outcome == HitOutcome.Miss || outcome == HitOutcome.PerfectGuard || outcome == HitOutcome.PerfectDodge) return;
            HitsLanded++;
            DamageDealt += damageApplied;
            if (outcome == HitOutcome.Hit || outcome == HitOutcome.Killed)
            {
                AddEnergy(Stats.EnergyOnHitDealt);
                if (defenderComboHits <= 1) EndCombo();
                ComboCount = Math.Max(1, defenderComboHits);
                ComboDamage += damageApplied;
            }
            else AddEnergy(Stats.EnergyOnBlockDealt);
            if (!fromUltimate) GainUltimate(damageApplied * Stats.UltimatePerDamageDealt);
        }

        /// <summary>Clôt le combo en cours (appelé par le match quand la victime redevient libre).</summary>
        public void EndCombo()
        {
            if (ComboCount <= 0) return;
            LastComboHits = ComboCount;
            LastComboDamage = ComboDamage;
            LastComboRank = ComboRanks.Evaluate(ComboCount, ComboDamage);
            if (ComboCount > BestComboHits) BestComboHits = ComboCount;
            if (LastComboRank > BestComboRank) BestComboRank = LastComboRank;
            if (ComboCount >= 2 && EventSink != null)
                EventSink.Add(new MatchEvent
                {
                    Type = MatchEventType.ComboEnded, Fighter = Slot, Target = Slot >= 0 ? 1 - Slot : -1,
                    Amount = ComboDamage, Hits = ComboCount, Rank = LastComboRank, Position = Position, Slot = -1,
                });
            ComboCount = 0;
            ComboDamage = 0f;
        }
    }
}
