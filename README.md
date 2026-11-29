<h1 align="center">Warlord Rhapsody</h1>

<p align="center">
  <b>Deterministic, multiplayer hex-based turn-based strategy simulation and client architecture.</b><br/>
  Core gameplay runtime, rules engine, and decoupled presentation layer in C# / Unity.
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
3. [Media](#media)
4. [Architecture overview](#architecture-overview)
5. [Core execution pipeline: Action → Decide → Event → Apply](#core-execution-pipeline-action--decide--event--apply)
6. [Domain model](#domain-model)
7. [Systems: the rules layer](#systems-the-rules-layer)
8. [Ability system](#ability-system)
9. [Application layer: authority and state replication](#application-layer-authority-and-state-replication)
10. [Input: deterministic state machine](#input-deterministic-state-machine)
11. [Presentation](#presentation)
12. [Hex grid mathematics](#hex-grid-mathematics)
13. [Testing strategy](#testing-strategy)
14. [Architectural decisions and trade-offs](#architectural-decisions-and-trade-offs)
15. [Scope and limitations](#scope-and-limitations)
16. [Tech stack](#tech-stack)
17. [Repository layout](#repository-layout)
18. [Credits](#credits)

---

## System overview

**Warlord Rhapsody** is a 2–6 player, turn-based tactical strategy game played on a discrete hexagonal grid. Players command distinct factions in free-for-all or team configurations, managing unit positioning, action economy, and multi-step abilities.

- **Genre:** Turn-based tactical strategy (hexagonal topology)
- **Target Platform:** PC
- **Engine:** Unity 6.0 (URP), C# 9.0
- **Engineering:** Solo developer (all runtime, tooling, and test code in this repository)
- **Art:** Solo artist (see [Credits](#credits))

### Implemented simulation mechanics

- **Initiative-driven turn order:** Individual units—rather than entire player factions—act sequentially via a priority queue sorted by `speed` descending, with entity `Id` ascending as a deterministic tie-breaker.
- **Persistent stamina economy:** Stamina persists across turns. Entering each tile deducts stamina; a fixed recovery value is applied at the start of the unit's subsequent turn, clamped to `MaxStamina`.
- **Per-turn movement cap:** A hard tile-traversal limit per turn operates orthogonally to the stamina pool.
- **Data-driven ability pipeline:** Abilities are composed from modular target-acquisition steps and effect-resolution outcomes serialized as `ScriptableObject` assets, executing through the standard action validation pipeline.

---

## Repository scope

This repository is an architectural extraction of the full production project. It contains the hand-written gameplay simulation, client architecture, per-module design documentation, and EditMode test suite (~4,300 LOC of C#, excluding generated Input System bindings).

| Included | Excluded |
|---|---|
| Runtime C# modules organized by `.asmdef` boundary | Binary art assets, 3D models, animations, audio |
| Module-level architectural documentation and diagrams | Unity scenes, prefabs, UI layouts |
| NUnit / NSubstitute EditMode test suite | Serialized `ScriptableObject` content assets (units, abilities) |
| Assembly definition manifests (`.asmdef`) | Custom shaders, Shader Graph assets, `ProjectSettings` |

Because binary assets and project settings are excluded, this directory cannot be opened directly as a runnable Unity project; it is structured for architectural review and code inspection.

Three subsystems from the full product specification are outside the scope of this codebase:
1. **Network transport:** The repository implements the transport-agnostic `IGameAuthority` boundary and an in-process `LocalGameAuthority`, without socket/RPC serialization.
2. **Procedural world generation:** Maps are currently instantiated from static `MapDefinition` data rather than a procedural generator.
3. **Faction content rosters:** Units and abilities are data-defined (`ScriptableObject`s); adding faction content requires zero code changes (see [decision 8](#8-units-and-abilities-are-data-code-only-defines-primitives)).

---

## Media

### Gameplay

<p align="center">
  <img src="docs/images/gameplay-01.png" width="49%" alt="Hexagonal battlefield overview" />
  <img src="docs/images/gameplay-02.png" width="49%" alt="Selected unit with reachable movement overlay" />
</p>
<p align="center">
  <sub><b>Left:</b> Hex battlefield layout &nbsp;|&nbsp; <b>Right:</b> Reachability map computed via <code>MovementSystem.Build</code> and rendered by <code>DecalGridRenderer</code></sub>
</p>

<p align="center">
  <img src="docs/images/gameplay-03.png" width="49%" alt="Multi-step ability targeting overlay" />
  <img src="docs/images/gameplay-04.png" width="49%" alt="Initiative queue and unit telemetry HUD" />
</p>
<p align="center">
  <sub><b>Left:</b> Constraint-bounded ability target acquisition &nbsp;|&nbsp; <b>Right:</b> Initiative queue and unit state inspector</sub>
</p>

### Motion & tooling

<p align="center">
  <img src="docs/images/movement.gif" width="70%" alt="Spline-interpolated unit traversal across hex centers" />
</p>
<p align="center"><sub>Asynchronous playback of <code>UnitMovedEvent</code> using constant-speed Catmull-Rom spline traversal</sub></p>

<p align="center">
  <img src="docs/images/editor-ability.png" width="60%" alt="Inspector serialization of AbilityDefinition" />
</p>
<p align="center"><sub>Polymorphic <code>AbilityStep</code> and <code>AbilityOutcome</code> composition serialized via <code>[SerializeReference]</code></sub></p>

---

## Architecture overview

The codebase enforces strict separation between deterministic simulation and engine-coupled presentation:

> **Simulation logic has zero dependencies on Unity engine runtime types (`MonoBehaviour`, scenes, transforms).**  
> The rules engine evaluates state transitions; the presentation layer observes resulting domain events and manages visual state.

Rules are implemented as pure C# static functions operating over plain state objects, allowing the entire simulation to execute headlessly in EditMode unit tests without scene instantiation. All engine-facing subsystems interact exclusively through narrow authority and event-sink interfaces.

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
    UI --> Application
    Ability --> Systems
    Input --> Application
    Input --> Ability
    Input --> Systems
    Application --> Ability
    Application --> Systems

    Client -.->|wires up| Application
    Client -.->|wires up| Presentation
    Client -.->|wires up| Input
    Client -.-> Ability
    Client -.-> Systems
```

*Implicit edges to `Domain` (shared state and definition vocabulary) are omitted from the diagram for clarity.*

| Module | Responsibility |
|---|---|
| **Domain** | Core data structures (`GameState`, `UnitState`, `TileState`, `HexCoord`) and read-only definitions (`UnitDefinition`, `MapDefinition`). Zero outbound project dependencies. |
| **Systems** | Pure validation rules (`Decide`), immutable command/event/result/error contracts, and the sole state mutator (`GameEventApplier`). |
| **Ability** | Data-driven ability pipeline: interactive target acquisition (`AbilityStep`) and pure effect resolution (`AbilityOutcome`). |
| **Application** | Authority boundary (`IGameAuthority`, `IGameEventSink`) and the in-process authoritative dispatcher (`LocalGameAuthority`). |
| **Input** | Deterministic input state machine translating raw pointer/hotkey events into `GameAction` commands. |
| **Presentation** | Asynchronous event playback, unit view management, decal grid overlays, spline pathing, and camera control. |
| **UI** | HUD views: unit telemetry, ability bar, initiative queue, turn controls. |
| **Client** | Composition root (`GameManager`): initializes authoritative and replica states, constructs the authority, and wires dependencies. |
| **EventBus** | Lightweight, strongly typed publish/subscribe utility. |

---

## Core execution pipeline: Action → Decide → Event → Apply

All world-state mutations traverse a single unidirectional pipeline modeled on **Functional Core, Imperative Shell** and **CQRS / Event Sourcing** principles.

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
    Auth->>Rules: Decide(state, action)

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
| `GameAction` | Unvalidated player intent (e.g., `MoveUnitAction`). | Immutable `record`. `Execute(state)` evaluates rules against read-only state and returns a `GameResult`. |
| `GameEvent` | Validated domain fact (e.g., `UnitMovedEvent`). | Immutable `record`. Consumed exclusively by `GameEventApplier`. |
| `GameResult` | Evaluation outcome. | Closed discriminated union (`Accepted(events)` \| `Rejected(error)`) enforced via private constructors. |
| `GameError` | Structured rejection reason. | Typed `record` hierarchy (`PathBlockedError`, `NoStaminaLeftError`, `TargetOutOfRangeError`, etc.), eliminating stringly-typed error handling. |

All action and event constructors perform defensive copies of collection arguments via `ReadOnlyCopy`, guaranteeing post-construction immutability across queues, logs, and listeners.

### Pre-execution pipeline guards

Before delegating to `action.Execute(state)`, `GameSystem.Decide` enforces cross-cutting invariants:

1. **Player existence:** Submitting `PlayerId` exists in `GameState.Players`.
2. **Turn ownership:** `PlayerId` matches `GameState.CurrentPlayerId` (`PlayerOutOfTurnError`).
3. **Initiative ownership:** For `UnitAction` subtypes, the target unit sits at the head of `GameState.UnitQueue` (`NotThisUnitsTurnError`).

Individual rule handlers assume these invariants hold and never duplicate turn-validation logic.

---

## Domain model

Mutable runtime state (red) is strictly decoupled from static designer definitions (blue). Runtime state is modified exclusively via event application; definitions are treated as immutable flyweights referenced by ID.

```mermaid
classDiagram
    direction TB

    class GameState {
        +int CurrentTurn
        +int CurrentPlayerId
        +int NextEntityId
        +Dictionary~HexCoord, TileState~ Tiles
        +Dictionary~int, EntityState~ Entities
        +Dictionary~int, PlayerState~ Players
        +Queue~int~ UnitQueue
        +GetEntity~T~(int id) T
        +TryGetEntity~T~(int id, out T) bool
    }
    class EntityState {
        <<abstract>>
        +int Id
        +HexCoord Position
        +string DefinitionId
    }
    class UnitState {
        +int OwnerId
        +int Health
        +int MaxHealth
        +int Stamina
        +int RemainingMoves
        +UnitDefinition Definition
    }
    class TileState {
        +HexCoord Position
        +TerrainType TerrainType
        +HashSet~int~ EntityOccupiersIDs
        +List~Edge~ Outgoing
    }
    class PlayerState {
        +string Name
        +int TeamId
        +int Money
        +HashSet~HexCoord~ visibleTiles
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

    EntityState <|-- UnitState
    UnitState --> UnitDefinition : cached reference
    GameState *-- EntityState
    GameState *-- TileState
    GameState *-- PlayerState

    style GameState fill:#fee2e2,stroke:#dc2626,color:#991b1b
    style EntityState fill:#fee2e2,stroke:#dc2626,color:#991b1b
    style UnitState fill:#fee2e2,stroke:#dc2626,color:#991b1b
    style TileState fill:#fee2e2,stroke:#dc2626,color:#991b1b
    style PlayerState fill:#fee2e2,stroke:#dc2626,color:#991b1b
    style UnitDefinition fill:#dbeafe,stroke:#2563eb,color:#1e40af
    style MapDefinition fill:#dbeafe,stroke:#2563eb,color:#1e40af
```

### Key architectural characteristics

- **Graph-based spatial topology:** Each `TileState` maintains an adjacency list of directed `Edge` instances carrying a `MovementCost`. Pathfinding traverses graph edges rather than implicit grid neighbors, allowing variable terrain costs, directional links, and impassable barriers to be expressed purely in data.
- **Dual spatial indexing:** Occupancy is indexed both on `TileState.EntityOccupiersIDs` and `EntityState.Position`. This yields $O(1)$ occupancy queries while centralizing index synchronization inside `GameEventApplier`.
- **Dual-constructor state hydration:** `UnitState` provides a definition-based constructor for fresh spawns (initializing pools to maximum capacity) and an explicit-value constructor for state snapshot deserialization, reconnection, and test fixture setup.
- **Decoupled ownership and allegiance:** Entities track `OwnerId` while allegiance (`TeamId`) resides on `PlayerState`. Alliance queries (`AreEnemies`, `AreAllies`) resolve through state, supporting arbitrary 2–6 player FFA and team topologies without rule changes.

---

## Systems: the rules layer

The `Systems` module separates pure evaluation from state mutation:

1. **`Decide` (referentially transparent):** Evaluates a `GameAction` against `GameState` and produces `Accepted(events)` or `Rejected(error)`.
2. **`Apply` (deterministic state fold):** Applies accepted `GameEvent`s sequentially to `GameState`.

### Architectural invariants

- **Zero side effects during evaluation:** `Decide` never mutates `GameState`. Monotonic counters (`NextEntityId`) are peeked during `Decide` and incremented only during `Apply`.
- **Infallible state application:** All domain validation executes in `Decide`. `GameEventApplier` treats incoming events as authoritative facts and applies them unconditionally; an exception in `Apply` indicates an internal invariant violation.
- **Single-writer state mutation:** `GameEventApplier` (routing to `MovementEventHandler`, `TurnEventHandler`, and `UnitEventHandler`) is the sole mutator of `GameState`.
- **Out-of-band rejections:** Rejected actions generate zero domain events and are routed exclusively to the submitting client via `IGameEventSink.OnActionRejected`.
- **Fault isolation (rejections vs. exceptions):** Untrusted or stale client inputs (out-of-range targets, invalid entity IDs) yield typed `GameResult.Rejected` values. Broken static data invariants (e.g., an ability outcome referencing an undeclared range constraint) throw exceptions to fail fast on authoring errors.

### Initiative & turn resolution

Turns operate at unit granularity. `TurnSystem.EndTurn` executes the following sequence:

1. Clones `UnitQueue` and purges stale/destroyed entity IDs from the head.
2. If empty, advances the global round: collects all active units, sorts by `speed` descending then `Id` ascending, and increments `CurrentTurn`.
3. Validates that the front unit belongs to the submitting player.
4. Dequeues the acting unit, performs round wrap-around if the queue becomes empty, and peeks the next active unit.
5. Emits a self-contained `TurnEndedEvent` carrying the next `CurrentPlayerId`, updated `CurrentTurn`, a complete **snapshot of the post-transition `UnitQueue`**, a round-boundary flag, and the **next unit's pre-computed post-recovery stamina and move allowance**.

Embedding computed post-state directly in the event eliminates client-side recalculation drift and keeps `TurnEventHandler` a trivial assignment operation.

### Movement & path validation

`MovementSystem` shares core traversal predicates (`CanEnter`, `StepCost`, `CheckMovementBudget`) across two entry points:

- **`Build(state, unit, start)`:** Executes breadth-first search across the tile graph to construct a `MovementMap` (accumulated cost, step count, and `CameFrom` backpointers). Drives UI reachability overlays and click-to-path reconstruction (`ReconstructPath`).
- **`MoveUnit(state, action)`:** Validates a client-submitted path hop-by-hop, returning either `UnitMovedEvent` or a granular `InvalidPathError`.

Validation enforces, in order: entity existence, ownership, non-empty path, map bounds, path origin matching current unit position, edge connectivity per hop, tile passability, and movement/stamina budget sufficiency.

**Stamina overdraft rule:** Each tile hop is evaluated sequentially. Entry is permitted whenever `currentStamina > 0` *prior* to entering the tile; the full tile cost is then deducted, permitting stamina to dip negative on the final step. Sharing `CheckMovementBudget` between UI preview and authoritative validation guarantees exact parity between displayed reachability and accepted moves.

### Entity spawning

`UnitSystem.Spawn` centralizes spawn validation (tile existence, tile vacancy, valid `UnitDefinition`) and is shared between direct `SpawnUnitAction` commands and spawn-producing ability outcomes.

---

## Ability system

The `Ability` module decouples **interactive target acquisition** from **pure effect resolution** using a typed blackboard pattern.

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

    subgraph Resolution ["Resolution phase (Decide, pure)"]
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
| `AbilityDefinition` (`ScriptableObject`) | Static configuration: ID, stamina cost, ordered `AbilityStep` list, and ordered `AbilityOutcome` list. |
| `AbilityStep` | Defines a single targeting prompt (tile, enemy unit), filters legal candidates for client affordances, and writes the selected target into the blackboard under a configured key. |
| `AbilityExecutionContext` | Scoped, strongly typed key-value store (`int` unit IDs, `HexCoord` positions) bridging steps and outcomes for a single cast. |
| `AbilityOutcome` | Pure effect resolver: reads target keys from `AbilityExecutionContext`, validates domain constraints, and emits `GameEvent`s or a rejection. |
| `CastAbilityAction` | Network-ready command payload carrying `AbilityId` alongside immutable copies of the populated blackboard dictionaries (`Units`, `Tiles`). |

### Key mechanisms

- **Single-source-of-truth range constraints:** Targeting steps implement `IHasRangeConstraint`. When `AbilityExecutionContext` is initialized, it indexes range constraints by target key. Outcomes query `runtime.GetRangeConstraint(key)` during `Decide`, ensuring client target highlighting and authoritative range checks evaluate identical bounds.
- **Defense-in-depth validation:** Client-side step filtering drives UI affordances only. `Decide` reconstructs `AbilityExecutionContext` from `CastAbilityAction` and re-validates every target against the authoritative `GameState`.
- **Composable outcome pipelines:** `AbilityDefinition.Execute` evaluates outcomes sequentially. If any outcome returns `Rejected`, the entire cast is rejected atomically; otherwise, emitted event lists are concatenated in execution order.
- **Deterministic multi-spawn ID allocation:** `AbilityExecutionContext` maintains a shadow `NextEntityId` counter seeded from `GameState`, allowing a single cast containing multiple spawn outcomes to allocate unique, deterministic entity IDs without mutating `GameState` during `Decide`.
- **Unit-owned abilities:** `UnitDefinition.abilities` stores a list of ability IDs resolved at runtime via `AbilityDB`.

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

        // ... resolve caster and target entities, returning typed rejections if absent ...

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
public interface IGameAuthority
{
    void SubmitAction(GameAction action);
    void RegisterListener(int playerId, IGameEventSink listener);
}

public interface IGameEventSink
{
    void OnEvents(IReadOnlyList<GameEvent> events);
    void OnActionRejected(GameError error);
}
```

All client-facing modules (`Input`, `UI`, `Presentation`) depend exclusively on `IGameAuthority` and `IGameEventSink`, remaining completely agnostic to whether actions execute in-process or across a network boundary.

### Local authoritative vs. replica state separation

In single-player / local execution, `GameManager` instantiates **two independent `GameState` graphs** from the initial `MapDefinition`:
1. **Authoritative state:** Owned exclusively by `LocalGameAuthority`.
2. **Client replica state:** Owned by the client listener and mutated *solely* by applying events received via `IGameEventSink.OnEvents`.

This architecture mirrors a dedicated server / thin client topology in local execution, immediately exposing any state divergence or missing event data during development rather than deferring those bugs until network integration.

`LocalGameAuthority.Dispatch` passes every accepted event batch through a per-player projection hook (`FilterEventsForPlayer`), providing the architectural seam for server-side fog-of-war filtering.

---

## Input: deterministic state machine

Player input is structured as an explicit finite state machine (`InputStateMachine`) that routes normalized spatial and hotkey events (`OnHoverTile`, `OnClickTile`, `OnCancel`, `OnAbilityHotkey`) to the active `IInputState`.

| State | Responsibility |
|---|---|
| `InputIdleState` | Default state. Displays unit telemetry on hover; transitions to `InputSelectionState` on unit click. |
| `InputSelectionState` | Active when a unit is selected. Renders movement reachability (if owned by the local player and active in the initiative queue), dispatches `MoveUnitAction`, handles re-selection, and initiates ability flows. |
| `AbilityFlowState` | Orchestrates multi-step ability targeting. Instantiates per-step states via `AbilityInputFactory` and dispatches `CastAbilityAction` upon completion of the final step. |
| `SelectTileState` / `SelectEnemyState` | Leaf targeting states that compute valid candidates from `IHasRangeConstraint`, render target highlights, and commit choices to the ability blackboard. |

### State machine invariants

- **Strict lifecycle ordering:** `SetState(next)` guarantees `current.Exit()` completes prior to `next.Enter()`, ensuring previous visual affordances are torn down before new ones initialize.
- **Scoped affordance ownership:** Every overlay, highlight, or lock acquired in `Enter()` is released in `Exit()`.
- **Modal escape guarantee:** `InputStateBase` defaults to returning to `InputIdleState` on cancel or invalid click-out, preventing UI soft-locks.
- **Read/command segregation:** Input states read `GameState` strictly to compute UI affordances and interact with the simulation solely by emitting `GameAction`s.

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

- **Delegate injection (`InputContext`):** States receive `Func<GameState>` (read-only state accessor), `Action<GameAction>` (command sink), and `ILocalView` (visual feedback interface). Direct references to `IGameAuthority`, renderers, or scene objects are withheld, structurally preventing states from bypassing the command pipeline.
- **Pointer disambiguation:** `TileInputController` filters pointer travel distance and press duration against thresholds to distinguish discrete tile clicks from camera pan/drag gestures. Select and rotate/cancel inputs are bound separately via Unity's Input System.
- **Spatial picking:** `TileRaycaster` projects camera rays onto the terrain layer and maps hit points to axial hex coordinates via `IGridCoordinateMapper.WorldToGrid`, caching results until pointer delta changes.

---

## Presentation

### Asynchronous event serialization

While `GameSystem.Decide` and `GameEventApplier` resolve state transitions synchronously in a single frame, `GameEventPresenter` enqueues incoming event batches and processes them **sequentially inside a coroutine**. Blocking events—such as `UnitMovedEvent`—yield until their corresponding view animation completes before advancing to subsequent events (e.g., damage application or turn transitions).

After each event, the presenter updates the corresponding view state:
- **Spawn:** Instantiates a unit view.
- **Move:** Plays spline traversal, then refreshes selection highlights.
- **Damage:** Updates unit health presentation.
- **Turn ended:** Refreshes the initiative queue UI, advances the active-unit indicator, and either auto-selects the next unit (if owned by the local player) or returns input to `InputIdleState`.

### Single-draw-call grid overlay rendering

`DecalGridRenderer` renders all tile highlights, hover indicators, and reachability overlays using a **single URP `DecalProjector`** driven by a custom Shader Graph material:

- Hover and selection coordinates are uploaded as shader vector uniforms.
- Range overlays are encoded into a compact, point-filtered `RGBA32` lookup texture where texel `(q - minQ, r - minR)` maps directly to axial tile `(q, r)`.
- `IGridRangeProvider` implementations populate channel buffers (e.g., `MovementRangeProvider` writes normalized reachability to the red channel) and define fill/border color palettes.
- Shader property IDs are pre-hashed as `static readonly int` identifiers.

This eliminates per-tile `GameObject` instantiation, keeps overlay rendering at $O(1)$ draw calls regardless of map dimensions, and decouples new highlight modes into self-contained `IGridRangeProvider` classes.

### Input-to-presentation adapter

`LocalInputPresenter` implements `ILocalView` for the `Input` assembly, translating domain structures (such as `MovementMap`) into presentation providers (`MovementRangeProvider`). The `Input` module holds zero references to shaders, textures, or renderers.

### Spline-based path traversal

`CharacterPathFollower` interpolates unit movement along a **Catmull-Rom spline** passing through tile world centers (with duplicated/extrapolated terminal control points to ensure curve interpolation through endpoints). Segment arc lengths are approximated via subdivision to maintain constant world-space traversal velocity, orientation is derived from a flattened forward look-ahead tangent with damped rotation, and final transforms snap to exact target coordinates upon completion to prevent floating-point drift.

### View abstraction

`UnitViewSystem` interacts with scene instances exclusively through `IUnitView` and `GridRendererBase`, isolating prefab hierarchy and shader implementation details.

---

## Hex grid mathematics

- **Coordinate representation:** `HexCoord` is an immutable `readonly struct` storing axial `(Q, R)` integers, deriving the third cube axis $S = -Q - R$ on demand. Implements `IEquatable<HexCoord>`, structural `GetHashCode()`, and arithmetic operators, enabling allocation-free dictionary and set lookups.
- **Distance metric:** Hex distance is computed in cube space as $\max(\vert{}\Delta q\vert{}, \vert{}\Delta r\vert{}, \vert{}\Delta s\vert{})$.
- **Range queries:** `GetCoordsInRange(min, max)` enumerates the hex-shaped region directly via bounded `dq`/`dr` loops rather than scanning a rectangular bounding box, filtering by `min` to drive ability range bounds and target highlighting.
- **Map construction:** `GameStateFactory.CreateFromMap` generates a hexagonal region in axial coordinates and links the six neighbors of every tile with directed `Edge` instances.
- **World $\leftrightarrow$ grid projection:** `GridToWorld` applies flat-top axial basis transformations onto the XZ plane. `WorldToGrid` applies the inverse transformation followed by cube rounding (rounding all three cube components and adjusting the component with the largest rounding delta so $q + r + s = 0$ holds) for exact picking at tile borders.

---

## Testing strategy

The test suite comprises **40 EditMode tests** (`NUnit` + `NSubstitute`, Unity Test Framework) executing real simulation rules against hand-built states—with zero scene dependencies and zero mocks of game logic.

| Test Suite | Coverage |
|---|---|
| `MovementSystemTests` | Valid path traversal; unknown unit; empty, blocked, unconnected, out-of-bounds, and wrong-origin paths; stamina exhaustion; stamina deduction upon `UnitMovedEvent` application. |
| `TurnSystemTests` | Initiative queue advancement; round wrap-around re-sorted by `speed` descending with `Id` ascending tie-break; out-of-turn player rejection; empty queue handling; purging dead/missing units; stamina recovery and `MaxStamina` clamping; `TurnEndedEvent` application. |
| `AbilitySystemTests` | Blackboard parameter storage; range constraints extracted from `IHasRangeConstraint` steps; in-range resolution and out-of-range rejection; unknown ability IDs; `RangeDefinition` boundary conditions (including `MinRange == 0`). |
| `UnitSystemTests` | Spawning on valid/vacant tiles; missing tile rejection; state mutations when `UnitSpawnedEvent` is applied. |
| `InputSystemTests` | State machine lifecycle ordering (`Exit` before `Enter`); idle hover and click transitions; selection enter/exit cleanup, re-selection, deselection, and modal cancellation against a substituted `ILocalView`. |

A fluent scenario builder in `GameStateFactory` keeps tests focused on behavioral assertions rather than setup boilerplate:

```csharp
var state = GameStateFactory.CreateScenario()
    .WithMapSize(5, 5)
    .AddPlayer(1).AddPlayer(2, teamId: 1)
    .AddUnit("orc_club", playerId: 1, new HexCoord(0, 0), speed: 8)
    .AddUnit("orc_club", playerId: 2, new HexCoord(2, 0), speed: 5)
    .Build();
```

Units are hydrated by applying real `UnitSpawnedEvent`s so test fixtures traverse the identical initialization path as live gameplay. The builder registers throwaway `ScriptableObject` definitions with `UnitDB`, and `TestBase.TearDown` destroys them after each test to prevent cross-test state leakage.

---

## Architectural decisions and trade-offs

### 1. Functional core, imperative shell (`Decide` / `Apply`)
- **Why:** Rules become trivially testable (construct state, call `Decide`, assert on emitted events). Identical `(state, action)` inputs always yield identical events, forming the foundation for replays, undo, lockstep, and server-authoritative play. Validation that half-mutates state before failing is structurally impossible.
- **Cost:** More boilerplate types per mechanic (action, event, apply handler). Correctness was prioritized over brevity.

### 2. Events carry computed results, not instructions
- **Why:** `TurnEndedEvent` embeds the full post-transition `UnitQueue` snapshot and the next unit's computed stamina; `UnitMovedEvent` embeds the total stamina cost. `Apply` performs direct assignment, preventing clients from drifting out of sync by re-deriving values with subtly different logic while keeping `Apply` infallible.
- **Cost:** Larger event payloads, and historical event logs cannot be re-simulated under modified rules without re-evaluating actions.

### 3. Rejections are typed values off the event stream
- **Why:** Domain events record facts that occurred; a rejected action mutates nothing, so other clients, logs, and replays never observe it. Typed `GameError` records allow the UI to react structurally instead of parsing error strings.

### 4. Exceptions for bugs, rejections for players
- **Why:** In multiplayer, client input is untrusted. Any failure a player can trigger (stale clicks, invalid targets, forged payloads) yields a typed `GameResult.Rejected`. An exception indicates a programmer or content authoring mistake and fails fast.

### 5. Transport-agnostic authority interface with a separate client replica
- **Why:** `Input`, `UI`, and `Presentation` depend exclusively on `IGameAuthority` and `IGameEventSink`. Maintaining an independent client `GameState` fed solely by received events forces the single-player build to behave like a networked client from day one.
- **Cost:** Minor indirection and duplicate `GameState` memory overhead in local execution.

### 6. Deterministic ID allocation without mutating state
- **Why:** Entity IDs are peeked during `Decide` and incremented only when `UnitSpawnedEvent` is applied. A shadow counter on `AbilityExecutionContext` allocates distinct IDs across multi-spawn casts without mutating `GameState` during evaluation, while `UnitEventHandler` guards against ID collisions at apply time.

### 7. Single source of truth for movement rules
- **Why:** Reachable-area previews (`MovementSystem.Build`) and authoritative validation (`MovementSystem.MoveUnit`) share `CanEnter`, `StepCost`, and `CheckMovementBudget`, structurally eliminating the classic tactics bug where the UI highlights a move the rules reject.

### 8. Units and abilities are data; code only defines primitives
- **Why:** `UnitDefinition` and `AbilityDefinition` are `ScriptableObject` assets composed in the inspector via `[SerializeReference]` polymorphic step/outcome lists. Building a 30-unit faction roster is a data-authoring task rather than an engineering task—programmers implement new primitives once and designers combine them freely.
- **Cost:** Content misconfigurations surface at runtime (mitigated by the explicit fail-fast exception policy for definition-guaranteed keys).

### 9. Blackboard between steps and outcomes
- **Why:** `AbilityStep` and `AbilityOutcome` implementations hold zero direct references to each other, communicating solely via typed keys on `AbilityExecutionContext`. Declaring range constraints on steps and querying them by key inside outcomes guarantees identical range bounds across UI highlights and authoritative validation.
- **Cost:** Blackboard keys are stringly typed, mitigated by conventional defaults (`"targetUnit"`, `"targetTile"`) and fail-fast validation.

### 10. Compile-time layering with assembly definitions
- **Why:** Module boundaries are enforced by the C# compiler via `.asmdef` files rather than code-review convention, while isolating assembly recompilation during UI and presentation iteration.

### 11. Immutable messages with defensive copies
- **Why:** Actions and events can be queued, logged, replayed, or serialized without risking post-dispatch mutation by callers. Constructors also enforce structural invariants (e.g., an empty path cannot instantiate a `UnitMovedEvent`).

### 12. Input as a state machine with capability-scoped context
- **Why:** Modal interaction (`idle → select → multi-step ability → idle`) maps cleanly to an explicit FSM. Injecting delegates via `InputContext` rather than object references prevents input states from bypassing the command pipeline and makes them trivial to test against a substituted `ILocalView`.

### 13. Presentation queue that yields on animations
- **Why:** Rules resolve synchronously, but players need sequential visual feedback. A single coroutine queue establishes a deterministic visual order without scattering timing code across gameplay systems.
- **Subtlety:** Because the client replica applies an entire event batch before the presenter plays it back, presentation code inspecting `GameState` during an early event sees post-batch state. Events carry point-in-time visual data where necessary (e.g., health deltas), which must be accounted for when introducing new event types.

### 14. Single-projector decal overlay with range lookup texture
- **Why:** Renders grid overlays in $O(1)$ draw calls with zero per-tile `GameObject` churn, scaling to arbitrary map sizes while isolating new highlight modes into `IGridRangeProvider` classes.
- **Cost:** The lookup texture and pixel buffer are currently rebuilt on each refresh. Acceptable at current map dimensions, though buffer pooling is a straightforward optimization if overlays grow larger or update more frequently.

### 15. Static rule systems and lookup databases
- **Why:** Pure static rule functions carry no hidden instance state, keeping evaluation simple and easy to test. Content registries (`UnitDB`, `AbilityDB`) lazily load `ScriptableObject` assets from `Resources`.
- **Cost:** Global static state requires tests to register (`UnitDB.Register`) and clean up (`UnitDB.Reset`, `GameStateFactory.Cleanup`) throwaway definitions. If per-match rule overrides are needed later, these registries can be refactored into injected services.

### 16. Breadth-first movement search
- **Why:** Under uniform step costs, BFS finds shortest paths in tile count with minimal overhead.
- **Cost:** BFS records the first path reaching a tile rather than the lowest-cost path once variable terrain costs are introduced. Upgrading to Dijkstra's algorithm (priority queue ordered by accumulated cost) is localized entirely within `MovementSystem.Build`, as all callers consume the resulting `MovementMap`.

---

## Scope and limitations

This codebase represents an active work-in-progress vertical slice rather than a feature-complete release. While the core execution pipeline, deterministic simulation rules, and decoupled client architecture are operational, several gameplay subsystems are currently partial or stubbed:

- **Unit death & removal lifecycle:** Reducing a unit to `0` HP currently throws `NotImplementedException` inside `UnitEventHandler`. `TurnSystem` already purges missing entity IDs from `UnitQueue`, so the remaining work is emitting and applying a removal event across `GameState.Entities`, `TileState.EntityOccupiersIDs`, and `UnitQueue`.
- **Flat damage resolution:** `AttackDefinition.PenetrationCoefficient` and `UnitDefinition.armor` are modeled in data definitions, but `DamageOutcome` currently applies flat `BaseDamage` without armor mitigation.
- **Multiplayer network transport:** The `IGameAuthority` / `IGameEventSink` boundary and event-driven client replica are in place, but network socket/RPC transport and wire serialization for actions and events are not yet implemented.
- **Fog of war & visibility masking:** `PlayerState.visibleTiles` and `LocalGameAuthority.FilterEventsForPlayer` are wired into the event dispatch path, though the filter currently forwards all events unfiltered.
- **Prototype composition root:** `GameManager` currently initializes test fixtures/units and hardcodes the local player ID, and a few paths in `Input` still reference player `1` directly instead of reading `InputContext.LocalPlayerId`.
- **Flat map generation:** `TerrainType` and per-edge movement costs are supported in `Domain` and `MovementSystem`, though maps currently generate uniform land tiles rather than procedural terrain or obstacles.
- **No AI opponent:** The command pipeline is structured so an AI agent acts as an external producer of `GameAction`s, though no bot controller has been implemented yet.
- **`EventBus` decoupling:** `EventBus` is implemented as a typed publish/subscribe utility, while the primary gameplay loop currently communicates exclusively through `IGameAuthority` and `IGameEventSink`.

---

## Tech stack

| Category | Technology |
|---|---|
| **Engine & Runtime** | Unity 6.0, C# 9.0 (`record` types, pattern matching, `readonly struct`, nullable reference types) |
| **Rendering** | Universal Render Pipeline (URP), URP Decal Projector, Shader Graph |
| **Input** | Unity Input System (`com.unity.inputsystem`) |
| **Content Serialization** | `ScriptableObject` assets with `[SerializeReference]` polymorphism |
| **Testing & Mocking** | Unity Test Framework (EditMode), NUnit, NSubstitute |
| **Modularity** | Unity Assembly Definitions (`.asmdef` per architectural layer) |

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
│   ├── Domain/                   # State, definitions, HexCoord, ReadOnlyCopy
│   ├── Systems/                  # Rules: Decide + Apply (includes module README)
│   │   ├── SubSystems/           # Turn, Movement, Unit
│   │   └── EventHandlers/        # MovementEventHandler, TurnEventHandler, UnitEventHandler
│   ├── Ability/                  # Data-driven abilities (includes module README)
│   ├── Application/              # IGameAuthority, IGameEventSink, LocalGameAuthority
│   ├── Input/                    # Input state machine (includes module README)
│   ├── Presentation/             # Event presenter, unit views, decal grid rendering, spline follower
│   ├── UI/                       # HUD panels (unit info, abilities, initiative queue, turn controls)
│   ├── EventBus/                 # Typed pub/sub utility
│   └── Client/                   # Composition root (GameManager)
└── tests/                        # EditMode test suite (40 NUnit / NSubstitute tests)
```

*`Systems`, `Ability`, and `Input` each include a dedicated module-level `README.md` detailing local invariants and state/sequence diagrams.*

---

## Credits

- **Programming, architecture, game design:** Raúl Castillo Moraz
- **Art, game design:** David Castillo Moraz ([link])
