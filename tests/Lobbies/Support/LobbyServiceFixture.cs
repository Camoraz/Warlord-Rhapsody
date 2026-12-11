using System.Collections.Generic;
using NUnit.Framework;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Application;
using WarlordRhapsody.Lobbies.Domain;
using WarlordRhapsody.Lobbies.Infrastructure;

namespace WarlordRhapsody.Lobbies.Tests
{
    /// <summary>
    /// A LobbyService wired with real in-memory adapters and deterministic fakes. Derive from it for
    /// application-level and integration tests; call <see cref="BuildService"/> again to change the
    /// available modes.
    /// </summary>
    public abstract class LobbyServiceFixture
    {
        protected InMemoryLobbyRepository repository;
        protected LobbyEventPublisher bus;              // real publisher: tests may Subscribe a fake Matches context
        protected RecordingPublisher published;         // records everything that goes through the bus
        protected FakeSavedMatchCatalog savedMatches;
        protected SequentialIdSource ids;
        protected LobbyService service;

        [SetUp]
        public void BaseSetUp()
        {
            repository = new InMemoryLobbyRepository();
            bus = new LobbyEventPublisher();
            published = new RecordingPublisher(bus);
            savedMatches = new FakeSavedMatchCatalog();
            ids = new SequentialIdSource();
            service = BuildService(TestModes.All);
        }

        protected LobbyService BuildService(IReadOnlyDictionary<ModeId, ModeDescriptor> modes) =>
            new LobbyService(repository, modes, savedMatches, ids, published, TestBots.All);

        // ------------------------------------------------------------ shortcuts

        /// <summary>
        /// On default, Alice creates a game on skirmish mode.
        /// </summary>
        protected LobbyId CreateLobby(ModeDescriptor mode = null, AccountId host = null, int? maxPlayers = null)
        {
            mode ??= TestModes.Skirmish;
            host ??= Accounts.Alice;
            return Check.Ok(service.CreateLobby(host, host.Value, TestModes.SettingsFor(mode, maxPlayers)));
        }

        protected void Join(LobbyId lobby, params AccountId[] players)
        {
            foreach (var who in players)
                Check.Ok(service.Join(lobby, who, who.Value));
        }

        protected void Ready(LobbyId lobby, params AccountId[] players)
        {
            foreach (var who in players)
                Check.Ok(service.SetReady(lobby, who, true));
        }

        /// <summary>The stored aggregate, for asserting on state the service does not return.</summary>
        protected Lobby Stored(LobbyId id)
        {
            Assert.IsTrue(repository.TryGet(id, out var lobby), $"Lobby {id} is not in the repository");
            return lobby;
        }
    }
}
