using NUnit.Framework;
using ShonenClash.Core.Net;

namespace ShonenClash.Tests
{
    /// <summary>Code de salon court (dernier octet de l'IP de l'hôte) au lieu de l'IP complète.</summary>
    public class NetRoomCodeTests
    {
        static readonly NetAddress Host = new NetAddress(192, 168, 1, 124, NetProtocol.DefaultGamePort);
        static readonly NetAddress Client = new NetAddress(192, 168, 1, 37, 50000);

        [Test]
        public void Host_shows_its_last_octet()
        {
            Assert.That(Host.RoomCode(), Is.EqualTo("124"));
            Assert.That(Host.RoomCode(2), Is.EqualTo("1.124"));
        }

        [Test]
        public void Client_completes_the_code_with_its_own_subnet()
        {
            Assert.That(NetAddress.TryParseHostInput(" 124 ", Client, NetProtocol.DefaultGamePort, out NetAddress a), Is.True);
            Assert.That(a, Is.EqualTo(Host));
            var wide = new NetAddress(10, 0, 7, 9, 1);
            Assert.That(NetAddress.TryParseHostInput("3.124", wide, 47778, out NetAddress b), Is.True);
            Assert.That(b.IpString, Is.EqualTo("10.0.3.124"));
        }

        [Test]
        public void Full_addresses_still_work()
        {
            Assert.That(NetAddress.TryParseHostInput("192.168.43.1", Client, 47778, out NetAddress a), Is.True);
            Assert.That(a.IpString, Is.EqualTo("192.168.43.1"));
            Assert.That(NetAddress.TryParseHostInput("192.168.43.1:5000", Client, 47778, out NetAddress b), Is.True);
            Assert.That(b.Port, Is.EqualTo(5000));
        }

        [TestCase("")]
        [TestCase("abc")]
        [TestCase("0")]
        [TestCase("255")]
        [TestCase("256")]
        [TestCase("1.2.3")]
        [TestCase("-4")]
        [TestCase("12a")]
        [TestCase("1..2")]
        public void Bad_codes_are_refused(string text)
        {
            Assert.That(NetAddress.TryParseHostInput(text, Client, 47778, out _), Is.False);
        }

        [Test]
        public void A_code_needs_a_known_local_address()
        {
            Assert.That(NetAddress.TryParseHostInput("124", default, 47778, out _), Is.False);
        }
    }
}
