namespace ShonenClash.Core.Net
{
    /// <summary>
    /// Source d'intentions du combattant distant, côté hôte. Reçoit les trames du client (redondantes, datées par tick)
    /// et fournit à chaque tick de simulation :
    /// - les axes et boutons maintenus de la trame la plus récente (conservés si rien n'arrive) ;
    /// - les fronts montants (<see cref="IntentCodec.EdgeMask"/>) cumulés depuis le dernier échantillon, consommés une seule fois.
    /// Les trames plus anciennes que la dernière appliquée sont ignorées.
    /// </summary>
    public sealed class RemoteIntentSource : IIntentSource
    {
        PackedIntent _latest;
        uint _pendingEdges;
        uint _lastTick;
        bool _hasTick;
        bool _receivedSinceSample;

        /// <summary>Tick client de la dernière intention appliquée.</summary>
        public uint LastTick => _lastTick;
        public bool HasReceived => _hasTick;
        /// <summary>Intentions (ticks client) appliquées depuis la création.</summary>
        public int AppliedFrames { get; private set; }
        /// <summary>Ticks client jamais reçus, même via la redondance (trames réellement perdues).</summary>
        public int LostFrames { get; private set; }
        /// <summary>Échantillons servis sans nouvelle donnée (l'intention précédente a été reprise).</summary>
        public int StarvedSamples { get; private set; }
        /// <summary>Trames reçues mais ignorées car plus anciennes que la dernière appliquée.</summary>
        public int StaleFrames { get; private set; }

        /// <summary>
        /// Applique une trame : <paramref name="history"/>[i] est l'intention du tick <c>tick - i</c>.
        /// Renvoie le nombre de ticks nouveaux appliqués (0 si la trame est périmée).
        /// </summary>
        public int Receive(uint tick, PackedIntent[] history, int count)
        {
            if (count <= 0) return 0;
            int fresh;
            if (!_hasTick) fresh = count;
            else
            {
                int diff = NetProtocol.TickDiff(tick, _lastTick);
                if (diff <= 0) { StaleFrames++; return 0; }
                if (diff > count) LostFrames += diff - count;
                fresh = diff < count ? diff : count;
            }

            // Du plus ancien au plus récent : les fronts se cumulent, l'état maintenu suit la plus récente.
            for (int i = fresh - 1; i >= 0; i--) _pendingEdges |= history[i].Buttons & IntentCodec.EdgeMask;
            _latest = history[0];
            _lastTick = tick;
            _hasTick = true;
            _receivedSinceSample = true;
            AppliedFrames += fresh;
            return fresh;
        }

        /// <summary>Intention compactée qui serait servie maintenant (sans consommer les fronts).</summary>
        public PackedIntent Peek()
        {
            var p = _latest;
            p.Buttons = (p.Buttons & ~IntentCodec.EdgeMask) | _pendingEdges;
            return p;
        }

        public FighterIntent Sample(in FighterView self, in FighterView opponent, float dt) => Next();

        /// <summary>Intention du tick courant ; consomme les fronts montants.</summary>
        public FighterIntent Next()
        {
            PackedIntent p = Peek();
            _pendingEdges = 0;
            if (!_receivedSinceSample && _hasTick) StarvedSamples++;
            _receivedSinceSample = false;
            return IntentCodec.Unpack(p);
        }

        /// <summary>
        /// Remise à zéro entre deux matchs : oublie l'intention et les fronts en attente, mais garde le dernier tick
        /// (les ticks du client sont monotones : une trame retardée du match précédent reste ignorée).
        /// </summary>
        public void ResetForMatch()
        {
            _latest = default;
            _pendingEdges = 0;
            _receivedSinceSample = false;
            AppliedFrames = 0;
            LostFrames = 0;
            StarvedSamples = 0;
            StaleFrames = 0;
        }
    }
}
