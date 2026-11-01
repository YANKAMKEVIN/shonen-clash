namespace ShonenClash.Core.Net
{
    /// <summary>
    /// Interpolation côté client entre deux états de l'hôte (tampon de 2 : départ et cible).
    /// À chaque nouvel état, le départ devient la position actuellement affichée et la cible le nouvel état ;
    /// on glisse de l'un à l'autre en un intervalle égal à l'écart de ticks (≈ 33 ms à 30 Hz), sans extrapoler.
    /// Écart affiché/cible supérieur à <see cref="SnapDistance"/> (téléportation, substitution, nouveau round) : on saute.
    /// Seuls positions et orientations sont interpolées ; le reste (PV, état, jauges, timer) vient de l'état le plus récent.
    /// </summary>
    public sealed class StateInterpolator
    {
        public float SnapDistance { get; set; } = 2f;
        /// <summary>Durée d'un tick de l'hôte (s).</summary>
        public float TickSeconds { get; set; } = MatchModel.FixedStep;
        /// <summary>Intervalle d'interpolation maximal (s), si des états se perdent.</summary>
        public float MaxSpan { get; set; } = 0.25f;

        NetMatchState _from;
        NetMatchState _to;
        int _count;
        float _elapsed;
        float _span = 1f / 30f;

        /// <summary>Nombre d'états en tampon (0, 1 ou 2).</summary>
        public int Count => _count;
        public bool HasState => _count > 0;
        /// <summary>Tick du dernier état accepté.</summary>
        public uint LatestTick => _to.Tick;
        /// <summary>Nombre de sauts (sans interpolation) effectués.</summary>
        public int SnapCount { get; private set; }
        /// <summary>Avancement de l'interpolation en cours, de 0 à 1.</summary>
        public float Alpha => _count < 2 || _span <= 0f ? 1f : Clamp01(_elapsed / _span);
        /// <summary>
        /// Retard (s) de l'affichage sur l'état le plus récent : à soustraire d'un temps porté par l'état
        /// (temps de cinématique, temps dans l'état) pour le caler sur les positions interpolées.
        /// </summary>
        public float Lag => _count < 2 ? 0f : (1f - Alpha) * _span;

        public void Reset()
        {
            _count = 0;
            _elapsed = 0f;
            _from = default;
            _to = default;
        }

        /// <summary>Ajoute un état reçu ; ignoré (faux) s'il n'est pas plus récent que la cible actuelle.</summary>
        public bool Push(in NetMatchState state)
        {
            if (_count > 0 && NetProtocol.TickDiff(state.Tick, _to.Tick) <= 0) return false;

            if (_count == 0)
            {
                _from = state;
                _to = state;
                _count = 1;
                _elapsed = 0f;
                return true;
            }

            NetMatchState displayed = Sample();
            int ticks = NetProtocol.TickDiff(state.Tick, _to.Tick);
            float span = ticks * TickSeconds;
            _span = span > MaxSpan ? MaxSpan : span;
            _from = displayed;
            _to = state;
            _elapsed = 0f;
            _count = 2;

            if (Planar.Distance(_from.A.Position, _to.A.Position) > SnapDistance) { SnapFighter(ref _from.A, _to.A); SnapCount++; }
            if (Planar.Distance(_from.B.Position, _to.B.Position) > SnapDistance) { SnapFighter(ref _from.B, _to.B); SnapCount++; }
            return true;
        }

        static void SnapFighter(ref NetFighterState from, in NetFighterState to)
        {
            from.Position = to.Position;
            from.Facing = to.Facing;
        }

        /// <summary>Fait avancer le temps d'affichage (appeler une fois par image ou par tick avec le dt correspondant).</summary>
        public void Advance(float dt) => _elapsed += dt;

        /// <summary>État à afficher : positions/orientations interpolées, autres champs de l'état le plus récent.</summary>
        public NetMatchState Sample()
        {
            if (_count == 0) return default;
            NetMatchState s = _to;
            if (_count < 2) return s;
            float a = Alpha;
            s.A.Position = Lerp(_from.A.Position, _to.A.Position, a);
            s.B.Position = Lerp(_from.B.Position, _to.B.Position, a);
            s.A.Facing = LerpDirection(_from.A.Facing, _to.A.Facing, a);
            s.B.Facing = LerpDirection(_from.B.Facing, _to.B.Facing, a);
            return s;
        }

        /// <summary>
        /// Position à afficher d'un projectile de l'état le plus récent, recalée sur la ligne de temps interpolée des
        /// combattants : le projectile est reculé le long de sa trajectoire du temps qui reste avant d'atteindre la cible.
        /// </summary>
        public Planar ProjectilePosition(in NetProjectileState p)
        {
            if (_count < 2 || !p.Alive) return p.Position;
            float behind = Lag;
            return new Planar(p.Position.X - p.Direction.X * p.Speed * behind, p.Position.Z - p.Direction.Z * p.Speed * behind);
        }

        static Planar Lerp(Planar a, Planar b, float t) => new Planar(a.X + (b.X - a.X) * t, a.Z + (b.Z - a.Z) * t);

        static Planar LerpDirection(Planar a, Planar b, float t)
        {
            Planar l = Lerp(a, b, t);
            return l.Magnitude < 1e-3f ? b : l.Normalized;
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
