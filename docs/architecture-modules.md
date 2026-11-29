# Module Dependency Graph

```mermaid
graph TD
    %% Styling classes
    classDef clientStyle fill:#e0f2fe,stroke:#0369a1,stroke-width:2px,color:#0c4a6e;
    classDef presentationStyle fill:#f3e8ff,stroke:#7c3aed,stroke-width:2px,color:#581c87;
    classDef appStyle fill:#dcfce7,stroke:#15803d,stroke-width:2px,color:#14532d;
    classDef logicStyle fill:#fef3c7,stroke:#b45309,stroke-width:2px,color:#78350f;
    classDef dataStyle fill:#ffe4e6,stroke:#be123c,stroke-width:2px,color:#881337;
    classDef utilStyle fill:#f1f5f9,stroke:#475569,stroke-width:2px,color:#1e293b;

    subgraph Client Tier ["Client Tier (Composition Root)"]
        Client[Client / EntryPoint]
    end

    subgraph Presentation Tier ["Presentation Tier"]
        Presentation[Presentation] --> UI[UI]
        Presentation --> Input[Input]
    end

    subgraph Application Tier ["Application Tier"]
        Application[Application]
    end

    subgraph Logic Tier ["Logic & Simulation Tier"]
        Ability[Ability]
        Systems[Systems]
    end

    subgraph Data Tier ["Data Blueprints Tier"]
        Domain[Domain]
    end

    subgraph Utility Tier ["Utility"]
        EventBus[EventBus]
    end

    %% Apply styles to nodes
    class Client clientStyle;
    class Presentation,UI,Input presentationStyle;
    class Application appStyle;
    class Ability,Systems logicStyle;
    class Domain dataStyle;
    class EventBus utilStyle;

    %% Runtime Dependencies (Solid Lines)
    Presentation --> Systems
    UI --> Ability
    UI --> Application
    Ability --> Systems
    Input --> Application
    Input --> Ability
    Input --> Systems
    Application --> Ability
    Application --> Systems

    %% Composition Root / Wiring Dependencies (Dashed Lines)
    Client -.->|initializes| Application
    Client -.->|initializes| Presentation
    Client -.->|initializes| Input
    Client -.-> Ability
    Client -.-> Systems
```