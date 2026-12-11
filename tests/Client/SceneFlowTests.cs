using System.Collections.Generic;
using NUnit.Framework;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Domain;
using WarlordRhapsody.Lobbies.Infrastructure;

namespace WarlordRhapsody.Client.Tests
{
    public class SceneFlowTests
    {
        private LobbyEventPublisher bus;
        private LocalSession session;
        private List<string> loads;
        private SceneFlow flow;

        [SetUp]
        public void SetUp()
        {
            bus = new LobbyEventPublisher();
            session = new LocalSession(new AccountId("me"), "Me");
            loads = new List<string>();
            flow = new SceneFlow(session, bus, loads.Add);
        }

        [Test]
        public void A_Closed_Lobby_Sends_The_Player_To_The_Menu()
        {
            var id = LobbyId.New();
            flow.ToLobby(id);

            bus.Publish(new ILobbyEvent[] { new LobbyClosed(id) });

            CollectionAssert.AreEqual(new[] { SceneNames.Lobby, SceneNames.MainMenu }, loads);
        }

        [Test]
        public void Events_Of_Other_Lobbies_Are_Ignored()
        {
            flow.ToLobby(LobbyId.New());

            bus.Publish(new ILobbyEvent[] { new LobbyClosed(LobbyId.New()) });

            CollectionAssert.AreEqual(new[] { SceneNames.Lobby }, loads);
        }

        [Test]
        public void After_Dispose_Events_No_Longer_Change_Scenes()
        {
            var id = LobbyId.New();
            flow.ToLobby(id);
            flow.Dispose();

            bus.Publish(new ILobbyEvent[] { new LobbyClosed(id), new LobbyReopened(id), new MatchLinked(id, MatchId.New()) });

            CollectionAssert.AreEqual(new[] { SceneNames.Lobby }, loads);
            Assert.IsNull(session.CurrentMatch, "a disposed flow must not touch the session either");
        }

        [Test]
        public void After_Dispose_The_User_Driven_Transitions_Still_Work()
        {
            flow.Dispose();

            flow.ToMenu();

            CollectionAssert.AreEqual(new[] { SceneNames.MainMenu }, loads);
        }
    }
}
