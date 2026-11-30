# Ability System

Modular, data-driven abilities split into static definitions, interactive steps, and resolution outcomes. Decoupling target acquisition from effect resolution lets designers compose new abilities from reusable primitives without writing custom ability classes.

## Core Model

* **`AbilityDefinition` (Static Data):** An immutable configuration pairing an ordered sequence of `AbilityStep`s with one or more `AbilityOutcome`s.
* **`AbilityStep` (Input Acquisition):** Prompts the player/AI for a single parameter (e.g., a tile or unit), filters legal candidates, and writes the selection to `AbilityRuntime`.
* **`AbilityRuntime` (Ephemeral Blackboard):** A short-lived, typed key-value store scoped to a single ability execution. Steps write to it; outcomes read from it—neither knows about the other.
* **`AbilityOutcome` (Pure Resolution):** Consumes resolved entries from `AbilityRuntime` during `Decide` and emits pure `GameEvent`s without mutating state: outcomes only see an `IReadOnlyGameState`.

> **Validation boundary:** Step-level candidate filtering drives UI affordances, not authority. `AbilitySystem.Decide` re-validates all `AbilityRuntime` inputs against current `GameState` before executing outcomes, returning `GameResult.Rejected` if state changed or inputs are invalid.

## Data Flow Example

```mermaid
flowchart TD
    classDef stepClass fill:#e1f5fe,stroke:#01579b,stroke-width:2px,color:#01579b;
    classDef outcomeClass fill:#fff3e0,stroke:#e65100,stroke-width:2px,color:#e65100;
    classDef runtimeClass fill:#f3e5f5,stroke:#4a148c,stroke-width:2px,color:#4a148c;
    classDef eventClass fill:#e8f5e9,stroke:#2e7d32,stroke-width:2px,color:#2e7d32;

    subgraph Selection["Selection Phase (Steps)"]
        Step1[SelectTileStep]
        Step2[SelectEnemyStep]
    end

    Runtime[(AbilityRuntime)]

    subgraph Resolution["Resolution Phase (Outcomes)"]
        Outcome1[MoveOutcome]
        Outcome2[DamageOutcome]
    end

    Events["GameEvent[]"]

    Step1 -->|"writes targetTile"| Runtime
    Step2 -->|"writes targetUnit"| Runtime

    Runtime -->|"reads targetTile"| Outcome1
    Runtime -->|"reads targetUnit"| Outcome2

    Outcome1 & Outcome2 -->|emits| Events

    class Step1,Step2 stepClass;
    class Outcome1,Outcome2 outcomeClass;
    class Runtime runtimeClass;
    class Events eventClass;
```