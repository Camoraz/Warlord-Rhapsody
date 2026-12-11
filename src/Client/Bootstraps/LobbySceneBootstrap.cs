using UnityEngine;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Application;
using WarlordRhapsody.Lobbies.Domain;

namespace WarlordRhapsody.Client
{
    /// <summary>
    /// Bootstrap and button handlers in one class to keep the mock short. In the real thing,
    /// split the view (slots, ready toggles, team pickers) from this wiring, and let the view
    /// receive the service and bus through Initialize(...).
    /// </summary>
    public class LobbySceneBootstrap : MonoBehaviour
    {
        private AppServices app;
        private LobbyId lobbyId;

        private void Start()
        {
            app = App.Services;
            lobbyId = app.Session.CurrentLobby;

            if (lobbyId == null)
            {
                // Pressed Play directly in the Lobby scene: nothing to show.
                Debug.LogWarning("Lobby scene opened without a current lobby. Going back to the menu.");
                app.Flow.ToMenu();
                return;
            }

            // TODO: subscribe the view to the client bus (filter by lobbyId) and render the current state.
            // Keep the returned IDisposable and dispose it in OnDestroy: the bus outlives this scene.
            // app.ClientBus.Subscribe<PlayerJoined>(e => { if (e.LobbyId == lobbyId) view.Refresh(); });
        }

        public void OnReadyClicked(bool ready) =>
            Report(app.Lobbies.SetReady(lobbyId, app.Session.Account, ready));

        public void OnStartClicked() =>
            Report(app.Lobbies.StartMatch(lobbyId, app.Session.Account));
            // On success SceneFlow loads Gameplay by itself (MatchLinked). Nothing to do here.

        // Host only: the lobby refuses everyone else. A bot is addressed by its synthetic account,
        // which the lobby events (BotAdded) and the slot list carry.
        public void OnAddBotClicked() =>
            Report(app.Lobbies.AddBot(lobbyId, app.Session.Account, GameBots.SkipTurn.Id));

        public void OnRemoveBotClicked(string botAccount) =>
            Report(app.Lobbies.RemoveBot(lobbyId, app.Session.Account, new AccountId(botAccount)));

        public void OnLeaveClicked()
        {
            // Clicking Leave is user-driven, so we go to the menu ourselves. If it was the last
            // player, LobbyClosed also fires; going to the menu twice is harmless.
            var result = app.Lobbies.Leave(lobbyId, app.Session.Account);
            Report(result);
            app.Flow.ToMenu();
        }

        private static void Report(Result result)
        {
            if (!result.IsSuccess) Debug.LogWarning($"Refused: {result.Error}");
        }
    }
}