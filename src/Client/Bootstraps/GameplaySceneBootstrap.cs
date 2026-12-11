using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WarlordRhapsody.Application;
using WarlordRhapsody.Gameplay.Domain;
using WarlordRhapsody.Gameplay.Systems;
using WarlordRhapsody.Matches.Application;
using WarlordRhapsody.Matches.Domain;
using WarlordRhapsody.Presentation.Input;
using WarlordRhapsody.Presentation.Rendering;
using WarlordRhapsody.Presentation.UI;

namespace WarlordRhapsody.Client
{
    /// <summary>
    /// Replaces the hard-coded setup in GameManager (the sandbox for the local test scene, which
    /// runs the same MatchSession stack without a win condition). The match ALREADY exists when
    /// this scene loads (LobbyMatchBridge created it). This scene only attaches a view to it.
    ///
    /// Everything built here belongs to the match view and dies with the scene. Nothing is stored
    /// in AppServices, so a rematch starts from a clean slate.
    /// </summary>
    public class GameplaySceneBootstrap : MonoBehaviour, IGameEventSink
    {
        [SerializeField] private GameEventPresenter gameView;
        [SerializeField] private LocalInputPresenter localView;
        [SerializeField] private TileInputController input;
        [SerializeField] private UIViewSystem ui;

        private AppServices app;
        private MatchSession match;
        private IGameAuthority authority;
        private GameState clientState;
        private int localPlayerId;

        private void Start()
        {
            app = App.Services;

            if (app.Session.CurrentMatch == null || !app.Matches.TryGet(app.Session.CurrentMatch, out match))
            {
                Debug.LogWarning("Gameplay scene opened without a running match. Going back to the menu.");
                app.Flow.ToMenu();
                return;
            }

            if (!match.TryGetPlayerId(app.Session.Account, out localPlayerId))
            {
                Debug.LogError("The local account has no seat in this match.");
                app.Flow.ToMenu();
                return;
            }

            // Server side: the session is the source of truth; the authority is its shell.
            authority = new MatchAuthority(match);

            // Client side: rebuild what this player knows. Replaying the event log is what makes
            // joining mid-match (and later, resume or reconnect) work with the same code.
            app.Maps.TryGet(match.Config.MapId, out var map);
            var setup = MatchSetupMapper.ToGameSetup(match.Config, map);
            clientState = GameStateFactory.CreateFromSetup(setup, match.Config.Seats[0].PlayerId);
            foreach (var recorded in match.EventsSince(0))
                GameEventApplier.Apply(clientState, recorded.Event);

            gameView.Initialize(() => clientState, localPlayerId);
            authority.RegisterListener(localPlayerId, this);
            input.Initialize(authority, () => clientState, localView, localPlayerId);
            ui.InitializeSubmitAction(() => authority.SubmitAction(new EndTurnAction(localPlayerId)));
            ui.InitializeMatchResult(OnLeaveMatchClicked);

            // Opened on a match that is already over (reconnect): the replay above built the final
            // state, so only the result screen is missing.
            if (match.Status == MatchStatus.Finished)
            {
                var ended = match.EventLog.Select(r => r.Event).OfType<MatchEndedEvent>().LastOrDefault();
                if (ended != null)
                    gameView.OnBeats(new[] { EventBeat.Of(ended) });
            }

            // TODO: a "Leave match" button wired to OnLeaveMatchClicked().
        }

        public void OnBeats(IReadOnlyList<EventBeat> beats)
        {
            foreach (var beat in beats)
                GameEventApplier.Apply(clientState, beat);

            gameView.OnBeats(beats);
        }

        public void OnActionRejected(GameError error) => gameView.OnActionRejected(error);

        /// <summary>
        /// Leaves the match: the "Return to lobby" button of the result screen, or (later) a leave
        /// button during play. A finished match is already over, so only a running one is abandoned.
        /// </summary>
        public void OnLeaveMatchClicked()
        {
            if (match.Status != MatchStatus.Finished && match.Status != MatchStatus.Abandoned)
                match.Abandon();
            // Lobby answers with LobbyReopened (normal lobby) or LobbyClosed (resume lobby),
            // and SceneFlow does the scene change.
            app.Lobbies.OnMatchEnded(app.Session.CurrentLobby, match.Id);
        }
    }
}
