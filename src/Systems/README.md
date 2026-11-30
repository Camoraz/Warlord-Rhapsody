# Systems

The **Systems** layer owns domain logic and enforces determinism via a **Functional Core, Imperative Shell** split:

1. **Decide (Pure):** Validates a `GameAction` against an `IReadOnlyGameState` and returns a `GameResult` (`Accepted` with `GameEvent[]`, or `Rejected` with `GameError`).
2. **Apply (Mutating):** Folds accepted `GameEvent`s into `GameState`.

## Invariants

* **Zero side effects in `Decide`:** Systems (`GameSystem`, `TurnSystem`, `UnitSystem`, `MovementSystem`) only receive an `IReadOnlyGameState`, so they cannot mutate it. Monotonic state—such as entity ID counters—is *peeked* during `Decide` and only incremented during `Apply`.
* **Infallible `Apply`:** All invariant and bounds checks happen during `Decide`. Invalid player input yields `GameResult.Rejected`, never an exception. `GameEventApplier` assumes every incoming `GameEvent` is valid and applies it unconditionally.
* **Single mutation boundary:** `GameEventApplier`—driven by the imperative shell (`LocalGameAuthority`)—is the sole writer to `GameState`; every other layer (Input, Presentation, UI) reads it through `IReadOnlyGameState`.
* **Rejections stay off the event stream:** Rejected actions produce no `GameEvent`s and are routed directly to `IGameEventSink.OnActionRejected`.
* **Immutable contracts:** `GameAction`, `GameEvent`, `GameError`, and `GameResult` are immutable records backed by defensive `ReadOnlyCopy` collections.

## Execution Flow

```mermaid
sequenceDiagram
    autonumber
    participant Shell as LocalGameAuthority / UI
    participant Sys as GameSystem
    participant SubSys as Sub-Systems (e.g., TurnSystem)
    participant Applier as GameEventApplier
    participant State as GameState

    Shell->>Sys: Decide(state, action)
    Sys->>SubSys: Validate & Process (EndTurnAction)
    SubSys-->>Sys: GameResult.Accepted([TurnEndedEvent])
    Sys-->>Shell: GameResult.Accepted

    opt Accepted
        Shell->>Applier: Apply(state, TurnEndedEvent)
        Applier->>State: Mutate CurrentTurn, CurrentPlayerId, UnitQueue
    end
```