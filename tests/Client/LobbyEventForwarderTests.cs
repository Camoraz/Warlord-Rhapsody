using System.Collections.Generic;
using NUnit.Framework;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Domain;
using WarlordRhapsody.Lobbies.Infrastructure;

namespace WarlordRhapsody.Client.Tests
{
    public class LobbyEventForwarderTests
    {
        private LobbyEventPublisher server;
        private LobbyEventPublisher client;
        private List<ILobbyEvent> received;
        private LobbyEventForwarder forwarder;

        [SetUp]
        public void SetUp()
        {
            server = new LobbyEventPublisher();
            client = new LobbyEventPublisher();
            received = new List<ILobbyEvent>();
            client.SubscribeAll(received.Add);
            forwarder = new LobbyEventForwarder(server, client);
        }

        private static MatchConfiguration AnyConfiguration() => new MatchConfiguration(
            MatchId.New(), new ModeId("duel"), new MapId("m"), 0,
            new[]
            {
                new SeatAssignment(new AccountId("a"), 1, 0, "A"),
                new SeatAssignment(new AccountId("b"), 2, 1, "B"),
            });

        [Test]
        public void Client_Visible_Events_Reach_The_Client_Bus_In_Order()
        {
            var id = LobbyId.New();
            var joined = new PlayerJoined(id, new AccountId("a"), 0);
            var closed = new LobbyClosed(id);

            server.Publish(new ILobbyEvent[] { joined, closed });

            CollectionAssert.AreEqual(new ILobbyEvent[] { joined, closed }, received);
        }

        [Test]
        public void Events_Only_The_Server_Acts_On_Are_Not_Forwarded()
        {
            var id = LobbyId.New();

            server.Publish(new ILobbyEvent[]
            {
                new LobbyStarted(id, AnyConfiguration()),
                new LobbyResumeRequested(id, MatchId.New()),
                new MatchLinked(id, MatchId.New()),
            });

            Assert.AreEqual(1, received.Count);
            Assert.IsInstanceOf<MatchLinked>(received[0]);
        }

        [Test]
        public void After_Dispose_Nothing_Is_Forwarded()
        {
            forwarder.Dispose();

            server.Publish(new ILobbyEvent[] { new LobbyClosed(LobbyId.New()) });

            Assert.IsEmpty(received);
        }
    }
}
