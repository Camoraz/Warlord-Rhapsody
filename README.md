<div align="center">

# Warlord Rhapsody

**A hexagonal, turn-based multiplayer strategy game.**  
Core gameplay runtime, domain logic, and presentation layer.

[![Steam](https://img.shields.io/badge/Steam-Store_Page-171a21?logo=steam&logoColor=white)](https://store.steampowered.com/app/3508280/Warlord_Rhapsody/) ![Unity](https://img.shields.io/badge/Unity-6.0-000000?logo=unity&logoColor=white) ![C#](https://img.shields.io/badge/C%23-9.0-239120?logo=csharp&logoColor=white) ![Render pipeline](https://img.shields.io/badge/Render_pipeline-URP-blue) ![Tests](https://img.shields.io/badge/EditMode_tests-157-brightgreen) ![Coverage](https://img.shields.io/badge/Coverage-94%25_(4_modules)-brightgreen)

![Warlord Rhapsody logo](https://github.com/user-attachments/assets/874a7b22-2960-4a2d-b936-f62030a484e6)

<p align="center">
  <img src="https://github.com/user-attachments/assets/2c2709cc-2ff6-47c8-a764-8d2ce37edce6" width="49%" />
  <img src="https://github.com/user-attachments/assets/0db1d8a4-d96a-4335-9f10-c28d229f5eea" width="49%" />
</p>
</div>

---


### At a Glance

- **Decider simulation core:** Pure rule evaluation (`Decide`) reads `IReadOnlyGameState` and returns immutable `GameEvent` records applied by a single writer (`Apply`), running headlessly with no scene dependencies.
- **Event-driven CQRS architecture:** Clients send commands (`GameAction`) to `IGameAuthority` (write side), receive filtered `GameEvent` streams via `IGameEventSink`, and query a local `GameState` replica via `IReadOnly*` views (read side).
- **Compile-time module boundaries:** 9 Unity Assembly Definitions (`.asmdef`) enforce directional dependencies. State mutators stay `internal` to `Domain` and open only to `Systems` via `[assembly: InternalsVisibleTo]`.
- **Headless test suite:** 157 NUnit/NSubstitute EditMode tests achieve **94% line coverage** across `Domain`, `Systems`, `Ability`, and `Input`.

---

## Table of Contents

1. [Overview & Repository Scope](#1-overview--repository-scope)
2. [Architecture](#2-architecture)
3. [Simulation Core & Ability Pipeline](#3-simulation-core--ability-pipeline)
4. [Client, Input & Rendering](#4-client-input--rendering)
5. [Key Trade-offs & Known Limitations](#5-key-trade-offs--known-limitations)
6. [Testing, Repository Layout & Credits](#6-testing-repository-layout--credits)

---

## 1\. Overview & Repository Scope

**Warlord Rhapsody** is a PC tactical turn-based strategy game on a hex grid for 2–6 players (free-for-all or teams), built in Unity 6.0 (URP) and C# 9.0 by one engineer and one artist (see [Credits](#credits)).

### Implemented Gameplay Mechanics

- **Turn based combat:** Units take turns acting according to their initiative.
- **Movement, stamina:** 
- **Effects:** Units have effects, meaning they can be staggered, bleeding, stunned, etc. which affects other systems.
- **Data-driven abilities:** Created a modular ability system where intent and execution are separate, wired together by an ability object, which makes adding and reusing content effortless.

### Repository Scope

This repository is an architectural extraction (~5,000 lines of C# including tests) with binary assets and `ProjectSettings` stripped out for code and architecture review.

| Included | Excluded |
| --- | --- |
| Runtime C# modules partitioned by `.asmdef` boundaries | Binary art assets, 3D models, animations, audio |
| Per-module architectural docs and diagrams | Unity scenes, prefabs, UI layouts, `ProjectSettings` |
| NUnit / NSubstitute EditMode tests | Serialized `ScriptableObject` content assets, custom shaders |

**In development:** Network transport (sockets/RPC), match persistence, replay, procedural map generation, AI opponent.

---

## 2\. Architecture

The runtime uses a server-authoritative architecture with a Decide / Apply flow for game actions and events.:

- **Write Side (Server / `IGameAuthority`):** Evaluates commands (`GameAction`) against the canonical `GameState` and emits immutable `GameEvent` deltas.
- **Read Side (Client):** Processes incoming player-specific events to maintain a local GameState replica, providing immediate read access to Input, UI, and Presentation.

### Client-Server Flow

```mermaid
flowchart LR
    subgraph Client ["Client"]
        UI["Input & UI"]
        ClientApply["GameEventApplier.Apply"]
        Replica[("Local GameState")]
        Presenter["Presentation"]

        Replica -->|"IReadOnlyGameState"| UI
        ClientApply --> Replica
    end

    subgraph Server ["Server (IGameAuthority)"]
        Decider["GameSystem.Decide"]
        ServerApply["GameEventApplier.Apply"]
        State[("Authoritative GameState")]
    end

    UI -->|"GameAction"| Decider
    Decider -->|"Events"| ServerApply
    ServerApply --> State
    Decider -->|"Filtered GameEvents"| ClientApply
    Decider -->|"Filtered GameEvents"| Presenter
```

### Commands & Event (`Decide` / `Apply`)

All domain rules live in a pure functional core (`GameSystem.Decide`). State mutations happen exclusively inside `GameEventApplier.Apply`, which folds accepted events into `GameState`.

```mermaid
flowchart LR
    Action["GameAction<br/>(Command)"]
    State[("GameState")]
    Decide["GameSystem.Decide<br/>(Rule Evaluation)"]
    Result{"GameResult"}
    Events["GameEvent[]"]
    Error["GameError"]
    Apply["GameEventApplier.Apply<br/>(State Mutation)"]

    Action --> Decide
    State -.->|"Read-only access"| Decide
    Decide --> Result
    Result -->|"Rejected"| Error
    Result -->|"Accepted"| Events
    Events --> Apply
    Apply -->|"Updates"| State

```

### End-to-End Execution Flow

```mermaid
sequenceDiagram
    autonumber
    participant Input as Input State Machine
    participant Auth as IGameAuthority
    participant Rules as GameSystem.Decide (pure)
    participant Apply as GameEventApplier
    participant Server as Authoritative GameState
    participant Client as Client Listener
    participant View as GameEventPresenter

    Input->>Auth: SubmitAction(MoveUnitAction)
    Auth->>Rules: Decide(IReadOnlyGameState, action)

    alt Rejected
        Rules-->>Auth: Rejected(PathBlockedError)
        Auth-->>Client: OnActionRejected(error)
        Note over Client: Zero state change, no events emitted
    else Accepted
        Rules-->>Auth: Accepted([UnitMovedEvent])
        Auth->>Apply: Apply(serverState, event)
        Apply->>Server: Mutate canonical state
        Auth-->>Client: OnEvents([UnitMovedEvent])
        Client->>Apply: Apply(clientReplica, event)
        Client->>View: Enqueue events for sequential playback
    end
```

```csharp
// Application/Dispatchers/LocalGameAuthority.cs
public void SubmitAction(GameAction action)
{
    switch (GameSystem.Decide(state, action))
    {
        case GameResult.Rejected rejected:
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

- **Immutable contracts:** `GameAction`, `GameEvent`, `GameResult`, and `GameError` are C# `record` types. Collections are defensively copied using `ReadOnlyCopy`.
- **Action validation:** `GameSystem.Decide` checks player existence, turn order, and whether the acting unit is next in the initiative queue before executing an action.
- **Client replication:** The server and each client maintain separate `GameState` instances. Accepted events are dispatched through `IGameEventSink` and applied to the client replica before being forwarded to `Presentation`. Event filtering is supported through `FilterEventsForPlayer`, providing a hook for fog of war.


### Module Dependency Graph

Dependencies are locked at compile time via `Core.*.asmdef` manifests (`Client` acts as the composition root; implicit edges to `Domain` are omitted).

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

    subgraph UtilityTier ["Utility"]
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

*`IGameEventSink` lives in `Systems`, allowing `Presentation` to receive replicated events without referencing `Application`.*

---

## 3\. Simulation Core & Ability Pipeline

### Domain Model

Mutable runtime state (red) is separated from flyweight definitions (blue) and exposed externally via read-only interfaces (green). Even if downstream code downcasts an `IReadOnly*` interface, state cannot be mutated because setters and backing collections (`MutableOccupiers`, `MutableOutgoing`, `MutableVisibleTiles`) are `internal` to `Domain`.

```mermaid
classDiagram
    direction TB

    class IReadOnlyGameState { <<interface>> }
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
    class IReadOnlyEntityState { <<interface>> }
    class EntityState {
        <<abstract>>
        +int Id
        +HexCoord Position
        +string DefinitionId
    }
    class IReadOnlyUnitState { <<interface>> }
    class UnitState {
        +int OwnerId
        +int Health / MaxHealth
        +int Stamina
        +int RemainingMoves
        +UnitDefinition Definition
    }
    class IReadOnlyTileState { <<interface>> }
    class TileState {
        +HexCoord Position
        +TerrainType TerrainType
        ~HashSet~int~ MutableOccupiers
        ~List~Edge~ MutableOutgoing
    }
    class IReadOnlyPlayerState { <<interface>> }
    class PlayerState {
        +string Name
        +int TeamId
        +int Money
        ~HashSet~Vector3Int~ MutableVisibleTiles
    }
    class UnitDefinition {
        <<ScriptableObject>>
        +string id
        +UnitClass unitClass
        +int totalHealth / armor
        +int totalStamina / staminaRecovery
        +int moveCost / moveCap / speed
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
    UnitState --> UnitDefinition : resolved from UnitDB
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

The domain separates runtime state from static definitions. Entities reference their definitions through `UnitDB`, while ownership, team relationships, and map topology are kept independent. Read-only interfaces expose state to other modules, with mutations restricted to the `Domain` assembly.


### Rules & Systems

- **Turn management:** Handles initiative order, turn transitions, and stamina recovery. Initiative is sorted by unit speed, with entity ID as a tie-breaker.
- **Movement:** Uses BFS-based reachability and shared validation rules for movement previews and execution. Movement accounts for both stamina and per-turn move limits.
- **Unit spawning:** Centralizes spawn validation and event generation, allowing both player actions and abilities to use the same logic.

### Ability Pipeline

Abilities decouple interactive client target selection from authoritative effect resolution using a typed blackboard (`AbilityExecutionContext`):

```mermaid
flowchart LR
    subgraph Selection ["Client: Target Selection"]
        Tile["SelectTileStep"]
        Enemy["SelectEnemyStep"]
    end

    Context[("AbilityExecutionContext")]

    subgraph Resolution ["Simulation: Effect Resolution"]
        Spawn["SpawnUnitOutcome"]
        Damage["DamageOutcome"]
    end

    Events["GameEvent[]"]

    Tile -->|"Target tile"| Context
    Enemy -->|"Target unit"| Context
    Context --> Spawn
    Context --> Damage
    Spawn --> Events
    Damage --> Events

```
- **Shared range constraints:** Selection steps implementing `IHasRangeConstraint` register their range in `AbilityExecutionContext`. Outcomes retrieve it by output key to validate targets during `Decide`, keeping selection and authoritative validation consistent.
- **Atomic ability resolution:** All outcomes are evaluated against the same read-only game state. If any outcome rejects, the entire cast is rejected. A local entity ID counter allows multiple spawn outcomes to allocate unique IDs without mutating `GameState` during evaluation.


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

## 4\. Client, Input & Rendering

- **Input state machine:** A modal state machine handles unit selection, movement, and ability targeting. State transitions clean up previous interactions, while `InputContext` exposes only the dependencies each state needs.
- **Hex selection:** World-space pointer input is converted into axial hex coordinates, with drag detection to distinguish camera movement from tile selection.
- **Event presentation:** `GameEventPresenter` queues incoming events and plays them sequentially, synchronizing visual updates with unit movement animations.
- **Board rendering & movement:** A single URP Decal Projector renders grid highlights using a lookup texture. Unit movement follows Catmull-Rom splines for smooth, constant-speed animation.


---

## 5\. Key Trade-offs & Known Limitations

### Architectural Trade-offs

| Decision | Trade-off |
| --- | --- |
| **Decider (`Decide` / `Apply`) + Snapshot Events** | Adds command/event boilerplate and `IReadOnly*` interfaces, and requires events (`TurnEndedEvent`, `UnitMovedEvent`) to carry post-transition snapshots (`UnitSpawnedEvent` resolves stats from `UnitDB` on apply). In return, rules stay pure and client replicas cannot drift. |
| **CQRS via `IGameAuthority` + Client Replica** | Maintaining two `GameState` graphs in local play adds wiring overhead, but exercises client–server boundaries, fog-of-war filtering hooks, and async presentation playback from day one. |
| **Pragmatic `UnityEngine` Coupling in Core** | Using `ScriptableObject`, `Resources`, and `Mathf` inside `Domain`, `Systems`, and `Ability` simplifies designer authoring while running headlessly in EditMode tests, at the cost of requiring a headless Unity build (or core extraction) for a standalone server. |
| **Blackboard + Shared `IHasRangeConstraint`** | Key-based lookups add minor indirection between steps and outcomes, but keep UI targeting states decoupled from effect resolvers while sharing one range-validation rule. |
| **Single-Projector `RGBA32` Decal Overlay** | Requires packing axial coordinates into a custom shader lookup texture, but avoids per-tile `GameObject` overhead and renders all grid highlights in one draw call. |

### Known Limitations

- **Gameplay:** Unit death resolution is not implemented. Armor, penetration, and ability stamina costs are not yet enforced. Maps currently use uniform movement costs, and there is no AI opponent.
- **Networking & persistence:** The client-server architecture currently runs in-process. Socket/RPC transport, match persistence, and event serialization are not implemented. Fog-of-war event filtering is also pending.
- **Integration:** Some development scaffolding remains, including hardcoded player IDs and test-unit spawning in `GameManager`.

---

## 6\. Testing, Repository Layout & Credits

### Testing Strategy

**157 EditMode tests** using NUnit, NSubstitute, and the Unity Test Framework achieve **94% line coverage** across `Domain`, `Systems`, `Ability`, and `Input`.

Tests run without scenes or runtime GameObjects, covering:

- **Domain:** Hex coordinates, state queries, immutability, and data validation.
- **Systems:** Turn order, movement, stamina, action validation, and event application.
- **Abilities:** Target validation, range constraints, atomic execution, and entity spawning.
- **Input:** State transitions, selection, ability flows, and cancellation.

Test fixtures are built through a fluent `ScenarioBuilder` that uses actual game events to initialize state, keeping test scenarios consistent with runtime behavior.

```csharp
var state = GameStateFactory.CreateScenario()
    .WithMapSize(5, 5)
    .AddPlayer(1).AddPlayer(2, teamId: 1)
    .AddUnit("orc_club", playerId: 1, new HexCoord(0, 0), speed: 8)
    .AddUnit("orc_club", playerId: 2, new HexCoord(2, 0), speed: 5)
    .Build();
```

### Tech Stack & Repository Structure

- **Engine:** Unity 6.0, C# 9.0, Universal Render Pipeline.
- **Rendering:** Shader Graph, Decal Projector, custom shaders.
- **Architecture:** Unity Assembly Definitions, interface-based module boundaries, `InternalsVisibleTo`.
- **Testing:** Unity Test Framework, NUnit, NSubstitute.

```text
.
├── docs/                 # Architecture documentation and diagrams
├── src/
│   ├── Domain/           # Game state, entities, definitions
│   ├── Systems/          # Game rules, event generation and application
│   ├── Ability/          # Data-driven ability pipeline
│   ├── Application/      # Game authority and action dispatch
│   ├── Input/            # Input state machine
│   ├── Presentation/     # Event playback and rendering
│   ├── UI/               # HUD and gameplay interface
│   └── Client/           # Composition root
└── tests/                # EditMode test suite
```

### Credits

- **Programming, architecture, game design:** [Raúl Castillo Moraz](https://www.linkedin.com/in/raul-castillo-moraz/)
- **Art, game design:** [David Castillo Moraz](https://www.linkedin.com/in/david-castillo-moraz-864660418)
