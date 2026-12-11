using System;
using UnityEngine;
using WarlordRhapsody.Contracts;
using WarlordRhapsody.Lobbies.Domain;

namespace WarlordRhapsody.Client
{
    /// <summary>
    /// The only code in the menu scene that touches App.Services. The buttons call the
    /// public methods (wire them in the Inspector with UnityEvents), which keeps this free of any
    /// UI package. A real menu would split into a view (buttons, text) and this wiring.
    /// </summary>
    public class MainMenuSceneBootstrap : MonoBehaviour
    {
        private AppServices app;

        private void Start() => app = App.Services;

        public void OnCreateLobbyClicked()
        {
            // TODO: read the mode / map / player count from the UI.
            var settings = new LobbySettings(GameModes.Skirmish.Id, new MapId("default"), MaxPlayers: 4);

            var result = app.Lobbies.CreateLobby(app.Session.Account, app.Session.DisplayName, settings);
            if (result.IsSuccess)
                app.Flow.ToLobby(result.Value);
            else
                ShowError(result.Error);
        }

        /// <summary>Wired to a "Join" button next to a text field holding the lobby code.</summary>
        public void OnJoinLobbyClicked(string lobbyCode)
        {
            if (!Guid.TryParse(lobbyCode, out var guid))
            {
                ShowError(null);
                return;
            }

            var id = new LobbyId(guid);
            var result = app.Lobbies.Join(id, app.Session.Account, app.Session.DisplayName);
            if (result.IsSuccess)
                app.Flow.ToLobby(id);
            else
                ShowError(result.Error);
        }

        // TODO: Continue saved game -> app.Lobbies.CreateResumeLobby(...), then ToLobby(id).

        private void ShowError(LobbyError error) =>
            Debug.LogWarning(error == null ? "Invalid lobby code." : $"Could not enter lobby: {error}");
    }
}