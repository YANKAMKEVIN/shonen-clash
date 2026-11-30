using System;
using NUnit.Framework;
using ShonenClash.Core.Progression;

namespace ShonenClash.Tests
{
    public class RecentFightsTests
    {
        static FightRecord Fight(int i) => new FightRecord
        {
            Mode = "versus", Character = "sora", Opponent = "n" + i, Outcome = i % 3 - 1, Seconds = 30.5f + i, MaxCombo = i,
            DateUtc = FightRecord.FormatDate(new DateTime(2026, 11, 23, 20, i, 0, DateTimeKind.Utc)),
        };

        [Test]
        public void Keeps_the_ten_latest_newest_first()
        {
            var r = new RecentFights();
            for (int i = 0; i < 13; i++) r.Add(Fight(i));
            Assert.That(r.Count, Is.EqualTo(10));
            Assert.That(r.Items[0].Opponent, Is.EqualTo("n12"));
            Assert.That(r.Items[9].Opponent, Is.EqualTo("n3"), "les trois plus anciens sont sortis");
            Assert.That(r.Items[0].DateUtc, Is.EqualTo("2026-11-23T20:12:00Z"));
        }

        [Test]
        public void History_survives_a_save()
        {
            var p = PlayerProfile.CreateNew();
            for (int i = 0; i < 4; i++) p.Recent.Add(Fight(i));
            Assert.That(ProfileSerializer.TryDeserialize(ProfileSerializer.Serialize(p), out PlayerProfile back), Is.True);
            Assert.That(back.Recent.Count, Is.EqualTo(4));
            FightRecord top = back.Recent.Items[0];
            Assert.That(top.Opponent, Is.EqualTo("n3"));
            Assert.That(top.Outcome, Is.EqualTo(-1));
            Assert.That(top.OutcomeLabel, Is.EqualTo("DÉFAITE"));
            Assert.That(top.Seconds, Is.EqualTo(33.5f));
            Assert.That(top.MaxCombo, Is.EqualTo(3));
            Assert.That(top.Mode, Is.EqualTo("versus"));
        }

        [Test]
        public void Damaged_history_is_read_tolerantly()
        {
            string json = "{\"version\":2,\"recent\":[5,{\"me\":\"ilan\",\"result\":7,\"seconds\":-3},{}]}";
            Assert.That(ProfileSerializer.TryDeserialize(json, out PlayerProfile p), Is.True);
            Assert.That(p.Recent.Count, Is.EqualTo(2));
            Assert.That(p.Recent.Items[0].Outcome, Is.EqualTo(1));
            Assert.That(p.Recent.Items[0].Seconds, Is.Zero);
            Assert.That(p.Recent.Items[1].Character, Is.Empty);
        }
    }
}
