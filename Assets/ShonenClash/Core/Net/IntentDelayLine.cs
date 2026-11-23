using System;

namespace ShonenClash.Core.Net
{
    /// <summary>
    /// Ligne à retard d'intentions : rend l'intention reçue <see cref="DelayTicks"/> ticks plus tôt. Sert à l'hôte PvP,
    /// qui joue sinon sans délai alors que le client subit l'aller-retour : en retardant ses propres entrées d'environ
    /// un demi aller-retour, l'hôte se met à égalité. Les fronts montants (appuis) ne sont jamais perdus : si le délai
    /// baisse, les appuis sautés sont reportés sur l'intention rendue.
    /// </summary>
    public sealed class IntentDelayLine
    {
        /// <summary>Retard maximal accepté (10 ticks = 167 ms).</summary>
        public const int MaxDelayTicks = 10;

        readonly FighterIntent[] _ring = new FighterIntent[MaxDelayTicks + 1];
        int _count;
        int _head;
        int _delay;

        public IntentDelayLine(int delayTicks = 0) { DelayTicks = delayTicks; }

        /// <summary>Retard en ticks (borné à [0, <see cref="MaxDelayTicks"/>]).</summary>
        public int DelayTicks
        {
            get => _delay;
            set => _delay = Math.Max(0, Math.Min(MaxDelayTicks, value));
        }

        /// <summary>Intentions en attente (au plus <see cref="DelayTicks"/> après <see cref="Push"/>).</summary>
        public int Pending => _count;

        /// <summary>Vide la ligne (nouveau match).</summary>
        public void Clear()
        {
            _count = 0;
            _head = 0;
        }

        /// <summary>Ajoute l'intention du tick et rend celle à appliquer maintenant (neutre tant que la ligne se remplit).</summary>
        public FighterIntent Push(in FighterIntent intent)
        {
            _ring[(_head + _count) % _ring.Length] = intent;
            _count++;
            if (_count <= _delay) return FighterIntent.None; // la ligne se remplit : rien à appliquer encore

            FighterIntent result = Pop();
            // Le délai a baissé : on rattrape en fusionnant les appuis des intentions sautées.
            while (_count > _delay)
            {
                FighterIntent skipped = result;
                result = Pop();
                Merge(ref result, skipped);
            }
            return result;
        }

        FighterIntent Pop()
        {
            FighterIntent i = _ring[_head];
            _head = (_head + 1) % _ring.Length;
            _count--;
            return i;
        }

        static void Merge(ref FighterIntent into, in FighterIntent older)
        {
            into.AttackPressed |= older.AttackPressed;
            into.DashPressed |= older.DashPressed;
            into.Technique1Pressed |= older.Technique1Pressed;
            into.Technique2Pressed |= older.Technique2Pressed;
            into.Technique3Pressed |= older.Technique3Pressed;
            into.UltimatePressed |= older.UltimatePressed;
            into.SubstitutePressed |= older.SubstitutePressed;
        }

        /// <summary>Délai conseillé : un demi aller-retour arrondi au tick, borné.</summary>
        public static int RecommendedTicks(float roundTripSeconds, float fixedStep = MatchModel.FixedStep)
        {
            if (roundTripSeconds <= 0f || fixedStep <= 0f) return 0;
            int ticks = (int)Math.Round(roundTripSeconds * 0.5f / fixedStep, MidpointRounding.AwayFromZero);
            return Math.Max(0, Math.Min(MaxDelayTicks, ticks));
        }
    }

    /// <summary>Source d'intentions retardée (joueur local de l'hôte PvP) : enveloppe la source tactile.</summary>
    public sealed class DelayedIntentSource : IIntentSource
    {
        readonly IIntentSource _inner;
        public IntentDelayLine Line { get; }

        public DelayedIntentSource(IIntentSource inner, int delayTicks)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            Line = new IntentDelayLine(delayTicks);
        }

        public FighterIntent Sample(in FighterView self, in FighterView opponent, float dt) =>
            Line.Push(_inner.Sample(self, opponent, dt));
    }
}
