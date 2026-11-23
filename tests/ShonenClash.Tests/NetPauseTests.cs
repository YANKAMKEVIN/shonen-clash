using NUnit.Framework;
using ShonenClash.Core.Net;

namespace ShonenClash.Tests
{
    /// <summary>Pause réseau : un joueur qui part en arrière-plan gèle le combat au lieu de couper la session en 3 s.</summary>
    public class NetPauseTests
    {
        const float Dt = NetRig.Dt;

        /// <summary>Avance seulement l'hôte (le client est suspendu : son application ne tourne plus).</summary>
        static void StepHostOnly(NetRig rig, float seconds)
        {
            int ticks = (int)(seconds / Dt);
            for (int i = 0; i < ticks; i++)
            {
                rig.Net.Advance(Dt);
                rig.Host.Tick(Dt);
            }
        }

        [Test]
        public void Client_going_to_background_freezes_the_match_on_the_host()
        {
            var rig = new NetRig(latency: 0.03f);
            Assert.That(rig.Connect(), Is.True);
            Assert.That(rig.StartMatch(), Is.True);
            int awayEvents = 0;
            bool lastAway = false;
            rig.Host.RemoteAwayChanged += a => { awayEvents++; lastAway = a; };

            Assert.That(rig.Client.SetLocalAway(true), Is.True);
            Assert.That(rig.Client.LocalAway, Is.True);
            Assert.That(rig.Client.MatchFrozen, Is.True, "le client sait aussi que le combat est gelé");
            StepHostOnly(rig, 0.2f);

            Assert.That(rig.Host.RemoteAway, Is.True);
            Assert.That(rig.Host.MatchFrozen, Is.True, "l'hôte gèle la manche");
            Assert.That(awayEvents, Is.EqualTo(1));
            Assert.That(lastAway, Is.True);
            Assert.That(rig.Host.RemoteAwayTimeLeft, Is.InRange(19f, 20f));
        }

        [Test]
        public void Absence_shorter_than_twenty_seconds_keeps_the_session()
        {
            var rig = new NetRig(latency: 0.03f);
            Assert.That(rig.Connect(), Is.True);
            Assert.That(rig.StartMatch(), Is.True);

            rig.Client.SetLocalAway(true);
            StepHostOnly(rig, 12f); // bien plus que les 3 s de l'ancien délai
            Assert.That(rig.Host.State, Is.EqualTo(SessionState.Fighting));
            Assert.That(rig.Host.MatchFrozen, Is.True);

            // Retour : le client se réveille et l'annonce.
            rig.Client.SetLocalAway(false);
            Assert.That(rig.StepUntil(() => !rig.Host.RemoteAway, 1f), Is.True);
            Assert.That(rig.Host.MatchFrozen, Is.False, "le combat reprend");
            Assert.That(rig.Client.State, Is.EqualTo(SessionState.Fighting));
            rig.Step(300);
            Assert.That(rig.Host.State, Is.EqualTo(SessionState.Fighting), "la session vit après le retour");
            Assert.That(rig.Client.State, Is.EqualTo(SessionState.Fighting));
        }

        [Test]
        public void Absence_longer_than_twenty_seconds_ends_in_timeout()
        {
            var rig = new NetRig(latency: 0.03f);
            Assert.That(rig.Connect(), Is.True);
            Assert.That(rig.StartMatch(), Is.True);

            rig.Client.SetLocalAway(true);
            StepHostOnly(rig, 19f);
            Assert.That(rig.Host.State, Is.EqualTo(SessionState.Fighting));
            StepHostOnly(rig, 2f);
            Assert.That(rig.Host.State, Is.EqualTo(SessionState.Disconnected));
            Assert.That(rig.Host.DisconnectReason, Is.EqualTo(DisconnectReason.Timeout));
        }

        [Test]
        public void Silent_loss_without_announcement_still_times_out_after_three_seconds()
        {
            var rig = new NetRig();
            Assert.That(rig.Connect(), Is.True);
            Assert.That(rig.StartMatch(), Is.True);
            StepHostOnly(rig, 3.5f);
            Assert.That(rig.Host.State, Is.EqualTo(SessionState.Disconnected));
            Assert.That(rig.Host.DisconnectReason, Is.EqualTo(DisconnectReason.Timeout));
        }

        [Test]
        public void Announcement_survives_packet_loss_thanks_to_the_burst()
        {
            // 40 % de perte : la rafale (2 envois) puis la ré-émission une fois revenu suffisent.
            int arrived = 0;
            for (int s = 0; s < 20; s++)
            {
                var r = new NetRig(latency: 0.02f, loss: 0.4f, seed: 100 + s);
                if (!r.Connect() || !r.StartMatch()) continue;
                r.Client.SetLocalAway(true);
                StepHostOnly(r, 0.5f);
                if (r.Host.RemoteAway) arrived++;
            }
            Assert.That(arrived, Is.GreaterThanOrEqualTo(14), "1 - 0,4² = 84 % des annonces arrivent malgré la suspension");
        }

        [Test]
        public void Host_going_away_is_shown_on_the_client_and_away_needs_a_peer()
        {
            var rig = new NetRig();
            Assert.That(rig.Host.SetLocalAway(true), Is.False, "pas de pair : rien à annoncer");
            Assert.That(rig.Connect(), Is.True);
            Assert.That(rig.Host.SetLocalAway(true), Is.True);
            Assert.That(rig.Host.SetLocalAway(true), Is.True, "idempotent");
            rig.Net.Advance(Dt);
            rig.Client.Tick(Dt);
            Assert.That(rig.Client.RemoteAway, Is.True);
            Assert.That(rig.Client.IsPaused, Is.True);
            Assert.That(rig.Client.MatchFrozen, Is.False, "au lobby, rien à geler");
        }
    }
}
