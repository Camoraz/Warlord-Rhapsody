using System.Collections.Generic;
using UnityEngine;
using WarlordRhapsody.Application;
using WarlordRhapsody.Contracts;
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
    /// Sandbox for testing the gameplay scene alone, without going through lobby and menu.
    ///
    /// It runs the SAME stack as a real match (MatchSession + MatchAuthority); the only thing that
    /// makes it a sandbox is that it builds its own configuration and gives the session
    /// <see cref="NoVictory"/>, so killing the other side does not finish the match.
    /// </summary>
    public class GameManager : MonoBehaviour, IGameEventSink
    {
        private IGameAuthority authority;

        private readonly int localPlayerId = 1;

        private GameState clientState;

        [SerializeField] private GameEventPresenter gameView;
        [SerializeField] private LocalInputPresenter localView;
        [SerializeField] private TileInputController input;
        [SerializeField] private UIViewSystem UI;

        void Start()
        {
            var config = new MatchConfiguration(
                MatchId.New(),
                new ModeId("sandbox"),
                new MapId("sandbox"),
                seed: 0,
                seats: new[]
                {
                    new SeatAssignment(new AccountId("sandbox-1"), 1, 0, "Me"),
                    new SeatAssignment(new AccountId("sandbox-2"), 2, 1, "Enemy"),
                });

            var setup = MatchSetupMapper.ToGameSetup(config, new MapDefinition(5, 10));

            // Server side (source of truth)
            var session = new MatchSession(
                config,
                GameStateFactory.CreateFromSetup(setup, localPlayerId),
                victory: new NoVictory());

            // Test units. Setup actions are recorded in the event log like in a real match.
            var testUnits = new[]
            {
                new SpawnUnitAction(1, "orc_club", new HexCoord(0, 0)),
                new SpawnUnitAction(1, "orc_club", new HexCoord(1, 0)),
                new SpawnUnitAction(1, "orc_club", new HexCoord(2, 0)),
            };

            foreach (var spawn in testUnits)
            {
                if (session.HandleSetup(spawn) is GameResult.Rejected rejected)
                    Debug.LogError($"Could not spawn test unit: {rejected.Error}");
            }

            session.Start();
            authority = new MatchAuthority(session);

            // Client-side state (what this player knows): rebuilt by replaying the log.
            clientState = GameStateFactory.CreateFromSetup(setup, localPlayerId);
            foreach (var recorded in session.EventsSince(0))
                GameEventApplier.Apply(clientState, recorded.Event);

            gameView.Initialize(() => clientState, localPlayerId);

            // Register this client
            authority.RegisterListener(localPlayerId, this);

            // Initialize input manager
            input.Initialize(
                authority,
                () => clientState,
                localView,
                localPlayerId
            );

            UI.InitializeSubmitAction(() => authority.SubmitAction(new EndTurnAction(1)));

            // test
            authority.SubmitAction(
                new EndTurnAction(1)
            );
        }

        public void OnBeats(IReadOnlyList<EventBeat> beats)
        {
            foreach (var beat in beats)
            {
                GameEventApplier.Apply(clientState, beat);
            }

            gameView.OnBeats(beats);
        }

        public void OnActionRejected(GameError error)
        {
            // A rejection never reaches the client state: there is nothing to apply.
            gameView.OnActionRejected(error);
        }
    }
}
