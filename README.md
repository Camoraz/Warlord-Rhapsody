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
  <img alt="Tests" src="https://img.shields.io/badge/EditMode_tests-40-brightgreen">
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

1. [System overview](#system-overview)
2. [Repository scope](#repository-scope)
3. [Architecture overview](#architecture-overview)
4. [Core execution pipeline: Action → Decide → Event → Apply](#core-execution-pipeline-action--decide--event--apply)
5. [Domain model](#domain-model)
6. [Systems: the rules layer](#systems-the-rules-layer)
7. [Ability system](#ability-system)
8. [Application layer: authority and state replication](#application-layer-authority-and-state-replication)
9. [Input: state machine](#input-state-machine)
10. [Presentation](#presentation)
11. [Hex grid mathematics](#hex-grid-mathematics)
12. [Testing strategy](#testing-strategy)
13. [Architectural decisions and trade-offs](#architectural-decisions-and-trade-offs)
14. [Scope and limitations](#scope-and-limitations)
15. [Tech stack](#tech-stack)
16. [Repository layout](#repository-layout)
17. [Credits](#credits)

---

## System overview

**Warlord Rhapsody** is a turn-based tactical strategy game played on a discrete hexagonal grid, designed for 2–6 players in free-for-all or team configurations. Players manage unit positioning, an action economy, and multi-step abilities.

- **Genre:** Turn-based tactical strategy (hexagonal topology)
- **Target Platform:** PC
- **Engine:** Unity 6.0 (URP), C# 9.0
- **Engineering:** Solo developer (all runtime, tooling, and test code in this repository)
- **Art:** Solo artist (see [Credits](#credits))

### Implemented simulation mechanics

- **Initiative-driven turn order:** Individual units, rather than entire player factions, act sequentially from an initiative queue. The queue is rebuilt at the start of each round, sorted by `speed` descending with entity `Id` ascending as a deterministic tie-breaker. Units spawned mid-round join the back of the current queue.
- **Persistent stamina economy:** Stamina persists across turns. Entering each tile deducts stamina; a fixed recovery value is applied at the start of the unit's next turn, clamped to the unit's maximum stamina.
- **Per-turn movement cap:** A hard tile-traversal limit per turn (`RemainingMoves`) operates independently of the stamina pool.
- **Data-driven ability pipeline:** Abilities are composed from target-acquisition steps and effect-resolution outcomes, authored as `ScriptableObject` assets and executed through the standard action validation pipeline. Range-checked damage and unit-spawn outcomes are implemented; see [Scope and limitations](#scope-and-limitations) for what is not yet enforced.

---

## Repository scope

This repository is an architectural extraction of the full production project. It contains the hand-written gameplay simulation, client architecture, per-module design documentation, and EditMode test suite (about 5,000 lines of C# including tests, blank lines and comments, excluding generated Input System bindings).

| Included | Excluded |
|---|---|
| Runtime C# modules organized by `.asmdef` boundary | Binary art assets, 3D models, animations, audio |
| Module-level architectural documentation and diagrams | Unity scenes, prefabs, UI layouts |
| NUnit / NSubstitute EditMode test suite | Serialized `ScriptableObject` content assets (units, abilities) |
| Assembly definition manifests (`.asmdef`) | Custom shaders, Shader Graph assets, `ProjectSettings` |

Because binary assets and project settings are excluded, this directory cannot be opened directly as a runnable Unity project; it is structured for architectural review and code inspection.

Four areas are outside the scope of this codebase:
1. **Network transport:** The repository implements the transport-agnostic `IGameAuthority` boundary and an in-process `LocalGameAuthority`, without socket/RPC serialization.
2. **Match persistence and replay:** Events are not stored or serialized. The structure (immutable events folded by a single applier) is compatible with replay, but nothing implements it yet.
3. **Procedural world generation:** Maps are currently instantiated from static `MapDefinition` data rather than a procedural generator.
4. **Faction content rosters:** Units and abilities are data-defined (`ScriptableObject`s); adding content requires no code changes unless a new primitive is needed (see [decision 8](#8-units-and-abilities-are-data-code-only-defines-primitives)).

---

## Architecture overview

The codebase separates the deterministic simulation from engine-coupled presentation:

> **The simulation never touches scenes or `MonoBehaviour`s.** Rules are plain C# static functions over read-only state interfaces, so the whole simulation runs headlessly in EditMode unit tests without scene instantiation.
>
> It is **not engine-free**. `Domain`, `Systems`, and `Ability` still reference `UnityEngine` for utilities and value types (`Mathf`, `Debug`), for `ScriptableObject` content definitions, and for `Resources`-based content registries (`UnitDB`, `AbilityDB`). See [decision 17](#17-pragmatic-engine-coupling-in-the-rules-layer).

Engine-facing subsystems (`Input`, `UI`, `Presentation`) interact with the simulation through narrow read-only state views, interfaces, and delegates rather than through mutable state or rules directly.

### What this architecture is, and is not

- **It is** a decider-style command/event architecture with a Functional Core / Imperative Shell split and type-level read/write segregation. Immutable `GameAction`s are decided by a pure rules core (`Decide`) over `IReadOnlyGameState` into `GameEvent`s, which a single applier (`Apply`) folds into mutable `GameState`. An authority owns the authoritative state, and clients hold replicas that are updated by applying the same events through the same applier.
- **It is not CQRS.** There is one underlying state model (`GameState`) rather than separate read projections, but read consumers (`Decide`, `Ability`, `Input`, `Presentation`, `UI`) interact with it exclusively through covariant read-only interfaces (`IReadOnlyGameState`, `IReadOnlyUnitState`, `IReadOnlyTileState`, etc.). State mutators and backing collections are `internal` to `Domain` and visible only to `Systems` via `[assembly: InternalsVisibleTo]`, enforcing immutability at compile time with zero wrapper allocations.
- **It is not event sourced (yet).** State is the source of truth and events are deltas. Events are not persisted, and state is not rebuilt from them. The shape permits event sourcing, but see [Scope and limitations](#scope-and-limitations) for what replay would still need.

### Module dependency graph

Module boundaries are enforced at compile time using Unity Assembly Definitions (`Core.*.asmdef`). Undeclared cross-module references fail compilation rather than relying on code-review discipline.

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

*Implicit edges to `Domain` (shared state, read-only state interfaces, and definition vocabulary) are omitted from the diagram for clarity. `Domain` grants `InternalsVisibleTo` access exclusively to `Systems`. `IGameEventSink` lives in `Systems`, which is why `Presentation` can implement it without depending on `Application`.*

| Module | Responsibility |
|---|---|
| **Domain** | Core data structures (`GameState`, `UnitState`, `TileState`, `PlayerState`, `Edge`, `HexCoord`), their read-only interfaces (`IReadOnlyGameState`, `IReadOnlyUnitState`, `IReadOnlyTileState`, `IReadOnlyPlayerState`, `IReadOnlyEdge`), and static definitions (`UnitDefinition`, `MapDefinition`, `UnitDB`). All state setters and backing collections are `internal` (visible only to `Systems`). No outbound *project* dependencies (it does depend on `UnityEngine`). |
| **Systems** | Pure validation rules (`Decide` over `IReadOnlyGameState`), immutable action/event/result/error contracts, the sole state mutator (`GameEventApplier`), the `IGameEventSink` listener contract, and `GameStateFactory` (map/state construction plus a fluent test `ScenarioBuilder`). |
| **Ability** | Data-driven ability pipeline: target-acquisition steps (`AbilityStep`) and pure effect resolution (`AbilityOutcome` over `IReadOnlyGameState`), plus `CastAbilityAction` and `AbilityDB`. |
| **Application** | The `IGameAuthority` boundary and the in-process authoritative dispatcher (`LocalGameAuthority`). |
| **Input** | Input state machine translating pointer/hotkey events into `GameAction` commands while querying `IReadOnlyGameState`. |
| **Presentation** | Asynchronous event playback, unit view management, decal grid overlays, spline pathing, and camera control over `IReadOnlyGameState`. |
| **UI** | HUD views: unit info panel with ability buttons, initiative queue, end-turn control. |
| **Client** | Composition root (`GameManager`): builds the authoritative and replica states, constructs the authority, and wires dependencies. |
| **EventBus** | Lightweight, strongly typed publish/subscribe utility. Implemented but not currently used by the gameplay loop. |

---

## Core execution pipeline: Action → Decide → Event → Apply

All world-state mutations traverse a single unidirectional pipeline built on a **Functional Core, Imperative Shell** split and a decider-style **decide / apply** structure (see [What this architecture is, and is not](#what-this-architecture-is-and-is-not)).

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

The imperative shell in `LocalGameAuthority`:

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

### Core contracts

| Contract | Semantics | Implementation details |
|---|---|---|
| `GameAction` | Unvalidated player intent (e.g., `MoveUnitAction`). | Immutable `record`. `Execute(IReadOnlyGameState)` evaluates rules against read-only state and returns a `GameResult`. |
| `GameEvent` | Validated domain fact (e.g., `UnitMovedEvent`). | Immutable `record`. Consumed exclusively by `GameEventApplier`. |
| `GameResult` | Evaluation outcome. | Closed discriminated union (`Accepted(events)` \| `Rejected(error)`) enforced via private/internal constructors. |
| `GameError` | Structured rejection reason. | Typed `record` hierarchy (`PathBlockedError`, `NoStaminaLeftError`, `TargetOutOfRangeError`, etc.), eliminating stringly-typed error handling. |

All action and event constructors perform defensive copies of collection arguments via `ReadOnlyCopy`, guaranteeing post-construction immutability across queues and listeners.

### Pre-execution pipeline guards

Before delegating to `action.Execute(state)`, `GameSystem.Decide` enforces cross-cutting invariants against `IReadOnlyGameState`:

1. **Player existence:** Submitting `PlayerId` exists in `IReadOnlyGameState.HasPlayer`.
2. **Turn ownership:** `PlayerId` matches `IReadOnlyGameState.CurrentPlayerId` (`PlayerOutOfTurnError`).
3. **Initiative ownership:** For `UnitAction` subtypes, the target unit sits at the head of `GameState.UnitQueue` (`NotThisUnitsTurnError`).

Individual rule handlers assume these invariants hold and do not duplicate turn-validation logic. (`MoveUnitAction` additionally checks unit ownership, and `EndTurnAction` checks that the head-of-queue unit belongs to the submitter.)

---

## Domain model

Runtime state (red) is separated from static designer definitions (blue) and exposed to consumers through read-only view interfaces (green). All state property setters and mutable backing collections (`MutableOccupiers`, `MutableOutgoing`, `MutableVisibleTiles`) are `internal` to `Domain` and visible only to `Systems` via `[assembly: InternalsVisibleTo]`. Definitions are treated as immutable flyweights referenced by ID.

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

### Key architectural characteristics

- **Type- and assembly-enforced read/write separation:** Downstream modules (`Ability`, `Input`, `Presentation`, `UI`) and rule evaluators (`Decide`) consume `IReadOnlyGameState` and its child view interfaces. Mutable collections are wrapped behind covariant `IReadOnlyCollection<T>` / `IReadOnlyList<T>` properties backed by `internal` collections, and all state setters are `internal`—so even downcasting to a concrete `GameState` or `UnitState` outside `Domain` and `Systems` fails compilation.
- **Graph-based spatial topology:** Each `TileState` maintains an adjacency list of directed `Edge` instances (`IReadOnlyEdge`) carrying a `MovementCost`. Pathfinding traverses graph edges rather than implicit grid neighbors, so variable terrain costs, directional links, and barriers can be expressed in data. (Today every tile is uniform land with cost 1, and movement legality only checks that a tile exists and is unoccupied.)
- **Dual spatial indexing:** Occupancy is indexed both on `TileState.EntityOccupiersIDs` (backed by `MutableOccupiers`) and `EntityState.Position`. This yields $O(1)$ occupancy queries while keeping index synchronization inside the event handlers.
- **Dual-constructor state hydration:** `UnitState` provides a definition-based constructor for fresh spawns (pools initialized to maximum) and an explicit-value constructor intended for snapshot restore, reconnection, and test setup. Both resolve `UnitDefinition` from the static `UnitDB` registry at construction, so building a `UnitState` requires the registry to be populated.
- **Decoupled ownership and allegiance:** Entities track `OwnerId` (`IOwnedEntity`) while allegiance (`TeamId`) resides on `PlayerState`. Generic `AreAllies` / `AreEnemies` queries on `IReadOnlyGameState` resolve team membership across any `IReadOnlyEntityState, IOwnedEntity` pair, so FFA and team layouts need no rule changes. No rule consults these queries yet.
- **Known inconsistency:** `PlayerState.VisibleTiles` (`MutableVisibleTiles`) is a `HashSet<Vector3Int>` while everything else uses `HexCoord`. It is unused until fog of war lands.

---

## Systems: the rules layer

The `Systems` module separates evaluation from state mutation:

1. **`Decide`:** Evaluates a `GameAction` against `IReadOnlyGameState` and produces `Accepted(events)` or `Rejected(error)`.
2. **`Apply`:** Folds accepted `GameEvent`s sequentially into mutable `GameState`.

### Architectural invariants

- **Compile-time immutability during evaluation:** `Decide` (along with all action `Execute` methods and ability outcomes) receives `IReadOnlyGameState` rather than mutable `GameState`. Because state setters and backing collections are `internal` to `Domain`, evaluation paths cannot mutate world state—enforced directly by the C# type system. Monotonic counters (`NextEntityId`) are peeked via `IReadOnlyGameState` during `Decide` and advanced only during `Apply`.
- **Content-dependent determinism:** `Decide` and `Apply` read static content registries (`UnitDB`, `AbilityDB`) through `UnitState.Definition` and ability lookup. Identical `(state, action)` inputs yield identical events *given identical content data*.
- **Intended-infallible state application:** All domain validation executes in `Decide`; `GameEventApplier` treats incoming events as authoritative facts and applies them unconditionally. An exception in `Apply` indicates an internal invariant violation (for example, the spawn handler throws on an entity-ID collision, and unit death is not implemented yet).
- **Single-writer state mutation:** `GameEventApplier` (a type switch routing to `MovementEventHandler`, `TurnEventHandler`, and `UnitEventHandler`) is the sole mutator of `GameState`. The same applier runs against both the authoritative state and client replicas.
- **Out-of-band rejections:** Rejected actions generate zero domain events and are routed to the submitting client via `IGameEventSink.OnActionRejected`.
- **Fault isolation (rejections vs. exceptions):** Untrusted or stale client inputs (out-of-range targets, invalid entity IDs, missing target keys) yield typed `GameResult.Rejected` values. Broken static-data invariants (e.g., an outcome querying a range that no step declared) throw to fail fast on authoring errors.

### Initiative & turn resolution

Turns operate at unit granularity. `TurnSystem.EndTurn` executes the following sequence:

1. Clones `UnitQueue` and purges stale/missing entity IDs from the head.
2. If empty, advances the round: collects all units, sorts by `speed` descending then `Id` ascending, and increments `CurrentTurn`.
3. Validates that the front unit belongs to the submitting player.
4. Dequeues the acting unit, wraps to a new round if the queue becomes empty, and peeks the next unit.
5. Emits a self-contained `TurnEndedEvent` carrying the next `CurrentPlayerId`, the new turn number, a complete **snapshot of the post-transition `UnitQueue`**, a round-boundary flag, and the **next unit's pre-computed post-recovery stamina and move allowance**.

Embedding the computed post-state in the event avoids client-side recalculation drift and keeps `TurnEventHandler` a plain assignment.

### Movement & path validation

`MovementSystem` shares core traversal predicates (`CanEnter`, `StepCost`, `CheckMovementBudget` over `IReadOnlyGameState`, `IReadOnlyUnitState`, and `IReadOnlyEdge`) across two entry points:

- **`Build(IReadOnlyGameState state, IReadOnlyUnitState unit, HexCoord start)`:** Breadth-first search across the tile graph builds a `MovementMap` (accumulated cost, step count, `CameFrom` backpointers). It drives UI reachability overlays and click-to-path reconstruction (`ReconstructPath`).
- **`MoveUnit(IReadOnlyGameState state, MoveUnitAction action)`:** Validates a client-submitted path hop by hop, returning either a `UnitMovedEvent` or a granular error.

Validation enforces, in order: unit existence, ownership, non-empty path, all tiles within map bounds, path origin matching the unit's position, then per hop: edge connectivity, tile vacancy, and movement/stamina budget.

**Stamina overdraft rule:** Each hop is evaluated sequentially. Entry is permitted whenever remaining stamina is above zero *before* entering the tile; the full tile cost is then deducted, so stamina can go negative on the final step. Sharing `CheckMovementBudget` between the UI preview and authoritative validation keeps displayed reachability and accepted moves in agreement. `MovementEventHandler` applies the move by updating position, stamina, and `RemainingMoves`, and moving the occupancy index entry via `TileState.MutableOccupiers`.

### Entity spawning

`UnitSystem.Spawn` centralizes spawn validation (tile exists, tile vacant, definition exists) over `IReadOnlyGameState` and is shared between direct `SpawnUnitAction` commands and spawn-producing ability outcomes. `UnitSpawnedEvent` carries only the `DefinitionId`; initial stats are derived from `UnitDB` when the event is applied.

---

## Ability system

The `Ability` module separates **interactive target acquisition** from **effect resolution** using a typed blackboard.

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
| `AbilityDefinition` (`ScriptableObject`) | Static configuration: name ID, icon, `StaminaCost` (modeled but not yet enforced), an ordered `AbilityStep` list, and an ordered `AbilityOutcome` list. Implements `IExecutableAbility`. |
| `AbilityStep` | Describes one targeting prompt (`SelectTileStep`, `SelectEnemyStep`) and the blackboard key it writes. Steps that carry a range implement `IHasRangeConstraint`. |
| `AbilityExecutionContext` | Scoped key-value store (`int` unit IDs, `HexCoord` positions) for a single cast, holding an `IReadOnlyGameState` reference plus a range-constraint index built from the definition's steps. |
| `AbilityOutcome` | Effect resolver (`SpawnUnitOutcome`, `DamageOutcome`): reads target keys from the context and queries `IReadOnlyGameState`, validates, and emits `GameEvent`s or a rejection. |
| `CastAbilityAction` | The command payload: `AbilityId` plus immutable copies of the populated blackboard dictionaries (`Units`, `Tiles`). |

### Key mechanisms

- **Single-source-of-truth range constraints:** Targeting steps implement `IHasRangeConstraint`. When `AbilityExecutionContext` is built from a definition, it indexes each step's range by output key. Outcomes call `runtime.GetRangeConstraint(key)` during `Decide`, so client target highlighting and authoritative range checks use identical bounds.
- **Re-validation in `Decide`:** `Decide` rebuilds the context from `CastAbilityAction` and re-checks, per outcome: that the required target keys are present, that the caster and target entities exist, that the target is within the declared range, and (for spawns) the shared `UnitSystem.Spawn` rules. Step-level candidate filtering otherwise drives UI affordances only; see [limitations](#scope-and-limitations) for what the authority does not re-check yet.
- **Atomic composition:** `AbilityDefinition.Execute` evaluates outcomes in order against the *same pre-cast `IReadOnlyGameState`*. If any outcome rejects, the whole cast is rejected; otherwise the emitted event lists are concatenated. Because nothing is applied between outcomes, a later outcome cannot observe the effects of an earlier one (apart from the shadow ID counter below).
- **Deterministic multi-spawn ID allocation:** `AbilityExecutionContext` keeps a shadow `NextEntityId` counter seeded from `IReadOnlyGameState.NextEntityId`, so one cast with several spawn outcomes allocates unique IDs without mutating state during `Decide`.
- **Unit-owned abilities:** `UnitDefinition.abilities` stores ability IDs resolved at runtime through `AbilityDB`.

Example outcome implementation:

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

## Application layer: authority and state replication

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

`Input` submits commands through `IGameAuthority`, and the client listener and presenter receive results through `IGameEventSink`. Neither knows whether the authority runs in-process or across a network boundary. `SubmitAction` is currently synchronous and returns `void`; outcomes arrive through the sink.

### Local authoritative vs. replica state separation

In local execution, `GameManager` builds **two independent `GameState` graphs** from the same `GameSetup`:
1. **Authoritative state:** Handed to `LocalGameAuthority`, which is the only code that applies events to it.
2. **Client replica state:** Updated only by applying events received through `IGameEventSink.OnEvents`, using the same `GameEventApplier`.

This mirrors a dedicated-server / thin-client topology in a single process, so state divergence and missing event data show up during development instead of at network-integration time.

`LocalGameAuthority.Dispatch` passes each accepted event batch through a per-player hook (`FilterEventsForPlayer`), which is the seam for server-side visibility filtering. It currently forwards everything.

---

## Input: state machine

Player input is an explicit finite state machine (`InputStateMachine`) that routes events from `TileInputController` (`Hover`, `Click`, `CancelClick`, `ClickAbility`) to the active `IInputState`:

```csharp
void OnHoverTile(HexCoord? tile);
void OnClickTile(HexCoord tile);
void OnClickOut();
void OnCancelClick(HexCoord? tile);
void OnClickAbility(int id);   // index into the selected unit's ability list
```

| State | Responsibility |
|---|---|
| `InputIdleState` | Default state. Shows unit info on hover; transitions to `InputSelectionState` on unit click. |
| `InputSelectionState` | Active when a unit is selected. Shows movement reachability for the local player's active unit, dispatches `MoveUnitAction`, handles re-selection, and starts ability flows. |
| `AbilityFlowState` | Orchestrates multi-step ability targeting. Builds per-step states via `AbilityInputFactory` and dispatches `CastAbilityAction` after the final step. |
| `SelectTileState` / `SelectEnemyState` | Leaf targeting states that compute valid candidates from `IHasRangeConstraint`, render target highlights, and commit choices to the ability blackboard. |

### State machine invariants

- **Lifecycle ordering:** `SetState(next)` runs `current.Exit()` before `next.Enter()`, so previous visual affordances are torn down before new ones are created.
- **Scoped affordance ownership:** Overlays, highlights, and locks acquired in `Enter()` are released in `Exit()`.
- **Modal escape:** `InputStateBase` defaults to returning to `InputIdleState` on cancel or click-out, preventing UI soft-locks.
- **Read/command segregation:** States read `IReadOnlyGameState` only to compute affordances and affect the simulation solely by emitting `GameAction`s.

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

### Capability-scoped context & picking

- **Delegate injection (`InputContext`):** States receive `Func<IReadOnlyGameState>` (read-only state accessor), `Action<GameAction>` (command sink), `ILocalView` (visual feedback interface), a state-transition delegate, and the local player ID. They hold no reference to mutable `GameState`, `IGameAuthority`, renderers, or scene objects, which keeps them from mutating state or bypassing the command pipeline.
- **Pointer disambiguation:** `TileInputController` compares pointer travel distance and press duration against thresholds to tell tile clicks from camera drags. Select and rotate/cancel are bound as separate Input System actions, and ability hotkeys route to `ClickAbility`.
- **Spatial picking:** `TileRaycaster` projects camera rays onto the terrain layer and maps hit points to axial hex coordinates via `IGridCoordinateMapper.WorldToGrid`.

---

## Presentation

### Asynchronous event serialization

While `GameSystem.Decide` and `GameEventApplier` resolve state transitions synchronously in one frame, `GameEventPresenter` enqueues incoming event batches and plays them back **sequentially in a coroutine**. Pacing is decided in the presenter's per-event handler: for example, a `UnitMovedEvent` handler yields until the movement animation finishes before the next event is processed. (`GameEvent.IsBlocking` exists on the event contract but is not currently consumed.)

After each event, the presenter updates the corresponding view state:
- **Spawn:** Instantiates a unit view.
- **Move:** Plays spline traversal, then re-selects the unit through `IInputController` to refresh highlights.
- **Damage:** Updates unit health presentation.
- **Turn ended:** Refreshes the initiative queue UI, advances the active-unit indicator, and either selects the next unit (if owned by the local player) or returns input to idle.

The presenter therefore also drives `Input` (via `IInputController`), which is why `Presentation` depends on `Input`.

### Single-draw-call grid overlay rendering

`DecalGridRenderer` renders tile highlights, hover indicators, and reachability overlays using a **single URP `DecalProjector`** driven by a custom Shader Graph material:

- Hover and selection coordinates are uploaded as shader vector uniforms.
- Range overlays are encoded into a compact, point-filtered `RGBA32` lookup texture where texel `(q - minQ, r - minR)` maps directly to axial tile `(q, r)`.
- `IGridRangeProvider` implementations populate channel buffers (e.g., `MovementRangeProvider` writes normalized reachability to the red channel) and define fill/border color palettes.
- Shader property IDs are pre-hashed as `static readonly int` identifiers.

This avoids per-tile `GameObject` instantiation, keeps overlay rendering at $O(1)$ draw calls regardless of map size, and isolates new highlight modes in self-contained `IGridRangeProvider` classes.

### Input-to-presentation adapter

`LocalInputPresenter` implements `ILocalView` for the `Input` assembly, translating domain structures (such as `MovementMap`) into presentation providers (`MovementRangeProvider`). `Input` holds no references to shaders, textures, or renderers.

### Spline-based path traversal

`CharacterPathFollower` interpolates unit movement along a **Catmull-Rom spline** through tile world centers (with duplicated/extrapolated terminal control points so the curve passes through its endpoints). Segment arc lengths are approximated by subdivision to keep world-space velocity constant, orientation follows a flattened look-ahead tangent with damped rotation, and the final transform snaps to the exact target to avoid floating-point drift.

### View abstraction

`UnitViewSystem` interacts with scene instances through `IUnitView` and `GridRendererBase`, isolating prefab hierarchy and shader details.

---

## Hex grid mathematics

- **Coordinate representation:** `HexCoord` is a `[Serializable] readonly struct` storing axial `(Q, R)` integers and deriving the cube axis $S = -Q - R$ on demand. It implements `IEquatable<HexCoord>`, structural hashing, and arithmetic operators, enabling allocation-free dictionary and set lookups. Distance uses `Mathf`, and `FromCube` uses `Debug.Assert`.
- **Distance metric:** Hex distance is computed in cube space as $\max(\vert{}\Delta q\vert{}, \vert{}\Delta r\vert{}, \vert{}\Delta s\vert{})$.
- **Range queries:** `GetCoordsInRange(min, max)` enumerates the hex-shaped region with bounded `dq`/`dr` loops instead of scanning a rectangular bounding box, filtering by `min`; it drives ability range bounds and target highlighting.
- **Map construction:** `GameStateFactory.CreateFromMap` generates a hexagonal region in axial coordinates and links the six neighbors of each tile with directed `Edge` instances.
- **World $\leftrightarrow$ grid projection:** `GridToWorld` applies flat-top axial basis transformations onto the XZ plane. `WorldToGrid` applies the inverse followed by cube rounding (round all three cube components, then correct the component with the largest rounding delta so $q + r + s = 0$ holds) for exact picking at tile borders.

---

## Testing strategy

The suite comprises **40 EditMode tests** (`NUnit` + `NSubstitute`, Unity Test Framework) that run the real simulation rules against hand-built states, with no scene dependencies and no mocks of game logic. NSubstitute is used only for the `ILocalView` boundary in input tests.

| Test Suite | Tests | Coverage |
|---|---|---|
| `MovementSystemTests` | 9 | Valid path traversal; unknown unit; empty, blocked, unconnected, out-of-bounds, and wrong-origin paths; stamina exhaustion; stamina deduction on applying `UnitMovedEvent`. |
| `TurnSystemTests` | 9 | Queue advancement; round wrap-around re-sorted by `speed` descending with `Id` ascending tie-break; out-of-turn rejection; empty queue; purging missing units; stamina recovery and clamping; `TurnEndedEvent` application. |
| `AbilitySystemTests` | 8 | Blackboard storage; range constraints taken from `IHasRangeConstraint` steps; in-range resolution and out-of-range rejection; unknown ability IDs; `RangeDefinition` boundaries (including `MinRange == 0`). |
| `UnitSystemTests` | 3 | Spawning on valid/vacant tiles; missing tile rejection; state changes when `UnitSpawnedEvent` is applied. |
| `InputSystemTests` | 11 | State machine lifecycle ordering (`Exit` before `Enter`); idle hover and click transitions; selection enter/exit cleanup, re-selection, deselection, and modal cancellation against a substituted `ILocalView`. |

A fluent scenario builder keeps tests focused on behavior rather than setup. It lives in `GameStateFactory` inside the `Systems` assembly (not in the test assembly):

```csharp
var state = GameStateFactory.CreateScenario()
    .WithMapSize(5, 5)
    .AddPlayer(1).AddPlayer(2, teamId: 1)
    .AddUnit("orc_club", playerId: 1, new HexCoord(0, 0), speed: 8)
    .AddUnit("orc_club", playerId: 2, new HexCoord(2, 0), speed: 5)
    .Build();
```

Units are hydrated by applying real `UnitSpawnedEvent`s, so fixtures follow the same initialization path as live gameplay. The builder registers throwaway `ScriptableObject` definitions with `UnitDB`, and `TestBase.TearDown` calls `GameStateFactory.Cleanup()` to destroy them and avoid cross-test leakage.

---

## Architectural decisions and trade-offs

### 1. Functional core, imperative shell (`Decide` / `Apply`)
- **Why:** Rules become easy to test (construct state, call `Decide`, assert on events). Given the same state and content data, the same action yields the same events, which is the groundwork for server-authoritative play and, later, replay. Validation that half-mutates state before failing is structurally avoided because `Decide` operates solely on `IReadOnlyGameState`.
- **Cost:** More boilerplate types per mechanic (action, event, apply handler) plus read-only view interfaces (`IReadOnlyGameState`, `IReadOnlyUnitState`, `IReadOnlyTileState`, etc.) paired with `internal` mutators.
- **Not claimed:** This is not CQRS (single underlying state model, segregated via read-only interfaces rather than separate read projections) and not event sourcing (nothing is persisted). See [What this architecture is, and is not](#what-this-architecture-is-and-is-not).

### 2. Events carry computed results, not instructions (mostly)
- **Why:** `TurnEndedEvent` embeds the full post-transition `UnitQueue` and the next unit's computed stamina; `UnitMovedEvent` embeds the total stamina cost. `Apply` performs direct assignment, so clients cannot drift by re-deriving values with different logic.
- **Exception:** `UnitSpawnedEvent` carries only a `DefinitionId`, and initial stats come from `UnitDB` at apply time. Replaying a stored spawn would therefore depend on the content data of the time.
- **Cost:** Larger event payloads. Stored events could not be re-simulated under changed rules without re-deciding the original actions.

### 3. Rejections are typed values off the event stream
- **Why:** Domain events record facts that occurred; a rejected action changes nothing, so other clients and any future log never see it. Typed `GameError` records let the UI react structurally instead of parsing strings.

### 4. Exceptions for bugs, rejections for players
- **Why:** In multiplayer, client input is untrusted. Any failure a player can trigger (stale clicks, invalid targets, forged payloads) yields a typed `GameResult.Rejected`. An exception indicates a programmer or content-authoring mistake and fails fast.

### 5. Transport-agnostic authority interface with a separate client replica
- **Why:** `Input` talks to `IGameAuthority`, and results come back through `IGameEventSink`. Maintaining an independent client `GameState` that is fed only by received events makes the single-player build behave like a networked client from the start.
- **Cost:** Minor indirection and duplicate `GameState` memory in local execution.

### 6. Deterministic ID allocation without mutating state
- **Why:** Entity IDs are peeked via `IReadOnlyGameState.NextEntityId` during `Decide` and consumed when `UnitSpawnedEvent` is applied. A shadow counter on `AbilityExecutionContext` allocates distinct IDs across multi-spawn casts without touching `GameState`, and `UnitEventHandler` guards against collisions at apply time.

### 7. Single source of truth for movement rules
- **Why:** Reachable-area previews (`MovementSystem.Build`) and authoritative validation (`MovementSystem.MoveUnit`) share `CanEnter`, `StepCost`, and `CheckMovementBudget`, which prevents the classic bug where the UI highlights a move the rules reject.

### 8. Units and abilities are data; code only defines primitives
- **Why:** `UnitDefinition` and `AbilityDefinition` are `ScriptableObject` assets; steps and outcomes are composed in the inspector through `[SerializeReference]` polymorphic lists. Building a roster from existing primitives is a data-authoring task.
- **Cost:** Content misconfigurations surface at runtime (mitigated by the fail-fast policy for definition-guaranteed keys).

### 9. Blackboard between steps and outcomes
- **Why:** Steps and outcomes hold no references to each other and communicate through typed keys on `AbilityExecutionContext`. Declaring ranges on steps and querying them by key from outcomes keeps UI highlights and authoritative validation on identical bounds.
- **Cost:** Blackboard keys are strings, mitigated by conventional defaults (`"targetUnit"`, `"targetTile"`) and fail-fast lookups.

### 10. Compile-time layering and immutability with assembly definitions
- **Why:** Module boundaries between project modules are enforced by the compiler through `.asmdef` files, and iteration on UI/presentation recompiles fewer assemblies. Combined with `internal` state setters/backing collections in `Domain` and `[assembly: InternalsVisibleTo("...Systems")]`, the compiler enforces that only `Systems` (via `GameEventApplier` and `GameStateFactory`) can mutate state while `Ability`, `Input`, `Presentation`, and `UI` are restricted to `IReadOnly*` views.
- **Limit:** This enforces *project* layering and runtime state immutability only. It does not stop the rules modules from using `UnityEngine` (see decision 17), nor does it freeze `ScriptableObject` definitions at runtime.

### 11. Immutable messages with defensive copies
- **Why:** Actions and events can be queued, forwarded, or later serialized without being mutated by callers. Constructors also enforce structural invariants (e.g., an empty path cannot construct a `UnitMovedEvent`).

### 12. Input as a state machine with capability-scoped context
- **Why:** Modal interaction (`idle → select → multi-step ability → idle`) maps cleanly onto an explicit state machine. Injecting `Func<IReadOnlyGameState>` and command delegates through `InputContext` instead of mutable state or authority references keeps states from mutating state or bypassing the command pipeline and makes them testable against a substituted `ILocalView`.

### 13. Presentation queue that yields on animations
- **Why:** Rules resolve synchronously, but players need sequential visual feedback. One coroutine queue gives a deterministic visual order without scattering timing code through gameplay systems.
- **Subtlety:** The client replica applies an entire event batch before the presenter plays it back, so presentation code that reads `IReadOnlyGameState` during an early event sees post-batch state. Events must carry point-in-time visual data where needed (e.g., damage amounts); keep this in mind when adding event types.

### 14. Single-projector decal overlay with range lookup texture
- **Why:** Grid overlays render in $O(1)$ draw calls with no per-tile `GameObject` churn, and each highlight mode is an isolated `IGridRangeProvider`.
- **Cost:** The lookup texture and pixel buffer are rebuilt on each refresh. That is acceptable at current map sizes; pooling is a straightforward optimization.

### 15. Static rule systems and lookup databases
- **Why:** Static rule functions carry no hidden instance state and are easy to test. `UnitDB` and `AbilityDB` lazily load `ScriptableObject` assets from `Resources`.
- **Cost:** Global static state means tests must register and clean up throwaway definitions (`UnitDB.Register`, `UnitDB.Reset`, `GameStateFactory.Cleanup`), and `Decide` is only deterministic relative to the loaded content. Per-match rule overrides would require turning these registries into injected services.

### 16. Breadth-first movement search
- **Why:** With uniform step costs, BFS finds shortest paths in tile count with minimal overhead.
- **Cost:** BFS records the first path that reaches a tile, not the cheapest, once variable terrain costs exist. Switching to Dijkstra is localized to `MovementSystem.Build`, since all callers consume the resulting `MovementMap`.

### 17. Pragmatic engine coupling in the rules layer
- **Why:** Using `ScriptableObject` definitions, `Resources` registries, and `Mathf` in `Domain`, `Systems`, and `Ability` keeps content authoring and the code simple, while the rules still run headlessly under the Unity Test Framework.
- **Cost:** The rules cannot be hosted on a plain .NET runtime as they stand. Running `Decide` outside Unity would require either extracting an engine-free core (state, events, rules, with content behind an interface) or running a headless Unity build.

---

## Scope and limitations

This codebase is an active work-in-progress vertical slice, not a feature-complete release. The core execution pipeline, rules, and decoupled client architecture are operational; the following are partial, stubbed, or not yet built.

**Gameplay rules**
- **Unit death & removal:** Reducing a unit to 0 HP throws `NotImplementedException` in `UnitEventHandler`. `TurnSystem` already purges missing IDs from `UnitQueue`; the remaining work is a removal event applied across `Entities`, `MutableOccupiers`, and `UnitQueue`.
- **Flat damage resolution:** `armor` and `PenetrationCoefficient` are modeled in data, but `DamageOutcome` applies flat `BaseDamage`.
- **Ability costs not enforced:** `AbilityDefinition.StaminaCost` is defined but is neither checked nor deducted by any rule.
- **Ability targeting not fully authoritative:** `Decide` re-checks key presence, entity existence, and range, but it does not re-check that a `SelectEnemyStep` target is actually an enemy (`IReadOnlyGameState.AreEnemies` exists but is unused), and the supplied blackboard keys are not matched against the definition's declared steps. Those filters currently exist only in client-side input states.
- **Flat maps:** `TerrainType` and per-edge movement costs are supported in `Domain` and `MovementSystem`, but maps are uniform land, and movement legality only checks tile vacancy.
- **No AI opponent:** The pipeline treats an AI as another producer of `GameAction`s, but no bot controller exists.

**Networking, persistence, and replay**
- **No transport:** The `IGameAuthority` / `IGameEventSink` boundary and the event-driven replica are in place, but there is no socket/RPC layer or wire serialization for actions and events.
- **No event log or replay:** Events are not persisted. Replay or server-side match storage would additionally need: a reproducible initial state (today `GameManager` sets `CurrentPlayerId` on both states directly and issues test spawns from `Start`, outside any event stream); self-contained events (spawn stats currently come from `UnitDB`) or a pinned content version; a versioned event serialization format; and event sequence numbers.
- **Command-side readiness:** `SubmitAction` is synchronous and uncorrelated. A networked authority needs correlation IDs for rejections, idempotent retries, and single-writer ordering per match.
- **Engine coupling:** The rules layer depends on `UnityEngine` (see [decision 17](#17-pragmatic-engine-coupling-in-the-rules-layer)), which matters for any non-Unity server host.
- **Fog of war:** `PlayerState.VisibleTiles` (`MutableVisibleTiles`) and `LocalGameAuthority.FilterEventsForPlayer` are wired into dispatch, but the filter forwards all events. Filtering will also mean clients no longer receive the full stream, so replicas will need redacted or per-viewer event variants rather than a verbatim copy of the authoritative events.

**Code-level loose ends**
- **Prototype composition root:** `GameManager` initializes test units and hardcodes the local player ID. `AbilityFlowState` builds `CastAbilityAction` with `playerId: 1`, and `GameEventPresenter` defaults to player 1 (`GameManager` does not pass the ID through) instead of using `InputContext.LocalPlayerId`.
- **Unused abstractions:** `IGameEventHandler`, `IGameSystem`, `GameEvent.IsBlocking`, and the `EventBus` module are declared but not used by the current gameplay loop. The applier is a plain type switch, so adding an event type means updating both `GameEventApplier` and the presenter.
- **Test scaffolding in a production assembly:** `ScenarioBuilder` and `GameStateFactory.Cleanup` (which create and destroy `ScriptableObject`s) live in `Systems`.
- **Type inconsistency:** `PlayerState.VisibleTiles` (`MutableVisibleTiles`) uses `Vector3Int` rather than `HexCoord`.

---

## Tech stack

| Category | Technology |
|---|---|
| **Engine & Runtime** | Unity 6.0, C# 9.0 (`record` types, pattern matching, `readonly struct`, covariant `IReadOnly*` interfaces, nullable reference types) |
| **Rendering** | Universal Render Pipeline (URP), URP Decal Projector, Shader Graph |
| **Input** | Unity Input System (`com.unity.inputsystem`) |
| **Content Serialization** | `ScriptableObject` assets with `[SerializeReference]` polymorphism |
| **Testing & Mocking** | Unity Test Framework (EditMode), NUnit, NSubstitute |
| **Modularity** | Unity Assembly Definitions (`.asmdef` per architectural layer with `InternalsVisibleTo` state encapsulation) |

---

## Repository layout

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

## Credits

- **Programming, architecture, game design:** Raúl Castillo Moraz
- **Art, game design:** David Castillo Moraz ([link])
