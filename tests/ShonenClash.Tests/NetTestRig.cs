using System;
using ShonenClash.Core;
using ShonenClash.Core.Net;

namespace ShonenClash.Tests
{
    /// <summary>Banc d'essai : un hôte et un client reliés par un réseau loopback simulé, avancés tick par tick.</summary>
    sealed class NetRig
    {
        public const float Dt = MatchModel.FixedStep;

        public readonly LoopbackNetwork Net;
        public readonly LoopbackChannel HostChannel;
        public readonly LoopbackChannel ClientChannel;
        public readonly HostSession Host;
        public readonly ClientSession Client;

        /// <summary>Intention envoyée par le client à chaque tick de combat (null = neutre).</summary>
        public Func<FighterIntent> ClientIntent;
        /// <summary>État publié par l'hôte à chaque tick (null = état synthétique dérivé du tick).</summary>
        public Func<NetMatchState> HostState;
        /// <summary>Intentions échantillonnées par l'hôte en combat, une par tick (null = pas d'échantillonnage).</summary>
        public Action<FighterIntent> OnHostSample;

        public NetRig(float latency = 0f, float loss = 0f, float jitter = 0f, int seed = 7, HostOptions options = null)
        {
            Net = new LoopbackNetwork(seed) { Latency = latency, LossRate = loss, Jitter = jitter };
            HostChannel = Net.CreateChannel(NetProtocol.DefaultGamePort);
            ClientChannel = Net.CreateChannel();
            Host = new HostSession(HostChannel, options ?? new HostOptions { PlayerName = "Kevin", RoomName = "Salon de Kevin", Seed = 42, Advertise = false });
            Client = new ClientSession(ClientChannel, "Ami", 99);
        }

        public void Step(int ticks = 1)
        {
            for (int i = 0; i < ticks; i++)
            {
                Net.Advance(Dt);
                Host.Tick(Dt);
                if (Host.State == SessionState.Fighting && OnHostSample != null) OnHostSample(Host.RemoteIntents.Next());
                if (Host.State == SessionState.Ready || Host.State == SessionState.Fighting || Host.State == SessionState.Finished)
                    Host.PublishState(HostState != null ? HostState() : SyntheticState(Host.CurrentTick));
                Client.Tick(Dt);
                if (Client.State == SessionState.Fighting) Client.SendIntent(ClientIntent != null ? ClientIntent() : FighterIntent.None);
            }
        }

        /// <summary>Avance jusqu'à la condition (vrai) ou l'échéance (faux).</summary>
        public bool StepUntil(Func<bool> condition, float maxSeconds = 10f)
        {
            int max = (int)(maxSeconds / Dt);
            for (int i = 0; i < max; i++)
            {
                if (condition()) return true;
                Step();
            }
            return condition();
        }

        public bool Connect(float maxSeconds = 10f)
        {
            Host.Open();
            Client.Connect(HostChannel.LocalAddress);
            return StepUntil(() => Host.State == SessionState.Lobby && Host.IsPeerConnected && Client.State == SessionState.Lobby, maxSeconds);
        }

        public bool StartMatch(string hostCharacter = "goku", string clientCharacter = "naruto", float maxSeconds = 15f)
        {
            Host.SelectCharacter(hostCharacter);
            Client.SelectCharacter(clientCharacter);
            if (!StepUntil(() => Host.RemoteCharacter == clientCharacter && Client.RemoteCharacter == hostCharacter, maxSeconds)) return false;
            Host.SetReady(true);
            Client.SetReady(true);
            return StepUntil(() => Host.State == SessionState.Fighting && Client.State == SessionState.Fighting, maxSeconds);
        }

        /// <summary>État factice : A avance de 1 cm par tick en X, B reste immobile.</summary>
        public static NetMatchState SyntheticState(uint tick)
        {
            return new NetMatchState
            {
                Phase = MatchPhase.Fighting,
                TimeLeft = 90f - tick * Dt,
                Winner = -1,
                A = new NetFighterState { Position = new Planar(tick * 0.01f, -3f), Facing = new Planar(0f, 1f), Hp = 100f, MaxHp = 100f },
                B = new NetFighterState { Position = new Planar(0f, 3f), Facing = new Planar(0f, -1f), Hp = 100f, MaxHp = 100f },
            };
        }
    }
}
