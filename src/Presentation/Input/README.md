# Input State Machine

Routes normalized board and UI events to an active `IInputState` (`InputIdleState`, `InputSelectionState`, `AbilityFlowState`), bounding the lifetime of transient UI affordances.

## Invariants

- **Deterministic transition order:** `InputContext.SetState(next)` always executes `current.Exit()` → `next.SetContext(ctx)` → `next.Enter()`. States can assume prior overlays are torn down and `Context` is bound before `Enter()` runs.
- **Strict affordance ownership:** States own any highlights, path previews, or range indicators created during `Enter()` or hover handlers and must release them in `Exit()`.
- **Safe-by-default cancellation:** `InputStateBase` defaults `OnClickOut` and `OnCancelClick` to transitioning back to `InputIdleState`, preventing modal dead-ends.
- **Command boundary:** States read `IReadOnlyGameState` (never the concrete `GameState`) to drive UI affordances and emit `GameAction`s on completion. They never mutate simulation state directly.

## `InputStateBase` Contract

| Signature | Default Behavior |
| --- | --- |
| `virtual void Enter()` | No-op |
| `virtual void Exit()` | No-op |
| `virtual void OnHoverTile(Vector3Int? tile)` | No-op |
| `virtual void OnClickTile(Vector3Int tile)` | No-op |
| `virtual void OnClickOut()` | `Context.SetState(new InputIdleState())` |
| `virtual void OnCancelClick(Vector3Int? tile)` | `Context.SetState(new InputIdleState())` |
| `internal void SetContext(InputContext ctx)` | Binds `Context` prior to `Enter()` |

## Dispatch & Transition Lifecycle

```mermaid
sequenceDiagram
    autonumber
    participant Engine as InputSystem
    participant Ctx as InputContext
    participant Curr as Current State
    participant Next as Next State

    Engine->>Ctx: OnClickTile(tile)
    Ctx->>Curr: OnClickTile(tile)

    opt Transition (e.g., Cancel / ClickOut / Complete)
        Curr->>Ctx: SetState(next)
        Ctx->>Curr: Exit()
        Ctx->>Next: SetContext(Ctx)
        Ctx->>Next: Enter()
    end
```