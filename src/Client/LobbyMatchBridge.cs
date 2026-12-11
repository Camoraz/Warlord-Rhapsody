
/// <summary>
/// Composition-root glue between the Lobby and Matches contexts, which do not reference each
/// other. It reacts to lobby events by calling the Matches application service, and reports the
/// outcome back to the lobby.
///
/// Right now both run in-process, so this is a direct call. With networking, the same two handlers
/// become the server-side subscribers of a message bus; nothing in either context changes.
/// </summary>
using System;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Application;
using WarlordRhapsody.Lobbies.Domain;
using WarlordRhapsody.Lobbies.Infrastructure;
using WarlordRhapsody.Matches.Application;

namespace WarlordRhapsody.Client
{
    public sealed class LobbyMatchBridge : IDisposable
    {
        private readonly LobbyService lobbies;
        private readonly MatchService matches;
        private readonly IDisposable startedSubscription;

        public LobbyMatchBridge(LobbyEventPublisher events, LobbyService lobbies, MatchService matches)
        {
            this.lobbies = lobbies;
            this.matches = matches;

            startedSubscription = events.Subscribe<LobbyStarted>(OnLobbyStarted);
            // (save/continue) will subscribe to LobbyResumeRequested the same way; keep that
            // handle too and release it in Dispose.
        }

        /// <summary>
        /// Stops reacting to lobby events. The bridge must die with the server it belongs to;
        /// otherwise a second one would create a second match for every start.
        /// </summary>
        public void Dispose() => startedSubscription.Dispose();

        private void OnLobbyStarted(LobbyStarted started)
        {
            if (matches.TryCreate(started.Configuration, out var session, out var error))
            {
                lobbies.OnMatchCreated(started.LobbyId, session.Id);
            }
            else
            {
                UnityEngine.Debug.LogError($"Could not create match for lobby {started.LobbyId}: {error}");
                lobbies.OnMatchStartFailed(started.LobbyId);
            }
        }
    }
}
