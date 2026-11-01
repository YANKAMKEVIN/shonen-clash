using System;
using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Net;

namespace ShonenClash.Tests
{
    /// <summary>
    /// Bout en bout hors Unity : un hôte qui simule des sets complets (SetModel) et un client qui ne simule pas, comme
    /// le pont arène (<c>Game/Net/NetMatchBridge</c>). Côté hôte, le combattant A est piloté par une SimpleAi locale,
    /// B par <see cref="HostSession.RemoteIntents"/> ; côté client, une autre SimpleAi lit l'état interpolé et envoie ses
    /// intentions. Simulation gelée pendant le compte à rebours, publiée à chaque tick, EndMatch à la fin ; revanche :
    /// RequestRematch des deux côtés, retour au lobby, Prêt automatique, nouveau Start sur la même session.
    /// Réseau dégradé : 10 % de perte, 60 ms de latence (aller simple) et un peu de gigue.
    /// </summary>
    public class NetEndToEndTests
    {
        const float Dt = MatchModel.FixedStep;

        /// <summary>Ce que chaque côté a vu d'un set.</summary>
        sealed class MatchRecord
        {
            public SetModel Set;
            public MatchEndMessage ClientResult;
            public int ClientMatchEnded;
            public NetMatchState ClientFinalState;
            public int ClientEvents;
            public int ClientRoundFinished;
            public int ClientSetFinished;
            public int MaxRoundSeen;
            public double ErrorSum;
            public int ErrorSamples;
            public float MeanPositionError => ErrorSamples > 0 ? (float)(ErrorSum / ErrorSamples) : float.NaN;
        }

        sealed class Run
        {
            public HostSession Host;
            public ClientSession Client;
            public readonly List<MatchRecord> Matches = new List<MatchRecord>();
            public int Ticks;
        }

        static Run Play(int matches, float loss, float latency, int seed, string hostChar = Roster.Goku, string clientChar = Roster.Naruto)
        {
            var net = new LoopbackNetwork(seed) { LossRate = loss, Latency = latency, Jitter = 0.01f };
            var hostChannel = net.CreateChannel(NetProtocol.DefaultGamePort);
            var clientChannel = net.CreateChannel();
            var rules = new NetMatchRules { RoundSeconds = 45f, RoundsToWin = 2, SuddenDeathSeconds = 10f, ArenaId = "noyau" };
            var host = new HostSession(hostChannel, new HostOptions { PlayerName = "Kevin", RoomName = "Kevin", Seed = seed, Rules = rules, Advertise = false });
            var client = new ClientSession(clientChannel, "Ami", 1234);
            var run = new Run { Host = host, Client = client };

            MatchRecord current = null;
            SetModel set = null;
            NetStateBuilder builder = null;
            bool simStarted = false;
            var aiHost = new SimpleAi(AiLevel.Normal, seed * 7 + 1);
            var aiClient = new SimpleAi(AiLevel.Normal, seed * 7 + 2);
            CharacterData hostData = Roster.Get(hostChar), clientData = Roster.Get(clientChar);

            host.MatchStarting += () =>
            {
                // Comme l'arène (rechargée à chaque Start) : nouveau set, nouveau constructeur, simulation gelée.
                set = new SetModel(Roster.Get(host.LocalCharacter).CreateFighter(new Planar(0f, -3f)),
                    Roster.Get(host.RemoteCharacter).CreateFighter(new Planar(0f, 3f)), host.Rules.ToSetRules());
                builder = new NetStateBuilder();
                simStarted = false;
                current = new MatchRecord { Set = set };
                run.Matches.Add(current);
            };
            client.MatchEnded += r => { current.ClientResult = r; current.ClientMatchEnded++; };
            client.MatchEventReceived += e =>
            {
                current.ClientEvents++;
                if (e.Type == MatchEventType.RoundFinished) current.ClientRoundFinished++;
                if (e.Type == MatchEventType.SetFinished) current.ClientSetFinished++;
            };

            host.Open();
            client.Connect(hostChannel.LocalAddress);
            host.SelectCharacter(hostChar);

            bool clientChose = false, readied = false, rematchAsked = false;
            int finishedAt = -1;
            const int MaxTicks = 60 * 60 * 16;
            for (int t = 0; t < MaxTicks; t++)
            {
                run.Ticks = t;
                net.Advance(Dt);

                // ---- Hôte (autorité)
                host.Tick(Dt);
                if (set != null)
                {
                    if (!simStarted && (host.State == SessionState.Fighting || host.State == SessionState.Finished)) simStarted = true;
                    if (simStarted)
                    {
                        // MatchManager continue de tiquer le set fini (animations de fin) : AfterTick publie toujours.
                        FighterIntent a = host.State == SessionState.Fighting ? aiHost.Sample(set.Match.A.View, set.Match.B.View, Dt) : FighterIntent.None;
                        FighterIntent b = host.RemoteIntents.Sample(set.Match.B.View, set.Match.A.View, Dt);
                        bool wasFinished = set.IsFinished;
                        set.Tick(a, b, Dt);
                        builder.RecordTick(set);
                        if (!wasFinished && set.IsFinished) host.EndMatch(set.SetWinner, set.WinsA, set.WinsB);
                    }
                    if (host.State >= SessionState.Ready && host.State <= SessionState.Finished) host.PublishState(builder.Build(set));
                }

                // ---- Client (affichage + intentions)
                client.Tick(Dt);
                if (client.State == SessionState.Lobby && !clientChose) clientChose = client.SelectCharacter(clientChar);
                if (!readied && client.State == SessionState.Lobby && host.IsPeerConnected && client.RemoteCharacter == hostChar
                    && host.RemoteCharacter == clientChar)
                {
                    readied = host.SetReady(true) & client.SetReady(true);
                }
                if (client.State == SessionState.Fighting && client.Interpolator.HasState)
                {
                    NetMatchState shown = client.Interpolator.Sample();
                    client.SendIntent(aiClient.Sample(shown.B.ToView(clientData), shown.A.ToView(hostData), Dt));
                    if (shown.Round > current.MaxRoundSeen) current.MaxRoundSeen = shown.Round;
                    // Écart entre l'affichage du client et la vérité de l'hôte (retard de latence + interpolation).
                    if (set.Phase == SetPhase.Round && set.Match.IsLive)
                    {
                        current.ErrorSum += Planar.Distance(shown.B.Position, set.Match.B.Position);
                        current.ErrorSamples++;
                    }
                }
                else if (client.State == SessionState.Fighting) client.SendIntent(FighterIntent.None);

                // ---- Fin d'un set : écran de résultat, puis revanche (les deux acceptent) ou arrêt.
                if (client.State == SessionState.Finished && host.State == SessionState.Finished && finishedAt < 0)
                {
                    finishedAt = t;
                    current.ClientFinalState = client.LatestState;
                }
                if (finishedAt >= 0 && t - finishedAt == 60) current.ClientFinalState = client.LatestState; // derniers états
                if (finishedAt >= 0 && t - finishedAt > 60)
                {
                    if (run.Matches.Count >= matches) break;
                    if (!rematchAsked)
                    {
                        rematchAsked = true;
                        Assert.That(host.RequestRematch(), Is.True);
                        Assert.That(client.RequestRematch(), Is.True);
                    }
                }
                if (rematchAsked && host.State == SessionState.Lobby && client.State == SessionState.Lobby)
                {
                    // Le pont se remet prêt tout seul (persos conservés) : le Start suivant recharge l'arène.
                    Assert.That(host.LocalCharacter, Is.EqualTo(hostChar));
                    Assert.That(client.LocalCharacter, Is.EqualTo(clientChar));
                    host.SetReady(true);
                    client.SetReady(true);
                    rematchAsked = false;
                    finishedAt = -1;
                }
                Assert.That(host.State, Is.Not.EqualTo(SessionState.Disconnected), $"hôte déconnecté ({host.DisconnectReason}) au tick {t}");
                Assert.That(client.State, Is.Not.EqualTo(SessionState.Disconnected), $"client déconnecté ({client.DisconnectReason}) au tick {t}");
            }
            return run;
        }

        static void AssertSameEnd(MatchRecord m, string label)
        {
            SetModel set = m.Set;
            Assert.That(set.IsFinished, Is.True, label + " : le set est allé au bout");
            Assert.That(m.ClientMatchEnded, Is.EqualTo(1), label + " : MatchEnd levé une seule fois");
            Assert.That(m.ClientResult.ScoreHost, Is.EqualTo(set.WinsA), label + " : score hôte");
            Assert.That(m.ClientResult.ScoreClient, Is.EqualTo(set.WinsB), label + " : score client");
            Assert.That(m.ClientResult.Winner, Is.EqualTo(set.SetWinner), label + " : vainqueur");
            Assert.That(m.ClientFinalState.ScoreA, Is.EqualTo(set.WinsA), label + " : état final, score A");
            Assert.That(m.ClientFinalState.ScoreB, Is.EqualTo(set.WinsB), label + " : état final, score B");
            Assert.That(m.ClientFinalState.SetPhase, Is.EqualTo(SetPhase.Finished), label);
            Assert.That(m.ClientFinalState.SetWinner, Is.EqualTo(set.SetWinner), label);
            Assert.That(m.ClientFinalState.Round, Is.EqualTo(set.Round), label);
            Assert.That(m.MaxRoundSeen, Is.EqualTo(set.Round), label + " : le client a vu défiler les manches");
            Assert.That(m.ClientRoundFinished, Is.EqualTo(set.Results.Count), label + " : une bannière par manche");
            Assert.That(m.ClientSetFinished, Is.EqualTo(1), label);
        }

        [Test]
        public void Full_set_with_10_percent_loss_and_60ms_latency_ends_identically_on_both_phones()
        {
            Run run = Play(1, loss: 0.10f, latency: 0.06f, seed: 11);
            Assert.That(run.Matches.Count, Is.EqualTo(1), "le match a démarré");
            MatchRecord m = run.Matches[0];
            AssertSameEnd(m, "set");
            Assert.That(run.Host.State, Is.EqualTo(SessionState.Finished));
            Assert.That(run.Client.State, Is.EqualTo(SessionState.Finished), "le client voit la fin du match");
            Assert.That(Math.Max(m.Set.WinsA, m.Set.WinsB), Is.EqualTo(2), "2 manches gagnantes");

            // Le combattant du client a vraiment joué à distance (intentions → coups portés).
            Assert.That(run.Host.RemoteIntents.AppliedFrames, Is.GreaterThan(1000));
            Assert.That(m.Set.Match.B.HitsLanded + m.Set.Match.B.TechniquesUsed, Is.GreaterThan(0), "le client a frappé");
            Assert.That(m.Set.Match.A.HitsLanded + m.Set.Match.A.TechniquesUsed, Is.GreaterThan(0), "l'hôte a frappé");

            // Affichage du client proche de la vérité (≈ 60 ms + 33 ms d'interpolation de retard).
            Assert.That(m.MeanPositionError, Is.LessThan(0.6f), "écart moyen client / hôte");
            TestContext.WriteLine($"set {m.Set.WinsA}-{m.Set.WinsB} en {m.Set.Round} manches, {run.Ticks} ticks, écart moyen {m.MeanPositionError:F3} m, " +
                                  $"{m.ClientEvents} événements reçus");
        }

        [Test]
        public void Rematch_plays_a_second_full_set_on_the_same_session()
        {
            Run run = Play(2, loss: 0.10f, latency: 0.06f, seed: 23);
            Assert.That(run.Matches.Count, Is.EqualTo(2), "la revanche a démarré");
            AssertSameEnd(run.Matches[0], "set 1");
            AssertSameEnd(run.Matches[1], "set 2");
            Assert.That(run.Client.State, Is.EqualTo(SessionState.Finished));
            Assert.That(run.Matches[1].ClientEvents, Is.GreaterThan(10), "événements de la revanche relayés (identifiants repartis de 1)");
            Assert.That(run.Matches[1].Set.Match.B.HitsLanded + run.Matches[1].Set.Match.B.TechniquesUsed, Is.GreaterThan(0),
                "les intentions du client passent encore après la revanche");
            Assert.That(run.Matches[1].MeanPositionError, Is.LessThan(0.6f));
        }

        [Test]
        public void Full_sets_end_identically_for_several_seeds_and_characters()
        {
            string[] ids = { Roster.Kevin, Roster.Vegeta, Roster.Gaara, Roster.Ichigo, Roster.Byakuya, Roster.Luffy, Roster.Zoro };
            for (int seed = 1; seed <= 3; seed++)
            {
                Run run = Play(1, loss: 0.10f, latency: 0.06f, seed: seed * 101, hostChar: ids[seed], clientChar: ids[seed + 3]);
                Assert.That(run.Matches.Count, Is.EqualTo(1), $"graine {seed}");
                AssertSameEnd(run.Matches[0], $"graine {seed}");
            }
        }
    }
}
