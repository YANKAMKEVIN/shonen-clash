using System;

namespace ShonenClash.Core.Net
{
    /// <summary>
    /// Côté hôte : construit le <see cref="NetMatchState"/> diffusé à partir du <see cref="SetModel"/>, sans allocation
    /// en régime établi (tableaux réutilisés). Garde les événements des derniers ticks dans une file circulaire et les
    /// répète dans chaque état tant qu'ils ont moins de <see cref="EventWindowTicks"/> ticks : un événement survit à
    /// plusieurs états perdus d'affilée (le client dédoublonne par identifiant).
    /// <para>Usage : <see cref="RecordTick"/> juste après CHAQUE <c>SetModel.Tick</c> (sinon les événements du tick sont
    /// perdus : la liste du noyau est vidée au tick suivant), puis <see cref="Build"/> au moment de publier ;
    /// ou <see cref="Capture"/> qui fait les deux. Un constructeur par match (les identifiants repartent de 1).</para>
    /// </summary>
    public sealed class NetStateBuilder
    {
        struct RecordedEvent
        {
            public NetMatchEvent Event;
            public uint Tick;
        }

        readonly RecordedEvent[] _ring;
        int _ringStart;
        int _ringCount;
        uint _tick;
        ushort _nextEventId = 1;
        readonly NetProjectileState[] _projectiles = new NetProjectileState[NetMatchState.MaxProjectiles];
        readonly NetMatchEvent[] _events = new NetMatchEvent[NetMatchState.MaxEvents];

        /// <summary>Âge maximal (en ticks enregistrés) d'un événement répété : 15 ticks = 250 ms ≈ 7 états à 30 Hz.</summary>
        public int EventWindowTicks { get; set; } = 15;
        /// <summary>Nombre d'événements enregistrés depuis la création.</summary>
        public int EventsRecorded { get; private set; }
        /// <summary>Ticks enregistrés depuis la création.</summary>
        public uint TicksRecorded => _tick;

        public NetStateBuilder(int ringCapacity = 64)
        {
            _ring = new RecordedEvent[Math.Max(NetMatchState.MaxEvents, ringCapacity)];
        }

        /// <summary>Enregistre les événements du tick qui vient d'être simulé (appeler une fois par tick).</summary>
        public void RecordTick(SetModel set)
        {
            if (set == null) throw new ArgumentNullException(nameof(set));
            RecordTick(set.Match);
        }

        public void RecordTick(MatchModel match)
        {
            if (match == null) throw new ArgumentNullException(nameof(match));
            _tick++;
            var events = match.Events;
            for (int i = 0; i < events.Count; i++)
            {
                MatchEvent e = events[i];
                int slot;
                if (_ringCount < _ring.Length) slot = (_ringStart + _ringCount++) % _ring.Length;
                else
                {
                    slot = _ringStart;
                    _ringStart = (_ringStart + 1) % _ring.Length;
                }
                _ring[slot] = new RecordedEvent { Event = NetMatchEvent.From(e, _nextEventId), Tick = _tick };
                _nextEventId++;
                if (_nextEventId == 0) _nextEventId = 1;
                EventsRecorded++;
            }
            // Oublie les événements trop vieux.
            while (_ringCount > 0 && _tick - _ring[_ringStart].Tick >= (uint)Math.Max(1, EventWindowTicks))
            {
                _ringStart = (_ringStart + 1) % _ring.Length;
                _ringCount--;
            }
        }

        /// <summary>
        /// Photo du set (manche, scores, cinématique, combattants, projectiles, événements récents). Le tick est rempli
        /// par <see cref="HostSession.PublishState"/>. Les tableaux du résultat sont réutilisés au prochain appel.
        /// </summary>
        public NetMatchState Build(SetModel set)
        {
            if (set == null) throw new ArgumentNullException(nameof(set));
            NetMatchState s = Build(set.Match);
            s.Round = (byte)Clamp(set.Round, 0, 255);
            s.ScoreA = (byte)Clamp(set.WinsA, 0, 255);
            s.ScoreB = (byte)Clamp(set.WinsB, 0, 255);
            s.SetPhase = set.Phase;
            s.RoundsToWin = (byte)Clamp(set.Rules.RoundsToWin, 0, 255);
            s.SetWinner = (sbyte)(set.IsFinished ? Clamp(set.SetWinner, -1, 1) : -1);
            s.SetDraw = set.IsSetDraw;
            s.RoundOverTimeLeft = set.Phase == SetPhase.RoundOver ? set.RoundOverTimeLeft : 0f;
            return s;
        }

        /// <summary>Photo d'une manche isolée (sans set : manche 1, scores à zéro).</summary>
        public NetMatchState Build(MatchModel m)
        {
            if (m == null) throw new ArgumentNullException(nameof(m));
            var s = new NetMatchState
            {
                Phase = m.Phase,
                TimeLeft = m.TimeLeft,
                Round = 1,
                Winner = (sbyte)(m.Phase == MatchPhase.Finished && !m.IsDraw ? Clamp(m.Winner, -1, 1) : -1),
                SetPhase = m.Phase == MatchPhase.Finished ? SetPhase.Finished : SetPhase.Round,
                RoundsToWin = 1,
                SetWinner = -1,
                PhaseTime = m.PhaseTime,
                RoundDraw = m.Phase == MatchPhase.Finished && m.IsDraw,
                RoundByKo = m.WonByKo,
                WentToSuddenDeath = m.WentToSuddenDeath,
                CinematicActive = m.CinematicActive,
                CinematicOwner = (sbyte)(m.CinematicActive ? m.CinematicOwner : -1),
                CinematicTime = m.CinematicTime,
                CinematicDuration = m.CinematicDuration,
                CinematicTechniqueId = m.CinematicActive ? m.CinematicTechniqueId : null,
                A = NetFighterState.FromFighter(m.A),
                B = NetFighterState.FromFighter(m.B),
                Projectiles = _projectiles,
                Events = _events,
            };

            int pc = 0;
            var projectiles = m.Projectiles;
            for (int i = 0; i < projectiles.Count && pc < _projectiles.Length; i++)
                _projectiles[pc++] = NetProjectileState.From(projectiles[i]);
            s.ProjectileCount = pc;

            // Les plus récents en fin de tableau ; si la fenêtre déborde, on garde les plus récents.
            int skip = _ringCount > _events.Length ? _ringCount - _events.Length : 0;
            int ec = 0;
            for (int i = skip; i < _ringCount; i++) _events[ec++] = _ring[(_ringStart + i) % _ring.Length].Event;
            s.EventCount = ec;
            return s;
        }

        /// <summary><see cref="RecordTick"/> puis <see cref="Build"/> : à appeler une fois par tick, juste après <c>SetModel.Tick</c>.</summary>
        public NetMatchState Capture(SetModel set)
        {
            RecordTick(set);
            return Build(set);
        }

        static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
    }
}
