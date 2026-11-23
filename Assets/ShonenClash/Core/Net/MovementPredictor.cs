using System;

namespace ShonenClash.Core.Net
{
    /// <summary>
    /// Prédiction locale du déplacement du combattant du client PvP (GDD 6.3) : le stick fait bouger le perso tout de
    /// suite au lieu d'attendre l'aller-retour vers l'hôte, puis la position prédite est corrigée en douceur vers les
    /// états de l'hôte (qui restent l'autorité).
    /// <para>
    /// Seul le déplacement libre (états Neutre et Garde) est prédit. Dans tous les autres états (dash, coups, hitstun,
    /// projection…), l'affichage suit l'hôte. La correction compare l'état reçu à la position prédite au moment où
    /// l'intention correspondante est partie (il y a un aller-retour), pour ne pas tirer en arrière un perso qui marche.
    /// </para>
    /// Utilisation : une fois par tick fixe, <see cref="Tick"/> avec l'intention envoyée, puis afficher <see cref="Position"/>
    /// pour le combattant local (l'adversaire reste interpolé par <see cref="StateInterpolator"/>).
    /// </summary>
    public sealed class MovementPredictor
    {
        const int HistorySize = 64;

        readonly Planar[] _history = new Planar[HistorySize];
        int _tick;
        bool _hasState;
        uint _lastStateTick;

        /// <summary>Part de l'écart corrigée par seconde (10 = l'écart fond en environ 0,1 s).</summary>
        public float CorrectionRate { get; set; } = 10f;
        /// <summary>Écart au-delà duquel on saute directement à la position de l'hôte (téléportation, nouvelle manche).</summary>
        public float SnapDistance { get; set; } = 2f;
        /// <summary>Demi-côté de l'arène (même borne que <see cref="MatchModel.ArenaHalfSize"/>).</summary>
        public float ArenaHalfSize { get; set; } = 12f;

        /// <summary>Position à afficher pour le combattant local.</summary>
        public Planar Position { get; private set; }
        /// <summary>Vrai si le dernier tick a prédit (déplacement libre), faux s'il a suivi l'hôte.</summary>
        public bool Predicting { get; private set; }
        /// <summary>Dernier écart mesuré entre l'hôte et la prédiction (m), pour le diagnostic.</summary>
        public float LastError { get; private set; }
        public int SnapCount { get; private set; }

        public void Reset(Planar position)
        {
            Position = position;
            _tick = 0;
            _hasState = false;
            for (int i = 0; i < HistorySize; i++) _history[i] = position;
        }

        /// <summary>
        /// Avance d'un tick. <paramref name="authoritative"/> : dernier état reçu du combattant local (tick
        /// <paramref name="stateTick"/>) ; <paramref name="opponent"/> : position affichée de l'adversaire (le lock) ;
        /// <paramref name="roundTripTicks"/> : aller-retour en ticks (âge de l'intention que reflète l'état reçu).
        /// </summary>
        public Planar Tick(in FighterIntent intent, in NetFighterState authoritative, uint stateTick, Planar opponent,
            FighterStats stats, int roundTripTicks, float dt)
        {
            if (!_hasState)
            {
                Reset(authoritative.Position);
                _hasState = true;
                _lastStateTick = stateTick;
            }

            bool free = authoritative.State == FighterState.Neutral || authoritative.State == FighterState.Guard;
            Predicting = free;
            if (!free)
            {
                // Hors déplacement libre, l'hôte décide (recul, dash, ruée) : on le rejoint vite, sans prédire.
                Planar toServer = authoritative.Position - Position;
                LastError = toServer.Magnitude;
                Position = LastError > SnapDistance ? authoritative.Position : Position + toServer * Math.Min(1f, CorrectionRate * 2f * dt);
                Remember();
                return Position;
            }

            // 1. Prédiction : même règle de déplacement que FighterModel (repère du lock, vitesse de marche ou de garde).
            Planar toOpp = opponent - Position;
            Planar facing = toOpp.Magnitude > 1e-4f ? toOpp.Normalized : authoritative.Facing;
            Planar move = facing * intent.MoveY + facing.Right * intent.MoveX;
            if (move.Magnitude > 1f) move = move.Normalized;
            float speed = stats.MoveSpeed * (authoritative.State == FighterState.Guard || intent.GuardHeld ? stats.GuardMoveFactor : 1f);
            if (authoritative.IsReleased) speed *= 1f + HeroSkillEffects.ReleasedSpeedBonus;
            Position = Clamp(Position + move * (speed * dt), stats.Radius);

            // 2. Correction douce sur un nouvel état : écart entre l'hôte et notre prédiction d'il y a un aller-retour.
            bool fresh = NetProtocol.TickDiff(stateTick, _lastStateTick) > 0;
            if (fresh)
            {
                _lastStateTick = stateTick;
                int back = Math.Max(0, Math.Min(HistorySize - 1, roundTripTicks));
                Planar then = _history[(_tick - back + HistorySize * 4) % HistorySize];
                Planar error = authoritative.Position - then;
                LastError = error.Magnitude;
                if (LastError > SnapDistance)
                {
                    Position = authoritative.Position;
                    SnapCount++;
                    for (int i = 0; i < HistorySize; i++) _history[i] = Position;
                }
                else
                {
                    Planar fix = error * Math.Min(1f, CorrectionRate * dt);
                    Position += fix;
                    for (int i = 0; i < HistorySize; i++) _history[i] += fix; // l'historique suit la correction
                }
            }
            Remember();
            return Position;
        }

        void Remember()
        {
            _tick++;
            _history[_tick % HistorySize] = Position;
        }

        Planar Clamp(Planar p, float radius)
        {
            float lim = ArenaHalfSize - radius;
            return new Planar(p.X < -lim ? -lim : p.X > lim ? lim : p.X, p.Z < -lim ? -lim : p.Z > lim ? lim : p.Z);
        }
    }
}
