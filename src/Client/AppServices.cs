using System;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Application;
using WarlordRhapsody.Lobbies.Infrastructure;
using WarlordRhapsody.Matches.Application;

namespace WarlordRhapsody.Client
{
    /// <summary>
    /// Everything that must outlive a scene. Built exactly once, by <see cref="GameRoot"/>.
    ///
    /// Disposing it releases every subscription the graph made (bridge, forwarder, scene flow), so
    /// a rebuilt graph never competes with a stale one.
    /// </summary>
    public sealed class AppServices : IDisposable
    {
        public LobbyService Lobbies;

        /// <summary>
        /// What the UI and <see cref="SceneFlow"/> observe: the lobby events this client is told
        /// about. The server-side bus is private to whoever runs the services (see
        /// <see cref="GameRoot.Build"/>) and is not exposed.
        /// </summary>
        public LobbyEventPublisher ClientBus;

        public MatchService Matches;
        public IMapCatalog Maps;
        public LocalSession Session;
        public SceneFlow Flow;

        private readonly DisposableBag owned = new();

        /// <summary>Registers something that must be released together with these services.</summary>
        internal void Own(IDisposable disposable) => owned.Add(disposable);

        public void Dispose() => owned.Dispose();
    }

    /// <summary>
    /// The only static in the design. Read it ONLY from scene bootstrappers; everything below them
    /// (screens, controllers, input states) receives what it needs through Initialize/constructors.
    /// </summary>
    public static class App
    {
        public static AppServices Services { get; internal set; }
    }

    /// <summary>What the local player is doing right now. Survives scene loads, dies with the app.</summary>
    public sealed class LocalSession
    {
        public LocalSession(AccountId account, string displayName)
        {
            Account = account;
            DisplayName = displayName;
        }

        public AccountId Account { get; }
        public string DisplayName { get; }

        /// <summary>Set when entering a lobby, cleared when leaving, being kicked, or the lobby closes.</summary>
        public LobbyId CurrentLobby { get; set; }

        /// <summary>Set by SceneFlow right before the Gameplay scene loads; read by its bootstrapper.</summary>
        public MatchId CurrentMatch { get; set; }
    }
}