using UnityEngine;
using UnityEngine.SceneManagement;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Lobbies.Application;
using WarlordRhapsody.Lobbies.Infrastructure;
using WarlordRhapsody.Matches.Application;

namespace WarlordRhapsody.Client
{
    /// <summary>
    /// Composition root.
    /// This runs before the first scene loads, so pressing Play in ANY scene has services ready.
    /// </summary>
    public static class GameRoot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            // With domain reload disabled (Enter Play Mode options) statics survive between runs:
            // release the previous graph before building the next one.
            App.Services?.Dispose();
            App.Services = Build(sceneName => SceneManager.LoadScene(sceneName));
        }

        /// <summary>Separate from Boot so a test can build the same graph with a fake scene loader.</summary>
        public static AppServices Build(System.Action<string> loadScene)
        {
            Debug.Log("Initialized root");

            // Two buses. The server bus is private to the authoritative side (lobby service, bridge);
            // the client bus is what the UI and SceneFlow observe. The forwarder connects them.
            // A guest will feed the client bus from the network instead. TODO(session runtimes):
            // the server half moves into the host runtime, which owns and disposes it.
            var serverBus = new LobbyEventPublisher();
            var clientBus = new LobbyEventPublisher();

            var lobbies = new LobbyService(
                new InMemoryLobbyRepository(),
                GameModes.All,
                new NoSavedMatches(),          // TODO: real adapter when save/continue exists
                new RandomIdSource(),
                serverBus,
                GameBots.All);

            var maps = new StaticMapCatalog();
            var matches = new MatchService(maps, new InMemoryMatchRepository());

            var bridge = new LobbyMatchBridge(serverBus, lobbies, matches);   // LobbyStarted -> create match -> OnMatchCreated/Failed
            var forwarder = new LobbyEventForwarder(serverBus, clientBus);

            var session = new LocalSession(new AccountId("local-player"), "Player");   // TODO: real account/profile
            var flow = new SceneFlow(session, clientBus, loadScene);

            var services = new AppServices
            {
                Lobbies = lobbies,
                ClientBus = clientBus,
                Matches = matches,
                Maps = maps,
                Session = session,
                Flow = flow,
            };

            services.Own(forwarder);
            services.Own(bridge);
            services.Own(flow);
            return services;
        }

        // ------------------------------------------------------------------ mock adapters

        private sealed class NoSavedMatches : ISavedMatchCatalog
        {
            public bool TryGet(MatchId id, out SavedMatchInfo info) { info = null; return false; }
        }

        private sealed class StaticMapCatalog : IMapCatalog
        {
            public bool TryGet(MapId id, out MapDefinition map)
            {
                map = new MapDefinition(5, 10);   // placeholder
                return true;
            }
        }
    }
}
