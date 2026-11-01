using System;

namespace ShonenClash.Core
{
    public enum AiLevel { Easy, Normal, Hard }

    /// <summary>
    /// IA basique : approche, frappe à portée, garde parfois, dash de loin ; utilise de temps en temps une technique
    /// payable et l'ultime quand il est prêt. Déterministe à graine fixée. L'IA par archétype (vague 2) vivra dans Core/Ai.
    /// </summary>
    public sealed class SimpleAi : IIntentSource
    {
        readonly Random _rng;
        readonly float _guardChance;
        readonly float _dashChance;
        readonly float _decideMin, _decideMax;
        /// <summary>Pause après une chaîne de trois coups : laisse au joueur une fenêtre pour répondre.</summary>
        readonly float _chainRest;
        /// <summary>Probabilité d'utiliser une technique quand une fenêtre de décision s'ouvre.</summary>
        readonly float _specialChance;

        float _decideTimer;
        float _guardTimer;
        float _attackCooldown;
        float _backoffTimer;
        float _techniqueCooldown = 1.5f;
        float _strafe;
        bool _wantDash;
        int _tapsInChain;
        int _nextSlot;

        public SimpleAi(AiLevel level, int seed)
        {
            _rng = new Random(seed);
            switch (level)
            {
                case AiLevel.Easy: _guardChance = 0.2f; _dashChance = 0.15f; _decideMin = 0.35f; _decideMax = 0.6f; _chainRest = 1.8f; _specialChance = 0.25f; break;
                case AiLevel.Hard: _guardChance = 0.75f; _dashChance = 0.6f; _decideMin = 0.12f; _decideMax = 0.25f; _chainRest = 0.6f; _specialChance = 0.75f; break;
                default: _guardChance = 0.45f; _dashChance = 0.35f; _decideMin = 0.2f; _decideMax = 0.4f; _chainRest = 1.1f; _specialChance = 0.5f; break;
            }
        }

        float Next() => (float)_rng.NextDouble();

        public FighterIntent Sample(in FighterView self, in FighterView opponent, float dt)
        {
            var intent = new FighterIntent();
            _decideTimer -= dt;
            _attackCooldown -= dt;
            _techniqueCooldown -= dt;
            float dist = Planar.Distance(self.Position, opponent.Position);

            // Réaction : l'adversaire arme un coup, on lève la garde (selon le niveau).
            if (opponent.IsAttacking && opponent.Phase == AttackPhase.Startup && _guardTimer <= 0f && dist < self.AttackReach + 1f
                && Next() < _guardChance * dt * 30f)
                _guardTimer = 0.45f;

            if (_guardTimer > 0f)
            {
                _guardTimer -= dt;
                intent.GuardHeld = true;
                return intent;
            }

            if (_decideTimer <= 0f)
            {
                _decideTimer = _decideMin + (_decideMax - _decideMin) * Next();
                float r = Next();
                _strafe = r < 0.33f ? -1f : r < 0.66f ? 0f : 1f;
                _wantDash = dist > 5f && Next() < _dashChance;
            }

            if (_backoffTimer > 0f)
            {
                _backoffTimer -= dt;
                intent.MoveY = -1f;
                intent.MoveX = _strafe;
                return intent;
            }

            // L'ultime part au contact (le startup reste punissable).
            if (self.UltimateReady && dist < self.AttackReach + 1.5f && Next() < _specialChance * 0.2f)
            {
                intent.UltimatePressed = true;
                return intent;
            }

            if (TryTechnique(self, ref intent)) return intent;

            if (dist > self.AttackReach - 0.3f)
            {
                intent.MoveY = 1f;
                intent.MoveX = _strafe * 0.5f;
                if (_wantDash && self.Stamina >= 35f)
                {
                    intent.DashPressed = true;
                    _wantDash = false;
                }
                _tapsInChain = 0;
                return intent;
            }

            if (_attackCooldown <= 0f)
            {
                intent.AttackPressed = true;
                _tapsInChain++;
                _attackCooldown = 0.14f;
                if (_tapsInChain >= 3)
                {
                    _tapsInChain = 0;
                    _attackCooldown = _chainRest;
                    if (Next() < 0.6f) _backoffTimer = 0.5f;
                }
            }
            return intent;
        }

        /// <summary>Une décision de technique par fenêtre de 1 à 2,5 s, seulement si une technique est payable.</summary>
        bool TryTechnique(in FighterView self, ref FighterIntent intent)
        {
            if (self.TechniqueReadyMask == 0 || _techniqueCooldown > 0f) return false;
            _techniqueCooldown = 1f + 1.5f * Next();
            if (Next() > _specialChance) return false;
            for (int k = 0; k < FighterModel.TechniqueSlots; k++)
            {
                int slot = (_nextSlot + k) % FighterModel.TechniqueSlots;
                if (!self.TechniqueReady(slot)) continue;
                intent = intent.WithTechnique(slot);
                _nextSlot = slot + 1;
                return true;
            }
            return false;
        }
    }
}
