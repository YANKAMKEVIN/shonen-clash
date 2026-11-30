using System;

namespace ShonenClash.Core
{
    /// <summary>Techniques et ultime (démarrage, ruée, fenêtre active) et minuteurs des compétences du héros (aura, forme libérée).</summary>
    public sealed partial class FighterModel
    {
        /// <summary>Coupe les buffs temporaires sans événement (préparation hors match : <c>HeroSkillEffects.Apply</c>).</summary>
        internal void ClearSkillTimers()
        {
            _auraTime = 0f;
            _releaseTime = 0f;
        }

        void TickSkillTimers(float dt)
        {
            // Fin à l'échéance ou au K.O. (le minuteur est gelé pendant une cinématique : Tick n'est pas appelé).
            if (_auraTime > 0f && (State == FighterState.Dead || (_auraTime -= dt) <= 1e-5f)) EndAura();
            if (_releaseTime > 0f && (State == FighterState.Dead || (_releaseTime -= dt) <= 1e-5f)) EndRelease();
        }

        void StartAura()
        {
            _auraTime = HeroSkillEffects.AuraSeconds;
            Emit(MatchEventType.BuffStarted, HeroTechniques.SouffleAura, -1, null, HeroSkillEffects.AuraSeconds);
        }

        /// <summary>Termine le buff s'il était lancé (minuteur non nul, éventuellement déjà passé sous 0 ce tick).</summary>
        void EndAura()
        {
            if (_auraTime == 0f) return;
            _auraTime = 0f;
            Emit(MatchEventType.BuffEnded, HeroTechniques.SouffleAura);
        }

        void StartRelease()
        {
            _releaseTime = HeroSkillEffects.ReleasedSeconds;
            Emit(MatchEventType.FormReleased, HeroTechniques.ReleasedBlade, -1, null, HeroSkillEffects.ReleasedSeconds);
        }

        void EndRelease()
        {
            if (_releaseTime == 0f) return;
            _releaseTime = 0f;
            Emit(MatchEventType.FormEnded, HeroTechniques.ReleasedBlade);
        }

        float RushStopDistance => Stats.AttackReach * 0.6f;

        void TickTechnique(float dt)
        {
            TechniqueDef def = ActiveTechnique;
            if (def == null) { Enter(FighterState.Neutral); return; }
            AttackPhase previous = Phase;
            Phase = PhaseAt(StateTime, def.Startup, def.Active);

            if (def.Kind == TechniqueKind.Rush && Phase == AttackPhase.Startup && !_rushArrived)
            {
                if ((_targetKnown && _targetDistance <= RushStopDistance) || _rushTraveled >= def.Range)
                    _rushArrived = true;
                else
                {
                    Velocity += Facing * def.Speed;
                    _rushTraveled += def.Speed * dt;
                }
            }

            if (previous == AttackPhase.Startup && Phase == AttackPhase.Active)
            {
                TechniqueWindowOpened = true;
                // Compétences du héros : l'aura lance le buff, la libération ouvre la forme libérée.
                if (ReferenceEquals(def, HeroTechniques.BladeRelease)) StartRelease();
                else if (AuraBuffEnabled && def.Id == HeroTechniques.SouffleAura) StartAura();
            }
            if (StateTime >= def.Total) Enter(FighterState.Neutral);
        }

        void StartTechnique(int slot)
        {
            TechniqueDef def = EffectiveTechnique(slot);
            Energy = Math.Max(0f, Energy - TechniqueCost(def));
            for (int i = 0; i < TechniqueSlots; i++) _bufferedTechnique[i] = -1f;
            _bufferedAttack = -1f;
            _bufferedHeavy = -1f;
            Enter(FighterState.Technique);
            ActiveTechnique = def;
            ActiveTechniqueSlot = slot;
            Phase = AttackPhase.Startup;
            TechniquesUsed++;
            Emit(MatchEventType.TechniqueStarted, def.Id, slot);
            BeginRush(def);
        }

        void StartUltimate()
        {
            UltimateGauge = 0f;
            _bufferedUltimate = -1f;
            for (int i = 0; i < TechniqueSlots; i++) _bufferedTechnique[i] = -1f;
            _bufferedAttack = -1f;
            _bufferedHeavy = -1f;
            Enter(FighterState.Ultimate);
            ActiveTechnique = Ultimate;
            ActiveTechniqueSlot = UltimateSlot;
            Phase = AttackPhase.Startup;
            Emit(MatchEventType.UltimateStarted, Ultimate.Id, UltimateSlot);
            BeginRush(Ultimate);
        }

        void BeginRush(TechniqueDef def)
        {
            _rushArrived = false;
            _rushTraveled = 0f;
            if (def.Kind != TechniqueKind.Rush) return;
            if (def.Teleport && _targetKnown && _targetDistance <= def.Range)
            {
                Position = _targetPos - Facing * RushStopDistance;
                TeleportedThisTick = true;
                _rushArrived = true;
            }
            Planar aim = _targetKnown ? _targetPos - Facing * RushStopDistance : Position + Facing * def.Range;
            Emit(MatchEventType.RushStarted, def.Id, ActiveTechniqueSlot, aim);
        }
    }
}
