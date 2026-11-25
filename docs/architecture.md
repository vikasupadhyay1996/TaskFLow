# TaskFlow: Architecture & Modular Monolith Design
**Phase 1 — Day 3 Deliverable**  
**Version:** 1.0.0  
**Pattern:** Modular Monolith with Pragmatic N-Layer Clean Architecture  
**Target:** .NET 10 • SQL Server (EF Core 10) • RabbitMQ • React + TypeScript

---

## 1. Modular Monolith Context Diagram

TaskFlow is structured as a **Modular Monolith**: a single deployable web application backed by one shared relational database, but strictly partitioned into autonomous business modules with zero cross-module database joins.

```mermaid
graph TD
    Client["React + TypeScript SPA / API Consumers"]
    
    subgraph Host ["TaskFlow Host Application (src/TaskFlow.Api)"]
        direction TB
        subgraph ModIdentity ["Identity Module"]
            ID_App["Identity.Application"]
            ID_Dom["Identity.Domain"]
            ID_Inf["Identity.Infrastructure"]
        end

        subgraph ModProjects ["Projects Module"]
            PR_App["Projects.Application"]
            PR_Dom["Projects.Domain"]
            PR_Inf["Projects.Infrastructure"]
        end

        subgraph ModTasks ["Tasks Module"]
            TK_App["Tasks.Application"]
            TK_Dom["Tasks.Domain"]
            TK_Inf["Tasks.Infrastructure"]
        end

        subgraph ModFiles ["Files Module"]
            FL_App["Files.Application"]
            FL_Inf["Files.Infrastructure"]
        end

        subgraph ModNotifications ["Notifications Module"]
            NT_App["Notifications.Application"]
            NT_Inf["Notifications.Infrastructure"]
        end

        subgraph Blocks ["BuildingBlocks"]
            SK["SharedKernel (Primitives, Results)"]
            OBS["Observability (Serilog, Tracing)"]
            MSG["Messaging (RabbitMQ Abstractions)"]
        end
    end

    subgraph Storage ["Infrastructure & External Services"]
        SQL[("SQL Server 2022 Database")]
        Disk[("Local Storage / Filesystem")]
        Broker["RabbitMQ Message Broker"]
        Mail["Development Email Sink (Mailpit / smtp4dev)"]
    end

    Client -->|HTTP/REST /api/v1/*| Host
    Host --> SQL
    FL_Inf --> Disk
    NT_Inf --> Broker
    Broker --> NT_Inf
    NT_Inf --> Mail
```

---

## 2. N-Layer Dependency Direction & Clean Architecture Inversion

Within each module, code follows the strict Dependency Inversion principle:

```
┌─────────────────────────────────────────────────────────────┐
│                   Presentation / API Layer                  │
│       Controllers, Endpoints, DTO Binding, Middleware       │
└──────────────────────────────┬──────────────────────────────┘
                               │ references
                               ▼
┌─────────────────────────────────────────────────────────────┐
│                      Application Layer                      │
│      Use Cases, Handlers, DTOs, Application Contracts       │
│                  (Defines Interfaces)                       │
└──────────────────────────┬───────▲──────────────────────────┘
             references    │       │ implements abstractions
                           ▼       │
┌─────────────────────────────┐   ┌───────────────────────────┐
│        Domain Layer         │   │   Infrastructure Layer    │
│  Entities, Value Objects,   │   │  EF Core DbContext, Repos,│
│  Invariants, Domain Events  │   │  RabbitMQ, File Storage   │
└─────────────────────────────┘   └───────────────────────────┘
```

### Dependency Invariants:
1. **Domain Layer has ZERO dependencies:** Domain projects reference neither EF Core, ASP.NET Core, nor any third-party infrastructure library. They contain pure C# POCOs and state machine logic.
2. **Application Layer depends ONLY on Domain & SharedKernel:** Application defines abstractions (e.g. `ITaskRepository`, `IFileStorageService`, `IEmailSender`). It does not reference EF Core directly.
3. **Infrastructure Layer implements Application abstractions:** EF Core `DbContext` and persistence configurations live exclusively in Infrastructure.
4. **Presentation / API depends on Application and Infrastructure:** API wires dependencies into the DI container and maps HTTP requests to Application use cases.

---

## 3. Cross-Module Communication Rules

```
                      [Projects Module]
                             │
            writes state to  │  publishes event
            Project table    │  via Outbox
                             ▼
                    [Transactional Outbox]
                             │
                             ▼ (via RabbitMQ)
                    [Notifications Module]
                             │
                             ▼ (async)
                    [Emails / Notifications]
```

To maintain modularity and prevent the system from turning into a "Big Ball of Mud":
1. **Database Isolation:**
   - The `Tasks` module table schema **never** performs SQL `JOIN`s against the `Identity` tables.
   - Modules share the same physical database instance, but use distinct table prefixes or schemas (e.g., `projects.Projects`, `tasks.TaskItems`, `identity.Users`).
2. **Synchronous Inter-Module Calls:**
   - If Module A requires information from Module B (e.g., `Tasks` needs to verify if user $X$ is an active member of Project $Y$), Module A injects a public contract interface (`IProjectMembershipChecker`) exposed by `Projects.Application`.
   - Direct querying of `ProjectsDbContext` by `Tasks` is strictly prohibited.
3. **Asynchronous Inter-Module Events:**
   - State-changing business actions produce integration events (e.g., `TaskAssignedIntegrationEvent`, `TaskStatusChangedIntegrationEvent`).
   - Events are written to `NotificationOutbox` inside the initiating module's database transaction and published via RabbitMQ to consumer modules.

---

## 4. Complete Solution Folder & Project Layout

```
TaskFlow.sln
├── src/
│   ├── TaskFlow.Api/                      # Entry point, Program.cs, Middleware, Swagger
│   │   ├── Controllers/
│   │   │   ├── ProjectsController.cs
│   │   │   ├── TasksController.cs
│   │   │   ├── AttachmentsController.cs
│   │   │   └── AuthController.cs
│   │   ├── Middleware/
│   │   │   ├── ExceptionHandlingMiddleware.cs
│   │   │   └── CorrelationIdMiddleware.cs
│   │   └── Program.cs
│   │
│   ├── Modules/
│   │   ├── Identity/                      # User authentication, credentials, claims
│   │   │   ├── Identity.Application/
│   │   │   ├── Identity.Domain/
│   │   │   └── Identity.Infrastructure/
│   │   │
│   │   ├── Projects/                      # Projects, members, project dates
│   │   │   ├── Projects.Application/
│   │   │   ├── Projects.Domain/
│   │   │   └── Projects.Infrastructure/
│   │   │
│   │   ├── Tasks/                         # Tasks, subtasks, assignments, comments, activity
│   │   │   ├── Tasks.Application/
│   │   │   ├── Tasks.Domain/
│   │   │   └── Tasks.Infrastructure/
│   │   │
│   │   ├── Files/                         # Physical file storage & metadata
│   │   │   ├── Files.Application/
│   │   │   └── Files.Infrastructure/
│   │   │
│   │   └── Notifications/                 # Outbox poller, RabbitMQ consumer, email sender
│   │       ├── Notifications.Application/
│   │       └── Notifications.Infrastructure/
│   │
│   └── BuildingBlocks/
│       ├── SharedKernel/                  # Result<T>, Entity, ValueObject, DomainEvent
│       ├── Observability/                 # Serilog configuration, OpenTelemetry tracing
│       └── Messaging/                     # IEventBus, Outbox abstractions, RabbitMQ connection
│
├── tests/
│   ├── TaskFlow.UnitTests/                # Fast domain & validator tests (no DB)
│   └── TaskFlow.IntegrationTests/         # WebApplicationFactory + Test SQL Server
│
├── docs/                                  # Architectural specifications, ADRs, PRDs
└── docker-compose.yml                     # SQL Server 2022, RabbitMQ, Mailpit
```
