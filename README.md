<h1 align="center">Warlord Rhapsody</h1>

<p align="center">
  <b>Hex-based, turn-based strategy: a deterministic command/event simulation core with a decoupled client architecture.</b><br/>
  Core gameplay runtime, rules engine, and presentation layer in C# / Unity.
</p>

<p align="center">
  <a href="https://store.steampowered.com/app/3508280/Warlord_Rhapsody/"><img alt="Steam" src="https://img.shields.io/badge/Steam-Store_Page-171a21?logo=steam&logoColor=white"></a>
  <img alt="Unity" src="https://img.shields.io/badge/Unity-6.0-000000?logo=unity&logoColor=white">
  <img alt="C#" src="https://img.shields.io/badge/C%23-9.0-239120?logo=csharp&logoColor=white">
  <img alt="Render pipeline" src="https://img.shields.io/badge/Render_pipeline-URP-blue">
  <img alt="Tests" src="https://img.shields.io/badge/EditMode_tests-157-brightgreen">
  <img alt="Coverage" src="https://img.shields.io/badge/Coverage-94%25_(4_modules)-brightgreen">
</p>

<p align="center">
  <img width="368" height="172" alt="Warlord Rhapsody logo" src="https://github.com/user-attachments/assets/874a7b22-2960-4a2d-b936-f62030a484e6" />
</p>

<p align="center">
  <img src="https://github.com/user-attachments/assets/2c2709cc-2ff6-47c8-a764-8d2ce37edce6" width="49%" />
  <img src="https://github.com/user-attachments/assets/0db1d8a4-d96a-4335-9f10-c28d229f5eea" width="49%" />
</p>

---

## Table of contents

1. [Overview & repository scope](#1-overview--repository-scope)
2. [Architecture & execution pipeline](#2-architecture--execution-pipeline)
3. [Simulation core](#3-simulation-core)
   - [Domain model](#domain-model)
   - [Rules & systems](#rules--systems)
   - [Ability system](#ability-system)
   - [Authority & state replication](#authority--state-replication)
4. [Client & presentation layer](#4-client--presentation-layer)
   - [Input state machine](#input-state-machine)
   - [Presentation](#presentation)
   - [Hex grid mathematics](#hex-grid-mathematics)
5. [Testing strategy](#5-testing-strategy)
6. [Key architectural decisions](#6-key-architectural-decisions)
7. [Scope & limitations](#7-scope--limitations)
8. [Tech stack & repository layout](#8-tech-stack--repository-layout)
9. [Credits](#9-credits)

---

## 1. Overview & repository scope

**Warlord Rhapsody** is a PC turn-based tactical strategy game on a discrete hexagonal grid for 2–6 players (free-for-all or teams), built in Unity 6.0 (URP) and C# 9.0 by a solo developer alongside a solo artist (see [Credits](#9-credits)).

### Implemented simulation mechanics

- **Initiative-driven turn order:** Individual units act sequentially from a per-round initiative queue sorted by `speed` descending, with entity `Id` ascending as a deterministic tie-breaker. Mid-round spawns append to the back of the active queue.
- **Persistent stamina economy:** Stamina carries across turns; entering tiles deducts stamina, and a fixed recovery value is applied at the start of the unit's next turn (clamped to max stamina).
- **Per-turn movement cap:** A hard per-turn tile limit (`RemainingMoves`) operates independently of the stamina pool.
- **Data-driven ability pipeline:** `ScriptableObject` abilities compose target-acquisition steps with effect-resolution outcomes and execute through the standard validation pipeline (range-checked damage and unit-spawn outcomes are implemented; see [Scope & limitations](#7-scope--limitations)).

### Repository scope

This repository is an architectural extraction (~5,000 lines of hand-written C# including tests and comments, excluding generated Input System bindings). Because binary assets and `ProjectSettings` are omitted, it cannot be opened directly as a runnable Unity project and is structured for architectural review.

| Included | Excluded |
|---|---|
| Runtime C# modules partitioned by `.asmdef` boundaries | Binary art assets, 3D models, animations, audio |
| Per-module architectural docs and diagrams | Unity scenes, prefabs, UI layouts |
| NUnit / NSubstitute EditMode test suite | Serialized `ScriptableObject` content assets (units, abilities) |
| Assembly definition manifests (`.asmdef`) | Custom shaders, Shader Graph assets, `ProjectSettings` |

**Out of scope:** (1) **Network transport** (implements `IGameAuthority` and in-process `LocalGameAuthority`, without sockets/RPC); (2) **Match persistence & replay** (events are not stored or serialized); (3) **Procedural world generation** (maps load from static `MapDefinition` data); (4) **Faction rosters** (data-defined via `ScriptableObject`s; see [decision 8](#8-units-and-abilities-are-data-code-only-defines-primitives)).

---

## 2. Architecture & execution pipeline

The simulation never touches scenes or `MonoBehaviour`s: rules are static C# functions over read-only interfaces, allowing the full simulation to run headlessly in EditMode tests. It is **not engine-free**: `Domain`, `Systems`, and `Ability` reference `UnityEngine` for value types/utilities (`Mathf`, `Debug`), `ScriptableObject` definitions, and `Resources`-backed registries (`UnitDB`, `AbilityDB`) (see [decision 17](#17-pragmatic-engine-coupling-in-the-rules-layer)).

### Architectural classification

- **Decider pattern + Functional Core / Imperative Shell:** Immutable `GameAction` commands are evaluated by pure rules (`Decide`) against `IReadOnlyGameState` into `GameEvent` facts, which a single applier (`Apply`) folds into mutable `GameState`. An authority owns the canonical state; clients hold replicas updated by folding the same events through the same applier.
- **Type-level read/write segregation (not CQRS):** There is one state model (`GameState`), not separate read projections. Downstream modules (`Ability`, `Input`, `Presentation`, `UI`) and `Decide` consume covariant read-only interfaces (`IReadOnlyGameState`, `IReadOnlyUnitState`, `IReadOnlyTileState`, etc.). State setters and mutable collections are `internal` to `Domain` and exposed solely to `Systems` via `[assembly: InternalsVisibleTo]`, enforcing immutability at compile time with zero wrapper allocations.
- **Delta events (not event sourced yet):** State is the source of truth; events are transient deltas rather than a persisted event log.

### Module dependency graph

Boundaries are enforced at compile time via Unity Assembly Definitions (`Core.*.asmdef`).

```mermaid
graph TD
    classDef clientStyle fill:#e0f2fe,stroke:#0369a1,stroke-width:2px,color:#0c4a6e;
    classDef presentationStyle fill:#f3e8ff,stroke:#7c3aed,stroke-width:2px,color:#581c87;
    classDef appStyle fill:#dcfce7,stroke:#15803d,stroke-width:2px,color:#14532d;
    classDef logicStyle fill:#fef3c7,stroke:#b45309,stroke-width:2px,color:#78350f;
    classDef dataStyle fill:#ffe4e6,stroke:#be123c,stroke-width:2px,color:#881337;
    classDef utilStyle fill:#f1f5f9,stroke:#475569,stroke-width:2px,color:#1e293b;

    subgraph ClientTier ["Client (composition root)"]
        Client[Client]
    end

    subgraph PresentationTier ["Presentation"]
        Presentation[Presentation]
        UI[UI]
        Input[Input]
    end

    subgraph ApplicationTier ["Application"]
        Application[Application]
    end

    subgraph LogicTier ["Logic and simulation"]
        Ability[Ability]
        Systems[Systems]
    end

    subgraph DataTier ["Data"]
        Domain[Domain]
    end

    subgraph UtilityTier ["Utility (currently unused)"]
        EventBus[EventBus]
    end

    class Client clientStyle;
    class Presentation,UI,Input presentationStyle;
    class Application appStyle;
    class Ability,Systems logicStyle;
    class Domain dataStyle;
    class EventBus utilStyle;

    Presentation --> UI
    Presentation --> Input
    Presentation --> Systems
    UI --> Ability
    Ability --> Systems
    Input --> Application
    Input --> Ability
    Input --> Systems
    Application --> Ability
    Application --> Systems

    Client -.->|wires up| Application
    Client -.->|wires up| Presentation
    Client -.->|wires up| Input
    Client -.->|wires up| UI
    Client -.->|wires up| Ability
    Client -.->|wires up| Systems
```

*Implicit edges to `Domain` are omitted. `IGameEventSink` lives in `Systems`, allowing `Presentation` to implement it without referencing `Application`.*

| Module | Responsibility |
|---|---|
| **Domain** | Core state (`GameState`, `UnitState`, `TileState`, `PlayerState`, `Edge`, `HexCoord`), covariant `IReadOnly*` interfaces, and static definitions (`UnitDefinition`, `MapDefinition`, `UnitDB`). All mutators/backing collections are `internal` (visible only to `Systems`). No project dependencies. |
| **Systems** | Pure validation (`Decide`), immutable action/event/result/error contracts, sole state mutator (`GameEventApplier`), `IGameEventSink`, and `GameStateFactory` (map setup + fluent test `ScenarioBuilder`). |
| **Ability** | Data-driven ability pipeline: targeting steps (`AbilityStep`), pure effect resolvers (`AbilityOutcome`), `CastAbilityAction`, and `AbilityDB`. |
| **Application** | `IGameAuthority` boundary and in-process authoritative dispatcher (`LocalGameAuthority`). |
| **Input** | State machine translating pointer/hotkey input into `GameAction`s over `IReadOnlyGameState`. |
| **Presentation** | Sequential async event playback, unit view management, decal grid overlays, spline pathing, and camera control. |
| **UI** | HUD views: unit info panel, ability buttons, initiative queue, end-turn control. |
| **Client** | Composition root (`GameManager`): builds authoritative/replica states and wires dependencies. |
| **EventBus** | Typed pub/sub utility (implemented, unused by the gameplay loop). |

### Execution pipeline: Action → Decide → Event → Apply

```mermaid
sequenceDiagram
    autonumber
    participant Input as Input state machine
    participant Auth as IGameAuthority
    participant Rules as GameSystem.Decide (pure)
    participant Apply as GameEventApplier
    participant State as GameState (authoritative)
    participant Client as Client listener
    participant View as Presenter

    Input->>Auth: SubmitAction(MoveUnitAction)
    Auth->>Rules: Decide(IReadOnlyGameState, action)

    alt Rejected
        Rules-->>Auth: Rejected(PathBlockedError)
        Auth-->>Client: OnActionRejected(error)
        Note over Client: No state change, no events
    else Accepted
        Rules-->>Auth: Accepted([UnitMovedEvent])
        Auth->>Apply: Apply(state, event)
        Apply->>State: mutate (sole writer)
        Auth-->>Client: OnEvents([UnitMovedEvent])
        Client->>Client: Apply to own client replica
        Client->>View: OnEvents(...)
        Note over View: Queued and played sequentially,<br/>waits for animations
    end
```

```csharp
// Application/Dispatchers/LocalGameAuthority.cs
public void SubmitAction(GameAction action)
{
    switch (GameSystem.Decide(state, action))
    {
        case GameResult.Rejected rejected:
            // No state mutation occurred; notify only the submitting player.
            if (listeners.TryGetValue(action.PlayerId, out var submitter))
                submitter.OnActionRejected(rejected.Error);
            break;

        case GameResult.Accepted accepted:
            foreach (var e in accepted.Events)
                GameEventApplier.Apply(state, e);
            Dispatch(accepted.Events);
            break;
    }
}
```

- **Contracts:** `GameAction` (immutable `record` with `Execute(IReadOnlyGameState)`), `GameEvent` (immutable `record` consumed by `GameEventApplier`), `GameResult` (closed discriminated union: `Accepted(events)` | `Rejected(error)`), and `GameError` (typed `record` hierarchy: `PathBlockedError`, `NoStaminaLeftError`, `TargetOutOfRangeError`, etc.). Collection arguments are defensively copied via `ReadOnlyCopy`.
- **Pre-execution guards:** Before calling `action.Execute(state)`, `GameSystem.Decide` verifies: (1) submitting `PlayerId` exists (`HasPlayer`), (2) `PlayerId == CurrentPlayerId` (`PlayerOutOfTurnError`), and (3) for `UnitAction` subtypes, the acting unit is at the head of `UnitQueue` (`NotThisUnitsTurnError`). (`MoveUnitAction` and `EndTurnAction` additionally verify unit ownership.)

---

## 3. Simulation core

### Domain model

Runtime state (red) is separated from static flyweight definitions (blue) and exposed via read-only view interfaces (green). Downcasting to concrete state types outside `Domain` and `Systems` cannot mutate state because all setters and backing collections (`MutableOccupiers`, `MutableOutgoing`, `MutableVisibleTiles`) are `internal`.

```mermaid
classDiagram
    direction TB

    class IReadOnlyGameState {
        <<interface>>
        +int CurrentTurn
        +int CurrentPlayerId
        +int CurrentUnitId
        +int NextEntityId
        +IEnumerable~IReadOnlyTileState~ AllTiles
        +TryGetTile(HexCoord, out IReadOnlyTileState) bool
        +GetEntity~T~(int id) T
        +TryGetEntity~T~(int id, out T) bool
    }
    class GameState {
        +int CurrentTurn
        +int CurrentPlayerId
        +int CurrentUnitId
        +int NextEntityId
        ~Dictionary~HexCoord, TileState~ Tiles
        ~Dictionary~int, EntityState~ Entities
        ~Dictionary~int, PlayerState~ Players
        ~Queue~int~ UnitQueue
    }
    class IReadOnlyEntityState {
        <<interface>>
        +int Id
        +HexCoord Position
        +string DefinitionId
    }
    class EntityState {
        <<abstract>>
        +int Id
        +HexCoord Position
        +string DefinitionId
    }
    class IReadOnlyUnitState {
        <<interface>>
        +int OwnerId
        +int Health
        +int MaxHealth
        +int Stamina
        +int RemainingMoves
        +UnitDefinition Definition
    }
    class UnitState {
        +int OwnerId
        +int Health
        +int MaxHealth
        +int Stamina
        +int RemainingMoves
        +UnitDefinition Definition
    }
    class IReadOnlyTileState {
        <<interface>>
        +HexCoord Position
        +TerrainType TerrainType
        +IReadOnlyCollection~int~ EntityOccupiersIDs
        +IReadOnlyList~IReadOnlyEdge~ Outgoing
    }
    class TileState {
        +HexCoord Position
        +TerrainType TerrainType
        +IReadOnlyCollection~int~ EntityOccupiersIDs
        +IReadOnlyList~IReadOnlyEdge~ Outgoing
        ~HashSet~int~ MutableOccupiers
        ~List~Edge~ MutableOutgoing
    }
    class IReadOnlyPlayerState {
        <<interface>>
        +string Name
        +int TeamId
        +int Money
        +IReadOnlyCollection~Vector3Int~ VisibleTiles
        +IsTileVisible(Vector3Int) bool
    }
    class PlayerState {
        +string Name
        +int TeamId
        +int Money
        +IReadOnlyCollection~Vector3Int~ VisibleTiles
        ~HashSet~Vector3Int~ MutableVisibleTiles
    }
    class UnitDefinition {
        <<ScriptableObject>>
        +string id
        +UnitClass unitClass
        +int armor
        +int totalHealth
        +int totalStamina
        +int staminaRecovery
        +int moveCost
        +int moveCap
        +int speed
        +List~string~ abilities
    }
    class MapDefinition {
        <<serializable>>
        +int Width
        +int Height
    }

    IReadOnlyGameState <|.. GameState
    IReadOnlyEntityState <|.. EntityState
    IReadOnlyEntityState <|-- IReadOnlyUnitState
    IReadOnlyUnitState <|.. UnitState
    IReadOnlyTileState <|.. TileState
    IReadOnlyPlayerState <|.. PlayerState
    EntityState <|-- UnitState
    UnitState --> UnitDefinition : resolved from UnitDB at construction
    GameState *-- EntityState
    GameState *-- TileState
    GameState *-- PlayerState

    style IReadOnlyGameState fill:#dcfce7,stroke:#16a34a,color:#14532d
    style IReadOnlyEntityState fill:#dcfce7,stroke:#16a34a,color:#14532d
    style IReadOnlyUnitState fill:#dcfce7,stroke:#16a34a,color:#14532d
    style IReadOnlyTileState fill:#dcfce7,stroke:#16a34a,color:#14532d
    style IReadOnlyPlayerState fill:#dcfce7,stroke:#16a34a,color:#14532d
    style GameState fill:#fee2e2,stroke:#dc2626,color:#991b1b
    style EntityState fill:#fee2e2,stroke:#dc2626,color:#991b1b
    style UnitState fill:#fee2e2,stroke:#dc2626,color:#991b1b
    style TileState fill:#fee2e2,stroke:#dc2626,color:#991b1b
    style PlayerState fill:#fee2e2,stroke:#dc2626,color:#991b1b
    style UnitDefinition fill:#dbeafe,stroke:#2563eb,color:#1e40af
    style MapDefinition fill:#dbeafe,stroke:#2563eb,color:#1e40af
```

- **Graph-based spatial topology:** Each `TileState` stores directed `Edge` instances (`IReadOnlyEdge`) carrying a `MovementCost`. Pathfinding traverses graph edges rather than implicit grid neighbors to support variable costs, directional links, and barriers (currently all tiles are uniform land with cost 1).
- **Dual spatial indexing:** Occupancy is maintained in both `TileState.EntityOccupiersIDs` and `EntityState.Position` for $O(1)$ lookups, kept in sync by `MovementEventHandler` and `UnitEventHandler`.
- **Dual-constructor hydration:** `UnitState` provides a definition constructor (fresh spawns at max pools) and an explicit-value constructor (snapshot restore, reconnection, tests). Both resolve `UnitDefinition` from `UnitDB` at construction.
- **Decoupled ownership & allegiance:** Entities store `OwnerId` (`IOwnedEntity`) while `TeamId` lives on `PlayerState`, resolved via `AreAllies` / `AreEnemies` queries on `IReadOnlyGameState` (not yet consulted by rules).
- **Known inconsistency:** `PlayerState.VisibleTiles` uses `HashSet<Vector3Int>` rather than `HexCoord` (unused until fog of war is implemented).

### Rules & systems

- **Invariants & fault isolation:**
  - *Compile-time purity:* `Decide` receives `IReadOnlyGameState`; monotonic counters (`NextEntityId`) are peeked during `Decide` and incremented only during `Apply`. Determinism holds given identical static registries (`UnitDB`, `AbilityDB`).
  - *Single-writer, infallible apply:* `GameEventApplier` dispatches to `MovementEventHandler`, `TurnEventHandler`, and `UnitEventHandler`. Validation happens strictly in `Decide`; an exception in `Apply` signals an internal invariant bug (e.g., duplicate entity ID on spawn; unit death is not implemented yet).
  - *Rejections vs. exceptions:* Invalid client/stale inputs return typed `GameResult.Rejected` values routed to `IGameEventSink.OnActionRejected`; broken static-data invariants throw to fail fast on authoring errors.
- **Initiative & turn resolution (`TurnSystem.EndTurn`):** Purges missing entity IDs from the head of a cloned `UnitQueue`, advances the round if empty (`speed` descending, `Id` ascending, increments `CurrentTurn`), verifies the submitter owns the front unit, dequeues it (wrapping if the queue empties), and emits a self-contained `TurnEndedEvent` carrying the next `CurrentPlayerId`, turn number, full post-transition `UnitQueue` snapshot, round-boundary flag, and the next unit's pre-computed post-recovery stamina and move allowance.
- **Movement & path validation (`MovementSystem`):** Shares `CanEnter`, `StepCost`, and `CheckMovementBudget` across `Build` (BFS `MovementMap` for UI reachability overlays and `ReconstructPath`) and `MoveUnit` (hop-by-hop validation: existence, ownership, bounds, origin match, edge connectivity, tile vacancy, and budget). Under the **stamina overdraft rule**, a unit may enter a tile whenever remaining stamina is greater than `0` *before* entry, deducting the full tile cost afterward (allowing negative stamina on the final step).
- **Entity spawning (`UnitSystem.Spawn`):** Validates tile existence, tile vacancy, and definition existence; shared by `SpawnUnitAction` and spawn ability outcomes. `UnitSpawnedEvent` carries only `DefinitionId`, deriving initial stats from `UnitDB` on apply.

### Ability system

Abilities decouple **interactive client target acquisition** from **authoritative effect resolution** via a typed blackboard (`AbilityExecutionContext`).

```mermaid
flowchart LR
    classDef stepClass fill:#e1f5fe,stroke:#01579b,stroke-width:2px,color:#01579b;
    classDef outcomeClass fill:#fff3e0,stroke:#e65100,stroke-width:2px,color:#e65100;
    classDef runtimeClass fill:#f3e5f5,stroke:#4a148c,stroke-width:2px,color:#4a148c;
    classDef eventClass fill:#e8f5e9,stroke:#2e7d32,stroke-width:2px,color:#2e7d32;

    subgraph Selection ["Selection phase (client, interactive)"]
        Step1[SelectTileStep]
        Step2[SelectEnemyStep]
    end

    Runtime[("AbilityExecutionContext<br/>(blackboard)")]

    subgraph Resolution ["Resolution phase (Decide)"]
        Outcome1[SpawnUnitOutcome]
        Outcome2[DamageOutcome]
    end

    Events["GameEvent[]"]

    Step1 -->|"writes targetTile"| Runtime
    Step2 -->|"writes targetUnit"| Runtime
    Runtime -->|"reads targetTile"| Outcome1
    Runtime -->|"reads targetUnit"| Outcome2
    Outcome1 --> Events
    Outcome2 --> Events

    class Step1,Step2 stepClass;
    class Outcome1,Outcome2 outcomeClass;
    class Runtime runtimeClass;
    class Events eventClass;
```

| Component | Role |
|---|---|
| `AbilityDefinition` (`ScriptableObject`) | Static config: ID, icon, `StaminaCost` (modeled, not yet enforced), ordered `AbilityStep` list, and ordered `AbilityOutcome` list (`IExecutableAbility`). |
| `AbilityStep` | Targeting prompt (`SelectTileStep`, `SelectEnemyStep`) writing to a blackboard key; ranged steps implement `IHasRangeConstraint`. |
| `AbilityExecutionContext` | Scoped key-value store (`int` unit IDs, `HexCoord` positions) holding `IReadOnlyGameState` and a range-constraint map indexed from the definition's steps. |
| `AbilityOutcome` | Effect resolver (`SpawnUnitOutcome`, `DamageOutcome`) reading blackboard keys against `IReadOnlyGameState` to emit `GameEvent`s or a rejection. |
| `CastAbilityAction` | Command payload carrying `AbilityId` plus immutable copies of the populated blackboard dictionaries (`Units`, `Tiles`). |

- **Shared range constraints & re-validation:** `AbilityExecutionContext` indexes each step's `IHasRangeConstraint` by output key, so UI targeting highlights and `Decide` (`runtime.GetRangeConstraint(key)`) enforce identical bounds. `Decide` verifies target key presence, entity existence, range, and spawn rules (step candidate filtering otherwise drives UI affordances only; see [Scope & limitations](#7-scope--limitations)).
- **Atomic composition & multi-spawn IDs:** `AbilityDefinition.Execute` evaluates all outcomes against the same pre-cast `IReadOnlyGameState`, rejecting the entire cast if any outcome fails, or concatenating all emitted events. A shadow `NextEntityId` counter on `AbilityExecutionContext` allocates unique IDs across multi-spawn casts without mutating state during `Decide`.

```csharp
[Serializable]
public class DamageOutcome : AbilityOutcome
{
    public AttackDefinition attack;
    public string TargetUnitKey = "targetUnit";

    public override GameResult Resolve(AbilityExecutionContext runtime)
    {
        if (!runtime.TryGetUnit(TargetUnitKey, out int targetId))
            return GameResult.Fail(new MissingAbilityTargetError(TargetUnitKey));

        // ... resolve caster and target entities via IReadOnlyGameState, returning UnitNotFoundError if absent ...

        RangeDefinition range = runtime.GetRangeConstraint(TargetUnitKey);
        if (!range.IsWithinRange(caster.Position, target.Position))
            return GameResult.Fail(new TargetOutOfRangeError(
                caster.Position, target.Position, range.MinRange, range.MaxRange));

        return GameResult.Ok(new UnitDamagedEvent(runtime.CasterUnitId, targetId, attack.BaseDamage));
    }
}
```

### Authority & state replication

```csharp
// Application/IGameAuthority.cs
public interface IGameAuthority
{
    void SubmitAction(GameAction action);
    void RegisterListener(int playerId, IGameEventSink listener);
}

// Systems/Interfaces/IGameEventSink.cs
public interface IGameEventSink
{
    void OnEvents(IReadOnlyList<GameEvent> events);
    void OnActionRejected(GameError error);
}
```

`Input` submits commands through `IGameAuthority` (currently synchronous and `void`), and the registered client listener folds accepted `GameEvent`s into an **independent client `GameState` replica** via `GameEventApplier` before forwarding them to `Presentation`. In local play, `GameManager` instantiates separate authoritative and replica graphs to mirror a dedicated-server / thin-client topology; `LocalGameAuthority.Dispatch` passes event batches through a per-player `FilterEventsForPlayer` hook (currently pass-through) as the seam for fog-of-war filtering.

---

## 4. Client & presentation layer

### Input state machine

`InputStateMachine` routes pointer and hotkey events from `TileInputController` (`OnHoverTile`, `OnClickTile`, `OnClickOut`, `OnCancelClick`, `OnClickAbility`) to the active `IInputState`:

| State | Responsibility |
|---|---|
| `InputIdleState` | Default state. Displays unit info on hover; transitions to `InputSelectionState` on unit click. |
| `InputSelectionState` | Active when a unit is selected. Displays movement reachability for the local player's active unit, dispatches `MoveUnitAction`, handles re-selection, and launches ability flows. |
| `AbilityFlowState` | Orchestrates multi-step ability targeting. Builds per-step states via `AbilityInputFactory` and dispatches `CastAbilityAction` after the final step. |
| `SelectTileState` / `SelectEnemyState` | Leaf targeting states that compute valid candidates from `IHasRangeConstraint`, render target highlights, and commit choices to the ability blackboard. |

```mermaid
sequenceDiagram
    autonumber
    participant Engine as TileInputController
    participant SM as InputStateMachine
    participant Curr as Current state
    participant Next as Next state

    Engine->>SM: Click(tile)
    SM->>Curr: OnClickTile(tile)

    opt Transition
        Curr->>SM: SetState(next)
        SM->>Curr: Exit()
        SM->>Next: Enter()
    end
```

- **Lifecycle & modal safety:** `SetState(next)` always calls `current.Exit()` before `next.Enter()` so visual affordances acquired on entry are torn down cleanly. `InputStateBase` defaults to returning to `InputIdleState` on cancel or click-out to prevent soft-locks.
- **Capability-scoped context (`InputContext`):** States receive `Func<IReadOnlyGameState>`, `Action<GameAction>`, `ILocalView`, a state-transition delegate, and the local player ID, thus holding no references to mutable state, `IGameAuthority`, or scene objects.
- **Picking & disambiguation:** `TileInputController` separates tile clicks from camera drags via pointer travel and duration thresholds; `TileRaycaster` projects camera rays onto terrain and maps hit points to axial hexes via `IGridCoordinateMapper.WorldToGrid`.

### Presentation

- **Asynchronous event playback (`GameEventPresenter`):** Enqueues incoming event batches and plays them sequentially via coroutine, yielding on animations (e.g., waiting for spline traversal before processing subsequent events). Updates unit views, health bars, and the initiative queue UI, and drives `IInputController` (re-selecting moved units or advancing selection/idle on turn end). (`GameEvent.IsBlocking` exists on the contract but is unused.)
- **Single-draw-call grid overlays (`DecalGridRenderer`):** Renders hover, selection, and range overlays via a single URP `DecalProjector` and custom Shader Graph material. `IGridRangeProvider` implementations (e.g., `MovementRangeProvider`) encode axial `(q, r)` overlays into a compact, point-filtered `RGBA32` lookup texture with pre-hashed shader property IDs, keeping overlays at $O(1)$ draw calls regardless of map size.
- **Spline path traversal (`CharacterPathFollower`):** Interpolates unit movement along arc-length-subdivided Catmull-Rom splines through tile world centers (with duplicated/extrapolated terminal control points) for constant world-space speed, damped look-ahead orientation, and exact target snapping.
- **Boundary adapters:** `LocalInputPresenter` (`ILocalView`) translates domain structures (`MovementMap`) into presentation providers (`MovementRangeProvider`) so `Input` has zero shader/renderer dependencies; `UnitViewSystem` abstracts scene prefabs behind `IUnitView` and `GridRendererBase`.

### Hex grid mathematics

- **Representation & distance:** `HexCoord` is a `[Serializable] readonly struct` storing axial `(Q, R)` integers and deriving $S = -Q - R$ on demand, with `IEquatable<HexCoord>` and structural hashing for allocation-free dictionary/set lookups. Hex distance is $\max(\vert{}\Delta q\vert{}, \vert{}\Delta r\vert{}, \vert{}\Delta s\vert{})$.
- **Range & map construction:** `GetCoordsInRange(min, max)` enumerates hex-shaped neighborhoods via bounded `dq`/`dr` loops (avoiding rectangular bounding-box scans). `GameStateFactory.CreateFromMap` builds axial hex maps linked by 6-neighbor directed `Edge`s.
- **World $\leftrightarrow$ grid projection:** `GridToWorld` applies flat-top axial basis transforms onto the XZ plane; `WorldToGrid` inverts the transform and applies cube rounding (adjusting the component with the largest rounding delta so $q + r + s = 0$) for exact tile-border picking.

---

## 5. Testing strategy

The suite comprises **157 EditMode tests** (`NUnit` + `NSubstitute`, Unity Test Framework) achieving **94% line coverage across the 4 core modules** (`Domain`, `Systems`, `Ability`, and `Input`). Tests run headlessly against real simulation rules and hand-built states with zero scene dependencies; `NSubstitute` is used solely to mock the `ILocalView` boundary in input tests.

| Test Suite | Fixtures | Coverage |
|---|---|---|
| **`DomainTests`** | `GameStateTests`, `HexCoordTests`, `PlayerStateTests`, `ReadOnlyCopyTests`, `UnitDBTests`, `UnitStateTests` | Axial/cube hex math and range enumeration; defensive collection copying (`ReadOnlyCopy`); `GameState` entity/tile queries and `AreAllies`/`AreEnemies` resolution; `UnitState` hydration and `UnitDB` lookup/reset invariants. |
| **`SystemTests`** | `GameSystemTests`, `MessageTypeTests`, `MovementBudgetAndPathfindingTests`, `MovementSystemTests`, `TurnSystemTests`, `UnitSpawnAndEventTests`, `UnitSystemTests` | Pre-execution turn/initiative guards; BFS `MovementMap` reachability, path reconstruction, stamina overdraft/deduction, and path rejection cases; initiative queue sorting (`speed` desc, `Id` asc), stale-unit purging, and stamina recovery; spawn validation and `GameEventApplier` state transitions. |
| **`AbilityTests`** | `AbilityCastTests`, `AbilityExecutionContextTests`, `AbilityOutcomeTests`, `AbilitySystemTests` | Blackboard key storage and range-constraint indexing (`IHasRangeConstraint`); in-range resolution and out-of-range/missing-target rejections; atomic multi-outcome execution and deterministic multi-spawn ID allocation; unknown ability handling. |
| **`InputSystemTests`** | `InputSystemTests` | State machine lifecycle ordering (`Exit` before `Enter`); idle hover/click transitions; selection reachability overlays, re-selection, deselection, multi-step ability flows, and modal cancellation against a substituted `ILocalView`. |

A fluent `ScenarioBuilder` inside `GameStateFactory` (`Systems` assembly) constructs fixtures by applying real `UnitSpawnedEvent`s so test initialization mirrors live gameplay (`TestBase.TearDown` calls `GameStateFactory.Cleanup()` to destroy throwaway `ScriptableObject` definitions):

```csharp
var state = GameStateFactory.CreateScenario()
    .WithMapSize(5, 5)
    .AddPlayer(1).AddPlayer(2, teamId: 1)
    .AddUnit("orc_club", playerId: 1, new HexCoord(0, 0), speed: 8)
    .AddUnit("orc_club", playerId: 2, new HexCoord(2, 0), speed: 5)
    .Build();
```

---

## 6. Key architectural decisions

### 1. Functional core, imperative shell (`Decide` / `Apply`)
Separating pure validation (`Decide` over `IReadOnlyGameState`) from state mutation (`Apply`) prevents partial mutations on failed validation and makes rules deterministic and unit-testable, at the cost of extra command/event boilerplate and `IReadOnly*` interfaces.

### 2. Events carry computed results, not instructions (mostly)
`TurnEndedEvent` and `UnitMovedEvent` embed computed post-transition values (queue snapshot, recovered stamina, total move cost) so `Apply` is plain assignment and clients cannot drift. *(Exception: `UnitSpawnedEvent` stores only `DefinitionId` and resolves initial stats from `UnitDB` on apply.)*

### 3. Rejections are typed values off the event stream
Invalid actions emit zero events and return structured `GameError` records to the submitting client via `OnActionRejected`, letting the UI handle failures without string parsing.

### 4. Exceptions for bugs, rejections for players
Any failure triggerable by untrusted or stale client input yields `GameResult.Rejected`; exceptions are reserved for programmer or content-authoring invariant violations to fail fast.

### 5. Transport-agnostic authority interface with a separate client replica
Routing commands through `IGameAuthority` and feeding an independent client `GameState` replica solely via `IGameEventSink` forces single-player execution to exercise networked client-server boundaries from day one.

### 6. Deterministic ID allocation without mutating state
Entity IDs are peeked via `IReadOnlyGameState.NextEntityId` during `Decide` and incremented during `Apply`, with a shadow counter on `AbilityExecutionContext` ensuring unique IDs across multi-spawn casts.

### 7. Single source of truth for movement rules
Reachability previews (`MovementSystem.Build`) and path validation (`MovementSystem.MoveUnit`) share `CanEnter`, `StepCost`, and `CheckMovementBudget`, keeping UI highlights aligned with authoritative rules.

### 8. Units and abilities are data; code only defines primitives
`UnitDefinition` and `AbilityDefinition` compose polymorphic `[SerializeReference]` step and outcome lists in the inspector, making content creation data-driven once primitives exist.

### 9. Blackboard between steps and outcomes
Steps and outcomes communicate via typed keys on `AbilityExecutionContext` rather than direct references, allowing range constraints declared on steps to be queried by key during `Decide`.

### 10. Compile-time layering and immutability with assembly definitions
`.asmdef` boundaries enforce module dependencies at compile time, while `internal` setters in `Domain` paired with `[assembly: InternalsVisibleTo("...Systems")]` restrict state mutation to `Systems`.

### 11. Immutable messages with defensive copies
Action and event `record`s copy collection arguments on construction and validate structural invariants (e.g., non-empty paths), keeping queued or forwarded messages immutable.

### 12. Input as a state machine with capability-scoped context
Modal interaction maps to an explicit state machine injected with narrow delegates (`Func<IReadOnlyGameState>`, `Action<GameAction>`, `ILocalView`), preventing states from mutating state or bypassing `IGameAuthority`.

### 13. Presentation queue that yields on animations
A single coroutine queue in `GameEventPresenter` serializes visual playback across synchronously resolved event batches. *(Subtlety: because the replica applies the full batch upfront, events must carry point-in-time visual values like damage amounts.)*

### 14. Single-projector decal overlay with range lookup texture
Packing highlight layers into an `RGBA32` lookup texture rendered by one URP `DecalProjector` keeps grid overlays at $O(1)$ draw calls without per-tile `GameObject` churn.

### 15. Static rule systems and lookup databases
Stateless rule functions simplify testing, while `UnitDB` and `AbilityDB` lazily load from `Resources` (requiring explicit `UnitDB.Reset()` / `GameStateFactory.Cleanup()` between tests).

### 16. Breadth-first movement search
BFS finds shortest paths with minimal overhead under uniform step costs; switching to Dijkstra for variable terrain costs is localized to `MovementSystem.Build`.

### 17. Pragmatic engine coupling in the rules layer
Keeping `ScriptableObject`, `Resources`, and `Mathf` inside `Domain`, `Systems`, and `Ability` simplifies authoring while running headlessly in EditMode tests, at the cost of requiring a headless Unity build (or core extraction) for non-Unity servers.

---

## 7. Scope & limitations

This codebase is an active work-in-progress vertical slice. Core execution, rules, and client decoupling are operational; the following remain partial or unbuilt:

**Gameplay rules**
- **Unit death & removal:** Reducing a unit to 0 HP throws `NotImplementedException` in `UnitEventHandler` (`TurnSystem` already purges missing IDs from `UnitQueue`).
- **Flat damage & un-enforced ability costs:** `armor`, `PenetrationCoefficient`, and `AbilityDefinition.StaminaCost` are modeled in data but not yet applied or checked by rules.
- **Partial ability validation:** `Decide` checks target presence, existence, and range, but does not yet verify enemy allegiance (`IReadOnlyGameState.AreEnemies` is unused) or match blackboard keys against declared steps.
- **Uniform maps & no AI:** Per-edge costs and `TerrainType` exist in data, but maps are uniform cost-1 land; no AI action producer exists yet.

**Networking, persistence, and replay**
- **No transport or persistence:** Socket/RPC serialization, correlation IDs for async `SubmitAction`, event storage, deterministic initial-state snapshots, and self-contained spawn events are not yet implemented.
- **Fog of war & engine coupling:** `LocalGameAuthority.FilterEventsForPlayer` currently forwards all events (redacted/per-viewer event variants will be needed once active); rules depend on `UnityEngine` (see [decision 17](#17-pragmatic-engine-coupling-in-the-rules-layer)).

**Code-level loose ends**
- **Prototype composition root:** `GameManager` spawns test units and hardcodes player ID `1` in `AbilityFlowState` and `GameEventPresenter` instead of reading `InputContext.LocalPlayerId`.
- **Unused abstractions & test helpers:** `IGameEventHandler`, `IGameSystem`, `GameEvent.IsBlocking`, and `EventBus` are unused; `ScenarioBuilder` and `GameStateFactory.Cleanup` live inside `Systems`; `PlayerState.VisibleTiles` uses `Vector3Int` rather than `HexCoord`.

---

## 8. Tech stack & repository layout

| Category | Technology |
|---|---|
| **Engine & Runtime** | Unity 6.0, C# 9.0 (`record` types, pattern matching, `readonly struct`, covariant `IReadOnly*` interfaces, nullable reference types) |
| **Rendering** | Universal Render Pipeline (URP), URP Decal Projector, Shader Graph |
| **Input & Content** | Unity Input System (`com.unity.inputsystem`), `ScriptableObject` assets with `[SerializeReference]` polymorphism |
| **Testing & Modularity** | Unity Test Framework (EditMode), NUnit, NSubstitute, Unity Assembly Definitions (`.asmdef` + `InternalsVisibleTo`) |

```text
.
├── README.md
├── docs/
│   ├── architecture-modules.md   # Module dependency graph
│   ├── domain-entities.md        # State vs. definition class diagram
│   └── images/                   # Screenshots and GIFs referenced in this README
├── src/
│   ├── Domain/                   # State, IReadOnly* views, definitions, UnitDB, HexCoord, ReadOnlyCopy
│   ├── Systems/                  # Rules: Decide + Apply, contracts, GameStateFactory (includes module README)
│   │   ├── SubSystems/           # Turn, Movement, Unit
│   │   └── EventHandlers/        # MovementEventHandler, TurnEventHandler, UnitEventHandler
│   ├── Ability/                  # Data-driven abilities, AbilityDB (includes module README)
│   ├── Application/              # IGameAuthority, LocalGameAuthority
│   ├── Input/                    # Input state machine (includes module README)
│   ├── Presentation/             # Event presenter, unit views, decal grid rendering, spline follower
│   ├── UI/                       # HUD panels (unit info, abilities, initiative queue, end turn)
│   ├── EventBus/                 # Typed pub/sub utility (currently unused)
│   └── Client/                   # Composition root (GameManager)
└── tests/                        # EditMode test suite (40 NUnit / NSubstitute tests)
```

*`Systems`, `Ability`, and `Input` each include a module-level `README.md` with local invariants and diagrams.*

---

## 9. Credits

- **Programming, architecture, game design:** [Raúl Castillo Moraz](https://www.linkedin.com/in/raul-castillo-moraz/)
- **Art, game design:** [David Castillo Moraz](https://www.linkedin.com/in/david-castillo-moraz-864660418)
