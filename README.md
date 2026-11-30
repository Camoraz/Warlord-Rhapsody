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

### At a Glance

- **Deterministic Functional Core:** Pure rule evaluation (`Decide`) over covariant `IReadOnly*` interfaces emits immutable `GameEvent` deltas applied by a single writer (`Apply`), running headlessly with zero scene dependencies.
- **Multiplayer-Ready Topology:** Commands route through an `IGameAuthority` boundary that mutates canonical state and replicates events to an independent client `GameState` replica via `IGameEventSink`.
- **Compile-Time Boundaries:** 9 Unity Assembly Definitions (`.asmdef`) enforce directional dependencies; state mutators are `internal` to `Domain` and exposed exclusively to `Systems` via `[assembly: InternalsVisibleTo]`.
- **Verified Core:** 157 headless NUnit/NSubstitute EditMode tests achieve **94% line coverage** across `Domain`, `Systems`, `Ability`, and `Input`.

---

## Table of Contents

1. [Overview & Repository Scope](#1-overview--repository-scope)
2. [Architecture & Execution Pipeline](#2-architecture--execution-pipeline)
3. [Simulation Core & Ability Pipeline](#3-simulation-core--ability-pipeline)
4. [Client, Input & Rendering](#4-client-input--rendering)
5. [Key Trade-offs & Known Limitations](#5-key-trade-offs--known-limitations)
6. [Testing, Repository Layout & Credits](#6-testing-repository-layout--credits)

---

## 1. Overview & Repository Scope

**Warlord Rhapsody** is a PC tactical turn-based strategy game on a discrete hexagonal grid for 2–6 players (free-for-all or teams), built in Unity 6.0 (URP) and C# 9.0 by one engineer and one artist (see [Credits](#credits)).

### Implemented Gameplay Mechanics

- **Initiative-driven turn order:** Units act sequentially from a per-round initiative queue sorted by `speed` descending, using entity `Id` ascending as a deterministic tie-breaker. Mid-round spawns append to the back of the active queue.
- **Persistent stamina economy:** Stamina persists across turns; entering tiles deducts step cost, and a fixed `staminaRecovery` value is applied at the start of the unit's next turn (clamped to max stamina).
- **Per-turn movement cap:** A hard per-turn tile limit (`RemainingMoves`) operates independently of the stamina pool.
- **Data-driven ability pipeline:** `ScriptableObject` abilities compose `[SerializeReference]` target-acquisition steps with effect-resolution outcomes and execute through the standard validation pipeline (range-checked damage and unit-spawn outcomes implemented).

### Repository Scope

This repository is an architectural extraction (~5,000 lines of hand-written C# including tests and comments, excluding generated Input System bindings). Binary assets and `ProjectSettings` are omitted, so it is structured for architectural review rather than direct opening as a runnable Unity project.

| Included | Excluded |
|---|---|
| Runtime C# modules partitioned by `.asmdef` boundaries | Binary art assets, 3D models, animations, audio |
| Per-module architectural docs and diagrams | Unity scenes, prefabs, UI layouts, `ProjectSettings` |
| NUnit / NSubstitute EditMode tests | Serialized `ScriptableObject` content assets, custom shaders |

**Out of scope:** Network transport (implements `IGameAuthority` and in-process `LocalGameAuthority`, without sockets/RPC), match persistence/replay, procedural world generation (maps load from static `MapDefinition` data), and hardcoded faction rosters.

---

## 2. Architecture & Execution Pipeline

### Architectural Classification

- **Decider pattern + Functional Core / Imperative Shell:** Immutable `GameAction` commands are evaluated by pure rules (`Decide`) against `IReadOnlyGameState` into `GameEvent` facts, folded into mutable `GameState` by a single applier (`Apply`).
- **Type-level read/write segregation (not CQRS):** One state model (`GameState`) serves both writes and reads. Downstream modules (`Ability`, `Input`, `Presentation`, `UI`) and `Decide` consume covariant `IReadOnly*` interfaces; mutators and backing collections are `internal` to `Domain` and visible solely to `Systems` via `[assembly: InternalsVisibleTo]`, enforcing immutability at compile time with zero wrapper allocations.
- **Delta events (not event sourced yet):** State is the source of truth; events are transient deltas rather than a persisted event log.
- **Pragmatic engine coupling (not engine-free):** Rules never touch scenes or `MonoBehaviour`s, but `Domain`, `Systems`, and `Ability` reference `UnityEngine` for value types (`Mathf`), `ScriptableObject` definitions, and `Resources`-backed registries (`UnitDB`, `AbilityDB`).

### Module Dependency Graph

Dependencies are enforced at compile time via `Core.*.asmdef` manifests (`Client` acts as the composition root wiring all layers together; implicit edges to `Domain` are omitted).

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

    subgraph LogicTier ["Logic & Simulation"]
        Ability[Ability]
        Systems[Systems]
    end

    subgraph DataTier ["Data"]
        Domain[Domain]
    end

    subgraph UtilityTier ["Utility (unused)"]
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
```

*`IGameEventSink` lives in `Systems`, allowing `Presentation` to receive events without referencing `Application`.*

### Execution Pipeline & Authority Replication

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

- **Immutable contracts:** `GameAction` (`Execute(IReadOnlyGameState)`), `GameEvent`, `GameResult` (closed union: `Accepted(events)` | `Rejected(error)`), and `GameError` (`PathBlockedError`, `NoStaminaLeftError`, `TargetOutOfRangeError`, etc.) are C# `record` types that defensively copy collection arguments via `ReadOnlyCopy`.
- **Pre-execution guards:** Before calling `action.Execute(state)`, `GameSystem.Decide` verifies that `PlayerId` exists, `PlayerId == CurrentPlayerId` (`PlayerOutOfTurnError`), and—for `UnitAction` subtypes—the acting unit is at the head of `UnitQueue` (`NotThisUnitsTurnError`).
- **Client state replication:** In local play, `GameManager` instantiates separate authoritative and client-replica `GameState` graphs. `LocalGameAuthority` dispatches accepted events through `IGameEventSink` (with a per-player `FilterEventsForPlayer` seam for future fog of war), folding events into the client replica before forwarding them to `Presentation`.

---

## 3. Simulation Core & Ability Pipeline

### Domain Model

Runtime state (red) is separated from flyweight definitions (blue) and exposed via read-only interfaces (green). Downcasting concrete types outside `Domain` and `Systems` cannot mutate state because setters and backing collections (`MutableOccupiers`, `MutableOutgoing`, `MutableVisibleTiles`) are `internal`.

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

- **Graph-based spatial topology:** `TileState` stores directed `Edge` instances (`MovementCost`) so pathfinding traverses explicit graph edges rather than implicit grid neighbors, supporting directional links and variable terrain costs.
- **Dual spatial indexing & hydration:** Occupancy is tracked in both `TileState.EntityOccupiersIDs` and `EntityState.Position` for $O(1)$ lookups. `UnitState` offers a definition constructor (fresh spawns at max pools) and an explicit-value constructor (snapshots/tests), both resolving `UnitDefinition` from `UnitDB`.
- **Decoupled ownership & allegiance:** Entities store `OwnerId` (`IOwnedEntity`) while `TeamId` lives on `PlayerState`, resolved via `AreAllies` / `AreEnemies` queries on `IReadOnlyGameState`.

### Rules & Systems Invariants

- **Purity & deterministic IDs:** `Decide` peeks monotonic counters (`NextEntityId`) without mutating state; `Apply` (`MovementEventHandler`, `TurnEventHandler`, `UnitEventHandler`) increments counters and performs sole state mutation. Invalid client inputs return typed `GameResult.Rejected` values; broken static-data invariants throw to fail fast.
- **Turn resolution (`TurnSystem.EndTurn`):** Purges missing entity IDs from a cloned `UnitQueue`, rolls over the round if empty (`speed` descending, `Id` ascending, increments `CurrentTurn`), dequeues the active unit, and emits a self-contained `TurnEndedEvent` carrying the next `CurrentPlayerId`, full post-transition queue snapshot, and pre-computed post-recovery stamina and move allowance.
- **Shared movement rules (`MovementSystem`):** Reachability previews (`Build`, BFS `MovementMap`) and hop-by-hop path validation (`MoveUnit`) share `CanEnter`, `StepCost`, and `CheckMovementBudget`. Under the **stamina overdraft rule**, a unit can enter a tile whenever remaining stamina is greater than `0` *before* entry, deducting full step cost afterward (allowing negative stamina on the final step).
- **Entity spawning (`UnitSystem.Spawn`):** Validates tile existence, vacancy, and definition lookup; shared by `SpawnUnitAction` and spawn ability outcomes.

### Ability Pipeline

Abilities decouple **interactive client target acquisition** from **authoritative effect resolution** via a typed blackboard (`AbilityExecutionContext`):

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

- **Shared range constraints:** `AbilityExecutionContext` indexes each step's `IHasRangeConstraint` by output key so UI targeting highlights and `Decide` (`runtime.GetRangeConstraint(key)`) enforce identical bounds.
- **Atomic composition & multi-spawn IDs:** `AbilityDefinition.Execute` evaluates all outcomes against the same pre-cast `IReadOnlyGameState`, rejecting the entire cast if any outcome fails. A shadow `NextEntityId` counter on `AbilityExecutionContext` allocates unique IDs across multi-spawn casts without mutating state during `Decide`.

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

---

## 4. Client, Input & Rendering

### Input State Machine

`InputStateMachine` routes pointer and hotkey events from `TileInputController` across modal states (`InputIdleState`, `InputSelectionState`, `AbilityFlowState`, `SelectTileState`, `SelectEnemyState`):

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

- **Lifecycle & modal safety:** `SetState(next)` always invokes `current.Exit()` before `next.Enter()` to tear down visual affordances cleanly, and `InputStateBase` defaults to returning to `InputIdleState` on cancel or click-out to prevent soft-locks.
- **Capability-scoped context (`InputContext`):** States receive narrow delegates (`Func<IReadOnlyGameState>`, `Action<GameAction>`, `ILocalView`), holding no references to mutable state, `IGameAuthority`, or scene objects.
- **Picking & hex math:** `TileInputController` separates clicks from camera drags via pointer travel/duration thresholds; `TileRaycaster` maps world hits to `HexCoord` (`[Serializable] readonly struct` storing axial `(Q, R)` with $S = -Q - R$ derived on demand and cube rounding for exact tile borders).

### Presentation & Rendering

- **Asynchronous event playback (`GameEventPresenter`):** Enqueues incoming event batches and plays them sequentially via coroutine, yielding on animations (e.g., waiting for spline traversal before processing subsequent events).
- **Single-draw-call grid overlays (`DecalGridRenderer`):** Packs hover, selection, and range layers (`IGridRangeProvider`) into a compact, point-filtered `RGBA32` lookup texture rendered by a single URP `DecalProjector` and Shader Graph material—keeping overlays at $O(1)$ draw calls regardless of map size.
- **Spline path traversal (`CharacterPathFollower`):** Interpolates movement along arc-length-subdivided Catmull-Rom splines through tile world centers for constant world-space speed and damped look-ahead orientation.
- **Boundary adapters:** `LocalInputPresenter` (`ILocalView`) translates domain `MovementMap` data into presentation `MovementRangeProvider` overlays so `Input` has zero shader/renderer dependencies.

---

## 5. Key Trade-offs & Known Limitations

### Architectural Trade-offs

| Decision | Trade-off |
|---|---|
| **Decider (`Decide` / `Apply`) + Pre-computed Events** | Adds command/event boilerplate and `IReadOnly*` interfaces, and forces events (`TurnEndedEvent`, `UnitMovedEvent`) to embed post-transition snapshots (`UnitSpawnedEvent` is an exception, resolving stats from `UnitDB` on apply). In return, rules are pure, deterministic, and clients cannot drift during `Apply`. |
| **Transport-agnostic `IGameAuthority` + Client Replica** | Maintaining two `GameState` instances in local play adds wiring overhead, but exercises networked client-server boundaries and asynchronous presentation playback from day one. |
| **Pragmatic `UnityEngine` Coupling in Rules** | Referencing `ScriptableObject`, `Resources`, and `Mathf` inside `Domain`/`Systems`/`Ability` simplifies designer authoring while running headlessly in EditMode tests, at the cost of requiring a headless Unity build (or core extraction) for non-Unity servers. |
| **Blackboard + Shared `IHasRangeConstraint`** | Indirect key-value coupling between steps and outcomes requires runtime key lookups, but keeps UI targeting states decoupled from effect resolvers while sharing one range-validation source of truth. |
| **Single-Projector `RGBA32` Decal Overlay** | Requires packing axial coordinates into a custom shader lookup texture, but eliminates per-tile `GameObject` churn and keeps grid highlights at $O(1)$ draw calls. |

### Known Limitations (Active Vertical Slice)

- **Gameplay rules:** Unit death at 0 HP throws `NotImplementedException` in `UnitEventHandler` (`TurnSystem` already purges missing IDs from `UnitQueue`); `armor`, `PenetrationCoefficient`, and `AbilityDefinition.StaminaCost` are modeled in data but not yet enforced; `Decide` does not yet check enemy allegiance (`AreEnemies`) or validate blackboard keys against declared steps; maps use uniform cost-1 land and no AI opponent exists yet.
- **Networking & persistence:** Socket/RPC transport, async correlation IDs on `SubmitAction`, event log serialization, and redacted fog-of-war event variants in `FilterEventsForPlayer` are unbuilt.
- **Code-level loose ends:** `GameManager` spawns test units and hardcodes player ID `1` in `AbilityFlowState` and `GameEventPresenter`; `IGameEventHandler`, `IGameSystem`, `GameEvent.IsBlocking`, and `EventBus` are unused; `ScenarioBuilder` lives inside `Systems`; `PlayerState.VisibleTiles` uses `Vector3Int` rather than `HexCoord`.

---

## 6. Testing, Repository Layout & Credits

### Testing Strategy

**157 EditMode tests** (`NUnit` + `NSubstitute`, Unity Test Framework) achieve **94% line coverage across the 4 core modules** (`Domain`, `Systems`, `Ability`, and `Input`), running headlessly with zero scene dependencies (`NSubstitute` mocks only `ILocalView` in input tests):

- **`DomainTests`:** Axial/cube hex math, `ReadOnlyCopy` immutability, `GameState` queries, `AreAllies`/`AreEnemies`, `UnitState` hydration, and `UnitDB` invariants.
- **`SystemTests`:** Pre-execution turn/initiative guards, BFS `MovementMap` reachability, stamina overdraft/deduction, path rejection cases, initiative sorting (`speed` desc, `Id` asc), stale-unit purging, and `GameEventApplier` transitions.
- **`AbilityTests`:** Blackboard storage, `IHasRangeConstraint` indexing, in-range/out-of-range resolution, atomic multi-outcome casts, and deterministic multi-spawn ID allocation.
- **`InputSystemTests`:** State lifecycle ordering (`Exit` before `Enter`), hover/click selection, reachability overlays, multi-step ability flows, and modal cancellation.

A fluent `ScenarioBuilder` in `GameStateFactory` constructs fixtures by applying real `UnitSpawnedEvent`s so test setup mirrors live gameplay (`TestBase.TearDown` calls `GameStateFactory.Cleanup()` to destroy temporary `ScriptableObject` definitions):

```csharp
var state = GameStateFactory.CreateScenario()
    .WithMapSize(5, 5)
    .AddPlayer(1).AddPlayer(2, teamId: 1)
    .AddUnit("orc_club", playerId: 1, new HexCoord(0, 0), speed: 8)
    .AddUnit("orc_club", playerId: 2, new HexCoord(2, 0), speed: 5)
    .Build();
```

### Tech Stack & Repository Layout

- **Runtime & Rendering:** Unity 6.0, C# 9.0 (`record` types, pattern matching, `readonly struct`, covariant `IReadOnly*` interfaces, nullable reference types), URP, URP Decal Projector, Shader Graph, Unity Input System.
- **Modularity & Testing:** Unity Assembly Definitions (`.asmdef` + `InternalsVisibleTo`), Unity Test Framework (EditMode), NUnit, NSubstitute.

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
└── tests/                        # EditMode test suite (157 NUnit / NSubstitute tests)
```

### Credits

- **Programming, architecture, game design:** [Raúl Castillo Moraz](https://www.linkedin.com/in/raul-castillo-moraz/)
- **Art, game design:** [David Castillo Moraz](https://www.linkedin.com/in/david-castillo-moraz-864660418)
