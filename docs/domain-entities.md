```mermaid
classDiagram
    direction TB

    namespace State {
        class GameState {
            +**CurrentTurn**: int
            +**CurrentPlayerId**: int
            +**NextEntityId**: int
            +**Tiles**: Dictionary
            +**Entities**: Dictionary
            +**Players**: Dictionary
            +**UnitQueue**: Queue
            +T GetEntity~T~(int id)
        }
        class EntityState {
            <<abstract>>
            +**Id**: int
            +**Position**: Vector3Int
            +**DefinitionId**: string
        }
        class UnitState {
            +**Team**: int
            +**OwnerId**: int
            +**Health**: int
            +**MaxHealth**: int
            +**Stamina**: int
            +**RemainingMoves**: int
            +**Definition**: UnitDefinition
            +UnitState(...)
        }
        class TileState {
            +**Position**: Vector3Int
            +**TerrainType**: TerrainType
            +**EntityOccupiersIDs**: HashSet
            +**Outgoing**: List
        }
        class PlayerState {
            +**money**: int
            +**visibleTiles**: HashSet
        }
    }

    namespace Definitions {
        class UnitDefinition {
            <<scriptableobject>>
            +**id**: string
            +**description**: string
            +**unitClass**: UnitClass
            +**armor**: int
            +**totalHealth**: int
            +**totalStamina**: int
            +**moveCost**: int
            +**moveCap**: int
            +**speed**: int
            +**abilities**: List
        }
        class MapDefinition {
            <<serializable>>
            +**Width**: int
            +**Height**: int
            +MapDefinition(int width, int height)
        }
    }

    %% Relationships
    EntityState <|-- UnitState : inherits
    UnitState --> UnitDefinition : references (cached)
    GameState *-- EntityState : contains
    GameState *-- TileState : contains
    GameState *-- PlayerState : contains

    %% Style Assignments
    style EntityState fill:#fee2e2,stroke:#dc2626,color:#991b1b
    style UnitState fill:#fee2e2,stroke:#dc2626,color:#991b1b
    style GameState fill:#fee2e2,stroke:#dc2626,color:#991b1b
    style TileState fill:#fee2e2,stroke:#dc2626,color:#991b1b
    style PlayerState fill:#fee2e2,stroke:#dc2626,color:#991b1b

    style UnitDefinition fill:#dbeafe,stroke:#2563eb,color:#1e40af
    style MapDefinition fill:#dbeafe,stroke:#2563eb,color:#1e40af
```