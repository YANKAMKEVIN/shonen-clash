namespace ShonenClash.Core
{
    /// <summary>Résolution des coups par volumes simples, à pas fixe. Pas de physique.</summary>
    public static class CombatResolver
    {
        public static HitOutcome TryHit(FighterModel attacker, FighterModel defender)
        {
            if (!attacker.HitWindowOpened || !defender.IsAlive) return HitOutcome.Miss;

            Planar delta = defender.Position - attacker.Position;
            float dist = delta.Magnitude;
            if (dist > attacker.Stats.AttackReach) return HitOutcome.Miss;

            Planar dir = dist < 1e-4f ? attacker.Facing : delta.Normalized;
            if (Planar.Dot(attacker.Facing, dir) < attacker.Stats.AttackConeCos) return HitOutcome.Miss;

            AttackStep step = attacker.CurrentStep;
            HitOutcome outcome = defender.ReceiveHit(step.Damage, dir, step.Knockback);
            attacker.RegisterLanded(outcome, step.Damage);
            return outcome;
        }
    }
}
