using System.Collections.Generic;
using NUnit.Framework;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Domain;

namespace WarlordRhapsody.Client.Tests
{
    /// <summary>The composed graph: server bus, forwarder, client bus and scene flow working together.</summary>
    public class GameRootTests
    {
        private List<string> loads;

        [SetUp]
        public void SetUp() => loads = new List<string>();

        private static LobbyId HostALobby(AppServices services)
        {
            var settings = new LobbySettings(GameModes.Skirmish.Id, new MapId("default"), 4);
            var created = services.Lobbies.CreateLobby(services.Session.Account, services.Session.DisplayName, settings);
            Assert.IsTrue(created.IsSuccess);
            return created.Value;
        }

        [Test]
        public void A_Server_Event_Reaches_The_Scene_Flow_Through_The_Forwarder()
        {
            using var services = GameRoot.Build(loads.Add);
            var id = HostALobby(services);
            services.Flow.ToLobby(id);

            // The only player leaves: the lobby closes, the server bus publishes LobbyClosed.
            services.Lobbies.Leave(id, services.Session.Account);

            CollectionAssert.AreEqual(new[] { SceneNames.Lobby, SceneNames.MainMenu }, loads);
        }

        [Test]
        public void The_Client_Bus_Sees_Lobby_Events_Of_The_Server()
        {
            using var services = GameRoot.Build(loads.Add);
            var seen = new List<ILobbyEvent>();
            services.ClientBus.SubscribeAll(seen.Add);

            HostALobby(services);

            Assert.IsTrue(seen.Exists(e => e is LobbyCreated));
            Assert.IsTrue(seen.Exists(e => e is PlayerJoined));
        }

        [Test]
        public void A_Disposed_Graph_No_Longer_Drives_Scene_Changes()
        {
            var services = GameRoot.Build(loads.Add);
            var id = HostALobby(services);
            services.Flow.ToLobby(id);
            services.Dispose();

            services.Lobbies.Leave(id, services.Session.Account);

            CollectionAssert.AreEqual(new[] { SceneNames.Lobby }, loads, "no MainMenu: the flow was released");
        }

        [Test]
        public void Disposing_Twice_Is_Harmless()
        {
            var services = GameRoot.Build(loads.Add);

            services.Dispose();

            Assert.DoesNotThrow(() => services.Dispose());
        }
    }
}
