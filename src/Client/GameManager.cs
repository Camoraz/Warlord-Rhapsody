using UnityEngine;
using System.Collections.Generic;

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
        var setup = new GameSetup
        {
            Map = new MapDefinition(5, 10),
            Players = new()
            {
                new PlayerConfig { Id = 1, Name = "Me",    TeamId = 0 },
                new PlayerConfig { Id = 2, Name = "Enemy", TeamId = 1 },
            }
        };

        // Initialize server (source of truth)
        var serverState = GameStateFactory.CreateFromSetup(setup);
        serverState.CurrentPlayerId = localPlayerId;
        authority = new LocalGameAuthority(serverState);

        // Client-side state (what this player knows)
        clientState = GameStateFactory.CreateFromSetup(setup);
        clientState.CurrentPlayerId = localPlayerId;
        gameView.Initialize(() => clientState);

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
            new SpawnUnitAction(1, "orc_club", new HexCoord(0,0))
        );

        authority.SubmitAction(
            new SpawnUnitAction(1, "orc_club", new HexCoord(1,0))
        );

        authority.SubmitAction(
            new SpawnUnitAction(2, "orc_club", new HexCoord(2,0))
        );

        authority.SubmitAction(
            new EndTurnAction(1)
        );
    }

    public void OnEvents(IReadOnlyList<GameEvent> events)
    {
        foreach (var e in events)
        {
            GameEventApplier.Apply(clientState, e);
        }

        gameView.OnEvents(events);
    }

    public void OnActionRejected(GameError error)
    {
        // A rejection never reaches the client state: there is nothing to apply.
        gameView.OnActionRejected(error);
    }
}
