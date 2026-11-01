namespace ShonenClash.Core
{
    public enum FighterState
    {
        Neutral,
        Dash,
        Attack,
        Guard,
        Hitstun,
        Dead,
    }

    public enum AttackPhase
    {
        None,
        Startup,
        Active,
        Recovery,
    }

    public enum HitOutcome
    {
        Miss,
        Blocked,
        Hit,
        Killed,
    }

    /// <summary>Photo en lecture seule d'un combattant, pour les pilotes (IA, HUD) et la résolution des coups.</summary>
    public readonly struct FighterView
    {
        public readonly Planar Position;
        public readonly Planar Facing;
        public readonly FighterState State;
        public readonly AttackPhase Phase;
        public readonly float Hp;
        public readonly float MaxHp;
        public readonly float Stamina;
        public readonly float StaminaMax;
        public readonly float Radius;
        public readonly float AttackReach;

        public FighterView(Planar position, Planar facing, FighterState state, AttackPhase phase,
            float hp, float maxHp, float stamina, float staminaMax, float radius, float attackReach)
        {
            Position = position; Facing = facing; State = state; Phase = phase;
            Hp = hp; MaxHp = maxHp; Stamina = stamina; StaminaMax = staminaMax;
            Radius = radius; AttackReach = attackReach;
        }

        public bool IsAlive => State != FighterState.Dead;
        public bool IsAttacking => State == FighterState.Attack;
        public bool IsGuarding => State == FighterState.Guard;
        public float HpRatio => MaxHp <= 0f ? 0f : Hp / MaxHp;
    }
}
