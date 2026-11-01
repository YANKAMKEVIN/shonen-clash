using ShonenClash.Core.Net;
using ShonenClash.Game.Flow;
using UnityEngine;

namespace ShonenClash.Game.Net
{
    /// <summary>
    /// Pont entre la session réseau et l'arène (PHASE 2 : à écrire après la fusion de p1-unity, qui fournit
    /// <c>MatchManager</c> { <c>Model</c>, <c>P1</c>, <c>P2</c>, <c>SimulationEnabled</c>, <c>BeforeTick</c>/<c>AfterTick</c>, <c>Finished</c> }
    /// et <c>FighterController.ApplyExternalState(pos, facing, state, phase, hp, energy, ultimate, combo)</c>).
    /// Volontairement vide pour l'instant : rien ici ne dépend encore de l'arène.
    ///
    /// <para><b>Branchement</b> : GameBootstrap, quand <see cref="IsNetworkMatch"/> est vrai, ajoute ce composant à côté du
    /// MatchManager. Sur les deux téléphones, P1 = combattant A = hôte et P2 = B = client (voir <see cref="LocalPvpPanel"/>) ;
    /// le joueur local pilote le slot <see cref="NetSession.LocalSlot"/> (caméra et contrôles tactiles de ce côté).
    /// Ordre par tick : <see cref="NetRunner"/> (exécution −200 : réception) → MatchManager (simulation) → AfterTick (envoi).</para>
    ///
    /// <para><b>Hôte</b> (<see cref="HostSession"/>) :
    /// <list type="bullet">
    /// <item>Set construit avec <c>Rules.ToSetRules()</c> ; <c>P2.Source = host.RemoteIntents</c>, P1 = joueur tactile.</item>
    /// <item>Simulation bloquée (<c>SimulationEnabled = false</c>) tant que la session est en Ready (compte à rebours
    /// affiché via <see cref="NetRunner.CountdownLeft"/>), libérée au passage en Fighting (<see cref="NetRunner.FightStarted"/>).</item>
    /// <item>AfterTick : <c>builder.RecordTick(set)</c> à chaque tick puis <c>host.PublishState(builder.Build(set))</c>
    /// (limité à 30 Hz par la session) ; un <see cref="NetStateBuilder"/> par match.</item>
    /// <item>Set terminé (<c>Finished</c>) : <c>host.EndMatch(set.SetWinner, set.WinsA, set.WinsB)</c>, et on continue de
    /// publier l'état (animations de fin) pendant l'écran de résultat.</item>
    /// </list></para>
    ///
    /// <para><b>Client</b> (<see cref="ClientSession"/>) :
    /// <list type="bullet">
    /// <item><c>SimulationEnabled = false</c> : le client ne simule rien.</item>
    /// <item>Chaque tick : <c>client.SendIntent(player.Sample(vueB, vueA, dt))</c> depuis le <c>PlayerIntentSource</c> local
    /// (sans effet hors Fighting).</item>
    /// <item>Chaque image : <c>s = client.Interpolator.Sample()</c> puis <c>ApplyExternalState</c> sur P1 (s.A) et P2 (s.B) ;
    /// projectiles via <c>client.Interpolator.ProjectilePosition</c> ; HUD alimenté par <see cref="NetMatchState"/>
    /// (PV, énergie, ultime, combo, timer, manche, scores, mort subite, cinématique).</item>
    /// <item>VFX, sons et bannières de manches : <see cref="ClientSession.MatchEventReceived"/> (<c>e.ToMatchEvent()</c> pour
    /// réutiliser le code du solo) ; écran de résultat sur <see cref="NetRunner.MatchEnded"/>.</item>
    /// </list></para>
    ///
    /// <para><b>Fin et revanche</b> : « Revanche » → <c>session.RequestRematch()</c> ; quand les deux l'ont demandée la session
    /// revient en Lobby, on remet Prêt des deux côtés (persos conservés), et au Start suivant on recharge l'arène avec la
    /// même session (<c>GameSession.NetSession</c> inchangée). « Menu » → <see cref="NetRunner.Shutdown"/> puis scène Menu.
    /// Déconnexion (<see cref="NetRunner.Disconnected"/>, hors LocalLeft) → <c>GameSession.LastOutcome.Disconnected = true</c>,
    /// message <see cref="NetRunner.Describe"/>, retour au menu.</para>
    /// </summary>
    public sealed class NetMatchBridge : MonoBehaviour
    {
        /// <summary>Vrai si la partie en cours est un PvP local configuré par l'écran réseau.</summary>
        public static bool IsNetworkMatch =>
            (GameSession.Mode == GameMode.LocalPvpHost || GameSession.Mode == GameMode.LocalPvpClient)
            && GameSession.NetSession is NetSession;

        /// <summary>Session réseau de la partie (null hors PvP local).</summary>
        public static NetSession Session => GameSession.NetSession as NetSession;
    }
}
