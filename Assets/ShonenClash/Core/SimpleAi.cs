using System;

namespace ShonenClash.Core
{
    public enum AiLevel { Easy, Normal, Hard }

    /// <summary>IA basique de P0 : approche, frappe à portée, garde parfois, dash de loin. Déterministe à graine fixée.</summary>
    public sealed class SimpleAi : IIntentSource
    {
        readonly Random _rng;
        readonly float _guardChance;
        readonly float _dashChance;
        readonly float _decideMin, _decideMax;
        /// <summary>Pause après une chaîne de trois coups : laisse au joueur une fenêtre pour répondre.</summary>
        readonly float _chainRest;

        float _decideTimer;
        float _guardTimer;
        float _attackCooldown;
        float _backoffTimer;
        float _strafe;
        bool _wantDash;
        int _tapsInChain;

        public SimpleAi(AiLevel level, int seed)
        {
            _rng = new Random(seed);
            switch (level)
            {
                case AiLevel.Easy: _guardChance = 0.2f; _dashChance = 0.15f; _decideMin = 0.35f; _decideMax = 0.6f; _chainRest = 1.8f; break;
                case AiLevel.Hard: _guardChance = 0.75f; _dashChance = 0.6f; _decideMin = 0.12f; _decideMax = 0.25f; _chainRest = 0.6f; break;
                default: _guardChance = 0.45f; _dashChance = 0.35f; _decideMin = 0.2f; _decideMax = 0.4f; _chainRest = 1.1f; break;
            }
        }

        float Next() => (float)_rng.NextDouble();

        public FighterIntent Sample(in FighterView self, in FighterView opponent, float dt)
        {
            var intent = new FighterIntent();
            _decideTimer -= dt;
            _attackCooldown -= dt;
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
    }
}
