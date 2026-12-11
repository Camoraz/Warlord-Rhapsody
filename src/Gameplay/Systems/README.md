# Systems

The **Systems** layer owns domain logic and enforces determinism via a **Functional Core, Imperative Shell** split:

1. **Decide (Pure):** Validates a `GameAction` against an `IReadOnlyGameState` and returns a `GameResult` (`Accepted` with an ordered list of `EventBeat`s, or `Rejected` with `GameError`).
2. **Apply (Mutating):** Folds accepted beats, one at a time, into `GameState`.

## Event beats

An `EventBeat` is a batch of `GameEvent`s that happen at the same instant (an AoE's hits and the resulting deaths). Most actions produce a single beat (`GameResult.Ok(events)`); `GameResult.OkBeats(...)` builds a longer timeline.

* **Order inside a beat means nothing.** It is only the order the events are applied in.
* **Victory is evaluated at beat boundaries**, against the state with the whole beat applied, so the outcome cannot depend on who dies first. An AoE that wipes out both sides is a draw. When the match is decided, `MatchEndedEvent` is emitted as a beat of its own after the deciding beat, and the action's remaining beats are dropped.
* **Deaths join the beat of the damage that caused them** (`DeathSystem`).
* **Presentation** plays the events of a beat together and waits for the slowest before starting the next beat.
* An ability's outcomes resolve side by side: beat N of the cast holds beat N of every outcome.

## Invariants

* **Zero side effects in `Decide`:** Systems (`GameSystem`, `TurnSystem`, `UnitSystem`, `MovementSystem`) only receive an `IReadOnlyGameState`, so they cannot mutate it. Monotonic state—such as entity ID counters—is *peeked* during `Decide` and only incremented during `Apply`.
* **Infallible `Apply`:** All invariant and bounds checks happen during `Decide`. Invalid player input yields `GameResult.Rejected`, never an exception. `GameEventApplier` assumes every incoming `GameEvent` is valid and applies it unconditionally.
* **Single mutation boundary:** `GameEventApplier`—driven by the imperative shell (`MatchSession`, exposed to clients through `MatchAuthority`)—is the sole writer to `GameState`; every other layer (Input, Presentation, UI) reads it through `IReadOnlyGameState`.
* **Rejections stay off the event stream:** Rejected actions produce no `GameEvent`s and are routed directly to `IGameEventSink.OnActionRejected`.
* **Immutable contracts:** `GameAction`, `GameEvent`, `GameError`, and `GameResult` are immutable records backed by defensive `ReadOnlyCopy` collections.

## Execution Flow

```mermaid
sequenceDiagram
    autonumber
    participant Shell as MatchSession / UI
    participant Sys as GameSystem
    participant SubSys as Sub-Systems (e.g., TurnSystem)
    participant Applier as GameEventApplier
    participant State as GameState

    Shell->>Sys: Decide(state, action)
    Sys->>SubSys: Validate & Process (EndTurnAction)
    SubSys-->>Sys: GameResult.Accepted(beats: TurnEndedEvent)
    Sys-->>Shell: GameResult.Accepted

    opt Accepted
        Shell->>Applier: Apply(state, beat)
        Applier->>State: Mutate CurrentTurn, CurrentPlayerId, UnitQueue
    end
    opt Beat applied
        Shell->>Shell: Evaluate victory (beat boundary)
    end
```