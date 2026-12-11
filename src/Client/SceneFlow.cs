using System;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Domain;
using WarlordRhapsody.Lobbies.Infrastructure;

namespace WarlordRhapsody.Client
{
    public static class SceneNames
    {
        public const string MainMenu = "MainMenu";
        public const string Lobby = "Lobby";
        public const string Gameplay = "Gameplay";
    }

    /// <summary>
    /// Owns every "this happened, so go to that scene" decision.
    ///
    /// Two kinds of transition:
    ///  - user-driven: menu/lobby code calls <see cref="ToLobby"/> / <see cref="ToMenu"/> after a click
    ///  - event-driven: the subscriptions below, for things that happen TO the player
    /// </summary>
    public sealed class SceneFlow : IDisposable
    {
        private readonly LocalSession session;
        private readonly Action<string> load;
        private readonly DisposableBag subscriptions = new();

        public SceneFlow(LocalSession session, LobbyEventPublisher bus, Action<string> load)
        {
            this.session = session;
            this.load = load;

            // The bridge creates the match synchronously on LobbyStarted and reports back, which
            // publishes MatchLinked. That is the moment the match exists, so that is when we go.
            subscriptions.Add(bus.Subscribe<MatchLinked>(e =>
            {
                if (!IsMine(e.LobbyId)) return;
                session.CurrentMatch = e.MatchId;
                load(SceneNames.Gameplay);
            }));

            // Match over (or failed to start) in a normal lobby: back to the same lobby.
            subscriptions.Add(bus.Subscribe<LobbyReopened>(e =>
            {
                if (IsMine(e.LobbyId)) load(SceneNames.Lobby);
            }));

            // Lobby gone (last player left, or a resume lobby finished): back to the menu.
            subscriptions.Add(bus.Subscribe<LobbyClosed>(e =>
            {
                if (IsMine(e.LobbyId)) LeaveToMenu();
            }));

            // Kicked: back to the menu. Leaving voluntarily is handled by ToMenu() from the click.
            subscriptions.Add(bus.Subscribe<PlayerLeft>(e =>
            {
                if (IsMine(e.LobbyId) && e.WasKicked && e.Account == session.Account) LeaveToMenu();
            }));
        }

        /// <summary>
        /// Stops reacting to lobby events. The direct calls (<see cref="ToLobby"/>, <see cref="ToMenu"/>)
        /// keep working: they are user-driven and need no subscription.
        /// </summary>
        public void Dispose() => subscriptions.Dispose();

        // user-driven
        public void ToLobby(LobbyId id)
        {
            session.CurrentLobby = id;
            load(SceneNames.Lobby);
        }

        public void ToMenu() => LeaveToMenu();

        // helpers

        /// <summary>Lobby events are published for every lobby, and a client only cares about its own.</summary>
        private bool IsMine(LobbyId id) => session.CurrentLobby != null && session.CurrentLobby == id;

        private void LeaveToMenu()
        {
            session.CurrentLobby = null;
            session.CurrentMatch = null;
            load(SceneNames.MainMenu);
        }
    }
}
