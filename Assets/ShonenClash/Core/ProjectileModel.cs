namespace ShonenClash.Core
{
    /// <summary>
    /// Projectile simulé dans le noyau : ligne droite à vitesse constante, collision par rayon contre le combattant
    /// adverse et contre les projectiles adverses, détruit en fin de portée ou au bord de l'arène.
    /// Le visuel Unity suit <see cref="Position"/> et se crée/détruit sur les événements du match.
    /// </summary>
    public sealed class ProjectileModel
    {
        /// <summary>Identifiant unique dans le match (croissant, jamais réutilisé).</summary>
        public int Id { get; }
        /// <summary>Lanceur : 0 = A, 1 = B.</summary>
        public int Owner { get; }
        public TechniqueDef Technique { get; }
        public Planar Position { get; private set; }
        /// <summary>Direction unitaire de déplacement.</summary>
        public Planar Direction { get; }
        public float Speed { get; }
        public float Radius { get; }
        public float MaxDistance { get; }
        /// <summary>Esquivé par sa cible (esquive parfaite) : il continue sa course sans plus pouvoir la toucher.</summary>
        public bool Dodged { get; internal set; }
        public float Traveled { get; private set; }
        public float Age { get; private set; }
        public bool Alive { get; private set; } = true;
        public ProjectileEndReason EndReason { get; private set; }

        public string TechniqueId => Technique.Id;
        public bool IsUltimate => Technique.IsUltimate;

        public ProjectileModel(int id, int owner, TechniqueDef technique, Planar position, Planar direction)
        {
            Id = id;
            Owner = owner;
            Technique = technique;
            Position = position;
            Direction = direction.Normalized;
            Speed = technique.Speed;
            Radius = technique.Radius;
            MaxDistance = technique.Range;
        }

        public void Advance(float dt)
        {
            if (!Alive) return;
            float step = Speed * dt;
            Position += Direction * step;
            Traveled += step;
            Age += dt;
        }

        public void Destroy(ProjectileEndReason reason)
        {
            if (!Alive) return;
            Alive = false;
            EndReason = reason;
        }
    }
}
