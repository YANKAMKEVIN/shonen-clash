using System;
using System.Collections.Generic;
using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Net;

namespace ShonenClash.Tests
{
    /// <summary>
    /// Bout en bout hors Unity : un hôte qui simule un set complet (SetModel) et un client qui ne simule pas.
    /// Côté hôte, le combattant A est piloté par une SimpleAi locale, B par <see cref="HostSession.RemoteIntents"/> ;
    /// côté client, une autre SimpleAi lit l'état interpolé et envoie ses intentions. Réseau dégradé : 10 % de perte,
    /// 60 ms de latence (aller simple) et un peu de gigue. Reproduit ce que fera le pont arène (phase 2).
    /// </summary>
    public class NetEndToEndTests
    {
        const float Dt = MatchModel.FixedStep;

        sealed class Outcome
        {
            public SetModel Set;
            public HostSession Host;
            public ClientSession Client;
            public MatchEndMessage ClientResult;
            public int ClientMatchEnded;
            public NetMatchState ClientFinalState;
            public readonly List<NetMatchEvent> ClientEvents = new List<NetMatchEvent>();
            public int ClientRoundFinished;
            public int ClientSetFinished;
            public float MeanPositionError;
            public float MaxRoundSeen;
            public int Ticks;
        }

        static Outcome PlaySet(float loss, float latency, int seed, string hostChar = Roster.Goku, string clientChar = Roster.Naruto)
        {
            var net = new LoopbackNetwork(seed) { LossRate = loss, Latency = latency, Jitter = 0.01f };
            var hostChannel = net.CreateChannel(NetProtocol.DefaultGamePort);
            var clientChannel = net.CreateChannel();
            var rules = new NetMatchRules { RoundSeconds = 45f, RoundsToWin = 2, SuddenDeathSeconds = 10f, ArenaId = "noyau" };
            var host = new HostSession(hostChannel, new HostOptions { PlayerName = "Kevin", RoomName = "Kevin", Seed = seed, Rules = rules, Advertise = false });
            var client = new ClientSession(clientChannel, "Ami", 1234);
            var o = new Outcome { Host = host, Client = client };

            client.MatchEnded += r => { o.ClientResult = r; o.ClientMatchEnded++; };
            client.MatchEventReceived += e =>
            {
                o.ClientEvents.Add(e);
                if (e.Type == MatchEventType.RoundFinished) o.ClientRoundFinished++;
                if (e.Type == MatchEventType.SetFinished) o.ClientSetFinished++;
            };

            SetModel set = null;
            NetStateBuilder builder = null;
            var aiHost = new SimpleAi(AiLevel.Normal, seed * 7 + 1);
            var aiClient = new SimpleAi(AiLevel.Normal, seed * 7 + 2);
            CharacterData hostData = Roster.Get(hostChar), clientData = Roster.Get(clientChar);
            host.MatchStarting += () =>
            {
                // Comme l'arène : le set se construit au Start, avec les persos et les règles de la session.
                set = new SetModel(Roster.Get(host.LocalCharacter).CreateFighter(new Planar(0f, -3f)),
                    Roster.Get(host.RemoteCharacter).CreateFighter(new Planar(0f, 3f)), host.Rules.ToSetRules());
                builder = new NetStateBuilder();
            };

            host.Open();
            client.Connect(hostChannel.LocalAddress);
            host.SelectCharacter(hostChar);

            double errorSum = 0;
            int errorSamples = 0;
            bool clientChose = false, readied = false;
            int afterEnd = -1;
            const int MaxTicks = 60 * 60 * 8;
            for (int t = 0; t < MaxTicks; t++)
            {
                o.Ticks = t;
                net.Advance(Dt);

                // ---- Hôte (autorité)
                host.Tick(Dt);
                if (host.State == SessionState.Fighting && set != null && !set.IsFinished)
                {
                    FighterIntent a = aiHost.Sample(set.Match.A.View, set.Match.B.View, Dt);
                    FighterIntent b = host.RemoteIntents.Sample(set.Match.B.View, set.Match.A.View, Dt);
                    set.Tick(a, b, Dt);
                    builder.RecordTick(set);
                    if (set.IsFinished) host.EndMatch(set.SetWinner, set.WinsA, set.WinsB);
                }
                else if (host.State == SessionState.Finished && set != null)
                {
                    // L'arène continue d'animer le match fini (chutes) : on garde les événements et les états.
                    set.Tick(FighterIntent.None, FighterIntent.None, Dt);
                    builder.RecordTick(set);
                }
                if (set != null && host.State >= SessionState.Ready && host.State <= SessionState.Finished)
                    host.PublishState(builder.Build(set));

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
                    FighterView self = shown.B.ToView(clientData), foe = shown.A.ToView(hostData);
                    client.SendIntent(aiClient.Sample(self, foe, Dt));
                    if (shown.Round > o.MaxRoundSeen) o.MaxRoundSeen = shown.Round;

                    // Écart entre l'affichage du client et la vérité de l'hôte (retard de latence + interpolation).
                    if (set != null && set.Phase == SetPhase.Round && set.Match.IsLive)
                    {
                        errorSum += Planar.Distance(shown.B.Position, set.Match.B.Position);
                        errorSamples++;
                    }
                }
                else if (client.State == SessionState.Fighting) client.SendIntent(FighterIntent.None);

                if (client.State == SessionState.Finished && afterEnd < 0) afterEnd = t;
                if (afterEnd >= 0 && t - afterEnd > 60) break; // une seconde de plus pour les derniers états
                Assert.That(host.State, Is.Not.EqualTo(SessionState.Disconnected), $"hôte déconnecté ({host.DisconnectReason}) au tick {t}");
                Assert.That(client.State, Is.Not.EqualTo(SessionState.Disconnected), $"client déconnecté ({client.DisconnectReason}) au tick {t}");
            }

            o.Set = set;
            o.ClientFinalState = client.LatestState;
            o.MeanPositionError = errorSamples > 0 ? (float)(errorSum / errorSamples) : float.NaN;
            return o;
        }

        [Test]
        public void Full_set_with_10_percent_loss_and_60ms_latency_ends_identically_on_both_phones()
        {
            Outcome o = PlaySet(loss: 0.10f, latency: 0.06f, seed: 11);
            SetModel set = o.Set;

            Assert.That(set, Is.Not.Null, "le match a démarré");
            Assert.That(set.IsFinished, Is.True, "le set est allé au bout");
            Assert.That(o.Host.State, Is.EqualTo(SessionState.Finished));
            Assert.That(o.Client.State, Is.EqualTo(SessionState.Finished), "le client voit la fin du match");
            Assert.That(o.ClientMatchEnded, Is.EqualTo(1), "MatchEnd levé une seule fois");

            // Mêmes scores de manches des deux côtés.
            Assert.That(o.ClientResult.ScoreHost, Is.EqualTo(set.WinsA));
            Assert.That(o.ClientResult.ScoreClient, Is.EqualTo(set.WinsB));
            Assert.That(o.ClientResult.Winner, Is.EqualTo(set.SetWinner));
            Assert.That(Math.Max(set.WinsA, set.WinsB), Is.EqualTo(2), "2 manches gagnantes");
            Assert.That(o.ClientFinalState.ScoreA, Is.EqualTo(set.WinsA), "état final : score A");
            Assert.That(o.ClientFinalState.ScoreB, Is.EqualTo(set.WinsB), "état final : score B");
            Assert.That(o.ClientFinalState.SetPhase, Is.EqualTo(SetPhase.Finished));
            Assert.That(o.ClientFinalState.SetWinner, Is.EqualTo(set.SetWinner));
            Assert.That(o.ClientFinalState.Round, Is.EqualTo(set.Round));
            Assert.That(o.MaxRoundSeen, Is.EqualTo(set.Round), "le client a vu défiler les manches");

            // Bannières de manches : chaque fin de manche et la fin du set arrivent une fois malgré la perte.
            Assert.That(o.ClientRoundFinished, Is.EqualTo(set.Results.Count), "une bannière par manche");
            Assert.That(o.ClientSetFinished, Is.EqualTo(1));

            // Le combattant du client a vraiment joué à distance (intentions → coups portés).
            Assert.That(o.Host.RemoteIntents.AppliedFrames, Is.GreaterThan(1000));
            Assert.That(set.Match.B.HitsLanded + set.Match.B.TechniquesUsed, Is.GreaterThan(0), "le client a frappé");
            Assert.That(set.Match.A.HitsLanded + set.Match.A.TechniquesUsed, Is.GreaterThan(0), "l'hôte a frappé");

            // Affichage du client proche de la vérité (≈ 60 ms + 33 ms d'interpolation de retard, vitesse ≤ ~6 m/s).
            Assert.That(o.MeanPositionError, Is.LessThan(0.6f), "écart moyen client / hôte");
            TestContext.WriteLine($"set {set.WinsA}-{set.WinsB} en {set.Round} manches, {o.Ticks} ticks, écart moyen {o.MeanPositionError:F3} m, " +
                                  $"{o.ClientEvents.Count} événements reçus, états perdus côté client {o.Client.StaleStates}");
        }

        [Test]
        public void Full_sets_end_identically_for_several_seeds_and_characters()
        {
            string[] ids = { Roster.Kevin, Roster.Vegeta, Roster.Gaara, Roster.Ichigo, Roster.Byakuya, Roster.Luffy, Roster.Zoro };
            for (int seed = 1; seed <= 3; seed++)
            {
                Outcome o = PlaySet(loss: 0.10f, latency: 0.06f, seed: seed * 101, hostChar: ids[seed], clientChar: ids[seed + 3]);
                Assert.That(o.Set.IsFinished, Is.True, $"graine {seed}");
                Assert.That(o.Client.State, Is.EqualTo(SessionState.Finished), $"graine {seed}");
                Assert.That(o.ClientResult.ScoreHost, Is.EqualTo(o.Set.WinsA), $"graine {seed}");
                Assert.That(o.ClientResult.ScoreClient, Is.EqualTo(o.Set.WinsB), $"graine {seed}");
                Assert.That(o.ClientRoundFinished, Is.EqualTo(o.Set.Results.Count), $"graine {seed}");
            }
        }
    }
}
